namespace HtmlInstaller.Core;

public sealed class AppMetadata
{
    public int SchemaVersion { get; set; } = 4;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string EngineId { get; set; } = "";
    public string SourceFileName { get; set; } = "";
    public string HtmlPath { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string DesktopShortcutPath { get; set; } = "";
    public string StartMenuShortcutPath { get; set; } = "";
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
}
