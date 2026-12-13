#Requires -RunAsAdministrator
[CmdletBinding(DefaultParameterSetName='KeyFile')]
param(
 [Parameter(Mandatory=$true,ParameterSetName='Inno')][string]$SetupFile,
 [Parameter(Mandatory=$true,ParameterSetName='KeyFile')][string]$ClassroomKeyFile,
 [Parameter(Mandatory=$true,ParameterSetName='KeyFile')][string[]]$StudentUsers,
 [string]$PackagePath=(Join-Path $PSScriptRoot '..\artifacts'),
 [SecureString]$RecoveryPassword,
 [SecureString]$RecoveryRepeat,
 [switch]$RotateKey
)
$ErrorActionPreference='Stop'
$installDir=Join-Path $env:ProgramFiles 'ClassroomGuard'
$dataDir=Join-Path $env:ProgramData 'ClassroomGuard'
function Native([string]$Command,[string[]]$Arguments){ & $Command @Arguments; if($LASTEXITCODE -ne 0){throw "$Command failed: $LASTEXITCODE"} }
Add-Type -AssemblyName System.Security
function Read-ClassroomSecret([string]$File) {
 $raw = (Get-Content -LiteralPath $File -Raw).Trim()
 if (!$raw.StartsWith('dpapi-v1:')) { return $raw }
 $bytes = [Convert]::FromBase64String($raw.Substring(9))
 $plain = [Security.Cryptography.ProtectedData]::Unprotect($bytes,$null,[Security.Cryptography.DataProtectionScope]::LocalMachine)
 return [Text.Encoding]::UTF8.GetString($plain)
}
$fromSetup = $PSCmdlet.ParameterSetName -eq 'Inno'
if ($fromSetup) {
 . (Join-Path $PSScriptRoot 'setup-common.ps1')
 $answers = Read-SetupAnswers $SetupFile
 $key = Get-ClassroomKeyFromPassword $answers.ClassroomPassword
 $StudentUsers = $answers.StudentUsers
 if ($answers.TeacherPassword.Length -lt 12 -or $answers.TeacherPassword.Length -gt 256) {
  throw 'The recovery password must contain 12 to 256 characters.'
 }
 $RecoveryPassword = ConvertTo-SecureString $answers.TeacherPassword -AsPlainText -Force
 $RecoveryRepeat = $RecoveryPassword.Copy()
} else {
 $key = Read-ClassroomSecret $ClassroomKeyFile
}
if([Convert]::FromBase64String($key).Length -ne 32){throw 'A 32-byte classroom key is required.'}
foreach($pair in @(@('Agent','ClassroomGuard.Agent.exe'),@('StudentShell','ClassroomGuard.StudentShell.exe'),@('Ctl','cgctl.exe'))){
 if(!(Test-Path -LiteralPath (Join-Path (Join-Path $PackagePath $pair[0]) $pair[1]))){throw 'Build first: scripts\build.ps1. Incomplete deployment package.'}
}
function Get-AdministratorSids {
 try { return @(Get-LocalGroupMember -SID 'S-1-5-32-544' -ErrorAction Stop | ForEach-Object {$_.SID.Value}) }
 catch {
  # Get-LocalGroupMember fails on PCs with orphaned/cloud members; fall back to ADSI.
  $name=([Security.Principal.SecurityIdentifier]'S-1-5-32-544').Translate([Security.Principal.NTAccount]).Value.Split('\')[-1]
  $group=[ADSI]"WinNT://$env:COMPUTERNAME/$name,group"
  return @($group.Invoke('Members')|ForEach-Object{(New-Object Security.Principal.SecurityIdentifier ([byte[]]$_.GetType().InvokeMember('objectSid','GetProperty',$null,$_,$null)),0).Value})
 }
}
$adminMembers=Get-AdministratorSids
if ($fromSetup) {
 Remove-Item (Join-Path $env:ProgramData 'ClassroomGuard-setup-error.txt') -ErrorAction SilentlyContinue
 try { $accounts = @(Resolve-SetupStudentAccounts $answers) }
 catch {
  Write-SetupError $_.Exception.Message
  throw
 } finally { $answers.NewUserPassword = $null }
} else {
 $accounts = @(foreach ($name in $StudentUsers) {
  $match = Get-LocalUser -ErrorAction Stop | Where-Object { $_.Name -eq $name }
  if ($null -eq $match) { throw "Student account does not exist: $name" }
  $match
 })
}
$sids=@(foreach($user in $accounts){
 if(!$user.Enabled){throw "Student account disabled: $($user.Name)"}
 if($adminMembers -contains $user.SID.Value){throw "Student account must not be an administrator: $($user.Name)"}
 $user.SID.Value
})
if($sids.Count -eq 0){throw 'At least one standard student account is required.'}
$legacy='HKLM:\SOFTWARE\Policies\Microsoft\Windows\Safer\CodeIdentifiers'
if((Get-ItemProperty -Path $legacy -Name '__ClassroomGuard' -ErrorAction SilentlyContinue)){
 throw 'Legacy SRP is armed. Restore the original Windows policy before installing v2. No safe original policy can be inferred.'
}
# Ask before changing service state. Keep prior user-defined recovery credentials.
. (Join-Path $PSScriptRoot 'emergency-password.ps1')
$emergencyPath=Join-Path $dataDir 'emergency-password.json'
$newRecovery=$null
if(!(Test-Path -LiteralPath $emergencyPath)){
 $first=if ($null -ne $RecoveryPassword){ $RecoveryPassword }else{ Read-Host 'Set a new emergency recovery password (12-256 characters)' -AsSecureString }
 $repeat=if ($null -ne $RecoveryRepeat){ $RecoveryRepeat }else{ Read-Host 'Repeat emergency recovery password' -AsSecureString }
 try {
  $plain=[System.Net.NetworkCredential]::new('', $first).Password
  $second=[System.Net.NetworkCredential]::new('', $repeat).Password
  if($plain.Length -lt 12 -or $plain.Length -gt 256 -or [string]::IsNullOrWhiteSpace($plain) -or $plain -cne $second){throw 'Invalid length or passwords do not match. Installation stopped.'}
  $newRecovery=New-EmergencyRecord $plain
 } finally { $plain=$null; $second=$null; $first.Dispose(); $repeat.Dispose() }
}else{Read-EmergencyRecord $emergencyPath|Out-Null}
$existing=Get-Service ClassroomGuardAgent -ErrorAction SilentlyContinue
if((Test-Path (Join-Path $dataDir 'classroom.key')) -and ((Read-ClassroomSecret (Join-Path $dataDir 'classroom.key')) -cne $key) -and !$RotateKey){throw 'Key differs. Use -RotateKey after updating the teacher console intentionally.'}
if($existing){Stop-Service ClassroomGuardAgent -Force;$existing.WaitForStatus('Stopped',[TimeSpan]::FromSeconds(30))}
New-Item -ItemType Directory -Force -Path $installDir,$dataDir|Out-Null
# Secret/state directory: remove inherited AND explicit student-readable grants.
function Protect-Item([string]$Path) {
 $item=Get-Item -LiteralPath $Path
 if($item.PSIsContainer){$acl=New-Object System.Security.AccessControl.DirectorySecurity;$inherit=[System.Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit'}
 else{$acl=New-Object System.Security.AccessControl.FileSecurity;$inherit=[System.Security.AccessControl.InheritanceFlags]::None}
 $acl.SetAccessRuleProtection($true,$false)
 foreach($sid in @('S-1-5-18','S-1-5-32-544')){
  $rule=New-Object System.Security.AccessControl.FileSystemAccessRule([System.Security.Principal.SecurityIdentifier]$sid,'FullControl',$inherit,'None','Allow')
  $acl.AddAccessRule($rule)
 }
 Set-Acl -LiteralPath $Path -AclObject $acl
}
Protect-Item $dataDir
Get-ChildItem -LiteralPath $dataDir -Recurse -Force|ForEach-Object{Protect-Item $_.FullName}
# Exact Program Files ACL: SYSTEM/Admins write; Users read/execute only.
$programAcl=New-Object System.Security.AccessControl.DirectorySecurity
$programAcl.SetAccessRuleProtection($true,$false)
foreach($entry in @(@('S-1-5-18','FullControl'),@('S-1-5-32-544','FullControl'),@('S-1-5-32-545','ReadAndExecute'))){
 $rule=New-Object System.Security.AccessControl.FileSystemAccessRule([System.Security.Principal.SecurityIdentifier]$entry[0],$entry[1],'ContainerInherit,ObjectInherit','None','Allow')
 $programAcl.AddAccessRule($rule)
}
Set-Acl -LiteralPath $installDir -AclObject $programAcl
# Remove inherited/explicit historical grants on existing installed files.
Get-ChildItem -LiteralPath $installDir -Recurse -Force|ForEach-Object {
 $acl=Get-Acl -LiteralPath $_.FullName
 $acl.SetAccessRuleProtection($false,$false)
 foreach($rule in @($acl.Access|Where-Object{!$_.IsInherited})){$acl.RemoveAccessRuleSpecific($rule)}
 Set-Acl -LiteralPath $_.FullName -AclObject $acl
}
foreach($project in @('Agent','StudentShell','Ctl')){
 $dest=Join-Path $installDir $project
 New-Item -ItemType Directory -Force -Path $dest|Out-Null
 Copy-Item -Path (Join-Path (Join-Path $PackagePath $project) '*') -Destination $dest -Recurse -Force
}
if(!(Test-Path -LiteralPath $emergencyPath)){
 if($null -eq $newRecovery){throw 'Recovery file changed during installation.'}
 Save-EmergencyRecord $emergencyPath $newRecovery
}
Protect-Item $emergencyPath
$recoveryDir=Join-Path $installDir 'Recovery'
New-Item -ItemType Directory -Force -Path $recoveryDir|Out-Null
foreach($scriptName in @('emergency-uninstall.ps1','emergency-password.ps1','uninstall.ps1','enroll-controller.ps1')){
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot $scriptName) -Destination $recoveryDir -Force
}
$protectedKey = [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($key),$null,[Security.Cryptography.DataProtectionScope]::LocalMachine)
[IO.File]::WriteAllText((Join-Path $dataDir 'classroom.key'),'dpapi-v1:'+[Convert]::ToBase64String($protectedKey))
# Enrollment creates a local teacher credential only for a new installation.
# Keep the existing users and recovery password during an in-place upgrade.
$usersFile = Join-Path $dataDir 'users.json'
if ($fromSetup -and !(Test-Path -LiteralPath $usersFile)) {
 $salt = New-Object byte[] 16
 $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
 try { $rng.GetBytes($salt) } finally { $rng.Dispose() }
 $kdf = [Security.Cryptography.Rfc2898DeriveBytes]::new($answers.TeacherPassword, $salt, 100000, [Security.Cryptography.HashAlgorithmName]::SHA256)
 try { $hash = [Convert]::ToBase64String($kdf.GetBytes(32)) } finally { $kdf.Dispose() }
 $store = @{Users=@{teacher=@{Salt=[Convert]::ToBase64String($salt);Hash=$hash;MustChange=$false}}}
 $tempFile = Join-Path $dataDir ([Guid]::NewGuid().ToString('N') + '.tmp')
 try {
  [IO.File]::WriteAllText($tempFile, ($store | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
  [IO.File]::Move($tempFile,$usersFile)
 } finally { if ([IO.File]::Exists($tempFile)) { [IO.File]::Delete($tempFile) } }
}
$answers = $null
$configPath=Join-Path $dataDir 'agent.json' 
$config=@{EnableSrpEnforcement=$false;StudentUserSids=$sids;CommandPort=8787;AnnouncePort=8788;TelegramBotToken='';TelegramChatId=''}
if(Test-Path $configPath){
 $old=Get-Content $configPath -Raw|ConvertFrom-Json
 foreach($name in @('TelegramBotToken','TelegramChatId','CommandPort','AnnouncePort')){if($null -ne $old.$name){$config[$name]=$old.$name}}
}
foreach($port in @($config.CommandPort,$config.AnnouncePort)){if($port -lt 1024 -or $port -gt 65535){throw 'Invalid existing port configuration.'}}
$config|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $configPath -Encoding UTF8
$exe=Join-Path $installDir 'Agent\ClassroomGuard.Agent.exe'
$quoted='"'+$exe+'"'
if($existing){Native 'sc.exe' @('config','ClassroomGuardAgent','binPath=',$quoted,'start=','auto','obj=','LocalSystem')}
else{Native 'sc.exe' @('create','ClassroomGuardAgent','binPath=',$quoted,'start=','auto','obj=','LocalSystem')}
Native 'sc.exe' @('failure','ClassroomGuardAgent','reset=','86400','actions=','restart/5000/restart/10000/restart/30000')
Native 'sc.exe' @('failureflag','ClassroomGuardAgent','1')
Get-NetFirewallRule -Name 'ClassroomGuard-Agent' -ErrorAction SilentlyContinue|Remove-NetFirewallRule
New-NetFirewallRule -Name 'ClassroomGuard-Agent' -DisplayName 'ClassroomGuard Agent TLS' -Direction Inbound -Program $exe -Protocol TCP -LocalPort $config.CommandPort -RemoteAddress LocalSubnet -Profile Private,Domain -Action Allow|Out-Null
$action=New-ScheduledTaskAction -Execute (Join-Path $installDir 'StudentShell\ClassroomGuard.StudentShell.exe')
$trigger=New-ScheduledTaskTrigger -AtLogOn
$principal=New-ScheduledTaskPrincipal -GroupId 'S-1-5-32-545' -RunLevel Limited
$settings=New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable
Register-ScheduledTask -TaskName 'ClassroomGuard-StudentShell' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force|Out-Null
Start-Service ClassroomGuardAgent
(Get-Service ClassroomGuardAgent).WaitForStatus('Running',[TimeSpan]::FromSeconds(30))
Start-Sleep -Seconds 2
& (Join-Path $installDir 'Ctl\cgctl.exe') status
if($LASTEXITCODE -ne 0){throw 'Agent health endpoint failed. Files and recovery backups retained. Inspect the Windows event log.'}
Write-Host "Installed. Inspect status control health before using the lab."
if (!$fromSetup -and (Test-Path -LiteralPath (Join-Path $dataDir 'bootstrap.txt'))) {
 Write-Host "Bootstrap credential: $dataDir\bootstrap.txt"
 Write-Host "Change it: & '$installDir\Ctl\cgctl.exe' passwd teacher"
}
Write-Host "Copy $dataDir\device-enrollment.json securely to the teacher PC and enroll its certificate."
Write-Host 'Configure Telegram on each Agent if needed, then restart the service.'

Write-Host 'Emergency removal: StudentShell Settings. Change any previous default recovery password before student use.'
