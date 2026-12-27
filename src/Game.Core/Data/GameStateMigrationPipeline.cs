using System.Text.Json.Nodes;

namespace JiaHu.Core.Data;

public sealed class UnsupportedSchemaVersionException : Exception
{
    public int FoundVersion { get; }
    public int MinSupportedVersion { get; }
    public int MaxSupportedVersion { get; }
    public bool IsFutureVersion => FoundVersion > MaxSupportedVersion;

    public UnsupportedSchemaVersionException(int foundVersion, int minSupportedVersion, int maxSupportedVersion)
        : base(BuildMessage(foundVersion, minSupportedVersion, maxSupportedVersion))
    {
        FoundVersion = foundVersion;
        MinSupportedVersion = minSupportedVersion;
        MaxSupportedVersion = maxSupportedVersion;
    }

    public InvalidDataException ToInvalidDataException() => new(Message, this);

    private static string BuildMessage(int found, int min, int max) =>
        found > max
            ? $"不支援的存檔 SchemaVersion：{found}（存檔來自較新版本，目前僅支援 {min}～{max}）。"
            : $"不支援的存檔 SchemaVersion：{found}（目前支援 {min}～{max}）。";
}

public sealed record SchemaMigrationStep(
    int FromVersion,
    int ToVersion,
    string Description,
    Action<JsonObject, IList<string>> Apply);

public sealed record MigrationExecutionResult(
    int OriginalVersion,
    int FinalVersion,
    bool WasMigrated,
    IReadOnlyList<string> AppliedSteps,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Step-by-step SchemaVersion migration pipeline operating directly on JsonObject
/// before typed deserialization. Keeps every historical vN -> vN+1 step pure and testable.
/// </summary>
public sealed class GameStateMigrationPipeline
{
    public const int DefaultMinVersion = CoreInfo.MinSupportedSchemaVersion;

    public int MinSupportedVersion { get; }
    public int TargetVersion { get; }
    private readonly Dictionary<int, SchemaMigrationStep> _stepsByFromVersion;

    public static GameStateMigrationPipeline Default { get; } = new(
        targetVersion: CoreInfo.SchemaVersion,
        steps:
        [
            new SchemaMigrationStep(
                FromVersion: 1,
                ToVersion: 2,
                Description: "v1->v2: 補齊欠薪、山門建設、宗門天賦、裝備詞綴與弟子基礎預設欄位",
                Apply: MigrateV1ToV2)
        ],
        minSupportedVersion: CoreInfo.MinSupportedSchemaVersion);

    public GameStateMigrationPipeline(
        int targetVersion,
        IReadOnlyList<SchemaMigrationStep> steps,
        int minSupportedVersion = DefaultMinVersion)
    {
        if (minSupportedVersion < 1)
            throw new ArgumentException("MinSupportedVersion must be >= 1.", nameof(minSupportedVersion));
        if (targetVersion < minSupportedVersion)
            throw new ArgumentException("TargetVersion must be >= MinSupportedVersion.", nameof(targetVersion));

        _stepsByFromVersion = new Dictionary<int, SchemaMigrationStep>();
        foreach (var step in steps)
        {
            if (step.ToVersion != step.FromVersion + 1)
            {
                throw new ArgumentException(
                    $"Migration step must advance exactly one version ({step.FromVersion} -> {step.ToVersion}).",
                    nameof(steps));
            }
            if (!_stepsByFromVersion.TryAdd(step.FromVersion, step))
            {
                throw new ArgumentException(
                    $"Duplicate migration step registered for SchemaVersion {step.FromVersion}.",
                    nameof(steps));
            }
        }

        for (var v = minSupportedVersion; v < targetVersion; v++)
        {
            if (!_stepsByFromVersion.ContainsKey(v))
            {
                throw new ArgumentException(
                    $"Missing migration step from SchemaVersion {v} to {v + 1}.",
                    nameof(steps));
            }
        }

        MinSupportedVersion = minSupportedVersion;
        TargetVersion = targetVersion;
    }

    public MigrationExecutionResult Migrate(JsonObject root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var warnings = new List<string>();
        var applied = new List<string>();

        var version = ReadSchemaVersion(root, warnings);
        if (version < MinSupportedVersion || version > TargetVersion)
        {
            throw new UnsupportedSchemaVersionException(version, MinSupportedVersion, TargetVersion).ToInvalidDataException();
        }

        var original = version;
        while (version < TargetVersion)
        {
            var step = _stepsByFromVersion[version];
            step.Apply(root, warnings);
            version = step.ToVersion;
            SetCanonicalProperty(root, "SchemaVersion", JsonValue.Create(version));
            applied.Add(step.Description);
        }

        SetCanonicalProperty(root, "SchemaVersion", JsonValue.Create(version));

        return new MigrationExecutionResult(
            OriginalVersion: original,
            FinalVersion: version,
            WasMigrated: version != original,
            AppliedSteps: applied,
            Warnings: warnings);
    }

    private int ReadSchemaVersion(JsonObject root, IList<string> warnings)
    {
        if (!TryGetPropertyCaseInsensitive(root, "SchemaVersion", out var value))
        {
            warnings.Add("存檔缺少 SchemaVersion 欄位，已視為 v1 並執行遷移。");
            return 1;
        }

        if (value is JsonValue jsonVal)
        {
            if (jsonVal.TryGetValue<int>(out var intVersion))
                return intVersion;

            if (jsonVal.TryGetValue<double>(out var doubleVersion)
                && double.IsFinite(doubleVersion)
                && Math.Abs(doubleVersion - Math.Truncate(doubleVersion)) < 1e-9
                && doubleVersion >= int.MinValue
                && doubleVersion <= int.MaxValue)
            {
                return (int)doubleVersion;
            }
        }

        throw new UnsupportedSchemaVersionException(0, MinSupportedVersion, TargetVersion).ToInvalidDataException();
    }

    private static void MigrateV1ToV2(JsonObject root, IList<string> warnings)
    {
        // Clock defaults
        var clock = EnsureObject(root, "Clock");
        EnsureDefault(clock, "Year", () => JsonValue.Create(1));
        EnsureDefault(clock, "Month", () => JsonValue.Create(1));
        EnsureDefault(clock, "Decade", () => JsonValue.Create(1));
        EnsureDefault(clock, "Phase", () => JsonValue.Create("assignPhase"));

        // Sect defaults
        var sect = EnsureObject(root, "Sect");
        EnsureDefaultStringIfBlank(sect, "OriginId", "ori_orthodox");
        EnsureArray(sect, "SelectedTalentIds");
        EnsureArray(sect, "CustomActiveSkills");
        EnsureArray(sect, "ForgedLegendaryIds");
        EnsureArray(sect, "UnlockedManualIds");
        EnsureObject(sect, "Halls");

        var resources = EnsureObject(sect, "Resources");
        EnsureDefault(resources, "SalaryArrears", () => JsonValue.Create(0));

        var gridExisted = TryGetPropertyCaseInsensitive(sect, "MountainGrid", out var existingGrid)
                          && existingGrid is JsonObject;
        var grid = EnsureObject(sect, "MountainGrid");
        EnsureDefault(grid, "Width", () => JsonValue.Create(6));
        EnsureDefault(grid, "Height", () => JsonValue.Create(4));
        var tiles = EnsureArray(grid, "Tiles");
        if (!gridExisted)
        {
            warnings.Add("舊版存檔缺少山門建設資料（MountainGrid），將於載入時依既有堂口等級重建。");
        }
        foreach (var tileNode in tiles)
        {
            if (tileNode is not JsonObject tile) continue;
            var terrain = TryGetString(tile, "Terrain") ?? "plain";
            var isBoulders = string.Equals(terrain, "boulders", StringComparison.OrdinalIgnoreCase);
            EnsureDefault(tile, "Cleared", () => JsonValue.Create(!isBoulders));

            var buildingId = TryGetString(tile, "BuildingDefId");
            if (!string.IsNullOrWhiteSpace(buildingId))
            {
                if (!TryGetInt(tile, "Level", out var lvl) || lvl <= 0)
                {
                    SetCanonicalProperty(tile, "Level", JsonValue.Create(1));
                }
            }
            else
            {
                EnsureDefault(tile, "Level", () => JsonValue.Create(0));
            }
        }

        var inventory = EnsureArray(sect, "InventoryItems");
        foreach (var itemNode in inventory)
        {
            if (itemNode is JsonObject item) NormalizeEquipmentJson(item);
        }

        // Disciples defaults
        var disciples = EnsureArray(root, "Disciples");
        foreach (var discNode in disciples)
        {
            if (discNode is not JsonObject disc) continue;
            EnsureDefaultStringIfBlank(disc, "RealmId", "realm_1");
            if (!TryGetDouble(disc, "Potential", out var pot) || pot <= 0 || !double.IsFinite(pot))
            {
                SetCanonicalProperty(disc, "Potential", JsonValue.Create(1.0));
            }
            EnsureDefault(disc, "MaxHp", () => JsonValue.Create(100.0));
            EnsureDefault(disc, "Atk", () => JsonValue.Create(15.0));
            EnsureDefault(disc, "Def", () => JsonValue.Create(10.0));
            EnsureDefault(disc, "Speed", () => JsonValue.Create(50.0));
            EnsureDefault(disc, "MaxGuard", () => JsonValue.Create(100.0));
            EnsureDefault(disc, "MaxQi", () => JsonValue.Create(100.0));
            EnsureArray(disc, "TraitIds");
            EnsureObject(disc, "LearnedSkills");
            EnsureObject(disc, "Loadout");

            if (TryGetPropertyCaseInsensitive(disc, "WeaponInstance", out var weaponNode) && weaponNode is JsonObject weapon)
            {
                NormalizeEquipmentJson(weapon);
            }
            if (TryGetPropertyCaseInsensitive(disc, "ArmorInstance", out var armorNode) && armorNode is JsonObject armor)
            {
                NormalizeEquipmentJson(armor);
            }
        }

        // World defaults
        var world = EnsureObject(root, "World");
        EnsureArray(world, "Factions");
        EnsureArray(world, "MissionOffers");
        EnsureArray(world, "RecruitCandidates");
        EnsureArray(world, "Branches");
        EnsureArray(world, "SeenQiyuEventIds");
        EnsureArray(world, "ChronicleLog");
        EnsureDefault(world, "ExploredThisDecade", () => JsonValue.Create(false));
        if (!TryGetInt(world, "NextIdCounter", out var nextId) || nextId < 100)
        {
            SetCanonicalProperty(world, "NextIdCounter", JsonValue.Create(100));
        }
    }

    private static void NormalizeEquipmentJson(JsonObject item)
    {
        EnsureArray(item, "AffixIds");
        EnsureDefault(item, "EnhanceLevel", () => JsonValue.Create(0));
    }

    public static bool TryGetPropertyCaseInsensitive(JsonObject obj, string name, out JsonNode? value)
    {
        foreach (var kv in obj)
        {
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }
        value = null;
        return false;
    }

    public static void SetCanonicalProperty(JsonObject obj, string name, JsonNode? value)
    {
        var keysToRemove = obj
            .Where(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
            .Select(kv => kv.Key)
            .ToList();

        foreach (var k in keysToRemove)
        {
            obj.Remove(k);
        }

        obj[name] = value;
    }

    private static JsonObject EnsureObject(JsonObject parent, string name)
    {
        if (TryGetPropertyCaseInsensitive(parent, name, out var existing) && existing is JsonObject obj)
            return obj;

        var created = new JsonObject();
        SetCanonicalProperty(parent, name, created);
        return created;
    }

    private static JsonArray EnsureArray(JsonObject parent, string name)
    {
        if (TryGetPropertyCaseInsensitive(parent, name, out var existing) && existing is JsonArray arr)
            return arr;

        var created = new JsonArray();
        SetCanonicalProperty(parent, name, created);
        return created;
    }

    private static void EnsureDefault(JsonObject parent, string name, Func<JsonNode?> factory)
    {
        if (!TryGetPropertyCaseInsensitive(parent, name, out var existing) || existing is null)
        {
            SetCanonicalProperty(parent, name, factory());
        }
    }

    private static void EnsureDefaultStringIfBlank(JsonObject parent, string name, string defaultValue)
    {
        if (string.IsNullOrWhiteSpace(TryGetString(parent, name)))
        {
            SetCanonicalProperty(parent, name, JsonValue.Create(defaultValue));
        }
    }

    private static string? TryGetString(JsonObject parent, string name) =>
        TryGetPropertyCaseInsensitive(parent, name, out var node)
        && node is JsonValue val
        && val.TryGetValue<string>(out var s)
            ? s
            : null;

    private static bool TryGetInt(JsonObject parent, string name, out int result)
    {
        if (TryGetPropertyCaseInsensitive(parent, name, out var node)
            && node is JsonValue val
            && val.TryGetValue<int>(out var i))
        {
            result = i;
            return true;
        }
        result = 0;
        return false;
    }

    private static bool TryGetDouble(JsonObject parent, string name, out double result)
    {
        if (TryGetPropertyCaseInsensitive(parent, name, out var node) && node is JsonValue val)
        {
            if (val.TryGetValue<double>(out var d))
            {
                result = d;
                return true;
            }
            if (val.TryGetValue<int>(out var i))
            {
                result = i;
                return true;
            }
        }
        result = 0;
        return false;
    }
}
