using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;

namespace Rawr.Core.Runs;

public sealed class RunCoordinator
{
    private readonly IRunRepository _repository;
    private readonly ChallengeItemRandomizer _randomizer;
    private readonly ISeedSource _seedSource;
    private readonly IUtcClock _clock;
    private readonly IStartingWeaponCatalog? _startingWeapons;

    public RunCoordinator(
        IRunRepository repository,
        ChallengeItemRandomizer randomizer,
        ISeedSource seedSource,
        IUtcClock clock,
        IStartingWeaponCatalog? startingWeapons = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(randomizer);
        ArgumentNullException.ThrowIfNull(seedSource);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _randomizer = randomizer;
        _seedSource = seedSource;
        _clock = clock;
        _startingWeapons = startingWeapons;
    }

    public IReadOnlyList<StartingWeapon> GetStartingWeapons(RunSnapshot preview) =>
        preview.Item.Kind == ChallengeItemKind.AshOfWar
            ? _startingWeapons?.GetCompatibleWeapons(preview.Item) ?? [] : [];

    public RunSnapshot SelectStartingWeapon(RunSnapshot preview, int? weaponId)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (weaponId is null) return preview.WithStartingWeapon(null);
        StartingWeapon weapon = GetStartingWeapons(preview).SingleOrDefault(x => x.WeaponId == weaponId)
            ?? throw new RunConflictException("The weapon is not compatible with this ash.");
        return preview.WithStartingWeapon(weapon);
    }

    public RunSnapshot Preview(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        RunDrawState state = _repository.GetDrawState();
        if (state.ActiveItemKeys.Count > 0)
            throw new RunConflictException("An active run already exists.");
        if (_randomizer.Draw(MergeRunHistory(request, state), _seedSource.GetSeed().ToArray()) is not ChallengeItemDrawn draw)
            throw new NoEligibleChallengeItemsException();
        return new RunSnapshot(RunId.New(), draw.Item, draw.Audit, RunLifecycle.Active,
            RunBuildState.Pending, UtcNow(), 0);
    }

    public RunSnapshot Confirm(RunSnapshot preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        RunDrawState state = _repository.GetDrawState();
        if (preview.StartingWeapon is { } weapon && !GetStartingWeapons(preview).Contains(weapon))
            throw new RunConflictException("The starting weapon is no longer compatible with this ash.");
        if (preview.Lifecycle != RunLifecycle.Active || preview.BuildState != RunBuildState.Pending
            || preview.Version != 0 || state.ActiveItemKeys.Count > 0
            || !_randomizer.GetEligibility(MergeRunHistory(preview.Audit.NormalizedFilters, state))
                .Candidates.Any(candidate => candidate.Item.Key == preview.Item.Key))
            throw new RunConflictException("This draw is no longer eligible. Roll again.");
        return _repository.Commit(preview, state.Revision) is RunCommitted committed
            ? committed.Run
            : throw new RunConflictException("The eligible pool changed. Review your draw and confirm again.");
    }

    public RunSnapshot UpdateVictoryCondition(RunId runId, long expectedVersion, VictoryCondition condition) =>
        _repository.UpdateVictoryCondition(runId, expectedVersion, condition);

    public RunSnapshot Complete(RunId runId) =>
        Complete(runId, UtcNow());

    public RunSnapshot Abandon(RunId runId) =>
        Abandon(runId, UtcNow());

    public void RestoreAbandonedItem(ItemKey itemKey, long expectedDrawStateRevision)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (expectedDrawStateRevision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedDrawStateRevision));
        }

        _repository.RestoreAbandonedItem(itemKey, expectedDrawStateRevision);
    }

    private RunSnapshot ActiveRun(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);

        RunSnapshot run = _repository.Get(runId);
        if (run.Lifecycle != RunLifecycle.Active)
        {
            throw new RunConflictException("The run is no longer active.");
        }

        return run;
    }

    private RunSnapshot Complete(RunId runId, DateTimeOffset completedAtUtc)
    {
        RunSnapshot activeRun = ActiveRun(runId);
        return _repository.Complete(activeRun.Id, activeRun.Version, completedAtUtc);
    }

    private RunSnapshot Abandon(RunId runId, DateTimeOffset abandonedAtUtc)
    {
        RunSnapshot activeRun = ActiveRun(runId);
        return _repository.Abandon(activeRun.Id, activeRun.Version, abandonedAtUtc);
    }

    private static DrawRequest MergeRunHistory(DrawRequest request, RunDrawState drawState)
    {
        IEnumerable<ItemKey> completedItemKeys = drawState.CompletedItemKeys.Concat(request.CompletedItemKeys);
        IEnumerable<ItemKey> abandonedItemKeys = drawState.AbandonedItemKeys.Concat(request.AbandonedItemKeys);

        return new DrawRequest(
            request.PoolMode,
            request.ClassSelectionMode,
            request.SpecificClass,
            request.StatSelectionMode,
            request.SelectedStat,
            drawState.ActiveItemKeys.Concat(request.ActiveItemKeys),
            completedItemKeys,
            abandonedItemKeys);
    }

    private DateTimeOffset UtcNow()
    {
        DateTimeOffset utcNow = _clock.UtcNow;
        if (utcNow.Offset != TimeSpan.Zero)
        {
            throw new InvalidOperationException("The clock must return UTC timestamps.");
        }

        return utcNow;
    }
}
