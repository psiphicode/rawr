namespace Rawr.Core.ChallengeItems;

public interface IChallengeItemCatalog
{
    CatalogVersion Version { get; }

    IReadOnlyList<ChallengeItem> Items { get; }

    ChallengeItem Get(ItemKey key);
    ChallengeItemDetails? GetDetails(ItemKey key) => null;
}
