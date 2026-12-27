using JiaHu.Core.Common;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class EconomyCraftingService(CampaignSharedContext ctx)
{
    public int GetRefinePillHerbCost(GameState state)
    {
        var mods = ctx.GetActiveTalentModifiers(state);
        return Math.Max(1, 10 - mods.RefinePillHerbDiscount);
    }

    public (int SilverCost, int OreCost) GetEquipmentCraftCost(GameState state, ItemRarity rarity)
    {
        var (silverCost, oreCost) = CampaignEngine.GetEquipmentCraftCost(rarity);
        var mods = ctx.GetActiveTalentModifiers(state);
        return (silverCost, Math.Max(1, oreCost - mods.CraftOreDiscount));
    }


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


    public void RestoreCustomSkillsToCatalog(GameState state)
    {
        foreach (var custom in state.Sect.CustomActiveSkills)
        {
            if (!ctx.BattleCatalog.ActiveSkills.Any(x => x.Id == custom.Id))
            {
                ctx.BattleCatalog.ActiveSkills.Add(custom);
            }
        }
        ctx.BattleCatalog.RebuildIndexes();
    }

    public int GetMaxCoreDisciples(GameState state)
    {
        var lv = state.Sect.Halls.GetValueOrDefault("MainHall")?.Level ?? 1;
        return 5 + Math.Max(0, lv - 1) * 2 + ctx.Mountain.EvaluateMountainBonuses(state).ExtraMaxDisciples;
    }

    public CampaignActionResult UpgradeHall(GameState state, string hallId)
    {
        if (!state.Sect.Halls.TryGetValue(hallId, out var hall))
            return CampaignActionResult.Fail("找不到指定堂口。");

        if (ctx.ConstructionCatalog is not null && state.Sect.MountainGrid.Tiles.Count > 0)
        {
            var tile = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.BuildingDefId == hallId);
            if (tile is null)
                return CampaignActionResult.Fail($"請先至「山門建設」選地建造【{ctx.WorldCatalog.GetHall(hallId).Name}】！");
            return ctx.Mountain.UpgradeTileBuilding(state, tile.X, tile.Y);
        }

        var def = ctx.WorldCatalog.GetHall(hallId);
        if (hall.Level >= def.MaxLevel)
            return CampaignActionResult.Fail($"【{def.Name}】已達最高等級（Lv.{def.MaxLevel}）。");

        var silverCost = def.UpgradeSilverCosts[hall.Level];
        var oreCost = def.UpgradeOreCosts[hall.Level];
        if (state.Sect.Resources.Silver < silverCost || state.Sect.Resources.Ore < oreCost)
            return CampaignActionResult.Fail($"資源不足（需銀兩 {silverCost}、礦材 {oreCost}）。");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.Ore -= oreCost;
        hall.Level++;
        var msg = $"【{def.Name}】升至 Lv.{hall.Level}！（消耗 {silverCost} 銀兩、{oreCost} 礦材）";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public string GetBuildingUpgradeEffectPreview(string buildingDefId, int currentLevel, int nextLevel)
    {
        var cur = Math.Max(0, currentLevel - 1);
        var nxt = Math.Max(0, nextLevel - 1);

        switch (buildingDefId)
        {
            case "MainHall":
                return $"核心弟子編制 {5 + cur * 2}→{5 + nxt * 2}";
            case "TrainingHall":
                return $"基礎修為/演練 {55 + cur * 28}→{55 + nxt * 28}/旬";
            case "LibraryHall":
                return $"演練熟練加成 +{(int)Math.Round(cur * 15.0)}%→+{(int)Math.Round(nxt * 15.0)}%";
            case "CommerceHall":
                return $"基礎產銀 {75 + cur * 45}→{75 + nxt * 45}/旬";
            case "WorkshopHall":
            {
                var text = $"基礎產礦 {5 + cur * 3}→{5 + nxt * 3}/旬";
                if (currentLevel < 2 && nextLevel >= 2)
                    text += "、解鎖雙詞條與傳世神兵鍛造";
                return text;
            }
            case "InfirmaryHall":
            {
                var text = $"基礎產藥 {5 + cur * 3}→{5 + nxt * 3}/旬";
                if (currentLevel < 2 && nextLevel >= 2)
                    text += "、全門療傷速度 +1旬/旬";
                return text;
            }
        }

        var def = ctx.ConstructionCatalog?.Buildings.FirstOrDefault(b => b.Id == buildingDefId);
        if (def is not null)
        {
            var parts = new List<string>();
            if (def.SilverPerDecade != 0)
                parts.Add($"產銀 {def.SilverPerDecade * currentLevel}→{def.SilverPerDecade * nextLevel}/旬");
            if (def.OrePerDecade != 0)
                parts.Add($"產礦 {def.OrePerDecade * currentLevel}→{def.OrePerDecade * nextLevel}/旬");
            if (def.HerbPerDecade != 0)
                parts.Add($"產藥 {def.HerbPerDecade * currentLevel}→{def.HerbPerDecade * nextLevel}/旬");
            if (def.ExtraMaxDisciples != 0)
                parts.Add($"弟子編制 +{def.ExtraMaxDisciples * currentLevel}→+{def.ExtraMaxDisciples * nextLevel}");
            if (def.RealmExpBonusRate != 0)
                parts.Add($"修為加成 +{(int)Math.Round(def.RealmExpBonusRate * currentLevel * 100)}%→+{(int)Math.Round(def.RealmExpBonusRate * nextLevel * 100)}%");
            if (def.SkillExpBonusRate != 0)
                parts.Add($"熟練加成 +{(int)Math.Round(def.SkillExpBonusRate * currentLevel * 100)}%→+{(int)Math.Round(def.SkillExpBonusRate * nextLevel * 100)}%");
            if (parts.Count > 0)
                return string.Join("、", parts);
        }

        return $"等級 Lv.{currentLevel}→Lv.{nextLevel}";
    }

    public CampaignActionResult AssignHallHead(GameState state, string hallId, string? discipleId)
    {
        if (!state.Sect.Halls.TryGetValue(hallId, out var hall))
            return CampaignActionResult.Fail("找不到指定堂口。");

        if (discipleId is not null)
        {
            if (hall.Level <= 0)
                return CampaignActionResult.Fail($"請先於「山門建設」建造【{ctx.WorldCatalog.GetHall(hallId).Name}】，再指派堂主。");

            var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
            if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
                return CampaignActionResult.Fail("無法指派不存在或已陣亡的弟子。");

            // Clear any previous occupant of this hall
            foreach (var d in state.Disciples.Where(d => d.AssignedHallId == hallId && d.Id != discipleId))
                d.AssignedHallId = null;

            // Remove from any previous hall head slot
            foreach (var h in state.Sect.Halls.Values)
            {
                if (h.HeadDiscipleId == discipleId) h.HeadDiscipleId = null;
            }
            disc.AssignedHallId = hallId;
            hall.HeadDiscipleId = discipleId;
            var msg = $"任命【{disc.Name}】為【{ctx.WorldCatalog.GetHall(hallId).Name}】堂主。";
            CampaignSharedContext.AddChronicle(state, msg);
            return CampaignActionResult.Ok(msg, msg);
        }

        if (hall.HeadDiscipleId is not null)
        {
            var prev = state.Disciples.FirstOrDefault(d => d.Id == hall.HeadDiscipleId);
            if (prev is not null && prev.AssignedHallId == hallId)
                prev.AssignedHallId = null;
        }
        foreach (var d in state.Disciples.Where(d => d.AssignedHallId == hallId))
            d.AssignedHallId = null;
        hall.HeadDiscipleId = null;
        return CampaignActionResult.Ok($"已撤下【{ctx.WorldCatalog.GetHall(hallId).Name}】堂主。");
    }

    public string GetHallHeadCandidateLabel(string hallId, DiscipleState disc)
    {
        var hallDef = ctx.WorldCatalog.GetHall(hallId);
        var traitBonus = ctx.GetMatchingHallHeadTraitBonus(hallId, disc);
        var pct = (int)Math.Round((0.10 + traitBonus) * 100);
        if (traitBonus > 0 && !string.IsNullOrEmpty(hallDef.PreferredTraitId))
        {
            var tName = ctx.ProgCatalog.GetTrait(hallDef.PreferredTraitId).Name;
            return $"{disc.Name} ★{tName} (+{pct}%)";
        }
        return $"{disc.Name} (+{pct}%)";
    }

    public CampaignActionResult AutoAssignHallHeads(GameState state)
    {
        var builtHalls = state.Sect.Halls.Values.Where(h => h.Level > 0).ToList();
        if (builtHalls.Count == 0)
            return CampaignActionResult.Fail("目前尚無已建造的核心堂口。");

        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        if (alive.Count == 0)
            return CampaignActionResult.Fail("目前無在世弟子可供指派。");

        var previous = builtHalls.ToDictionary(h => h.HallId, h => h.HeadDiscipleId);
        var builtIds = builtHalls.Select(h => h.HallId).ToHashSet();

        string[] phaseAOrder = ["CommerceHall", "WorkshopHall", "InfirmaryHall", "LibraryHall", "TrainingHall", "MainHall"];
        string[] phaseBOrder = ["CommerceHall", "TrainingHall", "LibraryHall", "WorkshopHall", "InfirmaryHall", "MainHall"];

        var orderedPhaseA = phaseAOrder.Where(builtIds.Contains)
            .Concat(builtHalls.Select(h => h.HallId).Where(id => !phaseAOrder.Contains(id)))
            .ToList();
        var orderedPhaseB = phaseBOrder.Where(builtIds.Contains)
            .Concat(builtHalls.Select(h => h.HallId).Where(id => !phaseBOrder.Contains(id)))
            .ToList();

        var assignments = new Dictionary<string, string>();
        var usedDisciples = new HashSet<string>();
        var matchedCount = 0;

        // Phase A: assign specialists whose PreferredTraitId matches each built hall
        foreach (var hallId in orderedPhaseA)
        {
            var best = alive
                .Select((d, idx) => (Disc: d, Index: idx, Bonus: ctx.GetMatchingHallHeadTraitBonus(hallId, d)))
                .Where(x => !usedDisciples.Contains(x.Disc.Id) && x.Bonus > 0)
                .OrderByDescending(x => x.Bonus)
                .ThenBy(x => x.Index)
                .FirstOrDefault();
            if (best.Disc is not null)
            {
                assignments[hallId] = best.Disc.Id;
                usedDisciples.Add(best.Disc.Id);
                matchedCount++;
            }
        }

        // Phase B: fill remaining built halls with unassigned alive disciples
        foreach (var hallId in orderedPhaseB)
        {
            if (assignments.ContainsKey(hallId)) continue;
            var fallback = alive.FirstOrDefault(d => !usedDisciples.Contains(d.Id));
            if (fallback is null) break;
            assignments[hallId] = fallback.Id;
            usedDisciples.Add(fallback.Id);
        }

        // Synchronize hall.HeadDiscipleId and disc.AssignedHallId strictly for built halls
        foreach (var hall in builtHalls)
        {
            hall.HeadDiscipleId = assignments.GetValueOrDefault(hall.HallId);
        }
        foreach (var disc in state.Disciples)
        {
            if (disc.AssignedHallId is not null && builtIds.Contains(disc.AssignedHallId))
                disc.AssignedHallId = null;
        }
        foreach (var (hallId, discId) in assignments)
        {
            var disc = state.Disciples.FirstOrDefault(d => d.Id == discId);
            if (disc is not null) disc.AssignedHallId = hallId;
        }

        var changed = builtHalls.Any(h => previous[h.HallId] != h.HeadDiscipleId);
        var msg = $"已一鍵指派堂主：{assignments.Count} 座堂口（其中 {matchedCount} 位特質契合）";
        if (changed)
            CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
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

    public CampaignActionResult CoachDiscipleRealm(GameState state, string discipleId)
    {
        const int silverCost = 60;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
            return CampaignActionResult.Fail("找不到指定在世弟子。");
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（掌門指點需 {silverCost} 銀兩）。");

        state.Sect.Resources.Silver -= silverCost;
        var res = ctx.ProgService.CultivateRealm(state, discipleId, 55);
        return res.Success
            ? CampaignActionResult.Ok($"消耗 {silverCost} 銀兩：{res.Message}", res.Message)
            : CampaignActionResult.Fail(res.Message);
    }

    public CampaignActionResult CoachDiscipleSkill(GameState state, string discipleId, string skillId)
    {
        const int silverCost = 45;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
            return CampaignActionResult.Fail("找不到指定在世弟子。");
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（演武陪練需 {silverCost} 銀兩）。");

        state.Sect.Resources.Silver -= silverCost;
        var res = ctx.ProgService.TrainSkill(state, discipleId, skillId, 65);
        return res.Success
            ? CampaignActionResult.Ok($"消耗 {silverCost} 銀兩：{res.Message}", res.Message)
            : CampaignActionResult.Fail(res.Message);
    }

    public CampaignActionResult HireRecruit(GameState state, string candidateId)
    {
        var candidate = state.World.RecruitCandidates.FirstOrDefault(c => c.CandidateId == candidateId);
        if (candidate is null) return CampaignActionResult.Fail("找不到該招募候選弟子。");

        var aliveCount = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead);
        var maxCount = GetMaxCoreDisciples(state);
        if (aliveCount >= maxCount)
            return CampaignActionResult.Fail($"核心弟子編制已滿（{aliveCount}/{maxCount}），請先升級議事殿。");

        if (state.Sect.Resources.Silver < candidate.HireCost)
            return CampaignActionResult.Fail($"銀兩不足（需 {candidate.HireCost}）。");

        state.Sect.Resources.Silver -= candidate.HireCost;
        state.World.RecruitCandidates.Remove(candidate);

        var id = $"ply_rec_{state.World.NextIdCounter++}";
        var disc = new DiscipleState
        {
            Id = id,
            Name = candidate.Name,
            Title = candidate.Title,
            RealmId = "realm_1",
            RealmExp = 0,
            Potential = candidate.Potential,
            MaxHp = candidate.MaxHp,
            Atk = candidate.Atk,
            Def = candidate.Def,
            Speed = candidate.Speed,
            MaxGuard = candidate.MaxGuard,
            MaxQi = 100,
            InjuryStatus = InjuryStatus.Healthy,
            TraitIds = [.. candidate.TraitIds],
            Loadout = new DiscipleLoadout
            {
                Role = candidate.Role,
                ActiveSkillId = candidate.ActiveSkillId,
                InternalArtId = candidate.InternalArtId,
                PassiveRuleId = candidate.PassiveRuleId
            }
        };
        disc.LearnedSkills[candidate.ActiveSkillId] = new SkillMasteryState { SkillId = candidate.ActiveSkillId, Level = 1 };
        disc.LearnedSkills[candidate.InternalArtId] = new SkillMasteryState { SkillId = candidate.InternalArtId, Level = 1 };
        disc.LearnedSkills[candidate.PassiveRuleId] = new SkillMasteryState { SkillId = candidate.PassiveRuleId, Level = 1 };
        state.Disciples.Add(disc);

        var msg = $"招募新核心弟子【{disc.Name}】（潛質 {disc.Potential:F2}，花費 {candidate.HireCost} 銀兩）！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public static (int SilverCost, int OreCost) GetEquipmentCraftCost(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => (90, 6),
        ItemRarity.Fine => (160, 12),
        ItemRarity.Legendary => (420, 28),
        _ => (260, 18)
    };

    public CampaignActionResult CraftEquipment(GameState state, string equipDefId, int? seedOverride = null)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var def = ctx.ProgCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == equipDefId);
        if (def is null) return CampaignActionResult.Fail("找不到指定裝備配方。");
        if (def.Rarity == ItemRarity.Legendary) return CampaignActionResult.Fail("傳世神兵請使用「鍛造傳世」功能。");

        var (silverCost, oreCost) = GetEquipmentCraftCost(state, def.Rarity);
        if (state.Sect.Resources.Silver < silverCost || state.Sect.Resources.Ore < oreCost)
            return CampaignActionResult.Fail($"打造資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.Ore -= oreCost;
        var instance = new EquipmentItemState
        {
            InstanceId = $"item_{state.World.NextIdCounter++}_{def.Id}",
            EquipmentDefId = def.Id,
            RolledRarity = def.Rarity
        };

        if (ctx.EquipmentExpansion is not null && ctx.EquipmentExpansion.Affixes.Count > 0)
        {
            var rng = seedOverride.HasValue
                ? new Random(seedOverride.Value)
                : DeterministicSeed.CreateRng(state.CampaignSeed, "craft", state.World.NextIdCounter);
            var workLv = state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 1;
            var hasArtisan = ctx.HallHeadHasCraftDoubleAffixBonus(state, "WorkshopHall");
            var doubleAffixChance = 40 + ctx.GetActiveTalentModifiers(state).ExtraAffixChancePercent;
            var affixCount = (workLv >= 2 || hasArtisan || rng.Next(100) < doubleAffixChance) ? 2 : 1;
            if (affixCount >= 2 && instance.RolledRarity < ItemRarity.Rare) instance.RolledRarity = ItemRarity.Rare;

            var rolled = ctx.EquipmentExpansion.Affixes.OrderBy(_ => rng.Next()).Take(affixCount).ToList();
            instance.AffixIds.AddRange(rolled.Select(a => a.Id));
            instance.CustomName = $"{string.Join("·", rolled.Select(a => a.Prefix))} {def.Name}";
        }

        state.Sect.InventoryItems.Add(instance);
        var displayName = ctx.ProgService.GetItemDisplayName(instance);
        var msg = $"工坊成功打造【{displayName}】（已收入倉庫）！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public (int SilverCost, int OreCost) GetEnhanceCost(GameState state, EquipmentItemState item)
    {
        var (silverCost, oreCost) = EquipmentScoringHelper.GetEnhanceCost(item.EnhanceLevel, ctx.EquipmentExpansion);
        if (silverCost <= 0 && oreCost <= 0) return (0, 0);
        var mods = ctx.GetActiveTalentModifiers(state);
        return (silverCost, Math.Max(1, oreCost - mods.CraftOreDiscount));
    }

    private static EquipmentItemState? FindEquipmentItem(GameState state, string itemInstanceId, out DiscipleState? owner)
    {
        var inv = state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == itemInstanceId);
        if (inv is not null)
        {
            owner = null;
            return inv;
        }

        foreach (var d in state.Disciples)
        {
            if (d.WeaponInstance?.InstanceId == itemInstanceId)
            {
                owner = d;
                return d.WeaponInstance;
            }
            if (d.ArmorInstance?.InstanceId == itemInstanceId)
            {
                owner = d;
                return d.ArmorInstance;
            }
        }

        owner = null;
        return null;
    }

    public CampaignActionResult EnhanceEquipment(GameState state, string itemInstanceId)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var item = FindEquipmentItem(state, itemInstanceId, out var owner);
        if (item is null) return CampaignActionResult.Fail("找不到該裝備。");
        if (item.EnhanceLevel >= EquipmentScoringHelper.MaxEnhanceLevel) return CampaignActionResult.Fail("裝備已達最高強化等級（+5）。");

        var (silverCost, oreCost) = GetEnhanceCost(state, item);
        if (state.Sect.Resources.Ore < oreCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"強化資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Ore -= oreCost;
        state.Sect.Resources.Silver -= silverCost;
        item.EnhanceLevel++;
        var ownerTag = owner is not null ? $"（【{owner.Name}】穿戴中）" : "";
        var msg = $"工坊強化成功：【{ctx.ProgService.GetItemDisplayName(item)}】{ownerTag}（消耗 {silverCost} 銀兩、{oreCost} 礦材）！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult ReforgeEquipmentAffixes(GameState state, string itemInstanceId, int? seedOverride = null)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        if (ctx.EquipmentExpansion is null) return CampaignActionResult.Fail("未載入詞條擴充目錄。");
        var item = FindEquipmentItem(state, itemInstanceId, out var owner);
        if (item is null) return CampaignActionResult.Fail("找不到該裝備。");

        const int oreCost = 8;
        const int silverCost = 110;
        if (state.Sect.Resources.Ore < oreCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"洗煉資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Ore -= oreCost;
        state.Sect.Resources.Silver -= silverCost;
        var def = ctx.ProgCatalog.GetEquipment(item.EquipmentDefId);
        var rng = seedOverride.HasValue
            ? new Random(seedOverride.Value)
            : DeterministicSeed.CreateRng(state.CampaignSeed, "reforge", state.World.NextIdCounter++);
        var prevSet = item.AffixIds.OrderBy(x => x, StringComparer.Ordinal).ToList();
        var count = Math.Max(1, item.AffixIds.Count);
        var rolled = ctx.EquipmentExpansion.Affixes.OrderBy(_ => rng.Next()).Take(count).ToList();
        if (prevSet.Count > 0 && ctx.EquipmentExpansion.Affixes.Count > count)
        {
            var newSet = rolled.Select(a => a.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (newSet.SequenceEqual(prevSet, StringComparer.Ordinal))
            {
                rolled = ctx.EquipmentExpansion.Affixes.OrderBy(_ => rng.Next()).Take(count).ToList();
            }
        }
        item.AffixIds = rolled.Select(a => a.Id).ToList();
        item.CustomName = $"{string.Join("·", rolled.Select(a => a.Prefix))} {def.Name}";
        if (count >= 1 && (item.RolledRarity is null || ctx.ProgService.GetItemRarity(item) == ItemRarity.Common))
        {
            item.RolledRarity = count >= 2 ? ItemRarity.Rare : ItemRarity.Fine;
        }

        var ownerTag = owner is not null ? $"（【{owner.Name}】穿戴中）" : "";
        var msg = $"工坊洗煉完成：【{ctx.ProgService.GetItemDisplayName(item)}】{ownerTag}！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult ForgeLegendaryEquipment(GameState state, string legendaryDefId)
    {
        if (ctx.EquipmentExpansion is null) return CampaignActionResult.Fail("未載入傳世神兵目錄。");
        var def = ctx.EquipmentExpansion.LegendaryEquipment.FirstOrDefault(l => l.Id == legendaryDefId);
        if (def is null) return CampaignActionResult.Fail("找不到指定傳世神兵配方。");
        if (state.Sect.ForgedLegendaryIds.Contains(def.Id))
            return CampaignActionResult.Fail($"傳世神兵【{def.Name}】已於本局鍛造過，天下僅此一件！");

        var workLv = state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0;
        if (workLv < 2 && state.Sect.Tier < SectTier.SecondRate)
            return CampaignActionResult.Fail("需將工坊升至 Lv.2 或門派達【二流門派】方可鍛造傳世神兵。");

        var (silverCost, oreCost) = GetEquipmentCraftCost(state, def.Rarity);
        if (state.Sect.Resources.Ore < oreCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"鍛造傳世神兵資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Ore -= oreCost;
        state.Sect.Resources.Silver -= silverCost;
        state.Sect.ForgedLegendaryIds.Add(def.Id);
        state.Sect.InventoryItems.Add(new EquipmentItemState
        {
            InstanceId = $"leg_{state.World.NextIdCounter++}_{def.Id}",
            EquipmentDefId = def.Id,
            RolledRarity = ItemRarity.Legendary
        });

        var msg = $"【傳世出世】工坊耗盡心力鍛成天下神兵《{def.Name}》！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult RefineBreakthroughPill(GameState state)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var herbCost = GetRefinePillHerbCost(state);
        const int silverCost = 80;
        if (state.Sect.Resources.Herb < herbCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"煉丹資源不足（需 {herbCost} 藥材、{silverCost} 銀兩）。");

        state.Sect.Resources.Herb -= herbCost;
        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.BreakthroughPills++;
        var msg = "丹房成功煉製【破境丹 ×1】！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult UnlockManualFromScrolls(GameState state)
    {
        var libLv = state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0;
        if (libLv < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        const int scrollCost = 2;
        if (state.Sect.Resources.ManualScroll < scrollCost)
            return CampaignActionResult.Fail($"殘卷不足（需 {scrollCost} 份）。");

        var lockedPool = ctx.BattleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(ctx.BattleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(ctx.BattleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Where(x => !state.Sect.UnlockedManualIds.Contains(x.Id))
            .ToList();

        if (lockedPool.Count == 0)
            return CampaignActionResult.Fail("藏經閣已收錄現有全部秘籍！");

        var canUnlockMaster = libLv >= 2 || state.Sect.Tier >= SectTier.SecondRate;
        var chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Basic);
        if (string.IsNullOrEmpty(chosen.Id))
        {
            chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Advanced);
        }
        if (string.IsNullOrEmpty(chosen.Id))
        {
            if (!canUnlockMaster)
                return CampaignActionResult.Fail("需將【藏經閣】升至 Lv.2 或晉升【二流門派】後方可復原鎮派絕學。");
            chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Master);
        }

        if (string.IsNullOrEmpty(chosen.Id))
            return CampaignActionResult.Fail("藏經閣已收錄現有全部秘籍！");

        state.Sect.Resources.ManualScroll -= scrollCost;
        state.Sect.UnlockedManualIds.Add(chosen.Id);
        ctx.ProgService.TryGetSkillInfo(chosen.Id, out var name, out _);
        var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(chosen.Tier);
        var msg = $"藏經閣研讀殘卷，成功復原[{tierLabel}]秘籍【{name}】！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult TreatInjuryWithHerbs(GameState state, string discipleId)
    {
        if ((state.Sect.Halls.GetValueOrDefault("InfirmaryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【醫館】！");
        const int herbCost = 8;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus is InjuryStatus.Healthy or InjuryStatus.Dead)
            return CampaignActionResult.Fail("該弟子無需急診療傷。");
        if (state.Sect.Resources.Herb < herbCost)
            return CampaignActionResult.Fail($"藥材不足（需 {herbCost} 藥材）。");

        state.Sect.Resources.Herb -= herbCost;
        disc.InjuryDecadesLeft = Math.Max(0, disc.InjuryDecadesLeft - 1);
        if (disc.InjuryDecadesLeft <= 0)
        {
            disc.InjuryStatus = InjuryStatus.Healthy;
            var msg = $"醫館消耗 {herbCost} 藥材，【{disc.Name}】傷勢痊癒！";
            CampaignSharedContext.AddChronicle(state, msg);
            return CampaignActionResult.Ok(msg, msg);
        }

        var msg2 = $"醫館消耗 {herbCost} 藥材，【{disc.Name}】傷勢減緩（餘 {disc.InjuryDecadesLeft} 旬）。";
        return CampaignActionResult.Ok(msg2, msg2);
    }

    public string PreviewCustomSkillFusion(
        GameState state,
        string discipleId,
        string primaryActiveSkillId,
        string secondarySkillId)
    {
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return "請先選擇弟子。";

        var baseActive = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(s => s.Id == primaryActiveSkillId);
        if (baseActive is null) return "主武學必須為已習得外功。";

        var pLv = disc.LearnedSkills.GetValueOrDefault(primaryActiveSkillId)?.Level ?? 0;
        var sLv = disc.LearnedSkills.GetValueOrDefault(secondarySkillId)?.Level ?? 0;
        if (primaryActiveSkillId == secondarySkillId) return "主外功與輔武學不可相同。";
        if (pLv < 5 || sLv < 3)
            return $"尚未達標：需主外功 Lv.5、輔武學 Lv.3（目前主 Lv.{pLv} / 輔 Lv.{sLv}）";

        var secTags = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? ctx.BattleCatalog.InternalArts.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? ctx.BattleCatalog.PassiveRules.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? [];
        var inheritHint = secTags.Contains(CombatTag.Poison) ? "附加劇毒"
            : secTags.Contains(CombatTag.Bleed) ? "附加流血"
            : secTags.Contains(CombatTag.Stun) ? "點穴0.8s"
            : secTags.Contains(CombatTag.InternalInjury) ? "附加內傷"
            : secTags.Contains(CombatTag.Shield) ? "護盾+65"
            : "雙標籤共鳴";

        var dmg = Math.Round(baseActive.DamageMultiplier * 1.22, 2);
        var qi = Math.Max(35, baseActive.QiCost - 4);
        var cd = Math.Max(1.6, baseActive.CooldownSeconds - 0.3);
        return $"✓ 可自創：威力 ×{dmg:F2} / 耗氣 {qi} / CD {cd:F1}s / 繼承【{inheritHint}】";
    }

    public CampaignActionResult FuseCustomSkill(
        GameState state,
        string discipleId,
        string primaryActiveSkillId,
        string secondarySkillId,
        string customName)
    {
        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        if (!disc.LearnedSkills.TryGetValue(primaryActiveSkillId, out var primaryMastery) || primaryMastery.Level < 5)
            return CampaignActionResult.Fail("主外功必須先修至第 5 層（登峰造極）才可融會自創。");
        if (!disc.LearnedSkills.TryGetValue(secondarySkillId, out var secMastery) || secMastery.Level < 3)
            return CampaignActionResult.Fail("輔武學至少需達第 3 層（小成）。");
        if (primaryActiveSkillId == secondarySkillId)
            return CampaignActionResult.Fail("主外功與輔武學不可相同。");

        const int scrollCost = 2;
        const int silverCost = 250;
        if (state.Sect.Resources.ManualScroll < scrollCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"自創資源不足（需 {scrollCost} 殘卷、{silverCost} 銀兩）。");

        var baseActive = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(s => s.Id == primaryActiveSkillId);
        if (baseActive is null) return CampaignActionResult.Fail("主武學必須為外功。");

        state.Sect.Resources.ManualScroll -= scrollCost;
        state.Sect.Resources.Silver -= silverCost;

        var customId = $"custom_{state.World.NextIdCounter++}";
        var finalName = string.IsNullOrWhiteSpace(customName) ? $"{disc.Name}·自創{baseActive.Name}" : customName.Trim();

        // Inherit tags & secondary mechanic effect from secondary skill (true fusion!)
        var mergedTags = new List<CombatTag>(baseActive.Tags);
        var mergedEffects = new List<EffectDef>(baseActive.Effects);
        var secTags = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? ctx.BattleCatalog.InternalArts.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? ctx.BattleCatalog.PassiveRules.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? [];
        foreach (var t in secTags)
        {
            if (!mergedTags.Contains(t)) mergedTags.Add(t);
        }
        if (secTags.Contains(CombatTag.Poison)) mergedEffects.Add(new EffectDef(EffectType.ApplyPoison, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Bleed)) mergedEffects.Add(new EffectDef(EffectType.ApplyBleed, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Stun)) mergedEffects.Add(new EffectDef(EffectType.ApplyStun, 0.8, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.InternalInjury)) mergedEffects.Add(new EffectDef(EffectType.ApplyInternalInjury, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Shield)) mergedEffects.Add(new EffectDef(EffectType.GrantShield, 65, 0, TargetRule.Self));

        var newSkill = new ActiveSkillDef
        {
            Id = customId,
            Name = finalName,
            Description = $"由【{disc.Name}】以《{baseActive.Name}》為本融會自創之絕學（繼承副武學特性）。",
            Tier = MartialTier.Master,
            Tags = mergedTags,
            QiCost = Math.Max(35, baseActive.QiCost - 4),
            CooldownSeconds = Math.Max(1.6, baseActive.CooldownSeconds - 0.3),
            TargetRule = baseActive.TargetRule,
            DamageMultiplier = Math.Round(baseActive.DamageMultiplier * 1.22, 2),
            GuardDamage = Math.Round(baseActive.GuardDamage * 1.18, 1),
            BonusDamageWhenGuardBroken = baseActive.BonusDamageWhenGuardBroken,
            IsAoE = baseActive.IsAoE,
            Effects = mergedEffects
        };

        state.Sect.CustomActiveSkills.Add(newSkill);
        state.Sect.UnlockedManualIds.Add(customId);
        ctx.BattleCatalog.ActiveSkills.Add(newSkill);
        ctx.BattleCatalog.RebuildIndexes();
        disc.LearnedSkills[customId] = new SkillMasteryState { SkillId = customId, Level = 3, Exp = 0 };
        disc.Loadout.ActiveSkillId = customId;

        var msg = $"【{disc.Name}】融會貫通，自創宗門絕學《{finalName}》（直接小成第 3 層）！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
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
