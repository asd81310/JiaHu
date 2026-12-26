namespace JiaHu.Core.Models;

public enum TeamSide
{
    Player,
    Enemy
}

public enum MartialTier
{
    Basic,    // 入門粗淺
    Advanced, // 上乘武學
    Master    // 鎮派絕學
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
    Burst,
    Poison,
    Stun,
    InternalInjury,
    Shield
}

public enum TacticCondition
{
    Default,
    PreferBackline,
    PreferLowestHp,
    HoldActiveUntilBroken,
    HoldActiveUntilStatus,
    ProtectSelfBelowHalf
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
    ProbabilityPercent,
    TargetPoisonAtLeast,
    TargetIsStunned,
    SelfHasShield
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
    BuffDamagePercent,
    ApplyPoison,
    ApplyStun,
    ApplyInternalInjury,
    GrantShield,
    DetonatePoison
}
