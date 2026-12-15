using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Core.Tests.TestDoubles;
using Rawr.UI.Pages;
using Rawr.UI.Services;
using Xunit;

namespace Rawr.UI.Tests.Pages;

public sealed class DashboardTests : BunitContext
{
    [Fact]
    public void Settings_do_not_offer_a_resources_folder_choice()
    {
        var cut = Render<About>();
        Assert.Empty(cut.FindAll("input[aria-label='Resources folder']"));
        Assert.DoesNotContain("Save folder", cut.Markup);
    }
    [Fact]
    public void Setup_matches_card_choices_and_carries_victory_into_confirmed_run()
    {
        var cut = Render<Dashboard>();
        Assert.Equal(5, cut.FindAll("input[name='draw-pool']").Count);
        Assert.Equal(4, cut.FindAll("input[name='setup-victory']").Count);
        cut.Find("input[value='FourGods']").Change(true);
        Button(cut, "Randomize item").Click();
        var service = Services.GetRequiredService<RunViewModelService>();
        var heading = $"1/{service.Catalog.Items.Count} {service.Preview!.Item.DisplayName}";
        Assert.Equal(heading, cut.Find(".draw-result h2").TextContent);
        Button(cut, "Confirm selection").Click();
        Assert.Equal(heading, cut.Find(".current-run h2").TextContent);
        Assert.Equal(VictoryCondition.FourGods, _repository.GetActive()!.VictoryCondition);
    }

    [Fact]
    public void Prior_completions_can_be_recorded_and_undone_from_collection_rows()
    {
        var cut = Render<Collection>();
        cut.Find("input[aria-label='Search collection']").Input("Longsword");
        cut.Find("button[aria-label='Mark complete: Longsword']").Click();
        Assert.Equal("Completed", cut.Find(".status-badge").TextContent);
        var history = Render<History>();
        Assert.Contains("Manually recorded", history.Markup);
        Assert.Empty(history.FindAll("button"));
        var service = Services.GetRequiredService<RunViewModelService>();
        Assert.Equal($"1/{service.Catalog.Items.Count}", service.CollectionProgress);
        Assert.Equal($"2/{service.Catalog.Items.Count}", service.CurrentRunNumber);

        cut.Find("button[aria-label='Undo completion: Longsword']").Click();
        Assert.Equal("Available", cut.Find(".status-badge").TextContent);
        Assert.Empty(_repository.GetPriorCompletions());
        Assert.Equal($"0/{service.Catalog.Items.Count}", service.CollectionProgress);
    }

    [Fact]
    public void Ready_run_offers_launch_as_the_primary_action()
    {
        var service = Services.GetRequiredService<RunViewModelService>();
        service.Randomize(service.Form);
        service.ConfirmPreview();
        var run = _repository.GetActive()!;
        var staging = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
        _repository.UpdateBuildState(run.Id, staging.Version, RunBuildState.Ready);
        var cut = Render<Dashboard>();
        _launcher.Failure = new RunConflictException("The run changed during migration.");
        Button(cut, "Launch Elden Ring").Click();
        cut.WaitForAssertion(() => Assert.Contains("The run changed during migration.", cut.Find("[role='alert']").TextContent));
        _launcher.Failure = null;
        Button(cut, "Launch Elden Ring").Click();
        cut.WaitForAssertion(() => Assert.Equal(run.Id, _launcher.Launched));
        Assert.Contains("Your run is ready.", cut.Markup);
        Assert.DoesNotContain("Your saved selection stays", cut.Markup);
        Assert.DoesNotContain("BEFORE YOU LAUNCH", cut.Markup);
        Assert.DoesNotContain("Use the prepared challenge", cut.Markup);
        Assert.DoesNotContain("text-button", Button(cut, "Complete run").ClassName);
        Assert.Contains("secondary", Button(cut, "Abandon run").ClassName);
        Assert.NotNull(cut.Find(".ready-actions"));
        cut.WaitForAssertion(() => Assert.NotNull(service.LaunchMessage));
        service.Complete(run.Id.Value);
        Assert.Null(service.LaunchMessage);
    }

    private readonly TestLauncher _launcher = new();
    private readonly InMemoryRunRepository _repository = new();
    public DashboardTests()
    {
        var catalog = new TestCatalog();
        var coordinator = new RunCoordinator(_repository, new ChallengeItemRandomizer(catalog),
            new FixedSeedSource(Enumerable.Repeat((byte)7, 32).ToArray()),
            new FixedUtcClock(new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero)));
        Services.AddSingleton(new RunViewModelService(coordinator, _repository, catalog, launcher: _launcher));
    }

    [Fact]
    public void Roll_can_be_rejected_without_history_and_confirm_locks_it_in()
    {
        var cut = Render<Dashboard>();
        Button(cut, "Randomize item").Click();
        Assert.Null(_repository.GetActive());
        Button(cut, "Roll again").Click();
        Assert.Empty(_repository.GetLedger());
        Button(cut, "Confirm selection").Click();
        Assert.NotNull(_repository.GetActive());
        Assert.DoesNotContain("Abandon run", cut.Markup);
        Assert.True(Button(cut, "Prepare mod files").HasAttribute("disabled"));
    }

    [Fact]
    public void Confirmed_run_can_change_victory_until_prepared()
    {
        var cut = Render<Dashboard>();
        Button(cut, "Randomize item").Click();
        Button(cut, "Confirm selection").Click();
        Assert.False(cut.Find("select[aria-label='Victory condition']").HasAttribute("disabled"));
        cut.Find("select[aria-label='Victory condition']").Change("TwoGods");
        Assert.Equal(VictoryCondition.TwoGods, _repository.GetActive()!.VictoryCondition);
        cut.Dispose();
        var returned = Render<Dashboard>();
        Assert.Equal("TwoGods", returned.Find("select[aria-label='Victory condition']").GetAttribute("value"));
        var run = _repository.GetActive()!;
        var staging = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
        _repository.UpdateBuildState(run.Id, staging.Version, RunBuildState.Ready);
        returned.Dispose();
        var prepared = Render<Dashboard>();
        Assert.Empty(prepared.FindAll("select[aria-label='Victory condition']"));
        Assert.Contains("Two Gods", prepared.Markup);
    }

    [Fact]
    public void Rejected_victory_edit_returns_to_the_saved_selection()
    {
        var active = new ActiveRunViewModel(Guid.NewGuid(), "weapon:1", "Sword", "Swords", "Weapon", "Pending",
            VictoryCondition: VictoryCondition.TwoGods);
        VictoryCondition? requested = null;
        var cut = Render<Rawr.UI.Components.ActiveRunCard>(parameters => parameters
            .Add(x => x.ActiveRun, active)
            .Add(x => x.OnVictoryChanged, condition => requested = condition));
        cut.Find("select[aria-label='Victory condition']").Change("AllRemembrances");
        Assert.Equal(VictoryCondition.AllRemembrances, requested);
        Assert.Equal("TwoGods", cut.Find("select[aria-label='Victory condition']").GetAttribute("value"));
    }

    [Fact]
    public void Weapon_class_only_appears_for_weapon_rolls()
    {
        var cut = Render<Dashboard>();
        Assert.Empty(cut.FindAll("select[aria-label='Weapon class']"));
        cut.Find("input[value='WeaponsOnly']").Change(true);
        Assert.NotEmpty(cut.FindAll("select[aria-label='Weapon class']"));
        cut.Find("input[value='SorceriesOnly']").Change(true);
        Assert.Empty(cut.FindAll("select[aria-label='Weapon class']"));
        Assert.DoesNotContain("Stat filter", cut.Markup);
        Assert.DoesNotContain("Unused class", cut.Markup);
    }

    [Fact]
    public void Reroll_retains_filters_when_returning_to_the_page()
    {
        var cut = Render<Dashboard>();
        cut.Find("input[value='SorceriesOnly']").Change(true);
        Button(cut, "Randomize item").Click();
        cut.Dispose();
        var returned = Render<Dashboard>();
        Button(returned, "Roll again").Click();
        Assert.Equal(PoolMode.SorceriesOnly, Services.GetRequiredService<RunViewModelService>().Preview!.Audit.NormalizedFilters.PoolMode);
    }

    [Fact]
    public void Collection_search_and_type_filters_combine_and_clear()
    {
        var cut = Render<Collection>();
        cut.Find("input[aria-label='Search collection']").Input("Carian");
        Assert.Contains("Carian Slicer", cut.Markup);
        cut.Find("select[aria-label='Item type']").Change("Weapon");
        Assert.Contains("Try another search or filter", cut.Markup);
        Button(cut, "Clear filters").Click();
        Assert.Contains("Misericorde", cut.Markup);
    }

    [Fact]
    public void Sidebar_has_approved_navigation_and_branding()
    {
        var cut = Render<Rawr.UI.AppRoutes>();
        Assert.Contains("Ranni's All Weapons Randomizer", cut.Markup);
        Assert.Contains("Collection", cut.Markup);
        Assert.Contains("Run history", cut.Markup);
        Assert.NotEmpty(cut.FindAll("a[href='about']"));
        Assert.Empty(cut.FindAll("a[href='settings']"));
        Assert.Empty(cut.FindAll("a[href='progression']"));
    }

    [Fact]
    public void Restoring_a_collection_item_preserves_the_abandoned_history()
    {
        var service = Services.GetRequiredService<RunViewModelService>();
        service.Randomize(new Rawr.UI.Models.RandomizeFormModel());
        service.ConfirmPreview();
        var run = _repository.GetActive()!;
        var staging = _repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
        _repository.UpdateBuildState(run.Id, staging.Version, RunBuildState.Ready);
        Assert.True(service.Abandon(run.Id.Value).Succeeded);
        var cut = Render<Collection>();
        Button(cut, "Restore").Click();
        Button(cut, "Restore item").Click();
        Assert.Empty(_repository.GetAbandonedItemKeys());
        Assert.Equal(RunLifecycle.Abandoned, Assert.Single(_repository.GetLedger()).Lifecycle);
        var history = Render<History>();
        Assert.Contains(run.Item.DisplayName, history.Markup);
        Assert.DoesNotContain("View run", history.Markup);
    }

    [Fact]
    public void Pending_run_cannot_be_completed_or_abandoned_through_the_service()
    {
        var service = Services.GetRequiredService<RunViewModelService>();
        service.Randomize(new Rawr.UI.Models.RandomizeFormModel());
        service.ConfirmPreview();
        var run = _repository.GetActive()!;
        Assert.False(service.Complete(run.Id.Value).Succeeded);
        Assert.False(service.Abandon(run.Id.Value).Succeeded);
        Assert.Equal(run.Id, _repository.GetActive()!.Id);
        Assert.Empty(_repository.GetLedger());
    }

    private sealed class TestCatalog : IChallengeItemCatalog
    {
        public CatalogVersion Version { get; } = new("test");
        public IReadOnlyList<ChallengeItem> Items { get; } =
        [
            new(new ItemKey("weapon:1000000"), "Longsword", ChallengeItemKind.Weapon, "Straight Sword", [PrimaryStat.Strength, PrimaryStat.Dexterity]),
            new(new ItemKey("weapon:1100000"), "Misericorde", ChallengeItemKind.Weapon, "Dagger", [PrimaryStat.Dexterity]),
            new(new ItemKey("sorcery:100"), "Carian Slicer", ChallengeItemKind.Sorcery, "Sorcery", [PrimaryStat.Intelligence]),
            new(new ItemKey("incantation:200"), "Catch Flame", ChallengeItemKind.Incantation, "Incantation", [PrimaryStat.Faith])
        ];

        public ChallengeItem Get(ItemKey key) => Items.Single(item => item.Key == key);
    }

    private sealed class TestLauncher : IRunLaunchService
    {
        public Exception? Failure { get; set; }
        public RunId? Launched { get; private set; }
        public string? ExecutablePath => null;
        public void SetExecutablePath(string path) { }
        public Task LaunchAsync(RunId runId, long expectedVersion) { if (Failure is not null) throw Failure; Launched = runId; return Task.CompletedTask; }
    }

    private static AngleSharp.Dom.IElement Button<T>(IRenderedComponent<T> cut, string text)
        where T : Microsoft.AspNetCore.Components.IComponent =>
        cut.FindAll("button").Single(button => button.TextContent.Trim() == text);
}
