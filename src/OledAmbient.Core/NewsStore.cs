using System.Text.Json;

namespace OledAmbient.Core;

public sealed class NewsStore
{
    public const int HistoryLimit = 1000;
    public string HistoryPath { get; }
    public string Folder { get; }
    readonly string _snapshotPath;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };

    public NewsStore(string folder)
    {
        Folder = folder;
        HistoryPath = Path.Combine(folder, "news-history.json");
        _snapshotPath = Path.Combine(folder, "news-feed-cache.json");
    }

    public DisplayedNews[] ReadHistory() => Locked(() => History());
    public NewsSnapshot? ReadSnapshot() => Locked(() => Read<NewsSnapshot>(_snapshotPath));
    public void SaveSnapshot(NewsSnapshot snapshot) => Locked(() => { Write(_snapshotPath, snapshot); return 0; });

    public void RecordShown(NewsArticle article) => Locked(() =>
    {
        var entries = History().ToList();
        var previous = entries.Find(e => e.Url == article.Url);
        entries.RemoveAll(e => e.Url == article.Url);
        var now = DateTimeOffset.UtcNow;
        entries.Insert(0, new(article.Title, article.Url, article.Source, article.Author, article.PublishedAt,
            previous?.FirstShownAt ?? now, now, Math.Min(previous?.ShowCount ?? 0, int.MaxValue - 1) + 1));
        Write(HistoryPath, entries.Take(HistoryLimit).ToArray());
        return 0;
    });

    DisplayedNews[] History() => (Read<DisplayedNews[]>(HistoryPath) ?? [])
        .Where(e => e is not null && !string.IsNullOrWhiteSpace(e.Url) && !string.IsNullOrWhiteSpace(e.Title))
        .DistinctBy(e => e.Url).Take(HistoryLimit).ToArray();

    static T Locked<T>(Func<T> action)
    {
        // Synchronous scope: named mutexes must be released on the acquiring thread.
        using var mutex = new Mutex(false, @"Local\OledAmbient.NewsStorage");
        bool acquired;
        try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new IOException("O histórico de notícias está em uso. Tente novamente.");
        try { return action(); }
        finally { mutex.ReleaseMutex(); }
    }

    static T? Read<T>(string path)
    {
        if (!File.Exists(path)) return default;
        if (new FileInfo(path).Length > 8 * 1024 * 1024) throw new InvalidDataException("Cache de notícias muito grande.");
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json); }
        catch (JsonException)
        {
            // Keep damaged data for recovery instead of silently overwriting it.
            File.Copy(path, path + ".corrupt-" + Guid.NewGuid().ToString("N"), false);
            return default;
        }
    }

    static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, Json));
        File.Move(temporary, path, true);
    }
}
