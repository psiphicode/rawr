using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Core.Tests.TestDoubles;
using Xunit;

namespace Rawr.Core.Tests.Runs;

public sealed class RunPreviewTests
{
    [Fact]
    public void Preview_is_transient_and_confirmation_saves_the_displayed_item()
    {
        var repository = new InMemoryRunRepository();
        var coordinator = Create(repository);
        var preview = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        Assert.Null(repository.GetActive());
        Assert.Empty(repository.GetLedger());
        var reroll = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        Assert.Equal(preview.Item.Key, reroll.Item.Key);
        var confirmed = coordinator.Confirm(preview);
        Assert.Equal(preview.Id, confirmed.Id);
        Assert.Equal(preview.Item.Key, repository.GetActive()!.Item.Key);
        Assert.Throws<RunConflictException>(() => coordinator.Confirm(reroll));
    }

    [Fact]
    public void Confirmation_rejects_an_item_completed_since_preview()
    {
        var repository = new InMemoryRunRepository();
        var coordinator = Create(repository);
        var preview = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        var other = coordinator.Confirm(coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));
        coordinator.Complete(other.Id);
        Assert.Throws<RunConflictException>(() => coordinator.Confirm(preview));
        Assert.Null(repository.GetActive());
    }

    private static RunCoordinator Create(InMemoryRunRepository repository) => new(
        repository, new ChallengeItemRandomizer(new Catalog()),
        new FixedSeedSource(Enumerable.Repeat((byte)7, 32).ToArray()),
        new FixedUtcClock(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero)));

    private sealed class Catalog : IChallengeItemCatalog
    {
        public CatalogVersion Version { get; } = new("preview-tests");
        public IReadOnlyList<ChallengeItem> Items { get; } = [new(new ItemKey("weapon:1"), "Dagger", ChallengeItemKind.Weapon, "Dagger", [])];
        public ChallengeItem Get(ItemKey key) => Items.Single(item => item.Key == key);
    }
}
