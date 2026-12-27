using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class SectConstructionTests
{
    private static (CampaignEngine Engine, ConstructionCatalog ConCat, GameState State) CreateFixture()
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
        return (engine, conCat, state);
    }

    [Fact]
    public void StarterMountainGrid_ShouldBeTrueBlankSlateWithMainAndTrainingOnly()
    {
        var (_, _, state) = CreateFixture();

        state.Sect.MountainGrid.Tiles.Should().HaveCount(24);
        state.Sect.Halls["MainHall"].Level.Should().Be(1);
        state.Sect.Halls["TrainingHall"].Level.Should().Be(1);
        state.Sect.Halls["LibraryHall"].Level.Should().Be(0);
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Halls["CommerceHall"].Level.Should().Be(0);
        state.Sect.Halls["InfirmaryHall"].Level.Should().Be(0);
    }

    [Fact]
    public void ConstructionLifecycle_ClearBuildUpgradeDemolish_ShouldEnforceGatingAndRefunds()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 60;

        // Gated while unbuilt
        engine.CraftEquipment(state, "eq_iron_blade").Success.Should().BeFalse();
        engine.UnlockManualFromScrolls(state).Success.Should().BeFalse();
        engine.RefineBreakthroughPill(state).Success.Should().BeFalse();

        // Clear boulders at (0,0) -> +4 ore
        var oreBefore = state.Sect.Resources.Ore;
        engine.ClearMountainBoulders(state, 0, 0).Success.Should().BeTrue();
        state.Sect.Resources.Ore.Should().Be(oreBefore + 4);
        state.Sect.MountainGrid.GetTile(0, 0)!.Cleared.Should().BeTrue();

        // Build WorkshopHall at (1,0) -> unlocks crafting
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(1);
        engine.CraftEquipment(state, "eq_iron_blade").Success.Should().BeTrue();

        // Upgrade WorkshopHall via tile or hall helper
        engine.UpgradeHall(state, "WorkshopHall").Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(2);

        // MainHall cannot be demolished
        engine.DemolishTileBuilding(state, 2, 1).Success.Should().BeFalse();

        // Demolish WorkshopHall refunds 50% and resets Level to 0
        var silverBeforeDemo = state.Sect.Resources.Silver;
        engine.DemolishTileBuilding(state, 1, 0).Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Resources.Silver.Should().BeGreaterThan(silverBeforeDemo);
    }

    [Fact]
    public void AdjacencySynergies_ShouldActivateAndBoostDecadeYields()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 60;

        // (3,2) is adjacent to TrainingHall (3,1) and BambooGrove (2,2) -> build LibraryHall at (2,2)
        engine.BuildStructureOnTile(state, 2, 2, "LibraryHall").Success.Should().BeTrue();
        // (1,1) is adjacent to MainHall (2,1) -> build CommerceHall at (1,1) -> triggers 客似雲來
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();
        // (1,0) is OreVein -> build WorkshopHall at (1,0)
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        // (0,1) is OreVein adjacent to WorkshopHall (1,0)? No diagonal. Build MineShaft at (2,0) adjacent to (1,0)!
        engine.BuildStructureOnTile(state, 2, 0, "MineShaft").Success.Should().BeTrue();
        // (0,2) adjacent to SpiritSpring (1,2) -> build InfirmaryHall
        engine.BuildStructureOnTile(state, 0, 2, "InfirmaryHall").Success.Should().BeTrue();

        var bonus = engine.EvaluateMountainBonuses(state);
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_trade_inn");
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_forge_vein");
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_herb_life");
        bonus.SilverPercentBonus.Should().BeGreaterThan(0);
        bonus.FlatOrePerDecade.Should().BeGreaterThan(0);
        bonus.FlatHerbPerDecade.Should().BeGreaterThan(0);
    }

    [Fact]
    public void MountainGrid_JsonRoundTrip_ShouldPreserveFullLayout()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 1000;
        state.Sect.Resources.Ore = 40;
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();

        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
        loaded.Sect.MountainGrid.Should().BeEquivalentTo(state.Sect.MountainGrid);
    }

    [Fact]
    public void AssignHallHead_ShouldRejectUnbuiltHall()
    {
        var (engine, _, state) = CreateFixture();
        var disc = state.Disciples.First();

        // WorkshopHall starts unbuilt (Level == 0)
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        var res = engine.AssignHallHead(state, "WorkshopHall", disc.Id);

        res.Success.Should().BeFalse();
        res.Message.Should().Contain("山門建設");
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().BeNull();
        disc.AssignedHallId.Should().BeNull();
    }

    [Fact]
    public void DemolishTileBuilding_ShouldClearCoreHallHeadAssignment()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 40;
        var disc = state.Disciples.First();

        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        engine.AssignHallHead(state, "WorkshopHall", disc.Id).Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().Be(disc.Id);
        disc.AssignedHallId.Should().Be("WorkshopHall");

        engine.DemolishTileBuilding(state, 1, 0).Success.Should().BeTrue();

        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().BeNull();
        disc.AssignedHallId.Should().BeNull();
    }

    [Fact]
    public void GetBuildingUpgradeEffectPreview_ShouldMatchCoreAndAuxiliaryFormulas()
    {
        var (engine, _, _) = CreateFixture();

        engine.GetBuildingUpgradeEffectPreview("MainHall", 1, 2).Should().Be("核心弟子編制 5→7");
        engine.GetBuildingUpgradeEffectPreview("TrainingHall", 1, 2).Should().Be("基礎修為/演練 55→83/旬");
        engine.GetBuildingUpgradeEffectPreview("LibraryHall", 1, 2).Should().Be("演練熟練加成 +0%→+15%");
        engine.GetBuildingUpgradeEffectPreview("CommerceHall", 1, 2).Should().Be("基礎產銀 75→120/旬");
        engine.GetBuildingUpgradeEffectPreview("WorkshopHall", 1, 2).Should().Be("基礎產礦 5→8/旬、解鎖雙詞條與傳世神兵鍛造");
        engine.GetBuildingUpgradeEffectPreview("WorkshopHall", 2, 3).Should().Be("基礎產礦 8→11/旬");
        engine.GetBuildingUpgradeEffectPreview("InfirmaryHall", 1, 2).Should().Be("基礎產藥 5→8/旬、全門療傷速度 +1旬/旬");
        engine.GetBuildingUpgradeEffectPreview("InfirmaryHall", 2, 3).Should().Be("基礎產藥 8→11/旬");

        engine.GetBuildingUpgradeEffectPreview("Dormitory", 1, 2).Should().Contain("弟子編制 +1→+2");
        engine.GetBuildingUpgradeEffectPreview("SpiritStele", 1, 2).Should().Contain("修為加成");
    }

    [Fact]
    public void HallDuty_GeneratesResourcesAndMatchesPreview()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 50;
        state.Clock.Decade = 1; // avoid month-end salary noise

        // Unassigned disciple on HallDuty
        var unassigned = state.Disciples[0];
        var basePreview = engine.PreviewNextDecadeYield(state);
        engine.SetDiscipleSchedule(state, unassigned.Id, DiscipleActivity.HallDuty).Success.Should().BeTrue();
        var unassignedContrib = engine.ComputeHallDutyContribution(state, unassigned);
        unassignedContrib.SilverGain.Should().BeGreaterThan(0);

        var dutyPreview = engine.PreviewNextDecadeYield(state);
        dutyPreview.SilverGain.Should().Be(basePreview.SilverGain + unassignedContrib.SilverGain);
        dutyPreview.OreGain.Should().Be(basePreview.OreGain + unassignedContrib.OreGain);

        var silverBefore = state.Sect.Resources.Silver;
        var oreBefore = state.Sect.Resources.Ore;
        var repBefore = state.Sect.Resources.Reputation;
        var report = engine.AdvanceDecade(state);

        report.SilverGained.Should().Be(dutyPreview.SilverGain);
        report.OreGained.Should().Be(dutyPreview.OreGain);
        state.Sect.Resources.Silver.Should().Be(silverBefore + dutyPreview.SilverGain);
        state.Sect.Resources.Ore.Should().Be(oreBefore + dutyPreview.OreGain);
        report.Logs.Should().Contain(l => l.Contains("堂口值守"));

        // Hall head on duty (MainHall -> reputation)
        var head = state.Disciples[1];
        engine.AssignHallHead(state, "MainHall", head.Id).Success.Should().BeTrue();
        engine.SetDiscipleSchedule(state, head.Id, DiscipleActivity.HallDuty).Success.Should().BeTrue();
        var headContrib = engine.ComputeHallDutyContribution(state, head);
        headContrib.ReputationGain.Should().BeGreaterThan(0);

        var previewWithHead = engine.PreviewNextDecadeYield(state);
        previewWithHead.DutyReputationGain.Should().Be(headContrib.ReputationGain);
        repBefore = state.Sect.Resources.Reputation;
        engine.AdvanceDecade(state);
        state.Sect.Resources.Reputation.Should().Be(repBefore + headContrib.ReputationGain);
    }

    [Fact]
    public void AllCoreHallHeads_ApplyAdvertisedEffects()
    {
        // 1. LibraryHall head boosts TrainSkill exp
        var (engine1, _, stateNoLibHead) = CreateFixture();
        stateNoLibHead.Sect.Resources.Silver = 2000;
        stateNoLibHead.Sect.Resources.Ore = 50;
        engine1.BuildStructureOnTile(stateNoLibHead, 2, 2, "LibraryHall").Success.Should().BeTrue();
        var trainee1 = stateNoLibHead.Disciples[0];
        var skillId1 = trainee1.Loadout.ActiveSkillId;
        engine1.SetDiscipleSchedule(stateNoLibHead, trainee1.Id, DiscipleActivity.TrainSkill, skillId1);
        var expBefore1 = trainee1.LearnedSkills[skillId1].Exp;
        var lvBefore1 = trainee1.LearnedSkills[skillId1].Level;
        var previewNoHead = engine1.PreviewDiscipleDecadeOutcome(stateNoLibHead, trainee1);
        engine1.AdvanceDecade(stateNoLibHead);
        var gainedNoHead = (trainee1.LearnedSkills[skillId1].Level - lvBefore1) * 100 + (trainee1.LearnedSkills[skillId1].Exp - expBefore1);

        var (engine2, _, stateWithLibHead) = CreateFixture();
        stateWithLibHead.Sect.Resources.Silver = 2000;
        stateWithLibHead.Sect.Resources.Ore = 50;
        engine2.BuildStructureOnTile(stateWithLibHead, 2, 2, "LibraryHall").Success.Should().BeTrue();
        engine2.AssignHallHead(stateWithLibHead, "LibraryHall", stateWithLibHead.Disciples[1].Id).Success.Should().BeTrue();
        var trainee2 = stateWithLibHead.Disciples[0];
        var skillId2 = trainee2.Loadout.ActiveSkillId;
        engine2.SetDiscipleSchedule(stateWithLibHead, trainee2.Id, DiscipleActivity.TrainSkill, skillId2);
        var expBefore2 = trainee2.LearnedSkills[skillId2].Exp;
        var lvBefore2 = trainee2.LearnedSkills[skillId2].Level;
        var previewWithHead = engine2.PreviewDiscipleDecadeOutcome(stateWithLibHead, trainee2);
        engine2.AdvanceDecade(stateWithLibHead);
        var gainedWithHead = (trainee2.LearnedSkills[skillId2].Level - lvBefore2) * 100 + (trainee2.LearnedSkills[skillId2].Exp - expBefore2);

        gainedWithHead.Should().BeGreaterThan(gainedNoHead);
        previewWithHead.Summary.Should().NotBe(previewNoHead.Summary);
        engine2.GetHallHeadEffectSummary(stateWithLibHead, "LibraryHall").Should().Contain("演練熟練倍率");

        // 2. InfirmaryHall head boosts decade Herb gain
        var (engine3, _, stateInf) = CreateFixture();
        stateInf.Sect.Resources.Silver = 2000;
        stateInf.Sect.Resources.Ore = 50;
        engine3.BuildStructureOnTile(stateInf, 0, 2, "InfirmaryHall").Success.Should().BeTrue();
        var herbNoHead = engine3.PreviewNextDecadeYield(stateInf).HerbGain;
        engine3.AssignHallHead(stateInf, "InfirmaryHall", stateInf.Disciples[0].Id).Success.Should().BeTrue();
        var herbWithHead = engine3.PreviewNextDecadeYield(stateInf).HerbGain;
        herbWithHead.Should().BeGreaterThan(herbNoHead);
        engine3.GetHallHeadEffectSummary(stateInf, "InfirmaryHall").Should().Contain("藥材產出倍率");

        // 3. MainHall head grants monthly reputation bonus on month-end (Decade == 3)
        var (engine4, _, stateMain) = CreateFixture();
        stateMain.Clock.Decade = 3;
        engine4.AssignHallHead(stateMain, "MainHall", stateMain.Disciples[0].Id).Success.Should().BeTrue();
        var previewMain = engine4.PreviewNextDecadeYield(stateMain);
        previewMain.MonthlyMainHallRepIfEnd.Should().BeGreaterThan(0);
        var repBefore = stateMain.Sect.Resources.Reputation;
        var reportMain = engine4.AdvanceDecade(stateMain);
        stateMain.Sect.Resources.Reputation.Should().Be(repBefore + previewMain.MonthlyMainHallRepIfEnd + previewMain.MonthlySynergyRepIfEnd);
        reportMain.Logs.Should().Contain(l => l.Contains("議事殿堂主"));
        engine4.GetHallHeadEffectSummary(stateMain, "MainHall").Should().Contain("月結聲望");
    }

    [Fact]
    public void SetDiscipleSchedule_TrainSkill_RespectsExplicitSkillId()
    {
        var (engine, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        var internalId = disc.Loadout.InternalArtId;
        var activeId = disc.Loadout.ActiveSkillId;
        internalId.Should().NotBe(activeId);

        engine.SetDiscipleSchedule(state, disc.Id, DiscipleActivity.TrainSkill, internalId).Success.Should().BeTrue();
        disc.ScheduledSkillId.Should().Be(internalId);

        var intExpBefore = disc.LearnedSkills[internalId].Exp;
        var intLvBefore = disc.LearnedSkills[internalId].Level;
        var actExpBefore = disc.LearnedSkills[activeId].Exp;
        var actLvBefore = disc.LearnedSkills[activeId].Level;

        engine.AdvanceDecade(state);

        var intProgressed = disc.LearnedSkills[internalId].Level > intLvBefore || disc.LearnedSkills[internalId].Exp > intExpBefore;
        var actProgressed = disc.LearnedSkills[activeId].Level > actLvBefore || disc.LearnedSkills[activeId].Exp > actExpBefore;
        intProgressed.Should().BeTrue();
        actProgressed.Should().BeFalse();
    }

    [Fact]
    public void PreviewDiscipleDecadeOutcome_FlagsHealthyRecuperateAndMaxedSkill()
    {
        var (engine, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        disc.InjuryStatus = InjuryStatus.Healthy;

        engine.SetDiscipleSchedule(state, disc.Id, DiscipleActivity.Recuperate);
        var recPreview = engine.PreviewDiscipleDecadeOutcome(state, disc);
        recPreview.IsWarning.Should().BeTrue();
        recPreview.Summary.Should().Contain("無傷勢");

        var skillId = disc.Loadout.ActiveSkillId;
        disc.LearnedSkills[skillId].Level = 5;
        engine.SetDiscipleSchedule(state, disc.Id, DiscipleActivity.TrainSkill, skillId);
        var skillPreview = engine.PreviewDiscipleDecadeOutcome(state, disc);
        skillPreview.IsWarning.Should().BeTrue();
        skillPreview.Summary.Should().Contain("已滿層");

        engine.SetDiscipleSchedule(state, disc.Id, DiscipleActivity.HallDuty);
        var dutyPreview = engine.PreviewDiscipleDecadeOutcome(state, disc);
        dutyPreview.IsWarning.Should().BeFalse();
        dutyPreview.Summary.Should().Contain("值守產出");
    }

    [Fact]
    public void PreviewDiscipleDecadeOutcome_TrainRealm_MatchesAdvanceDecadeActualGainIncludingPotentialAndTraits()
    {
        var (engine, _, state) = CreateFixture();
        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        alive.Should().HaveCountGreaterThanOrEqualTo(3);

        // Give distinct potentials so flat previews cannot accidentally pass
        double[] potentials = [0.95, 1.12, 1.25, 1.38, 1.05];
        var previewByDisc = new Dictionary<string, int>();
        var expBeforeByDisc = new Dictionary<string, int>();

        for (var i = 0; i < alive.Count; i++)
        {
            var d = alive[i];
            d.Potential = potentials[i % potentials.Length];
            engine.SetDiscipleSchedule(state, d.Id, DiscipleActivity.TrainRealm).Success.Should().BeTrue();
            var preview = engine.PreviewDiscipleDecadeOutcome(state, d);
            preview.IsWarning.Should().BeFalse();

            var match = System.Text.RegularExpressions.Regex.Match(preview.Summary, @"\+(\d+)/旬");
            match.Success.Should().BeTrue($"preview '{preview.Summary}' should contain +N/旬");
            previewByDisc[d.Id] = int.Parse(match.Groups[1].Value);
            expBeforeByDisc[d.Id] = d.RealmExp;
        }

        // Confirm previews genuinely differentiate across potentials
        previewByDisc.Values.Distinct().Count().Should().BeGreaterThan(1);

        engine.AdvanceDecade(state);

        foreach (var d in alive)
        {
            var actualDelta = d.RealmExp - expBeforeByDisc[d.Id];
            actualDelta.Should().Be(previewByDisc[d.Id],
                $"disciple {d.Name} (Potential {d.Potential:F2}) previewed +{previewByDisc[d.Id]} but gained +{actualDelta}");
        }
    }

    [Fact]
    public void PreviewDiscipleDecadeOutcome_TrainSkill_MatchesAdvanceDecadeActualGainIncludingPotentialAndTraits()
    {
        var (engine, _, state) = CreateFixture();
        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        alive.Should().HaveCountGreaterThanOrEqualTo(3);

        double[] potentials = [0.92, 1.15, 1.28, 1.07, 1.33];
        var previewByDisc = new Dictionary<string, int>();
        var skillByDisc = new Dictionary<string, string>();
        var expBeforeByDisc = new Dictionary<string, int>();

        for (var i = 0; i < alive.Count; i++)
        {
            var d = alive[i];
            d.Potential = potentials[i % potentials.Length];
            var skillId = d.Loadout.ActiveSkillId;
            d.LearnedSkills[skillId].Level = 1;
            d.LearnedSkills[skillId].Exp = 0;
            engine.SetDiscipleSchedule(state, d.Id, DiscipleActivity.TrainSkill, skillId).Success.Should().BeTrue();

            var preview = engine.PreviewDiscipleDecadeOutcome(state, d);
            preview.IsWarning.Should().BeFalse();

            var match = System.Text.RegularExpressions.Regex.Match(preview.Summary, @"\+(\d+)/旬");
            match.Success.Should().BeTrue($"preview '{preview.Summary}' should contain +N/旬");
            previewByDisc[d.Id] = int.Parse(match.Groups[1].Value);
            skillByDisc[d.Id] = skillId;
            expBeforeByDisc[d.Id] = d.LearnedSkills[skillId].Exp;
        }

        previewByDisc.Values.Distinct().Count().Should().BeGreaterThan(1);

        engine.AdvanceDecade(state);

        foreach (var d in alive)
        {
            var mastery = d.LearnedSkills[skillByDisc[d.Id]];
            // Starting at Lv.1 Exp 0, Lv.1->2 threshold is >= 100 so single-decade exp delta is exact
            var actualDelta = mastery.Exp - expBeforeByDisc[d.Id];
            if (mastery.Level == 1)
            {
                actualDelta.Should().Be(previewByDisc[d.Id],
                    $"disciple {d.Name} (Potential {d.Potential:F2}) previewed +{previewByDisc[d.Id]} but gained +{actualDelta}");
            }
            else
            {
                mastery.Level.Should().BeGreaterThan(1);
            }
        }
    }

    [Fact]
    public void SwordTombAdjacentToBambooGrove_ShouldActivateBambooSwordSynergy()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 50;

        // No LibraryHall built; place SwordTomb at (3,2) adjacent to BambooGrove (2,2)
        state.Sect.Halls["LibraryHall"].Level.Should().Be(0);
        engine.BuildStructureOnTile(state, 3, 2, "SwordTomb").Success.Should().BeTrue();

        var bonus = engine.EvaluateMountainBonuses(state);
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_sword_tomb_bamboo");
        bonus.SkillExpBonusRate.Should().BeGreaterThanOrEqualTo(0.27);
    }

    [Fact]
    public void PreviewTileSynergyLinksForBuilding_AndBuildSilverDiscount_ShouldMatchEngine()
    {
        var (engine, conCat, state) = CreateFixture();

        // 1. PreviewTileSynergyLinksForBuilding at (1,1) for CommerceHall -> (2,1) 客似雲來
        var links = engine.PreviewTileSynergyLinksForBuilding(state, 1, 1, "CommerceHall");
        links.Should().Contain(l => l.X1 == 1 && l.Y1 == 1 && l.X2 == 2 && l.Y2 == 1 && l.SynergyName == "客似雲來");

        // 2. With NarrativeCatalog attached and tal_spirit_ground selected, build silver cost is discounted
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var narCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice05_07_events.json"), battleCat, progCat, worldCat);
        engine.AttachNarrativeCatalog(narCat);

        var originId = narCat.Origins[0].Id;
        var discState = engine.CreateNewCampaignWithOrigin(narCat, "聚靈測試宗", originId, 20261226, ["tal_spirit_ground"]);
        discState.Sect.Resources.Silver = 1000;
        discState.Sect.Resources.Ore = 40;

        var commerceDef = conCat.GetBuilding("CommerceHall");
        var discountedCost = engine.GetBuildSilverCost(discState, commerceDef);
        discountedCost.Should().BeLessThan(commerceDef.BuildSilverCost);

        var silverBefore = discState.Sect.Resources.Silver;
        engine.BuildStructureOnTile(discState, 1, 1, "CommerceHall").Success.Should().BeTrue();
        discState.Sect.Resources.Silver.Should().Be(silverBefore - discountedCost);
    }

    [Fact]
    public void GetTerrainAffinityHint_ShouldReturnConciseHintsForSpecialTerrains()
    {
        var (engine, _, _) = CreateFixture();

        engine.GetTerrainAffinityHint(TileTerrain.SpiritSpring).Should().NotBeNullOrWhiteSpace();
        engine.GetTerrainAffinityHint(TileTerrain.OreVein).Should().NotBeNullOrWhiteSpace();
        engine.GetTerrainAffinityHint(TileTerrain.BambooGrove).Should().NotBeNullOrWhiteSpace();
        engine.GetTerrainAffinityHint(TileTerrain.Boulders).Should().NotBeNullOrWhiteSpace();
        engine.GetTerrainAffinityHint(TileTerrain.Plain).Should().BeNull();
    }

    [Fact]
    public void HallHeadTraitBonus_OnlyAppliesToMatchingPreferredTrait()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 50;

        var merchant = state.Disciples.First(d => d.TraitIds.Contains("trt_merchant"));
        var artisan = state.Disciples.First(d => d.TraitIds.Contains("trt_artisan"));
        var scholar = state.Disciples.First(d => d.TraitIds.Contains("trt_scholar"));
        var unrelated = state.Disciples.First(d => !d.TraitIds.Contains("trt_scholar") && !d.TraitIds.Contains("trt_merchant"));

        // Merchant gets +35% with star in CommerceHall, only +10% (no star) in WorkshopHall and InfirmaryHall
        var merchantCommerce = engine.GetHallHeadCandidateLabel("CommerceHall", merchant);
        merchantCommerce.Should().Contain("★精打細算");
        merchantCommerce.Should().Contain("+35%");

        var merchantWorkshop = engine.GetHallHeadCandidateLabel("WorkshopHall", merchant);
        merchantWorkshop.Should().NotContain("★");
        merchantWorkshop.Should().Contain("+10%");

        var merchantInfirmary = engine.GetHallHeadCandidateLabel("InfirmaryHall", merchant);
        merchantInfirmary.Should().NotContain("★");
        merchantInfirmary.Should().Contain("+10%");

        // Artisan gets +30% with star in WorkshopHall, only +10% (no star) in CommerceHall
        var artisanWorkshop = engine.GetHallHeadCandidateLabel("WorkshopHall", artisan);
        artisanWorkshop.Should().Contain("★巧手神匠");
        artisanWorkshop.Should().Contain("+30%");

        var artisanCommerce = engine.GetHallHeadCandidateLabel("CommerceHall", artisan);
        artisanCommerce.Should().NotContain("★");
        artisanCommerce.Should().Contain("+10%");

        // Scholar gets +30% with star in LibraryHall and boosts TrainSkill XP more than unrelated disciple
        var scholarLibrary = engine.GetHallHeadCandidateLabel("LibraryHall", scholar);
        scholarLibrary.Should().Contain("★過目不忘");
        scholarLibrary.Should().Contain("+30%");

        engine.BuildStructureOnTile(state, 2, 2, "LibraryHall").Success.Should().BeTrue();
        var trainee = state.Disciples.First(d => d.Id != scholar.Id && d.Id != unrelated.Id);
        var skillId = trainee.Loadout.ActiveSkillId;
        engine.SetDiscipleSchedule(state, trainee.Id, DiscipleActivity.TrainSkill, skillId);

        engine.AssignHallHead(state, "LibraryHall", unrelated.Id).Success.Should().BeTrue();
        var previewUnrelated = engine.PreviewDiscipleDecadeOutcome(state, trainee);
        var gainUnrelated = int.Parse(System.Text.RegularExpressions.Regex.Match(previewUnrelated.Summary, @"\+(\d+)/旬").Groups[1].Value);

        engine.AssignHallHead(state, "LibraryHall", scholar.Id).Success.Should().BeTrue();
        var previewScholar = engine.PreviewDiscipleDecadeOutcome(state, trainee);
        var gainScholar = int.Parse(System.Text.RegularExpressions.Regex.Match(previewScholar.Summary, @"\+(\d+)/旬").Groups[1].Value);

        gainScholar.Should().BeGreaterThan(gainUnrelated);
    }

    [Fact]
    public void AutoAssignHallHeads_AssignsSpecialistsToMatchingHallsAndFillsBuiltHalls()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 50;

        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        engine.BuildStructureOnTile(state, 2, 2, "LibraryHall").Success.Should().BeTrue();

        var merchant = state.Disciples.First(d => d.TraitIds.Contains("trt_merchant"));
        var artisan = state.Disciples.First(d => d.TraitIds.Contains("trt_artisan"));
        var scholar = state.Disciples.First(d => d.TraitIds.Contains("trt_scholar"));

        var res = engine.AutoAssignHallHeads(state);
        res.Success.Should().BeTrue();
        res.Message.Should().Contain("已一鍵指派堂主");

        state.Sect.Halls["CommerceHall"].HeadDiscipleId.Should().Be(merchant.Id);
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().Be(artisan.Id);
        state.Sect.Halls["LibraryHall"].HeadDiscipleId.Should().Be(scholar.Id);

        // No disciple assigned to two halls simultaneously, and all built halls staffed (5 alive, 5 built halls)
        var builtHalls = state.Sect.Halls.Values.Where(h => h.Level > 0).ToList();
        builtHalls.Should().HaveCount(5);
        builtHalls.Select(h => h.HeadDiscipleId).Should().NotContainNulls();
        builtHalls.Select(h => h.HeadDiscipleId).Distinct().Should().HaveCount(builtHalls.Count);

        foreach (var h in builtHalls)
        {
            var head = state.Disciples.First(d => d.Id == h.HeadDiscipleId);
            head.AssignedHallId.Should().Be(h.HallId);
        }
    }
}
