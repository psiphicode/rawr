using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Core.Tests.TestDoubles;
using Rawr.Infrastructure.Catalogs;
using Rawr.UI.Pages;
using Rawr.UI.Services;
using Xunit;

namespace Rawr.UI.Tests.Pages;

public sealed class StartingWeaponTests : BunitContext
{
    private readonly InMemoryRunRepository _repository = new();
    private readonly RunViewModelService _service;
    public StartingWeaponTests()
    {
        var catalog = new Catalog();
        var coordinator = new RunCoordinator(_repository, new ChallengeItemRandomizer(catalog),
            new FixedSeedSource(new byte[32]), new FixedUtcClock(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero)),
            new StartingWeaponCatalog());
        _service = new(coordinator, _repository, catalog);
        Services.AddSingleton(_service);
    }

    [Fact]
    public void Optional_choice_can_be_searched_cleared_and_saved()
    {
        var cut = Render<Dashboard>();
        Click(cut, "Randomize item");
        Assert.Null(_service.Preview!.StartingWeapon);
        cut.Find("input[aria-label='Search starting weapons']").Input("Longsword");
        Assert.Equal(2, cut.FindAll("select[aria-label='Starting weapon'] option").Count);
        cut.Find("select[aria-label='Starting weapon']").Change("2000000");
        Assert.Contains("already applied", cut.Markup);
        cut.Find("select[aria-label='Starting weapon']").Change("");
        Assert.Null(_service.Preview.StartingWeapon);
        cut.Find("select[aria-label='Starting weapon']").Change("2000000");
        Click(cut, "Confirm selection");
        Assert.Equal(2000000, _repository.GetActive()!.StartingWeapon!.WeaponId);
        Assert.Contains("Starting weapon: Longsword", cut.Markup);
    }

    [Fact]
    public void Reroll_resets_optional_weapon_and_ash_only_confirmation_is_allowed()
    {
        var cut = Render<Dashboard>();
        Click(cut, "Randomize item");
        cut.Find("select[aria-label='Starting weapon']").Change("2000000");
        Click(cut, "Roll again");
        Assert.Null(_service.Preview!.StartingWeapon);
        Click(cut, "Confirm selection");
        Assert.Null(_repository.GetActive()!.StartingWeapon);
    }

    private static void Click(IRenderedComponent<Dashboard> cut, string label) => cut.FindAll("button").Single(x => x.TextContent.Trim() == label).Click();
    private sealed class Catalog : IChallengeItemCatalog
    {
        public CatalogVersion Version { get; } = new("ash-ui");
        public IReadOnlyList<ChallengeItem> Items { get; } = [new(new ItemKey("ashOfWar:21000"), "Storm Blade", ChallengeItemKind.AshOfWar, "Ash of war", [])];
        public ChallengeItem Get(ItemKey key) => Items.Single(x => x.Key == key);
    }
}
