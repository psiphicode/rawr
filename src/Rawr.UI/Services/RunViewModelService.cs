using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;
using Rawr.UI.Models;

namespace Rawr.UI.Services;

public sealed class RunViewModelService
{
    private const string StorageUnavailableMessage = "Local run storage is temporarily unavailable. Check that the storage location is accessible, then refresh and try again.";

    private readonly RunCoordinator _coordinator;
    private readonly IRunRepository _repository;
    private readonly IRunPreparationService? _preparation;
    private readonly IRunLaunchService? _launcher;
    public bool IsLaunching { get; private set; }
    public string? LaunchMessage { get; private set; }
    public async Task<UiOperationResult> LaunchAsync()
    {
        if (_launcher is null || IsLaunching || ViewModel.ActiveRun is not { } run) return new("Launching is not available in this preview.");
        IsLaunching = true; LaunchMessage = null; Changed?.Invoke();
        string? error = null;
        try { await Task.Run(() => _launcher.LaunchAsync(new RunId(run.RunId), run.Version)); LaunchMessage = "Elden Ring is running. Record the outcome here when your run ends."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or RunStorageException or RunConflictException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException) { error = e.Message; }
        finally { IsLaunching = false; }
        return RefreshAfterOperation(error);
    }
    public bool CanPrepare => _preparation is not null;
    public bool IsPreparing { get; private set; }
    public string? PreparedProfilePath => _preparation is not null && ViewModel.ActiveRun?.BuildState == "Ready"
        ? _preparation.GetProfilePath(new RunId(ViewModel.ActiveRun.RunId)) : null;
    public IChallengeItemCatalog Catalog { get; }
    public RunSnapshot? Preview { get; private set; }
    public IReadOnlyList<StartingWeapon> StartingWeapons => Preview is { } preview ? _coordinator.GetStartingWeapons(preview) : [];
    public RandomizeFormModel Form { get; } = new();
    public IReadOnlySet<string> CompletedItemKeys { get; private set; } = new HashSet<string>();
    private long _drawStateRevision;
    public event Action? Changed;
    public IReadOnlyList<ChallengeLedgerEntry> History => _repository.GetLedger();
    public IReadOnlyList<ItemKey> PriorCompletions => _repository.GetPriorCompletions();
    public RunSnapshot GetRun(RunId id) => _repository.Get(id);
    public string CollectionProgress => $"{CompletedItemKeys.Count}/{Catalog.Items.Count}";
    public string CurrentRunNumber => $"{CompletedItemKeys.Count + 1}/{Catalog.Items.Count}";

    public RunViewModelService(
        RunCoordinator coordinator,
        IRunRepository repository,
        IChallengeItemCatalog catalog,
        IRunPreparationService? preparation = null, IRunLaunchService? launcher = null)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(catalog);

        _coordinator = coordinator;
        _repository = repository;
        _preparation = preparation;
        _launcher = launcher;
        Catalog = catalog;
        AvailableClasses = catalog.Items
            .Where(item => item.Kind == ChallengeItemKind.Weapon)
            .Select(item => item.ClassName)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        ViewModel = Refresh();
    }

    public IReadOnlyList<string> AvailableClasses { get; }

    public RunDashboardViewModel ViewModel { get; private set; }

    public RunDashboardViewModel Refresh()
    {
        RunDrawState drawState = _repository.GetDrawState();
        IReadOnlyList<SkippedItemViewModel> skippedItems = drawState.AbandonedItemKeys
            .Select(key => new SkippedItemViewModel(key.Value, drawState.Revision))
            .ToArray();
        RunSnapshot? activeRun = _repository.GetActive();
        var catalogKeys = Catalog.Items.Select(item => item.Key).ToHashSet();
        CompletedItemKeys = drawState.CompletedItemKeys.Where(catalogKeys.Contains)
            .Select(key => key.Value).ToHashSet(StringComparer.Ordinal);
        _drawStateRevision = drawState.Revision;
        if (ViewModel?.ActiveRun?.RunId != activeRun?.Id.Value) LaunchMessage = null;
        ViewModel = new RunDashboardViewModel(
            activeRun is null ? null : ActiveRunViewModel.From(activeRun),
            skippedItems);
        Changed?.Invoke();
        return ViewModel;
    }

    public UiOperationResult Randomize(RandomizeFormModel form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return Execute(() => Preview = _coordinator.Preview(form.ToDrawRequest()).WithVictoryCondition(form.VictoryCondition));
    }

    public void RejectPreview() { Preview = null; Changed?.Invoke(); }

    public UiOperationResult SelectStartingWeapon(int? weaponId) => Execute(() =>
    {
        if (Preview is null) throw new RunConflictException("There is no draw to configure.");
        return Preview = _coordinator.SelectStartingWeapon(Preview, weaponId);
    });

    public UiOperationResult ConfirmPreview() => Execute(() =>
    {
        if (Preview is null) throw new RunConflictException("There is no draw to confirm.");
        RunSnapshot run = _coordinator.Confirm(Preview);
        Preview = null;
        return run;
    });

    public UiOperationResult Complete(Guid runId)
    {
        return Execute(() => { EnsurePrepared(runId); return _coordinator.Complete(new RunId(runId)); });
    }

    public UiOperationResult UpdateVictoryCondition(Guid runId, long expectedVersion, VictoryCondition condition) =>
        Execute(() => _coordinator.UpdateVictoryCondition(new RunId(runId), expectedVersion, condition));

    public async Task<UiOperationResult> PrepareAsync()
    {
        if (_preparation is null || IsPreparing || ViewModel.ActiveRun is not { } run)
            return new UiOperationResult("There is no run available to prepare.");
        IsPreparing = true;
        Changed?.Invoke();
        string? error = null;
        try { await Task.Run(() => _preparation.Prepare(new RunId(run.RunId), run.Version)); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or RunConflictException or RunStorageException)
        { error = exception.Message; }
        finally { IsPreparing = false; }
        return RefreshAfterOperation(error);
    }

    public UiOperationResult Abandon(Guid runId)
    {
        return Execute(() => { EnsurePrepared(runId); return _coordinator.Abandon(new RunId(runId)); });
    }

    private void EnsurePrepared(Guid id)
    {
        if (_repository.Get(new RunId(id)).BuildState != RunBuildState.Ready)
            throw new RunConflictException("Prepare the run before recording its outcome.");
    }

    public UiOperationResult RestoreSkippedItem(SkippedItemViewModel skippedItem)
    {
        ArgumentNullException.ThrowIfNull(skippedItem);
        return Execute(() =>
        {
            _coordinator.RestoreAbandonedItem(
                new ItemKey(skippedItem.ItemKey),
                skippedItem.DrawStateRevision);
            return null;
        });
    }

    public UiOperationResult UpdatePriorCompletion(ItemKey key, bool completed) => Execute(() =>
    {
        if (completed && !Catalog.Items.Any(item => item.Key == key))
            throw new RunConflictException("The selected item is no longer in the catalog.");
        _repository.UpdatePriorCompletions([key], completed, _drawStateRevision);
        if (completed && Preview?.Item.Key == key)
            RejectPreview();
        return null;
    });

    public UiOperationResult TryRefresh()
    {
        try
        {
            Refresh();
            return UiOperationResult.Success;
        }
        catch (RunStorageException)
        {
            return new UiOperationResult(StorageUnavailableMessage);
        }
    }

    private UiOperationResult Execute(Func<RunSnapshot?> operation)
    {
        try
        {
            _ = operation();
            return RefreshAfterOperation(error: null);
        }
        catch (RunConflictException)
        {
            return RefreshAfterOperation(
                "The displayed run changed in another session. Review the refreshed run before trying again.");
        }
        catch (NoEligibleChallengeItemsException)
        {
            return RefreshAfterOperation(
                "No eligible challenge items match. Change the item type or weapon class and try again.");
        }
        catch (RunStorageException)
        {
            return RefreshAfterOperation(StorageUnavailableMessage);
        }
    }

    private UiOperationResult RefreshAfterOperation(string? error)
    {
        try
        {
            Refresh();
            return error is null ? UiOperationResult.Success : new UiOperationResult(error);
        }
        catch (RunStorageException)
        {
            string retainedStateMessage = " The last known dashboard state is retained because refresh also failed.";
            return new UiOperationResult(
                error is null || string.Equals(error, StorageUnavailableMessage, StringComparison.Ordinal)
                    ? StorageUnavailableMessage + retainedStateMessage
                    : error + retainedStateMessage + " " + StorageUnavailableMessage);
        }
    }
}

public sealed record RunDashboardViewModel(
    ActiveRunViewModel? ActiveRun,
    IReadOnlyList<SkippedItemViewModel> SkippedItems);

public sealed record SkippedItemViewModel(string ItemKey, long DrawStateRevision);

public sealed record ActiveRunViewModel(
    Guid RunId,
    string ItemKey,
    string DisplayName,
    string ClassName,
    string Kind,
    string BuildState,
    string? StartingWeaponName = null,
    VictoryCondition? VictoryCondition = null,
    long Version = 0)
{
    public static ActiveRunViewModel From(RunSnapshot run) => new(
        run.Id.Value,
        run.Item.Key.Value,
        run.Item.DisplayName,
        run.Item.ClassName,
        run.Item.Kind.ToString(),
        run.BuildState.ToString(),
        run.StartingWeapon?.DisplayName,
        run.VictoryCondition,
        run.Version);
}

public sealed record UiOperationResult(string? Error)
{
    public static UiOperationResult Success { get; } = new(Error: null);

    public bool Succeeded => Error is null;
}
