using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed class RuleEvaluator
{
    private const int MaxTriggerDepth = 2;

    public bool EvaluateCondition(
        ConditionDef condition,
        BattleUnit owner,
        BattleUnit? target,
        IReadOnlyList<BattleUnit> allies,
        Random rng)
    {
        return condition.Type switch
        {
            ConditionType.None => true,
            ConditionType.TargetBleedAtLeast => target is { IsAlive: true } && target.BleedStacks >= condition.Threshold,
            ConditionType.TargetIsGuardBroken => target is { IsAlive: true, IsGuardBroken: true },
            ConditionType.SelfHpBelowPercent => owner.IsAlive && (owner.Hp / owner.MaxHp * 100.0) <= condition.Threshold,
            ConditionType.SameColumnFrontlineAlive => owner.Row == 0 && owner.IsAlive,
            ConditionType.ProbabilityPercent => rng.Next(0, 100) < condition.Threshold,
            ConditionType.TargetPoisonAtLeast => target is { IsAlive: true } && target.PoisonStacks >= condition.Threshold,
            ConditionType.TargetIsStunned => target is { IsAlive: true, StunRemaining: > 0 },
            ConditionType.SelfHasShield => owner.IsAlive && owner.Shield > 0,
            _ => false
        };
    }

    public static bool CanRecurse(int currentDepth) => currentDepth < MaxTriggerDepth;

    public static string GetCategory(PassiveRuleDef rule, BattleUnit owner)
    {
        return owner.EquippedPassive.Id == rule.Id ? "心法" : "內功";
    }
}
