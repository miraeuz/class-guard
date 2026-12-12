"""Check the actual theme resources, native templates and setup markup on any OS."""
import re
from pathlib import Path
from xml.etree import ElementTree as ET
base=Path(__file__).resolve().parents[2]
def luminance(rgb):
    components=[int(rgb[i:i+2],16)/255 for i in (1,3,5)]
    return sum(w*(c/12.92 if c<=0.04045 else ((c+.055)/1.055)**2.4) for c,w in zip(components,[.2126,.7152,.0722]))
def ratio(a,b):
    left,right=sorted([luminance(a),luminance(b)])
    return (right+.05)/(left+.05)
checks=[]
for role in ('Admin','StudentShell'):
    root=base/('src/'+role+'.Windows')
    def read(name):return (root/name).read_text(encoding='utf-8')
    palette={k:(day,night) for k,day,night in re.findall(r'\["(\w+)"\]=\("(#\w+)","(#\w+)"\)',(base/'src/Core/ThemeColors.cs').read_text())}
    for t in (0,1):
        for bg in ('BgApp','BgCard','BgInput'):
            r=ratio(palette['ControlBorder'][t],palette[bg][t])
            assert r>=3,(role,t,'ControlBorder',bg,r)
    palette['White']=('#FFFFFF',)*2
    app=read('App.xaml')
    for xml in ('App.xaml','MainWindow.xaml'):ET.parse(root/xml)
    assert 'Foreground="{DynamicResource Text}"' in read('MainWindow.xaml').splitlines()[0]
    assert 'Property="Background" Value="White"' not in app
    pairs=[(a,b) for a in ('Text','TextSecondary','TextMuted','AccentText') for b in ('BgApp','BgCard','BgInput')]
    pairs += [('HeaderText','HeaderBg'),('HeaderTextMuted','HeaderBg'),('White','Accent'),('White','AccentHover'),('OnAccent','Accent'),('OnAccent','AccentHover'),('AccentText','AccentSoft'),('Text','AccentSoft'),('Success','SuccessSoft'),('Danger','DangerSoft')]
    if role=='Admin':
        pairs += [('Warning','WarningSoft'),('AccentText','BgNavActive'),('TextSecondary','BgSidebar')]
        assert 'kind="theme"' in read('Dashboard.cs')
    else:
        pairs += [('TextSecondary','StudentTint'),('TextSecondary','TeacherTint'),('Text','StudentTint'),('Text','TeacherTint')]
        for name in ('QuickCard','CardButton','ContentCard'):
            assert 'DynamicResource BgCard' in app.split('x:Key="'+name+'"')[1].split('</Style>')[0]
        assert read('MainWindow.xaml').count('StaticResource HeaderButton')==3
        assert 'IsWebMessageEnabled = true' in read('LearningPage.cs')
        assert 'SetResourceReference(Control.ForegroundProperty' in read('TestNavigation.cs')
    for t in (0,1):
        for fg,bg in pairs:
            r=ratio(palette[fg][t],palette[bg][t])
            assert r>=4.5,(role,t,fg,bg,r)
            checks.append(r)
wizard=(base/'installer/windows/StudentWizard.ps1').read_text(encoding='utf-8-sig')
ET.fromstring(wizard.split("Parse(@'")[1].split("'@)")[0])
print(f'{len(checks)} contrast pairs passed (minimum {min(checks):.2f}). Native templates and wizard XML passed.')
