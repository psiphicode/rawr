using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Persistence;

public static class CanonicalJson
{
    public static string SerializeRunSnapshot(RunSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return Write(writer => WriteSnapshot(writer, snapshot));
    }

    public static string SerializeDrawAudit(DrawAudit audit)
    {
        ArgumentNullException.ThrowIfNull(audit);
        return Write(writer => WriteAudit(writer, audit));
    }

    public static RunSnapshot DeserializeRunSnapshot(string json) => Parse(json, document => ReadSnapshot(document.RootElement), SerializeRunSnapshot);

    public static DrawAudit DeserializeDrawAudit(string json) => Parse(json, document => ReadAudit(document.RootElement), SerializeDrawAudit);

    private static T Parse<T>(string json, Func<JsonDocument, T> read, Func<T, string> serialize)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            T value = read(document);
            if (!string.Equals(json, serialize(value), StringComparison.Ordinal))
            {
                throw new ArgumentException("The JSON is not in canonical form.", nameof(json));
            }

            return value;
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("The JSON is invalid.", nameof(json), exception);
        }
    }

    private static string Write(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Indented = false,
        }))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteSnapshot(Utf8JsonWriter writer, RunSnapshot snapshot)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("audit");
        WriteAudit(writer, snapshot.Audit);
        writer.WriteString("buildState", BuildStateToken(snapshot.BuildState));
        writer.WriteString("createdAtUtc", Timestamp(snapshot.CreatedAtUtc));
        writer.WriteString("id", snapshot.Id.Value.ToString("D"));
        writer.WritePropertyName("item");
        WriteItem(writer, snapshot.Item);
        writer.WriteString("lifecycle", LifecycleToken(snapshot.Lifecycle));
        if (snapshot.StartingWeapon is { } weapon)
        {
            writer.WritePropertyName("startingWeapon");
            writer.WriteStartObject();
            writer.WriteString("className", weapon.ClassName);
            writer.WriteString("displayName", weapon.DisplayName);
            writer.WriteNumber("weaponId", weapon.WeaponId);
            writer.WriteEndObject();
        }
        writer.WriteNumber("version", snapshot.Version);
        if (snapshot.VictoryCondition is { } condition) writer.WriteString("victoryCondition", condition.ToString());
        writer.WriteEndObject();
    }

    private static void WriteItem(Utf8JsonWriter writer, ChallengeItem item)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("affinities");
        writer.WriteStartArray();
        foreach (PrimaryStat affinity in item.Affinities.OrderBy(StatToken, StringComparer.Ordinal))
        {
            writer.WriteStringValue(StatToken(affinity));
        }

        writer.WriteEndArray();
        writer.WriteString("className", item.ClassName);
        writer.WriteString("displayName", item.DisplayName);
        writer.WriteString("key", item.Key.Value);
        writer.WriteString("kind", KindToken(item.Kind));
        writer.WriteEndObject();
    }

    private static void WriteAudit(Utf8JsonWriter writer, DrawAudit audit)
    {
        writer.WriteStartObject();
        writer.WriteString("algorithmId", audit.AlgorithmId);
        writer.WriteString("catalogVersion", audit.CatalogVersion.Value);
        writer.WriteString("eligiblePoolHash", audit.EligiblePoolHash);
        writer.WritePropertyName("normalizedFilters");
        WriteRequest(writer, audit.NormalizedFilters);
        writer.WriteString("seedHex", audit.SeedHex);
        writer.WriteString("selectedKey", audit.SelectedKey.Value);
        writer.WriteNumber("selectedTicketIndex", audit.SelectedTicketIndex);
        writer.WriteEndObject();
    }

    private static void WriteRequest(Utf8JsonWriter writer, DrawRequest request)
    {
        writer.WriteStartObject();
        WriteKeys(writer, "abandonedItemKeys", request.AbandonedItemKeys);
        WriteKeys(writer, "activeItemKeys", request.ActiveItemKeys);
        writer.WriteString("classSelectionMode", ClassSelectionToken(request.ClassSelectionMode));
        WriteKeys(writer, "completedItemKeys", request.CompletedItemKeys);
        writer.WriteString("poolMode", PoolToken(request.PoolMode));
        if (request.SelectedStat is null)
        {
            writer.WriteNull("selectedStat");
        }
        else
        {
            writer.WriteString("selectedStat", StatToken(request.SelectedStat.Value));
        }

        if (request.SpecificClass is null)
        {
            writer.WriteNull("specificClass");
        }
        else
        {
            writer.WriteString("specificClass", request.SpecificClass);
        }

        writer.WriteString("statSelectionMode", StatSelectionToken(request.StatSelectionMode));
        writer.WriteEndObject();
    }

    private static void WriteKeys(Utf8JsonWriter writer, string name, IReadOnlyList<ItemKey> keys)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        foreach (ItemKey key in keys.OrderBy(key => key.Value, StringComparer.Ordinal))
        {
            writer.WriteStringValue(key.Value);
        }

        writer.WriteEndArray();
    }

    private static RunSnapshot ReadSnapshot(JsonElement element)
    {
        bool hasWeapon = element.TryGetProperty("startingWeapon", out JsonElement weapon);
        bool hasCondition = element.TryGetProperty("victoryCondition", out _);
        var properties = new List<string> { "audit", "buildState", "createdAtUtc", "id", "item", "lifecycle", "version" };
        if (hasWeapon) properties.Add("startingWeapon");
        if (hasCondition) properties.Add("victoryCondition");
        RequireProperties(element, properties.ToArray());
        VictoryCondition? condition = hasCondition ? String(element, "victoryCondition") switch
        {
            "AnyPercent" => VictoryCondition.AnyPercent,
            "TwoGods" => VictoryCondition.TwoGods,
            "AllRemembrances" => VictoryCondition.AllRemembrances,
            "FourGods" => VictoryCondition.FourGods,
            _ => throw new ArgumentException("Unsupported victory condition."),
        } : null;
        StartingWeapon? startingWeapon = null;
        if (hasWeapon)
        {
            RequireProperties(weapon, "className", "displayName", "weaponId");
            startingWeapon = new StartingWeapon(Int32(weapon, "weaponId"), String(weapon, "displayName"), String(weapon, "className"));
        }
        DrawAudit audit = ReadAudit(element.GetProperty("audit"));
        return new RunSnapshot(
            new RunId(Guid.ParseExact(String(element, "id"), "D")),
            ReadItem(element.GetProperty("item")),
            audit,
            ParseLifecycle(String(element, "lifecycle")),
            ParseBuildState(String(element, "buildState")),
            ParseTimestamp(String(element, "createdAtUtc")),
            Int64(element, "version"), startingWeapon, condition);
    }

    private static ChallengeItem ReadItem(JsonElement element)
    {
        RequireProperties(element, "affinities", "className", "displayName", "key", "kind");
        return new ChallengeItem(
            new ItemKey(String(element, "key")),
            String(element, "displayName"),
            ParseKind(String(element, "kind")),
            String(element, "className"),
            Array(element, "affinities").Select(value => ParseStat(String(value))).ToArray());
    }

    private static DrawAudit ReadAudit(JsonElement element)
    {
        RequireProperties(element, "algorithmId", "catalogVersion", "eligiblePoolHash", "normalizedFilters", "seedHex", "selectedKey", "selectedTicketIndex");
        return new DrawAudit(
            String(element, "algorithmId"),
            String(element, "seedHex"),
            new CatalogVersion(String(element, "catalogVersion")),
            ReadRequest(element.GetProperty("normalizedFilters")),
            String(element, "eligiblePoolHash"),
            new ItemKey(String(element, "selectedKey")),
            Int32(element, "selectedTicketIndex"));
    }

    private static DrawRequest ReadRequest(JsonElement element)
    {
        RequireProperties(element, "abandonedItemKeys", "activeItemKeys", "classSelectionMode", "completedItemKeys", "poolMode", "selectedStat", "specificClass", "statSelectionMode");
        JsonElement selectedStat = element.GetProperty("selectedStat");
        JsonElement specificClass = element.GetProperty("specificClass");
        return new DrawRequest(
            ParsePool(String(element, "poolMode")),
            ParseClassSelection(String(element, "classSelectionMode")),
            specificClass.ValueKind == JsonValueKind.Null ? null : String(specificClass),
            ParseStatSelection(String(element, "statSelectionMode")),
            selectedStat.ValueKind == JsonValueKind.Null ? null : ParseStat(String(selectedStat)),
            ReadKeys(element, "activeItemKeys"),
            ReadKeys(element, "completedItemKeys"),
            ReadKeys(element, "abandonedItemKeys"));
    }

    private static IEnumerable<ItemKey> ReadKeys(JsonElement element, string name) => Array(element, name).Select(value => new ItemKey(String(value))).ToArray();

    private static JsonElement[] Array(JsonElement element, string name)
    {
        JsonElement value = element.GetProperty(name);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException($"The '{name}' JSON property must be an array.");
        }

        return value.EnumerateArray().ToArray();
    }

    private static string String(JsonElement element, string name) => String(element.GetProperty(name));

    private static string String(JsonElement element) => element.ValueKind == JsonValueKind.String
        ? element.GetString() ?? throw new ArgumentException("A JSON string cannot be null.")
        : throw new ArgumentException("A JSON value must be a string.");

    private static long Int64(JsonElement element, string name) => element.GetProperty(name).TryGetInt64(out long value)
        ? value
        : throw new ArgumentException($"The '{name}' JSON property must be an integer.");

    private static int Int32(JsonElement element, string name) => element.GetProperty(name).TryGetInt32(out int value)
        ? value
        : throw new ArgumentException($"The '{name}' JSON property must be an integer.");

    private static void RequireProperties(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("A JSON value must be an object.");
        }

        HashSet<string> expected = new(names, StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!expected.Remove(property.Name))
            {
                throw new ArgumentException($"The JSON property '{property.Name}' is not supported.");
            }
        }

        if (expected.Count != 0)
        {
            throw new ArgumentException($"The JSON property '{expected.First()}' is required.");
        }
    }

    private static string Timestamp(DateTimeOffset value) => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTimestamp(string value)
    {
        DateTimeOffset timestamp = DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);
        if (timestamp.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A persisted timestamp must be UTC.");
        }

        return timestamp;
    }

    private static string LifecycleToken(RunLifecycle value) => value switch
    {
        RunLifecycle.Active => "active",
        RunLifecycle.Completed => "completed",
        RunLifecycle.Abandoned => "abandoned",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static RunLifecycle ParseLifecycle(string value) => value switch
    {
        "active" => RunLifecycle.Active,
        "completed" => RunLifecycle.Completed,
        "abandoned" => RunLifecycle.Abandoned,
        _ => throw new ArgumentException("The run lifecycle token is not supported."),
    };

    private static string BuildStateToken(RunBuildState value) => value.ToString().ToLowerInvariant();

    private static RunBuildState ParseBuildState(string value) => value switch
    {
        "pending" => RunBuildState.Pending,
        "staging" => RunBuildState.Staging,
        "ready" => RunBuildState.Ready,
        "failed" => RunBuildState.Failed,
        _ => throw new ArgumentException("The build state token is not supported."),
    };

    private static string KindToken(ChallengeItemKind value) => value == ChallengeItemKind.AshOfWar ? "ashOfWar" : value.ToString().ToLowerInvariant();

    private static ChallengeItemKind ParseKind(string value) => value switch
    {
        "weapon" => ChallengeItemKind.Weapon,
        "sorcery" => ChallengeItemKind.Sorcery,
        "incantation" => ChallengeItemKind.Incantation,
        "ashOfWar" => ChallengeItemKind.AshOfWar,
        _ => throw new ArgumentException("The challenge item kind token is not supported."),
    };

    private static string StatToken(PrimaryStat value) => value.ToString().ToLowerInvariant();

    private static PrimaryStat ParseStat(string value) => value switch
    {
        "strength" => PrimaryStat.Strength,
        "dexterity" => PrimaryStat.Dexterity,
        "intelligence" => PrimaryStat.Intelligence,
        "faith" => PrimaryStat.Faith,
        "arcane" => PrimaryStat.Arcane,
        _ => throw new ArgumentException("The primary stat token is not supported."),
    };

    private static string PoolToken(PoolMode value) => value switch
    {
        PoolMode.WeaponsOnly => "weaponsOnly",
        PoolMode.WeaponsAndOffensiveSpells => "weaponsAndOffensiveSpells",
        PoolMode.OffensiveSpellsOnly => "offensiveSpellsOnly",
        PoolMode.SorceriesOnly => "sorceriesOnly",
        PoolMode.IncantationsOnly => "incantationsOnly",
        PoolMode.AshesOfWarOnly => "ashesOfWarOnly",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static PoolMode ParsePool(string value) => value switch
    {
        "weaponsOnly" => PoolMode.WeaponsOnly,
        "weaponsAndOffensiveSpells" => PoolMode.WeaponsAndOffensiveSpells,
        "offensiveSpellsOnly" => PoolMode.OffensiveSpellsOnly,
        "sorceriesOnly" => PoolMode.SorceriesOnly,
        "incantationsOnly" => PoolMode.IncantationsOnly,
        "ashesOfWarOnly" => PoolMode.AshesOfWarOnly,
        _ => throw new ArgumentException("The pool mode token is not supported."),
    };

    private static string ClassSelectionToken(ClassSelectionMode value) => value switch
    {
        ClassSelectionMode.AnyClass => "anyClass",
        ClassSelectionMode.SpecificClass => "specificClass",
        ClassSelectionMode.UnusedClass => "unusedClass",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static ClassSelectionMode ParseClassSelection(string value) => value switch
    {
        "anyClass" => ClassSelectionMode.AnyClass,
        "specificClass" => ClassSelectionMode.SpecificClass,
        "unusedClass" => ClassSelectionMode.UnusedClass,
        _ => throw new ArgumentException("The class selection token is not supported."),
    };

    private static string StatSelectionToken(StatSelectionMode value) => value.ToString().ToLowerInvariant();

    private static StatSelectionMode ParseStatSelection(string value) => value switch
    {
        "none" => StatSelectionMode.None,
        "favor" => StatSelectionMode.Favor,
        "require" => StatSelectionMode.Require,
        _ => throw new ArgumentException("The stat selection mode token is not supported."),
    };
}
