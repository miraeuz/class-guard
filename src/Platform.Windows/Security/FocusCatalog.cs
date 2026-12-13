using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ClassroomGuard.Core.Resources;

namespace ClassroomGuard.Core.Security;

/// <summary>Only locally installed, signed profiles. A remote party supplies an enum, never a path or arguments.</summary>
public static class FocusCatalog
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct FileInfo
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string File;
        public IntPtr Handle,Subject;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Trust
    {
        public uint Size;
        public IntPtr Policy,Client;
        public uint UI,Revocation,Choice;
        public IntPtr File;
        public uint Action;
        public IntPtr State,Url;
        public uint Flags,Context;
        public IntPtr Settings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    private static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref Trust data);

    private static bool ValidSignature(string path)
    {
        var file=new FileInfo { Size=(uint)Marshal.SizeOf<FileInfo>(),File=path };
        var pointer=Marshal.AllocHGlobal((int)file.Size);
        Marshal.StructureToPtr(file,pointer,false);
        try
        {
            var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var data=new Trust { Size=(uint)Marshal.SizeOf<Trust>(),UI=2,Choice=1,File=pointer,Flags=0x1000 };
            return WinVerifyTrust(new IntPtr(-1),ref action,ref data)==0;
        }
        finally {Marshal.DestroyStructure<FileInfo>(pointer);Marshal.FreeHGlobal(pointer);}
    }

    public static (string Path,string Hash)? Verify(FocusApp app)
    {
        var relative=app switch
        {
            FocusApp.Word=>@"Microsoft Office\root\Office16\WINWORD.EXE",
            FocusApp.Excel=>@"Microsoft Office\root\Office16\EXCEL.EXE",
            FocusApp.PowerPoint=>@"Microsoft Office\root\Office16\POWERPNT.EXE",
            FocusApp.VSCode=>@"Microsoft VS Code\Code.exe",
            _=>""
        };
        if(relative.Length==0)return null;
        foreach(var folder in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
        {
            var root=Environment.GetFolderPath(folder);
            if(!Path.IsPathFullyQualified(root))continue;
            var path=Path.Combine(root,relative);
            if(!File.Exists(path))continue;
            using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!ValidSignature(path))continue;
            using var certificate=new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
            if(certificate.GetNameInfo(X509NameType.SimpleName,false)!="Microsoft Corporation")continue;
            return (path,Convert.ToHexString(SHA256.HashData(file)));
        }
        return null;
    }
}
