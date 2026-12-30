using System.Diagnostics;
using System.Windows;
using HtmlInstaller.Core;
using HtmlInstaller.UI;
using HtmlInstaller.Windows;

namespace HtmlInstaller.Runtime;

public partial class App : Application
{
    private RuntimeSingleInstance? _singleInstance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var product = Products.Runtime;
        var paths = new ProductPaths(product);
        var logger = new SimpleLogger(paths);
        var manager = new ManagerInstallationService(product, paths, logger);
        var engine = new RuntimeEngine();
        var service = new HtmlAppService(product, paths, engine, logger, manager);

        try
        {
            var runId = GetValueArg(e.Args, "--run-app=");
            if (runId is not null)
            {
                var app = service.Get(runId);
                if (app is null)
                {
                    MessageBox.Show("היישום כבר אינו קיים.", product.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                    Shutdown();
                    return;
                }

                _singleInstance = RuntimeSingleInstance.TryAcquire(app.Id);
                if (_singleInstance is null)
                {
                    // Already open: the existing window was asked to focus.
                    Shutdown();
                    return;
                }

                await new WebView2RuntimeService(logger).EnsureInstalledAsync();
                var window = new RuntimeAppWindow(app, paths, logger);
                window.AttachFocusSignal(_singleInstance.FocusEvent);
                MainWindow = window;
                window.Closed += (_, _) =>
                {
                    _singleInstance?.Dispose();
                    _singleInstance = null;
                    Shutdown();
                };
                window.Show();
                return;
            }

            var uninstallAppId = GetValueArg(e.Args, "--uninstall-app=");
            if (uninstallAppId is not null)
            {
                var app = service.Get(uninstallAppId);
                if (app is null)
                {
                    // Missing/corrupt metadata: clean registration, shortcuts
                    // and data folder by id instead of leaving an orphan.
                    // An invalid id deletes nothing (validated in the service).
                    if (AppIdValidator.IsValid(uninstallAppId))
                    {
                        var quietOrphan = e.Args.Any(x => x.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
                        if (quietOrphan || MessageBox.Show(
                                "להסיר את שאריות היישום?\n\nקובץ ה-HTML המקורי שממנו הותקן היישום לא יימחק.",
                                "הסרת יישום", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                        {
                            service.RemoveOrphan(uninstallAppId);
                        }
                    }
                    Shutdown();
                    return;
                }

                var quiet = e.Args.Any(x => x.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
                if (quiet || MessageBox.Show(
                        $"להסיר את \"{app.Name}\"?\n\nקובץ ה-HTML המקורי שממנו הותקן היישום לא יימחק.",
                        "הסרת יישום", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    service.Remove(app);
                }
                Shutdown();
                return;
            }

            var manageAppId = GetValueArg(e.Args, "--manage-app=");
            if (manageAppId is not null)
            {
                var app = service.Get(manageAppId);
                if (app is null)
                {
                    service.RemoveWindowsRegistration(manageAppId);
                    MessageBox.Show("היישום כבר אינו קיים.", product.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                    Shutdown();
                    return;
                }

                var manageWindow = new AppManagementWindow(product, service, logger, app);
                MainWindow = manageWindow;
                manageWindow.Closed += (_, _) => Shutdown();
                manageWindow.Show();
                return;
            }

            if (e.Args.Any(x => x.Equals("--uninstall-manager", StringComparison.OrdinalIgnoreCase)))
            {
                var apps = service.GetAll();
                var message = apps.Count == 0
                    ? "להסיר את HTML Installer?"
                    : $"להסיר את HTML Installer?\n\n{apps.Count} היישומים שכבר התקנת לא יימחקו וימשיכו לעבוד. ניתן יהיה להסיר או לנהל כל אחד מהם בנפרד דרך Windows.";
                if (MessageBox.Show(message, product.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    manager.RemoveManagerRegistration();
                    manager.CleanupEngineIfNoLongerNeeded(apps.Count);
                }
                Shutdown();
                return;
            }

            if (!manager.IsRunningInstalled)
            {
                var installed = manager.InstallOrUpdateManager();
                Process.Start(new ProcessStartInfo(installed) { UseShellExecute = true });
                Shutdown();
                return;
            }

            if (!manager.IsManagerRegistered) manager.InstallOrUpdateManager();
            service.RepairInstalledAppRegistrations();
            logger.Write($"Runtime manager starting. Version {ProductInfo.Version}");
            ShowManager(product, service, engine, logger, null);
        }
        catch (Exception ex)
        {
            logger.Write("Fatal startup error", ex);
            MessageBox.Show(ex.Message, product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private void ShowManager(ProductDefinition product, HtmlAppService service, IAppEngine engine, SimpleLogger logger, string? focusAppId)
    {
        var main = new MainWindow(product, service, engine, logger, focusAppId);
        MainWindow = main;
        main.Closed += (_, _) => Shutdown();
        main.Show();
    }

    private static string? GetValueArg(IEnumerable<string> args, string prefix)
    {
        var arg = args.FirstOrDefault(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return arg is null ? null : arg[prefix.Length..].Trim('"');
    }
}
