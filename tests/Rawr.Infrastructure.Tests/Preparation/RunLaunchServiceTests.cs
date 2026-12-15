using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Catalogs;
using Rawr.Infrastructure.Paths;
using Rawr.Infrastructure.Persistence;
using Rawr.Infrastructure.Preparation;
using Xunit;

namespace Rawr.Infrastructure.Tests.Preparation;

public sealed class RunLaunchServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawr launch tests " + Guid.NewGuid());
    private readonly SqliteRunRepository _repository;
    private readonly RunSnapshot _run;
    private readonly TestPreparation _preparation;
    private readonly List<ProcessStartInfo> _starts = [];
    private bool _gameRunning;
    private readonly RunLaunchService _service;

    public RunLaunchServiceTests()
    {
        Directory.CreateDirectory(_root);
        _repository = new(new RawrDatabase(Path.Combine(_root, "runs.sqlite")));
        var coordinator = new RunCoordinator(_repository, new ChallengeItemRandomizer(new ProductionChallengeItemCatalog()), new Seed(), new Clock());
        _run = coordinator.Confirm(coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));
        _preparation = new(Path.Combine(_root, "prepared", "launch.me3"));
        Directory.CreateDirectory(Path.GetDirectoryName(_preparation.Path)!);
        File.WriteAllText(_preparation.Path, "profileVersion = \"v1\"");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_preparation.Path)!, "manifest.json"), JsonSerializer.Serialize(new Dictionary<string,string> { ["launch.me3"] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(_preparation.Path))) }));
        _service = new(new RawrPaths(_root), _repository, _preparation, () => _gameRunning, info => { _starts.Add(info); return Task.CompletedTask; }, Path.Combine(_root,"saves"), Path.Combine(_root,"me3.exe"));
        var executable = Path.Combine(_root, "me3.exe");
        File.WriteAllText(executable, "test executable");

    }

    private RunSnapshot Ready()
    {
        var staging = _repository.UpdateBuildState(_run.Id, _run.Version, RunBuildState.Staging);
        return _repository.UpdateBuildState(_run.Id, staging.Version, RunBuildState.Ready);
    }

    [Fact]
    public async Task Launch_uses_argument_list_and_does_not_change_run()
    {
        var ready = Ready();
        await _service.LaunchAsync(ready.Id, ready.Version);
        var start = Assert.Single(_starts);
        Assert.False(start.UseShellExecute);
        Assert.True(start.CreateNoWindow);
        Assert.Equal(new[] { "launch", "--profile", _preparation.Path, "--savefile", "RAWR.sl2", "--online=false" }, start.ArgumentList);
        Assert.Equal(CanonicalJson.SerializeRunSnapshot(ready), CanonicalJson.SerializeRunSnapshot(_repository.Get(ready.Id)));
    }

    [Fact]
    public async Task Unprepared_stale_or_running_game_blocks_launch()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.LaunchAsync(_run.Id, _run.Version));
        var ready = Ready();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.LaunchAsync(ready.Id, _run.Version));
        _gameRunning = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.LaunchAsync(ready.Id, ready.Version));
        Assert.Empty(_starts);
    }

    [Fact]
    public async Task Changed_prepared_file_prevents_launch()
    {
        var ready = Ready();
        File.AppendAllText(_preparation.Path, "changed");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.LaunchAsync(ready.Id, ready.Version));
        Assert.Empty(_starts);
    }

    [Fact]
    public async Task Dedicated_save_is_backed_up_before_launch()
    {
        var ready = Ready();
        var account = Path.Combine(_root,"saves","123");
        Directory.CreateDirectory(account);
        File.WriteAllText(Path.Combine(account,"RAWR.sl2"), "dedicated save");
        File.WriteAllText(Path.Combine(account,"ER0000.sl2"), "normal save");
        await _service.LaunchAsync(ready.Id, ready.Version);
        var backup = Assert.Single(Directory.GetFiles(Path.Combine(_root,"backups"),"*.sl2",SearchOption.AllDirectories));
        Assert.Equal("dedicated save", File.ReadAllText(backup));
        Assert.Equal("normal save", File.ReadAllText(Path.Combine(account,"ER0000.sl2")));
    }

    [Theory]
    [InlineData("me3 0.12.0", 0, false, "version")]
    [InlineData("me3 0.13.0", 7, false, "code 7")]
    [InlineData("me3 0.13.0", 0, false, "did not start")]
    [InlineData("me3 0.13.0", 0, true, null)]
    public async Task Real_process_adapter_handles_version_failure_exit_timeout_and_observation(string version, int exitCode, bool observeGame, string? expectedError)
    {
        if (!OperatingSystem.IsWindows()) return; // The WPF application and bundled ME3 are Windows-only.
        Process? launched = null;
        var starts = new List<ProcessStartInfo>();
        Process Start(ProcessStartInfo requested)
        {
            starts.Add(requested);
            bool versionCheck = requested.ArgumentList.Contains("--version");
            var info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            info.ArgumentList.Add("-NoProfile");
            info.ArgumentList.Add("-Command");
            info.ArgumentList.Add(versionCheck ? $"Write-Output '{version}'" : $"[Console]::Error.WriteLine('controlled launcher result'); exit {exitCode}");
            var process = Process.Start(info)!;
            if (!versionCheck) launched = process;
            return process;
        }
        var operation = RunLaunchService.StartGameAsync(new ProcessStartInfo("me3.exe"),
            () => observeGame && launched is { HasExited: true }, TimeSpan.FromSeconds(2), Start);
        if (expectedError is null) await operation;
        else Assert.Contains(expectedError, (await Assert.ThrowsAsync<InvalidOperationException>(() => operation)).Message);
        Assert.Equal(version == "me3 0.12.0" ? 1 : 2, starts.Count);
    }

    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(_root,true); }
    private sealed class Seed : ISeedSource { public byte[] GetSeed() => new byte[32]; }
    private sealed class Clock : IUtcClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private sealed class TestPreparation(string path) : IRunPreparationService
    {
        public void EnsureCurrentRun(RunId runId, long expectedVersion) { }
        public string Path => path;
        public string GetProfilePath(RunId runId) => path;
        public void Prepare(RunId runId, long expectedVersion) => throw new NotSupportedException();
    }
}
