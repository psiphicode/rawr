using System.Security.Cryptography;
using System.Text.Json;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Tomlyn;

namespace Rawr.Infrastructure.Preparation;

public sealed class RunPreparationService : IRunPreparationService
{
    private const string StaticFolder = "static-mod-files-tarnished-edition-1.17.2";
    private readonly RawrPaths _paths;
    private readonly IRunRepository _repository;
    private readonly IRegulationWriter _writer;
    private readonly IChallengeItemCatalog _catalog;
    private readonly IStartingWeaponCatalog _weapons;
    private readonly string _sourceDirectory;
    internal static IReadOnlyList<string> RequiredStaticFiles { get; } = ReadRequiredStaticFiles();

    private static IReadOnlyList<string> ReadRequiredStaticFiles()
    {
        using var stream = typeof(RunPreparationService).Assembly.GetManifestResourceStream("Rawr.RequiredStaticFiles.json")!;
        return Array.AsReadOnly(JsonSerializer.Deserialize<string[]>(stream)!);
    }

    public RunPreparationService(RawrPaths paths, IRunRepository repository, IRegulationWriter writer,
        IChallengeItemCatalog catalog, IStartingWeaponCatalog weapons)
        : this(paths, repository, writer, catalog, weapons, Path.Combine(AppContext.BaseDirectory, "Resources")) { }

    internal RunPreparationService(RawrPaths paths, IRunRepository repository, IRegulationWriter writer,
        IChallengeItemCatalog catalog, IStartingWeaponCatalog weapons, string bundledResourcesDirectory)
    {
        _paths = paths; _repository = repository; _writer = writer; _catalog = catalog; _weapons = weapons;
        _sourceDirectory = Path.GetFullPath(bundledResourcesDirectory);
    }

    public string GetProfilePath(RunId runId) => Path.Combine(_paths.CurrentRunDirectory, "launch.me3");

    public void EnsureCurrentRun(RunId runId, long expectedVersion)
    {
        string metadata = Path.Combine(_paths.CurrentRunDirectory, "run.json");
        try
        {
            if (File.Exists(metadata) && CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(metadata)).Id == runId) return;
        }
        catch (ArgumentException) { /* Rebuild damaged generated metadata from the saved run. */ }
        Prepare(runId, expectedVersion);
    }

    public void Prepare(RunId runId, long expectedVersion)
    {
        Directory.CreateDirectory(_paths.RootDirectory);
        using var preparationLock = new FileStream(Path.Combine(_paths.RootDirectory, "preparation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (RunLaunchService.IsGameRunning()) throw new InvalidOperationException("Close Elden Ring before preparing mod files.");
        var run = _repository.Get(runId);
        if (run.Version != expectedVersion || run.Lifecycle != RunLifecycle.Active)
            throw new RunConflictException("The displayed run changed. Refresh before preparing.");
        if (run.VictoryCondition is null) throw new InvalidOperationException("Choose a victory condition before preparing.");
        if (!_catalog.Items.Any(x => x.Key == run.Item.Key && x.Kind == run.Item.Kind))
            throw new InvalidOperationException("This saved development selection is not in the production catalog.");
        if (run.StartingWeapon is { } weapon && !_weapons.GetCompatibleWeapons(run.Item).Contains(weapon))
            throw new InvalidOperationException("The starting weapon is not compatible with this ash.");
        string source = _sourceDirectory;
        string destination = Path.GetDirectoryName(GetProfilePath(run.Id))!;
        if (Path.GetFullPath(destination).StartsWith(Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Prepared output must be outside the source Resources folder.");
        // A previous process may have stopped after staging. The exclusive file lock proves no preparation is still writing.
        if (run.BuildState == RunBuildState.Staging) run = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Failed);
        bool alreadyReady = run.BuildState == RunBuildState.Ready;
        if (!alreadyReady) run = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
        string staging = destination + ".staging";
        string previous = destination + ".previous";
        try
        {
            DeleteOutputDirectory(staging);
            Directory.CreateDirectory(staging);
            string mod = Path.Combine(staging, "mod");
            Directory.CreateDirectory(mod);
            string baseline = Path.Combine(source, StaticFolder, "regulation.bin");
            foreach (string relative in RequiredStaticFiles)
                if (!File.Exists(Path.Combine(source, StaticFolder, relative)))
                    throw new InvalidOperationException($"A required mod file is missing: {relative}.");
            _writer.Write(baseline, Path.Combine(mod, "regulation.bin"), run);
            foreach (string directory in new[] { "chr", "event", "map", "msg", "param", "script" })
            {
                string loose = Path.Combine(source, StaticFolder, directory);
                if (Directory.Exists(loose)) CopyTree(loose, Path.Combine(mod, directory), runtimeOnly: true);
            }
            var dist = Directory.CreateDirectory(Path.Combine(staging, "dist"));
            File.Copy(Path.Combine(source, "dist", "MenuInputDelayFix.dll"), Path.Combine(dist.FullName, "MenuInputDelayFix.dll"));
            string overlay = Path.Combine(staging, "overlay");
            CopyTree(Path.Combine(source, "overlay"), overlay, runtimeOnly: false);
            if (!File.Exists(Path.Combine(overlay, "er_overlay.dll"))) throw new InvalidOperationException("The overlay DLL is missing.");
            string configPath = Path.Combine(overlay, "overlay_config.toml");
            string bossFile = Path.Combine(overlay, "data", "engus", OverlayConfiguration.BossFile(run.VictoryCondition!.Value));
            var completed = _repository.GetDrawState().CompletedItemKeys.ToHashSet();
            int position = _catalog.Items.Count(item => completed.Contains(item.Key)) + 1;
            string weaponCounter = $"{position}/{_catalog.Items.Count}";
            File.WriteAllText(Path.Combine(staging, OverlayConfiguration.SelectionFile), $"{weaponCounter} {run.Item.DisplayName}");
            var overlaySettings = OverlaySettingsService.CreateForRun(_paths, File.ReadAllText(configPath), run, File.ReadAllText(bossFile), weaponCounter);
            File.WriteAllText(configPath, overlaySettings.Configuration);
            if (overlaySettings.Lines is not null)
                File.WriteAllText(Path.Combine(staging, "overlay-layout.json"), JsonSerializer.Serialize(overlaySettings.Lines));
            string profile = "profileVersion = \"v1\"\n[[supports]]\ngame = \"eldenring\"\n[[packages]]\nid = \"rawr-run\"\npath = \"mod\"\n[[natives]]\npath = \"overlay/er_overlay.dll\"\n[[natives]]\npath = \"dist/MenuInputDelayFix.dll\"\n";
            _ = TomlSerializer.Deserialize<Tomlyn.Model.TomlTable>(profile);
            File.WriteAllText(Path.Combine(staging, "launch.me3"), profile);
            File.WriteAllText(Path.Combine(staging, "run.json"), CanonicalJson.SerializeRunSnapshot(run));
            var hashes = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories).ToDictionary(path => Path.GetRelativePath(staging, path), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
            File.WriteAllText(Path.Combine(staging, "manifest.json"), JsonSerializer.Serialize(hashes));
            DeleteOutputDirectory(previous);
            if (Directory.Exists(destination)) { EnsureNoLinks(destination); Directory.Move(destination, previous); }
            try { Directory.Move(staging, destination); }
            catch { if (Directory.Exists(previous)) Directory.Move(previous, destination); throw; }
            if (!alreadyReady) _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Ready);
        }
        catch (Exception exception)
        {
            if (!alreadyReady) _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Failed);
            throw new InvalidOperationException("Preparation did not complete: " + exception.Message, exception);
        }
        finally { DeleteOutputDirectory(staging); }
        DeleteOutputDirectory(previous);
        RemoveLegacyOutputs();
    }

    private void DeleteOutputDirectory(string path)
    {
        string absolute = Path.GetFullPath(path);
        if (absolute != _paths.CurrentRunDirectory + ".staging" && absolute != _paths.CurrentRunDirectory + ".previous")
            throw new InvalidOperationException("Cleanup must stay inside the current run workspace.");
        if (!Directory.Exists(absolute)) return;
        EnsureNoLinks(absolute);
        Directory.Delete(absolute, recursive: true);
    }

    private static void EnsureNoLinks(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Generated mod folders cannot contain links.");
        if (!Directory.Exists(path)) return;
        foreach (string child in Directory.EnumerateFileSystemEntries(path)) EnsureNoLinks(child);
    }

    private void RemoveLegacyOutputs()
    {
        string legacy = Path.GetFullPath(Path.Combine(_paths.RootDirectory, "prepared"));
        if (!Directory.Exists(legacy)) return;
        if ((File.GetAttributes(legacy) & FileAttributes.ReparsePoint) != 0) return;
        foreach (string directory in Directory.EnumerateDirectories(legacy))
        {
            string absolute = Path.GetFullPath(directory);
            if (Path.GetDirectoryName(absolute) != legacy || !Guid.TryParse(Path.GetFileName(absolute), out var id)) continue;
            try
            {
                EnsureNoLinks(absolute);
                string metadata = Path.Combine(absolute, "run.json");
                if (!File.Exists(metadata) || CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(metadata)).Id.Value != id) continue;
                RunLaunchService.ValidatePreparedFiles(Path.Combine(absolute, "launch.me3"));
                var manifest = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(absolute,"manifest.json")))!;
                if (Directory.GetFiles(absolute,"*",SearchOption.AllDirectories).Length != manifest.Count + 1) continue;
                Directory.Delete(absolute, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or JsonException or InvalidOperationException) { }
        }
    }

    private static void CopyTree(string source, string destination, bool runtimeOnly)
    {
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Mod source folders cannot contain links.");
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Mod source files cannot be links.");
            if (runtimeOnly && !file.EndsWith(".dcx", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
        foreach (string directory in Directory.EnumerateDirectories(source)) CopyTree(directory, Path.Combine(destination, Path.GetFileName(directory)), runtimeOnly);
    }
}
