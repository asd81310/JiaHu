using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Common;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class CampaignBattleAndGuideService(CampaignSharedContext ctx)
{
    public BattleCampaignOutcome AutoResolveMission(
        GameState state,
        string offerId,
        string playerFormationId,
        IReadOnlyList<BattleSlotPick> picks,
        int? seedOverride = null)
    {
        var offer = state.World.MissionOffers.FirstOrDefault(m => m.OfferId == offerId)
                    ?? throw new InvalidOperationException($"找不到委託：{offerId}");
        var seed = seedOverride ?? DeterministicSeed.Derive(state.CampaignSeed, "mission_battle", state.Clock.Year, state.Clock.Month, state.Clock.Decade);
        var setup = ctx.BattleAdapter.CompileSetup(state, picks, playerFormationId, offer.EnemyTeam, seed);
        var result = new BattleSimulation(ctx.BattleCatalog, setup).RunToCompletion();
        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        ctx.Diplomacy.UpdateSectTier(state);
        CheckCrisisTrigger(state);
        CampaignSharedContext.AddChronicle(state, $"【快算戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
        return outcome with { PlayerSlots = setup.PlayerSlots };
    }

    public BattleCampaignOutcome CompleteLiveMissionBattle(
        GameState state,
        MissionOfferState offer,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult result)
    {
        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(result.Seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        ctx.Diplomacy.UpdateSectTier(state);
        CheckCrisisTrigger(state);
        CampaignSharedContext.AddChronicle(state, $"【實戰戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
        return outcome;
    }

    public GuideObjective GetCurrentObjective(GameState state)
    {
        const int totalSteps = 7;

        if ((state.Sect.Halls.GetValueOrDefault("CommerceHall")?.Level ?? 0) == 0)
        {
            var (tx, ty) = PickRecommendedTile(state, (1, 1));
            return new GuideObjective(
                StepId: "build_commerce",
                StepNumber: 1,
                TotalSteps: totalSteps,
                Title: "建造【外務商號】穩固宗門財源",
                Reason: $"建在議事殿旁的 ({tx},{ty}) 可立刻觸發風水「客似雲來」（銀兩 +25%、每月聲望 +4）！",
                ActionLabel: $"前往選地 ({tx},{ty}) →",
                TargetTabIndex: 0,
                HighlightTileX: tx,
                HighlightTileY: ty);
        }

        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) == 0
            && (state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) == 0)
        {
            var (tx, ty) = PickRecommendedTile(state, (3, 2), (1, 0));
            return new GuideObjective(
                StepId: "build_second_hall",
                StepNumber: 2,
                TotalSteps: totalSteps,
                Title: "建造【藏經閣】或【工坊丹房】",
                Reason: $"在 ({tx},{ty}) 建【藏經閣】可一次啟動「文武相濟＋竹林劍韻」雙重風水，或選礦脈建工坊鍛造神兵！",
                ActionLabel: $"前往選地 ({tx},{ty}) →",
                TargetTabIndex: 0,
                HighlightTileX: tx,
                HighlightTileY: ty);
        }

        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        if (state.Sect.InventoryItems.Count > 0 && alive.All(d => d.WeaponInstance is null && d.ArmorInstance is null))
        {
            return new GuideObjective(
                StepId: "equip_disciples",
                StepNumber: 3,
                TotalSteps: totalSteps,
                Title: "為核心弟子穿戴開山兵器／護甲",
                Reason: "倉庫已有開局兵器護甲，點「自動配裝」或手動替主力穿戴，戰力立刻暴漲！",
                ActionLabel: "前往弟子養成 →",
                TargetTabIndex: 2);
        }

        if (state.World.CompletedMissionsCount == 0)
        {
            return new GuideObjective(
                StepId: "first_mission",
                StepNumber: 4,
                TotalSteps: totalSteps,
                Title: "承接第一份江湖委託並實戰演武",
                Reason: "至九州地圖挑一份委託進入「實戰布陣」，可查看戰前勝率推演並賺取銀兩、礦材與聲望！",
                ActionLabel: "前往江湖地圖 →",
                TargetTabIndex: 3);
        }

        if (state.Clock.Year == 1 && state.Clock.Month == 1 && state.Clock.Decade == 1)
        {
            return new GuideObjective(
                StepId: "advance_first_decade",
                StepNumber: 5,
                TotalSteps: totalSteps,
                Title: "排程修煉並結束第一旬",
                Reason: "至宗門排程點「一鍵智慧排程」後按「結束本旬」，結算堂口產出、弟子修為與江湖奇遇！",
                ActionLabel: "前往宗門排程 →",
                TargetTabIndex: 1);
        }

        if (alive.All(d => d.RealmId == "realm_1"))
        {
            return new GuideObjective(
                StepId: "first_breakthrough",
                StepNumber: 6,
                TotalSteps: totalSteps,
                Title: "讓任一名弟子突破至【二流好手】",
                Reason: "累積滿 100 修為後，於弟子養成點擊「衝擊破境」全面提升屬性！",
                ActionLabel: "前往弟子養成 →",
                TargetTabIndex: 2);
        }

        if (state.World.Crisis is { Active: true, Resolved: false } cr)
        {
            return new GuideObjective(
                StepId: "crisis_or_third_rate",
                StepNumber: 7,
                TotalSteps: totalSteps,
                Title: $"【武林大劫】迎戰赤血教第 {cr.CurrentWave}/{cr.MaxWaves} 波",
                Reason: $"大劫剩餘 {cr.DecadesRemaining} 旬！調配陣法與武學克敵制勝，榮登武林盟主。",
                ActionLabel: "前往迎戰大劫 →",
                TargetTabIndex: 3);
        }

        if (state.Sect.Tier < SectTier.ThirdRate)
        {
            return new GuideObjective(
                StepId: "crisis_or_third_rate",
                StepNumber: 7,
                TotalSteps: totalSteps,
                Title: "累積 40 聲望，晉升【三流門派】",
                Reason: $"目前聲望 {state.Sect.Resources.Reputation}/40。繼續完成委託、補齊堂口與風水連線以備戰武林大劫。",
                ActionLabel: "前往江湖地圖 →",
                TargetTabIndex: 3);
        }

        return new GuideObjective(
            StepId: "crisis_or_third_rate",
            StepNumber: 7,
            TotalSteps: totalSteps,
            Title: "自由經營：壯大宗門，備戰武林大劫",
            Reason: "開宗基礎已成！可自創絕學、鍛造傳世神兵、廣設分舵，迎接赤血教大劫（聲望達 200 或第 3 年爆發）。",
            ActionLabel: "前往江湖地圖 →",
            TargetTabIndex: 3,
            IsCompletedAll: true);
    }

    private static (int X, int Y) PickRecommendedTile(GameState state, params (int X, int Y)[] preferred)
    {
        foreach (var (px, py) in preferred)
        {
            var t = state.Sect.MountainGrid.GetTile(px, py);
            if (t is { Cleared: true, BuildingDefId: null }) return (px, py);
        }
        var fallback = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.Cleared && t.BuildingDefId is null);
        return fallback is not null ? (fallback.X, fallback.Y) : (1, 1);
    }

    public CampaignActionResult TriggerCrisisNow(GameState state)
    {
        if (state.World.Crisis is null) return CampaignActionResult.Fail("缺少終局危機配置。");
        if (state.World.Crisis.Resolved) return CampaignActionResult.Fail("終局大劫已結束。");
        state.World.Crisis.Active = true;
        var msg = $"【武林大劫】{state.World.Crisis.Name}正式爆發！請於倒數結束前擊破全部 {state.World.Crisis.MaxWaves} 波敵軍。";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public BattleCampaignOutcome ResolveCrisisWaveBattle(
        GameState state,
        string playerFormationId,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult? liveResult = null,
        int? seedOverride = null)
    {
        var crisis = state.World.Crisis ?? throw new InvalidOperationException("缺少終局危機狀態。");
        if (!crisis.Active || crisis.Resolved) throw new InvalidOperationException("目前無進行中的終局危機。");

        var waveDef = ctx.WorldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == crisis.CurrentWave);
        var seed = seedOverride ?? DeterministicSeed.Derive(state.CampaignSeed, "crisis_battle", crisis.CurrentWave);
        BattleResult result;
        if (liveResult is not null)
        {
            result = liveResult;
        }
        else
        {
            var setup = ctx.BattleAdapter.CompileSetup(state, picks, playerFormationId, waveDef.EnemyTeam, seed);
            result = new BattleSimulation(ctx.BattleCatalog, setup).RunToCompletion();
        }

        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, waveDef.Reward, ctx.CrisisFactionId, waveDef.IsLethal, new Random(seed), recommendedPower: waveDef.RecommendedPower);
        if (outcome.Victory)
        {
            if (crisis.CurrentWave >= crisis.MaxWaves)
            {
                crisis.Resolved = true;
                crisis.Victory = true;
                crisis.Active = false;
                state.Sect.Tier = SectTier.AllianceLeader;
                state.Clock.Phase = CampaignPhase.GameOver;
                CampaignSharedContext.AddChronicle(state, $"【史詩結局】恭喜！【{state.Sect.Name}】擊潰赤血教全部三波主力，榮登武林盟主！");
            }
            else
            {
                crisis.CurrentWave++;
                crisis.DecadesRemaining = ctx.WorldCatalog.EndgameCrisis.WaveCountdownDecades;
                CampaignSharedContext.AddChronicle(state, $"擊退【{waveDef.Title}】！下一波將於 {crisis.DecadesRemaining} 旬內來襲。");
            }
        }
        else
        {
            CampaignSharedContext.AddChronicle(state, $"未能擋下【{waveDef.Title}】，請休整增強戰力後再戰！");
        }

        return outcome;
    }

    public void CheckCrisisTrigger(GameState state)
    {
        if (state.World.Crisis is null || state.World.Crisis.Active || state.World.Crisis.Resolved) return;
        if (state.Sect.Resources.Reputation >= ctx.WorldCatalog.EndgameCrisis.TriggerReputation
            || state.Clock.Year >= ctx.WorldCatalog.EndgameCrisis.TriggerYear)
        {
            state.World.Crisis.Active = true;
            CampaignSharedContext.AddChronicle(state, $"【警報】{state.World.Crisis.Name}爆發！赤血教大軍壓境！");
        }
    }
}
