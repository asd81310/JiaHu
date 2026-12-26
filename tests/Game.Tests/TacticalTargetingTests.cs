using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;

namespace Game.Tests;

public class TacticalTargetingTests
{
    private static BattleUnit MakeUnit(
        string id,
        TeamSide team,
        int row,
        int col,
        RoleTemplate role,
        TacticCondition tactic = TacticCondition.Default,
        double hp = 500,
        double maxHp = 500,
        ActiveSkillDef? active = null,
        PassiveRuleDef? passive = null) => new()
    {
        RuntimeId = id,
        DiscipleId = id,
        Name = id,
        Title = "",
        Team = team,
        Row = row,
        Col = col,
        Role = role,
        Tactic = tactic,
        Hp = hp,
        MaxHp = maxHp,
        Atk = 60,
        Def = 20,
        Speed = 50,
        MaxGuard = 80,
        Guard = 80,
        MaxQi = 100,
        Qi = 20,
        EquippedActive = active ?? new ActiveSkillDef { Id = "act_stub", Name = "Stub", QiCost = 100, TargetRule = TargetRule.FrontlineFirst },
        EquippedInternal = new InternalArtDef { Id = "int_stub", Name = "Stub" },
        EquippedPassive = passive ?? new PassiveRuleDef { Id = "pas_stub", Name = "Stub" }
    };

    [Fact]
    public void BasicAttack_RespectsPreferBacklineAndPreferLowestHp()
    {
        TargetSelector.GetBasicAttackTargetRule(RoleTemplate.Striker, TacticCondition.Default)
            .Should().Be(TargetRule.FrontlineFirst);
        TargetSelector.GetBasicAttackTargetRule(RoleTemplate.Striker, TacticCondition.PreferBackline)
            .Should().Be(TargetRule.BacklineFirst);
        TargetSelector.GetBasicAttackTargetRule(RoleTemplate.Striker, TacticCondition.PreferLowestHp)
            .Should().Be(TargetRule.LowestHp);

        var catalog = TestCatalogFixture.Load();
        var player = new CustomBattleUnitSpec(
            DiscipleId: "p_striker",
            Name: "強攻測試",
            Title: "",
            Row: 0,
            Col: 0,
            Role: RoleTemplate.Striker,
            MaxHp: 600,
            Atk: 80,
            Def: 20,
            Speed: 120,
            MaxGuard: 80,
            MaxQi: 100,
            ActiveSkill: catalog.GetActiveSkill("act_iron_sweep"),
            InternalArt: catalog.InternalArts[0],
            PassiveRule: catalog.PassiveRules[0],
            Tactic: TacticCondition.PreferBackline);

        var enemyFront = new CustomBattleUnitSpec(
            DiscipleId: "e_front",
            Name: "敵前排",
            Title: "",
            Row: 0,
            Col: 0,
            Role: RoleTemplate.Vanguard,
            MaxHp: 900,
            Atk: 10,
            Def: 20,
            Speed: 10,
            MaxGuard: 80,
            MaxQi: 100,
            ActiveSkill: catalog.GetActiveSkill("act_iron_sweep"),
            InternalArt: catalog.InternalArts[0],
            PassiveRule: catalog.PassiveRules[0]);

        var enemyBack = new CustomBattleUnitSpec(
            DiscipleId: "e_back",
            Name: "敵後排",
            Title: "",
            Row: 1,
            Col: 0,
            Role: RoleTemplate.Assassin,
            MaxHp: 500,
            Atk: 10,
            Def: 10,
            Speed: 10,
            MaxGuard: 60,
            MaxQi: 100,
            ActiveSkill: catalog.GetActiveSkill("act_iron_sweep"),
            InternalArt: catalog.InternalArts[0],
            PassiveRule: catalog.PassiveRules[0]);

        var setup = new BattleSetup
        {
            Seed = 42,
            PlayerFormationId = "frm_spearhead",
            EnemyFormationId = "frm_tortoise",
            CustomPlayerUnits = [player],
            CustomEnemyUnits = [enemyFront, enemyBack]
        };

        var sim = new BattleSimulation(catalog, setup);
        UnitActedEvent? firstPlayerBasic = null;
        for (var i = 0; i < 40 && firstPlayerBasic is null; i++)
        {
            var events = sim.StepTick();
            firstPlayerBasic = events
                .OfType<UnitActedEvent>()
                .FirstOrDefault(e => e.Team == TeamSide.Player && !e.IsActiveSkill);
        }

        firstPlayerBasic.Should().NotBeNull("player striker should execute an opening basic attack");
        var backUnit = sim.EnemyUnits.Single(u => u.Row == 1 && u.Col == 0);
        firstPlayerBasic!.TargetIds.Should().Contain(backUnit.RuntimeId);
    }

    [Fact]
    public void PreferBackline_OnEnemyRowSkill_SweepsBackRowInsteadOfSingleTarget()
    {
        var catalog = TestCatalogFixture.Load();
        var cloudPierce = catalog.GetActiveSkill("act_cloud_pierce");
        cloudPierce.TargetRule.Should().Be(TargetRule.EnemyRow);

        var resolved = TargetSelector.ResolveActiveTargetRule(cloudPierce.TargetRule, TacticCondition.PreferBackline);
        resolved.Should().Be(TargetRule.EnemyRow);

        var actor = MakeUnit("P_0", TeamSide.Player, 0, 1, RoleTemplate.Striker, TacticCondition.PreferBackline, active: cloudPierce);
        var eFront0 = MakeUnit("E_0", TeamSide.Enemy, 0, 0, RoleTemplate.Vanguard);
        var eFront1 = MakeUnit("E_1", TeamSide.Enemy, 0, 1, RoleTemplate.Vanguard);
        var eBack0 = MakeUnit("E_2", TeamSide.Enemy, 1, 0, RoleTemplate.Assassin);
        var eBack1 = MakeUnit("E_3", TeamSide.Enemy, 1, 2, RoleTemplate.Support);

        var targets = TargetSelector.SelectTargets(
            actor,
            resolved,
            [actor],
            [eFront0, eFront1, eBack0, eBack1],
            preferBackRow: true);

        targets.Should().HaveCount(2);
        targets.Select(t => t.RuntimeId).Should().BeEquivalentTo(["E_2", "E_3"]);
    }

    [Fact]
    public void PreferLowestHp_OnEnemyRowSkill_PreservesRowTargets()
    {
        var catalog = TestCatalogFixture.Load();
        var ironSweep = catalog.GetActiveSkill("act_iron_sweep");
        ironSweep.TargetRule.Should().Be(TargetRule.EnemyRow);

        var resolved = TargetSelector.ResolveActiveTargetRule(ironSweep.TargetRule, TacticCondition.PreferLowestHp);
        resolved.Should().Be(TargetRule.EnemyRow);

        var actor = MakeUnit("P_0", TeamSide.Player, 0, 0, RoleTemplate.Vanguard, TacticCondition.PreferLowestHp, active: ironSweep);
        var eFront0 = MakeUnit("E_0", TeamSide.Enemy, 0, 0, RoleTemplate.Vanguard, hp: 400, maxHp: 500);
        var eFront1 = MakeUnit("E_1", TeamSide.Enemy, 0, 1, RoleTemplate.Vanguard, hp: 450, maxHp: 500);
        var eBackLow = MakeUnit("E_2", TeamSide.Enemy, 1, 2, RoleTemplate.Assassin, hp: 50, maxHp: 500);

        var targets = TargetSelector.SelectTargets(
            actor,
            resolved,
            [actor],
            [eFront0, eFront1, eBackLow],
            preferBackRow: false);

        targets.Should().HaveCount(2);
        targets.Select(t => t.RuntimeId).Should().BeEquivalentTo(["E_0", "E_1"]);
    }

    [Fact]
    public void ComputeOpeningTargetPreviews_DetectsUnprotectedBacklineThreat()
    {
        var catalog = TestCatalogFixture.Load();
        var ironFist = catalog.Disciples.First(d => d.Name == "鐵臂王五").Id;
        var poisonArrow = catalog.Disciples.First(d => d.Name == "毒箭陳六").Id;

        var enemySlots = new List<SlotAssignment>
        {
            new() { DiscipleId = ironFist, Row = 0, Col = 0, Role = RoleTemplate.Vanguard, ActiveSkillId = "act_iron_sweep", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" },
            new() { DiscipleId = poisonArrow, Row = 1, Col = 0, Role = RoleTemplate.Assassin, ActiveSkillId = "act_rapid_sword", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" },
            new() { DiscipleId = poisonArrow, Row = 1, Col = 2, Role = RoleTemplate.Assassin, ActiveSkillId = "act_rapid_sword", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" }
        };

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "p_guard", Row = 0, Col = 0, Role = RoleTemplate.Vanguard, ActiveSkillId = "act_iron_sweep", InternalArtId = "int_balance_heart", PassiveRuleId = BattleInsightAnalyzer.GuardInterceptPassiveId },
            new() { DiscipleId = "p_back_safe", Row = 1, Col = 0, Role = RoleTemplate.Support, ActiveSkillId = "act_iron_sweep", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" },
            new() { DiscipleId = "p_back_exposed", Row = 1, Col = 2, Role = RoleTemplate.Striker, ActiveSkillId = "act_iron_sweep", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" }
        };

        var names = new Dictionary<string, string>
        {
            ["p_guard"] = "謝星河",
            ["p_back_safe"] = "江玄機",
            ["p_back_exposed"] = "沈斷秋"
        };

        var previews = TargetSelector.ComputeOpeningTargetPreviews(catalog, playerSlots, enemySlots, names);

        var snipeExposed = previews.Single(p => p.AttackerTeam == TeamSide.Enemy && p.AttackerRow == 1 && p.AttackerCol == 2);
        snipeExposed.PrimaryTargetName.Should().Be("沈斷秋");
        snipeExposed.IsTargetingBackline.Should().BeTrue();
        snipeExposed.IsCoveredByFrontline.Should().BeFalse();

        var snipeCovered = previews.Single(p => p.AttackerTeam == TeamSide.Enemy && p.AttackerRow == 1 && p.AttackerCol == 0);
        snipeCovered.PrimaryTargetName.Should().Be("江玄機");
        snipeCovered.IsTargetingBackline.Should().BeTrue();
        snipeCovered.IsCoveredByFrontline.Should().BeTrue();
    }

    [Fact]
    public void AnalyzePrep_WithEnemySlots_WarnsAboutDirectBacklineSnipe()
    {
        var catalog = TestCatalogFixture.Load();
        var formation = catalog.GetFormation("frm_spearhead");
        var enemyFormation = catalog.GetFormation("frm_tortoise");
        var poisonArrow = catalog.Disciples.First(d => d.Name == "毒箭陳六").Id;

        var playerSlots = new List<SlotAssignment>
        {
            new() { DiscipleId = "p_back_exposed", Row = 1, Col = 2, Role = RoleTemplate.Striker, ActiveSkillId = "act_iron_sweep", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" }
        };
        var enemySlots = new List<SlotAssignment>
        {
            new() { DiscipleId = poisonArrow, Row = 1, Col = 2, Role = RoleTemplate.Assassin, ActiveSkillId = "act_rapid_sword", InternalArtId = "int_balance_heart", PassiveRuleId = "pas_iron_skin" }
        };
        var names = new Dictionary<string, string> { ["p_back_exposed"] = "沈斷秋" };

        var withoutEnemy = BattleInsightAnalyzer.AnalyzePrep(
            catalog, formation, playerSlots, enemyFormation, [], 15.0, [], names);
        withoutEnemy.SynergyNotes.Should().NotContain(n => n.Contains("直接鎖定"));

        var withEnemy = BattleInsightAnalyzer.AnalyzePrep(
            catalog, formation, playerSlots, enemyFormation, [], 15.0, [], names, enemySlots);
        withEnemy.SynergyNotes.First().Should().Contain("沈斷秋");
        withEnemy.SynergyNotes.First().Should().Contain("毒箭陳六");
        withEnemy.SynergyNotes.First().Should().Contain("直接鎖定（無援護）");
    }

    [Fact]
    public void ResolveActiveTargetRule_PreservesAoEAndSupportRules()
    {
        foreach (var tactic in new[] { TacticCondition.Default, TacticCondition.PreferBackline, TacticCondition.PreferLowestHp })
        {
            TargetSelector.ResolveActiveTargetRule(TargetRule.AllEnemies, tactic).Should().Be(TargetRule.AllEnemies);
            TargetSelector.ResolveActiveTargetRule(TargetRule.Self, tactic).Should().Be(TargetRule.Self);
            TargetSelector.ResolveActiveTargetRule(TargetRule.AllAllies, tactic).Should().Be(TargetRule.AllAllies);
            TargetSelector.ResolveActiveTargetRule(TargetRule.Attacker, tactic).Should().Be(TargetRule.Attacker);
            TargetSelector.ResolveActiveTargetRule(TargetRule.EnemyRow, tactic).Should().Be(TargetRule.EnemyRow);
        }

        TargetSelector.ResolveActiveTargetRule(TargetRule.FrontlineFirst, TacticCondition.PreferBackline)
            .Should().Be(TargetRule.BacklineFirst);
        TargetSelector.ResolveActiveTargetRule(TargetRule.FrontlineFirst, TacticCondition.PreferLowestHp)
            .Should().Be(TargetRule.LowestHp);
    }
}
