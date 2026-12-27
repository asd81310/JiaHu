using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public sealed class DiscipleProgressionService(GameCatalog battleCatalog, ProgressionCatalog progCatalog)
{
    private EquipmentExpansionCatalog? _equipmentExpansion;
    private double _sectActivePowerBonusRate;
    private double _sectMaxHpBonusRate;
    private double _sectDefBonusRate;

    public void SetSectTalentCombatBonuses(double activeSkillPowerBonusRate, double maxHpBonusRate, double defBonusRate)
    {
        _sectActivePowerBonusRate = activeSkillPowerBonusRate;
        _sectMaxHpBonusRate = maxHpBonusRate;
        _sectDefBonusRate = defBonusRate;
    }

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion)
    {
        _equipmentExpansion = expansion;
        foreach (var leg in expansion.LegendaryEquipment)
        {
            if (!progCatalog.EquipmentDefs.Any(e => e.Id == leg.Id))
            {
                progCatalog.EquipmentDefs.Add(leg);
            }
        }
        progCatalog.RebuildIndexes();
    }

    public string GetItemDisplayName(EquipmentItemState item)
    {
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var baseName = string.IsNullOrWhiteSpace(item.CustomName) ? def.Name : item.CustomName;
        return item.EnhanceLevel > 0 ? $"{baseName} +{item.EnhanceLevel}" : baseName;
    }

    public ItemRarity GetItemRarity(EquipmentItemState item) =>
        item.RolledRarity ?? progCatalog.GetEquipment(item.EquipmentDefId).Rarity;

    private static readonly string[] CoreHallIds =
    [
        "MainHall",
        "TrainingHall",
        "LibraryHall",
        "WorkshopHall",
        "CommerceHall",
        "InfirmaryHall"
    ];

    public GameState CreateStarterGameState(int? seedOverride = null)
    {
        var starter = progCatalog.StarterCampaign;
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
        {
            return ProgressionActionResult.Fail("宗門藏經閣尚未收錄此秘籍。");
        }

        if (disc.LearnedSkills.ContainsKey(skillId))
        {
            return ProgressionActionResult.Fail("該弟子已習得此武學。");
        }

        if (!TryGetSkillInfo(skillId, out var name, out _))
        {
            return ProgressionActionResult.Fail($"未知的武學 ID：{skillId}");
        }

        disc.LearnedSkills[skillId] = new SkillMasteryState { SkillId = skillId, Level = 1, Exp = 0 };
        var msg = $"{disc.Name} 習得【{name}】（第 1 層）。";
        return ProgressionActionResult.Ok(msg, new SkillLearnedEvent(disc.Id, skillId, name, msg));
    }

    public ProgressionActionResult EquipSkill(GameState state, string discipleId, SkillSlotType slot, string skillId)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (!disc.LearnedSkills.ContainsKey(skillId))
        {
            return ProgressionActionResult.Fail("弟子尚未習得此武學，無法裝備。");
        }

        if (!TryGetSkillInfo(skillId, out var name, out var actualSlot))
        {
            return ProgressionActionResult.Fail($"未知的武學 ID：{skillId}");
        }

        if (actualSlot != slot)
        {
            return ProgressionActionResult.Fail($"【{name}】類型不符，無法裝入 {slot} 槽位。");
        }

        switch (slot)
        {
            case SkillSlotType.Active: disc.Loadout.ActiveSkillId = skillId; break;
            case SkillSlotType.Internal: disc.Loadout.InternalArtId = skillId; break;
            case SkillSlotType.Passive: disc.Loadout.PassiveRuleId = skillId; break;
        }

        var msg = $"{disc.Name} 已將【{name}】設為出戰配置。";
        return ProgressionActionResult.Ok(msg, new SkillEquippedEvent(disc.Id, slot, skillId, name, msg));
    }

    public int EstimateRealmExpGain(DiscipleState disc, int baseExp)
    {
        var bonusRate = disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.RealmExpBonusRate);
        return Math.Max(1, (int)Math.Round(baseExp * disc.Potential * (1.0 + bonusRate)));
    }

    public int EstimateSkillExpGain(DiscipleState disc, string skillId, int baseExp)
    {
        TryGetSkillInfo(skillId, out _, out var slot);
        var bonusRate = disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.SkillExpBonusRate);
        if (slot == SkillSlotType.Active)
        {
            bonusRate += disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.ActiveSkillExpBonusRate);
        }

        return Math.Max(1, (int)Math.Round(baseExp * disc.Potential * (1.0 + bonusRate)));
    }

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

    public BreakthroughPreview? PreviewBreakthrough(DiscipleState disc)
    {
        var curRealm = progCatalog.GetRealm(disc.RealmId);
        if (curRealm.NextRealmId is null) return null;

        var nextRealm = progCatalog.GetRealm(curRealm.NextRealmId);
        var curStats = ComputeEffectiveStats(disc);
        var tempDisc = new DiscipleState
        {
            Id = disc.Id,
            Name = disc.Name,
            Title = disc.Title,
            RealmId = nextRealm.Id,
            RealmExp = disc.RealmExp,
            Potential = disc.Potential,
            MaxHp = disc.MaxHp,
            Atk = disc.Atk,
            Def = disc.Def,
            Speed = disc.Speed,
            MaxGuard = disc.MaxGuard,
            MaxQi = disc.MaxQi,
            InjuryStatus = disc.InjuryStatus,
            InjuryDecadesLeft = disc.InjuryDecadesLeft,
            TraitIds = disc.TraitIds,
            LearnedSkills = disc.LearnedSkills,
            Loadout = disc.Loadout,
            WeaponInstance = disc.WeaponInstance,
            ArmorInstance = disc.ArmorInstance
        };
        var nextStats = ComputeEffectiveStats(tempDisc);

        return new BreakthroughPreview(
            curRealm.Name,
            nextRealm.Name,
            curRealm.StatMultiplier,
            nextRealm.StatMultiplier,
            nextStats.CombatPowerScore - curStats.CombatPowerScore,
            nextStats.MaxHp - curStats.MaxHp,
            nextStats.Atk - curStats.Atk,
            nextStats.Def - curStats.Def,
            nextStats.Speed - curStats.Speed,
            nextStats.MaxGuard - curStats.MaxGuard);
    }

    public ProgressionActionResult TrainSkill(GameState state, string discipleId, string skillId, int baseExp)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus == InjuryStatus.Dead) return ProgressionActionResult.Fail("陣亡弟子無法演練武學。");
        if (!disc.LearnedSkills.TryGetValue(skillId, out var mastery))
        {
            return ProgressionActionResult.Fail("弟子尚未習得此武學。");
        }
        if (baseExp <= 0) return ProgressionActionResult.Fail("修習經驗必須大於 0。");

        var maxLv = progCatalog.MaxMasteryLevel;
        if (mastery.Level >= maxLv)
        {
            return ProgressionActionResult.Fail("此武學已達登峰造極（第 5 層）。");
        }

        TryGetSkillInfo(skillId, out var name, out _);
        var expGain = EstimateSkillExpGain(disc, skillId, baseExp);
        mastery.Exp += expGain;

        var events = new List<ProgressionEvent>();
        while (mastery.Level < maxLv)
        {
            var tierDef = progCatalog.GetMasteryTier(mastery.Level);
            if (tierDef.ExpToNext <= 0 || mastery.Exp < tierDef.ExpToNext) break;

            mastery.Exp -= tierDef.ExpToNext;
            mastery.Level++;

            if (mastery.Level == 3)
            {
                var summary = progCatalog.TryGetSkillTierBonus(skillId)?.Tier3Summary ?? "小成效果解鎖";
                events.Add(new SkillTierUnlockedEvent(disc.Id, skillId, name, 3, summary, $"{disc.Name}【{name}】突破至小成（第 3 層）：{summary}"));
            }
            else if (mastery.Level == maxLv)
            {
                mastery.Exp = 0;
                var summary = progCatalog.TryGetSkillTierBonus(skillId)?.Tier5Summary ?? "圓滿效果解鎖，可參與融會自創";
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

        var expGain = EstimateRealmExpGain(disc, baseExp);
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

        var curRealm = progCatalog.GetRealm(disc.RealmId);
        if (curRealm.NextRealmId is null)
        {
            return ProgressionActionResult.Fail("已達武林神話之境，無可再破。");
        }

        if (disc.RealmExp < curRealm.RequiredExpToNext)
        {
            return ProgressionActionResult.Fail($"修為不足（需 {curRealm.RequiredExpToNext}，目前 {disc.RealmExp}）。");
        }

        if (state.Sect.Resources.BreakthroughPills < curRealm.RequiredPillsToNext)
        {
            return ProgressionActionResult.Fail($"破境丹不足（需 {curRealm.RequiredPillsToNext} 顆，目前 {state.Sect.Resources.BreakthroughPills} 顆）。");
        }

        var nextRealm = progCatalog.GetRealm(curRealm.NextRealmId);
        disc.RealmExp -= curRealm.RequiredExpToNext;
        state.Sect.Resources.BreakthroughPills -= curRealm.RequiredPillsToNext;
        disc.RealmId = nextRealm.Id;

        var msg = $"{disc.Name} 成功由【{curRealm.Name}】突破至【{nextRealm.Name}】！";
        return ProgressionActionResult.Ok(msg, new RealmBreakthroughEvent(disc.Id, curRealm.Name, nextRealm.Name, msg));
    }

    public ProgressionActionResult EquipItem(GameState state, string discipleId, string itemInstanceId)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");

        var item = state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == itemInstanceId);
        if (item is null) return ProgressionActionResult.Fail("倉庫中找不到該裝備實例。");

        var eqDef = progCatalog.GetEquipment(item.EquipmentDefId);
        state.Sect.InventoryItems.Remove(item);

        if (eqDef.Slot == EquipmentSlot.Weapon)
        {
            if (disc.WeaponInstance is not null) state.Sect.InventoryItems.Add(disc.WeaponInstance);
            disc.WeaponInstance = item;
        }
        else
        {
            if (disc.ArmorInstance is not null) state.Sect.InventoryItems.Add(disc.ArmorInstance);
            disc.ArmorInstance = item;
        }

        var eqDisplayName = GetItemDisplayName(item);
        var msg = $"{disc.Name} 裝備了【{eqDisplayName}】。";
        return ProgressionActionResult.Ok(msg, new EquipmentChangedEvent(disc.Id, eqDef.Slot, eqDef.Id, msg));
    }

    public ProgressionActionResult UnequipItem(GameState state, string discipleId, EquipmentSlot slot)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");

        var current = slot == EquipmentSlot.Weapon ? disc.WeaponInstance : disc.ArmorInstance;
        if (current is null) return ProgressionActionResult.Fail("該欄位目前未穿戴裝備。");

        if (slot == EquipmentSlot.Weapon) disc.WeaponInstance = null;
        else disc.ArmorInstance = null;
        state.Sect.InventoryItems.Add(current);

        var eqDisplayName = GetItemDisplayName(current);
        var msg = $"{disc.Name} 卸下了【{eqDisplayName}】（已歸還倉庫）。";
        return ProgressionActionResult.Ok(msg, new EquipmentChangedEvent(disc.Id, slot, null, msg));
    }

    public double ComputeItemScore(EquipmentItemState item) =>
        EquipmentScoringHelper.ComputeItemScore(item, null, progCatalog, _equipmentExpansion, GetSkillTags);

    public double ComputeItemScore(EquipmentItemState item, DiscipleState? disciple) =>
        EquipmentScoringHelper.ComputeItemScore(item, disciple, progCatalog, _equipmentExpansion, GetSkillTags);

    public ProgressionActionResult AutoEquipAvailableItems(GameState state)
    {
        var equippedCount = 0;
        var alive = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .ToList();

        // Phase 1: Fill empty slots in disciple order using role/synergy-aware scoring
        foreach (var disc in alive)
        {
            if (disc.WeaponInstance is null)
            {
                var bestWeapon = state.Sect.InventoryItems
                    .Select(i => (Item: i, Def: progCatalog.GetEquipment(i.EquipmentDefId)))
                    .Where(x => x.Def.Slot == EquipmentSlot.Weapon)
                    .OrderByDescending(x => ComputeItemScore(x.Item, disc))
                    .FirstOrDefault();
                if (bestWeapon.Item is not null && EquipItem(state, disc.Id, bestWeapon.Item.InstanceId).Success)
                    equippedCount++;
            }

            if (disc.ArmorInstance is null)
            {
                var bestArmor = state.Sect.InventoryItems
                    .Select(i => (Item: i, Def: progCatalog.GetEquipment(i.EquipmentDefId)))
                    .Where(x => x.Def.Slot == EquipmentSlot.Armor)
                    .OrderByDescending(x => ComputeItemScore(x.Item, disc))
                    .FirstOrDefault();
                if (bestArmor.Item is not null && EquipItem(state, disc.Id, bestArmor.Item.InstanceId).Success)
                    equippedCount++;
            }
        }

        // Phase 2: Upgrade already-equipped gear if inventory holds a strictly better piece
        // (up to 2 passes so swapped-out gear cascades down to subsequent disciples)
        for (var pass = 0; pass < 2; pass++)
        {
            var changed = false;
            foreach (var disc in alive)
            {
                foreach (var slot in new[] { EquipmentSlot.Weapon, EquipmentSlot.Armor })
                {
                    var current = slot == EquipmentSlot.Weapon ? disc.WeaponInstance : disc.ArmorInstance;
                    if (current is null) continue;

                    var curScore = ComputeItemScore(current, disc);
                    var bestCandidate = state.Sect.InventoryItems
                        .Select(i => (Item: i, Def: progCatalog.GetEquipment(i.EquipmentDefId), Score: ComputeItemScore(i, disc)))
                        .Where(x => x.Def.Slot == slot && x.Score > curScore + 0.01)
                        .OrderByDescending(x => x.Score)
                        .FirstOrDefault();

                    if (bestCandidate.Item is not null && EquipItem(state, disc.Id, bestCandidate.Item.InstanceId).Success)
                    {
                        equippedCount++;
                        changed = true;
                    }
                }
            }
            if (!changed) break;
        }

        return equippedCount > 0
            ? ProgressionActionResult.Ok($"已自動為門下弟子穿戴／換裝升級 {equippedCount} 件裝備。")
            : ProgressionActionResult.Fail("目前無更佳的空閒裝備可供換裝。");
    }

    public sealed record EquipmentStatValues(double Hp, double Atk, double Def, double Speed, double Guard);

    private EquipmentStatValues ComputeItemStatValues(
        EquipmentItemState item,
        List<string>? specials = null,
        List<CombatTag>? itemTags = null,
        List<PassiveRuleDef>? extraRules = null) =>
        EquipmentScoringHelper.ComputeItemStats(item, progCatalog, _equipmentExpansion, specials, itemTags, extraRules);

    public string GetItemStatSummary(EquipmentItemState item)
    {
        var specials = new List<string>();
        var v = ComputeItemStatValues(item, specials);

        var parts = new List<string>();
        if (Math.Abs(v.Atk) >= 0.5) parts.Add($"攻{v.Atk:+0;-#}");
        if (Math.Abs(v.Hp) >= 0.5) parts.Add($"血{v.Hp:+0;-#}");
        if (Math.Abs(v.Def) >= 0.5) parts.Add($"防{v.Def:+0;-#}");
        if (Math.Abs(v.Speed) >= 0.5) parts.Add($"速{v.Speed:+0;-#}");
        if (Math.Abs(v.Guard) >= 0.5) parts.Add($"韌{v.Guard:+0;-#}");
        if (specials.Count > 0) parts.Add($"[{string.Join("/", specials)}]");
        return parts.Count > 0 ? string.Join(" ", parts) : "基礎";
    }

    public string GetItemDeltaSummary(EquipmentItemState candidate, EquipmentItemState? equipped, double equipmentStatBonusRate = 0.0)
    {
        var c = ComputeItemStatValues(candidate);
        var e = equipped is null ? new EquipmentStatValues(0, 0, 0, 0, 0) : ComputeItemStatValues(equipped);
        var scale = 1.0 + equipmentStatBonusRate;

        var parts = new List<string>();
        var dAtk = (c.Atk - e.Atk) * scale;
        var dHp = (c.Hp - e.Hp) * scale;
        var dDef = (c.Def - e.Def) * scale;
        var dSpd = (c.Speed - e.Speed) * scale;
        var dGuard = (c.Guard - e.Guard) * scale;

        if (Math.Abs(dAtk) >= 0.5) parts.Add($"攻{dAtk:+0;-#}");
        if (Math.Abs(dHp) >= 0.5) parts.Add($"血{dHp:+0;-#}");
        if (Math.Abs(dDef) >= 0.5) parts.Add($"防{dDef:+0;-#}");
        if (Math.Abs(dSpd) >= 0.5) parts.Add($"速{dSpd:+0;-#}");
        if (Math.Abs(dGuard) >= 0.5) parts.Add($"韌{dGuard:+0;-#}");
        return parts.Count > 0 ? string.Join(" ", parts) : "屬性持平";
    }

    public string GetItemEffectDescription(EquipmentItemState item)
    {
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var descs = new List<string>();
        if (!string.IsNullOrWhiteSpace(def.CombatRule?.Description))
        {
            descs.Add(def.CombatRule.Description);
        }

        if (_equipmentExpansion is not null)
        {
            foreach (var affId in item.AffixIds)
            {
                var aff = _equipmentExpansion.TryGetAffix(affId);
                if (aff is null) continue;
                var text = !string.IsNullOrWhiteSpace(aff.Description)
                    ? aff.Description
                    : aff.CombatRule?.Description;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    descs.Add(text);
                }
            }
        }

        return descs.Count > 0 ? string.Join("；", descs) : "";
    }

    public string GetItemNextEnhanceDelta(EquipmentItemState item)
    {
        if (item.EnhanceLevel >= 5) return "已達強化上限（+5）";
        var next = new EquipmentItemState
        {
            InstanceId = item.InstanceId,
            EquipmentDefId = item.EquipmentDefId,
            EnhanceLevel = item.EnhanceLevel + 1,
            RolledRarity = item.RolledRarity,
            AffixIds = [.. item.AffixIds],
            CustomName = item.CustomName
        };
        var delta = GetItemDeltaSummary(next, item);
        return $"+{next.EnhanceLevel} 預覽：{delta}";
    }

    public string GetItemFullTooltip(EquipmentItemState item)
    {
        var lines = new List<string>
        {
            $"{GetItemDisplayName(item)} [{GetItemRarityDisplayName(GetItemRarity(item))}]",
            $"屬性：{GetItemStatSummary(item)}"
        };
        var effect = GetItemEffectDescription(item);
        if (!string.IsNullOrEmpty(effect))
        {
            lines.Add($"特效：{effect}");
        }
        if (item.EnhanceLevel < 5)
        {
            lines.Add(GetItemNextEnhanceDelta(item));
        }
        return string.Join("\n", lines);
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

    public sealed record BuildSynergySummary(
        IReadOnlyList<string> SharedTags,
        IReadOnlyList<string> AllTags,
        string Recommendation,
        bool HasFusionReadyPair,
        string FusionHint);

    public BuildSynergySummary AnalyzeDiscipleBuild(DiscipleState disc)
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

        var ordered = tagCounts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => GetCombatTagDisplayName(kv.Key))
            .ToList();

        var sharedTags = ordered
            .Where(kv => kv.Value >= 2)
            .Select(kv => $"{GetCombatTagDisplayName(kv.Key)}×{kv.Value}")
            .ToList();

        var allTags = ordered
            .Select(kv => GetCombatTagDisplayName(kv.Key))
            .ToList();

        var recommendation = BuildSynergyRecommendation(tagCounts);

        // Detect fusion readiness (Primary Active Lv.5 + Secondary any other skill Lv.3+)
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

        return new BuildSynergySummary(sharedTags, allTags, recommendation, hasFusionReady, fusionHint);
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

    public bool IsBreakthroughReady(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus is InjuryStatus.SevereInjury or InjuryStatus.Dead) return false;
        var curRealm = progCatalog.GetRealm(disc.RealmId);
        if (curRealm.NextRealmId is null) return false;
        return disc.RealmExp >= curRealm.RequiredExpToNext
               && state.Sect.Resources.BreakthroughPills >= curRealm.RequiredPillsToNext;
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
        if (tierBonus is not null)
        {
            return $"{body}\n3層：{tierBonus.Tier3Summary} | 5層：{tierBonus.Tier5Summary}";
        }

        return body;
    }

    public ProgressionActionResult SetInjury(GameState state, string discipleId, InjuryStatus status, int baseDecades)
    {
        var disc = FindDisciple(state, discipleId);
        if (disc is null) return ProgressionActionResult.Fail("找不到指定弟子。");

        int finalDecades;
        if (status == InjuryStatus.Healthy || status == InjuryStatus.Dead)
        {
            finalDecades = 0;
        }
        else
        {
            var reduction = disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.InjuryReductionDecades);
            finalDecades = Math.Max(1, baseDecades - reduction);
        }

        disc.InjuryStatus = status;
        disc.InjuryDecadesLeft = finalDecades;

        var msg = status == InjuryStatus.Healthy
            ? $"{disc.Name} 已恢復健康。"
            : $"{disc.Name} 狀態更新為 {GetInjuryDisplayName(status)}（剩餘 {finalDecades} 旬）。";
        return ProgressionActionResult.Ok(msg, new InjuryUpdatedEvent(disc.Id, status, finalDecades, msg));
    }

    public EffectiveDiscipleStats ComputeEffectiveStats(DiscipleState disc)
    {
        var realm = progCatalog.GetRealm(disc.RealmId);
        var traits = disc.TraitIds.Select(progCatalog.GetTrait).ToList();

        var traitHp = traits.Sum(t => t.StatBonus.Hp);
        var traitAtk = traits.Sum(t => t.StatBonus.Atk);
        var traitDef = traits.Sum(t => t.StatBonus.Def);
        var traitSpd = traits.Sum(t => t.StatBonus.Speed);
        var traitGuard = traits.Sum(t => t.StatBonus.Guard);
        var traitAtkPct = traits.Sum(t => t.StatBonus.AtkPercent);
        var traitDefPct = traits.Sum(t => t.StatBonus.DefPercent);
        var artisanBonus = traits.Sum(t => t.ProgressionMod.EquipmentStatBonusRate);

        double eqHp = 0, eqAtk = 0, eqDef = 0, eqSpd = 0, eqGuard = 0;
        var extraRules = new List<PassiveRuleDef>();

        foreach (var t in traits)
        {
            if (t.CombatRule is not null) extraRules.Add(t.CombatRule);
        }

        foreach (var item in new[] { disc.WeaponInstance, disc.ArmorInstance })
        {
            if (item is null) continue;
            var v = ComputeItemStatValues(item, extraRules: extraRules);
            var artisanScale = 1.0 + artisanBonus;
            eqHp += v.Hp * artisanScale;
            eqAtk += v.Atk * artisanScale;
            eqDef += v.Def * artisanScale;
            eqSpd += v.Speed * artisanScale;
            eqGuard += v.Guard * artisanScale;
        }

        var internalArt = battleCatalog.GetInternalArt(disc.Loadout.InternalArtId);
        var activeMult = GetSkillPowerMultiplier(disc, disc.Loadout.ActiveSkillId) * (1.0 + _sectActivePowerBonusRate);
        var internalMult = GetSkillPowerMultiplier(disc, disc.Loadout.InternalArtId);
        var passiveMult = GetSkillPowerMultiplier(disc, disc.Loadout.PassiveRuleId);

        var injuryMult = disc.InjuryStatus switch
        {
            InjuryStatus.Healthy => 1.0,
            InjuryStatus.LightInjury => 0.85,
            InjuryStatus.SevereInjury => 0.65,
            InjuryStatus.Dead => 0.0,
            _ => 1.0
        };

        var maxHp = Math.Round((disc.MaxHp * realm.StatMultiplier + internalArt.HpBonus * internalMult + traitHp + eqHp) * (1.0 + _sectMaxHpBonusRate) * injuryMult, 1);
        var atk = Math.Round((disc.Atk * realm.StatMultiplier + internalArt.AtkBonus * internalMult + traitAtk + eqAtk) * (1.0 + traitAtkPct) * injuryMult, 1);
        var defVal = Math.Round((disc.Def * realm.StatMultiplier + internalArt.DefBonus * internalMult + traitDef + eqDef) * (1.0 + traitDefPct) * (1.0 + _sectDefBonusRate) * injuryMult, 1);
        var spd = Math.Round((disc.Speed * Math.Min(1.25, 1.0 + (realm.StatMultiplier - 1.0) * 0.25) + internalArt.SpeedBonus * internalMult + traitSpd + eqSpd) * injuryMult, 1);
        var guard = Math.Round((disc.MaxGuard * Math.Min(1.5, 1.0 + (realm.StatMultiplier - 1.0) * 0.4) + traitGuard + eqGuard) * injuryMult, 1);
        var maxQi = disc.MaxQi;

        var powerScore = (int)Math.Round(maxHp * 0.4 + atk * 4.5 + defVal * 3.0 + spd * 2.5 + guard * 1.5 + (activeMult + passiveMult - 2.0) * 180.0);

        var tier3 = disc.LearnedSkills.Values.Where(s => s.Level >= 3).Select(s => s.SkillId).OrderBy(x => x).ToList();
        var tier5 = disc.LearnedSkills.Values.Where(s => s.Level >= 5).Select(s => s.SkillId).OrderBy(x => x).ToList();

        return new EffectiveDiscipleStats(
            maxHp, atk, defVal, spd, guard, maxQi,
            injuryMult,
            Math.Round(activeMult, 3),
            Math.Round(internalMult, 3),
            Math.Round(passiveMult, 3),
            Math.Max(0, powerScore),
            tier3,
            tier5,
            extraRules);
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

    public double GetSkillPowerMultiplier(DiscipleState disc, string skillId)
    {
        if (!disc.LearnedSkills.TryGetValue(skillId, out var mastery)) return 1.0;
        var tier = progCatalog.GetMasteryTier(mastery.Level);
        var bonus = progCatalog.TryGetSkillTierBonus(skillId);
        var extra = 0.0;
        if (bonus is not null)
        {
            if (tier.UnlocksTier5Bonus) extra = bonus.Tier5PowerBonus;
            else if (tier.UnlocksTier3Bonus) extra = bonus.Tier3PowerBonus;
        }
        return tier.PowerMultiplier + extra;
    }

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

    public static string GetSlotDisplayName(SkillSlotType slot) => slot switch
    {
        SkillSlotType.Active => "外功",
        SkillSlotType.Internal => "內功",
        SkillSlotType.Passive => "心法",
        _ => slot.ToString()
    };

    private static DiscipleState? FindDisciple(GameState state, string id) =>
        state.Disciples.FirstOrDefault(d => d.Id == id);
}
