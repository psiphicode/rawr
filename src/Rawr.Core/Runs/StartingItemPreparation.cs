using System.Globalization;
using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Runs;

/// <summary>Logical row inputs for the regulation writer. Does not write game files.</summary>
public sealed record StartingItemPreparation
{
    private StartingItemPreparation(string awardParam, int awardItemId, int? baseWeaponId, int? gemId)
    {
        AwardParam = awardParam;
        AwardItemId = awardItemId;
        BaseWeaponId = baseWeaponId;
        GemId = gemId;
    }

    public const int CustomWeaponRowId = 3008000;
    public int ItemLotRowId => 8000;
    public string AwardParam { get; }
    public int AwardItemId { get; }
    public int? BaseWeaponId { get; }
    public int? GemId { get; }

    public static StartingItemPreparation From(RunSnapshot run)
    {
        ArgumentNullException.ThrowIfNull(run);
        string suffix = run.Item.Key.Value[(run.Item.Key.Value.LastIndexOf(':') + 1)..];
        if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int itemId) || itemId <= 0)
            throw new InvalidOperationException("The selected item has no numeric regulation ID.");
        if (run.StartingWeapon is { } weapon)
            return new("EquipParamCustomWeapon", CustomWeaponRowId, weapon.WeaponId, itemId);
        string param = run.Item.Kind switch
        {
            ChallengeItemKind.Weapon => "EquipParamWeapon",
            ChallengeItemKind.AshOfWar => "EquipParamGem",
            ChallengeItemKind.Sorcery or ChallengeItemKind.Incantation => "EquipParamGoods",
            _ => throw new InvalidOperationException("Unsupported challenge type."),
        };
        return new(param, itemId, null, null);
    }
}
