using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public abstract record DrawResult;

public sealed record ChallengeItemDrawn(ChallengeItem Item, DrawAudit Audit) : DrawResult;

public sealed record NoEligibleChallengeItems(DrawRequest Filters) : DrawResult;
