namespace JiaHu.Core.Models;

public sealed record CustomBattleUnitSpec(
    string DiscipleId,
    string Name,
    string Title,
    int Row,
    int Col,
    RoleTemplate Role,
    double MaxHp,
    double Atk,
    double Def,
    double Speed,
    double MaxGuard,
    double MaxQi,
    ActiveSkillDef ActiveSkill,
    InternalArtDef InternalArt,
    PassiveRuleDef PassiveRule,
    double ActiveSkillPowerMult = 1.0,
    IReadOnlyList<PassiveRuleDef>? ExtraPassiveRules = null,
    TacticCondition Tactic = TacticCondition.Default,
    double PowerScale = 1.0);

public sealed class BattleSetup
{
    public int Seed { get; init; } = 1001;
    public string PlayerFormationId { get; init; } = "";
    public List<SlotAssignment> PlayerSlots { get; init; } = [];
    public string EnemyFormationId { get; init; } = "";
    public List<SlotAssignment> EnemySlots { get; init; } = [];
    public List<CustomBattleUnitSpec>? CustomPlayerUnits { get; init; }
    public List<CustomBattleUnitSpec>? CustomEnemyUnits { get; init; }
    public double MaxDurationSeconds { get; init; } = 90.0;
}

public sealed record UnitStatsReport(
    string UnitRuntimeId,
    string Name,
    TeamSide Team,
    bool Alive,
    double RemainingHp,
    double MaxHp,
    double DamageDealt,
    double DamageTaken,
    double InterceptedDamage,
    double HealingDone,
    int GuardBreaksCaused,
    int SynergyTriggers,
    double ShieldAbsorbed = 0.0);

public sealed record SkillContributionReport(
    string SourceId,
    string SourceName,
    string SourceCategory,
    TeamSide Team,
    int TriggerCount,
    double TotalDamage,
    double TotalHealing,
    double TotalGuardDamage,
    double DamageSharePercent);

public sealed record BattleResult(
    TeamSide Winner,
    double DurationSeconds,
    int Seed,
    int TotalTicks,
    IReadOnlyList<UnitStatsReport> UnitReports,
    IReadOnlyList<SkillContributionReport> SkillReports);
