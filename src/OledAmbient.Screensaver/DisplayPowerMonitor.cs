using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace OledAmbient.Screensaver;

internal sealed class DisplayPowerMonitor : IDisposable
{
    readonly HwndSource _window;
    readonly nint _registration;
    public bool DisplayOn { get; private set; } = true;
    static readonly Guid DisplayState = new("2b84c20e-ad23-4ddf-93db-05ffbd7efca5");

    [DllImport("user32.dll", SetLastError = true)]
    static extern nint RegisterPowerSettingNotification(nint recipient, ref Guid setting, uint flags);
    [DllImport("user32.dll")]
    static extern bool UnregisterPowerSettingNotification(nint registration);

    internal DisplayPowerMonitor()
    {
        _window = new HwndSource(new HwndSourceParameters("OledAmbient power notifications") {
            WindowStyle = unchecked((int)0x80000000), Width = 0, Height = 0
        });
        _window.AddHook(Message);
        var setting = DisplayState;
        _registration = RegisterPowerSettingNotification(_window.Handle, ref setting, 0);
        if (_registration == 0)
        {
            var error = Marshal.GetLastWin32Error();
            _window.Dispose();
            throw new Win32Exception(error);
        }
    }

    nint Message(nint window, int message, nint wParam, nint data, ref bool handled)
    {
        if (message == 0x0218)
        {
            if (wParam == 4) DisplayOn = false;
            if (wParam == 0x8013 && data != 0 && Marshal.PtrToStructure<Guid>(data) == DisplayState &&
                Marshal.ReadInt32(data, 16) == 4)
                DisplayOn = Marshal.ReadInt32(data, 20) == 1;
        }
        return 0;
    }

    public void Dispose()
    {
        if (_registration != 0) UnregisterPowerSettingNotification(_registration);
        _window.Dispose();
    }
}
