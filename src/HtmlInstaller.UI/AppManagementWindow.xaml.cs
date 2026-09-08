using System.Windows;
using System.Windows.Media.Imaging;
using HtmlInstaller.Core;
using HtmlInstaller.Windows;

namespace HtmlInstaller.UI;

public partial class AppManagementWindow : Window
{
    private readonly ProductDefinition _product;
    private readonly HtmlAppService _service;
    private readonly SimpleLogger _logger;
    private readonly AppMetadata _app;

    public AppManagementWindow(
        ProductDefinition product,
        HtmlAppService service,
        SimpleLogger logger,
        AppMetadata app)
    {
        _product = product;
        _service = service;
        _logger = logger;
        _app = app;

        InitializeComponent();
        Title = $"ניהול — {app.Name}";
        AppNameText.Text = app.Name;
        DesktopShortcutCheckBox.IsChecked = service.HasDesktopShortcut(app);
        StartMenuShortcutCheckBox.IsChecked = service.HasStartMenuShortcut(app);
        AppIcon.Source = LoadImageUnlocked(app.IconPath);
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        try { await _service.LaunchAsync(_app); }
        catch (Exception ex)
        {
            _logger.Write("Launch from app management failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _service.UpdateShortcuts(
                _app,
                DesktopShortcutCheckBox.IsChecked == true,
                StartMenuShortcutCheckBox.IsChecked == true);
            MessageBox.Show(this, "השינויים נשמרו.", _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logger.Write("App management save failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this,
            $"להסיר את \"{_app.Name}\"?\n\nקובץ ה-HTML המקורי שממנו הותקן היישום לא יימחק.",
            "הסרת יישום", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        try
        {
            _service.Remove(_app);
            Close();
        }
        catch (Exception ex)
        {
            _logger.Write("Remove from app management failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static BitmapImage? LoadImageUnlocked(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }
}
