using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed record PrepTacticalInsight(
    int FormationMatchedCount,
    int TotalDeployed,
    IReadOnlyList<string> SynergyNotes,
    IReadOnlyList<string> CounterTips);

public sealed record PostBattleInsight(
    string MvpSummary,
    string TopEnemyThreat,
    IReadOnlyList<string> CoachingTips,
    IReadOnlyList<UnitStatsReport> EnemyUnits,
    IReadOnlyList<SkillContributionReport> EnemySkills);

public static class BattleInsightAnalyzer
{
    public const string GuardInterceptPassiveId = "pas_guard_counter";

    public static PrepTacticalInsight AnalyzePrep(
        GameCatalog catalog,
        FormationDef playerFormation,
        IReadOnlyList<SlotAssignment> playerSlots,
        FormationDef enemyFormation,
        IReadOnlyList<string> enemyThreatHints,
        double avgDurationSeconds,
        IReadOnlyList<string> atRiskUnitNames,
        IReadOnlyDictionary<string, string>? unitNameOverrides = null)
    {
        var synergyNotes = new List<string>();
        var counterTips = new List<string>();

        var formationTagSet = playerFormation.Tags.ToHashSet();
        var matchedCount = 0;

        foreach (var slot in playerSlots)
        {
            var tags = CollectSlotTags(catalog, slot);
            if (formationTagSet.Count > 0 && tags.Any(t => formationTagSet.Contains(t)))
            {
                matchedCount++;
            }
        }

        if (playerSlots.Count > 0)
        {
            if (matchedCount == 0 && formationTagSet.Count > 0)
            {
                synergyNotes.Add($"陣法與配招零契合（{playerFormation.Name}），建議換陣");
            }
            else if (formationTagSet.Count > 0)
            {
                synergyNotes.Add($"陣法契合 {matchedCount}/{playerSlots.Count} 人（{playerFormation.Name}）");
            }
            else
            {
                synergyNotes.Add($"目前陣法：{playerFormation.Name}");
            }
        }

        // Same-column frontline guard pairing check
        var frontGuardByCol = new Dictionary<int, List<SlotAssignment>>();
        foreach (var front in playerSlots.Where(s => s.Row == 0 && s.PassiveRuleId == GuardInterceptPassiveId))
        {
            if (!frontGuardByCol.TryGetValue(front.Col, out var list))
            {
                list = [];
                frontGuardByCol[front.Col] = list;
            }
            list.Add(front);
        }

        foreach (var (col, guards) in frontGuardByCol.OrderBy(kv => kv.Key))
        {
            var backAllies = playerSlots.Where(s => s.Row == 1 && s.Col == col).ToList();
            if (backAllies.Count == 0) continue;
            var guardName = ResolveUnitName(catalog, guards[0].DiscipleId, unitNameOverrides);
            var backNames = backAllies.Select(b => ResolveUnitName(catalog, b.DiscipleId, unitNameOverrides));
            synergyNotes.Add($"援護連線：{guardName}→{string.Join("、", backNames)}");
        }

        foreach (var back in playerSlots.Where(s => s.Row == 1).OrderBy(s => s.Col))
        {
            if (!frontGuardByCol.ContainsKey(back.Col))
            {
                var backName = ResolveUnitName(catalog, back.DiscipleId, unitNameOverrides);
                synergyNotes.Add($"{backName} 後排無前排援護");
            }
        }

        // Actionable enemy threat counter-tips
        var addedTips = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hint in enemyThreatHints)
        {
            var tip = hint switch
            {
                "反擊" => "反擊→宜用流血/毒煞真傷或破韌壓制",
                "群攻" => "群攻→實戰切【散陣避鋒】(-30%群傷)",
                "護盾" => "護盾→宜帶破韌/真傷",
                "點穴" => "點穴→優先擊殺後排或速戰",
                "流血" or "劇毒" => "流血/劇毒→慎用拖延戰術，適時【護山金鐘】",
                "破韌" => "破韌→前排宜補高韌/【龜甲守禦】",
                "內傷" => "內傷→宜速戰避免拖入殘血期",
                _ => null
            };

            if (tip is not null && addedTips.Add(tip))
            {
                counterTips.Add(tip);
            }
        }

        if (counterTips.Count == 0 && enemyFormation.Tags.Contains(CombatTag.Counter))
        {
            counterTips.Add("反擊→宜用流血/毒煞真傷或破韌壓制");
        }

        return new PrepTacticalInsight(matchedCount, playerSlots.Count, synergyNotes, counterTips);
    }

    public static PostBattleInsight AnalyzeResult(
        BattleResult result,
        IReadOnlyList<SlotAssignment>? playerSlots = null,
        GameCatalog? catalog = null)
    {
        var playerUnits = result.UnitReports
            .Where(u => u.Team == TeamSide.Player)
            .OrderByDescending(u => u.DamageDealt)
            .ToList();

        var enemyUnits = result.UnitReports
            .Where(u => u.Team == TeamSide.Enemy)
            .OrderByDescending(u => u.DamageDealt)
            .ToList();

        var playerSkills = result.SkillReports
            .Where(s => s.Team == TeamSide.Player)
            .OrderByDescending(s => s.TotalDamage)
            .ThenByDescending(s => s.TriggerCount)
            .ToList();

        var enemySkills = result.SkillReports
            .Where(s => s.Team == TeamSide.Enemy)
            .OrderByDescending(s => s.TotalDamage)
            .ThenByDescending(s => s.TriggerCount)
            .ToList();

        // MVP summary
        var mvpParts = new List<string>();
        if (playerUnits.Count > 0)
        {
            var topDmg = playerUnits[0];
            mvpParts.Add($"輸出MVP：{topDmg.Name} ({(int)topDmg.DamageDealt})");

            var topTank = playerUnits
                .Where(u => u.InterceptedDamage > 0)
                .OrderByDescending(u => u.InterceptedDamage)
                .FirstOrDefault();
            if (topTank is not null)
            {
                mvpParts.Add($"援護：{topTank.Name} ({(int)topTank.InterceptedDamage})");
            }

            var topSyn = playerUnits
                .Where(u => u.SynergyTriggers > 0)
                .OrderByDescending(u => u.SynergyTriggers)
                .FirstOrDefault();
            if (topSyn is not null)
            {
                mvpParts.Add($"連攜：{topSyn.Name} ({topSyn.SynergyTriggers}次)");
            }
        }
        var mvpSummary = mvpParts.Count > 0 ? string.Join(" | ", mvpParts) : "我方無有效戰績";

        // Top enemy threat
        string topEnemyThreat;
        if (enemyUnits.Count > 0 && enemySkills.Count > 0)
        {
            var topEnemy = enemyUnits[0];
            var topSkill = enemySkills[0];
            topEnemyThreat = $"敵方主力：{topEnemy.Name} 造傷 {(int)topEnemy.DamageDealt} | 最強招式：[{topSkill.SourceCategory}] {topSkill.SourceName} ({topSkill.DamageSharePercent:F0}%)";
        }
        else if (enemyUnits.Count > 0)
        {
            var topEnemy = enemyUnits[0];
            topEnemyThreat = $"敵方主力：{topEnemy.Name} 造傷 {(int)topEnemy.DamageDealt}";
        }
        else
        {
            topEnemyThreat = "敵方無有效戰績";
        }

        // Actionable coaching lines (1-3)
        var coaching = new List<string>();
        var playerLost = result.Winner != TeamSide.Player;
        var anyFallen = playerUnits.Any(u => !u.Alive);
        var totalMaxHp = playerUnits.Sum(u => u.MaxHp);
        var totalTaken = playerUnits.Sum(u => u.DamageTaken);
        var heavyDamage = totalMaxHp > 0 && totalTaken >= totalMaxHp * 0.5;

        if ((playerLost || anyFallen || heavyDamage) && enemySkills.Count > 0)
        {
            var topES = enemySkills[0];
            var counterAdvice = GetCounterAdviceForEnemySkill(topES);
            coaching.Add($"主要威脅：【{topES.SourceName}】({topES.DamageSharePercent:F0}%傷)，{counterAdvice}");
        }

        // Detect zero-trigger equipped passive/active skills
        if (playerSlots is { Count: > 0 } && catalog is not null)
        {
            var triggeredSkillIds = playerSkills
                .Where(s => s.TriggerCount > 0)
                .Select(s => s.SourceId)
                .ToHashSet(StringComparer.Ordinal);

            var reportedZero = new HashSet<string>(StringComparer.Ordinal);

            foreach (var slot in playerSlots)
            {
                if (!string.IsNullOrEmpty(slot.PassiveRuleId) &&
                    !triggeredSkillIds.Contains(slot.PassiveRuleId) &&
                    reportedZero.Add(slot.PassiveRuleId) &&
                    TryGetPassive(catalog, slot.PassiveRuleId, out var pas))
                {
                    coaching.Add($"未觸發心法：{pas.Name}（條件未達成或戰局過快）");
                    if (coaching.Count >= 3) break;
                }
            }

            if (coaching.Count < 3)
            {
                foreach (var slot in playerSlots)
                {
                    if (!string.IsNullOrEmpty(slot.ActiveSkillId) &&
                        !triggeredSkillIds.Contains(slot.ActiveSkillId) &&
                        reportedZero.Add(slot.ActiveSkillId) &&
                        TryGetActive(catalog, slot.ActiveSkillId, out var act))
                    {
                        coaching.Add($"未觸發外功：{act.Name}（內力不足或未輪到出手）");
                        if (coaching.Count >= 3) break;
                    }
                }
            }
        }

        // Guard-break gap coaching
        if (coaching.Count < 3 && playerUnits.Sum(u => u.GuardBreaksCaused) == 0 && enemySkills.Any(IsCounterOrShieldSkill))
        {
            coaching.Add("敵方偏重防反/護盾且我方零破韌，建議配置【破韌】武學或切換【鋒矢強攻】");
        }

        // Unprotected backline highest-damage-taken coaching
        if (coaching.Count < 3 && playerSlots is { Count: > 0 } && playerUnits.Count > 0 && playerUnits.Sum(u => u.InterceptedDamage) <= 0)
        {
            var topTaken = playerUnits.OrderByDescending(u => u.DamageTaken).First();
            if (topTaken.DamageTaken > 0 && IsBacklineUnit(result.UnitReports, playerSlots, topTaken))
            {
                coaching.Add($"後排【{topTaken.Name}】承傷最高且零援護，建議同列前排配【護衛+金剛護體訣】");
            }
        }

        if (coaching.Count == 0)
        {
            coaching.Add("陣法與配招運轉順暢，可挑戰更高難度委託或壓縮通關時間");
        }

        return new PostBattleInsight(
            MvpSummary: mvpSummary,
            TopEnemyThreat: topEnemyThreat,
            CoachingTips: coaching.Take(3).ToList(),
            EnemyUnits: enemyUnits,
            EnemySkills: enemySkills);
    }

    private static IEnumerable<CombatTag> CollectSlotTags(GameCatalog catalog, SlotAssignment slot)
    {
        if (TryGetActive(catalog, slot.ActiveSkillId, out var act))
        {
            foreach (var t in act.Tags) yield return t;
        }
        if (TryGetInternal(catalog, slot.InternalArtId, out var art))
        {
            foreach (var t in art.Tags) yield return t;
        }
        if (TryGetPassive(catalog, slot.PassiveRuleId, out var pas))
        {
            foreach (var t in pas.Tags) yield return t;
        }
    }

    private static string ResolveUnitName(GameCatalog catalog, string discipleId, IReadOnlyDictionary<string, string>? overrides)
    {
        if (overrides is not null && overrides.TryGetValue(discipleId, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
            return mapped;
        var tpl = catalog.Disciples.FirstOrDefault(d => d.Id == discipleId);
        return tpl?.Name ?? discipleId;
    }

    private static bool TryGetActive(GameCatalog catalog, string id, out ActiveSkillDef def)
    {
        def = catalog.ActiveSkills.FirstOrDefault(x => x.Id == id)!;
        return def is not null;
    }

    private static bool TryGetInternal(GameCatalog catalog, string id, out InternalArtDef def)
    {
        def = catalog.InternalArts.FirstOrDefault(x => x.Id == id)!;
        return def is not null;
    }

    private static bool TryGetPassive(GameCatalog catalog, string id, out PassiveRuleDef def)
    {
        def = catalog.PassiveRules.FirstOrDefault(x => x.Id == id)!;
        return def is not null;
    }

    private static string GetCounterAdviceForEnemySkill(SkillContributionReport skill)
    {
        if (skill.SourceCategory is "流血" or "毒煞" or "內傷")
            return "建議速戰避免拖延並適時施展【護山金鐘】";
        if (skill.SourceName.Contains("反震") || skill.SourceName.Contains("反擊") || skill.SourceName.Contains("荊棘"))
            return "宜改用流血/毒煞真傷或破韌壓制反擊";
        if (skill.SourceCategory == "外功")
            return "若為群攻請切【散陣避鋒】，單體高傷可配同列護衛援護";
        return "建議調整陣法與前排護衛配置以降低承傷";
    }

    private static bool IsCounterOrShieldSkill(SkillContributionReport skill) =>
        skill.SourceName.Contains("反") || skill.SourceName.Contains("盾") || skill.SourceName.Contains("護") || skill.SourceName.Contains("玄武");

    private static bool IsBacklineUnit(
        IReadOnlyList<UnitStatsReport> allReports,
        IReadOnlyList<SlotAssignment> playerSlots,
        UnitStatsReport targetUnit)
    {
        var playerReports = allReports.Where(u => u.Team == TeamSide.Player).ToList();
        var orderedSlots = playerSlots.OrderBy(s => s.Row).ThenBy(s => s.Col).ToList();
        var idx = playerReports.FindIndex(u => u.UnitRuntimeId == targetUnit.UnitRuntimeId);
        if (idx >= 0 && idx < orderedSlots.Count)
        {
            return orderedSlots[idx].Row == 1;
        }
        return false;
    }
}
