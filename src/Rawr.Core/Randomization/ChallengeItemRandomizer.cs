using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public sealed class ChallengeItemRandomizer
{
    private readonly IChallengeItemCatalog _catalog;

    public ChallengeItemRandomizer(IChallengeItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    public EligibilityResult GetEligibility(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var excludedKeys = new HashSet<ItemKey>(request.ActiveItemKeys);
        excludedKeys.UnionWith(request.CompletedItemKeys);
        excludedKeys.UnionWith(request.AbandonedItemKeys);

        var completedKeys = new HashSet<ItemKey>(request.CompletedItemKeys);
        HashSet<string> usedClasses = _catalog.Items
            .Where(item => completedKeys.Contains(item.Key))
            .Select(item => item.ClassName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        IEnumerable<ChallengeItem> eligible = _catalog.Items
            .Where(item => IsInPool(item, request.PoolMode))
            .Where(item => !excludedKeys.Contains(item.Key))
            .Where(item => IsInSelectedClass(item, request, usedClasses));

        if (request.StatSelectionMode == StatSelectionMode.Require)
        {
            PrimaryStat selectedStat = request.SelectedStat!.Value;
            eligible = eligible.Where(item => item.Affinities.Contains(selectedStat));
        }

        EligibilityCandidate[] candidates = eligible
            .OrderBy(item => item.Key.Value, StringComparer.Ordinal)
            .Select(item => new EligibilityCandidate(item, TicketCount(item, request)))
            .ToArray();

        return new EligibilityResult(request, candidates);
    }

    public DrawResult Draw(DrawRequest request, byte[] seed)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(seed);

        byte[] seedSnapshot = seed.ToArray();
        var random = new HmacCounterRandom(seedSnapshot);
        EligibilityResult eligibility = GetEligibility(request);

        if (eligibility.Candidates.Count == 0)
        {
            return new NoEligibleChallengeItems(eligibility.Filters);
        }

        IReadOnlyList<EligibilityCandidate> selectionCandidates = eligibility.Candidates;
        if (request.ClassSelectionMode == ClassSelectionMode.UnusedClass)
        {
            string[] unusedClasses = eligibility.Candidates
                .Select(candidate => candidate.Item.ClassName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(className => className, StringComparer.OrdinalIgnoreCase)
                .ThenBy(className => className, StringComparer.Ordinal)
                .ToArray();
            int classIndex = random.NextInt32(unusedClasses.Length);
            string selectedClass = unusedClasses[classIndex];
            selectionCandidates = eligibility.Candidates
                .Where(candidate => candidate.Item.ClassName.Equals(
                    selectedClass,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        int totalSelectionTickets = selectionCandidates.Sum(candidate => candidate.TicketCount);
        int ticketIndex = random.NextInt32(totalSelectionTickets);
        ChallengeItem selectedItem = SelectTicket(selectionCandidates, ticketIndex);
        string poolHash = CanonicalPoolHasher.ComputeHash(
            eligibility.Candidates.Select(candidate => candidate.Item));
        var audit = new DrawAudit(
            HmacCounterRandom.AlgorithmId,
            Convert.ToHexString(seedSnapshot).ToLowerInvariant(),
            _catalog.Version,
            eligibility.Filters,
            poolHash,
            selectedItem.Key,
            ticketIndex);

        return new ChallengeItemDrawn(selectedItem, audit);
    }

    private static bool IsInPool(ChallengeItem item, PoolMode poolMode) =>
        poolMode switch
        {
            PoolMode.WeaponsOnly => item.Kind == ChallengeItemKind.Weapon,
            PoolMode.SorceriesOnly => item.Kind == ChallengeItemKind.Sorcery,
            PoolMode.IncantationsOnly => item.Kind == ChallengeItemKind.Incantation,
            PoolMode.AshesOfWarOnly => item.Kind == ChallengeItemKind.AshOfWar,
            PoolMode.WeaponsAndOffensiveSpells => true,
            PoolMode.OffensiveSpellsOnly => item.Kind is ChallengeItemKind.Sorcery or ChallengeItemKind.Incantation,
            _ => throw new ArgumentOutOfRangeException(nameof(poolMode), poolMode, "Unsupported pool mode."),
        };

    private static bool IsInSelectedClass(
        ChallengeItem item,
        DrawRequest request,
        IReadOnlySet<string> usedClasses) =>
        request.ClassSelectionMode switch
        {
            ClassSelectionMode.AnyClass => true,
            ClassSelectionMode.SpecificClass => item.ClassName.Equals(
                request.SpecificClass,
                StringComparison.OrdinalIgnoreCase),
            ClassSelectionMode.UnusedClass => !usedClasses.Contains(item.ClassName),
            _ => throw new ArgumentOutOfRangeException(
                nameof(request),
                request.ClassSelectionMode,
                "Unsupported class selection mode."),
        };

    private static int TicketCount(ChallengeItem item, DrawRequest request) =>
        request.StatSelectionMode == StatSelectionMode.Favor
            && item.Affinities.Contains(request.SelectedStat!.Value)
                ? 3
                : 1;

    private static ChallengeItem SelectTicket(
        IReadOnlyList<EligibilityCandidate> candidates,
        int ticketIndex)
    {
        int remaining = ticketIndex;
        foreach (EligibilityCandidate candidate in candidates)
        {
            if (remaining < candidate.TicketCount)
            {
                return candidate.Item;
            }

            remaining -= candidate.TicketCount;
        }

        throw new InvalidOperationException("The selected ticket does not map to an eligible challenge item.");
    }
}
