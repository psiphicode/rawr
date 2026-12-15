using Rawr.Core.ChallengeItems;
using Xunit;

namespace Rawr.Core.Tests.ChallengeItems;

public sealed class ChallengeItemTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Item_key_must_be_nonblank(string value)
    {
        Assert.Throws<ArgumentException>(() => new ItemKey(value));
    }

    [Fact]
    public void Item_key_has_ordinal_value_equality()
    {
        Assert.Equal(new ItemKey("weapon:100"), new ItemKey("weapon:100"));
        Assert.NotEqual(new ItemKey("weapon:100"), new ItemKey("Weapon:100"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Catalog_version_must_be_nonblank(string value)
    {
        Assert.Throws<ArgumentException>(() => new CatalogVersion(value));
    }

    [Fact]
    public void Catalog_version_has_ordinal_value_equality()
    {
        Assert.Equal(new CatalogVersion("2026.08"), new CatalogVersion("2026.08"));
        Assert.NotEqual(new CatalogVersion("2026.08"), new CatalogVersion("2026.08-preview"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Challenge_item_display_name_must_be_nonblank(string displayName)
    {
        Assert.Throws<ArgumentException>(() => CreateItem(displayName: displayName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Challenge_item_class_name_must_be_nonblank(string className)
    {
        Assert.Throws<ArgumentException>(() => CreateItem(className: className));
    }

    [Fact]
    public void Challenge_item_requires_one_supported_kind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateItem(kind: (ChallengeItemKind)999));
    }

    [Fact]
    public void Challenge_item_rejects_a_default_item_key()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChallengeItem(
                default!,
                "Longsword",
                ChallengeItemKind.Weapon,
                "Straight Sword",
                [PrimaryStat.Strength]));
    }

    [Theory]
    [InlineData(ChallengeItemKind.Sorcery)]
    [InlineData(ChallengeItemKind.Incantation)]
    public void Offensive_spell_kinds_are_supported(ChallengeItemKind kind)
    {
        ChallengeItem item = CreateItem(kind: kind, className: kind.ToString());

        Assert.Equal(kind, item.Kind);
    }

    [Fact]
    public void Affinities_are_defensively_copied_and_read_only()
    {
        var source = new HashSet<PrimaryStat> { PrimaryStat.Strength };
        ChallengeItem item = CreateItem(affinities: source);

        source.Add(PrimaryStat.Arcane);

        Assert.Equal([PrimaryStat.Strength], item.Affinities);
        Assert.IsNotType<HashSet<PrimaryStat>>(item.Affinities);
    }

    [Fact]
    public void Affinities_reject_undefined_primary_stats()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreateItem(affinities: [(PrimaryStat)999]));
    }

    private static ChallengeItem CreateItem(
        string displayName = "Longsword",
        ChallengeItemKind kind = ChallengeItemKind.Weapon,
        string className = "Straight Sword",
        IEnumerable<PrimaryStat>? affinities = null) =>
        new(
            new ItemKey("weapon:1000000"),
            displayName,
            kind,
            className,
            affinities ?? [PrimaryStat.Strength, PrimaryStat.Dexterity]);
}
