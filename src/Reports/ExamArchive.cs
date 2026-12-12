using System.IO;
using System.Text.Json;
using System.Globalization;
using Microsoft.Data.Sqlite;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Net;

namespace ClassroomGuard.Admin.Services;

public sealed record ReportRow(string Id,string Title,string ClassName,string Subject,string Name,string Pc,
    string Date,int Score,int Total,int Skipped,bool Legacy);

public sealed class ExamArchive
{
    public string Folder {get;}
    private readonly string connection;
    private readonly object gate=new();
    private static readonly JsonSerializerOptions Input=new(){PropertyNameCaseInsensitive=true};

    public ExamArchive(string root)
    {
        Folder=Path.Combine(root,"result");
        Directory.CreateDirectory(root);
        connection=new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"classroom.db"),Pooling=false}.ToString();
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="PRAGMA user_version";
        var version=Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);
        if(version is < 0 or > 1)
            throw new InvalidDataException($"Unsupported classroom database version {version}. No changes made.");
        Directory.CreateDirectory(Folder);
        if(version==1) return;
        using var tx=db.BeginTransaction();
        cmd.Transaction=tx;
        cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS bank(id TEXT PRIMARY KEY, body TEXT NOT NULL, updated INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS reports(id TEXT PRIMARY KEY, body TEXT NOT NULL, name TEXT NOT NULL, stamp INTEGER NOT NULL, filename TEXT NOT NULL UNIQUE);
            CREATE INDEX IF NOT EXISTS newest ON reports(stamp DESC);
            PRAGMA user_version=1;
            """;
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    private SqliteConnection Open()
    {
        var db=new SqliteConnection(connection);
        db.Open();
        return db;
    }
    public static List<TestPackage> Parse(string text)
    {
        var items=JsonSerializer.Deserialize<List<TestPackage>>(text,Input)??throw new ArgumentException("Testlar topilmadi.");
        var check=EnforcementState.FailClosedDefault();
        check.Tests=items;
        PolicyValidator.Validate(check);
        return items;
    }
    public List<TestPackage> Tests()
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT body FROM bank ORDER BY updated DESC, rowid DESC";
        using var reader=cmd.ExecuteReader();
        var tests=new List<TestPackage>();
        while(reader.Read())tests.Add(JsonSerializer.Deserialize<TestPackage>(reader.GetString(0))!);
        return tests;
    }
    public void SaveTests(string json,bool insertOnly=false)
    {
        var tests=Parse(json);
        if(tests.Count==0)throw new ArgumentException("Kamida bitta test kerak.");
        using var db=Open();
        using var tx=db.BeginTransaction();
        foreach(var t in tests)
        {
            using var cmd=db.CreateCommand();
            cmd.Transaction=tx;
            cmd.CommandText="INSERT INTO bank VALUES($id,$body,$now)"+(insertOnly?"":" ON CONFLICT(id) DO UPDATE SET body=excluded.body,updated=excluded.updated");
            cmd.Parameters.AddWithValue("$id",t.Id);
            cmd.Parameters.AddWithValue("$body",JsonSerializer.Serialize(t));
            cmd.Parameters.AddWithValue("$now",DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    public void Remove(string id)
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="DELETE FROM bank WHERE id=$id";
        cmd.Parameters.AddWithValue("$id",id);
        cmd.ExecuteNonQuery();
    }
    public List<ReportRow> Results()
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT body,name FROM reports ORDER BY stamp DESC";
        using var reader=cmd.ExecuteReader();
        var result=new List<ReportRow>();
        while(reader.Read())
        {
            var r=JsonSerializer.Deserialize<ExamReport>(reader.GetString(0))!;
            result.Add(new(r.Id,r.Test.Title,r.Test.ClassName,r.Test.Subject,reader.GetString(1),r.Pc,
                (r.FinishedAt??r.Started).ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),
                r.Correct,r.Answers.Length,r.Skipped,r.FinishedAt is null));
        }
        return result;
    }

    // Store source data even when the PDF drive is unavailable. Retried deliveries reuse
    // the original name, file and timestamp. Never acknowledge on a write failure.
    public string Receive(ExamReport r,string device,string profile)
    {
        r.Validate(device);
        lock(gate)
        {
            var body=JsonSerializer.Serialize(r);
            var stamp=r.FinishedAt??r.Started;
            var file=stamp.ToLocalTime().ToString("yyyy-MM-dd_HHmmss",CultureInfo.InvariantCulture)+"_"+r.Id+".pdf";
            var name=string.IsNullOrWhiteSpace(r.StudentName)?(string.IsNullOrWhiteSpace(profile)?r.Pc:profile):r.StudentName;
            using var db=Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText="INSERT INTO reports VALUES($id,$body,$name,$stamp,$file) ON CONFLICT(id) DO NOTHING";
            cmd.Parameters.AddWithValue("$id",r.Id);
            cmd.Parameters.AddWithValue("$body",body);
            cmd.Parameters.AddWithValue("$name",name);
            cmd.Parameters.AddWithValue("$stamp",stamp.ToUnixTimeSeconds());
            cmd.Parameters.AddWithValue("$file",file);
            cmd.ExecuteNonQuery();
            return PdfFor(r.Id,body);
        }
    }
    public string PdfFor(string id,string? expected=null)
    {
        lock(gate)
        {
            using var db=Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT body,name,filename FROM reports WHERE id=$id";
            cmd.Parameters.AddWithValue("$id",id);
            using var reader=cmd.ExecuteReader();
            if(!reader.Read())throw new InvalidOperationException("Natija topilmadi.");
            var body=reader.GetString(0);
            if(expected!=null && body!=expected)throw new InvalidDataException("Natija ID ziddiyati.");
            var file=reader.GetString(2);
            if(Path.GetFileName(file)!=file || !file.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            var target=Path.Combine(Folder,file);
            if(File.Exists(target) && new FileInfo(target).Length>100)return target;
            Directory.CreateDirectory(Folder);
            var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    ExamPdf.Write(JsonSerializer.Deserialize<ExamReport>(body)!,reader.GetString(1),output);
                    output.Flush(true);
                }
                File.Move(temp,target,true);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
            return target;
        }
    }
    public async Task<bool> CollectAsync(IAdminClient client,MachineInfo m,string profile)
    {
        var fetch=await client.SendAsync(m,new(){Command=NetCommand.FetchReport});
        if(!fetch.Ok)throw new IOException(fetch.Message);
        if(fetch.Report is not {} r)return false;
        await Task.Run(()=>Receive(r,m.MachineId,profile));
        var ack=await client.SendAsync(m,new(){Command=NetCommand.ConfirmReport,ReportId=r.Id});
        if(!ack.Ok)throw new IOException(ack.Message);
        return true;
    }
}
