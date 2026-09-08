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
            var browser = BrowserLocator.Find();
            return browser is null ? "מנוע דפדפן לא נמצא" : "מנוע: " + BrowserLocator.FriendlyName(browser);
        }
    }

    public void ValidateEnvironment()
    {
        if (BrowserLocator.Find() is null)
            throw new InvalidOperationException("לא נמצא Microsoft Edge או Google Chrome במחשב.");
    }

    public Task LaunchAsync(AppMetadata app, ProductPaths paths, string managerExecutable)
    {
        if (!File.Exists(app.HtmlPath))
            throw new FileNotFoundException("קובץ היישום הפנימי חסר.", app.HtmlPath);
        var browser = BrowserLocator.Find()
            ?? throw new InvalidOperationException("לא נמצא Microsoft Edge או Google Chrome במחשב.");

        var psi = new ProcessStartInfo(browser) { UseShellExecute = true };
        psi.ArgumentList.Add($"--app={new Uri(app.HtmlPath).AbsoluteUri}");
        Process.Start(psi);
        return Task.CompletedTask;
    }
}
