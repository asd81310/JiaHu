using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public static class GameStateSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static string Serialize(GameState state) => JsonSerializer.Serialize(state, JsonOptions);

    public static GameState Deserialize(string json)
    {
        var state = JsonSerializer.Deserialize<GameState>(json, JsonOptions)
                    ?? throw new InvalidDataException("無法解析存檔 GameState JSON。");

        if (state.SchemaVersion <= 0 || state.SchemaVersion > CoreInfo.SchemaVersion)
        {
            throw new InvalidDataException(
                $"不支援的存檔 SchemaVersion：{state.SchemaVersion}（目前支援 1～{CoreInfo.SchemaVersion}）。");
        }

        return state;
    }

    public static string? TryReadSummary(string json)
    {
        try
        {
            var s = Deserialize(json);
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
