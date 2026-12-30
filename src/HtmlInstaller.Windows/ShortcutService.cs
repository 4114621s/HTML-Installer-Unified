using System.Runtime.InteropServices;

namespace HtmlInstaller.Windows;

public static class ShortcutService
{
    public static string DesktopFolder => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string MakeUniquePath(string folder, string appName)
    {
        Directory.CreateDirectory(folder);
        var baseName = SanitizeFileName(appName);
        var path = Path.Combine(folder, baseName + ".lnk");
        if (!File.Exists(path)) return path;
        for (var i = 2; i < 10000; i++)
        {
            path = Path.Combine(folder, $"{baseName} ({i}).lnk");
            if (!File.Exists(path)) return path;
        }
        throw new IOException("לא ניתן ליצור שם ייחודי לקיצור הדרך.");
    }

    public static void Create(string shortcutPath, string targetPath, string arguments, string description, string? iconPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath)!);
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Windows Script Host אינו זמין.");
        object? shell = null;
        object? shortcutObject = null;
        try
        {
            shell = Activator.CreateInstance(shellType)!;
            dynamic dynamicShell = shell;
            shortcutObject = dynamicShell.CreateShortcut(shortcutPath);
            dynamic shortcut = shortcutObject;
            shortcut.TargetPath = targetPath;
            shortcut.Arguments = arguments;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath) ?? "";
            if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath)) shortcut.IconLocation = iconPath + ",0";
            shortcut.Description = description;
            shortcut.Save();
        }
        finally
        {
            ReleaseCom(shortcutObject);
            ReleaseCom(shell);
        }
    }

    public static void Delete(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) File.Delete(path);
    }

    /// <summary>Reads a shortcut's arguments, or null when unreadable. Used to find orphan shortcuts.</summary>
    public static string? ReadArguments(string shortcutPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return null;
        object? shell = null;
        object? shortcutObject = null;
        try
        {
            shell = Activator.CreateInstance(shellType)!;
            dynamic dynamicShell = shell;
            shortcutObject = dynamicShell.CreateShortcut(shortcutPath);
            dynamic shortcut = shortcutObject;
            return shortcut.Arguments as string;
        }
        catch { return null; }
        finally
        {
            ReleaseCom(shortcutObject);
            ReleaseCom(shell);
        }
    }

    public static string SanitizeFileName(string value)
    {
        value = value.Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        value = value.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(value) ? "יישום HTML" : value;
    }

    private static void ReleaseCom(object? value)
    {
        try
        {
            if (value is not null && Marshal.IsComObject(value))
                Marshal.FinalReleaseComObject(value);
        }
        catch { }
    }
}
