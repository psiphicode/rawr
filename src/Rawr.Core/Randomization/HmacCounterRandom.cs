using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Rawr.Core.Randomization;

public sealed class HmacCounterRandom : IDeterministicRandom
{
    public const string AlgorithmId = "hmac-sha256-rejection-v1";

    private const int SeedLength = 32;
    private const int BlockLength = 32;

    private readonly byte[] _seed;
    private byte[] _block = new byte[BlockLength];
    private int _blockOffset = BlockLength;
    private ulong _counter;

    public HmacCounterRandom(byte[] seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        if (seed.Length != SeedLength)
        {
            throw new ArgumentException($"The deterministic seed must contain exactly {SeedLength} bytes.", nameof(seed));
        }

        _seed = seed.ToArray();
    }

    public int NextInt32(int exclusiveUpperBound)
    {
        if (exclusiveUpperBound <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exclusiveUpperBound),
                exclusiveUpperBound,
                "The exclusive upper bound must be positive.");
        }

        uint bound = (uint)exclusiveUpperBound;
        uint rejectionThreshold = unchecked(0U - bound) % bound;

        uint sample;
        do
        {
            sample = NextUInt32();
        }
        while (sample < rejectionThreshold);

        return (int)(sample % bound);
    }

    private uint NextUInt32()
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        Fill(bytes);
        return BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }

    private void Fill(Span<byte> destination)
    {
        while (!destination.IsEmpty)
        {
            if (_blockOffset == BlockLength)
            {
                GenerateBlock();
            }

            int byteCount = Math.Min(destination.Length, BlockLength - _blockOffset);
            _block.AsSpan(_blockOffset, byteCount).CopyTo(destination);
            _blockOffset += byteCount;
            destination = destination[byteCount..];
        }
    }

    private void GenerateBlock()
    {
        Span<byte> counterBytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64BigEndian(counterBytes, _counter);
        _block = HMACSHA256.HashData(_seed, counterBytes);
        _counter = checked(_counter + 1);
        _blockOffset = 0;
    }
}
