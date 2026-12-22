using System.Diagnostics;

namespace OledAmbient.Screensaver;

internal sealed class WindowCloseSignal : IDisposable
{
    readonly EventWaitHandle _signal = new(false, EventResetMode.AutoReset, Name(Environment.ProcessId));
    static string Name(int pid) => $@"Local\OledAmbient.CloseWindow.{pid}";
    internal bool Requested => _signal.WaitOne(0);

    internal static void Request(Process process)
    {
        if (process.HasExited) return;
        try { using var signal = EventWaitHandle.OpenExisting(Name(process.Id)); signal.Set(); }
        catch (WaitHandleCannotBeOpenedException) { process.CloseMainWindow(); }
    }

    public void Dispose() => _signal.Dispose();
}
