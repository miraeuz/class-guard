using ClassroomGuard.Core.Resources;
using ClassroomGuard.Core.Models;

namespace ClassroomGuard.Core.Ipc;

/// <summary>
/// Newline-delimited JSON messages exchanged over the local named pipe between
/// the Agent service and a local privileged client (the Phase-3 Student/Admin
/// shell; for now the ClassroomGuard.Ctl test tool).
///
/// Phase 2 will add the network TLS command channel for admin↔agent traffic;
/// this local pipe stays as the on-box control path.
/// </summary>
public enum ControlAction
{
    GetStatus,
    EnableStudentMode,   // requires teacher credentials or an elevated caller
    DisableStudentMode,  // requires teacher credential
    SetState,            // replace intended state (Phase-2 admin will use the TLS path)
    Uninstall,           // requires teacher credential; triggers full revert
    ChangePassword,
    ApproveInstall,      // redeem a Telegram-delivered one-time install code (no teacher auth needed locally — the code IS the auth)
    StartTest, SaveAnswers, FinishTest, ResumeTest,
    LockScreen = 12, UnlockScreen = 13, ReportScreenCover = 14, RaiseHand = 15, LowerHand = 16,
    ClaimLink=17, CompleteLink=18, ExamEvent=19,
    ReportTestResult = 11,    // student finished a test — Agent forwards summary to teacher Telegram
}

public sealed class ControlRequest
{
    public string? ReceiptId {get;set;}
    public string? ScreenLockToken { get; set; }
    public bool ScreenCovered { get; set; }
    public int MonitorCount { get; set; }
    public ControlAction Action { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? NewPassword { get; set; }
    public string? Code { get; set; }
    public EnforcementState? State { get; set; }
    /// <summary>Free-form payload (e.g. test result summary for ReportTestResult).</summary>
    public string? Message { get; set; }
    public string? StudentName {get;set;}
    public string? TestId { get; set; }
    public string? AttemptId { get; set; }
    public int[]? Answers { get; set; }
}

public sealed class ControlResponse
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
    public LinkTicket? Link {get;set;}
    public bool MustChangePassword { get; set; }
    public AgentHealth? Health { get; set; }
    public AttemptView? Attempt { get; set; }
    public EnforcementState? State { get; set; }

    public static ControlResponse Fail(string msg) => new() { Ok = false, Message = msg };
    public static ControlResponse Success(string msg = "OK") => new() { Ok = true, Message = msg };
}
