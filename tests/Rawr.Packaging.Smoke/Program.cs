using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Desktop.Bootstrap;
using Rawr.Infrastructure.Paths;

// The release script publishes this executable with the production single-file profile,
// supplies the release resources, and launches it with an isolated Windows PATH.
var paths = new RawrPaths(Path.Combine(AppContext.BaseDirectory, "smoke-data"));
using var host = ServiceRegistration.CreateHost(paths);
ServiceRegistration.InitializeStorage(host);
var coordinator = host.Services.GetRequiredService<RunCoordinator>();
var repository = host.Services.GetRequiredService<IRunRepository>();
var preparation = host.Services.GetRequiredService<IRunPreparationService>();
var preview = coordinator.Preview(new DrawRequest(PoolMode.SorceriesOnly));
var run = coordinator.Confirm(preview.WithVictoryCondition(VictoryCondition.TwoGods));
preparation.Prepare(run.Id, run.Version);
if (repository.Get(run.Id).BuildState != RunBuildState.Ready)
    throw new InvalidOperationException("Packaged preparation did not mark the run ready.");
foreach (string relative in new[] { "launch.me3", "mod/regulation.bin", "dist/MenuInputDelayFix.dll", "overlay/er_overlay.dll", "overlay/overlay_config.toml" })
    if (!File.Exists(Path.Combine(paths.CurrentRunDirectory, relative)))
        throw new InvalidOperationException($"Packaged preparation did not create {relative}.");
var profile = Tomlyn.TomlSerializer.Deserialize<Tomlyn.Model.TomlTable>(
    File.ReadAllText(Path.Combine(paths.CurrentRunDirectory, "launch.me3")))!;
if (!((Tomlyn.Model.TomlTableArray)profile["natives"]!).Any(native => Equals(native["path"], "dist/MenuInputDelayFix.dll")))
    throw new InvalidOperationException("The prepared launch profile is missing MenuInputDelayFix.");
var hashes = JsonSerializer.Deserialize<Dictionary<string, string>>(
    File.ReadAllText(Path.Combine(paths.CurrentRunDirectory, "manifest.json")))!;
foreach (var (relative, expected) in hashes)
    if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(paths.CurrentRunDirectory, relative)))) != expected)
        throw new InvalidOperationException($"Prepared file hash differs: {relative}.");
Console.WriteLine("Packaged preparation, regulation read-back, and manifest verification passed with a clean Windows PATH.");
