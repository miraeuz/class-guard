using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
namespace ClassroomGuard.Admin;

public partial class MainWindow
{
    private const string StudioUrl="https://studio.mirae.local/index.html";
    private static readonly string ExamRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard");
    private ExamArchive? _archive;
    private ExamArchive Archive=>_archive??=new ExamArchive(ExamRoot);
    private bool _studioReady,_openingStudio,_collecting;
    private string _studioTab="bank";

    private async Task CollectReportsAsync()
    {
        if(_collecting || _client is null || _discovery is null)return;
        _collecting=true;
        try
        {
            var client=_client;
            var devices=_discovery.Machines.Where(m=>CanTarget(m)&&m.Health?.PendingReports>0).ToArray();
            if(devices.Length==0)return;
            var archive=Archive;
            using var throttle=new SemaphoreSlim(4);
            var outcomes=await Task.WhenAll(devices.Select(async m=>
            {
                await throttle.WaitAsync();
                try
                {
                    await archive.CollectAsync(client,m,_layout.Names.GetValueOrDefault(m.MachineId)??"");return "";
                }
                catch(Exception ex){return m.Name+" · "+ex.Message;}
                finally{throttle.Release();}
            }));
            var errors=outcomes.Where(s=>s!="").ToList();
            DashStatus.Text=errors.Count>0?"PDF qayta uriniladi · "+string.Join(" / ",errors):"Natijalar PDF shaklida saqlandi.";
            if(_studioReady)PostStudio(new {kind="reports",results=Archive.Results(),error=errors.FirstOrDefault()});
        }
        catch(Exception ex){DashStatus.Text="Natijalarni olishda xato · "+ex.Message;}
        finally{_collecting=false;}
    }
    private void OpenBank(object sender,RoutedEventArgs e)=>OnNav(NavBank,e);
    private void PostStudio(object message)
    {
        if(_studioReady && StudioWeb.CoreWebView2?.Source==StudioUrl)
            StudioWeb.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }
    private void SendStudio(string notice="",bool reset=false)
    {
        if(!_studioReady)return;
        var current=ParseTestsJson(TestsJsonBox.Text,out var error);
        PostStudio(new {kind="state",tab=_studioTab,dark=ThemeManager.Dark,tests=Archive.Tests(),results=Archive.Results(),
            policy=error is null?current:new(),selected=_selected.Count,notice,reset});
    }
    private async Task OpenStudio(string tab)
    {
        _studioTab=tab;
        if(_openingStudio)return;
        _openingStudio=true;
        try
        {
            if(_studioReady){SendStudio("",true);return;}
            StudioHint.Text="Testlar bazasi ochilmoqda…";
            var folder=Path.Combine(AppContext.BaseDirectory,"Studio");
            if(!File.Exists(Path.Combine(folder,"index.html")))throw new IOException("Studio papkasi topilmadi.");
            var env=await CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(ExamRoot,"StudioWeb"));
            StudioWeb.DefaultBackgroundColor=ThemeManager.WebSurface();
            await StudioWeb.EnsureCoreWebView2Async(env);
            var web=StudioWeb.CoreWebView2;
            web.SetVirtualHostNameToFolderMapping("studio.mirae.local",folder,CoreWebView2HostResourceAccessKind.DenyCors);
            web.Settings.AreHostObjectsAllowed=false;
            web.Settings.AreDevToolsEnabled=web.Settings.AreDefaultContextMenusEnabled=web.Settings.IsStatusBarEnabled=false;
            web.NavigationStarting+=(_,e)=>{if(e.Uri!=StudioUrl)e.Cancel=true;};
            web.NewWindowRequested+=(_,e)=>e.Handled=true;
            web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            web.DownloadStarting+=(_,e)=>e.Cancel=true;
            web.WebMessageReceived+=OnStudioMessage;
            web.NavigationCompleted+=(_,e)=>
            {
                if(!e.IsSuccess){StudioWeb.Visibility=Visibility.Collapsed;StudioHint.Text="Testlar sahifasi yuklanmadi. Studio fayllarini tekshiring.";}
            };
            StudioWeb.Visibility=Visibility.Visible;
            web.Navigate(StudioUrl);
        }
        catch(Exception ex){StudioWeb.Visibility=Visibility.Collapsed;StudioHint.Text="Microsoft Edge WebView2 Runtime va Studio papkasini tekshiring. "+ex.Message;}
        finally{_openingStudio=false;}
    }
    private void OnStudioMessage(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(e.Source!=StudioUrl)return;
        if(e.WebMessageAsJson.Length>4_000_000){PostStudio(new{kind="error",notice="Fayl juda katta. Testlarni alohida yuklang."});return;}
        try
        {
            using var doc=JsonDocument.Parse(e.WebMessageAsJson);
            var msg=doc.RootElement;
            var id=msg.TryGetProperty("id",out var v)?v.GetString()??"":"";
            switch(msg.GetProperty("action").GetString())
            {
                case "ready":_studioReady=true;SendStudio("",true);break;
                case "reload":SendStudio();break;
                case "save":case "import":
                    Archive.SaveTests(msg.GetProperty("tests").GetRawText(),msg.GetProperty("action").GetString()=="import");
                    _studioTab="bank";SendStudio("Testlar bazaga saqlandi.",true);break;
                case "remove":
                    Archive.Remove(id);SendStudio("Test bazadan olib tashlandi. Oldingi natijalar saqlandi.");break;
                case "stage":
                    var tests=ExamArchive.Parse(TestsJsonBox.Text);
                    var test=Archive.Tests().Single(t=>t.Id==id);
                    tests.RemoveAll(t=>t.Id==id);tests.Add(test);
                    var policy=EnforcementState.FailClosedDefault();policy.Tests=tests;PolicyValidator.Validate(policy);
                    TestsJsonBox.Text=JsonSerializer.Serialize(tests,new JsonSerializerOptions{WriteIndented=true});
                    TestsJsonStatus.Text=$"{tests.Count} ta test tayyor · hali yuborilmadi";
                    SendStudio("Yuborish ro‘yxatiga qo‘shildi.");
                    OnNav(NavPush,new RoutedEventArgs());PagePush.ScrollToEnd();break;
                case "assign":AssignSelected(id);break;
                case "folder":Process.Start(new ProcessStartInfo(Archive.Folder){UseShellExecute=true});break;
                case "pdf":Process.Start(new ProcessStartInfo(Archive.PdfFor(id)){UseShellExecute=true});break;
                case "export":
                    var csv=msg.GetProperty("csv").GetBoolean();
                    var file=new SaveFileDialog {Filter=csv?"CSV|*.csv":"JSON|*.json",FileName=csv?"savollar.csv":"testlar.json"};
                    if(file.ShowDialog(this)==true)
                    {
                        var data=msg.GetProperty("text").GetString()??"";
                        if(!csv)ExamArchive.Parse(data);
                        File.WriteAllText(file.FileName,data,new System.Text.UTF8Encoding(csv));
                        PostStudio(new{kind="notice",notice="Fayl saqlandi."});
                    }
                    break;
            }
        }
        catch(Exception ex){PostStudio(new {kind="error",notice=ex.Message});}
    }
    private void AssignSelected(string id)
    {
        if(_sync is null || _discovery is null)throw new InvalidOperationException("Avval sozlamalarda sinf kalitini yuklang.");
        if(_busy)throw new InvalidOperationException("Boshqa amal tugashini kuting.");
        var targets=TargetSnapshot.Freeze("Tanlangan",_discovery.Machines.Where(m=>_selected.Contains(EndpointKey(m))),m=>!m.IdentityConflict && _config.DevicePins.ContainsKey(m.MachineId)).Devices.ToList();
        if(targets.Count==0 || targets.Count!=_selected.Count)throw new InvalidOperationException("Sinf sahifasida faqat ro‘yxatdan o‘tgan kompyuterlarni tanlang.");
        var test=Archive.Tests().Single(t=>t.Id==id);
        if(MessageBox.Show(this,$"«{test.Title}» testi {targets.Count} ta kompyuterga biriktirilsinmi?\n\n"+string.Join(", ",targets.Select(StudentLabel))+
            "\n\nAvvalgi qoidalar va boshqa testlar saqlanadi. Bir xil ID li test yangilanadi. Faol dars tugagach yoki aloqa tiklangach avtomatik yuboriladi. Siyosat yangilanganda vaqtinchalik ruxsat tugaydi.",
            "Testni biriktirish",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _sync.AssignTest(targets,test);
        PostStudio(new{kind="notice",notice=$"{targets.Count} ta kompyuter uchun saqlandi. Yuborish holatini Sinf sahifasida kuzating."});
        _=PollAsync();
    }
}
