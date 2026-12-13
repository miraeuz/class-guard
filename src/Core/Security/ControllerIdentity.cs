using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using ClassroomGuard.Core.Net;

namespace ClassroomGuard.Core.Security;

public enum ControllerRole { Observer, Teacher, Administrator }

public sealed record Controller(string Id, string Name, ControllerRole Role)
{
    public bool MaySend(NetCommand command) => command switch
    {
        NetCommand.Ping or NetCommand.GetStatus => true,
        NetCommand.Auth or NetCommand.Hello => false,
        NetCommand.Uninstall or NetCommand.SetState => Role == ControllerRole.Administrator,
        _ => Enum.IsDefined(command) && Role is ControllerRole.Teacher or ControllerRole.Administrator
    };
}

public static class ControllerIdentity
{
    public const int Protocol = 2;

    public static X509Certificate2 Issue(string displayName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var subject = new X500DistinguishedNameBuilder();
        subject.AddCommonName(displayName);
        var request = new CertificateRequest(subject.Build(), key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddYears(1));
    }

    public static X509Certificate2 Open(string directory, Func<byte[],byte[]> protect, Func<byte[],byte[]> unprotect)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "controller.identity");
        if (!File.Exists(path))
        {
            using var created = Issue(Environment.UserName);
            var temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, protect(created.Export(X509ContentType.Pfx)));
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }
        var cert = new X509Certificate2(unprotect(File.ReadAllBytes(path)), (string?)null, X509KeyStorageFlags.EphemeralKeySet);
        File.WriteAllBytes(Path.Combine(directory, "teacher.cer"), cert.RawData);
        return cert;
    }

    public static string Challenge(string nonce, string serverPin, string machine, string controller)
        => JsonSerializer.Serialize(new { Protocol, nonce, serverPin, machine, controller });

    public static string Sign(X509Certificate2 certificate, string challenge)
    {
        using var key = certificate.GetECDsaPrivateKey() ?? throw new CryptographicException("Missing teacher key");
        return Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(challenge), HashAlgorithmName.SHA256));
    }

    public static Controller Authenticate(string trustRoot, NetRequest auth, string challenge)
    {
        if (auth.Protocol != Protocol || auth.ControllerId.Length != 64 || !auth.ControllerId.All(Uri.IsHexDigit))
            throw new UnauthorizedAccessException("Version or identity rejected");
        foreach (var role in Enum.GetValues<ControllerRole>())
        {
            var path = Path.Combine(trustRoot, role.ToString(), auth.ControllerId + ".cer");
            if (!File.Exists(path)) continue;
            using var cert = new X509Certificate2(File.ReadAllBytes(path));
            if (DeviceIdentity.Fingerprint(cert) != auth.ControllerId ||
                DateTime.UtcNow < cert.NotBefore.ToUniversalTime() || DateTime.UtcNow >= cert.NotAfter.ToUniversalTime())
                throw new UnauthorizedAccessException("Certificate expired or mismatched");
            using var key = cert.GetECDsaPublicKey() ?? throw new UnauthorizedAccessException();
            if (!key.VerifyData(Encoding.UTF8.GetBytes(challenge), Convert.FromBase64String(auth.Signature), HashAlgorithmName.SHA256))
                throw new UnauthorizedAccessException("Signature rejected");
            return new Controller(auth.ControllerId, cert.GetNameInfo(X509NameType.SimpleName, false), role);
        }
        throw new UnauthorizedAccessException("Enroll teacher.cer on the student computer");
    }
}

public sealed class SignedAudit(string directory)
{
    private readonly object gate = new();

    public void Write(X509Certificate2 signer, Controller controller, NetRequest request, string outcome)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            time = DateTimeOffset.UtcNow, actor = controller.Id, actorName = controller.Name,
            role = controller.Role.ToString(), request.OperationId, request.TargetId,
            command = request.Command.ToString(), outcome
        });
        using var rsa = signer.GetRSAPrivateKey() ?? throw new CryptographicException("Agent signing key missing");
        var signature = rsa.SignData(body, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        lock (gate)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, DateTime.UtcNow.ToString("yyyy-MM-dd") + ".jsonl");
            using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
            JsonSerializer.Serialize(file, new { body, signature, signer = DeviceIdentity.Fingerprint(signer) });
            file.WriteByte(10);
            file.Flush(true);
        }
    }
}
