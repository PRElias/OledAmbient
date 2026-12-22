using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using OledAmbient.Core;
using OledAmbient.Server;

namespace OledAmbient.Screensaver;
public partial class App : Application
{
    IdleWatcher? _idleWatcher;
    // A .scr preview child-window integration is deliberately not implemented in this MVP.
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WebApplication? server = null;
        try
        {
            if (e.Args.Contains("--stop-idle", StringComparer.OrdinalIgnoreCase))
            {
                IdleWatcher.RequestStop();
                Shutdown(); return;
            }
            var idleArgument = e.Args.FirstOrDefault(a => a.StartsWith("--idle=", StringComparison.OrdinalIgnoreCase));
            if (idleArgument is not null)
            {
                if (!int.TryParse(idleArgument[7..], out var seconds) || seconds < 1 || seconds > 86400)
                    throw new ArgumentException("Use --idle=30 (entre 1 e 86400 segundos).");
                _idleWatcher = new IdleWatcher(seconds);
                if (!_idleWatcher.Started) { _idleWatcher.Dispose(); _idleWatcher = null; Shutdown(); }
                return;
            }
            if (e.Args.Any(a => a.Equals("/p", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("/p:", StringComparison.OrdinalIgnoreCase))) { Shutdown(); return; }
            var settings = Settings.Load();
            if (e.Args.Any(a => a.Equals("/c", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("/c:", StringComparison.OrdinalIgnoreCase) || a.Equals("--config", StringComparison.OrdinalIgnoreCase)))
            {
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{Settings.FilePath}\"") { UseShellExecute = true });
                Shutdown(); return;
            }
            if (e.Args.Contains("--demo",StringComparer.OrdinalIgnoreCase)) settings = settings with { Demo = true };
            settings = settings with { UseSharedHardware = e.Args.Contains("--shared-hardware", StringComparer.OrdinalIgnoreCase) || IdleWatcher.IsRunning };
            var windowed = e.Args.Contains("--windowed", StringComparer.OrdinalIgnoreCase);
            if (!windowed)
            {
                try { MonitorPlacement.Select(settings); }
                catch (TargetMonitorUnavailableException) { WriteEvent("OLED indisponível; janela não aberta em outra tela."); Shutdown(); return; }
            }
            server = await AmbientHost.StartAsync(settings);
            var window = new SaverWindow(AmbientHost.Address(server), windowed, settings,
                !e.Args.Contains("--cursor-positioned", StringComparer.OrdinalIgnoreCase));
            MainWindow = window;
            window.Closed += async (_, _) =>
            {
                try { await Stop(server); } finally { Shutdown(); }
            };
            window.Show();
        }
        catch (Exception ex)
        {
            if (server is not null) await Stop(server);
            WriteLog(ex);
            MessageBox.Show(ex.Message, "OledAmbient", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _idleWatcher?.Dispose();
        base.OnExit(e);
    }
    static async Task Stop(WebApplication server)
    {
        try { using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3)); await server.StopAsync(timeout.Token); }
        catch (Exception ex) { WriteLog(ex); }
        try { await server.DisposeAsync(); } catch (Exception ex) { WriteLog(ex); }
    }
    internal static void WriteLog(Exception ex)
    {
        try {
            Directory.CreateDirectory(Settings.Folder);
            File.AppendAllText(Path.Combine(Settings.Folder,"errors.log"), $"{DateTimeOffset.Now:O} {ex}\n");
        } catch { }
    }
    internal static void WriteEvent(string message)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.AppendAllText(Path.Combine(Settings.Folder, "lifecycle.log"), $"{DateTimeOffset.Now:O} {message}\n");
        }
        catch { }
    }
}
