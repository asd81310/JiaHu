using FluentAssertions;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;
using Xunit.Abstractions;

namespace Game.Tests;

public class BalanceSoakTests(ITestOutputHelper output)
{
    private static (
        GameCatalog BattleCat,
        ProgressionCatalog ProgCat,
        WorldCatalog WorldCat,
        NarrativeCatalog NarCat,
        DiscipleProgressionService ProgSvc,
        BattleAdapter Adapter,
        CampaignEngine Engine,
        GameState State) CreateFixture(string originId = "ori_orthodox")
    {
        var battleCat = TestCatalogFixture.Load();
        var progCat = ProgressionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json"), battleCat);
        var worldCat = WorldCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json"), battleCat, progCat);
        var narCat = NarrativeCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice05_07_events.json"), battleCat, progCat, worldCat);
        var eqCat = EquipmentAffixCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json"));
        var conCat = ConstructionCatalogLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json"));
        var progSvc = new DiscipleProgressionService(battleCat, progCat);
        var adapter = new BattleAdapter(battleCat, progCat, progSvc);
        var engine = new CampaignEngine(battleCat, progCat, worldCat, progSvc, adapter);
        engine.AttachEquipmentExpansion(eqCat);
        engine.AttachConstructionCatalog(conCat);
        var state = engine.CreateNewCampaignWithOrigin(narCat, "青嵐劍派", originId, 20261226);
        return (battleCat, progCat, worldCat, narCat, progSvc, adapter, engine, state);
    }

    private static List<BattleSlotPick> BuildTopFivePicks(GameState state, DiscipleProgressionService progSvc)
    {
        var alive = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .OrderByDescending(d => progSvc.ComputeEffectiveStats(d).CombatPowerScore)
            .Take(5)
            .ToList();
        return alive.Select((d, i) => new BattleSlotPick(d.Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2)).ToList();
    }

    [Fact]
    public void CoachingActions_ShouldEnforceSilverCostsAndAdvanceProgression()
    {
        var (_, _, _, _, _, _, engine, state) = CreateFixture();
        var disc = state.Disciples[0];

        state.Sect.Resources.Silver = 20;
        engine.CoachDiscipleRealm(state, disc.Id).Success.Should().BeFalse();
        engine.CoachDiscipleSkill(state, disc.Id, disc.Loadout.ActiveSkillId).Success.Should().BeFalse();

        state.Sect.Resources.Silver = 200;
        var realmExpBefore = disc.RealmExp;
        var skillExpBefore = disc.LearnedSkills[disc.Loadout.ActiveSkillId].Exp;

        engine.CoachDiscipleRealm(state, disc.Id).Success.Should().BeTrue();
        state.Sect.Resources.Silver.Should().Be(140);
        disc.RealmExp.Should().BeGreaterThan(realmExpBefore);

        engine.CoachDiscipleSkill(state, disc.Id, disc.Loadout.ActiveSkillId).Success.Should().BeTrue();
        state.Sect.Resources.Silver.Should().Be(95);
        disc.LearnedSkills[disc.Loadout.ActiveSkillId].Exp.Should().BeGreaterThan(skillExpBefore);
    }

    [Fact]
    public void Turn1StarterSquad_ShouldFailAgainstFinalCrisisWave()
    {
        var (battleCat, _, worldCat, _, progSvc, adapter, _, state) = CreateFixture();
        var picks = BuildTopFivePicks(state, progSvc);
        var wave3 = worldCat.EndgameCrisis.Waves.First(w => w.WaveNumber == 3);
        var formId = battleCat.Formations[0].Id;

        var forecast = adapter.ForecastBattle(state, picks, formId, wave3.EnemyTeam, 9001, samples: 5);
        output.WriteLine($"Turn1 vs Wave3: PlayerPower={forecast.PlayerPower}, EnemyPower={forecast.EnemyPower}, Wins={forecast.SimulatedWins}/{forecast.SimulatedTotal}");
        forecast.SimulatedWins.Should().BeLessThanOrEqualTo(1, "un-developed Turn 1 squad should not beat the final crisis wave");
    }

    [Theory]
    [InlineData("ori_orthodox")]
    [InlineData("ori_crimson")]
    [InlineData("ori_hermit")]
    public void ThirtySixDecadeFullCampaign_ShouldProgressSmoothlyAndDefeatAllThreeCrisisWaves(string originId)
    {
        var (battleCat, progCat, worldCat, narCat, progSvc, adapter, engine, state) = CreateFixture(originId);
        var formId = battleCat.Formations.FirstOrDefault(f => f.Id == "frm_spearhead")?.Id ?? battleCat.Formations[0].Id;

        // Auto-equip starter gear right away
        progSvc.AutoEquipAvailableItems(state);

        // Assign hall heads if available
        var merchant = state.Disciples.FirstOrDefault(d => d.TraitIds.Contains("trt_merchant"));
        var artisan = state.Disciples.FirstOrDefault(d => d.TraitIds.Contains("trt_artisan"));

        for (var decade = 1; decade <= 36; decade++)
        {
            if (state.Clock.Phase == CampaignPhase.GameOver) break;

            // Build core halls as soon as affordable
            if (state.Sect.Halls["CommerceHall"].Level == 0)
            {
                if (engine.BuildStructureOnTile(state, 1, 1, "CommerceHall").Success && merchant is not null)
                    engine.AssignHallHead(state, "CommerceHall", merchant.Id);
            }
            if (state.Sect.Halls["LibraryHall"].Level == 0)
                engine.BuildStructureOnTile(state, 3, 2, "LibraryHall");
            if (state.Sect.Halls["WorkshopHall"].Level == 0)
            {
                if (engine.BuildStructureOnTile(state, 1, 0, "WorkshopHall").Success && artisan is not null)
                    engine.AssignHallHead(state, "WorkshopHall", artisan.Id);
            }
            if (state.Sect.Halls["InfirmaryHall"].Level == 0)
                engine.BuildStructureOnTile(state, 0, 2, "InfirmaryHall");

            // Opportunistically upgrade LibraryHall to Lv.2 so Master manuals can unlock
            if (state.Sect.Halls["LibraryHall"].Level == 1 && state.Sect.Resources.Silver >= 400 && state.Sect.Resources.Ore >= 15)
                engine.UpgradeHall(state, "LibraryHall");

            // Unlock higher-tier manuals with scrolls and equip best available tiers on disciples
            while (state.Sect.Halls["LibraryHall"].Level >= 1 && state.Sect.Resources.ManualScroll >= 2)
            {
                if (!engine.UnlockManualFromScrolls(state).Success) break;
            }
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            {
                foreach (var mid in state.Sect.UnlockedManualIds)
                {
                    if (!progSvc.TryGetSkillInfo(mid, out _, out var slot)) continue;
                    var curId = slot switch
                    {
                        SkillSlotType.Active => d.Loadout.ActiveSkillId,
                        SkillSlotType.Internal => d.Loadout.InternalArtId,
                        _ => d.Loadout.PassiveRuleId
                    };
                    if (progSvc.GetMartialTier(mid) > progSvc.GetMartialTier(curId))
                    {
                        if (!d.LearnedSkills.ContainsKey(mid)) progSvc.LearnSkill(state, d.Id, mid);
                        progSvc.EquipSkill(state, d.Id, slot, mid);
                    }
                }
            }

            // Opportunistically refine pills if short
            if (state.Sect.Halls["WorkshopHall"].Level >= 1 && state.Sect.Resources.BreakthroughPills < 4 && state.Sect.Resources.Herb >= 10)
                engine.RefineBreakthroughPill(state);

            // Attempt breakthroughs for all ready disciples
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            {
                var r = progCat.GetRealm(d.RealmId);
                if (r.NextRealmId is not null && d.RealmExp >= r.RequiredExpToNext && state.Sect.Resources.BreakthroughPills >= r.RequiredPillsToNext)
                    progSvc.AttemptBreakthrough(state, d.Id);
            }

            // Treat severe injuries if Infirmary built
            if (state.Sect.Halls["InfirmaryHall"].Level >= 1)
            {
                foreach (var d in state.Disciples.Where(x => x.InjuryStatus == InjuryStatus.SevereInjury))
                {
                    if (state.Sect.Resources.Herb >= 8)
                        engine.TreatInjuryWithHerbs(state, d.Id);
                }
            }

            // Run 1 safe mission per month (on decade 1 of each month)
            if (state.Clock.Decade == 1 && state.World.Crisis is not { Active: true })
            {
                var picks = BuildTopFivePicks(state, progSvc);
                var playerPower = picks.Sum(p => progSvc.ComputeEffectiveStats(state.Disciples.First(d => d.Id == p.DiscipleId)).CombatPowerScore);
                var candidate = state.World.MissionOffers
                    .Where(m => !m.Completed && !m.IsLethal && m.RecommendedPower <= playerPower * 1.15)
                    .OrderByDescending(m => m.Reward.Reputation)
                    .FirstOrDefault()
                    ?? state.World.MissionOffers.FirstOrDefault(m => !m.Completed && !m.IsLethal);

                if (candidate is not null)
                {
                    engine.AutoResolveMission(state, candidate.OfferId, formId, picks, 1000 + decade);
                }
            }

            // Establish a branch when eligible
            if (state.World.Branches.Count == 0 && state.Sect.Tier >= SectTier.SecondRate && state.Sect.Resources.Silver >= 350)
                engine.EstablishBranch(state, "fac_qingcheng");

            // Hire replacement recruits if any core disciple fell and we have silver
            var aliveCount = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead);
            if (aliveCount < engine.GetMaxCoreDisciples(state) && state.World.RecruitCandidates.Count > 0)
            {
                var cand = state.World.RecruitCandidates.OrderByDescending(c => c.Potential).First();
                if (state.Sect.Resources.Silver >= cand.HireCost)
                {
                    engine.HireRecruit(state, cand.CandidateId);
                    progSvc.AutoEquipAvailableItems(state);
                }
            }

            // Craft / auto-equip if we have extra ore & silver
            if (state.Sect.Halls["WorkshopHall"].Level >= 1 && state.Sect.Resources.Ore >= 14 && state.Sect.Resources.Silver >= 300)
            {
                engine.CraftEquipment(state, "eq_wind_sword", 200 + decade);
                progSvc.AutoEquipAvailableItems(state);
            }

            // Resolve pending Qiyu event (pick first valid choice)
            if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
            {
                var ev = narCat.GetQiyuEvent(state.World.PendingQiyuEventId);
                for (var c = 0; c < ev.Choices.Count; c++)
                {
                    if (engine.CanSelectQiyuChoice(state, ev.Choices[c], out _))
                    {
                        engine.ResolveQiyuChoice(state, narCat, ev.Id, c);
                        break;
                    }
                }
            }

            // Smart schedule & advance decade
            engine.ApplySmartSchedule(state);
            var rep = engine.AdvanceDecade(state, narCat);
            rep.SilverGained.Should().BeGreaterThan(0);

            // If Crisis triggered during the 36 decades, fight its wave immediately if healthy
            if (state.World.Crisis is { Active: true, Resolved: false } cr)
            {
                var picks = BuildTopFivePicks(state, progSvc);
                var waveDef = worldCat.EndgameCrisis.Waves.First(w => w.WaveNumber == cr.CurrentWave);
                var fc = adapter.ForecastBattle(state, picks, formId, waveDef.EnemyTeam, 5000 + decade, samples: 3);
                output.WriteLine($"Decade {decade}: Crisis Wave {cr.CurrentWave} forecast {fc.SimulatedWins}/3 (P:{fc.PlayerPower} vs E:{fc.EnemyPower})");
                if (fc.SimulatedWins >= 2 || cr.DecadesRemaining <= 2)
                {
                    engine.ResolveCrisisWaveBattle(state, formId, picks, null, 6000 + cr.CurrentWave);
                }
            }
        }

        var finalPower = BuildTopFivePicks(state, progSvc)
            .Sum(p => progSvc.ComputeEffectiveStats(state.Disciples.First(d => d.Id == p.DiscipleId)).CombatPowerScore);
        var avgRealmIdx = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .Average(d => int.Parse(d.RealmId.Split('_')[1]));

        output.WriteLine($"After 36-decades: Year={state.Clock.Year} Month={state.Clock.Month} Silver={state.Sect.Resources.Silver} Ore={state.Sect.Resources.Ore} Rep={state.Sect.Resources.Reputation} Tier={state.Sect.Tier} Power={finalPower} AvgRealm={avgRealmIdx:F2} CrisisVictory={state.World.Crisis?.Victory}");

        state.Sect.Resources.Silver.Should().BeGreaterThanOrEqualTo(0);
        avgRealmIdx.Should().BeGreaterThanOrEqualTo(2.5, "naturally grown sect over 1 year should reach around Realm 3");

        // Ensure all 3 crisis waves are resolvable to victory if not already resolved during the loop
        if (state.World.Crisis is { Resolved: false })
        {
            if (!state.World.Crisis.Active) engine.TriggerCrisisNow(state);
            var picks = BuildTopFivePicks(state, progSvc);
            while (state.World.Crisis is { Active: true, Resolved: false })
            {
                var wave = state.World.Crisis.CurrentWave;
                var outcome = engine.ResolveCrisisWaveBattle(state, formId, picks, null, 8000 + wave);
                output.WriteLine($"Final Crisis Wave {wave}: Victory={outcome.Victory}, Duration={outcome.Result.DurationSeconds:F1}s");
                outcome.Victory.Should().BeTrue($"36-decade grown sect (power {finalPower}) should defeat crisis wave {wave}");
            }
        }

        state.World.Crisis!.Victory.Should().BeTrue();
        state.Sect.Tier.Should().Be(SectTier.AllianceLeader);
    }

    [Fact]
    public void AllSixSandboxArchetypes_ShouldSimulateCleanlyWithoutStall()
    {
        var (battleCat, _, _, _, _, _, _, _) = CreateFixture();
        battleCat.PlayerPresets.Should().HaveCountGreaterThanOrEqualTo(6);
        var stage = battleCat.Stages[0];

        foreach (var preset in battleCat.PlayerPresets)
        {
            var setup = new BattleSetup
            {
                Seed = 2026,
                PlayerFormationId = preset.FormationId,
                PlayerSlots = preset.Slots.Select(s => s.Clone()).ToList(),
                EnemyFormationId = stage.EnemyTeam.FormationId,
                EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
            };
            var res = new BattleSimulation(battleCat, setup).RunToCompletion();
            output.WriteLine($"Archetype {preset.Name}: Winner={res.Winner}, Duration={res.DurationSeconds:F1}s, TotalPlayerDmg={res.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.DamageDealt):F0}");
            res.DurationSeconds.Should().BeGreaterThan(0);
            res.UnitReports.Where(u => u.Team == TeamSide.Player).Sum(u => u.DamageDealt).Should().BeGreaterThan(0);
        }
    }
}
