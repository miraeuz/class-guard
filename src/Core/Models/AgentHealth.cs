using ClassroomGuard.Core.Resources;
namespace ClassroomGuard.Core.Models;
public sealed record EnforcerHealth(string Name, bool Ok, string Detail);
public sealed record Announcement(string Id, string Teacher, string Text, DateTimeOffset Until);
public sealed class AgentHealth
{
    public List<ClassroomGuard.Core.Sessions.SessionNotice> Sessions { get; set; } = new();
    public FocusNotice? Focus {get;set;}
    public ExamProfile? WebExam {get;set;}
    public string? ExamSession {get;set;}
    public string? ExamHost {get;set;}
    public DateTimeOffset? ExamDisplayed {get;set;}
    public List<string> ExamEvents {get;set;}=new();
    public LinkReceipt? LastLink {get;set;}
    public Announcement? Notice { get; set; }
    public string? LessonId { get; set; }
    public string? LessonTitle { get; set; }
    public string? LessonGroup { get; set; }
    public bool HelpRequested { get; set; }
    public DateTimeOffset? HelpRequestedAt { get; set; }
    public int PendingReports {get;set;}
    public int PausedTests { get; set; }
    public string ScreenLockToken { get; set; } = "";
    public bool ScreenCoverConfirmed { get; set; }
    public DateTimeOffset? ScreenCoverReportedAt { get; set; }
    public double ScreenCoverAgeSeconds { get; set; } = 8;
    public int ScreenMonitorCount { get; set; }
    public bool ScreenLocked { get; set; }
    public bool StudentMode { get; set; }
    public DateTimeOffset? UnlockUntil { get; set; }
    public DateTimeOffset CheckedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<EnforcerHealth> Controls { get; set; } = new();
    public bool Healthy => Controls.All(x=>x.Ok);
    public string Summary => !Healthy ? "Himoya qisman ishlayapti — o‘qituvchiga ayting" : StudentMode ? "O‘quv rejimi faol (cheklangan himoya)" : "Vaqtinchalik o‘qituvchi rejimi";
}
