using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class ProgressionLootTests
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
    public void ItemRarityHelpers_ShouldReturnDistinctLocalizedLabelsAndColorsForAllTiers()
    {
        var tiers = new[] { ItemRarity.Common, ItemRarity.Fine, ItemRarity.Rare, ItemRarity.Legendary };

        var labels = tiers.Select(DiscipleProgressionService.GetItemRarityDisplayName).ToList();
        var colors = tiers.Select(DiscipleProgressionService.GetItemRarityColorHex).ToList();

        labels.Should().Equal("凡品", "良品", "稀有", "傳世")
            .And.OnlyHaveUniqueItems();
        colors.Should().Equal("#9AA6B8", "#4FC3F7", "#B794F4", "#E6B85C")
            .And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void TryGetSkillTier_ShouldResolveActiveInternalAndPassiveSkillsAccurately()
    {
        var (battleCat, _, progSvc, _, _) = CreateFixture();

        var active = battleCat.ActiveSkills.First();
        var internalArt = battleCat.InternalArts.First();
        var passive = battleCat.PassiveRules.First();

        progSvc.TryGetSkillTier(active.Id, out var activeTier).Should().BeTrue();
        activeTier.Should().Be(active.Tier);

        progSvc.TryGetSkillTier(internalArt.Id, out var internalTier).Should().BeTrue();
        internalTier.Should().Be(internalArt.Tier);

        progSvc.TryGetSkillTier(passive.Id, out var passiveTier).Should().BeTrue();
        passiveTier.Should().Be(passive.Tier);

        progSvc.TryGetSkillTier("non_existent_skill_id", out var fallbackTier).Should().BeFalse();
        fallbackTier.Should().Be(MartialTier.Basic);
    }

    [Fact]
    public void ApplyOutcome_ShouldOmitZeroValueLootFieldsFromSummaryLines()
    {
        var (_, _, _, adapter, state) = CreateFixture();
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var fakeVictory = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 12.5,
            Seed: 42,
            TotalTicks: 25,
            UnitReports: [],
            SkillReports: []);

        var reward = new MissionRewardSpec
        {
            Silver = 160,
            Ore = 8,
            Herb = 0,
            ManualScroll = 1,
            Pills = 0,
            Reputation = 18
        };

        var outcome = adapter.ApplyOutcome(state, picks, fakeVictory, reward, null, isLethal: false, new Random(1));

        var lootLine = outcome.SummaryLines.Should().ContainSingle(l => l.StartsWith("獲得戰利品：")).Which;
        lootLine.Should().Contain("銀兩 +160")
            .And.Contain("礦材 +8")
            .And.Contain("殘卷 +1")
            .And.Contain("聲望 +18")
            .And.NotContain("藥材 +0")
            .And.NotContain("破境丹 +0");
    }

    [Fact]
    public void ApplyOutcome_ShouldPopulateUnlockedManualMetadataAndIncludeTierTag()
    {
        var (battleCat, _, _, adapter, state) = CreateFixture();
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var candidateSkill = battleCat.ActiveSkills.First(s => !state.Sect.UnlockedManualIds.Contains(s.Id));
        var expectedTierLabel = DiscipleProgressionService.GetMartialTierDisplayName(candidateSkill.Tier);

        var fakeVictory = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 15.0,
            Seed: 99,
            TotalTicks: 30,
            UnitReports: [],
            SkillReports: []);

        var reward = new MissionRewardSpec
        {
            Silver = 100,
            PossibleManualDropIds = [candidateSkill.Id]
        };

        var outcome = adapter.ApplyOutcome(state, picks, fakeVictory, reward, null, isLethal: false, new Random(1));

        outcome.UnlockedManualId.Should().Be(candidateSkill.Id);
        outcome.UnlockedManualName.Should().Be(candidateSkill.Name);
        outcome.UnlockedManualTier.Should().Be(candidateSkill.Tier);
        outcome.SummaryLines.Should().Contain(l =>
            l.Contains($"[{expectedTierLabel}]") && l.Contains(candidateSkill.Name) && l.Contains("藏經閣"));
    }

    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, WorldCatalog WorldCat, EquipmentExpansionCatalog EquipExp, NarrativeCatalog NarrCat, DiscipleProgressionService ProgSvc, BattleAdapter Adapter, CampaignEngine Engine, GameState State) CreateCampaignFixture()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice02_04_world.json"), battleCat, progCat);
        var equipExp = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice12_equipment.json"));
        var narrCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice05_07_events.json"), battleCat, progCat, worldCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachEquipmentExpansion(equipExp);
        engine.AttachNarrativeCatalog(narrCat);
        var state = engine.CreateNewCampaign();
        return (battleCat, progCat, worldCat, equipExp, narrCat, progSvc, adapter, engine, state);
    }

    [Fact]
    public void DuplicateManualDrop_GrantsBonusScroll_InsteadOfVanishing()
    {
        var (_, _, _, _, _, _, adapter, engine, state) = CreateCampaignFixture();
        // Ensure act_cloud_pierce is already unlocked (as with 名門遺脈 origin)
        if (!state.Sect.UnlockedManualIds.Contains("act_cloud_pierce"))
            state.Sect.UnlockedManualIds.Add("act_cloud_pierce");

        var offer = state.World.MissionOffers.First(m => m.TemplateId == "mis_bandit_patrol");
        var baseScroll = offer.Reward.ManualScroll;
        var beforeScrolls = state.Sect.Resources.ManualScroll;
        var picks = state.Disciples.Take(5).Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var fakeVictory = new BattleResult(TeamSide.Player, 14.0, 123, 28, [], []);
        var outcome = adapter.ApplyOutcome(state, picks, fakeVictory, offer.Reward, offer.FactionId, offer.IsLethal, new Random(123), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);

        outcome.UnlockedManualId.Should().BeNull();
        outcome.DuplicateManualBonusScrolls.Should().Be(1);
        outcome.ScrollGained.Should().Be(baseScroll + 1);
        state.Sect.Resources.ManualScroll.Should().Be(beforeScrolls + baseScroll + 1);
        outcome.SummaryLines.Should().Contain(l => l.Contains("殘卷 +1"));
        engine.GetMissionDropPreviewText(state, offer).Should().Contain("[已收錄→殘卷+1]");
    }

    [Fact]
    public void BattleVictory_DropsSeededEquipmentWithAffixes_IntoInventory()
    {
        var (_, _, _, _, _, progSvc, adapter, _, state1) = CreateCampaignFixture();
        var (_, _, _, _, _, progSvc2, adapter2, _, state2) = CreateCampaignFixture();

        var offer1 = state1.World.MissionOffers.First(m => m.TemplateId == "mis_bandit_patrol");
        var offer2 = state2.World.MissionOffers.First(m => m.TemplateId == "mis_bandit_patrol");
        var invBefore = state1.Sect.InventoryItems.Count;

        var picks1 = state1.Disciples.Take(5).Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();
        var picks2 = state2.Disciples.Take(5).Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var fakeVictory = new BattleResult(TeamSide.Player, 12.0, 777, 24, [], []);
        var out1 = adapter.ApplyOutcome(state1, picks1, fakeVictory, offer1.Reward, offer1.FactionId, offer1.IsLethal, new Random(777), offer1.VictoryRelationDelta, offer1.DefeatRelationDelta, offer1.RecommendedPower);
        var out2 = adapter2.ApplyOutcome(state2, picks2, fakeVictory, offer2.Reward, offer2.FactionId, offer2.IsLethal, new Random(777), offer2.VictoryRelationDelta, offer2.DefeatRelationDelta, offer2.RecommendedPower);

        out1.DroppedEquipmentName.Should().NotBeNullOrWhiteSpace();
        state1.Sect.InventoryItems.Count.Should().Be(invBefore + 1);
        var item1 = state1.Sect.InventoryItems.Last();
        var item2 = state2.Sect.InventoryItems.Last();
        item1.EquipmentDefId.Should().Be(item2.EquipmentDefId);
        item1.AffixIds.Should().Equal(item2.AffixIds);
        item1.RolledRarity.Should().Be(out1.DroppedEquipmentRarity);
        item1.AffixIds.Should().HaveCount(1);
        progSvc.GetItemRarity(item1).Should().Be(progSvc2.GetItemRarity(item2));
        out1.SummaryLines.Should().Contain(l => l.StartsWith("繳獲戰利品裝備："));
    }

    [Fact]
    public void GetMissionDropPreviewText_ShowsTierBadge_OrDuplicateCompensation()
    {
        var (battleCat, _, _, _, _, progSvc, _, engine, state) = CreateCampaignFixture();
        var offer = state.World.MissionOffers.First(m => m.TemplateId == "mis_bandit_patrol");
        state.Sect.UnlockedManualIds.Remove("act_cloud_pierce");

        var unownedPreview = engine.GetMissionDropPreviewText(state, offer);
        var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(progSvc.GetMartialTier("act_cloud_pierce"));
        var manualName = battleCat.GetActiveSkill("act_cloud_pierce").Name;
        unownedPreview.Should().NotBeNull();
        unownedPreview.Should().Contain($"[{tierLabel}]");
        unownedPreview.Should().Contain($"《{manualName}》");
        unownedPreview.Should().Contain("裝備掉落");

        state.Sect.UnlockedManualIds.Add("act_cloud_pierce");
        var ownedPreview = engine.GetMissionDropPreviewText(state, offer);
        ownedPreview.Should().Contain("[已收錄→殘卷+1]");
        ownedPreview.Should().Contain("裝備掉落");
    }

    [Fact]
    public void ForgeLegendaryEquipment_RespectsBlacksmithTalentDiscount()
    {
        var (_, _, _, equipExp, _, _, _, engine, state) = CreateCampaignFixture();
        state.Sect.SelectedTalentIds.Clear();
        state.Sect.SelectedTalentIds.Add("tal_hundred_forges");
        state.Sect.Halls["WorkshopHall"].Level = 2;
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 200;

        var baseCost = CampaignEngine.GetEquipmentCraftCost(ItemRarity.Legendary);
        var discountedCost = engine.GetEquipmentCraftCost(state, ItemRarity.Legendary);
        discountedCost.OreCost.Should().BeLessThan(baseCost.OreCost);

        var legDef = equipExp.LegendaryEquipment.First();
        var silverBefore = state.Sect.Resources.Silver;
        var oreBefore = state.Sect.Resources.Ore;

        var res = engine.ForgeLegendaryEquipment(state, legDef.Id);
        res.Success.Should().BeTrue();
        state.Sect.Resources.Silver.Should().Be(silverBefore - discountedCost.SilverCost);
        state.Sect.Resources.Ore.Should().Be(oreBefore - discountedCost.OreCost);
    }
}
