using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class CoreLoopPolishTests
{
    private static (CampaignEngine Engine, BattleAdapter Adapter, DiscipleProgressionService ProgSvc, GameState State, string FirstFormationId) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(conCat);
        var state = engine.CreateNewCampaign(20261226);
        return (engine, adapter, progSvc, state, battleCat.Formations[0].Id);
    }

    [Fact]
    public void BattleForecast_ShouldComputeWinRateAndReflectPowerUpgrade()
    {
        var (_, adapter, progSvc, state, formId) = CreateFixture();
        var offer = state.World.MissionOffers.First();
        var picks = state.Disciples.Take(5)
            .Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2))
            .ToList();

        var before = adapter.ForecastBattle(state, picks, formId, offer.EnemyTeam, 2026, samples: 5);
        before.SimulatedTotal.Should().Be(5);
        before.PlayerPower.Should().BeGreaterThan(0);
        before.EnemyPower.Should().BeGreaterThan(0);
        before.WinRatePercent.Should().BeInRange(0, 100);
        before.VerdictLabel.Should().NotBeNullOrWhiteSpace();

        // Upgrade player discs' realms and check power increases strictly
        foreach (var d in state.Disciples.Take(5))
        {
            d.RealmId = "realm_3";
            progSvc.TrainSkill(state, d.Id, d.Loadout.ActiveSkillId, 400);
        }

        var after = adapter.ForecastBattle(state, picks, formId, offer.EnemyTeam, 2026, samples: 5);
        after.PlayerPower.Should().BeGreaterThan(before.PlayerPower);
        after.SimulatedWins.Should().BeGreaterThanOrEqualTo(before.SimulatedWins);
    }

    [Fact]
    public void PreviewBuildSynergies_ShouldPredictAdjacencyActivationBeforeBuilding()
    {
        var (engine, _, _, state, _) = CreateFixture();

        // (1,1) is adjacent to MainHall (2,1) -> CommerceHall triggers 客似雲來
        var previewCommerce = engine.PreviewBuildSynergies(state, 1, 1, "CommerceHall");
        previewCommerce.Should().Contain(s => s.Contains("客似雲來"));

        // Occupied tile returns empty preview
        engine.PreviewBuildSynergies(state, 2, 1, "CommerceHall").Should().BeEmpty();

        // Actually build CommerceHall and confirm synergy activates
        state.Sect.Resources.Silver = 500;
        state.Sect.Resources.Ore = 30;
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();
        engine.EvaluateMountainBonuses(state).ActiveLinks.Should().Contain(l => l.SynergyId == "syn_trade_inn");
    }

    [Fact]
    public void SmartSchedule_ShouldAssignInjuredToRecuperateAndReadyToTrainSkill()
    {
        var (engine, _, progSvc, state, _) = CreateFixture();

        var injured = state.Disciples[0];
        progSvc.SetInjury(state, injured.Id, InjuryStatus.LightInjury, 1);

        var ready = state.Disciples[1];
        ready.RealmId = "realm_1";
        ready.RealmExp = 150; // >= required 100 for realm_1 -> realm_2

        var training = state.Disciples[2];
        training.RealmId = "realm_1";
        training.RealmExp = 10;

        var res = engine.ApplySmartSchedule(state);
        res.Success.Should().BeTrue();

        injured.ScheduledActivity.Should().Be(DiscipleActivity.Recuperate);
        ready.ScheduledActivity.Should().Be(DiscipleActivity.TrainSkill);
        training.ScheduledActivity.Should().Be(DiscipleActivity.TrainRealm);
        engine.CountReadyBreakthroughs(state).Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public void TwelveDecadeOpeningCurve_ShouldProgressSmoothlyWithoutSoftlock()
    {
        var (engine, _, _, state, _) = CreateFixture();
        // Verify tuned starter resources
        state.Sect.Resources.Silver.Should().Be(420);
        state.Sect.Resources.Ore.Should().Be(16);

        var preview1 = engine.PreviewNextDecadeYield(state);
        preview1.SilverGain.Should().BeGreaterThan(0);
        preview1.OreGain.Should().BeGreaterThan(0);
        preview1.HerbGain.Should().BeGreaterThan(0);

        for (var i = 0; i < 12; i++)
        {
            engine.ApplySmartSchedule(state);
            // Opportunistically build CommerceHall as soon as affordable
            if (state.Sect.Halls["CommerceHall"].Level == 0)
            {
                engine.BuildStructureOnTile(state, 1, 1, "CommerceHall");
            }
            var rep = engine.AdvanceDecade(state);
            rep.Logs.Should().NotBeEmpty();
        }

        // After 12 decades (4 months), sect must have built CommerceHall and stayed solvent
        state.Sect.Halls["CommerceHall"].Level.Should().BeGreaterThanOrEqualTo(1);
        state.Sect.Resources.Silver.Should().BeGreaterThanOrEqualTo(0);
        state.Clock.Phase.Should().NotBe(CampaignPhase.GameOver);
    }
}
