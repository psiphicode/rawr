using Rawr.Core.Runs;

namespace Rawr.Core.Tests.TestDoubles;

public sealed class FixedUtcClock : IUtcClock
{
    public FixedUtcClock(DateTimeOffset utcNow)
    {
        if (utcNow.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The fixed clock value must be UTC.", nameof(utcNow));
        }

        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; }
}
