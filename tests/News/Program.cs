using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml;
using Microsoft.Extensions.DependencyInjection;
using OledAmbient.Core;
using OledAmbient.Server;

if (args.Contains("--live"))
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("OledAmbient/1.0 (RSS reader)");
    foreach (var source in NewsFeeds.Sources)
    {
        var articles = NewsFeeds.Parse(await http.GetStringAsync(source.FeedUrl), source);
        if (articles.Length == 0) throw new Exception("Feed sem manchetes válidas: " + source.Name);
        Console.WriteLine($"{source.Name}: {articles.Length} manchetes válidas; autoria no feed: {articles.Count(a => a.Author is not null)}.");
    }
    return;
}

var folder = Path.Combine(Path.GetTempPath(), "OledAmbient-news-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
var checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
async Task WaitUntil(Func<bool> condition)
{
    for (var i = 0; i < 150 && !condition(); i++) await Task.Delay(20);
}
try
{
    var source = NewsFeeds.Sources[0];
    var article = NewsFeeds.Parse(FakeFeed.For(source.ArticleHost!), source).Single();
    Check(article.Title == "Ciência & tecnologia", "Título em texto simples e entidades decodificadas.");
    Check(article.Author == "Autora de teste" && article.PublishedAt is not null, "Manter autoria e data.");
    Check(NewsFeeds.Parse(FakeFeed.For("external.invalid"), source).Length == 0, "Recusar links fora da fonte.");
    Check(NewsFeeds.Parse(FakeFeed.For(source.ArticleHost!).Replace("/noticia/1", "/parceiros/noticia/1"), source).Length == 0,
        "Excluir material de parceiros da Agência Brasil.");
    try { NewsFeeds.Parse("<!DOCTYPE rss [<!ENTITY x SYSTEM 'file:///nonexistent'>]><rss>&x;</rss>", source); throw new Exception("DTD aceita."); }
    catch (XmlException) { checks++; }

    var configErrors = new List<Exception>();
    var customSources = NewsSourceConfig.Parse("""
        [
          {"name":"Fonte personalizada","feedUrl":"https://feeds.example.invalid/rss"},
          {"name":"Desativada","feedUrl":"https://off.example.invalid/rss","enabled":false},
          {"name":"Inválida","feedUrl":"file:///private"},
          {"name":"Tipo incorreto","feedUrl":42},
          null
        ]
        """, configErrors.Add);
    Check(customSources.Length == 1 && configErrors.Count == 2, "Fontes personalizadas ignoram entradas inválidas e desativadas.");
    Check(NewsFeeds.Parse(FakeFeed.For("articles.example.invalid"), customSources[0]).Length == 1,
        "Um RSS pode distribuir links de outro domínio sem articleHost configurado.");
    var atom = NewsFeeds.Parse("""
        <feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Notícia Atom</title>
          <link rel="self" href="https://feeds.example.invalid/entry.xml"/>
          <link rel="alternate" href="https://articles.example.invalid/story"/>
          <author><name>Autora Atom</name></author><updated>2026-12-21T12:00:00Z</updated>
        </entry></feed>
        """, customSources[0]).Single();
    Check(atom.Author == "Autora Atom" && atom.PublishedAt is not null && atom.Url.EndsWith("/story"), "Ler títulos, autoria e links Atom.");
    var newsSettings = Settings.Parse("""{"showNews":[],"newsSeconds":"rápido","newsRefreshMinutes":{},"brightness":0.4}""");
    Check(newsSettings.ShowNews && newsSettings.NewsSeconds == 15 && newsSettings.NewsRefreshMinutes == 15 && newsSettings.Brightness == 0.4,
        "Configurações inválidas de notícias não impedem carregar as configurações da tela.");

    var store = new NewsStore(folder);
    Check(store.ReadHistory().Length == 0, "Histórico começa vazio.");
    var firstShown = DateTimeOffset.UtcNow.AddDays(-1);
    var seed = Enumerable.Range(0, 1000).Select(i => new DisplayedNews("Título " + i,
        "https://example.invalid/" + i, "Teste", null, null, firstShown, firstShown, 1)).ToArray();
    File.WriteAllText(store.HistoryPath, JsonSerializer.Serialize(seed, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    var repeat = new NewsArticle("Título atualizado", seed[0].Url, "Teste", null, null);
    store.RecordShown(repeat);
    var history = store.ReadHistory();
    Check(history.Length == 1000 && history[0].ShowCount == 2 && history[0].Title == repeat.Title, "Repetições atualizam sem duplicar.");
    Check(history[0].FirstShownAt == firstShown, "Manter primeira exibição.");
    store.RecordShown(article);
    history = new NewsStore(folder).ReadHistory();
    Check(history.Length == 1000 && history[0].Url == article.Url && !history.Any(e => e.Url == seed[^1].Url),
        "Persistir e remover o link menos recentemente apresentado ao ultrapassar 1000.");
    Parallel.For(0, 12, i => store.RecordShown(new("Concorrente", "https://example.invalid/concurrent/" + i, "Teste", null, null)));
    Check(store.ReadHistory().Count(e => e.Url.Contains("/concurrent/")) == 12, "Escritas concorrentes não perdem registros.");
    Check(!File.Exists(store.HistoryPath + ".tmp"), "Arquivo final substituído após a escrita.");

    var serviceFolder = Path.Combine(folder, "service");
    var serviceStore = new NewsStore(serviceFolder);
    var services = new ServiceCollection().AddLogging().AddSingleton(new Settings { ShowNews = true }).AddSingleton(serviceStore);
    services.AddHttpClient("news").ConfigurePrimaryHttpMessageHandler(() => new FakeFeed());
    services.AddSingleton<NewsService>();
    await using (var provider = services.BuildServiceProvider())
    {
        var news = provider.GetRequiredService<NewsService>();
        await news.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && news.Catalog().Length == 0; i++) await Task.Delay(20);
        Check(news.Catalog().Length == 3, "Carregar os três feeds.");
        Check(serviceStore.ReadHistory().Length == 0, "Buscar notícias não as registra como apresentadas.");
        Check(!news.RecordShown("https://external.invalid/noticia"), "Não registrar link não oferecido pelo servidor.");
        var accepted = news.RecordShown(news.Catalog()[0].Url);
        await WaitUntil(() => serviceStore.ReadHistory().Length == 1);
        Check(accepted && serviceStore.ReadHistory().Length == 1,
            "Somente a notícia confirmada é registrada.");
        await news.StopAsync(CancellationToken.None);
    }
    // A restart must reuse the fetched feed cache without requesting the network.
    var offline = new ServiceCollection().AddLogging().AddSingleton(new Settings { ShowNews = true }).AddSingleton(serviceStore);
    offline.AddHttpClient("news").ConfigurePrimaryHttpMessageHandler(() => throw new Exception("Acesso indevido à rede com cache recente."));
    offline.AddSingleton<NewsService>();
    await using (var provider = offline.BuildServiceProvider())
    {
        var news = provider.GetRequiredService<NewsService>();
        await news.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && news.Catalog().Length == 0; i++) await Task.Delay(20);
        Check(news.Catalog().Length == 3, "Reutilizar cache após reiniciar sem conexão.");
        await news.StopAsync(CancellationToken.None);
    }
    File.WriteAllText(serviceStore.HistoryPath, "{broken");
    serviceStore.RecordShown(article);
    Check(serviceStore.ReadHistory().Length == 1 && Directory.GetFiles(serviceFolder, "news-history.json.corrupt-*").Length == 1,
        "Preservar cópia de histórico corrompido e continuar registrando.");
    var apiStore = new NewsStore(Path.Combine(folder, "api"));
    apiStore.SaveSnapshot(new(DateTimeOffset.UtcNow, [article]));
    Environment.SetEnvironmentVariable("Logging__LogLevel__Default", "Warning");
    await using (var app = await AmbientHost.StartAsync(new Settings { ShowHardware = false, ShowAudio = false }, apiStore))
    {
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(AmbientHost.Address(app)) };
            NewsArticle[] offered = [];
            for (var i = 0; i < 100 && offered.Length == 0; i++)
            {
                offered = await http.GetFromJsonAsync<NewsArticle[]>("/api/news") ?? [];
                if (offered.Length == 0) await Task.Delay(20);
            }
            Check(offered.Length == 1 && apiStore.ReadHistory().Length == 0, "API lista sem registrar notícia como exibida.");
            using var ack = await http.PostAsJsonAsync("/api/news/shown", new { url = article.Url });
            await WaitUntil(() => apiStore.ReadHistory().Length == 1);
            Check(ack.StatusCode == HttpStatusCode.NoContent && apiStore.ReadHistory().Single().Url == article.Url,
                "API confirma e persiste somente a notícia apresentada.");
            using var invalid = await http.PostAsJsonAsync("/api/news/shown", new { url = "https://external.invalid/" });
            Check(invalid.StatusCode == HttpStatusCode.NotFound, "API rejeita notícia fora do catálogo.");
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/news");
            request.Headers.Add("Origin", "https://external.invalid");
            using var rejected = await http.SendAsync(request);
            Check(rejected.StatusCode == HttpStatusCode.Forbidden, "Histórico não aceita acesso de outra origem.");
        }
        finally { await app.StopAsync(); }
    }

    // Force a history-write failure while retaining a usable, cached catalog.
    var failedStore = new NewsStore(Path.Combine(folder, "failed-storage"));
    failedStore.SaveSnapshot(new(DateTimeOffset.UtcNow, [article]));
    Directory.CreateDirectory(failedStore.HistoryPath); // Destination is a directory, not a writable JSON file.
    await using (var app = await AmbientHost.StartAsync(new Settings { ShowHardware = false, ShowAudio = false }, failedStore))
    {
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(AmbientHost.Address(app)) };
            var service = app.Services.GetRequiredService<NewsService>();
            await WaitUntil(() => service.Catalog().Length > 0);
            using var ack = await http.PostAsJsonAsync("/api/news/shown", new { url = article.Url });
            await WaitUntil(() => File.Exists(failedStore.HistoryPath + ".tmp"));
            Check(ack.StatusCode == HttpStatusCode.NoContent && !app.Lifetime.ApplicationStopping.IsCancellationRequested,
                "Erro de gravação do histórico não encerra o servidor.");
            Check((await http.GetAsync("/api/config")).IsSuccessStatusCode && (await http.GetAsync("/")).IsSuccessStatusCode,
                "Relógio, configurações e interface continuam disponíveis com disco indisponível.");
        }
        finally { await app.StopAsync(); }
    }
    // Even a malformed source file and an unusable cache must not prevent opening the screen.
    var brokenStore = new NewsStore(Path.Combine(folder, "broken-config"));
    Directory.CreateDirectory(brokenStore.Folder);
    File.WriteAllText(new NewsSourceConfig(brokenStore.Folder).FilePath, "{broken sources");
    File.WriteAllText(Path.Combine(brokenStore.Folder, "news-feed-cache.json"), "{broken cache");
    await using (var app = await AmbientHost.StartAsync(new Settings { ShowHardware = false, ShowAudio = false }, brokenStore))
    {
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(AmbientHost.Address(app)) };
            Check((await http.GetAsync("/api/config")).IsSuccessStatusCode &&
                (await http.GetFromJsonAsync<NewsArticle[]>("/api/news"))!.Length == 0 &&
                !app.Lifetime.ApplicationStopping.IsCancellationRequested, "Fontes e cache inválidos não impedem abrir a tela.");
        }
        finally { await app.StopAsync(); }
    }

    var customFolder = Path.Combine(folder, "custom");
    Directory.CreateDirectory(customFolder);
    var customStore = new NewsStore(customFolder);
    customStore.SaveSnapshot(new(DateTimeOffset.UtcNow, [article], NewsSourceConfig.Key(NewsFeeds.Sources)));
    File.WriteAllText(new NewsSourceConfig(customFolder).FilePath, """
        [{"name":"Fonte nova","feedUrl":"https://new.example.invalid/rss"},
         {"name":"Feed quebrado","feedUrl":"https://broken.example.invalid/rss"},
         {"name":"Timeout","feedUrl":"https://timeout.example.invalid/rss"}]
        """);
    var customized = new ServiceCollection().AddLogging().AddSingleton(new Settings()).AddSingleton(customStore);
    customized.AddHttpClient("news").ConfigurePrimaryHttpMessageHandler(() => new FakeFeed());
    customized.AddSingleton<NewsService>();
    await using (var provider = customized.BuildServiceProvider())
    {
        var news = provider.GetRequiredService<NewsService>();
        await news.StartAsync(CancellationToken.None);
        await WaitUntil(() => news.Catalog().Length > 0);
        Check(news.Catalog().Length == 1 && news.Catalog()[0].Source == "Fonte nova",
            "Trocar fontes invalida o cache anterior; feed quebrado e timeout não impedem o saudável.");
        await news.StopAsync(CancellationToken.None);
    }
    Console.WriteLine($"{checks} verificações de notícias passaram.");
}
finally { Directory.Delete(folder, recursive: true); }

sealed class FakeFeed : HttpMessageHandler
{
    public static string For(string host) => $$"""
        <rss xmlns:dc="http://purl.org/dc/elements/1.1/"><channel>
          <item><title><![CDATA[<b>Ciência</b> &amp; tecnologia]]></title><link>https://{{host}}/noticia/1</link>
            <dc:creator>Autora de teste</dc:creator><pubDate>Mon, 21 Dec 2026 12:00:00 GMT</pubDate>
            <description><![CDATA[<img src="https://external.invalid/tracker.png">]]></description></item>
          <item><title>Duplicada</title><link>https://{{host}}/noticia/1#section</link></item>
          <item><title>Inválida</title><link>javascript:alert(1)</link></item>
        </channel></rss>
        """;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri!.Host == "timeout.example.invalid")
            return Task.FromException<HttpResponseMessage>(new TaskCanceledException("Timeout de teste."));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
            request.RequestUri.Host == "broken.example.invalid" ? "<invalid XML" : For(request.RequestUri.Host)) });
    }
}
