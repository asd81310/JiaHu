using JiaHu.Core.Common;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class EquipmentCraftingService(CampaignSharedContext ctx)
{
    public static (int SilverCost, int OreCost) GetEquipmentCraftCost(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => (90, 6),
        ItemRarity.Fine => (160, 12),
        ItemRarity.Legendary => (420, 28),
        _ => (260, 18)
    };

    public (int SilverCost, int OreCost) GetEquipmentCraftCost(GameState state, ItemRarity rarity)
    {
        var (silverCost, oreCost) = GetEquipmentCraftCost(rarity);
        var mods = ctx.GetActiveTalentModifiers(state);
        return (silverCost, Math.Max(1, oreCost - mods.CraftOreDiscount));
    }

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
}
