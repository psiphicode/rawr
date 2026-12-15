namespace Rawr.Core.Runs;

public interface IUtcClock
{
    DateTimeOffset UtcNow { get; }
}
