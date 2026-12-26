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

    [Fact]
    public void AssignHallHead_ShouldRejectUnbuiltHall()
    {
        var (engine, _, state) = CreateFixture();
        var disc = state.Disciples.First();

        // WorkshopHall starts unbuilt (Level == 0)
        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        var res = engine.AssignHallHead(state, "WorkshopHall", disc.Id);

        res.Success.Should().BeFalse();
        res.Message.Should().Contain("山門建設");
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().BeNull();
        disc.AssignedHallId.Should().BeNull();
    }

    [Fact]
    public void DemolishTileBuilding_ShouldClearCoreHallHeadAssignment()
    {
        var (engine, _, state) = CreateFixture();
        state.Sect.Resources.Silver = 2000;
        state.Sect.Resources.Ore = 40;
        var disc = state.Disciples.First();

        engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success.Should().BeTrue();
        engine.AssignHallHead(state, "WorkshopHall", disc.Id).Success.Should().BeTrue();
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().Be(disc.Id);
        disc.AssignedHallId.Should().Be("WorkshopHall");

        engine.DemolishTileBuilding(state, 1, 0).Success.Should().BeTrue();

        state.Sect.Halls["WorkshopHall"].Level.Should().Be(0);
        state.Sect.Halls["WorkshopHall"].HeadDiscipleId.Should().BeNull();
        disc.AssignedHallId.Should().BeNull();
    }

    [Fact]
    public void GetBuildingUpgradeEffectPreview_ShouldMatchCoreAndAuxiliaryFormulas()
    {
        var (engine, _, _) = CreateFixture();

        engine.GetBuildingUpgradeEffectPreview("MainHall", 1, 2).Should().Be("核心弟子編制 5→7");
        engine.GetBuildingUpgradeEffectPreview("TrainingHall", 1, 2).Should().Be("基礎修為/演練 55→83/旬");
        engine.GetBuildingUpgradeEffectPreview("LibraryHall", 1, 2).Should().Be("演練熟練加成 +0%→+15%");
        engine.GetBuildingUpgradeEffectPreview("CommerceHall", 1, 2).Should().Be("基礎產銀 75→120/旬");
        engine.GetBuildingUpgradeEffectPreview("WorkshopHall", 1, 2).Should().Be("基礎產礦 5→8/旬、解鎖雙詞條與傳世神兵鍛造");
        engine.GetBuildingUpgradeEffectPreview("WorkshopHall", 2, 3).Should().Be("基礎產礦 8→11/旬");
        engine.GetBuildingUpgradeEffectPreview("InfirmaryHall", 1, 2).Should().Be("基礎產藥 5→8/旬、全門療傷速度 +1旬/旬");
        engine.GetBuildingUpgradeEffectPreview("InfirmaryHall", 2, 3).Should().Be("基礎產藥 8→11/旬");

        engine.GetBuildingUpgradeEffectPreview("Dormitory", 1, 2).Should().Contain("弟子編制 +1→+2");
        engine.GetBuildingUpgradeEffectPreview("SpiritStele", 1, 2).Should().Contain("修為加成");
    }
}
