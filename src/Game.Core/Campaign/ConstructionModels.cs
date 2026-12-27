namespace JiaHu.Core.Campaign;

public enum TileTerrain
{
    Plain,
    SpiritSpring,
    OreVein,
    BambooGrove,
    Boulders
}

public sealed class StarterTileDef
{
    public int X { get; init; }
    public int Y { get; init; }
    public TileTerrain Terrain { get; init; } = TileTerrain.Plain;
    public string? BuildingDefId { get; init; }
    public int Level { get; init; }
}

public sealed class BuildingDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public bool IsCoreHall { get; init; }
    public int MaxCount { get; init; } = 1;
    public int MaxLevel { get; init; } = 3;
    public int BuildSilverCost { get; init; }
    public int BuildOreCost { get; init; }
    public List<int> UpgradeSilverCosts { get; init; } = [];
    public List<int> UpgradeOreCosts { get; init; } = [];
    public int SilverPerDecade { get; init; }
    public int OrePerDecade { get; init; }
    public int HerbPerDecade { get; init; }
    public int ExtraMaxDisciples { get; init; }
    public double RealmExpBonusRate { get; init; }
    public double SkillExpBonusRate { get; init; }
}

public sealed class AdjacencySynergyDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string SourceBuildingId { get; init; } = "";
    public List<string> TargetIds { get; init; } = [];
    public double SilverPercentBonus { get; init; }
    public int OreBonus { get; init; }
    public int HerbBonus { get; init; }
    public double RealmExpPercentBonus { get; init; }
    public double SkillExpPercentBonus { get; init; }
    public int ReputationMonthlyBonus { get; init; }
    public int ExtraInjuryRecovery { get; init; }
}

public sealed class ConstructionCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public int GridWidth { get; init; } = 6;
    public int GridHeight { get; init; } = 4;
    public List<StarterTileDef> StarterLayout { get; init; } = [];
    public List<BuildingDef> Buildings { get; init; } = [];
    public List<AdjacencySynergyDef> Synergies { get; init; } = [];

    private Dictionary<string, BuildingDef>? _buildingMap;

    public BuildingDef GetBuilding(string id) => (_buildingMap ??= Buildings.ToDictionary(x => x.Id))[id];

    public BuildingDef? TryGetBuilding(string id) =>
        (_buildingMap ??= Buildings.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public void RebuildIndexes()
    {
        _buildingMap = Buildings.ToDictionary(x => x.Id);
    }
}

public sealed class SectTileState
{
    public int X { get; set; }
    public int Y { get; set; }
    public TileTerrain Terrain { get; set; } = TileTerrain.Plain;
    public bool Cleared { get; set; } = true;
    public string? BuildingDefId { get; set; }
    public int Level { get; set; }
}

public sealed class SectGridState
{
    public int Width { get; set; } = 6;
    public int Height { get; set; } = 4;
    public List<SectTileState> Tiles { get; set; } = [];

    public SectTileState? GetTile(int x, int y) => Tiles.FirstOrDefault(t => t.X == x && t.Y == y);
}

public sealed record ActiveSynergyLink(
    string SynergyId,
    string Name,
    string Description,
    int X1,
    int Y1,
    int X2,
    int Y2);

public sealed record MountainBonusSummary(
    IReadOnlyList<ActiveSynergyLink> ActiveLinks,
    int FlatSilverPerDecade,
    int FlatOrePerDecade,
    int FlatHerbPerDecade,
    double SilverPercentBonus,
    double RealmExpBonusRate,
    double SkillExpBonusRate,
    int ExtraMaxDisciples,
    int ExtraInjuryRecovery,
    int MonthlyReputationBonus);
