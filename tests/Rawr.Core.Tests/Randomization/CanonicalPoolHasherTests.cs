using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Xunit;

namespace Rawr.Core.Tests.Randomization;

public sealed class CanonicalPoolHasherTests
{
    [Fact]
    public void Hash_uses_ordinal_key_order_and_sorted_affinity_tokens()
    {
        ChallengeItem weapon = Item(
            "weapon:100",
            ChallengeItemKind.Weapon,
            "Straight Sword",
            PrimaryStat.Strength,
            PrimaryStat.Dexterity);
        ChallengeItem incantation = Item(
            "incantation:200",
            ChallengeItemKind.Incantation,
            "Incantation",
            PrimaryStat.Faith);

        string hash = CanonicalPoolHasher.ComputeHash([weapon, incantation]);
        string reversedHash = CanonicalPoolHasher.ComputeHash([incantation, weapon]);

        Assert.Equal("3418bd7d2a4f35198549880231d25de91dc394669c2b39337b7561120094b583", hash);
        Assert.Equal(hash, reversedHash);
    }

    [Fact]
    public void Hash_escapes_canonical_field_separators()
    {
        ChallengeItem tab = Item("weapon:100", ChallengeItemKind.Weapon, "A\tB");
        ChallengeItem slashAndT = Item("weapon:100", ChallengeItemKind.Weapon, "A\\tB");

        Assert.NotEqual(
            CanonicalPoolHasher.ComputeHash([tab]),
            CanonicalPoolHasher.ComputeHash([slashAndT]));
    }

    private static ChallengeItem Item(
        string key,
        ChallengeItemKind kind,
        string className,
        params PrimaryStat[] affinities) =>
        new(new ItemKey(key), key, kind, className, affinities);
}
