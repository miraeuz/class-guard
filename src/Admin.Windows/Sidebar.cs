using System.Windows;
using System.Windows.Controls;
namespace ClassroomGuard.Admin;
public partial class MainWindow
{
    private bool _sidebarCollapsed;
    private void UpdateThemeButton()
    {
        ThemeButton.Content=ThemeManager.Dark?(_sidebarCollapsed?"☀":"☀ Kun"):(_sidebarCollapsed?"☾":"☾ Tun");
        ThemeButton.Padding=new Thickness(_sidebarCollapsed?6:10,9,_sidebarCollapsed?6:10,9);
    }
    private void OnToggleAdminSidebar(object sender,RoutedEventArgs e)
    {
        _sidebarCollapsed=!_sidebarCollapsed;
        AdminSidebarColumn.Width=new GridLength(_sidebarCollapsed?76:216);
        AdminSidebarBrand.Visibility=AdminSidebarFooter.Visibility=_sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;
        UpdateThemeButton();
        foreach(var button in new[]{NavDash,NavBank,NavResults,NavPush,NavSettings,NavActions,NavMessages,NavDevices,NavHistory})
        {
            if(button.Content is not StackPanel panel || panel.Children.Count<2)continue;
            var label=(TextBlock)panel.Children[1];button.ToolTip=label.Text;label.Visibility=_sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;
            ((FrameworkElement)panel.Children[0]).Margin=new Thickness(0,0,_sidebarCollapsed?0:10,0);
            button.Padding=new Thickness(12);
        }
    }
}
