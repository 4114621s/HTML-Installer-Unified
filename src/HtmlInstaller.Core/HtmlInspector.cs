using System.Net;
using System.Text.RegularExpressions;

namespace HtmlInstaller.Core;

public sealed record HtmlInspection(
    string SuggestedName,
    IReadOnlyList<string> IconHrefs,
    IReadOnlyList<string> LocalDependencies);

public static partial class HtmlInspector
{
    public static HtmlInspection Inspect(string htmlFile)
    {
        ValidateFile(htmlFile);
        var html = File.ReadAllText(htmlFile);

        var title = TitleRegex().Match(html);
        var name = title.Success
            ? NormalizeTitle(WebUtility.HtmlDecode(title.Groups[1].Value))
            : Path.GetFileNameWithoutExtension(htmlFile);
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(htmlFile);

        var icons = FindIcons(html);
        var dependencies = FindExistingLocalDependencies(htmlFile, html, icons);
        return new HtmlInspection(name, icons, dependencies);
    }

    public static void ValidateFile(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("קובץ ה-HTML לא נמצא.", path);
        var ext = Path.GetExtension(path);
        if (!ext.Equals(".html", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".htm", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("יש לבחור קובץ HTML תקין.");

        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length > 250L * 1024 * 1024)
            throw new InvalidOperationException("קובץ ה-HTML גדול מדי.");
    }

    private static IReadOnlyList<string> FindIcons(string html)
    {
        var icons = new List<(int Score, int Order, string Href)>();
        var order = 0;
        foreach (Match tagMatch in LinkTagRegex().Matches(html))
        {
            var tag = tagMatch.Value;
            var rel = ReadAttribute(tag, "rel");
            var href = ReadAttribute(tag, "href");
            if (string.IsNullOrWhiteSpace(rel) || string.IsNullOrWhiteSpace(href))
            {
                order++;
                continue;
            }

            var tokens = rel.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.ToLowerInvariant()).ToArray();

            var score = tokens.Contains("icon") ? 100 :
                        tokens.Contains("apple-touch-icon") ? 90 :
                        tokens.Any(x => x.Contains("icon", StringComparison.Ordinal)) ? 70 : 0;

            if (score > 0) icons.Add((score, order, href));
            order++;
        }

        return icons.OrderByDescending(x => x.Score)
            .ThenBy(x => x.Order)
            .Select(x => x.Href)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> FindExistingLocalDependencies(
        string htmlFile,
        string html,
        IReadOnlyList<string> iconHrefs)
    {
        var baseDir = Path.GetDirectoryName(Path.GetFullPath(htmlFile))!;
        var iconSet = new HashSet<string>(iconHrefs, StringComparer.OrdinalIgnoreCase);
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match tagMatch in AssetTagRegex().Matches(html))
        {
            var tag = tagMatch.Value;
            var tagName = tagMatch.Groups["tag"].Value;
            var attr = tagName.Equals("link", StringComparison.OrdinalIgnoreCase) ? "href" : "src";
            var value = ReadAttribute(tag, attr);
            if (string.IsNullOrWhiteSpace(value)) continue;

            if (tagName.Equals("link", StringComparison.OrdinalIgnoreCase))
            {
                var rel = ReadAttribute(tag, "rel") ?? "";
                if (rel.Contains("icon", StringComparison.OrdinalIgnoreCase) && iconSet.Contains(value))
                    continue;
            }

            AddIfExistingLocal(value, baseDir, found);
        }

        foreach (Match match in CssUrlRegex().Matches(html))
            AddIfExistingLocal(match.Groups["url"].Value.Trim(' ', '\'', '"'), baseDir, found);

        return found.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void AddIfExistingLocal(string value, string baseDir, HashSet<string> found)
    {
        value = WebUtility.HtmlDecode(value.Trim());
        if (string.IsNullOrWhiteSpace(value) ||
            value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("#", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var clean = value.Split('?', '#')[0];
            if (string.IsNullOrWhiteSpace(clean)) return;
            string path;
            if (Uri.TryCreate(clean, UriKind.Absolute, out var absolute))
            {
                if (!absolute.IsFile) return;
                path = absolute.LocalPath;
            }
            else
            {
                path = Path.GetFullPath(Path.Combine(baseDir,
                    Uri.UnescapeDataString(clean.Replace('/', Path.DirectorySeparatorChar))));
            }

            if (File.Exists(path)) found.Add(Path.GetRelativePath(baseDir, path));
        }
        catch
        {
            // An invalid URL is not treated as a local dependency.
        }
    }

    private static string NormalizeTitle(string value)
    {
        value = Regex.Replace(value, @"\s+", " ").Trim();
        return value.Length <= 120 ? value : value[..120].Trim();
    }

    private static string? ReadAttribute(string tag, string name)
    {
        var pattern = "\\b" + Regex.Escape(name) + "\\s*=\\s*(?:\"(?<v>[^\"]*)\"|'(?<v>[^']*)'|(?<v>[^\\s>]+))";
        var match = Regex.Match(tag, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? WebUtility.HtmlDecode(match.Groups["v"].Value.Trim()) : null;
    }

    [GeneratedRegex(@"<title\b[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<link\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex LinkTagRegex();

    [GeneratedRegex(@"<(?<tag>script|img|source|video|audio|iframe|link)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex AssetTagRegex();

    [GeneratedRegex(@"url\(\s*(?<url>[^\)]+)\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CssUrlRegex();
}
