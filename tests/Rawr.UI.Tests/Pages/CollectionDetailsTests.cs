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

public sealed class CollectionDetailsTests : BunitContext
{
    private readonly InMemoryRunRepository _repository = new();
    private readonly ProductionChallengeItemCatalog _catalog = new();
    public CollectionDetailsTests()
    {
        var module = JSInterop.SetupModule("./_content/Rawr.UI/js/itemDetails.js");
        module.SetupVoid("open", _ => true).SetVoidResult();
        module.SetupVoid("close", _ => true).SetVoidResult();
        var coordinator = new RunCoordinator(_repository, new ChallengeItemRandomizer(_catalog),
            new FixedSeedSource(new byte[32]), new FixedUtcClock(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero)));
        Services.AddSingleton(new RunViewModelService(coordinator, _repository, _catalog));
    }

    [Fact]
    public void Spell_details_omit_zero_requirements_and_irrelevant_sections()
    {
        var cut = Render<Collection>();
        cut.Find("input[aria-label='Search collection']").Input("Carian Slicer");
        cut.Find("button[aria-label='Details for Carian Slicer']").Click();
        var dialog = cut.Find("[role='dialog']");
        Assert.Contains("Intelligence 14", dialog.TextContent);
        Assert.DoesNotContain("Faith", dialog.TextContent);
        Assert.DoesNotContain("Arcane", dialog.TextContent);
        Assert.DoesNotContain("Casting", dialog.TextContent);
        Assert.DoesNotContain("Ammunition", dialog.TextContent);
        cut.Find("button[aria-label='Close item details']").Click();
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Ash_details_show_compatibility_without_missing_data_messages()
    {
        var cut = Render<Collection>();
        cut.Find("input[aria-label='Search collection']").Input("Barrage");
        cut.Find("button[aria-label='Details for Barrage']").Click();
        var text = cut.Find("[role='dialog']").TextContent;
        Assert.Contains("Light bows", text);
        Assert.DoesNotContain("Requirements", text);
        Assert.DoesNotContain("not provided", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Details_use_a_native_modal_with_initial_focus_and_Escape_dismissal()
    {
        var cut = Render<Collection>();
        cut.Find("input[aria-label='Search collection']").Input("Barrage");
        cut.Find("button[aria-label='Details for Barrage']").Click();
        Assert.True(cut.Find("button[aria-label='Close item details']").HasAttribute("autofocus"));
        JSInterop.VerifyInvoke("open");
        cut.Find("dialog").KeyDown("Escape");
        JSInterop.VerifyInvoke("close");
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void Old_fixture_completion_does_not_count_as_a_production_item()
    {
        var oldItem = new ChallengeItem(new ItemKey("weapon:1000000"), "Longsword", ChallengeItemKind.Weapon, "Straight Sword", []);
        var audit = new DrawAudit(HmacCounterRandom.AlgorithmId, new string('0', 64), new CatalogVersion("fixture"),
            new DrawRequest(PoolMode.WeaponsOnly), CanonicalPoolHasher.ComputeHash([oldItem]), oldItem.Key, 0);
        var run = new RunSnapshot(RunId.New(), oldItem, audit, RunLifecycle.Active, RunBuildState.Pending, DateTimeOffset.UtcNow, 0);
        var committed = Assert.IsType<RunCommitted>(_repository.Commit(run, 0)).Run;
        _repository.Complete(committed.Id, committed.Version, DateTimeOffset.UtcNow);
        var service = Services.GetRequiredService<RunViewModelService>();
        service.Refresh();
        Assert.Empty(service.CompletedItemKeys);
        Assert.Single(service.History);
        var cut = Render<Collection>();
        cut.Find("select[aria-label='Item status']").Change("Completed");
        Assert.Contains("0 matches", cut.Markup);
    }
}
