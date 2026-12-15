using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;

namespace Rawr.Core.Runs;

public sealed record RunSnapshot
{
    public RunSnapshot(
        RunId id,
        ChallengeItem item,
        DrawAudit audit,
        RunLifecycle lifecycle,
        RunBuildState buildState,
        DateTimeOffset createdAtUtc,
        long version,
        StartingWeapon? startingWeapon = null,
        VictoryCondition? victoryCondition = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(audit);
        if (victoryCondition is { } condition && !Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(victoryCondition));
        if (startingWeapon is not null && item.Kind != ChallengeItemKind.AshOfWar)
            throw new ArgumentException("Only ash challenges may include a supporting weapon.", nameof(startingWeapon));

        if (audit.SelectedKey != item.Key)
        {
            throw new ArgumentException("The run audit must select the committed challenge item.", nameof(audit));
        }

        if (!Enum.IsDefined(lifecycle))
        {
            throw new ArgumentOutOfRangeException(nameof(lifecycle), lifecycle, "The run lifecycle is not supported.");
        }

        if (!Enum.IsDefined(buildState))
        {
            throw new ArgumentOutOfRangeException(nameof(buildState), buildState, "The run build state is not supported.");
        }

        if (createdAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A run creation timestamp must be UTC.", nameof(createdAtUtc));
        }

        if (version < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "A run version token cannot be negative.");
        }

        Id = id;
        Item = item;
        Audit = audit;
        Lifecycle = lifecycle;
        BuildState = buildState;
        CreatedAtUtc = createdAtUtc;
        Version = version;
        StartingWeapon = startingWeapon;
        VictoryCondition = victoryCondition;
    }

    public RunId Id { get; }

    public ChallengeItem Item { get; }

    public DrawAudit Audit { get; }

    public RunLifecycle Lifecycle { get; }

    public RunBuildState BuildState { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public long Version { get; }
    public StartingWeapon? StartingWeapon { get; }
    public VictoryCondition? VictoryCondition { get; }

    public RunSnapshot WithVictoryCondition(VictoryCondition condition)
    {
        if (Lifecycle != RunLifecycle.Active || BuildState is not (RunBuildState.Pending or RunBuildState.Failed))
            throw new RunConflictException("The victory condition cannot change during or after preparation.");
        return new(Id, Item, Audit, Lifecycle, BuildState, CreatedAtUtc, Version, StartingWeapon, condition);
    }

    public RunSnapshot WithStartingWeapon(StartingWeapon? weapon)
    {
        if (Lifecycle != RunLifecycle.Active || BuildState != RunBuildState.Pending || Version != 0)
            throw new InvalidOperationException("Only an unconfirmed draw may change its starting weapon.");
        return new(Id, Item, Audit, Lifecycle, BuildState, CreatedAtUtc, Version, weapon, VictoryCondition);
    }

    public RunSnapshot TransitionBuildState(RunBuildState buildState)
    {
        if (Lifecycle != RunLifecycle.Active)
        {
            throw new InvalidOperationException("Only active runs can change build state.");
        }

        if (!CanTransition(BuildState, buildState))
        {
            throw new InvalidOperationException($"The build state cannot transition from {BuildState} to {buildState}.");
        }

        return new RunSnapshot(Id, Item, Audit, Lifecycle, buildState, CreatedAtUtc, Version, StartingWeapon, VictoryCondition);
    }

    public RunSnapshot Complete()
    {
        EnsureActiveForLifecycleChange();
        return new RunSnapshot(Id, Item, Audit, RunLifecycle.Completed, BuildState, CreatedAtUtc, Version, StartingWeapon, VictoryCondition);
    }

    public RunSnapshot Abandon()
    {
        EnsureActiveForLifecycleChange();
        return new RunSnapshot(Id, Item, Audit, RunLifecycle.Abandoned, BuildState, CreatedAtUtc, Version, StartingWeapon, VictoryCondition);
    }

    public RunSnapshot WithVersion(long version) =>
        new(Id, Item, Audit, Lifecycle, BuildState, CreatedAtUtc, version, StartingWeapon, VictoryCondition);

    private static bool CanTransition(RunBuildState current, RunBuildState next) =>
        (current, next) switch
        {
            (RunBuildState.Pending, RunBuildState.Staging) => true,
            (RunBuildState.Pending, RunBuildState.Failed) => true,
            (RunBuildState.Staging, RunBuildState.Ready) => true,
            (RunBuildState.Staging, RunBuildState.Failed) => true,
            (RunBuildState.Failed, RunBuildState.Staging) => true,
            _ => false,
        };

    private void EnsureActiveForLifecycleChange()
    {
        if (Lifecycle != RunLifecycle.Active)
        {
            throw new InvalidOperationException("Only active runs can be completed or abandoned.");
        }
    }
}
