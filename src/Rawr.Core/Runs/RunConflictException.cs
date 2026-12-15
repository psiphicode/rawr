namespace Rawr.Core.Runs;

public sealed class RunConflictException : Exception
{
    public RunConflictException(string message)
        : base(message)
    {
    }
}
