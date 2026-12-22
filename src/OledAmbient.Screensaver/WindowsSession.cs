using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace OledAmbient.Screensaver;

internal readonly record struct WindowsIdleState(bool SaverEnabled, uint SaverSeconds, bool SaverRunning, bool DesktopReady);

internal static class WindowsSession
{
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    static extern bool GetSetting(uint action, uint unused, out int value, uint flags);
    [DllImport("user32.dll")]
    static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode)]
    static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder text, uint bytes, out uint needed);
    [DllImport("user32.dll")]
    static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll")]
    static extern nint GetDesktopWindow();
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    internal static WindowsIdleState Read()
    {
        GetSetting(0x0010, 0, out var active, 0);
        GetSetting(0x000E, 0, out var seconds, 0);
        GetSetting(0x0072, 0, out var running, 0);
        using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
        var saver = Environment.ExpandEnvironmentVariables(key?.GetValue("SCRNSAVE.EXE") as string ?? "").Trim('"');
        var ownSaver = Path.GetFileName(saver).Equals("OledAmbient.scr", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(saver).Equals("OledAmbient.Screensaver.exe", StringComparison.OrdinalIgnoreCase);
        return new(active != 0 && saver.Length > 0 && !ownSaver, (uint)Math.Max(0, seconds), running != 0, DesktopReady());
    }

    static bool DesktopReady()
    {
        var desktop = OpenInputDesktop(0, false, 1);
        if (desktop == 0) return false;
        try
        {
            var name = new StringBuilder(256);
            return GetUserObjectInformation(desktop, 2, name, 512, out _) &&
                name.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseDesktop(desktop); }
    }

    internal static bool StartConfiguredSaver() => PostMessage(GetDesktopWindow(), 0x0112, 0xF140, 0);
}
