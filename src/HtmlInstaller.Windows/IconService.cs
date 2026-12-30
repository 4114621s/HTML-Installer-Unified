using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HtmlInstaller.Core;

namespace HtmlInstaller.Windows;

public sealed class IconService
{
    private static readonly int[] Sizes = [16, 24, 32, 48, 64, 128, 256];
    private readonly ProductPaths _paths;
    private readonly SimpleLogger _logger;

    public IconService(ProductPaths paths, SimpleLogger logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public string CreateIcon(string sourceHtmlPath, IReadOnlyList<string> hrefs, string appFolder)
    {
        Directory.CreateDirectory(appFolder);
        var icoPath = Path.Combine(appFolder, "icon.ico");
        BitmapSource? source = null;

        foreach (var href in hrefs)
        {
            try
            {
                var bytes = ResolveIconBytes(sourceHtmlPath, href);
                if (bytes is null) continue;
                source = TryDecodeBitmap(bytes);
                if (source is not null) break;
            }
            catch (Exception ex)
            {
                _logger.Write($"Unable to use icon candidate: {href}", ex);
            }
        }

        source ??= CreateDefaultBitmap();
        var pngs = Sizes.Select(size => EncodePng(Resize(source, size))).ToArray();
        WriteIco(icoPath, pngs, Sizes);
        return icoPath;
    }

    public string CreatePreviewIcon(string sourceHtmlPath, IReadOnlyList<string> hrefs)
    {
        Directory.CreateDirectory(_paths.PreviewRoot);
        CleanupStalePreviews();
        var folder = Path.Combine(_paths.PreviewRoot, Guid.NewGuid().ToString("N"));
        return CreateIcon(sourceHtmlPath, hrefs, folder);
    }

    /// <summary>Deletes the preview folder that contains a preview icon.</summary>
    public void DeletePreviewIcon(string? previewIconPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(previewIconPath)) return;
            var folder = Path.GetDirectoryName(Path.GetFullPath(previewIconPath));
            var root = Path.GetFullPath(_paths.PreviewRoot);
            if (folder is not null &&
                folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
        catch (Exception ex)
        {
            _logger.Write("Unable to delete preview icon folder", ex);
        }
    }

    /// <summary>Removes preview folders older than a day (leaked by older versions or crashes).</summary>
    public void CleanupStalePreviews()
    {
        try
        {
            if (!Directory.Exists(_paths.PreviewRoot)) return;
            var cutoff = DateTime.UtcNow.AddDays(-1);
            foreach (var folder in Directory.EnumerateDirectories(_paths.PreviewRoot))
            {
                try
                {
                    if (Directory.GetLastWriteTimeUtc(folder) < cutoff)
                        Directory.Delete(folder, true);
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _logger.Write("Unable to clean stale preview folders", ex);
        }
    }

    private static byte[]? ResolveIconBytes(string htmlPath, string href)
    {
        if (string.IsNullOrWhiteSpace(href)) return null;
        if (href.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return DecodeDataUri(href);
        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;

        string path;
        if (Uri.TryCreate(href, UriKind.Absolute, out var absolute) && absolute.IsFile)
            path = absolute.LocalPath;
        else
        {
            var clean = href.Split('?', '#')[0].Replace('/', Path.DirectorySeparatorChar);
            path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(htmlPath)!, Uri.UnescapeDataString(clean)));
        }
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private static byte[]? DecodeDataUri(string uri)
    {
        var comma = uri.IndexOf(',');
        if (comma < 0) return null;
        var header = uri[5..comma];
        var payload = uri[(comma + 1)..];
        if (header.Split(';').Any(x => x.Equals("base64", StringComparison.OrdinalIgnoreCase)))
        {
            payload = Regex.Replace(payload, @"\s+", "");
            return Convert.FromBase64String(payload);
        }
        return Encoding.UTF8.GetBytes(Uri.UnescapeDataString(payload));
    }

    private static BitmapSource? TryDecodeBitmap(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch
        {
            // SVG/WebP or unsupported formats intentionally fall back to the product icon.
            return null;
        }
    }

    private static BitmapSource CreateDefaultBitmap()
    {
        const int size = 256;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(67, 48, 31)), null, new Rect(0, 0, size, size), 48, 48);
            var text = new FormattedText("H", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"), 145, Brushes.White, 1.0);
            dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2 - 7));
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource Resize(BitmapSource source, int size)
    {
        var scale = Math.Min((double)size / Math.Max(1, source.PixelWidth), (double)size / Math.Max(1, source.PixelHeight));
        var width = Math.Max(1, source.PixelWidth * scale);
        var height = Math.Max(1, source.PixelHeight * scale);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawImage(source, new Rect((size - width) / 2, (size - height) / 2, width, height));
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private static byte[] EncodePng(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    private static void WriteIco(string path, byte[][] pngs, int[] sizes)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write((ushort)0);
        bw.Write((ushort)1);
        bw.Write((ushort)pngs.Length);
        var offset = 6 + 16 * pngs.Length;
        for (var i = 0; i < pngs.Length; i++)
        {
            var s = sizes[i];
            bw.Write((byte)(s >= 256 ? 0 : s));
            bw.Write((byte)(s >= 256 ? 0 : s));
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((ushort)1);
            bw.Write((ushort)32);
            bw.Write(pngs[i].Length);
            bw.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var png in pngs) bw.Write(png);
    }
}
