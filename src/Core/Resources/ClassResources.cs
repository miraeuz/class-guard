using System.Net;
using System.Text.RegularExpressions;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Persistence;
using Microsoft.Extensions.Logging;

namespace ClassroomGuard.Core.Resources;

public enum FocusApp { Word, Excel, PowerPoint, VSCode }
public sealed record FocusNotice(FocusApp App,string Digest,string Id);
public enum BrowserChoice { Default, Edge, Chrome, Firefox }
public sealed record ResourceLink(string Url,BrowserChoice Browser=BrowserChoice.Default,bool NewWindow=false);
public sealed record ExamProfile(string Name,int Version,string Start,string[] Rules)
{
    public static readonly string[] Review={"chatgpt.com","gemini.google.com","grok.com","claude.ai","copilot.microsoft.com","chat.deepseek.com","perplexity.ai"};
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Name) || Name.Length>64 || Version<1 || Rules.Length is <1 or >64)
            throw new ArgumentException("Profil nomi va 1–64 ta ruxsat yozing.");
        foreach(var rule in Rules)ResourcePolicy.Rule(rule);
        if(!Allows(Start))throw new ArgumentException("Boshlang‘ich manzil ro‘yxatda yo‘q.");
    }
    public bool Allows(string url)
    {
        if(!ResourcePolicy.TryUrl(url,out var uri) || uri.Scheme!="https")return false;
        return Rules.Any(rule=>ResourcePolicy.Matches(rule,uri));
    }
    public string[] Warnings()=>Review.Where(host=>Rules.Any(r=>ResourcePolicy.HostMatches(r.Split('/')[0],host))).ToArray();
}
public static class ResourcePolicy
{
    private static readonly Regex Hostname=new(@"\A(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\z",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    private static bool IsHost(string host)=>host.Length<=253 && Hostname.IsMatch(host)
        && !IPAddress.TryParse(host,out _) && !host.EndsWith(".localhost",StringComparison.OrdinalIgnoreCase);
    public static bool TryUrl(string? text,out Uri value)
    {
        value=null!;
        if(string.IsNullOrWhiteSpace(text)||text.Length>2048||
            text.Any(c=>c>126 || c<=32 || "\\`|<>\"^$;{}'".Contains(c)) ||
            Regex.IsMatch(text,@"%(?![a-f0-9]{2})|%(?:0.|1.|7f|2f|5c|25|2e)|/\.{1,2}(?:/|[?#]|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(text,@"\Ahttps?://[a-zA-Z0-9.-]+(?:/|\?|#|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
            !Uri.TryCreate(text,UriKind.Absolute,out var uri) || (uri.Scheme!="https" && uri.Scheme!="http") ||
            uri.UserInfo!="" || !uri.IsDefaultPort || !IsHost(uri.IdnHost) || uri.IsLoopback)return false;
        value=uri;return true;
    }
    public static void Rule(string rule)
    {
        if(string.IsNullOrEmpty(rule)||rule.Length>512)throw new ArgumentException("Bo‘sh yoki uzun qoida.");
        var parts=rule.Split('/',2);
        var host=parts[0].StartsWith("*.",StringComparison.Ordinal)?parts[0][2..]:parts[0];
        if(!IsHost(host) || !TryUrl("https://"+host+(parts.Length==2?"/"+parts[1]:""),out _) || rule.Contains('?') || rule.Contains('#') ||
            (parts.Length>1 && (parts[1].Contains('*') || parts[1].Contains('%'))))
            throw new ArgumentException("Domen, *.domen yoki domen/aniq-yo‘l kiriting.");
    }
    public static bool HostMatches(string pattern,string host)=>pattern.StartsWith("*.",StringComparison.Ordinal)
        ? host.EndsWith(pattern[1..],StringComparison.OrdinalIgnoreCase)
        : host.Equals(pattern,StringComparison.OrdinalIgnoreCase);
    public static bool Matches(string rule,Uri url)
    {
        var path=rule.IndexOf('/');
        return HostMatches(path<0?rule:rule[..path],url.IdnHost) &&
            (path<0 || (url.AbsolutePath==rule[path..] && url.Query.Length==0 && url.Fragment.Length==0));
    }
    public static bool Allowed(ResourceLink link,EnforcementState? policy,ExamProfile? exam=null)
    {
        if(!TryUrl(link.Url,out var uri) || !Enum.IsDefined(link.Browser) || policy==null)return false;
        if(policy.AppAllowListEnabled && !policy.Overrides.GetValueOrDefault("apps"))return false;
        if(exam!=null && !exam.Allows(link.Url))return false;
        return policy.SiteMode switch
        {
            SiteBlockingMode.Off=>true,
            SiteBlockingMode.Whitelist=>policy.Sites.Any(s=>HostMatches(s,uri.IdnHost)),
            SiteBlockingMode.Blacklist=>!policy.Sites.Any(s=>HostMatches(s,uri.IdnHost) || HostMatches("*."+s,uri.IdnHost)),
            _=>false
        };
    }
}

public sealed record LinkTicket(string Id,string Sender,ResourceLink Target,DateTimeOffset Until);
public sealed record LinkReceipt(string Id,string Status,DateTimeOffset Time);

/// <summary>At-most-once dispatch. Commit a claim before giving an unprivileged desktop the URL.
/// Keep only IDs and outcomes on disk. An interrupted launch stays unverified.</summary>
public sealed class LinkQueue
{
    private readonly AtomicJsonStore<Dictionary<string,LinkReceipt>> file;
    private Dictionary<string,LinkReceipt> rows;
    private readonly Dictionary<string,LinkTicket> pending=new();
    public LinkQueue(string path,ILogger log)
    {
        file=new(path,()=>throw new InvalidDataException("Cannot verify link receipts."),log);
        rows=File.Exists(path)?file.Load():new();
        // URLs are intentionally held in memory only. A restart cannot recover queued targets.
        var missing=rows.Values.Where(r=>r.Status=="Queued").ToArray();
        foreach(var r in missing)rows[r.Id]=r with {Status="Expired"};
        if(missing.Length>0)file.Save(rows);
    }
    private void Expire()
    {
        foreach(var entry in pending.Values.Where(x=>x.Until<=DateTimeOffset.UtcNow).ToArray())
        {
            Save(entry.Id,"Expired");
            pending.Remove(entry.Id);
        }
    }
    public LinkReceipt? Last {get{Expire();return rows.Values.LastOrDefault();}}
    public LinkReceipt? Find(string id)=>rows.GetValueOrDefault(id);
    private LinkReceipt Save(string id,string status)
    {
        var result=new LinkReceipt(id,status,DateTimeOffset.UtcNow);
        var copy=new Dictionary<string,LinkReceipt>(rows){[id]=result};
        file.Save(copy);rows=copy;
        return result;
    }
    public LinkReceipt Enqueue(string id,string sender,ResourceLink link)
    {
        Expire();
        if(rows.TryGetValue(id,out var prior))return prior;
        if(!Guid.TryParseExact(id,"N",out _)||!ResourcePolicy.TryUrl(link.Url,out _)||!Enum.IsDefined(link.Browser))throw new ArgumentException("Invalid link");
        if(rows.Count>=10000)throw new InvalidOperationException("Archive receipts with IT before sending new links.");
        var receipt=Save(id,"Queued");
        pending[id]=new(id,sender,link,DateTimeOffset.UtcNow.AddSeconds(30));
        return receipt;
    }
    public LinkTicket? Claim(Func<ResourceLink,bool> allowed)
    {
        Expire();
        foreach(var pair in pending.ToArray())
        {
            var ticket=pair.Value;
            bool valid=ticket.Until>DateTimeOffset.UtcNow && allowed(ticket.Target);
            Save(pair.Key,valid?"Unverified":"Blocked");
            pending.Remove(pair.Key);
            if(valid)return ticket;
        }
        return null;
    }
    public bool Complete(string id,string status)
    {
        if(Find(id)?.Status!="Unverified" || status is not ("Launched" or "Fallback" or "Unsupported" or "Blocked"))return false;
        Save(id,status);return true;
    }
}
