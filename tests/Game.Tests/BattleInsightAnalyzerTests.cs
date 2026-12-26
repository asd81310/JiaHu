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
}
