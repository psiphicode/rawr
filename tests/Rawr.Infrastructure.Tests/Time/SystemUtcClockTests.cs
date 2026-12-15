using Rawr.Infrastructure.Time;
using Xunit;

namespace Rawr.Infrastructure.Tests.Time;

public sealed class SystemUtcClockTests
{
    [Fact]
    public void Returns_a_utc_timestamp() => Assert.Equal(TimeSpan.Zero, new SystemUtcClock().UtcNow.Offset);
}
