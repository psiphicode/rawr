using System.Collections.ObjectModel;
using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public sealed record DrawRequest
{
    public DrawRequest(
        PoolMode poolMode,
        ClassSelectionMode classSelectionMode = ClassSelectionMode.AnyClass,
        string? specificClass = null,
        StatSelectionMode statSelectionMode = StatSelectionMode.None,
        PrimaryStat? selectedStat = null,
        IEnumerable<ItemKey>? activeItemKeys = null,
        IEnumerable<ItemKey>? completedItemKeys = null,
        IEnumerable<ItemKey>? abandonedItemKeys = null)
    {
        if (!Enum.IsDefined(poolMode))
        {
            throw new ArgumentOutOfRangeException(nameof(poolMode), poolMode, "The pool mode is not supported.");
        }

        if (!Enum.IsDefined(classSelectionMode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(classSelectionMode),
                classSelectionMode,
                "The class selection mode is not supported.");
        }

        if (!Enum.IsDefined(statSelectionMode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(statSelectionMode),
                statSelectionMode,
                "The stat selection mode is not supported.");
        }

        PoolMode = poolMode;
        ClassSelectionMode = classSelectionMode;
        SpecificClass = NormalizeClass(classSelectionMode, specificClass);
        StatSelectionMode = statSelectionMode;
        SelectedStat = NormalizeStat(statSelectionMode, selectedStat);
        ActiveItemKeys = NormalizeKeys(activeItemKeys);
        CompletedItemKeys = NormalizeKeys(completedItemKeys);
        AbandonedItemKeys = NormalizeKeys(abandonedItemKeys);
    }

    public PoolMode PoolMode { get; }

    public ClassSelectionMode ClassSelectionMode { get; }

    public string? SpecificClass { get; }

    public StatSelectionMode StatSelectionMode { get; }

    public PrimaryStat? SelectedStat { get; }

    public IReadOnlyList<ItemKey> ActiveItemKeys { get; }

    public IReadOnlyList<ItemKey> CompletedItemKeys { get; }

    public IReadOnlyList<ItemKey> AbandonedItemKeys { get; }

    private static string? NormalizeClass(ClassSelectionMode mode, string? specificClass)
    {
        if (mode != ClassSelectionMode.SpecificClass)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(specificClass))
        {
            throw new ArgumentException("Specific Class mode requires a class name.", nameof(specificClass));
        }

        return specificClass.Trim();
    }

    private static PrimaryStat? NormalizeStat(StatSelectionMode mode, PrimaryStat? selectedStat)
    {
        if (mode == StatSelectionMode.None)
        {
            return null;
        }

        if (selectedStat is null || !Enum.IsDefined(selectedStat.Value))
        {
            throw new ArgumentException(
                $"{mode} stat mode requires a supported primary stat.",
                nameof(selectedStat));
        }

        return selectedStat;
    }

    private static IReadOnlyList<ItemKey> NormalizeKeys(IEnumerable<ItemKey>? keys)
    {
        if (keys is null)
        {
            return Array.Empty<ItemKey>();
        }

        var uniqueKeys = new HashSet<ItemKey>();
        foreach (ItemKey key in keys)
        {
            ArgumentNullException.ThrowIfNull(key);
            uniqueKeys.Add(key);
        }

        ItemKey[] orderedKeys = uniqueKeys
            .OrderBy(key => key.Value, StringComparer.Ordinal)
            .ToArray();
        return new ReadOnlyCollection<ItemKey>(orderedKeys);
    }
}
