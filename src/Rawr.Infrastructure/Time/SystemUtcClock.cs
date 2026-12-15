using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Time;

public sealed class SystemUtcClock : IUtcClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
