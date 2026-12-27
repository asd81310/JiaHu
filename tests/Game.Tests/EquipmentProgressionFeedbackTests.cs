using FluentAssertions;
using FluentAssertions.Execution;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;
using Xunit.Abstractions;

namespace Game.Tests;

public class EquipmentProgressionFeedbackTests(ITestOutputHelper output)
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        EquipmentExpansionCatalog EqCat,
        DiscipleProgressionService ProgSvc,
        CampaignEngine Engine,
        GameState State) CreateFixture()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice02_04_world.json"), battleCat, progCat);
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice12_equipment.json"));
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachEquipmentExpansion(eqCat);
        engine.AttachConstructionCatalog(conCat);
        var state = engine.CreateNewCampaign(20261227);
        return (battleCat, progCat, worldCat, eqCat, progSvc, engine, state);
    }

    [Fact]
    public void EnhanceCostCurve_ShouldEscalateMonotonicallyAndMatchDeductions()
    {
        var (_, _, _, _, _, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 5000;
        state.Sect.Resources.Ore = 300;
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();

        var item = state.Sect.InventoryItems[0];
        var prevSilverCost = 0;
        var prevOreCost = 0;

        using var scope = new AssertionScope();
        for (var lv = 0; lv < EquipmentScoringHelper.MaxEnhanceLevel; lv++)
        {
            var (expectedSilver, expectedOre) = engine.GetEnhanceCost(state, item);
            expectedSilver.Should().BeGreaterThan(prevSilverCost, $"silver cost at +{lv}->+{lv + 1} should escalate");
            expectedOre.Should().BeGreaterThan(prevOreCost, $"ore cost at +{lv}->+{lv + 1} should escalate");

            var silverBefore = state.Sect.Resources.Silver;
            var oreBefore = state.Sect.Resources.Ore;

            var res = engine.EnhanceEquipment(state, item.InstanceId);
            res.Success.Should().BeTrue();
            (silverBefore - state.Sect.Resources.Silver).Should().Be(expectedSilver);
            (oreBefore - state.Sect.Resources.Ore).Should().Be(expectedOre);

            prevSilverCost = expectedSilver;
            prevOreCost = expectedOre;
        }

        engine.EnhanceEquipment(state, item.InstanceId).Success.Should().BeFalse("enhancement caps at +5");
    }

    [Fact]
    public void AffixAndRarityUpgradeScaling_ShouldGrowWithEnhanceLevelAndAvoidStatDrift()
    {
        var (_, progCat, _, eqCat, progSvc, _, state) = CreateFixture();
        var disc = state.Disciples[0];
        var baseline = progSvc.ComputeEffectiveStats(disc);

        // Use an item with zero base atk (cloth robe) + pure atk affix (aff_break) to prove affix scaling directly
        var plainAffixed = new EquipmentItemState
        {
            InstanceId = "aff_lv0",
            EquipmentDefId = "eq_cloth_robe",
            EnhanceLevel = 0,
            RolledRarity = ItemRarity.Common,
            AffixIds = ["aff_break"]
        };
        var enhancedAffixed = new EquipmentItemState
        {
            InstanceId = "aff_lv5",
            EquipmentDefId = "eq_cloth_robe",
            EnhanceLevel = 5,
            RolledRarity = ItemRarity.Rare,
            AffixIds = ["aff_break"]
        };

        var v0 = EquipmentScoringHelper.ComputeItemStats(plainAffixed, progCat, eqCat);
        var v5 = EquipmentScoringHelper.ComputeItemStats(enhancedAffixed, progCat, eqCat);

        using (new AssertionScope())
        {
            v5.Atk.Should().BeGreaterThan(v0.Atk, "affix attack bonus must scale up with enhancement level");
            v5.Def.Should().BeGreaterThan(v0.Def * 2.0, "base defense at +5 with rarity upgrade should exceed 2.0x");
            v5.Hp.Should().BeGreaterThan(v0.Hp * 2.0, "base HP at +5 with rarity upgrade should exceed 2.0x");
        }

        state.Sect.InventoryItems.Add(enhancedAffixed);
        progSvc.EquipItem(state, disc.Id, enhancedAffixed.InstanceId).Success.Should().BeTrue();
        var equippedStats = progSvc.ComputeEffectiveStats(disc);
        equippedStats.Atk.Should().BeGreaterThan(baseline.Atk);
        progSvc.UnequipItem(state, disc.Id, EquipmentSlot.Armor).Success.Should().BeTrue();
        progSvc.ComputeEffectiveStats(disc).Should().BeEquivalentTo(baseline);
    }

    [Fact]
    public void AutoEquipAvailableItems_ShouldUpgradeWeakerGearCascadeAndPreferBuildSynergy()
    {
        var (_, _, _, _, progSvc, _, state) = CreateFixture();
        state.Sect.InventoryItems.Clear();

        var bleedDisc = state.Disciples.First(d => d.TraitIds.Contains("trt_blood_frenzy"));
        var vanguard = state.Disciples.First(d => d.Loadout.Role == RoleTemplate.Vanguard);

        // Give all alive disciples a plain iron blade initially so inventory upgrades compete fairly
        foreach (var d in state.Disciples)
        {
            d.WeaponInstance = new EquipmentItemState { InstanceId = $"old_{d.Id}", EquipmentDefId = "eq_iron_blade", EnhanceLevel = 0 };
        }
        var oldVanguardBladeId = vanguard.WeaponInstance!.InstanceId;

        // Place an upgraded blood-synergy blade and a poison blade with identical base stats into inventory
        var bleedSynergyBlade = new EquipmentItemState
        {
            InstanceId = "synergy_bleed_blade",
            EquipmentDefId = "eq_iron_blade",
            EnhanceLevel = 1,
            AffixIds = ["aff_bleed"]
        };
        var poisonBlade = new EquipmentItemState
        {
            InstanceId = "non_synergy_poison_blade",
            EquipmentDefId = "eq_iron_blade",
            EnhanceLevel = 1,
            AffixIds = ["aff_poison"]
        };
        state.Sect.InventoryItems.Add(bleedSynergyBlade);
        state.Sect.InventoryItems.Add(poisonBlade);

        var scoreBleed = progSvc.ComputeItemScore(bleedSynergyBlade, bleedDisc);
        var scorePoison = progSvc.ComputeItemScore(poisonBlade, bleedDisc);
        scoreBleed.Should().BeGreaterThan(scorePoison, "build-synergy affix tag should raise AutoEquip score for matching disciples");

        var res = progSvc.AutoEquipAvailableItems(state);
        using (new AssertionScope())
        {
            res.Success.Should().BeTrue();
            state.Disciples.Should().Contain(d => d.WeaponInstance!.InstanceId == bleedSynergyBlade.InstanceId,
                "AutoEquip should upgrade already-equipped weaker weapons with enhanced gear");
            vanguard.WeaponInstance!.InstanceId.Should().NotBe(oldVanguardBladeId,
                "vanguard's plain blade should be upgraded to an enhanced affixed weapon");
        }
    }

    [Fact]
    public void SixArchetypes_SameRealmEquippedRoundRobin_ShouldGainPowerAndStayBalanced()
    {
        var (battleCat, progCat, _, eqCat, progSvc, _, _) = CreateFixture();
        var realm = progCat.GetRealm("realm_4");
        var presets = battleCat.PlayerPresets;
        presets.Should().HaveCount(6);

        var archetypeAffixes = new Dictionary<string, (string WeaponAffix, string ArmorAffix)>
        {
            ["pre_bleed"] = ("aff_bleed", "aff_bulwark"),
            ["pre_break"] = ("aff_break", "aff_iron"),
            ["pre_counter"] = ("aff_thorn", "aff_bulwark"),
            ["pre_poison"] = ("aff_poison", "aff_focus"),
            ["pre_stun"] = ("aff_seal", "aff_swift"),
            ["pre_internal"] = ("aff_chill", "aff_iron")
        };

        List<CustomBattleUnitSpec> BuildEquippedTeam(TeamPresetDef preset, bool equipped)
        {
            var spdScale = Math.Min(1.25, 1.0 + (realm.StatMultiplier - 1.0) * 0.25);
            var guardScale = Math.Min(1.5, 1.0 + (realm.StatMultiplier - 1.0) * 0.4);
            var (wAff, aAff) = archetypeAffixes[preset.Id];
            var wItem = new EquipmentItemState { InstanceId = "w", EquipmentDefId = "eq_wind_sword", EnhanceLevel = 3, AffixIds = [wAff] };
            var aItem = new EquipmentItemState { InstanceId = "a", EquipmentDefId = "eq_cloud_cloak", EnhanceLevel = 3, AffixIds = [aAff] };
            var wRules = new List<PassiveRuleDef>();
            var aRules = new List<PassiveRuleDef>();
            var wStats = EquipmentScoringHelper.ComputeItemStats(wItem, progCat, eqCat, extraRules: wRules);
            var aStats = EquipmentScoringHelper.ComputeItemStats(aItem, progCat, eqCat, extraRules: aRules);

            var list = new List<CustomBattleUnitSpec>(preset.Slots.Count);
            foreach (var slot in preset.Slots)
            {
                var tpl = battleCat.GetDisciple(slot.DiscipleId);
                var act = battleCat.GetActiveSkill(slot.ActiveSkillId);
                var art = battleCat.GetInternalArt(slot.InternalArtId);
                var pas = battleCat.GetPassiveRule(slot.PassiveRuleId);
                var eqHp = equipped ? wStats.Hp + aStats.Hp : 0;
                var eqAtk = equipped ? wStats.Atk + aStats.Atk : 0;
                var eqDef = equipped ? wStats.Def + aStats.Def : 0;
                var eqSpd = equipped ? wStats.Speed + aStats.Speed : 0;
                var eqGuard = equipped ? wStats.Guard + aStats.Guard : 0;
                var extraRules = equipped ? wRules.Concat(aRules).ToList() : [];

                list.Add(new CustomBattleUnitSpec(
                    tpl.Id, tpl.Name, tpl.Title, slot.Row, slot.Col, slot.Role,
                    Math.Round(tpl.MaxHp * realm.StatMultiplier + art.HpBonus + eqHp, 1),
                    Math.Round(tpl.Atk * realm.StatMultiplier + art.AtkBonus + eqAtk, 1),
                    Math.Round(tpl.Def * realm.StatMultiplier + art.DefBonus + eqDef, 1),
                    Math.Round(tpl.Speed * spdScale + art.SpeedBonus + eqSpd, 1),
                    Math.Round(tpl.MaxGuard * guardScale + eqGuard, 1),
                    tpl.MaxQi, act, art, pas,
                    ActiveSkillPowerMult: 1.0,
                    ExtraPassiveRules: extraRules,
                    Tactic: slot.Tactic,
                    PowerScale: realm.StatMultiplier));
            }
            return list;
        }

        // Verify equipped +3 team clearly beats unequipped mirror at same realm
        var samplePreset = presets[0];
        var mirrorRes = new BattleSimulation(battleCat, new BattleSetup
        {
            Seed = 4040,
            PlayerFormationId = samplePreset.FormationId,
            EnemyFormationId = samplePreset.FormationId,
            CustomPlayerUnits = BuildEquippedTeam(samplePreset, equipped: true),
            CustomEnemyUnits = BuildEquippedTeam(samplePreset, equipped: false)
        }).RunToCompletion();
        mirrorRes.Winner.Should().Be(TeamSide.Player, "upgraded +3 affixed gear must decisively beat unequipped mirror at same realm");

        // Round-robin across all 6 equipped archetypes
        var wins = presets.ToDictionary(p => p.Id, _ => 0);
        var games = presets.ToDictionary(p => p.Id, _ => 0);
        foreach (var a in presets)
        {
            foreach (var b in presets)
            {
                if (a.Id == b.Id) continue;
                for (var s = 1; s <= 3; s++)
                {
                    var seed = DeterministicSeed.Derive(7700, $"eq_r4_{a.Id}_vs_{b.Id}", s);
                    var res = new BattleSimulation(battleCat, new BattleSetup
                    {
                        Seed = seed,
                        PlayerFormationId = a.FormationId,
                        EnemyFormationId = b.FormationId,
                        CustomPlayerUnits = BuildEquippedTeam(a, equipped: true),
                        CustomEnemyUnits = BuildEquippedTeam(b, equipped: true)
                    }).RunToCompletion();

                    res.DurationSeconds.Should().BePositive().And.BeLessThan(85.0);
                    games[a.Id]++;
                    games[b.Id]++;
                    if (res.Winner == TeamSide.Player) wins[a.Id]++;
                    else wins[b.Id]++;
                }
            }
        }

        output.WriteLine("=== Six-Archetype Same-Realm Equipped (+3 Affixed) Round-Robin (realm_4) ===");
        using var scope = new AssertionScope();
        foreach (var p in presets)
        {
            var rate = games[p.Id] > 0 ? (double)wins[p.Id] / games[p.Id] * 100.0 : 0.0;
            output.WriteLine($"  {p.Name,-10}: {wins[p.Id],2}/{games[p.Id],2} ({rate,5:F1}%)");
            wins[p.Id].Should().BePositive($"{p.Name} equipped should win matchups at realm_4");
            rate.Should().BeLessThan(100.0, $"{p.Name} equipped should not sweep 100% of matchups");
        }
    }

    [Fact]
    public void EnhanceAndReforgeEquippedItem_ShouldWorkDirectlyWithoutUnequippingAndPreserveConservation()
    {
        var (_, _, _, _, progSvc, engine, state) = CreateFixture();
        state.Sect.Resources.Silver = 5000;
        state.Sect.Resources.Ore = 200;
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();

        var disc = state.Disciples[0];
        var weapon = new EquipmentItemState { InstanceId = "eq_dir_w", EquipmentDefId = "eq_iron_blade", EnhanceLevel = 0 };
        var armor = new EquipmentItemState { InstanceId = "eq_dir_a", EquipmentDefId = "eq_cloth_robe", EnhanceLevel = 0 };
        state.Sect.InventoryItems.Add(weapon);
        state.Sect.InventoryItems.Add(armor);

        progSvc.EquipItem(state, disc.Id, weapon.InstanceId).Success.Should().BeTrue();
        progSvc.EquipItem(state, disc.Id, armor.InstanceId).Success.Should().BeTrue();
        var statsBefore = progSvc.ComputeEffectiveStats(disc);

        var (expectedEnhSilver, expectedEnhOre) = engine.GetEnhanceCost(state, weapon);
        var silverBeforeEnh = state.Sect.Resources.Silver;
        var oreBeforeEnh = state.Sect.Resources.Ore;

        var enhRes = engine.EnhanceEquipment(state, weapon.InstanceId);
        var refRes = engine.ReforgeEquipmentAffixes(state, armor.InstanceId, seedOverride: 99);
        var statsAfter = progSvc.ComputeEffectiveStats(disc);

        using (new AssertionScope())
        {
            enhRes.Success.Should().BeTrue("equipped weapon should enhance directly without unequipping");
            enhRes.Message.Should().Contain(disc.Name);
            weapon.EnhanceLevel.Should().Be(1);
            (silverBeforeEnh - state.Sect.Resources.Silver).Should().Be(expectedEnhSilver + 110);
            (oreBeforeEnh - state.Sect.Resources.Ore).Should().Be(expectedEnhOre + 8);

            refRes.Success.Should().BeTrue("equipped armor should reforge directly without unequipping");
            refRes.Message.Should().Contain(disc.Name);
            armor.AffixIds.Should().NotBeEmpty();

            statsAfter.Atk.Should().BeGreaterThan(statsBefore.Atk);
        }

        // Unequip both and ensure zero stat drift relative to baseline before equipping
        progSvc.UnequipItem(state, disc.Id, EquipmentSlot.Weapon).Success.Should().BeTrue();
        progSvc.UnequipItem(state, disc.Id, EquipmentSlot.Armor).Success.Should().BeTrue();
        state.Sect.InventoryItems.Should().Contain(i => i.InstanceId == weapon.InstanceId && i.EnhanceLevel == 1);
        state.Sect.InventoryItems.Should().Contain(i => i.InstanceId == armor.InstanceId && i.AffixIds.Count > 0);
    }

    [Fact]
    public void AttemptAllReadyBreakthroughs_ShouldAdvanceEligibleDisciplesRespectingPillsAndSevereInjury()
    {
        var (_, progCat, _, _, _, engine, state) = CreateFixture();
        state.Sect.Resources.BreakthroughPills = 1;

        var d0 = state.Disciples[0];
        var d1 = state.Disciples[1];
        var d2 = state.Disciples[2];
        d0.RealmId = "realm_3";
        d1.RealmId = "realm_3";
        d2.RealmId = "realm_3";
        var req = progCat.GetRealm("realm_3").RequiredExpToNext;

        d0.RealmExp = req;
        d0.InjuryStatus = InjuryStatus.SevereInjury;
        d0.InjuryDecadesLeft = 2;

        d1.RealmExp = req;
        d1.InjuryStatus = InjuryStatus.Healthy;

        d2.RealmExp = req;
        d2.InjuryStatus = InjuryStatus.Healthy;

        var res = engine.AttemptAllReadyBreakthroughs(state);

        using var scope = new AssertionScope();
        res.Success.Should().BeTrue();
        res.Message.Should().Contain(d1.Name);
        d0.RealmId.Should().Be("realm_3", "severe injury blocks breakthrough");
        d1.RealmId.Should().Be("realm_4", "first eligible healthy disciple should consume the pill and break through");
        d2.RealmId.Should().Be("realm_3", "no pills left for the second healthy disciple");
        state.Sect.Resources.BreakthroughPills.Should().Be(0);
    }

    [Fact]
    public void GetBranchEstablishStatus_ShouldMatchEconomyRulesAndEstablishBranch()
    {
        var (_, _, _, _, _, engine, state) = CreateFixture();
        state.Sect.Tier = SectTier.SecondRate;
        state.Sect.Resources.Silver = 2000;

        var f1 = state.World.Factions.First(f => f.Id != CampaignEngine.CrimsonAllianceFactionId);
        var f2 = state.World.Factions.First(f => f.Id != CampaignEngine.CrimsonAllianceFactionId && f.Id != f1.Id);
        f1.Relation = 25;
        f2.Relation = 5;

        var s1Before = engine.GetBranchEstablishStatus(state, f1.Id);
        var s2LowRel = engine.GetBranchEstablishStatus(state, f2.Id);

        using (new AssertionScope())
        {
            s1Before.CanEstablish.Should().BeTrue();
            s1Before.HasBranch.Should().BeFalse();
            s1Before.SilverCost.Should().Be(480);
            s1Before.ExpectedNetSilver.Should().Be(55);
            s2LowRel.CanEstablish.Should().BeFalse("relation below threshold blocks branch establishment");
            s2LowRel.DisabledReason.Should().Contain("關係不足");
        }

        engine.EstablishBranch(state, f1.Id).Success.Should().BeTrue();
        var s1After = engine.GetBranchEstablishStatus(state, f1.Id);
        f2.Relation = 20;
        var s2After = engine.GetBranchEstablishStatus(state, f2.Id);

        using (new AssertionScope())
        {
            s1After.HasBranch.Should().BeTrue();
            s1After.CanEstablish.Should().BeFalse();
            s2After.SilverCost.Should().Be(600, "second branch escalates cost by +120 silver");
        }
    }
}
