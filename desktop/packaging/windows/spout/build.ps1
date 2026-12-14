param([Parameter(Mandatory)][string]$BuildDirectory)
$ErrorActionPreference = 'Stop'
$root = (New-Item -ItemType Directory -Path $BuildDirectory -Force).FullName
$zip = Join-Path $root 'sdk.zip'
if (!(Test-Path -LiteralPath $zip)) {
    Invoke-WebRequest 'https://codeload.github.com/leadedge/Spout2/zip/refs/tags/2.007.018' -OutFile $zip
}
if ((Get-FileHash -LiteralPath $zip).Hash -ne '97CA8AD7E9B0678466D49B432B431A1E74D8ED2112DF9BB31F04A2238E3B7893') {
    throw 'Spout SDK archive hash mismatch.'
}
$source = Join-Path $root 'source/Spout2-2.007.018'
if (!(Test-Path -LiteralPath (Join-Path $source 'CMakeLists.txt'))) {
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $root 'source')
}
$output = Join-Path $root 'build'
cmake -S $PSScriptRoot -B $output -A x64 "-DSPOUT_SOURCE=$source"
if ($LASTEXITCODE) { throw 'Spout configure failed.' }
cmake --build $output --config Release --target WirePulseSpout
if ($LASTEXITCODE) { throw 'Spout build failed.' }
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination (Join-Path $output 'Release/LICENSE')
