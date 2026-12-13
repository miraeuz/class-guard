using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Persistence;
using ClassroomGuard.Core.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

namespace ClassroomGuard.Admin;

public partial class MainWindow
{
    private static AtomicJsonStore<List<T>> ResourceStore<T>(string file)=>new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard",file),
        ()=>new(),NullLogger.Instance);
    private readonly AtomicJsonStore<List<ExamProfile>> profiles=ResourceStore<ExamProfile>("web-exams.json");
    private readonly AtomicJsonStore<List<ResourceLink>> savedLinks=ResourceStore<ResourceLink>("class-links.json");

    private async void ShowFocus()
    {
        var scope=FreezeScope();
        var content=new StackPanel {Margin=new Thickness(24)};
        var dialog=new Window {Title="Ilovaga e’tibor",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=content,Width=540,SizeToContent=SizeToContent.Height};
        dialog.SetResourceReference(BackgroundProperty,"BgCard");dialog.SetResourceReference(ForegroundProperty,"Text");
        var app=new ComboBox { ItemsSource=Enum.GetNames<FocusApp>(),SelectedIndex=0,IsTextSearchEnabled=true };
        var time=new TextBox {Text="30"};
        content.Children.Add(new TextBlock{Text=scope.Summary,TextWrapping=TextWrapping.Wrap,FontSize=18});
        content.Children.Add(new TextBlock{Text="Qisman · o‘quvchi imzosi tekshirilgan ilovani o‘zi ochadi. Boshqa dasturlar bloklanmaydi. Windows ilovani to‘liq qulflashni tasdiqlamagan.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
        content.Children.Add(app);
        content.Children.Add(new TextBlock{Text="Davomiyligi · 1–480 daqiqa",Margin=new Thickness(0,12,0,4)});
        content.Children.Add(time);
        var confirm=ActionButton("Tavsiyani yuborish",()=>{
            if(int.TryParse(time.Text,out var value) && value is >=1 and <=480)dialog.DialogResult=true;
            else time.Focus();
        },true);
        confirm.IsEnabled=scope.Devices.Length>0 && _client!=null && !_busy;
        content.Children.Add(confirm);
        if(dialog.ShowDialog()==true)
            await RunOperations("Ilova",scope.Devices.Select(m=>(m,new NetRequest{Command=NetCommand.StartFocus,
                Focus=(FocusApp)app.SelectedIndex,DurationMinutes=int.Parse(time.Text)})).ToArray());
    }

    private async void ShowResource(string mode)
    {
        if(_busy)return;
        bool exam=mode=="exam";
        var scope=FreezeScope();
        var panel=new StackPanel { Margin=new Thickness(24) };
        var dialog=new Window { Owner=this,Width=620,Height=exam?740:560,MaxHeight=SystemParameters.WorkArea.Height,
            Title=exam?"Veb-imtihon · qisman":"Havola ochish",WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto} };
        dialog.SetResourceReference(BackgroundProperty,"BgCard");dialog.SetResourceReference(ForegroundProperty,"Text");
        TextBlock Label(string value,int size=14)
        {
            var label=new TextBlock {Text=value,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6),FontSize=size};
            panel.Children.Add(label);return label;
        }
        Label(dialog.Title,22).FontWeight=FontWeights.SemiBold;
        Label(scope.Summary+"\n"+string.Join(", ",scope.Devices.Select(StudentLabel)));
        if(exam)Label("Faqat ClassroomGuard oynasidagi HTTPS sahifalari tekshiriladi. Tarmoq, boshqa brauzer va ilovalar cheklanmaydi.").SetResourceReference(TextBlock.ForegroundProperty,"Warning");
        var history=profiles.Load();var resources=savedLinks.Load();
        var saved=new ComboBox { MinHeight=44 };
        Label(exam?"Saqlangan profillar":"Sinf havolalari");
        panel.Children.Add(saved);
        var name=new TextBox();
        var rules=new TextBox { AcceptsReturn=true,Height=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        var minutes=new TextBox {Text="45"};
        if(exam)
        {
            Label("Imtihon nomi");panel.Children.Add(name);
            Label("Har satrga bitta domen, *.domen yoki domen/aniq-yo‘l");panel.Children.Add(rules);
            Label("Davomiyligi · 1–480 daqiqa");panel.Children.Add(minutes);
        }
        Label(exam?"Boshlang‘ich sahifa · HTTPS":"Manzil · HTTP yoki HTTPS");
        var url=new TextBox { MaxLength=2048 };panel.Children.Add(url);
        var browser=new ComboBox { ItemsSource=new[]{"Asosiy brauzer","Edge","Chrome","Firefox"},SelectedIndex=0 };
        var separate=new CheckBox {Content="Yangi oyna · tanlangan brauzer mavjud bo‘lsa"};
        if(!exam){panel.Children.Add(browser);panel.Children.Add(separate);}
        void UpdateSaved()=>saved.ItemsSource=exam?history.Select(x=>$"{x.Name} · v{x.Version}").ToArray():resources.Select(x=>x.Url).ToArray();
        UpdateSaved();
        saved.SelectionChanged+=(_,_)=>{
            var index=saved.SelectedIndex;if(index<0)return;
            if(exam){var p=history[index];name.Text=p.Name;rules.Text=string.Join("\n",p.Rules);url.Text=p.Start;}
            else{var item=resources[index];url.Text=item.Url;browser.SelectedIndex=(int)item.Browser;separate.IsChecked=item.NewWindow;}
        };
        var info=Label("");info.SetResourceReference(TextBlock.ForegroundProperty,"Warning");
        var row=new WrapPanel();panel.Children.Add(row);
        var submit=new List<(MachineInfo Device,NetRequest Request)>();
        void Validate(bool save,bool start)
        {
            try
            {
                var link=new ResourceLink(url.Text.Trim(),(BrowserChoice)browser.SelectedIndex,separate.IsChecked==true);
                if(!ResourcePolicy.TryUrl(link.Url,out _))throw new ArgumentException("Manzilni tekshiring. To‘liq HTTP yoki HTTPS havola kiriting.");
                ExamProfile? profile=null;
                int duration=45;
                if(exam)
                {
                    if(!int.TryParse(minutes.Text,out duration)||duration is <1 or >480)throw new ArgumentException("1–480 daqiqa kiriting.");
                    var title=name.Text.Trim();
                    var version=history.Where(p=>p.Name==title).Select(p=>p.Version).DefaultIfEmpty().Max()+1;
                    profile=new(title,version,link.Url,rules.Text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries));
                    profile.Validate();
                    var warnings=profile.Warnings();
                    if(warnings.Length>0)
                    {
                        info.Text="Ushbu qoida sun’iy intellekt saytlariga ham ruxsat beradi · "+string.Join(", ",warnings);
                        if(start && MessageBox.Show(dialog,info.Text+"\nDavom etasizmi?",dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    }
                }
                if(save)
                {
                    if(profile!=null){history.Insert(0,profile);profiles.Save(history);}
                    else {resources.RemoveAll(l=>l.Url==link.Url);resources.Insert(0,link);savedLinks.Save(resources);}
                    UpdateSaved();info.Text="Saqlandi.";return;
                }
                if(!start){if(profile?.Warnings().Length is not >0)info.Text="Havolaga ruxsat berilgan.";return;}
                if(scope.Devices.Length==0 || _client==null)throw new InvalidOperationException("Avval tayyor qurilmalarni tanlang.");
                var conflicts=scope.Devices.Where(m=>m.Health?.Focus!=null || !ResourcePolicy.Allowed(link,m.ReportedState,m.Health?.WebExam) ||
                    m.Health?.ScreenLocked==true || (exam && (m.Health?.LessonId!=null || m.Health?.WebExam!=null))).ToList();
                if(conflicts.Count>0)throw new InvalidOperationException("Qoidalar bilan ziddiyat · "+string.Join(", ",conflicts.Select(StudentLabel)));
                foreach(var m in scope.Devices)
                    submit.Add((m,new NetRequest{Command=exam?NetCommand.StartWebExam:NetCommand.OpenLink,Link=exam?null:link,Exam=profile,DurationMinutes=duration}));
                dialog.DialogResult=true;
            }
            catch(Exception ex){info.Text=ex.Message;}
        }
        row.Children.Add(ActionButton(exam?"Boshlash":"Ochish",()=>Validate(false,true),true));
        row.Children.Add(ActionButton("Tekshirish",()=>Validate(false,false)));
        row.Children.Add(ActionButton("Saqlash",()=>Validate(true,false)));
        row.Children.Add(ActionButton("Bekor qilish",()=>dialog.Close()));
        if(dialog.ShowDialog()==true)await RunOperations(dialog.Title,submit.ToArray());
    }

    private static string ResourceStatus(MachineInfo m)
    {
        var h=m.Health;
        if(h==null)return "";
        if(h.Focus!=null)return $" · {h.Focus.App} · tavsiya";
        if(h.WebExam!=null)
        {
            var seen=h.ExamDisplayed is {} t && (DateTimeOffset.UtcNow-t).TotalSeconds is >=0 and <=12;
            return $"  ·  {h.WebExam.Name} · Qisman  ·  {(seen?h.ExamHost:"Unverified")}  ·  {h.ExamEvents.Count} urinish";
        }
        return h.LastLink is {} receipt?$"  ·  Havola · {receipt.Status}":"";
    }

    private void ExportResourceLog(object sender,RoutedEventArgs e)
    {
        var save=new SaveFileDialog{Filter="CSV|*.csv",FileName=$"exam-{DateTime.Now:yyyyMMdd-HHmmss}.csv"};
        if(save.ShowDialog(this)!=true)return;
        static string Cell(string text)
        {
            if(text.TrimStart().FirstOrDefault() is '=' or '-' or '+' or '@')text="'"+text;
            return "\""+text.Replace("\"","\"\"")+"\"";
        }
        try
        {
            using var output=new StreamWriter(save.FileName,false,new System.Text.UTF8Encoding(true));
            output.WriteLine("device,status,last_check,blocked_event_utc");
            foreach(var m in _discovery?.Machines??Array.Empty<MachineInfo>())
                foreach(var evt in (m.Health?.ExamEvents??new()).DefaultIfEmpty(""))
                    output.WriteLine(string.Join(",",Cell(StudentLabel(m)),Cell(DescribeStatus(m)+ResourceStatus(m)),Cell(m.LastVerified.ToString("O")),Cell(evt)));
            DashStatus.Text="CSV saqlandi.";
        }
        catch(Exception ex){DashStatus.Text=ex.Message;}
    }
}
