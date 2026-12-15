namespace Rawr.Core.Runs;

public abstract record RunCommitResult;

public sealed record RunCommitted : RunCommitResult
{
    public RunCommitted(RunSnapshot run)
    {
        ArgumentNullException.ThrowIfNull(run);
        Run = run;
    }

    public RunSnapshot Run { get; }
}

public sealed record StaleRunDrawState : RunCommitResult;
