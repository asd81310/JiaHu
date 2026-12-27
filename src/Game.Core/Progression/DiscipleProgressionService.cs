using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class DiscipleProgressionService
{
    public sealed record BreakthroughPreview(
        string CurrentRealmName,
        string NextRealmName,
        double CurrentMultiplier,
        double NextMultiplier,
        int PowerDelta,
        double HpDelta,
        double AtkDelta,
        double DefDelta,
        double SpeedDelta,
        double GuardDelta);

    public sealed record EquipmentStatValues(double Hp, double Atk, double Def, double Speed, double Guard);

    public sealed record BuildSynergySummary(
        IReadOnlyList<string> SharedTags,
        IReadOnlyList<string> AllTags,
        string Recommendation,
        bool HasFusionReadyPair,
        string FusionHint);

    private static readonly string[] CoreHallIds =
    [
        "MainHall",
        "TrainingHall",
        "LibraryHall",
        "WorkshopHall",
        "CommerceHall",
        "InfirmaryHall"
    ];

    private readonly ProgressionCatalog _progCatalog;
    private readonly DiscipleBuildAnalyzer _analyzer;
    private readonly DiscipleEquipmentService _equipment;
    private readonly DiscipleStatCalculator _stats;

    public DiscipleProgressionService(GameCatalog battleCatalog, ProgressionCatalog progCatalog)
    {
        _progCatalog = progCatalog;
        _analyzer = new DiscipleBuildAnalyzer(battleCatalog, progCatalog);
        _equipment = new DiscipleEquipmentService(progCatalog, _analyzer.GetSkillTags);
        _stats = new DiscipleStatCalculator(
            battleCatalog,
            progCatalog,
            _equipment.ComputeItemStatValues,
            skillId => _analyzer.TryGetSkillInfo(skillId, out _, out var slot) ? slot : null);
    }

    public void SetSectTalentCombatBonuses(double activeSkillPowerBonusRate, double maxHpBonusRate, double defBonusRate) =>
        _stats.SetSectTalentCombatBonuses(activeSkillPowerBonusRate, maxHpBonusRate, defBonusRate);

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion)
    {
        _equipment.AttachEquipmentExpansion(expansion);
        _analyzer.AttachEquipmentExpansion(expansion);
        foreach (var leg in expansion.LegendaryEquipment)
        {
            if (!_progCatalog.EquipmentDefs.Any(e => e.Id == leg.Id))
            {
                _progCatalog.EquipmentDefs.Add(leg);
            }
        }
        _progCatalog.RebuildIndexes();
    }

    public GameState CreateStarterGameState(int? seedOverride = null)
    {
        var starter = _progCatalog.StarterCampaign;
        var state = new GameState
        {
            SchemaVersion = CoreInfo.SchemaVersion,
            CampaignSeed = seedOverride ?? starter.Seed,
            Clock = new CampaignClockState { Year = 1, Month = 1, Decade = 1, Phase = CampaignPhase.AssignPhase },
            Sect = new SectState
            {
                Name = starter.SectName,
                Tier = SectTier.Unranked,
                Resources = new SectResources
                {
                    Silver = starter.Silver,
                    Ore = starter.Ore,
                    Herb = starter.Herb,
                    ManualScroll = starter.ManualScroll,
                    BreakthroughPills = starter.BreakthroughPills,
                    Reputation = starter.Reputation,
                    OuterDisciples = starter.OuterDisciples
                },
                UnlockedManualIds = [.. starter.UnlockedManualIds]
            }
        };

        foreach (var hallId in CoreHallIds)
        {
            state.Sect.Halls[hallId] = new HallState { HallId = hallId, Level = 1 };
        }

        for (var i = 0; i < starter.StarterInventoryEquipmentDefIds.Count; i++)
        {
            var eqDefId = starter.StarterInventoryEquipmentDefIds[i];
            state.Sect.InventoryItems.Add(new EquipmentItemState
            {
                InstanceId = $"item_{i + 1}_{eqDefId}",
                EquipmentDefId = eqDefId
            });
        }

        foreach (var d in starter.StarterDisciples)
        {
            var disciple = new DiscipleState
            {
                Id = d.Id,
                Name = d.Name,
                Title = d.Title,
                RealmId = d.RealmId,
                RealmExp = 0,
                Potential = d.Potential,
                MaxHp = d.MaxHp,
                Atk = d.Atk,
                Def = d.Def,
                Speed = d.Speed,
                MaxGuard = d.MaxGuard,
                MaxQi = d.MaxQi,
                InjuryStatus = InjuryStatus.Healthy,
                InjuryDecadesLeft = 0,
                TraitIds = [.. d.TraitIds],
                Loadout = new DiscipleLoadout
                {
                    Role = d.DefaultRole,
                    ActiveSkillId = d.ActiveSkillId,
                    InternalArtId = d.InternalArtId,
                    PassiveRuleId = d.PassiveRuleId
                }
            };

            disciple.LearnedSkills[d.ActiveSkillId] = new SkillMasteryState { SkillId = d.ActiveSkillId, Level = 1, Exp = 0 };
            disciple.LearnedSkills[d.InternalArtId] = new SkillMasteryState { SkillId = d.InternalArtId, Level = 1, Exp = 0 };
            disciple.LearnedSkills[d.PassiveRuleId] = new SkillMasteryState { SkillId = d.PassiveRuleId, Level = 1, Exp = 0 };

            state.Disciples.Add(disciple);
        }

        return state;
    }

    public ProgressionActionResult LearnSkill(GameState state, string discipleId, string skillId)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus == InjuryStatus.Dead) return ProgressionActionResult.Fail("陣亡弟子無法修習武學。");
        if (!state.Sect.UnlockedManualIds.Contains(skillId))
            return ProgressionActionResult.Fail("宗門藏經閣尚未收錄此秘籍。");
        if (disc.LearnedSkills.ContainsKey(skillId))
            return ProgressionActionResult.Fail("該弟子已習得此武學。");
        if (!_analyzer.TryGetSkillInfo(skillId, out var name, out _))
            return ProgressionActionResult.Fail($"未知的武學 ID：{skillId}");

        disc.LearnedSkills[skillId] = new SkillMasteryState { SkillId = skillId, Level = 1, Exp = 0 };
        var msg = $"{disc.Name} 習得【{name}】（第 1 層）。";
        return ProgressionActionResult.Ok(msg, new SkillLearnedEvent(disc.Id, skillId, name, msg));
    }

    public ProgressionActionResult EquipSkill(GameState state, string discipleId, SkillSlotType slot, string skillId)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (!disc.LearnedSkills.ContainsKey(skillId))
            return ProgressionActionResult.Fail("弟子尚未習得此武學，無法裝備。");
        if (!_analyzer.TryGetSkillInfo(skillId, out var name, out var actualSlot))
            return ProgressionActionResult.Fail($"未知的武學 ID：{skillId}");
        if (actualSlot != slot)
            return ProgressionActionResult.Fail($"【{name}】類型不符，無法裝入 {slot} 槽位。");

        switch (slot)
        {
            case SkillSlotType.Active: disc.Loadout.ActiveSkillId = skillId; break;
            case SkillSlotType.Internal: disc.Loadout.InternalArtId = skillId; break;
            case SkillSlotType.Passive: disc.Loadout.PassiveRuleId = skillId; break;
        }

        var msg = $"{disc.Name} 已將【{name}】設為出戰配置。";
        return ProgressionActionResult.Ok(msg, new SkillEquippedEvent(disc.Id, slot, skillId, name, msg));
    }

    public ProgressionActionResult TrainSkill(GameState state, string discipleId, string skillId, int baseExp)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus == InjuryStatus.Dead) return ProgressionActionResult.Fail("陣亡弟子無法演練武學。");
        if (!disc.LearnedSkills.TryGetValue(skillId, out var mastery))
            return ProgressionActionResult.Fail("弟子尚未習得此武學。");
        if (baseExp <= 0) return ProgressionActionResult.Fail("修習經驗必須大於 0。");

        var maxLv = _progCatalog.MaxMasteryLevel;
        if (mastery.Level >= maxLv)
            return ProgressionActionResult.Fail("此武學已達登峰造極（第 5 層）。");

        _analyzer.TryGetSkillInfo(skillId, out var name, out _);
        var expGain = _stats.EstimateSkillExpGain(disc, skillId, baseExp);
        mastery.Exp += expGain;

        var events = new List<ProgressionEvent>();
        while (mastery.Level < maxLv)
        {
            var tierDef = _progCatalog.GetMasteryTier(mastery.Level);
            if (tierDef.ExpToNext <= 0 || mastery.Exp < tierDef.ExpToNext) break;

            mastery.Exp -= tierDef.ExpToNext;
            mastery.Level++;

            if (mastery.Level == 3)
            {
                var summary = _progCatalog.TryGetSkillTierBonus(skillId)?.Tier3Summary ?? "小成效果解鎖";
                events.Add(new SkillTierUnlockedEvent(disc.Id, skillId, name, 3, summary, $"{disc.Name}【{name}】突破至小成（第 3 層）：{summary}"));
            }
            else if (mastery.Level == maxLv)
            {
                mastery.Exp = 0;
                var summary = _progCatalog.TryGetSkillTierBonus(skillId)?.Tier5Summary ?? "圓滿效果解鎖，可參與融會自創";
                events.Add(new SkillTierUnlockedEvent(disc.Id, skillId, name, maxLv, summary, $"{disc.Name}【{name}】臻至登峰造極（第 {maxLv} 層）：{summary}"));
            }
        }

        var trainMsg = $"{disc.Name} 演練【{name}】+{expGain} 熟練（目前第 {mastery.Level} 層）。";
        events.Insert(0, new SkillTrainedEvent(disc.Id, skillId, name, expGain, mastery.Level, mastery.Exp, trainMsg));
        return new ProgressionActionResult(true, trainMsg, events);
    }

    public ProgressionActionResult CultivateRealm(GameState state, string discipleId, int baseExp)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus == InjuryStatus.Dead) return ProgressionActionResult.Fail("陣亡弟子無法閉關。");
        if (baseExp <= 0) return ProgressionActionResult.Fail("修為經驗必須大於 0。");

        var expGain = _stats.EstimateRealmExpGain(disc, baseExp);
        disc.RealmExp += expGain;

        var msg = $"{disc.Name} 閉關潛修，境界修為 +{expGain}（累積 {disc.RealmExp}）。";
        return ProgressionActionResult.Ok(msg, new RealmCultivatedEvent(disc.Id, expGain, disc.RealmExp, msg));
    }

    public ProgressionActionResult AttemptBreakthrough(GameState state, string discipleId)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus == InjuryStatus.Dead) return ProgressionActionResult.Fail("陣亡弟子無法突破。");
        if (disc.InjuryStatus == InjuryStatus.SevereInjury) return ProgressionActionResult.Fail("弟子身負重傷，無法強行突破。");

        var curRealm = _progCatalog.GetRealm(disc.RealmId);
        if (curRealm.NextRealmId is null)
            return ProgressionActionResult.Fail("已達武林神話之境，無可再破。");
        if (disc.RealmExp < curRealm.RequiredExpToNext)
            return ProgressionActionResult.Fail($"修為不足（需 {curRealm.RequiredExpToNext}，目前 {disc.RealmExp}）。");
        if (state.Sect.Resources.BreakthroughPills < curRealm.RequiredPillsToNext)
            return ProgressionActionResult.Fail($"破境丹不足（需 {curRealm.RequiredPillsToNext} 顆，目前 {state.Sect.Resources.BreakthroughPills} 顆）。");

        var nextRealm = _progCatalog.GetRealm(curRealm.NextRealmId);
        disc.RealmExp -= curRealm.RequiredExpToNext;
        state.Sect.Resources.BreakthroughPills -= curRealm.RequiredPillsToNext;
        disc.RealmId = nextRealm.Id;

        var msg = $"{disc.Name} 成功由【{curRealm.Name}】突破至【{nextRealm.Name}】！";
        return ProgressionActionResult.Ok(msg, new RealmBreakthroughEvent(disc.Id, curRealm.Name, nextRealm.Name, msg));
    }

    public ProgressionActionResult SetInjury(GameState state, string discipleId, InjuryStatus status, int baseDecades)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");

        var finalDecades = status is InjuryStatus.Healthy or InjuryStatus.Dead
            ? 0
            : Math.Max(1, baseDecades - disc.TraitIds.Sum(id => _progCatalog.GetTrait(id).ProgressionMod.InjuryReductionDecades));

        disc.InjuryStatus = status;
        disc.InjuryDecadesLeft = finalDecades;

        var msg = status == InjuryStatus.Healthy
            ? $"{disc.Name} 已恢復健康。"
            : $"{disc.Name} 狀態更新為 {GetInjuryDisplayName(status)}（剩餘 {finalDecades} 旬）。";
        return ProgressionActionResult.Ok(msg, new InjuryUpdatedEvent(disc.Id, status, finalDecades, msg));
    }

    // Delegated Equipment API
    public string GetItemDisplayName(EquipmentItemState item) => _equipment.GetItemDisplayName(item);
    public ItemRarity GetItemRarity(EquipmentItemState item) => _equipment.GetItemRarity(item);
    public ProgressionActionResult EquipItem(GameState state, string discipleId, string itemInstanceId) => _equipment.EquipItem(state, discipleId, itemInstanceId);
    public ProgressionActionResult UnequipItem(GameState state, string discipleId, EquipmentSlot slot) => _equipment.UnequipItem(state, discipleId, slot);
    public double ComputeItemScore(EquipmentItemState item) => _equipment.ComputeItemScore(item, null);
    public double ComputeItemScore(EquipmentItemState item, DiscipleState? disciple) => _equipment.ComputeItemScore(item, disciple);
    public ProgressionActionResult AutoEquipAvailableItems(GameState state) => _equipment.AutoEquipAvailableItems(state);
    public string GetItemStatSummary(EquipmentItemState item) => _equipment.GetItemStatSummary(item);
    public string GetItemDeltaSummary(EquipmentItemState candidate, EquipmentItemState? equipped, double equipmentStatBonusRate = 0.0) => _equipment.GetItemDeltaSummary(candidate, equipped, equipmentStatBonusRate);
    public string GetItemEffectDescription(EquipmentItemState item) => _equipment.GetItemEffectDescription(item);
    public string GetItemNextEnhanceDelta(EquipmentItemState item) => _equipment.GetItemNextEnhanceDelta(item);
    public string GetItemFullTooltip(EquipmentItemState item) => _equipment.GetItemFullTooltip(item);

    // Delegated Stat & Breakthrough API
    public int EstimateRealmExpGain(DiscipleState disc, int baseExp) => _stats.EstimateRealmExpGain(disc, baseExp);
    public int EstimateSkillExpGain(DiscipleState disc, string skillId, int baseExp) => _stats.EstimateSkillExpGain(disc, skillId, baseExp);
    public BreakthroughPreview? PreviewBreakthrough(DiscipleState disc) => _stats.PreviewBreakthrough(disc);
    public bool IsBreakthroughReady(GameState state, DiscipleState disc) => _stats.IsBreakthroughReady(state, disc);
    public EffectiveDiscipleStats ComputeEffectiveStats(DiscipleState disc) => _stats.ComputeEffectiveStats(disc);
    public double GetSkillPowerMultiplier(DiscipleState disc, string skillId) => _stats.GetSkillPowerMultiplier(disc, skillId);

    // Delegated Build Analysis & Display Helpers
    public IReadOnlyList<CombatTag> GetSkillTags(string skillId) => _analyzer.GetSkillTags(skillId);
    public BuildSynergySummary AnalyzeDiscipleBuild(DiscipleState disc) => _analyzer.AnalyzeDiscipleBuild(disc);
    public string GetSkillSynergyNote(DiscipleState disc, string skillId) => _analyzer.GetSkillSynergyNote(disc, skillId);
    public string GetSkillPreviewText(string skillId) => _analyzer.GetSkillPreviewText(skillId);
    public bool TryGetSkillInfo(string skillId, out string name, out SkillSlotType slot) => _analyzer.TryGetSkillInfo(skillId, out name, out slot);
    public bool TryGetSkillTier(string skillId, out MartialTier tier) => _analyzer.TryGetSkillTier(skillId, out tier);
    public MartialTier GetMartialTier(string skillId) => _analyzer.GetMartialTier(skillId);
    public IReadOnlyList<string> GetLockedHigherTierSourceHints(GameState state) => _analyzer.GetLockedHigherTierSourceHints(state);

    public static string GetCombatTagDisplayName(CombatTag tag) => DiscipleBuildAnalyzer.GetCombatTagDisplayName(tag);
    public static string GetInjuryDisplayName(InjuryStatus status) => DiscipleBuildAnalyzer.GetInjuryDisplayName(status);
    public static string GetInjuryEffectSummary(InjuryStatus status) => DiscipleBuildAnalyzer.GetInjuryEffectSummary(status);
    public static string GetMartialTierDisplayName(MartialTier tier) => DiscipleBuildAnalyzer.GetMartialTierDisplayName(tier);
    public static string GetMartialTierColorHex(MartialTier tier) => DiscipleBuildAnalyzer.GetMartialTierColorHex(tier);
    public static string GetItemRarityDisplayName(ItemRarity rarity) => DiscipleBuildAnalyzer.GetItemRarityDisplayName(rarity);
    public static string GetItemRarityColorHex(ItemRarity rarity) => DiscipleBuildAnalyzer.GetItemRarityColorHex(rarity);
    public static string GetSlotDisplayName(SkillSlotType slot) => DiscipleBuildAnalyzer.GetSlotDisplayName(slot);

    private static DiscipleState? FindDisciple(GameState state, string id) =>
        state.Disciples.FirstOrDefault(d => d.Id == id);
}
