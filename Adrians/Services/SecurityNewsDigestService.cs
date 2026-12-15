using System.Text.RegularExpressions;
using Adrians.ViewModels;

namespace Adrians.Services;

public static class SecurityNewsDigestService
{
    private static readonly Regex Cve = Pattern(@"\bCVE-\d{4}-\d{4,}\b");
    private static readonly Regex Urgent = Pattern(
        @"\b(actively exploited|exploited in the wild|known exploited|zero[- ]day|0-day|aktivt utnytt\w*|utnytt\w* aktivt|nulldag\w*)\b");
    private static readonly Regex Impact = Pattern(
        @"\b(critical|kritisk\w*|remote code execution|RCE|fjernkøyring|fjernkjøring|authentication bypass|ransomware|løsepengevirus|supply.chain attack|data breach)\b");
    private static readonly Regex Security = Pattern(
        @"\b(security|vulnerab\w*|exploit\w*|malware|phishing|attacks?|breach\w*|compromis\w*|backdoor\w*|patch\w*|sårbar\w*|tryggleik\w*|sikkerhe\w*|angrep\w*)\b");
    private static readonly Regex Stack = Pattern(
        @"\b(Microsoft|Azure|Entra|Windows|GitHub|NuGet|Docker|Kubernetes|CI/CD|TeamCity|UiPath|PowerShell|SharePoint|Exchange Server)\b|\.NET\b");

    private static Regex Pattern(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static IReadOnlyList<SecurityNewsHighlight> Create(IEnumerable<SecurityArticle> articles, DateTimeOffset now)
    {
        var candidates = articles
            .Where(a => a.PublishedAt is { } date && date >= now.AddDays(-7) && date <= now)
            .Select(a => Rank(a, now))
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.Article.PublishedAt);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var highlights = new List<SecurityNewsHighlight>();
        foreach (var item in candidates)
        {
            var article = item.Article;
            var id = Cve.Match(article.Title);
            if (!seen.Add(id.Success ? id.Value : article.Title.Trim())) continue;

            var excerpt = article.Description.Trim();
            if (excerpt.Equals(article.Title, StringComparison.OrdinalIgnoreCase)) excerpt = "";
            if (excerpt.Length > 180)
            {
                var end = excerpt.LastIndexOf(' ', 180);
                excerpt = excerpt[..(end > 0 ? end : 180)].TrimEnd() + "…";
            }
            highlights.Add(new(article, item.Topic, excerpt));
            if (highlights.Count == 5) break;
        }
        return highlights;
    }

    private static (SecurityArticle Article, int Score, string Topic) Rank(SecurityArticle article, DateTimeOffset now)
    {
        var text = $"{article.Title} {article.Description}";
        var advisory = article.SourceKey is "nsm" or "cisa" or "msrc";
        var urgent = Urgent.IsMatch(text);
        var impact = Impact.IsMatch(text);
        var cve = Cve.IsMatch(text);
        if (!advisory && !urgent && !impact && !cve && !Security.IsMatch(text))
            return (article, 0, "");

        var relevant = Stack.IsMatch(text);
        var score = (urgent ? 12 : impact ? 7 : cve ? 3 : 1)
            + (advisory ? 3 : 0) + (relevant ? 3 : 0)
            + (article.PublishedAt >= now.AddDays(-1) ? 5 : article.PublishedAt >= now.AddDays(-3) ? 2 : 0);

        // Topic labels describe the editorial selection, not a verified severity rating.
        var topic = urgent ? "Utnytting og nulldagar" : advisory ? "Sikkerheitsvarsel" :
            cve ? "Sårbarheit" : relevant ? "Plattform og utvikling" : "IT-sikkerheit";
        return (article, score, topic);
    }
}
