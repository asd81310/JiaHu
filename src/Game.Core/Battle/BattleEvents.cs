using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public abstract record BattleEvent(double TimeSeconds);

public sealed record UnitActedEvent(
    double TimeSeconds,
    string AttackerId,
    string AttackerName,
    TeamSide Team,
    IReadOnlyList<string> TargetIds,
    string SkillName,
    bool IsActiveSkill) : BattleEvent(TimeSeconds);

public sealed record DamageEvent(
    double TimeSeconds,
    string? SourceUnitId,
    string TargetUnitId,
    double Amount,
    bool IsTrueDamage,
    string SourceId,
    string SourceName,
    string SourceCategory,
    string TagLabel) : BattleEvent(TimeSeconds);

public sealed record SynergyEvent(
    double TimeSeconds,
    string UnitId,
    string UnitName,
    string? TargetId,
    string RuleId,
    string RuleName,
    string LabelText) : BattleEvent(TimeSeconds);

public sealed record GuardBrokenEvent(
    double TimeSeconds,
    string TargetId,
    string TargetName,
    string? BreakerId) : BattleEvent(TimeSeconds);

public sealed record HealEvent(
    double TimeSeconds,
    string? SourceUnitId,
    string TargetUnitId,
    double Amount,
    string SourceName) : BattleEvent(TimeSeconds);

public sealed record StanceChangedEvent(
    double TimeSeconds,
    TeamSide Team,
    StanceType Stance,
    string DisplayName) : BattleEvent(TimeSeconds);

public sealed record CommanderSkillEvent(
    double TimeSeconds,
    TeamSide Team,
    CommanderSkillType SkillType,
    string SkillName) : BattleEvent(TimeSeconds);

public sealed record UnitDefeatedEvent(
    double TimeSeconds,
    string UnitId,
    string UnitName,
    TeamSide Team,
    string? KillerId) : BattleEvent(TimeSeconds);

public sealed record BattleEndedEvent(
    double TimeSeconds,
    BattleResult Result) : BattleEvent(TimeSeconds);
