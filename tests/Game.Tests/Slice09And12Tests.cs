using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;
using Xunit.Abstractions;

namespace Game.Tests;

public class Slice09And12Tests(ITestOutputHelper output)
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, WorldCatalog WorldCat, EquipmentExpansionCatalog EqCat, DiscipleProgressionService ProgSvc, CampaignEngine Engine, GameState State) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachEquipmentExpansion(eqCat);
        var state = engine.CreateNewCampaign(20261226);
        return (battleCat, progCat, worldCat, eqCat, progSvc, engine, state);
    }

    [Fact]
    public void ExpandedCatalog_ShouldHaveSixArchetypesAndPassValidation()
    {
        var (battleCat, _, _, eqCat, _, _, _) = CreateFixture();
        battleCat.ActiveSkills.Should().HaveCountGreaterThanOrEqualTo(18);
        battleCat.InternalArts.Should().HaveCountGreaterThanOrEqualTo(10);
        battleCat.PassiveRules.Should().HaveCountGreaterThanOrEqualTo(16);
        battleCat.Formations.Should().HaveCount(6);
        battleCat.PlayerPresets.Should().HaveCount(6);
        eqCat.Affixes.Should().HaveCount(10);
        eqCat.LegendaryEquipment.Should().HaveCount(5);
    }

    [Fact]
    public void NewMechanics_PoisonStunInternalInjuryShield_ShouldAllOperateAndReport()
    {
        var (battleCat, _, _, _, _, _, _) = CreateFixture();
        var stage = battleCat.Stages[2];

        // Poison
        var poisonRes = RunPreset(battleCat, "pre_poison", stage, 101);
        poisonRes.SkillReports.Should().Contain(r => r.Team == TeamSide.Player && r.SourceId == "dot_poison" && r.TriggerCount > 0);

        // Stun
        var stunRes = RunPreset(battleCat, "pre_stun", stage, 202);
        stunRes.SkillReports.Should().Contain(r => r.Team == TeamSide.Player && r.SourceId == "pas_stun_execute" && r.TriggerCount > 0);

        // Internal Injury + Shield
        var intRes = RunPreset(battleCat, "pre_internal", stage, 303);
        intRes.SkillReports.Should().Contain(r => r.Team == TeamSide.Player && r.SourceId == "dot_internal" && r.TriggerCount > 0);
        intRes.SkillReports.Should().Contain(r => r.Team == TeamSide.Player && r.SourceId == "pas_shield_slam" && r.TriggerCount > 0);
    }

    [Fact]
    public void TacticCondition_AndTrueCustomFusion_ShouldChangeCombatBehavior()
    {
        var (battleCat, _, _, _, progSvc, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.ManualScroll = 6;

        // Train hero's active skill (act_iron_sweep, tags: guard/counter) to Lv5 and poison internal (int_venom_classic, tag: poison) to Lv3
        var hero = state.Disciples[0];
        state.Sect.UnlockedManualIds.Add("int_venom_classic");
        progSvc.LearnSkill(state, hero.Id, "int_venom_classic");
        progSvc.TrainSkill(state, hero.Id, hero.Loadout.ActiveSkillId, 2000);
        progSvc.TrainSkill(state, hero.Id, "int_venom_classic", 500);

        var res = engine.FuseCustomSkill(state, hero.Id, hero.Loadout.ActiveSkillId, "int_venom_classic", "毒罡橫掃棍");
        res.Success.Should().BeTrue();
        var fused = state.Sect.CustomActiveSkills.Single(s => s.Name == "毒罡橫掃棍");
        fused.Tags.Should().Contain(CombatTag.Poison);
        fused.Effects.Should().Contain(e => e.Type == EffectType.ApplyPoison);

        // Tactic condition compiles cleanly into BattleSimulation
        hero.Loadout.Tactic = TacticCondition.HoldActiveUntilBroken;
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();
        var adapter = new BattleAdapter(battleCat, ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat), progSvc);
        var setup = adapter.CompileSetup(state, picks, "frm_spearhead", battleCat.Stages[0].EnemyTeam, 999);
        setup.CustomPlayerUnits![0].Tactic.Should().Be(TacticCondition.HoldActiveUntilBroken);
    }

    [Fact]
    public void SixPresetsSweep_180Battles_ShouldStayBalancedAndFast()
    {
        var (battleCat, _, _, _, _, _, _) = CreateFixture();
        foreach (var preset in battleCat.PlayerPresets)
        {
            var wins = 0;
            var total = 0;
            foreach (var stage in battleCat.Stages)
            {
                for (var seed = 1; seed <= 10; seed++)
                {
                    var res = RunPreset(battleCat, preset.Id, stage, seed * 41 + preset.Id.GetHashCode() & 0xFFFF);
                    res.DurationSeconds.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(85.0);
                    if (res.Winner == TeamSide.Player) wins++;
                    total++;
                }
            }
            output.WriteLine($"[{preset.Name}] {wins}/{total} wins");
            wins.Should().BeGreaterThan(0, $"archetype {preset.Name} should win some matchups");
        }
    }

    [Fact]
    public void Slice12_AffixCraftEnhanceReforgeAndLegendary_ShouldWorkAndRoundTripSave()
    {
        var (_, _, _, _, progSvc, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 100;

        // Craft weapon with rolled affixes
        var craftRes = engine.CraftEquipment(state, "eq_iron_blade", seedOverride: 777);
        craftRes.Success.Should().BeTrue();
        var crafted = state.Sect.InventoryItems.Last();
        crafted.AffixIds.Should().NotBeEmpty();
        crafted.CustomName.Should().NotBeNullOrWhiteSpace();

        // Enhance boosts stats
        var disc = state.Disciples[0];
        progSvc.EquipItem(state, disc.Id, crafted.InstanceId);
        var atkBefore = progSvc.ComputeEffectiveStats(disc).Atk;
        progSvc.UnequipItem(state, disc.Id, EquipmentSlot.Weapon);
        engine.EnhanceEquipment(state, crafted.InstanceId).Success.Should().BeTrue();
        crafted.EnhanceLevel.Should().Be(1);
        progSvc.EquipItem(state, disc.Id, crafted.InstanceId);
        progSvc.ComputeEffectiveStats(disc).Atk.Should().BeGreaterThan(atkBefore);

        // Reforge rerolls affixes
        progSvc.UnequipItem(state, disc.Id, EquipmentSlot.Weapon);
        engine.ReforgeEquipmentAffixes(state, crafted.InstanceId, seedOverride: 12345).Success.Should().BeTrue();

        // Legendary requires Workshop Lv2 or SecondRate, unique once per campaign
        engine.ForgeLegendaryEquipment(state, "eq_leg_yitian").Success.Should().BeFalse();
        engine.UpgradeHall(state, "WorkshopHall").Success.Should().BeTrue();
        engine.ForgeLegendaryEquipment(state, "eq_leg_yitian").Success.Should().BeTrue();
        engine.ForgeLegendaryEquipment(state, "eq_leg_yitian").Success.Should().BeFalse("legendaries are unique per campaign");

        // Save/load round-trip preserves affixes, enhance levels, and forged legendaries
        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
        loaded.Should().BeEquivalentTo(state);
    }

    [Fact]
    public void ReforgeEquipmentAffixes_ShouldUpgradeCommonItemRarityToAtLeastFine()
    {
        var (_, _, _, _, progSvc, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 1000;
        state.Sect.Resources.Ore = 50;

        var commonItem = state.Sect.InventoryItems.First(i => progSvc.GetItemRarity(i) == ItemRarity.Common);
        commonItem.RolledRarity.Should().BeNull();
        commonItem.AffixIds.Should().BeEmpty();

        var res = engine.ReforgeEquipmentAffixes(state, commonItem.InstanceId, seedOverride: 99);
        res.Success.Should().BeTrue();
        commonItem.AffixIds.Should().NotBeEmpty();
        progSvc.GetItemRarity(commonItem).Should().Be(ItemRarity.Fine);
    }

    [Fact]
    public void MartialTiers_StarterCampaignShouldBeBasicOnlyAndCommonGear()
    {
        var (battleCat, _, _, _, progSvc, _, state) = CreateFixture();

        var allTiers = battleCat.ActiveSkills.Select(s => s.Tier)
            .Concat(battleCat.InternalArts.Select(s => s.Tier))
            .Concat(battleCat.PassiveRules.Select(s => s.Tier))
            .Distinct()
            .ToList();
        allTiers.Should().Contain([MartialTier.Basic, MartialTier.Advanced, MartialTier.Master]);

        state.Sect.UnlockedManualIds.Should().NotBeEmpty()
            .And.OnlyContain(id => progSvc.GetMartialTier(id) == MartialTier.Basic);

        state.Disciples.Should().OnlyContain(d =>
            progSvc.GetMartialTier(d.Loadout.ActiveSkillId) == MartialTier.Basic
            && progSvc.GetMartialTier(d.Loadout.InternalArtId) == MartialTier.Basic
            && progSvc.GetMartialTier(d.Loadout.PassiveRuleId) == MartialTier.Basic);

        state.Sect.InventoryItems.Should().NotBeEmpty()
            .And.OnlyContain(i => progSvc.GetItemRarity(i) == ItemRarity.Common);
    }

    [Fact]
    public void UnlockManualFromScrolls_ShouldPrioritizeBasicThenAdvancedThenGateMaster()
    {
        var (battleCat, _, _, _, progSvc, engine, state) = CreateFixture();
        state.Sect.Resources.ManualScroll = 200;

        // Starter already owns all Basic manuals; remove one Basic manual to verify Basic unlocks first.
        var basicId = battleCat.ActiveSkills.First(s => s.Tier == MartialTier.Basic).Id;
        state.Sect.UnlockedManualIds.Remove(basicId);
        var basicRes = engine.UnlockManualFromScrolls(state);
        basicRes.Success.Should().BeTrue();
        basicRes.Message.Should().Contain("[入門]");
        state.Sect.UnlockedManualIds.Should().Contain(basicId);

        // Next unlocks must all be Advanced while LibraryHall Lv.1 & Unranked.
        var lockedAdvancedCount = battleCat.ActiveSkills.Where(s => s.Tier == MartialTier.Advanced && !state.Sect.UnlockedManualIds.Contains(s.Id)).Count()
            + battleCat.InternalArts.Where(s => s.Tier == MartialTier.Advanced && !state.Sect.UnlockedManualIds.Contains(s.Id)).Count()
            + battleCat.PassiveRules.Where(s => s.Tier == MartialTier.Advanced && !state.Sect.UnlockedManualIds.Contains(s.Id)).Count();

        for (var i = 0; i < lockedAdvancedCount; i++)
        {
            var advRes = engine.UnlockManualFromScrolls(state);
            advRes.Success.Should().BeTrue();
            advRes.Message.Should().Contain("[上乘]");
        }

        // Now only Master manuals remain locked -> gated until LibraryHall >= 2 or SectTier >= SecondRate.
        var gatedRes = engine.UnlockManualFromScrolls(state);
        gatedRes.Success.Should().BeFalse();
        gatedRes.Message.Should().Contain("藏經閣").And.Contain("Lv.2");

        // Upgrade LibraryHall to Lv.2 -> Master unlocks succeed.
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 100;
        engine.UpgradeHall(state, "LibraryHall").Success.Should().BeTrue();

        var masterRes = engine.UnlockManualFromScrolls(state);
        masterRes.Success.Should().BeTrue();
        masterRes.Message.Should().Contain("[鎮派]");
    }

    private static BattleResult RunPreset(GameCatalog cat, string presetId, StageDef stage, int seed)
    {
        var preset = cat.PlayerPresets.Single(p => p.Id == presetId);
        return new BattleSimulation(cat, new BattleSetup
        {
            Seed = seed,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        }).RunToCompletion();
    }
}
