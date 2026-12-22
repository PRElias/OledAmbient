using OledAmbient.Screensaver;
using System.Runtime.InteropServices;
using System.Text.Json;
using OledAmbient.Core;

SetProcessDpiAwarenessContext(new nint(-4));
if (args.Contains("--list-json"))
{
    Console.WriteLine(JsonSerializer.Serialize(MonitorPlacement.GetDetails().Select(m => new {
        device=m.Screen.Device, deviceId=m.DeviceId, name=m.Name,
        width=m.Screen.Bounds.Right-m.Screen.Bounds.Left, height=m.Screen.Bounds.Bottom-m.Screen.Bounds.Top,
        primary=(m.Screen.Flags&1)!=0
    })));
    return;
}
if (args.Contains("--verify-config"))
{
    var configured = MonitorPlacement.Select(Settings.Load());
    Console.WriteLine($"Monitor configurado: {configured.Device}, {configured.Bounds.Right-configured.Bounds.Left}x{configured.Bounds.Bottom-configured.Bounds.Top}");
    return;
}

MonitorPlacement.Details Fake(string device, string id, int width, int height, bool primary = false) => new(
    new MonitorPlacement.MonitorInfo { Device = device, Bounds = new() { Right=width, Bottom=height }, Flags=primary?1u:0u }, id, "Teste");
var laptop = Fake(@"\\.\DISPLAY1", "laptop-id", 1920, 1080, true);
var oled = Fake(@"\\.\DISPLAY2", "oled-id", 3440, 1440);
var pinned = new Settings { MonitorNumber=1, MonitorDeviceId="oled-id", MonitorWidth=3440, MonitorHeight=1440 };
if (MonitorPlacement.SelectTarget([laptop,oled],pinned).Device != oled.Screen.Device)
    throw new Exception("Identidade deve prevalecer sobre DISPLAY1 após reinício.");
if (MonitorPlacement.SelectTarget([laptop,Fake(@"\\.\DISPLAY3","oled-id",2560,1080)],pinned).Device != @"\\.\DISPLAY3")
    throw new Exception("Identidade deve continuar válida após mudar número e resolução.");
if (MonitorPlacement.SelectTarget([laptop,oled with {DeviceId="new-connector"}],pinned).Device != oled.Screen.Device)
    throw new Exception("Resolução única deve recuperar o OLED se a interface mudar.");
try { MonitorPlacement.SelectTarget([laptop],pinned); throw new Exception("Não pode voltar ao notebook sem o OLED."); }
catch (TargetMonitorUnavailableException) { }
try { MonitorPlacement.SelectTarget([oled with {DeviceId="other-1"},oled with {DeviceId="other-2"}],pinned); throw new Exception("Resolução ambígua não pode escolher qualquer tela."); }
catch (TargetMonitorUnavailableException) { }
Console.WriteLine("5 verificações de seleção após renumeração, resolução, desconexão e ambiguidade passaram.");
var center = CursorParking.PrimaryCenter();
var primary = MonitorPlacement.GetMonitors().First(m => (m.Flags & 1) != 0).Bounds;
if (center.X != primary.Left + (primary.Right - primary.Left) / 2 ||
    center.Y != primary.Top + (primary.Bottom - primary.Top) / 2)
    throw new Exception("Centro do monitor principal incorreto.");
Console.WriteLine($"Centro do monitor principal: {center.X},{center.Y}");
foreach (var monitor in MonitorPlacement.GetMonitors())
    Console.WriteLine($"Tela: {monitor.Device}, {monitor.Bounds.Right - monitor.Bounds.Left}x{monitor.Bounds.Bottom - monitor.Bounds.Top}, posição {monitor.Bounds.Left},{monitor.Bounds.Top}");

var selected = MonitorPlacement.Select(1);
Console.WriteLine($"Monitor selecionado: {selected.Device}, {selected.Bounds.Right - selected.Bounds.Left}x{selected.Bounds.Bottom - selected.Bounds.Top}, posição {selected.Bounds.Left},{selected.Bounds.Top}");
if (selected.Device != @"\\.\DISPLAY1" && (selected.Flags & 1) == 0)
    throw new Exception("A seleção deve usar DISPLAY1 ou o monitor principal como fallback.");
var fallback = MonitorPlacement.Select(9999);
if ((fallback.Flags & 1) == 0) throw new Exception("Monitor ausente deve usar o principal.");
Console.WriteLine($"Fallback: {fallback.Device}. Verificação concluída.");

[DllImport("user32.dll")]
static extern bool SetProcessDpiAwarenessContext(nint context);
