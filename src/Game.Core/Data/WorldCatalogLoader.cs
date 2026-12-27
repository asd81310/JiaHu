using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public static class WorldCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static WorldCatalog LoadFromFile(string path, GameCatalog battleCatalog, ProgressionCatalog progCatalog)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到江湖世界配置檔：{path}", path);
        }

        return LoadFromJson(File.ReadAllText(path), battleCatalog, progCatalog);
    }

    public static WorldCatalog LoadFromJson(string json, GameCatalog battleCatalog, ProgressionCatalog progCatalog)
    {
        var catalog = JsonSerializer.Deserialize<WorldCatalog>(json, JsonOptions)
                      ?? throw new InvalidDataException("無法解析 WorldCatalog JSON。");

        Validate(catalog, battleCatalog, progCatalog);
        catalog.RebuildIndexes();
        return catalog;
    }

    public static void Validate(WorldCatalog catalog, GameCatalog battleCatalog, ProgressionCatalog progCatalog)
    {
        var factionIds = catalog.Factions.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var traitIds = progCatalog.Traits.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var formationIds = battleCatalog.Formations.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var skillIds = battleCatalog.ActiveSkills.Select(x => x.Id)
            .Concat(battleCatalog.InternalArts.Select(x => x.Id))
            .Concat(battleCatalog.PassiveRules.Select(x => x.Id))
            .ToHashSet(StringComparer.Ordinal);

        if (catalog.Halls.Count != 6)
        {
            throw new InvalidDataException($"Halls 必須包含 6 大核心堂口，實際為 {catalog.Halls.Count}。");
        }

        foreach (var h in catalog.Halls)
        {
            if (!traitIds.Contains(h.PreferredTraitId))
            {
                throw new InvalidDataException($"Hall '{h.Id}'.PreferredTraitId 無效：'{h.PreferredTraitId}'。");
            }
        }

        foreach (var f in catalog.Factions)
        {
            foreach (var manualId in f.SignatureManualIds)
            {
                if (!skillIds.Contains(manualId))
                {
                    throw new InvalidDataException($"Faction '{f.Id}'.SignatureManualIds 含無效武學 ID：'{manualId}'。");
                }
            }
        }

        foreach (var m in catalog.MissionTemplates)
        {
            if (!factionIds.Contains(m.FactionId))
            {
                throw new InvalidDataException($"Mission '{m.Id}'.FactionId 無效：'{m.FactionId}'。");
            }
            if (!formationIds.Contains(m.EnemyTeam.FormationId))
            {
                throw new InvalidDataException($"Mission '{m.Id}' 陣法 ID 無效：'{m.EnemyTeam.FormationId}'。");
            }
        }

        if (!string.IsNullOrEmpty(catalog.EndgameCrisis.FactionId) && !factionIds.Contains(catalog.EndgameCrisis.FactionId))
        {
            throw new InvalidDataException($"EndgameCrisis.FactionId 無效：'{catalog.EndgameCrisis.FactionId}'。");
        }

        if (catalog.EndgameCrisis.Waves.Count == 0)
        {
            throw new InvalidDataException("EndgameCrisis.Waves 不得為空。");
        }
    }
}
