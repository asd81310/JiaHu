using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed record OpeningTargetPreview(
    string AttackerKey,
    TeamSide AttackerTeam,
    int AttackerRow,
    int AttackerCol,
    string PrimaryTargetKey,
    string PrimaryTargetName,
    int PrimaryTargetRow,
    int PrimaryTargetCol,
    bool IsTargetingBackline,
    bool IsCoveredByFrontline,
    bool IsBasicFallback);

public static class TargetSelector
{
    public static string MakeSlotKey(TeamSide team, int row, int col) => $"{team}:{row}:{col}";

    public static List<BattleUnit> SelectTargets(
        BattleUnit actor,
        TargetRule rule,
        IReadOnlyList<BattleUnit> allies,
        IReadOnlyList<BattleUnit> enemies,
        BattleUnit? contextualTarget = null,
        bool preferBackRow = false)
    {
        var aliveEnemies = enemies.Where(u => u.IsAlive).ToList();
        var aliveAllies = allies.Where(u => u.IsAlive).ToList();

        if (rule == TargetRule.Self)
        {
            return actor.IsAlive ? [actor] : [];
        }

        if (rule == TargetRule.AllAllies)
        {
            return aliveAllies;
        }

        if (rule == TargetRule.Attacker)
        {
            if (contextualTarget is { IsAlive: true })
            {
                return [contextualTarget];
            }

            return [];
        }

        if (aliveEnemies.Count == 0)
        {
            return [];
        }

        return rule switch
        {
            TargetRule.AllEnemies => aliveEnemies,
            TargetRule.FrontlineFirst => [PickByRowPreference(actor, aliveEnemies, preferRow: 0)],
            TargetRule.BacklineFirst => [PickByRowPreference(actor, aliveEnemies, preferRow: 1)],
            TargetRule.LowestHp => [aliveEnemies
                .OrderBy(u => u.Hp / u.MaxHp)
                .ThenBy(u => u.Row)
                .ThenBy(u => Math.Abs(u.Col - actor.Col))
                .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
                .First()],
            TargetRule.EnemyRow => PickRowOfTarget(actor, aliveEnemies, preferBackRow ? 1 : 0),
            _ => [PickByRowPreference(actor, aliveEnemies, preferRow: 0)]
        };
    }

    public static TargetRule GetBasicAttackTargetRule(RoleTemplate role) => role switch
    {
        RoleTemplate.Assassin => TargetRule.BacklineFirst,
        RoleTemplate.Striker => TargetRule.FrontlineFirst,
        RoleTemplate.Vanguard => TargetRule.FrontlineFirst,
        RoleTemplate.Support => TargetRule.LowestHp,
        _ => TargetRule.FrontlineFirst
    };

    public static TargetRule GetBasicAttackTargetRule(RoleTemplate role, TacticCondition tactic) => tactic switch
    {
        TacticCondition.PreferBackline => TargetRule.BacklineFirst,
        TacticCondition.PreferLowestHp => TargetRule.LowestHp,
        _ => GetBasicAttackTargetRule(role)
    };

    public static TargetRule ResolveActiveTargetRule(TargetRule skillRule, TacticCondition tactic)
    {
        if (skillRule is TargetRule.AllEnemies or TargetRule.Self or TargetRule.AllAllies or TargetRule.Attacker or TargetRule.EnemyRow)
        {
            return skillRule;
        }

        return tactic switch
        {
            TacticCondition.PreferBackline => TargetRule.BacklineFirst,
            TacticCondition.PreferLowestHp => TargetRule.LowestHp,
            _ => skillRule
        };
    }

    public static IReadOnlyList<OpeningTargetPreview> ComputeOpeningTargetPreviews(
        GameCatalog catalog,
        IReadOnlyList<SlotAssignment> playerSlots,
        IReadOnlyList<SlotAssignment> enemySlots,
        IReadOnlyDictionary<string, string>? playerNameOverrides = null)
    {
        var playerUnits = BuildPreviewUnits(catalog, TeamSide.Player, playerSlots, playerNameOverrides);
        var enemyUnits = BuildPreviewUnits(catalog, TeamSide.Enemy, enemySlots, null);

        var results = new List<OpeningTargetPreview>(playerUnits.Count + enemyUnits.Count);
        AppendPreviews(playerUnits, enemyUnits, results);
        AppendPreviews(enemyUnits, playerUnits, results);
        return results;
    }

    private static List<BattleUnit> BuildPreviewUnits(
        GameCatalog catalog,
        TeamSide side,
        IReadOnlyList<SlotAssignment> slots,
        IReadOnlyDictionary<string, string>? nameOverrides)
    {
        var prefix = side == TeamSide.Player ? "P" : "E";
        var ordered = slots
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Col)
            .ToList();

        var units = new List<BattleUnit>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var slot = ordered[i];
            var tpl = catalog.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
            var active = catalog.ActiveSkills.FirstOrDefault(a => a.Id == slot.ActiveSkillId);
            var passive = catalog.PassiveRules.FirstOrDefault(p => p.Id == slot.PassiveRuleId);
            var name = (nameOverrides is not null && nameOverrides.TryGetValue(slot.DiscipleId, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
                ? mapped
                : (tpl?.Name ?? slot.DiscipleId);
            var maxHp = Math.Max(100.0, tpl?.MaxHp ?? 100.0);

            units.Add(new BattleUnit
            {
                RuntimeId = $"{prefix}_{i}_{slot.Row}_{slot.Col}",
                DiscipleId = slot.DiscipleId,
                Name = name,
                Title = tpl?.Title ?? "",
                Team = side,
                Row = slot.Row,
                Col = slot.Col,
                Role = slot.Role,
                Tactic = slot.Tactic,
                MaxHp = maxHp,
                Hp = maxHp,
                Atk = tpl?.Atk ?? 50.0,
                Def = tpl?.Def ?? 10.0,
                Speed = tpl?.Speed ?? 50.0,
                MaxGuard = tpl?.MaxGuard ?? 60.0,
                Guard = tpl?.MaxGuard ?? 60.0,
                MaxQi = tpl?.MaxQi ?? 100.0,
                Qi = 20.0,
                EquippedActive = active ?? new ActiveSkillDef { Id = slot.ActiveSkillId, Name = slot.ActiveSkillId, TargetRule = TargetRule.FrontlineFirst, QiCost = 100 },
                EquippedInternal = new InternalArtDef(),
                EquippedPassive = passive ?? new PassiveRuleDef { Id = slot.PassiveRuleId, Name = slot.PassiveRuleId }
            });
        }

        return units;
    }

    private static void AppendPreviews(
        IReadOnlyList<BattleUnit> attackers,
        IReadOnlyList<BattleUnit> defenders,
        List<OpeningTargetPreview> results)
    {
        if (defenders.Count == 0) return;

        foreach (var attacker in attackers)
        {
            var rule = GetBasicAttackTargetRule(attacker.Role, attacker.Tactic);
            var targets = SelectTargets(attacker, rule, attackers, defenders);
            if (targets.Count == 0) continue;

            var target = targets[0];
            var isTargetingBackline = target.Row == 1;
            var isCoveredByFrontline = isTargetingBackline && defenders.Any(d =>
                d.IsAlive &&
                d.Row == 0 &&
                d.Col == target.Col &&
                (d.EquippedPassive.Id == BattleInsightAnalyzer.GuardInterceptPassiveId || d.Role == RoleTemplate.Vanguard));

            results.Add(new OpeningTargetPreview(
                AttackerKey: MakeSlotKey(attacker.Team, attacker.Row, attacker.Col),
                AttackerTeam: attacker.Team,
                AttackerRow: attacker.Row,
                AttackerCol: attacker.Col,
                PrimaryTargetKey: MakeSlotKey(target.Team, target.Row, target.Col),
                PrimaryTargetName: target.Name,
                PrimaryTargetRow: target.Row,
                PrimaryTargetCol: target.Col,
                IsTargetingBackline: isTargetingBackline,
                IsCoveredByFrontline: isCoveredByFrontline,
                IsBasicFallback: true));
        }
    }

    private static BattleUnit PickByRowPreference(BattleUnit actor, List<BattleUnit> aliveEnemies, int preferRow)
    {
        var preferred = aliveEnemies.Where(u => u.Row == preferRow).ToList();
        var pool = preferred.Count > 0 ? preferred : aliveEnemies;
        return pool
            .OrderBy(u => Math.Abs(u.Col - actor.Col))
            .ThenBy(u => u.Col)
            .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
            .First();
    }

    private static List<BattleUnit> PickRowOfTarget(BattleUnit actor, List<BattleUnit> aliveEnemies, int preferRow = 0)
    {
        var primary = PickByRowPreference(actor, aliveEnemies, preferRow);
        return aliveEnemies
            .Where(u => u.Row == primary.Row)
            .OrderBy(u => u.Col)
            .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
            .ToList();
    }
}
