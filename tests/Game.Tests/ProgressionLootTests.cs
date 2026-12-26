using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class ProgressionLootTests
{
    private static (GameCatalog BattleCat, ProgressionCatalog ProgCat, DiscipleProgressionService ProgSvc, BattleAdapter Adapter, GameState State) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var state = progSvc.CreateStarterGameState();
        return (battleCat, progCat, progSvc, adapter, state);
    }

    [Fact]
    public void ItemRarityHelpers_ShouldReturnDistinctLocalizedLabelsAndColorsForAllTiers()
    {
        var tiers = new[] { ItemRarity.Common, ItemRarity.Fine, ItemRarity.Rare, ItemRarity.Legendary };

        var labels = tiers.Select(DiscipleProgressionService.GetItemRarityDisplayName).ToList();
        var colors = tiers.Select(DiscipleProgressionService.GetItemRarityColorHex).ToList();

        labels.Should().Equal("凡品", "良品", "稀有", "傳世")
            .And.OnlyHaveUniqueItems();
        colors.Should().Equal("#9AA6B8", "#4FC3F7", "#B794F4", "#E6B85C")
            .And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void TryGetSkillTier_ShouldResolveActiveInternalAndPassiveSkillsAccurately()
    {
        var (battleCat, _, progSvc, _, _) = CreateFixture();

        var active = battleCat.ActiveSkills.First();
        var internalArt = battleCat.InternalArts.First();
        var passive = battleCat.PassiveRules.First();

        progSvc.TryGetSkillTier(active.Id, out var activeTier).Should().BeTrue();
        activeTier.Should().Be(active.Tier);

        progSvc.TryGetSkillTier(internalArt.Id, out var internalTier).Should().BeTrue();
        internalTier.Should().Be(internalArt.Tier);

        progSvc.TryGetSkillTier(passive.Id, out var passiveTier).Should().BeTrue();
        passiveTier.Should().Be(passive.Tier);

        progSvc.TryGetSkillTier("non_existent_skill_id", out var fallbackTier).Should().BeFalse();
        fallbackTier.Should().Be(MartialTier.Basic);
    }

    [Fact]
    public void ApplyOutcome_ShouldOmitZeroValueLootFieldsFromSummaryLines()
    {
        var (_, _, _, adapter, state) = CreateFixture();
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var fakeVictory = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 12.5,
            Seed: 42,
            TotalTicks: 25,
            UnitReports: [],
            SkillReports: []);

        var reward = new MissionRewardSpec
        {
            Silver = 160,
            Ore = 8,
            Herb = 0,
            ManualScroll = 1,
            Pills = 0,
            Reputation = 18
        };

        var outcome = adapter.ApplyOutcome(state, picks, fakeVictory, reward, null, isLethal: false, new Random(1));

        var lootLine = outcome.SummaryLines.Should().ContainSingle(l => l.StartsWith("獲得戰利品：")).Which;
        lootLine.Should().Contain("銀兩 +160")
            .And.Contain("礦材 +8")
            .And.Contain("殘卷 +1")
            .And.Contain("聲望 +18")
            .And.NotContain("藥材 +0")
            .And.NotContain("破境丹 +0");
    }

    [Fact]
    public void ApplyOutcome_ShouldPopulateUnlockedManualMetadataAndIncludeTierTag()
    {
        var (battleCat, _, _, adapter, state) = CreateFixture();
        var picks = state.Disciples.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();

        var candidateSkill = battleCat.ActiveSkills.First(s => !state.Sect.UnlockedManualIds.Contains(s.Id));
        var expectedTierLabel = DiscipleProgressionService.GetMartialTierDisplayName(candidateSkill.Tier);

        var fakeVictory = new BattleResult(
            Winner: TeamSide.Player,
            DurationSeconds: 15.0,
            Seed: 99,
            TotalTicks: 30,
            UnitReports: [],
            SkillReports: []);

        var reward = new MissionRewardSpec
        {
            Silver = 100,
            PossibleManualDropIds = [candidateSkill.Id]
        };

        var outcome = adapter.ApplyOutcome(state, picks, fakeVictory, reward, null, isLethal: false, new Random(1));

        outcome.UnlockedManualId.Should().Be(candidateSkill.Id);
        outcome.UnlockedManualName.Should().Be(candidateSkill.Name);
        outcome.UnlockedManualTier.Should().Be(candidateSkill.Tier);
        outcome.SummaryLines.Should().Contain(l =>
            l.Contains($"[{expectedTierLabel}]") && l.Contains(candidateSkill.Name) && l.Contains("藏經閣"));
    }
}
