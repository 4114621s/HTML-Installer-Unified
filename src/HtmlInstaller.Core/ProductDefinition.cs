namespace HtmlInstaller.Core;

public sealed record ProductDefinition(
    string Id,
    string ProductName,
    string ExecutableName,
    string Description,
    string EngineLabel)
{
    public string RegistryId => $"HtmlInstaller.{Id}";
}

public static class ProductInfo
{
    public const string Version = "1.0.1";
    public const string Publisher = "HTML Installer";
}

public static class Products
{
    public static ProductDefinition Browser { get; } = new(
        "Browser",
        "מתקין HTML — Browser",
        "HTML-Installer-Browser.exe",
        "פותח את ה-HTML כחלון אפליקציה באמצעות Edge או Chrome.",
        "Browser");

    public static ProductDefinition Runtime { get; } = new(
        "Runtime",
        "מתקין HTML — Runtime",
        "HTML-Installer-Runtime.exe",
        "פותח את ה-HTML בחלון Windows עצמאי באמצעות WebView2.",
        "WebView2 Runtime");
}
