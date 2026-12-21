using System.Text.Json;

namespace OledAmbient.Core;

public sealed class NewsSourceConfig(string folder)
{
    public string FilePath => Path.Combine(folder, "news-sources.json");
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public NewsSource[]? Load(Action<Exception> reportError)
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(FilePath, JsonSerializer.Serialize(NewsFeeds.Sources, Json));
                }
                catch (Exception ex) { reportError(ex); }
                return NewsFeeds.Sources.ToArray();
            }
            if (new FileInfo(FilePath).Length > 128 * 1024) throw new InvalidDataException("Arquivo de fontes RSS muito grande.");
            return Parse(File.ReadAllText(FilePath), reportError);
        }
        catch (Exception ex) { reportError(ex); return null; }
    }

    public static NewsSource[] Parse(string json, Action<Exception> reportError)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions {
            AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip
        });
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("As fontes RSS devem ser uma lista JSON.");
        var result = new List<NewsSource>();
        foreach (var entry in document.RootElement.EnumerateArray().Take(32))
        {
            try
            {
                var source = entry.Deserialize<NewsSource>(Json);
                if (source is null || !source.Enabled) continue;
                if (!Uri.TryCreate(source.FeedUrl, UriKind.Absolute, out var uri) ||
                    uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0)
                    throw new InvalidDataException("Uma fonte RSS tem endereço inválido.");
                var name = string.IsNullOrWhiteSpace(source.Name) ? uri.Host : source.Name.Trim();
                if (name.Length > 200) throw new InvalidDataException("Nome de fonte RSS muito longo.");
                result.Add(source with { Name = name, FeedUrl = uri.AbsoluteUri,
                    Id = string.IsNullOrWhiteSpace(source.Id) ? uri.AbsoluteUri : source.Id });
            }
            catch (Exception ex) { reportError(ex); }
        }
        return result.DistinctBy(s => s.FeedUrl).DistinctBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static string Key(IEnumerable<NewsSource> sources) => string.Join('\n',
        sources.Select(s => $"{s.Id}|{s.Name}|{s.FeedUrl}|{s.ArticleHost}"));
}
