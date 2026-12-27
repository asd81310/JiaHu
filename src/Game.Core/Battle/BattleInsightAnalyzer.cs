using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public sealed record PrepTacticalInsight(
    int FormationMatchedCount,
    int TotalDeployed,
    IReadOnlyList<string> SynergyNotes,
    IReadOnlyList<string> CounterTips,
    IReadOnlyList<string>? LoadoutWarnings = null);

public sealed record PostBattleInsight(
    string MvpSummary,
    string TopEnemyThreat,
    IReadOnlyList<string> CoachingTips,
    IReadOnlyList<UnitStatsReport> EnemyUnits,
    IReadOnlyList<SkillContributionReport> EnemySkills);

public static class BattleInsightAnalyzer
{
    public const string GuardInterceptPassiveId = "pas_guard_counter";

    private static bool HasGuardInterceptPassive(GameCatalog catalog, SlotAssignment slot) =>
        !string.IsNullOrEmpty(slot.PassiveRuleId)
        && TryGetPassive(catalog, slot.PassiveRuleId, out var pas)
        && pas.Trigger == TriggerType.OnAllyBacklineAttacked
        && pas.Effect.Type == EffectType.InterceptAndCounter;

    public static string RecommendBestFormationId(
        GameCatalog catalog,
        IReadOnlyList<SlotAssignment> playerSlots)
    {
        if (catalog.Formations.Count == 0) return string.Empty;
        if (playerSlots.Count == 0) return catalog.Formations[0].Id;

        var slotTagSets = playerSlots
            .Select(s => CollectSlotTags(catalog, s).ToHashSet())
            .ToList();

        var bestId = catalog.Formations[0].Id;
        var bestScore = -1;
        var bestTieRank = int.MaxValue;

        for (var i = 0; i < catalog.Formations.Count; i++)
        {
            var f = catalog.Formations[i];
            var fTags = f.Tags.ToHashSet();
            var score = fTags.Count == 0
                ? 0
                : slotTagSets.Count(tags => tags.Any(t => fTags.Contains(t)));

            var tieRank = fTags.Contains(CombatTag.GuardBreak) ? 0
                : fTags.Contains(CombatTag.Guard) ? 1
                : 2 + i;

            if (score > bestScore || (score == bestScore && tieRank < bestTieRank))
            {
                bestScore = score;
                bestTieRank = tieRank;
                bestId = f.Id;
            }
        }

        return bestId;
    }

    public static PrepTacticalInsight AnalyzePrep(
        GameCatalog catalog,
        FormationDef playerFormation,
        IReadOnlyList<SlotAssignment> playerSlots,
        FormationDef enemyFormation,
        IReadOnlyList<string> enemyThreatHints,
        double avgDurationSeconds,
        IReadOnlyList<string> atRiskUnitNames,
        IReadOnlyDictionary<string, string>? unitNameOverrides = null,
        IReadOnlyList<SlotAssignment>? enemySlots = null)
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

        // Same-column frontline guard pairing check (3 states: pas_guard_counter / innate Vanguard cover / unprotected)
        var frontGuardByCol = new Dictionary<int, List<SlotAssignment>>();
        var frontVanguardByCol = new Dictionary<int, List<SlotAssignment>>();
        foreach (var front in playerSlots.Where(s => s.Row == 0))
        {
            if (HasGuardInterceptPassive(catalog, front))
            {
                if (!frontGuardByCol.TryGetValue(front.Col, out var list))
                {
                    list = [];
                    frontGuardByCol[front.Col] = list;
                }
                list.Add(front);
            }
            else if (front.Role == RoleTemplate.Vanguard)
            {
                if (!frontVanguardByCol.TryGetValue(front.Col, out var list))
                {
                    list = [];
                    frontVanguardByCol[front.Col] = list;
                }
                list.Add(front);
            }
        }

        var coveredCols = new HashSet<int>();
        foreach (var col in frontGuardByCol.Keys.Union(frontVanguardByCol.Keys).OrderBy(c => c))
        {
            var backAllies = playerSlots.Where(s => s.Row == 1 && s.Col == col).ToList();
            if (backAllies.Count == 0) continue;
            coveredCols.Add(col);
            var backNames = backAllies.Select(b => ResolveUnitName(catalog, b.DiscipleId, unitNameOverrides));
            if (frontGuardByCol.TryGetValue(col, out var guards))
            {
                var guardName = ResolveUnitName(catalog, guards[0].DiscipleId, unitNameOverrides);
                synergyNotes.Add($"援護連線：{guardName}→{string.Join("、", backNames)}");
            }
            else if (frontVanguardByCol.TryGetValue(col, out var vanguards))
            {
                var guardName = ResolveUnitName(catalog, vanguards[0].DiscipleId, unitNameOverrides);
                synergyNotes.Add($"前排擋護：{guardName}→{string.Join("、", backNames)}（擋35%單體）");
            }
        }

        foreach (var back in playerSlots.Where(s => s.Row == 1).OrderBy(s => s.Col))
        {
            if (!coveredCols.Contains(back.Col))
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

        // Detect unprotected backline units directly targeted by enemy attackers on Tick 1
        if (enemySlots is { Count: > 0 } && playerSlots.Count > 0)
        {
            var previews = TargetSelector.ComputeOpeningTargetPreviews(catalog, playerSlots, enemySlots, unitNameOverrides);
            var snipeWarnings = new List<string>();
            var seenSnipe = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in previews)
            {
                if (p.AttackerTeam != TeamSide.Enemy || !p.IsTargetingBackline || p.IsCoveredByFrontline) continue;
                var enemySlot = enemySlots.FirstOrDefault(e => e.Row == p.AttackerRow && e.Col == p.AttackerCol);
                if (enemySlot is null) continue;
                var enemyName = ResolveUnitName(catalog, enemySlot.DiscipleId, null);
                var posLabel = p.AttackerRow == 1 ? "敵後排" : "敵前排";
                var note = $"⚠ {p.PrimaryTargetName}遭{posLabel}【{enemyName}】直接鎖定（無援護）";
                if (seenSnipe.Add(note))
                {
                    snipeWarnings.Add(note);
                }
            }
            if (snipeWarnings.Count > 0)
            {
                synergyNotes.InsertRange(0, snipeWarnings.Take(2));
            }
        }

        // Pre-fight dead-passive & tactic enabler warnings
        var loadoutWarnings = new List<string>();
        var seenWarning = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slot in playerSlots)
        {
            var unitName = ResolveUnitName(catalog, slot.DiscipleId, unitNameOverrides);
            foreach (var warning in AnalyzeSlotWarnings(catalog, slot, playerSlots))
            {
                var line = $"{unitName}：{warning}";
                if (seenWarning.Add(line))
                {
                    loadoutWarnings.Add(line);
                }
            }
        }

        foreach (var w in loadoutWarnings.Take(2))
        {
            synergyNotes.Add($"⚠ {w}");
        }

        return new PrepTacticalInsight(matchedCount, playerSlots.Count, synergyNotes, counterTips, loadoutWarnings);
    }

    public static IReadOnlyList<string> AnalyzeSlotWarnings(
        GameCatalog catalog,
        SlotAssignment slot,
        IReadOnlyList<SlotAssignment> allPlayerSlots)
    {
        var warnings = new List<string>();
        var enablerTags = CollectEnablerTags(catalog, allPlayerSlots);

        if (!string.IsNullOrEmpty(slot.PassiveRuleId) && TryGetPassive(catalog, slot.PassiveRuleId, out var pas))
        {
            // 1. Guard intercept placement
            if (HasGuardInterceptPassive(catalog, slot))
            {
                var hasBacklineAlly = allPlayerSlots.Any(a => a.Row == 1 && a.Col == slot.Col && !ReferenceEquals(a, slot));
                if (slot.Row == 1 || !hasBacklineAlly)
                {
                    warnings.Add($"{pas.Name}無法觸發（需置於前排且同列有後排隊友）");
                }
            }

            // 2. Backline reflect / self-hit passive behind a Guard tank
            if (slot.Row == 1 && pas.Trigger == TriggerType.OnTakingDamage)
            {
                var hasFrontGuard = allPlayerSlots.Any(a =>
                    a.Row == 0 && a.Col == slot.Col && HasGuardInterceptPassive(catalog, a));
                if (hasFrontGuard)
                {
                    warnings.Add("受前排援護難以受擊觸發，建議換裝輸出心法或移至無援護列");
                }
            }

            // 3. Missing team enabler for conditional passive
            switch (pas.Condition.Type)
            {
                case ConditionType.TargetBleedAtLeast when !enablerTags.Contains(CombatTag.Bleed):
                    warnings.Add($"【{pas.Name}】缺乏流血隊友（需流血 {pas.Condition.Threshold} 層）");
                    break;
                case ConditionType.TargetPoisonAtLeast when !enablerTags.Contains(CombatTag.Poison):
                    warnings.Add($"【{pas.Name}】缺乏劇毒隊友（需劇毒 {pas.Condition.Threshold} 層）");
                    break;
                case ConditionType.TargetIsStunned when !enablerTags.Contains(CombatTag.Stun):
                    warnings.Add($"【{pas.Name}】全隊缺乏點穴來源，難以觸發");
                    break;
                case ConditionType.SelfHasShield when !enablerTags.Contains(CombatTag.Shield):
                    warnings.Add($"【{pas.Name}】全隊缺乏護盾來源，難以觸發");
                    break;
            }
        }

        // 4. Missing team enabler for Unicorn Overlord TacticCondition
        switch (slot.Tactic)
        {
            case TacticCondition.HoldActiveUntilBroken when !enablerTags.Contains(CombatTag.GuardBreak):
                warnings.Add("戰術【破韌後發】全隊缺乏破韌招式，真氣未滿時將暫緩出手");
                break;
            case TacticCondition.HoldActiveUntilStatus when !enablerTags.Contains(CombatTag.Bleed) && !enablerTags.Contains(CombatTag.Poison):
                warnings.Add("戰術【流毒後發】全隊缺乏流血／劇毒來源，真氣未滿時將暫緩出手");
                break;
            case TacticCondition.PreferLowestHp when TryGetActive(catalog, slot.ActiveSkillId, out var lowHpAct) &&
                                                     lowHpAct.TargetRule is TargetRule.EnemyRow or TargetRule.AllEnemies:
                warnings.Add("戰術【斬殺殘血】僅影響普攻目標，範圍外功將保留完整群傷");
                break;
            case TacticCondition.PreferBackline when TryGetActive(catalog, slot.ActiveSkillId, out var backAct) &&
                                                     backAct.TargetRule == TargetRule.AllEnemies:
                warnings.Add("戰術【優先後排】僅影響普攻目標，全體外功將保留完整群傷");
                break;
        }

        return warnings;
    }

    public static PostBattleInsight AnalyzeResult(
        BattleResult result,
        IReadOnlyList<SlotAssignment>? playerSlots = null,
        GameCatalog? catalog = null)
    {
        var playerReportsInOrder = result.UnitReports
            .Where(u => u.Team == TeamSide.Player)
            .ToList();

        var playerUnits = playerReportsInOrder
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

            var totalGuardBreaksCaused = playerUnits.Sum(u => u.GuardBreaksCaused);
            foreach (var slot in playerSlots)
            {
                if (!string.IsNullOrEmpty(slot.PassiveRuleId) &&
                    !triggeredSkillIds.Contains(slot.PassiveRuleId) &&
                    reportedZero.Add(slot.PassiveRuleId) &&
                    TryGetPassive(catalog, slot.PassiveRuleId, out var pas))
                {
                    var reason = DiagnoseZeroTriggerPassive(pas, slot, playerSlots, catalog, totalGuardBreaksCaused, playerReportsInOrder);
                    coaching.Add($"未觸發心法：{pas.Name}（{reason}）");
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
            if (topTaken.DamageTaken > 0 && TryGetBacklineSlot(result.UnitReports, playerSlots, topTaken, out var backSlot))
            {
                var hasFrontVanguard = playerSlots.Any(s =>
                    s.Row == 0 && s.Col == backSlot.Col && s.Role == RoleTemplate.Vanguard);
                if (hasFrontVanguard)
                {
                    coaching.Add($"後排【{topTaken.Name}】受群攻/持續傷影響較重，可切【散陣避鋒】或升級【金剛護體訣】");
                }
                else
                {
                    coaching.Add($"後排【{topTaken.Name}】承傷最高且無護衛援護，建議同列前排配【護衛】");
                }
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

    private static string DiagnoseZeroTriggerPassive(
        PassiveRuleDef pas,
        SlotAssignment slot,
        IReadOnlyList<SlotAssignment> playerSlots,
        GameCatalog catalog,
        int totalGuardBreaksCaused,
        IReadOnlyList<UnitStatsReport> playerUnits)
    {
        var enablerTags = CollectEnablerTags(catalog, playerSlots);

        if (pas.Trigger == TriggerType.OnAllyBacklineAttacked)
        {
            if (slot.Row == 1)
                return "需置於前排方可援護同列後排";
            var hasBacklineAlly = playerSlots.Any(a => a.Row == 1 && a.Col == slot.Col && !ReferenceEquals(a, slot));
            if (!hasBacklineAlly)
                return "同列無後排隊友，援護無法觸發";
        }

        if (pas.Trigger == TriggerType.OnTakingDamage && slot.Row == 1)
        {
            var hasFrontGuard = playerSlots.Any(a =>
                a.Row == 0 && a.Col == slot.Col && a.PassiveRuleId == GuardInterceptPassiveId);
            if (hasFrontGuard)
                return "受前排援護難以受擊觸發，建議換裝輸出心法或移至前排";
        }

        if (pas.Trigger == TriggerType.OnTargetGuardBroken && totalGuardBreaksCaused == 0)
        {
            return "全隊零破韌，建議搭配【破韌】武學";
        }

        switch (pas.Condition.Type)
        {
            case ConditionType.TargetBleedAtLeast:
                return !enablerTags.Contains(CombatTag.Bleed)
                    ? "全隊缺乏流血來源"
                    : $"需流血達 {pas.Condition.Threshold} 層方可觸發";
            case ConditionType.TargetPoisonAtLeast:
                return !enablerTags.Contains(CombatTag.Poison)
                    ? "全隊缺乏劇毒來源"
                    : $"需劇毒達 {pas.Condition.Threshold} 層方可觸發";
            case ConditionType.TargetIsStunned:
                return !enablerTags.Contains(CombatTag.Stun)
                    ? "全隊缺乏點穴來源"
                    : "未命中點穴狀態目標";
            case ConditionType.SelfHasShield:
                return !enablerTags.Contains(CombatTag.Shield)
                    ? "全隊缺乏護盾來源"
                    : "觸發時自身無護盾";
            case ConditionType.SelfHpBelowPercent:
            {
                var threshold = pas.Condition.Threshold;
                var wearerReports = playerSlots
                    .Where(s => s.PassiveRuleId == pas.Id)
                    .Select(s => ResolveSlotReport(playerUnits, playerSlots, s, catalog))
                    .Where(r => r is not null)
                    .Cast<UnitStatsReport>()
                    .ToList();

                if (wearerReports.Count > 0)
                {
                    var allStayedAbove = wearerReports.All(r =>
                        r.Alive && r.MaxHp > 0 && (r.RemainingHp / r.MaxHp * 100.0) >= threshold);
                    if (allStayedAbove)
                    {
                        var minEndHpPct = (int)Math.Floor(wearerReports.Min(r => r.RemainingHp / r.MaxHp * 100.0));
                        return $"攜帶者終血皆 ≥ {minEndHpPct}%，未達 {threshold}% 門檻（防線穩固，無須觸發）";
                    }

                    return $"攜帶者雖曾低於 {threshold}% 門檻，但未滿足受擊觸發時機或已退場";
                }

                return $"需自身氣血低於 {threshold}% 方可觸發";
            }
            case ConditionType.ProbabilityPercent:
                return $"機率型心法（{pas.Condition.Threshold}%/次），本戰未擲出（可提升戰長或改搭穩定心法）";
            case ConditionType.TargetIsGuardBroken:
                return totalGuardBreaksCaused == 0
                    ? "全隊零破韌，建議搭配【破韌】武學或切換【鋒矢強攻】"
                    : "破韌時機未與觸發條件重合";
            case ConditionType.SameColumnFrontlineAlive:
            {
                var frontSlots = playerSlots
                    .Where(a => a.Row == 0 && a.Col == slot.Col && !ReferenceEquals(a, slot))
                    .ToList();
                var hasLivingFront = frontSlots.Any(fs =>
                {
                    var report = ResolveSlotReport(playerUnits, playerSlots, fs, catalog);
                    return report is null || report.Alive;
                });
                return !hasLivingFront
                    ? "同列前排無人駐守或已退場"
                    : "前排駐守條件未與觸發時機重合";
            }
        }

        return "條件未達成或戰局結束過快（建議觀察敵方陣型或切換低門檻心法）";
    }

    private static UnitStatsReport? ResolveSlotReport(
        IReadOnlyList<UnitStatsReport> playerReportsInOrder,
        IReadOnlyList<SlotAssignment> playerSlots,
        SlotAssignment targetSlot,
        GameCatalog catalog)
    {
        if (playerReportsInOrder.Count == 0) return null;

        var templateName = catalog.Disciples.FirstOrDefault(d => d.Id == targetSlot.DiscipleId)?.Name;
        if (!string.IsNullOrWhiteSpace(templateName))
        {
            var byName = playerReportsInOrder.FirstOrDefault(r => string.Equals(r.Name, templateName, StringComparison.Ordinal));
            if (byName is not null) return byName;
        }

        var byId = playerReportsInOrder.FirstOrDefault(r =>
            string.Equals(r.UnitRuntimeId, targetSlot.DiscipleId, StringComparison.Ordinal));
        if (byId is not null) return byId;

        var orderedSlots = playerSlots.OrderBy(s => s.Row).ThenBy(s => s.Col).ToList();
        var idx = orderedSlots.FindIndex(s => ReferenceEquals(s, targetSlot));
        if (idx >= 0 && idx < playerReportsInOrder.Count)
        {
            return playerReportsInOrder[idx];
        }

        return null;
    }

    private static HashSet<CombatTag> CollectEnablerTags(GameCatalog catalog, IReadOnlyList<SlotAssignment> slots)
    {
        var tags = new HashSet<CombatTag>();
        foreach (var s in slots)
        {
            if (TryGetActive(catalog, s.ActiveSkillId, out var act))
            {
                foreach (var t in act.Tags) tags.Add(t);
            }
            if (TryGetInternal(catalog, s.InternalArtId, out var art))
            {
                foreach (var t in art.Tags) tags.Add(t);
            }
            if (TryGetPassive(catalog, s.PassiveRuleId, out var pas))
            {
                switch (pas.Effect.Type)
                {
                    case EffectType.ApplyBleed: tags.Add(CombatTag.Bleed); break;
                    case EffectType.ApplyPoison: tags.Add(CombatTag.Poison); break;
                    case EffectType.ApplyStun: tags.Add(CombatTag.Stun); break;
                    case EffectType.GrantShield: tags.Add(CombatTag.Shield); break;
                    case EffectType.DamageGuard: tags.Add(CombatTag.GuardBreak); break;
                }
            }
        }
        return tags;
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

    private static bool TryGetBacklineSlot(
        IReadOnlyList<UnitStatsReport> allReports,
        IReadOnlyList<SlotAssignment> playerSlots,
        UnitStatsReport targetUnit,
        out SlotAssignment backSlot)
    {
        var playerReports = allReports.Where(u => u.Team == TeamSide.Player).ToList();
        var orderedSlots = playerSlots.OrderBy(s => s.Row).ThenBy(s => s.Col).ToList();
        var idx = playerReports.FindIndex(u => u.UnitRuntimeId == targetUnit.UnitRuntimeId);
        if (idx >= 0 && idx < orderedSlots.Count && orderedSlots[idx].Row == 1)
        {
            backSlot = orderedSlots[idx];
            return true;
        }
        backSlot = null!;
        return false;
    }
}
