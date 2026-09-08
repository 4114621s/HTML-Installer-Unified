using System.Diagnostics;
using HtmlInstaller.Core;
using Microsoft.Web.WebView2.Core;

namespace HtmlInstaller.Runtime;

public sealed class RuntimeEngine : IAppEngine
{
    public string Id => "Runtime";

    public string EnvironmentSummary
    {
        get
        {
            try
            {
                var version = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return string.IsNullOrWhiteSpace(version) ? "WebView2 יותקן אוטומטית בעת הצורך" : "WebView2 מותקן";
            }
            catch
            {
                return "WebView2 יותקן אוטומטית בעת הצורך";
            }
        }
    }

    public void ValidateEnvironment()
    {
        // The Runtime build embeds Microsoft's offline WebView2 installer,
        // so no browser/runtime prerequisite is required from the user.
    }

    public Task LaunchAsync(AppMetadata app, ProductPaths paths, string managerExecutable)
    {
        if (!File.Exists(app.HtmlPath))
            throw new FileNotFoundException("קובץ היישום הפנימי חסר.", app.HtmlPath);
        var psi = new ProcessStartInfo(managerExecutable) { UseShellExecute = true };
        psi.ArgumentList.Add($"--run-app={app.Id}");
        Process.Start(psi);
        return Task.CompletedTask;
    }
}
