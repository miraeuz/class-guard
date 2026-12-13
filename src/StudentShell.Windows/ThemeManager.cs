// Shared WPF adapter. Regenerate the two copies with python scripts/theme.py.
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ClassroomGuard.Core;
namespace ClassroomGuard.StudentShell;
internal static class ThemeManager
{
    public static string Mode {get;private set;}="system";
    public static bool Dark {get;private set;}
    private static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard","StudentShell-theme.txt");
    public static string Label => Mode switch { "light"=>"Kun", "dark"=>"Tun", _=>"Tizim" };
    public static void Load()
    {
        try { Mode=File.ReadAllText(PathName).Trim() switch { "dark"=>"dark","light"=>"light",_=>"system" }; }
        catch(IOException){Mode="system";}
        catch(UnauthorizedAccessException){Mode="system";}
        Apply();
    }
    public static void Toggle()
    {
        Mode=Mode switch { "system"=>Dark?"light":"dark", "dark"=>SystemDark()?"system":"light", _=>SystemDark()?"dark":"system" };
        Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName,Mode);
    }
    public static void Choose(System.Windows.Controls.Button source,Action changed)
    {
        var menu=new System.Windows.Controls.ContextMenu{PlacementTarget=source};
        menu.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty,"BgCard");
        menu.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty,"Text");
        foreach(var option in new[]{("system","Tizim"),("light","Kun"),("dark","Tun")})
        {
            var item=new System.Windows.Controls.MenuItem { Header=option.Item2,IsCheckable=true,IsChecked=Mode==option.Item1,MinHeight=44 };
            item.Click+=(_,_)=>{
                Mode=option.Item1;Apply();changed();
                try{Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);File.WriteAllText(PathName,Mode);}
                catch(Exception ex){MessageBox.Show("Ko‘rinish saqlanmadi. "+ex.Message);}
            };
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    private static bool SystemDark()
    {
        try { return (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0; }
        catch { return false; }
    }
    public static void Apply()
    {
        Dark=SystemParameters.HighContrast ? SystemColors.WindowColor.R<128 : Mode=="dark" || (Mode=="system" && SystemDark());
        var resources=Application.Current.Resources;
        foreach(var (key,pair) in ThemeColors.Colors)
        {
            var color=SystemParameters.HighContrast ? key switch
            {
                "Accent" or "AccentHover" or "HeaderBg" => SystemColors.HighlightColor,
                "OnAccent" or "HeaderText" or "HeaderTextMuted" => SystemColors.HighlightTextColor,
                "BgApp" or "BgCard" or "BgInput" or "BgSidebar" or "BgHover" or "BgNavActive" or "AccentSoft" or "SuccessSoft" or "WarningSoft" or "DangerSoft" or "TeacherTint" or "StudentTint" => SystemColors.WindowColor,
                _=>SystemColors.WindowTextColor
            } : (Color)ColorConverter.ConvertFromString(Dark?pair.Dark:pair.Light);
            if(resources[key] is SolidColorBrush current && !current.IsFrozen)current.Color=color;
            else resources[key]=new SolidColorBrush(color);
        }
        resources["HeroGradient"]=resources["BgCard"];
    }
    public static System.Drawing.Color WebSurface()
    {
        var color=((SolidColorBrush)Application.Current.Resources["BgCard"]).Color;
        return System.Drawing.Color.FromArgb(255,color.R,color.G,color.B);
    }
}
