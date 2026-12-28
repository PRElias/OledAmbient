using System.Net;
using System.Text.Json;
using OledAmbient.Core;
using OledAmbient.Server;
using Microsoft.Extensions.Hosting;

var checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
var folder = Path.Combine(Path.GetTempPath(), "OledAmbient-live-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
try
{
    var live = new LiveStream(folder);
    Check(live.Status == "disabled", "Sem configuração, câmera desativada.");
    var path = Path.Combine(folder, LiveStream.PlaylistName);
    File.WriteAllText(path, "<broken>");
    Check(live.Status == "invalid", "XML inválido não derruba a tela.");
    File.WriteAllText(path, "<!DOCTYPE playlist [<!ENTITY secret SYSTEM 'file:///private'>]><playlist>&secret;</playlist>");
    Check(live.Status == "invalid", "Entidades externas bloqueadas.");
    File.WriteAllText(path, "<playlist xmlns='http://xspf.org/ns/0/'><trackList><track><location>https://example.org</location></track></trackList></playlist>");
    Check(live.Status == "invalid", "Aceita apenas RTSP.");

    Environment.SetEnvironmentVariable("Logging__LogLevel__Default", "Warning");
    var camera = args.Contains("--camera");
    await using var app = await AmbientHost.StartAsync(new Settings { Demo = !camera, ShowNews = false }, new NewsStore(folder));
    try
    {
        using var http = new HttpClient { BaseAddress = new Uri(AmbientHost.Address(app)) };
        var json = await http.GetStringAsync("/api/config");
        using var config = JsonDocument.Parse(json);
        Check(!json.Contains("rtsp", StringComparison.OrdinalIgnoreCase), "API não revela a URL privada.");
        Check((await http.GetAsync("/" + LiveStream.PlaylistName)).StatusCode == HttpStatusCode.NotFound, "Playlist privada não é servida como arquivo estático.");
        if (camera)
        {
            Check(config.RootElement.GetProperty("liveStatus").GetString() == "ready", "Configuração local e VLC disponíveis.");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            using var response = await http.GetAsync("/api/live", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            Check(response.IsSuccessStatusCode, "Câmera respondeu pelo proxy local.");
            Check(response.Content.Headers.ContentType?.MediaType == "multipart/x-mixed-replace", "Resposta MJPEG para WebView2.");
            using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[8192];
            var jpeg = false;
            var previous = -1;
            for (var bytes = 0; bytes < 1000000 && !jpeg;)
            {
                var count = await input.ReadAsync(buffer, timeout.Token);
                if (count == 0) break;
                bytes += count;
                for (var i = 0; i < count; i++) { if (previous == 255 && buffer[i] == 216) jpeg = true; previous = buffer[i]; }
            }
            Check(jpeg, "Recebeu um quadro JPEG real da câmera.");
        }
        else
        {
            Check(config.RootElement.GetProperty("liveStatus").GetString() == "disabled", "Demo não conecta à câmera.");
            Check((await http.GetAsync("/api/live")).StatusCode == HttpStatusCode.NotFound, "Endpoint da câmera desativado em demo.");
        }
        if (args.Contains("--serve"))
        {
            Console.WriteLine("PREVIEW " + AmbientHost.Address(app));
            await app.WaitForShutdownAsync();
        }
    }
    finally { await app.StopAsync(); }
    Console.WriteLine($"{checks} verificações de streaming passaram.");
}
finally { Directory.Delete(folder, true); }
