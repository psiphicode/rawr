using System.Security.Cryptography;
using System.Text.Json;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Rawr.Infrastructure.Preparation;
using Rawr.Infrastructure.Tests.Persistence;
using Tomlyn;
using Tomlyn.Model;
using Xunit;

namespace Rawr.Infrastructure.Tests.Preparation;

public sealed class OverlaySettingsServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawr-overlay-" + Guid.NewGuid());
    private readonly RawrPaths _paths;
    private readonly SqliteRunRepository _repository;
    private readonly OverlaySettingsService _service;
    private readonly RunSnapshot _run;
    private string ConfigPath => Path.Combine(_paths.CurrentRunDirectory, "overlay", "overlay_config.toml");

    public OverlaySettingsServiceTests()
    {
        _paths = new RawrPaths(_root, installationDirectory: Path.Combine(_root, "install"));
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        _repository = new(new RawrDatabase(_paths.DatabasePath));
        var run = CanonicalJsonTests.Snapshot().WithVictoryCondition(VictoryCondition.TwoGods).WithVersion(0);
        _repository.Commit(run, 0);
        run = _repository.GetActive()!;
        run = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
        _run = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Ready);
        File.WriteAllText(Path.Combine(_paths.CurrentRunDirectory, "run.json"), CanonicalJson.SerializeRunSnapshot(_run));
        File.WriteAllText(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"), "profileVersion=\"v1\"");
        File.WriteAllText(ConfigPath, """
            [common]
            console=false
            font=""
            font_size=32
            font_scale=1.1
            language="engus"
            [style]
            text_color=[243,238,231,248]
            panel_pos=[-10,10]
            panel_dim=[0.3,0.92]
            [boss]
            data_file="two_gods_bosses.json"
            [timer]
            mode="Regular"
            timer_minutes=0
            [overlay]
            display_text="Zweihander$nTwo Gods$nIGT: {igt}$nBosses: {kills}/{total}$nGreat Runes: {runes}$nDeaths: {deaths}"
            [victory]
            mode="BossIds"
            boss_ids=[19000800,20010800]
            """);
        WriteManifest();
        string template = Path.Combine(_paths.InstallationDirectory, "Resources", "overlay", "overlay_config.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(template)!);
        File.WriteAllText(template, File.ReadAllText(ConfigPath).Replace("Zweihander$nTwo Gods$n", ""));
        _service = new(_paths, _repository);
    }

    [Fact]
    public void Defaults_can_be_saved_without_an_active_run_and_do_not_modify_prepared_files()
    {
        _repository.Complete(_run.Id, _run.Version, DateTimeOffset.UtcNow);
        string before = File.ReadAllText(ConfigPath);
        var defaults = _service.LoadDefaults();
        Assert.Null(defaults.RunId);
        defaults.Fields.Single(x => x.Key == "font_scale").Value = "1.75";
        defaults.Lines.Single(x => x.Text == "{victory}").Enabled = false;
        _service.SaveDefaults(defaults);
        var loaded = new OverlaySettingsService(_paths, _repository).LoadDefaults();
        Assert.Equal("1.75", loaded.Fields.Single(x => x.Key == "font_scale").Value);
        Assert.False(loaded.Lines.Single(x => x.Text == "{victory}").Enabled);
        Assert.Equal(before, File.ReadAllText(ConfigPath));
        RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"));
    }

    [Fact]
    public void Defaults_apply_display_order_and_appearance_but_resolve_each_runs_victory()
    {
        var defaults = _service.LoadDefaults();
        defaults.Fields.Single(x => x.Key == "font_scale").Value = "2";
        defaults.Lines.Clear();
        defaults.Lines.AddRange([new("Deaths: {deaths}"), new("{selection}"), new("Run {weapon_count}"), new("Goal: {victory}"), new("IGT: {igt}", false)]);
        _service.SaveDefaults(defaults);
        string template = File.ReadAllText(Path.Combine(_paths.InstallationDirectory, "Resources", "overlay", "overlay_config.toml"));
        var result = OverlaySettingsService.CreateForRun(_paths, template, CanonicalJsonTests.Snapshot().WithVictoryCondition(VictoryCondition.AnyPercent),
            "[{\"bosses\":[{\"flag_id\":19000800}]}]", "25/729");
        var config = TomlSerializer.Deserialize<TomlTable>(result.Configuration)!;
        Assert.Equal("Deaths: {deaths}$nZweihander$nRun 25/729$nGoal: Any %", ((TomlTable)config["overlay"]!)["display_text"]);
        Assert.Equal(2L, ((TomlTable)config["common"]!)["font_scale"]);
        Assert.Equal("any_percent_bosses.json", ((TomlTable)config["boss"]!)["data_file"]);
        Assert.Equal(new long[] {19000800}, ((TomlArray)((TomlTable)config["victory"]!)["boss_ids"]!).Cast<long>());
        Assert.False(result.Lines!.Single(x => x.Text == "IGT: {igt}").Enabled);
    }

    [Fact]
    public void Explicit_default_checklist_overrides_display_only()
    {
        var defaults = _service.LoadDefaults();
        defaults.Fields.Single(x => x.Key == "data_file").Value = "all_bosses.json";
        defaults.Fields.Single(x => x.Key == "language").Value = "custom";
        _service.SaveDefaults(defaults);
        var result = OverlaySettingsService.CreateForRun(_paths, File.ReadAllText(ConfigPath), _run,
            "[{\"bosses\":[{\"flag_id\":19000800},{\"flag_id\":20010800}]}]", "25/729");
        var config = TomlSerializer.Deserialize<TomlTable>(result.Configuration)!;
        Assert.Equal("all_bosses.json", ((TomlTable)config["boss"]!)["data_file"]);
        Assert.Equal("custom", ((TomlTable)config["common"]!)["language"]);
        Assert.Equal(new long[] {19000800, 20010800}, ((TomlArray)((TomlTable)config["victory"]!)["boss_ids"]!).Cast<long>());
    }

    [Fact]
    public void Legacy_defaults_get_a_separate_counter_in_the_saved_selection_position()
    {
        var defaults = _service.LoadDefaults();
        string path = Path.Combine(_paths.RootDirectory, "overlay-defaults.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            defaults.Fields,
            Lines = new OverlayDisplayLine[] { new("Deaths: {deaths}"), new("{selection}"), new("{victory}") },
        }));

        var loaded = _service.LoadDefaults();
        Assert.Equal(["Deaths: {deaths}", "{weapon_count}", "{selection}", "{victory}"],
            loaded.Lines.Select(line => line.Text));
        Assert.Contains("25/705$nRandom selection", loaded.DisplayText);
    }

    [Fact]
    public void Current_run_can_hide_the_counter_independently_in_a_previously_prepared_overlay()
    {
        File.WriteAllText(ConfigPath, File.ReadAllText(ConfigPath).Replace("Zweihander$n", "25/729 Zweihander$n"));
        File.WriteAllText(Path.Combine(_paths.CurrentRunDirectory, OverlayConfiguration.SelectionFile), "25/729 Zweihander");
        WriteManifest();

        var settings = _service.Load();
        Assert.Equal("Zweihander", settings.Selection);
        Assert.Equal("25/729", settings.WeaponCounter);
        settings.Lines.Single(line => line.Text == "{weapon_count}").Enabled = false;
        _service.Save(settings);

        var loaded = _service.Load();
        Assert.DoesNotContain("25/729", loaded.DisplayText);
        Assert.StartsWith("Zweihander$n", loaded.DisplayText);
        Assert.False(loaded.Lines.Single(line => line.Text == "{weapon_count}").Enabled);
        RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"));
    }

    [Theory]
    [InlineData("Fields")]
    [InlineData("Lines")]
    public void Damaged_default_entries_are_reported_as_validation_errors(string collection)
    {
        _service.SaveDefaults(_service.LoadDefaults());
        string path = Path.Combine(_paths.RootDirectory, "overlay-defaults.json");
        var document = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        document[collection]![0] = null;
        File.WriteAllText(path, document.ToJsonString());
        Assert.ThrowsAny<ArgumentException>(() => _service.LoadDefaults());
    }

    [Fact]
    public void Defaults_reject_stale_invalid_and_victory_edits()
    {
        var stale = _service.LoadDefaults();
        _service.SaveDefaults(_service.LoadDefaults());
        Assert.Throws<RunConflictException>(() => _service.SaveDefaults(stale));
        var invalid = _service.LoadDefaults();
        invalid.Fields.Single(x => x.Key == "font_scale").Value = "0";
        Assert.ThrowsAny<ArgumentException>(() => _service.SaveDefaults(invalid));
        var injected = _service.LoadDefaults();
        injected.Fields.Add(new("victory", "mode", "Text", "None"));
        Assert.ThrowsAny<ArgumentException>(() => _service.SaveDefaults(injected));
    }

    [Fact]
    public void Save_reorders_and_hides_lines_preserves_victory_and_remains_launchable()
    {
        var settings = _service.Load();
        Assert.DoesNotContain(settings.Fields, x => x.Section == "victory");
        settings.Lines.Single(x => x.Text == "{victory}").Enabled = false;
        settings.Lines.Single(x => x.Text.Contains("{igt}")).Enabled = false;
        var selection = settings.Lines.Single(x => x.Text == "{selection}");
        settings.Lines.Remove(selection);
        settings.Lines.Add(selection);
        settings.Fields.Single(x => x.Key == "font_scale").Value = "1.5";
        _service.Save(settings);
        var config = TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(ConfigPath))!;
        Assert.Equal("Bosses: {kills}/{total}$nGreat Runes: {runes}$nDeaths: {deaths}$nZweihander", ((TomlTable)config["overlay"]!)["display_text"]);
        Assert.Equal(1.5, ((TomlTable)config["common"]!)["font_scale"]);
        Assert.Equal(new long[] {19000800,20010800}, ((TomlArray)((TomlTable)config["victory"]!)["boss_ids"]!).Cast<long>());
        RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"));
        Assert.False(_service.Load().Lines.Single(x => x.Text == "{victory}").Enabled);
        Assert.Equal("{selection}", _service.Load().Lines.Last().Text);
    }

    [Theory]
    [InlineData("font_scale", "0")]
    [InlineData("font_scale", "nan")]
    [InlineData("text_color", "[256,0,0,0]")]
    [InlineData("text_color", "[1,2]")]
    [InlineData("font_size", "-1")]
    [InlineData("mode", "Invalid")]
    [InlineData("timer_minutes", "1.5")]
    [InlineData("timer_minutes", "4294967296")]
    public void Invalid_values_do_not_change_files(string key, string value)
    {
        var settings = _service.Load();
        string original = File.ReadAllText(ConfigPath);
        settings.Fields.Single(x => x.Key == key).Value = value;
        Assert.ThrowsAny<ArgumentException>(() => _service.Save(settings));
        Assert.Equal(original, File.ReadAllText(ConfigPath));
    }

    [Fact]
    public void Stale_edits_and_victory_injection_are_rejected()
    {
        var stale = _service.Load();
        var settings = _service.Load();
        settings.Fields.Single(x => x.Key == "font_scale").Value = "2";
        _service.Save(settings);
        Assert.Throws<RunConflictException>(() => _service.Save(stale));
        var malicious = _service.Load();
        malicious.Fields.Add(new OverlaySettingField("victory", "mode", "Text", "None"));
        Assert.ThrowsAny<ArgumentException>(() => _service.Save(malicious));
    }

    [Fact]
    public void Hiding_every_line_does_not_trigger_the_overlay_default_text()
    {
        var settings = _service.Load();
        foreach (var line in settings.Lines) line.Enabled = false;
        _service.Save(settings);
        var config = TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(ConfigPath))!;
        Assert.Equal("$n", ((TomlTable)config["overlay"]!)["display_text"]);
        Assert.All(_service.Load().Lines, x => Assert.False(x.Enabled));
    }

    [Fact]
    public void Failed_manifest_write_restores_config_and_layout()
    {
        var settings = _service.Load();
        string original = File.ReadAllText(ConfigPath);
        settings.Fields.Single(x => x.Key == "font_scale").Value = "2";
        using (var lockedManifest = new FileStream(Path.Combine(_paths.CurrentRunDirectory, "manifest.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.True(Record.Exception(() => _service.Save(settings)) is IOException or UnauthorizedAccessException);
        Assert.Equal(original, File.ReadAllText(ConfigPath));
        Assert.False(File.Exists(Path.Combine(_paths.CurrentRunDirectory, "overlay-layout.json")));
        RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"));
    }

    [Fact]
    public void Saving_appearance_does_not_approve_unrelated_changed_files()
    {
        var settings = _service.Load();
        File.AppendAllText(Path.Combine(_paths.CurrentRunDirectory, "launch.me3"), "# externally changed");
        _service.Save(settings);
        Assert.Throws<InvalidOperationException>(() => RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3")));
    }

    [Fact]
    public void Maximum_custom_rows_can_be_reloaded_and_saved_again()
    {
        var settings = _service.Load();
        settings.Lines.Clear();
        settings.Lines.AddRange(Enumerable.Range(0, 100).Select(x => new OverlayDisplayLine("Line " + x)));
        _service.Save(settings);
        var loaded = _service.Load();
        Assert.Equal(100, loaded.Lines.Count);
        _service.Save(loaded);
    }

    [Fact]
    public void Fractional_font_size_and_compact_width_are_supported()
    {
        var settings = _service.Load();
        settings.Fields.Single(x => x.Key == "font_size").Value = "32.5";
        settings.Fields.Single(x => x.Key == "closed_width").Value = "320.5";
        _service.Save(settings);
        Assert.Equal("32.5", _service.Load().Fields.Single(x => x.Key == "font_size").Value);
    }

    [Fact]
    public void External_victory_changes_cannot_be_approved_by_saving_appearance()
    {
        var settings = _service.Load();
        File.WriteAllText(ConfigPath, File.ReadAllText(ConfigPath).Replace("mode=\"BossIds\"", "mode=\"None\""));
        Assert.Throws<InvalidOperationException>(() => _service.Load());
        Assert.Throws<InvalidOperationException>(() => _service.Save(settings));
        Assert.Throws<InvalidOperationException>(() => RunLaunchService.ValidatePreparedFiles(Path.Combine(_paths.CurrentRunDirectory, "launch.me3")));
    }

    [Fact]
    public void Completed_run_cannot_be_edited()
    {
        var settings = _service.Load();
        _repository.Complete(_run.Id, _run.Version, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => _service.Save(settings));
    }

    private void WriteManifest() => File.WriteAllText(Path.Combine(_paths.CurrentRunDirectory, "manifest.json"),
        JsonSerializer.Serialize(Directory.GetFiles(_paths.CurrentRunDirectory, "*", SearchOption.AllDirectories)
            .Where(x => Path.GetFileName(x) != "manifest.json")
            .ToDictionary(x => Path.GetRelativePath(_paths.CurrentRunDirectory, x), x => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(x))))));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_root, true);
    }
}
