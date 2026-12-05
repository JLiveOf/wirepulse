param([Parameter(Mandatory)][string]$PublishDir,[Parameter(Mandatory)][string]$Version)
$ErrorActionPreference='Stop'
if($Version -notmatch '^(\d+)\.(\d+)\.(\d+)$'){throw 'The Windows 11 shell package requires a stable version.'}
$version4="$($Matches[1]).$($Matches[2]).$($Matches[3]).0"
$PublishDir=(Resolve-Path $PublishDir).Path
$vswhere="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio C++ tools are required for the native shell command.'}
$vcvars=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$sdk=Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object Name -Match '^10\.0\.\d+\.\d+$' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if(!$sdk){throw 'The Windows SDK is required for the shell package.'}
$makeappx=Join-Path $sdk.FullName 'x64\makeappx.exe'
$signtool=Join-Path $sdk.FullName 'x64\signtool.exe'
$source=Join-Path $PSScriptRoot 'WirePulseShell.cpp'
$dll=Join-Path $PublishDir 'WirePulseShell.dll'
$build=Join-Path $PSScriptRoot '..\..\obj\shell'
$work=Join-Path $build 'Package'
New-Item -ItemType Directory -Force -Path (Join-Path $work 'Assets') | Out-Null
$compile='call "'+$vcvars+'" >nul && cl /nologo /std:c++17 /EHsc /O2 /LD /DUNICODE /D_UNICODE /Fo:"'+(Join-Path $build 'WirePulseShell.obj')+'" /Fe:"'+$dll+'" "'+$source+'" ole32.lib /link /IMPLIB:"'+(Join-Path $build 'WirePulseShell.lib')+'" /EXPORT:DllGetClassObject,PRIVATE /EXPORT:DllCanUnloadNow,PRIVATE'
& $env:ComSpec /d /c $compile
if($LASTEXITCODE -ne 0){throw 'The native Windows shell command did not compile.'}
$manifest=(Get-Content (Join-Path $PSScriptRoot 'WirePulse.Shell.appxmanifest') -Raw).Replace('@VERSION4@',$version4)
[IO.File]::WriteAllText((Join-Path $work 'AppxManifest.xml'),$manifest)
Copy-Item (Join-Path $PublishDir 'Assets\WirePulse.png') (Join-Path $work 'Assets\WirePulse.png')
$package=Join-Path $PublishDir 'WirePulse.Shell.msix'
& $makeappx pack /d $work /p $package /o /nv
if($LASTEXITCODE -ne 0){throw 'The sparse shell package is invalid.'}
$cert=New-SelfSignedCertificate -Subject 'CN=JLiveOf WirePulse' -Type CodeSigningCert -CertStoreLocation 'Cert:\CurrentUser\My' -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddMonths(6)
try {
  Export-Certificate -Cert $cert -FilePath (Join-Path $PublishDir 'WirePulse.Shell.cer') | Out-Null
  & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint /s My $package
  if($LASTEXITCODE -ne 0){throw 'The sparse shell package could not be signed.'}
  $signature=Get-AuthenticodeSignature -FilePath $package
  if($signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint){throw 'The sparse shell package signer is incorrect.'}
} finally {
  Remove-Item -LiteralPath ('Cert:\CurrentUser\My\'+$cert.Thumbprint) -ErrorAction SilentlyContinue
}
Write-Output "Built signed Windows 11 desktop-menu extension $version4"
