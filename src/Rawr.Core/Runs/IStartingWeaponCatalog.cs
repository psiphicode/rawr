using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Runs;

public interface IStartingWeaponCatalog
{
    IReadOnlyList<StartingWeapon> GetCompatibleWeapons(ChallengeItem ash);
}
