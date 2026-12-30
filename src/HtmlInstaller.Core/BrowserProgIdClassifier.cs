namespace HtmlInstaller.Core;

/// <summary>
/// Pure classification helpers for deciding whether the user's default
/// browser can open an installed HTML app in Chromium "--app=" mode.
/// Kept in Core so the rules are unit-testable without the registry.
/// </summary>
public static class BrowserProgIdClassifier
{
    private static readonly string[] ChromiumProgIdPrefixes =
    [
        "MSEdgeHTM",
        "ChromeHTML",
        "BraveHTML",
        "OperaStable",
        "OperaHTML",
        "VivaldiHTM"
    ];

    private static readonly string[] ChromiumExecutableNames =
    [
        "msedge.exe",
        "chrome.exe",
        "brave.exe",
        "opera.exe",
        "vivaldi.exe"
    ];

    public static bool IsChromiumProgId(string? progId)
    {
        if (string.IsNullOrWhiteSpace(progId)) return false;
        var value = progId.Trim();
        return ChromiumProgIdPrefixes.Any(prefix =>
            value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsChromiumExecutable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return false;
        // Split on both separators so Windows paths classify correctly
        // even when this pure logic runs in tests on another OS.
        var trimmed = executablePath.Trim().Trim('"');
        var fileName = trimmed[(trimmed.LastIndexOfAny(['\\', '/']) + 1)..];
        return ChromiumExecutableNames.Any(name =>
            fileName.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Extracts the executable path from a registry shell\open\command
    /// value such as: "C:\...\chrome.exe" -- "%1"
    /// Returns null when no plausible .exe path is present.
    /// </summary>
    public static string? ParseExecutableFromOpenCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var value = command.Trim();

        if (value.StartsWith('"'))
        {
            var closingQuote = value.IndexOf('"', 1);
            if (closingQuote <= 1) return null;
            var quoted = value[1..closingQuote];
            return quoted.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? quoted : null;
        }

        var exeIndex = value.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex < 0) return null;
        var candidate = value[..(exeIndex + 4)].Trim();
        return candidate.Length > 4 ? candidate : null;
    }
}
