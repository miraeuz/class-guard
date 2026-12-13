using System.Net;
using System.Security.Cryptography.X509Certificates;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.I18n;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;

namespace ClassroomGuard.Desktop.Linux;

internal static class TeacherWorkspace
{
    internal static void Add(Window window,StackPanel panel,TextBlock health)
    {
        static string T(string uz,string ru,string en)=>Loc.Current switch{"ru"=>ru,"en"=>en,_=>uz};
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard","teacher");
        var roster=new Dictionary<string,(MachineInfo Device,CheckBox Select,TextBlock Status)>();
        X509Certificate2? cert=null;
        LeaseClient? client=null;
        AdminClient? transport=null;
        var pins=new Dictionary<string,string>();
        bool running=false;
        window.Width=960;window.Height=780;
        var instructions=new TextBlock{TextWrapping=TextWrapping.Wrap};
        var list=new StackPanel { Spacing=8 };
        var actions=new WrapPanel();
        var commandBar=new WrapPanel();
        var report=new TextBlock { TextWrapping=TextWrapping.Wrap };
        TextBox Input(string name,bool secret=false)
        {
            var box=new TextBox { Watermark=name,MinHeight=44,MaxLength=512,PasswordChar=secret?'●':'\0' };
            AutomationProperties.SetName(box,name);return box;
        }
        Button Command(string name,Func<Task> run)
        {
            var button=new Button {Content=name,MinHeight=44,Margin=new Thickness(0,0,8,4)};
            button.Click+=async (_,_) =>
            {
                if(running)return;
                running=true;button.IsEnabled=false;
                try{await run();}
                catch(Exception e){report.Text=e is System.Security.Cryptography.CryptographicException?
                    T("Shaxsiy parolni tekshiring.","Проверьте личный пароль.","Check the personal passphrase."):e.Message;}
                finally{running=false;button.IsEnabled=true;}
            };
            return button;
        }
        var identity=Input(T("Shaxsiy parol · 12+ belgi","Личный пароль · от 12 символов","Personal passphrase · 12+ characters"),true);
        var password=Input(T("Sinf paroli","Пароль класса","Classroom passphrase"),true);
        var entry=Input(T("IPv4   |   ID   |   SHA-256   |   Nomi","IPv4   |   ID   |   SHA-256   |   Имя","IPv4   |   ID   |   SHA-256   |   Name"));
        var message=Input(T("Xabar","Сообщение","Message"));message.MaxLength=280;
        panel.Children.Add(identity);panel.Children.Add(password);
        panel.Children.Add(Command(T("Profilni ochish","Открыть профиль","Open profile"),async ()=>
        {
            if(client!=null)throw new InvalidOperationException(T("Profil ochilgan.","Профиль открыт.","Profile already open."));
            var personal=identity.Text??"";var room=password.Text??"";
            identity.Text=password.Text="";
            if(personal==room)throw new ArgumentException(T("Ikki xil parol ishlating.","Введите разные пароли.","Use two different passphrases."));
            var key=await Task.Run(()=>OperatorProfile.Classroom(room));
            cert=await Task.Run(()=>OperatorProfile.Open(path,personal));
            transport=new AdminClient(key,pins,cert);
            client=new LeaseClient(transport);
            instructions.Text=Path.Combine(path,"teacher.cer")+"\nSHA-256  "+DeviceIdentity.Fingerprint(cert);
            entry.IsEnabled=true;
        }));
        entry.IsEnabled=false;
        panel.Children.Add(instructions);
        panel.Children.Add(entry);
        actions.Children.Add(Command(T("Qurilmani qo‘shish","Добавить устройство","Add computer"),()=>
        {
            if(client==null)throw new InvalidOperationException(T("Profilni oching.","Откройте профиль.","Open your profile."));
            var f=(entry.Text??"").Split('|',StringSplitOptions.TrimEntries);
            if(f.Length!=4 || !IPAddress.TryParse(f[0],out var ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork ||
                f[1].Length is 0 or >100 || f[2].Length!=64 || !f[2].All(Uri.IsHexDigit) || f[3].Length==0 || roster.ContainsKey(f[1]))
                throw new ArgumentException("IPv4 | ID | SHA-256 | "+T("Nomi","Имя","Name"));
            var device=new MachineInfo{Ip=ip.ToString(),Port=8787,MachineId=f[1],Name=f[3]};
            transport!.Enroll(device.MachineId,f[2]);
            pins.Add(device.MachineId,f[2]);
            var select=new CheckBox {Content=f[3]+"   ·   "+ip,MinHeight=44};
            var state=new TextBlock{Text="◇ Unverified",TextWrapping=TextWrapping.Wrap};
            list.Children.Add(new StackPanel {Children={select,state}});
            roster.Add(f[1],(device,select,state));entry.Text="";
            return Task.CompletedTask;
        }));
        var linkInput=Input("https://");panel.Children.Add(linkInput);
        async Task Send(NetCommand command)
        {
            if(client==null)return;
            var send=client;
            var chosen=roster.Values.Where(r=>command==NetCommand.GetStatus || r.Select.IsChecked==true).ToArray();
            var text=message.Text?.Trim();
            var link=new ClassroomGuard.Core.Resources.ResourceLink(linkInput.Text?.Trim()??"");
            if(command==NetCommand.OpenLink && !ClassroomGuard.Core.Resources.ResourcePolicy.TryUrl(link.Url,out _))
                throw new ArgumentException("HTTP / HTTPS");
            if(command==NetCommand.Announce && string.IsNullOrEmpty(text))return;
            using var slots=new SemaphoreSlim(6);
            await Task.WhenAll(chosen.Select(async row=>
            {
                var m=row.Device;
                if(command!=NetCommand.GetStatus && !DashboardTargeting.CanTarget(m,pins,DateTimeOffset.UtcNow))
                {row.Status.Text="◇ Unverified";return;}
                await slots.WaitAsync();
                try
                {
                    if(command==NetCommand.OpenLink && !ClassroomGuard.Core.Resources.ResourcePolicy.Allowed(link,m.ReportedState,m.Health?.WebExam))
                    {row.Status.Text="Blocked";return;}
                    var response=await send.SendAsync(m,new(){Command=command,Link=command==NetCommand.OpenLink?link:null,Announcement=command==NetCommand.Announce?text:null});
                    SyncEngine.Update(m,response);
                    row.Status.Text=response.Ok ? "✓ "+response.Message : "◇ Unverified · "+response.Message;
                }
                finally{slots.Release();}
            }));
            health.Text=$"{roster.Values.Count(r=>DashboardTargeting.CanTarget(r.Device,pins,DateTimeOffset.UtcNow))} / {roster.Count}   ·   "+T("tasdiqlangan","подтверждено","verified");
        }
        actions.Children.Add(Command(T("Tekshirish","Проверить","Check devices"),()=>Send(NetCommand.GetStatus)));
        panel.Children.Add(actions);panel.Children.Add(report);panel.Children.Add(list);panel.Children.Add(message);
        commandBar.Children.Add(Command(T("Tanlanganlarga yuborish","Отправить выбранным","Message selected"),()=>Send(NetCommand.Announce)));
        commandBar.Children.Add(Command(T("Tanlangan ekranlarni ochish","Открыть экраны","Unblank selected"),()=>Send(NetCommand.UnlockScreen)));
        commandBar.Children.Add(Command(T("Havola yuborish","Открыть ссылку","Open link"),()=>Send(NetCommand.OpenLink)));
        panel.Children.Add(commandBar);
        window.Closed+=(_,_)=>{client?.Dispose();cert?.Dispose();};
    }
}
