using System.ComponentModel;
using System.Runtime.InteropServices;
using OledAmbient.Core;

namespace OledAmbient.Screensaver;

internal static class MonitorPlacement
{
    internal sealed record Details(MonitorInfo Screen, string DeviceId, string Name);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MonitorInfo
    {
        public int Size;
        public Rect Bounds, WorkArea;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    delegate bool MonitorCallback(nint monitor, nint dc, ref Rect bounds, nint data);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    internal static List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        if (!EnumDisplayMonitors(0, 0, (nint monitor, nint dc, ref Rect bounds, nint data) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>(), Device = "" };
            if (GetMonitorInfo(monitor, ref info)) monitors.Add(info);
            return true;
        }, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());

        if (monitors.Count == 0) throw new InvalidOperationException("Nenhum monitor ativo encontrado.");
        return monitors;
    }

    internal static MonitorInfo Select(int number)
    {
        var monitors = GetMonitors();
        // Match the Windows display device, rather than enumeration order.
        var target = monitors.FindIndex(m => m.Device.Equals($@"\\.\DISPLAY{number}", StringComparison.OrdinalIgnoreCase));
        if (target >= 0) return monitors[target];
        return monitors.FirstOrDefault(m => (m.Flags & 1) != 0, monitors[0]);
    }

    internal static Details[] GetDetails() => GetMonitors().Select(screen =>
    {
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>(), DeviceName = "", Description = "", DeviceId = "", DeviceKey = "" };
        if (!EnumDisplayDevices(screen.Device, 0, ref device, 1)) return new Details(screen, "", screen.Device);
        return new Details(screen, device.DeviceId, device.Description);
    }).ToArray();

    internal static MonitorInfo Select(Settings settings) => SelectTarget(GetDetails(), settings);

    internal static MonitorInfo SelectTarget(IEnumerable<Details> devices, Settings settings)
    {
        var monitors = devices.ToArray();
        if (!string.IsNullOrWhiteSpace(settings.MonitorDeviceId))
        {
            var exact = monitors.FirstOrDefault(m => m.DeviceId.Equals(settings.MonitorDeviceId, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact.Screen;
        }
        if (settings.MonitorWidth > 0 && settings.MonitorHeight > 0)
        {
            var matching = monitors.Where(m => m.Screen.Bounds.Right - m.Screen.Bounds.Left == settings.MonitorWidth &&
                m.Screen.Bounds.Bottom - m.Screen.Bounds.Top == settings.MonitorHeight).ToArray();
            if (matching.Length == 1) return matching[0].Screen;
            throw new TargetMonitorUnavailableException();
        }
        if (!string.IsNullOrWhiteSpace(settings.MonitorDeviceId)) throw new TargetMonitorUnavailableException();
        return monitors.FirstOrDefault(m => m.Screen.Device.Equals($@"\\.\DISPLAY{settings.MonitorNumber}", StringComparison.OrdinalIgnoreCase))?.Screen
            ?? monitors.FirstOrDefault(m => (m.Screen.Flags & 1) != 0)?.Screen
            ?? throw new TargetMonitorUnavailableException();
    }

    internal static void Place(nint window, Settings settings)
    {
        var bounds = Select(settings).Bounds;
        // Native pixels avoid WPF unit conversion errors with mixed monitor DPI.
        // HWND_TOPMOST + SWP_NOACTIVATE: cover normal windows without taking focus.
        if (!SetWindowPos(window, new nint(-1), bounds.Left, bounds.Top,
            bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, 0x0010))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}

internal sealed class TargetMonitorUnavailableException : Exception
{
    internal TargetMonitorUnavailableException() : base("O monitor configurado não está disponível ou não pode ser identificado sem ambiguidade.") { }
}
