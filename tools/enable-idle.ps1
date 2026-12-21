[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateRange(1, 86400)][int]$IdleSeconds = 30,
    [ValidateSet('win-x64', 'win-arm64')][string]$Runtime = 'win-x64',
    [switch]$Disable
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
# Windows screen saver mode darkens the other displays; use the normal desktop.
if (-not [OledAmbientIdleSettings]::Set(0x0011, 0, [IntPtr]::Zero, 3)) {
    throw [System.ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
}
$active = 1
if (-not [OledAmbientIdleSettings]::Get(0x0010, 0, [ref]$active, 0) -or $active -ne 0) {
    throw 'O Windows não confirmou a desativação do protetor de tela nativo.'
}
$command = '"' + $executable + '" --idle=' + $IdleSeconds
New-Item -Path $runKey -Force | Out-Null
New-ItemProperty -LiteralPath $runKey -Name 'OledAmbient' -Value $command -PropertyType String -Force | Out-Null
$watcher = Start-Process -FilePath $executable -ArgumentList "--idle=$IdleSeconds" -WindowStyle Hidden -PassThru
if ($watcher.WaitForExit(1500)) { throw "O monitor de inatividade encerrou antes do esperado (código $($watcher.ExitCode))." }
Write-Host "Ativado após $IdleSeconds segundos, somente no monitor configurado. PID: $($watcher.Id)"
Write-Host 'Inicialização no logon registrada; protetor de tela nativo desativado.'
