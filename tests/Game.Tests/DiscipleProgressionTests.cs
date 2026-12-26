using FluentAssertions;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class DiscipleProgressionTests
{
    private static (DiscipleProgressionService Service, ProgressionCatalog ProgCatalog, GameState State) CreateFixture()
    {
        var battleCatalog = TestCatalogFixture.Load();
        var progPath = Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json");
        var progCatalog = ProgressionCatalogLoader.LoadFromFile(progPath, battleCatalog);
        var service = new DiscipleProgressionService(battleCatalog, progCatalog);
        var state = service.CreateStarterGameState();
        return (service, progCatalog, state);
    }

    [Fact]
    public void ProgressionCatalog_ShouldLoadAndCrossValidateWithBattleCatalog()
    {
        var (_, progCatalog, state) = CreateFixture();

        progCatalog.Realms.Should().HaveCount(6);
        progCatalog.Traits.Should().HaveCount(8);
        progCatalog.MasteryTiers.Should().HaveCount(5);
        progCatalog.EquipmentDefs.Should().HaveCount(6);
        state.Disciples.Should().HaveCount(5);
        state.Sect.Halls.Should().HaveCount(6);
    }

    [Fact]
    public void LearnAndEquipSkill_ShouldEnforceLibraryAndMasteryInvariants()
    {
        var (service, _, state) = CreateFixture();
        var disc = state.Disciples[0]; // ply_1

        // Unowned manual (act_cloud_pierce is not in starter unlockedManualIds)
        service.LearnSkill(state, disc.Id, "act_cloud_pierce").Success.Should().BeFalse();

        // Equip unlearned skill (use a starter Basic manual not yet learned by ply_1)
        service.EquipSkill(state, disc.Id, SkillSlotType.Active, "act_basic_blade").Success.Should().BeFalse();

        // Learn unlocked Basic manual
        service.LearnSkill(state, disc.Id, "act_basic_blade").Success.Should().BeTrue();
        disc.LearnedSkills.Should().ContainKey("act_basic_blade");

        // Wrong slot type
        service.EquipSkill(state, disc.Id, SkillSlotType.Passive, "act_basic_blade").Success.Should().BeFalse();

        // Matching slot type succeeds
        service.EquipSkill(state, disc.Id, SkillSlotType.Active, "act_basic_blade").Success.Should().BeTrue();
        disc.Loadout.ActiveSkillId.Should().Be("act_basic_blade");

        // Advanced manual cannot be learned before unlocking
        service.LearnSkill(state, disc.Id, "act_blood_blade").Success.Should().BeFalse();
    }

    [Fact]
    public void TrainSkill_ShouldApplyTraitAndPotentialMultipliersAndUnlockTier3AndTier5()
    {
        var (service, _, state) = CreateFixture();
        var scholar = state.Disciples.Single(d => d.Id == "ply_2"); // trt_scholar (+35%), potential 1.22
        var baseline = state.Disciples.Single(d => d.Id == "ply_4"); // no scholar, potential 0.95

        var resScholar = service.TrainSkill(state, scholar.Id, scholar.Loadout.InternalArtId, 50);
        var resBaseline = service.TrainSkill(state, baseline.Id, baseline.Loadout.InternalArtId, 50);
        var expScholar = ((SkillTrainedEvent)resScholar.Events[0]).ExpGained;
        var expBaseline = ((SkillTrainedEvent)resBaseline.Events[0]).ExpGained;
        expScholar.Should().BeGreaterThan(expBaseline);

        // Push scholar's active skill to Tier 3 then Tier 5
        var skillId = scholar.Loadout.ActiveSkillId;
        var tierEvents = new List<SkillTierUnlockedEvent>();
        for (var i = 0; i < 20; i++)
        {
            var r = service.TrainSkill(state, scholar.Id, skillId, 120);
            tierEvents.AddRange(r.Events.OfType<SkillTierUnlockedEvent>());
            if (scholar.LearnedSkills[skillId].Level >= 5) break;
        }

        scholar.LearnedSkills[skillId].Level.Should().Be(5);
        scholar.LearnedSkills[skillId].Exp.Should().Be(0);
        tierEvents.Should().Contain(e => e.Level == 3);
        tierEvents.Should().Contain(e => e.Level == 5);

        // Further training at max level is blocked
        service.TrainSkill(state, scholar.Id, skillId, 100).Success.Should().BeFalse();

        var stats = service.ComputeEffectiveStats(scholar);
        stats.UnlockedTier3Skills.Should().Contain(skillId);
        stats.UnlockedTier5Skills.Should().Contain(skillId);
    }

    [Fact]
    public void RealmBreakthrough_ShouldConsumePillsBoostStatsAndBlockWhenSeverelyInjured()
    {
        var (service, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        var baseStats = service.ComputeEffectiveStats(disc);

        // Insufficient exp blocks breakthrough
        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeFalse();

        // Cultivate to reach realm_2 (requires 100 exp, 0 pills)
        service.CultivateRealm(state, disc.Id, 120).Success.Should().BeTrue();
        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeTrue();
        disc.RealmId.Should().Be("realm_2");

        var realm2Stats = service.ComputeEffectiveStats(disc);
        realm2Stats.MaxHp.Should().BeGreaterThan(baseStats.MaxHp);
        realm2Stats.Atk.Should().BeGreaterThan(baseStats.Atk);

        // Reach realm_3 (requires 250 exp, 1 pill)
        service.CultivateRealm(state, disc.Id, 300);
        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeTrue();
        disc.RealmId.Should().Be("realm_3");

        // Severe injury blocks breakthrough to realm_4 even with enough exp & pills
        service.CultivateRealm(state, disc.Id, 800);
        var pillsBefore = state.Sect.Resources.BreakthroughPills;
        service.SetInjury(state, disc.Id, InjuryStatus.SevereInjury, 3);
        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeFalse();
        state.Sect.Resources.BreakthroughPills.Should().Be(pillsBefore);

        // Heal and succeed breakthrough to realm_4 (consumes 1 pill)
        service.SetInjury(state, disc.Id, InjuryStatus.Healthy, 0);
        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeTrue();
        disc.RealmId.Should().Be("realm_4");
        state.Sect.Resources.BreakthroughPills.Should().Be(pillsBefore - 1);
    }

    [Fact]
    public void EquipmentSwap_ShouldConserveAllItemInstancesAndApplyArtisanTrait()
    {
        var (service, _, state) = CreateFixture();
        int CountAllItems() =>
            state.Sect.InventoryItems.Count
            + state.Disciples.Count(d => d.WeaponInstance != null)
            + state.Disciples.Count(d => d.ArmorInstance != null);

        var totalBefore = CountAllItems();
        var artisan = state.Disciples.Single(d => d.Id == "ply_1"); // has trt_artisan (+25% equip stat)
        var nonArtisan = state.Disciples.Single(d => d.Id == "ply_3"); // no artisan

        var blade = state.Sect.InventoryItems.First(i => i.EquipmentDefId == "eq_iron_blade"); // +12 atk
        var fang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" }; // +22 atk
        state.Sect.InventoryItems.Add(fang);
        totalBefore = CountAllItems();

        var artisanAtkBefore = service.ComputeEffectiveStats(artisan).Atk;
        service.EquipItem(state, artisan.Id, blade.InstanceId).Success.Should().BeTrue();
        var artisanAtkDelta = service.ComputeEffectiveStats(artisan).Atk - artisanAtkBefore;
        CountAllItems().Should().Be(totalBefore);

        // Swap blade for fang (blade must return to inventory)
        service.EquipItem(state, artisan.Id, fang.InstanceId).Success.Should().BeTrue();
        state.Sect.InventoryItems.Should().Contain(i => i.InstanceId == blade.InstanceId);
        CountAllItems().Should().Be(totalBefore);

        // Compare artisan vs non-artisan bonus on eq_iron_blade (+12 atk base)
        var nonArtisanAtkBefore = service.ComputeEffectiveStats(nonArtisan).Atk;
        service.EquipItem(state, nonArtisan.Id, blade.InstanceId).Success.Should().BeTrue();
        var nonArtisanAtkDelta = service.ComputeEffectiveStats(nonArtisan).Atk - nonArtisanAtkBefore;
        artisanAtkDelta.Should().BeGreaterThan(nonArtisanAtkDelta);

        // Unequip restores to inventory
        service.UnequipItem(state, artisan.Id, EquipmentSlot.Weapon).Success.Should().BeTrue();
        state.Sect.InventoryItems.Should().Contain(i => i.InstanceId == fang.InstanceId);
        CountAllItems().Should().Be(totalBefore);
    }

    [Fact]
    public void InjuryPenalty_ShouldReduceEffectiveStatsAndTraitShouldShortenDuration()
    {
        var (service, _, state) = CreateFixture();
        var ironWill = state.Disciples.Single(d => d.Id == "ply_1"); // trt_iron_will (-1 decade)

        var healthy = service.ComputeEffectiveStats(ironWill);
        service.SetInjury(state, ironWill.Id, InjuryStatus.LightInjury, 2);
        ironWill.InjuryDecadesLeft.Should().Be(1);
        var light = service.ComputeEffectiveStats(ironWill);
        light.Atk.Should().BeLessThan(healthy.Atk);
        light.InjuryMultiplier.Should().Be(0.85);

        service.SetInjury(state, ironWill.Id, InjuryStatus.SevereInjury, 3);
        ironWill.InjuryDecadesLeft.Should().Be(2);
        var severe = service.ComputeEffectiveStats(ironWill);
        severe.Atk.Should().BeLessThan(light.Atk);
        severe.InjuryMultiplier.Should().Be(0.65);
    }

    [Fact]
    public void GameState_JsonRoundTrip_ShouldBeFullyEquivalent()
    {
        var (service, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        service.LearnSkill(state, disc.Id, "act_basic_blade");
        service.TrainSkill(state, disc.Id, "act_basic_blade", 250);
        service.CultivateRealm(state, disc.Id, 150);
        service.AttemptBreakthrough(state, disc.Id);
        service.EquipItem(state, disc.Id, state.Sect.InventoryItems[0].InstanceId);

        var json = GameStateSerializer.Serialize(state);
        var loaded = GameStateSerializer.Deserialize(json);

        loaded.Should().BeEquivalentTo(state);

        var badAct = () => GameStateSerializer.Deserialize("""{ "schemaVersion": 999 }""");
        badAct.Should().Throw<InvalidDataException>().WithMessage("*SchemaVersion*");
    }

    [Fact]
    public void GetSkillPreviewText_ShouldFormatActiveInternalAndPassiveWithTierBonuses()
    {
        var (service, progCatalog, _) = CreateFixture();
        var battleCatalog = TestCatalogFixture.Load();

        var active = battleCatalog.ActiveSkills.First();
        var activePreview = service.GetSkillPreviewText(active.Id);
        activePreview.Should().Contain(active.Description);
        activePreview.Should().Contain("氣");
        activePreview.Should().Contain("CD ");
        activePreview.Should().Contain("傷害 ");
        if (progCatalog.TryGetSkillTierBonus(active.Id) is not null)
        {
            activePreview.Should().Contain("3層：").And.Contain("5層：");
        }

        var internalArt = battleCatalog.InternalArts.First();
        var internalPreview = service.GetSkillPreviewText(internalArt.Id);
        internalPreview.Should().Contain(internalArt.Description);
        internalPreview.Should().Contain("回氣 ");
        if (progCatalog.TryGetSkillTierBonus(internalArt.Id) is not null)
        {
            internalPreview.Should().Contain("3層：").And.Contain("5層：");
        }

        var passive = battleCatalog.PassiveRules.First();
        var passivePreview = service.GetSkillPreviewText(passive.Id);
        passivePreview.Should().Contain(passive.Description);
        if (progCatalog.TryGetSkillTierBonus(passive.Id) is not null)
        {
            passivePreview.Should().Contain("3層：").And.Contain("5層：");
        }
    }

    [Fact]
    public void GetItemDeltaSummary_ShouldHandleEmptySlotUpgradesDowngradesAndEqual()
    {
        var (service, _, state) = CreateFixture();
        var ironBlade = state.Sect.InventoryItems.First(i => i.EquipmentDefId == "eq_iron_blade"); // +12 atk
        var bloodFang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" }; // +22 atk +2 spd

        service.GetItemDeltaSummary(ironBlade, null).Should().Be("攻+12");
        service.GetItemDeltaSummary(bloodFang, ironBlade).Should().Contain("攻+10").And.Contain("速+2");
        service.GetItemDeltaSummary(ironBlade, bloodFang).Should().Contain("攻-10").And.Contain("速-2");
        service.GetItemDeltaSummary(ironBlade, ironBlade).Should().Be("屬性持平");
    }

    [Fact]
    public void IsBreakthroughReady_ShouldReflectRealmExpPillsAndInjuryStatus()
    {
        var (service, progCatalog, state) = CreateFixture();
        var disc = state.Disciples[0];
        var curRealm = progCatalog.GetRealm(disc.RealmId);

        // Insufficient exp
        disc.RealmExp = Math.Max(0, curRealm.RequiredExpToNext - 1);
        service.IsBreakthroughReady(state, disc).Should().BeFalse();

        // Enough exp & pills, healthy -> ready
        disc.RealmExp = curRealm.RequiredExpToNext;
        state.Sect.Resources.BreakthroughPills = Math.Max(1, curRealm.RequiredPillsToNext);
        service.IsBreakthroughReady(state, disc).Should().BeTrue();

        // Light injury -> still ready
        service.SetInjury(state, disc.Id, InjuryStatus.LightInjury, 1);
        service.IsBreakthroughReady(state, disc).Should().BeTrue();

        // Severe injury -> blocked
        service.SetInjury(state, disc.Id, InjuryStatus.SevereInjury, 2);
        service.IsBreakthroughReady(state, disc).Should().BeFalse();

        // Healthy but insufficient pills (on a realm that requires pills)
        service.SetInjury(state, disc.Id, InjuryStatus.Healthy, 0);
        disc.RealmId = "realm_3";
        var r3 = progCatalog.GetRealm("realm_3");
        disc.RealmExp = r3.RequiredExpToNext;
        state.Sect.Resources.BreakthroughPills = r3.RequiredPillsToNext - 1;
        service.IsBreakthroughReady(state, disc).Should().BeFalse();

        state.Sect.Resources.BreakthroughPills = r3.RequiredPillsToNext;
        service.IsBreakthroughReady(state, disc).Should().BeTrue();
    }

    [Fact]
    public void GetCombatTagDisplayNameAndGetSkillTags_ShouldReturnLocalizedTags()
    {
        var (service, _, _) = CreateFixture();
        var battleCatalog = TestCatalogFixture.Load();

        foreach (CombatTag tag in Enum.GetValues<CombatTag>())
        {
            DiscipleProgressionService.GetCombatTagDisplayName(tag).Should().NotBeNullOrWhiteSpace();
        }
        DiscipleProgressionService.GetCombatTagDisplayName(CombatTag.Bleed).Should().Be("流血");
        DiscipleProgressionService.GetCombatTagDisplayName(CombatTag.Detonate).Should().Be("引爆");
        DiscipleProgressionService.GetCombatTagDisplayName(CombatTag.GuardBreak).Should().Be("破韌");
        DiscipleProgressionService.GetCombatTagDisplayName(CombatTag.Shield).Should().Be("護盾");

        var activeWithTags = battleCatalog.ActiveSkills.First(s => s.Tags.Count > 0);
        service.GetSkillTags(activeWithTags.Id).Should().BeEquivalentTo(activeWithTags.Tags);

        var internalWithTags = battleCatalog.InternalArts.First(s => s.Tags.Count > 0);
        service.GetSkillTags(internalWithTags.Id).Should().BeEquivalentTo(internalWithTags.Tags);

        service.GetSkillTags("missing_skill_id").Should().BeEmpty();
    }

    [Fact]
    public void GetItemEffectDescriptionAndTooltip_ShouldSurfaceCombatRuleAndAffixes()
    {
        var (service, _, state) = CreateFixture();
        var eqPath = Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json");
        var expansion = EquipmentAffixCatalogLoader.LoadFromFile(eqPath);
        service.AttachEquipmentExpansion(expansion);

        var bloodFang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" };
        state.Sect.InventoryItems.Add(bloodFang);
        var desc = service.GetItemEffectDescription(bloodFang);
        desc.Should().NotBeNullOrWhiteSpace();

        var affix = expansion.Affixes.First(a => !string.IsNullOrWhiteSpace(a.Description));
        bloodFang.AffixIds.Add(affix.Id);
        bloodFang.CustomName = $"{affix.Prefix}·血飲狂刀";
        bloodFang.EnhanceLevel = 2;

        var descWithAffix = service.GetItemEffectDescription(bloodFang);
        descWithAffix.Should().Contain(affix.Description);

        var tooltip = service.GetItemFullTooltip(bloodFang);
        tooltip.Should().Contain($"{affix.Prefix}·血飲狂刀 +2");
        tooltip.Should().Contain(affix.Description);
        tooltip.Should().Contain("+3 預覽：");
    }

    [Fact]
    public void EquipAndUnequipItem_ShouldPreserveCustomNameAndEnhanceLevelInLogMessages()
    {
        var (service, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        var blade = state.Sect.InventoryItems.First(i => i.EquipmentDefId == "eq_iron_blade");
        blade.CustomName = "寒鋒·百煉鋼刀";
        blade.EnhanceLevel = 3;

        var equipRes = service.EquipItem(state, disc.Id, blade.InstanceId);
        equipRes.Success.Should().BeTrue();
        equipRes.Message.Should().Contain("寒鋒·百煉鋼刀 +3");

        var unequipRes = service.UnequipItem(state, disc.Id, EquipmentSlot.Weapon);
        unequipRes.Success.Should().BeTrue();
        unequipRes.Message.Should().Contain("寒鋒·百煉鋼刀 +3");
    }

    [Fact]
    public void AnalyzeDiscipleBuild_ShouldDetectSharedTagsAndFusionProgress()
    {
        var (service, _, state) = CreateFixture();
        var disc = state.Disciples.Single(d => d.Id == "ply_1");

        // Equip a bleed weapon & ensure near-ready fusion state
        var bloodFang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" };
        state.Sect.InventoryItems.Add(bloodFang);
        state.Sect.UnlockedManualIds.Add("act_blood_blade");
        service.EquipItem(state, disc.Id, bloodFang.InstanceId);
        service.LearnSkill(state, disc.Id, "act_blood_blade");
        service.EquipSkill(state, disc.Id, SkillSlotType.Active, "act_blood_blade");

        var nearSummary = service.AnalyzeDiscipleBuild(disc);
        nearSummary.AllTags.Should().NotBeEmpty();
        nearSummary.SharedTags.Should().Contain(t => t.StartsWith("流血×"));
        nearSummary.HasFusionReadyPair.Should().BeFalse();
        nearSummary.FusionHint.Should().Contain("/5").And.Contain("/3");

        // Promote active to Lv.5 and secondary to Lv.3 -> ready pair
        disc.LearnedSkills["act_blood_blade"].Level = 5;
        var secondary = disc.LearnedSkills.Keys.First(k => k != "act_blood_blade");
        disc.LearnedSkills[secondary].Level = 3;

        var readySummary = service.AnalyzeDiscipleBuild(disc);
        readySummary.HasFusionReadyPair.Should().BeTrue();
        readySummary.FusionHint.Should().Contain("可融會自創：").And.Contain("→ 繼承【");

        DiscipleProgressionService.GetInjuryEffectSummary(InjuryStatus.Healthy).Should().Be("健康：戰力 100%");
        DiscipleProgressionService.GetInjuryEffectSummary(InjuryStatus.LightInjury).Should().Be("輕傷：戰力 85%");
        DiscipleProgressionService.GetInjuryEffectSummary(InjuryStatus.SevereInjury).Should().Be("重傷：戰力 65% · 禁突破");
        DiscipleProgressionService.GetInjuryEffectSummary(InjuryStatus.Dead).Should().Be("陣亡：無法出戰");
    }

    [Fact]
    public void EstimateRealmAndSkillExpGain_ShouldMatchActualCultivateAndTrainGains()
    {
        var (service, _, state) = CreateFixture();
        var scholar = state.Disciples.Single(d => d.Id == "ply_2"); // trt_scholar
        var swordHeart = state.Disciples.Single(d => d.Id == "ply_3"); // trt_sword_heart + trt_lone_wolf

        foreach (var disc in new[] { scholar, swordHeart })
        {
            var estRealm = service.EstimateRealmExpGain(disc, 55);
            var realmRes = service.CultivateRealm(state, disc.Id, 55);
            realmRes.Success.Should().BeTrue();
            var actualRealm = ((RealmCultivatedEvent)realmRes.Events[0]).ExpGained;
            actualRealm.Should().Be(estRealm);

            var estActive = service.EstimateSkillExpGain(disc, disc.Loadout.ActiveSkillId, 65);
            var actRes = service.TrainSkill(state, disc.Id, disc.Loadout.ActiveSkillId, 65);
            actRes.Success.Should().BeTrue();
            ((SkillTrainedEvent)actRes.Events[0]).ExpGained.Should().Be(estActive);

            var estInternal = service.EstimateSkillExpGain(disc, disc.Loadout.InternalArtId, 65);
            var intRes = service.TrainSkill(state, disc.Id, disc.Loadout.InternalArtId, 65);
            intRes.Success.Should().BeTrue();
            ((SkillTrainedEvent)intRes.Events[0]).ExpGained.Should().Be(estInternal);
        }

        // trt_sword_heart grants +20% ActiveSkillExpBonusRate only on Active skills
        var estSwActive = service.EstimateSkillExpGain(swordHeart, swordHeart.Loadout.ActiveSkillId, 65);
        var estSwInternal = service.EstimateSkillExpGain(swordHeart, swordHeart.Loadout.InternalArtId, 65);
        estSwActive.Should().BeGreaterThan(estSwInternal);
    }

    [Fact]
    public void PreviewBreakthrough_ShouldMatchActualStatsDeltaAndReturnNullAtMaxRealm()
    {
        var (service, progCatalog, state) = CreateFixture();
        var disc = state.Disciples.Single(d => d.Id == "ply_1");
        disc.RealmExp = progCatalog.GetRealm(disc.RealmId).RequiredExpToNext;

        var preview = service.PreviewBreakthrough(disc);
        preview.Should().NotBeNull();
        var before = service.ComputeEffectiveStats(disc);

        service.AttemptBreakthrough(state, disc.Id).Success.Should().BeTrue();
        var after = service.ComputeEffectiveStats(disc);

        preview!.PowerDelta.Should().Be(after.CombatPowerScore - before.CombatPowerScore);
        preview.HpDelta.Should().BeApproximately(after.MaxHp - before.MaxHp, 0.001);
        preview.AtkDelta.Should().BeApproximately(after.Atk - before.Atk, 0.001);
        preview.DefDelta.Should().BeApproximately(after.Def - before.Def, 0.001);
        preview.SpeedDelta.Should().BeApproximately(after.Speed - before.Speed, 0.001);
        preview.GuardDelta.Should().BeApproximately(after.MaxGuard - before.MaxGuard, 0.001);

        var maxRealm = progCatalog.Realms.Single(r => r.NextRealmId is null);
        disc.RealmId = maxRealm.Id;
        service.PreviewBreakthrough(disc).Should().BeNull();
    }

    [Fact]
    public void GetItemDeltaSummary_ShouldApplyArtisanEquipmentStatBonusRate()
    {
        var (service, progCatalog, state) = CreateFixture();
        var artisan = state.Disciples.Single(d => d.Id == "ply_1"); // trt_artisan (+25%)
        var artisanRate = artisan.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.EquipmentStatBonusRate);
        artisanRate.Should().BeApproximately(0.25, 0.001);

        var ironBlade = state.Sect.InventoryItems.First(i => i.EquipmentDefId == "eq_iron_blade"); // +12 atk
        var bloodFang = new EquipmentItemState { InstanceId = "test_eq_blood_fang", EquipmentDefId = "eq_blood_fang" }; // +22 atk +2 spd

        // +12 * 1.25 = +15
        service.GetItemDeltaSummary(ironBlade, null, artisanRate).Should().Be("攻+15");
        // (+22 - +12) * 1.25 = +12.5 -> +12/+13 depending on midpoint rounding; +2 * 1.25 = +2.5 -> +2/+3
        var swapDelta = service.GetItemDeltaSummary(bloodFang, ironBlade, artisanRate);
        swapDelta.Should().Contain("攻+").And.Contain("速+");
        swapDelta.Should().NotBe(service.GetItemDeltaSummary(bloodFang, ironBlade, 0.0));
    }
}
