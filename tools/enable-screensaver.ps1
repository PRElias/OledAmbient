[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateRange(1, 86400)][int]$IdleSeconds = 30,
    [ValidateSet('win-x64', 'win-arm64')][string]$Runtime = 'win-x64'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$saver = Join-Path $root "artifacts\$Runtime\OledAmbient.scr"
$desktopKey = 'HKCU:\Control Panel\Desktop'
foreach ($file in @($saver, (Join-Path (Split-Path $saver) 'wwwroot\index.html'))) {
    if (-not (Test-Path -LiteralPath $file)) { throw "Publique primeiro com tools\publish.ps1. Arquivo ausente: $file" }
}
if (-not $PSCmdlet.ShouldProcess($saver, "Ativar protetor de tela após $IdleSeconds segundos de inatividade para o usuário atual")) { return }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace OledAmbient {
    public static class ScreenSaverSettings {
        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        public static extern bool Set(uint action, uint value, IntPtr unused, uint flags);
        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        public static extern bool Get(uint action, uint unused, out int value, uint flags);
    }
}
'@
function Get-SaverValue([uint32]$action) {
    $value = 0
    if (-not [OledAmbient.ScreenSaverSettings]::Get($action, 0, [ref]$value, 0)) {
        throw [System.ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
    }
    return $value
}

$backup = Join-Path $root 'artifacts\screensaver-settings.backup.json'
if (-not (Test-Path -LiteralPath $backup)) {
    $previous = Get-ItemProperty -LiteralPath $desktopKey
    @{
        Executable = $previous.'SCRNSAVE.EXE'
        Active = Get-SaverValue 0x0010
        TimeoutSeconds = Get-SaverValue 0x000E
    } | ConvertTo-Json | Set-Content -LiteralPath $backup -Encoding utf8
}
New-ItemProperty -LiteralPath $desktopKey -Name 'SCRNSAVE.EXE' -Value $saver -PropertyType String -Force | Out-Null
foreach ($setting in @(@(0x000F, $IdleSeconds), @(0x0011, 1))) {
    if (-not [OledAmbient.ScreenSaverSettings]::Set($setting[0], $setting[1], [IntPtr]::Zero, 3)) {
        throw [System.ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
    }
}
if ((Get-SaverValue 0x0010) -ne 1 -or (Get-SaverValue 0x000E) -ne $IdleSeconds) {
    throw 'O Windows não confirmou a ativação ou o tempo configurado.'
}
if ((Get-ItemPropertyValue -LiteralPath $desktopKey -Name 'SCRNSAVE.EXE') -ne $saver) {
    throw 'O Windows não confirmou o executável configurado.'
}
Write-Host "Ativado: $saver"
Write-Host "Inatividade: $IdleSeconds segundos. Configurações anteriores: $backup"
