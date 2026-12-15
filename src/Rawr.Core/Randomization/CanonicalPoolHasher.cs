using System.Security.Cryptography;
using System.Text;
using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public static class CanonicalPoolHasher
{
    public static string ComputeHash(IEnumerable<ChallengeItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        ChallengeItem[] orderedItems = items
            .Select(item => item ?? throw new ArgumentException("The eligible pool cannot contain a null item.", nameof(items)))
            .OrderBy(item => item.Key.Value, StringComparer.Ordinal)
            .ToArray();

        var canonical = new StringBuilder();
        foreach (ChallengeItem item in orderedItems)
        {
            string affinities = string.Join(
                ',',
                item.Affinities
                    .Select(PrimaryStatToken)
                    .OrderBy(value => value, StringComparer.Ordinal));

            canonical
                .Append(Escape(item.Key.Value))
                .Append('\t')
                .Append(ChallengeItemKindToken(item.Kind))
                .Append('\t')
                .Append(Escape(item.ClassName))
                .Append('\t')
                .Append(affinities)
                .Append('\n');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ChallengeItemKindToken(ChallengeItemKind kind) =>
        kind switch
        {
            ChallengeItemKind.Weapon => "weapon",
            ChallengeItemKind.Sorcery => "sorcery",
            ChallengeItemKind.Incantation => "incantation",
            ChallengeItemKind.AshOfWar => "ashOfWar",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported challenge item kind."),
        };

    private static string PrimaryStatToken(PrimaryStat stat) =>
        stat switch
        {
            PrimaryStat.Strength => "strength",
            PrimaryStat.Dexterity => "dexterity",
            PrimaryStat.Intelligence => "intelligence",
            PrimaryStat.Faith => "faith",
            PrimaryStat.Arcane => "arcane",
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Unsupported primary stat."),
        };

    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            escaped.Append(character switch
            {
                '\\' => "\\\\",
                '\t' => "\\t",
                '\r' => "\\r",
                '\n' => "\\n",
                _ => character.ToString(),
            });
        }

        return escaped.ToString();
    }
}
