using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Core.Tests.TestDoubles;
using Xunit;

namespace Rawr.Core.Tests.Runs;

public sealed class StartingWeaponTests
{
    [Fact]
    public void Optional_weapon_survives_lifecycle_and_only_ash_is_completed()
    {
        var repository = new InMemoryRunRepository();
        var coordinator = Coordinator(repository);
        var preview = coordinator.Preview(new DrawRequest(PoolMode.AshesOfWarOnly));
        Assert.Null(preview.StartingWeapon);
        var selected = coordinator.SelectStartingWeapon(preview, 2000000);
        Assert.Null(repository.GetActive());
        var committed = coordinator.Confirm(selected);
        var staging = repository.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging);
        repository.UpdateBuildState(staging.Id, staging.Version, RunBuildState.Ready);
        var completed = coordinator.Complete(committed.Id);
        Assert.Equal(2000000, completed.StartingWeapon!.WeaponId);
        Assert.Equal(preview.Item.Key, Assert.Single(repository.GetLedger()).ItemKey);
        var plan = StartingItemPreparation.From(completed);
        Assert.Equal(8000, plan.ItemLotRowId);
        Assert.Equal(3008000, plan.AwardItemId);
        Assert.Equal("EquipParamCustomWeapon", plan.AwardParam);
        Assert.Equal(2000000, plan.BaseWeaponId);
        Assert.Equal(21000, plan.GemId);
    }

    [Fact]
    public void No_weapon_awards_the_ash_and_invalid_choice_is_rejected()
    {
        var repository = new InMemoryRunRepository();
        var coordinator = Coordinator(repository);
        var preview = coordinator.Preview(new DrawRequest(PoolMode.AshesOfWarOnly));
        Assert.Throws<RunConflictException>(() => coordinator.SelectStartingWeapon(preview, 999));
        Assert.Throws<RunConflictException>(() => coordinator.Confirm(preview.WithStartingWeapon(new StartingWeapon(999, "Invalid", "Daggers"))));
        Assert.Null(repository.GetActive());
        var cleared = coordinator.SelectStartingWeapon(coordinator.SelectStartingWeapon(preview, 2000000), null);
        Assert.Null(cleared.StartingWeapon);
        var plan = StartingItemPreparation.From(coordinator.Confirm(cleared));
        Assert.Equal("EquipParamGem", plan.AwardParam);
        Assert.Equal(21000, plan.AwardItemId);
        Assert.Null(plan.BaseWeaponId);
    }

    [Fact]
    public void Non_ash_run_cannot_carry_a_starting_weapon()
    {
        var coordinator = Coordinator(new InMemoryRunRepository());
        var ash = coordinator.Preview(new DrawRequest(PoolMode.AshesOfWarOnly));
        var item = new ChallengeItem(ash.Item.Key, "Weapon", ChallengeItemKind.Weapon, "Daggers", []);
        Assert.Throws<ArgumentException>(() => new RunSnapshot(ash.Id, item, ash.Audit, ash.Lifecycle,
            ash.BuildState, ash.CreatedAtUtc, 0, new StartingWeapon(2000000, "Longsword", "Straight swords")));
    }

    private static RunCoordinator Coordinator(InMemoryRunRepository repository) => new(repository,
        new ChallengeItemRandomizer(new Catalog()), new FixedSeedSource(new byte[32]),
        new FixedUtcClock(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero)), new Weapons());

    private sealed class Weapons : IStartingWeaponCatalog
    {
        public IReadOnlyList<StartingWeapon> GetCompatibleWeapons(ChallengeItem ash) => [new(2000000, "Longsword", "Straight swords")];
    }
    private sealed class Catalog : IChallengeItemCatalog
    {
        public CatalogVersion Version { get; } = new("ash-test");
        public IReadOnlyList<ChallengeItem> Items { get; } = [new(new ItemKey("ashOfWar:21000"), "Storm Blade", ChallengeItemKind.AshOfWar, "Ash of war", [])];
        public ChallengeItem Get(ItemKey key) => Items.Single(x => x.Key == key);
    }
}
