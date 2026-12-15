namespace Rawr.Core.Runs;

public sealed class NoEligibleChallengeItemsException : InvalidOperationException
{
    public NoEligibleChallengeItemsException()
        : base("No eligible challenge items are available.")
    {
    }
}
