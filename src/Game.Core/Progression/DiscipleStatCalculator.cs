using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

internal sealed class DiscipleStatCalculator(
    GameCatalog battleCatalog,
    ProgressionCatalog progCatalog,
    Func<EquipmentItemState, List<string>?, List<CombatTag>?, List<PassiveRuleDef>?, DiscipleProgressionService.EquipmentStatValues> computeItemStats,
    Func<string, SkillSlotType?> getSkillSlot)
{
    private double _sectActivePowerBonusRate;
    private double _sectMaxHpBonusRate;
    private double _sectDefBonusRate;

    public void SetSectTalentCombatBonuses(double activeSkillPowerBonusRate, double maxHpBonusRate, double defBonusRate)
    {
        _sectActivePowerBonusRate = activeSkillPowerBonusRate;
        _sectMaxHpBonusRate = maxHpBonusRate;
        _sectDefBonusRate = defBonusRate;
    }

    public int EstimateRealmExpGain(DiscipleState disc, int baseExp)
    {
        var bonusRate = disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.RealmExpBonusRate);
        return Math.Max(1, (int)Math.Round(baseExp * disc.Potential * (1.0 + bonusRate)));
    }

    public int EstimateSkillExpGain(DiscipleState disc, string skillId, int baseExp)
    {
        var slot = getSkillSlot(skillId);
        var bonusRate = disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.SkillExpBonusRate);
        if (slot == SkillSlotType.Active)
        {
            bonusRate += disc.TraitIds.Sum(id => progCatalog.GetTrait(id).ProgressionMod.ActiveSkillExpBonusRate);
        }

        return Math.Max(1, (int)Math.Round(baseExp * disc.Potential * (1.0 + bonusRate)));
    }

    public DiscipleProgressionService.BreakthroughPreview? PreviewBreakthrough(DiscipleState disc)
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

        return new DiscipleProgressionService.BreakthroughPreview(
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

    public bool IsBreakthroughReady(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus is InjuryStatus.SevereInjury or InjuryStatus.Dead) return false;
        var curRealm = progCatalog.GetRealm(disc.RealmId);
        if (curRealm.NextRealmId is null) return false;
        return disc.RealmExp >= curRealm.RequiredExpToNext
               && state.Sect.Resources.BreakthroughPills >= curRealm.RequiredPillsToNext;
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
            var v = computeItemStats(item, null, null, extraRules);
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
}
