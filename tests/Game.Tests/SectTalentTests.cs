using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class SectTalentTests
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        NarrativeCatalog NarrCat,
        ConstructionCatalog ConstCat,
        DiscipleProgressionService ProgSvc,
        CampaignEngine Engine) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var narrCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice05_07_events.json"), battleCat, progCat, worldCat);
        var constCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(constCat);
        engine.AttachNarrativeCatalog(narrCat);
        return (battleCat, progCat, worldCat, narrCat, constCat, progSvc, engine);
    }

    [Fact]
    public void NarrativeCatalogLoader_ShouldLoadNineUniqueTalents()
    {
        var (_, _, _, narrCat, _, _, _) = CreateFixture();

        narrCat.Talents.Should().HaveCount(9);
        narrCat.Talents.Select(t => t.Id).Should().OnlyHaveUniqueItems();
        narrCat.TryGetTalent("tal_sword_qi")!.Name.Should().Be("劍氣縱橫");
        narrCat.TryGetTalent("tal_unyielding_blood")!.DefBonusRate.Should().Be(0.08);
        narrCat.TryGetTalent("nonexistent").Should().BeNull();
    }

    [Fact]
    public void LegacySaveWithoutSelectedTalentIds_ShouldDeserializeCleanly()
    {
        var (_, _, _, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(11);
        var json = GameStateSerializer.Serialize(state);

        // Simulate legacy save by removing the selectedTalentIds property
        var legacyJson = System.Text.RegularExpressions.Regex.Replace(
            json,
            @"""selectedTalentIds""\s*:\s*\[[^\]]*\]\s*,?\s*",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var loaded = GameStateSerializer.Deserialize(legacyJson);
        loaded.Sect.SelectedTalentIds.Should().BeEmpty();
        engine.GetActiveTalentModifiers(loaded).Should().Be(SectTalentModifiers.Empty);
    }

    [Fact]
    public void CreateNewCampaignWithOrigin_ShouldDedupeCapAtTwoAndGrantStartingScrolls()
    {
        var (_, _, _, narrCat, _, _, engine) = CreateFixture();

        var baseState = engine.CreateNewCampaignWithOrigin(narrCat, "無天賦派", "ori_orthodox", 42, []);
        var baseScrolls = baseState.Sect.Resources.ManualScroll;

        var state = engine.CreateNewCampaignWithOrigin(
            narrCat,
            "藏經劍派",
            "ori_orthodox",
            42,
            ["tal_library_clan", "tal_library_clan", "tal_sword_qi", "tal_merchant_vein", "invalid_id"]);

        state.Sect.SelectedTalentIds.Should().Equal("tal_library_clan", "tal_sword_qi");
        state.Sect.Resources.ManualScroll.Should().Be(baseScrolls + 2);
        state.World.ChronicleLog.First().Should().Contain("藏經世家").And.Contain("劍氣縱橫");
    }

    [Fact]
    public void CombatTalents_SwordQiAndUnyieldingBlood_ShouldModifyEffectiveStats()
    {
        var (_, _, _, narrCat, _, progSvc, engine) = CreateFixture();

        var baseState = engine.CreateNewCampaignWithOrigin(narrCat, "基準派", "ori_orthodox", 50, []);
        var baseStats = progSvc.ComputeEffectiveStats(baseState.Disciples[0]);

        var talentState = engine.CreateNewCampaignWithOrigin(narrCat, "戰神派", "ori_orthodox", 50, ["tal_sword_qi", "tal_unyielding_blood"]);
        var talentStats = progSvc.ComputeEffectiveStats(talentState.Disciples[0]);

        talentStats.ActiveSkillPowerMult.Should().BeGreaterThan(baseStats.ActiveSkillPowerMult);
        talentStats.ActiveSkillPowerMult.Should().BeApproximately(baseStats.ActiveSkillPowerMult * 1.10, 0.01);
        talentStats.MaxHp.Should().BeApproximately(baseStats.MaxHp * 1.10, 1.0);
        talentStats.Def.Should().BeApproximately(baseStats.Def * 1.08, 0.5);
    }

    [Fact]
    public void EconomyAndProgressionTalents_ShouldApplyToBothPreviewAndSettlement()
    {
        var (_, _, _, narrCat, constCat, _, engine) = CreateFixture();

        // Merchant Vein: silver income +20%
        var baseState = engine.CreateNewCampaignWithOrigin(narrCat, "基準派", "ori_orthodox", 60, []);
        var basePreview = engine.PreviewNextDecadeYield(baseState);

        var merchState = engine.CreateNewCampaignWithOrigin(narrCat, "商賈派", "ori_orthodox", 60, ["tal_merchant_vein", "tal_diligent_path"]);
        var merchPreview = engine.PreviewNextDecadeYield(merchState);
        merchPreview.SilverGain.Should().Be((int)Math.Round(basePreview.SilverGain * 1.20));

        var rep = engine.AdvanceDecade(merchState);
        rep.SilverGained.Should().Be(merchPreview.SilverGain);

        // Diligent Path: realm exp +20%
        var dBase = baseState.Disciples[0];
        var dMerch = merchState.Disciples[0];
        dBase.ScheduledActivity = DiscipleActivity.TrainRealm;
        dMerch.ScheduledActivity = DiscipleActivity.TrainRealm;
        var baseRealmText = engine.PreviewDiscipleDecadeOutcome(baseState, dBase).Summary;
        var dilRealmText = engine.PreviewDiscipleDecadeOutcome(merchState, dMerch).Summary;
        dilRealmText.Should().NotBe(baseRealmText);
        ExtractFirstInt(dilRealmText).Should().BeGreaterThan(ExtractFirstInt(baseRealmText));

        // Spirit Ground: build silver discount -15% and monthly reputation +4
        var spiritState = engine.CreateNewCampaignWithOrigin(narrCat, "福地派", "ori_orthodox", 61, ["tal_spirit_ground"]);
        var commDef = constCat.GetBuilding("CommerceHall");
        engine.GetBuildSilverCost(spiritState, commDef).Should().Be((int)Math.Round(commDef.BuildSilverCost * 0.85));
        spiritState.Clock.Decade = 3;
        engine.PreviewNextDecadeYield(spiritState).MonthlySynergyRepIfEnd.Should().BeGreaterThanOrEqualTo(4);
    }

    [Fact]
    public void CraftingMedicineAndDiplomacyTalents_ShouldReduceCostsAndBoostOutcomes()
    {
        var (_, _, _, narrCat, _, _, engine) = CreateFixture();

        // Medicine King: pill herb cost -3, injury recovery +1
        var medState = engine.CreateNewCampaignWithOrigin(narrCat, "藥王派", "ori_orthodox", 70, ["tal_medicine_king", "tal_hundred_forges"]);
        engine.GetRefinePillHerbCost(medState).Should().Be(7); // 10 - 3
        medState.Disciples[0].InjuryStatus = InjuryStatus.LightInjury;
        medState.Disciples[0].InjuryDecadesLeft = 3;
        medState.Disciples[0].ScheduledActivity = DiscipleActivity.Recuperate;
        engine.PreviewDiscipleDecadeOutcome(medState, medState.Disciples[0]).Summary.Should().Contain("-3旬");

        // Hundred Forges: craft ore cost -2
        var (_, baseOre) = CampaignEngine.GetEquipmentCraftCost(ItemRarity.Fine);
        var (_, talentOre) = engine.GetEquipmentCraftCost(medState, ItemRarity.Fine);
        talentOre.Should().Be(Math.Max(1, baseOre - 2));

        // Jianghu Honor: gift relation +8, exchange silver discount -20
        var honorState = engine.CreateNewCampaignWithOrigin(narrCat, "義氣派", "ori_orthodox", 71, ["tal_jianghu_honor"]);
        var fac = honorState.World.Factions[0];
        fac.Relation = 10;
        honorState.Sect.Resources.Silver = 500;
        engine.GiftFaction(honorState, fac.Id).Success.Should().BeTrue();
        fac.Relation.Should().Be(36); // 10 + 18 + 8

        engine.GetFactionManualExchangeCost(honorState, 36).Should().Be(80); // 100 - 20
        engine.GetFactionManualExchangeCost(honorState, 65).Should().Be(60); // 80 - 20
    }

    private static int ExtractFirstInt(string text)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, @"\d+");
        return m.Success ? int.Parse(m.Value) : 0;
    }
}
