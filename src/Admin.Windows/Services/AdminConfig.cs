using System.IO;
using ClassroomGuard.Core.Security;
using System.Text.Json;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassroomGuard.Admin.Services;

/// <summary>Admin-side config, stored in %AppData%\ClassroomGuard on the teacher PC.</summary>
public sealed class AdminConfig
{
    public Dictionary<string,string> DevicePins { get; set; } = new();
    public string ClassroomKeyBase64 { get; set; } = "";
    public int LeaseSeconds { get; set; } = 90;
    public int AnnouncePort { get; set; } = AppPaths.DefaultAnnouncePort;
    public string TelegramBotToken { get; set; } = "";
    public string TelegramChatId { get; set; } = "";

    private static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClassroomGuard");
    private static string File_ => Path.Combine(Dir, "admin.json");

    public static AdminConfig Load()
    {
        var config = new AdminConfig();
        try
        {
            if (File.Exists(File_))
                {
                    var c=JsonSerializer.Deserialize<AdminConfig>(File.ReadAllText(File_))??new();
                    c.DevicePins??=new();c.ClassroomKeyBase64??="";c.TelegramBotToken??="";c.TelegramChatId??="";
                    c.DevicePins=c.DevicePins.Where(x=>!string.IsNullOrWhiteSpace(x.Key)&&x.Value is not null&&x.Value.Length==64&&x.Value.All(Uri.IsHexDigit)).ToDictionary(x=>x.Key,x=>x.Value);
                    if(c.AnnouncePort is <1024 or >65535)c.AnnouncePort=AppPaths.DefaultAnnouncePort;
                    config = c;
                }
        }
        catch { /* ignore */ }
        var priorKey = config.ClassroomKeyBase64;
        var priorToken = config.TelegramBotToken;
        config.ClassroomKeyBase64 = ProtectedStorage.Reveal(priorKey);
        config.TelegramBotToken = ProtectedStorage.Reveal(priorToken);
        if ((priorKey.Length > 0 && priorKey == config.ClassroomKeyBase64) ||
            (priorToken.Length > 0 && priorToken == config.TelegramBotToken)) config.Save();
        var machineKeyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ClassroomGuardTeacher", "classroom.key");
        try
        {
            if (File.Exists(machineKeyPath))
            {
                var key = ProtectedStorage.ReadMachineKey(machineKeyPath,false);
                if (Convert.FromBase64String(key).Length == 32) config.ClassroomKeyBase64 = key;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException) { }
        return config;
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        var disk=(AdminConfig)MemberwiseClone();
        disk.ClassroomKeyBase64=ProtectedStorage.Protect(ClassroomKeyBase64,false);
        disk.TelegramBotToken=ProtectedStorage.Protect(TelegramBotToken,false);
        new AtomicJsonStore<AdminConfig>(File_,()=>new(),NullLogger.Instance).Save(disk);
    }
}
