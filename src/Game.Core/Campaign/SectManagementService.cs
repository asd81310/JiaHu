using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class SectManagementService(CampaignSharedContext ctx)
{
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

            foreach (var d in state.Disciples.Where(d => d.AssignedHallId == hallId && d.Id != discipleId))
                d.AssignedHallId = null;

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

        foreach (var hallId in orderedPhaseB)
        {
            if (assignments.ContainsKey(hallId)) continue;
            var fallback = alive.FirstOrDefault(d => !usedDisciples.Contains(d.Id));
            if (fallback is null) break;
            assignments[hallId] = fallback.Id;
            usedDisciples.Add(fallback.Id);
        }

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
        var maxCount = ctx.Schedule.GetMaxCoreDisciples(state);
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
}
