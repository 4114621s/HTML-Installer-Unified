namespace HtmlInstaller.Core;

/// <summary>
/// Pure version comparison used to stop an old downloaded EXE from
/// silently downgrading a newer installed manager/engine.
/// </summary>
public static class VersionComparison
{
    public static Version ParseOrZero(string? value) =>
        Version.TryParse(value, out var version) ? version : new Version(0, 0, 0, 0);

    /// <summary>True when <paramref name="candidate"/> is strictly newer than <paramref name="installed"/>.</summary>
    public static bool IsNewer(string? candidate, string? installed) =>
        ParseOrZero(candidate) > ParseOrZero(installed);

    /// <summary>
    /// True when replacing the installed copy with the candidate would be
    /// a downgrade and must be skipped.
    /// </summary>
    public static bool WouldDowngrade(string? candidate, string? installed) =>
        ParseOrZero(installed) > ParseOrZero(candidate);
}
