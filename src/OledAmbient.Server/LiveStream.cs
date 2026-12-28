using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Xml;
using System.Xml.Linq;

namespace OledAmbient.Server;

// The private playlist stays outside wwwroot. Neither credentials nor VLC diagnostics
// are returned to the browser or written to the application logs.
public sealed class LiveStream(string folder)
{
    public const string PlaylistName = "live-stream.local.xspf";
    readonly string _playlist = Path.Combine(folder, PlaylistName);
    readonly SemaphoreSlim _slots = new(1, 1);
    static string? VlcPath => new[] {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC", "vlc.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "VideoLAN", "VLC", "vlc.exe")
    }.FirstOrDefault(File.Exists);

    public string Status
    {
        get
        {
            if (!File.Exists(_playlist)) return "disabled";
            try
            {
                using var reader = XmlReader.Create(_playlist, new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65536
                });
                var xml = XDocument.Load(reader);
                XNamespace ns = "http://xspf.org/ns/0/";
                var locations = xml.Root?.Element(ns + "trackList")?.Elements(ns + "track")
                    .Select(t => t.Element(ns + "location")?.Value).ToArray();
                if (locations is not { Length: 1 } || !Uri.TryCreate(locations[0], UriKind.Absolute, out var uri) ||
                    uri.Scheme != "rtsp" || string.IsNullOrEmpty(uri.Host)) return "invalid";
                return VlcPath is null ? "missing-player" : "ready";
            }
            catch { return "invalid"; }
        }
    }

    public async Task ServeAsync(HttpContext context, CancellationToken stopping)
    {
        context.Response.Headers.CacheControl = "no-store";
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
        var token = lifetime.Token;
        if (Status != "ready") { context.Response.StatusCode = 503; return; }
        if (!await _slots.WaitAsync(0, token)) { context.Response.StatusCode = 429; return; }
        Process? process = null;
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var path = "/" + Guid.NewGuid().ToString("N") + ".mpjpeg";
            var start = new ProcessStartInfo(VlcPath!) {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = true, RedirectStandardOutput = true
            };
            foreach (var argument in new[] {
                "--intf=dummy", "--dummy-quiet", "--no-one-instance", "--no-audio", "--no-sout-audio", "--no-video-title-show",
                "--no-osd", "--no-stats", "--no-media-library", "--no-metadata-network-access", "--ignore-config", "--rtsp-tcp",
                "--network-caching=1000", "--loop", _playlist,
                "--sout=#transcode{vcodec=MJPG,venc=avcodec{strict=-1},fps=10,width=640}:standard{access=http{mime=multipart/x-mixed-replace;boundary=--7b3cc56e5f51db803f790dad720ed50a},mux=mpjpeg,dst=127.0.0.1:" + port + path + "}"
            }) start.ArgumentList.Add(argument);
            process = Process.Start(start) ?? throw new IOException();
            process.ErrorDataReceived += (_, _) => { };
            process.OutputDataReceived += (_, _) => { };
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(token);
            startup.CancelAfter(TimeSpan.FromSeconds(20));
            HttpResponseMessage? response = null;
            try
            {
                while (response is null)
                {
                    startup.Token.ThrowIfCancellationRequested();
                    if (process.HasExited) throw new IOException();
                    try
                    {
                        var candidate = await client.GetAsync($"http://127.0.0.1:{port}{path}", HttpCompletionOption.ResponseHeadersRead, startup.Token);
                        if (candidate.IsSuccessStatusCode) response = candidate;
                        else candidate.Dispose();
                    }
                    catch (HttpRequestException) { }
                    if (response is null) await Task.Delay(250, startup.Token);
                }
                context.Response.ContentType = response.Content.Headers.ContentType?.ToString() ?? "multipart/x-mixed-replace";
                await using var input = await response.Content.ReadAsStreamAsync(token);
                var buffer = new byte[32768];
                while (true)
                {
                    using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    readTimeout.CancelAfter(TimeSpan.FromSeconds(12));
                    var count = await input.ReadAsync(buffer, readTimeout.Token);
                    if (count == 0) break;
                    await context.Response.Body.WriteAsync(buffer.AsMemory(0, count), token);
                    await context.Response.Body.FlushAsync(token);
                }
            }
            finally { response?.Dispose(); }
        }
        catch
        {
            // Exceptions can include private input URLs. Only expose a generic status.
            if (!context.Response.HasStarted) context.Response.StatusCode = 503;
            else context.Abort();
        }
        finally
        {
            if (process is not null)
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                process.Dispose();
            }
            _slots.Release();
        }
    }
}
