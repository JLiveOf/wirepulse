param([string]$Dotnet='dotnet',[switch]$Test,[string]$SpoutBuild)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 python ../scripts/build-info.py Assets/build-info.json
 if($LASTEXITCODE -ne 0){throw 'Build identity failed'}
 & $Dotnet publish WirePulse.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -o publish -p:DebugType=None -p:DebugSymbols=false
 if($LASTEXITCODE -ne 0){throw 'Windows renderer build failed'}
 $vc=(Get-ChildItem 'C:/Program Files/Microsoft Visual Studio/*/*/VC/Auxiliary/Build/vcvars64.bat'|Select-Object -Last 1).FullName
 if(!$vc){throw 'Visual Studio C++ x64 tools required'}
 cmd.exe /d /c "`"$vc`" >nul && cl /nologo /std:c++17 /O2 /EHsc /MT /LD ../native/Spatial.cpp /Foobj/spatial.obj /Fepublish/Spatial.dll /link /IMPLIB:obj/Spatial.lib"
 if($LASTEXITCODE){throw 'Native spatial renderer build failed'}
 python ../scripts/pack-spatial.py publish/Spatial
 if($LASTEXITCODE){throw 'Gaia assets missing'}
 & $Dotnet publish WindowsSettings/WirePulse.Settings.csproj -c Release -o publish/WindowsSettings -p:DebugType=None -p:DebugSymbols=false
 if($LASTEXITCODE -ne 0){throw 'WinUI settings build failed'}
 if(!(Test-Path publish/WindowsSettings/WirePulse.Settings.pri)){throw 'WinUI resource index was not published'}
 & ./packaging/windows/stage-video-decoder.ps1 -PublishDir publish
 if($SpoutBuild){
  Copy-Item (Join-Path $SpoutBuild 'WirePulseSpout.dll') publish/
  New-Item -ItemType Directory -Force publish/ThirdPartyNotices/Spout2 | Out-Null
  Copy-Item (Join-Path $SpoutBuild 'LICENSE') publish/ThirdPartyNotices/Spout2/
 }
 if((Get-Content ../VERSION -Raw).Trim() -match '^\d+\.\d+\.\d+$'){
  & ./packaging/windows/build-shell.ps1 -PublishDir publish -Version (Get-Content ../VERSION -Raw).Trim()
  if($LASTEXITCODE -ne 0){throw 'Windows 11 shell package build failed'}
 }
 # Redistribute notices from the exact restored WinUI dependencies as well as the renderer.
 foreach($dependencySet in @(@{Assets="obj/project.assets.json";Name="Renderer"},@{Assets="WindowsSettings/obj/project.assets.json";Name="WindowsSettings"})){
 $assets=Get-Content $dependencySet.Assets -Raw | ConvertFrom-Json
 $noticeDir=Join-Path $PWD ('publish/ThirdPartyNotices/'+$dependencySet.Name)
 New-Item -ItemType Directory -Force $noticeDir | Out-Null
 $index=[Collections.Generic.List[string]]::new()
 foreach($library in $assets.libraries.PSObject.Properties){
  if($library.Value.type -ne 'package'){continue}
  $index.Add($library.Name)
  $package=$null
  foreach($folder in $assets.packageFolders.PSObject.Properties.Name){$candidate=Join-Path $folder $library.Value.path;if(Test-Path $candidate){$package=$candidate;break}}
  if(!$package){continue}
  foreach($spec in Get-ChildItem $package -Filter '*.nuspec'){
   [xml]$xml=Get-Content $spec.FullName -Raw
   $metadata=$xml.package.metadata
   $index.Add("License: $($metadata.license) $($metadata.licenseUrl)")
  }
  $destination=Join-Path $noticeDir ($library.Name.Replace('/','-'))
  Get-ChildItem $package -Recurse -File | Where-Object { $_.Name -match 'license|licence|notice|copying' -and $_.Extension -in @('','.txt','.md','.html','.rtf') } | ForEach-Object {
   New-Item -ItemType Directory -Force $destination | Out-Null
   $relative=$_.FullName.Substring($package.Length).TrimStart('\','/').Replace('\','_').Replace('/','_')
   Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $destination $relative)
  }
 }
 $index | Set-Content (Join-Path $noticeDir 'COMPONENTS.txt') -Encoding utf8
 }
 Copy-Item ThirdParty/* publish/ThirdPartyNotices -Recurse -Force
 "Renderer and WindowsSettings subdirectories contain the exact dependency notices." | Set-Content publish/ThirdPartyNotices/COMPONENTS.txt -Encoding utf8
 if($Test){
  New-Item -ItemType Directory -Force test-results | Out-Null
  & "$PWD/publish/WirePulse.exe" --self-test
  if($LASTEXITCODE -ne 0){throw "Windows self-test failed before UI probes"}
  foreach($case in @(
   @{Name='editor-save';Args=@('--winui-editor-test-output','test-results/editor-save.json')},
   @{Name='editor-discard';Args=@('--winui-editor-test-output','test-results/editor-discard.json','--editor-test-discard')},
   @{Name='monitor-fps';Args=@('--windows-fps-test-output','test-results/monitor-fps.json')},
   @{Name='winui-native';Args=@('--winui-test-output','test-results/winui-native.json','--probe-seconds','35','--autostart')},
   @{Name='video-cadence';Args=@('--windows-video-test','--verify-video-cadence','--background-fixture','tests/fixtures/background.mp4','--probe-output','test-results/video-cadence.json')},
   @{Name='video-lifecycle';Args=@('--windows-video-test','--stress-disposal','--background-fixture','tests/fixtures/background.mp4','--probe-output','test-results/video-lifecycle.json')},
   @{Name='audio-loopback';Args=@('--windows-audio-test','--probe-output','test-results/audio-loopback.json')}
  )){
   $process=Start-Process -WindowStyle Hidden -FilePath "$PWD/publish/WirePulse.exe" -ArgumentList $case.Args -PassThru -RedirectStandardOutput "test-results/$($case.Name).log" -RedirectStandardError "test-results/$($case.Name).err"
   if(!$process.WaitForExit(45000)){$process.Kill($true);throw "$($case.Name) timed out"}
   foreach($diagnostic in @('WirePulse-editor-error.txt','WirePulse-settings-error.txt','WirePulse-editor-state.json')){if(Test-Path "$env:TEMP/$diagnostic"){Copy-Item "$env:TEMP/$diagnostic" "test-results/$($case.Name)-$diagnostic" -Force}}
   if(!(Test-Path "test-results/$($case.Name).json")){Get-Content "test-results/$($case.Name).err" -ErrorAction SilentlyContinue;throw "$($case.Name) produced no report"}
   $report=Get-Content "test-results/$($case.Name).json" -Raw | ConvertFrom-Json
   if($process.ExitCode -ne 0 -or !$report.valid){Get-Content "test-results/$($case.Name)*.json","test-results/$($case.Name)*.txt" -ErrorAction SilentlyContinue;throw "$($case.Name) failed; inspect test-results"}
   Write-Output "PASS $($case.Name)"
  }
 }
} finally { Pop-Location }
