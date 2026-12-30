using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HtmlInstaller.Core;
using HtmlInstaller.Windows;

namespace HtmlInstaller.UI;

public partial class MainWindow : Window
{
    private readonly ProductDefinition _product;
    private readonly HtmlAppService _service;
    private readonly IAppEngine _engine;
    private readonly SimpleLogger _logger;
    private readonly string? _focusAppId;
    private string? _selectedHtml;
    private string? _previewIconPath;
    private IReadOnlyList<AppMetadata> _apps = [];

    public MainWindow(
        ProductDefinition product,
        HtmlAppService service,
        IAppEngine engine,
        SimpleLogger logger,
        string? focusAppId = null)
    {
        _product = product;
        _service = service;
        _engine = engine;
        _logger = logger;
        _focusAppId = focusAppId;
        InitializeComponent();
        Title = product.ProductName;
        ProductDescriptionText.Text = product.Description;
        EngineStatusText.Text = engine.EnvironmentSummary;
        FooterText.Text = $"{product.ProductName} · גרסה {ProductInfo.Version}";
        _service.CleanupStalePreviews();
        RefreshApps();
        if (!string.IsNullOrWhiteSpace(_focusAppId))
        {
            Tabs.SelectedItem = MyAppsTab;
            FocusApp(_focusAppId);
        }
    }

    private void ChooseFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "בחר קובץ HTML",
            Filter = "HTML files (*.html;*.htm)|*.html;*.htm",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true) SelectHtml(dialog.FileName);
    }

    private void SelectHtml(string path)
    {
        try
        {
            var inspection = _service.Inspect(path);
            _selectedHtml = path;
            SelectedFileText.Text = path;
            AppNameBox.Text = inspection.SuggestedName;
            PreviewCard.Visibility = Visibility.Visible;
            InstallButton.IsEnabled = inspection.LocalDependencies.Count == 0;

            if (inspection.LocalDependencies.Count > 0)
            {
                DependencyWarning.Visibility = Visibility.Visible;
                DependencyWarningText.Text = "הקובץ תלוי בקבצים מקומיים נוספים ולכן לא ניתן להתקין אותו כקובץ יחיד. יש לייצא HTML עצמאי.";
            }
            else
            {
                DependencyWarning.Visibility = Visibility.Collapsed;
            }

            PreviewIcon.Source = null;
            _service.DeletePreviewIcon(_previewIconPath);
            _previewIconPath = null;
            try
            {
                _previewIconPath = _service.CreatePreviewIcon(path);
                PreviewIcon.Source = LoadImageUnlocked(_previewIconPath);
            }
            catch (Exception ex)
            {
                _logger.Write("Preview icon generation failed", ex);
            }
        }
        catch (Exception ex)
        {
            _selectedHtml = null;
            PreviewCard.Visibility = Visibility.Collapsed;
            _logger.Write("HTML inspection failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedHtml is null) return;
        try
        {
            // Same name in this edition: update the existing app instead of
            // silently creating a duplicate, unless the user asks for a copy.
            var existing = _service.FindExistingByName(AppNameBox.Text);
            AppMetadata? updateTarget = null;
            if (existing is not null)
            {
                var choice = MessageBox.Show(this,
                    $"כבר קיים יישום בשם \"{existing.Name}\".\n\n" +
                    "כן — עדכן יישום קיים (הנתונים והקיצורים יישמרו)\n" +
                    "לא — התקן כחדש (עותק נוסף)\n" +
                    "ביטול — לא להתקין",
                    _product.ProductName, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes) updateTarget = existing;
            }

            SetBusy(true);
            var app = updateTarget is not null
                ? await _service.UpdateAsync(
                    _selectedHtml,
                    updateTarget,
                    DesktopShortcutCheckBox.IsChecked == true,
                    StartMenuShortcutCheckBox.IsChecked == true)
                : await _service.InstallAsync(
                    _selectedHtml,
                    AppNameBox.Text,
                    DesktopShortcutCheckBox.IsChecked == true,
                    StartMenuShortcutCheckBox.IsChecked == true);
            var verb = updateTarget is not null ? "עודכן" : "הותקן";
            ResetForm();
            RefreshApps();
            Tabs.SelectedItem = MyAppsTab;
            FocusApp(app.Id);
            var answer = MessageBox.Show(this,
                $"\"{app.Name}\" {verb} בהצלחה.\n\nהיישום מופיע גם ברשימת האפליקציות המותקנות של Windows.\n\nלפתוח עכשיו?",
                _product.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer == MessageBoxResult.Yes) await _service.LaunchAsync(app);
        }
        catch (Exception ex)
        {
            _logger.Write("Install failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { SetBusy(false); }
    }

    private async void OpenApp_Click(object sender, RoutedEventArgs e)
    {
        var app = FindApp(sender);
        if (app is null) return;
        try { await _service.LaunchAsync(app); }
        catch (Exception ex)
        {
            _logger.Write("Launch failed", ex);
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ManageApp_Click(object sender, RoutedEventArgs e)
    {
        var app = FindApp(sender);
        if (app is null) return;
        var window = new AppManagementWindow(_product, _service, _logger, app)
        {
            Owner = this
        };
        window.Closed += (_, _) => RefreshApps();
        window.ShowDialog();
    }

    private void RemoveApp_Click(object sender, RoutedEventArgs e)
    {
        var app = FindApp(sender);
        if (app is null) return;
        if (MessageBox.Show(this,
            $"להסיר את \"{app.Name}\"?\n\nקובץ ה-HTML המקורי לא יימחק.",
            "הסרת יישום", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            // The list uses in-memory bitmaps, so the manager itself no longer locks icon.ico.
            AppsList.ItemsSource = null;
            _service.Remove(app);
            RefreshApps();
        }
        catch (Exception ex)
        {
            _logger.Write("Remove failed", ex);
            RefreshApps();
            MessageBox.Show(this, ex.Message, _product.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private AppMetadata? FindApp(object sender)
    {
        if (sender is not Button button || button.Tag is not string id) return null;
        return _apps.FirstOrDefault(x => x.Id == id);
    }

    private void RefreshApps()
    {
        _apps = _service.GetAll();
        var items = _apps.Select(app => new AppListItem
        {
            Id = app.Id,
            Name = app.Name,
            SourceFileName = app.SourceFileName,
            IconSource = LoadImageUnlocked(app.IconPath)
        }).ToList();
        AppsList.ItemsSource = items;
        AppsList.Visibility = _apps.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyAppsText.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppsCountText.Text = _apps.Count == 0 ? "אין יישומים" : $"{_apps.Count} יישומים";
    }

    private void FocusApp(string id)
    {
        if (AppsList.ItemsSource is not IEnumerable<AppListItem> items) return;
        var item = items.FirstOrDefault(x => x.Id == id);
        if (item is null) return;
        AppsList.SelectedItem = item;
        AppsList.ScrollIntoView(item);
    }

    private static ImageSource? LoadImageUnlocked(string? path)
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

    private void ResetForm()
    {
        _selectedHtml = null;
        _service.DeletePreviewIcon(_previewIconPath);
        _previewIconPath = null;
        SelectedFileText.Text = "לא נבחר קובץ";
        AppNameBox.Text = "";
        PreviewIcon.Source = null;
        PreviewCard.Visibility = Visibility.Collapsed;
        DependencyWarning.Visibility = Visibility.Collapsed;
        DesktopShortcutCheckBox.IsChecked = true;
        StartMenuShortcutCheckBox.IsChecked = true;
        InstallButton.IsEnabled = true;
    }

    private void SetBusy(bool busy)
    {
        ChooseFileButton.IsEnabled = !busy;
        InstallButton.IsEnabled = !busy && _selectedHtml is not null && DependencyWarning.Visibility != Visibility.Visible;
        Cursor = busy ? System.Windows.Input.Cursors.Wait : null;
    }

    protected override void OnClosed(EventArgs e)
    {
        _service.DeletePreviewIcon(_previewIconPath);
        _previewIconPath = null;
        base.OnClosed(e);
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReferenceEquals(e.Source, Tabs) && Tabs.SelectedItem == MyAppsTab) RefreshApps();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1)
        {
            var ext = Path.GetExtension(files[0]);
            if (ext.Equals(".html", StringComparison.OrdinalIgnoreCase) || ext.Equals(".htm", StringComparison.OrdinalIgnoreCase))
                e.Effects = DragDropEffects.Copy;
        }
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length != 1) return;
        SelectHtml(files[0]);
        Tabs.SelectedItem = NewAppTab;
    }

    private sealed class AppListItem
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string SourceFileName { get; init; } = "";
        public ImageSource? IconSource { get; init; }
    }
}
