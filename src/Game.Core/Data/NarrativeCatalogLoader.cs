using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public static class NarrativeCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static NarrativeCatalog LoadFromFile(
        string path,
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        WorldCatalog worldCatalog)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到開局與奇遇配置檔：{path}", path);
        }

        return LoadFromJson(File.ReadAllText(path), battleCatalog, progCatalog, worldCatalog);
    }

    public static NarrativeCatalog LoadFromJson(
        string json,
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        WorldCatalog worldCatalog)
    {
        var catalog = JsonSerializer.Deserialize<NarrativeCatalog>(json, JsonOptions)
                      ?? throw new InvalidDataException("無法解析 NarrativeCatalog JSON。");

        Validate(catalog, battleCatalog, progCatalog, worldCatalog);
        catalog.RebuildIndexes();
        return catalog;
    }

    public static void Validate(
        NarrativeCatalog catalog,
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        WorldCatalog worldCatalog)
    {
        var skillIds = battleCatalog.ActiveSkills.Select(x => x.Id)
            .Concat(battleCatalog.InternalArts.Select(x => x.Id))
            .Concat(battleCatalog.PassiveRules.Select(x => x.Id))
            .ToHashSet(StringComparer.Ordinal);
        var traitIds = progCatalog.Traits.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var eqIds = progCatalog.EquipmentDefs.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var factionIds = worldCatalog.Factions.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var nodeIds = catalog.MapNodes.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);

        if (catalog.Origins.Count == 0)
            throw new InvalidDataException("NarrativeCatalog.Origins 不得為空。");

        foreach (var o in catalog.Origins)
        {
            foreach (var mid in o.UnlockManualIds)
                if (!skillIds.Contains(mid))
                    throw new InvalidDataException($"Origin '{o.Id}' 引用無效秘籍：'{mid}'。");
            foreach (var eid in o.GrantEquipmentDefIds)
                if (!eqIds.Contains(eid))
                    throw new InvalidDataException($"Origin '{o.Id}' 引用無效裝備：'{eid}'。");
        }

        if (catalog.Talents.Count > 0)
        {
            var seenTalentIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in catalog.Talents)
            {
                if (string.IsNullOrWhiteSpace(t.Id))
                    throw new InvalidDataException("SectTalentDef.Id 不得為空。");
                if (string.IsNullOrWhiteSpace(t.Name))
                    throw new InvalidDataException($"SectTalentDef '{t.Id}' 的 Name 不得為空。");
                if (!seenTalentIds.Add(t.Id))
                    throw new InvalidDataException($"SectTalentDef ID 重複：'{t.Id}'。");
            }
        }

        foreach (var e in catalog.MapEdges)
        {
            if (!nodeIds.Contains(e.FromId) || !nodeIds.Contains(e.ToId))
                throw new InvalidDataException($"MapEdge ({e.FromId} -> {e.ToId}) 引用無效節點。");
        }

        foreach (var q in catalog.QiyuEvents)
        {
            if (q.Choices.Count == 0)
                throw new InvalidDataException($"QiyuEvent '{q.Id}' 至少須有一個選項。");
            foreach (var c in q.Choices)
            {
                if (!string.IsNullOrEmpty(c.Requirement.RequiredTraitId) && !traitIds.Contains(c.Requirement.RequiredTraitId))
                    throw new InvalidDataException($"QiyuEvent '{q.Id}' 引用無效特質：'{c.Requirement.RequiredTraitId}'。");
                if (!string.IsNullOrEmpty(c.Outcome.GrantEquipmentDefId) && !eqIds.Contains(c.Outcome.GrantEquipmentDefId))
                    throw new InvalidDataException($"QiyuEvent '{q.Id}' 引用無效裝備：'{c.Outcome.GrantEquipmentDefId}'。");
                if (!string.IsNullOrEmpty(c.Outcome.TargetFactionId) && !factionIds.Contains(c.Outcome.TargetFactionId))
                    throw new InvalidDataException($"QiyuEvent '{q.Id}' 引用無效門派：'{c.Outcome.TargetFactionId}'。");
            }
        }
    }
}
