using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed class BattleSimulation
{
    public const double TickDelta = 0.1;
    private const double SuddenDeathStartSeconds = 45.0;
    private const double SuddenDeathIntervalSeconds = 5.0;
    private const double SuddenDeathStepBonus = 0.15;
    private const double GuardBreakDurationSeconds = 4.0;
    private const double GuardBreakVulnerabilityMult = 1.35;
    private const double StanceChangeCooldownSeconds = 5.0;
    private const double MaxMomentum = 100.0;

    private readonly GameCatalog _catalog;
    private readonly BattleSetup _setup;
    private readonly Random _rng;
    private readonly RuleEvaluator _ruleEvaluator = new();

    private readonly List<BattleUnit> _playerUnits = [];
    private readonly List<BattleUnit> _enemyUnits = [];
    private readonly FormationDef _playerFormation;
    private readonly FormationDef _enemyFormation;

    private readonly Dictionary<(TeamSide Team, string SourceId), SkillAccumulator> _skillStats = [];

    private double _elapsedSeconds;
    private int _tickCount;
    private bool _ended;
    private BattleResult? _result;

    private StanceType _playerStance = StanceType.Assault;
    private StanceType _enemyStance = StanceType.Assault;
    private double _playerStanceCooldown;
    private double _enemyStanceCooldown;
    private double _playerMomentum;
    private double _enemyMomentum;

    public BattleSimulation(GameCatalog catalog, BattleSetup setup)
    {
        _catalog = catalog;
        _setup = setup;
        _rng = new Random(setup.Seed);

        _playerFormation = catalog.GetFormation(setup.PlayerFormationId);
        _enemyFormation = catalog.GetFormation(setup.EnemyFormationId);

        if (setup.CustomPlayerUnits is { Count: > 0 })
        {
            BuildCustomTeam(TeamSide.Player, setup.CustomPlayerUnits, _playerUnits);
        }
        else
        {
            BuildTeam(TeamSide.Player, setup.PlayerSlots, _playerUnits);
        }

        if (setup.CustomEnemyUnits is { Count: > 0 })
        {
            BuildCustomTeam(TeamSide.Enemy, setup.CustomEnemyUnits, _enemyUnits);
        }
        else
        {
            BuildTeam(TeamSide.Enemy, setup.EnemySlots, _enemyUnits);
        }
    }

    public bool IsEnded => _ended;
    public double ElapsedSeconds => _elapsedSeconds;
    public int TickCount => _tickCount;
    public BattleResult? Result => _result;
    public IReadOnlyList<BattleUnit> PlayerUnits => _playerUnits;
    public IReadOnlyList<BattleUnit> EnemyUnits => _enemyUnits;
    public StanceType PlayerStance => _playerStance;
    public StanceType EnemyStance => _enemyStance;
    public double PlayerStanceCooldown => _playerStanceCooldown;
    public double EnemyStanceCooldown => _enemyStanceCooldown;
    public double PlayerMomentum => _playerMomentum;
    public double EnemyMomentum => _enemyMomentum;
    public FormationDef PlayerFormation => _playerFormation;
    public FormationDef EnemyFormation => _enemyFormation;

    public bool TrySetStance(TeamSide team, StanceType stance, List<BattleEvent>? emittedEvents = null)
    {
        if (_ended) return false;

        if (team == TeamSide.Player)
        {
            if (_playerStanceCooldown > 0.0 || _playerStance == stance) return false;
            _playerStance = stance;
            _playerStanceCooldown = StanceChangeCooldownSeconds;
        }
        else
        {
            if (_enemyStanceCooldown > 0.0 || _enemyStance == stance) return false;
            _enemyStance = stance;
            _enemyStanceCooldown = StanceChangeCooldownSeconds;
        }

        emittedEvents?.Add(new StanceChangedEvent(_elapsedSeconds, team, stance, GetStanceDisplayName(stance)));
        return true;
    }

    public bool TryCastCommanderSkill(TeamSide team, CommanderSkillType skillType, List<BattleEvent>? emittedEvents = null)
    {
        if (_ended) return false;

        var momentum = team == TeamSide.Player ? _playerMomentum : _enemyMomentum;
        if (momentum < MaxMomentum) return false;

        if (team == TeamSide.Player) _playerMomentum = 0.0;
        else _enemyMomentum = 0.0;

        var events = emittedEvents ?? [];
        var skillName = skillType == CommanderSkillType.TenThousandSwords ? "萬劍歸宗" : "護山金鐘";
        var sourceId = skillType == CommanderSkillType.TenThousandSwords
            ? BattleCombatFormulas.CommanderSwordsSourceId
            : BattleCombatFormulas.CommanderBellSourceId;
        events.Add(new CommanderSkillEvent(_elapsedSeconds, team, skillType, skillName));
        GetOrCreateSkillStat(team, sourceId, skillName, "掌門").TriggerCount++;

        var allies = GetTeamUnits(team);
        var enemies = GetOpponentUnits(team);

        if (skillType == CommanderSkillType.TenThousandSwords)
        {
            var (cmdDmg, cmdGuardDmg) = BattleCombatFormulas.ComputeCommanderSwordsEffect(allies, _catalog.CombatScaling);
            foreach (var enemy in enemies.Where(u => u.IsAlive).ToList())
            {
                ApplyDirectDamage(
                    attacker: null,
                    target: enemy,
                    rawDamage: cmdDmg,
                    isTrueDamage: false,
                    isAoE: true,
                    isCounter: false,
                    guardDamage: cmdGuardDmg,
                    sourceTeam: team,
                    sourceId: sourceId,
                    sourceName: skillName,
                    sourceCategory: "掌門",
                    tagLabel: "掌門絕學",
                    allowIntercept: false,
                    triggerDepth: 1,
                    events: events);
            }
        }
        else
        {
            var (cmdHeal, cmdGuardRestore) = BattleCombatFormulas.ComputeCommanderBellEffect(allies, _catalog.CombatScaling);
            foreach (var ally in allies.Where(u => u.IsAlive).ToList())
            {
                ApplyHeal(null, ally, cmdHeal, sourceId, skillName, "掌門", events, alreadyScaled: true);
                RestoreGuard(ally, cmdGuardRestore);
            }
        }

        CheckBattleEnd(events);
        return true;
    }

    public string GetCommanderSkillPreview(TeamSide team, CommanderSkillType skillType)
    {
        var allies = GetTeamUnits(team);
        if (skillType == CommanderSkillType.TenThousandSwords)
        {
            var (dmg, guardDmg) = BattleCombatFormulas.ComputeCommanderSwordsEffect(allies, _catalog.CombatScaling);
            return $"氣勢 100% 施展：全體敵方 {dmg:0} 傷害與 {guardDmg:0} 削韌（群攻，隨境界成長）";
        }

        var (heal, guardRestore) = BattleCombatFormulas.ComputeCommanderBellEffect(allies, _catalog.CombatScaling);
        return $"氣勢 100% 施展：全體我方回復 {heal:0} 氣血與 {guardRestore:0} 韌性（隨境界成長）";
    }

    public IReadOnlyList<BattleEvent> StepTick()
    {
        var events = new List<BattleEvent>();
        if (_ended) return events;

        _tickCount++;
        _elapsedSeconds = Math.Round(_tickCount * TickDelta, 3);

        // Decrement team stance cooldowns
        _playerStanceCooldown = Math.Max(0.0, _playerStanceCooldown - TickDelta);
        _enemyStanceCooldown = Math.Max(0.0, _enemyStanceCooldown - TickDelta);

        // Regenerate Qi, tick cooldowns, recover Guard after break
        foreach (var unit in AllUnits())
        {
            if (!unit.IsAlive) continue;

            unit.Qi = Math.Min(unit.MaxQi, unit.Qi + unit.EquippedInternal.QiPerSecond * TickDelta);
            unit.ActiveCooldown = Math.Max(0.0, unit.ActiveCooldown - TickDelta);

            if (unit.PassiveCooldowns.Count > 0)
            {
                foreach (var key in unit.PassiveCooldowns.Keys.ToList())
                {
                    var next = unit.PassiveCooldowns[key] - TickDelta;
                    if (next <= 0.0) unit.PassiveCooldowns.Remove(key);
                    else unit.PassiveCooldowns[key] = next;
                }
            }

            if (unit.StunRemaining > 0.0)
            {
                unit.StunRemaining = Math.Max(0.0, unit.StunRemaining - TickDelta);
            }

            if (unit.GuardBrokenRemaining > 0.0)
            {
                unit.GuardBrokenRemaining = Math.Max(0.0, unit.GuardBrokenRemaining - TickDelta);
                if (unit.GuardBrokenRemaining <= 0.0)
                {
                    unit.Guard = unit.MaxGuard;
                }
            }
        }

        // Every 1.0 second: bleed DoT + OnTickSecond rules
        if (_tickCount % 10 == 0)
        {
            foreach (var unit in AllUnits())
            {
                if (!unit.IsAlive) continue;

                if (unit.BleedStacks > 0)
                {
                    var applier = unit.LastBleedApplier;
                    var applierTeam = applier?.Team ?? GetOpponentSide(unit.Team);
                    var formationBonus = GetFormation(applierTeam).BleedDamageBonus;
                    var bleedDmg = BattleCombatFormulas.ComputeBleedTickDamage(
                        unit.BleedStacks, applier, formationBonus, _catalog.CombatScaling);
                    GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotBleedSourceId, "流血", "流血").TriggerCount++;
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
                    var applierTeam = applier?.Team ?? GetOpponentSide(unit.Team);
                    var formBonus = GetFormation(applierTeam).PoisonDamageBonus;
                    var poisonDmg = BattleCombatFormulas.ComputePoisonTickDamage(
                        unit.PoisonStacks, applier, formBonus, _catalog.CombatScaling);
                    GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotPoisonSourceId, "毒煞", "毒煞").TriggerCount++;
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

                    if (_tickCount % 20 == 0)
                    {
                        unit.PoisonStacks = Math.Max(0, unit.PoisonStacks - 1);
                    }
                }

                if (unit.IsAlive)
                {
                    EvaluateRules(unit, TriggerType.OnTickSecond, null, triggerDepth: 1, events);
                }
            }

            if (CheckBattleEnd(events))
            {
                return events;
            }
        }

        // Advance action gauges
        var readyUnits = new List<BattleUnit>();
        foreach (var unit in AllUnits())
        {
            if (!unit.IsAlive || unit.StunRemaining > 0.0) continue;
            var stanceSpeedMult = GetStance(unit.Team) == StanceType.Spread ? 1.10 : 1.0;
            var formSpeedMult = 1.0 + GetFormation(unit.Team).TeamSpeedBonus;
            unit.ActionGauge += unit.Speed * stanceSpeedMult * formSpeedMult * TickDelta;
            if (unit.ActionGauge >= 100.0)
            {
                readyUnits.Add(unit);
            }
        }

        readyUnits.Sort((a, b) =>
        {
            var cmp = b.ActionGauge.CompareTo(a.ActionGauge);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.RuntimeId, b.RuntimeId);
        });

        foreach (var actor in readyUnits)
        {
            if (!actor.IsAlive || _ended) continue;
            actor.ActionGauge -= 100.0;
            ExecuteTurn(actor, events);
            if (CheckBattleEnd(events))
            {
                return events;
            }
        }

        CheckBattleEnd(events);
        return events;
    }

    public BattleResult RunToCompletion()
    {
        while (!_ended)
        {
            StepTick();
        }

        return _result!;
    }

    private static void BuildCustomTeam(TeamSide side, List<CustomBattleUnitSpec> specs, List<BattleUnit> destination)
    {
        var prefix = side == TeamSide.Player ? "P" : "E";
        var ordered = specs
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Col)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            var s = ordered[i];
            var maxHp = Math.Max(100.0, s.MaxHp);
            destination.Add(new BattleUnit
            {
                RuntimeId = $"{prefix}_{i}_{s.Row}_{s.Col}",
                DiscipleId = s.DiscipleId,
                Name = s.Name,
                Title = s.Title,
                Team = side,
                Row = s.Row,
                Col = s.Col,
                Role = s.Role,
                MaxHp = maxHp,
                Hp = maxHp,
                Atk = Math.Max(10.0, s.Atk),
                Def = Math.Max(0.0, s.Def),
                Speed = Math.Max(10.0, s.Speed),
                MaxGuard = Math.Max(20.0, s.MaxGuard),
                Guard = Math.Max(20.0, s.MaxGuard),
                MaxQi = Math.Max(50.0, s.MaxQi),
                Qi = 20.0,
                EquippedActive = s.ActiveSkill,
                EquippedInternal = s.InternalArt,
                EquippedPassive = s.PassiveRule,
                ActiveSkillPowerMult = Math.Max(0.5, s.ActiveSkillPowerMult),
                PowerScale = Math.Max(1.0, s.PowerScale),
                ExtraPassiveRules = s.ExtraPassiveRules is null ? [] : [.. s.ExtraPassiveRules],
                Tactic = s.Tactic
            });
        }
    }

    private void BuildTeam(TeamSide side, List<SlotAssignment> slots, List<BattleUnit> destination)
    {
        var prefix = side == TeamSide.Player ? "P" : "E";
        var ordered = slots
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Col)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            var slot = ordered[i];
            var tpl = _catalog.GetDisciple(slot.DiscipleId);
            var active = _catalog.GetActiveSkill(slot.ActiveSkillId);
            var internalArt = _catalog.GetInternalArt(slot.InternalArtId);
            var passive = _catalog.GetPassiveRule(slot.PassiveRuleId);

            var maxHp = Math.Max(100.0, tpl.MaxHp + internalArt.HpBonus);
            destination.Add(new BattleUnit
            {
                RuntimeId = $"{prefix}_{i}_{slot.Row}_{slot.Col}",
                DiscipleId = tpl.Id,
                Name = tpl.Name,
                Title = tpl.Title,
                Team = side,
                Row = slot.Row,
                Col = slot.Col,
                Role = slot.Role,
                MaxHp = maxHp,
                Hp = maxHp,
                Atk = Math.Max(10.0, tpl.Atk + internalArt.AtkBonus),
                Def = Math.Max(0.0, tpl.Def + internalArt.DefBonus),
                Speed = Math.Max(10.0, tpl.Speed + internalArt.SpeedBonus),
                MaxGuard = tpl.MaxGuard,
                Guard = tpl.MaxGuard,
                MaxQi = tpl.MaxQi,
                Qi = 20.0, // start with slight momentum so skills come online crisply
                EquippedActive = active,
                EquippedInternal = internalArt,
                EquippedPassive = passive,
                Tactic = slot.Tactic
            });
        }
    }

    private void ExecuteTurn(BattleUnit actor, List<BattleEvent> events)
    {
        var allies = GetTeamUnits(actor.Team);
        var enemies = GetOpponentUnits(actor.Team);
        var formation = GetFormation(actor.Team);

        var canCastActive = actor.Qi >= actor.EquippedActive.QiCost && actor.ActiveCooldown <= 0.0;
        if (canCastActive && actor.Qi < actor.MaxQi)
        {
            if (actor.Tactic == TacticCondition.HoldActiveUntilBroken && !enemies.Any(e => e.IsAlive && e.IsGuardBroken))
            {
                canCastActive = false;
            }
            else if (actor.Tactic == TacticCondition.HoldActiveUntilStatus && !enemies.Any(e => e.IsAlive && (e.BleedStacks >= 2 || e.PoisonStacks >= 2)))
            {
                canCastActive = false;
            }
        }

        if (canCastActive)
        {
            var skill = actor.EquippedActive;
            var effectiveRule = TargetSelector.ResolveActiveTargetRule(skill.TargetRule, actor.Tactic);
            var preferBackRow = effectiveRule == TargetRule.EnemyRow && actor.Tactic == TacticCondition.PreferBackline;
            var targets = TargetSelector.SelectTargets(actor, effectiveRule, allies, enemies, preferBackRow: preferBackRow);
            if (targets.Count == 0) return;

            actor.Qi -= skill.QiCost;
            actor.ActiveCooldown = skill.CooldownSeconds;
            AddMomentum(actor.Team, 4.0);
            GetOrCreateSkillStat(actor.Team, skill.Id, skill.Name, "外功").TriggerCount++;

            // Internal Injury backlash on casting active skill
            if (actor.InternalInjuryStacks > 0 && actor.IsAlive)
            {
                var stacks = actor.InternalInjuryStacks;
                var applier = actor.LastInternalInjuryApplier;
                var applierTeam = applier?.Team ?? GetOpponentSide(actor.Team);
                actor.InternalInjuryStacks = Math.Max(0, stacks - 1);
                GetOrCreateSkillStat(applierTeam, BattleCombatFormulas.DotInternalSourceId, "內傷反噬", "內傷").TriggerCount++;
                events.Add(new SynergyEvent(_elapsedSeconds, actor.RuntimeId, actor.Name, actor.RuntimeId, BattleCombatFormulas.DotInternalSourceId, "內傷反噬", $"內傷反噬 x{stacks}!"));
                ApplyDirectDamage(
                    attacker: applier,
                    target: actor,
                    rawDamage: BattleCombatFormulas.ComputeInternalInjuryBacklash(stacks, applier, _catalog.CombatScaling),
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
                if (!actor.IsAlive) return;
            }

            events.Add(new UnitActedEvent(
                _elapsedSeconds, actor.RuntimeId, actor.Name, actor.Team,
                targets.Select(t => t.RuntimeId).ToList(), skill.Name, IsActiveSkill: true));

            var guardBonus = actor.Row == 0 ? 1.0 + formation.FrontRowGuardDamageBonus : 1.0;
            foreach (var target in targets)
            {
                if (!target.IsAlive) continue;

                var dmgMult = skill.DamageMultiplier * actor.ActiveSkillPowerMult;
                if (skill.BonusDamageWhenGuardBroken > 0 && target.IsGuardBroken)
                {
                    dmgMult += skill.BonusDamageWhenGuardBroken;
                }

                ApplyDirectDamage(
                    attacker: actor,
                    target: target,
                    rawDamage: actor.Atk * dmgMult,
                    isTrueDamage: false,
                    isAoE: skill.IsAoE,
                    isCounter: false,
                    guardDamage: skill.GuardDamage * guardBonus,
                    sourceTeam: actor.Team,
                    sourceId: skill.Id,
                    sourceName: skill.Name,
                    sourceCategory: "外功",
                    tagLabel: skill.Name,
                    allowIntercept: true,
                    triggerDepth: 0,
                    events: events);

                foreach (var effect in skill.Effects)
                {
                    ApplySkillEffect(actor, target, effect, skill.Id, skill.Name, "外功", triggerDepth: 0, events);
                }

                if (target.IsAlive)
                {
                    EvaluateRules(actor, TriggerType.OnActiveSkillHit, target, triggerDepth: 1, events);
                    EvaluateRules(actor, TriggerType.OnAnyHitDealt, target, triggerDepth: 1, events);
                }
            }
        }
        else
        {
            var targetRule = TargetSelector.GetBasicAttackTargetRule(actor.Role, actor.Tactic);
            var targets = TargetSelector.SelectTargets(actor, targetRule, allies, enemies);
            if (targets.Count == 0) return;

            var target = targets[0];
            actor.Qi = Math.Min(actor.MaxQi, actor.Qi + 18.0);
            AddMomentum(actor.Team, 3.0);
            GetOrCreateSkillStat(actor.Team, "basic_attack", "普攻", "普攻").TriggerCount++;

            events.Add(new UnitActedEvent(
                _elapsedSeconds, actor.RuntimeId, actor.Name, actor.Team,
                [target.RuntimeId], "普攻", IsActiveSkill: false));

            var guardBonus = actor.Row == 0 ? 1.0 + formation.FrontRowGuardDamageBonus : 1.0;
            ApplyDirectDamage(
                attacker: actor,
                target: target,
                rawDamage: actor.Atk,
                isTrueDamage: false,
                isAoE: false,
                isCounter: false,
                guardDamage: 14.0 * guardBonus,
                sourceTeam: actor.Team,
                sourceId: "basic_attack",
                sourceName: "普攻",
                sourceCategory: "普攻",
                tagLabel: "",
                allowIntercept: true,
                triggerDepth: 0,
                events: events);

            if (target.IsAlive)
            {
                EvaluateRules(actor, TriggerType.OnBasicAttack, target, triggerDepth: 1, events);
                EvaluateRules(actor, TriggerType.OnAnyHitDealt, target, triggerDepth: 1, events);
            }
        }
    }

    private void ApplySkillEffect(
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
                    foreach (var ally in GetTeamUnits(source.Team).Where(u => u.IsAlive))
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

    private void EvaluateRules(
        BattleUnit owner,
        TriggerType trigger,
        BattleUnit? contextualTarget,
        int triggerDepth,
        List<BattleEvent> events)
    {
        if (!owner.IsAlive || !RuleEvaluator.CanRecurse(triggerDepth)) return;

        var allies = GetTeamUnits(owner.Team);
        foreach (var rule in owner.GetAllPassiveRules())
        {
            if (rule.Trigger != trigger) continue;
            if (!owner.CanTriggerRule(rule)) continue;
            if (!_ruleEvaluator.EvaluateCondition(rule.Condition, owner, contextualTarget, allies, _rng)) continue;

            ExecuteRule(owner, rule, contextualTarget, triggerDepth, events);
        }
    }

    private void ExecuteRule(
        BattleUnit owner,
        PassiveRuleDef rule,
        BattleUnit? contextualTarget,
        int triggerDepth,
        List<BattleEvent> events)
    {
        var category = RuleEvaluator.GetCategory(rule, owner);
        owner.MarkRuleTriggered(rule);
        AddMomentum(owner.Team, 8.0);
        GetOrCreateSkillStat(owner.Team, rule.Id, rule.Name, category).TriggerCount++;

        switch (rule.Effect.Type)
        {
            case EffectType.ApplyBleed:
                if (contextualTarget is { IsAlive: true })
                {
                    ApplyBleed(owner, contextualTarget, (int)Math.Round(rule.Effect.Value), triggerDepth + 1, events);
                }
                break;

            case EffectType.ApplyPoison:
                if (contextualTarget is { IsAlive: true }) ApplyPoison(owner, contextualTarget, (int)Math.Round(rule.Effect.Value));
                break;

            case EffectType.ApplyStun:
                if (contextualTarget is { IsAlive: true }) ApplyStun(owner, contextualTarget, rule.Effect.Value, events);
                break;

            case EffectType.ApplyInternalInjury:
                if (contextualTarget is { IsAlive: true }) ApplyInternalInjury(owner, contextualTarget, (int)Math.Round(rule.Effect.Value));
                break;

            case EffectType.GrantShield:
                GrantShield(owner, rule.Effect.Value);
                break;

            case EffectType.DetonatePoison:
                if (contextualTarget is { IsAlive: true, PoisonStacks: > 0 })
                {
                    var stacks = contextualTarget.PoisonStacks;
                    contextualTarget.PoisonStacks = 0;
                    var pBonus = GetFormation(owner.Team).PoisonDamageBonus;
                    var burstDamage = BattleCombatFormulas.ComputeDetonateDamage(stacks, rule.Effect.Value, owner, pBonus, _catalog.CombatScaling);
                    events.Add(new SynergyEvent(_elapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, $"萬毒引爆 x{stacks}!"));
                    ApplyDirectDamage(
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
                    var bleedBonus = GetFormation(owner.Team).BleedDamageBonus;
                    var burstDamage = BattleCombatFormulas.ComputeDetonateDamage(stacks, rule.Effect.Value, owner, bleedBonus, _catalog.CombatScaling);

                    events.Add(new SynergyEvent(_elapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, $"血煞引爆 x{stacks}!"));
                    ApplyDirectDamage(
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

                    var teamQiGain = GetFormation(owner.Team).OnDetonateTeamQiGain;
                    if (teamQiGain > 0)
                    {
                        foreach (var ally in GetTeamUnits(owner.Team).Where(u => u.IsAlive))
                        {
                            ally.Qi = Math.Min(ally.MaxQi, ally.Qi + teamQiGain);
                        }
                    }
                }
                break;

            case EffectType.BonusAttack:
                if (contextualTarget is { IsAlive: true })
                {
                    events.Add(new SynergyEvent(_elapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, "破韌追擊!"));
                    ApplyDirectDamage(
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
                    events.Add(new SynergyEvent(_elapsedSeconds, owner.RuntimeId, owner.Name, contextualTarget.RuntimeId, rule.Id, rule.Name, "反震!"));
                    ApplyDirectDamage(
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
                ApplyHeal(owner, owner, rule.Effect.Value, rule.Id, rule.Name, category, events);
                if (rule.Effect.SecondaryValue > 0)
                {
                    owner.Qi = Math.Min(owner.MaxQi, owner.Qi + rule.Effect.SecondaryValue);
                }
                break;
        }
    }

    private void ApplyBleed(BattleUnit source, BattleUnit target, int stacks, int triggerDepth, List<BattleEvent> events)
    {
        if (!target.IsAlive || stacks <= 0) return;

        target.BleedStacks = Math.Min(12, target.BleedStacks + stacks);
        target.LastBleedApplier = source;
        EvaluateRules(source, TriggerType.OnTargetBleedApplied, target, triggerDepth, events);
    }

    private static void ApplyPoison(BattleUnit source, BattleUnit target, int stacks)
    {
        if (!target.IsAlive || stacks <= 0) return;
        target.PoisonStacks = Math.Min(12, target.PoisonStacks + stacks);
        target.LastPoisonApplier = source;
    }

    private void ApplyStun(BattleUnit source, BattleUnit target, double seconds, List<BattleEvent> events)
    {
        if (!target.IsAlive || seconds <= 0.0) return;
        target.StunRemaining = Math.Max(target.StunRemaining, seconds);
        events.Add(new SynergyEvent(_elapsedSeconds, source.RuntimeId, source.Name, target.RuntimeId, "status_stun", "點穴", "點穴定身!"));
    }

    private static void ApplyInternalInjury(BattleUnit source, BattleUnit target, int stacks)
    {
        if (!target.IsAlive || stacks <= 0) return;
        target.InternalInjuryStacks = Math.Min(8, target.InternalInjuryStacks + stacks);
        target.LastInternalInjuryApplier = source;
    }

    private void GrantShield(BattleUnit target, double amount)
    {
        if (!target.IsAlive || amount <= 0.0) return;
        var scaled = BattleCombatFormulas.ComputeScaledShield(target, amount, GetFormation(target.Team).ShieldBonus, _catalog.CombatScaling);
        target.Shield = Math.Min(target.MaxHp * 0.65, target.Shield + scaled);
    }

    private void ApplyDirectDamage(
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

        var attackFormation = GetFormation(sourceTeam);
        var defenseFormation = GetFormation(target.Team);
        var attackStance = GetStance(sourceTeam);
        var defenseStance = GetStance(target.Team);

        // Offensive multipliers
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

        damage *= GetSuddenDeathMultiplier();

        // Defensive mitigation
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

        // Check same-column frontline intercept for backline allies
        BattleUnit? interceptor = null;
        PassiveRuleDef? interceptRule = null;
        if (allowIntercept && target.Row == 1 && attacker is not null)
        {
            interceptor = GetTeamUnits(target.Team)
                .FirstOrDefault(u => u.IsAlive && u.Row == 0 && u.Col == target.Col);
            if (interceptor is not null)
            {
                interceptRule = interceptor.GetAllPassiveRules()
                    .FirstOrDefault(r => r.Trigger == TriggerType.OnAllyBacklineAttacked
                                      && r.Effect.Type == EffectType.InterceptAndCounter
                                      && interceptor.CanTriggerRule(r));
            }
        }

        // Credit effective damage before shield absorption so blocked hits stay accounted for
        var skillStat = GetOrCreateSkillStat(sourceTeam, sourceId, sourceName, sourceCategory);
        if (attacker is not null) attacker.DamageDealt += effectiveDamage;
        skillStat.TotalDamage += effectiveDamage;

        if (interceptor is not null && interceptRule is not null)
        {
            var interceptRatio = Math.Clamp(interceptRule.Effect.Value, 0.1, 0.9);
            var interceptedAmt = Math.Round(effectiveDamage * interceptRatio, 2);
            var remainingAmt = Math.Round(effectiveDamage - interceptedAmt, 2);

            ApplyUnitDamage(interceptor, interceptedAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, "援護", isIntercept: true, events);
            AddMomentum(interceptor.Team, 4.0);

            if (remainingAmt > 0)
            {
                ApplyUnitDamage(target, remainingAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            }

            // Trigger intercept counterattack
            var cat = RuleEvaluator.GetCategory(interceptRule, interceptor);
            interceptor.MarkRuleTriggered(interceptRule);
            AddMomentum(interceptor.Team, 8.0);
            GetOrCreateSkillStat(interceptor.Team, interceptRule.Id, interceptRule.Name, cat).TriggerCount++;
            events.Add(new SynergyEvent(_elapsedSeconds, interceptor.RuntimeId, interceptor.Name, attacker?.RuntimeId, interceptRule.Id, interceptRule.Name, "援護反擊!"));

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
            AddMomentum(interceptor.Team, 2.0);
            GetOrCreateSkillStat(interceptor.Team, "innate_vanguard_cover", "前排擋護", "援護").TriggerCount++;

            if (remainingAmt > 0)
            {
                ApplyUnitDamage(target, remainingAmt, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            }
        }
        else
        {
            ApplyUnitDamage(target, effectiveDamage, isTrueDamage, attacker, sourceId, sourceName, sourceCategory, tagLabel, isIntercept: false, events);
            AddMomentum(target.Team, 4.0);

            if (target.IsAlive && attacker is not null && !isCounter)
            {
                EvaluateRules(target, TriggerType.OnTakingDamage, attacker, triggerDepth + 1, events);
            }
        }

        // Guard damage & Guard Break trigger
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

                events.Add(new GuardBrokenEvent(_elapsedSeconds, target.RuntimeId, target.Name, attacker?.RuntimeId));
                if (attacker is { IsAlive: true })
                {
                    EvaluateRules(attacker, TriggerType.OnTargetGuardBroken, target, triggerDepth + 1, events);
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
            events.Add(new DamageEvent(_elapsedSeconds, attacker?.RuntimeId, receiver.RuntimeId, hpDamage, isTrueDamage, sourceId, sourceName, sourceCategory, tagLabel));
        }
        else if (absorbed > 0.0)
        {
            events.Add(new DamageEvent(_elapsedSeconds, attacker?.RuntimeId, receiver.RuntimeId, absorbed, isTrueDamage, sourceId, sourceName, sourceCategory, "護盾吸收"));
        }

        if (!receiver.IsAlive)
        {
            events.Add(new UnitDefeatedEvent(_elapsedSeconds, receiver.RuntimeId, receiver.Name, receiver.Team, attacker?.RuntimeId));
        }
    }

    private void ApplyHeal(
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
            : BattleCombatFormulas.ComputeScaledHeal(source, target, amount, _catalog.CombatScaling);
        var actual = Math.Round(Math.Min(target.MaxHp - target.Hp, scaledAmount), 2);
        if (actual <= 0.0) return;

        target.Hp += actual;
        if (source is not null) source.HealingDone += actual;
        GetOrCreateSkillStat(target.Team, sourceId, sourceName, sourceCategory).TotalHealing += actual;
        events.Add(new HealEvent(_elapsedSeconds, source?.RuntimeId, target.RuntimeId, actual, sourceName));
    }

    private static void RestoreGuard(BattleUnit target, double amount)
    {
        if (!target.IsAlive || target.IsGuardBroken || amount <= 0.0) return;
        target.Guard = Math.Min(target.MaxGuard, target.Guard + amount);
    }

    private bool CheckBattleEnd(List<BattleEvent> events)
    {
        if (_ended) return true;

        var playerAlive = _playerUnits.Any(u => u.IsAlive);
        var enemyAlive = _enemyUnits.Any(u => u.IsAlive);

        if (playerAlive && enemyAlive && _elapsedSeconds < _setup.MaxDurationSeconds)
        {
            return false;
        }

        TeamSide winner;
        if (playerAlive && !enemyAlive)
        {
            winner = TeamSide.Player;
        }
        else if (!playerAlive && enemyAlive)
        {
            winner = TeamSide.Enemy;
        }
        else
        {
            var playerHpPct = _playerUnits.Sum(u => u.Hp) / _playerUnits.Sum(u => u.MaxHp);
            var enemyHpPct = _enemyUnits.Sum(u => u.Hp) / _enemyUnits.Sum(u => u.MaxHp);
            winner = playerHpPct >= enemyHpPct ? TeamSide.Player : TeamSide.Enemy;
        }

        _ended = true;
        _result = BuildResult(winner);
        events.Add(new BattleEndedEvent(_elapsedSeconds, _result));
        return true;
    }

    private BattleResult BuildResult(TeamSide winner)
    {
        var unitReports = AllUnits()
            .Select(u => new UnitStatsReport(
                u.RuntimeId,
                u.Name,
                u.Team,
                u.IsAlive,
                Math.Round(u.Hp, 1),
                Math.Round(u.MaxHp, 1),
                Math.Round(u.DamageDealt, 1),
                Math.Round(u.DamageTaken, 1),
                Math.Round(u.InterceptedDamage, 1),
                Math.Round(u.HealingDone, 1),
                u.GuardBreaksCaused,
                u.SynergyTriggers,
                Math.Round(u.ShieldAbsorbed, 1)))
            .ToList();

        var totalDamageByTeam = new Dictionary<TeamSide, double>
        {
            [TeamSide.Player] = _skillStats.Values.Where(s => s.Team == TeamSide.Player).Sum(s => s.TotalDamage),
            [TeamSide.Enemy] = _skillStats.Values.Where(s => s.Team == TeamSide.Enemy).Sum(s => s.TotalDamage)
        };

        var skillReports = _skillStats.Values
            .OrderBy(s => s.Team)
            .ThenByDescending(s => s.TotalDamage)
            .ThenByDescending(s => s.TriggerCount)
            .ThenBy(s => s.SourceId, StringComparer.Ordinal)
            .Select(s =>
            {
                var denom = totalDamageByTeam[s.Team];
                var share = denom > 0.0 ? Math.Round(s.TotalDamage / denom * 100.0, 1) : 0.0;
                return new SkillContributionReport(
                    s.SourceId,
                    s.SourceName,
                    s.SourceCategory,
                    s.Team,
                    s.TriggerCount,
                    Math.Round(s.TotalDamage, 2),
                    Math.Round(s.TotalHealing, 2),
                    Math.Round(s.TotalGuardDamage, 2),
                    share);
            })
            .ToList();

        return new BattleResult(winner, _elapsedSeconds, _setup.Seed, _tickCount, unitReports, skillReports);
    }

    private double GetSuddenDeathMultiplier()
    {
        if (_elapsedSeconds <= SuddenDeathStartSeconds) return 1.0;
        var steps = Math.Floor((_elapsedSeconds - SuddenDeathStartSeconds) / SuddenDeathIntervalSeconds) + 1.0;
        return 1.0 + steps * SuddenDeathStepBonus;
    }

    private void AddMomentum(TeamSide team, double amount)
    {
        if (team == TeamSide.Player) _playerMomentum = Math.Min(MaxMomentum, _playerMomentum + amount);
        else _enemyMomentum = Math.Min(MaxMomentum, _enemyMomentum + amount);
    }

    private IEnumerable<BattleUnit> AllUnits() => _playerUnits.Concat(_enemyUnits);
    private List<BattleUnit> GetTeamUnits(TeamSide team) => team == TeamSide.Player ? _playerUnits : _enemyUnits;
    private List<BattleUnit> GetOpponentUnits(TeamSide team) => team == TeamSide.Player ? _enemyUnits : _playerUnits;
    private FormationDef GetFormation(TeamSide team) => team == TeamSide.Player ? _playerFormation : _enemyFormation;
    private StanceType GetStance(TeamSide team) => team == TeamSide.Player ? _playerStance : _enemyStance;
    private static TeamSide GetOpponentSide(TeamSide team) => team == TeamSide.Player ? TeamSide.Enemy : TeamSide.Player;

    private SkillAccumulator GetOrCreateSkillStat(TeamSide team, string sourceId, string sourceName, string category)
    {
        var key = (team, sourceId);
        if (!_skillStats.TryGetValue(key, out var acc))
        {
            acc = new SkillAccumulator(team, sourceId, sourceName, category);
            _skillStats[key] = acc;
        }
        return acc;
    }

    public static string GetStanceDisplayName(StanceType stance) => stance switch
    {
        StanceType.Assault => "鋒矢強攻",
        StanceType.Guard => "龜甲守禦",
        StanceType.Spread => "散陣避鋒",
        _ => stance.ToString()
    };

    public static string GetStanceEffectSummary(StanceType stance) => stance switch
    {
        StanceType.Assault => "傷害 +18%、防禦 -12%",
        StanceType.Guard => "傷害 -10%、防禦 +22%、反擊傷害 +25%",
        StanceType.Spread => "行動速度 +10%、承受群攻傷害 -30%",
        _ => string.Empty
    };

    public static string GetCommanderSkillEffectSummary(CommanderSkillType skillType) => skillType switch
    {
        CommanderSkillType.TenThousandSwords => "氣勢 100% 施展：全體敵方 120 傷害與 40 削韌（群攻，隨境界成長）",
        CommanderSkillType.MountainBell => "氣勢 100% 施展：全體我方回復 180 氣血與 60 韌性（隨境界成長）",
        _ => string.Empty
    };

    public static string GetRoleDisplayName(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => "護衛",
        RoleTemplate.Assassin => "刺客",
        RoleTemplate.Striker => "強攻",
        RoleTemplate.Support => "策應",
        _ => role.ToString()
    };

    public static string GetTacticDisplayName(TacticCondition tactic) => tactic switch
    {
        TacticCondition.Default => "常規出招",
        TacticCondition.PreferBackline => "優先後排",
        TacticCondition.PreferLowestHp => "斬殺殘血",
        TacticCondition.HoldActiveUntilBroken => "破韌後發",
        TacticCondition.HoldActiveUntilStatus => "流毒後發",
        TacticCondition.ProtectSelfBelowHalf => "半血守禦",
        _ => tactic.ToString()
    };

    public static string GetTacticEffectSummary(TacticCondition tactic) => tactic switch
    {
        TacticCondition.Default => "依外功預設目標與條件即時施放",
        TacticCondition.PreferBackline => "普攻與單體外功優先鎖定敵方後排；整排外功改掃後排",
        TacticCondition.PreferLowestHp => "普攻與單體外功優先鎖定殘血敵方；範圍外功保留群傷",
        TacticCondition.HoldActiveUntilBroken => "真氣未滿時暫緩施放外功，待有敵方破韌再出手",
        TacticCondition.HoldActiveUntilStatus => "真氣未滿時暫緩施放外功，待有敵方流血或劇毒≥2層再出手",
        TacticCondition.ProtectSelfBelowHalf => "氣血低於 50% 時受到傷害額外 -12%",
        _ => string.Empty
    };

    private sealed class SkillAccumulator(TeamSide team, string sourceId, string sourceName, string sourceCategory)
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
}
