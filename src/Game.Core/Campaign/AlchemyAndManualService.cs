using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class AlchemyAndManualService(CampaignSharedContext ctx)
{
    public int GetRefinePillHerbCost(GameState state)
    {
        var mods = ctx.GetActiveTalentModifiers(state);
        return Math.Max(1, 10 - mods.RefinePillHerbDiscount);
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
}
