using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class QiyuEventService(CampaignSharedContext ctx)
{
    public QiyuEventDef? TryTriggerRandomQiyu(GameState state, NarrativeCatalog narrativeCatalog, Random rng, bool force = false)
    {
        if (narrativeCatalog.QiyuEvents.Count == 0) return null;
        if (!force && state.World.PendingQiyuEventId is not null)
        {
            return narrativeCatalog.GetQiyuEvent(state.World.PendingQiyuEventId);
        }

        var unseen = narrativeCatalog.QiyuEvents
            .Where(q => !state.World.SeenQiyuEventIds.Contains(q.Id))
            .ToList();
        var pool = unseen.Count > 0 ? unseen : narrativeCatalog.QiyuEvents;
        var chosen = pool[rng.Next(pool.Count)];
        state.World.PendingQiyuEventId = chosen.Id;
        return chosen;
    }

    public bool CanExploreQiyuThisDecade(GameState state, out string? disabledReason)
    {
        if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
        {
            disabledReason = null;
            return true;
        }
        if (state.World.ExploredThisDecade)
        {
            disabledReason = "本旬已探訪過江湖，請推進至下旬後再行出發。";
            return false;
        }
        if (state.Clock.Phase == CampaignPhase.GameOver)
        {
            disabledReason = "本局已結束。";
            return false;
        }
        disabledReason = null;
        return true;
    }

    public QiyuEventDef? ExploreQiyuThisDecade(GameState state, NarrativeCatalog narrativeCatalog, Random rng)
    {
        if (narrativeCatalog.QiyuEvents.Count == 0) return null;
        if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
        {
            return narrativeCatalog.GetQiyuEvent(state.World.PendingQiyuEventId);
        }
        if (state.World.ExploredThisDecade || state.Clock.Phase == CampaignPhase.GameOver)
            return null;

        var triggered = TryTriggerRandomQiyu(state, narrativeCatalog, rng, force: false);
        if (triggered is not null)
        {
            state.World.ExploredThisDecade = true;
        }
        return triggered;
    }

    public bool CanSelectQiyuChoice(GameState state, QiyuChoiceDef choice, out string? failReason)
    {
        var req = choice.Requirement;
        var res = state.Sect.Resources;

        var neededSilver = Math.Max(req.MinSilver, choice.Outcome.SilverDelta < 0 ? -choice.Outcome.SilverDelta : 0);
        if (neededSilver > 0 && res.Silver < neededSilver)
        {
            failReason = $"銀兩不足（需 {neededSilver}，目前 {res.Silver}）";
            return false;
        }

        var neededHerb = Math.Max(req.MinHerb, choice.Outcome.HerbDelta < 0 ? -choice.Outcome.HerbDelta : 0);
        if (neededHerb > 0 && res.Herb < neededHerb)
        {
            failReason = $"藥材不足（需 {neededHerb}，目前 {res.Herb}）";
            return false;
        }

        var neededOre = Math.Max(req.MinOre, choice.Outcome.OreDelta < 0 ? -choice.Outcome.OreDelta : 0);
        if (neededOre > 0 && res.Ore < neededOre)
        {
            failReason = $"礦材不足（需 {neededOre}，目前 {res.Ore}）";
            return false;
        }

        if (req.MinReputation > 0 && res.Reputation < req.MinReputation)
        {
            failReason = $"聲望不足（需 {req.MinReputation}，目前 {res.Reputation}）";
            return false;
        }

        if (!string.IsNullOrEmpty(req.RequiredTraitId))
        {
            var hasTrait = state.Disciples.Any(d => d.InjuryStatus != InjuryStatus.Dead && d.TraitIds.Contains(req.RequiredTraitId));
            if (!hasTrait)
            {
                var traitName = ctx.ProgCatalog.GetTrait(req.RequiredTraitId).Name;
                failReason = $"門下無【{traitName}】特質弟子";
                return false;
            }
        }

        failReason = null;
        return true;
    }

    public CampaignActionResult ResolveQiyuChoice(
        GameState state,
        NarrativeCatalog narrativeCatalog,
        string eventId,
        int choiceIndex)
    {
        var ev = narrativeCatalog.QiyuEvents.FirstOrDefault(q => q.Id == eventId);
        if (ev is null) return CampaignActionResult.Fail("找不到指定奇遇事件。");
        if (choiceIndex < 0 || choiceIndex >= ev.Choices.Count) return CampaignActionResult.Fail("無效的奇遇選項。");

        var choice = ev.Choices[choiceIndex];
        if (!CanSelectQiyuChoice(state, choice, out var failReason))
            return CampaignActionResult.Fail(failReason ?? "不符合選項條件。");

        var o = choice.Outcome;
        var r = state.Sect.Resources;
        r.Silver = Math.Max(0, r.Silver + o.SilverDelta);
        r.Ore = Math.Max(0, r.Ore + o.OreDelta);
        r.Herb = Math.Max(0, r.Herb + o.HerbDelta);
        r.ManualScroll = Math.Max(0, r.ManualScroll + o.ManualScrollDelta);
        r.BreakthroughPills = Math.Max(0, r.BreakthroughPills + o.PillDelta);
        r.Reputation = Math.Max(0, r.Reputation + o.ReputationDelta);

        if (o.AllRealmExpDelta != 0)
        {
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            {
                d.RealmExp = Math.Max(0, d.RealmExp + o.AllRealmExpDelta);
            }
        }

        if (o.HealAllDecades > 0)
        {
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury))
            {
                d.InjuryDecadesLeft = Math.Max(0, d.InjuryDecadesLeft - o.HealAllDecades);
                if (d.InjuryDecadesLeft == 0) d.InjuryStatus = InjuryStatus.Healthy;
            }
        }

        if (!string.IsNullOrEmpty(o.GrantEquipmentDefId))
        {
            state.Sect.InventoryItems.Add(new EquipmentItemState
            {
                InstanceId = $"item_{state.World.NextIdCounter++}_{o.GrantEquipmentDefId}",
                EquipmentDefId = o.GrantEquipmentDefId
            });
        }

        if (!string.IsNullOrEmpty(o.TargetFactionId) && o.RelationDelta != 0)
        {
            var fac = state.World.Factions.FirstOrDefault(f => f.Id == o.TargetFactionId);
            if (fac is not null) fac.Relation = Math.Clamp(fac.Relation + o.RelationDelta, -100, 100);
        }

        state.World.PendingQiyuEventId = null;
        if (!state.World.SeenQiyuEventIds.Contains(eventId))
        {
            state.World.SeenQiyuEventIds.Add(eventId);
        }

        ctx.Diplomacy.UpdateSectTier(state);
        ctx.BattleGuide.CheckCrisisTrigger(state);
        var logMsg = $"【奇遇 · {ev.Title}】{o.ResultText}";
        CampaignSharedContext.AddChronicle(state, logMsg);
        return CampaignActionResult.Ok(o.ResultText, logMsg);
    }

}
