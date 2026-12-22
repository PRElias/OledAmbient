using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using OledAmbient.Core;

namespace OledAmbient.Screensaver;

internal sealed class IdleWatcher : IDisposable
{
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly uint _timeout;
    readonly Mutex _mutex;
    readonly EventWaitHandle _stop;
    Process? _child;
    uint? _launchedForInput;
    uint? _yieldedForInput, _nativeRequestedForInput;
    DisplayPowerMonitor? _power;
    SharedHardwareServer? _hardware;
    long _startedAt;
    long _monitorProbeAt;
    bool _ownsMutex;
    static string StopEventName => $@"Local\OledAmbient.StopIdleWatcher.{Process.GetCurrentProcess().SessionId}";
    static string MutexName => $@"Local\OledAmbient.IdleWatcher.{Process.GetCurrentProcess().SessionId}";
    internal static bool IsRunning
    {
        get
        {
            try { using var mutex = Mutex.OpenExisting(MutexName); return true; }
            catch (WaitHandleCannotBeOpenedException) { return false; }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size, Tick; }
    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LastInput input);

    internal IdleWatcher(int seconds)
    {
        _timeout = checked((uint)seconds * 1000);
        _stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopEventName);
        _mutex = new Mutex(true, MutexName, out _ownsMutex);
        if (!_ownsMutex) return;
        try { _power = new DisplayPowerMonitor(); }
        catch (Exception ex) { App.WriteLog(ex); }
        try { EnsureHardware(Settings.Load()); }
        catch (Exception ex) { App.WriteLog(ex); }
        _timer.Tick += Tick;
        _timer.Start();
    }

    internal bool Started => _ownsMutex;
    void EnsureHardware(Settings settings)
    {
        if (_hardware is null && settings.ShowHardware && !settings.Demo)
            _hardware = new SharedHardwareServer(report: App.WriteLog);
    }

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
            var elapsed = unchecked((uint)Environment.TickCount - input.Tick);
            var windows = WindowsSession.Read();
            var displayOn = _power?.DisplayOn ?? true;
            var yield = IdleTiming.ShouldYield(elapsed, windows.SaverEnabled, windows.SaverSeconds,
                windows.SaverRunning, windows.DesktopReady, displayOn);
            if (yield)
            {
                if (_yieldedForInput != input.Tick) App.WriteEvent("Controle devolvido ao Windows: protetor nativo, bloqueio ou energia.");
                _yieldedForInput = input.Tick;
                if (windows.SaverRunning || !windows.DesktopReady || !displayOn) _nativeRequestedForInput = input.Tick;
            }
            else if (elapsed < _timeout)
            {
                // A single key can dismiss the native saver; allow the next idle period normally.
                _yieldedForInput = null;
                _nativeRequestedForInput = null;
            }
            if (_child is not null)
            {
                if (!_child.HasExited)
                {
                    if (yield || _yieldedForInput == input.Tick) { WindowCloseSignal.Request(_child); return; }
                    // Let cursor repositioning settle before watching new input.
                    var startupMs = (long)Stopwatch.GetElapsedTime(_startedAt).TotalMilliseconds;
                    if (startupMs < 1400) _launchedForInput = input.Tick;
                    else if (IdleTiming.ShouldClose(input.Tick, _launchedForInput, startupMs)) WindowCloseSignal.Request(_child);
                    return;
                }
                _child.Dispose();
                _child = null;
            }
            if (_yieldedForInput == input.Tick)
            {
                if (windows.DesktopReady && displayOn && !windows.SaverRunning && _nativeRequestedForInput != input.Tick &&
                    IdleTiming.SaverDue(elapsed, windows.SaverEnabled, windows.SaverSeconds))
                {
                    _nativeRequestedForInput = input.Tick;
                    if (WindowsSession.StartConfiguredSaver()) App.WriteEvent("Ativação solicitada ao protetor configurado no Windows.");
                }
                return;
            }
            if (!IdleTiming.ShouldLaunch(unchecked((uint)Environment.TickCount), input.Tick, _timeout, _launchedForInput)) return;
            if (_monitorProbeAt != 0 && Stopwatch.GetElapsedTime(_monitorProbeAt).TotalSeconds < 2) return;
            _monitorProbeAt = Stopwatch.GetTimestamp();
            try
            {
                var settings = Settings.Load();
                MonitorPlacement.Select(settings);
                EnsureHardware(settings);
            }
            catch (TargetMonitorUnavailableException) { return; }
            CursorParking.MoveToPrimaryCenter();
            GetLastInputInfo(ref input);
            _launchedForInput = input.Tick;
            _startedAt = Stopwatch.GetTimestamp();
            App.WriteEvent("OledAmbient aberto por inatividade.");
            _child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "/s --cursor-positioned --shared-hardware")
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
            if (!_child.HasExited) WindowCloseSignal.Request(_child);
            _child.Dispose();
        }
        if (_ownsMutex) { _mutex.ReleaseMutex(); _ownsMutex = false; }
        _mutex.Dispose();
        _stop.Dispose();
        _power?.Dispose();
        _hardware?.Dispose();
    }
}
