using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

/// <summary>
/// Reconciles a deserialized GameState against the currently loaded catalogs so
/// removed or renamed buildings, skills, affixes, equipment, traits, or talents
/// degrade cleanly without crashing or zeroing out unrelated progress.
/// </summary>
internal static class GameStateReconciler
{
    public static IReadOnlyList<string> Reconcile(CampaignSharedContext ctx, GameState state)
    {
        var warnings = new List<string>();
        state.Normalize(warnings);

        ctx.Alchemy.RestoreCustomSkillsToCatalog(state);
        ctx.Mountain.SyncHallsFromGrid(state);

        ReconcileMountainTiles(ctx, state, warnings);
        ReconcileInventory(ctx, state, warnings);
        ReconcileUnlockedManuals(ctx, state, warnings);
        ReconcileTalents(ctx, state, warnings);
        ReconcileDisciples(ctx, state, warnings);

        ctx.SyncSectTalentCombatBonuses(state);
        return warnings;
    }

    private static void ReconcileMountainTiles(CampaignSharedContext ctx, GameState state, List<string> warnings)
    {
        if (ctx.ConstructionCatalog is null) return;

        foreach (var tile in state.Sect.MountainGrid.Tiles)
        {
            if (tile.BuildingDefId is null) continue;
            if (ctx.ConstructionCatalog.TryGetBuilding(tile.BuildingDefId) is not null) continue;

            warnings.Add($"山門地塊 ({tile.X},{tile.Y}) 的建築【{tile.BuildingDefId}】已不在配置中，已清除該建築。");
            tile.BuildingDefId = null;
            tile.Level = 0;
        }
    }

    private static void ReconcileInventory(CampaignSharedContext ctx, GameState state, List<string> warnings)
    {
        var kept = new List<EquipmentItemState>(state.Sect.InventoryItems.Count);
        foreach (var item in state.Sect.InventoryItems)
        {
            if (ctx.ProgCatalog.TryGetEquipment(item.EquipmentDefId) is null)
            {
                warnings.Add($"倉庫裝備【{item.EquipmentDefId}】已不在配置中，已移除。");
                continue;
            }
            PruneUnknownAffixes(ctx, item, warnings);
            kept.Add(item);
        }
        state.Sect.InventoryItems = kept;
    }

    private static void ReconcileUnlockedManuals(CampaignSharedContext ctx, GameState state, List<string> warnings)
    {
        var kept = new List<string>(state.Sect.UnlockedManualIds.Count);
        foreach (var manualId in state.Sect.UnlockedManualIds)
        {
            if (IsKnownSkill(ctx.BattleCatalog, manualId))
            {
                kept.Add(manualId);
            }
            else
            {
                warnings.Add($"已解鎖武學【{manualId}】已不在配置中，已略過。");
            }
        }
        state.Sect.UnlockedManualIds = kept;
    }

    private static void ReconcileTalents(CampaignSharedContext ctx, GameState state, List<string> warnings)
    {
        if (ctx.NarrativeCatalog is null) return;

        var kept = new List<string>(state.Sect.SelectedTalentIds.Count);
        foreach (var tid in state.Sect.SelectedTalentIds)
        {
            if (ctx.NarrativeCatalog.TryGetTalent(tid) is not null)
            {
                kept.Add(tid);
            }
            else
            {
                warnings.Add($"宗門天賦【{tid}】已不在配置中，已略過。");
            }
        }
        state.Sect.SelectedTalentIds = kept;
    }

    private static void ReconcileDisciples(CampaignSharedContext ctx, GameState state, List<string> warnings)
    {
        var fallbackRealmId = ctx.ProgCatalog.Realms.Count > 0 ? ctx.ProgCatalog.Realms[0].Id : "realm_1";
        var fallbackActiveId = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                               ?? ctx.BattleCatalog.ActiveSkills.FirstOrDefault()?.Id
                               ?? "";
        var fallbackInternalId = ctx.BattleCatalog.InternalArts.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                                 ?? ctx.BattleCatalog.InternalArts.FirstOrDefault()?.Id
                                 ?? "";
        var fallbackPassiveId = ctx.BattleCatalog.PassiveRules.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                                ?? ctx.BattleCatalog.PassiveRules.FirstOrDefault()?.Id
                                ?? "";

        foreach (var disc in state.Disciples)
        {
            if (ctx.ProgCatalog.TryGetRealm(disc.RealmId) is null)
            {
                warnings.Add($"弟子【{disc.Name}】的境界【{disc.RealmId}】無效，已降級為【{fallbackRealmId}】。");
                disc.RealmId = fallbackRealmId;
            }

            var keptTraits = new List<string>(disc.TraitIds.Count);
            foreach (var traitId in disc.TraitIds)
            {
                if (ctx.ProgCatalog.TryGetTrait(traitId) is not null)
                {
                    keptTraits.Add(traitId);
                }
                else
                {
                    warnings.Add($"弟子【{disc.Name}】的特質【{traitId}】已不在配置中，已略過。");
                }
            }
            disc.TraitIds = keptTraits;

            disc.WeaponInstance = ReconcileEquippedItem(ctx, disc, disc.WeaponInstance, warnings);
            disc.ArmorInstance = ReconcileEquippedItem(ctx, disc, disc.ArmorInstance, warnings);

            var validSkills = new Dictionary<string, SkillMasteryState>(StringComparer.Ordinal);
            foreach (var (skillId, mastery) in disc.LearnedSkills)
            {
                if (IsKnownSkill(ctx.BattleCatalog, skillId))
                {
                    validSkills[skillId] = mastery;
                }
                else
                {
                    warnings.Add($"弟子【{disc.Name}】的武學【{skillId}】已不在配置中，已移除。");
                }
            }
            disc.LearnedSkills = validSkills;

            if (string.IsNullOrWhiteSpace(disc.Loadout.ActiveSkillId)
                || ctx.BattleCatalog.TryGetActiveSkill(disc.Loadout.ActiveSkillId) is null)
            {
                warnings.Add($"弟子【{disc.Name}】的外功配招無效，已改為基礎外功。");
                disc.Loadout.ActiveSkillId = fallbackActiveId;
            }

            if (string.IsNullOrWhiteSpace(disc.Loadout.InternalArtId)
                || ctx.BattleCatalog.TryGetInternalArt(disc.Loadout.InternalArtId) is null)
            {
                warnings.Add($"弟子【{disc.Name}】的內功配招無效，已改為基礎內功。");
                disc.Loadout.InternalArtId = fallbackInternalId;
            }

            if (string.IsNullOrWhiteSpace(disc.Loadout.PassiveRuleId)
                || ctx.BattleCatalog.TryGetPassiveRule(disc.Loadout.PassiveRuleId) is null)
            {
                warnings.Add($"弟子【{disc.Name}】的心法配招無效，已改為基礎心法。");
                disc.Loadout.PassiveRuleId = fallbackPassiveId;
            }

            EnsureMasteryEntry(disc, disc.Loadout.ActiveSkillId);
            EnsureMasteryEntry(disc, disc.Loadout.InternalArtId);
            EnsureMasteryEntry(disc, disc.Loadout.PassiveRuleId);
        }
    }

    private static EquipmentItemState? ReconcileEquippedItem(
        CampaignSharedContext ctx,
        DiscipleState disc,
        EquipmentItemState? item,
        List<string> warnings)
    {
        if (item is null) return null;
        if (ctx.ProgCatalog.TryGetEquipment(item.EquipmentDefId) is null)
        {
            warnings.Add($"弟子【{disc.Name}】穿戴的裝備【{item.EquipmentDefId}】已不在配置中，已自動卸除。");
            return null;
        }
        PruneUnknownAffixes(ctx, item, warnings);
        return item;
    }

    private static void PruneUnknownAffixes(CampaignSharedContext ctx, EquipmentItemState item, List<string> warnings)
    {
        if (ctx.EquipmentExpansion is null || item.AffixIds.Count == 0) return;

        var keptAffixes = new List<string>(item.AffixIds.Count);
        foreach (var affixId in item.AffixIds)
        {
            if (ctx.EquipmentExpansion.TryGetAffix(affixId) is not null)
            {
                keptAffixes.Add(affixId);
            }
            else
            {
                warnings.Add($"裝備【{item.EquipmentDefId}】的詞綴【{affixId}】已不在配置中，已移除。");
            }
        }
        item.AffixIds = keptAffixes;
    }

    private static bool IsKnownSkill(GameCatalog catalog, string skillId) =>
        catalog.TryGetActiveSkill(skillId) is not null
        || catalog.TryGetInternalArt(skillId) is not null
        || catalog.TryGetPassiveRule(skillId) is not null;

    private static void EnsureMasteryEntry(DiscipleState disc, string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId)) return;
        if (!disc.LearnedSkills.ContainsKey(skillId))
        {
            disc.LearnedSkills[skillId] = new SkillMasteryState { SkillId = skillId, Level = 1, Exp = 0 };
        }
    }
}
