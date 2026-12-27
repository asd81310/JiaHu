using JiaHu.Core.Bridge;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class WorldDiplomacyService(CampaignSharedContext ctx)
{
    public int GetFactionManualExchangeCost(GameState state, int relation)
    {
        var baseCost = CampaignEngine.GetFactionManualExchangeCost(relation);
        var mods = ctx.GetActiveTalentModifiers(state);
        return Math.Max(40, baseCost - mods.ExchangeSilverDiscount);
    }


    public bool CanGiftFaction(GameState state, string factionId, out string? disabledReason)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null)
        {
            disabledReason = "找不到指定門派。";
            return false;
        }
        if (fac.Id == CampaignEngine.CrimsonAllianceFactionId)
        {
            disabledReason = "【赤血教總壇】乃武林公敵，不接受贈禮交好！";
            return false;
        }
        if (fac.Defeated)
        {
            disabledReason = $"【{fac.Name}】已遭重創，無需再行贈禮。";
            return false;
        }
        const int silverCost = 120;
        if (state.Sect.Resources.Silver < silverCost)
        {
            disabledReason = $"銀兩不足（贈禮需 {silverCost} 銀兩，目前 {state.Sect.Resources.Silver}）。";
            return false;
        }
        disabledReason = null;
        return true;
    }

    public CampaignActionResult GiftFaction(GameState state, string factionId)
    {
        if (!CanGiftFaction(state, factionId, out var disabledReason))
            return CampaignActionResult.Fail(disabledReason ?? "無法贈禮。");

        var fac = state.World.Factions.First(f => f.Id == factionId);
        const int silverCost = 120;
        state.Sect.Resources.Silver -= silverCost;
        var relDelta = 18 + ctx.GetActiveTalentModifiers(state).GiftRelationBonus;
        fac.Relation = Math.Clamp(fac.Relation + relDelta, -100, 100);
        var msg = $"贈禮【{fac.Name}】（-{silverCost} 銀兩），關係提升至 {fac.Relation}。";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public string GetFormationDisplayName(string formationId) =>
        ctx.BattleCatalog.Formations.FirstOrDefault(f => f.Id == formationId)?.Name ?? formationId;

    public string[] GetFactionManualPool(string factionId)
    {
        var fac = ctx.WorldCatalog.Factions.FirstOrDefault(f => f.Id == factionId);
        return fac is not null ? fac.SignatureManualIds.ToArray() : [];
    }

    public static string FormatMissionRewardSummary(MissionRewardSpec reward)
    {
        var parts = new List<string>(6);
        if (reward.Silver != 0) parts.Add($"{reward.Silver}銀");
        if (reward.Ore != 0) parts.Add($"{reward.Ore}礦");
        if (reward.Herb != 0) parts.Add($"{reward.Herb}藥");
        if (reward.ManualScroll != 0) parts.Add($"{reward.ManualScroll}殘卷");
        if (reward.Pills != 0) parts.Add($"{reward.Pills}丹");
        if (reward.Reputation != 0) parts.Add($"{reward.Reputation}聲望");
        return parts.Count > 0 ? string.Join(" / ", parts) : "無額外資源";
    }

    public static FactionRelationTierInfo GetFactionRelationTier(int relation) =>
        relation switch
        {
            >= 60 => new FactionRelationTierInfo("盟友", "#68D391", "門派換藝享8折 80銀"),
            >= 30 => new FactionRelationTierInfo("親善", "#68D391", "可進行門派換藝"),
            >= 10 => new FactionRelationTierInfo("友善", "#7CC4FA", $"距換藝還差 {30 - relation}"),
            >= -19 => new FactionRelationTierInfo("冷淡", "#9AA6B8", "態度觀望中立"),
            >= -59 => new FactionRelationTierInfo("敵對", "#F5A623", "往來緊張"),
            _ => new FactionRelationTierInfo("死敵", "#E56B6F", "勢不兩立")
        };

    public static int GetFactionManualExchangeCost(int relation) =>
        relation >= 60 ? 80 : 100;

    public static IReadOnlyList<OriginBonusBadge> GetOriginBonusBadges(SectOriginDef origin)
    {
        var badges = new List<OriginBonusBadge>();
        static string Signed(int v) => v > 0 ? $"+{v}" : v.ToString();

        if (origin.SilverBonus != 0)
            badges.Add(new($"銀兩 {Signed(origin.SilverBonus)}", "gold"));
        if (origin.ReputationBonus != 0)
            badges.Add(new($"聲望 {Signed(origin.ReputationBonus)}", "gold"));
        if (origin.OreBonus != 0)
            badges.Add(new($"礦材 {Signed(origin.OreBonus)}", "cyan"));
        if (origin.HerbBonus != 0)
            badges.Add(new($"藥材 {Signed(origin.HerbBonus)}", "green"));
        if (origin.ManualScrollBonus != 0)
            badges.Add(new($"殘卷 {Signed(origin.ManualScrollBonus)}", "cyan"));
        if (origin.PillBonus != 0)
            badges.Add(new($"破境丹 {Signed(origin.PillBonus)}", "cyan"));
        if (origin.StartingLibraryLevel > 1)
            badges.Add(new($"藏經閣 Lv.{origin.StartingLibraryLevel}", "green"));
        if (origin.AllDisciplesRealmExpBonus != 0)
            badges.Add(new($"全門修為 {Signed(origin.AllDisciplesRealmExpBonus)}", "cyan"));
        if (origin.UnlockManualIds.Count > 0)
            badges.Add(new($"額外武學 ×{origin.UnlockManualIds.Count}", "cyan"));
        if (origin.GrantEquipmentDefIds.Count > 0)
            badges.Add(new($"贈神兵 ×{origin.GrantEquipmentDefIds.Count}", "purple"));
        if (origin.OrthodoxRelationDelta != 0)
            badges.Add(new($"正道好感 {Signed(origin.OrthodoxRelationDelta)}", origin.OrthodoxRelationDelta > 0 ? "green" : "red"));
        if (origin.EvilRelationDelta != 0)
            badges.Add(new($"邪派好感 {Signed(origin.EvilRelationDelta)}", origin.EvilRelationDelta > 0 ? "red" : "green"));

        return badges;
    }

    public DiplomacySummary GetDiplomacySummary(GameState state, int totalQiyuCount = 0)
    {
        var exchangeReady = state.World.Factions.Count(f => !f.Defeated && f.Relation >= 30);
        var hostile = state.World.Factions.Count(f => !f.Defeated && f.Relation <= -20);
        var defeated = state.World.Factions.Count(f => f.Defeated);
        var branchCount = state.World.Branches.Count;
        var totalSilver = state.World.Branches.Sum(b => b.MonthlySilver);
        var totalRep = state.World.Branches.Sum(b => b.MonthlyReputation);
        return new DiplomacySummary(
            ExchangeReadyCount: exchangeReady,
            HostileCount: hostile,
            DefeatedCount: defeated,
            BranchCount: branchCount,
            TotalBranchMonthlySilver: totalSilver,
            TotalBranchMonthlyRep: totalRep,
            SeenQiyuCount: state.World.SeenQiyuEventIds.Count,
            TotalQiyuCount: totalQiyuCount);
    }

    public string GetFactionMissionHint(GameState state, string factionId)
    {
        var activeOffer = state.World.MissionOffers.FirstOrDefault(m => m.FactionId == factionId && !m.Completed);
        if (activeOffer is not null)
            return $"目前有委託：{activeOffer.Title}";

        var lockedTpl = ctx.WorldCatalog.MissionTemplates
            .Where(m => m.FactionId == factionId && m.MinReputation > state.Sect.Resources.Reputation)
            .OrderBy(m => m.MinReputation)
            .FirstOrDefault();
        if (lockedTpl is not null)
            return $"聲望達 {lockedTpl.MinReputation} 可解鎖委託《{lockedTpl.Title}》";

        return "目前無待辦委託（月初刷新）";
    }

    public string? GetNextUnownedMissionDropName(GameState state, MissionOfferState offer)
    {
        foreach (var manualId in offer.Reward.PossibleManualDropIds)
        {
            if (state.Sect.UnlockedManualIds.Contains(manualId)) continue;
            if (ctx.ProgService.TryGetSkillInfo(manualId, out var name, out _))
                return name;
        }
        return null;
    }

    public string? GetMissionDropPreviewText(GameState state, MissionOfferState offer)
    {
        var parts = new List<string>();
        if (offer.Reward.PossibleManualDropIds.Count > 0)
        {
            var nextUnownedId = offer.Reward.PossibleManualDropIds
                .FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
            if (nextUnownedId is not null && ctx.ProgService.TryGetSkillInfo(nextUnownedId, out var mName, out _))
            {
                ctx.ProgService.TryGetSkillTier(nextUnownedId, out var mTier);
                var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(mTier);
                parts.Add($"[{tierLabel}]《{mName}》");
            }
            else if (offer.Reward.PossibleManualDropIds.All(id => state.Sect.UnlockedManualIds.Contains(id)))
            {
                parts.Add("[已收錄→殘卷+1]");
            }
        }

        if (offer.Reward.PossibleEquipmentDropIds.Count > 0)
        {
            var eqDefs = offer.Reward.PossibleEquipmentDropIds
                .Select(id => ctx.ProgCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == id))
                .Where(e => e is not null)
                .Cast<EquipmentDef>()
                .ToList();
            if (eqDefs.Count > 0)
            {
                var minRarity = eqDefs.Min(e => e.Rarity);
                var maxRarity = eqDefs.Max(e => e.Rarity);
                // Account for affix upgrade on Common/Fine/Rare drops
                if (ctx.EquipmentExpansion is not null && ctx.EquipmentExpansion.Affixes.Count > 0)
                {
                    if (offer.IsLethal || offer.RecommendedPower >= 5200)
                    {
                        if (maxRarity < ItemRarity.Rare) maxRarity = ItemRarity.Rare;
                        if (minRarity == ItemRarity.Common) minRarity = ItemRarity.Rare;
                    }
                    else
                    {
                        if (minRarity == ItemRarity.Common) minRarity = ItemRarity.Fine;
                        if (maxRarity < minRarity) maxRarity = minRarity;
                    }
                }
                var minLabel = DiscipleProgressionService.GetItemRarityDisplayName(minRarity);
                var maxLabel = DiscipleProgressionService.GetItemRarityDisplayName(maxRarity);
                var rarityRange = minRarity == maxRarity ? minLabel : $"{minLabel}～{maxLabel}";
                parts.Add($"裝備掉落（{rarityRange}）");
            }
        }

        return parts.Count > 0 ? $"可能繳獲：{string.Join(" / ", parts)}" : null;
    }

    public (int Basic, int Advanced, int Master) GetLockedManualCountsByTier(GameState state)
    {
        var locked = ctx.BattleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(ctx.BattleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(ctx.BattleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Where(x => !state.Sect.UnlockedManualIds.Contains(x.Id))
            .ToList();
        return (
            locked.Count(x => x.Tier == MartialTier.Basic),
            locked.Count(x => x.Tier == MartialTier.Advanced),
            locked.Count(x => x.Tier == MartialTier.Master));
    }

    public FactionManualExchangeStatus GetFactionManualExchangeStatus(GameState state, string factionId)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null)
            return new FactionManualExchangeStatus(0, 0, null, null, false, "找不到指定門派。", 100);

        var silverCost = GetFactionManualExchangeCost(state, fac.Relation);
        var pool = GetFactionManualPool(fac.Id);
        var unlockedCount = pool.Count(id => state.Sect.UnlockedManualIds.Contains(id));
        var totalCount = pool.Length;
        var nextManualId = pool.FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
        string? nextManualName = null;
        if (nextManualId is not null && ctx.ProgService.TryGetSkillInfo(nextManualId, out var resolvedName, out _))
            nextManualName = resolvedName;

        if (fac.Id == CampaignEngine.CrimsonAllianceFactionId)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, "【赤血教總壇】乃魔道魁首，不開放門派換藝。", silverCost);

        if (fac.Defeated)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"【{fac.Name}】已遭重創，無法再行換藝。", silverCost);

        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, "請先於「山門建設」建造【藏經閣】！", silverCost);

        if (fac.Relation < 30)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ 30 方可換藝）。", silverCost);

        if (nextManualId is null)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, null, null, false, $"【{fac.Name}】的招牌秘籍本門已悉數收錄！", silverCost);

        if (state.Sect.Resources.Silver < silverCost)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"銀兩不足（門派換藝需 {silverCost} 銀兩，目前 {state.Sect.Resources.Silver}）。", silverCost);

        return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, true, null, silverCost);
    }

    public CampaignActionResult ExchangeManualWithFaction(GameState state, string factionId)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null) return CampaignActionResult.Fail("找不到指定門派。");
        if (fac.Id == CampaignEngine.CrimsonAllianceFactionId)
            return CampaignActionResult.Fail("【赤血教總壇】乃魔道魁首，不開放門派換藝。");
        if (fac.Defeated)
            return CampaignActionResult.Fail($"【{fac.Name}】已遭重創，無法再行換藝。");
        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        if (fac.Relation < 30)
            return CampaignActionResult.Fail($"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ 30 方可換藝）。");

        var silverCost = GetFactionManualExchangeCost(state, fac.Relation);
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（門派換藝需 {silverCost} 銀兩）。");

        var pool = GetFactionManualPool(fac.Id);

        var manualId = pool.FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
        if (manualId is null)
            return CampaignActionResult.Fail($"【{fac.Name}】的招牌秘籍本門已悉數收錄！");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.UnlockedManualIds.Add(manualId);
        ctx.ProgService.TryGetSkillInfo(manualId, out var manualName, out _);
        var discountNote = silverCost < 100 ? "（盟友8折）" : "";
        var msg = $"與【{fac.Name}】交流換藝{discountNote}（-{silverCost} 銀兩），獲得招牌秘籍《{manualName}》並收錄藏經閣！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public int GetBranchEstablishCost(GameState state) =>
        EconomyBalanceHelper.GetBranchEstablishCost(state, ctx.WorldCatalog.EconomyRules);

    public int GetMaxBranches(GameState state) =>
        EconomyBalanceHelper.GetMaxBranchesForTier(state.Sect.Tier, ctx.WorldCatalog.EconomyRules);

    public BranchEstablishStatus GetBranchEstablishStatus(GameState state, string factionId)
    {
        var rules = ctx.WorldCatalog.EconomyRules;
        var silverCost = GetBranchEstablishCost(state);
        var curCount = state.World.Branches.Count;
        var maxCount = GetMaxBranches(state);
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null)
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, 0, 0, rules.BranchMonthlyUpkeepSilver, null, "找不到指定門派。");

        var existing = state.World.Branches.FirstOrDefault(b => b.FactionId == factionId);
        if (existing is not null)
        {
            var (ns, nr, tag) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, existing, rules);
            return new BranchEstablishStatus(true, false, silverCost, curCount, maxCount, ns, nr, rules.BranchMonthlyUpkeepSilver, tag,
                $"已在【{fac.Name}】地界設有分舵（月淨 +{ns} 銀兩、+{nr} 聲望 · {tag}）。");
        }

        var previewBranch = new BranchState
        {
            BranchId = "preview",
            Name = $"{fac.Name}·分舵",
            FactionId = factionId,
            MonthlySilver = rules.BranchBaseMonthlySilver,
            MonthlyReputation = rules.BranchBaseMonthlyReputation
        };
        var (expSilver, expRep, expTag) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, previewBranch, rules);

        if (factionId == CampaignEngine.CrimsonAllianceFactionId && state.World.Crisis is not { Resolved: true, Victory: true })
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag,
                "赤血教總壇尚在蓄謀大劫，未平定前無法設立分舵。");

        if (state.Sect.Tier < SectTier.SecondRate && !fac.Defeated)
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag,
                "需達【二流門派】或先擊破該派，方可設立分舵。");

        if (curCount >= maxCount)
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag,
                $"分舵數量已達目前門派品級上限（{curCount}/{maxCount}）。");

        if (!fac.Defeated && fac.Relation < rules.BranchMinRelationToEstablish)
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag,
                $"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ {rules.BranchMinRelationToEstablish} 或先擊破該派方可設舵）。");

        if (state.Sect.Resources.Silver < silverCost)
            return new BranchEstablishStatus(false, false, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag,
                $"銀兩不足（第 {curCount + 1} 處分舵需 {silverCost} 銀兩，缺 {silverCost - state.Sect.Resources.Silver}）。");

        return new BranchEstablishStatus(false, true, silverCost, curCount, maxCount, expSilver, expRep, rules.BranchMonthlyUpkeepSilver, expTag, null);
    }

    public CampaignActionResult EstablishBranch(GameState state, string factionId)
    {
        var rules = ctx.WorldCatalog.EconomyRules;
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null) return CampaignActionResult.Fail("找不到指定門派。");
        if (factionId == CampaignEngine.CrimsonAllianceFactionId && state.World.Crisis is not { Resolved: true, Victory: true })
            return CampaignActionResult.Fail("赤血教總壇尚在蓄謀大劫，未平定前無法設立分舵。");
        if (state.World.Branches.Any(b => b.FactionId == factionId))
            return CampaignActionResult.Fail($"已在【{fac.Name}】地界設有分舵。");
        if (state.Sect.Tier < SectTier.SecondRate && !fac.Defeated)
            return CampaignActionResult.Fail("需達【二流門派】或先擊破該派，方可設立分舵。");

        var maxBranches = GetMaxBranches(state);
        if (state.World.Branches.Count >= maxBranches)
            return CampaignActionResult.Fail($"分舵數量已達目前門派品級上限（{state.World.Branches.Count}/{maxBranches}）。");

        if (!fac.Defeated && fac.Relation < rules.BranchMinRelationToEstablish)
            return CampaignActionResult.Fail($"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ {rules.BranchMinRelationToEstablish} 或先擊破該派方可設舵）。");

        var silverCost = GetBranchEstablishCost(state);
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（第 {state.World.Branches.Count + 1} 處分舵需 {silverCost} 銀兩）。");

        state.Sect.Resources.Silver -= silverCost;
        var branch = new BranchState
        {
            BranchId = $"br_{state.World.NextIdCounter++}",
            Name = $"{fac.Name}·分舵",
            FactionId = factionId,
            MonthlySilver = rules.BranchBaseMonthlySilver,
            MonthlyReputation = rules.BranchBaseMonthlyReputation
        };
        state.World.Branches.Add(branch);
        var (netSilver, netRep, _) = EconomyBalanceHelper.ComputeBranchMonthlyNet(state, branch, rules);
        var msg = $"消耗 {silverCost} 銀兩設立【{branch.Name}】！目前每月淨貢 +{netSilver} 銀兩、+{netRep} 聲望（維持費 {rules.BranchMonthlyUpkeepSilver} 銀）。";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }


    public bool UpdateSectTier(GameState state)
    {
        var oldTier = state.Sect.Tier;
        var rep = state.Sect.Resources.Reputation;
        if (state.World.Crisis is { Resolved: true, Victory: true })
        {
            state.Sect.Tier = SectTier.AllianceLeader;
        }
        else if (rep >= 240 && state.Sect.Tier < SectTier.FirstRate) state.Sect.Tier = SectTier.FirstRate;
        else if (rep >= 120 && state.Sect.Tier < SectTier.SecondRate) state.Sect.Tier = SectTier.SecondRate;
        else if (rep >= 40 && state.Sect.Tier < SectTier.ThirdRate) state.Sect.Tier = SectTier.ThirdRate;
        return state.Sect.Tier != oldTier;
    }

    public void RefreshMissionOffers(GameState state, Random rng)
    {
        state.World.MissionOffers.Clear();
        var eligible = ctx.WorldCatalog.MissionTemplates
            .Where(m => state.Sect.Resources.Reputation >= m.MinReputation)
            .OrderBy(_ => rng.Next())
            .Take(4)
            .ToList();

        if (eligible.Count == 0)
        {
            eligible = ctx.WorldCatalog.MissionTemplates.Take(3).ToList();
        }

        foreach (var tpl in eligible)
        {
            state.World.MissionOffers.Add(new MissionOfferState
            {
                OfferId = $"off_{state.World.NextIdCounter++}",
                TemplateId = tpl.Id,
                Title = tpl.Title,
                Description = tpl.Description,
                FactionId = tpl.FactionId,
                RecommendedPower = tpl.RecommendedPower,
                IsLethal = tpl.IsLethal,
                VictoryRelationDelta = tpl.VictoryRelationDelta,
                DefeatRelationDelta = tpl.DefeatRelationDelta,
                Completed = false,
                EnemyTeam = new TeamPresetDef
                {
                    Id = tpl.EnemyTeam.Id,
                    Name = tpl.EnemyTeam.Name,
                    FormationId = tpl.EnemyTeam.FormationId,
                    StatScale = tpl.EnemyTeam.StatScale,
                    Slots = tpl.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
                },
                Reward = tpl.Reward
            });
        }
    }

    public void RefreshRecruitCandidates(GameState state, Random rng)
    {
        state.World.RecruitCandidates.Clear();
        var picked = ctx.WorldCatalog.RecruitTemplates.OrderBy(_ => rng.Next()).Take(3);
        foreach (var r in picked)
        {
            state.World.RecruitCandidates.Add(new RecruitCandidateState
            {
                CandidateId = $"cand_{state.World.NextIdCounter++}",
                Name = r.Name,
                Title = r.Title,
                Potential = r.Potential,
                MaxHp = r.MaxHp,
                Atk = r.Atk,
                Def = r.Def,
                Speed = r.Speed,
                MaxGuard = r.MaxGuard,
                TraitIds = [.. r.TraitIds],
                Role = r.Role,
                ActiveSkillId = r.ActiveSkillId,
                InternalArtId = r.InternalArtId,
                PassiveRuleId = r.PassiveRuleId,
                HireCost = r.HireCost
            });
        }
    }

    public void AdvanceLivingWorldMonth(GameState state, Random rng, List<string> logs)
    {
        // 1. Crimson threat escalation
        if (state.World.Crisis is not { Resolved: true })
        {
            var crimson = state.World.Factions.FirstOrDefault(f => f.Id == CampaignEngine.CrimsonAllianceFactionId);
            if (crimson is not null)
            {
                crimson.Power = Math.Clamp(crimson.Power + rng.Next(80, 160), 1000, 9999);
                if (state.World.Crisis is not { Active: true })
                {
                    logs.Add($"【江湖傳聞】赤血教總壇暗中集結魔眾，威脅加劇（勢力 {crimson.Power}）。");
                }
            }
        }

        // 2. Living rival power drift
        var rivals = state.World.Factions
            .Where(f => !f.Defeated && f.Id != CampaignEngine.CrimsonAllianceFactionId)
            .ToList();
        if (rivals.Count > 0)
        {
            var chosen = rivals[rng.Next(rivals.Count)];
            chosen.Power = Math.Clamp(chosen.Power + rng.Next(40, 110), 1000, 9999);
            logs.Add($"【江湖傳聞】{chosen.Name}擴張勢力，實力升至 {chosen.Power}。");
        }

        // 3. Alignment diplomacy ripple
        if (state.Sect.Resources.Reputation >= 40)
        {
            var orthodox = state.World.Factions
                .Where(f => !f.Defeated && f.Alignment == "正道")
                .ToList();
            if (orthodox.Count > 0 && orthodox.Average(f => f.Relation) >= 15)
            {
                var orthoCandidates = orthodox.Where(f => f.Relation < 100).ToList();
                if (orthoCandidates.Count > 0)
                {
                    var ally = orthoCandidates[rng.Next(orthoCandidates.Count)];
                    ally.Relation = Math.Clamp(ally.Relation + 3, -100, 100);
                    logs.Add($"【江湖傳聞】正道同氣連枝，{ally.Name} 對本門更添敬意（關係 +3）。");
                }

                var evilCandidates = state.World.Factions
                    .Where(f => !f.Defeated && f.Alignment == "魔道" && f.Id != CampaignEngine.CrimsonAllianceFactionId && f.Relation > -100)
                    .ToList();
                if (evilCandidates.Count > 0)
                {
                    var foe = evilCandidates[rng.Next(evilCandidates.Count)];
                    foe.Relation = Math.Clamp(foe.Relation - 3, -100, 100);
                }
            }
        }
    }

}
