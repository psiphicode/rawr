namespace Rawr.Core.Runs;

public sealed class RunStorageException : Exception
{
    public RunStorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
