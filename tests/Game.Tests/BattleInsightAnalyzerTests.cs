using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class BattleInsightAnalyzerTests
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, DiscipleProgressionService ProgSvc, BattleAdapter Adapter, GameState State) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var state = progSvc.CreateStarterGameState();
        return (battleCat, progCat, progSvc, adapter, state);
    }

    [Fact]
    public void AnalyzePrep_ShouldWarnWhenFormationHasZeroSynergyMatches()
    {
        var catalog = TestCatalogFixture.Load();
        var enemyFormation = catalog.GetFormation("frm_tortoise");

        var zeroMatchFormation = new FormationDef
        {
            Id = "frm_test_poison_only",
            Name = "絕毒迷陣",
            Tags = [CombatTag.Poison]
        };

        var guardSlot = new SlotAssignment
        {
            DiscipleId = catalog.Disciples[0].Id,
            Row = 0,
            Col = 0,
            Role = RoleTemplate.Vanguard,
            ActiveSkillId = catalog.ActiveSkills.First(a => !a.Tags.Contains(CombatTag.Poison)).Id,
            InternalArtId = catalog.InternalArts.First(a => !a.Tags.Contains(CombatTag.Poison)).Id,
            PassiveRuleId = "pas_guard_counter"
        };

        var insight = BattleInsightAnalyzer.AnalyzePrep(
            catalog,
            zeroMatchFormation,
            [guardSlot],
            enemyFormation,
            enemyThreatHints: [],
            avgDurationSeconds: 12.5,
            atRiskUnitNames: []);

        insight.FormationMatchedCount.Should().Be(0);
        insight.TotalDeployed.Should().Be(1);
        insight.SynergyNotes.Should().Contain(n => n.Contains("零契合"));
    }

    [Fact]
    public void AnalyzePrep_ShouldCountMatchingFormationSynergy()
    {
        var catalog = TestCatalogFixture.Load();
        var enemyFormation = catalog.GetFormation("frm_tortoise");
        var bloodFormation = catalog.GetFormation("frm_blood_circle");
        var bloodSkill = catalog.ActiveSkills.First(a => a.Tags.Intersect(bloodFormation.Tags).Any());
        var nonMatchingSkill = catalog.ActiveSkills.First(a => !a.Tags.Intersect(bloodFormation.Tags).Any());
        var neutralInternal = catalog.InternalArts.First(a => !a.Tags.Intersect(bloodFormation.Tags).Any());
        var neutralPassive = catalog.PassiveRules.First(a => !a.Tags.Intersect(bloodFormation.Tags).Any());

        var slots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = catalog.Disciples[0].Id,
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Striker,
                ActiveSkillId = bloodSkill.Id,
                InternalArtId = neutralInternal.Id,
                PassiveRuleId = neutralPassive.Id
            },
            new()
            {
                DiscipleId = catalog.Disciples[1].Id,
                Row = 1,
                Col = 0,
                Role = RoleTemplate.Striker,
                ActiveSkillId = nonMatchingSkill.Id,
                InternalArtId = neutralInternal.Id,
                PassiveRuleId = neutralPassive.Id
            }
        };

        var insight = BattleInsightAnalyzer.AnalyzePrep(
            catalog,
            bloodFormation,
            slots,
            enemyFormation,
            enemyThreatHints: ["反擊", "群攻"],
            avgDurationSeconds: 14.0,
            atRiskUnitNames: []);

        insight.FormationMatchedCount.Should().Be(1);
        insight.SynergyNotes.Should().Contain(n => n.Contains("陣法契合 1/2 人"));
        insight.CounterTips.Should().Contain(t => t.Contains("散陣避鋒"))
            .And.Contain(t => t.Contains("反擊"));
    }

    [Fact]
    public void AnalyzePrep_ShouldDetectSameColumnGuardPairAndUnshieldedBackliner()
    {
        var catalog = TestCatalogFixture.Load();
        var formation = catalog.GetFormation("frm_tortoise");
        var anyActive = catalog.ActiveSkills[0].Id;
        var anyInternal = catalog.InternalArts[0].Id;

        var slots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = "d_front",
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Vanguard,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_guard_counter"
            },
            new()
            {
                DiscipleId = "d_back_safe",
                Row = 1,
                Col = 0,
                Role = RoleTemplate.Support,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_combo_chase"
            },
            new()
            {
                DiscipleId = "d_back_open",
                Row = 1,
                Col = 2,
                Role = RoleTemplate.Striker,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_combo_chase"
            }
        };

        var names = new Dictionary<string, string>
        {
            ["d_front"] = "沈無咎",
            ["d_back_safe"] = "蘇念慈",
            ["d_back_open"] = "柳如煙"
        };

        var insight = BattleInsightAnalyzer.AnalyzePrep(
            catalog,
            formation,
            slots,
            formation,
            enemyThreatHints: [],
            avgDurationSeconds: 18.0,
            atRiskUnitNames: [],
            unitNameOverrides: names);

        insight.SynergyNotes.Should().Contain("援護連線：沈無咎→蘇念慈");
        insight.SynergyNotes.Should().Contain("柳如煙 後排無前排援護");
    }

    [Fact]
    public void AnalyzeResult_ShouldDetectEnemyThreatZeroTriggerPassiveAndBeDeterministic()
    {
        var catalog = TestCatalogFixture.Load();
        var neverTriggeredPassive = catalog.GetPassiveRule("pas_bleed_detonate");

        var result = new BattleResult(
            Winner: TeamSide.Enemy,
            DurationSeconds: 16.4,
            Seed: 2026,
            TotalTicks: 164,
            UnitReports:
            [
                new UnitStatsReport("p0", "沈無咎", TeamSide.Player, false, 0, 700, 180, 700, 0, 0, 0, 0),
                new UnitStatsReport("e0", "鐵臂王五", TeamSide.Enemy, true, 520, 900, 560, 180, 0, 0, 1, 2)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 4, 180, 0, 0, 100),
                new SkillContributionReport("pas_thorn_counter", "玄武反震訣", "心法", TeamSide.Enemy, 6, 390, 0, 20, 69.6),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 5, 170, 0, 0, 30.4)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = catalog.Disciples[0].Id,
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Vanguard,
                ActiveSkillId = catalog.ActiveSkills[0].Id,
                InternalArtId = catalog.InternalArts[0].Id,
                PassiveRuleId = neverTriggeredPassive.Id
            }
        };

        var insight1 = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);
        var insight2 = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight1.TopEnemyThreat.Should().Contain("鐵臂王五").And.Contain("玄武反震訣");
        insight1.MvpSummary.Should().Contain("沈無咎");
        insight1.EnemyUnits.Should().ContainSingle().Which.Name.Should().Be("鐵臂王五");
        insight1.EnemySkills.Should().BeInDescendingOrder(s => s.TotalDamage);
        insight1.CoachingTips.Should().Contain(t => t.Contains($"未觸發心法：{neverTriggeredPassive.Name}"));
        insight1.Should().BeEquivalentTo(insight2);
    }

    [Fact]
    public void ForecastBattle_ShouldPopulateAverageDurationAndCounterTips()
    {
        var (battleCat, _, progSvc, adapter, state) = CreateFixture();
        var picks = BattleAdapter.BuildRoleAwarePicks(state, progSvc);
        picks.Should().NotBeEmpty();

        var enemyTeam = battleCat.Stages.First(s =>
            s.EnemyTeam.Slots.Any(slot =>
                battleCat.GetActiveSkill(slot.ActiveSkillId).IsAoE ||
                battleCat.GetPassiveRule(slot.PassiveRuleId).Tags.Contains(CombatTag.Counter))).EnemyTeam;

        var report = adapter.ForecastBattle(state, picks, "frm_spearhead", enemyTeam, baseSeed: 4096, samples: 3);

        report.AverageDurationSeconds.Should().BePositive();
        report.SynergyNotes.Should().NotBeNullOrEmpty();
        report.CounterTips.Should().NotBeNullOrEmpty();
        report.AtRiskUnitNames.Should().NotBeNull();
    }

    [Fact]
    public void GetTacticEffectSummary_ShouldReturnDistinctNonEmptySummariesForAllTactics()
    {
        var tactics = Enum.GetValues<TacticCondition>();
        var summaries = tactics.Select(BattleSimulation.GetTacticEffectSummary).ToList();

        summaries.Should().AllSatisfy(s => s.Should().NotBeNullOrWhiteSpace());
        summaries.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AnalyzeSlotWarnings_ShouldDetectPlacementAntiSynergyAndMissingTeamEnablers()
    {
        var catalog = TestCatalogFixture.Load();
        var nonPoisonNonBreakActive = catalog.ActiveSkills.First(a => !a.Tags.Contains(CombatTag.Poison) && !a.Tags.Contains(CombatTag.GuardBreak)).Id;
        var neutralInternal = catalog.InternalArts.First(a => !a.Tags.Contains(CombatTag.Poison) && !a.Tags.Contains(CombatTag.GuardBreak)).Id;

        // (a) pas_guard_counter on back row
        var backGuard = new SlotAssignment
        {
            DiscipleId = "d_back_guard",
            Row = 1,
            Col = 0,
            Role = RoleTemplate.Vanguard,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_guard_counter"
        };
        BattleInsightAnalyzer.AnalyzeSlotWarnings(catalog, backGuard, [backGuard])
            .Should().Contain(w => w.Contains("金剛護體訣無法觸發"));

        // (a) pas_guard_counter on unbacked front column
        var unbackedFrontGuard = new SlotAssignment
        {
            DiscipleId = "d_front_guard",
            Row = 0,
            Col = 1,
            Role = RoleTemplate.Vanguard,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_guard_counter"
        };
        BattleInsightAnalyzer.AnalyzeSlotWarnings(catalog, unbackedFrontGuard, [unbackedFrontGuard])
            .Should().Contain(w => w.Contains("金剛護體訣無法觸發"));

        // (b) pas_thorn_counter on back row behind a pas_guard_counter tank
        var tank = new SlotAssignment
        {
            DiscipleId = "d_tank",
            Row = 0,
            Col = 0,
            Role = RoleTemplate.Vanguard,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_guard_counter"
        };
        var guardedReflectBack = new SlotAssignment
        {
            DiscipleId = "d_back_reflect",
            Row = 1,
            Col = 0,
            Role = RoleTemplate.Support,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_thorn_counter"
        };
        BattleInsightAnalyzer.AnalyzeSlotWarnings(catalog, guardedReflectBack, [tank, guardedReflectBack])
            .Should().Contain(w => w.Contains("受前排援護難以受擊觸發"));

        // (c) pas_venom_burst with no Poison skills on team
        var venomBurstSlot = new SlotAssignment
        {
            DiscipleId = "d_venom",
            Row = 0,
            Col = 0,
            Role = RoleTemplate.Striker,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_venom_burst"
        };
        BattleInsightAnalyzer.AnalyzeSlotWarnings(catalog, venomBurstSlot, [venomBurstSlot])
            .Should().Contain(w => w.Contains("缺乏劇毒"));

        // (d) HoldActiveUntilBroken with no GuardBreak skills on team
        var holdBrokenSlot = new SlotAssignment
        {
            DiscipleId = "d_hold",
            Row = 0,
            Col = 0,
            Role = RoleTemplate.Striker,
            Tactic = TacticCondition.HoldActiveUntilBroken,
            ActiveSkillId = nonPoisonNonBreakActive,
            InternalArtId = neutralInternal,
            PassiveRuleId = "pas_combo_chase"
        };
        BattleInsightAnalyzer.AnalyzeSlotWarnings(catalog, holdBrokenSlot, [holdBrokenSlot])
            .Should().Contain(w => w.Contains("破韌後發") && w.Contains("缺乏破韌"));
    }

    [Fact]
    public void AnalyzeResult_ShouldEmitSpecificRootCauseCoachingForGuardedBacklinerAndBleedThreshold()
    {
        var catalog = TestCatalogFixture.Load();
        var bleedActive = catalog.ActiveSkills.First(a => a.Tags.Contains(CombatTag.Bleed)).Id;
        var neutralInternal = catalog.InternalArts.First(a => !a.Tags.Contains(CombatTag.Bleed)).Id;

        var result = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 11.2,
            Seed: 99,
            TotalTicks: 112,
            UnitReports:
            [
                new UnitStatsReport("p0", "沈無咎", TeamSide.Player, true, 500, 900, 120, 300, 0, 180, 0, 0),
                new UnitStatsReport("p1", "蘇念慈", TeamSide.Player, true, 480, 620, 260, 40, 0, 0, 0, 0),
                new UnitStatsReport("e0", "敵將", TeamSide.Enemy, false, 0, 700, 200, 380, 0, 0, 0, 0)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 5, 380, 0, 0, 100),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 4, 200, 0, 0, 100)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = catalog.Disciples[0].Id,
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Vanguard,
                ActiveSkillId = bleedActive,
                InternalArtId = neutralInternal,
                PassiveRuleId = "pas_guard_counter"
            },
            new()
            {
                DiscipleId = catalog.Disciples[1].Id,
                Row = 1,
                Col = 0,
                Role = RoleTemplate.Support,
                ActiveSkillId = bleedActive,
                InternalArtId = neutralInternal,
                PassiveRuleId = "pas_thorn_counter"
            },
            new()
            {
                DiscipleId = catalog.Disciples[2].Id,
                Row = 1,
                Col = 1,
                Role = RoleTemplate.Striker,
                ActiveSkillId = bleedActive,
                InternalArtId = neutralInternal,
                PassiveRuleId = "pas_bleed_detonate"
            }
        };

        var insight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight.CoachingTips.Should().Contain(t => t.Contains("玄武反震訣") && t.Contains("受前排援護難以受擊觸發"));
        insight.CoachingTips.Should().Contain(t => t.Contains("血煞引爆訣") && t.Contains("4 層"));
        insight.CoachingTips.Should().NotContain(t => t.Contains("條件未達成或戰局過快"));
    }

    [Fact]
    public void AnalyzeResult_ShouldDiagnoseSelfHpBelowPercentWhenAllWearersStayHealthy()
    {
        var catalog = TestCatalogFixture.Load();
        var pas = catalog.GetPassiveRule("pas_basic_focus");

        var result = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 10.8,
            Seed: 101,
            TotalTicks: 108,
            UnitReports:
            [
                new UnitStatsReport("p0", "謝星河", TeamSide.Player, true, 523, 791, 220, 268, 0, 0, 0, 0),
                new UnitStatsReport("p1", "蕭景行", TeamSide.Player, true, 627, 627, 180, 0, 0, 0, 0, 0),
                new UnitStatsReport("p2", "陳子陵", TeamSide.Player, true, 687, 731, 200, 44, 0, 0, 0, 0),
                new UnitStatsReport("e0", "盜匪", TeamSide.Enemy, false, 0, 600, 120, 600, 0, 0, 0, 0)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 8, 600, 0, 0, 100),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 4, 120, 0, 0, 100)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "d_0", Row = 0, Col = 0, Role = RoleTemplate.Vanguard, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = pas.Id },
            new() { DiscipleId = "d_1", Row = 1, Col = 0, Role = RoleTemplate.Striker, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = pas.Id },
            new() { DiscipleId = "d_2", Row = 1, Col = 1, Role = RoleTemplate.Support, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = pas.Id }
        };

        var insight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight.CoachingTips.Should().Contain(t =>
            t.Contains(pas.Name) &&
            t.Contains("65%") &&
            t.Contains("66%"));
        insight.CoachingTips.Should().NotContain(t => t.Contains("條件未達成或戰局結束過快"));
    }

    [Fact]
    public void AnalyzeResult_ShouldDiagnoseProbabilityPercentWithoutGenericBoilerplate()
    {
        var catalog = TestCatalogFixture.Load();
        var pas = catalog.GetPassiveRule("pas_basic_footwork");

        var result = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 10.8,
            Seed: 202,
            TotalTicks: 108,
            UnitReports:
            [
                new UnitStatsReport("p0", "陸昭", TeamSide.Player, true, 650, 700, 320, 50, 0, 0, 0, 0),
                new UnitStatsReport("e0", "盜匪", TeamSide.Enemy, false, 0, 500, 50, 320, 0, 0, 0, 0)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 4, 320, 0, 0, 100),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 2, 50, 0, 0, 100)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "d_0", Row = 0, Col = 0, Role = RoleTemplate.Striker, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = pas.Id }
        };

        var insight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight.CoachingTips.Should().Contain(t =>
            t.Contains(pas.Name) &&
            t.Contains("22%") &&
            t.Contains("機率型心法"));
        insight.CoachingTips.Should().NotContain(t => t.Contains("條件未達成或戰局結束過快"));
    }

    [Fact]
    public void AnalyzeResult_ShouldDiagnoseTargetIsGuardBrokenWithZeroGuardBreaks()
    {
        var catalog = TestCatalogFixture.Load();
        var customPas = new PassiveRuleDef
        {
            Id = "pas_test_gb_cond",
            Name = "乘隙追命訣",
            Trigger = TriggerType.OnAnyHitDealt,
            Condition = new ConditionDef(ConditionType.TargetIsGuardBroken),
            Effect = new EffectDef(EffectType.DealDamage, Value: 40)
        };
        catalog.PassiveRules.Add(customPas);

        var result = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 12.0,
            Seed: 303,
            TotalTicks: 120,
            UnitReports:
            [
                new UnitStatsReport("p0", "林鋒", TeamSide.Player, true, 600, 700, 350, 100, 0, 0, 0, 0),
                new UnitStatsReport("e0", "敵兵", TeamSide.Enemy, false, 0, 500, 100, 350, 0, 0, 0, 0)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 5, 350, 0, 0, 100),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 3, 100, 0, 0, 100)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "d_0", Row = 0, Col = 0, Role = RoleTemplate.Striker, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = customPas.Id }
        };

        var insight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight.CoachingTips.Should().Contain(t =>
            t.Contains(customPas.Name) &&
            t.Contains("【破韌】"));
        insight.CoachingTips.Should().NotContain(t => t.Contains("條件未達成或戰局結束過快"));
    }

    [Fact]
    public void AnalyzeResult_ShouldDiagnoseSameColumnFrontlineAliveWhenNoFrontlineInColumn()
    {
        var catalog = TestCatalogFixture.Load();
        var customPas = new PassiveRuleDef
        {
            Id = "pas_test_col_front",
            Name = "倚盾催鋒訣",
            Trigger = TriggerType.OnAnyHitDealt,
            Condition = new ConditionDef(ConditionType.SameColumnFrontlineAlive),
            Effect = new EffectDef(EffectType.GainQi, Value: 10)
        };
        catalog.PassiveRules.Add(customPas);

        var result = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 12.0,
            Seed: 404,
            TotalTicks: 120,
            UnitReports:
            [
                new UnitStatsReport("p0", "蘇清", TeamSide.Player, true, 500, 620, 280, 120, 0, 0, 0, 0),
                new UnitStatsReport("e0", "敵兵", TeamSide.Enemy, false, 0, 500, 120, 280, 0, 0, 0, 0)
            ],
            SkillReports:
            [
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Player, 4, 280, 0, 0, 100),
                new SkillContributionReport("basic_attack", "普攻", "普攻", TeamSide.Enemy, 3, 120, 0, 0, 100)
            ]);

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "d_back", Row = 1, Col = 2, Role = RoleTemplate.Striker, ActiveSkillId = catalog.ActiveSkills[0].Id, InternalArtId = catalog.InternalArts[0].Id, PassiveRuleId = customPas.Id }
        };

        var insight = BattleInsightAnalyzer.AnalyzeResult(result, playerSlots, catalog);

        insight.CoachingTips.Should().Contain(t =>
            t.Contains(customPas.Name) &&
            t.Contains("同列前排無人駐守或已退場"));
        insight.CoachingTips.Should().NotContain(t => t.Contains("條件未達成或戰局結束過快"));
    }
}
