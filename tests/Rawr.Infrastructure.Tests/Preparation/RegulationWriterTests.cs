using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Tests.Persistence;
using Rawr.ModBuilder;
using Xunit;
using Rawr.Core.Randomization;
using Rawr.Infrastructure.Catalogs;
using SoulsFormats;

namespace Rawr.Infrastructure.Tests.Preparation;

public sealed class RegulationWriterTests
{
    [LocalRegulationTheory]
    [InlineData("Longsword", false, 2)]
    [InlineData("Carian Slicer", false, 1)]
    [InlineData("Storm Blade", false, 5)]
    [InlineData("Storm Blade", true, 6)]
    public void Real_baseline_round_trip_changes_only_the_award_tables(string name, bool supportingWeapon, int category)
    {
        string baseline = Environment.GetEnvironmentVariable("RAWR_TEST_REGULATION_BASELINE")!;
        string output = Path.Combine(Path.GetTempPath(), "rawr-regulation-" + Guid.NewGuid(), "regulation.bin");
        var item = new ProductionChallengeItemCatalog().Items.Single(x => x.DisplayName == name);
        var audit = new DrawAudit(HmacCounterRandom.AlgorithmId, new string('0',64), new CatalogVersion("test"), new DrawRequest(PoolMode.WeaponsAndOffensiveSpells), CanonicalPoolHasher.ComputeHash([item]), item.Key, 0);
        var run = new RunSnapshot(RunId.New(), item, audit, RunLifecycle.Active, RunBuildState.Staging, DateTimeOffset.UtcNow, 1,
            supportingWeapon ? new StartingWeapon(2000000, "Longsword", "Straight swords") : null, VictoryCondition.TwoGods);
        try
        {
            var original = SFUtil.DecryptERRegulation(baseline);
            new RegulationWriter().Write(baseline, output, run);
            var result = SFUtil.DecryptERRegulation(output);
            var lot = RegulationWriter.Read(RegulationWriter.Find(result, "ItemLotParam_map"), "ItemLotParam")[8000];
            Assert.Equal(category, lot["lotItemCategory01"].Value);
            Assert.Equal(StartingItemPreparation.From(run).AwardItemId, lot["lotItemId01"].Value);
            AssertOtherRowsEqual(original, result, "ItemLotParam_map", "ItemLotParam", 8000);
            foreach (var file in original.Files.Where(x => !x.Name.Contains("ItemLotParam_map") && !(supportingWeapon && x.Name.Contains("EquipParamCustomWeapon"))))
                Assert.True(file.Bytes.Span.SequenceEqual(result.Files.Single(x => x.Name == file.Name).Bytes.Span));
            if (supportingWeapon)
            {
                AssertOtherRowsEqual(original, result, "EquipParamCustomWeapon", "EquipParamCustomWeapon", 3008000);
                var custom = RegulationWriter.Read(RegulationWriter.Find(result, "EquipParamCustomWeapon"), "EquipParamCustomWeapon")[3008000];
                Assert.Equal(2000000, custom["baseWepId"].Value);
                Assert.Equal(21000, custom["gemId"].Value);
            }
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(output))) Directory.Delete(Path.GetDirectoryName(output)!, true); }
    }

    private static void AssertOtherRowsEqual(BND4 before, BND4 after, string table, string definition, int changedRow)
    {
        var original = RegulationWriter.Read(RegulationWriter.Find(before, table), definition);
        var result = RegulationWriter.Read(RegulationWriter.Find(after, table), definition);
        Assert.Equal(original.Rows.Select(row => row.ID), result.Rows.Select(row => row.ID));
        var actual = result.Rows.ToDictionary(row => row.ID);
        foreach (var row in original.Rows.Where(row => row.ID != changedRow))
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(row.Cells.Select(cell => cell.Value)),
                System.Text.Json.JsonSerializer.Serialize(actual[row.ID].Cells.Select(cell => cell.Value)));
    }

    [Fact]
    public void Development_fixture_identity_cannot_be_written_to_a_regulation()
    {
        Assert.Throws<InvalidOperationException>(() => new RegulationWriter().Write("missing", "output", CanonicalJsonTests.Snapshot()));
    }
}

public sealed class LocalRegulationTheoryAttribute : TheoryAttribute
{
    public LocalRegulationTheoryAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RAWR_TEST_REGULATION_BASELINE")))
            Skip = "Set RAWR_TEST_REGULATION_BASELINE to a local game regulation; game files are not distributed as fixtures.";
    }
}
