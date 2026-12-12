using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
namespace ClassroomGuard.Core.Security;
public static class WindowsDeviceCertificate
{
    private static byte[] ReadIdentity(string path)
    {
        var content=File.ReadAllBytes(path);
        if(content.AsSpan().StartsWith("dpapi-v1:"u8))
            return Convert.FromBase64String(ProtectedStorage.Reveal(System.Text.Encoding.UTF8.GetString(content)));
        using var valid=new X509Certificate2(content);
        if(!valid.HasPrivateKey) throw new InvalidDataException("Missing device key");
        var temporary=path+".protected";
        File.WriteAllText(temporary,ProtectedStorage.Protect(Convert.ToBase64String(content),true));
        File.Move(temporary,path,true);
        return content;
    }
    public static X509Certificate2 LoadOrCreate()
    {
        var path=Path.Combine(AppPaths.DataDir,"device.pfx");
        X509Certificate2 cert;
        if(File.Exists(path))cert=new X509Certificate2(ReadIdentity(path),(string?)null,X509KeyStorageFlags.DefaultKeySet);
        else
        {
            using var rsa=RSA.Create(3072);
            var request=new CertificateRequest("CN=ClassroomGuardAgent",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using var generated=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(3));
            var bytes=generated.Export(X509ContentType.Pfx);
            File.WriteAllText(path,ProtectedStorage.Protect(Convert.ToBase64String(bytes),true));
            cert=new X509Certificate2(bytes,(string?)null,X509KeyStorageFlags.DefaultKeySet);
        }
        File.WriteAllText(Path.Combine(AppPaths.DataDir,"device-enrollment.json"),JsonSerializer.Serialize(new DeviceEnrollment{MachineId=MachineIdentity.MachineId,Name=MachineIdentity.Name,CertificateSha256=DeviceIdentity.Fingerprint(cert)},new JsonSerializerOptions{WriteIndented=true}));
        return cert;
    }
}
