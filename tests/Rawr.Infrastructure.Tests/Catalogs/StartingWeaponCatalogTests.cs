using Rawr.Core.ChallengeItems;
using Rawr.Infrastructure.Catalogs;
using Xunit;

namespace Rawr.Infrastructure.Tests.Catalogs;

public sealed class StartingWeaponCatalogTests
{
    [Fact]
    public void Bundled_choices_obey_weapon_type_and_individual_mount_restrictions()
    {
        var catalog = new StartingWeaponCatalog();
        var barrage = catalog.GetCompatibleWeapons(Ash(40100));
        Assert.NotEmpty(barrage);
        Assert.All(barrage, x => Assert.Equal("Light bows", x.ClassName));
        var storm = catalog.GetCompatibleWeapons(Ash(21000));
        Assert.Contains(storm, x => x.WeaponId == 2000000 && x.DisplayName == "Longsword");
        Assert.DoesNotContain(storm, x => x.DisplayName == "Sword of Night and Flame");
        Assert.DoesNotContain(storm, x => x.DisplayName == "Lizard Greatsword");
        Assert.Empty(catalog.GetCompatibleWeapons(Ash(999999999)));
    }
    private static ChallengeItem Ash(int id) => new(new ItemKey($"ashOfWar:{id}"), "Ash", ChallengeItemKind.AshOfWar, "Ash of war", []);
}
