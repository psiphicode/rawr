using Rawr.Core.Runs;

namespace Rawr.Core.Tests.TestDoubles;

public sealed class FixedSeedSource : ISeedSource
{
    private readonly byte[] _seed;

    public FixedSeedSource(byte[] seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        _seed = seed.ToArray();
    }

    public byte[] GetSeed() => _seed.ToArray();
}
