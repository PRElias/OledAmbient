using System.Collections.Concurrent;
using System.Threading.Channels;
using OledAmbient.Core;

namespace OledAmbient.Server;

public sealed class NewsService(Settings settings, NewsStore store, IHttpClientFactory clients, ILogger<NewsService> log) : BackgroundService
{
    NewsArticle[] _articles = [];
    NewsSource[] _sources = [];
    string _sourcesKey = "";
    readonly ConcurrentDictionary<string, DateTimeOffset> _seen = new();
    readonly Channel<NewsArticle> _presented = Channel.CreateBounded<NewsArticle>(new BoundedChannelOptions(128) {
        FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true
    });

    public NewsArticle[] Catalog()
    {
        try
        {
            if (!settings.ShowNews || settings.Demo) return [];
            // Never read the filesystem or wait for an RSS request on this route.
            return Volatile.Read(ref _articles)
                .OrderBy(a => _seen.GetValueOrDefault(a.Url, DateTimeOffset.MinValue))
                .ThenByDescending(a => a.PublishedAt).ToArray();
        }
        catch (Exception ex) { Warn(ex); return []; }
    }

    public bool RecordShown(string? url)
    {
        try
        {
            if (!settings.ShowNews || settings.Demo || string.IsNullOrEmpty(url)) return false;
            var article = Volatile.Read(ref _articles).FirstOrDefault(a => a.Url == url);
            if (article is null) return false;
            _seen[url] = DateTimeOffset.UtcNow;
            // Disk problems must not block the interface or its HTTP responses.
            return _presented.Writer.TryWrite(article);
        }
        catch (Exception ex) { Warn(ex); return false; }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.ShowNews || settings.Demo) return;
        try
        {
            _sources = new NewsSourceConfig(store.Folder).Load(Warn) ?? [];
            _sourcesKey = NewsSourceConfig.Key(_sources);
            if (_sources.Length == 0) return;
            await Task.WhenAll(RefreshLoop(stoppingToken), ArchiveLoop(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception ex) { Warn(ex); } // An optional worker must never stop the host.
    }

    async Task ArchiveLoop(CancellationToken ct)
    {
        try
        {
            await foreach (var article in _presented.Reader.ReadAllAsync(ct))
            {
                try { store.RecordShown(article); }
                catch (Exception ex) { Warn(ex); }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { Warn(ex); }
    }

    async Task RefreshLoop(CancellationToken ct)
    {
        var refreshAt = DateTimeOffset.MinValue;
        try
        {
            var history = store.ReadHistory();
            foreach (var entry in history) _seen[entry.Url] = entry.LastShownAt;
            // Legacy history has no feed identity; do not reuse it for a changed custom feed.
            if (_sourcesKey == NewsSourceConfig.Key(NewsFeeds.Sources))
                Volatile.Write(ref _articles, Filter(history.Select(e =>
                    new NewsArticle(e.Title, e.Url, e.Source, e.Author, e.PublishedAt))));
        }
        catch (Exception ex) { Warn(ex); }
        try
        {
            var snapshot = store.ReadSnapshot();
            if (snapshot is not null && (snapshot.SourcesKey == _sourcesKey ||
                snapshot.SourcesKey is null && _sourcesKey == NewsSourceConfig.Key(NewsFeeds.Sources)))
            {
                var articles = Filter(snapshot.Articles ?? []);
                if (articles.Length > 0)
                {
                    Volatile.Write(ref _articles, articles);
                    if (snapshot.FetchedAt <= DateTimeOffset.UtcNow)
                        refreshAt = snapshot.FetchedAt.AddMinutes(settings.NewsRefreshMinutes);
                }
            }
        }
        catch (Exception ex) { Warn(ex); }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (DateTimeOffset.UtcNow >= refreshAt)
                {
                    using var concurrency = new SemaphoreSlim(3);
                    var results = await Task.WhenAll(_sources.Select(async source =>
                    {
                        await concurrency.WaitAsync(ct);
                        try { return await Fetch(source, ct); }
                        finally { concurrency.Release(); }
                    }));
                    var previous = Volatile.Read(ref _articles);
                    var updated = Filter(results.SelectMany((items, index) => items.Length > 0 ? items :
                        previous.Where(a => a.Source == _sources[index].Name)));
                    Volatile.Write(ref _articles, updated);
                    var received = results.Any(items => items.Length > 0);
                    refreshAt = DateTimeOffset.UtcNow.AddMinutes(received ? settings.NewsRefreshMinutes : 1);
                    if (received)
                    {
                        try { store.SaveSnapshot(new(DateTimeOffset.UtcNow, updated, _sourcesKey)); }
                        catch (Exception ex) { Warn(ex); } // Keep successful items in memory.
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { Warn(ex); refreshAt = DateTimeOffset.UtcNow.AddMinutes(1); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }

    NewsArticle[] Filter(IEnumerable<NewsArticle> articles) => articles.Where(a => a is not null &&
        !string.IsNullOrWhiteSpace(a.Title) && a.Title.Length <= 1000 &&
        Uri.TryCreate(a.Url, UriKind.Absolute, out var uri) &&
        _sources.Any(s => s.Name == a.Source && NewsFeeds.AllowsLink(s, uri))).DistinctBy(a => a.Url).Take(3200).ToArray();

    async Task<NewsArticle[]> Fetch(NewsSource source, CancellationToken ct)
    {
        try
        {
            var xml = await clients.CreateClient("news").GetStringAsync(source.FeedUrl, ct);
            return NewsFeeds.Parse(xml, source);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { Warn(ex); return []; }
    }

    void Warn(Exception ex)
    {
        try { log.LogWarning(ex, "Notícias indisponíveis parcialmente; a tela continua funcionando."); }
        catch { } // Logging is also optional.
    }
}

public sealed record ShownNewsRequest(string? Url);
