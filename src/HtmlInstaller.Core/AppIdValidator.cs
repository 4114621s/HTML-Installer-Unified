namespace HtmlInstaller.Core;

/// <summary>
/// App ids are generated as GUIDs in "N" format and are used to build
/// file-system and registry paths. Anything else must be rejected before
/// it reaches a path, so a crafted id can never escape the apps folder.
/// </summary>
public static class AppIdValidator
{
    public static bool IsValid(string? id) =>
        !string.IsNullOrWhiteSpace(id) && Guid.TryParseExact(id, "N", out _);

    public static string Require(string? id)
    {
        if (!IsValid(id))
            throw new InvalidOperationException("מזהה היישום אינו תקין.");
        return id!;
    }
}
