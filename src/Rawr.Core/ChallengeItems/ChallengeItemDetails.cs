using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace Rawr.Core.ChallengeItems;

/// <summary>Catalog display data. Run identity and persisted audits do not depend on it.</summary>
public sealed class ChallengeItemDetails
{
    public ChallengeItemDetails(IReadOnlyDictionary<PrimaryStat, int> requirements, decimal? weight,
        IEnumerable<string> damageTypes, IEnumerable<string> casting, IEnumerable<string> ammunition,
        IEnumerable<string> compatibleWeaponTypes)
    {
        ArgumentNullException.ThrowIfNull(requirements);
        if (requirements.Any(x => !Enum.IsDefined(x.Key) || x.Value <= 0))
            throw new ArgumentException("Requirements must contain supported stats with positive values.", nameof(requirements));
        if (weight is <= 0) throw new ArgumentOutOfRangeException(nameof(weight));
        Requirements = requirements.ToFrozenDictionary();
        Weight = weight;
        DamageTypes = Freeze(damageTypes);
        Casting = Freeze(casting);
        Ammunition = Freeze(ammunition);
        CompatibleWeaponTypes = Freeze(compatibleWeaponTypes);
    }

    public IReadOnlyDictionary<PrimaryStat, int> Requirements { get; }
    public decimal? Weight { get; }
    public IReadOnlyList<string> DamageTypes { get; }
    public IReadOnlyList<string> Casting { get; }
    public IReadOnlyList<string> Ammunition { get; }
    public IReadOnlyList<string> CompatibleWeaponTypes { get; }

    private static ReadOnlyCollection<string> Freeze(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        string[] entries = values.ToArray();
        if (entries.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Detail labels cannot be blank.", nameof(values));
        return Array.AsReadOnly(entries.Distinct(StringComparer.Ordinal).ToArray());
    }
}
