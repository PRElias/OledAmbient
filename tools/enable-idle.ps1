[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateRange(1, 86400)][int]$IdleSeconds = 30,
    [ValidateSet('win-x64', 'win-arm64')][string]$Runtime = 'win-x64',
    [switch]$Disable,
    [switch]$DisableBlackout
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $root "artifacts\$Runtime\OledAmbient.Screensaver.exe"
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (-not (Test-Path -LiteralPath $executable)) { throw 'Publique primeiro com tools\publish.ps1.' }
$action = if ($Disable) { 'Desativar a inicialização automática do OledAmbient' } else { "Iniciar o OledAmbient após $IdleSeconds segundos sem uso, somente na tela configurada" }
if (-not $PSCmdlet.ShouldProcess($executable, $action)) { return }

# Stop the previous watcher cleanly before changing its timeout.
$existing = @(Get-CimInstance Win32_Process -Filter "Name = 'OledAmbient.Screensaver.exe'" |
    Where-Object { $_.ExecutablePath -eq $executable -and $_.CommandLine -match '--idle=' })
$stop = Start-Process -FilePath $executable -ArgumentList '--stop-idle' -WindowStyle Hidden -PassThru
if (-not $stop.WaitForExit(5000) -or $stop.ExitCode -ne 0) { throw 'Não foi possível enviar o pedido de parada.' }
foreach ($instance in $existing) {
    $process = Get-Process -Id $instance.ProcessId -ErrorAction SilentlyContinue
    if ($process -and -not $process.WaitForExit(5000)) { throw 'O monitor de inatividade anterior não encerrou.' }
}
if ($Disable) {
    Remove-ItemProperty -LiteralPath $runKey -Name 'OledAmbient' -ErrorAction SilentlyContinue
    Write-Host 'Inicialização automática do OledAmbient desativada.'
    return
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class OledAmbientIdleSettings {
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    public static extern bool Set(uint action, uint value, IntPtr unused, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    public static extern bool Get(uint action, uint unused, out int value, uint flags);
}
'@
# Preserve the Windows screen saver. Restore preferences replaced by older versions.
$desktopKey = 'HKCU:\Control Panel\Desktop'
$desktop = Get-ItemProperty -LiteralPath $desktopKey
$currentSaver = [Environment]::ExpandEnvironmentVariables([string]$desktop.'SCRNSAVE.EXE').Trim('"')
$backupPath = Join-Path $root 'artifacts\screensaver-settings.backup.json'
if ([IO.Path]::GetFileName($currentSaver) -eq 'OledAmbient.scr' -and (Test-Path -LiteralPath $backupPath)) {
    $previous = Get-Content -LiteralPath $backupPath -Raw -Encoding utf8 | ConvertFrom-Json
    $nativeSaver = [Environment]::ExpandEnvironmentVariables([string]$previous.Executable)
    if ($nativeSaver -and (Test-Path -LiteralPath $nativeSaver) -and [IO.Path]::GetFileName($nativeSaver) -ne 'OledAmbient.scr') {
        New-ItemProperty -LiteralPath $desktopKey -Name 'SCRNSAVE.EXE' -Value $nativeSaver -PropertyType String -Force | Out-Null
        foreach ($setting in @(@(0x000F, [int]$previous.TimeoutSeconds), @(0x0011, [int]$previous.Active))) {
            if (-not [OledAmbientIdleSettings]::Set($setting[0], $setting[1], [IntPtr]::Zero, 3)) {
                throw [System.ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
            }
        }
        Write-Host "Protetor anterior restaurado: $nativeSaver, $($previous.TimeoutSeconds) segundos."
    }
}
if ($DisableBlackout) {
    $settingsPath = Join-Path $env:LOCALAPPDATA 'OledAmbient\settings.json'
    if (Test-Path -LiteralPath $settingsPath) {
        $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding utf8 | ConvertFrom-Json
        $settings | Add-Member -NotePropertyName blackoutMinutes -NotePropertyValue 0 -Force
        $settings | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $settingsPath -Encoding utf8
        Write-Host 'Blackout interno desativado.'
    }
}
$command = '"' + $executable + '" --idle=' + $IdleSeconds
# Retire old sensor/audio options while preserving monitor and news preferences.
$settingsPath = Join-Path $env:LOCALAPPDATA 'OledAmbient\settings.json'
if (Test-Path -LiteralPath $settingsPath) {
    $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding utf8 | ConvertFrom-Json
    foreach ($obsolete in @('showHardware','showAudio','useSharedHardware','fps')) { $settings.PSObject.Properties.Remove($obsolete) }
    $settings | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $settingsPath -Encoding utf8
}
New-Item -Path $runKey -Force | Out-Null
New-ItemProperty -LiteralPath $runKey -Name 'OledAmbient' -Value $command -PropertyType String -Force | Out-Null
$watcher = Start-Process -FilePath $executable -ArgumentList "--idle=$IdleSeconds" -WindowStyle Hidden -PassThru
if ($watcher.WaitForExit(1500)) { throw "O monitor de inatividade encerrou antes do esperado (código $($watcher.ExitCode))." }
Write-Host "Ativado após $IdleSeconds segundos, somente no monitor configurado. PID: $($watcher.Id)"
Write-Host 'Inicialização no logon registrada; preferências do protetor de tela e de energia do Windows preservadas.'
