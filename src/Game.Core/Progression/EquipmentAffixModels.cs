using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class EnhanceLevelConfig
{
    public int Level { get; init; }
    public int SilverCost { get; init; }
    public int OreCost { get; init; }
    public double BaseStatMultiplier { get; init; } = 1.0;
    public double AffixStatMultiplier { get; init; } = 1.0;
}

public sealed class EquipmentAffixDef
{
    public string Id { get; init; } = "";
    public string Prefix { get; init; } = "";
    public string Description { get; init; } = "";
    public List<CombatTag> Tags { get; init; } = [];
    public double HpBonus { get; init; }
    public double AtkBonus { get; init; }
    public double DefBonus { get; init; }
    public double SpeedBonus { get; init; }
    public double GuardBonus { get; init; }
    public PassiveRuleDef? CombatRule { get; init; }
}

public sealed class EquipmentExpansionCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public double RarityUpgradeStatBonusPerTier { get; init; } = 0.10;
    public List<EnhanceLevelConfig> EnhancementLevels { get; init; } = [];
    public List<EquipmentAffixDef> Affixes { get; init; } = [];
    public List<EquipmentDef> LegendaryEquipment { get; init; } = [];

    private Dictionary<string, EquipmentAffixDef>? _affixMap;

    public EquipmentAffixDef GetAffix(string id) => (_affixMap ??= Affixes.ToDictionary(x => x.Id))[id];

    public EquipmentAffixDef? TryGetAffix(string id) =>
        (_affixMap ??= Affixes.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public void RebuildIndexes()
    {
        _affixMap = Affixes.ToDictionary(x => x.Id);
    }
}
