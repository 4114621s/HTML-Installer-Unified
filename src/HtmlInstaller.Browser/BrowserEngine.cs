using System.Diagnostics;
using HtmlInstaller.Core;
using HtmlInstaller.Windows;

namespace HtmlInstaller.Browser;

public sealed class BrowserEngine : IAppEngine
{
    public string Id => "Browser";
    public string EnvironmentSummary
    {
        get
        {
            var browser = BrowserLocator.FindPreferred();
            return browser is null ? "מנוע דפדפן לא נמצא" : "מנוע: " + BrowserLocator.FriendlyName(browser);
        }
    }

    public void ValidateEnvironment()
    {
        if (BrowserLocator.FindPreferred() is null)
            throw new InvalidOperationException("לא נמצא דפדפן Chromium (Edge, Chrome, Brave, Opera או Vivaldi) במחשב.");
    }

    public Task LaunchAsync(AppMetadata app, ProductPaths paths, string managerExecutable)
    {
        if (!File.Exists(app.HtmlPath))
            throw new FileNotFoundException("קובץ היישום הפנימי חסר.", app.HtmlPath);
        // The browser pinned for this app at install time wins, so a later
        // default-browser change cannot disconnect the app from its data.
        // HtmlAppService re-pins before launch when the pinned EXE is gone.
        var browser = !string.IsNullOrWhiteSpace(app.BrowserExecutablePath) &&
                      File.Exists(app.BrowserExecutablePath)
            ? app.BrowserExecutablePath
            : BrowserLocator.FindPreferred()
              ?? throw new InvalidOperationException("לא נמצא דפדפן Chromium (Edge, Chrome, Brave, Opera או Vivaldi) במחשב.");

        var psi = new ProcessStartInfo(browser) { UseShellExecute = true };
        psi.ArgumentList.Add($"--app={new Uri(app.HtmlPath).AbsoluteUri}");
        Process.Start(psi);
        return Task.CompletedTask;
    }
}
