using System.Text.RegularExpressions;

namespace Adrians.Services;

internal static class IncidentMatcher
{
    // An article may cover multiple organisations. Never use an article as an incident ID.
    internal static string Key(Uri url)
    {
        var host = url.Host;
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        var path = url.AbsolutePath.TrimEnd('/');
        var id = host switch
        {
            "digi.no" => Regex.Match(path, @"/(\d{5,})$"),
            "nrk.no" => Regex.Match(path, @"[-/](1\.\d+)$"),
            _ => Match.Empty
        };
        if (id.Success) return host + ":" + id.Groups[1].Value;

        // Keep meaningful query strings (article IDs etc.), but strip tracking and fragments.
        var query = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !x.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) &&
                        !x.StartsWith("fbclid=", StringComparison.OrdinalIgnoreCase) &&
                        !x.StartsWith("gclid=", StringComparison.OrdinalIgnoreCase));
        return host + path + "?" + string.Join("&", query);
    }

    internal static IReadOnlyList<NorwegianIncident> Combine(
        IReadOnlyList<NorwegianIncident> entries, IEnumerable<IncidentReport> reports)
    {
        var links = entries.Select(row => row.Sources.DistinctBy(Key)
            .ToDictionary(Key, url => new IncidentLink(url, url.Host, false))).ToArray();
        var names = entries.Select(x => Words(x.Title.Split('(')[0]).Trim()).ToArray();

        foreach (var report in reports.DistinctBy(r => Key(r.Url)))
        {
            var key = Key(report.Url);
            var found = false;
            foreach (var list in links)
            {
                if (!list.TryGetValue(key, out var existing)) continue;
                list[key] = existing with { Label = report.Title };
                found = true;
            }
            if (found || report.ExactOnly) continue;

            // Possible follow-up only: full organisation name, attack wording, narrow window,
            // one unambiguous match. This never creates or merges a counted incident.
            var title = Words(report.Title);
            if (!Regex.IsMatch(title, "dataangrep|cyberangrep|datainnbrudd|datainnbrot|nettangrep|løsepengevirus|ddos"))
                continue;
            var candidates = Enumerable.Range(0, entries.Count)
                .Where(i => Math.Abs(report.Date.DayNumber - entries[i].Date.DayNumber) <= 3 &&
                    names[i].Length >= 5 && title.Contains(" " + names[i] + " ", StringComparison.Ordinal))
                .Take(2).ToArray();
            if (candidates.Length != 1) continue;
            var target = candidates[0];
            if (entries[target].Date > report.Date ||
                links[target].Values.Any(x => Words(x.Label) == title)) continue;
            links[target].Add(key, new(report.Url, report.Title, true));
        }
        return entries.Select((entry, i) => entry with { Coverage = links[i].Values.ToArray() }).ToArray();
    }

    private static string Words(string text) =>
        " " + Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim() + " ";
}