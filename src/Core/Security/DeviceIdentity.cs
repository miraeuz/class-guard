using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
namespace ClassroomGuard.Core.Security;
public sealed class DeviceEnrollment
{
    public string MachineId {get;set;}="";
    public string Name {get;set;}="";
    public string CertificateSha256 {get;set;}="";
}
public static class DeviceIdentity
{
    public static string Fingerprint(X509Certificate certificate)=>Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
    public static string ProofInput(string fingerprint) => "agent-cert:" + fingerprint.ToUpperInvariant();
}
