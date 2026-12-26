using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Data;

public static class EquipmentAffixCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static EquipmentExpansionCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"找不到裝備詞條擴充檔：{path}", path);
        return LoadFromJson(File.ReadAllText(path));
    }

    public static EquipmentExpansionCatalog LoadFromJson(string json)
    {
        var cat = JsonSerializer.Deserialize<EquipmentExpansionCatalog>(json, JsonOptions)
                  ?? throw new InvalidDataException("無法解析 EquipmentExpansionCatalog JSON。");
        if (cat.Affixes.Count == 0)
            throw new InvalidDataException("EquipmentExpansionCatalog.Affixes 不得為空。");
        cat.RebuildIndexes();
        return cat;
    }
}
