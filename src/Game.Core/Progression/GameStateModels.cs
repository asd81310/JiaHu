using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class CampaignClockState
{
    public int Year { get; set; } = 1;
    public int Month { get; set; } = 1;
    public int Decade { get; set; } = 1;
    public CampaignPhase Phase { get; set; } = CampaignPhase.AssignPhase;
}

public sealed class SectResources
{
    public int Silver { get; set; }
    public int Ore { get; set; }
    public int Herb { get; set; }
    public int ManualScroll { get; set; }
    public int BreakthroughPills { get; set; }
    public int Reputation { get; set; }
    public int OuterDisciples { get; set; }
}

public sealed class HallState
{
    public string HallId { get; set; } = "";
    public int Level { get; set; } = 1;
    public string? HeadDiscipleId { get; set; }
}

public sealed class EquipmentItemState
{
    public string InstanceId { get; set; } = "";
    public string EquipmentDefId { get; set; } = "";
}

public sealed class SectState
{
    public string Name { get; set; } = "";
    public SectTier Tier { get; set; } = SectTier.Unranked;
    public SectResources Resources { get; set; } = new();
    public Dictionary<string, HallState> Halls { get; set; } = new(StringComparer.Ordinal);
    public List<string> UnlockedManualIds { get; set; } = [];
    public List<EquipmentItemState> InventoryItems { get; set; } = [];
}

public sealed class SkillMasteryState
{
    public string SkillId { get; set; } = "";
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
}

public sealed class DiscipleLoadout
{
    public RoleTemplate Role { get; set; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; set; } = "";
    public string InternalArtId { get; set; } = "";
    public string PassiveRuleId { get; set; } = "";
}

public sealed class DiscipleState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string RealmId { get; set; } = "";
    public int RealmExp { get; set; }
    public double Potential { get; set; } = 1.0;

    public double MaxHp { get; set; }
    public double Atk { get; set; }
    public double Def { get; set; }
    public double Speed { get; set; }
    public double MaxGuard { get; set; }
    public double MaxQi { get; set; }

    public InjuryStatus InjuryStatus { get; set; } = InjuryStatus.Healthy;
    public int InjuryDecadesLeft { get; set; }

    public List<string> TraitIds { get; set; } = [];
    public Dictionary<string, SkillMasteryState> LearnedSkills { get; set; } = new(StringComparer.Ordinal);

    public EquipmentItemState? WeaponInstance { get; set; }
    public EquipmentItemState? ArmorInstance { get; set; }

    public string? AssignedHallId { get; set; }
    public DiscipleLoadout Loadout { get; set; } = new();
}

public sealed class WorldState
{
    public List<string> FactionIds { get; set; } = [];
    public List<string> MissionOfferIds { get; set; } = [];
    public List<string> BranchIds { get; set; } = [];
    public string? ActiveCrisisId { get; set; }
}

public sealed class GameState
{
    public int SchemaVersion { get; set; } = CoreInfo.SchemaVersion;
    public int CampaignSeed { get; set; }
    public CampaignClockState Clock { get; set; } = new();
    public SectState Sect { get; set; } = new();
    public List<DiscipleState> Disciples { get; set; } = [];
    public WorldState World { get; set; } = new();
}

public sealed record EffectiveDiscipleStats(
    double MaxHp,
    double Atk,
    double Def,
    double Speed,
    double MaxGuard,
    double MaxQi,
    double InjuryMultiplier,
    double ActiveSkillPowerMult,
    double InternalPowerMult,
    double PassivePowerMult,
    int CombatPowerScore,
    IReadOnlyList<string> UnlockedTier3Skills,
    IReadOnlyList<string> UnlockedTier5Skills,
    IReadOnlyList<PassiveRuleDef> ExtraCombatRules);
