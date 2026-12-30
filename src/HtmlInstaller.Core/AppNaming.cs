namespace HtmlInstaller.Core;

/// <summary>
/// Pure app-name rules shared by install, update detection and tests.
/// </summary>
public static class AppNaming
{
    public static string Clean(string? name)
    {
        var clean = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(clean)) return "יישום HTML";
        return clean.Length <= 120 ? clean : clean[..120].Trim();
    }

    public static bool NamesEqual(string? first, string? second) =>
        string.Equals(Clean(first), Clean(second), StringComparison.OrdinalIgnoreCase);

    public static AppMetadata? FindExistingByName(IEnumerable<AppMetadata> apps, string? requestedName) =>
        apps.FirstOrDefault(app => NamesEqual(app.Name, requestedName));
}
