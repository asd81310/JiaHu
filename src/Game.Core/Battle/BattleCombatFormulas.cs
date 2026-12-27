using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

/// <summary>
/// Data-driven combat scaling formulas for DoTs, detonations, heals, shields,
/// and commander skills so late-game realms keep crisp pacing without hardcoding.
/// </summary>
public static class BattleCombatFormulas
{
    public const string DotBleedSourceId = "dot_bleed";
    public const string DotPoisonSourceId = "dot_poison";
    public const string DotInternalSourceId = "dot_internal";
    public const string CommanderSwordsSourceId = "cmd_swords";
    public const string CommanderBellSourceId = "cmd_bell";

    public static double ComputeOffensiveEffectScale(BattleUnit? applier, CombatScalingDef cfg)
    {
        var realmScale = applier is not null ? Math.Max(1.0, applier.PowerScale) : 1.0;
        var refAtk = cfg.ReferenceAtk > 0.0 ? cfg.ReferenceAtk : 68.0;
        var atkRatio = applier is not null ? Math.Max(1.0, applier.Atk / refAtk) : 1.0;
        var atkScaled = 1.0 + (atkRatio - 1.0) * cfg.DotAtkScalingWeight;
        return Math.Max(realmScale, atkScaled);
    }

    public static double ComputeDefensiveEffectScale(BattleUnit owner, CombatScalingDef cfg)
    {
        var realmScale = Math.Max(1.0, owner.PowerScale);
        var refHp = cfg.ReferenceMaxHp > 0.0 ? cfg.ReferenceMaxHp : 650.0;
        var hpRatio = Math.Max(1.0, owner.MaxHp / refHp);
        var hpScaled = 1.0 + (hpRatio - 1.0) * cfg.HealShieldHpScalingWeight;
        return Math.Max(realmScale, hpScaled);
    }

    public static double ComputeCommanderScale(IReadOnlyList<BattleUnit> teamUnits, CombatScalingDef cfg)
    {
        var alive = teamUnits.Where(u => u.IsAlive).ToList();
        var pool = alive.Count > 0 ? alive : teamUnits;
        if (pool.Count == 0) return 1.0;

        var avgScale = pool.Average(u => ComputeDefensiveEffectScale(u, cfg));
        var blended = 1.0 + (avgScale - 1.0) * cfg.CommanderPowerScalingWeight;
        return Math.Clamp(blended, 1.0, 3.0);
    }

    public static double ComputeBleedTickDamage(int stacks, BattleUnit? applier, double formationBonus, CombatScalingDef cfg)
    {
        return stacks * cfg.BleedBasePerStack * ComputeOffensiveEffectScale(applier, cfg) * (1.0 + formationBonus);
    }

    public static double ComputePoisonTickDamage(int stacks, BattleUnit? applier, double formationBonus, CombatScalingDef cfg)
    {
        return stacks * cfg.PoisonBasePerStack * ComputeOffensiveEffectScale(applier, cfg) * (1.0 + formationBonus);
    }

    public static double ComputeInternalInjuryBacklash(int stacks, BattleUnit? applier, CombatScalingDef cfg)
    {
        return stacks * cfg.InternalInjuryBasePerStack * ComputeOffensiveEffectScale(applier, cfg);
    }

    public static double ComputeDetonateDamage(int stacks, double basePerStack, BattleUnit applier, double formationBonus, CombatScalingDef cfg)
    {
        return stacks * basePerStack * ComputeOffensiveEffectScale(applier, cfg) * (1.0 + formationBonus);
    }

    public static double ComputeScaledShield(BattleUnit owner, double baseAmount, double formationShieldBonus, CombatScalingDef cfg)
    {
        return baseAmount * ComputeDefensiveEffectScale(owner, cfg) * (1.0 + formationShieldBonus);
    }

    public static double ComputeScaledHeal(BattleUnit? source, BattleUnit target, double baseAmount, CombatScalingDef cfg)
    {
        var owner = source ?? target;
        return baseAmount * ComputeDefensiveEffectScale(owner, cfg);
    }

    public static (double Damage, double GuardDamage) ComputeCommanderSwordsEffect(
        IReadOnlyList<BattleUnit> teamUnits,
        CombatScalingDef cfg)
    {
        var scale = ComputeCommanderScale(teamUnits, cfg);
        return (
            Math.Round(cfg.CommanderSwordsBaseDamage * scale, 1),
            Math.Round(cfg.CommanderSwordsBaseGuardDamage * scale, 1));
    }

    public static (double Heal, double GuardRestore) ComputeCommanderBellEffect(
        IReadOnlyList<BattleUnit> teamUnits,
        CombatScalingDef cfg)
    {
        var scale = ComputeCommanderScale(teamUnits, cfg);
        return (
            Math.Round(cfg.CommanderBellBaseHeal * scale, 1),
            Math.Round(cfg.CommanderBellBaseGuardRestore * scale, 1));
    }
}
