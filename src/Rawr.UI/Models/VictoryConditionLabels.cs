using Rawr.Core.Runs;

namespace Rawr.UI.Models;

public static class VictoryConditionLabels
{
    public static string Description(VictoryCondition condition) => condition switch
    {
        VictoryCondition.AnyPercent => "Defeat the final boss",
        VictoryCondition.TwoGods => "Complete both final bosses",
        VictoryCondition.AllRemembrances => "Claim every remembrance",
        VictoryCondition.FourGods => "Defeat Promised Consort Radahn, Elden Beast, Malenia, Bayle, and their required bosses",
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };

    public static string Label(VictoryCondition condition) => condition switch
    {
        VictoryCondition.AnyPercent => "Any %",
        VictoryCondition.TwoGods => "Two Gods",
        VictoryCondition.AllRemembrances => "All Remembrances",
        VictoryCondition.FourGods => "Four Gods",
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };
}
