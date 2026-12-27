using JiaHu.Core.Common;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class CampaignTurnOrchestrator(CampaignSharedContext ctx)
{
    public DecadeResolutionReport AdvanceDecade(GameState state, NarrativeCatalog? narrativeCatalog = null)
    {
        var logs = new List<string>();
        var infHall = state.Sect.Halls["InfirmaryHall"];

        var mBonus = ctx.Mountain.EvaluateMountainBonuses(state);
        var tMods = ctx.GetActiveTalentModifiers(state);
        var realmExpBase = ctx.Schedule.ComputeRealmExpBase(state);
        var skillExpBase = ctx.Schedule.ComputeSkillExpBase(state);

        foreach (var disc in state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead))
        {
            if (disc.InjuryStatus != InjuryStatus.Healthy)
            {
                var recovery = 1 + (infHall.Level >= 2 ? 1 : 0) + ctx.GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") + mBonus.ExtraInjuryRecovery + tMods.InjuryRecoveryBonus;
                if (disc.ScheduledActivity == DiscipleActivity.Recuperate) recovery++;
                disc.InjuryDecadesLeft = Math.Max(0, disc.InjuryDecadesLeft - recovery);
                if (disc.InjuryDecadesLeft <= 0)
                {
                    disc.InjuryStatus = InjuryStatus.Healthy;
                    logs.Add($"{disc.Name} 傷勢痊癒，重返陣容。");
                }
            }

            if (disc.ScheduledActivity == DiscipleActivity.TrainRealm)
            {
                var r = ctx.ProgService.CultivateRealm(state, disc.Id, realmExpBase);
                if (r.Success) logs.Add(r.Message);
            }
            else if (disc.ScheduledActivity == DiscipleActivity.TrainSkill)
            {
                var skillId = disc.ScheduledSkillId ?? disc.Loadout.ActiveSkillId;
                if (disc.LearnedSkills.TryGetValue(skillId, out var m) && m.Level < ctx.ProgCatalog.MaxMasteryLevel)
                {
                    var r = ctx.ProgService.TrainSkill(state, disc.Id, skillId, skillExpBase);
                    if (r.Success) logs.Add(r.Message);
                }
            }
        }

        var (dutySilver, dutyOre, dutyHerb, dutyRep, dutyCount) = ctx.Schedule.ComputeHallDutyTotals(state);
        var (silverGain, oreGain, herbGain) = ctx.Schedule.ComputeDecadeIncome(state, mBonus);
        state.Sect.Resources.Silver += silverGain;
        state.Sect.Resources.Ore += oreGain;
        state.Sect.Resources.Herb += herbGain;
        if (dutyRep > 0) state.Sect.Resources.Reputation += dutyRep;
        logs.Add($"本旬堂口產出：銀兩 +{silverGain}、礦材 +{oreGain}、藥材 +{herbGain}" + (mBonus.ActiveLinks.Count > 0 ? $"（含 {mBonus.ActiveLinks.Count} 條風水加成）" : "") + "。");
        if (dutyCount > 0)
        {
            var dutyParts = new List<string>(4);
            if (dutySilver > 0) dutyParts.Add($"銀兩 +{dutySilver}");
            if (dutyOre > 0) dutyParts.Add($"礦材 +{dutyOre}");
            if (dutyHerb > 0) dutyParts.Add($"藥材 +{dutyHerb}");
            if (dutyRep > 0) dutyParts.Add($"聲望 +{dutyRep}");
            logs.Add($"【堂口值守】{dutyCount} 名弟子值守貢獻：{string.Join("、", dutyParts)}。");
        }

        var finishedYear = state.Clock.Year;
        var finishedMonth = state.Clock.Month;
        var finishedDecade = state.Clock.Decade;
        var wasMonthEnd = finishedDecade == 3;

        if (wasMonthEnd)
        {
            var rules = ctx.WorldCatalog.EconomyRules;
            var priorArrears = Math.Max(0, state.Sect.Resources.SalaryArrears);
            var totalDue = EconomyBalanceHelper.ComputeTotalSalaryDue(state, rules);
            var paid = Math.Min(state.Sect.Resources.Silver, totalDue);
            state.Sect.Resources.Silver -= paid;
            var shortfall = Math.Max(0, totalDue - paid);
            state.Sect.Resources.SalaryArrears = shortfall;

            if (shortfall > 0)
            {
                var repPenalty = Math.Min(state.Sect.Resources.Reputation, rules.ArrearsReputationPenaltyPerMonth);
                state.Sect.Resources.Reputation -= repPenalty;
                logs.Add($"【欠薪警示】月結應發俸祿 {totalDue} 銀兩，實發 {paid} 銀兩，積欠 {shortfall} 銀兩！（聲望 -{repPenalty}，下月修煉效率 -{(int)Math.Round(rules.ArrearsTrainingEfficiencyPenaltyRate * 100)}%）");
            }
            else if (priorArrears > 0)
            {
                logs.Add($"【月結】發放核心弟子俸祿並清償舊欠共 -{paid} 銀兩，門下士氣恢復！");
            }
            else
            {
                logs.Add($"【月結】發放核心弟子俸祿 -{paid} 銀兩。");
            }

            if (state.World.Branches.Count > 0)
            {
                var (brSilver, brRep, harassedCount, alliedCount) = EconomyBalanceHelper.ComputeAllBranchesMonthlyNet(state, rules);
                state.Sect.Resources.Silver += brSilver;
                state.Sect.Resources.Reputation += brRep;
                var statusNote = harassedCount > 0
                    ? $"（其中 {harassedCount} 處因交惡受阻減產）"
                    : alliedCount > 0
                        ? $"（含 {alliedCount} 處盟友護持增產）"
                        : "";
                logs.Add($"【分舵淨貢】{state.World.Branches.Count} 處分舵扣除維持費後淨入 +{brSilver} 銀兩、+{brRep} 聲望{statusNote}。");
            }

            if (mBonus.MonthlyReputationBonus > 0)
            {
                state.Sect.Resources.Reputation += mBonus.MonthlyReputationBonus;
                logs.Add($"【風水名望】客似雲來，本月額外聲望 +{mBonus.MonthlyReputationBonus}。");
            }

            if (tMods.ExtraReputationMonthly > 0)
            {
                state.Sect.Resources.Reputation += tMods.ExtraReputationMonthly;
                logs.Add($"【開山天賦】聚靈福地，本月額外聲望 +{tMods.ExtraReputationMonthly}。");
            }

            var mainHallRep = ctx.Schedule.ComputeMainHallMonthlyReputationBonus(state);
            if (mainHallRep > 0)
            {
                state.Sect.Resources.Reputation += mainHallRep;
                logs.Add($"【議事殿堂主】掌理宗務得宜，本月額外聲望 +{mainHallRep}。");
            }

            ctx.Diplomacy.AdvanceLivingWorldMonth(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "living_world", state.Clock.Year, state.Clock.Month),
                logs);

            if (ctx.Diplomacy.UpdateSectTier(state))
            {
                logs.Add($"【門派晉升】恭喜！【{state.Sect.Name}】晉升為【{CampaignEngine.GetSectTierDisplayName(state.Sect.Tier)}】！");
            }

            ctx.Diplomacy.RefreshMissionOffers(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "missions", state.Clock.Year, state.Clock.Month, state.Clock.Decade));
            ctx.Diplomacy.RefreshRecruitCandidates(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "recruits", state.Clock.Year, state.Clock.Month, state.Clock.Decade));
            logs.Add("江湖委託板與招募名冊已於月初刷新。");
        }

        ctx.BattleGuide.CheckCrisisTrigger(state);
        if (state.World.Crisis is { Active: true, Resolved: false } crisis)
        {
            crisis.DecadesRemaining = Math.Max(0, crisis.DecadesRemaining - 1);
            if (crisis.DecadesRemaining == 0)
            {
                crisis.Resolved = true;
                crisis.Victory = false;
                state.Clock.Phase = CampaignPhase.GameOver;
                logs.Add("【大劫降臨】倒數歸零未能迎戰，門派重創，血煞浩劫席捲中原……");
            }
            else
            {
                logs.Add($"【大劫倒數】{crisis.Name} 第 {crisis.CurrentWave} 波剩餘 {crisis.DecadesRemaining} 旬！");
            }
        }

        state.World.ExploredThisDecade = false;
        state.Clock.Decade++;
        if (state.Clock.Decade > 3)
        {
            state.Clock.Decade = 1;
            state.Clock.Month++;
            if (state.Clock.Month > 12)
            {
                state.Clock.Month = 1;
                state.Clock.Year++;
            }
        }

        foreach (var l in logs) CampaignSharedContext.AddChronicle(state, l);

        string? triggeredQiyuTitle = null;
        if (narrativeCatalog is not null && state.Clock.Phase != CampaignPhase.GameOver && state.World.PendingQiyuEventId is null)
        {
            var qiyuRng = DeterministicSeed.CreateRng(state.CampaignSeed, "qiyu_decade", finishedYear, finishedMonth, finishedDecade);
            if (qiyuRng.Next(0, 100) < 60)
            {
                var qiyu = ctx.Qiyu.TryTriggerRandomQiyu(state, narrativeCatalog, qiyuRng);
                if (qiyu is not null)
                {
                    triggeredQiyuTitle = qiyu.Title;
                    logs.Add($"【奇遇觸發】{qiyu.Title}");
                }
            }
        }

        return new DecadeResolutionReport(
            finishedYear,
            finishedMonth,
            finishedDecade,
            wasMonthEnd,
            logs,
            SilverGained: silverGain,
            OreGained: oreGain,
            HerbGained: herbGain,
            ReadyBreakthroughCount: ctx.Schedule.CountReadyBreakthroughs(state),
            TriggeredQiyuTitle: triggeredQiyuTitle);
    }
}
