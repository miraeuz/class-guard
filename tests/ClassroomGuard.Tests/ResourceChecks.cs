using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Resources;
using Microsoft.Extensions.Logging.Abstractions;

internal static class ResourceChecks
{
    public static void Run(string root,Action<bool,string> check)
    {
        foreach(var text in new[]{"file:///tmp/test","javascript:void(0)","data:text/html,x","https://a@sample.test/","https://@sample.test/","https://127.0.0.1","https://[::1]/","https://a.test/%0a","https://a.test/%2F","https://a.test/a/../b","https://a.test:443","https://a.test/|","https://a.test/;","https://a.test/\r\n","https://a.test/\\b"})
            check(!ResourcePolicy.TryUrl(text,out _),"Reject invalid URL "+text.Trim());
        var profile=new ExamProfile("Sample",1,"https://math.example/start",new[]{"math.example/start","*.lesson.example"});
        profile.Validate();
        check(profile.Allows("https://MATH.example/start") && profile.Allows("https://a.b.lesson.example/ok"),"Exact path and full subdomain labels");
        foreach(var text in new[]{"https://math.example/Start","https://math.example/start/more","https://math.example/start?target=test","https://badlesson.example","https://lesson.example","http://a.lesson.example"})
            check(!profile.Allows(text),"Deny outside exam "+text);
        foreach(var host in ExamProfile.Review)
            check(!profile.Allows("https://"+host+"/"),"AI domain excluded "+host);
        check((profile with{Rules=new[]{"*.google.com"}}).Warnings().Contains("gemini.google.com"),"Broad authorization warning");
        var link=new ResourceLink(profile.Start);
        var baseline=EnforcementState.FailClosedDefault();
        check(ResourcePolicy.Allowed(link,baseline,profile),"Approved URL in exam");
        baseline.AppAllowListEnabled=true;
        check(!ResourcePolicy.Allowed(link,baseline,profile),"App conflict stops launch");
        var path=Path.Combine(root,"sample-receipts.json");
        LinkQueue Load()=>new(path,NullLogger.Instance);
        var queue=Load();
        var id=Guid.NewGuid().ToString("N");
        queue.Enqueue(id,"SAMPLE",link);queue.Enqueue(id,"SAMPLE",link);
        check(queue.Claim(_=>true)?.Id==id && queue.Claim(_=>true)==null,"At most one desktop claim");
        var other=Load();
        check(other.Enqueue(id,"SAMPLE",link).Status=="Unverified" && other.Claim(_=>true)==null,"Interrupted launch never retries automatically");
        check(queue.Complete(id,"Launched") && !queue.Complete(id,"Fallback") && Load().Find(id)?.Status=="Launched","Durable launch receipt");
        id=Guid.NewGuid().ToString("N");queue.Enqueue(id,"SAMPLE",link);
        check(queue.Claim(_=>false)==null && queue.Find(id)?.Status=="Blocked","Recheck after policy change");
        var pendingId=Guid.NewGuid().ToString("N");
        queue.Enqueue(pendingId,"SAMPLE",link);
        var rebooted=Load();
        check(rebooted.Enqueue(pendingId,"SAMPLE",link).Status=="Expired" && rebooted.Claim(_=>true)==null,"Queued link expires on reboot");
    }
}
