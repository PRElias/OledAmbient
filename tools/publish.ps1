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
foreach ($required in @("OledAmbient.Screensaver.exe","wwwroot\index.html")) {
    if (-not (Test-Path (Join-Path $out $required))) { throw "Arquivo de publicação ausente: $required" }
}
$mediaSource = Join-Path $root 'src\OledAmbient.Web\media'
$mediaOutput = Join-Path $out 'wwwroot\media'
New-Item -ItemType Directory -Path $mediaOutput -Force | Out-Null
$videos = @(Get-ChildItem -LiteralPath $mediaSource -File | Where-Object { $_.Extension.ToLowerInvariant() -in @('.mp4','.webm') } | Sort-Object Name)
foreach ($video in $videos) {
    if (-not (Test-Path -LiteralPath (Join-Path $mediaOutput $video.Name))) { throw "Vídeo não publicado: $($video.Name)" }
}
ConvertTo-Json -InputObject @($videos | ForEach-Object { $_.Name }) | Set-Content -LiteralPath (Join-Path $mediaOutput 'playlist.json') -Encoding utf8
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
