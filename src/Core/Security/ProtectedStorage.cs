using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ClassroomGuard.Core.Security;

/// <summary>DPAPI user scope for controller profiles. Machine-scope files require the installer ACL.</summary>
public static class ProtectedStorage
{
    private const string Prefix = "dpapi-v1:";

    public static string Protect(string value, bool machine)
    {
        if (string.IsNullOrEmpty(value) || value.StartsWith(Prefix,StringComparison.Ordinal)) return value;
        return Prefix + Convert.ToBase64String(Transform(Encoding.UTF8.GetBytes(value), false, machine));
    }

    public static string Reveal(string value) => value.StartsWith(Prefix,StringComparison.Ordinal)
        ? Encoding.UTF8.GetString(Transform(Convert.FromBase64String(value[Prefix.Length..]),true,false))
        : value;

    public static byte[] ProtectUser(byte[] value) => Transform(value,false,false);
    public static byte[] RevealUser(byte[] value) => Transform(value,true,false);

    public static string ReadMachineKey(string path, bool migrate)
    {
        var raw = File.ReadAllText(path).Trim();
        var clear = Reveal(raw);
        if (Convert.FromBase64String(clear).Length != 32) throw new InvalidDataException("Invalid key");
        if (migrate && !raw.StartsWith(Prefix,StringComparison.Ordinal))
        {
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try { File.WriteAllText(temp, Protect(clear, true)); File.Move(temp, path, true); }
            finally { File.Delete(temp); }
        }
        return clear;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll",SetLastError=true)]
    private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("crypt32.dll",SetLastError=true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr data);

    private static byte[] Transform(byte[] bytes, bool decrypt, bool machine)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows DPAPI required");
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var input = new Blob { Size=bytes.Length, Data=pinned.AddrOfPinnedObject() };
        Blob result = default;
        try
        {
            var ok = decrypt
                ? CryptUnprotectData(ref input,0,0,0,0,1,out result)
                : CryptProtectData(ref input,0,0,0,0,machine ? 5 : 1,out result);
            if (!ok) throw new CryptographicException(Marshal.GetLastWin32Error());
            byte[] output = new byte[result.Size];
            Marshal.Copy(result.Data,output,0,result.Size);
            return output;
        }
        finally
        {
            if (result.Data != IntPtr.Zero) LocalFree(result.Data);
            pinned.Free();
        }
    }
}
