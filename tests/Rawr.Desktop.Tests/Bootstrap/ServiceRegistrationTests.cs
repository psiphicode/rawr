using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Desktop.Bootstrap;
using Rawr.Infrastructure.Catalogs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Rawr.Infrastructure.Preparation;
using Rawr.UI.Models;
using Rawr.UI.Services;
using Xunit;

namespace Rawr.Desktop.Tests.Bootstrap;

public sealed class ServiceRegistrationTests
{
    [Fact]
    public void Compiled_bundle_contains_mod_runtime_resources()
    {
        string resources = Path.Combine(AppContext.BaseDirectory,"Resources");
        string mod = Path.Combine(resources,"static-mod-files-tarnished-edition-1.17.2");
        Assert.True(File.Exists(Path.Combine(mod,"regulation.bin")));
        using var manifest = typeof(ProductionChallengeItemCatalog).Assembly.GetManifestResourceStream("Rawr.RequiredStaticFiles.json")!;
        foreach (string relative in System.Text.Json.JsonSerializer.Deserialize<string[]>(manifest)!)
            Assert.True(File.Exists(Path.Combine(mod,relative)), $"Missing bundled runtime file: {relative}");
        Assert.True(File.Exists(Path.Combine(resources,"overlay","er_overlay.dll")));
        Assert.True(File.Exists(Path.Combine(resources,"overlay","overlay_config.toml")));
        foreach (var condition in Enum.GetValues<VictoryCondition>())
        {
            string list = OverlayConfiguration.BossFile(condition);
            Assert.True(File.Exists(Path.Combine(resources, "overlay", "data", "engus", list)), $"Missing boss list: {list}");
        }
        Assert.DoesNotContain(Directory.EnumerateFiles(mod,"*",SearchOption.AllDirectories), file => file.EndsWith(".bak") || file.EndsWith(".prev") || file.EndsWith(".js"));
    }

    [Fact]
    public void Prepared_profile_path_remains_available_when_run_storage_cannot_be_refreshed()
    {
        string root = TemporaryRoot();
        try
        {
            using IHost host = ServiceRegistration.CreateHost(new RawrPaths(root));
            ServiceRegistration.InitializeStorage(host);
            var service = host.Services.GetRequiredService<RunViewModelService>();
            Assert.True(service.Randomize(new RandomizeFormModel()).Succeeded);
            Assert.True(service.ConfirmPreview().Succeeded);
            var repository = host.Services.GetRequiredService<IRunRepository>();
            var run = repository.GetActive()!;
            var staged = repository.UpdateBuildState(run.Id, run.Version, RunBuildState.Staging);
            repository.UpdateBuildState(run.Id, staged.Version, RunBuildState.Ready);
            service.Refresh();
            string expected = service.PreparedProfilePath!;
            using var unavailable = new FileStream(Path.Combine(root,"runs.sqlite"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.False(service.TryRefresh().Succeeded);
            Assert.Equal(expected, service.PreparedProfilePath);
        }
        finally { DeleteTemporaryRoot(root); }
    }

    [Fact]
    public void Rawr_paths_do_not_create_directories()
    {
        string root = TemporaryRoot();

        try
        {
            var paths = new RawrPaths(root);

            Assert.Equal(Path.Combine(Path.GetFullPath(root), "runs.sqlite"), paths.DatabasePath);
            Assert.False(Directory.Exists(root));
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    [Fact]
    public void Rawr_paths_validate_default_and_override_roots_without_filesystem_side_effects()
    {
        string whitespaceRoot = "   ";

        Assert.Throws<ArgumentException>(() => new RawrPaths(whitespaceRoot));
        Assert.Throws<InvalidOperationException>(() => new RawrPaths(null, () => string.Empty));

        var defaultPaths = new RawrPaths();
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAWR"),
            defaultPaths.RootDirectory);
    }

    [Fact]
    public void Host_uses_one_shared_persisted_run_workflow()
    {
        string root = TemporaryRoot();

        try
        {
            using IHost host = ServiceRegistration.CreateHost(new RawrPaths(root));
            ServiceRegistration.InitializeStorage(host);

            IServiceProvider services = host.Services;
            Assert.Single(services.GetServices<RunCoordinator>());
            Assert.Single(services.GetServices<IRunRepository>());
            Assert.Single(services.GetServices<IChallengeItemCatalog>());
            Assert.Single(services.GetServices<IUtcClock>());
            Assert.Single(services.GetServices<ISeedSource>());
            Assert.Same(
                services.GetRequiredService<RunCoordinator>(),
                services.GetRequiredService<RunCoordinator>());
            Assert.Same(
                services.GetRequiredService<IRunRepository>(),
                services.GetRequiredService<IRunRepository>());
            Assert.Same(
                services.GetRequiredService<IChallengeItemCatalog>(),
                services.GetRequiredService<IChallengeItemCatalog>());
            Assert.Same(
                services.GetRequiredService<IUtcClock>(),
                services.GetRequiredService<IUtcClock>());
            Assert.Same(
                services.GetRequiredService<ISeedSource>(),
                services.GetRequiredService<ISeedSource>());
            Assert.Same(
                services.GetRequiredService<Rawr.UI.Services.RunViewModelService>(),
                services.GetRequiredService<Rawr.UI.Services.RunViewModelService>());
            Assert.True(File.Exists(Path.Combine(root, "runs.sqlite")));
            Assert.IsType<ProductionChallengeItemCatalog>(services.GetRequiredService<IChallengeItemCatalog>());
            Assert.False(Directory.Exists(Path.Combine(root, "catalog")));
            Assert.False(Directory.Exists(Path.Combine(root, "progression-fixtures")));
            Assert.False(Directory.Exists(Path.Combine(root, "progression-inputs")));
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    [Fact]
    public void Startup_rejects_corrupt_persisted_run_state_before_the_window_is_created()
    {
        string root = TemporaryRoot();

        try
        {
            using (IHost firstHost = ServiceRegistration.CreateHost(new RawrPaths(root)))
            {
                ServiceRegistration.InitializeStorage(firstHost);
                firstHost.Services.GetRequiredService<Rawr.UI.Services.RunViewModelService>().Randomize(new RandomizeFormModel
                {
                    PoolMode = PoolMode.WeaponsOnly,
                    ClassSelectionMode = ClassSelectionMode.SpecificClass,
                    SpecificClass = "Daggers",
                });
                Assert.True(firstHost.Services.GetRequiredService<RunViewModelService>().ConfirmPreview().Succeeded);
            }

            using (SqliteConnection connection = new RawrDatabase(Path.Combine(root, "runs.sqlite")).OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE runs SET snapshot_json = 'corrupt';";
                command.ExecuteNonQuery();
            }

            using IHost restartedHost = ServiceRegistration.CreateHost(new RawrPaths(root));
            Assert.Throws<ArgumentException>(() => ServiceRegistration.InitializeStorage(restartedHost));
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    [Fact]
    public void Startup_rejects_a_semantically_invalid_persisted_draw_audit()
    {
        string root = TemporaryRoot();

        try
        {
            using (IHost firstHost = ServiceRegistration.CreateHost(new RawrPaths(root)))
            {
                ServiceRegistration.InitializeStorage(firstHost);
                Assert.True(firstHost.Services.GetRequiredService<RunViewModelService>().Randomize(new RandomizeFormModel
                {
                    PoolMode = PoolMode.WeaponsOnly,
                    ClassSelectionMode = ClassSelectionMode.SpecificClass,
                    SpecificClass = "Daggers",
                }).Succeeded);
                Assert.True(firstHost.Services.GetRequiredService<RunViewModelService>().ConfirmPreview().Succeeded);
            }

            using (SqliteConnection connection = new RawrDatabase(Path.Combine(root, "runs.sqlite")).OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE runs SET audit_json = REPLACE(audit_json, 'hmac-sha256-rejection-v1', 'wrong-algorithm');";
                Assert.Equal(1, command.ExecuteNonQuery());
            }

            using IHost restartedHost = ServiceRegistration.CreateHost(new RawrPaths(root));
            ArgumentException failure = Assert.Throws<ArgumentException>(() => ServiceRegistration.InitializeStorage(restartedHost));
            Assert.Contains("algorithm", failure.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    [Theory]
    [InlineData(RunLifecycle.Completed)]
    [InlineData(RunLifecycle.Abandoned)]
    public void Refresh_and_startup_reject_a_missing_terminal_ledger_row(RunLifecycle lifecycle)
    {
        string root = TemporaryRoot();

        try
        {
            using (IHost firstHost = ServiceRegistration.CreateHost(new RawrPaths(root)))
            {
                ServiceRegistration.InitializeStorage(firstHost);
                RunViewModelService service = firstHost.Services.GetRequiredService<RunViewModelService>();
                UiOperationResult randomize = service.Randomize(new RandomizeFormModel
                {
                    PoolMode = PoolMode.WeaponsOnly,
                    ClassSelectionMode = ClassSelectionMode.SpecificClass,
                    SpecificClass = "Daggers",
                });
                Assert.True(randomize.Succeeded);
                Assert.True(service.ConfirmPreview().Succeeded);
                RunSnapshot active = firstHost.Services.GetRequiredService<IRunRepository>().GetActive()!;
                RunCoordinator coordinator = firstHost.Services.GetRequiredService<RunCoordinator>();
                _ = lifecycle == RunLifecycle.Completed
                    ? coordinator.Complete(active.Id)
                    : coordinator.Abandon(active.Id);

                using SqliteConnection connection = new RawrDatabase(Path.Combine(root, "runs.sqlite")).OpenConnection();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "DELETE FROM challenge_ledger WHERE run_id = $runId;";
                command.Parameters.AddWithValue("$runId", active.Id.Value.ToString("D"));
                Assert.Equal(1, command.ExecuteNonQuery());

                Assert.Throws<InvalidOperationException>(service.Refresh);
            }

            using IHost restartedHost = ServiceRegistration.CreateHost(new RawrPaths(root));
            Assert.Throws<InvalidOperationException>(() => ServiceRegistration.InitializeStorage(restartedHost));
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    [Fact]
    public void Restart_retains_the_committed_item_after_a_build_failure()
    {
        string root = TemporaryRoot();

        try
        {
            RunId committedRunId;
            ItemKey committedItemKey;
            using (IHost firstHost = ServiceRegistration.CreateHost(new RawrPaths(root)))
            {
                ServiceRegistration.InitializeStorage(firstHost);
                IServiceProvider services = firstHost.Services;
                var form = new RandomizeFormModel
                {
                    PoolMode = PoolMode.WeaponsOnly,
                    ClassSelectionMode = ClassSelectionMode.SpecificClass,
                    SpecificClass = "Daggers",
                    StatSelectionMode = StatSelectionMode.Require,
                    SelectedStat = PrimaryStat.Dexterity,
                };
                services.GetRequiredService<Rawr.UI.Services.RunViewModelService>().Randomize(form);
                Assert.True(services.GetRequiredService<RunViewModelService>().ConfirmPreview().Succeeded);
                var repository = services.GetRequiredService<IRunRepository>();
                RunSnapshot activeRun = repository.GetActive()!;
                repository.UpdateBuildState(activeRun.Id, activeRun.Version, RunBuildState.Failed);
                committedRunId = activeRun.Id;
                committedItemKey = activeRun.Item.Key;
            }

            using IHost restartedHost = ServiceRegistration.CreateHost(new RawrPaths(root));
            ServiceRegistration.InitializeStorage(restartedHost);
            RunSnapshot restoredRun = restartedHost.Services.GetRequiredService<IRunRepository>().GetActive()!;

            Assert.Equal(committedRunId, restoredRun.Id);
            Assert.Equal(RunBuildState.Failed, restoredRun.BuildState);
            Assert.Equal(committedItemKey, restoredRun.Item.Key);
        }
        finally
        {
            DeleteTemporaryRoot(root);
        }
    }

    private static string TemporaryRoot() => Path.Combine(
        Path.GetTempPath(),
        "rawr-desktop-tests",
        Guid.NewGuid().ToString("N"));

    private static void DeleteTemporaryRoot(string root)
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
