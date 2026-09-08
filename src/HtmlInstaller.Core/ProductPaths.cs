namespace HtmlInstaller.Core;

public sealed class ProductPaths
{
    public ProductDefinition Product { get; }

    public ProductPaths(ProductDefinition product) => Product = product;

    public string DataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HTML Installer", Product.Id);

    public string AppsRoot => Path.Combine(DataRoot, "apps");
    public string LogsRoot => Path.Combine(DataRoot, "logs");
    public string PreviewRoot => Path.Combine(Path.GetTempPath(), "HTML Installer", Product.Id, "preview");

    public string InstallFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "HTML Installer", Product.Id);

    public string InstalledExePath => Path.Combine(InstallFolder, Product.ExecutableName);

    public string ManagerStartShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        "Programs", "HTML Installer", Product.ProductName + ".lnk");

    public string AppStartMenuFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        "Programs", "HTML Installer", Product.Id, "Apps");

    public string GetAppFolder(string id) => Path.Combine(AppsRoot, id);
    public string GetMetadataPath(string id) => Path.Combine(GetAppFolder(id), "metadata.json");
    public string GetAppContentFolder(string id) => Path.Combine(GetAppFolder(id), "content");
    public string GetAppHtmlPath(string id) => Path.Combine(GetAppContentFolder(id), "app.html");
    public string GetUserDataFolder(string id) => Path.Combine(GetAppFolder(id), "userdata");

    public void EnsureCreated()
    {
        Directory.CreateDirectory(AppsRoot);
        Directory.CreateDirectory(LogsRoot);
    }
}
