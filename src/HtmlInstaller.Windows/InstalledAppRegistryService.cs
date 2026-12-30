using HtmlInstaller.Core;
using Microsoft.Win32;

namespace HtmlInstaller.Windows;

/// <summary>
/// Registers each installed HTML app in Windows Installed Apps without creating
/// another EXE. All entries point to the single shared engine executable.
/// </summary>
public sealed class InstalledAppRegistryService
{
    private readonly ProductDefinition _product;
    private readonly ProductPaths _paths;
    private readonly SimpleLogger _logger;

    public InstalledAppRegistryService(ProductDefinition product, ProductPaths paths, SimpleLogger logger)
    {
        _product = product;
        _paths = paths;
        _logger = logger;
    }

    public void Register(AppMetadata app, string engineExecutable)
    {
        AppIdValidator.Require(app.Id);
        var registryPath = GetRegistryPath(app.Id);
        using var key = Registry.CurrentUser.CreateSubKey(registryPath, true)
            ?? throw new InvalidOperationException("לא ניתן לרשום את היישום ברשימת האפליקציות של Windows.");

        key.SetValue("DisplayName", app.Name);
        if (!string.IsNullOrWhiteSpace(app.IconPath)) key.SetValue("DisplayIcon", app.IconPath);
        key.SetValue("Publisher", ProductInfo.Publisher);
        key.SetValue("DisplayVersion", ProductInfo.Version);
        key.SetValue("InstallDate", app.AddedAt.LocalDateTime.ToString("yyyyMMdd"));
        key.SetValue("InstallLocation", _paths.GetAppFolder(app.Id));
        key.SetValue("UninstallString", $"\"{engineExecutable}\" --uninstall-app={app.Id}");
        key.SetValue("QuietUninstallString", $"\"{engineExecutable}\" --uninstall-app={app.Id} --quiet");
        key.SetValue("ModifyPath", $"\"{engineExecutable}\" --manage-app={app.Id}");
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", GetEstimatedSizeKb(_paths.GetAppFolder(app.Id)), RegistryValueKind.DWord);
        _logger.Write($"Registered app in Windows Installed Apps: {app.Id}");
    }

    public void Remove(string appId)
    {
        if (!AppIdValidator.IsValid(appId))
        {
            _logger.Write($"Refusing to remove Windows registration for invalid app id: {appId}");
            return;
        }
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(GetRegistryPath(appId), false);
            _logger.Write($"Removed Windows Installed Apps registration: {appId}");
        }
        catch (Exception ex)
        {
            _logger.Write($"Unable to remove Windows registration for {appId}", ex);
            throw new InvalidOperationException("Windows לא הצליח להסיר את רישום היישום מרשימת האפליקציות. היישום עצמו נשאר מותקן ולא נמחק.", ex);
        }
    }

    private string GetRegistryPath(string appId) =>
        $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{_product.RegistryId}.App.{appId}";

    private static int GetEstimatedSizeKb(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return 1;
            var bytes = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(path => new FileInfo(path).Length)
                .Sum();
            var kb = Math.Max(1L, bytes / 1024L);
            return (int)Math.Min(int.MaxValue, kb);
        }
        catch { return 1; }
    }
}
