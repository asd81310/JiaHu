using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class RealmDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public double StatMultiplier { get; init; } = 1.0;
    public int RequiredExpToNext { get; init; }
    public int RequiredPillsToNext { get; init; }
    public string? NextRealmId { get; init; }
}

public sealed class TraitStatBonus
{
    public double Hp { get; init; }
    public double Atk { get; init; }
    public double Def { get; init; }
    public double Speed { get; init; }
    public double Guard { get; init; }
    public double AtkPercent { get; init; }
    public double DefPercent { get; init; }
}

public sealed class TraitProgressionMod
{
    public double SkillExpBonusRate { get; init; }
    public double RealmExpBonusRate { get; init; }
    public double ActiveSkillExpBonusRate { get; init; }
    public double EquipmentStatBonusRate { get; init; }
    public double HallOutputBonusRate { get; init; }
    public int InjuryReductionDecades { get; init; }
    public bool BoostsCraftDoubleAffixWhenHallHead { get; init; }
    public int ExtraHallHeadInjuryRecovery { get; init; }
}

public sealed class TraitDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Category { get; init; } = "";
    public TraitStatBonus StatBonus { get; init; } = new();
    public TraitProgressionMod ProgressionMod { get; init; } = new();
    public PassiveRuleDef? CombatRule { get; init; }
}

public sealed class MasteryTierDef
{
    public int Level { get; init; }
    public int ExpToNext { get; init; }
    public double PowerMultiplier { get; init; } = 1.0;
    public string TierTitle { get; init; } = "";
    public bool UnlocksTier3Bonus { get; init; }
    public bool UnlocksTier5Bonus { get; init; }
    public bool EnablesFusion { get; init; }
}

public sealed class SkillTierBonusDef
{
    public string SkillId { get; init; } = "";
    public string Tier3Summary { get; init; } = "";
    public string Tier5Summary { get; init; } = "";
    public double Tier3CooldownDelta { get; init; }
    public double Tier5CooldownDelta { get; init; }
    public double Tier3PowerBonus { get; init; }
    public double Tier5PowerBonus { get; init; }
}

public sealed class EquipmentDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public EquipmentSlot Slot { get; init; }
    public ItemRarity Rarity { get; init; } = ItemRarity.Common;
    public double HpBonus { get; init; }
    public double AtkBonus { get; init; }
    public double DefBonus { get; init; }
    public double SpeedBonus { get; init; }
    public double GuardBonus { get; init; }
    public PassiveRuleDef? CombatRule { get; init; }
}

public sealed class StarterDiscipleDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public string RealmId { get; init; } = "";
    public double Potential { get; init; } = 1.0;
    public double MaxHp { get; init; } = 600;
    public double Atk { get; init; } = 60;
    public double Def { get; init; } = 30;
    public double Speed { get; init; } = 50;
    public double MaxGuard { get; init; } = 100;
    public double MaxQi { get; init; } = 100;
    public List<string> TraitIds { get; init; } = [];
    public RoleTemplate DefaultRole { get; init; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; init; } = "";
    public string InternalArtId { get; init; } = "";
    public string PassiveRuleId { get; init; } = "";
}

public sealed class StarterCampaignDef
{
    public string SectName { get; init; } = "無名小派";
    public int Seed { get; init; } = 20261226;
    public int Silver { get; init; } = 500;
    public int Ore { get; init; } = 20;
    public int Herb { get; init; } = 20;
    public int ManualScroll { get; init; } = 2;
    public int BreakthroughPills { get; init; } = 3;
    public int Reputation { get; init; }
    public int OuterDisciples { get; init; } = 5;
    public List<string> UnlockedManualIds { get; init; } = [];
    public List<string> StarterInventoryEquipmentDefIds { get; init; } = [];
    public List<StarterDiscipleDef> StarterDisciples { get; init; } = [];
}

public sealed class ProgressionCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public List<RealmDef> Realms { get; init; } = [];
    public List<TraitDef> Traits { get; init; } = [];
    public List<MasteryTierDef> MasteryTiers { get; init; } = [];
    public List<SkillTierBonusDef> SkillTierBonuses { get; init; } = [];
    public List<EquipmentDef> EquipmentDefs { get; init; } = [];
    public StarterCampaignDef StarterCampaign { get; init; } = new();

    private Dictionary<string, RealmDef>? _realmMap;
    private Dictionary<string, TraitDef>? _traitMap;
    private Dictionary<int, MasteryTierDef>? _tierMap;
    private Dictionary<string, SkillTierBonusDef>? _skillBonusMap;
    private Dictionary<string, EquipmentDef>? _equipmentMap;

    public RealmDef GetRealm(string id) => (_realmMap ??= Realms.ToDictionary(x => x.Id))[id];
    public RealmDef? TryGetRealm(string id) => (_realmMap ??= Realms.ToDictionary(x => x.Id)).GetValueOrDefault(id);
    public TraitDef GetTrait(string id) => (_traitMap ??= Traits.ToDictionary(x => x.Id))[id];
    public TraitDef? TryGetTrait(string id) => (_traitMap ??= Traits.ToDictionary(x => x.Id)).GetValueOrDefault(id);
    public MasteryTierDef GetMasteryTier(int level) => (_tierMap ??= MasteryTiers.ToDictionary(x => x.Level))[level];
    public EquipmentDef GetEquipment(string id) => (_equipmentMap ??= EquipmentDefs.ToDictionary(x => x.Id))[id];
    public EquipmentDef? TryGetEquipment(string id) => (_equipmentMap ??= EquipmentDefs.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public SkillTierBonusDef? TryGetSkillTierBonus(string skillId)
    {
        _skillBonusMap ??= SkillTierBonuses.ToDictionary(x => x.SkillId);
        return _skillBonusMap.GetValueOrDefault(skillId);
    }

    public int MaxMasteryLevel => MasteryTiers.Count == 0 ? 5 : MasteryTiers.Max(x => x.Level);

    public void RebuildIndexes()
    {
        _realmMap = Realms.ToDictionary(x => x.Id);
        _traitMap = Traits.ToDictionary(x => x.Id);
        _tierMap = MasteryTiers.ToDictionary(x => x.Level);
        _skillBonusMap = SkillTierBonuses.ToDictionary(x => x.SkillId);
        _equipmentMap = EquipmentDefs.ToDictionary(x => x.Id);
    }
}
