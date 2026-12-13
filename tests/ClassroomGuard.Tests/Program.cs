using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using ClassroomGuard.Agent;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Enforcement;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Persistence;
using ClassroomGuard.Core.Security;
using Microsoft.Extensions.Logging.Abstractions;
if(args is ["--linux-service-check",var phase,var work])return await LinuxServiceChecks.Run(phase,work);
var root=Path.Combine(Path.GetTempPath(),"cg-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
var log=NullLogger.Instance;int passed=0;
void Check(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);passed++;Console.WriteLine("PASS: "+name);}
bool Throws(Action action){try{action();return false;}catch{return true;}}
TestPackage Test()=>new(){Id="test",Title="Example",TimeLimitMinutes=5,Questions=new(){new(){Text="2+2?",Options=new(){"3","4"},CorrectIndex=1}}};
EnforcementState Policy(){var s=EnforcementState.FailClosedDefault();s.PolicyId=Guid.NewGuid().ToString("N");s.Tests.Add(Test());return s;}
try
{
    var clock=DateTimeOffset.UtcNow;
    var pausePath=Path.Combine(root,"pause-tests.json");var pauseStore=new AttemptStore(log,pausePath,()=>clock);
    var timed=pauseStore.Start("pupil",Test());clock=clock.AddSeconds(70);
    Check(pauseStore.SetPaused(true,"teacher")==1,"teacher pauses active attempt");
    var held=pauseStore.Resume("pupil")!;
    Check(held.Paused&&held.Deadline is null&&Math.Abs(held.RemainingSeconds!.Value-230)<.01,"pause stores exact remaining time");
    Check(pauseStore.SetPaused(true,"teacher")==0,"repeated pause does not grant extra time");
    Check(Throws(()=>pauseStore.Update("pupil",timed.Id,new[]{1},false)),"paused attempt rejects answer changes");
    Check(Throws(()=>pauseStore.Update("pupil",timed.Id,new[]{1},true)),"paused attempt rejects finish");
    clock=clock.AddHours(2);pauseStore=new AttemptStore(log,pausePath,()=>clock);
    Check(pauseStore.Resume("pupil")!.Paused,"pause survives restart and elapsed wall time");
    Check(pauseStore.SetPaused(false,"teacher")==1,"teacher resumes paused attempt");
    Check(Math.Abs((pauseStore.Resume("pupil")!.Deadline!.Value-clock).TotalSeconds-230)<.01,"resume restores remaining duration");
    Check(pauseStore.SetPaused(false,"teacher")==0,"repeated resume cannot extend deadline");
    var oldDisk=File.ReadAllText(pausePath);File.Delete(pausePath);Directory.CreateDirectory(pausePath);
    Check(Throws(()=>pauseStore.Update("pupil",timed.Id,new[]{1},false)),"injected disk failure rejects answer commit");
    Check(pauseStore.Resume("pupil")!.Answers[0]==-1,"failed answer commit leaves memory unchanged");
    Check(Throws(()=>pauseStore.SetPaused(true,"teacher"))&&!pauseStore.Resume("pupil")!.Paused,"failed pause write leaves timer running");
    Directory.Delete(pausePath);File.WriteAllText(pausePath,oldDisk);
    clock=clock.AddSeconds(231);
    Check(pauseStore.SetPaused(true,"teacher")==0&&pauseStore.Resume("pupil")!.Finished,"pause cannot resurrect an expired exam");
    var historyStored=JsonSerializer.Deserialize<List<StoredAttempt>>(File.ReadAllText(pausePath))!;
    Check(historyStored[0].TimingHistory.Count==2,"pause and resume timing events are durable");
    var lessonPath=Path.Combine(root,"lesson.json");var lessons=new LessonStore(lessonPath,log);
    var lesson=new LessonSession{Id=Guid.NewGuid().ToString("N"),Title="Python lesson",Group="IT-1",Policy=Policy()};
    lessons.Begin(lesson);var lessonPolicyId=lessons.Active!.Policy.PolicyId;
    lesson.Policy.Sites.Add("external.example");
    Check(lessons.Active.Policy.Sites.Count==0,"lesson stores an isolated policy snapshot");
    Check(new LessonStore(lessonPath,log).Active?.Id==lesson.Id,"lesson survives service restart");
    lessons.Begin(lesson);Check(lessons.Active.Policy.PolicyId==lessonPolicyId,"retry of same lesson is idempotent");
    Check(Throws(()=>lessons.End("other-session"))&&lessons.Active is not null,"stale lesson end cannot stop another lesson");
    Check(Throws(()=>lessons.Begin(new(){Id=Guid.NewGuid().ToString("N"),Title="Other",Policy=Policy()})),"active lesson cannot be silently replaced");
    var savedLesson=File.ReadAllText(lessonPath);File.Delete(lessonPath);Directory.CreateDirectory(lessonPath);
    Check(Throws(()=>lessons.End(lesson.Id))&&lessons.Active is not null,"failed lesson end write retains active lesson");
    Directory.Delete(lessonPath);File.WriteAllText(lessonPath,savedLesson);lessons.End(lesson.Id);
    Check(new LessonStore(lessonPath,log).Active is null,"lesson end persists");
    var auditPath=Path.Combine(root,"activity.json");var journal=new ActivityJournal(auditPath,log);var auditFake=new FakeClient();var audited=new AuditedAdminClient(auditFake,()=>journal);
    await audited.SendAsync(new(){MachineId="logged-device"},new(){Command=NetCommand.LockScreen});
    Check(journal.Read().Count==2&&journal.Read()[0].Result=="Requested"&&journal.Read()[1].Result=="Saved","activity records request and outcome");
    await audited.SendAsync(new(){MachineId="logged-device"},new(){Command=NetCommand.GetStatus});
    Check(journal.Read().Count==2,"routine status polling does not flood activity history");
    auditFake.Reject=true;await audited.SendAsync(new(){MachineId="logged-device"},new(){Command=NetCommand.UnlockScreen});
    Check(journal.Read().Last().Result=="Failed","failed command remains in activity history");
    var commandsBefore=auditFake.Commands;File.Delete(auditPath);Directory.CreateDirectory(auditPath);
    Check(!(await audited.SendAsync(new(){MachineId="logged-device"},new(){Command=NetCommand.LockScreen})).Ok&&auditFake.Commands==commandsBefore,"journal write failure prevents unrecorded command dispatch");
    Directory.Delete(auditPath);
    var targetTime=DateTimeOffset.UtcNow;
    var targetPc=new MachineInfo { MachineId="pc-a",Ip="192.168.1.2",Port=8787,Verified=true,LastSeen=targetTime,LastVerified=targetTime };
    var targetPins=new Dictionary<string,string>{{"pc-a","pin"}};
    Check(DashboardTargeting.CanTarget(targetPc,targetPins,targetTime),"fresh enrolled endpoint can receive selected action");
    Check(!DashboardTargeting.CanTarget(targetPc,new Dictionary<string,string>(),targetTime),"unenrolled endpoint excluded from selected action");
    targetPc.IdentityConflict=true;
    Check(!DashboardTargeting.CanTarget(targetPc,targetPins,targetTime),"identity conflict excluded even with cached verification");
    targetPc.IdentityConflict=false;
    Check(!DashboardTargeting.CanTarget(targetPc,targetPins,targetTime.AddSeconds(46)),"stale verification excludes selected target");
    var oldEndpoint=DashboardTargeting.EndpointKey(targetPc);targetPc.Ip="192.168.1.3";
    Check(oldEndpoint!=DashboardTargeting.EndpointKey(targetPc),"selection does not silently follow changed IP");
    targetPc.MachineId="replacement";
    Check(!DashboardTargeting.CanTarget(targetPc,targetPins,targetTime),"replacement identity does not inherit enrollment");
    var cover=new ScreenCoverTracker();var coverNow=DateTimeOffset.UtcNow;
    Check(!cover.IsFresh(1,coverNow),"screen confirmation absent before shell report");
    Check(!cover.Report("old",true,1,1,1,coverNow),"old screen token rejected");
    Check(!cover.Report(cover.Token,true,1,2,1,coverNow),"background session cannot confirm console screen");
    Check(!cover.Report(cover.Token,true,0,1,1,coverNow),"zero monitor confirmation rejected");
    Check(cover.Report(cover.Token,true,2,1,1,coverNow)&&cover.IsFresh(1,coverNow),"two-monitor current-generation report accepted");
    Check(!cover.IsFresh(1,coverNow.AddSeconds(9)),"screen report expires after lost heartbeat");
    Check(!cover.IsFresh(2,coverNow),"console switch invalidates screen confirmation");
    Check(!cover.IsFresh(1,coverNow.AddSeconds(-1)),"future screen report is not trusted");
    cover.Report(cover.Token,false,2,1,1,coverNow);
    Check(!cover.IsFresh(1,coverNow),"uncovered report removes confirmation");
    var previousToken=cover.Token;cover.Reset();
    Check(cover.Token!=previousToken&&!cover.Report(previousToken,true,1,1,1,coverNow),"new lock generation rejects replayed heartbeat");
    var screenPath=Path.Combine(root,"screen-lock.json");
    var screenStore=new ScreenLockStore(screenPath,log);
    Check(!screenStore.Locked,"first installation starts screen unlocked");
    screenStore.Set(true);
    Check(new ScreenLockStore(screenPath,log).Locked,"screen lock survives service reconstruction / reboot");
    screenStore.Set(true);
    Check(new ScreenLockStore(screenPath,log).Locked,"repeat lock is idempotent");
    screenStore.Set(false);
    Check(!new ScreenLockStore(screenPath,log).Locked,"explicit release persists");
    File.WriteAllText(screenPath,"invalid json");
    Check(new ScreenLockStore(screenPath,log).Locked,"corrupted lock state fails closed");
    File.WriteAllText(screenPath,"{}");
    Check(new ScreenLockStore(screenPath,log).Locked,"missing lock property fails closed");
    screenStore.Set(true);
    File.Delete(screenPath);Directory.CreateDirectory(screenPath);
    Check(Throws(()=>screenStore.Set(false)) && screenStore.Locked,"failed durable unlock does not change in-memory lock");
    Directory.Delete(screenPath);
    Check((int)NetCommand.Ping==7 && (int)NetCommand.LockScreen==8,"existing network command IDs preserved");
    Check((int)ClassroomGuard.Core.Ipc.ControlAction.ReportTestResult==11 && (int)ClassroomGuard.Core.Ipc.ControlAction.UnlockScreen==13,"existing IPC command IDs preserved");
    using(var discovery=new Discovery(0))
    {
        discovery.Start();
        for(var i=1;i<=10;i++)
        {
            using var sender=new UdpClient(new IPEndPoint(IPAddress.Parse("127.0.0."+i),0));
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new AnnouncePacket{MachineId="udp-clone",Name="UDP-PC-"+i,Port=43210});
            await sender.SendAsync(bytes,bytes.Length,new IPEndPoint(IPAddress.Loopback,discovery.BoundPort));
        }
        for(var i=0;i<100 && discovery.Machines.Count<10;i++)await Task.Delay(20);
        Check(discovery.Machines.Count==10,"UDP listener retains all ten simultaneous cloned-ID endpoints");
    }
    var catalog=new DiscoveryCatalog();var now=DateTimeOffset.UtcNow;
    for(var i=1;i<=10;i++)Check(catalog.Observe(new(){MachineId="cloned-windows-id",Name="PC-"+i,Port=43210},"192.168.1."+i,now),"discovery accepts endpoint "+i);
    var found=catalog.Snapshot(now);Check(found.Count==10,"ten cloned IDs remain ten visible endpoints");
    Check(found.All(m=>m.IdentityConflict),"duplicate live identities flagged before commands");
    catalog.Observe(new(){MachineId="cloned-windows-id",Name="PC-1",Port=43210},"192.168.1.1",now.AddSeconds(50));
    Check(catalog.Snapshot(now.AddSeconds(50)).Count==10,"offline endpoints stay visible");
    Check(catalog.Snapshot(now.AddSeconds(50)).All(m=>!m.IdentityConflict),"expired endpoints do not permanently block a moved IP");
    Check(!catalog.Observe(new(){MachineId="bad",Name=null!,Port=43210},"192.168.1.99",now),"malformed null announcement rejected");
    Check(!catalog.Observe(new(){MachineId="bad",Name="PC",Port=1},"192.168.1.99",now),"invalid announcement port rejected");
    catalog.Observe(new(){MachineId="repaired-id",Name="PC-1",Port=43210},"192.168.1.1",now.AddSeconds(51));
    Check(catalog.Snapshot(now.AddSeconds(51)).Count==10 && catalog.Snapshot(now.AddSeconds(51)).Any(m=>m.MachineId=="repaired-id"),"re-enrollment replaces the same endpoint without a ghost row");
    var independent=new DiscoveryCatalog();for(var i=1;i<=10;i++)independent.Observe(new(){MachineId="id"+i,Name="SAME-NAME",Port=43210},"192.168.2."+i,now);
    Check(independent.Snapshot(now).Count==10 && independent.Snapshot(now).All(m=>!m.IdentityConflict),"same computer names do not merge distinct identities");
    var rich=Policy();rich.Tests[0].ShowReviewAfterFinish=true;
    var richQ=rich.Tests[0].Questions[0];richQ.TextHtml="<p><b>2+2?</b></p>";richQ.Code="print(2+2)";richQ.Latex="2+2";richQ.Explanation="Four";
    PolicyValidator.Validate(rich);Check(rich.Clone().Tests[0].Questions[0].Code==richQ.Code,"rich fields survive policy cloning");
    Check(rich.StudentView().Tests[0].Questions.Count==0,"student policy hides explanations");
    var richAttempt=new StoredAttempt{Test=rich.Tests[0],Answers=new[]{1}};
    Check(richAttempt.View().Test.Questions[0].CorrectIndex==-1 && richAttempt.View().Test.Questions[0].Explanation=="","active rich attempts hide answers and explanations");
    richAttempt.Finished=true;Check(richAttempt.View().Test.Questions[0].CorrectIndex==1 && richAttempt.View().Test.Questions[0].Explanation=="Four","opt-in finished review includes explanation");
    richAttempt.Test.ShowReviewAfterFinish=false;Check(richAttempt.View().Test.Questions[0].CorrectIndex==-1,"review remains disabled by default");
    richQ.TextHtml=new string('a',12001);Check(Throws(()=>PolicyValidator.Validate(rich)),"oversized rich content rejected");
    var policy=Policy();PolicyValidator.Validate(policy);Check(true,"valid policy accepted");
    var invalid=policy.Clone();invalid.Tests[0].Questions[0].CorrectIndex=-1;Check(Throws(()=>PolicyValidator.Validate(invalid)),"negative correct index rejected");
    invalid=policy.Clone();invalid.Tests[0].Questions[0].Options=new(){"A","a"};Check(Throws(()=>PolicyValidator.Validate(invalid)),"duplicate options rejected");
    invalid=policy.Clone();invalid.Tests=null!;Check(Throws(()=>PolicyValidator.Validate(invalid)),"null tests rejected");
    invalid=policy.Clone();invalid.SiteMode=SiteBlockingMode.Whitelist;Check(Throws(()=>PolicyValidator.Validate(invalid)),"unsupported whitelist rejected");
    invalid=policy.Clone();invalid.Sites.Add("example.com\n127.0.0.1 other.example");Check(Throws(()=>PolicyValidator.Validate(invalid)),"hosts newline injection rejected");
    invalid=policy.Clone();invalid.StudentModeActive=false;Check(Throws(()=>PolicyValidator.Validate(invalid)),"unrestricted baseline rejected");
    Check(policy.StudentView().Tests[0].Questions.Count==0 && policy.StudentView().Tests[0].QuestionCount==policy.Tests[0].Questions.Count && policy.Tests[0].Questions[0].CorrectIndex==1,"student view hides key without mutating baseline");
    Check(!PolicyValidator.LibraryTargetAllowed("online","file:///C:/evil.exe"),"library file URI rejected for online item");
    Check(!PolicyValidator.LibraryTargetAllowed("online","https://user:password@example.com"),"credential-bearing URL rejected");
    Check(Throws(()=>ClassroomKey.FromBase64(Convert.ToBase64String(new byte[2]))),"weak classroom key rejected");
    Check(Totp.Generate(Encoding.ASCII.GetBytes("12345678901234567890"),DateTimeOffset.FromUnixTimeSeconds(59))=="287082","RFC TOTP vector (six digits)");
    var credentials=new CredentialStore(Path.Combine(root,"users.json"),Path.Combine(root,"bootstrap.txt"),log);credentials.EnsureBootstrapUser();
    var text=File.ReadAllText(Path.Combine(root,"bootstrap.txt"));var old=text.Split('\n').Single(x=>x.StartsWith("password: "))[10..].Trim();
    Check(!credentials.ChangePassword("teacher","wrong","NewPassword!123"),"password change requires current password");
    Check(credentials.ChangePassword("teacher",old,"NewPassword!123"),"bootstrap enrollment authenticated");
    Check(!File.Exists(Path.Combine(root,"bootstrap.txt")),"bootstrap secret deleted");
    Check(credentials.Verify("teacher","NewPassword!123",out var mustChange)&&!mustChange,"new credential usable");
    var path=Path.Combine(root,"policy.json");var store=new PolicyStore(path,log);store.Save(policy);
    File.WriteAllText(path,"{}");Check(store.Load().PolicyId==policy.PolicyId,"incomplete primary policy recovers known-good baseline");
    File.WriteAllText(path,JsonSerializer.Serialize(new EnforcementState{StudentModeActive=false}));Check(store.Load().StudentModeActive,"persisted teacher mode never resumes");
    var attemptsPath=Path.Combine(root,"attempts.json");var attempts=new AttemptStore(log,attemptsPath);var view=attempts.Start("student-a",Test());
    Check(view.Test.Questions[0].CorrectIndex==-1,"attempt response excludes keys");
    Check(Throws(()=>attempts.Update("student-b",view.Id,new[]{1},true)),"attempt bound to account SID");
    Check(Throws(()=>attempts.Update("student-a",view.Id,new[]{8},true)),"out-of-range submitted answer rejected");
    attempts.Update("student-a",view.Id,new[]{1},false);
    var resumed=new AttemptStore(log,attemptsPath).Resume("student-a");Check(resumed?.Answers[0]==1,"answers durable across service object restart");
    var done=attempts.Update("student-a",view.Id,new[]{1},true);Check(done.Finished&&done.Correct==1,"service computes score");
    Check(attempts.Update("student-a",view.Id,new[]{0},true).Correct==1,"finished attempt immutable and submit idempotent");
    var expiredPath=Path.Combine(root,"expired.json");File.WriteAllText(expiredPath,JsonSerializer.Serialize(new[]{new StoredAttempt{Id="expired",OwnerSid="student-a",Test=Test(),Answers=new[]{-1},Deadline=DateTimeOffset.UtcNow.AddSeconds(-1)}}));
    var expired=new AttemptStore(log,expiredPath).Update("student-a","expired",new[]{1},true);Check(expired.Finished && expired.Correct==0,"answers after deadline cannot change score");
    var codes=new InstallCodeStore();var code=codes.Issue("test.exe","hash").Code;Check(codes.Redeem(code) is not null && codes.Redeem(code) is null,"install approval code consumed once");
    var coordinator=new EnforcementCoordinator(log,()=>false,new IEnforcer[]{new FailingEnforcer()});Check(!coordinator.ApplyStudentModeOrRelease(policy).Healthy,"enforcer failure is surfaced");
    var fake=new FakeClient();var syncPath=Path.Combine(root,"intent.json");var sync=new SyncEngine(fake,syncPath);var machine=new MachineInfo{MachineId="device"};
    await sync.ReconcileAsync(machine);Check(fake.Pushes==0,"no reconciliation before baseline initialized");
    sync.SetIntended(Policy());var a=sync.Intended!;fake.State=a.Clone();fake.State.Version=1000;
    sync.SetIntended(Policy());await sync.ReconcileAsync(machine);Check(fake.Pushes==1 && fake.State.PolicyId==sync.Intended!.PolicyId,"different policy ID reconciles despite higher agent version");
    await sync.ReconcileAsync(machine);Check(fake.Pushes==1,"identical policy does not re-lock or repush");
    Check(new SyncEngine(fake,syncPath).Intended?.PolicyId==sync.Intended!.PolicyId,"Admin baseline survives recreation");
    var targeted=Policy();targeted.Tests[0].Title="Selected test";
    sync.SetDeviceIntended(new[]{"device"},targeted);
    await sync.ReconcileAsync(machine);
    Check(fake.State.Tests[0].Title=="Selected test","targeted test policy reaches only intended device");
    Check(sync.ForDevice("another-device")!.PolicyId==sync.Intended!.PolicyId,"unselected device retains baseline policy");
    Check(new SyncEngine(fake,syncPath).ForDevice("device")!.Tests[0].Title=="Selected test","targeted policy survives teacher restart");
    fake.LessonId="active-lesson";fake.State=Policy();var beforeLessonPoll=fake.Pushes;
    await sync.ReconcileAsync(machine);Check(fake.Pushes==beforeLessonPoll,"automatic synchronization does not overwrite active lesson");
    fake.LessonId=null;await sync.ReconcileAsync(machine);Check(fake.State.Tests[0].Title=="Selected test","targeted policy returns after lesson ends");
    sync.SetIntended(Policy());Check(sync.ForDevice("device")!.PolicyId==sync.Intended!.PolicyId,"explicit global baseline supersedes older targeted assignments");
    using(var stream=new MemoryStream(Encoding.UTF8.GetBytes("one\ntwo\n")))using(var reader=new StreamReader(stream))
    {Check(await Wire.ReadAsync(reader,CancellationToken.None)=="one" && await Wire.ReadAsync(reader,CancellationToken.None)=="two","bounded framing preserves consecutive messages");}
    using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(new string('x',Wire.MaxChars+1)+"\n")))using(var reader=new StreamReader(stream))
    {var rejected=false;try{await Wire.ReadAsync(reader,CancellationToken.None);}catch(IOException){rejected=true;}Check(rejected,"oversized frame rejected");}
    var key=ClassroomKey.Generate();var missing=new AdminClient(key,new Dictionary<string,string>());
    Check(!(await missing.SendAsync(machine,new(){Command=NetCommand.GetStatus})).Ok,"unenrolled device rejected before connecting");
    // Real TLS test: valid-looking server with the wrong pinned certificate.
    using var rsa=RSA.Create(2048);var request=new CertificateRequest("CN=ClassroomGuardAgent",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    using var generatedCert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1));
    using var cert=new X509Certificate2(generatedCert.Export(X509ContentType.Pfx), (string?)null, X509KeyStorageFlags.DefaultKeySet);
    var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();machine.Ip="127.0.0.1";machine.Port=((IPEndPoint)listener.LocalEndpoint).Port;
    using var timeout=new CancellationTokenSource(5000);
    var server=Task.Run(async()=>{using var tcp=await listener.AcceptTcpClientAsync(timeout.Token);using var tls=new SslStream(tcp.GetStream());try{await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert},timeout.Token);}catch{} });
    var pinned=new AdminClient(key,new Dictionary<string,string>{{"device",new string('0',64)}});
    var rejectedCert=await pinned.SendAsync(machine,new(){Command=NetCommand.GetStatus},3000);await server;listener.Stop();Check(!rejectedCert.Ok,"real TLS connection rejects mismatched certificate");

    var dataDir=Path.Combine(root,"teacher");
    var archive=new ExamArchive(dataDir);
    var quiz=new TestPackage{Title="Informatika · Sanoq sistemalari",Subject="Informatika",ClassName="8-A",SingleAttempt=true,TimeLimitMinutes=20,
        Questions=new(){
            new(){Topic="Ikkilikdan o‘nlikka",Text="Ikkilik sanoq sistemasidagi 1011 soni o‘nlikda nechaga teng?",Options=new(){"9","10","11","13"},CorrectIndex=2},
            new(){Topic="O‘nlikdan ikkilikka",Text="O‘nlikdagi 14 sonining ikkilik yozuvini toping.",Options=new(){"1100","1110","1011","1001"},CorrectIndex=1},
            new(){Topic="Uchlik sanoq sistemasi",Text="Uchlik sanoq sistemasida qaysi raqam ishlatilmaydi?",Options=new(){"0","1","2","3"},CorrectIndex=3},
            new(){Topic="Axborot hajmi",Text="Bir bayt necha bitga teng?",Options=new(){"4","8","16","32"},CorrectIndex=1},
            new(){Topic="Python",Text="Quyidagi kod natijasini toping.",Code="print(int('101', 2))",Options=new(){"3","5","6","7"},CorrectIndex=1}
        }};
    string Payload(params TestPackage[] ts)=>JsonSerializer.Serialize(ts);
    archive.SaveTests(Payload(quiz));
    archive=new ExamArchive(dataDir);
    Check(archive.Tests().Single().Questions.Count==5,"SQLite bank survives restart");
    Check(Throws(()=>archive.SaveTests(Payload(Test(),quiz),true))&&archive.Tests().Count==1,"batch conflict rolls back all inserts");
    Check(Throws(()=>archive.SaveTests("""[{"title":"Missing","questions":[{"text":"Q","options":["A","B"]}]}]""")),"missing answer key rejected");
    var edit=Test();edit.Questions[0].Options=new(){"yes"," YES "};
    Check(Throws(()=>archive.SaveTests(Payload(edit))),"whitespace duplicate options rejected");
    var plan=new SyncEngine(fake,Path.Combine(root,"assignment.json"));
    var initial=Policy();initial.Sites.Add("example.org");plan.SetIntended(initial);
    plan.AssignTest(new[]{machine},quiz);
    var assigned=plan.ForDevice(machine.MachineId)!;
    Check(assigned.Tests.Count==2 && assigned.Tests.Last().SingleAttempt && assigned.Sites.Single()=="example.org" && plan.Intended!.Tests.Count==1,"assign preserves device rules, old tests and global policy");
    var path2=Path.Combine(root,"studentExam.json");
    var now2=new DateTimeOffset(2026,12,7,5,10,0,TimeSpan.Zero);
    var examStore=new AttemptStore(log,path2,()=>now2);
    var run=examStore.Start("sid-1",quiz,"Aziza Karimova");
    Check(run.Test.Questions.All(q=>q.CorrectIndex==-1)&&examStore.FetchReport("device","PC-07")==null,"no key or unfinished report");
    now2=now2.AddMinutes(9);
    var final=examStore.Update("sid-1",run.Id,new[]{2,0,3,1,-1},true);
    Check(final.Correct==3 && !final.TeacherReceived && final.FinishedAt==now2,"agent scores, timestamps and enqueues");
    examStore=new AttemptStore(log,path2,()=>now2);
    Check(Throws(()=>examStore.Start("sid-1",quiz))&&examStore.PendingReports==1,"single attempt enforced across restart");
    var raw=examStore.FetchReport("device","PC-07")!;
    Check(Throws(()=>archive.Receive(raw,"another",""))&&Throws(()=>archive.Receive(raw with {Answers=new[]{8}},"device","")),"reject wrong PC and malformed answers");
    Check(Throws(()=>examStore.ConfirmReport("garbage"))&&examStore.PendingReports==1,"unknown acknowledgement cannot clear queue");
    var receiver=new TcpListener(IPAddress.Loopback,0);
    using var halt=new CancellationTokenSource(TimeSpan.FromSeconds(30));
    var rejectOnce=true;
    using var teacherCertificate=ControllerIdentity.Issue("SAMPLE-TEACHER");
    var trust=Path.Combine(root,"controllers");
    Directory.CreateDirectory(Path.Combine(trust,"Teacher"));
    File.WriteAllBytes(Path.Combine(trust,"Teacher",DeviceIdentity.Fingerprint(teacherCertificate)+".cer"),teacherCertificate.RawData);
    var agent=new ClassroomGuard.Agent.Net.TlsCommandServer(log,0,key,r=>{
        if(r.Command==NetCommand.FetchReport)return new(){Ok=true,Report=examStore.FetchReport("device","PC-07")};
        if(r.Command==NetCommand.ConfirmReport){
            if(rejectOnce){rejectOnce=false;return NetResponse.Fail("interrupted");}
            examStore.ConfirmReport(r.ReportId);return NetResponse.Success();
        }
        return NetResponse.Fail("unsupported");
    }, "device", trust);
    var serving=agent.ServeAsync(receiver,cert,halt.Token);
    machine.Port=((IPEndPoint)receiver.LocalEndpoint).Port;
    var transport=new AdminClient(key,new Dictionary<string,string>{{"device",DeviceIdentity.Fingerprint(cert)}},teacherCertificate);
    bool interrupted=false;
    try{await archive.CollectAsync(transport,machine,"");}catch(IOException e){interrupted=e.Message=="interrupted";}
    Check(interrupted && examStore.PendingReports==1 && archive.Results().Count==1,"TLS delivery survives lost acknowledgement");
    Check(await archive.CollectAsync(transport,machine,"") && examStore.PendingReports==0 && examStore.Resume("sid-1")!.TeacherReceived,"TLS retry confirms durable PDF");
    halt.Cancel();try{await serving;}catch(OperationCanceledException){}
    var one=Directory.GetFiles(archive.Folder,"*.pdf").Single();
    Check(File.ReadAllBytes(one).Take(5).SequenceEqual("%PDF-"u8.ToArray())&&archive.Results().Single().Skipped==1,"exactly one PDF and row per submission");
    if(Environment.GetEnvironmentVariable("CG_SAMPLE") is string output)File.Copy(one,output,true);
    File.Delete(one);Check(File.Exists(archive.PdfFor(raw.Id)),"missing PDF rebuilt from saved snapshot");
    Check(Throws(()=>archive.Receive(raw with {StudentName="changed"},"device","")),"conflicting duplicate cannot overwrite report");
    var second=archive.Receive(raw with {Id=Guid.NewGuid().ToString("N")},"device","");
    Check(second!=one && Directory.GetFiles(archive.Folder,"*.pdf").Length==2,"same-second filenames are unique");
    var blocked=Path.Combine(root,"blocked");
    var unavailable=new ExamArchive(blocked);
    Directory.Delete(unavailable.Folder);File.WriteAllText(unavailable.Folder,"blocked");
    Check(Throws(()=>unavailable.Receive(raw,"device","")),"PDF path failure is propagated");
    File.Delete(unavailable.Folder);Check(File.Exists(unavailable.Receive(raw,"device","")) && unavailable.Results().Count==1,"recovery after folder failure");
    var many=Test();many.Questions=Enumerable.Range(1,200).Select(i=>new TestQuestion{Text="Savol "+i,Options=new(){"1","2"},CorrectIndex=0}).ToList();
    var big=archive.Receive(raw with {Id=Guid.NewGuid().ToString("N"),Test=many,Answers=new int[200]},"device","");
    using(var pages=PdfSharp.Pdf.IO.PdfReader.Open(big,PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))Check(pages.PageCount>10,"200-question PDF paginates");
    archive.Remove(quiz.Id);Check(archive.Tests().Count==0&&archive.Results().Count==3,"bank deletion preserves result archive");
    SafetyChecks.Run(root,cert,Check);
    ResourceChecks.Run(root,Check);
    Console.WriteLine($"ALL {passed} REGRESSION CHECKS PASSED");return 0;
}
finally{Directory.Delete(root,true);}
sealed class FailingEnforcer:IEnforcer{public string Name=>"test";public void Apply(EnforcementState s)=>throw new IOException("injected failure");public void Revert()=>throw new IOException("injected failure");}
sealed class FakeClient:IAdminClient
{
    public int Pushes;public int Commands;public bool Reject;public string? LessonId;public EnforcementState State=EnforcementState.FailClosedDefault();
    public Task<NetResponse> SendAsync(MachineInfo machine,NetRequest request,int timeoutMs=10000)
    {
        if(request.Command!=NetCommand.GetStatus)Commands++;
        if(request.Command==NetCommand.SetState&&!Reject){State=request.State!.Clone();Pushes++;}
        return Task.FromResult(new NetResponse{Ok=!Reject,State=State.Clone(),Machine=new(){MachineId=machine.MachineId},Health=new(){StudentMode=true,LessonId=LessonId}});
    }
}
