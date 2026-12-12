using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;
using ClassroomGuard.Core.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
namespace ClassroomGuard.Admin;

public partial class MainWindow
{
    private readonly Dictionary<string, Action> shortcuts=new();
    private readonly Dictionary<string, MachineInfo> unresolved=new();
    private readonly AtomicJsonStore<List<string>> snippets = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard","messages.json"),
        ()=>new(),NullLogger.Instance);
    private string diagnostic="";
    private Func<Task>? retry;
    private string helpKey="";

    private Button ActionButton(string label, Action action, bool primary=false)
    {
        var b=new Button { Content=label,Style=(Style)FindResource(primary?"BtnPrimary":"BtnSecondary"),
            Padding=new Thickness(12,8,12,8),MinHeight=44,MinWidth=44 };
        AutomationProperties.SetName(b,label);
        b.Click+=(_,_)=>action();
        return b;
    }

    private void InitializeWorkspace()
    {
        void Shortcut(string title,Action action,bool primary=false)
        {
            shortcuts.Add(title,action);
            QuickBar.Children.Add(ActionButton(title,action,primary));
        }
        Shortcut("Ilova filtri",()=>OpenResource("focus"));
        Shortcut("Imtihon",()=>OpenResource("exam"),true);
        Shortcut("Havola",()=>OpenResource("link"));
        Shortcut("Ekranni yopish",async ()=>await DispatchScope(NetCommand.LockScreen,"Ekranni yopish"));
        Shortcut("Xabar",()=>OnNav(NavMessages,new()));
        Shortcut("Yakunlash",()=>OnStopSessions(this,new()));
        shortcuts["Qurilmalar va ulanish"]=()=>OnNav(NavDevices,new());
        shortcuts["Testlar bazasi"]=()=>OnNav(NavBank,new());
        shortcuts["Natijalar"]=()=>OnNav(NavResults,new());
        shortcuts["Faoliyat tarixi"]=()=>OnNav(NavHistory,new());
        shortcuts["Sozlamalar"]=()=>GoSettings(this,new());
        shortcuts["Ekranni ochish"]=async ()=>await DispatchScope(NetCommand.UnlockScreen,"Ekranni ochish");
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control){OnPalette(this,new());e.Handled=true;}
            if(e.Key==Key.Escape && OperationPanel.IsVisible){HideOperations(this,new());e.Handled=true;}
        };
        Loaded+=(_,_)=> { if (_key==null || _config.DevicePins.Count==0) OnNav(NavDevices,new()); };
    }

    private void OpenResource(string name)
    {
        if (name is "exam" or "link") { ShowResource(name); return; }
        OnNav(NavPush,new());
        var input=name=="focus"?AppsBox:LibraryBox;
        input.BringIntoView();
        input.Focus();
    }

    private void GoSettings(object sender,RoutedEventArgs e)=>OnNav(NavSettings,e);
    private void OnLayoutChange(object sender,SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        _renderKey="";RefreshMachines();
    }
    private void OnPalette(object sender,RoutedEventArgs e)
    {
        var panel=new DockPanel { Margin=new Thickness(16) };
        var search=new TextBox { MinHeight=44,Margin=new Thickness(0,0,0,8) };
        AutomationProperties.SetName(search,"Amal qidiring");
        DockPanel.SetDock(search,Dock.Top);panel.Children.Add(search);
        var list=new ListBox { BorderThickness=new Thickness(0) };
        list.SetResourceReference(BackgroundProperty,"BgCard");
        list.SetResourceReference(ForegroundProperty,"Text");
        panel.Children.Add(list);
        var dialog=new Window { Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Amal qidiring",
            Content=panel,Width=440,Height=420,ShowInTaskbar=false };
        dialog.SetResourceReference(BackgroundProperty,"BgCard");
        dialog.SetResourceReference(ForegroundProperty,"Text");
        void Filter()
        {
            list.Items.Clear();
            foreach(var key in shortcuts.Keys.Where(s=>s.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
                list.Items.Add(new ListBoxItem { Content=key,MinHeight=44,VerticalContentAlignment=VerticalAlignment.Center });
            if(list.Items.Count>0)list.SelectedIndex=0;
        }
        void Choose(){if(list.SelectedItem is ListBoxItem item && item.Content is string action){dialog.Close();shortcuts[action]();}}
        search.TextChanged+=(_,_)=>Filter();list.MouseDoubleClick+=(_,_)=>Choose();
        dialog.PreviewKeyDown+=(_,key)=>
        {
            if(key.Key==Key.Escape)dialog.Close();
            else if(key.Key==Key.Enter){key.Handled=true;Choose();}
            else if(key.Key==Key.Down && search.IsKeyboardFocused)list.Focus();
        };
        Filter();dialog.Loaded+=(_,_)=>search.Focus();dialog.ShowDialog();
    }

    private void UpdateWorkspace()
    {
        var all=_discovery?.Machines.ToArray()??Array.Empty<MachineInfo>();
        int ready=all.Count(CanTarget);
        HealthLabel.Text=$"{ready}/{all.Length} tayyor";
        FirstStep.Text=(_key is null?"1 / 3    Sinf kalitini sozlang.":
            _config.DevicePins.Count==0?"2 / 3    Qurilmadagi device-enrollment.json faylini tekshiring va Sozlamalarga kiriting.":
            all.Length==0?"3 / 3    Agent topilmadi. Tarmoq, xizmat va portni tekshiring.":
            ready==0?"3 / 3    O‘qituvchi sertifikati, kalit va qurilma identifikatorlarini tekshiring.":
            $"{ready} ta qurilma tasdiqlandi.")+
            "\n\nO‘qituvchi sertifikati · %APPDATA%\\ClassroomGuard\\teacher.cer\nSHA-256    "+DeviceIdentity.Fingerprint(_identity);
        if(PageDevices.IsVisible)
            DeviceList.Text=string.Join("\n\n",all.Select(m=>$"{StudentLabel(m)}   ·   {m.Ip}   ·   {DescribeStatus(m)}   ·   {Age(m)}{ResourceStatus(m)}"));
        var active=all.Where(m=>m.Health?.Sessions.Count>0).ToList();
        foreach(var m in all.Where(CanTarget))
            if(unresolved.TryGetValue(m.MachineId,out var old) && m.LastVerified>old.LastVerified && m.Health?.Sessions.Count==0 && m.Health.Healthy)
                unresolved.Remove(m.MachineId);
        int owned=_leaseClient?.Owned().Count??0;
        SessionBar.Visibility=active.Count+owned+unresolved.Count>0?Visibility.Visible:Visibility.Collapsed;
        SessionSummary.Text=$"Sessiyalar · {active.Count} ta qurilma   /   sizniki {owned}   /   tiklash kutilmoqda {unresolved.Count}";
        StopSessions.IsEnabled=owned>0 && !_busy;
        var calls=all.Where(m=>CanTarget(m)&&m.Health?.HelpRequested==true).ToArray();
        var key=string.Join("|",calls.Select(m=>EndpointKey(m)+m.Health?.HelpRequestedAt));
        if(helpKey==key && HelpQueue.Children.Count>0)return;
        helpKey=key;HelpQueue.Children.Clear();
        if(calls.Length==0)HelpQueue.Children.Add(new TextBlock { Text="Hozircha so‘rov yo‘q." });
        foreach(var m in calls)
        {
            var row=new WrapPanel();
            row.Children.Add(ActionButton($"{StudentLabel(m)} · Qabul qilish",async ()=>await SendOne(m,new(){Command=NetCommand.AcknowledgeHelp})));
            row.Children.Add(ActionButton("Hozir boraman",async ()=>await DispatchScope(NetCommand.Announce,"Javob","Hozir boraman.",new[]{m})));
            HelpQueue.Children.Add(row);
        }
    }

    private void LoadMessages()
    {
        SavedActions.Children.Clear();
        var messages=snippets.Load();
        if(messages.Count==0)SavedActions.Children.Add(new TextBlock { Text="Xabarlar bo‘limida namuna saqlang." });
        foreach(var text in messages)
        {
            var row=new WrapPanel();
            row.Children.Add(ActionButton(text.Length>66?text[..66]+"…":text,()=>{AnnouncementText.Text=text;OnNav(NavMessages,new());}));
            row.Children.Add(ActionButton("Olib tashlash",()=>{try{messages.Remove(text);snippets.Save(messages);LoadMessages();}catch(Exception ex){DashStatus.Text=ex.Message;}}));
            SavedActions.Children.Add(row);
        }
    }
    private void SaveMessage(object sender,RoutedEventArgs e)
    {
        var message=AnnouncementText.Text.Trim();
        if (message.Length==0 || message.Any(char.IsControl)){DashStatus.Text="Bir satrli xabar kiriting.";return;}
        try {snippets.Save(snippets.Load().Prepend(message).Distinct().Take(30).ToList());DashStatus.Text="Amallarga saqlandi.";}
        catch(Exception ex){DashStatus.Text=ex.Message;}
    }
    private async void OnSendNotice(object sender,RoutedEventArgs e)
    {
        var message=AnnouncementText.Text.Trim();
        if (message.Length==0 || message.Any(char.IsControl)){DashStatus.Text="Bir satrli xabar kiriting.";return;}
        await DispatchScope(NetCommand.Announce,"Xabar",message);
    }

    private TargetSnapshot FreezeScope(IEnumerable<MachineInfo>? exact=null)
    {
        var all=_discovery?.Machines??Array.Empty<MachineInfo>();
        return exact is not null ? TargetSnapshot.Freeze("Qurilmalar",exact,CanTarget) : ScopeBox.SelectedIndex switch
        {
            1=>TargetSnapshot.Freeze("Guruh · "+_activeGroup,all.Where(m=>_activeGroup.Length>0 && MatchesGroup(m)),CanTarget),
            2=>TargetSnapshot.Freeze("Butun sinf",all,CanTarget),
            _=>TargetSnapshot.Freeze("Tanlangan",all.Where(m=>_selected.Contains(EndpointKey(m))),CanTarget)
        };
    }

    private async Task DispatchScope(NetCommand command,string label,string? text=null,IEnumerable<MachineInfo>? exact=null)
    {
        if (_busy || _client==null) {DashStatus.Text="Ulanishni tekshiring yoki joriy amal tugashini kuting.";return;}
        var snapshot=FreezeScope(exact);
        if(snapshot.Devices.Length==0){DashStatus.Text="Tayyor kompyuter tanlang yoki doirani o‘zgartiring.";return;}
        if(MessageBox.Show(this,snapshot.Summary+"\n"+string.Join(", ",snapshot.Devices.Select(StudentLabel))+
            "\n"+(text??label)+"\nDavom etasizmi?",label,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        await RunOperations(label,snapshot.Devices.Select(m=>(m,new NetRequest {Command=command,Announcement=text})).ToArray());
    }

    private async void OnStopSessions(object sender,RoutedEventArgs e)
    {
        if(_busy || _leaseClient==null)return;
        var owned=_leaseClient.Owned();
        if(owned.Count==0){DashStatus.Text="Siz boshlagan faol sessiya yo‘q.";return;}
        foreach(var entry in owned)
        {
            _leaseClient.StopRenewing(entry.Device.MachineId,entry.Ids);
            var current=_discovery?.Machines.FirstOrDefault(m=>m.MachineId==entry.Device.MachineId);
            unresolved[entry.Device.MachineId]=(current??entry.Device).Snapshot();
        }
        await RunOperations("Tiklash",owned.Select(entry=>(entry.Device,new NetRequest { Command=NetCommand.StopOwned,Renew=entry.Ids.ToList() })).ToArray());
    }

    private async Task RunOperations(string label,(MachineInfo Device,NetRequest Request)[] requests)
    {
        if (_client==null || _busy) return;
        var client=_client;
        _busy=true;int completed=0;RefreshMachines();
        try
        {
            using var slots=new SemaphoreSlim(6);
            var results=await Task.WhenAll(requests.Select(async pair=>
            {
                await slots.WaitAsync();
                try
                {
                    var m=pair.Device;
                    var response=await client.SendAsync(m,pair.Request);
                    var live=_discovery?.Machines.FirstOrDefault(x=>EndpointKey(x)==EndpointKey(m));
                    if(live!=null && response.Machine!=null)SyncEngine.Update(live,response);
                    DashStatus.Text=$"{label}   {++completed} / {requests.Length}";
                    return new SyncEngine.PushResult(m,response.Ok,response.Message);
                }
                finally { slots.Release(); }
            }));
            ShowResults(label,results);
            var failed=requests.Where((p,i)=>!results[i].Ok).ToArray();
            if(failed.Length>0 && failed.All(p=>p.Request.Command!=NetCommand.Announce))
            {
                RetryButton.IsEnabled=true;
                retry=()=>RunOperations(label,failed);
            }
        }
        catch(Exception ex){DashStatus.Text="Amal tugamadi. Ulanishni tekshiring.";diagnostic=ex.Message;}
        finally{_busy=false;RefreshMachines();}
    }
    private void PresentOperations(IReadOnlyList<SyncEngine.PushResult> results)
    {
        retry=null;RetryButton.IsEnabled=false;
        diagnostic=string.Join("\n",results.Select(r=>$"{r.Machine.Name} · {r.Message}"));
        OperationList.ItemsSource=results.Select(r=>$"{StudentLabel(r.Machine)}    {(r.Ok?"✓  "+r.Message:"!  Tekshiring · Tafsilotlarni nusxalang")}").ToArray();
        ShowOperations(this,new());
    }
    private void ShowOperations(object sender,RoutedEventArgs e)=>OperationPanel.Visibility=Visibility.Visible;
    private void HideOperations(object sender,RoutedEventArgs e)=>OperationPanel.Visibility=Visibility.Collapsed;
    private async void RetryOperations(object sender,RoutedEventArgs e) { if(!_busy && retry!=null)await retry(); }
    private void CopyOperations(object sender,RoutedEventArgs e)
    {
        try{Clipboard.SetText(diagnostic);DashStatus.Text="Tafsilotlar nusxalandi.";}
        catch{DashStatus.Text="Nusxalanmadi. Qayta urining.";}
    }
}
