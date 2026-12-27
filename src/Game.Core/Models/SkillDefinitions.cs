namespace JiaHu.Core.Models;

public sealed record ConditionDef(ConditionType Type = ConditionType.None, int Threshold = 0);

public sealed record EffectDef(
    EffectType Type,
    double Value = 0,
    double SecondaryValue = 0,
    TargetRule Target = TargetRule.Self);

public sealed class ActiveSkillDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public MartialTier Tier { get; init; } = MartialTier.Basic;
    public List<CombatTag> Tags { get; init; } = [];
    public double QiCost { get; init; }
    public double CooldownSeconds { get; init; }
    public TargetRule TargetRule { get; init; } = TargetRule.FrontlineFirst;
    public double DamageMultiplier { get; init; } = 1.0;
    public double GuardDamage { get; init; }
    public double BonusDamageWhenGuardBroken { get; init; }
    public bool IsAoE { get; init; }
    public List<EffectDef> Effects { get; init; } = [];
}

public sealed class PassiveRuleDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public MartialTier Tier { get; init; } = MartialTier.Basic;
    public List<CombatTag> Tags { get; init; } = [];
    public TriggerType Trigger { get; init; }
    public ConditionDef Condition { get; init; } = new();
    public EffectDef Effect { get; init; } = new(EffectType.GainQi);
    public double CooldownSeconds { get; init; }
    public int MaxTriggersPerBattle { get; init; }
}

public sealed class InternalArtDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public MartialTier Tier { get; init; } = MartialTier.Basic;
    public List<CombatTag> Tags { get; init; } = [];
    public double HpBonus { get; init; }
    public double AtkBonus { get; init; }
    public double DefBonus { get; init; }
    public double SpeedBonus { get; init; }
    public double QiPerSecond { get; init; } = 8.0;
    public List<PassiveRuleDef> Rules { get; init; } = [];
}

public sealed class FormationDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public List<CombatTag> Tags { get; init; } = [];
    public double FrontRowDamageReduction { get; init; }
    public double FrontRowGuardDamageBonus { get; init; }
    public double BackRowDamageBonus { get; init; }
    public double BleedDamageBonus { get; init; }
    public double CounterDamageBonus { get; init; }
    public double OnDetonateTeamQiGain { get; init; }
    public double PoisonDamageBonus { get; init; }
    public double TeamSpeedBonus { get; init; }
    public double ShieldBonus { get; init; }
}
