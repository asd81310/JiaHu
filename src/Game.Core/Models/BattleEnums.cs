namespace JiaHu.Core.Models;

public enum TeamSide
{
    Player,
    Enemy
}

public enum CombatTag
{
    Bleed,
    Detonate,
    GuardBreak,
    Combo,
    Guard,
    Counter,
    Sustain,
    Burst
}

public enum RoleTemplate
{
    Vanguard,
    Assassin,
    Striker,
    Support
}

public enum StanceType
{
    Assault,
    Guard,
    Spread
}

public enum CommanderSkillType
{
    TenThousandSwords,
    MountainBell
}

public enum TriggerType
{
    OnBasicAttack,
    OnActiveSkillHit,
    OnAnyHitDealt,
    OnTakingDamage,
    OnAllyBacklineAttacked,
    OnTargetGuardBroken,
    OnTargetBleedApplied,
    OnTickSecond
}

public enum ConditionType
{
    None,
    TargetBleedAtLeast,
    TargetIsGuardBroken,
    SelfHpBelowPercent,
    SameColumnFrontlineAlive,
    ProbabilityPercent
}

public enum TargetRule
{
    FrontlineFirst,
    BacklineFirst,
    LowestHp,
    EnemyRow,
    AllEnemies,
    Attacker,
    Self,
    AllAllies
}

public enum EffectType
{
    DealDamage,
    DealTrueDamage,
    ApplyBleed,
    DetonateBleed,
    DamageGuard,
    RestoreGuard,
    GainQi,
    Heal,
    BonusAttack,
    InterceptAndCounter,
    BuffDamagePercent
}
