using System.Text.Json;

namespace HtmlInstaller.Core;

public sealed class MetadataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly ProductPaths _paths;
    private readonly SimpleLogger _logger;

    public MetadataStore(ProductPaths paths, SimpleLogger logger)
    {
        _paths = paths;
        _logger = logger;
        _paths.EnsureCreated();
    }

    public async Task SaveAsync(AppMetadata app)
    {
        app.UpdatedAt = DateTimeOffset.Now;
        Directory.CreateDirectory(_paths.GetAppFolder(app.Id));
        var json = JsonSerializer.Serialize(app, JsonOptions);
        var target = _paths.GetMetadataPath(app.Id);
        var temp = target + ".tmp";
        await File.WriteAllTextAsync(temp, json);
        File.Move(temp, target, true);
    }

    public void Save(AppMetadata app)
    {
        app.UpdatedAt = DateTimeOffset.Now;
        Directory.CreateDirectory(_paths.GetAppFolder(app.Id));
        var json = JsonSerializer.Serialize(app, JsonOptions);
        var target = _paths.GetMetadataPath(app.Id);
        var temp = target + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, target, true);
    }

    public IReadOnlyList<AppMetadata> LoadAll()
    {
        var result = new List<AppMetadata>();
        if (!Directory.Exists(_paths.AppsRoot)) return result;

        foreach (var file in Directory.EnumerateFiles(_paths.AppsRoot, "metadata.json", SearchOption.AllDirectories))
        {
            try
            {
                var app = JsonSerializer.Deserialize<AppMetadata>(File.ReadAllText(file), JsonOptions);
                if (app is not null && !string.IsNullOrWhiteSpace(app.Id)) result.Add(app);
            }
            catch (Exception ex)
            {
                _logger.Write($"Skipping corrupt metadata: {file}", ex);
            }
        }

        return result.OrderByDescending(x => x.AddedAt).ToList();
    }

    public AppMetadata? Load(string id)
    {
        try
        {
            var path = _paths.GetMetadataPath(id);
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<AppMetadata>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.Write($"Unable to load metadata for {id}", ex);
            return null;
        }
    }

    public void DeleteData(string id)
    {
        var folder = _paths.GetAppFolder(id);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
