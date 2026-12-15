using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Randomization;

public sealed record DrawAudit
{
    private const int Sha256HexLength = 64;

    public DrawAudit(
        string algorithmId,
        string seedHex,
        CatalogVersion catalogVersion,
        DrawRequest normalizedFilters,
        string eligiblePoolHash,
        ItemKey selectedKey,
        int selectedTicketIndex)
    {
        ArgumentNullException.ThrowIfNull(algorithmId);
        ArgumentNullException.ThrowIfNull(seedHex);
        ArgumentNullException.ThrowIfNull(catalogVersion);
        ArgumentNullException.ThrowIfNull(normalizedFilters);
        ArgumentNullException.ThrowIfNull(eligiblePoolHash);
        ArgumentNullException.ThrowIfNull(selectedKey);

        if (!string.Equals(algorithmId, HmacCounterRandom.AlgorithmId, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The draw algorithm must be '{HmacCounterRandom.AlgorithmId}'.",
                nameof(algorithmId));
        }

        ValidateSha256Hex(seedHex, nameof(seedHex), "seed");
        ValidateSha256Hex(eligiblePoolHash, nameof(eligiblePoolHash), "eligible pool hash");
        if (selectedTicketIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(selectedTicketIndex),
                selectedTicketIndex,
                "The selected ticket index cannot be negative.");
        }

        AlgorithmId = algorithmId;
        SeedHex = seedHex;
        CatalogVersion = catalogVersion;
        NormalizedFilters = normalizedFilters;
        EligiblePoolHash = eligiblePoolHash;
        SelectedKey = selectedKey;
        SelectedTicketIndex = selectedTicketIndex;
    }

    public string AlgorithmId { get; }

    public string SeedHex { get; }

    public CatalogVersion CatalogVersion { get; }

    public DrawRequest NormalizedFilters { get; }

    public string EligiblePoolHash { get; }

    public ItemKey SelectedKey { get; }

    public int SelectedTicketIndex { get; }

    private static void ValidateSha256Hex(string value, string parameterName, string description)
    {
        if (value.Length != Sha256HexLength || value.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException(
                $"The draw {description} must be a {Sha256HexLength}-character lowercase hexadecimal value.",
                parameterName);
        }
    }
}
