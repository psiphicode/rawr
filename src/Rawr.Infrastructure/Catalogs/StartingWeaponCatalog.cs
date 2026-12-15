using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Catalogs;

public sealed class StartingWeaponCatalog : IStartingWeaponCatalog
{
    private readonly FrozenDictionary<int, IReadOnlyList<StartingWeapon>> _choices;
    public StartingWeaponCatalog()
    {
        using Stream stream = typeof(StartingWeaponCatalog).Assembly.GetManifestResourceStream("Rawr.StartingWeapons.json")
            ?? throw new InvalidOperationException("The starting weapon catalog is missing.");
        var data = JsonSerializer.Deserialize<Dictionary<int, StartingWeapon[]>>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("The starting weapon catalog is empty.");
        if (data.Any(x => x.Key <= 0 || x.Value.Any(w => w is null)
            || x.Value.Select(w => w.WeaponId).Distinct().Count() != x.Value.Length))
            throw new InvalidOperationException("The starting weapon catalog has invalid or duplicate entries.");
        _choices = data.ToFrozenDictionary(x => x.Key, x => (IReadOnlyList<StartingWeapon>)Array.AsReadOnly(x.Value));
    }

    public IReadOnlyList<StartingWeapon> GetCompatibleWeapons(ChallengeItem ash)
    {
        ArgumentNullException.ThrowIfNull(ash);
        string suffix = ash.Key.Value[(ash.Key.Value.LastIndexOf(':') + 1)..];
        return ash.Kind == ChallengeItemKind.AshOfWar
            && int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            && _choices.TryGetValue(id, out var weapons) ? weapons : [];
    }
}
