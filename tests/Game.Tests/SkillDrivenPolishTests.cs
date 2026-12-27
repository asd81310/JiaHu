using FluentAssertions;
using FluentAssertions.Execution;
using JiaHu.Core.Battle;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace Game.Tests;

public class SkillDrivenPolishTests
{
    private static (GameCatalog Battle, ProgressionCatalog Prog, EquipmentExpansionCatalog Expansion, DiscipleProgressionService Service) LoadProgressionStack()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice01_progression.json"), battleCat);
        var expansion = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(dataDir, "slice12_equipment.json"));
        var svc = new DiscipleProgressionService(battleCat, progCat);
        svc.AttachEquipmentExpansion(expansion);
        return (battleCat, progCat, expansion, svc);
    }

    [Fact]
    public void SaveFileStore_WriteAtomicWithBackup_ShouldRecoverFromTruncatedPrimary()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jiahu_save_test_{Guid.NewGuid():N}");
        var primaryPath = Path.Combine(tempDir, "campaign_slot1.json");
        try
        {
            var (_, _, _, svc) = LoadProgressionStack();
            var v1 = svc.CreateStarterGameState(101);
            v1.Sect.Resources.Silver = 777;
            var v2 = svc.CreateStarterGameState(101);
            v2.Sect.Resources.Silver = 999;

            SaveFileStore.WriteAtomicWithBackup(primaryPath, GameStateSerializer.Serialize(v1));
            SaveFileStore.WriteAtomicWithBackup(primaryPath, GameStateSerializer.Serialize(v2));

            // Simulate a crash leaving the primary save truncated/corrupted.
            File.WriteAllText(primaryPath, "{ \"schemaVersion\": 1, \"sect\": ");

            var recovered = SaveFileStore.LoadWithBackupFallback(primaryPath, out var usedBackup);

            using (new AssertionScope())
            {
                usedBackup.Should().BeTrue("the primary file was corrupted so fallback should read .bak");
                recovered.Should().NotBeNull();
                recovered!.Sect.Resources.Silver.Should().Be(777);
                File.Exists(primaryPath + ".tmp").Should().BeFalse("atomic temp file must be moved away");
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void GameStateSerializer_Deserialize_ShouldRefuseFutureSchemaAndNormalizeNegativeResources()
    {
        var (_, _, _, svc) = LoadProgressionStack();
        Action futureAct = () => GameStateSerializer.Deserialize("""{ "schemaVersion": 999 }""");
        futureAct.Should().Throw<InvalidDataException>()
            .WithMessage("*SchemaVersion*");

        var state = svc.CreateStarterGameState(202);
        state.Sect.Resources.Silver = -50;
        state.Sect.Resources.Ore = -10;
        state.Sect.Resources.Herb = -5;
        state.Sect.Resources.Reputation = -20;

        var loaded = GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));

        using (new AssertionScope())
        {
            loaded.Sect.Resources.Silver.Should().Be(0);
            loaded.Sect.Resources.Ore.Should().Be(0);
            loaded.Sect.Resources.Herb.Should().Be(0);
            loaded.Sect.Resources.Reputation.Should().Be(0);
        }
    }

    [Fact]
    public void DiscipleProgression_EquipAndUnequipAllEquipment_ShouldReturnIdenticalEffectiveStats()
    {
        var (_, progCat, expansion, svc) = LoadProgressionStack();
        var state = svc.CreateStarterGameState(303);
        var disc = state.Disciples[0];
        var baseline = svc.ComputeEffectiveStats(disc);
        var sampleAffixId = expansion.Affixes[0].Id;

        using var scope = new AssertionScope();
        foreach (var eqDef in progCat.EquipmentDefs)
        {
            var item = new EquipmentItemState
            {
                InstanceId = $"roundtrip_{eqDef.Id}",
                EquipmentDefId = eqDef.Id,
                EnhanceLevel = 3,
                AffixIds = [sampleAffixId]
            };
            state.Sect.InventoryItems.Add(item);

            svc.EquipItem(state, disc.Id, item.InstanceId).Success.Should().BeTrue();
            svc.UnequipItem(state, disc.Id, eqDef.Slot).Success.Should().BeTrue();

            svc.ComputeEffectiveStats(disc).Should().BeEquivalentTo(
                baseline,
                $"equipping and unequipping {eqDef.Id} must not drift derived stats");
        }
    }

    [Fact]
    public void DiscipleProgression_AutoEquipAvailableItems_ShouldPreferEnhancedAndAffixedGear()
    {
        var (_, progCat, expansion, svc) = LoadProgressionStack();
        var state = svc.CreateStarterGameState(404);
        state.Sect.InventoryItems.Clear();

        var weapons = progCat.EquipmentDefs
            .Where(e => e.Slot == EquipmentSlot.Weapon)
            .OrderBy(e => e.AtkBonus)
            .ToList();
        weapons.Should().HaveCountGreaterThanOrEqualTo(2);

        var weakerBase = weapons[0];
        var strongerBase = weapons[^1];
        var plainStronger = new EquipmentItemState
        {
            InstanceId = "plain_strong",
            EquipmentDefId = strongerBase.Id,
            EnhanceLevel = 0
        };
        var enhancedWeaker = new EquipmentItemState
        {
            InstanceId = "enhanced_affixed",
            EquipmentDefId = weakerBase.Id,
            EnhanceLevel = 5,
            AffixIds = expansion.Affixes.Take(2).Select(a => a.Id).ToList()
        };

        state.Sect.InventoryItems.Add(plainStronger);
        state.Sect.InventoryItems.Add(enhancedWeaker);

        var expectedWinner = svc.ComputeItemScore(enhancedWeaker) >= svc.ComputeItemScore(plainStronger)
            ? enhancedWeaker.InstanceId
            : plainStronger.InstanceId;

        var res = svc.AutoEquipAvailableItems(state);

        using (new AssertionScope())
        {
            res.Success.Should().BeTrue();
            state.Disciples[0].WeaponInstance.Should().NotBeNull();
            state.Disciples[0].WeaponInstance!.InstanceId.Should().Be(expectedWinner);
            svc.ComputeItemScore(enhancedWeaker).Should().BeGreaterThan(
                svc.ComputeItemScore(new EquipmentItemState { InstanceId = "plain_weak", EquipmentDefId = weakerBase.Id }),
                "enhancement and affixes must increase AutoEquip score");
        }
    }

    [Fact]
    public void BattleSimulation_HighDefenseTarget_ShouldNeverBecomeImmuneToDamage()
    {
        var battleCat = TestCatalogFixture.Load();
        var active = battleCat.ActiveSkills[0];
        var internalArt = battleCat.InternalArts[0];
        var passive = battleCat.PassiveRules[0];

        var setup = new BattleSetup
        {
            Seed = 505,
            PlayerFormationId = battleCat.Formations[0].Id,
            EnemyFormationId = battleCat.Formations[0].Id,
            CustomPlayerUnits =
            [
                new CustomBattleUnitSpec("p1", "試劍弟子", "", 0, 0, RoleTemplate.Striker, 1000, 30, 10, 80, 100, 100, active, internalArt, passive)
            ],
            CustomEnemyUnits =
            [
                new CustomBattleUnitSpec("e1", "玄鐵重甲", "", 0, 0, RoleTemplate.Vanguard, 5000, 10, 5000, 20, 300, 100, active, internalArt, passive)
            ]
        };

        var sim = new BattleSimulation(battleCat, setup);
        var events = new List<BattleEvent>();
        sim.TrySetStance(TeamSide.Enemy, StanceType.Guard, events);

        for (var i = 0; i < 60 && !sim.IsEnded; i++)
        {
            events.AddRange(sim.StepTick());
        }

        var directHits = events
            .OfType<DamageEvent>()
            .Where(e => e.TargetUnitId == sim.EnemyUnits[0].RuntimeId && !e.IsTrueDamage)
            .ToList();

        directHits.Should().NotBeEmpty();
        directHits.Should().AllSatisfy(hit =>
            hit.Amount.Should().BePositive("ratio defense mitigation must never reduce damage to zero immunity"));
    }

    [Fact]
    public void DiscipleProgression_RealmProgression_ShouldIncreaseCombatPowerMonotonically()
    {
        var (_, progCat, _, svc) = LoadProgressionStack();
        var state = svc.CreateStarterGameState(606);
        var disc = state.Disciples[0];
        var powers = new List<int>();

        var current = progCat.GetRealm(disc.RealmId);
        powers.Add(svc.ComputeEffectiveStats(disc).CombatPowerScore);

        while (current.NextRealmId is not null)
        {
            var next = progCat.GetRealm(current.NextRealmId);
            disc.RealmId = next.Id;
            var nextPower = svc.ComputeEffectiveStats(disc).CombatPowerScore;
            nextPower.Should().BeGreaterThan(powers[^1], $"advancing from {current.Id} to {next.Id} should raise power");
            powers.Add(nextPower);
            current = next;
        }

        powers.Should().HaveCountGreaterThan(1).And.BeInAscendingOrder();
    }
}
