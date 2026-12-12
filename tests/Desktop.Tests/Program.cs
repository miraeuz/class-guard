using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassroomGuard.Desktop.Linux;

AppBuilder.Configure<DesktopApp>()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions())
    .SetupWithoutStarting();
foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
{
    Application.Current!.RequestedThemeVariant = theme;
    foreach (var role in Enum.GetValues<DesktopRole>())
    {
        var window = DesktopApp.CreateWindow(role);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (!window.IsVisible || window.ActualThemeVariant != theme) throw new InvalidOperationException("Window or theme mismatch");
        var button = window.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="CloseWorkspace");
        if (button.Bounds.Height < 44 || button.Bounds.Width < 44) throw new InvalidOperationException("Close control too small");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        if (window.IsVisible) throw new InvalidOperationException("Window failed to close");
        Console.WriteLine($"PASS {role} · {theme} · open, arrange and close");
    }
}
