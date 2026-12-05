param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$directory = Split-Path -Parent $MyInvocation.MyCommand.Path
$package = Join-Path $directory 'WirePulse.Shell.msix'
$certificate = Join-Path $directory 'WirePulse.Shell.cer'
if (!(Test-Path $certificate)) { throw 'WirePulse shell certificate is missing.' }
$existing = Get-AppxPackage -Name 'JLiveOf.WirePulse.Shell' -ErrorAction SilentlyContinue
if ($Uninstall -and !$existing) { return }
if (!$Uninstall -and !(Test-Path $package)) { throw 'WirePulse shell package is missing.' }
$expected = New-Object Security.Cryptography.X509Certificates.X509Certificate2($certificate)
if (!$Uninstall) {
    $signature = Get-AuthenticodeSignature -FilePath $package
    if ($signature.SignerCertificate.Thumbprint -ne $expected.Thumbprint) { throw 'WirePulse shell package certificate mismatch.' }
}
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments = @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$MyInvocation.MyCommand.Path+'"'))
    if ($Uninstall) { $arguments += '-Uninstall' }
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -Verb RunAs -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "WirePulse shell registration failed: $($process.ExitCode)" }
    return
}
if ($existing) { $existing | Remove-AppxPackage }
if ($Uninstall) {
    $trusted = Get-Item -LiteralPath ('Cert:\LocalMachine\TrustedPeople\' + $expected.Thumbprint) -ErrorAction SilentlyContinue
    if ($trusted) { Remove-Item -LiteralPath $trusted.PSPath }
    return
}
Import-Certificate -FilePath $certificate -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
Add-AppxPackage -Path $package -ExternalLocation $directory
