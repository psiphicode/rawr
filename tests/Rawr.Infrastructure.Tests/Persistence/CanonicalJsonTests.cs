using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Persistence;
using Xunit;

namespace Rawr.Infrastructure.Tests.Persistence;

public sealed class CanonicalJsonTests
{
    [Theory]
    [InlineData(VictoryCondition.AnyPercent)]
    [InlineData(VictoryCondition.TwoGods)]
    [InlineData(VictoryCondition.AllRemembrances)]
    [InlineData(VictoryCondition.FourGods)]
    public void Victory_condition_survives_canonical_and_lifecycle_changes(VictoryCondition condition)
    {
        var source = Snapshot().WithVictoryCondition(condition);
        var restored = CanonicalJson.DeserializeRunSnapshot(CanonicalJson.SerializeRunSnapshot(source));
        Assert.Equal(condition, restored.VictoryCondition);
        Assert.Equal(condition, restored.Complete().VictoryCondition);
        Assert.Equal(condition, restored.Abandon().VictoryCondition);
        Assert.Throws<RunConflictException>(() => restored.Complete().WithVictoryCondition(condition));
        string invalid = CanonicalJson.SerializeRunSnapshot(source).Replace(condition.ToString(), "UnsupportedGoal", StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(invalid));
    }

    [Theory]
    [InlineData(PoolMode.SorceriesOnly, ChallengeItemKind.Sorcery)]
    [InlineData(PoolMode.IncantationsOnly, ChallengeItemKind.Incantation)]
    [InlineData(PoolMode.AshesOfWarOnly, ChallengeItemKind.AshOfWar)]
    public void New_type_selections_survive_a_canonical_round_trip(PoolMode pool, ChallengeItemKind kind)
    {
        var item = new ChallengeItem(new ItemKey("item:1"), "Choice", kind, kind.ToString(), []);
        var audit = new DrawAudit(HmacCounterRandom.AlgorithmId, new string('0', 64), new CatalogVersion("types"),
            new DrawRequest(pool), CanonicalPoolHasher.ComputeHash([item]), item.Key, 0);
        var run = new RunSnapshot(RunId.New(), item, audit, RunLifecycle.Active, RunBuildState.Pending,
            new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero), 0,
            kind == ChallengeItemKind.AshOfWar ? new StartingWeapon(2000000, "Longsword", "Straight swords") : null);
        var restored = CanonicalJson.DeserializeRunSnapshot(CanonicalJson.SerializeRunSnapshot(run));
        Assert.Equal(kind, restored.Item.Kind);
        Assert.Equal(pool, restored.Audit.NormalizedFilters.PoolMode);
        Assert.Equal(run.StartingWeapon, restored.StartingWeapon);
    }

    [Fact]
    public void Serializes_run_snapshots_as_stable_canonical_json()
    {
        RunSnapshot snapshot = Snapshot();

        string json = CanonicalJson.SerializeRunSnapshot(snapshot);

        Assert.Equal("{\"audit\":{\"algorithmId\":\"hmac-sha256-rejection-v1\",\"catalogVersion\":\"catalog-1\",\"eligiblePoolHash\":\"c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30\",\"normalizedFilters\":{\"abandonedItemKeys\":[\"weapon:2\"],\"activeItemKeys\":[\"weapon:3\"],\"classSelectionMode\":\"specificClass\",\"completedItemKeys\":[\"weapon:1\"],\"poolMode\":\"weaponsOnly\",\"selectedStat\":\"strength\",\"specificClass\":\"Knight\",\"statSelectionMode\":\"require\"},\"seedHex\":\"000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f\",\"selectedKey\":\"weapon:100\",\"selectedTicketIndex\":4},\"buildState\":\"pending\",\"createdAtUtc\":\"2026-08-14T15:00:00.0000000+00:00\",\"id\":\"11111111-1111-1111-1111-111111111111\",\"item\":{\"affinities\":[\"faith\",\"strength\"],\"className\":\"Great Sword\",\"displayName\":\"Zweihander\",\"key\":\"weapon:100\",\"kind\":\"weapon\"},\"lifecycle\":\"active\",\"version\":1}", json);
        RunSnapshot roundTripped = CanonicalJson.DeserializeRunSnapshot(json);
        Assert.Equal(snapshot.Id, roundTripped.Id);
        Assert.Equal(snapshot.Item.Key, roundTripped.Item.Key);
        Assert.Equal(snapshot.Item.Affinities.OrderBy(value => value), roundTripped.Item.Affinities.OrderBy(value => value));
        Assert.Equal(CanonicalJson.SerializeDrawAudit(snapshot.Audit), CanonicalJson.SerializeDrawAudit(roundTripped.Audit));
        Assert.Equal(snapshot.Lifecycle, roundTripped.Lifecycle);
        Assert.Equal(snapshot.BuildState, roundTripped.BuildState);
        Assert.Equal(snapshot.CreatedAtUtc, roundTripped.CreatedAtUtc);
        Assert.Equal(snapshot.Version, roundTripped.Version);
    }

    [Fact]
    public void Rejects_noncanonical_json_during_strict_round_trip_parsing()
    {
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot("{\"version\":1}"));
    }

    [Fact]
    public void Strict_parsing_rejects_unknown_reordered_and_duplicate_properties()
    {
        string canonical = CanonicalJson.SerializeRunSnapshot(Snapshot());
        string unknown = canonical.Replace("{\"audit\":", "{\"unknown\":true,\"audit\":", StringComparison.Ordinal);
        string reordered = canonical
            .Replace("{\"audit\":", "{\"buildState\":\"pending\",\"audit\":", StringComparison.Ordinal)
            .Replace("},\"buildState\":\"pending\",\"createdAtUtc\"", "},\"createdAtUtc\"", StringComparison.Ordinal);
        string duplicateProperty = canonical.Replace("\"version\":1}", "\"version\":1,\"version\":1}", StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(unknown));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(reordered));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(duplicateProperty));
    }

    [Fact]
    public void Strict_parsing_rejects_unknown_tokens_noncanonical_sets_non_utc_timestamps_and_malformed_numbers()
    {
        string canonical = CanonicalJson.SerializeRunSnapshot(Snapshot());
        string unknownToken = canonical.Replace("\"kind\":\"weapon\"", "\"kind\":\"unknown\"", StringComparison.Ordinal);
        string reorderedSet = canonical.Replace("[\"faith\",\"strength\"]", "[\"strength\",\"faith\"]", StringComparison.Ordinal);
        string duplicateSet = canonical.Replace("[\"faith\",\"strength\"]", "[\"faith\",\"faith\",\"strength\"]", StringComparison.Ordinal);
        string nonUtcTimestamp = canonical.Replace("2026-08-14T15:00:00.0000000+00:00", "2026-08-14T15:00:00.0000000+01:00", StringComparison.Ordinal);
        string malformedNumber = canonical.Replace("\"selectedTicketIndex\":4", "\"selectedTicketIndex\":4.5", StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(unknownToken));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(reorderedSet));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(duplicateSet));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(nonUtcTimestamp));
        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeRunSnapshot(malformedNumber));
    }

    [Theory]
    [InlineData("\"algorithmId\":\"hmac-sha256-rejection-v1\"", "\"algorithmId\":\"wrong-algorithm\"")]
    [InlineData("\"seedHex\":\"000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f\"", "\"seedHex\":\"0011\"")]
    [InlineData("\"seedHex\":\"000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f\"", "\"seedHex\":\"000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F\"")]
    [InlineData("\"seedHex\":\"000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f\"", "\"seedHex\":\"gg0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f\"")]
    [InlineData("\"eligiblePoolHash\":\"c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30\"", "\"eligiblePoolHash\":\"abc\"")]
    [InlineData("\"eligiblePoolHash\":\"c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30\"", "\"eligiblePoolHash\":\"C7400065DBCC8A49FE575BE526BF981AF399DF1CFC97941F7642538C79819D30\"")]
    [InlineData("\"eligiblePoolHash\":\"c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30\"", "\"eligiblePoolHash\":\"gg400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30\"")]
    [InlineData("\"selectedTicketIndex\":4", "\"selectedTicketIndex\":-1")]
    public void Audit_deserialization_rejects_semantically_invalid_canonical_values(string valid, string invalid)
    {
        string json = CanonicalJson.SerializeDrawAudit(Snapshot().Audit)
            .Replace(valid, invalid, StringComparison.Ordinal);

        Assert.ThrowsAny<ArgumentException>(() => CanonicalJson.DeserializeDrawAudit(json));
    }

    [Theory]
    [InlineData("algorithmId")]
    [InlineData("catalogVersion")]
    [InlineData("eligiblePoolHash")]
    [InlineData("normalizedFilters")]
    [InlineData("seedHex")]
    [InlineData("selectedKey")]
    public void Audit_deserialization_rejects_null_required_values(string propertyName)
    {
        string json = CanonicalJson.SerializeDrawAudit(Snapshot().Audit);
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
        string value = document.RootElement.GetProperty(propertyName).GetRawText();
        string invalid = json.Replace($"\"{propertyName}\":{value}", $"\"{propertyName}\":null", StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => CanonicalJson.DeserializeDrawAudit(invalid));
    }

    internal static RunSnapshot Snapshot() => new(
        new RunId(Guid.Parse("11111111-1111-1111-1111-111111111111")),
        new ChallengeItem(
            new ItemKey("weapon:100"),
            "Zweihander",
            ChallengeItemKind.Weapon,
            "Great Sword",
            [PrimaryStat.Strength, PrimaryStat.Faith]),
        new DrawAudit(
            HmacCounterRandom.AlgorithmId,
            "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f",
            new CatalogVersion("catalog-1"),
            new DrawRequest(
                PoolMode.WeaponsOnly,
                ClassSelectionMode.SpecificClass,
                "Knight",
                StatSelectionMode.Require,
                PrimaryStat.Strength,
                [new ItemKey("weapon:3")],
                [new ItemKey("weapon:1")],
                [new ItemKey("weapon:2")]),
            "c7400065dbcc8a49fe575be526bf981af399df1cfc97941f7642538c79819d30",
            new ItemKey("weapon:100"),
            4),
        RunLifecycle.Active,
        RunBuildState.Pending,
        new DateTimeOffset(2026, 8, 14, 15, 0, 0, TimeSpan.Zero),
        1);
}
