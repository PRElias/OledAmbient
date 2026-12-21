using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace OledAmbient.Screensaver;

internal sealed class IdleWatcher : IDisposable
{
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly uint _timeout;
    readonly Mutex _mutex;
    readonly EventWaitHandle _stop;
    Process? _child;
    uint? _launchedForInput;
    long _startedAt;
    bool _ownsMutex;
    static string StopEventName => $@"Local\OledAmbient.StopIdleWatcher.{Process.GetCurrentProcess().SessionId}";

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size, Tick; }
    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LastInput input);

    internal IdleWatcher(int seconds)
    {
        _timeout = checked((uint)seconds * 1000);
        _stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopEventName);
        _mutex = new Mutex(true, $@"Local\OledAmbient.IdleWatcher.{Process.GetCurrentProcess().SessionId}", out _ownsMutex);
        if (!_ownsMutex) return;
        _timer.Tick += Tick;
        _timer.Start();
    }

    internal bool Started => _ownsMutex;

    internal static void RequestStop()
    {
        try { using var signal = EventWaitHandle.OpenExisting(StopEventName); signal.Set(); }
        catch (WaitHandleCannotBeOpenedException) { }
    }

    void Tick(object? sender, EventArgs args)
    {
        try
        {
            if (_stop.WaitOne(0)) { Application.Current.Shutdown(); return; }
            var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
            if (!GetLastInputInfo(ref input)) return;
            if (_child is not null)
            {
                if (!_child.HasExited)
                {
                    // Let cursor repositioning settle before watching new input.
                    var startupMs = (long)Stopwatch.GetElapsedTime(_startedAt).TotalMilliseconds;
                    if (startupMs < 1400) _launchedForInput = input.Tick;
                    else if (IdleTiming.ShouldClose(input.Tick, _launchedForInput, startupMs)) _child.CloseMainWindow();
                    return;
                }
                _child.Dispose();
                _child = null;
            }
            if (!IdleTiming.ShouldLaunch(unchecked((uint)Environment.TickCount), input.Tick, _timeout, _launchedForInput)) return;
            CursorParking.MoveToPrimaryCenter();
            GetLastInputInfo(ref input);
            _launchedForInput = input.Tick;
            _startedAt = Stopwatch.GetTimestamp();
            _child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "/s --cursor-positioned")
            {
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory
            });
        }
        catch (Exception ex) { App.WriteLog(ex); }
    }

    public void Dispose()
    {
        _timer.Stop();
        if (_child is not null)
        {
            if (!_child.HasExited) _child.CloseMainWindow();
            _child.Dispose();
        }
        if (_ownsMutex) { _mutex.ReleaseMutex(); _ownsMutex = false; }
        _mutex.Dispose();
        _stop.Dispose();
    }
}
