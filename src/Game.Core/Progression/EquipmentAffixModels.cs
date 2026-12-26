using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class EquipmentAffixDef
{
    public string Id { get; init; } = "";
    public string Prefix { get; init; } = "";
    public string Description { get; init; } = "";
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
    public List<EquipmentAffixDef> Affixes { get; init; } = [];
    public List<EquipmentDef> LegendaryEquipment { get; init; } = [];

    private Dictionary<string, EquipmentAffixDef>? _affixMap;

    public EquipmentAffixDef GetAffix(string id) => (_affixMap ??= Affixes.ToDictionary(x => x.Id))[id];

    public void RebuildIndexes()
    {
        _affixMap = Affixes.ToDictionary(x => x.Id);
    }
}
