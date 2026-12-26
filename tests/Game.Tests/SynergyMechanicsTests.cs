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

    [Fact]
    public void Vanguard_Without_GuardCounter_Intercepts_SingleTarget_Backline_Hit()
    {
        var catalog = TestCatalogFixture.Load();
        var basicPassive = catalog.PassiveRules.First(p => p.Id == "pas_basic_focus").Id;
        var basicInternal = catalog.InternalArts.First(i => !i.Tags.Contains(CombatTag.Bleed) && !i.Tags.Contains(CombatTag.Poison)).Id;
        var frontDisc = catalog.Disciples[0].Id;
        var backDisc = catalog.Disciples[1].Id;
        var assassinDisc = catalog.Disciples[2].Id;
        var singleBacklineSkill = catalog.ActiveSkills.First(a => a.TargetRule == TargetRule.BacklineFirst && !a.IsAoE).Id;
        var neutralActive = catalog.ActiveSkills.First(a => !a.IsAoE && a.TargetRule == TargetRule.FrontlineFirst).Id;

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 2101,
            PlayerFormationId = "frm_tortoise",
            PlayerSlots =
            [
                new SlotAssignment
                {
                    DiscipleId = frontDisc,
                    Row = 0,
                    Col = 0,
                    Role = RoleTemplate.Vanguard,
                    ActiveSkillId = neutralActive,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                },
                new SlotAssignment
                {
                    DiscipleId = backDisc,
                    Row = 1,
                    Col = 0,
                    Role = RoleTemplate.Striker,
                    ActiveSkillId = neutralActive,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                }
            ],
            EnemyFormationId = "frm_spearhead",
            EnemySlots =
            [
                new SlotAssignment
                {
                    DiscipleId = assassinDisc,
                    Row = 1,
                    Col = 0,
                    Role = RoleTemplate.Assassin,
                    ActiveSkillId = singleBacklineSkill,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                }
            ]
        });

        var allEvents = new List<BattleEvent>();
        while (!sim.IsEnded)
        {
            allEvents.AddRange(sim.StepTick());
        }
        var result = sim.Result!;
        var frontReport = result.UnitReports.First(u => u.Team == TeamSide.Player && u.Name == catalog.GetDisciple(frontDisc).Name);
        var backReport = result.UnitReports.First(u => u.Team == TeamSide.Player && u.Name == catalog.GetDisciple(backDisc).Name);

        frontReport.InterceptedDamage.Should().BeGreaterThan(0);
        backReport.DamageTaken.Should().BeGreaterThan(0);
        result.SkillReports.Should().Contain(s =>
            s.Team == TeamSide.Player
            && s.SourceId == "innate_vanguard_cover"
            && s.TriggerCount > 0);
        result.SkillReports.Should().NotContain(s =>
            s.Team == TeamSide.Player && s.SourceId == "pas_guard_counter");

        // Verify exact ~35% / ~65% split on an intercepted single-target direct hit
        var coverHit = allEvents.OfType<DamageEvent>()
            .First(e => e.TagLabel == "援護" && e.SourceId == singleBacklineSkill);
        var companionHit = allEvents.OfType<DamageEvent>()
            .First(e => e.TimeSeconds == coverHit.TimeSeconds && e.SourceId == singleBacklineSkill && e.TagLabel != "援護");
        var ratio = coverHit.Amount / (coverHit.Amount + companionHit.Amount);
        ratio.Should().BeApproximately(0.35, 0.01);
    }

    [Fact]
    public void Vanguard_InnateCover_DoesNotIntercept_AoE()
    {
        var catalog = TestCatalogFixture.Load();
        var basicPassive = catalog.PassiveRules.First(p => p.Id == "pas_basic_focus").Id;
        var basicInternal = catalog.InternalArts.First().Id;
        var frontDisc = catalog.Disciples[0].Id;
        var backDisc = catalog.Disciples[1].Id;
        var enemyDisc = catalog.Disciples[2].Id;
        var aoeSkill = catalog.ActiveSkills.First(a => a.IsAoE).Id;
        var neutralActive = catalog.ActiveSkills.First(a => !a.IsAoE && a.TargetRule == TargetRule.FrontlineFirst).Id;

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 2102,
            PlayerFormationId = "frm_tortoise",
            PlayerSlots =
            [
                new SlotAssignment
                {
                    DiscipleId = frontDisc,
                    Row = 0,
                    Col = 0,
                    Role = RoleTemplate.Vanguard,
                    ActiveSkillId = neutralActive,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                },
                new SlotAssignment
                {
                    DiscipleId = backDisc,
                    Row = 1,
                    Col = 0,
                    Role = RoleTemplate.Striker,
                    ActiveSkillId = neutralActive,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                }
            ],
            EnemyFormationId = "frm_spearhead",
            EnemySlots =
            [
                new SlotAssignment
                {
                    DiscipleId = enemyDisc,
                    Row = 0,
                    Col = 0,
                    Role = RoleTemplate.Striker,
                    ActiveSkillId = aoeSkill,
                    InternalArtId = basicInternal,
                    PassiveRuleId = basicPassive
                }
            ]
        });

        var allEvents = new List<BattleEvent>();
        for (var i = 0; i < 60 && !sim.IsEnded; i++)
        {
            allEvents.AddRange(sim.StepTick());
        }

        // No innate_vanguard_cover event should come from an AoE skill hit
        allEvents.OfType<DamageEvent>()
            .Where(e => e.SourceId == aoeSkill && e.TagLabel == "援護")
            .Should().BeEmpty();
    }

    [Fact]
    public void Vanguard_With_GuardCounter_Still_Uses_Full_InterceptAndCounter()
    {
        var catalog = TestCatalogFixture.Load();
        var preset = catalog.PlayerPresets.Single(p => p.Id == "pre_counter");
        var stage = catalog.Stages.Single(s => s.Id == "stg_blood_cult");

        var sim = new BattleSimulation(catalog, new BattleSetup
        {
            Seed = 777,
            PlayerFormationId = preset.FormationId,
            PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        var result = sim.RunToCompletion();

        result.SkillReports.Should().Contain(r =>
            r.Team == TeamSide.Player
            && r.SourceId == "pas_guard_counter"
            && r.TriggerCount > 0
            && r.TotalDamage > 0);
    }

    [Fact]
    public void AnalyzePrep_Distinguishes_InnateVanguardCover_From_Unprotected()
    {
        var catalog = TestCatalogFixture.Load();
        var formation = catalog.GetFormation("frm_tortoise");
        var anyActive = catalog.ActiveSkills.First().Id;
        var anyInternal = catalog.InternalArts.First().Id;

        var slots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = "d_vanguard",
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Vanguard,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_basic_focus"
            },
            new()
            {
                DiscipleId = "d_back_covered",
                Row = 1,
                Col = 0,
                Role = RoleTemplate.Striker,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_basic_focus"
            },
            new()
            {
                DiscipleId = "d_back_open",
                Row = 1,
                Col = 1,
                Role = RoleTemplate.Striker,
                ActiveSkillId = anyActive,
                InternalArtId = anyInternal,
                PassiveRuleId = "pas_basic_focus"
            }
        };

        var names = new Dictionary<string, string>
        {
            ["d_vanguard"] = "謝星河",
            ["d_back_covered"] = "江玄機",
            ["d_back_open"] = "蕭景行"
        };

        var insight = BattleInsightAnalyzer.AnalyzePrep(
            catalog,
            formation,
            slots,
            formation,
            enemyThreatHints: [],
            avgDurationSeconds: 18.0,
            atRiskUnitNames: [],
            unitNameOverrides: names);

        insight.SynergyNotes.Should().Contain("前排擋護：謝星河→江玄機（擋35%單體）");
        insight.SynergyNotes.Should().NotContain(n => n.Contains("江玄機 後排無前排援護"));
        insight.SynergyNotes.Should().Contain("蕭景行 後排無前排援護");
    }

    [Fact]
    public void RecommendBestFormationId_Prefers_HigherTagSynergy()
    {
        var catalog = TestCatalogFixture.Load();
        var guardOrBreakActive = catalog.ActiveSkills
            .First(a => a.Tags.Contains(CombatTag.GuardBreak) || a.Tags.Contains(CombatTag.Combo) || a.Tags.Contains(CombatTag.Guard)).Id;
        var neutralInternal = catalog.InternalArts
            .First(i => !i.Tags.Contains(CombatTag.Detonate) && !i.Tags.Contains(CombatTag.Bleed)).Id;
        var basicPassive = catalog.PassiveRules.First(p => p.Id == "pas_basic_focus").Id;

        var slots = new List<SlotAssignment>
        {
            new()
            {
                DiscipleId = catalog.Disciples[0].Id,
                Row = 0,
                Col = 0,
                Role = RoleTemplate.Vanguard,
                ActiveSkillId = guardOrBreakActive,
                InternalArtId = neutralInternal,
                PassiveRuleId = basicPassive
            },
            new()
            {
                DiscipleId = catalog.Disciples[1].Id,
                Row = 1,
                Col = 0,
                Role = RoleTemplate.Striker,
                ActiveSkillId = guardOrBreakActive,
                InternalArtId = neutralInternal,
                PassiveRuleId = basicPassive
            }
        };

        var recommended = BattleInsightAnalyzer.RecommendBestFormationId(catalog, slots);
        recommended.Should().BeOneOf("frm_spearhead", "frm_tortoise");
        recommended.Should().NotBe("frm_blood_circle");
    }
}
