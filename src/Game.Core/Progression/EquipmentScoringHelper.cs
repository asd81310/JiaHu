using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

/// <summary>
/// Single source of truth for equipment enhancement curves, affix scaling,
/// rarity-upgrade bonuses, and role/build-synergy-aware AutoEquip scoring.
/// </summary>
public static class EquipmentScoringHelper
{
    public const int MaxEnhanceLevel = 5;
    private const double BuildSynergyTagBonus = 36.0;
    private const double SpecialRuleBonus = 28.0;

    private static readonly EnhanceLevelConfig[] DefaultCurve =
    [
        new() { Level = 1, SilverCost = 60, OreCost = 4, BaseStatMultiplier = 1.15, AffixStatMultiplier = 1.10 },
        new() { Level = 2, SilverCost = 90, OreCost = 6, BaseStatMultiplier = 1.32, AffixStatMultiplier = 1.22 },
        new() { Level = 3, SilverCost = 135, OreCost = 9, BaseStatMultiplier = 1.52, AffixStatMultiplier = 1.36 },
        new() { Level = 4, SilverCost = 195, OreCost = 13, BaseStatMultiplier = 1.75, AffixStatMultiplier = 1.52 },
        new() { Level = 5, SilverCost = 270, OreCost = 18, BaseStatMultiplier = 2.00, AffixStatMultiplier = 1.70 }
    ];

    private static IReadOnlyList<EnhanceLevelConfig> GetCurve(EquipmentExpansionCatalog? expansion) =>
        expansion is { EnhancementLevels.Count: > 0 } ? expansion.EnhancementLevels : DefaultCurve;

    public static (double BaseMult, double AffixMult) GetEnhancementMultipliers(
        int enhanceLevel,
        EquipmentExpansionCatalog? expansion)
    {
        if (enhanceLevel <= 0) return (1.0, 1.0);
        var curve = GetCurve(expansion);
        var entry = curve.FirstOrDefault(c => c.Level == enhanceLevel);
        if (entry is not null) return (entry.BaseStatMultiplier, entry.AffixStatMultiplier);

        var clamped = Math.Clamp(enhanceLevel, 0, MaxEnhanceLevel);
        return (1.0 + clamped * 0.15, 1.0 + clamped * 0.10);
    }

    public static (int SilverCost, int OreCost) GetEnhanceCost(
        int currentEnhanceLevel,
        EquipmentExpansionCatalog? expansion)
    {
        var nextLevel = currentEnhanceLevel + 1;
        if (nextLevel <= 0 || nextLevel > MaxEnhanceLevel) return (0, 0);
        var curve = GetCurve(expansion);
        var entry = curve.FirstOrDefault(c => c.Level == nextLevel);
        if (entry is not null) return (entry.SilverCost, entry.OreCost);

        return (60 + currentEnhanceLevel * 45, 4 + currentEnhanceLevel * 3);
    }

    public static DiscipleProgressionService.EquipmentStatValues ComputeItemStats(
        EquipmentItemState item,
        ProgressionCatalog progCatalog,
        EquipmentExpansionCatalog? expansion,
        List<string>? specials = null,
        List<CombatTag>? itemTags = null,
        List<PassiveRuleDef>? extraRules = null)
    {
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var (baseMult, affixMult) = GetEnhancementMultipliers(item.EnhanceLevel, expansion);
        var effectiveRarity = item.RolledRarity ?? def.Rarity;
        var rarityTiersUp = Math.Max(0, (int)effectiveRarity - (int)def.Rarity);
        var rarityBonusPerTier = expansion?.RarityUpgradeStatBonusPerTier ?? 0.10;
        var baseScale = baseMult * (1.0 + rarityTiersUp * rarityBonusPerTier);

        var hp = def.HpBonus * baseScale;
        var atk = def.AtkBonus * baseScale;
        var defVal = def.DefBonus * baseScale;
        var spd = def.SpeedBonus * baseScale;
        var guard = def.GuardBonus * baseScale;

        if (def.CombatRule is not null)
        {
            specials?.Add(def.CombatRule.Name);
            itemTags?.AddRange(def.CombatRule.Tags);
            extraRules?.Add(def.CombatRule);
        }

        if (expansion is not null)
        {
            foreach (var affId in item.AffixIds)
            {
                var aff = expansion.TryGetAffix(affId);
                if (aff is null) continue;
                hp += aff.HpBonus * affixMult;
                atk += aff.AtkBonus * affixMult;
                defVal += aff.DefBonus * affixMult;
                spd += aff.SpeedBonus * affixMult;
                guard += aff.GuardBonus * affixMult;
                itemTags?.AddRange(aff.Tags);
                if (aff.CombatRule is not null)
                {
                    specials?.Add(aff.CombatRule.Name);
                    itemTags?.AddRange(aff.CombatRule.Tags);
                    extraRules?.Add(aff.CombatRule);
                }
            }
        }

        return new DiscipleProgressionService.EquipmentStatValues(hp, atk, defVal, spd, guard);
    }

    public static double ComputeItemScore(
        EquipmentItemState item,
        DiscipleState? disciple,
        ProgressionCatalog progCatalog,
        EquipmentExpansionCatalog? expansion,
        Func<string, IReadOnlyList<CombatTag>> getSkillTags)
    {
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var specials = new List<string>();
        var itemTags = new List<CombatTag>();
        var v = ComputeItemStats(item, progCatalog, expansion, specials, itemTags);

        double statScore;
        if (disciple is null)
        {
            statScore = def.Slot == EquipmentSlot.Weapon
                ? v.Atk * 5.0 + v.Speed * 2.5 + v.Hp * 0.35 + v.Def * 2.0 + v.Guard * 1.2
                : v.Hp * 0.5 + v.Def * 5.0 + v.Guard * 2.5 + v.Speed * 1.5 + v.Atk * 2.0;
        }
        else
        {
            statScore = disciple.Loadout.Role switch
            {
                RoleTemplate.Vanguard => v.Hp * 0.55 + v.Def * 5.2 + v.Guard * 2.8 + v.Atk * 2.5 + v.Speed * 1.2,
                RoleTemplate.Striker => v.Atk * 5.4 + v.Speed * 2.8 + v.Hp * 0.30 + v.Def * 1.8 + v.Guard * 1.2,
                RoleTemplate.Assassin => v.Atk * 5.0 + v.Speed * 3.8 + v.Hp * 0.25 + v.Def * 1.5 + v.Guard * 1.0,
                RoleTemplate.Support => v.Hp * 0.45 + v.Def * 3.6 + v.Guard * 2.2 + v.Atk * 3.4 + v.Speed * 2.6,
                _ => v.Atk * 4.5 + v.Def * 3.0 + v.Hp * 0.4 + v.Speed * 2.5 + v.Guard * 1.5
            };
        }

        var synergyScore = 0.0;
        if (disciple is not null && itemTags.Count > 0)
        {
            var buildTags = new HashSet<CombatTag>();
            foreach (var t in getSkillTags(disciple.Loadout.ActiveSkillId)) buildTags.Add(t);
            foreach (var t in getSkillTags(disciple.Loadout.InternalArtId)) buildTags.Add(t);
            foreach (var t in getSkillTags(disciple.Loadout.PassiveRuleId)) buildTags.Add(t);
            foreach (var tid in disciple.TraitIds)
            {
                var traitRule = progCatalog.GetTrait(tid).CombatRule;
                if (traitRule is not null)
                {
                    foreach (var t in traitRule.Tags) buildTags.Add(t);
                }
            }

            var matchedCount = itemTags.Distinct().Count(buildTags.Contains);
            synergyScore = matchedCount * BuildSynergyTagBonus;
        }

        return statScore + specials.Count * SpecialRuleBonus + synergyScore;
    }
}
