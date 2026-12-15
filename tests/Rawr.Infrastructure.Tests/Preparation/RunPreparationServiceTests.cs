using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Catalogs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Rawr.Infrastructure.Preparation;
using Xunit;

namespace Rawr.Infrastructure.Tests.Preparation;

public sealed class RunPreparationServiceTests
{
    [LocalRegulationTheory]
    [InlineData(VictoryCondition.AllRemembrances, 25)]
    [InlineData(VictoryCondition.FourGods, 20)]
    public void Real_resources_produce_a_complete_profile(VictoryCondition condition, int bossCount)
    {
        string root = Path.Combine(Path.GetTempPath(), "rawr-full-preparation-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(root);
            var paths = new RawrPaths(root, installationDirectory: Path.Combine(root,"install"));
            var repository = new SqliteRunRepository(new RawrDatabase(paths.DatabasePath));
            var catalog = new ProductionChallengeItemCatalog();
            var coordinator = new RunCoordinator(repository, new ChallengeItemRandomizer(catalog), new TestSeed(), new TestClock());
            var preview = coordinator.Preview(new DrawRequest(PoolMode.SorceriesOnly));
            var run = coordinator.Confirm(preview.WithVictoryCondition(condition));
            var service = new RunPreparationService(paths, repository, new Rawr.ModBuilder.RegulationWriter(), catalog, new StartingWeaponCatalog(),
                Path.GetDirectoryName(Path.GetDirectoryName(Environment.GetEnvironmentVariable("RAWR_TEST_REGULATION_BASELINE")))!);
            service.Prepare(run.Id, run.Version);
            Assert.Equal(RunBuildState.Ready, repository.Get(run.Id).BuildState);
            string output = Path.GetDirectoryName(service.GetProfilePath(run.Id))!;
            Assert.True(File.Exists(Path.Combine(output, "mod", "regulation.bin")));
            Assert.True(File.Exists(Path.Combine(output, "mod", "chr", "c4604.chrbnd.dcx")));
            Assert.True(File.Exists(Path.Combine(output, "overlay", "er_overlay.dll")));
            var config = Tomlyn.TomlSerializer.Deserialize<Tomlyn.Model.TomlTable>(File.ReadAllText(Path.Combine(output,"overlay","overlay_config.toml")))!;
            var flags = (Tomlyn.Model.TomlArray)((Tomlyn.Model.TomlTable)config["victory"]!)["boss_ids"]!;
            Assert.Equal(bossCount, flags.Count);
            Assert.False(Directory.Exists(Path.Combine(output,"mod",".smithbox")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void Failure_keeps_run_unprepared_and_retry_publishes_both_files()
    {
        string root = Path.Combine(Path.GetTempPath(), "rawr-preparation-" + Guid.NewGuid());
        try
        {
            string source = Path.Combine(root, "source");
            Directory.CreateDirectory(Path.Combine(source, "static-mod-files-tarnished-edition-1.17.2"));
            Directory.CreateDirectory(Path.Combine(source, "overlay", "data", "engus"));
            File.WriteAllText(Path.Combine(source, "static-mod-files-tarnished-edition-1.17.2", "regulation.bin"), "baseline");
            foreach (string relative in RunPreparationService.RequiredStaticFiles)
            {
                string file = Path.Combine(source, "static-mod-files-tarnished-edition-1.17.2", relative);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "fixture runtime file");
            }
            Directory.CreateDirectory(Path.Combine(source, "dist"));
            File.WriteAllText(Path.Combine(source, "dist", "MenuInputDelayFix.dll"), "test dll");
            File.WriteAllText(Path.Combine(source, "overlay", "er_overlay.dll"), "test dll");
            File.WriteAllText(Path.Combine(source, "overlay", "overlay_config.toml"), "[overlay]\ndisplay_text=\"IGT: {igt}\"");
            File.WriteAllText(Path.Combine(source, "overlay", "data", "engus", "two_gods_bosses.json"), "[{\"bosses\":[{\"flag_id\":19000800},{\"flag_id\":20010800}]}]");
            string fourGodsFile = Path.Combine("overlay", "data", "engus", "four_gods_bosses.json");
            const string fourGodsList = """[{"bosses":[{"flag_id":19000800},{"flag_id":20010800},{"flag_id":15000800},{"flag_id":2054390800}]}]""";
            File.WriteAllText(Path.Combine(source, fourGodsFile), fourGodsList);
            var paths = new RawrPaths(Path.Combine(root,"app"), installationDirectory: Path.Combine(root,"install"));
            string defaultsTemplate = Path.Combine(paths.InstallationDirectory, "Resources", "overlay", "overlay_config.toml");
            Directory.CreateDirectory(Path.GetDirectoryName(defaultsTemplate)!);
            File.Copy(Path.Combine(source, "overlay", "overlay_config.toml"), defaultsTemplate);
            Directory.CreateDirectory(paths.RootDirectory);
            var repository = new SqliteRunRepository(new RawrDatabase(paths.DatabasePath));
            var catalog = new ProductionChallengeItemCatalog();
            var coordinator = new RunCoordinator(repository, new ChallengeItemRandomizer(catalog), new TestSeed(), new TestClock());
            var run = coordinator.Confirm(coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));
            var writer = new TestWriter();
            var service = new RunPreparationService(paths, repository, writer, catalog, new StartingWeaponCatalog(), source);
            var overlays = new OverlaySettingsService(paths, repository);
            var defaults = overlays.LoadDefaults();
            defaults.Fields.Single(x => x.Key == "closed_width").Value = "321";
            defaults.Lines.Single(x => x.Text == "IGT: {igt}").Enabled = false;
            overlays.SaveDefaults(defaults);
            // Obsolete folder settings, including corrupt ones, never override bundled resources.
            File.WriteAllText(Path.Combine(paths.RootDirectory,"preparation-source.json"), "truncated {");
            Assert.Throws<InvalidOperationException>(() => service.Prepare(run.Id, run.Version));
            Assert.Equal(RunBuildState.Pending, repository.Get(run.Id).BuildState);
            run = coordinator.UpdateVictoryCondition(run.Id, run.Version, VictoryCondition.TwoGods);
            Assert.Throws<InvalidOperationException>(() => service.Prepare(run.Id, run.Version));
            var failed = repository.Get(run.Id);
            Assert.Equal(RunBuildState.Failed, failed.BuildState);
            Assert.False(File.Exists(service.GetProfilePath(failed.Id)));
            writer.Fail = false;
            File.WriteAllText(Path.Combine(source,"overlay","overlay_config.toml"), "invalid = [");
            Assert.Throws<InvalidOperationException>(() => service.Prepare(run.Id, failed.Version));
            failed = repository.Get(run.Id);
            Assert.Equal(RunBuildState.Failed, failed.BuildState);
            Assert.False(File.Exists(service.GetProfilePath(failed.Id)));
            File.WriteAllText(Path.Combine(source,"overlay","overlay_config.toml"), "[overlay]\ndisplay_text=\"IGT: {igt}\"");
            string requiredEvent = Path.Combine(source,"static-mod-files-tarnished-edition-1.17.2","event","common.emevd.dcx");
            File.Delete(requiredEvent);
            Assert.Throws<InvalidOperationException>(() => service.Prepare(run.Id, failed.Version));
            failed = repository.Get(run.Id);
            Assert.Equal(RunBuildState.Failed, failed.BuildState);
            Assert.False(File.Exists(service.GetProfilePath(failed.Id)));
            File.WriteAllText(requiredEvent,"fixture runtime file");
            service.Prepare(run.Id, failed.Version);
            var ready = repository.Get(run.Id);
            Assert.Equal(Path.Combine(root,"install","current-run","launch.me3"), service.GetProfilePath(ready.Id));
            var savedVersion = ready.Version;
            service.EnsureCurrentRun(ready.Id, ready.Version);
            Assert.Equal(savedVersion, repository.Get(ready.Id).Version);

            Assert.Equal(RunBuildState.Ready, ready.BuildState);
            Assert.Equal("321", overlays.Load().Fields.Single(x => x.Key == "closed_width").Value);
            Assert.False(overlays.Load().Lines.Single(x => x.Text == "IGT: {igt}").Enabled);
            Assert.True(File.Exists(service.GetProfilePath(ready.Id)));
            Assert.Equal("baseline", File.ReadAllText(Path.Combine(source,"static-mod-files-tarnished-edition-1.17.2","regulation.bin")));
            Assert.Contains("Two Gods", File.ReadAllText(Path.Combine(Path.GetDirectoryName(service.GetProfilePath(ready.Id))!, "overlay", "overlay_config.toml")));
            File.WriteAllText(Path.Combine(paths.CurrentRunDirectory,"run.json"), "truncated {");
            service.EnsureCurrentRun(ready.Id, ready.Version);
            Assert.Equal(savedVersion, repository.Get(ready.Id).Version);
            RunLaunchService.ValidatePreparedFiles(service.GetProfilePath(ready.Id));
            string legacy = Path.Combine(paths.RootDirectory,"prepared",ready.Id.Value.ToString("D"));
            Directory.CreateDirectory(Path.GetDirectoryName(legacy)!);
            Directory.Move(paths.CurrentRunDirectory, legacy);
            service.EnsureCurrentRun(ready.Id, ready.Version);
            Assert.False(Directory.Exists(legacy));
            Assert.Equal(savedVersion, repository.Get(ready.Id).Version);
            Assert.Equal(ready.Id, CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(Path.Combine(paths.CurrentRunDirectory,"run.json"))).Id);
            coordinator.Complete(ready.Id);
            var preview = coordinator.Preview(new DrawRequest(PoolMode.SorceriesOnly));
            var next = coordinator.Confirm(preview.WithVictoryCondition(VictoryCondition.FourGods));
            Assert.Equal(service.GetProfilePath(ready.Id), service.GetProfilePath(next.Id));
            writer.Fail = true;
            Assert.Throws<InvalidOperationException>(() => service.Prepare(next.Id, next.Version));
            Assert.Equal(ready.Id, CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(Path.Combine(root,"install","current-run","run.json"))).Id);
            writer.Fail = false;
            next = repository.Get(next.Id);
            service.Prepare(next.Id, next.Version);
            Assert.Equal(next.Id, CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(Path.Combine(root,"install","current-run","run.json"))).Id);
            Assert.Equal(fourGodsList, File.ReadAllText(Path.Combine(paths.CurrentRunDirectory, fourGodsFile)));
            var overlay = overlays.Load();
            Assert.Equal("2/705", overlay.WeaponCounter);
            Assert.Equal(next.Item.DisplayName, overlay.Selection);
            Assert.Equal("Four Gods", overlay.VictoryLabel);
            RunLaunchService.ValidatePreparedFiles(service.GetProfilePath(next.Id));
            Assert.Equal(2, Directory.GetDirectories(Path.Combine(root,"install")).Length);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
    private sealed class TestWriter : IRegulationWriter
    {
        public bool Fail = true;
        public void Write(string baseline, string output, RunSnapshot run) { if (Fail) throw new IOException("Injected write failure"); File.Copy(baseline, output); }
    }
    private sealed class TestSeed : ISeedSource { public byte[] GetSeed() => new byte[32]; }
    private sealed class TestClock : IUtcClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
}
