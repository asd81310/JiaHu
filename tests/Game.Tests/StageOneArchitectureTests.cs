using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class StageOneArchitectureTests
{
    [Fact]
    public void DeterministicSeed_ShouldBeDeterministicAndIsolateStreams()
    {
        var s1 = DeterministicSeed.Derive(20261226, "missions", 1, 2, 3);
        var s2 = DeterministicSeed.Derive(20261226, "missions", 1, 2, 3);
        var sRecruit = DeterministicSeed.Derive(20261226, "recruits", 1, 2, 3);
        var sQiyu = DeterministicSeed.Derive(20261226, "qiyu_decade", 1, 2, 3);
        var sOtherDate = DeterministicSeed.Derive(20261226, "missions", 1, 3, 1);

        s1.Should().Be(s2);
        s1.Should().BeGreaterThanOrEqualTo(0);
        new[] { s1, sRecruit, sQiyu, sOtherDate }.Distinct().Should().HaveCount(4);
    }

    [Fact]
    public void BattleSimulation_BonusDamageWhenGuardBroken_ShouldWorkDataDrivenForAnySkill()
    {
        var catalog = TestCatalogFixture.Load();
        var rapid = catalog.GetActiveSkill("act_rapid_sword");
        rapid.BonusDamageWhenGuardBroken.Should().BeApproximately(0.35, 0.001);

        // Build a synthetic skill with a completely different ID but BonusDamageWhenGuardBroken = 0.5
        var customSkill = new ActiveSkillDef
        {
            Id = "act_custom_guard_punisher",
            Name = "破韌追星斬",
            Tier = MartialTier.Advanced,
            QiCost = 10,
            CooldownSeconds = 1.0,
            TargetRule = TargetRule.FrontlineFirst,
            DamageMultiplier = 1.0,
            GuardDamage = 0,
            BonusDamageWhenGuardBroken = 0.5
        };
        var baseSkill = new ActiveSkillDef
        {
            Id = "act_custom_base_strike",
            Name = "普通斬",
            Tier = MartialTier.Basic,
            QiCost = 10,
            CooldownSeconds = 1.0,
            TargetRule = TargetRule.FrontlineFirst,
            DamageMultiplier = 1.0,
            GuardDamage = 0,
            BonusDamageWhenGuardBroken = 0.0
        };
        catalog.ActiveSkills.Add(customSkill);
        catalog.ActiveSkills.Add(baseSkill);
        catalog.RebuildIndexes();

        var dummyInternal = catalog.InternalArts[0];
        var dummyPassive = catalog.PassiveRules[0];

        double MeasureFirstActiveHit(ActiveSkillDef skill)
        {
            var setup = new BattleSetup
            {
                Seed = 77,
                PlayerFormationId = catalog.Formations[0].Id,
                EnemyFormationId = catalog.Formations[0].Id,
                CustomPlayerUnits =
                [
                    new CustomBattleUnitSpec("p1", "測試劍客", "", 0, 0, RoleTemplate.Striker, 1000, 100, 10, 80, 100, 100, skill, dummyInternal, dummyPassive)
                ],
                CustomEnemyUnits =
                [
                    new CustomBattleUnitSpec("e1", "木人樁", "", 0, 0, RoleTemplate.Vanguard, 2000, 1, 10, 10, 100, 100, baseSkill, dummyInternal, dummyPassive)
                ]
            };
            var sim = new BattleSimulation(catalog, setup);
            sim.EnemyUnits[0].Guard = 0;
            sim.EnemyUnits[0].GuardBrokenRemaining = 10.0;
            sim.PlayerUnits[0].Qi = 100;

            var events = new List<BattleEvent>();
            for (var i = 0; i < 40 && !sim.IsEnded; i++)
            {
                events.AddRange(sim.StepTick());
                var hit = events.OfType<DamageEvent>().FirstOrDefault(e => e.TagLabel == skill.Name && e.TargetUnitId == sim.EnemyUnits[0].RuntimeId);
                if (hit is not null) return hit.Amount;
            }
            return 0;
        }

        var normalDmg = MeasureFirstActiveHit(baseSkill);
        var bonusDmg = MeasureFirstActiveHit(customSkill);
        normalDmg.Should().BeGreaterThan(0);
        bonusDmg.Should().BeGreaterThan(normalDmg * 1.35);
    }

    [Fact]
    public void WorldCatalog_SignatureManualIds_ShouldBeLoadedFromJson()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);

        var tang = worldCat.GetFaction("fac_tang_clan");
        tang.SignatureManualIds.Should().NotBeEmpty();
        engine.GetFactionManualPool("fac_tang_clan").Should().BeEquivalentTo(tang.SignatureManualIds);
        engine.CrisisFactionId.Should().Be(worldCat.EndgameCrisis.FactionId);
        engine.CrisisFactionId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void TraitProgressionMod_ShouldDriveHallHeadCraftAndRecoveryFlags()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);

        progCat.GetTrait("trt_artisan").ProgressionMod.BoostsCraftDoubleAffixWhenHallHead.Should().BeTrue();
        progCat.GetTrait("trt_healer").ProgressionMod.ExtraHallHeadInjuryRecovery.Should().Be(1);
    }
}
