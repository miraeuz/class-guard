using ClassroomGuard.Admin.Services;
using ClassroomGuard.Agent;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Cryptography;

string source = Path.Combine(AppContext.BaseDirectory, "v1.2");
string target = Directory.CreateTempSubdirectory("classroomguard-upgrade-").FullName;
int passed = 0;
void Check(bool value, string name)
{
    if (!value) throw new InvalidDataException("FAIL " + name);
    Console.WriteLine("PASS " + name);
    passed++;
}
static string Digest(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
try
{
    var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
    foreach (var path in files)
    {
        var copy = Path.Combine(target, Path.GetRelativePath(source, path));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(path, copy);
    }

    var log = NullLogger.Instance;
    var archive = new ExamArchive(target);
    var test = archive.Tests().Single();
    Check(test.Id == "sample12" && test.Title == "NAMUNA · Sanoq" && test.Questions.Single().CorrectIndex == 1, "1.2 bank, Unicode and answer");
    var report = archive.Results().Single();
    Check(report is { Score: 1, Total: 1, Skipped: 0, Name: "NAMUNA A", Pc: "DEMO-PC" }, "1.2 grade and identity");
    var pdf = archive.PdfFor(report.Id);
    Check(Path.GetFileName(pdf) == Path.GetFileName(Directory.GetFiles(Path.Combine(source,"result")).Single()), "legacy report filename");
    var history = new ActivityJournal(Path.Combine(target,"activity.json"), log);
    Check(history.Read().Single() is { OperationId: "sample-op", Action: "PauseTests" }, "activity record");
    var state = new PolicyStore(Path.Combine(target,"state.json"), log).Load();
    Check(state.PolicyId == "sample-baseline" && state.Tests.Single().Id == test.Id, "baseline policy");
    var attempts = new AttemptStore(log,Path.Combine(target,"attempts.json"));
    Check(attempts.Resume("SAMPLE-1") is { Finished:true, TeacherReceived:true, Correct:1 } && attempts.PendingReports==0, "no duplicate delivery");
    var pending = attempts.Resume("SAMPLE-2")!;
    Check(pending.Paused && !pending.Finished && pending.Answers.Single()==0 && pending.Test.Questions.Single().CorrectIndex==-1, "paused attempt and hidden answer key");
    Check(files.All(path=>Digest(path)==Digest(Path.Combine(target, Path.GetRelativePath(source,path)))), "all original files byte-identical after read");
    Check(attempts.SetPaused(false,"SAMPLE")==1 && attempts.Update("SAMPLE-2", pending.Id, new[]{1}, true).Correct==1, "continue paused work");
    File.Delete(pdf);
    var rebuilt = archive.PdfFor(report.Id);
    Check(File.ReadAllBytes(rebuilt).AsSpan().StartsWith("%PDF-"u8) && archive.Results().Count==1, "rebuild missing PDF from legacy snapshot");
    history.Append(new(DateTimeOffset.UtcNow,"sample-next","SAMPLE","DEMO-PC","ResumeTests","Succeeded","Sample"));
    Check(new ActivityJournal(Path.Combine(target,"activity.json"),log).Read().Count == 2, "append without overwriting history");
    var futureRoot = Directory.CreateDirectory(Path.Combine(target, "future")).FullName;
    var file = Path.Combine(futureRoot, "classroom.db");
    File.Copy(Path.Combine(target, "classroom.db"), file);
    using (var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Pooling=false}.ToString()))
    {
        db.Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="PRAGMA user_version=42";
        cmd.ExecuteNonQuery();
    }
    var hash=Digest(file);
    var rejected=false;
    try { _=new ExamArchive(futureRoot); } catch(InvalidDataException) { rejected=true; }
    Check(rejected && hash==Digest(file) && !Directory.Exists(Path.Combine(futureRoot, "result")), "future schema rejected without write");
    Console.WriteLine($"ALL {passed} MIGRATION CHECKS PASSED");
}
finally { Directory.Delete(target,true); }
