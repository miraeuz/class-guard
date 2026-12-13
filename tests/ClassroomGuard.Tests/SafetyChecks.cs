using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;
using ClassroomGuard.Core.Sessions;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

internal static class SafetyChecks
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Wall = DateTimeOffset.UtcNow;
        public long Tick;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Tick;
        public override DateTimeOffset GetUtcNow() => Wall;
        public void Advance(int seconds) { Wall=Wall.AddSeconds(seconds); Tick+=1000L*seconds; }
    }

    public static void Run(string root, X509Certificate2 agent, Action<bool,string> check)
    {
        bool Fails(Action action) { try {action();return false;} catch {return true;} }
        var device=new MachineInfo { MachineId="sample-device",Ip="127.0.0.1",Verified=true };
        var scope=TargetSnapshot.Freeze("Sample",new[]{device,new MachineInfo()},x=>x.Verified);
        device.Ip="127.0.0.2";device.MachineId="other";
        check(scope.Excluded==1 && scope.Devices.Single().Ip=="127.0.0.1" && scope.Devices[0].MachineId=="sample-device","Target ID and endpoint are frozen");
        check(TargetSnapshot.Freeze("Sample",new[]{device,device},_=>true).Devices.Length==0,"Ambiguous duplicate IDs excluded");
        Clock clock=new();
        var path=Path.Combine(root,"sample-sessions.json");
        bool restricted=false;
        SessionCoordinator Boot()=>new(path,NullLogger.Instance,_=>restricted=false,clock);
        var sessions=Boot();
        Lease Next()=>new("Screen","a","Sample teacher",Guid.NewGuid().ToString("N"),clock.Wall.AddMinutes(5),90);
        var lease=Next();
        check(Fails(()=>sessions.Start(lease with{Seconds=29},()=>{})) && Fails(()=>sessions.Start(lease with{Seconds=301},()=>{})),"Lease range enforced");
        sessions.Start(lease,()=>restricted=true);
        check(Fails(()=>sessions.Stop("Screen","b")) && Fails(()=>sessions.Stop("Screen","a","stale")) && restricted,"Other owners and stale operations cannot stop the session");
        clock.Advance(80);sessions.Heartbeat("a",new[]{lease.Id});clock.Advance(11);sessions.Expire();
        check(restricted && sessions.Notices().Single().RemainingSeconds==79,"Owner heartbeat and countdown");
        sessions.Heartbeat("b",new[]{lease.Id});clock.Advance(79);sessions.Expire();
        check(!restricted && !sessions.Any,"Offline expiry ignores wrong owner renewal");
        sessions.Start(Next(),()=>restricted=true);
        sessions=Boot();
        check(!restricted && !sessions.Any,"Agent restart restores baseline from journal");
        check(Fails(()=>sessions.Start(Next(),()=>{restricted=true;throw new IOException();})) && !restricted && !sessions.Any,"Partial apply restores baseline");
        lease=Next() with { Deadline=clock.Wall.AddSeconds(40) };
        sessions.Start(lease,()=>restricted=true);clock.Wall=clock.Wall.AddHours(-1);clock.Advance(40);sessions.Expire();
        check(!restricted,"Clock changes cannot extend the duration");
        lease=Next();
        sessions.Start(lease,()=>restricted=true);
        check(sessions.StopOwned("a",new[]{"old"})==0 && sessions.StopOwned("b",new[]{lease.Id})==0 && restricted,"Bulk stop ignores stale and foreign leases");
        check(sessions.StopOwned("a",new[]{lease.Id})==1 && !restricted,"Bulk stop clears only the frozen lease");
        var observer=new Controller("id","sample",ControllerRole.Observer);
        check(observer.MaySend(NetCommand.GetStatus) && !observer.MaySend(NetCommand.LockScreen) && !observer.MaySend(NetCommand.FetchReport),"Observer is read-only");
        check(!(observer with { Role=ControllerRole.Teacher }).MaySend(NetCommand.Uninstall),"Teacher cannot uninstall");
        using var teacher=ControllerIdentity.Issue("SAMPLE");
        var id=DeviceIdentity.Fingerprint(teacher);
        var trust=Path.Combine(root,"sample-trust");
        Directory.CreateDirectory(Path.Combine(trust,"Teacher"));
        File.WriteAllBytes(Path.Combine(trust,"Teacher",id+".cer"),teacher.RawData);
        var auth=new NetRequest{Protocol=2,ControllerId=id,Signature=ControllerIdentity.Sign(teacher,"sample")};
        check(ControllerIdentity.Authenticate(trust,auth,"sample").Role==ControllerRole.Teacher && Fails(()=>ControllerIdentity.Authenticate(trust,auth,"different")),"Proof bound to challenge");
        auth.Protocol=1;
        check(Fails(()=>ControllerIdentity.Authenticate(trust,auth,"sample")),"Protocol downgrade rejected");
        var file=Directory.GetFiles(Path.Combine(root,"signed-audit"),"*.jsonl").First();
        using var row=JsonDocument.Parse(File.ReadLines(file).First());
        var body=row.RootElement.GetProperty("body").GetBytesFromBase64();
        var signature=row.RootElement.GetProperty("signature").GetBytesFromBase64();
        using var rsa=agent.GetRSAPublicKey()!;
        check(rsa.VerifyData(body,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1),"TLS actor and operation audit signature verifies");
        body[0]^=1;
        check(!rsa.VerifyData(body,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1),"Edited audit row fails verification");
        var profile=Path.Combine(root,"sample-operator");
        var phrase=Guid.NewGuid().ToString("N");
        using(var one=OperatorProfile.Open(profile,phrase))
        using(var again=OperatorProfile.Open(profile,phrase))
            check(DeviceIdentity.Fingerprint(one)==DeviceIdentity.Fingerprint(again) && again.HasPrivateKey,"Encrypted operator identity survives a restart");
        check(Fails(()=>OperatorProfile.Open(profile,phrase+"x")),"Wrong personal passphrase rejected");
        if (OperatingSystem.IsWindows())
        {
            foreach (bool machine in new[]{true,false})
            {
                var value=Guid.NewGuid().ToString();
                var encrypted=ProtectedStorage.Protect(value,machine);
                check(encrypted!=value && ProtectedStorage.Reveal(encrypted)==value,"DPAPI round trip");
            }
        }
    }
}
