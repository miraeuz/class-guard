using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using ClassroomGuard.Core.I18n;

namespace ClassroomGuard.Desktop.Linux;

public enum DesktopRole { Teacher, Student }

public sealed class DesktopApp : Application
{
    private static DesktopRole role;
    private static bool smoke;

    public static int Run(DesktopRole selectedRole, string[] args)
    {
        if (!OperatingSystem.IsLinux()) return 2;
        if (args.Length > 0 && args is not ["--smoke"]) return 2;
        role = selectedRole;
        smoke = args is ["--smoke"];
        return AppBuilder.Configure<DesktopApp>().UsePlatformDetect()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
    }

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Default;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = CreateWindow(role);
            desktop.MainWindow = window;
            if (smoke)
            {
                window.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    Console.WriteLine($"Opened {role} · {window.Title}");
                    desktop.Shutdown(0);
                }, DispatcherPriority.Background);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static Window CreateWindow(DesktopRole role)
    {
        var teacher = role == DesktopRole.Teacher;
        static string T(string uz, string ru, string en) => Loc.Current switch
        {
            "ru" => ru, "en" => en, _ => uz
        };
        var name = teacher ? T("O‘qituvchi", "Учитель", "Teacher") : T("O‘quvchi", "Ученик", "Student");
        var window = new Window
        {
            Title = $"ClassroomGuard · {name}", Width = 620, Height = 350,
            MinWidth = 400, MinHeight = 290, WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        var heading = new TextBlock
        {
            Text = name, FontSize = 30, FontWeight = FontWeight.SemiBold
        };
        var state = new TextBlock
        {
            Text = T("Tasdiqlanmagan", "Не проверено", "Unverified"),
            FontSize = 18, FontWeight = FontWeight.SemiBold
        };
        AutomationProperties.SetName(state, T("Qurilma holati", "Состояние устройства", "Device status") + " · " + state.Text);
        var description = teacher
            ? T("Profilni oching. Qurilma sertifikatini administrator bilan tekshiring.",
                "Откройте профиль и сверьте отпечаток с администратором.",
                "Open your profile and verify the device fingerprint with your administrator.")
            : T("Ekran kuzatuvi o‘chirilgan. Dastur hozir hech qanday cheklov qo‘llamaydi.",
                "Просмотр экрана отключён. Приложение сейчас не применяет ограничений.",
                "Screen viewing is off. This application is applying no restrictions.");
        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(28) };
        panel.Children.Add(new TextBlock { Text = "ClassroomGuard  /  Linux", FontSize = 14 });
        panel.Children.Add(heading);
        panel.Children.Add(state);
        panel.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, FontSize = 16 });
        if(teacher)TeacherWorkspace.Add(window,panel,state);
        var close = new Button
        {
            Name="CloseWorkspace", Content = T("Yopish", "Закрыть", "Close"), MinHeight = 44, MinWidth = 96,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0)
        };
        close.Click += (_, _) => window.Close();
        panel.Children.Add(close);
        window.Content = new ScrollViewer { Content = panel };
        return window;
    }
}
