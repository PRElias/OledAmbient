using OledAmbient.Screensaver;
using System.Runtime.InteropServices;

SetProcessDpiAwarenessContext(new nint(-4));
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
