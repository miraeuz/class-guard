using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ClassroomGuard.Core.Net;
namespace ClassroomGuard.Admin;

public partial class MainWindow
{
    internal static bool SampleRun => Environment.GetCommandLineArgs().Contains("--ui-smoke");

    // Run on an isolated Windows CI user. No discovery, controller enrollment or network actions.
    private void CheckWorkspace()
    {
        try
        {
            _layout=new();
            var sample=Enumerable.Range(1,40).Select(i=>new MachineInfo
            {
                MachineId=$"sample-{i}",Name=$"SAMPLE {i:00}",Ip=$"192.0.2.{i}",Verified=i%6!=0,
                LastVerified=DateTimeOffset.UtcNow,LastSeen=DateTimeOffset.UtcNow.AddSeconds(i%9==0?-80:0),
                Health=new(){HelpRequested=i==3,ScreenLocked=i==7},ReportedState=new(){StudentModeActive=true}
            }).ToList();
            foreach(var m in sample)_config.DevicePins[m.MachineId]=new string('0',64);
            OnNav(NavDash,new());
            MachineCount.Text="SAMPLE · 40 ta kompyuter";MachineEmpty.Visibility=Visibility.Collapsed;
            Title="SAMPLE · ClassroomGuard";UpdateLayout();
            HealthLabel.Text="30/40 tayyor";KeyStatus.Text="SAMPLE";OverviewText.Text="SAMPLE  ·  Sinov ma’lumotlari";
            var root="ui-checks";
            Directory.CreateDirectory(root);
            var watch=Stopwatch.StartNew();
            // Detach from the CI desktop so the 1024px virtual screen cannot clip a wider sample.
            var content=(FrameworkElement)Content;
            Content=null;
            UpdateLayout();
            var host=new Border { Child=content };
            host.SetResourceReference(BackgroundProperty,"BgApp");
            foreach(var width in new[]{1366,960})
            {
                Width=width;Height=820;
                void ArrangeSample()
                {
                    host.Measure(new Size(width,820));
                    host.Arrange(new Rect(0,0,width,820));
                    host.UpdateLayout();
                }
                content.Width=width;
                content.Height=820;
                LayoutDashboard();ArrangeSample();
                foreach(var index in new[]{0,1,2,3})
                {
                    TileSize.SelectedIndex=index;
                    RenderMachines(sample);ArrangeSample();
                    var card=MachinePanel.Children[0];
                    sample[1].Health!.HelpRequested=!sample[1].Health!.HelpRequested;
                    RenderMachines(sample);ArrangeSample();
                    if(MachinePanel.Children.Count!=40 || card!=MachinePanel.Children[0])throw new InvalidOperationException("Polling replaced a sibling.");
                    if(QuickBar.Children.OfType<Button>().Count(b=>b.ActualHeight>=44)!=6)throw new InvalidOperationException("Action bar target size.");
                    if(index==1)
                    {
                        var bitmap=new RenderTargetBitmap(width,820,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                        HealthLabel.Text=$"{sample.Count(CanTarget)}/40 tayyor";
                        ArrangeSample();
                        if (content.ActualWidth!=width || content.ActualHeight!=820 || MachinePanel.ActualWidth<width-320)
                            throw new InvalidOperationException($"Sample layout failed: {content.ActualWidth}, {content.ActualHeight}, {MachinePanel.ActualWidth}");
                        bitmap.Render(host);
                        if (MachineCount.Foreground is not System.Windows.Media.SolidColorBrush heading ||
                            heading.Color!=((System.Windows.Media.SolidColorBrush)FindResource("Text")).Color ||
                            SelectionText.Foreground is not System.Windows.Media.SolidColorBrush selected || selected.Color!=heading.Color)
                            throw new InvalidOperationException("Workspace lost its theme foreground.");
                        var corner=new byte[4];
                        bitmap.CopyPixels(new Int32Rect(width-2,818,1,1),corner,4,0);
                        if(corner[3]<250)throw new InvalidOperationException("Sample is clipped");
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                        using var file=File.Create(Path.Combine(root,$"sample-{width}-{(ThemeManager.Dark?"dark":"light")}.png"));png.Save(file);
                    }
                }
            }
            if(FreezeScope().Devices.Length!=0)throw new InvalidOperationException("Empty scope expanded.");
            File.AppendAllText(Path.Combine(root,"test.log"),$"40 SAMPLE devices, 8 layouts, elapsed {watch.ElapsedMilliseconds} ms.\n");
            Application.Current.Shutdown(0);
        }
        catch(Exception ex){File.WriteAllText("ui-smoke-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
