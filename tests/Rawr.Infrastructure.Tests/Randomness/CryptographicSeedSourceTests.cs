using Rawr.Infrastructure.Randomness;
using Xunit;

namespace Rawr.Infrastructure.Tests.Randomness;

public sealed class CryptographicSeedSourceTests
{
    [Fact]
    public void Creates_a_fresh_32_byte_seed_for_each_request()
    {
        var source = new CryptographicSeedSource();

        byte[] first = source.GetSeed();
        byte[] second = source.GetSeed();

        Assert.Equal(32, first.Length);
        Assert.Equal(32, second.Length);
        Assert.NotSame(first, second);
    }
}
