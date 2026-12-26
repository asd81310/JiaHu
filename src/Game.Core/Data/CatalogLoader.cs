using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Models;

namespace JiaHu.Core.Data;

public static class CatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static GameCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到資料配置檔：{path}", path);
        }

        var json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    public static GameCatalog LoadFromJson(string json)
    {
        var catalog = JsonSerializer.Deserialize<GameCatalog>(json, JsonOptions)
                      ?? throw new InvalidDataException("無法解析 GameCatalog JSON。");

        Validate(catalog);
        catalog.RebuildIndexes();
        return catalog;
    }

    public static void Validate(GameCatalog catalog)
    {
        var activeIds = EnsureUniqueIds(catalog.ActiveSkills.Select(x => x.Id), "ActiveSkills");
        var internalIds = EnsureUniqueIds(catalog.InternalArts.Select(x => x.Id), "InternalArts");
        var passiveIds = EnsureUniqueIds(catalog.PassiveRules.Select(x => x.Id), "PassiveRules");
        var formationIds = EnsureUniqueIds(catalog.Formations.Select(x => x.Id), "Formations");
        var discipleIds = EnsureUniqueIds(catalog.Disciples.Select(x => x.Id), "Disciples");

        foreach (var d in catalog.Disciples)
        {
            RequireId(activeIds, d.DefaultActiveSkillId, $"Disciple '{d.Id}'.DefaultActiveSkillId");
            RequireId(internalIds, d.DefaultInternalArtId, $"Disciple '{d.Id}'.DefaultInternalArtId");
            RequireId(passiveIds, d.DefaultPassiveRuleId, $"Disciple '{d.Id}'.DefaultPassiveRuleId");
        }

        foreach (var preset in catalog.PlayerPresets)
        {
            ValidateTeamPreset(preset, formationIds, discipleIds, activeIds, internalIds, passiveIds, $"PlayerPreset '{preset.Id}'");
        }

        foreach (var stage in catalog.Stages)
        {
            ValidateTeamPreset(stage.EnemyTeam, formationIds, discipleIds, activeIds, internalIds, passiveIds, $"Stage '{stage.Id}'.EnemyTeam");
        }
    }

    private static HashSet<string> EnsureUniqueIds(IEnumerable<string> ids, string sectionName)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidDataException($"{sectionName} 包含空白 Id。");
            }

            if (!set.Add(id))
            {
                throw new InvalidDataException($"{sectionName} 包含重複 Id：'{id}'。");
            }
        }

        return set;
    }

    private static void RequireId(HashSet<string> set, string id, string context)
    {
        if (!set.Contains(id))
        {
            throw new InvalidDataException($"{context} 引用了不存在的 Id：'{id}'。");
        }
    }

    private static void ValidateTeamPreset(
        TeamPresetDef preset,
        HashSet<string> formationIds,
        HashSet<string> discipleIds,
        HashSet<string> activeIds,
        HashSet<string> internalIds,
        HashSet<string> passiveIds,
        string context)
    {
        RequireId(formationIds, preset.FormationId, $"{context}.FormationId");

        if (preset.Slots.Count == 0 || preset.Slots.Count > 5)
        {
            throw new InvalidDataException($"{context} 上陣人數必須為 1～5 人，實際為 {preset.Slots.Count}。");
        }

        var usedPositions = new HashSet<(int Row, int Col)>();
        foreach (var slot in preset.Slots)
        {
            if (slot.Row < 0 || slot.Row > 1 || slot.Col < 0 || slot.Col > 2)
            {
                throw new InvalidDataException($"{context} 站位超出 3×2 陣型範圍：({slot.Row}, {slot.Col})。");
            }

            if (!usedPositions.Add((slot.Row, slot.Col)))
            {
                throw new InvalidDataException($"{context} 發生重複站位：({slot.Row}, {slot.Col})。");
            }

            RequireId(discipleIds, slot.DiscipleId, $"{context}.Slot.DiscipleId");
            RequireId(activeIds, slot.ActiveSkillId, $"{context}.Slot.ActiveSkillId");
            RequireId(internalIds, slot.InternalArtId, $"{context}.Slot.InternalArtId");
            RequireId(passiveIds, slot.PassiveRuleId, $"{context}.Slot.PassiveRuleId");
        }
    }
}
