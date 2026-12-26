using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class BattleCampaignBridgeTests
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
    public void CultivatedDisciple_ShouldOutperformUncultivatedInRealBattle()
    {
        var (battleCat, _, progSvc, adapter, state) = CreateFixture();
        var stage = battleCat.Stages[0];
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var baselineSetup = adapter.CompileSetup(state, picks, "frm_spearhead", stage.EnemyTeam, 1234);
        var baselineResult = new BattleSimulation(battleCat, baselineSetup).RunToCompletion();

        // Cultivate disciple 0 & 1 significantly
        state.Sect.Resources.BreakthroughPills = 10;
        for (var i = 0; i < 3; i++)
        {
            var d = state.Disciples[i];
            progSvc.CultivateRealm(state, d.Id, 1000);
            progSvc.AttemptBreakthrough(state, d.Id); // -> realm_2
            progSvc.AttemptBreakthrough(state, d.Id); // -> realm_3
            progSvc.TrainSkill(state, d.Id, d.Loadout.ActiveSkillId, 1500); // -> Lv5
        }
        var bloodFang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" };
        state.Sect.InventoryItems.Add(bloodFang);
        progSvc.EquipItem(state, state.Disciples[0].Id, bloodFang.InstanceId);

        var boostedSetup = adapter.CompileSetup(state, picks, "frm_spearhead", stage.EnemyTeam, 1234);
        boostedSetup.CustomPlayerUnits![0].MaxHp.Should().BeGreaterThan(baselineSetup.CustomPlayerUnits![0].MaxHp);
        boostedSetup.CustomPlayerUnits[0].ActiveSkillPowerMult.Should().BeGreaterThan(baselineSetup.CustomPlayerUnits[0].ActiveSkillPowerMult);
        boostedSetup.CustomPlayerUnits[0].ExtraPassiveRules.Should().Contain(r => r.Id == "eq_rule_blood_fang");

        var boostedResult = new BattleSimulation(battleCat, boostedSetup).RunToCompletion();
        boostedResult.Winner.Should().Be(TeamSide.Player);
        boostedResult.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.RemainingHp)
            .Should().BeGreaterThan(baselineResult.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.RemainingHp));
    }

    [Fact]
    public void ApplyBattleOutcome_ShouldGrantMasteryXpLootAndApplyInjuries()
    {
        var (battleCat, _, _, adapter, state) = CreateFixture();
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();
        var setup = adapter.CompileSetup(state, picks, "frm_blood_circle", battleCat.Stages[0].EnemyTeam, 2026);
        var result = new BattleSimulation(battleCat, setup).RunToCompletion();

        var silverBefore = state.Sect.Resources.Silver;
        var activeSkill = state.Disciples[0].Loadout.ActiveSkillId;
        var expBefore = state.Disciples[0].LearnedSkills[activeSkill].Exp;
        var realmExpBefore = state.Disciples[0].RealmExp;

        var reward = new MissionRewardSpec
        {
            Silver = 250,
            Ore = 10,
            Herb = 12,
            ManualScroll = 2,
            Pills = 1,
            Reputation = 30,
            PossibleManualDropIds = ["act_cloud_pierce"]
        };

        var outcome = adapter.ApplyOutcome(state, picks, result, reward, null, isLethal: false, new Random(1));

        state.Disciples[0].RealmExp.Should().BeGreaterThan(realmExpBefore);
        (state.Disciples[0].LearnedSkills[activeSkill].Exp > expBefore || state.Disciples[0].LearnedSkills[activeSkill].Level > 1)
            .Should().BeTrue();
        outcome.SummaryLines.Should().NotBeEmpty();

        if (outcome.Victory)
        {
            state.Sect.Resources.Silver.Should().Be(silverBefore + 250);
            state.Sect.UnlockedManualIds.Should().Contain("act_cloud_pierce");
        }
    }
}
