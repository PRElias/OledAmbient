using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace OledAmbient.Core;

public sealed record NewsSource(string Id = "", string Name = "", string FeedUrl = "", string? ArticleHost = null, bool Enabled = true);
public sealed record NewsArticle(string Title, string Url, string Source, string? Author, DateTimeOffset? PublishedAt);
public sealed record DisplayedNews(string Title, string Url, string Source, string? Author,
    DateTimeOffset? PublishedAt, DateTimeOffset FirstShownAt, DateTimeOffset LastShownAt, int ShowCount);
public sealed record NewsSnapshot(DateTimeOffset FetchedAt, NewsArticle[] Articles, string? SourcesKey = null);

public static class NewsFeeds
{
    public static IReadOnlyList<NewsSource> Sources { get; } = [
        new("agencia-brasil", "Agência Brasil", "https://agenciabrasil.ebc.com.br/rss/ultimasnoticias/feed.xml", "agenciabrasil.ebc.com.br"),
        new("camara", "Câmara dos Deputados", "https://www.camara.leg.br/noticias/rss/ultimas-noticias", "www.camara.leg.br"),
        new("senado", "Agência Senado", "https://www12.senado.leg.br/noticias/rss", "www12.senado.leg.br")
    ];

    public static NewsArticle[] Parse(string xml, NewsSource source)
    {
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4 * 1024 * 1024
        });
        var document = XDocument.Load(reader);
        var result = new List<NewsArticle>();
        foreach (var item in document.Descendants().Where(e => e.Name.LocalName is "item" or "entry").Take(100))
        {
            string Get(string name) => item.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";
            var title = PlainText(Get("title"));
            var linkValue = item.Elements().FirstOrDefault(e => e.Name.LocalName == "link" &&
                (e.Attribute("rel") is null || e.Attribute("rel")?.Value == "alternate"));
            var address = linkValue?.Attribute("href")?.Value ?? linkValue?.Value;
            if (title.Length == 0 || title.Length > 1000 ||
                !Uri.TryCreate(new Uri(source.FeedUrl), address, out var link) || !AllowsLink(source, link)) continue;
            // Partner material may have separate licensing; use the agency's own sections.
            if (source.Id == "agencia-brasil" && link.AbsolutePath.StartsWith("/parceiros/", StringComparison.OrdinalIgnoreCase)) continue;
            var url = new UriBuilder(link) { Fragment = "" }.Uri.AbsoluteUri;
            var author = PlainText(Get("creator"));
            if (author.Length == 0) author = PlainText(item.Elements().FirstOrDefault(e => e.Name.LocalName == "author")?
                .Elements().FirstOrDefault(e => e.Name.LocalName == "name")?.Value ?? Get("author"));
            var dateText = Get("pubDate");
            if (dateText.Length == 0) dateText = Get("published");
            if (dateText.Length == 0) dateText = Get("updated");
            DateTimeOffset? published = DateTimeOffset.TryParse(dateText, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var date) ? date : null;
            result.Add(new(title, url, source.Name, author.Length == 0 ? null : author, published));
        }
        return result.DistinctBy(a => a.Url).ToArray();
    }

    public static bool AllowsLink(NewsSource source, Uri link) =>
        link.Scheme is "http" or "https" && link.UserInfo.Length == 0 &&
        (string.IsNullOrWhiteSpace(source.ArticleHost) || link.Host.Equals(source.ArticleHost, StringComparison.OrdinalIgnoreCase));

    static string PlainText(string value) => Regex.Replace(WebUtility.HtmlDecode(
        Regex.Replace(value, "<[^>]*>", "", RegexOptions.None, TimeSpan.FromSeconds(1))), @"\s+", " ",
        RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
}
