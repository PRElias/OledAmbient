using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace OledAmbient.Core;

// Keep driver initialization outside the visual window's lifetime. Only requests
// from a visible telemetry client trigger updates; no polling while hidden.
public sealed class SharedHardwareServer : IDisposable
{
    public static string DefaultPipeName => "OledAmbient.Hardware." + Process.GetCurrentProcess().SessionId;
    readonly string _pipeName;
    readonly Func<IHardwareReader> _factory;
    readonly Action<Exception>? _report;
    readonly CancellationTokenSource _stop = new();
    readonly Task _worker;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public SharedHardwareServer(Func<IHardwareReader>? factory = null, string? pipeName = null, Action<Exception>? report = null)
    {
        _factory = factory ?? (() => new HardwareReader());
        _pipeName = pipeName ?? DefaultPipeName;
        _report = report;
        var token = _stop.Token;
        _worker = Task.Run(() => Serve(token));
    }

    async Task Serve(CancellationToken token)
    {
        IHardwareReader? reader = null;
        var frame = HardwareFrame.Empty("unavailable");
        long lastRead = 0;
        var usable = true;
        void Refresh()
        {
            if (!usable) return;
            try { reader ??= _factory(); frame = reader.Read(); lastRead = Stopwatch.GetTimestamp(); }
            catch (Exception ex) { usable = false; Report(ex); frame = HardwareFrame.Empty("unavailable"); }
        }
        try
        {
            Refresh(); // Warm up once when the watcher starts, not at each activation.
            while (!token.IsCancellationRequested)
            {
                using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.Out, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(token);
                if (lastRead == 0 || Stopwatch.GetElapsedTime(lastRead).TotalSeconds >= 1) Refresh();
                try
                {
                    await JsonSerializer.SerializeAsync(pipe, frame, Json, token);
                    await pipe.FlushAsync(token);
                }
                catch (IOException) { } // A closing visual window can disconnect at any time.
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Report(ex); }
        finally
        {
            try { reader?.Dispose(); }
            catch (Exception ex) { Report(ex); }
        }
    }

    void Report(Exception error) { try { _report?.Invoke(error); } catch { } }

    public static async Task<HardwareFrame> ReadAsync(CancellationToken token, string? pipeName = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        using var client = new NamedPipeClientStream(".", pipeName ?? DefaultPipeName,
            PipeDirection.In, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(timeout.Token);
        return await JsonSerializer.DeserializeAsync<HardwareFrame>(client, Json, timeout.Token)
            ?? HardwareFrame.Empty("unavailable");
    }

    public void Dispose()
    {
        _stop.Cancel();
        if (_worker.Wait(TimeSpan.FromSeconds(2))) _stop.Dispose();
        else _ = _worker.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
    }
}
