using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed class BattleSimulation
{
    public const double TickDelta = 0.1;
    private const double SuddenDeathStartSeconds = 45.0;
    private const double SuddenDeathIntervalSeconds = 5.0;
    private const double SuddenDeathStepBonus = 0.15;
    private const double StanceChangeCooldownSeconds = 5.0;
    private const double MaxMomentum = 100.0;

    private readonly GameCatalog _catalog;
    private readonly BattleSetup _setup;
    private readonly Random _rng;
    private readonly RuleEvaluator _ruleEvaluator = new();
    private readonly BattleSimContext _ctx;
    private readonly BattleEffectExecutor _effects;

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

        _ctx = new BattleSimContext(
            _catalog,
            _rng,
            _playerUnits,
            _enemyUnits,
            _playerFormation,
            _enemyFormation,
            () => _elapsedSeconds,
            GetStance,
            GetSuddenDeathMultiplier,
            AddMomentum,
            GetOrCreateSkillStat);
        _effects = new BattleEffectExecutor(_ctx, _ruleEvaluator);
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
        BattleCommandService.ExecuteCommanderSkill(_ctx, _effects, team, skillType, events);
        CheckBattleEnd(events);
        return true;
    }

    public string GetCommanderSkillPreview(TeamSide team, CommanderSkillType skillType) =>
        BattleCommandService.GetCommanderSkillPreview(_ctx.GetTeamUnits(team), _catalog.CombatScaling, skillType);

    public IReadOnlyList<BattleEvent> StepTick()
    {
        var events = new List<BattleEvent>();
        if (_ended) return events;

        _tickCount++;
        _elapsedSeconds = Math.Round(_tickCount * TickDelta, 3);

        _playerStanceCooldown = Math.Max(0.0, _playerStanceCooldown - TickDelta);
        _enemyStanceCooldown = Math.Max(0.0, _enemyStanceCooldown - TickDelta);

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

        if (_tickCount % 10 == 0)
        {
            foreach (var unit in AllUnits())
            {
                if (!unit.IsAlive) continue;

                _effects.ProcessSecondDots(unit, _tickCount, events);

                if (unit.IsAlive)
                {
                    _ruleEvaluator.EvaluateRules(_ctx, _effects, unit, TriggerType.OnTickSecond, null, triggerDepth: 1, events);
                }
            }

            if (CheckBattleEnd(events))
            {
                return events;
            }
        }

        var readyUnits = new List<BattleUnit>();
        foreach (var unit in AllUnits())
        {
            if (!unit.IsAlive || unit.StunRemaining > 0.0) continue;
            var stanceSpeedMult = GetStance(unit.Team) == StanceType.Spread ? 1.10 : 1.0;
            var formSpeedMult = 1.0 + _ctx.GetFormation(unit.Team).TeamSpeedBonus;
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
                Qi = 20.0,
                EquippedActive = active,
                EquippedInternal = internalArt,
                EquippedPassive = passive,
                Tactic = slot.Tactic
            });
        }
    }

    private void ExecuteTurn(BattleUnit actor, List<BattleEvent> events)
    {
        var allies = _ctx.GetTeamUnits(actor.Team);
        var enemies = _ctx.GetOpponentUnits(actor.Team);
        var formation = _ctx.GetFormation(actor.Team);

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

            _effects.ProcessInternalInjuryBacklash(actor, events);
            if (!actor.IsAlive) return;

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

                _effects.ApplyDirectDamage(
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
                    _effects.ApplySkillEffect(actor, target, effect, skill.Id, skill.Name, "外功", triggerDepth: 0, events);
                }

                if (target.IsAlive)
                {
                    _ruleEvaluator.EvaluateRules(_ctx, _effects, actor, TriggerType.OnActiveSkillHit, target, triggerDepth: 1, events);
                    _ruleEvaluator.EvaluateRules(_ctx, _effects, actor, TriggerType.OnAnyHitDealt, target, triggerDepth: 1, events);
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
            _effects.ApplyDirectDamage(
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
                _ruleEvaluator.EvaluateRules(_ctx, _effects, actor, TriggerType.OnBasicAttack, target, triggerDepth: 1, events);
                _ruleEvaluator.EvaluateRules(_ctx, _effects, actor, TriggerType.OnAnyHitDealt, target, triggerDepth: 1, events);
            }
        }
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
    private StanceType GetStance(TeamSide team) => team == TeamSide.Player ? _playerStance : _enemyStance;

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

    public static string GetStanceDisplayName(StanceType stance) => BattleCommandService.GetStanceDisplayName(stance);
    public static string GetStanceEffectSummary(StanceType stance) => BattleCommandService.GetStanceEffectSummary(stance);
    public static string GetCommanderSkillEffectSummary(CommanderSkillType skillType) => BattleCommandService.GetCommanderSkillEffectSummary(skillType);
    public static string GetRoleDisplayName(RoleTemplate role) => BattleCommandService.GetRoleDisplayName(role);
    public static string GetTacticDisplayName(TacticCondition tactic) => BattleCommandService.GetTacticDisplayName(tactic);
    public static string GetTacticEffectSummary(TacticCondition tactic) => BattleCommandService.GetTacticEffectSummary(tactic);
}
