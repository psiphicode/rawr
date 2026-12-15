namespace Rawr.Core.Randomization;

public interface IDeterministicRandom
{
    int NextInt32(int exclusiveUpperBound);
}
