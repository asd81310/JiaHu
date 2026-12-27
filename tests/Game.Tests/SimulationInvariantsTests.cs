using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;
using Xunit.Abstractions;

namespace Game.Tests;

public class SimulationInvariantsTests(ITestOutputHelper output)
{
    [Fact]
    public void Simulation_WithSameSeed_ShouldBeDeterministic()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets[1];
        var stage = catalog.Stages[1];

        BattleSetup CreateSetup() => new()
        {
            Seed = 99991,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        };

        var r1 = new BattleSimulation(catalog, CreateSetup()).RunToCompletion();
        var r2 = new BattleSimulation(catalog, CreateSetup()).RunToCompletion();

        r1.Winner.Should().Be(r2.Winner);
        r1.TotalTicks.Should().Be(r2.TotalTicks);
        r1.DurationSeconds.Should().Be(r2.DurationSeconds);
        r1.UnitReports.Should().BeEquivalentTo(r2.UnitReports);
        r1.SkillReports.Should().BeEquivalentTo(r2.SkillReports);
    }

    [Fact]
    public void Simulation_AccountingInvariant_ShouldMatchSkillAndUnitTotals()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets[0];
        var stage = catalog.Stages[2];

        var result = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 5150,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        }).RunToCompletion();

        var playerSkillDamage = result.SkillReports.Where(s => s.Team == TeamSide.Player).Sum(s => s.TotalDamage);
        var playerUnitDamage = result.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.DamageDealt);
        var enemyDamageTaken = result.UnitReports.Where(u => u.Team == TeamSide.Enemy).Sum(u => u.DamageTaken);

        playerSkillDamage.Should().BeApproximately(playerUnitDamage, 1.0);
        playerSkillDamage.Should().BeApproximately(enemyDamageTaken, 1.0);
    }

    [Fact]
    public void HeadlessBalanceSweep_180Battles_ShouldCompleteCleanlyAndCrisply()
    {
        var catalog = TestCatalogFixture.Load();
        const int seedsPerMatchup = 20;

        foreach (var preset in catalog.PlayerPresets)
        {
            var totalWins = 0;
            var totalMatches = 0;
            var perStageSummary = new List<string>();

            foreach (var stage in catalog.Stages)
            {
                var wins = 0;
                double totalDuration = 0;

                for (var seed = 1; seed <= seedsPerMatchup; seed++)
                {
                    var result = new BattleSimulation(catalog, new BattleSetup
                    {
                        Seed = seed * 37 + stage.Id.GetHashCode() & 0xFFFF,
                        PlayerFormationId = preset.FormationId,
                        PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
                        EnemyFormationId = stage.EnemyTeam.FormationId,
                        EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
                    }).RunToCompletion();

                    result.DurationSeconds.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(85.0);
                    result.UnitReports.Should().NotContain(u => double.IsNaN(u.DamageDealt) || u.DamageDealt < 0);
                    result.SkillReports.Should().NotContain(s => double.IsNaN(s.TotalDamage) || s.TotalDamage < 0);

                    if (result.Winner == TeamSide.Player) wins++;
                    totalDuration += result.DurationSeconds;
                    totalMatches++;
                }

                totalWins += wins;
                perStageSummary.Add($"{stage.Id}: {wins}/{seedsPerMatchup} ({totalDuration / seedsPerMatchup:F1}s avg)");
            }

            output.WriteLine($"[{preset.Name}] Total {totalWins}/{totalMatches} | {string.Join(", ", perStageSummary)}");
            totalWins.Should().BeGreaterThan(0, $"preset {preset.Name} should be able to win at least some matchups");
        }
    }

    [Fact]
    public void GetStanceEffectSummary_ShouldReturnAccurateDescriptionsForAllStances()
    {
        foreach (var stance in Enum.GetValues<StanceType>())
        {
            var summary = BattleSimulation.GetStanceEffectSummary(stance);
            summary.Should().NotBeNullOrWhiteSpace();
        }

        BattleSimulation.GetStanceEffectSummary(StanceType.Assault).Should().Be("傷害 +18%、防禦 -12%");
        BattleSimulation.GetStanceEffectSummary(StanceType.Guard).Should().Be("傷害 -10%、防禦 +22%、反擊傷害 +25%");
        BattleSimulation.GetStanceEffectSummary(StanceType.Spread).Should().Be("行動速度 +10%、承受群攻傷害 -30%");
    }

    [Fact]
    public void GetCommanderSkillEffectSummary_ShouldReturnAccurateDescriptionsForAllSkills()
    {
        foreach (var skill in Enum.GetValues<CommanderSkillType>())
        {
            var summary = BattleSimulation.GetCommanderSkillEffectSummary(skill);
            summary.Should().NotBeNullOrWhiteSpace();
        }

        BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.TenThousandSwords)
            .Should().Be("氣勢 100% 施展：全體敵方 120 傷害與 40 削韌（群攻，隨境界成長）");
        BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.MountainBell)
            .Should().Be("氣勢 100% 施展：全體我方回復 180 氣血與 60 韌性（隨境界成長）");
    }
}
