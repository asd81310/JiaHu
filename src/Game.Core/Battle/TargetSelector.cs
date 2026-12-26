using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

public static class TargetSelector
{
    public static List<BattleUnit> SelectTargets(
        BattleUnit actor,
        TargetRule rule,
        IReadOnlyList<BattleUnit> allies,
        IReadOnlyList<BattleUnit> enemies,
        BattleUnit? contextualTarget = null)
    {
        var aliveEnemies = enemies.Where(u => u.IsAlive).ToList();
        var aliveAllies = allies.Where(u => u.IsAlive).ToList();

        if (rule == TargetRule.Self)
        {
            return actor.IsAlive ? [actor] : [];
        }

        if (rule == TargetRule.AllAllies)
        {
            return aliveAllies;
        }

        if (rule == TargetRule.Attacker)
        {
            if (contextualTarget is { IsAlive: true })
            {
                return [contextualTarget];
            }

            return [];
        }

        if (aliveEnemies.Count == 0)
        {
            return [];
        }

        return rule switch
        {
            TargetRule.AllEnemies => aliveEnemies,
            TargetRule.FrontlineFirst => [PickByRowPreference(actor, aliveEnemies, preferRow: 0)],
            TargetRule.BacklineFirst => [PickByRowPreference(actor, aliveEnemies, preferRow: 1)],
            TargetRule.LowestHp => [aliveEnemies
                .OrderBy(u => u.Hp / u.MaxHp)
                .ThenBy(u => u.Row)
                .ThenBy(u => Math.Abs(u.Col - actor.Col))
                .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
                .First()],
            TargetRule.EnemyRow => PickRowOfTarget(actor, aliveEnemies),
            _ => [PickByRowPreference(actor, aliveEnemies, preferRow: 0)]
        };
    }

    public static TargetRule GetBasicAttackTargetRule(RoleTemplate role) => role switch
    {
        RoleTemplate.Assassin => TargetRule.BacklineFirst,
        RoleTemplate.Striker => TargetRule.FrontlineFirst,
        RoleTemplate.Vanguard => TargetRule.FrontlineFirst,
        RoleTemplate.Support => TargetRule.LowestHp,
        _ => TargetRule.FrontlineFirst
    };

    private static BattleUnit PickByRowPreference(BattleUnit actor, List<BattleUnit> aliveEnemies, int preferRow)
    {
        var preferred = aliveEnemies.Where(u => u.Row == preferRow).ToList();
        var pool = preferred.Count > 0 ? preferred : aliveEnemies;
        return pool
            .OrderBy(u => Math.Abs(u.Col - actor.Col))
            .ThenBy(u => u.Col)
            .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
            .First();
    }

    private static List<BattleUnit> PickRowOfTarget(BattleUnit actor, List<BattleUnit> aliveEnemies)
    {
        var primary = PickByRowPreference(actor, aliveEnemies, preferRow: 0);
        return aliveEnemies
            .Where(u => u.Row == primary.Row)
            .OrderBy(u => u.Col)
            .ThenBy(u => u.RuntimeId, StringComparer.Ordinal)
            .ToList();
    }
}
