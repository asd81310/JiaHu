namespace JiaHu.Core.Campaign;

public sealed class SectOriginDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Tagline { get; init; } = "";
    public string Description { get; init; } = "";
    public int SilverBonus { get; init; }
    public int OreBonus { get; init; }
    public int HerbBonus { get; init; }
    public int ManualScrollBonus { get; init; }
    public int PillBonus { get; init; }
    public int ReputationBonus { get; init; }
    public int StartingLibraryLevel { get; init; } = 1;
    public int AllDisciplesRealmExpBonus { get; init; }
    public List<string> UnlockManualIds { get; init; } = [];
    public List<string> GrantEquipmentDefIds { get; init; } = [];
    public int OrthodoxRelationDelta { get; init; }
    public int EvilRelationDelta { get; init; }
}

public sealed class WorldMapNodeDef
{
    public string Id { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string RegionName { get; init; } = "";
    public float X { get; init; }
    public float Y { get; init; }
}

public sealed class WorldMapEdgeDef
{
    public string FromId { get; init; } = "";
    public string ToId { get; init; } = "";
}

public sealed class QiyuChoiceRequirementDef
{
    public string? RequiredTraitId { get; init; }
    public int MinSilver { get; init; }
    public int MinHerb { get; init; }
    public int MinOre { get; init; }
    public int MinReputation { get; init; }
}

public sealed class QiyuChoiceOutcomeDef
{
    public string ResultText { get; init; } = "";
    public int SilverDelta { get; init; }
    public int OreDelta { get; init; }
    public int HerbDelta { get; init; }
    public int ManualScrollDelta { get; init; }
    public int PillDelta { get; init; }
    public int ReputationDelta { get; init; }
    public int AllRealmExpDelta { get; init; }
    public int HealAllDecades { get; init; }
    public string? GrantEquipmentDefId { get; init; }
    public string? TargetFactionId { get; init; }
    public int RelationDelta { get; init; }
}

public sealed class QiyuChoiceDef
{
    public string Label { get; init; } = "";
    public QiyuChoiceRequirementDef Requirement { get; init; } = new();
    public QiyuChoiceOutcomeDef Outcome { get; init; } = new();
}

public sealed class QiyuEventDef
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Region { get; init; } = "";
    public string Description { get; init; } = "";
    public List<QiyuChoiceDef> Choices { get; init; } = [];
}

public sealed class NarrativeCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public List<SectOriginDef> Origins { get; init; } = [];
    public List<WorldMapNodeDef> MapNodes { get; init; } = [];
    public List<WorldMapEdgeDef> MapEdges { get; init; } = [];
    public List<QiyuEventDef> QiyuEvents { get; init; } = [];

    private Dictionary<string, SectOriginDef>? _originMap;
    private Dictionary<string, QiyuEventDef>? _qiyuMap;

    public SectOriginDef GetOrigin(string id) => (_originMap ??= Origins.ToDictionary(x => x.Id))[id];
    public QiyuEventDef GetQiyuEvent(string id) => (_qiyuMap ??= QiyuEvents.ToDictionary(x => x.Id))[id];

    public void RebuildIndexes()
    {
        _originMap = Origins.ToDictionary(x => x.Id);
        _qiyuMap = QiyuEvents.ToDictionary(x => x.Id);
    }
}
