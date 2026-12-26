using FluentAssertions;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class SectConstructionTests
{
    private static (CampaignEngine Engine, ConstructionCatalog ConCat, GameState State) CreateFixture()
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(conCat);
        var state = engine.CreateNewCampaign(20261226);
        return (engine, conCat, state);
    }

    [Fact]
    public void StarterMountainGrid_ShouldBeTrueBlankSlateWithMainAndTrainingOnly()
    {
        var (_, _, state) = CreateFixture();

        state.Sect.MountainGrid.Tiles.Should().HaveCount(24);
        state.Sect.Halls["MainHall"].Level.Should().Be(1);
        state.Sect.Halls["TrainingHall"].Level.Should().Be(1);
        state.Sect.Halls["LibraryHall"].Level.Should().Be(0);
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Halls["CommerceHall"].Level.Should().Be(0);
        state.Sect.Halls["InfirmaryHall"].Level.Should().Be(0);
    }

    [Fact]
    public void ConstructionLifecycle_ClearBuildUpgradeDemolish_ShouldEnforceGatingAndRefunds()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 60;

        // Gated while unbuilt
        engine.CraftEquipment(state, "eq_iron_blade").Success.Should().BeFalse();
        engine.UnlockManualFromScrolls(state).Success.Should().BeFalse();
        engine.RefineBreakthroughPill(state).Success.Should().BeFalse();

        // Clear boulders at (0,0) -> +4 ore
        var oreBefore = state.Sect.Resources.Ore;
        engine.ClearMountainBoulders(state, 0, 0).Success.Should().BeTrue();
        state.Sect.Resources.Ore.Should().Be(oreBefore + 4);
        state.Sect.MountainGrid.GetTile(0, 0)!.Cleared.Should().BeTrue();

        // Build WorkshopHall at (1,0) -> unlocks crafting
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(1);
        engine.CraftEquipment(state, "eq_iron_blade").Success.Should().BeTrue();

        // Upgrade WorkshopHall via tile or hall helper
        engine.UpgradeHall(state, "WorkshopHall").Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(2);

        // MainHall cannot be demolished
        engine.DemolishTileBuilding(state, 2, 1).Success.Should().BeFalse();

        // Demolish WorkshopHall refunds 50% and resets Level to 0
        var silverBeforeDemo = state.Sect.Resources.Silver;
        engine.DemolishTileBuilding(state, 1, 0).Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Resources.Silver.Should().BeGreaterThan(silverBeforeDemo);
    }

    [Fact]
    public void AdjacencySynergies_ShouldActivateAndBoostDecadeYields()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 60;

        // (3,2) is adjacent to TrainingHall (3,1) and BambooGrove (2,2) -> build LibraryHall at (2,2)
        engine.BuildStructureOnTile(state, 2, 2, "LibraryHall").Success.Should().BeTrue();
        // (1,1) is adjacent to MainHall (2,1) -> build CommerceHall at (1,1) -> triggers 客似雲來
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();
        // (1,0) is OreVein -> build WorkshopHall at (1,0)
        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        // (0,1) is OreVein adjacent to WorkshopHall (1,0)? No diagonal. Build MineShaft at (2,0) adjacent to (1,0)!
        engine.BuildStructureOnTile(state, 2, 0, "MineShaft").Success.Should().BeTrue();
        // (0,2) adjacent to SpiritSpring (1,2) -> build InfirmaryHall
        engine.BuildStructureOnTile(state, 0, 2, "InfirmaryHall").Success.Should().BeTrue();

        var bonus = engine.EvaluateMountainBonuses(state);
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_trade_inn");
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_forge_vein");
        bonus.ActiveLinks.Should().Contain(l => l.SynergyId == "syn_herb_life");
        bonus.SilverPercentBonus.Should().BeGreaterThan(0);
        bonus.FlatOrePerDecade.Should().BeGreaterThan(0);
        bonus.FlatHerbPerDecade.Should().BeGreaterThan(0);
    }

    [Fact]
    public void MountainGrid_JsonRoundTrip_ShouldPreserveFullLayout()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 1000;
        state.Sect.Resources.Ore = 40;
        engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success.Should().BeTrue();

        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
        loaded.Sect.MountainGrid.Should().BeEquivalentTo(state.Sect.MountainGrid);
    }
}
