using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Catalogs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Rawr.Infrastructure.Preparation;
using Rawr.Infrastructure.Randomness;
using Rawr.Infrastructure.Time;
using Rawr.ModBuilder;
using Rawr.UI.Services;

namespace Rawr.Desktop.Bootstrap;

public static class ServiceRegistration
{
    public static IHost CreateHost(RawrPaths? paths = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Services.RemoveAll<IHostLifetime>();
        builder.Services.AddSingleton<IHostLifetime, DesktopHostLifetime>();
        builder.Services.AddWpfBlazorWebView();
        builder.Services.AddRawrFoundation(paths);
        return builder.Build();
    }

    public static IServiceCollection AddRawrFoundation(this IServiceCollection services, RawrPaths? paths = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(paths ?? new RawrPaths());
        services.AddSingleton<RawrDatabase>(provider =>
            new RawrDatabase(provider.GetRequiredService<RawrPaths>().DatabasePath));
        services.AddSingleton<IRunRepository, SqliteRunRepository>();
        services.AddSingleton<IChallengeItemCatalog, ProductionChallengeItemCatalog>();
        services.AddSingleton<IUtcClock, SystemUtcClock>();
        services.AddSingleton<ISeedSource, CryptographicSeedSource>();
        services.AddSingleton<ChallengeItemRandomizer>();
        services.AddSingleton<IStartingWeaponCatalog, StartingWeaponCatalog>();
        services.AddSingleton<RunCoordinator>();
        services.AddSingleton<IRegulationWriter, RegulationWriter>();
        services.AddSingleton<IRunPreparationService, RunPreparationService>();
        services.AddSingleton<IRunLaunchService, RunLaunchService>();
        services.AddSingleton<IOverlaySettingsService, OverlaySettingsService>();
        services.AddSingleton<RunViewModelService>();
        return services;
    }

    public static void InitializeStorage(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        RawrPaths paths = host.Services.GetRequiredService<RawrPaths>();
        try
        {
            Directory.CreateDirectory(paths.RootDirectory);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or (IOException and not PathTooLongException))
        {
            throw new RunStorageException("Local run storage is temporarily unavailable.", exception);
        }

        // Resolving the run workflow migrates the database and validates saved runs before the window opens.
        _ = host.Services.GetRequiredService<RunViewModelService>();
    }

    private sealed class DesktopHostLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
