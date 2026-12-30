using HtmlInstaller.Core;

namespace HtmlInstaller.Windows;

public sealed class HtmlAppService
{
    private readonly ProductDefinition _product;
    private readonly ProductPaths _paths;
    private readonly IAppEngine _engine;
    private readonly SimpleLogger _logger;
    private readonly MetadataStore _store;
    private readonly IconService _icons;
    private readonly ManagerInstallationService _manager;
    private readonly InstalledAppRegistryService _appRegistry;

    public HtmlAppService(
        ProductDefinition product,
        ProductPaths paths,
        IAppEngine engine,
        SimpleLogger logger,
        ManagerInstallationService manager)
    {
        _product = product;
        _paths = paths;
        _engine = engine;
        _logger = logger;
        _manager = manager;
        _store = new MetadataStore(paths, logger);
        _icons = new IconService(paths, logger);
        _appRegistry = new InstalledAppRegistryService(product, paths, logger);
    }

    public IReadOnlyList<AppMetadata> GetAll() =>
        _store.LoadAll().Select(NormalizeStorageLayout).ToList();

    public AppMetadata? Get(string id)
    {
        if (!AppIdValidator.IsValid(id)) return null;
        var app = _store.Load(id);
        return app is null ? null : NormalizeStorageLayout(app);
    }

    public string MakeUniqueName(string requested)
    {
        var clean = AppNaming.Clean(requested);
        var names = new HashSet<string>(GetAll().Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(clean)) return clean;
        for (var i = 2; i < 10000; i++)
        {
            var candidate = $"{clean} ({i})";
            if (!names.Contains(candidate)) return candidate;
        }
        throw new InvalidOperationException("לא ניתן ליצור שם ייחודי ליישום.");
    }

    /// <summary>Finds an installed app in this edition with the same (cleaned) name, if any.</summary>
    public AppMetadata? FindExistingByName(string requestedName) =>
        AppNaming.FindExistingByName(GetAll(), requestedName);

    public HtmlInspection Inspect(string path) => HtmlInspector.Inspect(path);

    public string CreatePreviewIcon(string sourceHtml)
    {
        var inspection = HtmlInspector.Inspect(sourceHtml);
        return _icons.CreatePreviewIcon(sourceHtml, inspection.IconHrefs);
    }

    public void DeletePreviewIcon(string? previewIconPath) => _icons.DeletePreviewIcon(previewIconPath);

    public void CleanupStalePreviews() => _icons.CleanupStalePreviews();

    public async Task<AppMetadata> InstallAsync(
        string sourceHtml,
        string requestedName,
        bool createDesktopShortcut,
        bool createStartMenuShortcut)
    {
        _engine.ValidateEnvironment();
        var inspection = InspectSelfContained(sourceHtml);

        var app = new AppMetadata
        {
            SchemaVersion = 5,
            Name = MakeUniqueName(requestedName),
            EngineId = _engine.Id,
            SourceFileName = Path.GetFileName(sourceHtml),
            BrowserExecutablePath = PinBrowserForNewApp()
        };

        var folder = _paths.GetAppFolder(app.Id);
        try
        {
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(_paths.GetAppContentFolder(app.Id));
            app.HtmlPath = _paths.GetAppHtmlPath(app.Id);
            File.Copy(sourceHtml, app.HtmlPath, true);
            app.IconPath = _icons.CreateIcon(sourceHtml, inspection.IconHrefs, folder);

            var engineExe = _manager.GetLaunchExecutable();
            ApplyShortcutChoices(app, engineExe, createDesktopShortcut, createStartMenuShortcut);

            await _store.SaveAsync(app);
            _appRegistry.Register(app, engineExe);
            _logger.Write($"Installed app {app.Id}: {app.Name}");
            return app;
        }
        catch
        {
            try { _appRegistry.Remove(app.Id); } catch { }
            try { ShortcutService.Delete(app.DesktopShortcutPath); } catch { }
            try { ShortcutService.Delete(app.StartMenuShortcutPath); } catch { }
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
            throw;
        }
    }

    /// <summary>
    /// Updates an existing app in place: replaces the HTML and icon while
    /// keeping the GUID, userdata, shortcuts and Windows registration.
    /// On failure the previous HTML/icon/metadata are restored.
    /// </summary>
    public async Task<AppMetadata> UpdateAsync(
        string sourceHtml,
        AppMetadata existing,
        bool createDesktopShortcut,
        bool createStartMenuShortcut)
    {
        _engine.ValidateEnvironment();
        var inspection = InspectSelfContained(sourceHtml);
        var app = NormalizeStorageLayout(existing);
        EnsureAppIsNotRunning(app);

        var folder = _paths.GetAppFolder(app.Id);
        var backupFolder = Path.Combine(folder, ".update-backup-" + Guid.NewGuid().ToString("N"));
        var hadDesktopShortcut = HasDesktopShortcut(app);
        var hadStartMenuShortcut = HasStartMenuShortcut(app);
        var previousDesktopPath = app.DesktopShortcutPath;
        var previousStartMenuPath = app.StartMenuShortcutPath;
        var previousSourceFileName = app.SourceFileName;
        var previousBrowserPath = app.BrowserExecutablePath;

        try
        {
            Directory.CreateDirectory(backupFolder);
            var htmlBackup = Path.Combine(backupFolder, "app.html");
            var iconBackup = Path.Combine(backupFolder, "icon.ico");
            if (File.Exists(app.HtmlPath)) File.Copy(app.HtmlPath, htmlBackup, true);
            if (File.Exists(app.IconPath)) File.Copy(app.IconPath, iconBackup, true);

            // Stage the new icon beside the app, then swap files in.
            var stagedIconFolder = Path.Combine(backupFolder, "staged-icon");
            var stagedIcon = _icons.CreateIcon(sourceHtml, inspection.IconHrefs, stagedIconFolder);

            var stagedHtml = Path.Combine(backupFolder, "new-app.html");
            File.Copy(sourceHtml, stagedHtml, true);
            File.Move(stagedHtml, app.HtmlPath, true);
            File.Move(stagedIcon, app.IconPath, true);

            app.SourceFileName = Path.GetFileName(sourceHtml);
            app.SchemaVersion = 5;
            if (string.IsNullOrWhiteSpace(app.BrowserExecutablePath) ||
                !File.Exists(app.BrowserExecutablePath))
                app.BrowserExecutablePath = PinBrowserForNewApp();

            var engineExe = _manager.GetLaunchExecutable();
            ApplyShortcutChoices(app, engineExe, createDesktopShortcut, createStartMenuShortcut);
            await _store.SaveAsync(app);
            _appRegistry.Register(app, engineExe);
            _logger.Write($"Updated app {app.Id}: {app.Name}");
            return app;
        }
        catch
        {
            // Roll back content, metadata fields and shortcuts.
            try
            {
                var htmlBackup = Path.Combine(backupFolder, "app.html");
                var iconBackup = Path.Combine(backupFolder, "icon.ico");
                if (File.Exists(htmlBackup)) File.Copy(htmlBackup, app.HtmlPath, true);
                if (File.Exists(iconBackup)) File.Copy(iconBackup, app.IconPath, true);
            }
            catch (Exception rollbackEx) { _logger.Write($"Update rollback of files failed for {app.Id}", rollbackEx); }

            app.SourceFileName = previousSourceFileName;
            app.BrowserExecutablePath = previousBrowserPath;
            app.DesktopShortcutPath = previousDesktopPath;
            app.StartMenuShortcutPath = previousStartMenuPath;
            try
            {
                var engineExe = _manager.GetLaunchExecutable();
                ApplyShortcutChoices(app, engineExe, hadDesktopShortcut, hadStartMenuShortcut);
                _store.Save(app);
                _appRegistry.Register(app, engineExe);
            }
            catch (Exception rollbackEx) { _logger.Write($"Update rollback of registration failed for {app.Id}", rollbackEx); }
            throw;
        }
        finally
        {
            try { if (Directory.Exists(backupFolder)) Directory.Delete(backupFolder, true); } catch { }
        }
    }

    public async Task LaunchAsync(AppMetadata app)
    {
        EnsureBrowserPinned(app);
        await _engine.LaunchAsync(app, _paths, _manager.GetLaunchExecutable());
    }

    public void UpdateShortcuts(AppMetadata app, bool desktop, bool startMenu)
    {
        app = NormalizeStorageLayout(app);
        var engineExe = _manager.GetLaunchExecutable();
        ApplyShortcutChoices(app, engineExe, desktop, startMenu);
        _store.Save(app);
        _appRegistry.Register(app, engineExe);
        _logger.Write($"Updated shortcuts for {app.Id}: desktop={desktop}, start={startMenu}");
    }

    public bool HasDesktopShortcut(AppMetadata app) =>
        !string.IsNullOrWhiteSpace(app.DesktopShortcutPath) && File.Exists(app.DesktopShortcutPath);

    public bool HasStartMenuShortcut(AppMetadata app) =>
        !string.IsNullOrWhiteSpace(app.StartMenuShortcutPath) && File.Exists(app.StartMenuShortcutPath);

    public void RepairInstalledAppRegistrations()
    {
        var apps = GetAll();
        if (apps.Count == 0) return;
        var engineExe = _manager.GetLaunchExecutable();
        foreach (var app in apps)
        {
            try { _appRegistry.Register(app, engineExe); }
            catch (Exception ex) { _logger.Write($"Unable to repair Windows registration for {app.Id}", ex); }
        }
    }

    public void RemoveWindowsRegistration(string appId)
    {
        try { _appRegistry.Remove(appId); }
        catch (Exception ex) { _logger.Write($"Unable to remove stale registration for {appId}", ex); }
    }

    public void Remove(AppMetadata app)
    {
        app = NormalizeStorageLayout(app);
        EnsureAppIsNotRunning(app);

        var hadDesktopShortcut = HasDesktopShortcut(app);
        var hadStartMenuShortcut = HasStartMenuShortcut(app);
        var engineExe = _manager.GetLaunchExecutable();

        // Remove the Windows registration first. If that fails, app files remain intact.
        _appRegistry.Remove(app.Id);

        try
        {
            // Shortcut deletion failures are real failures: the user must not
            // be told the app was removed while a shortcut still points at it.
            ShortcutService.Delete(app.DesktopShortcutPath);
            ShortcutService.Delete(app.StartMenuShortcutPath);
            _store.DeleteData(app.Id);
        }
        catch (Exception ex)
        {
            _logger.Write($"Unable to delete app data for {app.Id}; rolling registration back", ex);
            try
            {
                _appRegistry.Register(app, engineExe);
                RestoreShortcutIfNeeded(app, engineExe, hadDesktopShortcut, hadStartMenuShortcut);
            }
            catch (Exception rollbackEx)
            {
                _logger.Write($"Rollback after failed removal also failed for {app.Id}", rollbackEx);
            }

            throw new InvalidOperationException(
                $"לא ניתן להסיר את \"{app.Name}\". אחד מקובצי היישום עדיין בשימוש או שאין הרשאה למחוק אותו.\n\n{ex.Message}", ex);
        }

        _logger.Write($"Removed app {app.Id}: {app.Name}");
        CleanupEmptyStartMenuFolders();
        _manager.CleanupEngineIfNoLongerNeeded(GetAll().Count);
    }

    /// <summary>
    /// Removes an app whose metadata is missing or corrupt: Windows
    /// registration, shortcuts that point at this app id, and the data
    /// folder. The id must be a valid GUID; anything else deletes nothing.
    /// </summary>
    public void RemoveOrphan(string appId)
    {
        AppIdValidator.Require(appId);
        var app = Get(appId);
        if (app is not null)
        {
            Remove(app);
            return;
        }

        EnsureAppIdIsNotRunning(appId);
        _appRegistry.Remove(appId);

        var failures = new List<string>();
        foreach (var shortcut in FindShortcutsForApp(appId))
        {
            try { ShortcutService.Delete(shortcut); }
            catch (Exception ex) { failures.Add(shortcut + ": " + ex.Message); }
        }

        try { _store.DeleteData(appId); }
        catch (Exception ex) { failures.Add(_paths.GetAppFolder(appId) + ": " + ex.Message); }

        if (failures.Count > 0)
            throw new InvalidOperationException(
                "לא ניתן היה להסיר את כל שאריות היישום:\n\n• " + string.Join("\n• ", failures));

        _logger.Write($"Removed orphan app data: {appId}");
        CleanupEmptyStartMenuFolders();
        _manager.CleanupEngineIfNoLongerNeeded(GetAll().Count);
    }

    private IEnumerable<string> FindShortcutsForApp(string appId)
    {
        var marker = "--run-app=" + appId;
        foreach (var folder in new[] { ShortcutService.DesktopFolder, _paths.AppStartMenuFolder })
        {
            if (!Directory.Exists(folder)) continue;
            foreach (var shortcut in Directory.EnumerateFiles(folder, "*.lnk"))
            {
                var arguments = ShortcutService.ReadArguments(shortcut);
                if (arguments is not null &&
                    arguments.Contains(marker, StringComparison.OrdinalIgnoreCase))
                    yield return shortcut;
            }
        }
    }

    private HtmlInspection InspectSelfContained(string sourceHtml)
    {
        var inspection = HtmlInspector.Inspect(sourceHtml);
        if (inspection.LocalDependencies.Count > 0)
        {
            var sample = string.Join("\n• ", inspection.LocalDependencies.Take(6));
            throw new InvalidOperationException(
                "ה-HTML אינו קובץ עצמאי. נמצאו קבצים מקומיים שהוא תלוי בהם:\n\n• " + sample +
                (inspection.LocalDependencies.Count > 6 ? "\n• ..." : "") +
                "\n\nיש לייצא קודם HTML עצמאי שמכיל את המשאבים בתוכו.");
        }
        return inspection;
    }

    private string PinBrowserForNewApp()
    {
        if (!string.Equals(_engine.Id, "Browser", StringComparison.OrdinalIgnoreCase))
            return "";
        return BrowserLocator.FindPreferred() ?? "";
    }

    /// <summary>
    /// Browser edition: pin the browser for apps installed before 1.0.1,
    /// and re-pin when the pinned browser was uninstalled.
    /// </summary>
    private void EnsureBrowserPinned(AppMetadata app)
    {
        if (!string.Equals(_engine.Id, "Browser", StringComparison.OrdinalIgnoreCase)) return;
        if (!string.IsNullOrWhiteSpace(app.BrowserExecutablePath) &&
            File.Exists(app.BrowserExecutablePath))
            return;

        var browser = BrowserLocator.FindPreferred();
        if (browser is null) return; // BrowserEngine will raise the clear error.
        app.BrowserExecutablePath = browser;
        try { _store.Save(app); }
        catch (Exception ex) { _logger.Write($"Unable to save pinned browser for {app.Id}", ex); }
        _logger.Write($"Pinned browser for {app.Id}: {browser}");
    }

    private AppMetadata NormalizeStorageLayout(AppMetadata app)
    {
        var expectedHtml = _paths.GetAppHtmlPath(app.Id);
        var changed = false;

        if (!PathsEqual(app.HtmlPath, expectedHtml))
        {
            if (File.Exists(app.HtmlPath))
            {
                Directory.CreateDirectory(_paths.GetAppContentFolder(app.Id));
                File.Copy(app.HtmlPath, expectedHtml, true);
                app.HtmlPath = expectedHtml;
                changed = true;
                _logger.Write($"Migrated app content layout for {app.Id} to isolated content folder.");
            }
            else if (File.Exists(expectedHtml))
            {
                app.HtmlPath = expectedHtml;
                changed = true;
            }
        }

        if (app.SchemaVersion < 5)
        {
            app.SchemaVersion = 5;
            changed = true;
        }

        // Legacy file written by 1.0.0 and never read.
        try
        {
            var legacyIcon = Path.Combine(_paths.GetAppFolder(app.Id), "icon-256.png");
            if (File.Exists(legacyIcon)) File.Delete(legacyIcon);
        }
        catch { }

        if (changed) _store.Save(app);
        return app;
    }

    private void ApplyShortcutChoices(AppMetadata app, string engineExe, bool desktop, bool startMenu)
    {
        var args = $"--run-app={app.Id}";

        if (desktop)
        {
            if (string.IsNullOrWhiteSpace(app.DesktopShortcutPath))
                app.DesktopShortcutPath = ShortcutService.MakeUniquePath(ShortcutService.DesktopFolder, app.Name);
            ShortcutService.Create(app.DesktopShortcutPath, engineExe, args, app.Name, app.IconPath);
        }
        else
        {
            ShortcutService.Delete(app.DesktopShortcutPath);
            app.DesktopShortcutPath = "";
        }

        if (startMenu)
        {
            if (string.IsNullOrWhiteSpace(app.StartMenuShortcutPath))
                app.StartMenuShortcutPath = ShortcutService.MakeUniquePath(_paths.AppStartMenuFolder, app.Name);
            ShortcutService.Create(app.StartMenuShortcutPath, engineExe, args, app.Name, app.IconPath);
        }
        else
        {
            ShortcutService.Delete(app.StartMenuShortcutPath);
            app.StartMenuShortcutPath = "";
        }
    }

    private void RestoreShortcutIfNeeded(AppMetadata app, string engineExe, bool desktop, bool startMenu)
    {
        var args = $"--run-app={app.Id}";
        if (desktop && !string.IsNullOrWhiteSpace(app.DesktopShortcutPath))
            ShortcutService.Create(app.DesktopShortcutPath, engineExe, args, app.Name, app.IconPath);
        if (startMenu && !string.IsNullOrWhiteSpace(app.StartMenuShortcutPath))
            ShortcutService.Create(app.StartMenuShortcutPath, engineExe, args, app.Name, app.IconPath);
    }

    private void CleanupEmptyStartMenuFolders()
    {
        foreach (var folder in new[]
                 {
                     _paths.AppStartMenuFolder,
                     _paths.EditionStartMenuFolder,
                     _paths.ManagerStartMenuFolder
                 })
        {
            try
            {
                if (Directory.Exists(folder) &&
                    !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder, false);
            }
            catch { }
        }
    }

    private void EnsureAppIsNotRunning(AppMetadata app) => EnsureAppIdIsNotRunning(app.Id, app.Name);

    private void EnsureAppIdIsNotRunning(string appId, string? appName = null)
    {
        var lockPath = Path.Combine(_paths.GetAppFolder(appId), "running.lock");
        if (!File.Exists(lockPath)) return;

        // Runtime holds this file with FileShare.None for the entire window lifetime.
        // Browser never creates a lock; a legacy Browser PID marker is stale
        // and can be deleted as soon as this exclusive open succeeds.
        try
        {
            using var stream = File.Open(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            throw new InvalidOperationException(
                appName is null
                    ? "היישום פתוח כעת. יש לסגור אותו לפני ההסרה."
                    : $"היישום \"{appName}\" פתוח כעת. יש לסגור אותו לפני ההסרה.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                appName is null
                    ? "לא ניתן להסיר את היישום כל עוד קובצי היישום בשימוש."
                    : $"לא ניתן להסיר את \"{appName}\" כל עוד קובצי היישום בשימוש.");
        }

        try { File.Delete(lockPath); } catch { }
    }

    private static bool PathsEqual(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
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
