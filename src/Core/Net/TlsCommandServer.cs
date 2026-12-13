using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text.Json;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;
using Microsoft.Extensions.Logging;
namespace ClassroomGuard.Agent.Net;
public sealed class TlsCommandServer
{
    private readonly ILogger _log;private readonly int _port;private readonly ClassroomKey _key;private readonly Func<NetRequest,NetResponse> _handler;
    private readonly SemaphoreSlim _slots=new(24,24);
    private readonly string _device;
    private readonly string _trust;
    private readonly SignedAudit _audit;
    public TlsCommandServer(ILogger log, int port, ClassroomKey key, Func<NetRequest,NetResponse> handler,
        string device, string trust, string? auditRoot=null)
    {
        _log=log; _port=port; _key=key; _handler=handler;
        _device=device; _trust=trust;
        _audit=new SignedAudit(Path.Combine(auditRoot??Path.GetDirectoryName(trust)!, "signed-audit"));
    }
    public async Task RunAsync(Func<System.Security.Cryptography.X509Certificates.X509Certificate2> loadCertificate, CancellationToken ct)
    {
        using var cert=loadCertificate();
        await ServeAsync(new TcpListener(IPAddress.Any,_port),cert,ct);
    }
    internal async Task ServeAsync(TcpListener listener,System.Security.Cryptography.X509Certificates.X509Certificate2 cert,CancellationToken ct)
    {
        listener.Start();
        try
        {
            while(!ct.IsCancellationRequested)
            {
                var client=await listener.AcceptTcpClientAsync(ct);
                if(!await _slots.WaitAsync(0,ct)){client.Dispose();continue;}
                _=SessionAsync(client,cert,ct);
            }
        }
        finally{listener.Stop();}
    }
    private async Task SessionAsync(TcpClient tcp,System.Security.Cryptography.X509Certificates.X509Certificate2 cert,CancellationToken stop)
    {
        using(tcp)using(var ssl=new SslStream(tcp.GetStream(),false))using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(12));var ct=deadline.Token;
            try
            {
                await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert,ClientCertificateRequired=false,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},ct);
                using var reader=new StreamReader(ssl,leaveOpen:true);using var writer=new StreamWriter(ssl,leaveOpen:true){AutoFlush=true};
                var nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                await Wire.WriteAsync(writer,JsonSerializer.Serialize(new NetResponse{Ok=true,Protocol=ControllerIdentity.Protocol,Nonce=nonce,CertProof=_key.Hmac(DeviceIdentity.ProofInput(DeviceIdentity.Fingerprint(cert)))}),ct);
                var auth=JsonSerializer.Deserialize<NetRequest>(await Wire.ReadAsync(reader,ct)??"");
                if(auth?.Command!=NetCommand.Auth || auth.AuthHmac is null || !_key.VerifyHmac(nonce,auth.AuthHmac))throw new UnauthorizedAccessException("Authentication failed.");
                Controller actor;
                try
                {
                    var challenge=ControllerIdentity.Challenge(nonce,DeviceIdentity.Fingerprint(cert),_device,auth.ControllerId);
                    actor=ControllerIdentity.Authenticate(_trust,auth,challenge);
                }
                catch (UnauthorizedAccessException)
                {
                    await Wire.WriteAsync(writer, JsonSerializer.Serialize(NetResponse.Fail("Teacher certificate enrollment required.")),ct);
                    return;
                }
                await Wire.WriteAsync(writer, JsonSerializer.Serialize(new NetResponse{Ok=true,Protocol=ControllerIdentity.Protocol}),ct);
                var req=JsonSerializer.Deserialize<NetRequest>(await Wire.ReadAsync(reader,ct)??"")??throw new InvalidDataException();
                NetResponse response;
                if (req.Protocol != ControllerIdentity.Protocol || req.TargetId != _device ||
                    !Guid.TryParseExact(req.OperationId, "N", out _) || !actor.MaySend(req.Command))
                {
                    response=NetResponse.Fail("Command, target or role rejected.");
                    _audit.Write(cert, actor, req, "denied");
                }
                else
                {
                    req.Actor = actor;
                    bool record = req.Command is not (NetCommand.GetStatus or NetCommand.Ping or NetCommand.Heartbeat);
                    if(record) _audit.Write(cert,actor,req,"requested");
                    try { response = _handler(req); }
                    catch(Exception ex) { response=NetResponse.Fail(ex.Message); }
                    if(actor.Role==ControllerRole.Observer) response.State=response.State?.StudentView();
                    if(record) _audit.Write(cert,actor,req,response.Ok?"accepted":"failed");
                }
                response.Protocol = ControllerIdentity.Protocol;
                response.OperationId = req.OperationId;
                await Wire.WriteAsync(writer,JsonSerializer.Serialize(response),ct);
            }
            catch(Exception ex){_log.LogDebug(ex,"TLS session ended");}
            finally{_slots.Release();}
        }
    }
}
