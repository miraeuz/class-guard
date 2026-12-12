using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace ClassroomGuard.Core.Security;

/// <summary>The classroom passphrase matches the existing Windows KDF.
/// The private signing identity uses an independent personal passphrase.</summary>
public static class OperatorProfile
{
    public static ClassroomKey Classroom(string password)
    {
        if(password.Length<8)throw new ArgumentException("Sinf paroli kamida 8 belgidan iborat bo‘lsin.");
        byte[] key=Rfc2898DeriveBytes.Pbkdf2(password,"ClassroomGuard/classroom-key/v1"u8,600000,HashAlgorithmName.SHA256,32);
        try{return ClassroomKey.FromBase64(Convert.ToBase64String(key));}
        finally{CryptographicOperations.ZeroMemory(key);}
    }

    public static X509Certificate2 Open(string path,string password)
    {
        if(password.Length<12)throw new ArgumentException("Shaxsiy parol kamida 12 belgidan iborat bo‘lsin.");
        if(!OperatingSystem.IsWindows())
        {
            var permission=UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute;
            Directory.CreateDirectory(path,permission);
            if((File.GetUnixFileMode(path)&~permission)!=0)throw new IOException("Profil papkasini faqat o‘zingiz o‘qiy olishingiz kerak (700).");
        }
        return ControllerIdentity.Open(path,bytes=>Crypt(bytes,password,false),bytes=>Crypt(bytes,password,true));
    }

    private static byte[] Crypt(byte[] source,string password,bool decrypt)
    {
        if(decrypt && source.Length<=44)throw new CryptographicException("Invalid controller profile");
        var result=new byte[decrypt?source.Length-44:source.Length+44];
        var envelope=decrypt?source:result;
        if(!decrypt)RandomNumberGenerator.Fill(envelope.AsSpan(0,28));
        var salt=envelope.AsSpan(0,16);
        var nonce=envelope.AsSpan(16,12);
        var tag=envelope.AsSpan(28,16);
        var data=envelope.AsSpan(44);
        var key=Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);
        try
        {
            using var cipher=new AesGcm(key,16);
            if(decrypt)cipher.Decrypt(nonce,data,tag,result,"ClassroomGuard/identity/1"u8);
            else cipher.Encrypt(nonce,source,data,tag,"ClassroomGuard/identity/1"u8);
            return result;
        }
        finally{CryptographicOperations.ZeroMemory(key);}
    }
}
