param([Parameter(Mandatory)][string]$PublishDir)
$ErrorActionPreference = 'Stop'
# Reject stale artifacts from earlier builds. Never remove the operator's files.
$blocked = Get-ChildItem -LiteralPath $PublishDir -Recurse -Force |
    Where-Object { $_.Name -match '^(VideoDecoder|ffmpeg(\.exe)?|ffprobe(\.exe)?|ffplay(\.exe)?|av(codec|format|util)-.*\.dll)$' }
if ($blocked) { throw 'External decoder in staging. Use a clean publication directory.' }
