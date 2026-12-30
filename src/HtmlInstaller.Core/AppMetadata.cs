namespace HtmlInstaller.Core;

public sealed class AppMetadata
{
    public int SchemaVersion { get; set; } = 5;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string EngineId { get; set; } = "";
    public string SourceFileName { get; set; } = "";
    public string HtmlPath { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string DesktopShortcutPath { get; set; } = "";
    public string StartMenuShortcutPath { get; set; } = "";
    // Browser edition only: the Chromium browser pinned for this app at
    // install time, so a later default-browser change cannot disconnect
    // the app from its browser-profile data. Empty for Runtime apps and
    // for Browser apps installed before 1.0.1 (pinned on first launch).
    public string BrowserExecutablePath { get; set; } = "";
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
}
