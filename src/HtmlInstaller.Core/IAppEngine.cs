namespace HtmlInstaller.Core;

public interface IAppEngine
{
    string Id { get; }
    string EnvironmentSummary { get; }
    void ValidateEnvironment();
    Task LaunchAsync(AppMetadata app, ProductPaths paths, string managerExecutable);
}
