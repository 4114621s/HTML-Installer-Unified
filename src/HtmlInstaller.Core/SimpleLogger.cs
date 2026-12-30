namespace HtmlInstaller.Core;

public sealed class SimpleLogger
{
    private readonly object _gate = new();
    private readonly ProductPaths _paths;

    public SimpleLogger(ProductPaths paths) => _paths = paths;

    public string LogFile => Path.Combine(_paths.LogsRoot, "app.log");

    public void Write(string message, Exception? ex = null)
    {
        try
        {
            _paths.EnsureCreated();
            var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {message}";
            if (ex is not null) line += Environment.NewLine + ex;
            lock (_gate)
            {
                RotateIfNeeded();
                File.AppendAllText(LogFile, line + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never crash the product.
        }
    }

    // Keep one previous log file so app.log cannot grow without bound.
    private void RotateIfNeeded()
    {
        const long maxBytes = 1024 * 1024;
        try
        {
            var info = new FileInfo(LogFile);
            if (!info.Exists || info.Length < maxBytes) return;
            File.Move(LogFile, LogFile + ".1", true);
        }
        catch
        {
            // Rotation failure must never crash the product.
        }
    }
}
