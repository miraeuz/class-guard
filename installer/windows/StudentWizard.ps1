#Requires -RunAsAdministrator
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
try {
    $data = Join-Path $env:ProgramData 'ClassroomGuard'
    if (Get-Process -Name ClassroomGuard.StudentShell -ErrorAction SilentlyContinue) {throw 'Oʻquvchi hisobidan chiqing va qayta urinib koʻring.'}
    $admins = @(Get-LocalGroupMember -SID 'S-1-5-32-544' | ForEach-Object {$_.SID.Value})
    $users = @(Get-LocalUser | Where-Object { $_.Enabled -and $admins -notcontains $_.SID.Value } | Sort-Object Name)
    if (!$users.Count) {throw 'Windows sozlamalarida oddiy oʻquvchi hisobini yarating. Administrator hisobini tanlab boʻlmaydi.'}
    $window = [Windows.Markup.XamlReader]::Parse(@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="ClassroomGuard 1.2" Width="514" SizeToContent="Height" MaxHeight="620" ResizeMode="CanMinimize" WindowStartupLocation="CenterScreen" Background="#F6F5FC" Foreground="#211A38" FontSize="14" FontFamily="Segoe UI">
 <ScrollViewer VerticalScrollBarVisibility="Auto"><StackPanel Margin="26">
  <TextBlock Text="Oʻquvchi kompyuteri" FontSize="23" FontWeight="Bold"/>
  <TextBlock Text="Panel tanlangan hisoblar uchun sozlanadi. Yangilashda avvalgi hisoblarni ham belgilang." TextWrapping="Wrap" Margin="0,6,0,14"/>
  <TextBlock Text="Windows hisoblari" FontWeight="SemiBold"/>
  <ListBox Name="Users" SelectionMode="Multiple" MinHeight="44" MaxHeight="108" Margin="0,6,0,14" Padding="4"/>
  <TextBlock Text="Oʻqituvchi yaratgan sinf kaliti" FontWeight="SemiBold"/>
  <DockPanel Margin="0,6,0,12"><Button DockPanel.Dock="Right" Name="Browse" Content="Tanlash…" Padding="12,7"/><TextBox Name="KeyBox" IsReadOnly="True" Padding="6" VerticalContentAlignment="Center"/></DockPanel>
  <StackPanel Name="Recovery">
   <TextBlock Text="Favqulodda tiklash paroli" FontWeight="SemiBold"/>
   <TextBlock Text="12–256 belgi kiriting. Parolni xavfsiz joyda saqlang." Margin="0,4,0,6"/>
   <PasswordBox Name="First" MaxLength="256" Padding="8"/>
   <TextBlock Text="Parolni takrorlang" Margin="0,8,0,6"/>
   <PasswordBox Name="Repeat" MaxLength="256" Padding="8"/>
  </StackPanel>
  <TextBlock Name="Hint" TextWrapping="Wrap" Foreground="#AC2041" Margin="0,8,0,4"/>
  <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,10,0,0">
   <Button Content="Bekor qilish" IsCancel="True" Padding="16,9" Margin="0,0,8,0"/>
   <Button Name="Install" Content="Oʻrnatish" Padding="22,9" IsDefault="True" FontWeight="SemiBold"/>
  </StackPanel>
 </StackPanel></ScrollViewer>
</Window>
'@)
    foreach ($id in 'Users','KeyBox','Browse','Recovery','First','Repeat','Install','Hint') {
        Set-Variable -Name ('ui'+$id) -Value $window.FindName($id)
    }
    foreach ($account in $users) { [void]$uiUsers.Items.Add($account.Name) }
    $config = Join-Path $data 'agent.json'
    if (Test-Path -LiteralPath $config) {
        $previous = (Get-Content -Raw -LiteralPath $config | ConvertFrom-Json).StudentUserSids
        foreach ($account in $users) {if ($previous -contains $account.SID.Value) {[void]$uiUsers.SelectedItems.Add($account.Name)}}
    }
    $keyPath = Join-Path $data 'classroom.key'
    if (Test-Path -LiteralPath $keyPath) { $uiKeyBox.Text = $keyPath }
    $fresh = !(Test-Path -LiteralPath (Join-Path $data 'emergency-password.json'))
    if (!$fresh) { $uiRecovery.Visibility = 'Collapsed' }
    $uiBrowse.Add_Click({
        $pick = New-Object Microsoft.Win32.OpenFileDialog
        $pick.Filter = 'Classroom key|*.key|All files|*.*'
        if ($pick.ShowDialog($window)) { $uiKeyBox.Text = $pick.FileName }
    })
    $uiInstall.Add_Click({
        if (!$uiUsers.SelectedItems.Count) { $uiHint.Text = 'Kamida bitta hisobni tanlang.'; return }
        if (!$uiKeyBox.Text) { $uiHint.Text = 'Sinf kalitini tanlang.'; return }
        if ($fresh -and ($uiFirst.Password.Length -lt 12 -or $uiFirst.Password -cne $uiRepeat.Password -or [string]::IsNullOrWhiteSpace($uiFirst.Password))) {
            $uiHint.Text = 'Parollar bir xil va kamida 12 belgidan iborat boʻlishi kerak.'; return
        }
        $window.DialogResult = $true
    })
    if ($window.ShowDialog() -ne $true) { exit 2 }
    $parameters = @{ClassroomKeyFile=$uiKeyBox.Text; StudentUsers=[string[]]@($uiUsers.SelectedItems)}
    if ($fresh) { $parameters.RecoveryPassword=$uiFirst.SecurePassword; $parameters.RecoveryRepeat=$uiRepeat.SecurePassword }
    $uiFirst.Clear()
    $uiRepeat.Clear()
    & (Join-Path $PSScriptRoot 'install.ps1') @parameters
} catch {
    [void][Windows.MessageBox]::Show($_.Exception.Message,'ClassroomGuard')
    exit 1
}
try {
    $report = Join-Path $data 'device-enrollment.json'
    $save = New-Object Microsoft.Win32.SaveFileDialog
    $save.Title = 'Oʻqituvchiga berish uchun qurilma faylini saqlang'
    $save.FileName = $env:COMPUTERNAME+'-device-enrollment.json'
    $save.Filter = 'JSON|*.json'
    if ($save.ShowDialog()) { Copy-Item -LiteralPath $report -Destination $save.FileName -ErrorAction Stop }
} catch {
    [void][Windows.MessageBox]::Show("Oʻrnatildi. Qurilma faylini qoʻlda nusxalang. $report",'ClassroomGuard')
}
exit 0
