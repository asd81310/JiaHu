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

public class CombatScalingBalanceTests(ITestOutputHelper output)
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, WorldCatalog WorldCat, DiscipleProgressionService ProgSvc, BattleAdapter Adapter, CampaignEngine Engine) CreateFixture()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice02_04_world.json"), battleCat, progCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        return (battleCat, progCat, worldCat, progSvc, adapter, engine);
    }

    private static List<CustomBattleUnitSpec> BuildScaledPresetTeam(
        GameCatalog cat,
        TeamPresetDef preset,
        double realmMultiplier)
    {
        var spdScale = Math.Min(1.25, 1.0 + (realmMultiplier - 1.0) * 0.25);
        var guardScale = Math.Min(1.5, 1.0 + (realmMultiplier - 1.0) * 0.4);
        var result = new List<CustomBattleUnitSpec>(preset.Slots.Count);
        foreach (var slot in preset.Slots)
        {
            var tpl = cat.GetDisciple(slot.DiscipleId);
            var act = cat.GetActiveSkill(slot.ActiveSkillId);
            var art = cat.GetInternalArt(slot.InternalArtId);
            var pas = cat.GetPassiveRule(slot.PassiveRuleId);
            result.Add(new CustomBattleUnitSpec(
                DiscipleId: tpl.Id,
                Name: tpl.Name,
                Title: tpl.Title,
                Row: slot.Row,
                Col: slot.Col,
                Role: slot.Role,
                MaxHp: Math.Round(tpl.MaxHp * realmMultiplier + art.HpBonus, 1),
                Atk: Math.Round(tpl.Atk * realmMultiplier + art.AtkBonus, 1),
                Def: Math.Round(tpl.Def * realmMultiplier + art.DefBonus, 1),
                Speed: Math.Round(tpl.Speed * spdScale + art.SpeedBonus, 1),
                MaxGuard: Math.Round(tpl.MaxGuard * guardScale, 1),
                MaxQi: tpl.MaxQi,
                ActiveSkill: act,
                InternalArt: art,
                PassiveRule: pas,
                ActiveSkillPowerMult: 1.0,
                ExtraPassiveRules: [],
                Tactic: slot.Tactic,
                PowerScale: realmMultiplier));
        }

        return result;
    }

    [Fact]
    public void DoTAndDetonateFormulas_ShouldScaleWithRealmAndAvoidDoubleSuddenDeath()
    {
        var (battleCat, _, _, _, _, _) = CreateFixture();
        var cfg = battleCat.CombatScaling;
        var act = battleCat.GetActiveSkill("act_basic_sword");
        var art = battleCat.GetInternalArt("int_basic_breath");
        var pas = battleCat.GetPassiveRule("pas_basic_footwork");

        BattleUnit MakeUnit(double powerScale, double atk) => new()
        {
            RuntimeId = "U1",
            DiscipleId = "d1",
            Name = "測者",
            Title = "",
            Team = TeamSide.Player,
            Row = 0,
            Col = 0,
            Role = RoleTemplate.Striker,
            MaxHp = 650 * powerScale,
            Hp = 650 * powerScale,
            Atk = atk,
            Def = 30,
            Speed = 50,
            MaxGuard = 100,
            Guard = 100,
            MaxQi = 100,
            Qi = 20,
            EquippedActive = act,
            EquippedInternal = art,
            EquippedPassive = pas,
            PowerScale = powerScale
        };

        var r1 = MakeUnit(1.0, 68);
        var r6 = MakeUnit(2.25, 68 * 2.25);

        using (new AssertionScope())
        {
            BattleCombatFormulas.ComputeBleedTickDamage(3, r6, 0.0, cfg)
                .Should().BeApproximately(BattleCombatFormulas.ComputeBleedTickDamage(3, r1, 0.0, cfg) * 2.25, 0.01);
            BattleCombatFormulas.ComputePoisonTickDamage(3, r6, 0.0, cfg)
                .Should().BeApproximately(BattleCombatFormulas.ComputePoisonTickDamage(3, r1, 0.0, cfg) * 2.25, 0.01);
            BattleCombatFormulas.ComputeInternalInjuryBacklash(2, r6, cfg)
                .Should().BeApproximately(BattleCombatFormulas.ComputeInternalInjuryBacklash(2, r1, cfg) * 2.25, 0.01);
            BattleCombatFormulas.ComputeDetonateDamage(4, 48.0, r6, 0.3, cfg)
                .Should().BeApproximately(BattleCombatFormulas.ComputeDetonateDamage(4, 48.0, r1, 0.3, cfg) * 2.25, 0.01);
        }

        // Verify no double SuddenDeath scaling past 45s on bleed tick
        var setup = new BattleSetup
        {
            Seed = 42,
            PlayerFormationId = battleCat.Formations[0].Id,
            EnemyFormationId = battleCat.Formations[0].Id,
            CustomPlayerUnits = [new CustomBattleUnitSpec("p1", "施血者", "", 0, 0, RoleTemplate.Striker, 5000, 68, 50, 10, 200, 100, act, art, pas, PowerScale: 1.0)],
            CustomEnemyUnits = [new CustomBattleUnitSpec("e1", "靶標", "", 0, 0, RoleTemplate.Vanguard, 5000, 1, 50, 10, 200, 100, act, art, pas, PowerScale: 1.0)]
        };
        var sim = new BattleSimulation(battleCat, setup);
        sim.TrySetStance(TeamSide.Player, StanceType.Spread); // neutral offensive multiplier (1.0x)
        sim.TrySetStance(TeamSide.Enemy, StanceType.Spread);  // neutral defensive multiplier (1.0x)

        // Advance to 45.9s so next tick (46.0s) triggers both SuddenDeath (step 1 => 1.15x) and bleed DoT
        while (sim.ElapsedSeconds < 45.9 && !sim.IsEnded)
        {
            sim.StepTick();
        }
        sim.EnemyUnits[0].BleedStacks = 4;
        sim.EnemyUnits[0].LastBleedApplier = sim.PlayerUnits[0];
        var events = sim.StepTick();

        var bleedHit = events.OfType<DamageEvent>()
            .Should().ContainSingle(e => e.SourceId == BattleCombatFormulas.DotBleedSourceId)
            .Which;

        var formBonus = battleCat.Formations[0].BleedDamageBonus;
        var expectedSingleSuddenDeath = Math.Round(4 * cfg.BleedBasePerStack * (1.0 + formBonus) * 1.15, 2);
        bleedHit.Amount.Should().BeApproximately(expectedSingleSuddenDeath, 0.1,
            "SuddenDeath multiplier should be applied exactly once inside ApplyDirectDamage, never doubled");
    }

    [Fact]
    public void CommanderSkills_ShouldScaleDynamicallyWithTeamRealmMultiplier()
    {
        var (battleCat, _, _, _, _, _) = CreateFixture();
        var preset = battleCat.PlayerPresets[0];

        BattleSimulation CreateSim(double realmScale) => new(battleCat, new BattleSetup
        {
            Seed = 777,
            PlayerFormationId = preset.FormationId,
            EnemyFormationId = preset.FormationId,
            CustomPlayerUnits = BuildScaledPresetTeam(battleCat, preset, realmScale),
            CustomEnemyUnits = BuildScaledPresetTeam(battleCat, preset, 1.0)
        });

        var simR1 = CreateSim(1.0);
        var simR5 = CreateSim(1.9);

        var (dmgR1, guardR1) = BattleCombatFormulas.ComputeCommanderSwordsEffect(simR1.PlayerUnits, battleCat.CombatScaling);
        var (dmgR5, guardR5) = BattleCombatFormulas.ComputeCommanderSwordsEffect(simR5.PlayerUnits, battleCat.CombatScaling);
        var (healR1, grR1) = BattleCombatFormulas.ComputeCommanderBellEffect(simR1.PlayerUnits, battleCat.CombatScaling);
        var (healR5, grR5) = BattleCombatFormulas.ComputeCommanderBellEffect(simR5.PlayerUnits, battleCat.CombatScaling);

        using (new AssertionScope())
        {
            dmgR5.Should().BeGreaterThan(dmgR1 * 1.65);
            guardR5.Should().BeGreaterThan(guardR1 * 1.65);
            healR5.Should().BeGreaterThan(healR1 * 1.65);
            grR5.Should().BeGreaterThan(grR1 * 1.65);
            simR5.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.TenThousandSwords)
                .Should().Contain($"{dmgR5:0}").And.Contain($"{guardR5:0}");
            simR5.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.MountainBell)
                .Should().Contain($"{healR5:0}").And.Contain($"{grR5:0}");
        }
    }

    [Fact]
    public void ShieldAbsorption_ShouldTrackShieldAbsorbedAndConserveDamageAccounting()
    {
        var (battleCat, _, _, _, _, _) = CreateFixture();
        var internalPreset = battleCat.PlayerPresets.Single(p => p.Id == "pre_internal");
        var breakPreset = battleCat.PlayerPresets.Single(p => p.Id == "pre_break");

        var result = new BattleSimulation(battleCat, new BattleSetup
        {
            Seed = 20261,
            PlayerFormationId = breakPreset.FormationId,
            EnemyFormationId = internalPreset.FormationId,
            CustomPlayerUnits = BuildScaledPresetTeam(battleCat, breakPreset, 1.38),
            CustomEnemyUnits = BuildScaledPresetTeam(battleCat, internalPreset, 1.38)
        }).RunToCompletion();

        var playerSkillDmg = result.SkillReports.Where(s => s.Team == TeamSide.Player).Sum(s => s.TotalDamage);
        var playerUnitDmg = result.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.DamageDealt);
        var enemyTakenDmg = result.UnitReports.Where(u => u.Team == TeamSide.Enemy).Sum(u => u.DamageTaken);
        var enemyShieldAbsorbed = result.UnitReports.Where(u => u.Team == TeamSide.Enemy).Sum(u => u.ShieldAbsorbed);

        using (new AssertionScope())
        {
            enemyShieldAbsorbed.Should().BePositive("shield-focused archetype should absorb incoming damage with shields");
            playerSkillDmg.Should().BeApproximately(playerUnitDmg, 1.0,
                "skill damage report must match unit damage dealt even when hits are absorbed by shield");
            playerSkillDmg.Should().BeApproximately(enemyTakenDmg, 1.0,
                "total damage dealt by player must equal total incoming damage taken by enemy including shield absorption");
        }
    }

    [Fact]
    public void AntiHardcode_InterceptAnalyzerAndStarterDraft_ShouldBeDataDriven()
    {
        var (battleCat, _, _, _, _, engine) = CreateFixture();

        // 1. Custom intercept passive with non-standard ID should still be detected by BattleInsightAnalyzer
        var customIntercept = new PassiveRuleDef
        {
            Id = "pas_custom_iron_wall",
            Name = "玄鐵護衛訣",
            Tier = MartialTier.Advanced,
            Tags = [CombatTag.Guard, CombatTag.Counter],
            Trigger = TriggerType.OnAllyBacklineAttacked,
            Condition = new ConditionDef(ConditionType.SameColumnFrontlineAlive),
            Effect = new EffectDef(EffectType.InterceptAndCounter, Value: 0.5, SecondaryValue: 0.8)
        };
        battleCat.PassiveRules.Add(customIntercept);
        battleCat.RebuildIndexes();

        var soloSlot = new SlotAssignment
        {
            DiscipleId = battleCat.Disciples[0].Id,
            Row = 1,
            Col = 0,
            Role = RoleTemplate.Vanguard,
            ActiveSkillId = battleCat.ActiveSkills[0].Id,
            InternalArtId = battleCat.InternalArts[0].Id,
            PassiveRuleId = customIntercept.Id
        };
        var warnings = BattleInsightAnalyzer.AnalyzeSlotWarnings(battleCat, soloSlot, [soloSlot]);
        warnings.Should().Contain(w => w.Contains("玄鐵護衛訣") && w.Contains("無法觸發"));

        // 2. Starter draft picks only MartialTier.Basic skills dynamically from catalog
        var pool = engine.GenerateStarterDisciplePool(seed: 12345, count: 8);
        pool.Should().HaveCount(8);
        pool.Should().OnlyContain(d =>
            battleCat.GetActiveSkill(d.Loadout.ActiveSkillId).Tier == MartialTier.Basic
            && battleCat.GetInternalArt(d.Loadout.InternalArtId).Tier == MartialTier.Basic
            && battleCat.GetPassiveRule(d.Loadout.PassiveRuleId).Tier == MartialTier.Basic);
    }

    [Theory]
    [InlineData("realm_1", 1.0)]
    [InlineData("realm_5", 1.9)]
    public void SixArchetypes_SameRealmRoundRobin_ShouldBeBalancedAndStallFree(string realmId, double realmMultiplier)
    {
        var (battleCat, _, _, _, _, _) = CreateFixture();
        var presets = battleCat.PlayerPresets;
        presets.Should().HaveCount(6);

        var wins = presets.ToDictionary(p => p.Id, _ => 0);
        var games = presets.ToDictionary(p => p.Id, _ => 0);
        const int seedsPerPair = 3;

        foreach (var a in presets)
        {
            foreach (var b in presets)
            {
                if (a.Id == b.Id) continue;
                for (var s = 1; s <= seedsPerPair; s++)
                {
                    var seed = DeterministicSeed.Derive(9001, $"{realmId}_{a.Id}_vs_{b.Id}", s);
                    var res = new BattleSimulation(battleCat, new BattleSetup
                    {
                        Seed = seed,
                        PlayerFormationId = a.FormationId,
                        EnemyFormationId = b.FormationId,
                        CustomPlayerUnits = BuildScaledPresetTeam(battleCat, a, realmMultiplier),
                        CustomEnemyUnits = BuildScaledPresetTeam(battleCat, b, realmMultiplier)
                    }).RunToCompletion();

                    res.DurationSeconds.Should().BePositive().And.BeLessThan(85.0,
                        $"{a.Name} vs {b.Name} at {realmId} should conclude crisply without stalling");
                    res.UnitReports.Should().NotContain(u => double.IsNaN(u.DamageDealt) || u.DamageDealt < 0);
                    res.SkillReports.Should().NotContain(sk => double.IsNaN(sk.TotalDamage) || sk.TotalDamage < 0);

                    games[a.Id]++;
                    games[b.Id]++;
                    if (res.Winner == TeamSide.Player) wins[a.Id]++;
                    else wins[b.Id]++;
                }
            }
        }

        output.WriteLine($"=== Six-Archetype Same-Realm Round-Robin ({realmId}, x{realmMultiplier:F2}) ===");
        using var scope = new AssertionScope();
        foreach (var p in presets)
        {
            var rate = games[p.Id] > 0 ? (double)wins[p.Id] / games[p.Id] * 100.0 : 0.0;
            output.WriteLine($"  {p.Name,-10}: {wins[p.Id],2}/{games[p.Id],2} ({rate,5:F1}%)");
            wins[p.Id].Should().BePositive($"{p.Name} should win at least one matchup at {realmId}");
            rate.Should().BeLessThan(100.0, $"{p.Name} should not sweep 100% of matchups at {realmId}");
        }
    }
}
