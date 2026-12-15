namespace Rawr.Core.Runs;

public interface IOverlaySettingsService
{
    OverlaySettings Load();
    void Save(OverlaySettings settings);
    OverlaySettings LoadDefaults();
    void SaveDefaults(OverlaySettings settings);
}

public sealed record OverlaySettings(RunId? RunId, long RunVersion, string Revision,
    string Selection, string VictoryLabel, List<OverlaySettingField> Fields, List<OverlayDisplayLine> Lines,
    string WeaponCounter = "")
{
    public string DisplayText
    {
        get
        {
            string text = string.Join("$n", Lines.Where(x => x.Enabled).Select(x =>
                x.Text.Replace("{selection}", Selection, StringComparison.Ordinal)
                    .Replace("{victory}", VictoryLabel, StringComparison.Ordinal)
                    .Replace("{weapon_count}", WeaponCounter, StringComparison.Ordinal)));
            // Empty/whitespace config text makes the overlay restore its default counters.
            return string.IsNullOrWhiteSpace(text) ? "$n" : text;
        }
    }
}

public sealed class OverlaySettingField(string section, string key, string kind, string value)
{
    public string Section { get; } = section;
    public string Key { get; } = key;
    public string Kind { get; } = kind;
    public string Value { get; set; } = value;
    public string Label => Key.Replace('_', ' ');
}

public sealed class OverlayDisplayLine(string text, bool enabled = true)
{
    public string Text { get; set; } = text;
    public bool Enabled { get; set; } = enabled;
}
