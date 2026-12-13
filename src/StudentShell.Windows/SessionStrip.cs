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
    private readonly Button openFocus=new() {MinHeight=44,Margin=new Thickness(8),Visibility=Visibility.Collapsed};
    private ClassroomGuard.Core.Resources.FocusNotice? focus;
    private async void OnOpenFocus(object sender,RoutedEventArgs e)
    {
        if(focus is not {} choice)return;
        openFocus.IsEnabled=false;
        try
        {
            var profile=await Task.Run(()=>ClassroomGuard.Core.Security.FocusCatalog.Verify(choice.App));
            if(profile is not {} ok || ok.Hash!=choice.Digest || choice.Id!=focus?.Id)throw new InvalidOperationException();
            using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ok.Path){UseShellExecute=false});
        }
        catch{MessageBox.Show("Ilova topilmadi yoki imzosi o‘zgargan. O‘qituvchiga ayting.");}
        finally{openFocus.IsEnabled=true;}
    }
    private long lastAgentReply = Environment.TickCount64;

    private void UpdateNotices(AgentHealth health)
    {
        lastAgentReply=Environment.TickCount64;
        notices=health.Sessions;
        announcement=health.Notice;
        focus=health.Focus;
        openFocus.Visibility=focus==null?Visibility.Collapsed:Visibility.Visible;
        openFocus.Content=$"{focus?.App} · Ochish";
        UpdateStrip();
    }

    private void UpdateStrip()
    {
        long age=(Environment.TickCount64-lastAgentReply)/1000;
        if (age >= 10)
        {
            if (_screenLocked) ApplyScreenLock(false);
            notices.Clear();focus=null;openFocus.Visibility=Visibility.Collapsed;
            CloseExam();
            announcement=null;
        }
        var lines=notices.Where(n=>n.RemainingSeconds>age).Select(n=>
        {
            var label=n.Kind switch
            {
                "Screen"=>"Ekran yopiq", "Lesson"=>"Dars", "Permit"=>"Vaqtinchalik ruxsat",
                "Pause"=>"Test to‘xtatilgan", "Exam"=>"Imtihon", "Focus"=>$"{focus?.App} · tavsiya, boshqa ilovalar ochiq", _=>n.Kind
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
            openFocus.Click+=OnOpenFocus;
            var content=new StackPanel{Orientation=Orientation.Horizontal,Children={stripText,openFocus}};
            strip=new Window { Title="ClassroomGuard",Topmost=true,ShowActivated=false,ShowInTaskbar=false,
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
                Top=SystemParameters.WorkArea.Top,Left=SystemParameters.WorkArea.Left,Content=content,
                MaxWidth=SystemParameters.WorkArea.Width };
            strip.SetResourceReference(BackgroundProperty,"BgCard");
            stripText.SetResourceReference(TextBlock.ForegroundProperty,"Text");
            strip.Closing+=(_,e)=> { if(notices.Count>0 && !Application.Current.Dispatcher.HasShutdownStarted)e.Cancel=true; };
        }
        if (!strip.IsVisible) strip.Show();
    }
}
