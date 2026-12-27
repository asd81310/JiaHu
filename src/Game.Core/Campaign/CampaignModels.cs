using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

public sealed record CampaignActionResult(bool Success, string Message, IReadOnlyList<string> Logs)
{
    public static CampaignActionResult Fail(string msg) => new(false, msg, []);
    public static CampaignActionResult Ok(string msg, params string[] logs) => new(true, msg, logs);
}

public sealed record DecadeResolutionReport(
    int FinishedYear,
    int FinishedMonth,
    int FinishedDecade,
    bool WasMonthEnd,
    IReadOnlyList<string> Logs,
    int SilverGained = 0,
    int OreGained = 0,
    int HerbGained = 0,
    int ReadyBreakthroughCount = 0,
    string? TriggeredQiyuTitle = null);

public sealed record DiscipleSchedulePreview(string Summary, bool IsWarning = false);

public sealed record DecadeYieldPreview(
    int SilverGain,
    int OreGain,
    int HerbGain,
    int ActiveSynergyCount,
    int MonthlySalaryIfEnd,
    int MonthlyBranchSilverIfEnd,
    int MonthlyBranchRepIfEnd,
    int MonthlySynergyRepIfEnd,
    bool IsMonthEndNext,
    int DutyReputationGain = 0,
    int MonthlyMainHallRepIfEnd = 0);

public sealed record FactionRelationTierInfo(
    string Label,
    string ColorHex,
    string BenefitHint);

public sealed record OriginBonusBadge(string Label, string Tone);

public sealed record SynergyPreviewLink(int X1, int Y1, int X2, int Y2, string SynergyName);

public sealed record DiplomacySummary(
    int ExchangeReadyCount,
    int HostileCount,
    int DefeatedCount,
    int BranchCount,
    int TotalBranchMonthlySilver,
    int TotalBranchMonthlyRep,
    int SeenQiyuCount,
    int TotalQiyuCount);

public sealed record FactionManualExchangeStatus(
    int UnlockedCount,
    int TotalCount,
    string? NextManualId,
    string? NextManualName,
    bool CanExchange,
    string? DisabledReason,
    int SilverCost = 100);

public sealed record BranchEstablishStatus(
    bool HasBranch,
    bool CanEstablish,
    int SilverCost,
    int CurrentBranches,
    int MaxBranches,
    int ExpectedNetSilver,
    int ExpectedNetRep,
    int MonthlyUpkeep,
    string? StatusTag,
    string? DisabledReason);

public sealed record GuideObjective(
    string StepId,
    int StepNumber,
    int TotalSteps,
    string Title,
    string Reason,
    string ActionLabel,
    int TargetTabIndex,
    int? HighlightTileX = null,
    int? HighlightTileY = null,
    bool IsCompletedAll = false);

