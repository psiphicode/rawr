using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Paths;

namespace Rawr.Infrastructure.Preparation;

public sealed class RunLaunchService : IRunLaunchService
{
    private readonly RawrPaths _paths;
    private readonly IRunRepository _repository;
    private readonly IRunPreparationService _preparation;
    private readonly Func<bool> _isGameRunning;
    private readonly Func<ProcessStartInfo, Task> _start;
    private readonly string _saveDirectory;
    private readonly string _executablePath;

    public RunLaunchService(RawrPaths paths, IRunRepository repository, IRunPreparationService preparation)
        : this(paths, repository, preparation, IsGameRunning, StartGameAsync,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EldenRing")) { }

    internal RunLaunchService(RawrPaths paths, IRunRepository repository, IRunPreparationService preparation,
        Func<bool> isGameRunning, Func<ProcessStartInfo, Task> start, string saveDirectory, string? executablePath = null)
    {
        _paths = paths; _repository = repository; _preparation = preparation;
        _isGameRunning = isGameRunning; _start = start; _saveDirectory = saveDirectory;
        _executablePath = executablePath ?? Path.Combine(AppContext.BaseDirectory, "Resources", "me3-v0.13.0", "bin", "me3.exe");
    }

    public async Task LaunchAsync(RunId runId, long expectedVersion)
    {
        var requested = _repository.Get(runId);
        if (requested.Lifecycle != RunLifecycle.Active || requested.BuildState != RunBuildState.Ready || requested.Version != expectedVersion)
            throw new InvalidOperationException("The saved run changed or is not prepared. Refresh the Run page before launching.");
        _preparation.EnsureCurrentRun(runId, expectedVersion);
        Directory.CreateDirectory(_paths.RootDirectory);
        using var operationLock = new FileStream(Path.Combine(_paths.RootDirectory, "preparation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var run = _repository.Get(runId);
        if (run.Lifecycle != RunLifecycle.Active || run.BuildState != RunBuildState.Ready || run.Version != expectedVersion)
            throw new InvalidOperationException("The saved run changed or is not prepared. Refresh the Run page before launching.");
        if (_isGameRunning()) throw new InvalidOperationException("Elden Ring is already running. Close it before launching this run.");
        string executable = _executablePath;
        if (!File.Exists(executable)) throw new InvalidOperationException("Bundled Mod Engine 3 is missing. Restore the complete RAWR bundle and try again.");
        string profile = Path.GetFullPath(_preparation.GetProfilePath(runId));
        ValidatePreparedFiles(profile);
        BackupDedicatedSaves();
        if (_isGameRunning()) throw new InvalidOperationException("Elden Ring started during launch preparation. Close it before trying again.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(profile)! };
        foreach (string argument in new[] { "launch", "--profile", profile, "--savefile", "RAWR.sl2", "--online=false" }) start.ArgumentList.Add(argument);
        await _start(start);
    }

    internal static void ValidatePreparedFiles(string profile)
    {
        string root = Path.GetDirectoryName(profile)!;
        string manifest = Path.Combine(root, "manifest.json");
        if (!File.Exists(manifest)) throw new InvalidOperationException("The prepared run manifest is missing. Restore the prepared files before launching.");
        var hashes = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(manifest));
        if (hashes is null || !hashes.ContainsKey(Path.GetFileName(profile))) throw new InvalidOperationException("The prepared run manifest is invalid.");
        foreach (var (relative, hash) in hashes)
        {
            string file = Path.GetFullPath(Path.Combine(root, relative));
            if (!file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                throw new InvalidOperationException("A prepared run file is missing or invalid: " + relative);
            using var stream = File.OpenRead(file);
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)), hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A prepared run file has changed: " + relative);
        }
    }

    private void BackupDedicatedSaves()
    {
        if (!Directory.Exists(_saveDirectory)) return;
        foreach (string account in Directory.EnumerateDirectories(_saveDirectory))
        {
            if (!Path.GetFileName(account).All(char.IsAsciiDigit)) continue;
            string save = Path.Combine(account, "RAWR.sl2");
            if (!File.Exists(save)) continue;
            // Keep the source closed to writers until the new backup is verified.
            using var source = new FileStream(save, FileMode.Open, FileAccess.Read, FileShare.Read);
            string destination = Path.Combine(_paths.RootDirectory, "backups", "saves", Path.GetFileName(account));
            Directory.CreateDirectory(destination);
            string backup = Path.Combine(destination, $"{DateTime.UtcNow:yyyyMMddTHHmmssfff}-{Guid.NewGuid():N}.sl2");
            using (var output = new FileStream(backup, FileMode.CreateNew, FileAccess.Write, FileShare.None)) source.CopyTo(output);
            source.Position = 0;
            using var verification = File.OpenRead(backup);
            if (source.Length != verification.Length || !SHA256.HashData(source).SequenceEqual(SHA256.HashData(verification)))
                throw new IOException("The RAWR save backup could not be verified. Launch was stopped.");
        }
    }

    internal static bool IsGameRunning()
    {
        var processes = Process.GetProcessesByName("eldenring");
        try { return processes.Length > 0; }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static Task StartGameAsync(ProcessStartInfo start) =>
        StartGameAsync(start, IsGameRunning, TimeSpan.FromSeconds(60), Process.Start);

    internal static async Task StartGameAsync(ProcessStartInfo start, Func<bool> isGameRunning,
        TimeSpan startupTimeout, Func<ProcessStartInfo, Process?> startProcess)
    {
        var versionStart = new ProcessStartInfo(start.FileName) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        versionStart.ArgumentList.Add("--version");
        using (var version = startProcess(versionStart) ?? throw new InvalidOperationException("Mod Engine 3 could not start."))
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var output = ReadBoundedAsync(version.StandardOutput, timeout.Token);
            var error = ReadBoundedAsync(version.StandardError, timeout.Token);
            try
            {
                await version.WaitForExitAsync(timeout.Token);
                string text = await output + " " + await error;
                var match = Regex.Match(text, @"\b(\d+\.\d+\.\d+)\b", RegexOptions.None, TimeSpan.FromSeconds(1));
                if (version.ExitCode != 0 || !text.Contains("me3", StringComparison.OrdinalIgnoreCase) || !Version.TryParse(match.Value, out var detected) || detected < new Version(0,13,0))
                    throw new InvalidOperationException("Bundled Mod Engine 3 must be version 0.13.0 or newer. Restore the complete RAWR bundle.");
            }
            catch (OperationCanceledException) { if (!version.HasExited) version.Kill(); throw new InvalidOperationException("Mod Engine 3 did not respond to its version check."); }
        }
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using var process = startProcess(start) ?? throw new InvalidOperationException("Mod Engine 3 could not start.");
        using var launchTimeout = new CancellationTokenSource(startupTimeout);
        var stdout = ReadBoundedAsync(process.StandardOutput, launchTimeout.Token);
        var stderr = ReadBoundedAsync(process.StandardError, launchTimeout.Token);
        try
        {
            while (!isGameRunning())
            {
                if (process.HasExited && process.ExitCode != 0)
                    throw new InvalidOperationException($"Mod Engine 3 exited with code {process.ExitCode}. {await stderr} {await stdout}".Trim());
                await Task.Delay(250, launchTimeout.Token);
            }
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            throw new InvalidOperationException("Elden Ring did not start within 60 seconds. Check that Steam is open and the game is installed, then retry.");
        }
        finally { await launchTimeout.CancelAsync(); await Task.WhenAll(stdout, stderr); }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        char[] buffer = new char[1024];
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer, cancellationToken)) > 0)
                if (text.Length < 8192) text.Append(buffer, 0, Math.Min(count, 8192 - text.Length));
        }
        catch (OperationCanceledException) { }
        return text.ToString();
    }
}
