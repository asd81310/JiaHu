using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public sealed record GameStateDeserializeResult(
    GameState State,
    int OriginalSchemaVersion,
    int FinalSchemaVersion,
    bool WasMigrated,
    IReadOnlyList<string> AppliedMigrations,
    IReadOnlyList<string> Warnings);

public static class GameStateSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    public static string Serialize(GameState state) => JsonSerializer.Serialize(state, JsonOptions);

    public static GameState Deserialize(string json) => DeserializeWithReport(json).State;

    public static GameStateDeserializeResult DeserializeWithReport(
        string json,
        GameStateMigrationPipeline? pipeline = null)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("存檔內容為空，無法解析 GameState JSON。");
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json, documentOptions: DocumentOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("無法解析存檔 GameState JSON。", ex);
        }

        if (node is not JsonObject root)
        {
            throw new InvalidDataException("存檔根節點必須為 JSON 物件。");
        }

        var activePipeline = pipeline ?? GameStateMigrationPipeline.Default;
        var migration = activePipeline.Migrate(root);

        GameState? state;
        try
        {
            state = root.Deserialize<GameState>(JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("無法反序列化存檔 GameState 內容。", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("無法解析存檔 GameState JSON。");
        }

        var warnings = new List<string>(migration.Warnings);
        state.Normalize(warnings);
        state.SchemaVersion = migration.FinalVersion;

        return new GameStateDeserializeResult(
            State: state,
            OriginalSchemaVersion: migration.OriginalVersion,
            FinalSchemaVersion: migration.FinalVersion,
            WasMigrated: migration.WasMigrated,
            AppliedMigrations: migration.AppliedSteps,
            Warnings: warnings);
    }

    public static bool TryDeserialize(
        string json,
        out GameStateDeserializeResult? result,
        out string? error)
    {
        try
        {
            result = DeserializeWithReport(json);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            result = null;
            error = ex.Message;
            return false;
        }
    }

    public static string? TryReadSummary(string json)
    {
        try
        {
            var s = DeserializeWithReport(json).State;
            var decade = s.Clock.Decade switch
            {
                1 => "上旬",
                2 => "中旬",
                3 => "下旬",
                _ => $"第{s.Clock.Decade}旬"
            };
            var tier = s.Sect.Tier switch
            {
                SectTier.Unranked => "不入流",
                SectTier.ThirdRate => "三流門派",
                SectTier.SecondRate => "二流門派",
                SectTier.FirstRate => "一流門派",
                SectTier.AllianceLeader => "武林盟主",
                _ => s.Sect.Tier.ToString()
            };
            return $"{s.Sect.Name} · 第 {s.Clock.Year} 年 {s.Clock.Month} 月 {decade} · {tier}";
        }
        catch
        {
            return null;
        }
    }
}
