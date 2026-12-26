using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class CampaignAndWorldLoopTests
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, WorldCatalog WorldCat, DiscipleProgressionService ProgSvc, BattleAdapter Adapter, CampaignEngine Engine, GameState State) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        var state = engine.CreateNewCampaign(20261226);
        return (battleCat, progCat, worldCat, progSvc, adapter, engine, state);
    }

    [Fact]
    public void FullCampaignLoop_ShouldAdvanceDecadesUpgradeHallsHireCraftFuseAndPersistSave()
    {
        var (_, _, _, progSvc, _, engine, state) = CreateFixture();

        // Give plenty of resources to test full vertical loop
        state.Sect.Resources.Silver = 2500;
        state.Sect.Resources.Ore = 100;
        state.Sect.Resources.Herb = 60;
        state.Sect.Resources.ManualScroll = 10;

        // Upgrade MainHall (increases max disciples 5 -> 7) and CommerceHall
        engine.UpgradeHall(state, "MainHall").Success.Should().BeTrue();
        engine.GetMaxCoreDisciples(state).Should().Be(7);
        engine.UpgradeHall(state, "CommerceHall").Success.Should().BeTrue();

        // Assign merchant hall head
        var merchant = state.Disciples.Single(d => d.TraitIds.Contains("trt_merchant"));
        engine.AssignHallHead(state, "CommerceHall", merchant.Id).Success.Should().BeTrue();

        // Hire a recruit
        var recruitId = state.World.RecruitCandidates[0].CandidateId;
        engine.HireRecruit(state, recruitId).Success.Should().BeTrue();
        state.Disciples.Should().HaveCount(6);

        // Craft equipment & refine pill & unlock manual
        var invBefore = state.Sect.InventoryItems.Count;
        engine.CraftEquipment(state, "eq_iron_blade").Success.Should().BeTrue();
        state.Sect.InventoryItems.Count.Should().Be(invBefore + 1);

        var pillsBefore = state.Sect.Resources.BreakthroughPills;
        engine.RefineBreakthroughPill(state).Success.Should().BeTrue();
        state.Sect.Resources.BreakthroughPills.Should().Be(pillsBefore + 1);

        var manualsBefore = state.Sect.UnlockedManualIds.Count;
        engine.UnlockManualFromScrolls(state).Success.Should().BeTrue();
        state.Sect.UnlockedManualIds.Count.Should().Be(manualsBefore + 1);

        // Train primary active to Lv5 and secondary internal to Lv3, then fuse custom skill!
        var hero = state.Disciples[0];
        progSvc.TrainSkill(state, hero.Id, hero.Loadout.ActiveSkillId, 2000);
        progSvc.TrainSkill(state, hero.Id, hero.Loadout.InternalArtId, 500);
        var fuseRes = engine.FuseCustomSkill(state, hero.Id, hero.Loadout.ActiveSkillId, hero.Loadout.InternalArtId, "破岳混元斬");
        fuseRes.Success.Should().BeTrue();
        state.Sect.CustomActiveSkills.Should().Contain(s => s.Name == "破岳混元斬");

        // Advance 4 decades (crosses a month end!)
        engine.SetDiscipleSchedule(state, hero.Id, DiscipleActivity.TrainRealm);
        var reports = Enumerable.Range(0, 4).Select(_ => engine.AdvanceDecade(state)).ToList();
        reports.Should().Contain(r => r.WasMonthEnd);
        state.Clock.Month.Should().Be(2);
        state.Clock.Decade.Should().Be(2);

        // Save/load round-trip preserves custom skills & campaign state
        var json = GameStateSerializer.Serialize(state);
        var loaded = GameStateSerializer.Deserialize(json);
        loaded.Should().BeEquivalentTo(state);
    }

    [Fact]
    public void WorldLoop_AutoResolveBranchesAndEndgameCrisis_ShouldReachVictory()
    {
        var (_, _, _, progSvc, _, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Reputation = 150;
        engine.UpdateSectTier(state);
        state.Sect.Tier.Should().Be(SectTier.SecondRate);

        // Auto-resolve a mission
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();
        var offer = state.World.MissionOffers[0];
        var missionOutcome = engine.AutoResolveMission(state, offer.OfferId, "frm_spearhead", picks, 555);
        offer.Completed.Should().BeTrue();
        missionOutcome.SummaryLines.Should().NotBeEmpty();

        // Establish a branch and verify monthly tribute
        engine.EstablishBranch(state, "fac_qingcheng").Success.Should().BeTrue();
        state.World.Branches.Should().HaveCount(1);

        // Boost disciples high enough to clear all 3 waves of Endgame Crisis
        state.Sect.Resources.BreakthroughPills = 20;
        state.Sect.UnlockedManualIds.Add("act_cloud_pierce");
        state.Sect.UnlockedManualIds.Add("int_jiuyang_sutra");
        state.Sect.UnlockedManualIds.Add("pas_combo_chase");
        foreach (var d in state.Disciples)
        {
            progSvc.SetInjury(state, d.Id, InjuryStatus.Healthy, 0);
            progSvc.LearnSkill(state, d.Id, "act_cloud_pierce");
            progSvc.EquipSkill(state, d.Id, SkillSlotType.Active, "act_cloud_pierce");
            progSvc.LearnSkill(state, d.Id, "int_jiuyang_sutra");
            progSvc.EquipSkill(state, d.Id, SkillSlotType.Internal, "int_jiuyang_sutra");
            progSvc.LearnSkill(state, d.Id, "pas_combo_chase");
            progSvc.EquipSkill(state, d.Id, SkillSlotType.Passive, "pas_combo_chase");
            progSvc.CultivateRealm(state, d.Id, 5000);
            while (progSvc.AttemptBreakthrough(state, d.Id).Success) { }
            progSvc.TrainSkill(state, d.Id, d.Loadout.ActiveSkillId, 3000);
        }

        engine.TriggerCrisisNow(state).Success.Should().BeTrue();
        state.World.Crisis!.Active.Should().BeTrue();

        for (var wave = 1; wave <= 3; wave++)
        {
            foreach (var d in state.Disciples) progSvc.SetInjury(state, d.Id, InjuryStatus.Healthy, 0);
            var waveOutcome = engine.ResolveCrisisWaveBattle(state, "frm_spearhead", picks, null, 8000 + wave);
            waveOutcome.Victory.Should().BeTrue($"buffed squad should defeat wave {wave}");
        }

        state.World.Crisis.Resolved.Should().BeTrue();
        state.World.Crisis.Victory.Should().BeTrue();
        state.Sect.Tier.Should().Be(SectTier.AllianceLeader);
        state.Clock.Phase.Should().Be(CampaignPhase.GameOver);
    }
}
