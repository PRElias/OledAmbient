using Microsoft.AspNetCore.SignalR;
using OledAmbient.Core;

namespace OledAmbient.Server;

public sealed class TelemetryWorker(Settings settings, IHubContext<TelemetryHub> hub, ILogger<TelemetryWorker> log) : BackgroundService
{
    HardwareFrame _hardware = HardwareFrame.Empty("starting");
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (settings.Demo)
        {
            using var demoTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            while (await demoTimer.WaitForNextTickAsync(ct))
            {
                double t = Environment.TickCount64/1000.0;
                var hardware = new HardwareFrame(26+17*Math.Sin(t*.44), 47+3*Math.Sin(t*.13),
                    35+21*Math.Cos(t*.23), 55+4*Math.Cos(t*.17), 42+2*Math.Sin(t*.1), "CPU demo", "GPU demo", "demo");
                var bands = Enumerable.Range(0,Spectrum.BandCount).Select(i =>
                    (float)Math.Clamp((.42+.23*Math.Sin(i*.28+t*3)+.22*Math.Cos(i*.41-t*2))*(1-i/100.0),0,1)).ToArray();
                await hub.Clients.All.SendAsync("telemetry", new { hardware, audio = new AudioFrame(bands,.25f,"demo") },ct);
            }
            return;
        }
        using var audio = new Spectrum();
        if (settings.ShowAudio) audio.Start();
        var hardwareTask = settings.ShowHardware ? Task.Run(() => ReadHardware(ct), ct) : Task.CompletedTask;
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            while (await timer.WaitForNextTickAsync(ct))
            {
                var hardware = Volatile.Read(ref _hardware);
                var spectrum = settings.ShowAudio ? audio.Read() : new AudioFrame(new float[Spectrum.BandCount],0,"disabled");
                await hub.Clients.All.SendAsync("telemetry", new { hardware, audio = spectrum },ct);
            }
        }
        finally
        {
            try { await hardwareTask; } catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        }
    }
    async Task ReadHardware(CancellationToken ct)
    {
        try
        {
            if (settings.UseSharedHardware)
            {
                using var sharedTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));
                do
                {
                    try { Volatile.Write(ref _hardware, await SharedHardwareServer.ReadAsync(ct)); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                    catch (Exception ex)
                    {
                        Volatile.Write(ref _hardware, HardwareFrame.Empty("unavailable"));
                        log.LogWarning(ex, "Sensores compartilhados indisponíveis; sem reabrir drivers na janela.");
                    }
                } while (await sharedTimer.WaitForNextTickAsync(ct));
                return;
            }
            using var reader = new HardwareReader();
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            do
            {
                try { Volatile.Write(ref _hardware,reader.Read()); }
                catch (Exception ex)
                {
                    Volatile.Write(ref _hardware, HardwareFrame.Empty("unavailable"));
                    log.LogWarning(ex,"Falha na leitura de sensores; tentando novamente.");
                    await Task.Delay(TimeSpan.FromSeconds(5),ct);
                }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Volatile.Write(ref _hardware,HardwareFrame.Empty("unavailable"));
            log.LogWarning(ex,"Monitoramento de hardware indisponível.");
        }
    }
}
