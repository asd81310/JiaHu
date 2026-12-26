using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;

namespace Game.Tests;

public class SynergyMechanicsTests
{
    [Fact]
    public void BleedDetonatePreset_ShouldTriggerBloodDetonateAndDealTrueDamage()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets.Single(p => p.Id == "pre_bleed");
        var stage = catalog.Stages[0];

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 2026,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        var result = sim.RunToCompletion();

        result.SkillReports.Should().Contain(r =>
            r.Team == TeamSide.Player
            && r.SourceId == "pas_bleed_detonate"
            && r.TriggerCount > 0
            && r.TotalDamage > 0);
    }

    [Fact]
    public void GuardBreakPreset_ShouldBreakGuardAndTriggerComboChase()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets.Single(p => p.Id == "pre_break");
        var stage = catalog.Stages[0];

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 42,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        var result = sim.RunToCompletion();

        result.UnitReports.Where(u => u.Team == TeamSide.Player)
            .Sum(u => u.GuardBreaksCaused)
            .Should().BeGreaterThan(0);

        result.SkillReports.Should().Contain(r =>
            r.Team == TeamSide.Player
            && r.SourceId == "pas_combo_chase"
            && r.TriggerCount > 0
            && r.TotalDamage > 0);
    }

    [Fact]
    public void CounterPreset_ShouldInterceptBacklineDamageAndCounterAttack()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets.Single(p => p.Id == "pre_counter");
        var stage = catalog.Stages.Single(s => s.Id == "stg_blood_cult"); // has backline-targeting assassins

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 777,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        var result = sim.RunToCompletion();

        result.UnitReports.Where(u => u.Team == TeamSide.Player)
            .Sum(u => u.InterceptedDamage)
            .Should().BeGreaterThan(0);

        result.SkillReports.Should().Contain(r =>
            r.Team == TeamSide.Player
            && r.SourceId == "pas_guard_counter"
            && r.TriggerCount > 0
            && r.TotalDamage > 0);
    }

    [Fact]
    public void CommanderControls_ShouldChangeStanceAndCastMomentumSkill()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets[0];
        var stage = catalog.Stages[0];

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 1001,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        var stanceEvents = new List<BattleEvent>();
        sim.TrySetStance(TeamSide.Player, StanceType.Guard, stanceEvents).Should().BeTrue();
        sim.PlayerStance.Should().Be(StanceType.Guard);
        sim.TrySetStance(TeamSide.Player, StanceType.Spread).Should().BeFalse("cooldown should be active");
        stanceEvents.Should().ContainSingle(e => e is StanceChangedEvent);

        // Advance until player momentum reaches 100
        while (!sim.IsEnded && sim.PlayerMomentum < 100.0)
        {
            sim.StepTick();
        }

        if (!sim.IsEnded)
        {
            var castEvents = new List<BattleEvent>();
            sim.TryCastCommanderSkill(TeamSide.Player, CommanderSkillType.TenThousandSwords, castEvents).Should().BeTrue();
            sim.PlayerMomentum.Should().Be(0.0);
            castEvents.Should().Contain(e => e is CommanderSkillEvent);
            castEvents.Should().Contain(e => e is DamageEvent && ((DamageEvent)e).SourceId == "cmd_swords");
        }
    }
}
