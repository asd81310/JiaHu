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
    public void GetOriginBonusBadges_ShouldSurfaceAllNonZeroBonusesAcrossOrigins()
    {
        var (_, _, _, narrCat, _) = CreateFixture();

        var orthodox = CampaignEngine.GetOriginBonusBadges(narrCat.GetOrigin("ori_orthodox"));
        orthodox.Select(b => b.Label).Should().Contain([
            "銀兩 +150",
            "聲望 +25",
            "額外武學 ×1",
            "正道好感 +20"
        ]);

        var crimson = CampaignEngine.GetOriginBonusBadges(narrCat.GetOrigin("ori_crimson"));
        crimson.Select(b => b.Label).Should().Contain([
            "礦材 +10",
            "破境丹 +2",
            "贈神兵 ×1",
            "正道好感 -10",
            "邪派好感 +15"
        ]);

        var hermit = CampaignEngine.GetOriginBonusBadges(narrCat.GetOrigin("ori_hermit"));
        hermit.Select(b => b.Label).Should().Contain([
            "藥材 +10",
            "殘卷 +4",
            "藏經閣 Lv.2",
            "全門修為 +80",
            "正道好感 +5"
        ]);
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

    [Fact]
    public void MissionDiplomacyDeltas_FriendlySparringIncreasesAndBanditRaidDecreasesWithSummaryLine()
    {
        var (battleCat, progCat, worldCat, _, engine) = CreateFixture();
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var state = engine.CreateNewCampaign(2026);

        var qingchengTpl = worldCat.MissionTemplates.First(m => m.Id == "mis_qingcheng_sparring");
        qingchengTpl.VictoryRelationDelta.Should().Be(12);
        qingchengTpl.DefeatRelationDelta.Should().Be(4);

        var shaolinTpl = worldCat.MissionTemplates.First(m => m.Id == "mis_shaolin_trial");
        shaolinTpl.VictoryRelationDelta.Should().Be(10);
        shaolinTpl.DefeatRelationDelta.Should().Be(2);

        var fivePeaksTpl = worldCat.MissionTemplates.First(m => m.Id == "mis_five_peaks_tourney");
        fivePeaksTpl.VictoryRelationDelta.Should().Be(14);
        fivePeaksTpl.DefeatRelationDelta.Should().Be(4);

        var banditTpl = worldCat.MissionTemplates.First(m => m.Id == "mis_bandit_patrol");
        banditTpl.VictoryRelationDelta.Should().Be(-15);
        banditTpl.DefeatRelationDelta.Should().Be(-5);

        // Verify RefreshMissionOffers copies relation deltas
        state.Sect.Resources.Reputation = 100;
        engine.RefreshMissionOffers(state, new Random(1));
        foreach (var offer in state.World.MissionOffers)
        {
            var tpl = worldCat.MissionTemplates.First(m => m.Id == offer.TemplateId);
            offer.VictoryRelationDelta.Should().Be(tpl.VictoryRelationDelta);
            offer.DefeatRelationDelta.Should().Be(tpl.DefeatRelationDelta);
        }

        // Friendly sparring victory: +12 crosses from 友善 (20) -> 親善 (32)
        var qcFac = state.World.Factions.First(f => f.Id == "fac_qingcheng");
        qcFac.Relation = 20;
        var dummyWin = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 5.0,
            TotalTicks: 50,
            Seed: 1,
            UnitReports: [],
            SkillReports: []);
        var qcOutcome = adapter.ApplyOutcome(
            state, [], dummyWin, qingchengTpl.Reward, qingchengTpl.FactionId,
            qingchengTpl.IsLethal, new Random(1),
            qingchengTpl.VictoryRelationDelta, qingchengTpl.DefeatRelationDelta);
        qcFac.Relation.Should().Be(32);
        qcOutcome.SummaryLines.Should().Contain(l =>
            l.Contains("外交變動") && l.Contains("青城劍派") && l.Contains("+12") && l.Contains("友善 → 親善"));

        // Hostile raid victory: -15
        var bFac = state.World.Factions.First(f => f.Id == "fac_iron_bandits");
        bFac.Relation = -25;
        var bOutcome = adapter.ApplyOutcome(
            state, [], dummyWin, banditTpl.Reward, banditTpl.FactionId,
            banditTpl.IsLethal, new Random(1),
            banditTpl.VictoryRelationDelta, banditTpl.DefeatRelationDelta);
        bFac.Relation.Should().Be(-40);
        bOutcome.SummaryLines.Should().Contain(l =>
            l.Contains("外交變動") && l.Contains("鐵衣山寨") && l.Contains("-15") && l.Contains("-25 → -40"));
    }

    [Fact]
    public void QiyuChoice_ShouldEnforceHerbOreAndSilverCosts()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(303);

        var tangEv = narrCat.GetQiyuEvent("qy_tang_courier");
        var plagueEv = narrCat.GetQiyuEvent("qy_plague_village");

        state.Sect.Resources.Herb = 5;
        engine.CanSelectQiyuChoice(state, tangEv.Choices[0], out var tangReason).Should().BeFalse();
        tangReason.Should().Be("藥材不足（需 6，目前 5）");

        state.Sect.Resources.Herb = 6;
        engine.CanSelectQiyuChoice(state, tangEv.Choices[0], out _).Should().BeTrue();
        engine.CanSelectQiyuChoice(state, plagueEv.Choices[0], out var plagueReason).Should().BeFalse();
        plagueReason.Should().Be("藥材不足（需 12，目前 6）");

        state.Sect.Resources.Herb = 12;
        engine.CanSelectQiyuChoice(state, plagueEv.Choices[0], out _).Should().BeTrue();

        // Implicit negative delta check even when requirement is empty
        var syntheticOreChoice = new QiyuChoiceDef
        {
            Label = "鍛材支援",
            Requirement = new QiyuChoiceRequirementDef(),
            Outcome = new QiyuChoiceOutcomeDef { OreDelta = -10 }
        };
        state.Sect.Resources.Ore = 4;
        engine.CanSelectQiyuChoice(state, syntheticOreChoice, out var oreReason).Should().BeFalse();
        oreReason.Should().Be("礦材不足（需 10，目前 4）");
    }

    [Fact]
    public void GetFactionMissionHint_ShouldReportActiveLockedOrMonthlyRefresh()
    {
        var (_, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(404);
        state.Sect.Resources.Reputation = 0;
        state.World.MissionOffers.Clear();

        // Locked by reputation
        var lockedHint = engine.GetFactionMissionHint(state, "fac_shaolin_branch");
        lockedHint.Should().Be("聲望達 40 可解鎖委託《嵩山別院 · 羅漢金鐘陣試煉》");

        // Monthly refresh when reputation meets threshold but no active offer
        state.Sect.Resources.Reputation = 50;
        engine.GetFactionMissionHint(state, "fac_shaolin_branch").Should().Be("目前無待辦委託（月初刷新）");

        // Active uncompleted offer
        state.World.MissionOffers.Add(new MissionOfferState
        {
            OfferId = "off_sc",
            TemplateId = "mis_shaolin_trial",
            Title = "嵩山別院 · 羅漢金鐘陣試煉",
            FactionId = "fac_shaolin_branch",
            Completed = false
        });
        engine.GetFactionMissionHint(state, "fac_shaolin_branch").Should().Be("目前有委託：嵩山別院 · 羅漢金鐘陣試煉");
    }

    [Fact]
    public void CrimsonAlliance_ShouldBlockGiftExchangeBranchAndHaveEmptyManualPool()
    {
        var (_, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(505);
        var crimson = state.World.Factions.First(f => f.Id == CampaignEngine.CrimsonAllianceFactionId);

        engine.GetFactionManualPool(CampaignEngine.CrimsonAllianceFactionId).Should().BeEmpty();
        engine.GetFactionManualPool("fac_unknown_nonexistent").Should().BeEmpty();

        state.Sect.Resources.Silver = 1000;
        state.Sect.Tier = SectTier.FirstRate;
        state.Sect.Halls["LibraryHall"].Level = 1;
        crimson.Relation = 60;

        engine.CanGiftFaction(state, CampaignEngine.CrimsonAllianceFactionId, out var giftReason).Should().BeFalse();
        giftReason.Should().Contain("武林公敵");
        engine.GiftFaction(state, CampaignEngine.CrimsonAllianceFactionId).Success.Should().BeFalse();

        var exStatus = engine.GetFactionManualExchangeStatus(state, CampaignEngine.CrimsonAllianceFactionId);
        exStatus.CanExchange.Should().BeFalse();
        exStatus.DisabledReason.Should().Contain("魔道魁首");
        engine.ExchangeManualWithFaction(state, CampaignEngine.CrimsonAllianceFactionId).Success.Should().BeFalse();

        var brRes = engine.EstablishBranch(state, CampaignEngine.CrimsonAllianceFactionId);
        brRes.Success.Should().BeFalse();
        brRes.Message.Should().Contain("未平定前無法設立分舵");
    }

    [Fact]
    public void FormatMissionRewardSummary_ShouldIncludeOreAndHerbAndOmitZeros()
    {
        var (_, _, worldCat, _, _) = CreateFixture();
        var bandit = worldCat.MissionTemplates.First(m => m.Id == "mis_bandit_patrol");
        var summary = CampaignEngine.FormatMissionRewardSummary(bandit.Reward);

        summary.Should().Be("160銀 / 8礦 / 6藥 / 1殘卷 / 18聲望");
        summary.Should().NotContain("0丹");
        CampaignEngine.FormatMissionRewardSummary(new MissionRewardSpec()).Should().Be("無額外資源");
    }

    [Fact]
    public void AdvanceDecade_MonthEnd_ShouldAdvanceLivingWorldPowerAndLogRumors()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(606);
        var crimson = state.World.Factions.First(f => f.Id == CampaignEngine.CrimsonAllianceFactionId);
        var initialCrimsonPower = crimson.Power;

        DecadeResolutionReport? monthEndReport = null;
        for (var i = 0; i < 3; i++)
        {
            monthEndReport = engine.AdvanceDecade(state, narrCat);
        }

        monthEndReport.Should().NotBeNull();
        monthEndReport!.WasMonthEnd.Should().BeTrue();
        crimson.Power.Should().BeGreaterThan(initialCrimsonPower);
        monthEndReport.Logs.Should().Contain(l => l.Contains("【江湖傳聞】"));
        state.World.ChronicleLog.Should().Contain(l => l.Contains("【江湖傳聞】"));

        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
        loaded.Should().BeEquivalentTo(state);
    }

    [Fact]
    public void ExploreQiyuThisDecade_ShouldLimitToOncePerDecadeAndResetOnAdvanceDecade()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(707);

        engine.CanExploreQiyuThisDecade(state, out var initReason).Should().BeTrue();
        initReason.Should().BeNull();

        var first = engine.ExploreQiyuThisDecade(state, narrCat, new Random(1));
        first.Should().NotBeNull();
        state.World.ExploredThisDecade.Should().BeTrue();
        state.World.PendingQiyuEventId.Should().Be(first!.Id);

        // Reopening while pending returns the exact same event without rerolling
        engine.CanExploreQiyuThisDecade(state, out _).Should().BeTrue();
        var reopened = engine.ExploreQiyuThisDecade(state, narrCat, new Random(9999));
        reopened.Should().NotBeNull();
        reopened!.Id.Should().Be(first.Id);

        // Simulate resolving the pending event in the same decade
        state.World.PendingQiyuEventId = null;
        engine.CanExploreQiyuThisDecade(state, out var disabledReason).Should().BeFalse();
        disabledReason.Should().Be("本旬已探訪過江湖，請推進至下旬後再行出發。");
        engine.ExploreQiyuThisDecade(state, narrCat, new Random(2)).Should().BeNull();

        // Advance to next decade -> ExploredThisDecade resets and exploration works again
        engine.AdvanceDecade(state, null);
        state.World.ExploredThisDecade.Should().BeFalse();
        engine.CanExploreQiyuThisDecade(state, out var nextReason).Should().BeTrue();
        nextReason.Should().BeNull();

        var nextEv = engine.ExploreQiyuThisDecade(state, narrCat, new Random(3));
        nextEv.Should().NotBeNull();
        state.World.ExploredThisDecade.Should().BeTrue();
    }

    [Fact]
    public void ExploreQiyuThisDecade_NaturalDecadeQiyuShouldNotConsumeNextDecadeExploration()
    {
        var (_, _, _, narrCat, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(808);
        state.World.ExploredThisDecade = true;

        var triggeredNatural = false;
        for (var i = 0; i < 20; i++)
        {
            state.World.PendingQiyuEventId = null;
            engine.AdvanceDecade(state, narrCat);
            if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
            {
                triggeredNatural = true;
                break;
            }
        }

        triggeredNatural.Should().BeTrue("AdvanceDecade has a 60% natural Qiyu chance and should trigger within 20 decades");
        state.World.ExploredThisDecade.Should().BeFalse();
    }
}
