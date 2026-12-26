using System.Text.Json;
using System.Text.Json.Serialization;
using JiaHu.Core.Campaign;

namespace JiaHu.Core.Data;

public static class ConstructionCatalogLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static ConstructionCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"找不到山門建設配置檔：{path}", path);
        return LoadFromJson(File.ReadAllText(path));
    }

    public static ConstructionCatalog LoadFromJson(string json)
    {
        var cat = JsonSerializer.Deserialize<ConstructionCatalog>(json, JsonOptions)
                  ?? throw new InvalidDataException("無法解析 ConstructionCatalog JSON。");

        if (cat.GridWidth <= 0 || cat.GridHeight <= 0)
            throw new InvalidDataException("山門網格尺寸必須大於 0。");
        if (cat.StarterLayout.Count != cat.GridWidth * cat.GridHeight)
            throw new InvalidDataException($"StarterLayout 數量（{cat.StarterLayout.Count}）與網格尺寸不符。");

        cat.RebuildIndexes();
        var ids = cat.Buildings.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var t in cat.StarterLayout)
        {
            if (t.BuildingDefId is not null && !ids.Contains(t.BuildingDefId))
                throw new InvalidDataException($"StarterLayout 引用無效建築：'{t.BuildingDefId}'。");
        }
        return cat;
    }
}
