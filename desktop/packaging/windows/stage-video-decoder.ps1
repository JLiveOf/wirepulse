param([Parameter(Mandatory)][string]$PublishDir)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../obj/video-decoder'
$version = '9.1'
$download = "https://github.com/GyanD/codexffmpeg/releases/download/$version/ffmpeg-$version-essentials_build.zip"
$expected = 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD'
New-Item -ItemType Directory -Force $root | Out-Null
$archive = Join-Path $root "ffmpeg-$version.zip"
if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $expected) {
    $pending = "$archive.download"
    Invoke-WebRequest -Uri $download -OutFile $pending
    if ((Get-FileHash -LiteralPath $pending).Hash -ne $expected) { throw 'FFmpeg archive hash mismatch.' }
    Move-Item -LiteralPath $pending -Destination $archive -Force
}
Expand-Archive -LiteralPath $archive -DestinationPath $root -Force
$source = Join-Path $root "ffmpeg-$version-essentials_build"
$destination = Join-Path $PublishDir 'VideoDecoder'
New-Item -ItemType Directory -Force $destination | Out-Null
Copy-Item -LiteralPath (Join-Path $source 'bin/ffmpeg.exe'),(Join-Path $source 'bin/ffprobe.exe'),(Join-Path $source 'LICENSE'),(Join-Path $source 'README.txt') -Destination $destination -Force
