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

    internal void EvaluateRules(
        BattleSimContext ctx,
        BattleEffectExecutor effects,
        BattleUnit owner,
        TriggerType trigger,
        BattleUnit? contextualTarget,
        int triggerDepth,
        List<BattleEvent> events)
    {
        if (!owner.IsAlive || !CanRecurse(triggerDepth)) return;

        var allies = ctx.GetTeamUnits(owner.Team);
        foreach (var rule in owner.GetAllPassiveRules())
        {
            if (rule.Trigger != trigger) continue;
            if (!owner.CanTriggerRule(rule)) continue;
            if (!EvaluateCondition(rule.Condition, owner, contextualTarget, allies, ctx.Rng)) continue;

            ExecuteRule(ctx, effects, owner, rule, contextualTarget, triggerDepth, events);
        }
    }

    private static void ExecuteRule(
        BattleSimContext ctx,
        BattleEffectExecutor effects,
        BattleUnit owner,
        PassiveRuleDef rule,
        BattleUnit? contextualTarget,
        int triggerDepth,
        List<BattleEvent> events)
    {
        var category = GetCategory(rule, owner);
        owner.MarkRuleTriggered(rule);
        ctx.AddMomentum(owner.Team, 8.0);
        ctx.GetOrCreateSkillStat(owner.Team, rule.Id, rule.Name, category).TriggerCount++;

        switch (rule.Effect.Type)
        {
            case EffectType.ApplyBleed:
                if (contextualTarget is { IsAlive: true })
                {
                    effects.ApplyBleed(owner, contextualTarget, (int)Math.Round(rule.Effect.Value), triggerDepth + 1, events);
                }
                break;

            case EffectType.ApplyPoison:
                if (contextualTarget is { IsAlive: true })
                    BattleEffectExecutor.ApplyPoison(owner, contextualTarget, (int)Math.Round(rule.Effect.Value));
                break;

            case EffectType.ApplyStun:
                if (contextualTarget is { IsAlive: true })
                    effects.ApplyStun(owner, contextualTarget, rule.Effect.Value, events);
                break;

            case EffectType.ApplyInternalInjury:
                if (contextualTarget is { IsAlive: true })
                    BattleEffectExecutor.ApplyInternalInjury(owner, contextualTarget, (int)Math.Round(rule.Effect.Value));
                break;

            case EffectType.GrantShield:
                effects.GrantShield(owner, rule.Effect.Value);
                break;

            case EffectType.DetonatePoison:
                if (contextualTarget is { IsAlive: true, PoisonStacks: > 0 })
                {
                    var stacks = contextualTarget.PoisonStacks;
                    contextualTarget.PoisonStacks = 0;
                    var pBonus = ctx.GetFormation(owner.Team).PoisonDamageBonus;
                    var burstDamage = BattleCombatFormulas.ComputeDetonateDamage(stacks, rule.Effect.Value, owner, pBonus, ctx.Catalog.CombatScaling);
                    events.Add(new SynergyEvent(ctx.ElapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, $"萬毒引爆 x{stacks}!"));
                    effects.ApplyDirectDamage(
                        attacker: owner,
                        target: contextualTarget,
                        rawDamage: burstDamage,
                        isTrueDamage: true,
                        isAoE: false,
                        isCounter: false,
                        guardDamage: 10.0 * stacks,
                        sourceTeam: owner.Team,
                        sourceId: rule.Id,
                        sourceName: rule.Name,
                        sourceCategory: category,
                        tagLabel: "毒爆",
                        allowIntercept: false,
                        triggerDepth: triggerDepth + 1,
                        events: events);
                }
                break;

            case EffectType.DetonateBleed:
                if (contextualTarget is { IsAlive: true, BleedStacks: > 0 })
                {
                    var stacks = contextualTarget.BleedStacks;
                    contextualTarget.BleedStacks = 0;
                    var bleedBonus = ctx.GetFormation(owner.Team).BleedDamageBonus;
                    var burstDamage = BattleCombatFormulas.ComputeDetonateDamage(stacks, rule.Effect.Value, owner, bleedBonus, ctx.Catalog.CombatScaling);

                    events.Add(new SynergyEvent(ctx.ElapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, $"血煞引爆 x{stacks}!"));
                    effects.ApplyDirectDamage(
                        attacker: owner,
                        target: contextualTarget,
                        rawDamage: burstDamage,
                        isTrueDamage: true,
                        isAoE: false,
                        isCounter: false,
                        guardDamage: 12.0 * stacks,
                        sourceTeam: owner.Team,
                        sourceId: rule.Id,
                        sourceName: rule.Name,
                        sourceCategory: category,
                        tagLabel: "引爆",
                        allowIntercept: false,
                        triggerDepth: triggerDepth + 1,
                        events: events);

                    var teamQiGain = ctx.GetFormation(owner.Team).OnDetonateTeamQiGain;
                    if (teamQiGain > 0)
                    {
                        foreach (var ally in ctx.GetTeamUnits(owner.Team).Where(u => u.IsAlive))
                        {
                            ally.Qi = Math.Min(ally.MaxQi, ally.Qi + teamQiGain);
                        }
                    }
                }
                break;

            case EffectType.BonusAttack:
                if (contextualTarget is { IsAlive: true })
                {
                    events.Add(new SynergyEvent(ctx.ElapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, "破韌追擊!"));
                    effects.ApplyDirectDamage(
                        attacker: owner,
                        target: contextualTarget,
                        rawDamage: owner.Atk * rule.Effect.Value,
                        isTrueDamage: false,
                        isAoE: false,
                        isCounter: false,
                        guardDamage: 8.0,
                        sourceTeam: owner.Team,
                        sourceId: rule.Id,
                        sourceName: rule.Name,
                        sourceCategory: category,
                        tagLabel: "連擊",
                        allowIntercept: false,
                        triggerDepth: triggerDepth + 1,
                        events: events);
                }
                break;

            case EffectType.DealDamage:
                if (contextualTarget is { IsAlive: true })
                {
                    events.Add(new SynergyEvent(ctx.ElapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, "反震!"));
                    effects.ApplyDirectDamage(
                        attacker: owner,
                        target: contextualTarget,
                        rawDamage: owner.Atk * rule.Effect.Value,
                        isTrueDamage: false,
                        isAoE: false,
                        isCounter: true,
                        guardDamage: 8.0,
                        sourceTeam: owner.Team,
                        sourceId: rule.Id,
                        sourceName: rule.Name,
                        sourceCategory: category,
                        tagLabel: "反震",
                        allowIntercept: false,
                        triggerDepth: triggerDepth + 1,
                        events: events);
                }
                break;

            case EffectType.GainQi:
                owner.Qi = Math.Min(owner.MaxQi, owner.Qi + rule.Effect.Value);
                break;

            case EffectType.Heal:
                effects.ApplyHeal(owner, owner, rule.Effect.Value, rule.Id, rule.Name, category, events);
                if (rule.Effect.SecondaryValue > 0)
                {
                    owner.Qi = Math.Min(owner.MaxQi, owner.Qi + rule.Effect.SecondaryValue);
                }
                break;
        }
    }
}
