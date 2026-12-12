using System.Windows;
using System.Windows.Controls;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Sessions;

namespace ClassroomGuard.StudentShell;

public partial class MainWindow
{
    private Window? strip;
    private readonly TextBlock stripText=new() { Margin=new Thickness(16,8,16,8), FontSize=15, TextWrapping=TextWrapping.Wrap };
    private List<SessionNotice> notices = new();
    private Announcement? announcement;
    private long lastAgentReply = Environment.TickCount64;

    private void UpdateNotices(AgentHealth health)
    {
        lastAgentReply=Environment.TickCount64;
        notices=health.Sessions;
        announcement=health.Notice;
        UpdateStrip();
    }

    private void UpdateStrip()
    {
        long age=(Environment.TickCount64-lastAgentReply)/1000;
        if (age >= 10)
        {
            if (_screenLocked) ApplyScreenLock(false);
            notices.Clear();
            CloseExam();
            announcement=null;
        }
        var lines=notices.Where(n=>n.RemainingSeconds>age).Select(n=>
        {
            var label=n.Kind switch
            {
                "Screen"=>"Ekran yopiq", "Lesson"=>"Dars", "Permit"=>"Vaqtinchalik ruxsat",
                "Pause"=>"Test to‘xtatilgan", "Exam"=>"Imtihon", "Focus"=>"Ilova", _=>n.Kind
            };
            var time=TimeSpan.FromSeconds(Math.Max(0,(n.Deadline-DateTimeOffset.UtcNow).TotalSeconds));
            return $"{label} · {n.Teacher} · {time:hh\\:mm\\:ss}";
        });
        stripText.Text=string.Join("   |   ",lines);
        if (lastLink is { } delivered && delivered.Until>DateTimeOffset.UtcNow) stripText.Text+="  "+delivered.Text;
        if (announcement is { } msg && msg.Until>DateTimeOffset.UtcNow)
            stripText.Text+= (stripText.Text.Length>0?"\n":"")+$"{msg.Teacher}  ·  {msg.Text}";
        if (stripText.Text.Length==0) { strip?.Hide(); return; }
        if (strip==null)
        {
            strip=new Window { Title="ClassroomGuard",Topmost=true,ShowActivated=false,ShowInTaskbar=false,
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
                Top=SystemParameters.WorkArea.Top,Left=SystemParameters.WorkArea.Left,Content=stripText,
                MaxWidth=SystemParameters.WorkArea.Width };
            strip.SetResourceReference(BackgroundProperty,"BgCard");
            stripText.SetResourceReference(TextBlock.ForegroundProperty,"Text");
            strip.Closing+=(_,e)=> { if(notices.Count>0 && !Application.Current.Dispatcher.HasShutdownStarted)e.Cancel=true; };
        }
        if (!strip.IsVisible) strip.Show();
    }
}
