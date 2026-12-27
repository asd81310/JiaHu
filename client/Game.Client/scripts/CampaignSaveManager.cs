using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public static class CampaignSaveManager
{
    private static string ResolveDataPath(string fileName)
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", fileName));
        if (File.Exists(candidate1)) return candidate1;
        return Path.Combine(AppContext.BaseDirectory, "data", fileName);
    }

    public static GameCatalog LoadCatalog() =>
        CatalogLoader.LoadFromFile(ResolveDataPath("spike01_catalog.json"));

    public static ProgressionCatalog LoadProgressionCatalog(GameCatalog battleCatalog) =>
        ProgressionCatalogLoader.LoadFromFile(ResolveDataPath("slice01_progression.json"), battleCatalog);

    public static WorldCatalog LoadWorldCatalog(GameCatalog battleCatalog, ProgressionCatalog progCatalog) =>
        WorldCatalogLoader.LoadFromFile(ResolveDataPath("slice02_04_world.json"), battleCatalog, progCatalog);

    public static NarrativeCatalog LoadNarrativeCatalog(GameCatalog battleCatalog, ProgressionCatalog progCatalog, WorldCatalog worldCatalog) =>
        NarrativeCatalogLoader.LoadFromFile(ResolveDataPath("slice05_07_events.json"), battleCatalog, progCatalog, worldCatalog);

    public static EquipmentExpansionCatalog LoadEquipmentExpansion() =>
        EquipmentAffixCatalogLoader.LoadFromFile(ResolveDataPath("slice12_equipment.json"));

    public static ConstructionCatalog LoadConstructionCatalog() =>
        ConstructionCatalogLoader.LoadFromFile(ResolveDataPath("slice10_construction.json"));

    public static string GetSavePath() =>
        Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "saves", "campaign_slot1.json"));

    public static bool HasSaveFile() => File.Exists(GetSavePath());

    public static string? TryGetSaveSummary()
    {
        var path = GetSavePath();
        return File.Exists(path) ? GameStateSerializer.TryReadSummary(File.ReadAllText(path)) : null;
    }

    public static string Save(GameState state)
    {
        var path = GetSavePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, GameStateSerializer.Serialize(state));
        return path;
    }

    public static (GameState State, string Path)? Load(CampaignEngine campaignEngine)
    {
        var path = GetSavePath();
        if (!File.Exists(path)) return null;
        var state = GameStateSerializer.Deserialize(File.ReadAllText(path));
        campaignEngine.RestoreCustomSkillsToCatalog(state);
        campaignEngine.SyncHallsFromGrid(state);
        campaignEngine.SyncSectTalentCombatBonuses(state);
        return (state, path);
    }
}
