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
            "kode24.no" => Regex.Match(path, @"^/artikkel/[^/]+/([0-9]+)$"),
            "vg.no" or "aftenposten.no" => Regex.Match(path, @"/i/([a-zA-Z0-9]{6})(?:/[^/]+)?$"),
            _ => System.Text.RegularExpressions.Match.Empty
        };
        if (id.Success) return host + ":" + id.Groups[1].Value;

        // Keep meaningful query strings (article IDs etc.), but strip tracking and fragments.
        var query = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !x.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) &&
                        !x.StartsWith("fbclid=", StringComparison.OrdinalIgnoreCase) &&
                        !x.StartsWith("gclid=", StringComparison.OrdinalIgnoreCase));
        return host + path + "?" + string.Join("&", query);
    }

    // Different FM IDs: keep separate unless the content AND a specific source agree.
    // Require a common link across the whole group, not a chain of partial overlaps.
    internal static IEnumerable<NorwegianIncident> CoalesceReissues(IEnumerable<NorwegianIncident> rows)
    {
        static string Clean(string value) => Regex.Replace(value.Trim(), @"\s+", " ").ToUpperInvariant();
        foreach (var group in rows.GroupBy(x => new
        {
            x.Date, Title = Clean(x.Title), Sector = Clean(x.Sector), Kind = Clean(x.AttackType),
            Summary = Clean(x.Summary), Caveat = Clean(x.Caveat)
        }))
        {
            var first = group.First();
            if (group.Count() == 1 || group.Key.Summary.Length == 0)
            {
                yield return first;
                foreach (var row in group.Skip(1)) yield return row;
                continue;
            }

            var common = first.Sources.Where(url => url.AbsolutePath != "/").Select(Key).ToHashSet();
            foreach (var row in group.Skip(1)) common.IntersectWith(row.Sources.Select(Key));
            if (common.Count == 0)
            {
                foreach (var row in group) yield return row;
                continue;
            }
            yield return first with { Sources = group.SelectMany(x => x.Sources).DistinctBy(Key).ToArray() };
        }
    }

    internal static IReadOnlyList<NorwegianIncident> Combine(
        IReadOnlyList<NorwegianIncident> entries, IEnumerable<IncidentReport> reports)
    {
        var links = entries.Select(row => row.Sources.DistinctBy(Key)
            .ToDictionary(Key, url => new IncidentLink(url, url.Host, false))).ToArray();
        var names = entries.Select(x => Words(x.Title.Split('(')[0]).Trim()).ToArray();

        // Resolve direct sources first, even when the syndicated copy arrives first.
        var possible = new List<IncidentReport>();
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
            if (!found && !report.ExactOnly) possible.Add(report);
        }

        foreach (var report in possible.OrderBy(r => r.Date).ThenBy(r => Key(r.Url), StringComparer.Ordinal))
        {
            var key = Key(report.Url);

            // Possible follow-up only: full organisation name, attack wording, narrow window,
            // one unambiguous match. This never creates or merges a counted incident.
            var title = Words(report.Title);
            if (!Regex.IsMatch(title, "dataangrep|cyberangrep|datainnbrudd|datainnbrot|hackerangrep|nettangrep|løsepengevirus|ddos"))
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
        " " + Regex.Replace(text.Replace("\u00ad", "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim() + " ";
}
