using FluentAssertions;
using FluentAssertions.Execution;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;
using Xunit.Abstractions;

namespace Game.Tests;

public class EconomyRiskRewardTests(ITestOutputHelper output)
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        DiscipleProgressionService ProgSvc,
        CampaignEngine Engine,
        GameState State) CreateFixture()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice02_04_world.json"), battleCat, progCat);
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice12_equipment.json"));
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachEquipmentExpansion(eqCat);
        engine.AttachConstructionCatalog(conCat);
        var state = engine.CreateNewCampaign(20261228);
        return (battleCat, progCat, worldCat, progSvc, engine, state);
    }

    [Fact]
    public void ZeroSilverMonthEnd_ShouldCreateSalaryArrearsPenalizeRepAndReduceTrainingEfficiency()
    {
        var (_, _, worldCat, _, engine, state) = CreateFixture();
        var rules = worldCat.EconomyRules;

        // Baseline training preview before debt
        var hero = state.Disciples[0];
        hero.ScheduledActivity = DiscipleActivity.TrainRealm;
        var normalPreview = engine.PreviewDiscipleDecadeOutcome(state, hero).Summary;
        var normalExp = EconomyBalanceHelper.GetArrearsTrainingMultiplier(state, rules);
        normalExp.Should().Be(1.0);

        // Set up month-end with zero silver (exploit attempt)
        state.Clock.Decade = 3;
        state.Sect.Resources.Silver = 0;
        state.Sect.Resources.Reputation = 20;
        var previewIncome = engine.PreviewNextDecadeYield(state);
        var expectedSalary = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead) * rules.BaseSalaryPerDisciple;

        // Ensure decade income alone cannot cover salary for this test
        state.Sect.Halls["CommerceHall"].Level = 0;
        state.Sect.Resources.OuterDisciples = 0;
        previewIncome = engine.PreviewNextDecadeYield(state);
        previewIncome.SilverGain.Should().BeLessThan(expectedSalary);

        var repBefore = state.Sect.Resources.Reputation;
        var report = engine.AdvanceDecade(state);

        using (new AssertionScope())
        {
            state.Sect.Resources.Silver.Should().Be(0);
            state.Sect.Resources.SalaryArrears.Should().Be(expectedSalary - previewIncome.SilverGain);
            state.Sect.Resources.Reputation.Should().Be(Math.Max(0, repBefore - rules.ArrearsReputationPenaltyPerMonth));
            report.Logs.Should().Contain(l => l.Contains("欠薪警示"));
            EconomyBalanceHelper.GetArrearsTrainingMultiplier(state, rules).Should().BeApproximately(1.0 - rules.ArrearsTrainingEfficiencyPenaltyRate, 0.001);
            engine.PreviewDiscipleDecadeOutcome(state, hero).Summary.Should().NotBe(normalPreview);
        }

        // Paying arrears clears debt and restores 100% training efficiency (no softlock)
        state.Sect.Resources.Silver = 500;
        var payRes = engine.PaySalaryArrears(state);
        using (new AssertionScope())
        {
            payRes.Success.Should().BeTrue();
            state.Sect.Resources.SalaryArrears.Should().Be(0);
            EconomyBalanceHelper.GetArrearsTrainingMultiplier(state, rules).Should().Be(1.0);
        }
    }

    [Fact]
    public void PreviewNextDecadeYield_ShouldMatchActualMonthEndSettlementWithBranchesAndArrears()
    {
        var (_, _, _, _, engine, state) = CreateFixture();
        state.Sect.Tier = SectTier.SecondRate;
        state.Sect.Resources.Silver = 1200;
        state.Sect.Resources.SalaryArrears = 40;
        state.Clock.Decade = 3;

        engine.EstablishBranch(state, "fac_qingcheng").Success.Should().BeTrue();

        var preview = engine.PreviewNextDecadeYield(state);
        var silverBefore = state.Sect.Resources.Silver;
        var repBefore = state.Sect.Resources.Reputation;

        engine.AdvanceDecade(state);

        var expectedSilver = Math.Max(0, silverBefore + preview.SilverGain - preview.MonthlySalaryIfEnd) + preview.MonthlyBranchSilverIfEnd;
        var expectedRep = repBefore + preview.DutyReputationGain + preview.MonthlyBranchRepIfEnd + preview.MonthlySynergyRepIfEnd + preview.MonthlyMainHallRepIfEnd;

        using (new AssertionScope())
        {
            preview.IsMonthEndNext.Should().BeTrue();
            state.Sect.Resources.Silver.Should().Be(expectedSilver, "preview must match actual month-end silver settlement identically");
            state.Sect.Resources.Reputation.Should().Be(expectedRep, "preview must match actual month-end reputation settlement identically");
        }
    }

    [Fact]
    public void BranchEconomy_ShouldEnforceEscalatingCostRelationCapPaybackAndDiplomaticRiskReward()
    {
        var (_, _, worldCat, _, engine, state) = CreateFixture();
        var rules = worldCat.EconomyRules;

        // Unranked cannot establish branch against undefeated faction
        state.Sect.Resources.Silver = 2500;
        engine.GetMaxBranches(state).Should().Be(0);

        state.Sect.Tier = SectTier.SecondRate;
        engine.GetMaxBranches(state).Should().Be(2);

        // Hostile/neutral undefeated faction blocked (< min relation 10)
        var tang = state.World.Factions.First(f => f.Id == "fac_tang_clan");
        tang.Relation = 0;
        engine.EstablishBranch(state, "fac_tang_clan").Success.Should().BeFalse();

        // Friendly faction succeeds with escalating cost
        var cost1 = engine.GetBranchEstablishCost(state);
        cost1.Should().Be(rules.BranchBaseEstablishSilverCost);
        var qingcheng = state.World.Factions.First(f => f.Id == "fac_qingcheng");
        qingcheng.Relation = 15;
        engine.EstablishBranch(state, "fac_qingcheng").Success.Should().BeTrue();

        var br1 = state.World.Branches[0];
        var (neutralNetSilver, neutralNetRep, _) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, br1, rules);
        neutralNetSilver.Should().BePositive();
        var paybackMonths = (double)cost1 / neutralNetSilver;
        paybackMonths.Should().BeGreaterThanOrEqualTo(7.0, "branch should not pay back too quickly (risk-reward balance)");

        // Diplomatic risk/reward: hostile halves tribute, ally boosts silver by 1.25x
        qingcheng.Relation = -25;
        var (hostileSilver, hostileRep, hostileTag) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, br1, rules);
        hostileSilver.Should().BeLessThan(neutralNetSilver);
        hostileRep.Should().BeLessThan(neutralNetRep);
        hostileTag.Should().Be("交惡受阻");

        qingcheng.Relation = 80;
        var (allySilver, _, allyTag) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, br1, rules);
        allySilver.Should().BeGreaterThan(neutralNetSilver);
        allyTag.Should().Be("盟友護持");

        // Second branch costs more; third branch hits SecondRate cap of 2
        var cost2 = engine.GetBranchEstablishCost(state);
        cost2.Should().Be(cost1 + rules.BranchEscalatingSilverCostPerExisting);
        engine.EstablishBranch(state, "fac_shaolin_branch").Success.Should().BeTrue();
        var fivePeaks = state.World.Factions.First(f => f.Id == "fac_five_peaks");
        fivePeaks.Relation = 20;
        engine.EstablishBranch(state, "fac_five_peaks").Success.Should().BeFalse("SecondRate tier caps branches at 2");
    }

    [Fact]
    public void SixArchetypes_SameRealmFinalVerification_ShouldCompleteCleanlyAndStayBalanced()
    {
        var (battleCat, progCat, _, _, _, _) = CreateFixture();
        var realm = progCat.GetRealm("realm_4");
        var presets = battleCat.PlayerPresets;
        presets.Should().HaveCount(6);

        List<CustomBattleUnitSpec> BuildTeam(TeamPresetDef preset)
        {
            var spdScale = Math.Min(1.25, 1.0 + (realm.StatMultiplier - 1.0) * 0.25);
            var guardScale = Math.Min(1.5, 1.0 + (realm.StatMultiplier - 1.0) * 0.4);
            return preset.Slots.Select(slot =>
            {
                var tpl = battleCat.GetDisciple(slot.DiscipleId);
                var act = battleCat.GetActiveSkill(slot.ActiveSkillId);
                var art = battleCat.GetInternalArt(slot.InternalArtId);
                var pas = battleCat.GetPassiveRule(slot.PassiveRuleId);
                return new CustomBattleUnitSpec(
                    tpl.Id, tpl.Name, tpl.Title, slot.Row, slot.Col, slot.Role,
                    Math.Round(tpl.MaxHp * realm.StatMultiplier + art.HpBonus, 1),
                    Math.Round(tpl.Atk * realm.StatMultiplier + art.AtkBonus, 1),
                    Math.Round(tpl.Def * realm.StatMultiplier + art.DefBonus, 1),
                    Math.Round(tpl.Speed * spdScale + art.SpeedBonus, 1),
                    Math.Round(tpl.MaxGuard * guardScale, 1),
                    tpl.MaxQi, act, art, pas,
                    Tactic: slot.Tactic,
                    PowerScale: realm.StatMultiplier);
            }).ToList();
        }

        var wins = presets.ToDictionary(p => p.Id, _ => 0);
        var games = presets.ToDictionary(p => p.Id, _ => 0);
        foreach (var a in presets)
        {
            foreach (var b in presets)
            {
                if (a.Id == b.Id) continue;
                for (var s = 1; s <= 3; s++)
                {
                    var seed = DeterministicSeed.Derive(8800, $"final_r4_{a.Id}_vs_{b.Id}", s);
                    var res = new BattleSimulation(battleCat, new BattleSetup
                    {
                        Seed = seed,
                        PlayerFormationId = a.FormationId,
                        EnemyFormationId = b.FormationId,
                        CustomPlayerUnits = BuildTeam(a),
                        CustomEnemyUnits = BuildTeam(b)
                    }).RunToCompletion();

                    res.DurationSeconds.Should().BePositive().And.BeLessThan(85.0);
                    games[a.Id]++;
                    games[b.Id]++;
                    if (res.Winner == TeamSide.Player) wins[a.Id]++;
                    else wins[b.Id]++;
                }
            }
        }

        output.WriteLine("=== Six-Archetype Same-Realm Final Verification (realm_4) ===");
        using var scope = new AssertionScope();
        foreach (var p in presets)
        {
            var rate = games[p.Id] > 0 ? (double)wins[p.Id] / games[p.Id] * 100.0 : 0.0;
            output.WriteLine($"  {p.Name,-10}: {wins[p.Id],2}/{games[p.Id],2} ({rate,5:F1}%)");
            wins[p.Id].Should().BePositive($"{p.Name} should remain viable at realm_4");
            rate.Should().BeLessThan(100.0, $"{p.Name} should not dominate 100% at realm_4");
        }
    }
}
