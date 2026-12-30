using System.Diagnostics;
using System.Windows;
using System.Windows.Media.Imaging;
using HtmlInstaller.Core;
using Microsoft.Web.WebView2.Core;

namespace HtmlInstaller.Runtime;

public partial class RuntimeAppWindow : Window
{
    private readonly AppMetadata _app;
    private readonly ProductPaths _paths;
    private readonly SimpleLogger _logger;
    private string _appHost = "";
    private FileStream? _runningLock;
    private RegisteredWaitHandle? _focusWait;

    public RuntimeAppWindow(AppMetadata app, ProductPaths paths, SimpleLogger logger)
    {
        _app = app;
        _paths = paths;
        _logger = logger;
        InitializeComponent();
        Title = app.Name;
        try
        {
            if (File.Exists(app.IconPath))
            {
                using var stream = File.OpenRead(app.IconPath);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                Icon = bitmap;
            }
        }
        catch { }
    }

    /// <summary>Brings this window to the front when a second launch signals it.</summary>
    public void AttachFocusSignal(EventWaitHandle focusEvent)
    {
        _focusWait = ThreadPool.RegisterWaitForSingleObject(
            focusEvent,
            (_, _) => Dispatcher.Invoke(() =>
            {
                focusEvent.Reset();
                if (WindowState == WindowState.Minimized)
                    WindowState = WindowState.Normal;
                Show();
                Activate();
                Topmost = true;
                Topmost = false;
                Focus();
            }),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var lockPath = Path.Combine(_paths.GetAppFolder(_app.Id), "running.lock");
            _runningLock = File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

            await new WebView2RuntimeService(_logger).EnsureInstalledAsync();
            var userData = _paths.GetUserDataFolder(_app.Id);
            Directory.CreateDirectory(userData);
            var environment = await CoreWebView2Environment.CreateAsync(null, userData);
            await Web.EnsureCoreWebView2Async(environment);

            Web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            Web.CoreWebView2.Settings.IsStatusBarEnabled = false;
            Web.CoreWebView2.Settings.IsZoomControlEnabled = true;
            Web.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
            Web.CoreWebView2.NavigationStarting += CoreWebView2_NavigationStarting;
            Web.NavigationCompleted += Web_NavigationCompleted;

            _appHost = $"app-{_app.Id}.htmlruntime.local";
            var contentFolder = _paths.GetAppContentFolder(_app.Id);
            if (!Directory.Exists(contentFolder))
                throw new DirectoryNotFoundException("תיקיית התוכן של היישום אינה זמינה.");

            Web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                _appHost,
                contentFolder,
                CoreWebView2HostResourceAccessKind.DenyCors);

            Web.Source = new Uri($"https://{_appHost}/app.html");
        }
        catch (Exception ex)
        {
            _logger.Write($"Unable to start Runtime app {_app.Id}", ex);
            MessageBox.Show(this, ex.Message, _app.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
        }
    }

    private void Web_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        LoadingPanel.Visibility = Visibility.Collapsed;
        if (!e.IsSuccess) _logger.Write($"Navigation failed for {_app.Id}: {e.WebErrorStatus}");
    }

    private void CoreWebView2_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)) return;
        if (uri.Host.Equals(_appHost, StringComparison.OrdinalIgnoreCase)) return;
        if (!uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) return;

        e.Cancel = true;
        OpenExternal(uri.AbsoluteUri);
    }

    private void CoreWebView2_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)) return;
        if (!uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) return;
        e.Handled = true;
        OpenExternal(uri.AbsoluteUri);
    }

    private void OpenExternal(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { _logger.Write("Unable to open external link", ex); }
    }

    protected override void OnClosed(EventArgs e)
    {
        try { _focusWait?.Unregister(null); } catch { }
        _focusWait = null;
        try { _runningLock?.Dispose(); } catch { }
        _runningLock = null;
        base.OnClosed(e);
    }
}
