using JiaHu.Core.Models;

namespace JiaHu.Core.Battle;

internal static class BattleCommandService
{
    public static void ExecuteCommanderSkill(
        BattleSimContext ctx,
        BattleEffectExecutor effects,
        TeamSide team,
        CommanderSkillType skillType,
        List<BattleEvent> events)
    {
        var skillName = skillType == CommanderSkillType.TenThousandSwords ? "萬劍歸宗" : "護山金鐘";
        var sourceId = skillType == CommanderSkillType.TenThousandSwords
            ? BattleCombatFormulas.CommanderSwordsSourceId
            : BattleCombatFormulas.CommanderBellSourceId;
        events.Add(new CommanderSkillEvent(ctx.ElapsedSeconds, team, skillType, skillName));
        ctx.GetOrCreateSkillStat(team, sourceId, skillName, "掌門").TriggerCount++;

        var allies = ctx.GetTeamUnits(team);
        var enemies = ctx.GetOpponentUnits(team);

        if (skillType == CommanderSkillType.TenThousandSwords)
        {
            var (cmdDmg, cmdGuardDmg) = BattleCombatFormulas.ComputeCommanderSwordsEffect(allies, ctx.Catalog.CombatScaling);
            foreach (var enemy in enemies.Where(u => u.IsAlive).ToList())
            {
                effects.ApplyDirectDamage(
                    attacker: null,
                    target: enemy,
                    rawDamage: cmdDmg,
                    isTrueDamage: false,
                    isAoE: true,
                    isCounter: false,
                    guardDamage: cmdGuardDmg,
                    sourceTeam: team,
                    sourceId: sourceId,
                    sourceName: skillName,
                    sourceCategory: "掌門",
                    tagLabel: "掌門絕學",
                    allowIntercept: false,
                    triggerDepth: 1,
                    events: events);
            }
        }
        else
        {
            var (cmdHeal, cmdGuardRestore) = BattleCombatFormulas.ComputeCommanderBellEffect(allies, ctx.Catalog.CombatScaling);
            foreach (var ally in allies.Where(u => u.IsAlive).ToList())
            {
                effects.ApplyHeal(null, ally, cmdHeal, sourceId, skillName, "掌門", events, alreadyScaled: true);
                BattleEffectExecutor.RestoreGuard(ally, cmdGuardRestore);
            }
        }
    }

    public static string GetCommanderSkillPreview(
        IReadOnlyList<BattleUnit> allies,
        CombatScalingDef scaling,
        CommanderSkillType skillType)
    {
        if (skillType == CommanderSkillType.TenThousandSwords)
        {
            var (dmg, guardDmg) = BattleCombatFormulas.ComputeCommanderSwordsEffect(allies, scaling);
            return $"氣勢 100% 施展：全體敵方 {dmg:0} 傷害與 {guardDmg:0} 削韌（群攻，隨境界成長）";
        }

        var (heal, guardRestore) = BattleCombatFormulas.ComputeCommanderBellEffect(allies, scaling);
        return $"氣勢 100% 施展：全體我方回復 {heal:0} 氣血與 {guardRestore:0} 韌性（隨境界成長）";
    }

    public static string GetStanceDisplayName(StanceType stance) => stance switch
    {
        StanceType.Assault => "鋒矢強攻",
        StanceType.Guard => "龜甲守禦",
        StanceType.Spread => "散陣避鋒",
        _ => stance.ToString()
    };

    public static string GetStanceEffectSummary(StanceType stance) => stance switch
    {
        StanceType.Assault => "傷害 +18%、防禦 -12%",
        StanceType.Guard => "傷害 -10%、防禦 +22%、反擊傷害 +25%",
        StanceType.Spread => "行動速度 +10%、承受群攻傷害 -30%",
        _ => string.Empty
    };

    public static string GetCommanderSkillEffectSummary(CommanderSkillType skillType) => skillType switch
    {
        CommanderSkillType.TenThousandSwords => "氣勢 100% 施展：全體敵方 120 傷害與 40 削韌（群攻，隨境界成長）",
        CommanderSkillType.MountainBell => "氣勢 100% 施展：全體我方回復 180 氣血與 60 韌性（隨境界成長）",
        _ => string.Empty
    };

    public static string GetRoleDisplayName(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => "護衛",
        RoleTemplate.Assassin => "刺客",
        RoleTemplate.Striker => "強攻",
        RoleTemplate.Support => "策應",
        _ => role.ToString()
    };

    public static string GetTacticDisplayName(TacticCondition tactic) => tactic switch
    {
        TacticCondition.Default => "常規出招",
        TacticCondition.PreferBackline => "優先後排",
        TacticCondition.PreferLowestHp => "斬殺殘血",
        TacticCondition.HoldActiveUntilBroken => "破韌後發",
        TacticCondition.HoldActiveUntilStatus => "流毒後發",
        TacticCondition.ProtectSelfBelowHalf => "半血守禦",
        _ => tactic.ToString()
    };

    public static string GetTacticEffectSummary(TacticCondition tactic) => tactic switch
    {
        TacticCondition.Default => "依外功預設目標與條件即時施放",
        TacticCondition.PreferBackline => "普攻與單體外功優先鎖定敵方後排；整排外功改掃後排",
        TacticCondition.PreferLowestHp => "普攻與單體外功優先鎖定殘血敵方；範圍外功保留群傷",
        TacticCondition.HoldActiveUntilBroken => "真氣未滿時暫緩施放外功，待有敵方破韌再出手",
        TacticCondition.HoldActiveUntilStatus => "真氣未滿時暫緩施放外功，待有敵方流血或劇毒≥2層再出手",
        TacticCondition.ProtectSelfBelowHalf => "氣血低於 50% 時受到傷害額外 -12%",
        _ => string.Empty
    };
}
