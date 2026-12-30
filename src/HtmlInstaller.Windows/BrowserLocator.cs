using HtmlInstaller.Core;
using Microsoft.Win32;

namespace HtmlInstaller.Windows;

public static class BrowserLocator
{
    /// <summary>
    /// Preferred browser for opening installed HTML apps: the user's
    /// default browser when it is Chromium-based (so filtering extensions
    /// and the user's own profile settings apply), otherwise Edge, then
    /// Chrome. Firefox has no app mode, so it is never chosen here.
    /// </summary>
    public static string? FindPreferred()
    {
        var defaultBrowser = FindDefaultChromiumBrowser();
        if (defaultBrowser is not null) return defaultBrowser;
        return FindFallback();
    }

    /// <summary>Edge first, then Chrome. Kept for compatibility.</summary>
    public static string? Find() => FindPreferred();

    public static string? FindDefaultChromiumBrowser()
    {
        try
        {
            using var userChoice = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice");
            var progId = userChoice?.GetValue("ProgId") as string;
            if (!BrowserProgIdClassifier.IsChromiumProgId(progId)) return null;

            using var commandKey = Registry.ClassesRoot.OpenSubKey($@"{progId}\shell\open\command");
            var command = commandKey?.GetValue(null) as string;
            var executable = BrowserProgIdClassifier.ParseExecutableFromOpenCommand(command);
            if (executable is not null &&
                BrowserProgIdClassifier.IsChromiumExecutable(executable) &&
                File.Exists(executable))
                return executable;
        }
        catch
        {
            // Registry shape varies; fall through to the Edge/Chrome search.
        }
        return null;
    }

    public static string? FindFallback()
    {
        var registryCandidates = new[]
        {
            ReadAppPath(Registry.CurrentUser, "msedge.exe"),
            ReadAppPath(Registry.LocalMachine, "msedge.exe"),
            ReadAppPath(Registry.CurrentUser, "chrome.exe"),
            ReadAppPath(Registry.LocalMachine, "chrome.exe")
        };
        foreach (var path in registryCandidates)
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new[]
        {
            Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pfx86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(local, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pfx86, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string FriendlyName(string? executable)
    {
        if (string.IsNullOrWhiteSpace(executable)) return "לא נמצא";
        var file = Path.GetFileName(executable);
        if (file.Equals("msedge.exe", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
        if (file.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase)) return "Google Chrome";
        if (file.Equals("brave.exe", StringComparison.OrdinalIgnoreCase)) return "Brave";
        if (file.Equals("opera.exe", StringComparison.OrdinalIgnoreCase)) return "Opera";
        if (file.Equals("vivaldi.exe", StringComparison.OrdinalIgnoreCase)) return "Vivaldi";
        return Path.GetFileNameWithoutExtension(executable);
    }

    private static string? ReadAppPath(RegistryKey root, string exe)
    {
        try
        {
            using var key = root.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\App Paths\{exe}");
            return key?.GetValue(null) as string;
        }
        catch { return null; }
    }
}
