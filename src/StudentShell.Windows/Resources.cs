using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassroomGuard.Core.Ipc;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Resources;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ClassroomGuard.StudentShell;

public partial class MainWindow
{
    private Announcement? lastLink;
    private Window? examWindow;
    private WebView2? examWeb;
    private TextBlock? examStatus;
    private string? currentExam;
    private string? dismissed;
    private string currentHost="";
    private bool readyExam;

    private async Task ReceiveResources(AgentHealth health,EnforcementState? policy)
    {
        if(health.WebExam==null || health.ExamSession==null)CloseExam();
        else if(currentExam!=health.ExamSession && dismissed!=health.ExamSession)
        {
            CloseExam();
            try{await StartExamView(health.ExamSession,health.WebExam);}
            catch{dismissed=health.ExamSession;CloseExam();ConnectionText.Text="Imtihon oynasi ochilmadi.";}
        }
        if(readyExam && examWindow?.IsVisible==true && examWindow.WindowState!=WindowState.Minimized)
            await ExamEvent(currentHost,true);
        if(health.LastLink?.Status!="Queued")return;
        var response=await AgentPipeClient.SendAsync(new(){Action=ControlAction.ClaimLink},timeoutMs:1500);
        if(response.Link is not {} ticket)return;
        var result="Blocked";
        try
        {
            var link=ticket.Target;
            if(ticket.Until>DateTimeOffset.UtcNow && ResourcePolicy.Allowed(link,policy,health.WebExam) && !health.ScreenLocked)
            {
                var url=new Uri(link.Url);
                if(health.WebExam!=null)
                {
                    if(readyExam && examWeb!=null){examWeb.CoreWebView2.Navigate(url.AbsoluteUri);result="Launched";}
                    else result="Unsupported";
                }
                else result=LaunchBrowser(link,url);
                if(result is "Launched" or "Fallback")
                {
                    lastLink=new(ticket.Id,ticket.Sender,$"{ticket.Sender} · {url.IdnHost} ochildi",DateTimeOffset.UtcNow.AddSeconds(12));
                    UpdateStrip();
                }
            }
        }
        catch{result="Unsupported";}
        await AgentPipeClient.SendAsync(new(){Action=ControlAction.CompleteLink,ReceiptId=ticket.Id,Message=result},timeoutMs:1500);
    }

    private static string LaunchBrowser(ResourceLink link,Uri url)
    {
        var browser=link.Browser switch
        {
            BrowserChoice.Chrome=>@"Google\Chrome\Application\chrome.exe",
            BrowserChoice.Edge=>@"Microsoft\Edge\Application\msedge.exe",
            BrowserChoice.Firefox=>@"Mozilla Firefox\firefox.exe",
            _=>""
        };
        if(browser.Length>0)
        {
            foreach(var folder in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
            {
                var root=Environment.GetFolderPath(folder);
                if(!Path.IsPathFullyQualified(root))continue;
                var path=Path.Combine(root,browser);
                if(!File.Exists(path))continue;
                var info=new ProcessStartInfo(path){UseShellExecute=false};
                if(link.NewWindow)info.ArgumentList.Add(link.Browser==BrowserChoice.Firefox?"-new-window":"--new-window");
                info.ArgumentList.Add(url.AbsoluteUri);
                using var opened=Process.Start(info);
                return opened==null?"Unsupported":"Launched";
            }
        }
        // A URI is the target of the registered Windows protocol verb. No command interpreter or argument string.
        using var process=Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true,Verb="open"});
        return browser.Length>0 || link.NewWindow?"Fallback":"Launched";
    }

    private void CloseExam()
    {
        var view=examWeb;var window=examWindow;
        currentExam=null;examWindow=null;examWeb=null;examStatus=null;currentHost="";readyExam=false;
        view?.Dispose();window?.Close();
    }

    private async Task ExamEvent(string host,bool shown)
    {
        if(currentExam==null)return;
        try{await AgentPipeClient.SendAsync(new(){Action=ControlAction.ExamEvent,ReceiptId=currentExam,Message=host,ScreenCovered=shown},timeoutMs:1100);}
        catch(IOException) { }
    }

    private async Task StartExamView(string session,ExamProfile profile)
    {
        profile.Validate();
        currentExam=session;
        var status=examStatus=new TextBlock { Margin=new Thickness(16),FontSize=16,TextWrapping=TextWrapping.Wrap,
            Text="Imtihon · faqat tasdiqlangan sahifalar. Boshqa dasturlar cheklanmagan." };
        var view=examWeb=new WebView2 { DefaultBackgroundColor=ThemeManager.WebSurface() };
        DockPanel.SetDock(status,Dock.Top);
        var panel=new DockPanel { Children={status,view} };
        var window=examWindow=new Window {Title="Imtihon · "+profile.Name,Width=1024,Height=760,WindowState=WindowState.Maximized,Content=panel};
        window.SetResourceReference(BackgroundProperty,"BgCard");status.SetResourceReference(TextBlock.ForegroundProperty,"Text");
        window.Closed+=(_,_)=>{if(currentExam==session){dismissed=session;examWindow=null;CloseExam();}};
        window.Show();
        var env=await CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard","ExamView"));
        if(currentExam!=session)return;
        var options=env.CreateCoreWebView2ControllerOptions();
        options.IsInPrivateModeEnabled=true;
        await view.EnsureCoreWebView2Async(env,options);
        if(currentExam!=session)return;
        var web=view.CoreWebView2;
        web.Settings.AreDevToolsEnabled=false;
        web.Settings.AreHostObjectsAllowed=false;
        web.Settings.IsWebMessageEnabled=false;
        web.Settings.AreDefaultContextMenusEnabled=false;
        web.Settings.AreBrowserAcceleratorKeysEnabled=false;
        web.Settings.IsPasswordAutosaveEnabled=false;
        web.Settings.IsGeneralAutofillEnabled=false;
        web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
        web.DownloadStarting+=(_,e)=>e.Cancel=true;
        void Blocked(string url)
        {
            var host=ResourcePolicy.TryUrl(url,out var uri)?uri.IdnHost:"unsupported";
            status.Text="Bu sahifa imtihon ro‘yxatida yo‘q. O‘qituvchiga murojaat qiling.  "+host;
            _=ExamEvent(host,false);
        }
        web.NewWindowRequested+=(_,e)=>{e.Handled=true;Blocked(e.Uri);};
        web.NavigationStarting+=(_,e)=>{if(!profile.Allows(e.Uri)){e.Cancel=true;Blocked(e.Uri);}};
        web.FrameNavigationStarting+=(_,e)=>{if(!profile.Allows(e.Uri))e.Cancel=true;};
        web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        web.WebResourceRequested+=(_,e)=>{
            if(!profile.Allows(e.Request.Uri))
                e.Response=env.CreateWebResourceResponse(new MemoryStream(),403,"Blocked","Content-Type: text/plain");
        };
        web.NavigationCompleted+=(_,e)=>{
            readyExam=e.IsSuccess && profile.Allows(web.Source);
            if(!readyExam)return;
            currentHost=new Uri(web.Source).IdnHost;
            status.Text=$"Imtihon  ·  {currentHost}  ·  Faqat ushbu oynadagi saytlar cheklangan";
        };
        web.Navigate(profile.Start);
    }
}
