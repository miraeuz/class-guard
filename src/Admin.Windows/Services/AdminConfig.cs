using System.IO;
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
        var machineKeyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ClassroomGuardTeacher", "classroom.key");
        try
        {
            if (File.Exists(machineKeyPath))
            {
                var key = File.ReadAllText(machineKeyPath).Trim();
                if (Convert.FromBase64String(key).Length == 32) config.ClassroomKeyBase64 = key;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException) { }
        return config;
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        new AtomicJsonStore<AdminConfig>(File_,()=>new(),NullLogger.Instance).Save(this);
    }
}
