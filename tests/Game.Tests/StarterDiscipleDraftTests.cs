using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class StarterDiscipleDraftTests
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        NarrativeCatalog NarrCat,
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
        return (battleCat, progCat, worldCat, narrCat, progSvc, engine);
    }

    [Fact]
    public void GenerateStarterDisciplePool_ShouldBeDeterministicAndUniquePerSeed()
    {
        var (_, _, _, _, _, engine) = CreateFixture();

        var poolA1 = engine.GenerateStarterDisciplePool(20261226);
        var poolA2 = engine.GenerateStarterDisciplePool(20261226);
        var poolB = engine.GenerateStarterDisciplePool(20261226 + 7919);

        poolA1.Should().HaveCount(CampaignEngine.StarterDraftPoolSize);
        poolA1.Select(d => d.Id).Should().Equal(poolA2.Select(d => d.Id));
        poolA1.Select(d => d.Name).Should().Equal(poolA2.Select(d => d.Name));
        poolA1.Select(d => d.Potential).Should().Equal(poolA2.Select(d => d.Potential));

        poolA1.Select(d => d.Name).Should().OnlyHaveUniqueItems();
        poolB.Select(d => d.Name).Should().OnlyHaveUniqueItems();
        poolA1.Select(d => d.Name).Should().NotEqual(poolB.Select(d => d.Name));
    }

    [Fact]
    public void GenerateStarterDisciplePool_ShouldUseOnlyBasicTierSkillsAndValidTraits()
    {
        var (battleCat, progCat, _, _, _, engine) = CreateFixture();
        var validTraitIds = progCat.Traits.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var basicActive = battleCat.ActiveSkills.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var basicInternal = battleCat.InternalArts.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var basicPassive = battleCat.PassiveRules.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        var pool = engine.GenerateStarterDisciplePool(9911);

        foreach (var d in pool)
        {
            d.RealmId.Should().Be("realm_1");
            d.Potential.Should().BeInRange(0.95, 1.35);
            d.TraitIds.Should().HaveCount(2).And.OnlyHaveUniqueItems();
            d.TraitIds.Should().AllSatisfy(id => validTraitIds.Should().Contain(id));

            basicActive.Should().Contain(d.Loadout.ActiveSkillId);
            basicInternal.Should().Contain(d.Loadout.InternalArtId);
            basicPassive.Should().Contain(d.Loadout.PassiveRuleId);

            d.LearnedSkills.Should().ContainKeys(d.Loadout.ActiveSkillId, d.Loadout.InternalArtId, d.Loadout.PassiveRuleId);
            d.LearnedSkills.Values.Should().AllSatisfy(m =>
            {
                m.Level.Should().Be(1);
                m.Exp.Should().Be(0);
            });
        }
    }

    [Fact]
    public void GenerateStarterDisciplePool_DefaultFirstFiveShouldHaveBalancedRoles()
    {
        var (_, _, _, _, _, engine) = CreateFixture();

        var firstFive = engine.GenerateStarterDisciplePool(12345)
            .Take(CampaignEngine.StarterDraftPickCount)
            .ToList();

        firstFive.Should().HaveCount(5);
        firstFive.Count(d => d.Loadout.Role == RoleTemplate.Vanguard).Should().BeGreaterThanOrEqualTo(1);
        firstFive.Count(d => d.Loadout.Role is RoleTemplate.Striker or RoleTemplate.Assassin).Should().BeGreaterThanOrEqualTo(1);
        firstFive.Count(d => d.Loadout.Role == RoleTemplate.Support).Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public void CreateNewCampaignCustom_ShouldPersistHandpickedDisciplesAndApplyOriginRealmExp()
    {
        var (_, _, _, narrCat, progSvc, engine) = CreateFixture();
        var origin = narrCat.GetOrigin("ori_hermit");
        var pool = engine.GenerateStarterDisciplePool(20261226);
        var picked = pool.Skip(1).Take(5).ToList();

        var state = engine.CreateNewCampaignCustom(
            narrCat,
            "雲嵐劍閣",
            "ori_hermit",
            ["tal_sword_qi", "tal_merchant_vein"],
            picked,
            seedOverride: 20261226);

        state.Disciples.Should().HaveCount(5);
        for (var i = 0; i < 5; i++)
        {
            state.Disciples[i].Id.Should().Be($"ply_{i + 1}");
            state.Disciples[i].Name.Should().Be(picked[i].Name);
            state.Disciples[i].TraitIds.Should().Equal(picked[i].TraitIds);
            state.Disciples[i].Loadout.ActiveSkillId.Should().Be(picked[i].Loadout.ActiveSkillId);
            state.Disciples[i].Loadout.InternalArtId.Should().Be(picked[i].Loadout.InternalArtId);
            state.Disciples[i].Loadout.PassiveRuleId.Should().Be(picked[i].Loadout.PassiveRuleId);
            state.Disciples[i].RealmId.Should().Be("realm_1");
            state.Disciples[i].RealmExp.Should().Be(origin.AllDisciplesRealmExpBonus);
            state.Disciples[i].InjuryStatus.Should().Be(InjuryStatus.Healthy);
        }

        // Verify talent combat bonuses were synced
        var baseState = engine.CreateNewCampaignCustom(narrCat, "無天賦閣", "ori_hermit", [], picked, seedOverride: 20261226);
        var baseStats = progSvc.ComputeEffectiveStats(baseState.Disciples[0]);
        engine.SyncSectTalentCombatBonuses(state);
        var talentStats = progSvc.ComputeEffectiveStats(state.Disciples[0]);
        talentStats.ActiveSkillPowerMult.Should().BeGreaterThan(baseStats.ActiveSkillPowerMult);

        // Verify founding chronicle contains the roster names
        var founding = state.World.ChronicleLog.First();
        founding.Should().Contain("開山弟子：");
        foreach (var d in picked)
        {
            founding.Should().Contain(d.Name);
        }
    }

    [Fact]
    public void CreateNewCampaignCustom_WithNullDraft_ShouldFallBackToDefaultStarterDisciples()
    {
        var (_, _, _, narrCat, _, engine) = CreateFixture();

        var state = engine.CreateNewCampaignCustom(narrCat, "預設門派", "ori_orthodox", ["tal_sword_qi"], null, seedOverride: 77);

        state.Disciples.Should().HaveCount(5);
        state.Disciples[0].Name.Should().Be("沈無咎");
        state.World.ChronicleLog.First().Should().Contain("開山弟子：").And.Contain("沈無咎");
    }
}
