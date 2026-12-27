using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

/// <summary>
/// Single source of truth for salary arrears, training efficiency penalties,
/// branch expansion caps, escalating branch costs, and diplomatic tribute risk-reward.
/// </summary>
public static class EconomyBalanceHelper
{
    public static int ComputeMonthlySalaryBase(GameState state, EconomyRulesDef rules) =>
        state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead) * rules.BaseSalaryPerDisciple;

    public static int ComputeTotalSalaryDue(GameState state, EconomyRulesDef rules) =>
        ComputeMonthlySalaryBase(state, rules) + Math.Max(0, state.Sect.Resources.SalaryArrears);

    public static double GetArrearsTrainingMultiplier(GameState state, EconomyRulesDef rules) =>
        state.Sect.Resources.SalaryArrears > 0
            ? Math.Clamp(1.0 - rules.ArrearsTrainingEfficiencyPenaltyRate, 0.25, 1.0)
            : 1.0;

    public static int GetMaxBranchesForTier(SectTier tier, EconomyRulesDef rules) => tier switch
    {
        SectTier.Unranked => rules.BranchCapUnranked,
        SectTier.ThirdRate => rules.BranchCapThirdRate,
        SectTier.SecondRate => rules.BranchCapSecondRate,
        SectTier.FirstRate => rules.BranchCapFirstRate,
        SectTier.AllianceLeader => rules.BranchCapAllianceLeader,
        _ => rules.BranchCapUnranked
    };

    public static int GetBranchEstablishCost(GameState state, EconomyRulesDef rules) =>
        rules.BranchBaseEstablishSilverCost + state.World.Branches.Count * rules.BranchEscalatingSilverCostPerExisting;

    public static (int NetSilver, int NetRep, string StatusTag) ComputeBranchMonthlyNet(
        GameState state,
        BranchState branch,
        EconomyRulesDef rules)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == branch.FactionId);
        double silverMult = 1.0;
        double repMult = 1.0;
        var statusTag = "平穩";

        if (fac is not null)
        {
            if (fac.Defeated || fac.Relation >= rules.BranchAllyRelationThreshold)
            {
                silverMult = rules.BranchAllyTributeMultiplier;
                statusTag = fac.Defeated ? "完全掌控" : "盟友護持";
            }
            else if (fac.Relation < rules.BranchHostileRelationThreshold)
            {
                silverMult = rules.BranchHostileTributeMultiplier;
                repMult = rules.BranchHostileTributeMultiplier;
                statusTag = "交惡受阻";
            }
        }

        var grossSilver = (int)Math.Round(branch.MonthlySilver * silverMult);
        var netSilver = Math.Max(0, grossSilver - rules.BranchMonthlyUpkeepSilver);
        var netRep = (int)Math.Round(branch.MonthlyReputation * repMult);
        return (netSilver, netRep, statusTag);
    }

    public static (int TotalNetSilver, int TotalNetRep, int HarassedCount, int AlliedCount) ComputeAllBranchesMonthlyNet(
        GameState state,
        EconomyRulesDef rules)
    {
        int totalSilver = 0, totalRep = 0, harassed = 0, allied = 0;
        foreach (var branch in state.World.Branches)
        {
            var (ns, nr, tag) = ComputeBranchMonthlyNet(state, branch, rules);
            totalSilver += ns;
            totalRep += nr;
            if (tag == "交惡受阻") harassed++;
            else if (tag is "盟友護持" or "完全掌控") allied++;
        }
        return (totalSilver, totalRep, harassed, allied);
    }
}
