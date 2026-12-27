using System.Text;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public enum SaveLoadStatus
{
    NotFound,
    LoadedPrimary,
    RecoveredFromBackup,
    FutureVersionRejected,
    AllCorrupted
}

public sealed record SaveLoadResult(
    SaveLoadStatus Status,
    GameState? State,
    string? SourcePath,
    int OriginalSchemaVersion,
    int FinalSchemaVersion,
    bool WasMigrated,
    bool RecoveredFromBackup,
    string? ErrorMessage,
    IReadOnlyList<string> Warnings)
{
    public bool Success => State is not null;
}

public static class SaveFileStore
{
    public const int DefaultMaxBackups = 3;
    private const string TempSuffix = ".tmp";
    private const string BackupSuffix = ".bak";

    public static string GetBackupPath(string path) => path + BackupSuffix;

    public static IReadOnlyList<string> GetBackupPaths(string path, int maxBackups = DefaultMaxBackups)
    {
        var count = Math.Max(1, maxBackups);
        var paths = new string[count];
        paths[0] = path + BackupSuffix;
        for (var i = 1; i < count; i++)
        {
            paths[i] = $"{path}{BackupSuffix}.{i}";
        }
        return paths;
    }

    public static void SaveGameStateAtomic(string path, GameState state) =>
        WriteAtomicWithBackup(path, GameStateSerializer.Serialize(state));

    public static void WriteAtomicWithBackup(string path, string content)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Save path must not be empty.", nameof(path));
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Save content must not be empty.", nameof(content));

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmpPath = $"{path}.{Guid.NewGuid():N}{TempSuffix}";
        var bytes = Encoding.UTF8.GetBytes(content);

        try
        {
            using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(path) && IsValidSaveFile(path))
            {
                // Rotate existing known-good saves so a corrupted primary never overwrites a healthy backup.
                RotateBackups(path, DefaultMaxBackups);
            }

            File.Move(tmpPath, path, overwrite: true);
        }
        catch
        {
            TryDeleteQuietly(tmpPath);
            throw;
        }
    }

    public static SaveLoadResult LoadWithReport(string path, int maxBackups = DefaultMaxBackups)
    {
        var anyFileFound = false;
        var warnings = new List<string>();

        if (File.Exists(path))
        {
            anyFileFound = true;
            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                var result = GameStateSerializer.DeserializeWithReport(json);
                return new SaveLoadResult(
                    Status: SaveLoadStatus.LoadedPrimary,
                    State: result.State,
                    SourcePath: path,
                    OriginalSchemaVersion: result.OriginalSchemaVersion,
                    FinalSchemaVersion: result.FinalSchemaVersion,
                    WasMigrated: result.WasMigrated,
                    RecoveredFromBackup: false,
                    ErrorMessage: null,
                    Warnings: result.Warnings);
            }
            catch (InvalidDataException ex) when (ex.InnerException is UnsupportedSchemaVersionException { IsFutureVersion: true } u)
            {
                return new SaveLoadResult(
                    Status: SaveLoadStatus.FutureVersionRejected,
                    State: null,
                    SourcePath: path,
                    OriginalSchemaVersion: u.FoundVersion,
                    FinalSchemaVersion: 0,
                    WasMigrated: false,
                    RecoveredFromBackup: false,
                    ErrorMessage: $"存檔來自較新版本（Schema v{u.FoundVersion}，目前支援至 v{u.MaxSupportedVersion}），請更新遊戲後再讀取。",
                    Warnings: []);
            }
            catch (Exception ex)
            {
                warnings.Add($"主存檔讀取失敗（{ex.Message}），嘗試從備份還原。");
            }
        }

        foreach (var bakPath in GetBackupPaths(path, maxBackups))
        {
            if (!File.Exists(bakPath)) continue;
            anyFileFound = true;
            try
            {
                var json = File.ReadAllText(bakPath, Encoding.UTF8);
                var result = GameStateSerializer.DeserializeWithReport(json);
                warnings.AddRange(result.Warnings);
                return new SaveLoadResult(
                    Status: SaveLoadStatus.RecoveredFromBackup,
                    State: result.State,
                    SourcePath: bakPath,
                    OriginalSchemaVersion: result.OriginalSchemaVersion,
                    FinalSchemaVersion: result.FinalSchemaVersion,
                    WasMigrated: result.WasMigrated,
                    RecoveredFromBackup: true,
                    ErrorMessage: null,
                    Warnings: warnings);
            }
            catch (Exception ex)
            {
                warnings.Add($"備份檔 {Path.GetFileName(bakPath)} 無法讀取（{ex.Message}）。");
            }
        }

        if (!anyFileFound)
        {
            return new SaveLoadResult(
                Status: SaveLoadStatus.NotFound,
                State: null,
                SourcePath: null,
                OriginalSchemaVersion: 0,
                FinalSchemaVersion: 0,
                WasMigrated: false,
                RecoveredFromBackup: false,
                ErrorMessage: null,
                Warnings: warnings);
        }

        return new SaveLoadResult(
            Status: SaveLoadStatus.AllCorrupted,
            State: null,
            SourcePath: null,
            OriginalSchemaVersion: 0,
            FinalSchemaVersion: 0,
            WasMigrated: false,
            RecoveredFromBackup: false,
            ErrorMessage: "主存檔與所有備份檔均已損壞或無法讀取。",
            Warnings: warnings);
    }

    public static (GameState? State, SaveLoadResult Report, bool UsedSafeFallback) TryLoadOrDegrade(
        string path,
        Func<GameState> safeFallbackFactory)
    {
        var report = LoadWithReport(path);
        if (report.Success)
        {
            return (report.State, report, UsedSafeFallback: false);
        }

        if (report.Status == SaveLoadStatus.FutureVersionRejected)
        {
            return (null, report, UsedSafeFallback: false);
        }

        return (safeFallbackFactory(), report, UsedSafeFallback: true);
    }

    public static GameState? LoadWithBackupFallback(string path, out bool recoveredFromBackup)
    {
        var report = LoadWithReport(path);
        recoveredFromBackup = report.RecoveredFromBackup;
        return report.State;
    }

    public static string? TryReadSummaryWithBackup(string path, out bool fromBackup)
    {
        fromBackup = false;

        if (TryReadSingleSummary(path, out var primarySummary))
        {
            return primarySummary;
        }

        foreach (var bakPath in GetBackupPaths(path))
        {
            if (TryReadSingleSummary(bakPath, out var backupSummary))
            {
                fromBackup = true;
                return backupSummary;
            }
        }

        return null;
    }

    private static void RotateBackups(string primaryPath, int maxBackups)
    {
        var backups = GetBackupPaths(primaryPath, maxBackups);
        for (var i = backups.Count - 1; i >= 1; i--)
        {
            if (File.Exists(backups[i - 1]))
            {
                File.Copy(backups[i - 1], backups[i], overwrite: true);
            }
        }
        File.Copy(primaryPath, backups[0], overwrite: true);
    }

    private static bool IsValidSaveFile(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            return GameStateSerializer.TryDeserialize(json, out _, out _);
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadSingleSummary(string filePath, out string? summary)
    {
        summary = null;
        if (!File.Exists(filePath)) return false;

        try
        {
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            summary = GameStateSerializer.TryReadSummary(json);
            return summary is not null;
        }
        catch
        {
            return false;
        }
    }

    private static void TryDeleteQuietly(string filePath)
    {
        try
        {
            if (File.Exists(filePath)) File.Delete(filePath);
        }
        catch
        {
            // Ignore cleanup errors during exception unwinding.
        }
    }
}
