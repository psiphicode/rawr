using System.Collections.ObjectModel;
using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public sealed record EligibilityCandidate
{
    public EligibilityCandidate(ChallengeItem item, int ticketCount)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (ticketCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ticketCount), ticketCount, "Ticket count must be positive.");
        }

        Item = item;
        TicketCount = ticketCount;
    }

    public ChallengeItem Item { get; }

    public int TicketCount { get; }
}

public sealed class EligibilityResult
{
    public EligibilityResult(DrawRequest filters, IEnumerable<EligibilityCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(candidates);

        Filters = filters;
        var materialized = new ReadOnlyCollection<EligibilityCandidate>(candidates.ToArray());
        Candidates = materialized;
        TotalTickets = materialized.Sum(candidate => candidate.TicketCount);
    }

    public DrawRequest Filters { get; }

    public IReadOnlyList<EligibilityCandidate> Candidates { get; }

    public int TotalTickets { get; }
}
