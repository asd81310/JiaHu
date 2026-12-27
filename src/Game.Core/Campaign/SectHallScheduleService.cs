using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class SectHallScheduleService(CampaignSharedContext ctx)
{
    public DecadeYieldPreview PreviewNextDecadeYield(GameState state)
    {
        var mBonus = ctx.Mountain.EvaluateMountainBonuses(state);
        var (silverGain, oreGain, herbGain) = ComputeDecadeIncome(state, mBonus);
        var (_, _, _, dutyRep, _) = ComputeHallDutyTotals(state);
        var isMonthEnd = state.Clock.Decade == 3;
        var rules = ctx.WorldCatalog.EconomyRules;
        var salary = isMonthEnd ? EconomyBalanceHelper.ComputeTotalSalaryDue(state, rules) : 0;
        var (brSilver, brRep, _, _) = isMonthEnd
            ? EconomyBalanceHelper.ComputeAllBranchesMonthlyNet(state, rules)
            : (0, 0, 0, 0);
        var synRep = isMonthEnd ? mBonus.MonthlyReputationBonus + ctx.GetActiveTalentModifiers(state).ExtraReputationMonthly : 0;
        var mainHallRep = isMonthEnd ? ComputeMainHallMonthlyReputationBonus(state) : 0;
        return new DecadeYieldPreview(silverGain, oreGain, herbGain, mBonus.ActiveLinks.Count, salary, brSilver, brRep, synRep, isMonthEnd, dutyRep, mainHallRep);
    }

    public int CountReadyBreakthroughs(GameState state)
    {
        var count = 0;
        foreach (var d in state.Disciples)
        {
            if (d.InjuryStatus == InjuryStatus.Dead) continue;
            var realm = ctx.ProgCatalog.GetRealm(d.RealmId);
            if (realm.NextRealmId is not null
                && d.RealmExp >= realm.RequiredExpToNext
                && state.Sect.Resources.BreakthroughPills >= realm.RequiredPillsToNext)
            {
                count++;
            }
        }
        return count;
    }

    public CampaignActionResult ApplySmartSchedule(GameState state)
    {
        int recCount = 0, skillCount = 0, realmCount = 0;
        foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
        {
            if (d.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury)
            {
                d.ScheduledActivity = DiscipleActivity.Recuperate;
                d.ScheduledSkillId = null;
                recCount++;
                continue;
            }

            var realm = ctx.ProgCatalog.GetRealm(d.RealmId);
            var readyOrMax = realm.NextRealmId is null || d.RealmExp >= realm.RequiredExpToNext;
            if (readyOrMax)
            {
                var equipped = new[] { d.Loadout.ActiveSkillId, d.Loadout.InternalArtId, d.Loadout.PassiveRuleId };
                var targetSkill = equipped
                    .Select(id => d.LearnedSkills.GetValueOrDefault(id))
                    .Where(m => m is not null && m.Level < ctx.ProgCatalog.MaxMasteryLevel)
                    .OrderBy(m => m!.Level)
                    .ThenBy(m => m!.Exp)
                    .FirstOrDefault();

                if (targetSkill is not null)
                {
                    d.ScheduledActivity = DiscipleActivity.TrainSkill;
                    d.ScheduledSkillId = targetSkill.SkillId;
                    skillCount++;
                    continue;
                }
            }

            d.ScheduledActivity = DiscipleActivity.TrainRealm;
            d.ScheduledSkillId = null;
            realmCount++;
        }

        var msg = $"已一鍵智慧排程：閉關 {realmCount} 人、演練 {skillCount} 人、療傷 {recCount} 人。";
        return CampaignActionResult.Ok(msg, msg);
    }

    public (int SilverGain, int OreGain, int HerbGain, int ReputationGain) ComputeHallDutyContribution(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus == InjuryStatus.Dead)
            return (0, 0, 0, 0);

        if (disc.AssignedHallId is not null
            && state.Sect.Halls.TryGetValue(disc.AssignedHallId, out var hall)
            && hall.Level > 0)
        {
            var levelScale = 1.0 + Math.Max(0, hall.Level - 1) * 0.20;
            var mult = ctx.GetHallHeadBonusMultiplier(state, disc.AssignedHallId) * levelScale;
            return disc.AssignedHallId switch
            {
                "CommerceHall" => ((int)Math.Round(25 * mult), 0, 0, 0),
                "WorkshopHall" => (0, (int)Math.Round(2 * mult), 0, 0),
                "InfirmaryHall" => (0, 0, (int)Math.Round(2 * mult), 0),
                "MainHall" => (0, 0, 0, (int)Math.Round(2 * mult)),
                "TrainingHall" or "LibraryHall" => ((int)Math.Round(15 * mult), 0, 0, Math.Max(1, (int)Math.Round(1 * mult))),
                _ => (15, 0, 0, 0)
            };
        }

        var hasWorkshop = (state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) > 0;
        return hasWorkshop ? (15, 1, 0, 0) : (25, 0, 0, 0);
    }

    public (int SilverGain, int OreGain, int HerbGain, int ReputationGain, int DutyCount) ComputeHallDutyTotals(GameState state)
    {
        int silver = 0, ore = 0, herb = 0, rep = 0, count = 0;
        foreach (var disc in state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead && d.ScheduledActivity == DiscipleActivity.HallDuty))
        {
            var (ds, do_, dh, dr) = ComputeHallDutyContribution(state, disc);
            silver += ds;
            ore += do_;
            herb += dh;
            rep += dr;
            count++;
        }
        return (silver, ore, herb, rep, count);
    }

    public int ComputeMainHallMonthlyReputationBonus(GameState state)
    {
        var mainHall = state.Sect.Halls.GetValueOrDefault("MainHall");
        if (mainHall is null || mainHall.Level <= 0 || mainHall.HeadDiscipleId is null) return 0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == mainHall.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead);
        if (head is null) return 0;
        return Math.Max(2, (int)Math.Round(4 * ctx.GetHallHeadBonusMultiplier(state, "MainHall")));
    }

    public string GetHallHeadEffectSummary(GameState state, string hallId)
    {
        var hall = state.Sect.Halls.GetValueOrDefault(hallId);
        if (hall is null || hall.Level <= 0)
            return "尚未建造（請先至「山門建設」建造）";

        var head = hall.HeadDiscipleId is null
            ? null
            : state.Disciples.FirstOrDefault(d => d.Id == hall.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead);
        if (head is null)
            return "未指派堂主（指派後可享 +10% 基礎效率＋特質加成）";

        var mult = ctx.GetHallHeadBonusMultiplier(state, hallId);
        return hallId switch
        {
            "MainHall" => $"堂主生效：月結聲望 +{ComputeMainHallMonthlyReputationBonus(state)}",
            "TrainingHall" => $"堂主生效：修為/演練倍率 ×{mult:F2}",
            "LibraryHall" => $"堂主生效：演練熟練倍率 ×{mult:F2}",
            "CommerceHall" => $"堂主生效：銀兩產出倍率 ×{mult:F2}",
            "WorkshopHall" => $"堂主生效：礦材產出倍率 ×{mult:F2}" + (ctx.HallHeadHasCraftDoubleAffixBonus(state, "WorkshopHall") ? " · 雙詞條機率提升" : ""),
            "InfirmaryHall" => $"堂主生效：藥材產出倍率 ×{mult:F2}" + (ctx.GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") > 0 ? $" · 療傷 +{ctx.GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall")}旬" : ""),
            _ => $"堂主生效：效率倍率 ×{mult:F2}"
        };
    }

    public (int TrainBaseExp, double TrainHeadMult, double LibMult, double RealmBonusMult) ComputeDecadeTrainingRates(GameState state)
    {
        var trainHall = state.Sect.Halls["TrainingHall"];
        var libHall = state.Sect.Halls["LibraryHall"];
        var mBonus = ctx.Mountain.EvaluateMountainBonuses(state);
        var tMods = ctx.GetActiveTalentModifiers(state);
        var arrearsMult = EconomyBalanceHelper.GetArrearsTrainingMultiplier(state, ctx.WorldCatalog.EconomyRules);
        var trainBaseExp = (int)Math.Round((55 + Math.Max(0, trainHall.Level - 1) * 28) * arrearsMult);
        var trainHeadMult = ctx.GetHallHeadBonusMultiplier(state, "TrainingHall");
        var libHeadMult = ctx.GetHallHeadBonusMultiplier(state, "LibraryHall");
        var libMult = (1.0 + Math.Max(0, libHall.Level - 1) * 0.15 + mBonus.SkillExpBonusRate + tMods.SkillExpBonusRate) * libHeadMult;
        var realmBonusMult = 1.0 + mBonus.RealmExpBonusRate + tMods.RealmExpBonusRate;
        return (trainBaseExp, trainHeadMult, libMult, realmBonusMult);
    }

    public int ComputeRealmExpBase(GameState state)
    {
        var rates = ComputeDecadeTrainingRates(state);
        return (int)Math.Round(rates.TrainBaseExp * rates.TrainHeadMult * rates.RealmBonusMult);
    }

    public int ComputeSkillExpBase(GameState state)
    {
        var rates = ComputeDecadeTrainingRates(state);
        return (int)Math.Round(rates.TrainBaseExp * rates.TrainHeadMult * rates.LibMult);
    }

    public DiscipleSchedulePreview PreviewDiscipleDecadeOutcome(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus == InjuryStatus.Dead)
            return new DiscipleSchedulePreview("已陣亡", IsWarning: true);

        var infHall = state.Sect.Halls["InfirmaryHall"];
        var mBonus = ctx.Mountain.EvaluateMountainBonuses(state);
        var tMods = ctx.GetActiveTalentModifiers(state);

        switch (disc.ScheduledActivity)
        {
            case DiscipleActivity.TrainRealm:
            {
                var realm = ctx.ProgCatalog.GetRealm(disc.RealmId);
                if (realm.NextRealmId is null)
                    return new DiscipleSchedulePreview("⚠ 境界已滿（建議改排）", IsWarning: true);
                var baseExp = ComputeRealmExpBase(state);
                var exp = ctx.ProgService.EstimateRealmExpGain(disc, baseExp);
                return new DiscipleSchedulePreview($"修為 +{exp}/旬");
            }
            case DiscipleActivity.TrainSkill:
            {
                var skillId = disc.ScheduledSkillId ?? disc.Loadout.ActiveSkillId;
                ctx.ProgService.TryGetSkillInfo(skillId, out var sName, out _);
                var m = disc.LearnedSkills.GetValueOrDefault(skillId);
                if (m is not null && m.Level >= ctx.ProgCatalog.MaxMasteryLevel)
                    return new DiscipleSchedulePreview($"⚠ 《{sName}》已滿層（建議改排）", IsWarning: true);
                var baseExp = ComputeSkillExpBase(state);
                var exp = ctx.ProgService.EstimateSkillExpGain(disc, skillId, baseExp);
                return new DiscipleSchedulePreview($"演練《{sName}》+{exp}/旬");
            }
            case DiscipleActivity.HallDuty:
            {
                var (s, o, h, r) = ComputeHallDutyContribution(state, disc);
                var parts = new List<string>(4);
                if (s > 0) parts.Add($"銀+{s}");
                if (o > 0) parts.Add($"礦+{o}");
                if (h > 0) parts.Add($"藥+{h}");
                if (r > 0) parts.Add($"望+{r}");
                return new DiscipleSchedulePreview(parts.Count > 0 ? $"值守產出：{string.Join(" / ", parts)}" : "值守無額外產出");
            }
            case DiscipleActivity.Recuperate:
            {
                if (disc.InjuryStatus == InjuryStatus.Healthy)
                    return new DiscipleSchedulePreview("⚠ 無傷勢（療傷無收益）", IsWarning: true);
                var recovery = 1 + (infHall.Level >= 2 ? 1 : 0) + ctx.GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") + mBonus.ExtraInjuryRecovery + tMods.InjuryRecoveryBonus + 1;
                return new DiscipleSchedulePreview($"療傷 -{recovery}旬");
            }
            default:
                return new DiscipleSchedulePreview("無排程");
        }
    }

    public (int SilverGain, int OreGain, int HerbGain) ComputeDecadeIncome(GameState state, MountainBonusSummary mBonus)
    {
        var commHall = state.Sect.Halls["CommerceHall"];
        var workHall = state.Sect.Halls["WorkshopHall"];
        var infHall = state.Sect.Halls["InfirmaryHall"];
        var commMult = ctx.GetHallHeadBonusMultiplier(state, "CommerceHall");
        var workMult = ctx.GetHallHeadBonusMultiplier(state, "WorkshopHall");
        var infMult = ctx.GetHallHeadBonusMultiplier(state, "InfirmaryHall");
        var commBase = commHall.Level > 0 ? 75 + (commHall.Level - 1) * 45 : 20;
        var workBase = workHall.Level > 0 ? 5 + (workHall.Level - 1) * 3 : 1;
        var infBase = infHall.Level > 0 ? 5 + (infHall.Level - 1) * 3 : 1;
        var (dutySilver, dutyOre, dutyHerb, _, _) = ComputeHallDutyTotals(state);
        var tMods = ctx.GetActiveTalentModifiers(state);
        var silverGain = (int)Math.Round(((commBase + state.Sect.Resources.OuterDisciples * 4 + mBonus.FlatSilverPerDecade) * commMult * (1.0 + mBonus.SilverPercentBonus) + dutySilver) * (1.0 + tMods.SilverIncomeBonusRate));
        var oreGain = (int)Math.Round((workBase + mBonus.FlatOrePerDecade) * workMult) + dutyOre;
        var herbGain = (int)Math.Round((infBase + mBonus.FlatHerbPerDecade) * infMult) + dutyHerb;
        return (silverGain, oreGain, herbGain);
    }

    public int GetMaxCoreDisciples(GameState state)
    {
        var lv = state.Sect.Halls.GetValueOrDefault("MainHall")?.Level ?? 1;
        return 5 + Math.Max(0, lv - 1) * 2 + ctx.Mountain.EvaluateMountainBonuses(state).ExtraMaxDisciples;
    }

    public CampaignActionResult SetDiscipleSchedule(GameState state, string discipleId, DiscipleActivity activity, string? skillId = null)
    {
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        disc.ScheduledActivity = activity;
        disc.ScheduledSkillId = activity == DiscipleActivity.TrainSkill
            ? (skillId is not null && disc.LearnedSkills.ContainsKey(skillId) ? skillId : disc.Loadout.ActiveSkillId)
            : null;
        return CampaignActionResult.Ok($"已設定 {disc.Name} 本旬排程為 {CampaignEngine.GetActivityDisplayName(activity)}。");
    }

    public CampaignActionResult AttemptAllReadyBreakthroughs(GameState state)
    {
        var results = new List<string>();
        foreach (var d in state.Disciples)
        {
            if (d.InjuryStatus is InjuryStatus.Dead or InjuryStatus.SevereInjury) continue;
            if (!ctx.ProgService.IsBreakthroughReady(state, d)) continue;
            var res = ctx.ProgService.AttemptBreakthrough(state, d.Id);
            if (!res.Success) continue;
            var newRealm = ctx.ProgCatalog.GetRealm(d.RealmId);
            results.Add($"{d.Name}→{newRealm.Name}");
        }

        if (results.Count == 0)
            return CampaignActionResult.Fail("目前無可立即突破之弟子（可能缺破境丹或重傷）。");

        var msg = $"一鍵破境完成：{string.Join("、", results)}！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult PaySalaryArrears(GameState state)
    {
        var arrears = Math.Max(0, state.Sect.Resources.SalaryArrears);
        state.Sect.Resources.SalaryArrears = arrears;
        if (arrears <= 0)
            return CampaignActionResult.Fail("目前並無積欠弟子俸祿。");
        if (state.Sect.Resources.Silver <= 0)
            return CampaignActionResult.Fail($"銀兩不足（尚欠俸祿 {arrears} 銀兩）。");

        var paid = Math.Min(state.Sect.Resources.Silver, arrears);
        state.Sect.Resources.Silver -= paid;
        state.Sect.Resources.SalaryArrears -= paid;
        var msg = state.Sect.Resources.SalaryArrears == 0
            ? $"已補發全部積欠俸祿 -{paid} 銀兩，門下修煉效率恢復 100%！"
            : $"已補發部分積欠俸祿 -{paid} 銀兩（尚餘 {state.Sect.Resources.SalaryArrears} 銀兩未清）。";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }
}
