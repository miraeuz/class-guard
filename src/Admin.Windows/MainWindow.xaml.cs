using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Models;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;
using Microsoft.Win32;

namespace ClassroomGuard.Admin;

public partial class MainWindow : Window
{
    private readonly AdminConfig _config = SampleRun ? new() : AdminConfig.Load();
    private Discovery? _discovery;
    private LeaseClient? _leaseClient;
    private readonly System.Security.Cryptography.X509Certificates.X509Certificate2 _identity =
        SampleRun ? ControllerIdentity.Issue("SAMPLE") : ControllerIdentity.Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"ClassroomGuard"),
            ProtectedStorage.ProtectUser,ProtectedStorage.RevealUser);
    private IAdminClient? _client;
    private SyncEngine? _sync;
    private ClassroomKey? _key;
    private readonly TelegramClient _telegram = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _displayTimer = new() { Interval=TimeSpan.FromSeconds(3) };
    private bool _policyLoaded;
    private bool _polling;
    private bool _busy;
    private static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(45);

    public MainWindow()
    {
        InitializeComponent();
        InitializeDashboard();
        InitializeWorkspace();
        LoadSettingsIntoUi();
        if(SampleRun){ContentRendered+=(_,_)=>CheckWorkspace();return;}
        InitKeyAndServices();

        _timer.Interval=TimeSpan.FromSeconds(4);
        _timer.Tick += async (_, _) => await PollAsync();
        Closed += (_, _) => { _timer.Stop(); _displayTimer.Stop(); _leaseClient?.Dispose(); _identity.Dispose(); _discovery?.Dispose(); };
        _timer.Start();
        _displayTimer.Tick += (_,_) => RefreshMachines();
        _displayTimer.Start();
        Loaded += async (_, _) => { RefreshMachines(); await PollAsync(); };
    }

    private void InitKeyAndServices()
    {
        _leaseClient?.Dispose();
        _key=null;_client=null;_sync=null;
        if (!string.IsNullOrEmpty(_config.ClassroomKeyBase64))
        {
            try { _key = ClassroomKey.FromBase64(_config.ClassroomKeyBase64); } catch { _key = null; }
        }

        if (_key is not null)
        {
            KeyStatus.Text = "Kalit yuklangan";
            KeyStatus.SetResourceReference(TextBlock.ForegroundProperty,"Success");
            _leaseClient = new LeaseClient(new AdminClient(_key, _config.DevicePins, _identity)) { Seconds = _config.LeaseSeconds };
            _client = new AuditedAdminClient(_leaseClient,GetActivityJournal);
            _sync = new SyncEngine(_client);
        }
        else
        {
            KeyStatus.Text = "Kalit yuklanmagan";
            KeyStatus.SetResourceReference(TextBlock.ForegroundProperty,"Danger");
        }

        _discovery?.Dispose();
        _discovery = new Discovery(_config.AnnouncePort);
        try { _discovery.Start(); } catch(Exception ex) { SettingsStatus.Text=DashStatus.Text="Discovery unavailable: "+ex.Message; }
        if(_sync?.Intended is {} saved && !_policyLoaded)
        {
            _policyLoaded=true;
            SitesBox.Text=string.Join("\n",saved.Sites);SiteOff.IsChecked=saved.SiteMode==SiteBlockingMode.Off;SiteBlack.IsChecked=saved.SiteMode==SiteBlockingMode.Blacklist;
            InstallChk.IsChecked=saved.InstallBlocking;DownloadChk.IsChecked=saved.DownloadBlocking;
            AppAllowChk.IsChecked=saved.AppAllowListEnabled;AppsBox.Text=string.Join("\n",saved.AllowedApps);
            LibraryBox.Text=string.Join("\n",saved.Library.Select(x=>$"{x.Kind}|{x.Title}|{x.PathOrUrl}|{x.Category}"));
            TestsJsonBox.Text=System.Text.Json.JsonSerializer.Serialize(saved.Tests,new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
        }
        if(!string.IsNullOrEmpty(_sync?.LoadError))SettingsStatus.Text=_sync.LoadError;
    }

    // ---- navigation --------------------------------------------------------
    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;

        if(btn==NavHistory){OnActivityHistory(sender,e);return;}
        PageActions.Visibility=PageDevices.Visibility=PageMessages.Visibility=Visibility.Collapsed;
        NavActions.Style=NavDevices.Style=NavMessages.Style=(Style)FindResource("NavBtn");
        PageStudio.Visibility=Visibility.Collapsed;
        NavBank.Style=NavResults.Style=(Style)FindResource("NavBtn");
        PageDash.Visibility = Visibility.Collapsed;
        PagePush.Visibility = Visibility.Collapsed;
        PageSettings.Visibility = Visibility.Collapsed;

        NavDash.Style = (Style)FindResource("NavBtn");
        NavPush.Style = (Style)FindResource("NavBtn");
        NavSettings.Style = (Style)FindResource("NavBtn");

        btn.Style = (Style)FindResource("NavBtnActive");

        if (btn == NavDash) PageDash.Visibility = Visibility.Visible;
        else if(btn==NavBank || btn==NavResults){PageStudio.Visibility=Visibility.Visible;_ = OpenStudio(btn==NavBank?"bank":"results");}
        else if (btn == NavPush) PagePush.Visibility = Visibility.Visible;
        else if(btn==NavActions){PageActions.Visibility=Visibility.Visible;LoadMessages();}
        else if(btn==NavMessages){PageMessages.Visibility=Visibility.Visible;UpdateWorkspace();}
        else if(btn==NavDevices){PageDevices.Visibility=Visibility.Visible;UpdateWorkspace();}
        else if (btn == NavSettings) PageSettings.Visibility = Visibility.Visible;
    }

    // ---- dashboard ---------------------------------------------------------
    private void OnAdminResize(object sender, SizeChangedEventArgs e) { if(IsLoaded){LayoutDashboard();RefreshMachines();} }
    private void OnMachineSearch(object sender, TextChangedEventArgs e) { if(IsLoaded)RefreshMachines(); }
    private async void OnRefresh(object sender, RoutedEventArgs e) => await PollAsync();

    private void RefreshMachines()
    {
        UpdateWorkspace();
        if (_discovery is null) return;
        var all = _discovery.Machines.Where(MatchesGroup).OrderBy(m => m.Name).ThenBy(m=>m.Ip).ToList();
        var query=MachineSearch?.Text?.Trim()??"";
        var machines=all.Where(m=>MatchesGroup(m) && ($"{StudentLabel(m)} {m.Ip} {m.MachineId}").Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
        machines=FilterMachines(machines);
        RenderMachines(machines);
        MachineCount.Text=$"{all.Count(m=>m.Health?.HelpRequested==true&&IsOnline(m))} ta yordam so‘rovi · {all.Count} ta PC  ·  {all.Count(IsOnline)} tarmoqda  ·  {all.Count(m=>!IsOnline(m))} uzilgan";
        OverviewText.Text=$"{all.Count(IsCoverFresh)} ta ekran yopilganligi xabar qilingan · {all.Count(m=>m.Health?.ScreenLocked==true&&!IsCoverFresh(m))} ta qulf tasdig‘i kutilmoqda · {all.Count(m=>m.IdentityConflict || !string.IsNullOrEmpty(m.LastContactError))} ta muammo";
        MachineEmpty.Visibility=machines.Count==0?Visibility.Visible:Visibility.Collapsed;
        UpdateSelection();UpdateDetails();
        if(!string.IsNullOrEmpty(_discovery.LastError))DashStatus.Text="Discovery: "+_discovery.LastError;
    }

    private Border BuildCard(MachineInfo m)
    {
        var key=EndpointKey(m);
        var ready=CanTarget(m);
        var panel=new StackPanel();
        var title=new CheckBox { Content=StudentLabel(m),IsChecked=_selected.Contains(key),FontWeight=FontWeights.SemiBold,FontSize=16,Margin=new Thickness(0,0,0,12) };
        title.Checked+=(_,_)=>{_selected.Add(key);UpdateSelection();};
        title.Unchecked+=(_,_)=>{_selected.Remove(key);UpdateSelection();};
        panel.Children.Add(title);
        panel.Children.Add(new TextBlock { Text=DescribeStatus(m),TextWrapping=TextWrapping.Wrap,Foreground=(Brush)FindResource(m.IdentityConflict || !string.IsNullOrEmpty(m.LastContactError)?"Danger":m.Health?.ScreenCoverConfirmed==true?"Success":"TextSecondary"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8) });
        panel.Children.Add(new TextBlock { Text=$"{m.Ip}:{m.Port}",Foreground=(Brush)FindResource("TextMuted"),FontSize=12,TextWrapping=TextWrapping.Wrap });
        if(m.Health?.HelpRequested==true)
        {
            var acknowledge=new Button { Content="✋ Yordamni qabul qilish",Style=(Style)FindResource("BtnSecondary"),IsEnabled=ready&&!_busy };
            acknowledge.Click+=async (_,_)=>await SendOne(m,new(){Command=NetCommand.AcknowledgeHelp});panel.Children.Add(acknowledge);
        }
        if(m.Health?.PendingReports>0)panel.Children.Add(new TextBlock{Text=$"{m.Health.PendingReports} ta PDF navbatda",Foreground=(Brush)FindResource("Warning")});
        if(m.Verified && _sync?.ForDevice(m.MachineId) is {} desired)
            panel.Children.Add(new TextBlock{Text=m.ReportedState?.PolicyId==desired.PolicyId?$"{desired.Tests.Count} ta test · sinxronlangan":"Yangilanish navbatda",Foreground=(Brush)FindResource("TextSecondary"),Margin=new Thickness(0,6,0,0)});
        if(m.Health?.PausedTests>0)panel.Children.Add(new TextBlock { Text=$"⏸ {m.Health.PausedTests} test pauzada",Margin=new Thickness(0,6,0,0),Foreground=(Brush)FindResource("AccentText") });
        if(m.Health?.LessonId is not null)panel.Children.Add(new TextBlock { Text="Dars: "+m.Health.LessonTitle,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0),Foreground=(Brush)FindResource("TextMuted") });
        var actions=new WrapPanel { Margin=new Thickness(0,12,0,0) };
        var details=new Button { Content="Tafsilotlar",Style=(Style)FindResource("BtnSecondary"),Padding=new Thickness(10,7,10,7) };
        details.Click+=(_,_)=>SelectDetails(m);
        var locked=m.Health?.ScreenLocked==true;
        var screen=new Button { Content=locked?"Ekranni ochish":"Ekranni qulflash",Style=(Style)FindResource("BtnPrimary"),Padding=new Thickness(10,7,10,7),IsEnabled=ready&&!_busy };
        screen.Click+=async (_,_)=>await SendOne(m,new(){Command=locked?NetCommand.UnlockScreen:NetCommand.LockScreen});
        actions.Children.Add(details);actions.Children.Add(screen);panel.Children.Add(actions);
        var restrictions=new WrapPanel();
        foreach(var action in new[]{("Cheklash",NetCommand.EnableStudent),("30 daqiqa ruxsat",NetCommand.DisableStudent)})
        {
            var button=new Button { Content=action.Item1,Style=(Style)FindResource("BtnSecondary"),IsEnabled=ready&&!_busy,Padding=new Thickness(10,6,10,6) };
            button.Click+=async (_,_)=>await SendOne(m,new(){Command=action.Item2});restrictions.Children.Add(button);
        }
        panel.Children.Add(new Expander { Header="Ilova cheklovlari",Content=restrictions,Margin=new Thickness(0,8,0,0) });

        return new Border { Style=(Style)FindResource("MachineCard"),Width=CardWidth(),Margin=new Thickness(0,0,12,12),Child=panel,MinHeight=180 };
    }

    private async Task SendOne(MachineInfo m, NetRequest req)
    {
        if (_client is null)
        {
            MessageBox.Show("Avval Sozlamalardan sinf kalitini yuklang.", "ClassroomGuard");
            return;
        }
        if(_busy || _polling){DashStatus.Text="Joriy tekshiruv tugashini kuting.";return;}
        _busy=true;RefreshMachines();
        NetResponse resp;
        try{resp=await _client.SendAsync(m,req);SyncEngine.Update(m,resp);}finally{_busy=false;}
        DashStatus.Text = $"{m.Name}: {resp.Message}";
        RefreshMachines();
    }

    private async Task PollAsync()
    {
        RefreshMachines();
        if(_polling || _busy || _sync is null || _discovery is null)return;
        _polling=true;
        try
        {
            await Task.WhenAll(_discovery.Machines.Where(m=>!m.IdentityConflict && DateTimeOffset.UtcNow-m.LastSeen<OfflineAfter && _config.DevicePins.ContainsKey(m.MachineId)).Select(m=>_sync.ReconcileAsync(m)));
            _=CollectReportsAsync();
            RefreshMachines();
        }
        catch(Exception ex){DashStatus.Text=ex.Message;}
        finally{_polling=false;RefreshMachines();}
    }
    private async void OnScreenLockAll(object sender,RoutedEventArgs e)=>await BulkAsync(NetCommand.LockScreen);
    private async void OnScreenUnlockAll(object sender,RoutedEventArgs e)=>await BulkAsync(NetCommand.UnlockScreen);
    private async void OnLockAll(object sender,RoutedEventArgs e)=>await BulkAsync(NetCommand.EnableStudent);
    private async void OnUnlockAll(object sender,RoutedEventArgs e)=>await BulkAsync(NetCommand.DisableStudent);
    private async Task BulkAsync(NetCommand command,bool selectedOnly=false)
    {
        if(_busy || _polling){DashStatus.Text="Tekshiruv yoki buyruq davom etmoqda. Yakunlanishini kuting.";return;}
        if(_client is null || _discovery is null){DashStatus.Text="Avval Sozlamalarda sinf kalitini yuklang.";return;}
        var requested=_discovery.Machines.Where(m=>selectedOnly?_selected.Contains(EndpointKey(m)):MatchesGroup(m)).ToList();
        var snapshot=TargetSnapshot.Freeze(selectedOnly?"Tanlangan":(_activeGroup.Length>0?_activeGroup:"Butun sinf"),requested,CanTarget);
        var machines=snapshot.Devices.ToList();
        var skipped=requested.Count-machines.Count;
        if(machines.Count==0){DashStatus.Text="Yuborish mumkin bo‘lgan PC yo‘q. Tafsilotlardan ulanish va ro‘yxatdan o‘tishni tekshiring.";return;}
        var label=command switch
        {
            NetCommand.LockScreen=>"Ekranlarni qulflash",NetCommand.UnlockScreen=>"Ekranlarni ochish",
            NetCommand.PauseTests=>"Faol testlarni pauza qilish",NetCommand.ResumeTests=>"Testlarni davom ettirish",
            NetCommand.DisableStudent=>"30 daqiqaga ruxsat berish",_=>"Ilovalarni cheklash"
        };
        var note=command switch
        {
            NetCommand.LockScreen=>"Qulf 60 daqiqada yoki aloqa uzilganda avtomatik yechiladi.",
            NetCommand.PauseTests=>"Vaqt to‘xtaydi. Yangi testlarga ta’sir qilmaydi.",
            NetCommand.UnlockScreen=>"Ilova cheklovlari o‘zgarmaydi.",_=>""
        };
        if(MessageBox.Show(this,$"{snapshot.Summary}.\n"+string.Join(", ",machines.Select(StudentLabel))+"\n\n"+note+" Davom etasizmi?",label,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _busy=true;RefreshMachines();
        try
        {
            using var slots=new SemaphoreSlim(6);
            var results=await Task.WhenAll(machines.Select(async m=>{await slots.WaitAsync();try{var r=await _client.SendAsync(m,new(){Command=command});SyncEngine.Update(m,r);return new SyncEngine.PushResult(m,r.Ok,r.Message);}finally{slots.Release();}}));
            ShowResults(label,results);
            DashStatus.Text+=$" · {skipped} ta yuborilmadi";
        }
        finally{_busy=false;RefreshMachines();}
    }
    private async void OnReconcile(object sender,RoutedEventArgs e)=>await PollAsync();

    // ---- push (sites + policies together) ---------------------------------
    private async void OnPushAll(object sender, RoutedEventArgs e)
    {
        if (_sync is null || _discovery is null)
        {
            MessageBox.Show("Avval Sozlamalardan sinf kalitini yuklang.", "ClassroomGuard");
            return;
        }
        if(_busy || _polling){PushStatus.Text="Tekshiruv tugagach qayta urinib ko‘ring.";return;}
        var state = CurrentIntent();
        state.SiteMode = SiteOff.IsChecked == true ? SiteBlockingMode.Off
                       : SiteWhite.IsChecked == true ? SiteBlockingMode.Whitelist
                       : SiteBlockingMode.Blacklist;
        state.Sites = SitesBox.Text.Split('\n').Select(s => s.Trim())
                        .Where(s => s.Length > 0).ToList();
        state.StudentModeActive = true;
        state.InstallBlocking = InstallChk.IsChecked == true;
        state.DownloadBlocking = DownloadChk.IsChecked == true;
        state.AppAllowListEnabled = AppAllowChk.IsChecked == true;
        state.AllowedApps = AppsBox.Text.Split('\n').Select(s => s.Trim())
                        .Where(s => s.Length > 0).ToList();
        try { state.Library = ParseLibrary(LibraryBox.Text); } catch(Exception ex) { MessageBox.Show(ex.Message); return; }
        state.Tests = ParseTestsJson(TestsJsonBox.Text, out var testsErr);
        if (testsErr is not null)
        {
            MessageBox.Show("Testlar JSON xato:\n" + testsErr, "ClassroomGuard",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            PolicyValidator.Validate(state);
            var savedTargets=_config.DevicePins.Keys.ToArray();
            var eligible=TargetSnapshot.Freeze("Butun sinf",_discovery.Machines,CanTarget);
            if (!savedTargets.Any()) throw new InvalidOperationException("Qurilmalarni ulang.");
            if(MessageBox.Show($"{savedTargets.Length} ta qurilma. Hozir {eligible.Devices.Length} ta, keyin {savedTargets.Length-eligible.Devices.Length} ta. Barcha ro‘yxatdan o‘tgan kompyuterlarda qoidalar va testlar almashtirilsinmi? Aloqa tiklanganda qolgan kompyuterlar ham yangilanadi. Alohida biriktirilgan testlar bekor bo‘ladi va o‘quvchi rejimi yoqiladi.","Barcha kompyuterlarni yangilash",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            _sync.SetDeviceIntended(savedTargets,state);_busy=true;
            var results=await _sync.PushAllAsync(eligible.Devices);
            PushStatus.Text=$"Saqlandi. Ulangan kompyuterlardan {results.Count(r=>r.Ok)}/{results.Count} tasi yangilandi. Qolganlari navbatda.";
            ShowResults("Qoidalar",results);
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Qoidalarni tekshiring");}
        finally{_busy=false;RefreshMachines();}
    }

    /// <summary>
    /// Parse lines of the form: kind|title|pathOrUrl|category
    /// kind = offline | online. Extra fields ignored; malformed lines skipped.
    /// </summary>
    private static List<LibraryItem> ParseLibrary(string text)
    {
        var list = new List<LibraryItem>();
        foreach (var line in text.Split('\n'))
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith('#')) continue;
            var parts = t.Split('|');
            if (parts.Length < 3) throw new ArgumentException("Malformed library row: " + t);
            var kind = parts[0].Trim().ToLowerInvariant();
            if (kind is not ("offline" or "online")) throw new ArgumentException("Invalid library kind: " + kind);
            list.Add(new LibraryItem
            {
                Kind = kind,
                Title = parts[1].Trim(),
                PathOrUrl = parts[2].Trim(),
                Category = parts.Length > 3 ? parts[3].Trim() : "",
            });
        }
        return list;
    }

    private static List<TestPackage> ParseTestsJson(string json, out string? error)
    {
        error = null;
        try
        {
            var text = (json ?? "").Trim();
            if (text.Length == 0) return new List<TestPackage>();
            var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var list = System.Text.Json.JsonSerializer.Deserialize<List<TestPackage>>(text, opts);
            if (list is null) { error = "Bo‘sh yoki noto‘g‘ri JSON."; return new(); }
            foreach (var t in list)
            {
                if (string.IsNullOrWhiteSpace(t.Id))
                    t.Id = Guid.NewGuid().ToString("N")[..8];
            }
            return list;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return new List<TestPackage>();
        }
    }

    private void OnLoadTestsJson(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "JSON (*.json)|*.json|All files (*.*)|*.*",
            Title = "Testlar JSON faylini tanlang",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if(new FileInfo(dlg.FileName).Length>2_000_000)throw new InvalidDataException("Fayl juda katta.");
            var list=ExamArchive.Parse(File.ReadAllText(dlg.FileName));
            if(MessageBox.Show(this,$"Joriy yuborish ro‘yxati {list.Count} ta test bilan almashtirilsinmi?","Testlarni yuklash",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            TestsJsonBox.Text=System.Text.Json.JsonSerializer.Serialize(list,new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
            TestsJsonStatus.Text = $"{list.Count} ta test yuklandi";
        }
        catch (Exception ex)
        {
            TestsJsonStatus.Text = ex.Message;
        }
    }

    private EnforcementState CurrentIntent() => _sync?.Intended ?? EnforcementState.FailClosedDefault();

    private void ShowResults(string title, IReadOnlyList<SyncEngine.PushResult> results)
    {
        var failures = results.Where(r => !r.Ok).ToList();
        DashStatus.Text = $"{title}: {results.Count - failures.Count}/{results.Count} ta javob olindi";
        PresentOperations(results);
        RefreshMachines();
    }

    // ---- settings ----------------------------------------------------------
    private void LoadSettingsIntoUi()
    {
        TgToken.Password = _config.TelegramBotToken;
        TgChat.Text = _config.TelegramChatId;
        LeaseBox.Text = _config.LeaseSeconds.ToString();
        PortBox.Text = _config.AnnouncePort.ToString();
        if (!string.IsNullOrEmpty(_config.ClassroomKeyBase64) && _config.ClassroomKeyBase64.Length >= 8)
            KeyPreview.Text = "Kalit saqlangan";
    }

    private void OnLoadKey(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Agentdagi classroom.key faylini tanlang" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var b64 = File.ReadAllText(dlg.FileName).Trim();
            _key = ClassroomKey.FromBase64(b64);
            _config.ClassroomKeyBase64 = b64;
            _config.Save();
            InitKeyAndServices();
            KeyPreview.Text = "Kalit saqlangan";
        }
        catch (Exception ex) { MessageBox.Show("Noto‘g‘ri kalit fayli: " + ex.Message); }
    }

    private void OnGenerateKey(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                "Yangi sinf kaliti yaratilsinmi?\n\nUni har bir agentga nusxalash kerak:\n%ProgramData%\\ClassroomGuard\\classroom.key",
                "Kalit yaratish", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var save=new SaveFileDialog{Filter="Classroom key|*.key",FileName="classroom.key"};
        if(save.ShowDialog()!=true)return;
        var k = ClassroomKey.Generate();
        File.WriteAllText(save.FileName,k.Base64);
        _config.ClassroomKeyBase64 = k.Base64;
        _config.Save();
        _key = k;
        InitKeyAndServices();
        KeyPreview.Text = "Kalit saqlangan";
        MessageBox.Show("Yangi kalit saqlandi.\nHar bir agentning classroom.key fayliga nusxa ko‘chiring.",
            "Sinf kaliti");
    }

    private void OnEnrollDevice(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog{Filter="Device enrollment|*.json",Multiselect=true};
        if(dialog.ShowDialog()!=true)return;
        try
        {
            var additions=new List<DeviceEnrollment>();
            foreach(var file in dialog.FileNames)
            {
                var device=System.Text.Json.JsonSerializer.Deserialize<DeviceEnrollment>(File.ReadAllText(file))??throw new InvalidDataException("Invalid enrollment file.");
                if(string.IsNullOrWhiteSpace(device.MachineId) || device.CertificateSha256.Length!=64 || !device.CertificateSha256.All(Uri.IsHexDigit))throw new InvalidDataException("Invalid fingerprint.");
                additions.Add(device);
            }
            if(MessageBox.Show(string.Join("\n",additions.Select(x=>$"{x.Name} · {x.MachineId}\nSHA256: {x.CertificateSha256}"))+"\n\nSertifikatlar administrator orqali olinganini tekshiring. Ushbu qurilmalar tasdiqlansinmi?","Qurilmalarni tasdiqlash",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            foreach(var d in additions)_config.DevicePins[d.MachineId]=d.CertificateSha256;
            _config.Save();InitKeyAndServices();SettingsStatus.Text=$"{additions.Count} ta sertifikat saqlandi.";
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Sertifikat qabul qilinmadi");}
    }

    private void OnShowCode(object sender, RoutedEventArgs e)
    {
        if (_key is null)
        {
            MessageBox.Show("Avval sinf kalitini yuklang.", "ClassroomGuard");
            return;
        }
        var id = UnlockMachineId.Text.Trim();
        if (id.Length == 0)
        {
            MessageBox.Show("Boshqaruv panelidan mashina ID kiriting.", "ClassroomGuard");
            return;
        }
        UnlockCode.Text = Totp.Now(_key.TotpSeed(id));
    }

    private async void TestTelegram(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrWhiteSpace(TgToken.Password)||string.IsNullOrWhiteSpace(TgChat.Text)){SettingsStatus.Text="Token va Chat ID kiriting.";return;}
        var (ok,_)=await _telegram.SendAsync(TgToken.Password.Trim(),TgChat.Text.Trim(),"ClassroomGuard admin connected.");
        SettingsStatus.Text=ok?"Sinov xabari yuborildi.":"Yuborilmadi. Token, Chat ID va aloqani tekshiring.";
    }
    private void OnSaveSettings(object sender, RoutedEventArgs e)
    {

        try
        {
        if(!int.TryParse(PortBox.Text.Trim(),out var validPort) || validPort is <1024 or >65535) { MessageBox.Show("Port 1024–65535 oralig‘ida bo‘lsin.");return; }
        if(!int.TryParse(LeaseBox.Text,out var seconds) || seconds is <30 or >300){SettingsStatus.Text="30–300 soniya kiriting.";return;}
        _config.LeaseSeconds=seconds;
        _config.TelegramBotToken = TgToken.Password.Trim();
        _config.TelegramChatId = TgChat.Text.Trim();
        if (int.TryParse(PortBox.Text.Trim(), out var p)) _config.AnnouncePort = p;
        _config.Save();
        SettingsStatus.Text = "Saqlandi.";
        InitKeyAndServices();

        }
        catch(Exception ex){MessageBox.Show("Sozlamalar saqlanmadi: "+ex.Message);}

    }
}
