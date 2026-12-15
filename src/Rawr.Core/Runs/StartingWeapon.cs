namespace Rawr.Core.Runs;

/// <summary>A supporting weapon, not a second challenge selection.</summary>
public sealed record StartingWeapon
{
    public StartingWeapon(int weaponId, string displayName, string className)
    {
        if (weaponId <= 0) throw new ArgumentOutOfRangeException(nameof(weaponId));
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(className);
        WeaponId = weaponId;
        DisplayName = displayName;
        ClassName = className;
    }
    public int WeaponId { get; }
    public string DisplayName { get; }
    public string ClassName { get; }
}
