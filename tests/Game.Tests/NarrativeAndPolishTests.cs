using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class NarrativeAndPolishTests
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, WorldCatalog WorldCat, NarrativeCatalog NarrCat, CampaignEngine Engine) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var narrCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice05_07_events.json"), battleCat, progCat, worldCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        return (battleCat, progCat, worldCat, narrCat, engine);
    }

    [Fact]
    public void NarrativeCatalog_ShouldLoadAndCrossValidate()
    {
        var (_, _, _, narrCat, _) = CreateFixture();
        narrCat.Origins.Should().HaveCount(3);
        narrCat.MapNodes.Should().HaveCount(9);
        narrCat.MapEdges.Should().HaveCount(12);
        narrCat.QiyuEvents.Should().HaveCountGreaterThanOrEqualTo(14);
    }

    [Fact]
    public void CreateCampaignWithOrigin_ShouldApplyOriginPerksAndRoundTripSave()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var hermitState = engine.CreateNewCampaignWithOrigin(narrCat, "太白劍閣", "ori_hermit", 42);

        hermitState.Sect.Name.Should().Be("太白劍閣");
        hermitState.Sect.OriginId.Should().Be("ori_hermit");
        hermitState.Sect.Halls["LibraryHall"].Level.Should().Be(2);
        hermitState.Sect.Resources.ManualScroll.Should().Be(7); // starter 3 + origin 4
        hermitState.Disciples.Should().AllSatisfy(d => d.RealmExp.Should().Be(80));

        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(hermitState));
        loaded.Should().BeEquivalentTo(hermitState);
    }

    [Fact]
    public void QiyuEvent_ShouldEnforceTraitRequirementAndApplyOutcome()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(77);

        var ev = narrCat.GetQiyuEvent("qy_wandering_master");
        state.World.PendingQiyuEventId = ev.Id;

        // Choice 1 requires trt_scholar (starter ply_2 has it)
        engine.CanSelectQiyuChoice(state, ev.Choices[1], out _).Should().BeTrue();

        // Remove trt_scholar from everyone -> should fail
        foreach (var d in state.Disciples) d.TraitIds.Remove("trt_scholar");
        engine.CanSelectQiyuChoice(state, ev.Choices[1], out var reason).Should().BeFalse();
        reason.Should().Contain("過目不忘");

        // Resolve choice 0 (pay 80 silver)
        var silverBefore = state.Sect.Resources.Silver;
        var scrollsBefore = state.Sect.Resources.ManualScroll;
        var res = engine.ResolveQiyuChoice(state, narrCat, ev.Id, 0);
        res.Success.Should().BeTrue();
        state.Sect.Resources.Silver.Should().Be(silverBefore - 80);
        state.Sect.Resources.ManualScroll.Should().Be(scrollsBefore + 2);
        state.World.PendingQiyuEventId.Should().BeNull();
        state.World.SeenQiyuEventIds.Should().Contain(ev.Id);
    }

    [Fact]
    public void BleedDot_ShouldRecordNonZeroTriggerCountInBattleResult()
    {
        var (battleCat, _, _, _, _) = CreateFixture();
        var preset = battleCat.PlayerPresets.Single(p => p.Id == "pre_bleed");
        var stage = battleCat.Stages[0];

        var result = new BattleSimulation(battleCat, new BattleSetup
        {
            Seed = 2026,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        }).RunToCompletion();

        result.SkillReports.Should().Contain(r =>
            r.Team == TeamSide.Player
            && r.SourceId == "dot_bleed"
            && r.TriggerCount > 0
            && r.TotalDamage > 0);
    }

    [Theory]
    [InlineData(-75, "死敵", "#E56B6F")]
    [InlineData(-25, "敵對", "#F5A623")]
    [InlineData(0, "冷淡", "#9AA6B8")]
    [InlineData(15, "友善", "#7CC4FA")]
    [InlineData(30, "親善", "#68D391")]
    [InlineData(60, "盟友", "#68D391")]
    public void GetFactionRelationTier_ShouldMapAllSixThresholds(int relation, string expectedLabel, string expectedColor)
    {
        var tier = CampaignEngine.GetFactionRelationTier(relation);
        tier.Label.Should().Be(expectedLabel);
        tier.ColorHex.Should().Be(expectedColor);
        tier.BenefitHint.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ExchangeManualWithFaction_AllyDiscount_ShouldRequire80SilverAt60Relation()
    {
        var (_, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(99);
        const string factionId = "fac_tang_clan";
        var fac = state.World.Factions.First(f => f.Id == factionId);
        state.Sect.Halls["LibraryHall"].Level = 1;
        fac.Relation = 60;

        CampaignEngine.GetFactionManualExchangeCost(59).Should().Be(100);
        CampaignEngine.GetFactionManualExchangeCost(60).Should().Be(80);

        // 79 silver fails
        state.Sect.Resources.Silver = 79;
        var statusFail = engine.GetFactionManualExchangeStatus(state, factionId);
        statusFail.SilverCost.Should().Be(80);
        statusFail.CanExchange.Should().BeFalse();
        engine.ExchangeManualWithFaction(state, factionId).Success.Should().BeFalse();

        // 80 silver succeeds
        state.Sect.Resources.Silver = 80;
        var statusOk = engine.GetFactionManualExchangeStatus(state, factionId);
        statusOk.SilverCost.Should().Be(80);
        statusOk.CanExchange.Should().BeTrue();
        var exRes = engine.ExchangeManualWithFaction(state, factionId);
        exRes.Success.Should().BeTrue();
        state.Sect.Resources.Silver.Should().Be(0);
    }

    [Fact]
    public void GetDiplomacySummary_ShouldAggregateCountsBranchTributeAndQiyuProgress()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(101);
        state.World.Factions.ForEach(f =>
        {
            f.Relation = 0;
            f.Defeated = false;
        });
        state.World.Factions[0].Relation = 35; // exchange-ready
        state.World.Factions[1].Relation = 65; // exchange-ready
        state.World.Factions[2].Relation = -25; // hostile
        state.World.Factions[3].Relation = -70; // defeated, should not count as hostile/exchange-ready
        state.World.Factions[3].Defeated = true;

        state.World.Branches.Clear();
        state.World.Branches.Add(new BranchState { BranchId = "br_1", FactionId = state.World.Factions[0].Id, Name = "A·分舵", MonthlySilver = 95, MonthlyReputation = 8 });
        state.World.Branches.Add(new BranchState { BranchId = "br_2", FactionId = state.World.Factions[1].Id, Name = "B·分舵", MonthlySilver = 110, MonthlyReputation = 12 });
        state.World.SeenQiyuEventIds.Clear();
        state.World.SeenQiyuEventIds.AddRange(["qy_a", "qy_b", "qy_c"]);

        var summary = engine.GetDiplomacySummary(state, narrCat.QiyuEvents.Count);
        summary.Should().BeEquivalentTo(new DiplomacySummary(
            ExchangeReadyCount: 2,
            HostileCount: 1,
            DefeatedCount: 1,
            BranchCount: 2,
            TotalBranchMonthlySilver: 205,
            TotalBranchMonthlyRep: 20,
            SeenQiyuCount: 3,
            TotalQiyuCount: narrCat.QiyuEvents.Count));
    }

    [Fact]
    public void GetNextUnownedMissionDropName_ShouldSkipOwnedAndReturnNullWhenComplete()
    {
        var (battleCat, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(123);
        var offer = new MissionOfferState
        {
            OfferId = "m_test",
            Title = "測試委託",
            Reward = new MissionRewardSpec
            {
                PossibleManualDropIds = ["act_tang_venom", "act_plague_rain"]
            }
        };

        state.Sect.UnlockedManualIds.Remove("act_tang_venom");
        state.Sect.UnlockedManualIds.Remove("act_plague_rain");
        var firstExpected = battleCat.ActiveSkills.First(s => s.Id == "act_tang_venom").Name;
        var secondExpected = battleCat.ActiveSkills.First(s => s.Id == "act_plague_rain").Name;

        engine.GetNextUnownedMissionDropName(state, offer).Should().Be(firstExpected);

        state.Sect.UnlockedManualIds.Add("act_tang_venom");
        engine.GetNextUnownedMissionDropName(state, offer).Should().Be(secondExpected);

        state.Sect.UnlockedManualIds.Add("act_plague_rain");
        engine.GetNextUnownedMissionDropName(state, offer).Should().BeNull();
    }
}
