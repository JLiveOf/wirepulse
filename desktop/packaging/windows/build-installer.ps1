param([Parameter(Mandatory)][string]$SourceDir,[Parameter(Mandatory)][string]$Version,[Parameter(Mandatory)][string]$OutputDir)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(?:-(?:beta|exp)\.\d+)?$') { throw 'Version must be major.minor.patch or a numbered beta or experimental build' }
$SourceDir = (Resolve-Path $SourceDir).Path
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$OutputDir = (Resolve-Path $OutputDir).Path
& (Join-Path $PSScriptRoot 'stage-video-decoder.ps1') -PublishDir $SourceDir
foreach ($file in @('Legal/PRIVACY.md','Legal/ASSET-LICENSES.md','Legal/sbom.cdx.json','WirePulse.exe','Assets\controls.json','ThirdPartyNotices\COMPONENTS.txt')) {
    if (!(Test-Path (Join-Path $SourceDir $file))) { throw "Installer source is incomplete: $file" }
}
$compiler = @($env:WIREPULSE_INNO_COMPILER, "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
if (!$compiler) { throw 'Install Inno Setup 6.4 or newer before building the Windows installer.' }
$recipe = 'WirePulse.iss'
$defines = @()
if ($Version -match '^6\.0\.0-(?:exp|beta)\.(\d{1,3})$') {
    $recipe = 'Hibiki.iss'
    $defines = @('/DPrototype=' + ([int]$Matches[1]).ToString('000'))
    if ((Get-Content (Join-Path $PSScriptRoot '../../../VERSION') -Raw).Trim() -ne $Version) { throw 'Hibiki version mismatch' }
}
& $compiler @defines "/DAppVersion=$Version" "/DSourceDir=$SourceDir" "/O$OutputDir" (Join-Path $PSScriptRoot $recipe)
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed: $LASTEXITCODE" }
$installer = Join-Path $OutputDir "WirePulse-$Version-win-x64-Setup.exe"
if (!(Test-Path $installer)) { throw 'Inno Setup did not create the installer' }
Write-Output $installer
