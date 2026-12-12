#Requires -RunAsAdministrator
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Certificate,
 [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$Fingerprint,
 [Parameter(Mandatory)][ValidateSet('Teacher','Observer','Administrator','Revoke')][string]$Role
)
$ErrorActionPreference='Stop'
$bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Certificate).Path)
$public=[Security.Cryptography.X509Certificates.X509Certificate2]::new($bytes)
$id=(Get-FileHash -LiteralPath $Certificate -Algorithm SHA256).Hash
if ($id -ine $Fingerprint -or $public.HasPrivateKey -or $bytes.Length -ne $public.RawData.Length -or $public.PublicKey.Oid.Value -ne '1.2.840.10045.2.1') { throw 'Verify the public DER teacher certificate and SHA256 fingerprint.' }
$parent=Join-Path $env:ProgramData 'ClassroomGuard'
if (!(Test-Path -LiteralPath (Join-Path $parent 'classroom.key'))) {throw 'Install Student first.'}
$store=Join-Path $parent 'controllers'
foreach($existing in @('Observer','Teacher','Administrator')) {
 $old=Join-Path $store "$existing\$id.cer"
 if(Test-Path -LiteralPath $old){Remove-Item -LiteralPath $old -Force}
}
if ($Role -ne 'Revoke') {
 if ($public.NotBefore -gt (Get-Date) -or $public.NotAfter -le (Get-Date)) { throw 'Certificate is outside its validity period.' }
 $dir=New-Item -Path (Join-Path $store $Role) -ItemType Directory -Force
 [IO.File]::WriteAllBytes((Join-Path $dir.FullName "$id.cer"),$public.RawData)
}
Write-Output "$Role $id"
