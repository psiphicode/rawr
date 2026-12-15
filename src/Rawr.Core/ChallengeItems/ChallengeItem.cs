namespace Rawr.Core.ChallengeItems;

public sealed record ChallengeItem
{
    public ChallengeItem(
        ItemKey key,
        string displayName,
        ChallengeItemKind kind,
        string className,
        IEnumerable<PrimaryStat> affinities)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(className);

        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("A challenge item display name cannot be blank.", nameof(displayName));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "A challenge item must have one supported kind.");
        }

        if (string.IsNullOrWhiteSpace(className))
        {
            throw new ArgumentException("A challenge item class name cannot be blank.", nameof(className));
        }

        Key = key;
        DisplayName = displayName;
        Kind = kind;
        ClassName = className;
        Affinities = StatAffinity.Freeze(affinities);
    }

    public ItemKey Key { get; }

    public string DisplayName { get; }

    public ChallengeItemKind Kind { get; }

    public string ClassName { get; }

    public IReadOnlySet<PrimaryStat> Affinities { get; }
}
