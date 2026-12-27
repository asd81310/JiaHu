using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using FluentAssertions.Execution;
using JiaHu.Core;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class SaveSystemRobustnessTests
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        NarrativeCatalog NarrCat,
        ConstructionCatalog ConstCat,
        EquipmentExpansionCatalog EqCat,
        DiscipleProgressionService ProgSvc,
        CampaignEngine Engine) CreateFixture()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice02_04_world.json"), battleCat, progCat);
        var narrCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice05_07_events.json"), battleCat, progCat, worldCat);
        var constCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice10_construction.json"));
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice12_equipment.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachConstructionCatalog(constCat);
        engine.AttachNarrativeCatalog(narrCat);
        engine.AttachEquipmentExpansion(eqCat);
        return (battleCat, progCat, worldCat, narrCat, constCat, eqCat, progSvc, engine);
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"jiahu_save_robust_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void CleanupTempDir(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void DeserializeWithReport_LegacyV1Snapshot_ShouldMigrateToCurrentSchemaWithoutZeroingValues()
    {
        var (_, _, _, _, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(20261227);
        state.Sect.Resources.Silver = 888;
        state.Sect.Resources.Ore = 42;
        state.Sect.Resources.Herb = 33;
        state.Sect.Resources.Reputation = 75;
        state.Disciples[0].RealmExp = 65;

        var root = JsonNode.Parse(GameStateSerializer.Serialize(state))!.AsObject();
        root["SchemaVersion"] = 1;
        var sect = root["Sect"]!.AsObject();
        sect.Remove("SelectedTalentIds");
        sect.Remove("CustomActiveSkills");
        sect.Remove("ForgedLegendaryIds");
        sect["Resources"]!.AsObject().Remove("SalaryArrears");
        foreach (var item in sect["InventoryItems"]!.AsArray())
        {
            item!.AsObject().Remove("AffixIds");
            item.AsObject().Remove("EnhanceLevel");
        }
        var world = root["World"]!.AsObject();
        world.Remove("ExploredThisDecade");
        world.Remove("SeenQiyuEventIds");

        var result = GameStateSerializer.DeserializeWithReport(root.ToJsonString());

        using (new AssertionScope())
        {
            result.WasMigrated.Should().BeTrue("v1 snapshots must be upgraded to the current schema");
            result.OriginalSchemaVersion.Should().Be(1);
            result.FinalSchemaVersion.Should().Be(CoreInfo.SchemaVersion);
            result.AppliedMigrations.Should().NotBeEmpty();
            result.State.SchemaVersion.Should().Be(CoreInfo.SchemaVersion);
            result.State.Sect.Resources.Silver.Should().Be(888);
            result.State.Sect.Resources.Ore.Should().Be(42);
            result.State.Sect.Resources.Herb.Should().Be(33);
            result.State.Sect.Resources.Reputation.Should().Be(75);
            result.State.Sect.Resources.SalaryArrears.Should().Be(0);
            result.State.Sect.SelectedTalentIds.Should().BeEmpty();
            result.State.Sect.CustomActiveSkills.Should().BeEmpty();
            result.State.Sect.ForgedLegendaryIds.Should().BeEmpty();
            result.State.Sect.InventoryItems.Should().HaveSameCount(state.Sect.InventoryItems);
            result.State.Disciples[0].RealmExp.Should().Be(65);
            result.State.World.SeenQiyuEventIds.Should().BeEmpty();
        }
    }

    [Fact]
    public void DeserializeWithReport_SnapshotWithoutSchemaVersion_ShouldTreatAsV1AndMigrateWithWarning()
    {
        var (_, _, _, _, _, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(42);
        state.Sect.Resources.Silver = 612;

        var root = JsonNode.Parse(GameStateSerializer.Serialize(state))!.AsObject();
        root.Remove("SchemaVersion");

        var result = GameStateSerializer.DeserializeWithReport(root.ToJsonString());

        using (new AssertionScope())
        {
            result.OriginalSchemaVersion.Should().Be(1);
            result.FinalSchemaVersion.Should().Be(CoreInfo.SchemaVersion);
            result.WasMigrated.Should().BeTrue();
            result.Warnings.Should().Contain(w => w.Contains("SchemaVersion"));
            result.State.Sect.Resources.Silver.Should().Be(612);
        }
    }

    [Fact]
    public void DeserializeWithReport_CamelCaseLegacyV1Json_ShouldMigrateWithoutDuplicateVersionKeys()
    {
        const string legacyJson = """
            {
              "schemaVersion": 1,
              "sect": {
                "name": "舊派",
                "resources": { "silver": 321 }
              },
              "disciples": []
            }
            """;

        var root = JsonNode.Parse(legacyJson)!.AsObject();
        var migration = GameStateMigrationPipeline.Default.Migrate(root);

        using (new AssertionScope())
        {
            migration.WasMigrated.Should().BeTrue();
            root.Select(kv => kv.Key)
                .Count(k => string.Equals(k, "SchemaVersion", StringComparison.OrdinalIgnoreCase))
                .Should().Be(1, "migration must canonicalize SchemaVersion without leaving duplicate keys");
            root["SchemaVersion"]!.GetValue<int>().Should().Be(CoreInfo.SchemaVersion);
        }

        var loaded = GameStateSerializer.DeserializeWithReport(legacyJson);
        loaded.State.Sect.Name.Should().Be("舊派");
        loaded.State.Sect.Resources.Silver.Should().Be(321);
    }

    [Fact]
    public void MigrationPipeline_MultiStepChain_ShouldExecuteInStrictOrderAndValidateGaps()
    {
        var executionOrder = new List<string>();
        var pipeline = new GameStateMigrationPipeline(
            targetVersion: 3,
            steps:
            [
                new SchemaMigrationStep(1, 2, "step_1_to_2", (obj, _) =>
                {
                    executionOrder.Add("1->2");
                    obj["MigratedFlag"] = "from_1";
                }),
                new SchemaMigrationStep(2, 3, "step_2_to_3", (obj, _) =>
                {
                    executionOrder.Add("2->3");
                    obj["MigratedFlag"] = obj["MigratedFlag"]!.GetValue<string>() + "_to_3";
                })
            ]);

        var doc = new JsonObject { ["SchemaVersion"] = 1 };
        var res = pipeline.Migrate(doc);

        using (new AssertionScope())
        {
            res.OriginalVersion.Should().Be(1);
            res.FinalVersion.Should().Be(3);
            res.WasMigrated.Should().BeTrue();
            executionOrder.Should().Equal("1->2", "2->3");
            doc["MigratedFlag"]!.GetValue<string>().Should().Be("from_1_to_3");
            doc["SchemaVersion"]!.GetValue<int>().Should().Be(3);
        }

        Action gapAct = () => _ = new GameStateMigrationPipeline(
            targetVersion: 3,
            steps: [new SchemaMigrationStep(1, 2, "only_one_step", (_, _) => { })]);

        gapAct.Should().Throw<ArgumentException>()
            .WithMessage("*Missing migration step*2 to 3*");
    }

    [Theory]
    [InlineData("""{ "SchemaVersion": 999 }""", true)]
    [InlineData("""{ "SchemaVersion": 0 }""", false)]
    [InlineData("""{ "SchemaVersion": -5 }""", false)]
    [InlineData("""{ "SchemaVersion": "v2" }""", false)]
    [InlineData("""{ "SchemaVersion": 1.5 }""", false)]
    public void Deserialize_InvalidOrFutureSchemaVersion_ShouldThrowInvalidDataExceptionWithUnsupportedSchemaDetails(
        string json,
        bool expectedFuture)
    {
        Action act = () => GameStateSerializer.Deserialize(json);

        var ex = act.Should().Throw<InvalidDataException>()
            .WithMessage("*SchemaVersion*")
            .WithInnerException<UnsupportedSchemaVersionException>()
            .Which;

        ex.IsFutureVersion.Should().Be(expectedFuture);
    }

    [Fact]
    public void Deserialize_SparseAndNullFieldJson_ShouldApplySafeDefaultsAndRepairBidirectionalLinks()
    {
        const string sparseJson = """
            {
              "SchemaVersion": 2,
              "FutureUnusedField": { "nested": 123 },
              "Sect": {
                "Name": "殘卷門",
                "Resources": { "Silver": -90, "SalaryArrears": -15 },
                "Halls": {
                  "MainHall": { "HallId": "MainHall", "Level": 1, "HeadDiscipleId": "missing_disc" },
                  "CommerceHall": { "HallId": "CommerceHall", "Level": 1, "HeadDiscipleId": null }
                },
                "SelectedTalentIds": null,
                "InventoryItems": [null]
              },
              "Disciples": [
                null,
                {
                  "Id": "d1",
                  "Name": "林青",
                  "AssignedHallId": "CommerceHall"
                },
                {
                  "Id": "d2",
                  "Name": "沈墨",
                  "AssignedHallId": "NonExistentHall",
                  "Potential": -2,
                  "MaxHp": 0
                }
              ],
              "World": {
                "NextIdCounter": 5,
                "SeenQiyuEventIds": null
              }
            }
            """;

        var result = GameStateSerializer.DeserializeWithReport(sparseJson);
        var state = result.State;

        using (new AssertionScope())
        {
            state.Clock.Year.Should().Be(1);
            state.Clock.Month.Should().Be(1);
            state.Clock.Decade.Should().Be(1);
            state.Sect.Resources.Silver.Should().Be(0);
            state.Sect.Resources.SalaryArrears.Should().Be(0);
            state.Sect.SelectedTalentIds.Should().BeEmpty();
            state.Sect.InventoryItems.Should().BeEmpty();
            state.Sect.Halls["MainHall"].HeadDiscipleId.Should().BeNull("dangling head disciple must be cleared");
            state.Sect.Halls["CommerceHall"].HeadDiscipleId.Should().Be("d1", "one-sided disciple assignment should restore hall link");
            state.Disciples.Should().HaveCount(2);
            state.Disciples[1].AssignedHallId.Should().BeNull("assignment to missing hall must be cleared");
            state.Disciples[1].Potential.Should().Be(1.0);
            state.Disciples[1].MaxHp.Should().BePositive();
            state.World.NextIdCounter.Should().Be(100);
            state.World.SeenQiyuEventIds.Should().BeEmpty();
            result.Warnings.Should().NotBeEmpty();
        }
    }

    [Fact]
    public void ReconcileLoadedState_LegacySaveWithoutMountainGrid_ShouldInitializeGridAndPreserveHallLevels()
    {
        var (_, _, _, _, constCat, _, _, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(77);
        state.Sect.Halls["CommerceHall"] = new HallState { HallId = "CommerceHall", Level = 2 };
        state.Sect.MountainGrid = new SectGridState { Width = 6, Height = 4, Tiles = [] };

        var warnings = engine.ReconcileLoadedState(state);

        using (new AssertionScope())
        {
            state.Sect.MountainGrid.Tiles.Should().NotBeEmpty();
            state.Sect.Halls["CommerceHall"].Level.Should().Be(2, "legacy hall level must be preserved when synthesizing MountainGrid");
            var coreHallIds = constCat.Buildings.Where(b => b.IsCoreHall).Select(b => b.Id);
            state.Sect.Halls.Keys.Should().Contain(coreHallIds);
            warnings.Should().NotBeNull();
        }
    }

    [Fact]
    public void ReconcileLoadedState_UnknownBuildingSkillAffixAndEquipment_ShouldDegradeGracefullyWithoutCrashing()
    {
        var (battleCat, _, _, _, _, eqCat, progSvc, engine) = CreateFixture();
        var state = engine.CreateNewCampaign(88);
        var validAffixId = eqCat.Affixes[0].Id;

        state.Sect.SelectedTalentIds.Add("tal_removed_legacy");
        state.Sect.MountainGrid.Tiles[0].BuildingDefId = "bld_removed_legacy";
        state.Sect.MountainGrid.Tiles[0].Level = 2;

        state.Sect.InventoryItems.Add(new EquipmentItemState
        {
            InstanceId = "eq_bad",
            EquipmentDefId = "eq_removed_legacy"
        });

        var disc = state.Disciples[0];
        disc.TraitIds.Add("trt_removed_legacy");
        disc.WeaponInstance = new EquipmentItemState
        {
            InstanceId = "eq_mixed_affixes",
            EquipmentDefId = "eq_iron_blade",
            EnhanceLevel = 2,
            AffixIds = [validAffixId, "aff_removed_legacy"]
        };
        disc.Loadout.ActiveSkillId = "act_removed_legacy";
        disc.Loadout.InternalArtId = "int_removed_legacy";
        disc.Loadout.PassiveRuleId = "pas_removed_legacy";

        var warnings = engine.ReconcileLoadedState(state);
        var stats = progSvc.ComputeEffectiveStats(disc);
        var mountain = engine.EvaluateMountainBonuses(state);

        using (new AssertionScope())
        {
            warnings.Should().NotBeEmpty();
            state.Sect.SelectedTalentIds.Should().NotContain("tal_removed_legacy");
            state.Sect.MountainGrid.Tiles[0].BuildingDefId.Should().BeNull();
            state.Sect.InventoryItems.Should().NotContain(i => i.EquipmentDefId == "eq_removed_legacy");
            disc.TraitIds.Should().NotContain("trt_removed_legacy");
            disc.WeaponInstance.Should().NotBeNull();
            disc.WeaponInstance!.EnhanceLevel.Should().Be(2);
            disc.WeaponInstance.AffixIds.Should().Equal(validAffixId);
            battleCat.TryGetActiveSkill(disc.Loadout.ActiveSkillId).Should().NotBeNull();
            battleCat.TryGetInternalArt(disc.Loadout.InternalArtId).Should().NotBeNull();
            battleCat.TryGetPassiveRule(disc.Loadout.PassiveRuleId).Should().NotBeNull();
            stats.CombatPowerScore.Should().BePositive();
            mountain.Should().NotBeNull();
        }
    }

    [Fact]
    public void SaveFileStore_WriteAtomicWithBackup_ShouldRotateBackupsAndLeaveNoTempFiles()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            foreach (var silver in new[] { 100, 200, 300, 400 })
            {
                var s = engine.CreateNewCampaign(silver);
                s.Sect.Resources.Silver = silver;
                SaveFileStore.SaveGameStateAtomic(primary, s);
            }

            var backups = SaveFileStore.GetBackupPaths(primary);
            using (new AssertionScope())
            {
                GameStateSerializer.Deserialize(File.ReadAllText(primary)).Sect.Resources.Silver.Should().Be(400);
                GameStateSerializer.Deserialize(File.ReadAllText(backups[0])).Sect.Resources.Silver.Should().Be(300);
                GameStateSerializer.Deserialize(File.ReadAllText(backups[1])).Sect.Resources.Silver.Should().Be(200);
                GameStateSerializer.Deserialize(File.ReadAllText(backups[2])).Sect.Resources.Silver.Should().Be(100);
                Directory.GetFiles(dir, "*.tmp").Should().BeEmpty("atomic writes must leave no temp files behind");
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void SaveFileStore_LoadWithReport_ShouldCascadeThroughBackupRingWhenPrimaryAndFirstBackupCorrupted()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            foreach (var silver in new[] { 100, 200, 300 })
            {
                var s = engine.CreateNewCampaign(silver);
                s.Sect.Resources.Silver = silver;
                SaveFileStore.SaveGameStateAtomic(primary, s);
            }

            var backups = SaveFileStore.GetBackupPaths(primary);
            File.WriteAllText(primary, "{truncated");
            File.WriteAllText(backups[0], "not-json-at-all");

            var report = SaveFileStore.LoadWithReport(primary);

            using (new AssertionScope())
            {
                report.Status.Should().Be(SaveLoadStatus.RecoveredFromBackup);
                report.RecoveredFromBackup.Should().BeTrue();
                report.SourcePath.Should().Be(backups[1]);
                report.State.Should().NotBeNull();
                report.State!.Sect.Resources.Silver.Should().Be(100);
                report.Warnings.Should().HaveCountGreaterThanOrEqualTo(2);
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void SaveFileStore_LoadWithReport_ShouldRecoverFromBackupWhenPrimaryMissing()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            var v1 = engine.CreateNewCampaign(111);
            v1.Sect.Resources.Silver = 444;
            var v2 = engine.CreateNewCampaign(222);
            v2.Sect.Resources.Silver = 555;

            SaveFileStore.SaveGameStateAtomic(primary, v1);
            SaveFileStore.SaveGameStateAtomic(primary, v2);
            File.Delete(primary);

            var report = SaveFileStore.LoadWithReport(primary);

            using (new AssertionScope())
            {
                report.Status.Should().Be(SaveLoadStatus.RecoveredFromBackup);
                report.State.Should().NotBeNull();
                report.State!.Sect.Resources.Silver.Should().Be(444);
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void SaveFileStore_WriteAtomicWithBackup_ShouldNotOverwriteHealthyBackupWithCorruptedPrimary()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            var v1 = engine.CreateNewCampaign(1);
            v1.Sect.Resources.Silver = 555;
            var v2 = engine.CreateNewCampaign(2);
            v2.Sect.Resources.Silver = 666;
            var v3 = engine.CreateNewCampaign(3);
            v3.Sect.Resources.Silver = 777;

            SaveFileStore.SaveGameStateAtomic(primary, v1);
            SaveFileStore.SaveGameStateAtomic(primary, v2); // .bak now holds 555
            File.WriteAllText(primary, "{corrupted primary");
            SaveFileStore.SaveGameStateAtomic(primary, v3);

            var bakPath = SaveFileStore.GetBackupPath(primary);
            using (new AssertionScope())
            {
                GameStateSerializer.Deserialize(File.ReadAllText(primary)).Sect.Resources.Silver.Should().Be(777);
                GameStateSerializer.Deserialize(File.ReadAllText(bakPath)).Sect.Resources.Silver.Should().Be(
                    555,
                    "a corrupted primary save must never overwrite the last healthy backup");
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void SaveFileStore_LoadWithReport_FutureSchemaPrimary_ShouldRefuseInsteadOfRollingBackToOlderBackup()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            var valid = engine.CreateNewCampaign(10);
            valid.Sect.Resources.Silver = 500;
            SaveFileStore.SaveGameStateAtomic(primary, valid);
            SaveFileStore.SaveGameStateAtomic(primary, valid);
            File.WriteAllText(primary, """{ "SchemaVersion": 999 }""");

            var report = SaveFileStore.LoadWithReport(primary);
            var (degraded, degradeReport, usedFallback) = SaveFileStore.TryLoadOrDegrade(
                primary,
                () => engine.CreateNewCampaign(99));

            using (new AssertionScope())
            {
                report.Status.Should().Be(SaveLoadStatus.FutureVersionRejected);
                report.State.Should().BeNull();
                report.OriginalSchemaVersion.Should().Be(999);
                report.ErrorMessage.Should().Contain("較新版本");
                degraded.Should().BeNull("future-version saves must be refused instead of replaced with a fallback");
                degradeReport.Status.Should().Be(SaveLoadStatus.FutureVersionRejected);
                usedFallback.Should().BeFalse();
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void SaveFileStore_LoadWithReport_AllCorrupted_ShouldReportFailureAndAllowSafeDegradation()
    {
        var dir = CreateTempDir();
        var primary = Path.Combine(dir, "campaign_slot1.json");
        try
        {
            var (_, _, _, _, _, _, _, engine) = CreateFixture();
            File.WriteAllText(primary, "{broken primary");
            File.WriteAllText(SaveFileStore.GetBackupPath(primary), "{broken backup");

            var report = SaveFileStore.LoadWithReport(primary);
            var (state, degradeReport, usedFallback) = SaveFileStore.TryLoadOrDegrade(
                primary,
                () => engine.CreateNewCampaign(1234));

            using (new AssertionScope())
            {
                report.Status.Should().Be(SaveLoadStatus.AllCorrupted);
                report.State.Should().BeNull();
                report.ErrorMessage.Should().NotBeNullOrWhiteSpace();
                usedFallback.Should().BeTrue();
                degradeReport.Status.Should().Be(SaveLoadStatus.AllCorrupted);
                state.Should().NotBeNull();
                state!.CampaignSeed.Should().Be(1234);
            }
        }
        finally
        {
            CleanupTempDir(dir);
        }
    }

    [Fact]
    public void GameStateSerializer_MalformedJson_ShouldThrowInvalidDataExceptionAndFailTryDeserializeGracefully()
    {
        Action emptyAct = () => GameStateSerializer.Deserialize("   ");
        emptyAct.Should().Throw<InvalidDataException>();

        Action truncatedAct = () => GameStateSerializer.Deserialize("""{ "SchemaVersion": 2, "Sect": """);
        truncatedAct.Should().Throw<InvalidDataException>()
            .WithInnerException<JsonException>();

        Action arrayAct = () => GameStateSerializer.Deserialize("[]");
        arrayAct.Should().Throw<InvalidDataException>();

        var ok = GameStateSerializer.TryDeserialize("{broken", out var result, out var error);
        using (new AssertionScope())
        {
            ok.Should().BeFalse();
            result.Should().BeNull();
            error.Should().NotBeNullOrWhiteSpace();
        }
    }
}
