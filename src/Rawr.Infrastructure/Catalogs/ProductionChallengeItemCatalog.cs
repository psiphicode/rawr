using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Rawr.Core.ChallengeItems;

namespace Rawr.Infrastructure.Catalogs;

public sealed class ProductionChallengeItemCatalog : IChallengeItemCatalog
{
    private readonly FrozenDictionary<ItemKey, ChallengeItem> _items;
    private readonly FrozenDictionary<ItemKey, ChallengeItemDetails> _details;

    public ProductionChallengeItemCatalog() : this(ReadBundled()) { }

    internal ProductionChallengeItemCatalog(string json)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        var document = JsonSerializer.Deserialize<CatalogDocument>(json, options)
            ?? throw new InvalidOperationException("The production catalog is empty.");
        Version = new CatalogVersion(document.Version);
        var items = new List<ChallengeItem>();
        var details = new Dictionary<ItemKey, ChallengeItemDetails>();
        foreach (var entry in document.Items)
        {
            string table = entry.Kind switch
            {
                ChallengeItemKind.Weapon => "EquipParamWeapon",
                ChallengeItemKind.Sorcery or ChallengeItemKind.Incantation => "EquipParamGoods",
                ChallengeItemKind.AshOfWar => "EquipParamGem",
                _ => throw new InvalidOperationException("Unsupported catalog kind."),
            };
            if (!entry.Key.StartsWith(table + ":", StringComparison.Ordinal)
                || !int.TryParse(entry.Key[(table.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                || id <= 0 || entry.Key != $"{table}:{id}")
                throw new InvalidOperationException("Catalog identities must use the matching parameter table and canonical row ID.");
            var item = new ChallengeItem(new ItemKey(entry.Key), entry.DisplayName, entry.Kind, entry.ClassName, []);
            items.Add(item);
            details.Add(item.Key, new ChallengeItemDetails(entry.Requirements, entry.Weight,
                entry.DamageTypes, entry.Casting, entry.Ammunition, entry.CompatibleWeaponTypes));
        }
        if (items.Count == 0) throw new InvalidOperationException("The production catalog has no choices.");
        Items = items.AsReadOnly();
        _items = items.ToFrozenDictionary(x => x.Key);
        _details = details.ToFrozenDictionary();
    }

    public CatalogVersion Version { get; }
    public IReadOnlyList<ChallengeItem> Items { get; }
    public ChallengeItem Get(ItemKey key) => _items[key];
    public ChallengeItemDetails? GetDetails(ItemKey key) => _details.GetValueOrDefault(key);

    private static string ReadBundled()
    {
        using var stream = typeof(ProductionChallengeItemCatalog).Assembly.GetManifestResourceStream("Rawr.ChallengeCatalog.json")
            ?? throw new InvalidOperationException("The production catalog resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed record CatalogDocument(string Version, ItemDocument[] Items);
    private sealed record ItemDocument(string Key, string DisplayName, ChallengeItemKind Kind, string ClassName,
        Dictionary<PrimaryStat, int> Requirements, decimal? Weight, string[] DamageTypes,
        string[] Casting, string[] Ammunition, string[] CompatibleWeaponTypes);
}
