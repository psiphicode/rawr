namespace Rawr.Infrastructure.Paths;

public sealed class RawrPaths
{
    public RawrPaths(string? rootDirectory = null, Func<string>? localApplicationDataResolver = null, string? installationDirectory = null)
    {
        string root;
        if (rootDirectory is null)
        {
            string localApplicationData = (localApplicationDataResolver
                ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))();
            if (string.IsNullOrWhiteSpace(localApplicationData))
            {
                throw new InvalidOperationException("The local application data folder is unavailable.");
            }

            root = Path.Combine(localApplicationData, "RAWR");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("The RAWR data root cannot be blank.", nameof(rootDirectory));
            }

            root = rootDirectory;
        }

        RootDirectory = Path.GetFullPath(root);
        InstallationDirectory = Path.GetFullPath(installationDirectory ?? AppContext.BaseDirectory);
        CurrentRunDirectory = Path.Combine(InstallationDirectory, "current-run");
        DatabasePath = Path.Combine(RootDirectory, "runs.sqlite");
    }

    public string RootDirectory { get; }
    public string InstallationDirectory { get; }
    public string CurrentRunDirectory { get; }
    public string DatabasePath { get; }
}
