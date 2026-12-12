using ClassroomGuard.Core.Resources;
using System.Runtime.InteropServices;
using ClassroomGuard.Agent.Net;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Enforcement;
using ClassroomGuard.Core.Ipc;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Persistence;
using ClassroomGuard.Core.Security;
using ClassroomGuard.Core.Sessions;
using Microsoft.Extensions.Logging;
namespace ClassroomGuard.Agent;
public sealed class Worker : BackgroundService
{
    private readonly ILogger<Worker> _log;
    private readonly AgentConfig _config;
    private readonly SessionCoordinator _sessions;
    private readonly PolicyStore _store;
    private readonly ScreenLockStore _screenLock;
    private readonly LessonStore _lessons;
    private readonly LinkQueue _links;
    private readonly Dictionary<string,(int Session,string Sid)> _claims=new();
    private FocusNotice? _focus;
    private ExamProfile? _exam;
    private string? _examHost;
    private DateTimeOffset? _examDisplayed;
    private readonly List<string> _events=new();
    private Announcement? _notice;
    private DateTimeOffset? _helpAt;
    private int _helpSession=-1;
    private string _helpUser="";
    private readonly Dictionary<string,DateTimeOffset> _helpCooldown=new();
    private readonly ScreenCoverTracker _screenCover=new();
    private readonly CredentialStore _credentials;
    private readonly TelegramNotifier _telegram;
    private readonly InstallInterceptor _installer;
    private readonly EnforcementCoordinator _coordinator;
    private readonly AttemptStore _attempts;
    private readonly ClassroomKey _key;
    private readonly object _gate=new();
    private readonly Dictionary<string,RateLimiter> _throttles=new();
    private readonly Dictionary<string,DateTimeOffset> _usedCodes=new();
    private EnforcementState _baseline;
    private AgentHealth _health=new();
    private DateTimeOffset? _unlockUntil;
    private int _leaseSession=-1;
    private string _leaseUser="";
    private DateTimeOffset? _preparedUntil;
    [DllImport("Wtsapi32.dll",CharSet=CharSet.Unicode)]private static extern bool WTSQuerySessionInformation(IntPtr server,int session,int info,out IntPtr buffer,out int bytes);
    [DllImport("Wtsapi32.dll")]private static extern void WTSFreeMemory(IntPtr pointer);
    [DllImport("kernel32.dll")]private static extern uint WTSGetActiveConsoleSessionId();
    private static string SessionUser(int id)
    {
        if(id<0 || !WTSQuerySessionInformation(IntPtr.Zero,id,5,out var p,out _))return "";
        try{return Marshal.PtrToStringUni(p)??"";}finally{WTSFreeMemory(p);}
    }
    public Worker(ILogger<Worker> log)
    {
        _log=log;_config=AgentConfig.Load(log);
        if(_config.CommandPort is <1024 or >65535 || _config.AnnouncePort is <1024 or >65535)throw new InvalidDataException("Invalid configured port.");
        _lessons=new(Path.Combine(AppPaths.DataDir,"lesson.json"),log);
        _screenLock=new(Path.Combine(AppPaths.DataDir,"screen-lock.json"),log);
        _store=new(AppPaths.StateFile,log);_baseline=_store.Load();
        _credentials=new(AppPaths.UsersFile,AppPaths.BootstrapFile,log);
        _key=ClassroomKey.FromBase64(ProtectedStorage.ReadMachineKey(AppPaths.ClassroomKeyFile,true));
        _telegram=new(log,()=>_config.TelegramBotToken,()=>_config.TelegramChatId);
        _installer=new(log,new InstallCodeStore(),_telegram,()=>_config.StudentUserSids);
        _coordinator=new(log,()=>_config.EnableSrpEnforcement,new IEnforcer[]{new HostsEnforcer(log),new SrpInstallEnforcer(log,()=>_config.EnableSrpEnforcement),new DownloadEnforcer(log),_installer,new AppAllowListEnforcer(log,()=>_config.StudentUserSids,_installer.IsApproved)});
        _attempts=new(log);
        _links=new(Path.Combine(AppPaths.DataDir,"link-receipts.json"),log);
        _sessions=new SessionCoordinator(Path.Combine(AppPaths.DataDir,"sessions.json"),log,RestoreLease);
        // Ownerless temporary state from earlier versions is unsafe after a restart.
        if (_screenLock.Locked) _screenLock.Set(false);
        if (_lessons.Active is { } lesson) _lessons.End(lesson.Id);
        if (_attempts.PausedCount > 0) _attempts.SetPaused(false,"startup recovery");
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _credentials.EnsureBootstrapUser();
        lock(_gate)Reconcile();
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var ct=linked.Token;
        var tasks=new[]{new ControlPipeServer(_log,HandleLocal).RunAsync(ct),new TlsCommandServer(_log,_config.CommandPort,_key,HandleNet,MachineIdentity.MachineId,Path.Combine(AppPaths.DataDir,"controllers")).RunAsync(WindowsDeviceCertificate.LoadOrCreate,ct),new UdpAnnouncer(_log,_config.AnnouncePort,_config.CommandPort,()=>Effective().StudentModeActive).RunAsync(ct),SuperviseAsync(ct),DeliveryAsync(ct)};
        var first=await Task.WhenAny(tasks);
        if(!stoppingToken.IsCancellationRequested)Environment.ExitCode=1;
        linked.Cancel();
        try{await Task.WhenAll(tasks);}catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){return;}
        if(!stoppingToken.IsCancellationRequested){Environment.ExitCode=1;throw new IOException("Agent subsystem stopped unexpectedly.");}
    }
    private async Task SuperviseAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5),ct);
            lock(_gate){_sessions.Expire();Reconcile();}
        }
    }
    private async Task DeliveryAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5),ct);
            try{await _attempts.DeliverAsync(_telegram,ct);}catch(Exception ex)when(!ct.IsCancellationRequested){_log.LogError(ex,"Result delivery/storage failure");}
        }
    }
    private EnforcementState Effective()
    {
        lock(_gate)
        {
            if(_unlockUntil is {} until && (until<=DateTimeOffset.UtcNow || (_leaseSession>=0 && SessionUser(_leaseSession)!=_leaseUser)))_unlockUntil=null;
            var s=(_lessons.Active?.Policy??_baseline).Clone();s.StudentModeActive=!(_unlockUntil>DateTimeOffset.UtcNow || _preparedUntil>DateTimeOffset.UtcNow);return s;
        }
    }
    private void RestoreLease(Lease lease)
    {
        switch (lease.Kind)
        {
            case "Focus": _focus=null;break;
            case "Exam": _exam=null;_examHost=null;_examDisplayed=null;break;
            case "Screen":
                _screenLock.Set(false);
                _screenCover.Reset();
                break;
            case "Lesson":
                if (_lessons.Active?.Id == lease.Id) _lessons.End(lease.Id);
                break;
            case "Pause": _attempts.SetPaused(false,"session release"); break;
            case "Permit": _unlockUntil=null; break;
        }
    }

    private void Reconcile()
    {
        _health=_coordinator.ApplyStudentModeOrRelease(Effective());_health.UnlockUntil=_unlockUntil;_health.ScreenLocked=_screenLock.Locked;
    }
    private void Unlock(int session)
    {
        _leaseSession=session>=0?session:unchecked((int)WTSGetActiveConsoleSessionId());
        _leaseUser=SessionUser(_leaseSession);_unlockUntil=DateTimeOffset.UtcNow.AddMinutes(30);_preparedUntil=null;
    }
    private bool Authorized(NetRequest r,bool management,LocalCaller? caller,out string why)
    {
        why="";if(management || caller?.Administrator==true)return true;
        var identity=caller?.Sid??"unknown";
        if(!_throttles.TryGetValue(identity,out var limiter))_throttles[identity]=limiter=new(8,TimeSpan.FromMinutes(1));
        if(limiter.IsBlocked()){why="Too many attempts. Retry after one minute, or use the elevated recovery tool.";return false;}
        foreach(var c in _usedCodes.Where(x=>x.Value<DateTimeOffset.UtcNow).Select(x=>x.Key).ToList())_usedCodes.Remove(c);
        if(!string.IsNullOrWhiteSpace(r.Code) && !_usedCodes.ContainsKey(r.Code.Trim()) && Totp.Verify(_key.TotpSeed(MachineIdentity.MachineId),r.Code))
        {_usedCodes[r.Code.Trim()]=DateTimeOffset.UtcNow.AddMinutes(2);limiter.RecordSuccess();return true;}
        if(!string.IsNullOrEmpty(r.Username) && !string.IsNullOrEmpty(r.Password) && r.Password.Length<=256 && _credentials.Verify(r.Username,r.Password,out var change))
        {
            if(change){why="Change bootstrap password first. New password must contain at least 12 characters.";return false;}
            limiter.RecordSuccess();return true;
        }
        limiter.RecordFailure();why="Invalid credentials or expired/used code.";return false;
    }
    private NetResponse Apply(NetRequest r,bool management,LocalCaller? caller=null)
    {
        lock(_gate)
        {
            if(r.Command==NetCommand.GetStatus)return Status();
            if(r.Command==NetCommand.Ping)return NetResponse.Success("pong");
            if(!Authorized(r,management,caller,out var why))return NetResponse.Fail(why);
            var owner = r.Actor?.Id ?? caller?.Sid ?? throw new UnauthorizedAccessException();
            var name = r.Actor?.Name ?? caller?.Sid ?? "O‘qituvchi";
            Lease NewLease(string kind, int minutes=0) => new(kind,owner,name,r.OperationId,
                DateTimeOffset.UtcNow.AddMinutes(minutes==0?r.DurationMinutes:minutes),r.LeaseSeconds);
            _sessions.Expire();
            if ((_exam!=null || _focus!=null) && r.Command is NetCommand.BeginLesson or NetCommand.SetState or NetCommand.DisableStudent)
                return NetResponse.Fail("Avval imtihon yoki ilova sessiyasini tugating.");
            switch(r.Command)
            {
                case NetCommand.StartFocus:
                    if(r.Focus is not {} app || !Enum.IsDefined(app) || _exam!=null || _lessons.Active!=null ||
                        Effective().AppAllowListEnabled || _screenLock.Locked || FocusCatalog.Verify(app) is not {} valid)
                        return NetResponse.Fail("Unsupported · imzolangan ilova topilmadi yoki boshqa cheklov faol.");
                    _sessions.Start(NewLease("Focus"),()=>_focus=new(app,valid.Hash,r.OperationId));
                    var focus=Status();
                    focus.Message="Qisman · ilova tavsiyasi saqlandi, boshqa dasturlar bloklanmagan.";
                    return focus;
                case NetCommand.OpenLink:
                    if(_focus!=null || r.Link==null || !ResourcePolicy.Allowed(r.Link,Effective(),_exam) || _screenLock.Locked)
                        return NetResponse.Fail("Havola joriy cheklovlarga mos kelmaydi.");
                    var receipt=_links.Enqueue(r.OperationId,name,r.Link);
                    var sent=Status();
                    sent.Ok=receipt.Status is "Queued" or "Launched" or "Fallback";
                    sent.Message=receipt.Status;
                    return sent;
                case NetCommand.StartWebExam:
                    if(_focus!=null || r.Exam==null || _lessons.Active!=null || _screenLock.Locked || Effective().AppAllowListEnabled || Effective().SiteMode!=SiteBlockingMode.Off)
                        return NetResponse.Fail("Avval faol dars yoki qarama-qarshi cheklovni yakunlang.");
                    r.Exam.Validate();
                    _sessions.Start(NewLease("Exam"),()=>{ _exam=r.Exam;_events.Clear(); });
                    var examStatus=Status();
                    examStatus.Message="Qisman · faqat imtihon oynasi. Oyna tasdig‘i kutilmoqda.";
                    return examStatus;
                case NetCommand.Announce:
                    if (string.IsNullOrWhiteSpace(r.Announcement) || r.Announcement.Length>280 || r.Announcement.Any(char.IsControl))
                        return NetResponse.Fail("1–280 belgidan iborat xabar kiriting.");
                    _notice=new(r.OperationId,name,r.Announcement.Trim(),DateTimeOffset.UtcNow.AddMinutes(1));
                    var notice=Status();
                    notice.Message="Xizmat qabul qildi. O‘qilganligi tasdiqlanmagan.";
                    return notice;
                case NetCommand.StopOwned:
                    var count = _sessions.StopOwned(owner,r.Renew);
                    Reconcile();
                    var stopped = Status();
                    stopped.Ok = count > 0 && _health.Healthy;
                    stopped.Message = count == 0 ? "Sessiya o‘zgargan. Yangilang." :
                        stopped.Ok ? "Xizmat cheklovni olib tashladi." : "Tiklash tasdiqlanmadi.";
                    return stopped;
                case NetCommand.Heartbeat:
                    _sessions.Heartbeat(owner,r.Renew);
                    return NetResponse.Success();
                case NetCommand.FetchReport:
                    if(!management)return NetResponse.Fail("Management only.");
                    return new(){Ok=true,Report=_attempts.FetchReport(MachineIdentity.MachineId,MachineIdentity.Name)};
                case NetCommand.ConfirmReport:
                    if(!management)return NetResponse.Fail("Management only.");
                    _attempts.ConfirmReport(r.ReportId);
                    return NetResponse.Success();
                case NetCommand.BeginLesson:
                    if (r.Lesson == null || r.OperationId != r.Lesson.Id) return NetResponse.Fail("Lesson ID required.");
                    _sessions.Start(NewLease("Lesson"), () =>
                    {
                        _lessons.Begin(r.Lesson);
                        Reconcile();
                        if (!_health.Healthy) throw new InvalidOperationException("Partial apply. Restoring baseline.");
                    });
                    break;
                case NetCommand.EndLesson:
                    var ending=_lessons.Active;
                    _sessions.Stop("Lesson",owner,r.LessonId??"");
                    Reconcile();
                    var ended=Status();ended.Ok=_health.Healthy;ended.Message="Lesson ended; baseline restored. Screen lock and exam pause unchanged.";
                    if(ending is not null)ended.LessonSummary=_attempts.Summarize(ending);
                    return ended;
                case NetCommand.AcknowledgeHelp:
                    _helpAt=null;return Status();
                case NetCommand.PauseTests:
                case NetCommand.ResumeTests:
                    var affected=_attempts.PausedCount;
                    if (r.Command==NetCommand.PauseTests)
                        _sessions.Start(NewLease("Pause"),()=>affected=_attempts.SetPaused(true,name));
                    else _sessions.Stop("Pause",owner);
                    var timing=Status();timing.Message=$"{affected} active attempts changed; future attempts unaffected.";return timing;
                case NetCommand.LockScreen:
                case NetCommand.UnlockScreen:
                    if(r.Command==NetCommand.LockScreen)
                        _sessions.Start(NewLease("Screen"),()=>{_screenLock.Set(true);_screenCover.Reset();});
                    else _sessions.Stop("Screen",owner);
                    _health.ScreenLocked=_screenLock.Locked;
                    var lockedResponse=Status();
                    lockedResponse.Message=_screenLock.Locked?"Screen lock saved; awaiting student shell display.":"Screen lock released; app restrictions unchanged.";
                    return lockedResponse;
                case NetCommand.EnableStudent:_sessions.Stop("Permit",owner);_preparedUntil=null;break;
                case NetCommand.DisableStudent:_sessions.Start(NewLease("Permit",30),()=>Unlock(caller?.SessionId??-1));break;
                case NetCommand.SetState:
                    if(_lessons.Active is not null)return NetResponse.Fail("End the active lesson before replacing the baseline.");
                    if(r.State is null)return NetResponse.Fail("No policy supplied.");
                    PolicyValidator.Validate(r.State);
                    var candidate=r.State.Clone();_store.Save(candidate);_baseline=candidate;break;
                case NetCommand.Uninstall:
                    var restored=_coordinator.RevertAll();_health=restored;
                    if(!restored.Healthy)return new(){Ok=false,Message="Recovery incomplete. Keep files and backup; inspect control errors.",Health=restored};
                    _screenLock.Set(false);_health.ScreenLocked=false;
                    _preparedUntil=DateTimeOffset.UtcNow.AddMinutes(5);
                    return new(){Ok=true,Message="Restrictions restored. Stop/remove service within 5 minutes; a restart resumes protection.",Health=restored};
                default:return NetResponse.Fail("Unsupported command.");
            }
            Reconcile();var response=Status();response.Ok=_health.Healthy;response.Message=_health.Healthy?"Xizmat qabul qildi. Ilova filtri faqat ziddiyatlarni aniqlaydi.":"Qisman bajarildi. Qurilma holatini tekshiring.";return response;
        }
    }
    private NetResponse Status()
    {
        if (_notice?.Until<=DateTimeOffset.UtcNow) _notice=null;
        _health.Notice=_notice;
        _health.Focus=_focus;
        _health.WebExam=_exam;
        _health.ExamSession=_sessions.Find("Exam")?.Id;
        _health.ExamHost=_examHost;
        _health.ExamDisplayed=_examDisplayed;
        _health.ExamEvents=_events.ToList();
        _health.LastLink=_links.Last;
        _health.Sessions=_sessions.Notices();
        _health.LessonId=_lessons.Active?.Id;_health.LessonTitle=_lessons.Active?.Title;_health.LessonGroup=_lessons.Active?.Group;
        _health.PendingReports=_attempts.PendingReports;
        _health.PausedTests=_attempts.PausedCount;
        var activeSession=unchecked((int)WTSGetActiveConsoleSessionId());
        _health.HelpRequested=_helpAt is not null && _helpSession==activeSession && SessionUser(activeSession)==_helpUser;
        _health.HelpRequestedAt=_health.HelpRequested?_helpAt:null;
        _health.ScreenLockToken=_screenCover.Token;
        _health.ScreenCoverConfirmed=_screenLock.Locked && _screenCover.IsFresh(unchecked((int)WTSGetActiveConsoleSessionId()),DateTimeOffset.UtcNow);
        _health.ScreenCoverReportedAt=_screenCover.ReportedAt;
        _health.ScreenCoverAgeSeconds=_screenCover.ReportedAt is {} reported?Math.Max(0,(DateTimeOffset.UtcNow-reported).TotalSeconds):8;
        _health.ScreenMonitorCount=_health.ScreenCoverConfirmed?_screenCover.MonitorCount:0;
        return new(){Ok=true,Message=_health.Summary,State=Effective(),Health=_health,Machine=new(){MachineId=MachineIdentity.MachineId,Name=MachineIdentity.Name,Ip=MachineIdentity.LocalIPv4(),Port=_config.CommandPort,StudentMode=Effective().StudentModeActive,Version=MachineIdentity.Version,LastSeen=DateTimeOffset.UtcNow}};
    }
    private ControlResponse HandleLocal(ControlRequest r,LocalCaller caller)
    {
        lock(_gate)
        {
            if(r.Action is ControlAction.ClaimLink or ControlAction.CompleteLink or ControlAction.ExamEvent)
            {
                if(!_config.StudentUserSids.Contains(caller.Sid) || caller.SessionId!=unchecked((int)WTSGetActiveConsoleSessionId()))
                    return ControlResponse.Fail("Active enrolled session required.");
                _sessions.Expire();
                if(r.Action==ControlAction.ExamEvent)
                {
                    if(_exam==null || _sessions.Find("Exam")?.Id!=r.ReceiptId)return ControlResponse.Fail("Exam ended.");
                    var host=r.Message??"";
                    if(host.Length>253 || host.Any(c=>!(char.IsAsciiLetterOrDigit(c)||c=='.'||c=='-')))return ControlResponse.Fail("Invalid host.");
                    if(r.ScreenCovered){_examHost=host;_examDisplayed=DateTimeOffset.UtcNow;}
                    else { _events.Add($"{DateTimeOffset.UtcNow:O} · {host}"); if(_events.Count>100)_events.RemoveAt(0); }
                    return ControlResponse.Success();
                }
                if(r.Action==ControlAction.ClaimLink)
                {
                    var next=_links.Claim(link=>_focus==null && !_screenLock.Locked && ResourcePolicy.Allowed(link,Effective(),_exam));
                    if(next!=null)_claims[next.Id]=(caller.SessionId,caller.Sid);
                    return new(){Ok=true,Link=next};
                }
                if(r.ReceiptId is not {} id || !_claims.TryGetValue(id,out var expected) || expected!=(caller.SessionId,caller.Sid) ||
                    !_links.Complete(id,r.Message??""))return ControlResponse.Fail("Stale receipt.");
                _claims.Remove(id);
                return ControlResponse.Success();
            }
            if(r.Action is ControlAction.RaiseHand or ControlAction.LowerHand)
            {
                if((!_config.StudentUserSids.Contains(caller.Sid)&&!caller.Administrator)||caller.SessionId!=unchecked((int)WTSGetActiveConsoleSessionId()))return ControlResponse.Fail("Only the active enrolled console user may request help.");
                if(r.Action==ControlAction.LowerHand){_helpAt=null;return ControlResponse.Success();}
                if(_helpSession!=caller.SessionId || _helpUser!=SessionUser(caller.SessionId))_helpAt=null;
                if(_helpAt is null)
                {
                    if(_helpCooldown.TryGetValue(caller.Sid,out var last)&&DateTimeOffset.UtcNow-last<TimeSpan.FromSeconds(20))return ControlResponse.Fail("Please wait 20 seconds before raising your hand again.");
                    _helpAt=DateTimeOffset.UtcNow;_helpCooldown[caller.Sid]=_helpAt.Value;_helpSession=caller.SessionId;_helpUser=SessionUser(caller.SessionId);
                }
                return ControlResponse.Success("Help requested.");
            }
            if(r.Action==ControlAction.ReportScreenCover)
            {
                var expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"ClassroomGuard","StudentShell","ClassroomGuard.StudentShell.exe");
                if(!string.Equals(caller.ExecutablePath,expected,StringComparison.OrdinalIgnoreCase) || (!_config.StudentUserSids.Contains(caller.Sid) && !caller.Administrator))return ControlResponse.Fail("Only installed StudentShell may report screen coverage.");
                var ok=_screenLock.Locked && _screenCover.Report(r.ScreenLockToken,r.ScreenCovered,r.MonitorCount,caller.SessionId,unchecked((int)WTSGetActiveConsoleSessionId()),DateTimeOffset.UtcNow);
                return ok?ControlResponse.Success():ControlResponse.Fail("Stale lock generation or inactive session.");
            }
            if(r.Action==ControlAction.ChangePassword)
            {
                if(!_throttles.TryGetValue("password:"+caller.Sid,out var limit))_throttles["password:"+caller.Sid]=limit=new(8,TimeSpan.FromMinutes(1));
                if(!caller.Administrator && limit.IsBlocked())return ControlResponse.Fail("Try again in one minute.");
                var ok=!string.IsNullOrEmpty(r.Username) && !string.IsNullOrEmpty(r.Password) && !string.IsNullOrEmpty(r.NewPassword) && r.Password.Length<=256 && _credentials.ChangePassword(r.Username,r.Password,r.NewPassword);
                if(ok)limit.RecordSuccess();else limit.RecordFailure();
                return ok?ControlResponse.Success("Password changed."):ControlResponse.Fail("Current password required; new password must be 12–256 characters.");
            }
            if(r.Action==ControlAction.ReportTestResult)return ControlResponse.Fail("Free-form results disabled. Submit a service-owned attempt.");
            if(r.Action is ControlAction.StartTest or ControlAction.SaveAnswers or ControlAction.FinishTest or ControlAction.ResumeTest)
            {
                if(!_config.StudentUserSids.Contains(caller.Sid) && !caller.Administrator)return ControlResponse.Fail("Windows account not enrolled as a student.");
                AttemptView? view=r.Action switch
                {
                    ControlAction.StartTest=>_attempts.Start(caller.Sid,(_lessons.Active?.Policy??_baseline).Tests.FirstOrDefault(t=>t.Id==r.TestId)??throw new ArgumentException("Test not found."),r.StudentName),
                    ControlAction.ResumeTest=>_attempts.Resume(caller.Sid),
                    _=>_attempts.Update(caller.Sid,r.AttemptId??"",r.Answers,r.Action==ControlAction.FinishTest)
                };
                return new(){Ok=true,Attempt=view,Message="Saved by Agent."};
            }
            if(r.Action==ControlAction.ApproveInstall)
            {
                var(ok,msg)=_installer.ApproveByCode(r.Code??"");return ok?ControlResponse.Success(msg):ControlResponse.Fail(msg);
            }
            var command=r.Action switch{ControlAction.LockScreen=>NetCommand.LockScreen,ControlAction.UnlockScreen=>NetCommand.UnlockScreen,ControlAction.GetStatus=>NetCommand.GetStatus,ControlAction.EnableStudentMode=>NetCommand.EnableStudent,ControlAction.DisableStudentMode=>NetCommand.DisableStudent,ControlAction.SetState=>NetCommand.SetState,ControlAction.Uninstall=>NetCommand.Uninstall,_=>NetCommand.Hello};
            var response=Apply(new(){Command=command,Username=r.Username,Password=r.Password,Code=r.Code??(r.Password?.Length==6?r.Password:null),State=r.State},false,caller);
            // No answer keys or other privileged fields in student IPC status.
            return new(){Ok=response.Ok,Message=response.Message,State=response.State?.StudentView(),Health=response.Health};
        }
    }
    private NetResponse HandleNet(NetRequest r)
    {
        lock (_gate)
        {
            if (r.Actor is null || !r.Actor.MaySend(r.Command)) return NetResponse.Fail("Unauthorized");
            try
            {
                var response = Apply(r,true);
                response.ActiveIds = _sessions.Ids(r.Actor.Id);
                return response;
            }
            catch
            {
                Reconcile();
                throw;
            }
        }
    }
}
