using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

internal sealed class DiscipleBuildAnalyzer(GameCatalog battleCatalog, ProgressionCatalog progCatalog)
{
    private EquipmentExpansionCatalog? _equipmentExpansion;

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion) =>
        _equipmentExpansion = expansion;

    public IReadOnlyList<CombatTag> GetSkillTags(string skillId)
    {
        var act = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == skillId);
        if (act is not null) return act.Tags;

        var art = battleCatalog.InternalArts.FirstOrDefault(x => x.Id == skillId);
        if (art is not null) return art.Tags;

        var pas = battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == skillId);
        if (pas is not null) return pas.Tags;

        return [];
    }

    public DiscipleProgressionService.BuildSynergySummary AnalyzeDiscipleBuild(DiscipleState disc)
    {
        var tagCounts = new Dictionary<CombatTag, int>();

        void AddSource(IEnumerable<CombatTag>? tags)
        {
            if (tags is null) return;
            foreach (var t in tags.Distinct())
            {
                tagCounts[t] = tagCounts.GetValueOrDefault(t) + 1;
            }
        }

        AddSource(GetSkillTags(disc.Loadout.ActiveSkillId));
        AddSource(GetSkillTags(disc.Loadout.InternalArtId));
        AddSource(GetSkillTags(disc.Loadout.PassiveRuleId));

        foreach (var tid in disc.TraitIds)
        {
            AddSource(progCatalog.GetTrait(tid).CombatRule?.Tags);
        }

        foreach (var item in new[] { disc.WeaponInstance, disc.ArmorInstance })
        {
            if (item is null) continue;
            var def = progCatalog.GetEquipment(item.EquipmentDefId);
            AddSource(def.CombatRule?.Tags);
            if (_equipmentExpansion is not null)
            {
                foreach (var affId in item.AffixIds)
                {
                    var aff = _equipmentExpansion.TryGetAffix(affId);
                    if (aff is null) continue;
                    AddSource(aff.Tags);
                    AddSource(aff.CombatRule?.Tags);
                }
            }
        }

        var ordered = tagCounts.OrderByDescending(kv => kv.Value).ThenBy(kv => GetCombatTagDisplayName(kv.Key)).ToList();
        var sharedTags = ordered.Where(kv => kv.Value >= 2).Select(kv => $"{GetCombatTagDisplayName(kv.Key)}×{kv.Value}").ToList();
        var allTags = ordered.Select(kv => GetCombatTagDisplayName(kv.Key)).ToList();
        var recommendation = BuildSynergyRecommendation(tagCounts);

        var activeCandidates = disc.LearnedSkills.Values
            .Where(m => TryGetSkillInfo(m.SkillId, out _, out var slot) && slot == SkillSlotType.Active)
            .OrderByDescending(m => m.Level)
            .ThenBy(m => m.SkillId)
            .ToList();

        var hasFusionReady = false;
        string fusionHint;

        if (activeCandidates.Count == 0)
        {
            fusionHint = "尚未習得可作為主修的外功";
        }
        else
        {
            SkillMasteryState? readyPrimary = null;
            SkillMasteryState? readySecondary = null;
            foreach (var p in activeCandidates.Where(m => m.Level >= 5))
            {
                var s = disc.LearnedSkills.Values
                    .Where(m => m.SkillId != p.SkillId && m.Level >= 3)
                    .OrderByDescending(m => m.Level)
                    .ThenBy(m => m.SkillId)
                    .FirstOrDefault();
                if (s is not null)
                {
                    readyPrimary = p;
                    readySecondary = s;
                    break;
                }
            }

            if (readyPrimary is not null && readySecondary is not null)
            {
                hasFusionReady = true;
                TryGetSkillInfo(readyPrimary.SkillId, out var pName, out _);
                TryGetSkillInfo(readySecondary.SkillId, out var sName, out _);
                var secTags = GetSkillTags(readySecondary.SkillId);
                var inheritHint = secTags.Contains(CombatTag.Poison) ? "附加劇毒"
                    : secTags.Contains(CombatTag.Bleed) ? "附加流血"
                    : secTags.Contains(CombatTag.Stun) ? "點穴0.8s"
                    : secTags.Contains(CombatTag.InternalInjury) ? "附加內傷"
                    : secTags.Contains(CombatTag.Shield) ? "護盾+65"
                    : "雙標籤共鳴";
                fusionHint = $"可融會自創：《{pName}》+《{sName}》→ 繼承【{inheritHint}】";
            }
            else
            {
                var bestPrimary = activeCandidates[0];
                var bestSecondary = disc.LearnedSkills.Values
                    .Where(m => m.SkillId != bestPrimary.SkillId)
                    .OrderByDescending(m => m.Level)
                    .ThenBy(m => m.SkillId)
                    .FirstOrDefault();
                TryGetSkillInfo(bestPrimary.SkillId, out var pName, out _);
                if (bestSecondary is not null)
                {
                    TryGetSkillInfo(bestSecondary.SkillId, out var sName, out _);
                    fusionHint = $"主《{pName}》Lv.{bestPrimary.Level}/5 · 輔《{sName}》Lv.{bestSecondary.Level}/3";
                }
                else
                {
                    fusionHint = $"主《{pName}》Lv.{bestPrimary.Level}/5 · 待學輔武學";
                }
            }
        }

        return new DiscipleProgressionService.BuildSynergySummary(sharedTags, allTags, recommendation, hasFusionReady, fusionHint);
    }

    private static string BuildSynergyRecommendation(Dictionary<CombatTag, int> tagCounts)
    {
        if (tagCounts.Count == 0) return "尚未形成流派標籤，可自藏經閣修習或配裝觸發共鳴。";

        var topCount = tagCounts.Values.Max();
        var topTags = tagCounts.Where(kv => kv.Value == topCount).Select(kv => kv.Key).ToHashSet();

        if (tagCounts.ContainsKey(CombatTag.Bleed) && tagCounts.ContainsKey(CombatTag.Detonate)
            && (topTags.Contains(CombatTag.Bleed) || topTags.Contains(CombatTag.Detonate)))
            return "流血＋引爆已成型，優先堆高攻擊與身法快速疊層收割。";
        if (topTags.Contains(CombatTag.Counter) || topTags.Contains(CombatTag.Guard) || topTags.Contains(CombatTag.Shield))
            return "護體反制路線成型，適合前排承傷並配防禦/韌性護甲。";
        if (topTags.Contains(CombatTag.Bleed))
            return "建議搭配【引爆】外功或流血兵器，放大持續掉血爆發。";
        if (topTags.Contains(CombatTag.Poison))
            return "建議補齊【劇毒/內傷】疊層與續航，拖入長盤消耗取勝。";
        if (topTags.Contains(CombatTag.GuardBreak) || topTags.Contains(CombatTag.Stun))
            return "控場破勢路線成型，建議搭配【爆發】外功趁虛重創。";
        if (topTags.Contains(CombatTag.Combo) || topTags.Contains(CombatTag.Burst))
            return "連擊爆發路線成型，可補充【破韌】或【點穴】強化先手擊殺。";
        return "可補充同標籤心法或裝備詞條，疊出 2 件以上流派共鳴。";
    }

    public string GetSkillSynergyNote(DiscipleState disc, string skillId)
    {
        var skillTags = GetSkillTags(skillId);
        if (skillTags.Count == 0) return "";

        var buildTags = new HashSet<CombatTag>();
        foreach (var eqId in new[] { disc.Loadout.ActiveSkillId, disc.Loadout.InternalArtId, disc.Loadout.PassiveRuleId })
        {
            if (eqId == skillId) continue;
            foreach (var t in GetSkillTags(eqId)) buildTags.Add(t);
        }

        foreach (var tid in disc.TraitIds)
        {
            var rule = progCatalog.GetTrait(tid).CombatRule;
            if (rule is not null)
            {
                foreach (var t in rule.Tags) buildTags.Add(t);
            }
        }

        foreach (var item in new[] { disc.WeaponInstance, disc.ArmorInstance })
        {
            if (item is null) continue;
            var def = progCatalog.GetEquipment(item.EquipmentDefId);
            if (def.CombatRule is not null)
            {
                foreach (var t in def.CombatRule.Tags) buildTags.Add(t);
            }
            if (_equipmentExpansion is not null)
            {
                foreach (var affId in item.AffixIds)
                {
                    var aff = _equipmentExpansion.TryGetAffix(affId);
                    if (aff is null) continue;
                    foreach (var t in aff.Tags) buildTags.Add(t);
                    var rule = aff.CombatRule;
                    if (rule is not null)
                    {
                        foreach (var t in rule.Tags) buildTags.Add(t);
                    }
                }
            }
        }

        var matches = skillTags.Where(buildTags.Contains).Distinct().ToList();
        return matches.Count > 0
            ? $"流派契合：{string.Join("·", matches.Select(GetCombatTagDisplayName))}"
            : "";
    }

    public string GetSkillPreviewText(string skillId)
    {
        string body;
        var act = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == skillId);
        if (act is not null)
        {
            var aoe = act.IsAoE ? " / 群攻" : "";
            body = $"{act.Description}（{act.QiCost:0}氣 / CD {act.CooldownSeconds:0.#}s / 傷害 {(act.DamageMultiplier * 100):0}%{aoe}）";
        }
        else
        {
            var art = battleCatalog.InternalArts.FirstOrDefault(x => x.Id == skillId);
            if (art is not null)
            {
                var bonuses = new List<string>();
                if (Math.Abs(art.HpBonus) >= 0.5) bonuses.Add($"氣血{art.HpBonus:+0;-#}");
                if (Math.Abs(art.AtkBonus) >= 0.5) bonuses.Add($"攻{art.AtkBonus:+0;-#}");
                if (Math.Abs(art.DefBonus) >= 0.5) bonuses.Add($"防{art.DefBonus:+0;-#}");
                if (Math.Abs(art.SpeedBonus) >= 0.5) bonuses.Add($"速{art.SpeedBonus:+0;-#}");
                var bonusPrefix = bonuses.Count > 0 ? string.Join(" ", bonuses) + " / " : "";
                body = $"{art.Description}（{bonusPrefix}回氣 {art.QiPerSecond:0.#}/s）";
            }
            else
            {
                var pas = battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == skillId);
                if (pas is not null)
                {
                    var limits = new List<string>();
                    if (pas.CooldownSeconds > 0) limits.Add($"CD {pas.CooldownSeconds:0.#}s");
                    if (pas.MaxTriggersPerBattle > 0) limits.Add($"限 {pas.MaxTriggersPerBattle} 次/場");
                    body = limits.Count > 0
                        ? $"{pas.Description}（{string.Join(" / ", limits)}）"
                        : pas.Description;
                }
                else
                {
                    body = skillId;
                }
            }
        }

        var tierBonus = progCatalog.TryGetSkillTierBonus(skillId);
        return tierBonus is not null
            ? $"{body}\n3層：{tierBonus.Tier3Summary} | 5層：{tierBonus.Tier5Summary}"
            : body;
    }

    public bool TryGetSkillInfo(string skillId, out string name, out SkillSlotType slot)
    {
        var act = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == skillId);
        if (act is not null) { name = act.Name; slot = SkillSlotType.Active; return true; }

        var art = battleCatalog.InternalArts.FirstOrDefault(x => x.Id == skillId);
        if (art is not null) { name = art.Name; slot = SkillSlotType.Internal; return true; }

        var pas = battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == skillId);
        if (pas is not null) { name = pas.Name; slot = SkillSlotType.Passive; return true; }

        name = skillId;
        slot = SkillSlotType.Active;
        return false;
    }

    public bool TryGetSkillTier(string skillId, out MartialTier tier)
    {
        var act = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == skillId);
        if (act is not null) { tier = act.Tier; return true; }

        var art = battleCatalog.InternalArts.FirstOrDefault(x => x.Id == skillId);
        if (art is not null) { tier = art.Tier; return true; }

        var pas = battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == skillId);
        if (pas is not null) { tier = pas.Tier; return true; }

        tier = MartialTier.Basic;
        return false;
    }

    public MartialTier GetMartialTier(string skillId) =>
        TryGetSkillTier(skillId, out var tier) ? tier : MartialTier.Basic;

    public IReadOnlyList<string> GetLockedHigherTierSourceHints(GameState state)
    {
        var lockedHigher = battleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(battleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(battleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Where(x => x.Tier > MartialTier.Basic && !state.Sect.UnlockedManualIds.Contains(x.Id))
            .ToList();

        if (lockedHigher.Count == 0) return [];

        var hasAdv = lockedHigher.Any(x => x.Tier == MartialTier.Advanced);
        var hasMaster = lockedHigher.Any(x => x.Tier == MartialTier.Master);
        var hints = new List<string>();
        if (hasAdv) hints.Add("藏經閣殘卷研習（優先復原上乘）");
        if (hasMaster) hints.Add("藏經閣 Lv.2 / 二流門派解鎖鎮派");
        hints.Add("門派換藝（關係≥30）");
        hints.Add("江湖委託掉落 / 奇遇事件");
        hints.Add("Lv.5 融會自創");
        return hints;
    }

    public static string GetCombatTagDisplayName(CombatTag tag) => tag switch
    {
        CombatTag.Bleed => "流血",
        CombatTag.Detonate => "引爆",
        CombatTag.GuardBreak => "破韌",
        CombatTag.Combo => "連擊",
        CombatTag.Guard => "護體",
        CombatTag.Counter => "反擊",
        CombatTag.Sustain => "續航",
        CombatTag.Burst => "爆發",
        CombatTag.Poison => "劇毒",
        CombatTag.Stun => "點穴",
        CombatTag.InternalInjury => "內傷",
        CombatTag.Shield => "護盾",
        _ => tag.ToString()
    };

    public static string GetInjuryDisplayName(InjuryStatus status) => status switch
    {
        InjuryStatus.Healthy => "健康",
        InjuryStatus.LightInjury => "輕傷",
        InjuryStatus.SevereInjury => "重傷",
        InjuryStatus.Dead => "陣亡",
        _ => status.ToString()
    };

    public static string GetInjuryEffectSummary(InjuryStatus status) => status switch
    {
        InjuryStatus.Healthy => "健康：戰力 100%",
        InjuryStatus.LightInjury => "輕傷：戰力 85%",
        InjuryStatus.SevereInjury => "重傷：戰力 65% · 禁突破",
        InjuryStatus.Dead => "陣亡：無法出戰",
        _ => status.ToString()
    };

    public static string GetMartialTierDisplayName(MartialTier tier) => tier switch
    {
        MartialTier.Basic => "入門",
        MartialTier.Advanced => "上乘",
        MartialTier.Master => "鎮派",
        _ => "入門"
    };

    public static string GetMartialTierColorHex(MartialTier tier) => tier switch
    {
        MartialTier.Basic => "#9AA6B8",
        MartialTier.Advanced => "#68D391",
        MartialTier.Master => "#E6B85C",
        _ => "#9AA6B8"
    };

    public static string GetItemRarityDisplayName(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => "凡品",
        ItemRarity.Fine => "良品",
        ItemRarity.Rare => "稀有",
        ItemRarity.Legendary => "傳世",
        _ => "凡品"
    };

    public static string GetItemRarityColorHex(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => "#9AA6B8",
        ItemRarity.Fine => "#4FC3F7",
        ItemRarity.Rare => "#B794F4",
        ItemRarity.Legendary => "#E6B85C",
        _ => "#9AA6B8"
    };

    public static string GetSlotDisplayName(SkillSlotType slot) => slot switch
    {
        SkillSlotType.Active => "外功",
        SkillSlotType.Internal => "內功",
        SkillSlotType.Passive => "心法",
        _ => slot.ToString()
    };
}
