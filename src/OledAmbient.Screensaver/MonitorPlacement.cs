using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OledAmbient.Screensaver;

internal static class MonitorPlacement
{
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

    internal static void Place(nint window, int number)
    {
        var bounds = Select(number).Bounds;
        // Native pixels avoid WPF unit conversion errors with mixed monitor DPI.
        // HWND_TOPMOST + SWP_NOACTIVATE: cover normal windows without taking focus.
        if (!SetWindowPos(window, new nint(-1), bounds.Left, bounds.Top,
            bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, 0x0010))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
