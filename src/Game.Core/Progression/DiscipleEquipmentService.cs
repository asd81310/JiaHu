using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

internal sealed class DiscipleEquipmentService(
    ProgressionCatalog progCatalog,
    Func<string, IReadOnlyList<CombatTag>> getSkillTags)
{
    private EquipmentExpansionCatalog? _equipmentExpansion;

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion) =>
        _equipmentExpansion = expansion;

    public string GetItemDisplayName(EquipmentItemState item)
    {
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var baseName = string.IsNullOrWhiteSpace(item.CustomName) ? def.Name : item.CustomName;
        return item.EnhanceLevel > 0 ? $"{baseName} +{item.EnhanceLevel}" : baseName;
    }

    public ItemRarity GetItemRarity(EquipmentItemState item) =>
        item.RolledRarity ?? progCatalog.GetEquipment(item.EquipmentDefId).Rarity;

    public ProgressionActionResult EquipItem(GameState state, string discipleId, string itemInstanceId)
    {
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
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
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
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

    public double ComputeItemScore(EquipmentItemState item, DiscipleState? disciple = null) =>
        EquipmentScoringHelper.ComputeItemScore(item, disciple, progCatalog, _equipmentExpansion, getSkillTags);

    public ProgressionActionResult AutoEquipAvailableItems(GameState state)
    {
        var equippedCount = 0;
        var alive = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .ToList();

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

    public DiscipleProgressionService.EquipmentStatValues ComputeItemStatValues(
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
        var e = equipped is null ? new DiscipleProgressionService.EquipmentStatValues(0, 0, 0, 0, 0) : ComputeItemStatValues(equipped);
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
        if (item.EnhanceLevel >= EquipmentScoringHelper.MaxEnhanceLevel) return "已達強化上限（+5）";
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
            $"{GetItemDisplayName(item)} [{DiscipleBuildAnalyzer.GetItemRarityDisplayName(GetItemRarity(item))}]",
            $"屬性：{GetItemStatSummary(item)}"
        };
        var effect = GetItemEffectDescription(item);
        if (!string.IsNullOrEmpty(effect))
        {
            lines.Add($"特效：{effect}");
        }
        if (item.EnhanceLevel < EquipmentScoringHelper.MaxEnhanceLevel)
        {
            lines.Add(GetItemNextEnhanceDelta(item));
        }
        return string.Join("\n", lines);
    }
}
