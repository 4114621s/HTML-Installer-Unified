using HtmlInstaller.Core;

// Minimal dependency-free test runner: exit code 0 = all passed.
// Run with: dotnet run --project tests/HtmlInstaller.Core.Tests

var failures = 0;
var total = 0;

void Check(bool condition, string name)
{
    total++;
    if (condition)
    {
        Console.WriteLine($"PASS {name}");
    }
    else
    {
        failures++;
        Console.WriteLine($"FAIL {name}");
    }
}

void CheckEqual<T>(T expected, T actual, string name) =>
    Check(EqualityComparer<T>.Default.Equals(expected, actual),
        $"{name} (expected: {expected}, actual: {actual})");

// --- AppIdValidator ---
var validId = Guid.NewGuid().ToString("N");
Check(AppIdValidator.IsValid(validId), "guid N format is valid");
Check(!AppIdValidator.IsValid(Guid.NewGuid().ToString("D")), "guid D format is rejected");
Check(!AppIdValidator.IsValid(@"..\..\evil"), "path traversal id is rejected");
Check(!AppIdValidator.IsValid(""), "empty id is rejected");
Check(!AppIdValidator.IsValid(null), "null id is rejected");
Check(!AppIdValidator.IsValid(validId + "x"), "overlong id is rejected");
try
{
    AppIdValidator.Require(@"..\evil");
    Check(false, "Require throws on invalid id");
}
catch (InvalidOperationException)
{
    Check(true, "Require throws on invalid id");
}

// --- BrowserProgIdClassifier ---
Check(BrowserProgIdClassifier.IsChromiumProgId("MSEdgeHTM"), "Edge ProgId is Chromium");
Check(BrowserProgIdClassifier.IsChromiumProgId("ChromeHTML"), "Chrome ProgId is Chromium");
Check(BrowserProgIdClassifier.IsChromiumProgId("BraveHTML"), "Brave ProgId is Chromium");
Check(BrowserProgIdClassifier.IsChromiumProgId("OperaStable"), "Opera ProgId is Chromium");
Check(BrowserProgIdClassifier.IsChromiumProgId("VivaldiHTM"), "Vivaldi ProgId is Chromium");
Check(!BrowserProgIdClassifier.IsChromiumProgId("FirefoxURL"), "Firefox ProgId is not Chromium");
Check(!BrowserProgIdClassifier.IsChromiumProgId(null), "null ProgId is not Chromium");
Check(!BrowserProgIdClassifier.IsChromiumProgId(""), "empty ProgId is not Chromium");

Check(BrowserProgIdClassifier.IsChromiumExecutable(@"C:\Program Files\Google\Chrome\Application\chrome.exe"),
    "chrome.exe is Chromium");
Check(!BrowserProgIdClassifier.IsChromiumExecutable(@"C:\Program Files\Mozilla Firefox\firefox.exe"),
    "firefox.exe is not Chromium");

CheckEqual(@"C:\Program Files\Google\Chrome\Application\chrome.exe",
    BrowserProgIdClassifier.ParseExecutableFromOpenCommand(
        "\"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe\" -- \"%1\""),
    "quoted open command parses");
CheckEqual(@"C:\Browsers\brave.exe",
    BrowserProgIdClassifier.ParseExecutableFromOpenCommand(@"C:\Browsers\brave.exe -- %1"),
    "unquoted open command parses");
CheckEqual<string?>(null,
    BrowserProgIdClassifier.ParseExecutableFromOpenCommand("notepad \"%1\""),
    "non-exe open command is rejected");
CheckEqual<string?>(null,
    BrowserProgIdClassifier.ParseExecutableFromOpenCommand(null),
    "null open command is rejected");

// --- AppNaming / update detection ---
CheckEqual("יישום HTML", AppNaming.Clean("   "), "blank name falls back");
CheckEqual("שלום", AppNaming.Clean("  שלום  "), "name is trimmed");
Check(AppNaming.NamesEqual("My App", "my app"), "names compare case-insensitively");
Check(!AppNaming.NamesEqual("My App", "My App (2)"), "duplicate suffix is a different name");

var apps = new List<AppMetadata>
{
    new() { Name = "אורח לצדיק" },
    new() { Name = "חונכים" }
};
CheckEqual("אורח לצדיק",
    AppNaming.FindExistingByName(apps, " אורח לצדיק ")?.Name,
    "existing app found by name for update");
Check(AppNaming.FindExistingByName(apps, "אחר") is null,
    "unknown name installs as new");

// --- VersionComparison / downgrade protection ---
Check(VersionComparison.IsNewer("1.0.1.0", "1.0.0.0"), "1.0.1 is newer than 1.0.0");
Check(!VersionComparison.IsNewer("1.0.0.0", "1.0.1.0"), "1.0.0 is not newer than 1.0.1");
Check(VersionComparison.WouldDowngrade("1.0.0.0", "1.0.1.0"), "old EXE would downgrade");
Check(!VersionComparison.WouldDowngrade("1.0.1.0", "1.0.1.0"), "same version is not a downgrade");
Check(!VersionComparison.WouldDowngrade("1.0.1.0", null), "no installed version is not a downgrade");
Check(!VersionComparison.WouldDowngrade("1.0.1.0", "garbage"), "unparsable installed version is not a downgrade");

// --- ProductPaths id validation ---
var paths = new ProductPaths(Products.Browser);
try
{
    paths.GetAppFolder(@"..\..\evil");
    Check(false, "GetAppFolder rejects traversal id");
}
catch (InvalidOperationException)
{
    Check(true, "GetAppFolder rejects traversal id");
}
Check(paths.GetAppFolder(validId).EndsWith(validId, StringComparison.Ordinal),
    "GetAppFolder accepts a valid id");

// --- MetadataStore round-trip and corrupt handling ---
var tempRoot = Path.Combine(Path.GetTempPath(), "html-installer-tests-" + Guid.NewGuid().ToString("N"));
try
{
    // ProductPaths roots under LocalApplicationData; exercise the store
    // through its public API with a real app id, then clean up.
    var logger = new SimpleLogger(paths);
    var store = new MetadataStore(paths, logger);
    var app = new AppMetadata
    {
        Name = "בדיקה",
        EngineId = "Browser",
        BrowserExecutablePath = @"C:\Browsers\chrome.exe"
    };
    store.Save(app);
    var loaded = store.Load(app.Id);
    CheckEqual("בדיקה", loaded?.Name, "metadata round-trips");
    CheckEqual(@"C:\Browsers\chrome.exe", loaded?.BrowserExecutablePath,
        "pinned browser round-trips");
    Check(store.Load(@"..\..\evil") is null, "load rejects traversal id");
    store.DeleteData(app.Id);
    Check(store.Load(app.Id) is null, "deleted metadata is gone");
}
finally
{
    try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
}

Console.WriteLine();
Console.WriteLine(failures == 0
    ? $"All {total} tests passed."
    : $"{failures} of {total} tests FAILED.");
return failures == 0 ? 0 : 1;
