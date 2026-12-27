using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public enum DiscipleActivity
{
    TrainRealm,
    TrainSkill,
    HallDuty,
    Recuperate
}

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
    public int SalaryArrears { get; set; }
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
    public string? CustomName { get; set; }
    public ItemRarity? RolledRarity { get; set; }
    public List<string> AffixIds { get; set; } = [];
    public int EnhanceLevel { get; set; }
}

public sealed class SectState
{
    public string Name { get; set; } = "";
    public string OriginId { get; set; } = "ori_orthodox";
    public List<string> SelectedTalentIds { get; set; } = [];
    public SectTier Tier { get; set; } = SectTier.Unranked;
    public SectResources Resources { get; set; } = new();
    public Dictionary<string, HallState> Halls { get; set; } = new(StringComparer.Ordinal);
    public List<string> UnlockedManualIds { get; set; } = [];
    public List<EquipmentItemState> InventoryItems { get; set; } = [];
    public List<ActiveSkillDef> CustomActiveSkills { get; set; } = [];
    public List<string> ForgedLegendaryIds { get; set; } = [];
    public SectGridState MountainGrid { get; set; } = new();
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
    public TacticCondition Tactic { get; set; } = TacticCondition.Default;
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
    public DiscipleActivity ScheduledActivity { get; set; } = DiscipleActivity.TrainRealm;
    public string? ScheduledSkillId { get; set; }
    public DiscipleLoadout Loadout { get; set; } = new();
}

public sealed class FactionState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Alignment { get; set; } = "";
    public SectTier Tier { get; set; } = SectTier.ThirdRate;
    public string StyleTag { get; set; } = "";
    public int Power { get; set; }
    public int Relation { get; set; }
    public bool Defeated { get; set; }
    public string Description { get; set; } = "";
}

public sealed class MissionOfferState
{
    public string OfferId { get; set; } = "";
    public string TemplateId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string FactionId { get; set; } = "";
    public int RecommendedPower { get; set; }
    public bool IsLethal { get; set; }
    public int VictoryRelationDelta { get; set; } = -15;
    public int DefeatRelationDelta { get; set; } = -5;
    public bool Completed { get; set; }
    public TeamPresetDef EnemyTeam { get; set; } = new();
    public MissionRewardSpec Reward { get; set; } = new();
}

public sealed class RecruitCandidateState
{
    public string CandidateId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public double Potential { get; set; } = 1.0;
    public double MaxHp { get; set; }
    public double Atk { get; set; }
    public double Def { get; set; }
    public double Speed { get; set; }
    public double MaxGuard { get; set; }
    public List<string> TraitIds { get; set; } = [];
    public RoleTemplate Role { get; set; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; set; } = "";
    public string InternalArtId { get; set; } = "";
    public string PassiveRuleId { get; set; } = "";
    public int HireCost { get; set; }
}

public sealed class BranchState
{
    public string BranchId { get; set; } = "";
    public string Name { get; set; } = "";
    public string FactionId { get; set; } = "";
    public string? HeadDiscipleId { get; set; }
    public int MonthlySilver { get; set; } = 90;
    public int MonthlyReputation { get; set; } = 8;
}

public sealed class EndgameCrisisState
{
    public string CrisisId { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Active { get; set; }
    public int CurrentWave { get; set; } = 1;
    public int MaxWaves { get; set; } = 3;
    public int DecadesRemaining { get; set; }
    public bool Resolved { get; set; }
    public bool Victory { get; set; }
}

public sealed class WorldState
{
    public List<FactionState> Factions { get; set; } = [];
    public List<MissionOfferState> MissionOffers { get; set; } = [];
    public List<RecruitCandidateState> RecruitCandidates { get; set; } = [];
    public List<BranchState> Branches { get; set; } = [];
    public EndgameCrisisState? Crisis { get; set; }
    public string? PendingQiyuEventId { get; set; }
    public bool ExploredThisDecade { get; set; }
    public List<string> SeenQiyuEventIds { get; set; } = [];
    public List<string> ChronicleLog { get; set; } = [];
    public int CompletedMissionsCount { get; set; }
    public int NextIdCounter { get; set; } = 100;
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
