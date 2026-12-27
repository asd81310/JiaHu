using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed class BattleUnit
{
    public required string RuntimeId { get; init; }
    public required string DiscipleId { get; init; }
    public required string Name { get; init; }
    public required string Title { get; init; }
    public required TeamSide Team { get; init; }
    public required int Row { get; init; }
    public required int Col { get; init; }
    public required RoleTemplate Role { get; init; }

    public required double MaxHp { get; init; }
    public double Hp { get; set; }
    public required double Atk { get; init; }
    public required double Def { get; init; }
    public required double Speed { get; init; }
    public required double MaxGuard { get; init; }
    public double Guard { get; set; }
    public required double MaxQi { get; init; }
    public double Qi { get; set; }

    public int BleedStacks { get; set; }
    public BattleUnit? LastBleedApplier { get; set; }
    public int PoisonStacks { get; set; }
    public BattleUnit? LastPoisonApplier { get; set; }
    public double StunRemaining { get; set; }
    public int InternalInjuryStacks { get; set; }
    public BattleUnit? LastInternalInjuryApplier { get; set; }
    public double Shield { get; set; }
    public TacticCondition Tactic { get; init; } = TacticCondition.Default;
    public double GuardBrokenRemaining { get; set; }
    public double ActionGauge { get; set; }
    public double ActiveCooldown { get; set; }

    public Dictionary<string, double> PassiveCooldowns { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> PassiveTriggerCounts { get; } = new(StringComparer.Ordinal);

    public required ActiveSkillDef EquippedActive { get; init; }
    public required InternalArtDef EquippedInternal { get; init; }
    public required PassiveRuleDef EquippedPassive { get; init; }
    public double ActiveSkillPowerMult { get; init; } = 1.0;
    public double PowerScale { get; init; } = 1.0;
    public List<PassiveRuleDef> ExtraPassiveRules { get; init; } = [];

    // Per-unit combat telemetry
    public double DamageDealt { get; set; }
    public double DamageTaken { get; set; }
    public double ShieldAbsorbed { get; set; }
    public double InterceptedDamage { get; set; }
    public double HealingDone { get; set; }
    public int GuardBreaksCaused { get; set; }
    public int SynergyTriggers { get; set; }

    public bool IsAlive => Hp > 0.0;
    public bool IsGuardBroken => GuardBrokenRemaining > 0.0;

    public IEnumerable<PassiveRuleDef> GetAllPassiveRules()
    {
        yield return EquippedPassive;
        foreach (var rule in EquippedInternal.Rules)
        {
            yield return rule;
        }
        foreach (var rule in ExtraPassiveRules)
        {
            yield return rule;
        }
    }

    public bool CanTriggerRule(PassiveRuleDef rule)
    {
        if (PassiveCooldowns.TryGetValue(rule.Id, out var cd) && cd > 0.0)
        {
            return false;
        }

        if (rule.MaxTriggersPerBattle > 0
            && PassiveTriggerCounts.TryGetValue(rule.Id, out var count)
            && count >= rule.MaxTriggersPerBattle)
        {
            return false;
        }

        return true;
    }

    public void MarkRuleTriggered(PassiveRuleDef rule)
    {
        if (rule.CooldownSeconds > 0.0)
        {
            PassiveCooldowns[rule.Id] = rule.CooldownSeconds;
        }

        PassiveTriggerCounts[rule.Id] = PassiveTriggerCounts.GetValueOrDefault(rule.Id) + 1;
        SynergyTriggers++;
    }
}
