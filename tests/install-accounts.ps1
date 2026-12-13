#Requires -RunAsAdministrator
# Only for an isolated, disposable Windows runner. Leaves the protected test account for the EXE smoke test.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
 throw 'This check requires a GitHub-hosted runner.'
}
. (Join-Path $PSScriptRoot '..\scripts\setup-common.ps1')
$name = 'cgstudent'
if (Get-LocalUser -Name $name -ErrorAction SilentlyContinue) { throw 'Unexpected pre-existing student fixture.' }
$answers = [pscustomobject]@{
 StudentUsers = @($name)
 ClassroomPassword = [guid]::NewGuid().ToString('N')
 TeacherPassword = [guid]::NewGuid().ToString('N')
 NewUserPassword = ''
}
function Assert-Rejected($Attempt) {
 $failed = $false
 try { Resolve-SetupStudentAccounts $Attempt | Out-Null }
 catch { $failed = $true }
 if (!$failed) { throw 'Invalid Windows account request accepted.' }
}
foreach ($invalid in @('', 'short', (' ' * 14), ('a' * 128), $answers.ClassroomPassword, $answers.TeacherPassword)) {
 $answers.NewUserPassword = $invalid
 Assert-Rejected $answers
}
$answers.NewUserPassword = 'Cg7!' + [guid]::NewGuid().ToString('N')
$answers.StudentUsers = @($name, 'cgother')
Assert-Rejected $answers
if (Get-LocalUser -Name $name -ErrorAction SilentlyContinue) { throw 'Invalid setup created an account.' }
$file = [IO.Path]::GetTempFileName()
try {
 [IO.File]::WriteAllLines($file, [string[]]@($answers.ClassroomPassword, $answers.TeacherPassword, $name, $answers.NewUserPassword))
 $inputAnswers = Read-SetupAnswers $file
 if (Test-Path -LiteralPath $file) { throw 'Answers were retained.' }
 $created = Resolve-SetupStudentAccounts $inputAnswers
} finally { Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue }
$user = Get-LocalUser -Name $name
if (!$user.Enabled -or !$user.PasswordLastSet -or $user.SID.Value -ne $created.SID.Value) { throw 'Expected a password-protected local user.' }
if (Get-LocalGroupMember -SID 'S-1-5-32-544' | Where-Object { $_.SID.Value -eq $user.SID.Value }) { throw 'Student must be a standard user.' }
$inputAnswers.NewUserPassword = 'Cg8!' + [guid]::NewGuid().ToString('N')
Assert-Rejected $inputAnswers
$inputAnswers.NewUserPassword = ''
$reused = Resolve-SetupStudentAccounts $inputAnswers
if ($user.SID.Value -ne $reused.SID.Value -or $user.PasswordLastSet -ne $reused.PasswordLastSet) { throw 'Setup changed an existing account.' }
Write-Host 'PASS Windows account setup, creation, rejection and credential preservation'
