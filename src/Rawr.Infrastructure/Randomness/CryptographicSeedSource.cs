using System.Security.Cryptography;
using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Randomness;

public sealed class CryptographicSeedSource : ISeedSource
{
    public byte[] GetSeed()
    {
        byte[] seed = new byte[32];
        RandomNumberGenerator.Fill(seed);
        return seed;
    }
}
