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
}
