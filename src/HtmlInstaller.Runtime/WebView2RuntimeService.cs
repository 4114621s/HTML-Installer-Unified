using System.Diagnostics;
using System.Reflection;
using HtmlInstaller.Core;
using Microsoft.Web.WebView2.Core;

namespace HtmlInstaller.Runtime;

public sealed class WebView2RuntimeService
{
    private const string EmbeddedInstallerResource = "HtmlInstaller.Runtime.Resources.MicrosoftEdgeWebView2RuntimeInstallerX64.exe";
    private readonly SimpleLogger _logger;

    public WebView2RuntimeService(SimpleLogger logger) => _logger = logger;

    public static bool IsAvailable
    {
        get
        {
            try { return !string.IsNullOrWhiteSpace(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch { return false; }
        }
    }

    public async Task EnsureInstalledAsync()
    {
        if (IsAvailable) return;

        var setup = ExtractEmbeddedInstaller();
        if (setup is null)
            throw new InvalidOperationException(
                "WebView2 אינו מותקן ומתקין ה-Offline אינו מוטמע בקובץ. יש לבנות את גרסת Runtime באמצעות BUILD-ALL.cmd.");

        try
        {
            var psi = new ProcessStartInfo(setup)
            {
                UseShellExecute = true,
                Arguments = "/silent /install"
            };
            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("לא ניתן להפעיל את מתקין WebView2.");
            await process.WaitForExitAsync();

            for (var i = 0; i < 40 && !IsAvailable; i++)
                await Task.Delay(500);

            if (!IsAvailable)
                throw new InvalidOperationException($"WebView2 לא הותקן בהצלחה. קוד יציאה: {process.ExitCode}.");
        }
        finally
        {
            try { File.Delete(setup); } catch { }
        }
    }

    private string? ExtractEmbeddedInstaller()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var source = assembly.GetManifestResourceStream(EmbeddedInstallerResource);
            if (source is null || source.Length < 10_000_000) return null;
            var target = Path.Combine(Path.GetTempPath(), $"HtmlInstaller-WebView2-{Guid.NewGuid():N}.exe");
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            source.CopyTo(output);
            return target;
        }
        catch (Exception ex)
        {
            _logger.Write("Failed to extract embedded WebView2 offline installer.", ex);
            return null;
        }
    }
}
