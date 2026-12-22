using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using OledAmbient.Core;

if (args.Contains("--shared-probe"))
{
    var name = "OledAmbient.Hardware.Probe." + Guid.NewGuid().ToString("N");
    Console.WriteLine("Inicialização única dos sensores; nenhuma captura de áudio.");
    using var server = new SharedHardwareServer(pipeName: name, report: ex => Console.WriteLine(ex.GetType().Name));
    await Task.Delay(2500);
    for (var i=1;i<=5;i++)
    {
        var frame = await SharedHardwareServer.ReadAsync(CancellationToken.None, name);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} cliente visual {i} conectado e desconectado: {frame.Status}");
        await Task.Delay(1000);
    }
    return;
}
if (args.Length == 0)
{
    var checks = 0;
    void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    var fake = new FakeHardware();
    var created = 0;
    var name = "OledAmbient.Hardware.Test." + Guid.NewGuid().ToString("N");
    using (var server = new SharedHardwareServer(() => { Interlocked.Increment(ref created); return fake; }, name))
    {
        for (var i=0;i<5;i++)
        {
            var frame = await SharedHardwareServer.ReadAsync(CancellationToken.None,name);
            Check(frame.Status=="live", "Cliente deve receber dados do observador.");
        }
        Check(created==1 && fake.Disposed==0, "Ativar/desativar clientes não reabre nem encerra sensores.");
        var reads = fake.Reads;
        await Task.Delay(1200);
        Check(fake.Reads==reads, "Sensores não são consultados enquanto não há clientes.");
        await SharedHardwareServer.ReadAsync(CancellationToken.None,name);
        Check(fake.Reads>reads, "Ao voltar a exibir, atualizar os dados sem recriar sensores.");
    }
    Check(fake.Disposed==1, "Encerrar sensores apenas ao parar o observador.");
    var attempts = 0;
    using (var server = new SharedHardwareServer(() => { Interlocked.Increment(ref attempts); throw new IOException("Falha simulada"); }, name))
    {
        var frame = await SharedHardwareServer.ReadAsync(CancellationToken.None,name);
        Check(frame.Status=="unavailable" && attempts==1,"Falha dos sensores deve retornar indisponível.");
        await SharedHardwareServer.ReadAsync(CancellationToken.None,name);
        Check(attempts==1,"Não insistir em reabrir drivers com falha.");
    }
    Console.WriteLine($"{checks} verificações de reutilização dos sensores passaram.");
    return;
}

if (args.Contains("--devices"))
{
    using var enumerator = new MMDeviceEnumerator();
    using var multimedia = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
    var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
    foreach (var device in devices)
    {
        using (device)
        {
            Console.WriteLine($"Saída: {device.FriendlyName}; padrão multimídia={device.ID==multimedia.ID}");
            try
            {
                var sessions = device.AudioSessionManager.Sessions;
                for (var i=0;i<sessions.Count;i++)
                {
                    using var session = sessions[i];
                    if (session.State != AudioSessionState.AudioSessionStateActive) continue;
                    var name = session.GetProcessID == 0 ? "sistema" : System.Diagnostics.Process.GetProcessById((int)session.GetProcessID).ProcessName;
                    Console.WriteLine("  Sessão ativa: " + name);
                }
            }
            catch (Exception ex) { Console.WriteLine("  Sessões indisponíveis: " + ex.GetType().Name); }
        }
    }
    return;
}
if (args.Contains("--hardware-steady"))
{
    using var reader = new HardwareReader();
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} abertura única dos sensores");
    Console.WriteLine("Estado: " + reader.Read().Status);
    await Task.Delay(2000);
    for (var i=1;i<=8;i++)
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} leitura contínua {i}: {reader.Read().Status}");
        await Task.Delay(1000);
    }
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} encerramento único dos sensores");
    return;
}
if (args.Contains("--hardware"))
{
    for (var i=1;i<=3;i++)
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} início dos sensores {i}");
        try
        {
            using var reader = new HardwareReader();
            Console.WriteLine("Estado: " + reader.Read().Status);
            await Task.Delay(1500);
        }
        catch (Exception ex) { Console.WriteLine("Sensores: " + ex.GetType().Name); }
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} sensores {i} encerrados");
        await Task.Delay(1500);
    }
    return;
}

if (!args.Contains("--probe"))
{
    Console.WriteLine("Use --probe para testar três ciclos de captura sem janela, vídeo ou sensores. Nenhum áudio é salvo.");
    return;
}
using (var enumerator = new MMDeviceEnumerator())
using (var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
    Console.WriteLine("Saída padrão: " + device.FriendlyName);
for (var i=1; i<=3; i++)
{
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} início da captura {i}");
    using (var spectrum = new Spectrum())
    {
        spectrum.Start();
        await Task.Delay(1500);
        Console.WriteLine("Estado: " + spectrum.Read().Status);
    }
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} captura {i} encerrada");
    await Task.Delay(1500);
}

sealed class FakeHardware : IHardwareReader
{
    public int Reads, Disposed;
    public HardwareFrame Read() { Interlocked.Increment(ref Reads); return new(20,40,30,50,40,"Teste","Teste","live"); }
    public void Dispose() => Interlocked.Increment(ref Disposed);
}
