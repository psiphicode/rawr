namespace Rawr.Core.Runs;

public interface IRunLaunchService
{
    Task LaunchAsync(RunId runId, long expectedVersion);
}
