using JiaHu.Core.Bridge;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

/// <summary>
/// Backwards-compatible Facade delegating campaign logic to cohesive domain services:
/// MountainConstructionService, SectHallScheduleService, SectManagementService,
/// EquipmentCraftingService, AlchemyAndManualService, WorldDiplomacyService,
/// QiyuEventService, and CampaignTurnOrchestrator.
/// </summary>
public sealed class CampaignEngine
{
    public const int BoulderClearSilverCost = 60;
    public const int MaxSelectedTalents = 2;
    public const int StarterDraftPoolSize = 8;
    public const int StarterDraftPickCount = 5;

    private readonly CampaignSharedContext _ctx;
    private readonly MountainConstructionService _mountain;
    private readonly SectHallScheduleService _schedule;
    private readonly SectManagementService _management;
    private readonly EquipmentCraftingService _crafting;
    private readonly AlchemyAndManualService _alchemy;
    private readonly WorldDiplomacyService _diplomacy;
    private readonly QiyuEventService _qiyu;
    private readonly CampaignCreationService _creation;
    private readonly CampaignBattleAndGuideService _battleGuide;
    private readonly CampaignTurnOrchestrator _turns;

    public string CrisisFactionId => _ctx.CrisisFactionId;

    public CampaignEngine(
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        WorldCatalog worldCatalog,
        DiscipleProgressionService progService,
        BattleAdapter battleAdapter)
    {
        _ctx = new CampaignSharedContext(battleCatalog, progCatalog, worldCatalog, progService, battleAdapter);
        _mountain = new MountainConstructionService(_ctx);
        _schedule = new SectHallScheduleService(_ctx);
        _management = new SectManagementService(_ctx);
        _crafting = new EquipmentCraftingService(_ctx);
        _alchemy = new AlchemyAndManualService(_ctx);
        _diplomacy = new WorldDiplomacyService(_ctx);
        _qiyu = new QiyuEventService(_ctx);
        _creation = new CampaignCreationService(_ctx);
        _battleGuide = new CampaignBattleAndGuideService(_ctx);
        _turns = new CampaignTurnOrchestrator(_ctx);

        _ctx.Mountain = _mountain;
        _ctx.Schedule = _schedule;
        _ctx.Management = _management;
        _ctx.Crafting = _crafting;
        _ctx.Alchemy = _alchemy;
        _ctx.Diplomacy = _diplomacy;
        _ctx.Qiyu = _qiyu;
        _ctx.Creation = _creation;
        _ctx.BattleGuide = _battleGuide;
        _ctx.Turns = _turns;
    }

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion)
    {
        _ctx.EquipmentExpansion = expansion;
        _ctx.ProgService.AttachEquipmentExpansion(expansion);
        _ctx.BattleAdapter.AttachEquipmentExpansion(expansion);
    }

    public void AttachConstructionCatalog(ConstructionCatalog catalog) => _ctx.ConstructionCatalog = catalog;
    public void AttachNarrativeCatalog(NarrativeCatalog catalog) => _ctx.NarrativeCatalog = catalog;

    // Save Reconciliation
    public IReadOnlyList<string> ReconcileLoadedState(GameState state) => GameStateReconciler.Reconcile(_ctx, state);

    // Shared Talent Modifiers
    public SectTalentModifiers GetActiveTalentModifiers(GameState state) => _ctx.GetActiveTalentModifiers(state);
    public void SyncSectTalentCombatBonuses(GameState state) => _ctx.SyncSectTalentCombatBonuses(state);

    // Mountain Construction
    public int GetBuildSilverCost(GameState state, BuildingDef def) => _mountain.GetBuildSilverCost(state, def);
    public void SyncHallsFromGrid(GameState state) => _mountain.SyncHallsFromGrid(state);
    public CampaignActionResult ClearMountainBoulders(GameState state, int x, int y) => _mountain.ClearMountainBoulders(state, x, y);
    public CampaignActionResult BuildStructureOnTile(GameState state, int x, int y, string buildingDefId) => _mountain.BuildStructureOnTile(state, x, y, buildingDefId);
    public CampaignActionResult UpgradeTileBuilding(GameState state, int x, int y) => _mountain.UpgradeTileBuilding(state, x, y);
    public CampaignActionResult DemolishTileBuilding(GameState state, int x, int y) => _mountain.DemolishTileBuilding(state, x, y);
    public MountainBonusSummary EvaluateMountainBonuses(GameState state) => _mountain.EvaluateMountainBonuses(state);
    public IReadOnlyList<AdjacencySynergyDef> PreviewBuildSynergyDetails(GameState state, int x, int y, string buildingDefId) => _mountain.PreviewBuildSynergyDetails(state, x, y, buildingDefId);
    public IReadOnlyList<string> PreviewBuildSynergies(GameState state, int x, int y, string buildingDefId) => _mountain.PreviewBuildSynergies(state, x, y, buildingDefId);
    public IReadOnlyList<AdjacencySynergyDef> GetTerrainSynergies(TileTerrain terrain) => _mountain.GetTerrainSynergies(terrain);
    public string? GetTerrainAffinityHint(TileTerrain terrain) => _mountain.GetTerrainAffinityHint(terrain);
    public IReadOnlyList<SynergyPreviewLink> PreviewTileSynergyLinksForBuilding(GameState state, int x, int y, string buildingDefId) => _mountain.PreviewTileSynergyLinksForBuilding(state, x, y, buildingDefId);
    public IReadOnlyList<SynergyPreviewLink> PreviewBestTileSynergyLinks(GameState state, int x, int y) => _mountain.PreviewBestTileSynergyLinks(state, x, y);

    // Economy, Halls, Scheduling, Coaching, Recruiting, Crafting & Skill Fusion
    public int GetRefinePillHerbCost(GameState state) => _alchemy.GetRefinePillHerbCost(state);
    public (int SilverCost, int OreCost) GetEquipmentCraftCost(GameState state, ItemRarity rarity) => _crafting.GetEquipmentCraftCost(state, rarity);
    public DecadeYieldPreview PreviewNextDecadeYield(GameState state) => _schedule.PreviewNextDecadeYield(state);
    public int CountReadyBreakthroughs(GameState state) => _schedule.CountReadyBreakthroughs(state);
    public CampaignActionResult ApplySmartSchedule(GameState state) => _schedule.ApplySmartSchedule(state);
    public (int SilverGain, int OreGain, int HerbGain, int ReputationGain) ComputeHallDutyContribution(GameState state, DiscipleState disc) => _schedule.ComputeHallDutyContribution(state, disc);
    public string GetHallHeadEffectSummary(GameState state, string hallId) => _schedule.GetHallHeadEffectSummary(state, hallId);
    public DiscipleSchedulePreview PreviewDiscipleDecadeOutcome(GameState state, DiscipleState disc) => _schedule.PreviewDiscipleDecadeOutcome(state, disc);
    public void RestoreCustomSkillsToCatalog(GameState state) => _alchemy.RestoreCustomSkillsToCatalog(state);
    public int GetMaxCoreDisciples(GameState state) => _schedule.GetMaxCoreDisciples(state);
    public CampaignActionResult UpgradeHall(GameState state, string hallId) => _management.UpgradeHall(state, hallId);
    public string GetBuildingUpgradeEffectPreview(string buildingDefId, int currentLevel, int nextLevel) => _management.GetBuildingUpgradeEffectPreview(buildingDefId, currentLevel, nextLevel);
    public CampaignActionResult AssignHallHead(GameState state, string hallId, string? discipleId) => _management.AssignHallHead(state, hallId, discipleId);
    public string GetHallHeadCandidateLabel(string hallId, DiscipleState disc) => _management.GetHallHeadCandidateLabel(hallId, disc);
    public CampaignActionResult AutoAssignHallHeads(GameState state) => _management.AutoAssignHallHeads(state);
    public CampaignActionResult SetDiscipleSchedule(GameState state, string discipleId, DiscipleActivity activity, string? skillId = null) => _schedule.SetDiscipleSchedule(state, discipleId, activity, skillId);
    public CampaignActionResult CoachDiscipleRealm(GameState state, string discipleId) => _management.CoachDiscipleRealm(state, discipleId);
    public CampaignActionResult CoachDiscipleSkill(GameState state, string discipleId, string skillId) => _management.CoachDiscipleSkill(state, discipleId, skillId);
    public CampaignActionResult HireRecruit(GameState state, string candidateId) => _management.HireRecruit(state, candidateId);
    public static (int SilverCost, int OreCost) GetEquipmentCraftCost(ItemRarity rarity) => EquipmentCraftingService.GetEquipmentCraftCost(rarity);
    public (int SilverCost, int OreCost) GetEnhanceCost(GameState state, EquipmentItemState item) => _crafting.GetEnhanceCost(state, item);
    public (int SilverCost, int OreCost) GetEnhanceCost(int currentEnhanceLevel) => EquipmentScoringHelper.GetEnhanceCost(currentEnhanceLevel, _ctx.EquipmentExpansion);
    public CampaignActionResult CraftEquipment(GameState state, string equipDefId, int? seedOverride = null) => _crafting.CraftEquipment(state, equipDefId, seedOverride);
    public CampaignActionResult EnhanceEquipment(GameState state, string itemInstanceId) => _crafting.EnhanceEquipment(state, itemInstanceId);
    public CampaignActionResult ReforgeEquipmentAffixes(GameState state, string itemInstanceId, int? seedOverride = null) => _crafting.ReforgeEquipmentAffixes(state, itemInstanceId, seedOverride);
    public CampaignActionResult ForgeLegendaryEquipment(GameState state, string legendaryDefId) => _crafting.ForgeLegendaryEquipment(state, legendaryDefId);
    public CampaignActionResult RefineBreakthroughPill(GameState state) => _alchemy.RefineBreakthroughPill(state);
    public CampaignActionResult UnlockManualFromScrolls(GameState state) => _alchemy.UnlockManualFromScrolls(state);
    public CampaignActionResult TreatInjuryWithHerbs(GameState state, string discipleId) => _alchemy.TreatInjuryWithHerbs(state, discipleId);
    public CampaignActionResult AttemptAllReadyBreakthroughs(GameState state) => _schedule.AttemptAllReadyBreakthroughs(state);
    public int GetMonthlySalaryBase(GameState state) => EconomyBalanceHelper.ComputeMonthlySalaryBase(state, _ctx.WorldCatalog.EconomyRules);
    public CampaignActionResult PaySalaryArrears(GameState state) => _schedule.PaySalaryArrears(state);
    public string PreviewCustomSkillFusion(GameState state, string discipleId, string primaryActiveSkillId, string secondarySkillId) => _alchemy.PreviewCustomSkillFusion(state, discipleId, primaryActiveSkillId, secondarySkillId);
    public CampaignActionResult FuseCustomSkill(GameState state, string discipleId, string primaryActiveSkillId, string secondarySkillId, string customName) => _alchemy.FuseCustomSkill(state, discipleId, primaryActiveSkillId, secondarySkillId, customName);

    // World & Diplomacy
    public int GetFactionManualExchangeCost(GameState state, int relation) => _diplomacy.GetFactionManualExchangeCost(state, relation);
    public bool CanGiftFaction(GameState state, string factionId, out string? disabledReason) => _diplomacy.CanGiftFaction(state, factionId, out disabledReason);
    public CampaignActionResult GiftFaction(GameState state, string factionId) => _diplomacy.GiftFaction(state, factionId);
    public string GetFormationDisplayName(string formationId) => _diplomacy.GetFormationDisplayName(formationId);
    public string[] GetFactionManualPool(string factionId) => _diplomacy.GetFactionManualPool(factionId);
    public static string FormatMissionRewardSummary(MissionRewardSpec reward) => WorldDiplomacyService.FormatMissionRewardSummary(reward);
    public static FactionRelationTierInfo GetFactionRelationTier(int relation) => WorldDiplomacyService.GetFactionRelationTier(relation);
    public static int GetFactionManualExchangeCost(int relation) => WorldDiplomacyService.GetFactionManualExchangeCost(relation);
    public static IReadOnlyList<OriginBonusBadge> GetOriginBonusBadges(SectOriginDef origin) => WorldDiplomacyService.GetOriginBonusBadges(origin);
    public DiplomacySummary GetDiplomacySummary(GameState state, int totalQiyuCount = 0) => _diplomacy.GetDiplomacySummary(state, totalQiyuCount);
    public string GetFactionMissionHint(GameState state, string factionId) => _diplomacy.GetFactionMissionHint(state, factionId);
    public string? GetNextUnownedMissionDropName(GameState state, MissionOfferState offer) => _diplomacy.GetNextUnownedMissionDropName(state, offer);
    public string? GetMissionDropPreviewText(GameState state, MissionOfferState offer) => _diplomacy.GetMissionDropPreviewText(state, offer);
    public (int Basic, int Advanced, int Master) GetLockedManualCountsByTier(GameState state) => _diplomacy.GetLockedManualCountsByTier(state);
    public FactionManualExchangeStatus GetFactionManualExchangeStatus(GameState state, string factionId) => _diplomacy.GetFactionManualExchangeStatus(state, factionId);
    public CampaignActionResult ExchangeManualWithFaction(GameState state, string factionId) => _diplomacy.ExchangeManualWithFaction(state, factionId);
    public int GetBranchEstablishCost(GameState state) => _diplomacy.GetBranchEstablishCost(state);
    public int GetMaxBranches(GameState state) => _diplomacy.GetMaxBranches(state);
    public BranchEstablishStatus GetBranchEstablishStatus(GameState state, string factionId) => _diplomacy.GetBranchEstablishStatus(state, factionId);
    public CampaignActionResult EstablishBranch(GameState state, string factionId) => _diplomacy.EstablishBranch(state, factionId);
    public bool UpdateSectTier(GameState state) => _diplomacy.UpdateSectTier(state);
    public void RefreshMissionOffers(GameState state, Random rng) => _diplomacy.RefreshMissionOffers(state, rng);
    public void RefreshRecruitCandidates(GameState state, Random rng) => _diplomacy.RefreshRecruitCandidates(state, rng);

    // Qiyu Events
    public QiyuEventDef? TryTriggerRandomQiyu(GameState state, NarrativeCatalog narrativeCatalog, Random rng, bool force = false) => _qiyu.TryTriggerRandomQiyu(state, narrativeCatalog, rng, force);
    public bool CanExploreQiyuThisDecade(GameState state, out string? disabledReason) => _qiyu.CanExploreQiyuThisDecade(state, out disabledReason);
    public QiyuEventDef? ExploreQiyuThisDecade(GameState state, NarrativeCatalog narrativeCatalog, Random rng) => _qiyu.ExploreQiyuThisDecade(state, narrativeCatalog, rng);
    public bool CanSelectQiyuChoice(GameState state, QiyuChoiceDef choice, out string? failReason) => _qiyu.CanSelectQiyuChoice(state, choice, out failReason);
    public CampaignActionResult ResolveQiyuChoice(GameState state, NarrativeCatalog narrativeCatalog, string eventId, int choiceIndex) => _qiyu.ResolveQiyuChoice(state, narrativeCatalog, eventId, choiceIndex);

    // Creation, Turns, Battles, Crisis & Guide
    public GameState CreateNewCampaign(int? seedOverride = null) => _creation.CreateNewCampaign(seedOverride);
    public GameState CreateNewCampaignWithOrigin(NarrativeCatalog narrativeCatalog, string sectName, string originId, int? seedOverride = null, IReadOnlyList<string>? selectedTalentIds = null)
        => _creation.CreateNewCampaignWithOrigin(narrativeCatalog, sectName, originId, seedOverride, selectedTalentIds);
    public IReadOnlyList<DiscipleState> GenerateStarterDisciplePool(int seed, int count = StarterDraftPoolSize)
        => _creation.GenerateStarterDisciplePool(seed, count);
    public GameState CreateNewCampaignCustom(NarrativeCatalog narrativeCatalog, string sectName, string originId, IReadOnlyList<string>? selectedTalentIds, IReadOnlyList<DiscipleState>? selectedDisciples, int? seedOverride = null)
        => _creation.CreateNewCampaignCustom(narrativeCatalog, sectName, originId, selectedTalentIds, selectedDisciples, seedOverride);
    public BattleCampaignOutcome AutoResolveMission(GameState state, string offerId, string playerFormationId, IReadOnlyList<BattleSlotPick> picks, int? seedOverride = null)
        => _battleGuide.AutoResolveMission(state, offerId, playerFormationId, picks, seedOverride);
    public BattleCampaignOutcome CompleteLiveMissionBattle(GameState state, MissionOfferState offer, IReadOnlyList<BattleSlotPick> picks, BattleResult result)
        => _battleGuide.CompleteLiveMissionBattle(state, offer, picks, result);
    public GuideObjective GetCurrentObjective(GameState state) => _battleGuide.GetCurrentObjective(state);
    public CampaignActionResult TriggerCrisisNow(GameState state) => _battleGuide.TriggerCrisisNow(state);
    public BattleCampaignOutcome ResolveCrisisWaveBattle(GameState state, string playerFormationId, IReadOnlyList<BattleSlotPick> picks, BattleResult? liveResult = null, int? seedOverride = null)
        => _battleGuide.ResolveCrisisWaveBattle(state, playerFormationId, picks, liveResult, seedOverride);
    public DecadeResolutionReport AdvanceDecade(GameState state, NarrativeCatalog? narrativeCatalog = null)
        => _turns.AdvanceDecade(state, narrativeCatalog);
    public string GetSkillDisplayName(string skillId)
        => _ctx.ProgService.TryGetSkillInfo(skillId, out var name, out _) ? name : skillId;

    // Display Helpers
    public static string GetRoleDisplayName(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => "前排護衛",
        RoleTemplate.Striker => "強攻輸出",
        RoleTemplate.Assassin => "靈動刺客",
        RoleTemplate.Support => "策應輔助",
        _ => role.ToString()
    };

    public static string GetDecadeDisplayName(int decade) => decade switch
    {
        1 => "上旬",
        2 => "中旬",
        3 => "下旬",
        _ => $"第{decade}旬"
    };

    public static string GetSectTierDisplayName(SectTier tier) => tier switch
    {
        SectTier.Unranked => "不入流",
        SectTier.ThirdRate => "三流門派",
        SectTier.SecondRate => "二流門派",
        SectTier.FirstRate => "一流門派",
        SectTier.AllianceLeader => "武林盟主",
        _ => tier.ToString()
    };

    public static string GetActivityDisplayName(DiscipleActivity activity) => activity switch
    {
        DiscipleActivity.TrainRealm => "閉關修為",
        DiscipleActivity.TrainSkill => "演練武學",
        DiscipleActivity.HallDuty => "堂口值守",
        DiscipleActivity.Recuperate => "休養療傷",
        _ => activity.ToString()
    };
}
