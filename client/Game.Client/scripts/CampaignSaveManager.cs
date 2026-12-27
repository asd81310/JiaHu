using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public sealed record CampaignLoadOutcome(
    SaveLoadResult Report,
    GameState? State,
    string? Path,
    bool IsAutosave,
    IReadOnlyList<string> ReconcileWarnings);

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

    public static string GetAutosavePath() =>
        Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "saves", "campaign_autosave.json"));

    public static bool HasSaveFile() =>
        HasSlotOrBackup(GetSavePath()) || HasSlotOrBackup(GetAutosavePath());

    private static bool HasSlotOrBackup(string path) =>
        File.Exists(path) || SaveFileStore.GetBackupPaths(path).Any(File.Exists);

    private static DateTime GetLatestTimestampUtc(string path)
    {
        var latest = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        foreach (var bak in SaveFileStore.GetBackupPaths(path))
        {
            if (!File.Exists(bak)) continue;
            var t = File.GetLastWriteTimeUtc(bak);
            if (t > latest) latest = t;
        }
        return latest;
    }

    private static (string Path, bool IsAutosave)[] GetOrderedSlots()
    {
        var manual = GetSavePath();
        var auto = GetAutosavePath();
        var manualTime = GetLatestTimestampUtc(manual);
        var autoTime = GetLatestTimestampUtc(auto);
        return autoTime > manualTime
            ? [(auto, true), (manual, false)]
            : [(manual, false), (auto, true)];
    }

    public static string? TryGetSaveSummary()
    {
        foreach (var (path, isAutosave) in GetOrderedSlots())
        {
            var summary = SaveFileStore.TryReadSummaryWithBackup(path, out var fromBackup);
            if (summary is null) continue;
            var slotTag = isAutosave ? "【自動存檔】" : "【手動存檔】";
            var backupTag = fromBackup ? "（備份還原）" : "";
            return $"{slotTag}{summary}{backupTag}";
        }
        return null;
    }

    public static string Save(GameState state, bool isAutosave = false)
    {
        var path = isAutosave ? GetAutosavePath() : GetSavePath();
        SaveFileStore.SaveGameStateAtomic(path, state);
        return path;
    }

    public static CampaignLoadOutcome Load(CampaignEngine campaignEngine)
    {
        SaveLoadResult? firstCorrupted = null;

        foreach (var (path, isAutosave) in GetOrderedSlots())
        {
            var report = SaveFileStore.LoadWithReport(path);
            if (report.Status == SaveLoadStatus.FutureVersionRejected)
            {
                return new CampaignLoadOutcome(report, null, path, isAutosave, []);
            }

            if (report.Success && report.State is not null)
            {
                var reconcileWarnings = campaignEngine.ReconcileLoadedState(report.State);
                return new CampaignLoadOutcome(report, report.State, report.SourcePath ?? path, isAutosave, reconcileWarnings);
            }

            if (report.Status == SaveLoadStatus.AllCorrupted && firstCorrupted is null)
            {
                firstCorrupted = report;
            }
        }

        var fallbackReport = firstCorrupted ?? new SaveLoadResult(
            SaveLoadStatus.NotFound,
            null,
            null,
            0,
            0,
            false,
            false,
            null,
            []);
        return new CampaignLoadOutcome(fallbackReport, null, null, false, []);
    }
}
