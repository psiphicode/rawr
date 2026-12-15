using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rawr.Core.Runs;
using Rawr.UI.Pages;
using Xunit;

namespace Rawr.UI.Tests.Pages;

public sealed class OverlaySettingsTests : BunitContext
{
    private readonly SettingsPort _port = new();
    public OverlaySettingsTests() => Services.AddSingleton<IOverlaySettingsService>(_port);

    [Fact]
    public void Visibility_and_order_controls_update_preview_without_changing_victory()
    {
        var cut = Render<OverlaySettingsPage>();
        cut.Find("input[aria-label='Show Victory condition']").Change(false);
        cut.Find("button[aria-label='Move Random selection down']").Click();
        cut.Find("button[aria-label='Move Random selection down']").Click();
        Assert.Equal("Deaths: {deaths}\nZweihander", cut.Find(".overlay-preview").TextContent.Trim());
        Assert.DoesNotContain("select[aria-label='Victory condition']", cut.Markup);
        Assert.Contains("Two Gods", cut.Find(".overlay-victory").TextContent);
    }

    [Fact]
    public void Total_weapons_counter_can_be_enabled_and_moved_independently()
    {
        var cut = Render<OverlaySettingsPage>();
        cut.Find("input[aria-label='Show Total weapons counter']").Change(true);
        cut.Find("button[aria-label='Move Total weapons counter up']").Click();
        cut.Find("button[aria-label='Move Total weapons counter up']").Click();
        cut.Find("button[aria-label='Move Total weapons counter up']").Click();
        Assert.StartsWith("25/729\nZweihander", cut.Find(".overlay-preview").TextContent.Trim());
        cut.Find("input[aria-label='Show Total weapons counter']").Change(false);
        Assert.StartsWith("Zweihander", cut.Find(".overlay-preview").TextContent.Trim());
    }

    [Fact]
    public void Failed_save_keeps_edits_and_displays_error()
    {
        var cut = Render<OverlaySettingsPage>();
        cut.Find("input[aria-label='Show Victory condition']").Change(false);
        _port.FailSave = true;
        cut.Find("button[data-action='save-overlay']").Click();
        Assert.Contains("Reload", cut.Find("[role='alert']").TextContent);
        Assert.DoesNotContain("Two Gods", cut.Find(".overlay-preview").TextContent);
        Assert.Empty(cut.FindAll("[role='status']"));
    }

    [Fact]
    public void Defaults_view_works_without_a_run_and_saves_to_defaults()
    {
        _port.Missing = true;
        var cut = Render<OverlaySettingsPage>(p => p.Add(x => x.Scope, "defaults"));
        Assert.Empty(cut.FindAll("[role='alert']"));
        Assert.Contains("New-run defaults", cut.Markup);
        cut.Find("input[aria-label='Show Victory condition']").Change(false);
        cut.Find("button[data-action='save-overlay']").Click();
        Assert.Contains("Defaults saved", cut.Find("[role='status']").TextContent);
        Assert.DoesNotContain("Victory condition", cut.Find(".overlay-preview").TextContent);
    }

    [Fact]
    public void Missing_prepared_run_has_actionable_empty_state()
    {
        _port.Missing = true;
        var cut = Render<OverlaySettingsPage>();
        Assert.Contains("Prepare a run", cut.Markup);
        Assert.Empty(cut.FindAll("button[data-action='save-overlay']"));
    }

    private sealed class SettingsPort : IOverlaySettingsService
    {
        public bool FailSave { get; set; }
        public bool Missing { get; set; }
        private OverlaySettings _defaults = new(null, 0, "defaults", "Random selection", "Victory condition",
            [new("common", "font_scale", "Number", "1.1")], [new("{selection}"), new("{victory}")]);
        public OverlaySettings LoadDefaults() => _defaults;
        public void SaveDefaults(OverlaySettings settings) => _defaults = settings;
        public OverlaySettings Load() => Missing ? throw new InvalidOperationException("Prepare a run before editing its overlay settings.") :
            new(new RunId(Guid.NewGuid()), 1, "revision", "Zweihander", "Two Gods",
                [new("common", "font_scale", "Number", "1.1")],
                [new("{selection}"), new("{victory}"), new("Deaths: {deaths}"), new("{weapon_count}", false)], "25/729");
        public void Save(OverlaySettings settings)
        {
            if (FailSave) throw new RunConflictException("Reload settings before saving.");
        }
    }
}
