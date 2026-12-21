using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OledAmbient.Screensaver;

internal static class CursorParking
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetCursorPos(int x, int y);

    internal static (int X, int Y) PrimaryCenter()
    {
        var bounds = MonitorPlacement.GetMonitors().First(m => (m.Flags & 1) != 0).Bounds;
        return (bounds.Left + (bounds.Right - bounds.Left) / 2,
            bounds.Top + (bounds.Bottom - bounds.Top) / 2);
    }

    internal static void MoveToPrimaryCenter()
    {
        var (x, y) = PrimaryCenter();
        if (!SetCursorPos(x, y)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
