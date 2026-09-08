using System.Diagnostics;
using System.Text;
using HtmlInstaller.Core;
using Microsoft.Win32;

namespace HtmlInstaller.Windows;

/// <summary>
/// The visible manager and the app runner use the same published EXE.
/// Removing the manager only removes its Windows registration and shortcut.
/// The shared EXE remains while installed HTML apps still need it.
/// </summary>
public sealed class ManagerInstallationService
{
    private readonly ProductDefinition _product;
    private readonly ProductPaths _paths;
    private readonly SimpleLogger _logger;
    private readonly string _registryKey;

    public ManagerInstallationService(ProductDefinition product, ProductPaths paths, SimpleLogger logger)
    {
        _product = product;
        _paths = paths;
        _logger = logger;
        _registryKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{product.RegistryId}";
    }

    public bool IsManagerRegistered => RegistryExists();
    public bool IsInstalled => File.Exists(_paths.InstalledExePath) && IsManagerRegistered;

    public bool IsRunningInstalled
    {
        get
        {
            var current = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(current)) return false;
            return PathsEqual(current, _paths.InstalledExePath);
        }
    }

    /// <summary>
    /// Ensures the single shared EXE exists. This does NOT register the manager.
    /// App shortcuts and Installed Apps entries point here so apps survive manager removal.
    /// </summary>
    public string EnsureEngineExecutable()
    {
        var currentExe = Environment.ProcessPath
            ?? throw new InvalidOperationException("לא ניתן לזהות את קובץ התוכנה.");

        Directory.CreateDirectory(_paths.InstallFolder);
        if (!PathsEqual(currentExe, _paths.InstalledExePath))
        {
            try
            {
                // Critical design rule: copy ONLY the published EXE, never its source directory.
                File.Copy(currentExe, _paths.InstalledExePath, true);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException(
                    "לא ניתן לעדכן את מנוע HTML Installer כרגע. סגור יישומי HTML פתוחים ונסה שוב.", ex);
            }
        }

        return _paths.InstalledExePath;
    }

    public string InstallOrUpdateManager()
    {
        var engineExe = EnsureEngineExecutable();
        ShortcutService.Create(
            _paths.ManagerStartShortcutPath,
            engineExe,
            "",
            _product.ProductName,
            engineExe);
        RegisterManager();
        _logger.Write("Manager installed/updated: " + engineExe);
        return engineExe;
    }

    public string GetLaunchExecutable()
    {
        if (File.Exists(_paths.InstalledExePath)) return _paths.InstalledExePath;
        return EnsureEngineExecutable();
    }

    public void RemoveManagerRegistration()
    {
        ShortcutService.Delete(_paths.ManagerStartShortcutPath);
        try { Registry.CurrentUser.DeleteSubKeyTree(_registryKey, false); } catch { }
        _logger.Write("Manager registration removed. Installed HTML apps were preserved.");
    }

    /// <summary>
    /// Deletes the shared engine only when neither the manager nor HTML apps need it.
    /// If this process is the shared engine, cleanup waits for this PID to exit and retries.
    /// </summary>
    public void CleanupEngineIfNoLongerNeeded(int installedAppCount)
    {
        if (installedAppCount > 0 || IsManagerRegistered) return;

        if (IsRunningInstalled)
        {
            ScheduleEngineCleanupAfterCurrentProcessExits(removeDataRoot: true);
            return;
        }

        try { if (Directory.Exists(_paths.InstallFolder)) Directory.Delete(_paths.InstallFolder, true); } catch { }
        try { if (Directory.Exists(_paths.DataRoot)) Directory.Delete(_paths.DataRoot, true); } catch { }
    }

    private void ScheduleEngineCleanupAfterCurrentProcessExits(bool removeDataRoot)
    {
        var pid = Environment.ProcessId;
        var script = Path.Combine(Path.GetTempPath(), $"html-installer-cleanup-{_product.Id}-{Guid.NewGuid():N}.cmd");
        var dataCleanup = removeDataRoot
            ? $"""
for /L %%I in (1,1,30) do (
  if exist "{_paths.DataRoot}" rmdir /s /q "{_paths.DataRoot}" >nul 2>&1
  if not exist "{_paths.DataRoot}" goto finish
  timeout /t 1 /nobreak >nul
)
"""
            : "";

        var content = $"""
@echo off
setlocal
set "PID={pid}"
:wait_for_process
tasklist /FI "PID eq %PID%" /NH 2>nul | find "%PID%" >nul
if not errorlevel 1 (
  timeout /t 1 /nobreak >nul
  goto wait_for_process
)

for /L %%I in (1,1,30) do (
  if exist "{_paths.InstallFolder}" rmdir /s /q "{_paths.InstallFolder}" >nul 2>&1
  if not exist "{_paths.InstallFolder}" goto remove_data
  timeout /t 1 /nobreak >nul
)

:remove_data
{dataCleanup}
:finish
del "%~f0" >nul 2>&1
""";
        File.WriteAllText(script, content, new UTF8Encoding(false));

        var cmd = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
        var psi = new ProcessStartInfo(cmd)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        psi.ArgumentList.Add("/d");
        psi.ArgumentList.Add("/c");
        psi.ArgumentList.Add(script);
        Process.Start(psi);
        _logger.Write($"Shared engine cleanup scheduled after PID {pid} exits.");
    }

    private void RegisterManager()
    {
        using var key = Registry.CurrentUser.CreateSubKey(_registryKey, true)
            ?? throw new InvalidOperationException("לא ניתן לרשום את התוכנה ב-Windows.");
        key.SetValue("DisplayName", _product.ProductName);
        key.SetValue("DisplayIcon", _paths.InstalledExePath);
        key.SetValue("Publisher", ProductInfo.Publisher);
        key.SetValue("DisplayVersion", ProductInfo.Version);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
        key.SetValue("InstallLocation", _paths.InstallFolder);
        key.SetValue("UninstallString", $"\"{_paths.InstalledExePath}\" --uninstall-manager");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private bool RegistryExists()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_registryKey);
            return key is not null;
        }
        catch { return false; }
    }

    private static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(
                Path.GetFullPath(a).TrimEnd('\\', '/'),
                Path.GetFullPath(b).TrimEnd('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
