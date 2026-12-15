using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;

namespace Rawr.UI.Models;

public sealed class RandomizeFormModel
{
    public Rawr.Core.Runs.VictoryCondition VictoryCondition { get; set; } = Rawr.Core.Runs.VictoryCondition.AnyPercent;

    public PoolMode PoolMode { get; set; } = PoolMode.WeaponsAndOffensiveSpells;

    public ClassSelectionMode ClassSelectionMode { get; set; } = ClassSelectionMode.AnyClass;

    public string? SpecificClass { get; set; }

    public StatSelectionMode StatSelectionMode { get; set; } = StatSelectionMode.None;

    public PrimaryStat? SelectedStat { get; set; } = PrimaryStat.Strength;

    public DrawRequest ToDrawRequest() => new(
        PoolMode,
        PoolMode == PoolMode.WeaponsOnly && !string.IsNullOrWhiteSpace(SpecificClass)
            ? ClassSelectionMode.SpecificClass : ClassSelectionMode.AnyClass,
        PoolMode == PoolMode.WeaponsOnly ? SpecificClass : null);
}
