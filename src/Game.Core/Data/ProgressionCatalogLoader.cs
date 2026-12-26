using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public static class ProgressionCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static ProgressionCatalog LoadFromFile(string path, GameCatalog battleCatalog)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到養成配置檔：{path}", path);
        }

        return LoadFromJson(File.ReadAllText(path), battleCatalog);
    }

    public static ProgressionCatalog LoadFromJson(string json, GameCatalog battleCatalog)
    {
        var catalog = JsonSerializer.Deserialize<ProgressionCatalog>(json, JsonOptions)
                      ?? throw new InvalidDataException("無法解析 ProgressionCatalog JSON。");

        Validate(catalog, battleCatalog);
        catalog.RebuildIndexes();
        return catalog;
    }

    public static void Validate(ProgressionCatalog catalog, GameCatalog battleCatalog)
    {
        var realmIds = EnsureUnique(catalog.Realms.Select(x => x.Id), "Realms");
        var traitIds = EnsureUnique(catalog.Traits.Select(x => x.Id), "Traits");
        var equipmentIds = EnsureUnique(catalog.EquipmentDefs.Select(x => x.Id), "EquipmentDefs");
        EnsureUnique(catalog.MasteryTiers.Select(x => x.Level.ToString()), "MasteryTiers");

        var allBattleSkillIds = battleCatalog.ActiveSkills.Select(x => x.Id)
            .Concat(battleCatalog.InternalArts.Select(x => x.Id))
            .Concat(battleCatalog.PassiveRules.Select(x => x.Id))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var r in catalog.Realms)
        {
            if (r.NextRealmId is not null && !realmIds.Contains(r.NextRealmId))
            {
                throw new InvalidDataException($"Realm '{r.Id}'.NextRealmId 引用了不存在的境界：'{r.NextRealmId}'。");
            }
        }

        foreach (var b in catalog.SkillTierBonuses)
        {
            if (!allBattleSkillIds.Contains(b.SkillId))
            {
                throw new InvalidDataException($"SkillTierBonuses 引用了不存在的武學 ID：'{b.SkillId}'。");
            }
        }

        foreach (var id in catalog.StarterCampaign.UnlockedManualIds)
        {
            if (!allBattleSkillIds.Contains(id))
            {
                throw new InvalidDataException($"StarterCampaign.UnlockedManualIds 引用了不存在的武學 ID：'{id}'。");
            }
        }

        foreach (var eqId in catalog.StarterCampaign.StarterInventoryEquipmentDefIds)
        {
            if (!equipmentIds.Contains(eqId))
            {
                throw new InvalidDataException($"StarterCampaign.StarterInventoryEquipmentDefIds 引用了不存在的裝備 ID：'{eqId}'。");
            }
        }

        EnsureUnique(catalog.StarterCampaign.StarterDisciples.Select(x => x.Id), "StarterDisciples");
        foreach (var d in catalog.StarterCampaign.StarterDisciples)
        {
            if (!realmIds.Contains(d.RealmId))
            {
                throw new InvalidDataException($"StarterDisciple '{d.Id}'.RealmId 不存在：'{d.RealmId}'。");
            }
            foreach (var tId in d.TraitIds)
            {
                if (!traitIds.Contains(tId))
                {
                    throw new InvalidDataException($"StarterDisciple '{d.Id}'.TraitIds 不存在：'{tId}'。");
                }
            }
            if (!allBattleSkillIds.Contains(d.ActiveSkillId)
                || !allBattleSkillIds.Contains(d.InternalArtId)
                || !allBattleSkillIds.Contains(d.PassiveRuleId))
            {
                throw new InvalidDataException($"StarterDisciple '{d.Id}' 的預設武學引用無效。");
            }
        }
    }

    private static HashSet<string> EnsureUnique(IEnumerable<string> ids, string section)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidDataException($"{section} 包含空白 ID。");
            }
            if (!set.Add(id))
            {
                throw new InvalidDataException($"{section} 包含重複 ID：'{id}'。");
            }
        }
        return set;
    }
}
