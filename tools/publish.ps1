param(
    [ValidateSet("win-x64", "win-arm64")][string]$Runtime = "win-x64",
    [switch]$SelfContained
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "artifacts\$Runtime"
$project = Join-Path $root "src\OledAmbient.Screensaver\OledAmbient.Screensaver.csproj"
$sc = if ($SelfContained) { "true" } else { "false" }
dotnet publish $project -c Release -r $Runtime --self-contained $sc -o $out
if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet publish." }
foreach ($required in @("OledAmbient.Screensaver.exe","wwwroot\index.html","wwwroot\media\ambient.mp4")) {
    if (-not (Test-Path (Join-Path $out $required))) { throw "Arquivo de publicação ausente: $required" }
}
Copy-Item (Join-Path $out "OledAmbient.Screensaver.exe") (Join-Path $out "OledAmbient.scr") -Force
# Remove only known generated files from the discontinued sensor/audio packages.
$obsolete = @('LibreHardwareMonitorLib.dll','BlackSharp.Core.dll','DiskInfoToolkit.dll','HidSharp.dll',
    'libMonoPosixHelper.dll','MonoPosixHelper.dll','Mono.Posix.NETStandard.dll','RAMSPDToolkit-NDD.dll',
    'System.IO.Ports.dll','System.Management.dll','NAudio.dll','NAudio.Asio.dll','NAudio.Core.dll',
    'NAudio.Midi.dll','NAudio.Wasapi.dll','NAudio.WinForms.dll','NAudio.WinMM.dll','wwwroot\signalr-lite.js')
foreach ($file in $obsolete) {
    $target = Join-Path $out $file
    if (Test-Path -LiteralPath $target -PathType Leaf) { Remove-Item -LiteralPath $target -Force }
}
Write-Host "Publicado em $out. Mantenha os arquivos juntos."
