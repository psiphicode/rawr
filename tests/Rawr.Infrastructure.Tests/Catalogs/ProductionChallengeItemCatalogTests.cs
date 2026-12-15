using Rawr.Core.ChallengeItems;
using Rawr.Infrastructure.Catalogs;
using Xunit;

namespace Rawr.Infrastructure.Tests.Catalogs;

public sealed class ProductionChallengeItemCatalogTests
{
    [Fact]
    public void Loads_all_approved_choices_with_parameter_identities()
    {
        var catalog = new ProductionChallengeItemCatalog();
        Assert.Equal(705, catalog.Items.Count);
        Assert.Equal(455, catalog.Items.Count(x => x.Kind == ChallengeItemKind.Weapon));
        Assert.Equal(72, catalog.Items.Count(x => x.Kind == ChallengeItemKind.Sorcery));
        Assert.Equal(86, catalog.Items.Count(x => x.Kind == ChallengeItemKind.Incantation));
        Assert.Equal(92, catalog.Items.Count(x => x.Kind == ChallengeItemKind.AshOfWar));
        Assert.Equal(705, catalog.Items.Select(x => x.Key).Distinct().Count());
        Assert.DoesNotContain(catalog.Items, item => item.ClassName is "Glintstone staves" or "Sacred seals");
        Assert.Equal("Idus Sword", catalog.Get(new ItemKey("EquipParamWeapon:67530000")).DisplayName);
        Assert.Equal("Dagger", catalog.Get(new ItemKey("EquipParamWeapon:1000000")).DisplayName);
        Assert.Equal("Longsword", catalog.Get(new ItemKey("EquipParamWeapon:2000000")).DisplayName);
        Assert.Throws<KeyNotFoundException>(() => catalog.Get(new ItemKey("weapon:1000000")));
    }

    [Fact]
    public void Metadata_contains_only_meaningful_requirements_and_compatible_types()
    {
        var catalog = new ProductionChallengeItemCatalog();
        var slicer = catalog.Items.Single(x => x.DisplayName == "Carian Slicer");
        var details = catalog.GetDetails(slicer.Key)!;
        Assert.Equal(14, details.Requirements[PrimaryStat.Intelligence]);
        Assert.Single(details.Requirements);
        Assert.Null(details.Weight);
        Assert.Empty(details.Casting);
        var barrage = catalog.Items.Single(x => x.DisplayName == "Barrage");
        Assert.Equal(["Light bows"], catalog.GetDetails(barrage.Key)!.CompatibleWeaponTypes);
        Assert.Empty(catalog.GetDetails(barrage.Key)!.Requirements);
        var sword = catalog.GetDetails(new ItemKey("EquipParamWeapon:2000000"))!;
        Assert.Empty(sword.Casting);
        Assert.Empty(sword.Ammunition);
        Assert.True(sword.Weight > 0);
        Assert.All(catalog.Items, item => Assert.All(catalog.GetDetails(item.Key)!.Requirements.Values, value => Assert.True(value > 0)));
    }
}
