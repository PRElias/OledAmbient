using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using OledAmbient.Core;

namespace OledAmbient.Server;

public static class AmbientHost
{
    public static async Task<WebApplication> StartAsync(Settings settings, NewsStore? newsStore = null)
    {
        var root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (!File.Exists(Path.Combine(root,"index.html")))
            throw new DirectoryNotFoundException($"Frontend não encontrado: {root}. Recompile a solução.");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            Args = [], ContentRootPath = AppContext.BaseDirectory, WebRootPath = root,
            ApplicationName = typeof(AmbientHost).Assembly.GetName().Name
        });
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Services.AddSingleton(settings);
        var storage = newsStore ?? new NewsStore(Settings.Folder);
        builder.Services.AddSingleton(storage);
        builder.Services.AddHttpClient("news", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 4 * 1024 * 1024;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OledAmbient/1.0 (RSS reader)");
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });
        builder.Services.AddSingleton<NewsService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<NewsService>());
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            var origin = context.Request.Headers.Origin.ToString();
            var sameOrigin = $"http://{context.Request.Host}";
            if (context.Request.Host.Host != "127.0.0.1" ||
                (origin.Length != 0 && !origin.Equals(sameOrigin, StringComparison.OrdinalIgnoreCase)) ||
                context.Request.Headers["Sec-Fetch-Site"].ToString() == "cross-site")
            {
                context.Response.StatusCode = 403;
                return;
            }
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; media-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'";
            await next();
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        var playlist = new VideoPlaylist(Path.Combine(root, "media"), storage.Folder, settings.VideoPath,
            ex => app.Logger.LogWarning(ex, "Não foi possível atualizar a sequência de vídeos; mantendo a tela."));
        string VideoUrl(int index) => "/api/video?entry=" + index;
        var live = new LiveStream(AppContext.BaseDirectory);
        app.MapGet("/api/config", (HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new {
                settings.Brightness, settings.VideoOpacity, settings.ShiftSeconds,
                settings.ShiftPixels, settings.BlackoutMinutes, settings.ShowClock,
                settings.ShowNews, settings.NewsSeconds, settings.Demo, videoStatus = playlist.Status,
                videoCount = playlist.Files.Length, videoUrl = VideoUrl(playlist.InitialIndex),
                liveStatus = settings.Demo ? "disabled" : live.Status
            });
        });
        app.MapGet("/api/live", async (HttpContext ctx) =>
        {
            if (settings.Demo) { ctx.Response.StatusCode = 404; return; }
            await live.ServeAsync(ctx, app.Lifetime.ApplicationStopping);
        });
        app.MapGet("/api/news", (HttpContext ctx, NewsService news) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.Ok(news.Catalog());
        });
        app.MapPost("/api/news/shown", (ShownNewsRequest request, NewsService news) =>
            news.RecordShown(request.Url) ? Results.NoContent() : Results.NotFound());
        app.MapGet("/api/video", (HttpContext ctx, int? entry) =>
        {
            var index = entry ?? playlist.InitialIndex;
            if (index < 0 || index >= playlist.Files.Length) return Results.NotFound();
            var video = playlist.Files[index];
            if (!File.Exists(video)) return Results.NotFound();
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.File(video, Path.GetExtension(video).Equals(".webm", StringComparison.OrdinalIgnoreCase)
                ? "video/webm" : "video/mp4", enableRangeProcessing: true);
        });
        try { await app.StartAsync(); return app; }
        catch { await app.DisposeAsync(); throw; }
    }
    public static string Address(WebApplication app) =>
        app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
}
