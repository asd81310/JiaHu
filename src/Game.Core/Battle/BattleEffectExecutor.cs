using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

internal sealed class SkillAccumulator(TeamSide team, string sourceId, string sourceName, string sourceCategory)
{
    public TeamSide Team { get; } = team;
    public string SourceId { get; } = sourceId;
    public string SourceName { get; } = sourceName;
    public string SourceCategory { get; } = sourceCategory;
    public int TriggerCount { get; set; }
    public double TotalDamage { get; set; }
    public double TotalHealing { get; set; }
    public double TotalGuardDamage { get; set; }
}

internal sealed class BattleSimContext(
    GameCatalog catalog,
    Random rng,
    List<BattleUnit> playerUnits,
    List<BattleUnit> enemyUnits,
    FormationDef playerFormation,
    FormationDef enemyFormation,
    Func<double> getElapsedSeconds,
    Func<TeamSide, StanceType> getStance,
    Func<double> getSuddenDeathMultiplier,
    Action<TeamSide, double> addMomentum,
    Func<TeamSide, string, string, string, SkillAccumulator> getOrCreateSkillStat)
{
    public GameCatalog Catalog { get; } = catalog;
    public Random Rng { get; } = rng;
    public List<BattleUnit> PlayerUnits { get; } = playerUnits;
    public List<BattleUnit> EnemyUnits { get; } = enemyUnits;
    public FormationDef PlayerFormation { get; } = playerFormation;
    public FormationDef EnemyFormation { get; } = enemyFormation;

    public double ElapsedSeconds => getElapsedSeconds();
    public StanceType GetStance(TeamSide team) => getStance(team);
    public double GetSuddenDeathMultiplier() => getSuddenDeathMultiplier();
    public void AddMomentum(TeamSide team, double amount) => addMomentum(team, amount);
    public SkillAccumulator GetOrCreateSkillStat(TeamSide team, string sourceId, string sourceName, string category) =>
        getOrCreateSkillStat(team, sourceId, sourceName, category);

    public List<BattleUnit> GetTeamUnits(TeamSide team) => team == TeamSide.Player ? PlayerUnits : EnemyUnits;
    public List<BattleUnit> GetOpponentUnits(TeamSide team) => team == TeamSide.Player ? EnemyUnits : PlayerUnits;
    public FormationDef GetFormation(TeamSide team) => team == TeamSide.Player ? PlayerFormation : EnemyFormation;
    public static TeamSide GetOpponentSide(TeamSide team) => team == TeamSide.Player ? TeamSide.Enemy : TeamSide.Player;
}

internal sealed class BattleEffectExecutor(BattleSimContext ctx, RuleEvaluator ruleEvaluator)
{
    private const double GuardBreakDurationSeconds = 4.0;
    private const double GuardBreakVulnerabilityMult = 1.35;

    public void ProcessSecondDots(BattleUnit unit, int tickCount, List<BattleEvent> events)
    {
        if (unit.BleedStacks > 0)
        {
            var applier = unit.LastBleedApplier;
            var applierTeam = applier?.Team ?? BattleSimContext.GetOpponentSide(unit.Team);
            var formationBonus = ctx.GetFormation(applierTeam).BleedDamageBonus;
            var bleedDmg = BattleCombatFormulas.ComputeBleedTickDamage(
                unit.BleedStacks, applier, formationBonus, ctx.Catalog.CombatScaling);
            ctx.GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotBleedSourceId, "流血", "流血").TriggerCount++;
            ApplyDirectDamage(
                attacker: applier,
                target: unit,
                rawDamage: bleedDmg,
                isTrueDamage: true,
                isAoE: false,
                isCounter: false,
                guardDamage: 0.0,
                sourceTeam: applierTeam,
                sourceId: BattleCombatFormulas.DotBleedSourceId,
                sourceName: "流血",
                sourceCategory: "流血",
                tagLabel: "流血",
                allowIntercept: false,
                triggerDepth: 2,
                events: events);

            unit.BleedStacks = Math.Max(0, unit.BleedStacks - 1);
        }

        if (unit.PoisonStacks > 0 && unit.IsAlive)
        {
            var applier = unit.LastPoisonApplier;
            var applierTeam = applier?.Team ?? BattleSimContext.GetOpponentSide(unit.Team);
            var formBonus = ctx.GetFormation(applierTeam).PoisonDamageBonus;
            var poisonDmg = BattleCombatFormulas.ComputePoisonTickDamage(
                unit.PoisonStacks, applier, formBonus, ctx.Catalog.CombatScaling);
            ctx.GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotPoisonSourceId, "毒煞", "毒煞").TriggerCount++;
            ApplyDirectDamage(
                attacker: applier,
                target: unit,
                rawDamage: poisonDmg,
                isTrueDamage: true,
                isAoE: false,
                isCounter: false,
                guardDamage: 0.0,
                sourceTeam: applierTeam,
                sourceId: BattleCombatFormulas.DotPoisonSourceId,
                sourceName: "毒煞",
                sourceCategory: "毒煞",
                tagLabel: "毒煞",
                allowIntercept: false,
                triggerDepth: 2,
                events: events);

            if (tickCount % 20 == 0)
            {
                unit.PoisonStacks = Math.Max(0, unit.PoisonStacks - 1);
            }
        }
    }

    public void ProcessInternalInjuryBacklash(BattleUnit actor, List<BattleEvent> events)
    {
        if (actor.InternalInjuryStacks <= 0 || !actor.IsAlive) return;

        var stacks = actor.InternalInjuryStacks;
        var applier = actor.LastInternalInjuryApplier;
        var applierTeam = applier?.Team ?? BattleSimContext.GetOpponentSide(actor.Team);
        actor.InternalInjuryStacks = Math.Max(0, stacks - 1);
        ctx.GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotInternalSourceId, "內傷反噬", "內傷").TriggerCount++;
        events.Add(new SynergyEvent(ctx.ElapsedSeconds, actor.RuntimeId, actor.Name, actor.RuntimeId, BattleCombatFormulas.DotInternalSourceId, "內傷反噬", $"內傷反噬 x{stacks}!"));
        ApplyDirectDamage(
            attacker: applier,
            target: actor,
            rawDamage: BattleCombatFormulas.ComputeInternalInjuryBacklash(stacks, applier, ctx.Catalog.CombatScaling),
            isTrueDamage: true,
            isAoE: false,
            isCounter: false,
            guardDamage: 0.0,
            sourceTeam: applierTeam,
            sourceId: BattleCombatFormulas.DotInternalSourceId,
            sourceName: "內傷反噬",
            sourceCategory: "內傷",
            tagLabel: "內傷",
            allowIntercept: false,
            triggerDepth: 2,
            events: events);
    }

    public void ApplySkillEffect(
        BattleUnit source,
        BattleUnit primaryTarget,
        EffectDef effect,
        string sourceId,
        string sourceName,
        string sourceCategory,
        int triggerDepth,
        List<BattleEvent> events)
    {
        switch (effect.Type)
        {
            case EffectType.ApplyBleed:
                ApplyBleed(source, primaryTarget, (int)Math.Round(effect.Value), triggerDepth, events);
                break;
            case EffectType.ApplyPoison:
                ApplyPoison(source, primaryTarget, (int)Math.Round(effect.Value));
                break;
            case EffectType.ApplyStun:
                ApplyStun(source, primaryTarget, effect.Value, events);
                break;
            case EffectType.ApplyInternalInjury:
                ApplyInternalInjury(source, primaryTarget, (int)Math.Round(effect.Value));
                break;
            case EffectType.GrantShield:
                if (effect.Target == TargetRule.AllAllies)
                {
                    foreach (var ally in ctx.GetTeamUnits(source.Team).Where(u => u.IsAlive))
                        GrantShield(ally, effect.Value);
                }
                else
                {
                    GrantShield(source, effect.Value);
                }
                break;
            case EffectType.RestoreGuard:
                var guardTarget = effect.Target == TargetRule.Self ? source : primaryTarget;
                RestoreGuard(guardTarget, effect.Value);
                break;
            case EffectType.GainQi:
                source.Qi = Math.Min(source.MaxQi, source.Qi + effect.Value);
                break;
            case EffectType.Heal:
                var healTarget = effect.Target == TargetRule.Self ? source : primaryTarget;
                ApplyHeal(source, healTarget, effect.Value, sourceId, sourceName, sourceCategory, events);
                break;
        }
    }

    public void ApplyBleed(BattleUnit source, BattleUnit target, int stacks, int triggerDepth, List<BattleEvent> events)
    {
        if (!target.IsAlive || stacks <= 0) return;
        target.BleedStacks = Math.Min(12, target.BleedStacks + stacks);
        target.LastBleedApplier = source;
        ruleEvaluator.EvaluateRules(ctx, this, source, TriggerType.OnTargetBleedApplied, target, triggerDepth, events);
    }

    public static void ApplyPoison(BattleUnit source, BattleUnit target, int stacks)
    {
        if (!target.IsAlive || stacks <= 0) return;
        target.PoisonStacks = Math.Min(12, target.PoisonStacks + stacks);
        target.LastPoisonApplier = source;
    }

    public void ApplyStun(BattleUnit source, BattleUnit target, double seconds, List<BattleEvent> events)
    {
        if (!target.IsAlive || seconds <= 0.0) return;
        target.StunRemaining = Math.Max(target.StunRemaining, seconds);
        events.Add(new SynergyEvent(ctx.ElapsedSeconds, source.RuntimeId, source.Name, target.RuntimeId, "status_stun", "點穴", "點穴定身!"));
    }

    public static void ApplyInternalInjury(BattleUnit source, BattleUnit target, int stacks)
    {
        if (!target.IsAlive || stacks <= 0) return;
        target.InternalInjuryStacks = Math.Min(8, target.InternalInjuryStacks + stacks);
        target.LastInternalInjuryApplier = source;
    }

    public void GrantShield(BattleUnit target, double amount)
    {
        if (!target.IsAlive || amount <= 0.0) return;
        var scaled = BattleCombatFormulas.ComputeScaledShield(target, amount, ctx.GetFormation(target.Team).ShieldBonus, ctx.Catalog.CombatScaling);
        target.Shield = Math.Min(target.MaxHp * 0.65, target.Shield + scaled);
    }

    public void ApplyDirectDamage(
        BattleUnit? attacker,
        BattleUnit target,
        double rawDamage,
        bool isTrueDamage,
        bool isAoE,
        bool isCounter,
        double guardDamage,
        TeamSide sourceTeam,
        string sourceId,
        string sourceName,
        string sourceCategory,
        string tagLabel,
        bool allowIntercept,
        int triggerDepth,
        List<BattleEvent> events)
    {
        if (!target.IsAlive) return;

        var attackFormation = ctx.GetFormation(sourceTeam);
        var defenseFormation = ctx.GetFormation(target.Team);
        var attackStance = ctx.GetStance(sourceTeam);
        var defenseStance = ctx.GetStance(target.Team);

        var damage = rawDamage;
        if (attacker is { Row: 1 })
        {
            damage *= 1.0 + attackFormation.BackRowDamageBonus;
        }
        if (isCounter)
        {
            var counterBonus = attackFormation.CounterDamageBonus + (attackStance == StanceType.Guard ? 0.25 : 0.0);
            damage *= 1.0 + counterBonus;
        }
        if (attackStance == StanceType.Assault) damage *= 1.18;
        else if (attackStance == StanceType.Guard) damage *= 0.90;

        damage *= ctx.GetSuddenDeathMultiplier();

        if (!isTrueDamage)
        {
            var effectiveDef = target.Def * (defenseStance switch
            {
                StanceType.Assault => 0.88,
                StanceType.Guard => 1.22,
                _ => 1.0
            });
            damage *= 100.0 / (100.0 + Math.Max(0.0, effectiveDef));
        }

        if (target.Row == 0)
        {
            damage *= 1.0 - defenseFormation.FrontRowDamageReduction;
        }
        if (isAoE && defenseStance == StanceType.Spread)
        {
            damage *= 0.70;
        }
        if (target.IsGuardBroken)
        {
            damage *= GuardBreakVulnerabilityMult;
        }
        if (target.Tactic == TacticCondition.ProtectSelfBelowHalf && (target.Hp / target.MaxHp) < 0.5)
        {
            damage *= 0.88;
        }

        var effectiveDamage = Math.Max(1.0, Math.Round(damage, 2));

        BattleUnit? interceptor = null;
        PassiveRuleDef? interceptRule = null;
        if (allowIntercept && target.Row == 1 && attacker is not null)
        {
            interceptor = ctx.GetTeamUnits(target.Team)
                .FirstOrDefault(u => u.IsAlive && u.Row == 0 && u.Col == target.Col);
            if (interceptor is not null)
            {
                interceptRule = interceptor.GetAllPassiveRules()
                    .FirstOrDefault(r => r.Trigger == TriggerType.OnAllyBacklineAttacked
                                      && r.Effect.Type == EffectType.InterceptAndCounter
                                      && interceptor.CanTriggerRule(r));
            }
        }

        var skillStat = ctx.GetOrCreateSkillStat(sourceTeam, sourceId, sourceName, sourceCategory);
        if (attacker is not null) attacker.DamageDealt += effectiveDamage;
        skillStat.TotalDamage += effectiveDamage;

        if (interceptor is not null && interceptRule is not null)
        {
            var interceptRatio = Math.Clamp(interceptRule.Effect.Value, 0.1, 0.9);
            var interceptedAmt = Math.Round(effectiveDamage * interceptRatio, 2);
            var remainingAmt = Math.Round(effectiveDamage - interceptedAmt, 2);

            ApplyUnitDamage(interceptor, interceptedAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, "援護", isIntercept: true, events);
            ctx.AddMomentum(interceptor.Team, 4.0);

            if (remainingAmt > 0)
            {
                ApplyUnitDamage(target, remainingAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            }

            var cat = RuleEvaluator.GetCategory(interceptRule, interceptor);
            interceptor.MarkRuleTriggered(interceptRule);
            ctx.AddMomentum(interceptor.Team, 8.0);
            ctx.GetOrCreateSkillStat(interceptor.Team, interceptRule.Id, interceptRule.Name, cat).TriggerCount++;
            events.Add(new SynergyEvent(ctx.ElapsedSeconds, interceptor.RuntimeId, interceptor.Name, attacker?.RuntimeId, interceptRule.Id, interceptRule.Name, "援護反擊!"));

            if (attacker is { IsAlive: true } && RuleEvaluator.CanRecurse(triggerDepth))
            {
                ApplyDirectDamage(
                    attacker: interceptor,
                    target: attacker,
                    rawDamage: interceptor.Atk * interceptRule.Effect.SecondaryValue,
                    isTrueDamage: false,
                    isAoE: false,
                    isCounter: true,
                    guardDamage: 12.0,
                    sourceTeam: interceptor.Team,
                    sourceId: interceptRule.Id,
                    sourceName: interceptRule.Name,
                    sourceCategory: cat,
                    tagLabel: "反擊",
                    allowIntercept: false,
                    triggerDepth: triggerDepth + 1,
                    events: events);
            }
        }
        else if (interceptor is not null && interceptor.Role == RoleTemplate.Vanguard && !isAoE)
        {
            const double InnateVanguardCoverRatio = 0.35;
            var interceptedAmt = Math.Round(effectiveDamage * InnateVanguardCoverRatio, 2);
            var remainingAmt = Math.Round(effectiveDamage - interceptedAmt, 2);

            ApplyUnitDamage(interceptor, interceptedAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, "援護", isIntercept: true, events);
            ctx.AddMomentum(interceptor.Team, 2.0);
            ctx.GetOrCreateSkillStat(interceptor.Team, "innate_vanguard_cover", "前排擋護", "援護").TriggerCount++;

            if (remainingAmt > 0)
            {
                ApplyUnitDamage(target, remainingAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            }
        }
        else
        {
            ApplyUnitDamage(target, effectiveDamage, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            ctx.AddMomentum(target.Team, 4.0);

            if (target.IsAlive && attacker is not null && !isCounter)
            {
                ruleEvaluator.EvaluateRules(ctx, this, target, TriggerType.OnTakingDamage, attacker, triggerDepth + 1, events);
            }
        }

        if (target.IsAlive && guardDamage > 0.0 && !target.IsGuardBroken)
        {
            var actualGuardDmg = Math.Min(target.Guard, Math.Round(guardDamage, 2));
            target.Guard -= actualGuardDmg;
            skillStat.TotalGuardDamage += actualGuardDmg;

            if (target.Guard <= 0.0)
            {
                target.Guard = 0.0;
                target.GuardBrokenRemaining = GuardBreakDurationSeconds;
                if (attacker is not null) attacker.GuardBreaksCaused++;

                events.Add(new GuardBrokenEvent(ctx.ElapsedSeconds, target.RuntimeId, target.Name, attacker?.RuntimeId));
                if (attacker is { IsAlive: true })
                {
                    ruleEvaluator.EvaluateRules(ctx, this, attacker, TriggerType.OnTargetGuardBroken, target, triggerDepth + 1, events);
                }
            }
        }
    }

    private void ApplyUnitDamage(
        BattleUnit receiver,
        double incomingDamage,
        bool isTrueDamage,
        BattleUnit? attacker,
        string sourceId,
        string sourceName,
        string sourceCategory,
        string tagLabel,
        bool isIntercept,
        List<BattleEvent> events)
    {
        if (incomingDamage <= 0.0) return;

        receiver.DamageTaken += incomingDamage;
        if (isIntercept)
        {
            receiver.InterceptedDamage += incomingDamage;
        }

        double absorbed = 0.0;
        var hpDamage = incomingDamage;
        if (!isTrueDamage && receiver.Shield > 0.0)
        {
            absorbed = Math.Min(receiver.Shield, incomingDamage);
            receiver.Shield -= absorbed;
            receiver.ShieldAbsorbed += absorbed;
            hpDamage = Math.Max(0.0, Math.Round(incomingDamage - absorbed, 2));
        }

        receiver.Hp = Math.Max(0.0, receiver.Hp - hpDamage);

        if (hpDamage > 0.0)
        {
            events.Add(new DamageEvent(ctx.ElapsedSeconds, attacker?.RuntimeId, receiver.RuntimeId, hpDamage, isTrueDamage, sourceId, sourceName, sourceCategory, tagLabel));
        }
        else if (absorbed > 0.0)
        {
            events.Add(new DamageEvent(ctx.ElapsedSeconds, attacker?.RuntimeId, receiver.RuntimeId, absorbed, isTrueDamage, sourceId, sourceName, sourceCategory, "護盾吸收"));
        }

        if (!receiver.IsAlive)
        {
            events.Add(new UnitDefeatedEvent(ctx.ElapsedSeconds, receiver.RuntimeId, receiver.Name, receiver.Team, attacker?.RuntimeId));
        }
    }

    public void ApplyHeal(
        BattleUnit? source,
        BattleUnit target,
        double amount,
        string sourceId,
        string sourceName,
        string sourceCategory,
        List<BattleEvent> events,
        bool alreadyScaled = false)
    {
        if (!target.IsAlive || amount <= 0.0) return;

        var scaledAmount = alreadyScaled
            ? amount
            : BattleCombatFormulas.ComputeScaledHeal(source, target, amount, ctx.Catalog.CombatScaling);
        var actual = Math.Round(Math.Min(target.MaxHp - target.Hp, scaledAmount), 2);
        if (actual <= 0.0) return;

        target.Hp += actual;
        if (source is not null) source.HealingDone += actual;
        ctx.GetOrCreateSkillStat(target.Team, sourceId, sourceName, sourceCategory).TotalHealing += actual;
        events.Add(new HealEvent(ctx.ElapsedSeconds, source?.RuntimeId, target.RuntimeId, actual, sourceName));
    }

    public static void RestoreGuard(BattleUnit target, double amount)
    {
        if (!target.IsAlive || target.IsGuardBroken || amount <= 0.0) return;
        target.Guard = Math.Min(target.MaxGuard, target.Guard + amount);
    }
}
