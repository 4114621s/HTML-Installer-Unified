using Microsoft.Win32;

namespace HtmlInstaller.Windows;

public static class BrowserLocator
{
    public static string? Find()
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
