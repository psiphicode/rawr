using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Tomlyn;
using Tomlyn.Model;

namespace Rawr.Infrastructure.Preparation;

public sealed class OverlaySettingsService(RawrPaths paths, IRunRepository repository) : IOverlaySettingsService
{
    private string ConfigPath => Path.Combine(paths.CurrentRunDirectory, "overlay", "overlay_config.toml");
    private string LayoutPath => Path.Combine(paths.CurrentRunDirectory, "overlay-layout.json");
    private string ManifestPath => Path.Combine(paths.CurrentRunDirectory, "manifest.json");
    private string TemplatePath => Path.Combine(paths.InstallationDirectory, "Resources", "overlay", "overlay_config.toml");
    private static string DefaultsPath(RawrPaths paths) => Path.Combine(paths.RootDirectory, "overlay-defaults.json");

    public OverlaySettings LoadDefaults()
    {
        using var operationLock = Lock();
        return ReadDefaults();
    }

    private OverlaySettings ReadDefaults()
    {
        string template = File.ReadAllText(TemplatePath);
        string? saved = File.Exists(DefaultsPath(paths)) ? File.ReadAllText(DefaultsPath(paths)) : null;
        var current = DefaultSettings(template, Hash(template + "\0" + saved));
        if (saved is null) return current;
        var preferences = JsonSerializer.Deserialize<DefaultsDocument>(saved) ?? throw new ArgumentException("The overlay defaults are empty.");
        var edited = current with { Fields = preferences.Fields, Lines = preferences.Lines };
        _ = ApplySettings(Parse(template), current, edited);
        var lines = preferences.SeparateWeaponCounter ? edited.Lines : SeparateWeaponCounter(edited.Lines);
        AddWeaponCounterPreset(lines);
        return edited with { Lines = lines };
    }

    public void SaveDefaults(OverlaySettings settings)
    {
        using var operationLock = Lock();
        var current = ReadDefaults();
        if (settings.RunId is not null || settings.Revision != current.Revision)
            throw new RunConflictException("The overlay defaults changed. Reload defaults before saving.");
        _ = ApplySettings(Parse(File.ReadAllText(TemplatePath)), current, settings);
        Replace(DefaultsPath(paths), Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new DefaultsDocument(settings.Fields, settings.Lines, true))));
    }

    private static OverlaySettings DefaultSettings(string template, string revision)
    {
        var config = Parse(template);
        if (config.TryGetValue("boss", out var boss) && boss is TomlTable b) b["data_file"] = "";
        var settings = ReadSettings(config, null, 0, revision, "Random selection", "Victory condition", "25/705", null);
        foreach (string token in new[] { "{victory}", "{selection}", "{weapon_count}" })
        {
            var line = settings.Lines.FirstOrDefault(x => x.Text == token);
            if (line is not null) settings.Lines.Remove(line);
            settings.Lines.Insert(0, new(token));
        }
        return settings;
    }

    // Called while preparation already owns the operation lock.
    internal static (string Configuration, List<OverlayDisplayLine>? Lines) CreateForRun(RawrPaths paths, string template, RunSnapshot run, string bossesJson, string weaponCounter)
    {
        string prepared = OverlayConfiguration.Create(template, run, bossesJson, weaponCounter);
        if (!File.Exists(DefaultsPath(paths))) return (prepared, null);
        var saved = JsonSerializer.Deserialize<DefaultsDocument>(File.ReadAllText(DefaultsPath(paths)))
            ?? throw new ArgumentException("The overlay defaults are empty.");
        var current = DefaultSettings(template, "") with
        {
            Selection = run.Item.DisplayName,
            VictoryLabel = OverlayConfiguration.VictoryLabel(run.VictoryCondition),
            WeaponCounter = weaponCounter,
        };
        var lines = saved.SeparateWeaponCounter ? saved.Lines : SeparateWeaponCounter(saved.Lines);
        var edited = current with { Fields = saved.Fields, Lines = lines };
        return (ApplySettings(Parse(prepared), current, edited, automaticBossFile: true), lines);
    }

    private sealed record DefaultsDocument(List<OverlaySettingField> Fields, List<OverlayDisplayLine> Lines, bool SeparateWeaponCounter = false);

    private static List<OverlayDisplayLine> SeparateWeaponCounter(List<OverlayDisplayLine> lines)
    {
        if (lines is null || lines.Any(line => line is null || line.Text is null))
            throw new ArgumentException("The overlay settings are incomplete.");
        var result = new List<OverlayDisplayLine>();
        int availableRows = 100 - lines.Count;
        foreach (var line in lines)
        {
            if (line.Text == "{selection}" && availableRows > 0)
            {
                result.Add(new("{weapon_count}", line.Enabled));
                result.Add(line);
                availableRows--;
            }
            else
            {
                result.Add(new(line.Text.Replace("{selection}", "{weapon_count} {selection}", StringComparison.Ordinal), line.Enabled));
            }
        }
        return result;
    }

    private static void AddWeaponCounterPreset(List<OverlayDisplayLine> lines)
    {
        if (lines.Count < 100 && !lines.Any(line => line.Text.Contains("{weapon_count}", StringComparison.Ordinal)))
            lines.Add(new("{weapon_count}", false));
    }

    public OverlaySettings Load()
    {
        using var operationLock = Lock();
        return Read();
    }

    private FileStream Lock()
    {
        Directory.CreateDirectory(paths.RootDirectory);
        return new FileStream(Path.Combine(paths.RootDirectory, "preparation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private OverlaySettings Read()
    {
        var run = repository.GetActive();
        if (run is null || run.BuildState != RunBuildState.Ready || !File.Exists(ConfigPath))
            throw new InvalidOperationException("Prepare a run before editing its overlay settings.");
        var manifest = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ManifestPath))
            ?? throw new InvalidOperationException("The prepared manifest is invalid.");
        foreach (string file in new[] { ConfigPath, Path.Combine(paths.CurrentRunDirectory, "run.json") })
        {
            if (!manifest.TryGetValue(Path.GetRelativePath(paths.CurrentRunDirectory, file), out var expected) ||
                !string.Equals(expected, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The prepared overlay or run metadata changed outside the app. Restore the prepared file before editing settings.");
        }
        var prepared = CanonicalJson.DeserializeRunSnapshot(File.ReadAllText(Path.Combine(paths.CurrentRunDirectory, "run.json")));
        if (prepared.Id != run.Id)
            throw new InvalidOperationException("The prepared files belong to another run. Launch the current run before editing its overlay.");
        string configText = File.ReadAllText(ConfigPath);
        var config = Parse(configText);
        var saved = File.Exists(LayoutPath) ? JsonSerializer.Deserialize<List<OverlayDisplayLine>>(File.ReadAllText(LayoutPath)) : null;
        string weaponCounter = "";
        if (manifest.TryGetValue(OverlayConfiguration.SelectionFile, out var selectionHash))
        {
            string selection = File.ReadAllText(Path.Combine(paths.CurrentRunDirectory, OverlayConfiguration.SelectionFile));
            if (!string.Equals(selectionHash, Hash(selection), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The prepared overlay selection changed outside the app.");
            string suffix = $" {run.Item.DisplayName}";
            if (!selection.EndsWith(suffix, StringComparison.Ordinal))
                throw new InvalidOperationException("The prepared overlay selection does not match the challenge item.");
            weaponCounter = selection[..^suffix.Length];
        }
        return ReadSettings(config, run.Id, run.Version, Revision(), run.Item.DisplayName, OverlayConfiguration.VictoryLabel(run.VictoryCondition), weaponCounter, saved);
    }

    private static OverlaySettings ReadSettings(TomlTable config, RunId? runId, long version, string revision,
        string selection, string victory, string weaponCounter, List<OverlayDisplayLine>? saved)
    {
        var fields = new List<OverlaySettingField>();
        foreach (var (section, value) in config)
        {
            if (section == "victory" || value is not TomlTable table) continue;
            foreach (var (key, setting) in table)
            {
                if (section == "overlay" && key == "display_text") continue;
                string kind = setting switch { string => "Text", bool => "Boolean", TomlArray => "Array", _ => "Number" };
                string text = setting is string s ? s : Literal(setting);
                fields.Add(new(section, key, kind, text));
            }
        }
        if (!fields.Any(x => x.Section == "overlay" && x.Key == "closed_width"))
            fields.Add(new("overlay", "closed_width", "Number", ""));
        string display = config.TryGetValue("overlay", out var overlay) && overlay is TomlTable o && o.TryGetValue("display_text", out var d) ? (string)d! : "";
        string legacySelection = $"{weaponCounter} {selection}";
        var lines = new List<OverlayDisplayLine>();
        foreach (string line in display.Length == 0 ? [] : display.Split("$n"))
        {
            if (weaponCounter.Length > 0 && line == legacySelection)
            {
                lines.Add(new("{weapon_count}"));
                lines.Add(new("{selection}"));
            }
            else
            {
                lines.Add(new(line == selection ? "{selection}" :
                    line == weaponCounter && weaponCounter.Length > 0 ? "{weapon_count}" :
                    line == victory && victory.Length > 0 ? "{victory}" : line));
            }
        }
        var settings = new OverlaySettings(runId, version, revision, selection, victory, fields, lines, weaponCounter);
        if (saved is not null && saved.All(x => x is not null && x.Text is not null))
        {
            if ((settings with { Lines = saved }).DisplayText == display) lines = saved;
            else if (weaponCounter.Length > 0 && (settings with { Selection = legacySelection, Lines = saved }).DisplayText == display)
                lines = SeparateWeaponCounter(saved);
        }
        foreach (string standard in new[] { "{selection}", "{weapon_count}", "{victory}", "IGT: {igt}", "Bosses: {kills}/{total}", "Great Runes: {runes}", "Deaths: {deaths}", "Shards: {shards}" })
        {
            string token = standard[standard.IndexOf('{')..(standard.IndexOf('}') + 1)];
            if (lines.Count < 100 && !lines.Any(x => x.Text.Contains(token, StringComparison.Ordinal))) lines.Add(new(standard, false));
        }
        return settings with { Lines = lines };
    }

    public void Save(OverlaySettings settings)
    {
        using var operationLock = Lock();
        var current = Read();
        if (settings.RunId != current.RunId || settings.RunVersion != current.RunVersion || settings.Revision != current.Revision)
            throw new RunConflictException("The run or overlay settings changed. Reload settings before saving.");
        var config = Parse(File.ReadAllText(ConfigPath));
        string output = ApplySettings(config, current, settings);
        string layout = JsonSerializer.Serialize(settings.Lines);
        var hashes = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ManifestPath))
            ?? throw new InvalidOperationException("The prepared manifest is invalid.");
        // Keep unrelated integrity entries unchanged. Editing appearance must not approve changes to mod files.
        hashes[Path.GetRelativePath(paths.CurrentRunDirectory, ConfigPath)] = Hash(output);
        hashes[Path.GetRelativePath(paths.CurrentRunDirectory, LayoutPath)] = Hash(layout);
        var writes = new Dictionary<string, string> { [ConfigPath] = output, [LayoutPath] = layout, [ManifestPath] = JsonSerializer.Serialize(hashes) };
        var originals = writes.Keys.ToDictionary(x => x, x => File.Exists(x) ? File.ReadAllBytes(x) : null);
        try
        {
            foreach (var (path, content) in writes) Replace(path, Encoding.UTF8.GetBytes(content));
        }
        catch
        {
            foreach (var (path, content) in originals)
                if (content is null) File.Delete(path); else Replace(path, content);
            throw;
        }
    }

    private static string ApplySettings(TomlTable config, OverlaySettings current, OverlaySettings settings, bool automaticBossFile = false)
    {
        if (settings.Fields is null || settings.Lines is null ||
            settings.Fields.Any(x => x is null || x.Section is null || x.Key is null || x.Kind is null || x.Value is null) ||
            settings.Lines.Any(x => x is null))
            throw new ArgumentException("The overlay settings are incomplete.");
        if (settings.Fields.Count != current.Fields.Count || settings.Fields.Select(x => (x.Section, x.Key)).Distinct().Count() != settings.Fields.Count)
            throw new ArgumentException("The editable overlay fields changed. Reload settings.");
        foreach (var field in settings.Fields)
        {
            var original = current.Fields.SingleOrDefault(x => x.Section == field.Section && x.Key == field.Key);
            if (original is null || original.Kind != field.Kind) throw new ArgumentException("This overlay setting cannot be edited.");
            if (!config.TryGetValue(field.Section, out var section)) config[field.Section] = section = new TomlTable();
            var table = (TomlTable)section!;
            if (automaticBossFile && field.Section == "boss" && field.Key == "data_file" && string.IsNullOrWhiteSpace(field.Value)) continue;
            if (field.Section == "overlay" && field.Key == "closed_width" && string.IsNullOrWhiteSpace(field.Value)) { table.Remove(field.Key); continue; }
            object value;
            try
            {
                value = field.Kind == "Text" ? field.Value : Parse("value=" + field.Value)["value"]!;
                // A scalar editor must not accept additional TOML fields or sections.
                if (field.Kind != "Text" && Parse("value=" + field.Value).Count != 1) throw new ArgumentException();
                Validate(field, value);
            }
            catch (Exception e) when (e is ArgumentException or FormatException or OverflowException or InvalidOperationException)
            { throw new ArgumentException($"Invalid {field.Section} / {field.Label}: {e.Message}", e); }
            table[field.Key] = value;
        }
        if (settings.Lines.Count > 100 || settings.Lines.Any(x => x.Text is null || x.Text.Length > 4096 || x.Text.Contains('\n') || x.Text.Contains('\r')))
            throw new ArgumentException("Use one display line per row, up to 100 rows and 4096 characters per row.");
        var resolved = current with { Lines = settings.Lines };
        if (!config.TryGetValue("overlay", out var overlay)) config["overlay"] = overlay = new TomlTable();
        ((TomlTable)overlay!)["display_text"] = resolved.DisplayText;
        string output = TomlSerializer.Serialize(config);
        _ = Parse(output);
        return output;
    }

    private string Revision() => Hash(File.ReadAllText(ConfigPath) + "\0" + (File.Exists(LayoutPath) ? File.ReadAllText(LayoutPath) : ""));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static TomlTable Parse(string text)
    {
        try { return TomlSerializer.Deserialize<TomlTable>(text) ?? throw new ArgumentException("Empty TOML."); }
        catch (Exception e) when (e is not ArgumentException) { throw new ArgumentException("Invalid TOML value.", e); }
    }

    private static string Literal(object? value) => TomlSerializer.Serialize(new TomlTable { ["value"] = value! }).Split('=', 2)[1].Trim();

    private static void Validate(OverlaySettingField field, object value)
    {
        if (field.Kind == "Boolean" && value is not bool || field.Kind == "Array" && value is not TomlArray ||
            field.Kind == "Number" && value is not (long or double)) throw new ArgumentException("Use the expected value type.");
        if (value is double number && !double.IsFinite(number)) throw new ArgumentException("Enter a finite number.");
        if (field.Kind == "Number")
        {
            double n = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (field.Key == "font_scale" && (n < .25 || n > 4)) throw new ArgumentException("Use a font scale from 0.25 to 4.");
            if (Math.Abs(n) > float.MaxValue) throw new ArgumentException("The number is too large for the overlay.");
            if (field.Key is "font_size" or "closed_width" && n <= 0) throw new ArgumentException("Enter a positive number.");
            if (field.Section == "timer" && field.Key is "prep_minutes" or "timer_minutes" && (value is not long || n < 0 || n > uint.MaxValue))
                throw new ArgumentException("Enter whole minutes from 0 to 4294967295.");
            if (field.Key is "prep_minutes" or "timer_minutes" or "border_width" or "rounding" && n < 0) throw new ArgumentException("Enter zero or a positive number.");
        }
        if (value is TomlArray array)
        {
            int expected = field.Key.EndsWith("color", StringComparison.Ordinal) ? 4 : 2;
            if (array.Count != expected || array.Any(x => x is not (long or double) || !double.IsFinite(Convert.ToDouble(x, CultureInfo.InvariantCulture)) || Math.Abs(Convert.ToDouble(x, CultureInfo.InvariantCulture)) > float.MaxValue))
                throw new ArgumentException($"Enter {expected} numbers in square brackets.");
            if (expected == 4 && array.Any(x => x is not long || (long)x < 0 || (long)x > 255)) throw new ArgumentException("RGBA channels must be whole numbers from 0 to 255.");
            if (field.Key == "panel_dim" && array.Any(x => Convert.ToDouble(x, CultureInfo.InvariantCulture) <= 0)) throw new ArgumentException("Panel dimensions must be positive.");
        }
        if (field.Section == "timer" && field.Key == "mode" && !new[] { "Regular", "Timer", "Prep", "PrepTimer" }.Contains((string)value))
            throw new ArgumentException("Choose Regular, Timer, Prep, or PrepTimer.");
    }

    private static void Replace(string path, byte[] content)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temporary, content); File.Move(temporary, path, overwrite: true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
