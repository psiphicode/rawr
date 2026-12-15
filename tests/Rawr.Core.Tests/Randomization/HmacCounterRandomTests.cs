using Rawr.Core.Randomization;
using Xunit;

namespace Rawr.Core.Tests.Randomization;

public sealed class HmacCounterRandomTests
{
    [Fact]
    public void Fixed_seed_and_bound_produce_the_versioned_sequence()
    {
        byte[] seed = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        var first = new HmacCounterRandom(seed);
        var second = new HmacCounterRandom(seed);

        int[] firstSequence = Enumerable.Range(0, 9).Select(_ => first.NextInt32(7)).ToArray();
        int[] secondSequence = Enumerable.Range(0, 9).Select(_ => second.NextInt32(7)).ToArray();

        Assert.Equal([4, 6, 0, 3, 4, 4, 1, 0, 0], firstSequence);
        Assert.Equal(firstSequence, secondSequence);
    }

    [Fact]
    public void Non_power_of_two_bound_rejects_the_biased_lower_range()
    {
        byte[] seed = Enumerable.Repeat((byte)9, 32).ToArray();
        var random = new HmacCounterRandom(seed);

        int result = random.NextInt32(1_500_000_000);

        Assert.Equal(636_644_004, result);
        Assert.NotEqual(38_557_347, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Bound_must_be_positive(int bound)
    {
        var random = new HmacCounterRandom(new byte[32]);

        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt32(bound));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(33)]
    public void Seed_must_be_exactly_32_bytes(int length)
    {
        Assert.Throws<ArgumentException>(() => new HmacCounterRandom(new byte[length]));
    }
}
