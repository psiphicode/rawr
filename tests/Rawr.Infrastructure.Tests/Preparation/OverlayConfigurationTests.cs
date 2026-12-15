using Rawr.Core.Runs;
using Rawr.Infrastructure.Preparation;
using Rawr.Infrastructure.Tests.Persistence;
using Tomlyn;
using Tomlyn.Model;
using Xunit;

namespace Rawr.Infrastructure.Tests.Preparation;

public sealed class OverlayConfigurationTests
{
    [Fact]
    public void Four_gods_requires_the_full_route_including_the_four_final_targets()
    {
        var run = CanonicalJsonTests.Snapshot().WithVictoryCondition(VictoryCondition.FourGods);
        string bossFile = Path.Combine(AppContext.BaseDirectory, "Resources", "overlay", "data", "engus", "four_gods_bosses.json");
        string output = OverlayConfiguration.Create("[overlay]\ndisplay_text=\"IGT: {igt}\"", run,
            File.ReadAllText(bossFile), "25/729");
        var model = TomlSerializer.Deserialize<TomlTable>(output)!;
        Assert.Equal("four_gods_bosses.json", ((TomlTable)model["boss"]!)["data_file"]);
        var victory = (TomlTable)model["victory"]!;
        Assert.Equal("BossIds", victory["mode"]);
        long[] expected = [
            11000800, 11000850, 11050800, 11050850, 12050800, 13000800, 13000850,
            15000800, 15000850, 19000800, 20010800, 20010850, 21010800, 43010800,
            1045520800, 1051570800, 1052520800, 1252380800, 2044450800, 2054390800,
        ];
        Assert.Equal(expected, ((TomlArray)victory["boss_ids"]!).Select(Convert.ToInt64));
        Assert.Equal("25/729$nZweihander$nFour Gods$nIGT: {igt}", ((TomlTable)model["overlay"]!)["display_text"]);
    }

    [Fact]
    public void Two_gods_uses_only_final_boss_flags_and_preserves_preferences()
    {
        var run = CanonicalJsonTests.Snapshot().WithVictoryCondition(VictoryCondition.TwoGods);
        string output = OverlayConfiguration.Create("[style]\nfont_scale=1.4\n[timer]\nmode=\"Prep\"\n[overlay]\ndisplay_text=\"IGT: {igt}\"\n[victory]\nboss_id=1\n", run,
            "[{\"bosses\":[{\"flag_id\":19000800},{\"flag_id\":20010800},{\"flag_id\":123}]}]");
        var model = TomlSerializer.Deserialize<TomlTable>(output)!;
        var victory = (TomlTable)model["victory"]!;
        Assert.Equal("BossIds", victory["mode"]);
        Assert.Equal(new long[] {19000800,20010800}, ((TomlArray)victory["boss_ids"]!).Select(Convert.ToInt64));
        Assert.False(victory.ContainsKey("boss_id"));
        Assert.Equal("Prep", ((TomlTable)model["timer"]!)["mode"]);
        Assert.Contains(run.Item.DisplayName, (string)((TomlTable)model["overlay"]!)["display_text"]!);
    }
}
