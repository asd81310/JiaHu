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
}
