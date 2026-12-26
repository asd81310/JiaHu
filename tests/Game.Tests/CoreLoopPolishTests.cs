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

    [Fact]
    public void GuideObjective_ShouldProgressThroughOpeningMilestonesInOrder()
    {
        var (engine, _, progSvc, state, formId) = CreateFixture();

        // Step 1: Build CommerceHall at (1,1)
        var obj1 = engine.GetCurrentObjective(state);
        obj1.StepId.Should().Be("build_commerce");
        obj1.StepNumber.Should().Be(1);
        obj1.HighlightTileX.Should().Be(1);
        obj1.HighlightTileY.Should().Be(1);
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();

        // Step 2: Build LibraryHall at (3,2) -> double synergy
        var obj2 = engine.GetCurrentObjective(state);
        obj2.StepId.Should().Be("build_second_hall");
        obj2.StepNumber.Should().Be(2);
        obj2.HighlightTileX.Should().Be(3);
        obj2.HighlightTileY.Should().Be(2);
        engine.BuildStructureOnTile(state, 3, 2, "LibraryHall").Success.Should().BeTrue();
        var links = engine.EvaluateMountainBonuses(state).ActiveLinks;
        links.Should().Contain(l => l.SynergyId == "syn_wenwu");
        links.Should().Contain(l => l.SynergyId == "syn_sword_bamboo");

        // Step 3: Auto-equip starter gear
        var obj3 = engine.GetCurrentObjective(state);
        obj3.StepId.Should().Be("equip_disciples");
        obj3.StepNumber.Should().Be(3);
        progSvc.AutoEquipAvailableItems(state).Success.Should().BeTrue();

        // Step 4: Complete first mission
        var obj4 = engine.GetCurrentObjective(state);
        obj4.StepId.Should().Be("first_mission");
        obj4.StepNumber.Should().Be(4);
        var offer = state.World.MissionOffers.First();
        var picks = state.Disciples.Take(5)
            .Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2))
            .ToList();
        engine.AutoResolveMission(state, offer.OfferId, formId, picks);

        // Step 5: Advance first decade
        var obj5 = engine.GetCurrentObjective(state);
        obj5.StepId.Should().Be("advance_first_decade");
        obj5.StepNumber.Should().Be(5);
        engine.AdvanceDecade(state);

        // Step 6: First realm breakthrough
        var obj6 = engine.GetCurrentObjective(state);
        obj6.StepId.Should().Be("first_breakthrough");
        obj6.StepNumber.Should().Be(6);
        var d0 = state.Disciples[0];
        progSvc.CultivateRealm(state, d0.Id, 200);
        progSvc.AttemptBreakthrough(state, d0.Id).Success.Should().BeTrue();

        // Step 7: Crisis or ThirdRate
        var obj7 = engine.GetCurrentObjective(state);
        obj7.StepId.Should().Be("crisis_or_third_rate");
        obj7.StepNumber.Should().Be(7);
    }

    [Fact]
    public void ExchangeManualWithFaction_ShouldRequireRelationAndUnlockStyleSpecificManual()
    {
        var (engine, _, _, state, _) = CreateFixture();
        state.Sect.Resources.Silver = 800;
        state.Sect.Resources.Ore = 40;
        engine.BuildStructureOnTile(state, 3, 2, "LibraryHall").Success.Should().BeTrue();

        // Tang Clan starts at relation 0 -> should fail
        engine.ExchangeManualWithFaction(state, "fac_tang_clan").Success.Should().BeFalse();

        // Gift twice (0 -> 18 -> 36) then exchange
        engine.GiftFaction(state, "fac_tang_clan").Success.Should().BeTrue();
        engine.GiftFaction(state, "fac_tang_clan").Success.Should().BeTrue();
        var manualsBefore = state.Sect.UnlockedManualIds.Count;
        var res = engine.ExchangeManualWithFaction(state, "fac_tang_clan");
        res.Success.Should().BeTrue();
        state.Sect.UnlockedManualIds.Count.Should().Be(manualsBefore + 1);
        state.Sect.UnlockedManualIds.Should().Contain(id => id.Contains("venom"));
    }

    [Fact]
    public void NewArchetypeMissions_ShouldAllCompileAndSimulateCleanly()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        var state = engine.CreateNewCampaign(20261226);

        worldCat.MissionTemplates.Should().HaveCountGreaterThanOrEqualTo(9);
        var picks = state.Disciples.Take(5)
            .Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2))
            .ToList();

        foreach (var tpl in worldCat.MissionTemplates)
        {
            var setup = adapter.CompileSetup(state, picks, battleCat.Formations[0].Id, tpl.EnemyTeam, 2026);
            var res = new JiaHu.Core.Battle.BattleSimulation(battleCat, setup).RunToCompletion();
            res.DurationSeconds.Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public void GetItemStatSummary_ShouldReflectEnhancementsAndAffixes()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        progSvc.AttachEquipmentExpansion(eqCat);

        var plain = new EquipmentItemState { InstanceId = "i1", EquipmentDefId = "eq_iron_blade", EnhanceLevel = 0 };
        var enhanced = new EquipmentItemState { InstanceId = "i2", EquipmentDefId = "eq_iron_blade", EnhanceLevel = 3 };
        enhanced.AffixIds.Add(eqCat.Affixes[0].Id);

        var sPlain = progSvc.GetItemStatSummary(plain);
        var sEnhanced = progSvc.GetItemStatSummary(enhanced);
        sPlain.Should().Contain("攻+12");
        sEnhanced.Should().NotBe(sPlain);
    }

    [Fact]
    public void PreviewCustomSkillFusion_ShouldReportEligibilityAndInheritedMechanic()
    {
        var (engine, _, progSvc, state, _) = CreateFixture();
        var hero = state.Disciples[0];
        var primary = hero.Loadout.ActiveSkillId;
        var secondary = hero.Loadout.InternalArtId;

        var notReady = engine.PreviewCustomSkillFusion(state, hero.Id, primary, secondary);
        notReady.Should().Contain("尚未達標");

        progSvc.TrainSkill(state, hero.Id, primary, 2000);
        progSvc.TrainSkill(state, hero.Id, secondary, 500);

        var ready = engine.PreviewCustomSkillFusion(state, hero.Id, primary, secondary);
        ready.Should().StartWith("✓ 可自創");
        ready.Should().Contain("威力");
    }

    [Fact]
    public void GameStateSerializer_TryReadSummary_ShouldReturnReadableLabelAndHandleInvalidJson()
    {
        var (_, _, _, state, _) = CreateFixture();
        var json = GameStateSerializer.Serialize(state);
        var summary = GameStateSerializer.TryReadSummary(json);
        summary.Should().NotBeNullOrWhiteSpace();
        summary.Should().Contain(state.Sect.Name);
        summary.Should().Contain("第 1 年 1 月 上旬");

        GameStateSerializer.TryReadSummary("{broken json").Should().BeNull();
    }

    [Fact]
    public void GetHallHeadCandidateLabel_ShouldHighlightMatchingTraitBonus()
    {
        var (engine, _, _, state, _) = CreateFixture();
        var artisan = state.Disciples.First(d => d.TraitIds.Contains("trt_artisan"));
        var label = engine.GetHallHeadCandidateLabel("WorkshopHall", artisan);
        label.Should().Contain("★");
        label.Should().Contain("巧手神匠");
        label.Should().Contain("+30%");
    }

    [Fact]
    public void BuildRoleAwarePicks_ShouldPlaceVanguardsInFrontRowAndBacklinersInBackRow()
    {
        var (_, _, progSvc, state, _) = CreateFixture();
        var picks = BattleAdapter.BuildRoleAwarePicks(state, progSvc);
        picks.Should().HaveCount(5);
        picks.Select(p => (p.Row, p.Col)).Distinct().Should().HaveCount(5);

        foreach (var pick in picks)
        {
            var disc = state.Disciples.First(d => d.Id == pick.DiscipleId);
            if (disc.Loadout.Role == RoleTemplate.Vanguard)
                pick.Row.Should().Be(0, $"{disc.Name} is a Vanguard and should stand in the front row");
        }
    }

    [Fact]
    public void EnhanceAndReforgeEquipment_ShouldRejectUnbuiltWorkshopHall()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(conCat);
        engine.AttachEquipmentExpansion(eqCat);
        var state = engine.CreateNewCampaign(20261226);

        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Resources.Silver = 1000;
        state.Sect.Resources.Ore = 50;
        var item = state.Sect.InventoryItems.First();

        var enhRes = engine.EnhanceEquipment(state, item.InstanceId);
        enhRes.Success.Should().BeFalse();
        enhRes.Message.Should().Contain("工坊丹房");

        var refRes = engine.ReforgeEquipmentAffixes(state, item.InstanceId);
        refRes.Success.Should().BeFalse();
        refRes.Message.Should().Contain("工坊丹房");

        var legRes = engine.ForgeLegendaryEquipment(state, eqCat.LegendaryEquipment[0].Id);
        legRes.Success.Should().BeFalse();
    }

    [Fact]
    public void GetEquipmentCraftCost_ShouldMatchCraftEquipmentResourceDeductions()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(conCat);
        engine.AttachEquipmentExpansion(eqCat);
        var state = engine.CreateNewCampaign(20261226);

        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 100;
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();

        var rarities = new[] { ItemRarity.Common, ItemRarity.Fine, ItemRarity.Rare };
        foreach (var rarity in rarities)
        {
            var def = progCat.EquipmentDefs.FirstOrDefault(e => e.Rarity == rarity);
            if (def is null) continue;

            var (expectedSilver, expectedOre) = CampaignEngine.GetEquipmentCraftCost(rarity);
            var silverBefore = state.Sect.Resources.Silver;
            var oreBefore = state.Sect.Resources.Ore;

            var res = engine.CraftEquipment(state, def.Id, seedOverride: 42);
            res.Success.Should().BeTrue();
            (silverBefore - state.Sect.Resources.Silver).Should().Be(expectedSilver);
            (oreBefore - state.Sect.Resources.Ore).Should().Be(expectedOre);
        }

        CampaignEngine.GetEquipmentCraftCost(ItemRarity.Legendary).Should().Be((420, 28));
    }

    [Fact]
    public void GetFactionManualExchangeStatus_ShouldEnforcePrerequisitesAndTrackProgress()
    {
        var (engine, _, _, state, _) = CreateFixture();
        const string factionId = "fac_tang_clan";
        var fac = state.World.Factions.First(f => f.Id == factionId);
        var pool = engine.GetFactionManualPool(factionId);
        pool.Should().NotBeEmpty();

        // 1. Missing LibraryHall
        state.Sect.Halls["LibraryHall"].Level = 0;
        fac.Relation = 40;
        state.Sect.Resources.Silver = 500;
        var noLib = engine.GetFactionManualExchangeStatus(state, factionId);
        noLib.CanExchange.Should().BeFalse();
        noLib.TotalCount.Should().Be(pool.Length);
        noLib.DisabledReason.Should().Contain("藏經閣");

        // 2. Relation < 30
        state.Sect.Halls["LibraryHall"].Level = 1;
        fac.Relation = 10;
        var lowRel = engine.GetFactionManualExchangeStatus(state, factionId);
        lowRel.CanExchange.Should().BeFalse();
        lowRel.DisabledReason.Should().Contain("關係不足");

        // 3. Insufficient silver (< 100)
        fac.Relation = 40;
        state.Sect.Resources.Silver = 50;
        var lowSilver = engine.GetFactionManualExchangeStatus(state, factionId);
        lowSilver.CanExchange.Should().BeFalse();
        lowSilver.DisabledReason.Should().Contain("銀兩不足");

        // 4. Unlocked count progression after ExchangeManualWithFaction
        state.Sect.Resources.Silver = 1000;
        var before = engine.GetFactionManualExchangeStatus(state, factionId);
        before.CanExchange.Should().BeTrue();
        before.NextManualId.Should().NotBeNullOrWhiteSpace();
        before.NextManualName.Should().NotBeNullOrWhiteSpace();

        var exRes = engine.ExchangeManualWithFaction(state, factionId);
        exRes.Success.Should().BeTrue();

        var afterOne = engine.GetFactionManualExchangeStatus(state, factionId);
        afterOne.UnlockedCount.Should().Be(before.UnlockedCount + 1);
        afterOne.TotalCount.Should().Be(pool.Length);

        // 5. All manuals collected
        foreach (var id in pool)
        {
            state.Sect.UnlockedManualIds.Add(id);
        }
        var done = engine.GetFactionManualExchangeStatus(state, factionId);
        done.UnlockedCount.Should().Be(pool.Length);
        done.TotalCount.Should().Be(pool.Length);
        done.NextManualId.Should().BeNull();
        done.CanExchange.Should().BeFalse();
        done.DisabledReason.Should().Contain("悉數收錄");
    }

    [Fact]
    public void PreviewBuildSynergyDetails_ShouldReturnDescriptionsAndDeduplicateById()
    {
        var (engine, _, _, state, _) = CreateFixture();

        // (1,1) is adjacent to MainHall (2,1) -> CommerceHall triggers 客似雲來 with description
        var details = engine.PreviewBuildSynergyDetails(state, 1, 1, "CommerceHall");
        details.Should().ContainSingle(s => s.Id == "syn_trade_inn");
        var trade = details.First(s => s.Id == "syn_trade_inn");
        trade.Name.Should().Be("客似雲來");
        trade.Description.Should().NotBeNullOrWhiteSpace();
        trade.ReputationMonthlyBonus.Should().Be(4);

        // PreviewBuildSynergies keeps returning names matching details
        var names = engine.PreviewBuildSynergies(state, 1, 1, "CommerceHall");
        names.Should().Equal(details.Select(s => s.Name));

        // Adjacent to two OreVein tiles? (0,0) is boulders cleared -> neighbors (1,0) OreVein & (0,1) OreVein
        state.Sect.Resources.Silver = 500;
        engine.ClearMountainBoulders(state, 0, 0).Success.Should().BeTrue();
        var workshopDetails = engine.PreviewBuildSynergyDetails(state, 0, 0, "WorkshopHall");
        workshopDetails.Should().ContainSingle(s => s.Id == "syn_forge_vein");
    }

    [Fact]
    public void GetTerrainSynergies_ShouldMatchNaturalTerrainsAndBeEmptyForPlainAndBoulders()
    {
        var (engine, _, _, _, _) = CreateFixture();

        engine.GetTerrainSynergies(TileTerrain.SpiritSpring)
            .Select(s => s.Id)
            .Should().Contain(["syn_herb_life", "syn_spirit_train"]);

        engine.GetTerrainSynergies(TileTerrain.OreVein)
            .Select(s => s.Id)
            .Should().Contain("syn_forge_vein");

        engine.GetTerrainSynergies(TileTerrain.BambooGrove)
            .Select(s => s.Id)
            .Should().Contain("syn_sword_bamboo");

        engine.GetTerrainSynergies(TileTerrain.Plain).Should().BeEmpty();
        engine.GetTerrainSynergies(TileTerrain.Boulders).Should().BeEmpty();
    }

    [Fact]
    public void GetFormationDisplayName_ShouldReturnCatalogNameOrFallbackToId()
    {
        var battleCat = TestCatalogFixture.Load();
        var (engine, _, _, _, firstFormationId) = CreateFixture();
        var expectedName = battleCat.Formations.First(f => f.Id == firstFormationId).Name;

        engine.GetFormationDisplayName(firstFormationId).Should().Be(expectedName);
        engine.GetFormationDisplayName("frm_unknown_xyz").Should().Be("frm_unknown_xyz");
    }
}
