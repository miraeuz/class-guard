using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;
namespace ClassroomGuard.Admin.Services;
public interface IAdminClient { Task<NetResponse> SendAsync(MachineInfo machine,NetRequest request,int timeoutMs=10000); }
public sealed class AdminClient : IAdminClient
{
    private readonly ClassroomKey _key;
    private readonly Dictionary<string,string> _pins;
    private readonly System.Security.Cryptography.X509Certificates.X509Certificate2? _identity;
    public AdminClient(ClassroomKey key, IReadOnlyDictionary<string,string> pins,
        System.Security.Cryptography.X509Certificates.X509Certificate2? identity=null)
    {
        _key=key;
        _pins=new Dictionary<string,string>(pins);
        _identity=identity;
    }
    public void Enroll(string id,string fingerprint)
    {
        if (fingerprint.Length!=64 || !fingerprint.All(Uri.IsHexDigit))throw new ArgumentException("SHA-256");
        lock(_pins) _pins.Add(id,fingerprint);
    }
    public async Task<NetResponse> SendAsync(MachineInfo machine,NetRequest request,int timeoutMs=10000)
    {
        machine=machine.Snapshot();
        if(machine.IdentityConflict)return NetResponse.Fail("Duplicate identity: repair and re-enroll the affected PCs before management.");
        string? pin;
        lock(_pins) _pins.TryGetValue(machine.MachineId,out pin);
        if(pin==null)return NetResponse.Fail("Device not enrolled. Import its certificate enrollment file in Settings.");
        try
        {
            using var timeout=new CancellationTokenSource(timeoutMs);var ct=timeout.Token;
            using var tcp=new TcpClient();await tcp.ConnectAsync(machine.Ip,machine.Port,ct);
            using var ssl=new SslStream(tcp.GetStream(),false,(_,certificate,_,_)=>certificate is not null && DeviceIdentity.Fingerprint(certificate).Equals(pin,StringComparison.OrdinalIgnoreCase));
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost="ClassroomGuardAgent",EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},ct);
            using var reader=new StreamReader(ssl,leaveOpen:true);using var writer=new StreamWriter(ssl,leaveOpen:true){AutoFlush=true};
            var hello=JsonSerializer.Deserialize<NetResponse>(await Wire.ReadAsync(reader,ct)??"");
            if(hello?.Nonce is null || hello.Protocol!=ControllerIdentity.Protocol || _identity is null)
                throw new IOException("Update the agent and enroll the teacher certificate.");
            var actor=DeviceIdentity.Fingerprint(_identity);
            var challenge=ControllerIdentity.Challenge(hello.Nonce,pin.ToUpperInvariant(),machine.MachineId,actor);
            var signature=ControllerIdentity.Sign(_identity,challenge);
            await Wire.WriteAsync(writer,JsonSerializer.Serialize(new NetRequest{Command=NetCommand.Auth,Protocol=ControllerIdentity.Protocol,ControllerId=actor,Signature=signature,AuthHmac=_key.Hmac(hello.Nonce)}),ct);
            var auth=JsonSerializer.Deserialize<NetResponse>(await Wire.ReadAsync(reader,ct)??"");
            if(auth?.Ok!=true || auth.Protocol!=ControllerIdentity.Protocol)
                throw new UnauthorizedAccessException("Teacher key or device enrollment rejected.");
            request.Protocol=ControllerIdentity.Protocol;
            request.TargetId=machine.MachineId;
            await Wire.WriteAsync(writer,JsonSerializer.Serialize(request),ct);
            var result=JsonSerializer.Deserialize<NetResponse>(await Wire.ReadAsync(reader,ct)??"");
            if (result?.Protocol != ControllerIdentity.Protocol || result.OperationId!=request.OperationId ||
                (result.Machine is not null && result.Machine.MachineId != machine.MachineId))
                return NetResponse.Fail("Response did not match command or device.");
            return result;
        }
        catch(OperationCanceledException){return NetResponse.Fail("Request timed out.");}
        catch(Exception ex){return NetResponse.Fail(ex.Message);}
    }
}
