$ErrorActionPreference = 'Stop'
$directory = Split-Path -Parent $MyInvocation.MyCommand.Path
$package = Join-Path $directory 'WirePulse.Shell.msix'
$certificate = Join-Path $directory 'WirePulse.Shell.cer'
if (!(Test-Path $package) -or !(Test-Path $certificate)) { throw 'WirePulse shell package is missing.' }
$expected = New-Object Security.Cryptography.X509Certificates.X509Certificate2($certificate)
$signature = Get-AuthenticodeSignature -FilePath $package
if ($signature.SignerCertificate.Thumbprint -ne $expected.Thumbprint) { throw 'WirePulse shell package certificate mismatch.' }
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$MyInvocation.MyCommand.Path+'"')) -Verb RunAs -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "WirePulse shell registration failed: $($process.ExitCode)" }
    return
}
Import-Certificate -FilePath $certificate -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
$existing = Get-AppxPackage -Name 'JLiveOf.WirePulse.Shell' -ErrorAction SilentlyContinue
if ($existing) { $existing | Remove-AppxPackage }
Add-AppxPackage -Path $package -ExternalLocation $directory
