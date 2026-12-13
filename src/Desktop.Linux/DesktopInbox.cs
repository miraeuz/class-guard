using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ClassroomGuard.Core;
using ClassroomGuard.Core.Ipc;
using ClassroomGuard.Core.Resources;

namespace ClassroomGuard.Desktop.Linux;

internal static class DesktopInbox
{
    internal static void Add(Window window,StackPanel panel,TextBlock health)
    {
        var message=new TextBlock {FontSize=18,TextWrapping=TextWrapping.Wrap};
        panel.Children.Add(message);
        var timer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(3)};
        string? id=null,outcome=null;
        bool busy=false;
        var until=DateTimeOffset.MinValue;
        timer.Tick+=async (_,_)=>{
            if(busy)return;
            busy=true;
            try
            {
                using var timeout=new CancellationTokenSource(2400);
                using var socket=new Socket(AddressFamily.Unix,SocketType.Stream,ProtocolType.Unspecified);
                await socket.ConnectAsync(new UnixDomainSocketEndPoint("/run/classroomguard/desktop.sock"),timeout.Token);
                using var stream=new NetworkStream(socket);
                using var reader=new StreamReader(stream);
                using var writer=new StreamWriter(stream);
                await Wire.WriteAsync(writer,JsonSerializer.Serialize(new ControlRequest {Action=ControlAction.ClaimLink,ReceiptId=id,Message=outcome}),timeout.Token);
                var reply=JsonSerializer.Deserialize<ControlResponse>(await Wire.ReadAsync(reader,timeout.Token)??"");
                if(reply?.Ok!=true || !window.IsVisible)throw new IOException();
                id=outcome=null;
                health.Text="Ulangan · Xabar va havolalar · Cheklovlar yo‘q";
                if(reply.Link is {} ticket)
                {
                    id=ticket.Id;outcome="Blocked";
                    if(ticket.Until>DateTimeOffset.UtcNow && ResourcePolicy.TryUrl(ticket.Target.Url,out var uri))
                    {
                        message.Text=$"{ticket.Sender}  ·  {uri.IdnHost}";
                        window.WindowState=WindowState.Normal;window.Activate();
                        until=DateTimeOffset.UtcNow.AddSeconds(12);
                        outcome=Launch(ticket.Target,uri);
                    }
                }
                else if(reply.Health?.Notice is {} notice)
                {
                    if(until!=notice.Until){window.WindowState=WindowState.Normal;window.Activate();}
                    message.Text=notice.Teacher+"  ·  "+notice.Text;until=notice.Until;
                }
                else if(until<DateTimeOffset.UtcNow)message.Text="";
            }
            catch{health.Text="Unverified · Xizmat yoki faol seansni tekshiring.";message.Text="";}
            finally{busy=false;}
        };
        window.Opened+=(_,_)=>timer.Start();window.Closed+=(_,_)=>timer.Stop();
    }
    private static string Launch(ResourceLink link,Uri uri)
    {
        var path=link.Browser switch
        {
            BrowserChoice.Edge=>"/usr/bin/microsoft-edge",
            BrowserChoice.Chrome=>"/usr/bin/google-chrome",
            BrowserChoice.Firefox=>"/usr/bin/firefox",
            _=>"/usr/bin/xdg-open"
        };
        if(!File.Exists(path))path="/usr/bin/xdg-open";
        var basic=path=="/usr/bin/xdg-open";
        var info=new ProcessStartInfo(path){UseShellExecute=false};
        if(link.NewWindow && !basic)info.ArgumentList.Add(link.Browser==BrowserChoice.Firefox?"-new-window":"--new-window");
        info.ArgumentList.Add(uri.AbsoluteUri);
        try
        {
            using var process=Process.Start(info);
            return process==null?"Unsupported":basic && (link.Browser!=BrowserChoice.Default || link.NewWindow)?"Fallback":"Launched";
        }
        catch{return "Unsupported";}
    }
}
