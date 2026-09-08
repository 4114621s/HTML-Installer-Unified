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
        var app = _store.Load(id);
        return app is null ? null : NormalizeStorageLayout(app);
    }

    public string MakeUniqueName(string requested)
    {
        var clean = CleanName(requested);
        var names = new HashSet<string>(GetAll().Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(clean)) return clean;
        for (var i = 2; i < 10000; i++)
        {
            var candidate = $"{clean} ({i})";
            if (!names.Contains(candidate)) return candidate;
        }
        throw new InvalidOperationException("לא ניתן ליצור שם ייחודי ליישום.");
    }

    public HtmlInspection Inspect(string path) => HtmlInspector.Inspect(path);

    public string CreatePreviewIcon(string sourceHtml)
    {
        var inspection = HtmlInspector.Inspect(sourceHtml);
        return _icons.CreatePreviewIcon(sourceHtml, inspection.IconHrefs);
    }

    public async Task<AppMetadata> InstallAsync(
        string sourceHtml,
        string requestedName,
        bool createDesktopShortcut,
        bool createStartMenuShortcut)
    {
        _engine.ValidateEnvironment();
        var inspection = HtmlInspector.Inspect(sourceHtml);
        if (inspection.LocalDependencies.Count > 0)
        {
            var sample = string.Join("\n• ", inspection.LocalDependencies.Take(6));
            throw new InvalidOperationException(
                "ה-HTML אינו קובץ עצמאי. נמצאו קבצים מקומיים שהוא תלוי בהם:\n\n• " + sample +
                (inspection.LocalDependencies.Count > 6 ? "\n• ..." : "") +
                "\n\nיש לייצא קודם HTML עצמאי שמכיל את המשאבים בתוכו.");
        }

        var app = new AppMetadata
        {
            SchemaVersion = 4,
            Name = MakeUniqueName(requestedName),
            EngineId = _engine.Id,
            SourceFileName = Path.GetFileName(sourceHtml)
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

    public Task LaunchAsync(AppMetadata app) =>
        _engine.LaunchAsync(app, _paths, _manager.GetLaunchExecutable());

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
            TryCleanup(() => ShortcutService.Delete(app.DesktopShortcutPath), $"desktop shortcut for {app.Id}");
            TryCleanup(() => ShortcutService.Delete(app.StartMenuShortcutPath), $"Start Menu shortcut for {app.Id}");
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
        _manager.CleanupEngineIfNoLongerNeeded(GetAll().Count);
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

        if (app.SchemaVersion < 4)
        {
            app.SchemaVersion = 4;
            changed = true;
        }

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

    private void EnsureAppIsNotRunning(AppMetadata app)
    {
        var lockPath = Path.Combine(_paths.GetAppFolder(app.Id), "running.lock");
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
            throw new InvalidOperationException($"היישום \"{app.Name}\" פתוח כעת. יש לסגור אותו לפני ההסרה.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"לא ניתן להסיר את \"{app.Name}\" כל עוד קובצי היישום בשימוש.");
        }

        try { File.Delete(lockPath); } catch { }
    }

    private void TryCleanup(Action action, string description)
    {
        try { action(); }
        catch (Exception ex) { _logger.Write($"Unable to remove {description}", ex); }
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

    private static string CleanName(string name)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name)) return "יישום HTML";
        return name.Length <= 120 ? name : name[..120].Trim();
    }
}
