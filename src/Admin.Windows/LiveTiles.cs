using System.Windows;
using System.Windows.Controls;
using ClassroomGuard.Core.Net;
namespace ClassroomGuard.Admin;

public partial class MainWindow
{
    private static string Age(MachineInfo m)
    {
        if(m.LastVerified==default)return "Tasdiq yo‘q";
        var elapsed=DateTimeOffset.UtcNow-m.LastVerified;
        return elapsed.TotalSeconds<60?$"{Math.Max(0,(int)elapsed.TotalSeconds)} s oldin":$"{(int)elapsed.TotalMinutes} daq oldin";
    }
    private bool FilterMatches(MachineInfo m)=>TileFilter.SelectedIndex switch
    {
        1=>CanTarget(m),2=>!IsOnline(m),3=>IsOnline(m)&&!CanTarget(m),4=>m.Health?.HelpRequested==true,_=>true
    };
    private List<MachineInfo> FilterMachines(List<MachineInfo> list)
    {
        var filtered=list.Where(FilterMatches);
        return (TileSort.SelectedIndex switch
        {
            1=>filtered.OrderByDescending(m=>m.Health?.HelpRequested==true).ThenBy(StudentLabel),
            2=>filtered.OrderByDescending(m=>m.LastVerified),
            _=>filtered.OrderBy(StudentLabel)
        }).ToList();
    }

    private sealed record Tile(MachineInfo Machine, Border Card, CheckBox Name,TextBlock State,TextBlock Info,
        Button Screen,Button Help,WrapPanel Buttons,StackPanel Body);
    private readonly Dictionary<string,Tile> tiles=new();
    private Tile NewTile(MachineInfo m)
    {
        var key=EndpointKey(m);
        var name=new CheckBox { Margin=new Thickness(0),MinHeight=44,FontSize=16,FontWeight=FontWeights.SemiBold,VerticalContentAlignment=VerticalAlignment.Center };
        name.Click+=(_,_)=>{if(name.IsChecked==true)_selected.Add(key);else _selected.Remove(key);UpdateSelection();};
        var state=new TextBlock {TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold};
        var info=new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,8) };
        info.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var details=ActionButton("Tafsilotlar",()=>SelectDetails(m));
        var screen=ActionButton("Yopish",async ()=>await SendOne(m,new(){Command=m.Health?.ScreenLocked==true?NetCommand.UnlockScreen:NetCommand.LockScreen}),true);
        var help=ActionButton("Yordam",async ()=>await SendOne(m,new(){Command=NetCommand.AcknowledgeHelp}));
        var buttons=new WrapPanel { Children={details,screen,help} };
        var menu=new ContextMenu();
        foreach(var item in new[]{("O‘quvchi rejimi",NetCommand.EnableStudent),("30 daqiqaga ruxsat",NetCommand.DisableStudent)})
        {
            var mi=new MenuItem { Header=item.Item1,MinHeight=44 };
            mi.Click+=async (_,_)=>{if(CanTarget(m))await SendOne(m,new(){Command=item.Item2});};
            menu.Items.Add(mi);
        }
        var body=new StackPanel { Children={name,state,info,buttons} };
        var card=new Border { Style=(Style)FindResource("MachineCard"),Margin=new Thickness(0,0,12,12),Child=body,ContextMenu=menu };
        return new Tile(m,card,name,state,info,screen,help,buttons,body);
    }
    private void UpdateTiles(List<MachineInfo> machines)
    {
        TeacherDesk.Visibility=Visibility.Collapsed;
        _renderKey="";
        MachinePanel.Width=Math.Max(240,MachineHost.ActualWidth);
        var ids=machines.Select(EndpointKey).ToHashSet();
        foreach(var key in tiles.Keys.Where(k=>!ids.Contains(k)).ToArray())
        {
            MachinePanel.Children.Remove(tiles[key].Card);tiles.Remove(key);
        }
        for(int i=0;i<machines.Count;i++)
        {
            var m=machines[i];var key=EndpointKey(m);
            if(!tiles.TryGetValue(key,out var t) || !ReferenceEquals(m,t.Machine))
            {
                if(t!=null) MachinePanel.Children.Remove(t.Card);
                tiles[key]=t=NewTile(m);
            }
            if(i>=MachinePanel.Children.Count || MachinePanel.Children[i]!=t.Card)
            {
                MachinePanel.Children.Remove(t.Card);MachinePanel.Children.Insert(i,t.Card);
            }
            t.Card.Width=CardWidth();
            t.Name.Content=StudentLabel(m);
            t.Card.Padding=new Thickness(12,4,12,8);
            t.Card.Effect=null;
            t.Name.IsChecked=_selected.Contains(key);
            var ready=CanTarget(m);
            var locked=m.Health?.ScreenLocked==true;
            var needHelp=m.Health?.HelpRequested==true;
            t.State.Text=!ready?"◇ "+DescribeStatus(m):needHelp?"! Yordam so‘raldi":locked?"▣ "+DescribeStatus(m):
                m.Health?.WebExam!=null?"◷ Imtihon · qisman":m.ReportedState?.StudentModeActive==true?"✓ Ulangan · o‘quvchi":"✓ Ulangan · ruxsat";
            t.State.ToolTip=DescribeStatus(m);
            t.State.SetResourceReference(TextBlock.ForegroundProperty,!ready||needHelp?"Warning":locked?"AccentText":"Success");
            var details=new List<string> { m.Ip,Age(m) };
            if(ResourceStatus(m) is { Length:>0 } status)details.Add(status.TrimStart(' ','·'));
            if(m.Health?.LessonTitle is {} title)details.Add(title);
            if(m.Health?.PausedTests>0)details.Add($"{m.Health.PausedTests} test pauzada");
            if(m.Health?.PendingReports>0)details.Add($"{m.Health.PendingReports} PDF navbatda");
            if(m.Verified && _sync?.ForDevice(m.MachineId) is {} policy)
                details.Add(policy.PolicyId==m.ReportedState?.PolicyId?$"{policy.Tests.Count} ta test":"Yangilash kutilmoqda");
            t.Info.Text=string.Join("   ·   ",details);
            t.Help.Visibility=needHelp?Visibility.Visible:Visibility.Collapsed;
            t.Screen.Content=locked?"Ochish":"Yopish";
            t.Screen.ToolTip=locked?"Ekranni ochish":"Ekranni yopish";
            t.Screen.IsEnabled=t.Help.IsEnabled=ready&&!_busy;
            bool row=TileSize.SelectedIndex==3 && t.Card.Width>720;
            t.Body.Orientation=row?Orientation.Horizontal:Orientation.Vertical;
            t.State.Width=row?t.Card.Width*0.24:double.NaN;
            t.Info.Width=row?t.Card.Width*0.22:double.NaN;
            t.Name.Width=row?t.Card.Width*0.19:double.NaN;
        }
        while(MachinePanel.Children.Count>machines.Count)MachinePanel.Children.RemoveAt(MachinePanel.Children.Count-1);
    }
}
