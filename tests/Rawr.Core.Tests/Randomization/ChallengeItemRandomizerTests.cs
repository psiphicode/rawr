using System.Collections.ObjectModel;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Xunit;

namespace Rawr.Core.Tests.Randomization;

public sealed class ChallengeItemRandomizerTests
{
    [Theory]
    [InlineData(PoolMode.SorceriesOnly, ChallengeItemKind.Sorcery)]
    [InlineData(PoolMode.IncantationsOnly, ChallengeItemKind.Incantation)]
    [InlineData(PoolMode.AshesOfWarOnly, ChallengeItemKind.AshOfWar)]
    public void Specific_type_pools_only_draw_the_requested_kind(PoolMode pool, ChallengeItemKind kind)
    {
        var items = Enum.GetValues<ChallengeItemKind>().Select(k => new ChallengeItem(
            new ItemKey($"{k}:1"), k.ToString(), k, k.ToString(), [])).ToArray();
        var randomizer = new ChallengeItemRandomizer(new TestCatalog(new CatalogVersion("kinds"), items));
        var draw = Assert.IsType<ChallengeItemDrawn>(randomizer.Draw(new DrawRequest(pool), new byte[32]));
        Assert.Equal(kind, draw.Item.Kind);
        Assert.Single(randomizer.GetEligibility(new DrawRequest(pool)).Candidates);
    }

    private static readonly ChallengeItem Longsword = Item(
        "weapon:100",
        ChallengeItemKind.Weapon,
        "Straight Sword",
        PrimaryStat.Strength,
        PrimaryStat.Dexterity);

    private static readonly ChallengeItem Dagger = Item(
        "weapon:200",
        ChallengeItemKind.Weapon,
        "Dagger",
        PrimaryStat.Dexterity);

    private static readonly ChallengeItem Sorcery = Item(
        "sorcery:100",
        ChallengeItemKind.Sorcery,
        "Sorcery",
        PrimaryStat.Intelligence);

    private static readonly ChallengeItem Incantation = Item(
        "incantation:200",
        ChallengeItemKind.Incantation,
        "Incantation",
        PrimaryStat.Faith);

    private static readonly IReadOnlyList<ChallengeItem> AllItems =
        new ReadOnlyCollection<ChallengeItem>([Dagger, Sorcery, Longsword, Incantation]);

    [Theory]
    [InlineData(PoolMode.WeaponsOnly, "weapon:100,weapon:200")]
    [InlineData(
        PoolMode.WeaponsAndOffensiveSpells,
        "incantation:200,sorcery:100,weapon:100,weapon:200")]
    [InlineData(PoolMode.OffensiveSpellsOnly, "incantation:200,sorcery:100")]
    public void Pool_modes_select_the_expected_item_kinds(PoolMode mode, string expectedKeys)
    {
        var randomizer = Randomizer();

        EligibilityResult result = randomizer.GetEligibility(new DrawRequest(poolMode: mode));

        Assert.Equal(expectedKeys, JoinedKeys(result));
    }

    [Fact]
    public void Any_class_keeps_every_pool_candidate()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                classSelectionMode: ClassSelectionMode.AnyClass));

        Assert.Equal("weapon:100,weapon:200", JoinedKeys(result));
    }

    [Fact]
    public void Specific_class_is_trimmed_and_compared_ordinally_without_case()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                classSelectionMode: ClassSelectionMode.SpecificClass,
                specificClass: " straight sword "));

        Assert.Equal("weapon:100", JoinedKeys(result));
        Assert.Equal("straight sword", result.Filters.SpecificClass);
    }

    [Fact]
    public void Unused_class_excludes_classes_containing_completed_items()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                classSelectionMode: ClassSelectionMode.UnusedClass,
                completedItemKeys: [Longsword.Key]));

        Assert.Equal("weapon:200", JoinedKeys(result));
    }

    [Fact]
    public void Unused_class_draw_selects_a_class_before_selecting_an_item()
    {
        ChallengeItem firstLargeClassItem = Item(
            "weapon:050",
            ChallengeItemKind.Weapon,
            "Large Class");
        ChallengeItem secondLargeClassItem = Item(
            "weapon:060",
            ChallengeItemKind.Weapon,
            "Large Class");
        ChallengeItem smallClassItem = Item(
            "weapon:900",
            ChallengeItemKind.Weapon,
            "Small Class");
        ChallengeItemRandomizer randomizer = Randomizer(
            [firstLargeClassItem, secondLargeClassItem, smallClassItem]);
        var request = new DrawRequest(
            poolMode: PoolMode.WeaponsOnly,
            classSelectionMode: ClassSelectionMode.UnusedClass);

        ChallengeItemDrawn result = Assert.IsType<ChallengeItemDrawn>(
            randomizer.Draw(request, Seed()));

        Assert.Equal(smallClassItem.Key, result.Item.Key);
        Assert.Equal(0, result.Audit.SelectedTicketIndex);
    }

    [Fact]
    public void Stat_none_gives_every_candidate_one_ticket()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                statSelectionMode: StatSelectionMode.None));

        Assert.Equal([1, 1], result.Candidates.Select(candidate => candidate.TicketCount));
    }

    [Fact]
    public void Stat_favor_gives_matching_candidates_three_tickets()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                statSelectionMode: StatSelectionMode.Favor,
                selectedStat: PrimaryStat.Strength));

        Assert.Equal([3, 1], result.Candidates.Select(candidate => candidate.TicketCount));
        Assert.Equal(4, result.TotalTickets);
    }

    [Fact]
    public void Stat_require_removes_nonmatching_candidates()
    {
        EligibilityResult result = Randomizer().GetEligibility(
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                statSelectionMode: StatSelectionMode.Require,
                selectedStat: PrimaryStat.Strength));

        Assert.Equal("weapon:100", JoinedKeys(result));
        Assert.Equal(1, result.Candidates[0].TicketCount);
    }

    [Fact]
    public void Active_completed_and_abandoned_items_are_excluded_until_restored()
    {
        var randomizer = Randomizer();
        var excluded = new DrawRequest(
            poolMode: PoolMode.WeaponsAndOffensiveSpells,
            activeItemKeys: [Longsword.Key],
            completedItemKeys: [Dagger.Key],
            abandonedItemKeys: [Sorcery.Key]);
        var restored = new DrawRequest(
            poolMode: PoolMode.WeaponsAndOffensiveSpells,
            activeItemKeys: [Longsword.Key],
            completedItemKeys: [Dagger.Key],
            abandonedItemKeys: []);

        Assert.Equal("incantation:200", JoinedKeys(randomizer.GetEligibility(excluded)));
        Assert.Equal(
            "incantation:200,sorcery:100",
            JoinedKeys(randomizer.GetEligibility(restored)));
    }

    [Fact]
    public void Request_normalizes_optional_filters_and_exclusion_key_order()
    {
        var request = new DrawRequest(
            poolMode: PoolMode.WeaponsOnly,
            classSelectionMode: ClassSelectionMode.AnyClass,
            specificClass: "ignored",
            statSelectionMode: StatSelectionMode.None,
            selectedStat: PrimaryStat.Arcane,
            activeItemKeys:
            [
                new ItemKey("unused:z"),
                new ItemKey("unused:a"),
                new ItemKey("unused:z"),
            ]);

        Assert.Null(request.SpecificClass);
        Assert.Null(request.SelectedStat);
        Assert.Equal(["unused:a", "unused:z"], request.ActiveItemKeys.Select(key => key.Value));
    }

    [Fact]
    public void Request_rejects_incomplete_specific_class_and_stat_filters()
    {
        Assert.Throws<ArgumentException>(() =>
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                classSelectionMode: ClassSelectionMode.SpecificClass));
        Assert.Throws<ArgumentException>(() =>
            new DrawRequest(
                poolMode: PoolMode.WeaponsOnly,
                statSelectionMode: StatSelectionMode.Favor));
    }

    [Fact]
    public void Empty_pool_returns_typed_result_with_normalized_filters()
    {
        var request = new DrawRequest(
            poolMode: PoolMode.WeaponsOnly,
            classSelectionMode: ClassSelectionMode.SpecificClass,
            specificClass: " Missing Class ");

        DrawResult result = Randomizer().Draw(request, Seed());

        NoEligibleChallengeItems empty = Assert.IsType<NoEligibleChallengeItems>(result);
        Assert.Equal("Missing Class", empty.Filters.SpecificClass);
    }

    [Fact]
    public void Draw_records_a_complete_reproducible_audit()
    {
        var request = new DrawRequest(
            poolMode: PoolMode.WeaponsAndOffensiveSpells,
            statSelectionMode: StatSelectionMode.Favor,
            selectedStat: PrimaryStat.Faith,
            activeItemKeys:
            [
                new ItemKey("unused:z"),
                new ItemKey("unused:a"),
                new ItemKey("unused:z"),
            ]);
        var firstRandomizer = Randomizer(AllItems);
        var secondRandomizer = Randomizer(AllItems.Reverse().ToArray());

        ChallengeItemDrawn first = Assert.IsType<ChallengeItemDrawn>(
            firstRandomizer.Draw(request, Seed()));
        ChallengeItemDrawn second = Assert.IsType<ChallengeItemDrawn>(
            secondRandomizer.Draw(request, Seed()));

        Assert.Equal("sorcery:100", first.Item.Key.Value);
        Assert.Equal(first.Item.Key, second.Item.Key);
        Assert.Equal(HmacCounterRandom.AlgorithmId, first.Audit.AlgorithmId);
        Assert.Equal(
            "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f",
            first.Audit.SeedHex);
        Assert.Equal(new CatalogVersion("fixture-2026.08"), first.Audit.CatalogVersion);
        Assert.Same(request, first.Audit.NormalizedFilters);
        Assert.Equal(
            "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30",
            first.Audit.EligiblePoolHash);
        Assert.Equal(first.Audit.EligiblePoolHash, second.Audit.EligiblePoolHash);
        Assert.Equal(new ItemKey("sorcery:100"), first.Audit.SelectedKey);
        Assert.Equal(3, first.Audit.SelectedTicketIndex);
    }

    [Theory]
    [InlineData("wrong-algorithm", "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "0011", "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F", "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "gg0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "abc", 0)]
    [InlineData("hmac-sha256-rejection-v1", "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "C7400065DBCC8A49FE575BE526BF981AF399DF1CFC97941F7642538C79819D30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "gg400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", 0)]
    [InlineData("hmac-sha256-rejection-v1", "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30", -1)]
    public void Audit_rejects_invalid_algorithm_seed_pool_hash_and_ticket(
        string algorithmId,
        string seedHex,
        string eligiblePoolHash,
        int selectedTicketIndex)
    {
        Assert.ThrowsAny<ArgumentException>(() => new DrawAudit(
            algorithmId,
            seedHex,
            new CatalogVersion("fixture-2026.08"),
            new DrawRequest(PoolMode.WeaponsOnly),
            eligiblePoolHash,
            new ItemKey("weapon:100"),
            selectedTicketIndex));
    }

    [Fact]
    public void Audit_rejects_null_required_values_and_exposes_only_getters()
    {
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            null!, SeedHex(), new CatalogVersion("fixture-2026.08"), new DrawRequest(PoolMode.WeaponsOnly), PoolHash(), new ItemKey("weapon:100"), 0));
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            HmacCounterRandom.AlgorithmId, null!, new CatalogVersion("fixture-2026.08"), new DrawRequest(PoolMode.WeaponsOnly), PoolHash(), new ItemKey("weapon:100"), 0));
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            HmacCounterRandom.AlgorithmId, SeedHex(), null!, new DrawRequest(PoolMode.WeaponsOnly), PoolHash(), new ItemKey("weapon:100"), 0));
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            HmacCounterRandom.AlgorithmId, SeedHex(), new CatalogVersion("fixture-2026.08"), null!, PoolHash(), new ItemKey("weapon:100"), 0));
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            HmacCounterRandom.AlgorithmId, SeedHex(), new CatalogVersion("fixture-2026.08"), new DrawRequest(PoolMode.WeaponsOnly), null!, new ItemKey("weapon:100"), 0));
        Assert.Throws<ArgumentNullException>(() => new DrawAudit(
            HmacCounterRandom.AlgorithmId, SeedHex(), new CatalogVersion("fixture-2026.08"), new DrawRequest(PoolMode.WeaponsOnly), PoolHash(), null!, 0));

        Assert.All(typeof(DrawAudit).GetProperties(), property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void Draw_and_audit_use_one_seed_snapshot_when_the_caller_array_changes()
    {
        byte[] seed = Seed();
        var catalog = new MutatingCatalog(
            new CatalogVersion("fixture-2026.08"),
            AllItems,
            () => seed[0] = byte.MaxValue);
        var randomizer = new ChallengeItemRandomizer(catalog);

        ChallengeItemDrawn result = Assert.IsType<ChallengeItemDrawn>(
            randomizer.Draw(
                new DrawRequest(poolMode: PoolMode.WeaponsAndOffensiveSpells),
                seed));

        Assert.Equal(
            "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f",
            result.Audit.SeedHex);
        Assert.Equal(byte.MaxValue, seed[0]);
    }

    private static ChallengeItemRandomizer Randomizer(IReadOnlyList<ChallengeItem>? items = null) =>
        new(new TestCatalog(new CatalogVersion("fixture-2026.08"), items ?? AllItems));

    private static string JoinedKeys(EligibilityResult result) =>
        string.Join(',', result.Candidates.Select(candidate => candidate.Item.Key.Value));

    private static byte[] Seed() => Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();

    private static string SeedHex() => Convert.ToHexString(Seed()).ToLowerInvariant();

    private static string PoolHash() => "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30";

    private static ChallengeItem Item(
        string key,
        ChallengeItemKind kind,
        string className,
        params PrimaryStat[] affinities) =>
        new(new ItemKey(key), key, kind, className, affinities);

    private sealed class TestCatalog : IChallengeItemCatalog
    {
        private readonly IReadOnlyDictionary<ItemKey, ChallengeItem> _itemsByKey;

        public TestCatalog(CatalogVersion version, IReadOnlyList<ChallengeItem> items)
        {
            Version = version;
            Items = new ReadOnlyCollection<ChallengeItem>(items.ToArray());
            _itemsByKey = Items.ToDictionary(item => item.Key);
        }

        public CatalogVersion Version { get; }

        public IReadOnlyList<ChallengeItem> Items { get; }

        public ChallengeItem Get(ItemKey key) => _itemsByKey[key];
    }

    private sealed class MutatingCatalog : IChallengeItemCatalog
    {
        private readonly IReadOnlyList<ChallengeItem> _items;
        private readonly IReadOnlyDictionary<ItemKey, ChallengeItem> _itemsByKey;
        private readonly Action _onItemsRead;

        public MutatingCatalog(
            CatalogVersion version,
            IReadOnlyList<ChallengeItem> items,
            Action onItemsRead)
        {
            Version = version;
            _items = new ReadOnlyCollection<ChallengeItem>(items.ToArray());
            _itemsByKey = _items.ToDictionary(item => item.Key);
            _onItemsRead = onItemsRead;
        }

        public CatalogVersion Version { get; }

        public IReadOnlyList<ChallengeItem> Items
        {
            get
            {
                _onItemsRead();
                return _items;
            }
        }

        public ChallengeItem Get(ItemKey key) => _itemsByKey[key];
    }
}
