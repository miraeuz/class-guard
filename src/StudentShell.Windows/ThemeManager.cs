using System.IO;
using System.Windows;
using System.Windows.Media;
namespace ClassroomGuard.StudentShell;
internal static class ThemeManager
{
    public static bool Dark { get; private set; }
    private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomGuard","StudentShell-theme.txt");
    private static readonly Dictionary<string,(string Light,string Dark)> Colors=new()
    {
        ["AccentText"]=("#5B32C6","#CEBBFF"),
        ["BgApp"]=("#F5F3FC","#10121E"),
        ["BgCard"]=("#FFFFFF","#1C2033"),
        ["BgInput"]=("#FAF9FE","#252A40"),
        ["Border"]=("#E5DFF2","#414962"),
        ["Text"]=("#211A38","#F3F2FA"),
        ["TextSecondary"]=("#514763","#D1CEE1"),
        ["TextMuted"]=("#645974","#B0ACC5"),
        ["Accent"]=("#5B32C6","#6740CC"),
        ["AccentHover"]=("#5427BD","#5934B2"),
        ["AccentSoft"]=("#EEE7FF","#352957"),
        ["Success"]=("#086648","#68E0BA"),
        ["SuccessSoft"]=("#D1FAE5","#163E39"),
        ["Danger"]=("#B42340","#FFA5B3"),
        ["DangerSoft"]=("#FEE2E2","#492A38"),
        ["StudentTint"]=("#EEE7FF","#29243E"),
        ["TeacherTint"]=("#E9F7F4","#193737"),
        ["HeaderBg"]=("#26194A","#26194A"),
        ["HeaderText"]=("#F1F5F9","#F1F5F9"),
        ["HeaderTextMuted"]=("#D6C8EE","#D6C8EE"),
        ["TassleAccent"]=("#38BDF8","#38BDF8")
    };
    public static void Load() { try { Dark=File.ReadAllText(FilePath).Trim()=="dark"; } catch { Dark=false; } Apply(); }
    public static void Toggle() { Dark=!Dark;Apply();Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);File.WriteAllText(FilePath,Dark?"dark":"light"); }
    private static void Apply()
    {
        foreach (var (key,pair) in Colors)
        {
            var color=(Color)ColorConverter.ConvertFromString(Dark ? pair.Dark : pair.Light);
            var resources=Application.Current.Resources;
            if (resources[key] is SolidColorBrush brush && !brush.IsFrozen) brush.Color=color;
            else resources[key]=new SolidColorBrush(color);
        }
        Application.Current.Resources["HeroGradient"]=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(Dark?"#302747":"#EEE5FF"),(Color)ColorConverter.ConvertFromString(Dark?"#193737":"#E0F5F5"),45);
    }
}
