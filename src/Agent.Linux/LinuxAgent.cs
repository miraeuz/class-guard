using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using ClassroomGuard.Agent.Net;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Ipc;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Resources;
using ClassroomGuard.Core.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
internal sealed class LinuxAgent(ILogger<LinuxAgent> log) : BackgroundService
{
    private const string Root="/var/lib/classroomguard";
    private const string SocketPath="/run/classroomguard/desktop.sock";
    private readonly object gate=new();
    private readonly EnforcementState state=new(){PolicyId="linux-no-enforcement"};
    private readonly MachineInfo machine=new(){Name=Environment.MachineName,Port=8787,Version="1.3-linux"};
    private readonly LinkQueue queue=new(Path.Combine(Root,"receipts.json"),log);
    private Announcement? notice;
    private DateTimeOffset lastShell;
    private readonly Dictionary<string,int> claims=new();

    private static X509Certificate2 Identity()
    {
        var path=Path.Combine(Root,"device.pfx");
        if(!File.Exists(path))
        {
            using var rsa=RSA.Create(3072);
            var issue=new CertificateRequest("CN=ClassroomGuardLinux",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using var generated=issue.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddYears(3));
            File.WriteAllBytes(path+".new",generated.Export(X509ContentType.Pfx));
            File.Move(path+".new",path);
        }
        return new X509Certificate2(File.ReadAllBytes(path),(string?)null,X509KeyStorageFlags.EphemeralKeySet);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var credentials=Environment.GetEnvironmentVariable("CREDENTIALS_DIRECTORY")??throw new InvalidOperationException("Start with systemd.");
        var key=ClassroomKey.FromBase64(File.ReadAllText(Path.Combine(credentials,"classroom.key")).Trim());
        using var id=Identity();
        var pin=DeviceIdentity.Fingerprint(id);
        machine.MachineId="linux-"+pin[..24];
        File.WriteAllText(Path.Combine(Root,"device-enrollment.json"),JsonSerializer.Serialize(
            new DeviceEnrollment {CertificateSha256=pin,MachineId=machine.MachineId,Name=machine.Name}));
        var server=new TlsCommandServer(log,8787,key,Handle,machine.MachineId,"/etc/classroomguard/controllers",Root);
        using var life=CancellationTokenSource.CreateLinkedTokenSource(stop);
        var tasks=new[]{server.RunAsync(Identity,life.Token),ServeDesktop(life.Token),Announce(life.Token)};
        await Task.WhenAny(tasks);life.Cancel();
        try{await Task.WhenAll(tasks);}catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        if(!stop.IsCancellationRequested)throw new IOException("Linux service stopped unexpectedly.");
    }

    private NetResponse Handle(NetRequest r)
    {
        lock(gate)
        {
            if(r.Actor==null || !r.Actor.MaySend(r.Command))return NetResponse.Fail("Unauthorized");
            bool online=(DateTimeOffset.UtcNow-lastShell).TotalSeconds is >=0 and <10;
            string status=online?"Linux · faqat xabarlar va havolalar":"Unverified · Desktop offline";
            switch(r.Command)
            {
                case NetCommand.GetStatus:case NetCommand.Ping:break;
                case NetCommand.Announce when online:
                    if(string.IsNullOrWhiteSpace(r.Announcement)||r.Announcement.Length>280||r.Announcement.Any(char.IsControl))
                        return NetResponse.Fail("Invalid text");
                    notice=new(r.OperationId,r.Actor.Name,r.Announcement,DateTimeOffset.UtcNow.AddMinutes(1));status="Queued";break;
                case NetCommand.OpenLink when online:
                    if(r.Link==null || !ResourcePolicy.Allowed(r.Link,state))return NetResponse.Fail("Blocked");
                    status=queue.Enqueue(r.OperationId,r.Actor.Name,r.Link).Status;break;
                default:return NetResponse.Fail(online?"Unsupported · Linux":"Desktop offline");
            }
            return new(){Ok=status is not ("Blocked" or "Unsupported" or "Unverified"),Machine=machine,State=state,
                Health=new(){LastLink=queue.Last,Controls=new(){new("Linux desktop",online,status)}},Message=status};
        }
    }

    private async Task Announce(CancellationToken token)
    {
        using var udp=new UdpClient{EnableBroadcast=true};
        var data=JsonSerializer.SerializeToUtf8Bytes(new AnnouncePacket{MachineId=machine.MachineId,Name=machine.Name,Version=machine.Version,Port=8787});
        while(!token.IsCancellationRequested)
        {
            try{await udp.SendAsync(data,new IPEndPoint(IPAddress.Broadcast,8788),token);}
            catch(SocketException ex){log.LogDebug(ex,"Discovery unavailable");}
            await Task.Delay(15000,token);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Peer {public int Pid,User,Group;}
    [DllImport("libc",SetLastError=true)] private static extern int getsockopt(int fd,int level,int name,out Peer peer,ref uint length);
    private static async Task<bool> Active(int uid,CancellationToken token)
    {
        if(uid<=0)return false;
        static async Task<string> Read(string verb,string entity,string property,CancellationToken ct)
        {
            var info=new ProcessStartInfo("/usr/bin/loginctl"){UseShellExecute=false,RedirectStandardOutput=true};
            foreach(var a in new[]{verb,entity,"--value","--property="+property})info.ArgumentList.Add(a);
            using var process=Process.Start(info)??throw new IOException();
            var value=await process.StandardOutput.ReadToEndAsync(ct);await process.WaitForExitAsync(ct);
            return process.ExitCode==0?value.Trim():"";
        }
        var sid=await Read("show-seat","seat0","ActiveSession",token);
        return sid.Length>0 && sid.All(char.IsAsciiLetterOrDigit) && await Read("show-session",sid,"User",token)==uid.ToString();
    }

    private async Task ServeDesktop(CancellationToken token)
    {
        using var server=new Socket(AddressFamily.Unix,SocketType.Stream,ProtocolType.Unspecified);
        File.Delete(SocketPath);
        server.Bind(new UnixDomainSocketEndPoint(SocketPath));
        File.SetUnixFileMode(SocketPath,(UnixFileMode)0x1B6);
        server.Listen(8);
        while(!token.IsCancellationRequested)
        {
            using var peer=await server.AcceptAsync(token);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(2400);
            var ct=timeout.Token;
            try
            {
                uint size=12;
                if(getsockopt(peer.Handle.ToInt32(),1,17,out var cred,ref size)!=0 || size!=12 || !await Active(cred.User,ct))continue;
                using var stream=new NetworkStream(peer);
                using var reader=new StreamReader(stream);
                using var writer=new StreamWriter(stream);
                var request=JsonSerializer.Deserialize<ControlRequest>(await Wire.ReadAsync(reader,ct)??"");
                ControlResponse reply;
                lock(gate)
                {
                    if(request?.Action!=ControlAction.ClaimLink)continue;
                    lastShell=DateTimeOffset.UtcNow;
                    if(request.ReceiptId is {} rid && claims.TryGetValue(rid,out var user) && user==cred.User && queue.Complete(rid,request.Message??""))claims.Remove(rid);
                    var link=queue.Claim(l=>ResourcePolicy.Allowed(l,state));
                    if(link!=null)claims[link.Id]=cred.User;
                    reply=new(){Ok=true,Link=link,Health=new(){Notice=notice?.Until>DateTimeOffset.UtcNow?notice:null}};
                }
                await Wire.WriteAsync(writer,JsonSerializer.Serialize(reply),ct);
            }
            catch(Exception ex)when(!token.IsCancellationRequested){log.LogDebug(ex,"Desktop unverified");}
        }
    }
}
