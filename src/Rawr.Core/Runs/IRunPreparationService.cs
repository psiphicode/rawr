namespace Rawr.Core.Runs;

public interface IRunPreparationService
{
    void Prepare(RunId runId, long expectedVersion);
    string GetProfilePath(RunId runId);
    void EnsureCurrentRun(RunId runId, long expectedVersion);
}

public interface IRegulationWriter
{
    void Write(string baseline, string output, RunSnapshot run);
}
