using System.Text.Json;
using Rawr.Core.Runs;
using Tomlyn;
using Tomlyn.Model;

namespace Rawr.Infrastructure.Preparation;

public static class OverlayConfiguration
{
    internal const string SelectionFile = "overlay-selection.txt";

    public static string BossFile(VictoryCondition condition) => condition switch
    {
        VictoryCondition.AnyPercent => "any_percent_bosses.json",
        VictoryCondition.TwoGods => "two_gods_bosses.json",
        VictoryCondition.AllRemembrances => "all_remembrance_bosses.json",
        VictoryCondition.FourGods => "four_gods_bosses.json",
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };

    internal static string VictoryLabel(VictoryCondition? condition) => condition switch
    {
        VictoryCondition.AnyPercent => "Any %",
        VictoryCondition.TwoGods => "Two Gods",
        VictoryCondition.AllRemembrances => "All Remembrances",
        VictoryCondition.FourGods => "Four Gods",
        _ => "",
    };

    public static string Create(string template, RunSnapshot run, string bossesJson, string weaponCounter = "")
    {
        var condition = run.VictoryCondition ?? throw new InvalidOperationException("Choose a victory condition before preparing.");
        var config = TomlSerializer.Deserialize<TomlTable>(template) ?? throw new InvalidOperationException("The overlay template is empty.");
        using var document = JsonDocument.Parse(bossesJson);
        var bosses = document.RootElement.EnumerateArray().SelectMany(x => x.GetProperty("bosses").EnumerateArray()).ToArray();
        long[] flags = condition switch
        {
            VictoryCondition.AnyPercent => [19000800],
            VictoryCondition.TwoGods => [19000800, 20010800],
            VictoryCondition.FourGods => bosses.Select(x => x.GetProperty("flag_id").GetInt64()).Distinct().Order().ToArray(),
            VictoryCondition.AllRemembrances => bosses.Where(x => x.TryGetProperty("rememberance", out var remembrance) && remembrance.GetInt32() > 0)
                .Select(x => x.GetProperty("flag_id").GetInt64()).Distinct().Order().ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(run)),
        };
        if (flags.Length == 0 || flags.Any(flag => !bosses.Any(x => x.GetProperty("flag_id").GetInt64() == flag)))
            throw new InvalidOperationException("The overlay boss list does not contain the victory targets.");
        Table(config, "common")["language"] = "engus";
        Table(config, "boss")["data_file"] = BossFile(condition);
        var victory = Table(config, "victory");
        victory.Remove("boss_id");
        victory["mode"] = "BossIds";
        var ids = new TomlArray();
        foreach (long flag in flags) ids.Add(flag);
        victory["boss_ids"] = ids;
        var overlay = Table(config, "overlay");
        string display = overlay.TryGetValue("display_text", out var text) && text is string value ? value : "IGT: {igt}$nBosses: {kills}/{total}$nDeaths: {deaths}";
        string heading = $"{run.Item.DisplayName}$n{VictoryLabel(condition)}";
        if (weaponCounter.Length > 0) heading = $"{weaponCounter}$n{heading}";
        overlay["display_text"] = $"{heading}$n{display}";
        string output = TomlSerializer.Serialize(config);
        _ = TomlSerializer.Deserialize<TomlTable>(output);
        return output;
    }

    private static TomlTable Table(TomlTable root, string name)
    {
        if (root.TryGetValue(name, out var existing)) return existing as TomlTable ?? throw new InvalidOperationException($"Invalid overlay section: {name}.");
        var table = new TomlTable();
        root[name] = table;
        return table;
    }
}
