using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Common;
using JiaHu.Core.Models;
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

public sealed class CampaignEngine(
    GameCatalog battleCatalog,
    ProgressionCatalog progCatalog,
    WorldCatalog worldCatalog,
    DiscipleProgressionService progService,
    BattleAdapter battleAdapter)
{
    public const int BoulderClearSilverCost = 60;
    public const int MaxSelectedTalents = 2;
    public const int StarterDraftPoolSize = 8;
    public const int StarterDraftPickCount = 5;
    public const string CrimsonAllianceFactionId = "fac_crimson_alliance";
    private const int MaxChronicleEntries = 80;
    private EquipmentExpansionCatalog? _equipmentExpansion;
    private ConstructionCatalog? _constructionCatalog;
    private NarrativeCatalog? _narrativeCatalog;

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion)
    {
        _equipmentExpansion = expansion;
        progService.AttachEquipmentExpansion(expansion);
        battleAdapter.AttachEquipmentExpansion(expansion);
    }

    public void AttachConstructionCatalog(ConstructionCatalog catalog)
    {
        _constructionCatalog = catalog;
    }

    public void AttachNarrativeCatalog(NarrativeCatalog catalog)
    {
        _narrativeCatalog = catalog;
    }

    public SectTalentModifiers GetActiveTalentModifiers(GameState state)
    {
        if (_narrativeCatalog is null || state.Sect.SelectedTalentIds.Count == 0)
            return SectTalentModifiers.Empty;

        double activePower = 0, maxHp = 0, defRate = 0, silverIncome = 0, realmExp = 0, skillExp = 0, buildDiscount = 0;
        int startScroll = 0, pillHerbDisc = 0, injuryBonus = 0, craftOreDisc = 0, extraAffix = 0, giftRel = 0, exchDisc = 0, monthlyRep = 0;

        foreach (var id in state.Sect.SelectedTalentIds.Distinct(StringComparer.Ordinal))
        {
            var t = _narrativeCatalog.TryGetTalent(id);
            if (t is null) continue;
            activePower += t.ActiveSkillPowerBonusRate;
            maxHp += t.MaxHpBonusRate;
            defRate += t.DefBonusRate;
            silverIncome += t.SilverIncomeBonusRate;
            realmExp += t.RealmExpBonusRate;
            skillExp += t.SkillExpBonusRate;
            buildDiscount += t.BuildSilverDiscountRate;
            startScroll += t.StartingScrollBonus;
            pillHerbDisc += t.RefinePillHerbDiscount;
            injuryBonus += t.InjuryRecoveryBonus;
            craftOreDisc += t.CraftOreDiscount;
            extraAffix += t.ExtraAffixChancePercent;
            giftRel += t.GiftRelationBonus;
            exchDisc += t.ExchangeSilverDiscount;
            monthlyRep += t.ExtraReputationMonthly;
        }

        return new SectTalentModifiers(
            activePower, maxHp, defRate, silverIncome, realmExp, skillExp, buildDiscount,
            startScroll, pillHerbDisc, injuryBonus, craftOreDisc, extraAffix, giftRel, exchDisc, monthlyRep);
    }

    public void SyncSectTalentCombatBonuses(GameState state)
    {
        var mods = GetActiveTalentModifiers(state);
        progService.SetSectTalentCombatBonuses(mods.ActiveSkillPowerBonusRate, mods.MaxHpBonusRate, mods.DefBonusRate);
    }

    public int GetBuildSilverCost(GameState state, BuildingDef def)
    {
        var mods = GetActiveTalentModifiers(state);
        return Math.Max(1, (int)Math.Round(def.BuildSilverCost * (1.0 - mods.BuildSilverDiscountRate)));
    }

    public int GetRefinePillHerbCost(GameState state)
    {
        var mods = GetActiveTalentModifiers(state);
        return Math.Max(1, 10 - mods.RefinePillHerbDiscount);
    }

    public (int SilverCost, int OreCost) GetEquipmentCraftCost(GameState state, ItemRarity rarity)
    {
        var (silverCost, oreCost) = GetEquipmentCraftCost(rarity);
        var mods = GetActiveTalentModifiers(state);
        return (silverCost, Math.Max(1, oreCost - mods.CraftOreDiscount));
    }

    public int GetFactionManualExchangeCost(GameState state, int relation)
    {
        var baseCost = GetFactionManualExchangeCost(relation);
        var mods = GetActiveTalentModifiers(state);
        return Math.Max(40, baseCost - mods.ExchangeSilverDiscount);
    }

    public GameState CreateNewCampaign(int? seedOverride = null)
    {
        var state = progService.CreateStarterGameState(seedOverride);
        state.World.Factions = worldCatalog.Factions
            .Select(f => new FactionState
            {
                Id = f.Id,
                Name = f.Name,
                Alignment = f.Alignment,
                Tier = f.Tier,
                StyleTag = f.StyleTag,
                Power = f.BasePower,
                Relation = f.InitialRelation,
                Defeated = false,
                Description = f.Description
            })
            .ToList();

        state.World.Crisis = new EndgameCrisisState
        {
            CrisisId = worldCatalog.EndgameCrisis.Id,
            Name = worldCatalog.EndgameCrisis.Name,
            Active = false,
            CurrentWave = 1,
            MaxWaves = worldCatalog.EndgameCrisis.Waves.Count,
            DecadesRemaining = worldCatalog.EndgameCrisis.WaveCountdownDecades,
            Resolved = false,
            Victory = false
        };

        InitializeMountainGrid(state);
        RefreshMissionOffers(state, DeterministicSeed.CreateRng(state.CampaignSeed, "init_missions"));
        RefreshRecruitCandidates(state, DeterministicSeed.CreateRng(state.CampaignSeed, "init_recruits"));
        AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】開宗立派，誓要在武林中闖出名堂！");
        return state;
    }

    private void InitializeMountainGrid(GameState state)
    {
        if (_constructionCatalog is null) return;
        state.Sect.MountainGrid = new SectGridState
        {
            Width = _constructionCatalog.GridWidth,
            Height = _constructionCatalog.GridHeight,
            Tiles = _constructionCatalog.StarterLayout.Select(t => new SectTileState
            {
                X = t.X,
                Y = t.Y,
                Terrain = t.Terrain,
                Cleared = t.Terrain != TileTerrain.Boulders,
                BuildingDefId = t.BuildingDefId,
                Level = t.Level
            }).ToList()
        };
        SyncHallsFromGrid(state);
    }

    public void SyncHallsFromGrid(GameState state)
    {
        if (_constructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return;
        foreach (var hallDef in _constructionCatalog.Buildings.Where(b => b.IsCoreHall))
        {
            if (!state.Sect.Halls.TryGetValue(hallDef.Id, out var hs))
            {
                hs = new HallState { HallId = hallDef.Id, Level = 0 };
                state.Sect.Halls[hallDef.Id] = hs;
            }
            var built = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.BuildingDefId == hallDef.Id);
            hs.Level = built?.Level ?? 0;
        }
    }

    public CampaignActionResult ClearMountainBoulders(GameState state, int x, int y)
    {
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null) return CampaignActionResult.Fail("無效的山門地塊座標。");
        if (tile.Terrain != TileTerrain.Boulders || tile.Cleared)
            return CampaignActionResult.Fail("該地塊無需開墾荒石。");

        if (state.Sect.Resources.Silver < BoulderClearSilverCost)
            return CampaignActionResult.Fail($"開墾銀兩不足（需 {BoulderClearSilverCost} 銀兩）。");

        state.Sect.Resources.Silver -= BoulderClearSilverCost;
        state.Sect.Resources.Ore += 4;
        tile.Terrain = TileTerrain.Plain;
        tile.Cleared = true;
        var msg = $"開墾山門 ({x},{y}) 荒石完畢，獲贈礦材 +4！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult BuildStructureOnTile(GameState state, int x, int y, string buildingDefId)
    {
        if (_constructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null) return CampaignActionResult.Fail("無效的山門地塊座標。");
        if (!tile.Cleared) return CampaignActionResult.Fail("請先開墾此處荒石再進行建造。");
        if (tile.BuildingDefId is not null) return CampaignActionResult.Fail("該地塊已有建築。");

        var def = _constructionCatalog.Buildings.FirstOrDefault(b => b.Id == buildingDefId);
        if (def is null) return CampaignActionResult.Fail("找不到指定建築配方。");

        var existingCount = state.Sect.MountainGrid.Tiles.Count(t => t.BuildingDefId == buildingDefId);
        if (existingCount >= def.MaxCount)
            return CampaignActionResult.Fail($"【{def.Name}】已達建造上限（{existingCount}/{def.MaxCount}）。");

        var buildSilverCost = GetBuildSilverCost(state, def);
        if (state.Sect.Resources.Silver < buildSilverCost || state.Sect.Resources.Ore < def.BuildOreCost)
            return CampaignActionResult.Fail($"建造資源不足（需 {buildSilverCost} 銀兩、{def.BuildOreCost} 礦材）。");

        var linksBefore = EvaluateMountainBonuses(state).ActiveLinks.Count;
        state.Sect.Resources.Silver -= buildSilverCost;
        state.Sect.Resources.Ore -= def.BuildOreCost;
        tile.BuildingDefId = def.Id;
        tile.Level = 1;
        SyncHallsFromGrid(state);

        var linksAfter = EvaluateMountainBonuses(state).ActiveLinks.Count;
        var synText = linksAfter > linksBefore ? $"（觸發 {linksAfter - linksBefore} 條新風水羈絆！）" : "";
        var msg = $"於山門 ({x},{y}) 建成【{def.Name} Lv.1】{synText}";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult UpgradeTileBuilding(GameState state, int x, int y)
    {
        if (_constructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile?.BuildingDefId is null) return CampaignActionResult.Fail("該地塊尚無建築。");

        var def = _constructionCatalog.GetBuilding(tile.BuildingDefId);
        if (tile.Level >= def.MaxLevel) return CampaignActionResult.Fail($"【{def.Name}】已達最高等級（Lv.{def.MaxLevel}）。");

        var silverCost = def.UpgradeSilverCosts[tile.Level];
        var oreCost = def.UpgradeOreCosts[tile.Level];
        if (state.Sect.Resources.Silver < silverCost || state.Sect.Resources.Ore < oreCost)
            return CampaignActionResult.Fail($"升級資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.Ore -= oreCost;
        tile.Level++;
        SyncHallsFromGrid(state);
        var msg = $"山門 ({x},{y})【{def.Name}】升至 Lv.{tile.Level}！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult DemolishTileBuilding(GameState state, int x, int y)
    {
        if (_constructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile?.BuildingDefId is null) return CampaignActionResult.Fail("該地塊尚無建築。");
        if (tile.BuildingDefId == "MainHall") return CampaignActionResult.Fail("議事殿為宗門根基，不可拆除。");

        var def = _constructionCatalog.GetBuilding(tile.BuildingDefId);
        var refundSilver = def.BuildSilverCost / 2;
        var refundOre = def.BuildOreCost / 2;
        state.Sect.Resources.Silver += refundSilver;
        state.Sect.Resources.Ore += refundOre;
        tile.BuildingDefId = null;
        tile.Level = 0;
        if (def.IsCoreHall && state.Sect.Halls.TryGetValue(def.Id, out var hs))
        {
            if (hs.HeadDiscipleId is not null)
            {
                var prevHead = state.Disciples.FirstOrDefault(d => d.Id == hs.HeadDiscipleId);
                if (prevHead is not null && prevHead.AssignedHallId == def.Id)
                    prevHead.AssignedHallId = null;
                hs.HeadDiscipleId = null;
            }
            foreach (var d in state.Disciples.Where(d => d.AssignedHallId == def.Id))
                d.AssignedHallId = null;
        }
        SyncHallsFromGrid(state);

        var msg = $"拆除 ({x},{y})【{def.Name}】，退還銀兩 +{refundSilver}、礦材 +{refundOre}。";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public MountainBonusSummary EvaluateMountainBonuses(GameState state)
    {
        if (_constructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0)
            return new MountainBonusSummary([], 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var links = new List<ActiveSynergyLink>();
        int flatSilver = 0, flatOre = 0, flatHerb = 0, extraDisciples = 0, extraInjury = 0, monthlyRep = 0;
        double silverPct = 0, realmBonus = 0, skillBonus = 0;

        foreach (var t in state.Sect.MountainGrid.Tiles)
        {
            if (t.BuildingDefId is null) continue;
            var def = _constructionCatalog.GetBuilding(t.BuildingDefId);
            var lvScale = t.Level;
            if (!def.IsCoreHall)
            {
                flatSilver += def.SilverPerDecade * lvScale;
                flatOre += def.OrePerDecade * lvScale;
                flatHerb += def.HerbPerDecade * lvScale;
                extraDisciples += def.ExtraMaxDisciples * lvScale;
                realmBonus += def.RealmExpBonusRate * lvScale;
                skillBonus += def.SkillExpBonusRate * lvScale;
            }
            else if (def.Id == "LibraryHall")
            {
                skillBonus += def.SkillExpBonusRate;
            }
        }

        int[] dx = [1, -1, 0, 0];
        int[] dy = [0, 0, 1, -1];
        var triggered = new HashSet<(string SynergyId, int X, int Y)>();

        foreach (var syn in _constructionCatalog.Synergies)
        {
            foreach (var src in state.Sect.MountainGrid.Tiles.Where(t => t.BuildingDefId == syn.SourceBuildingId))
            {
                for (var d = 0; d < 4; d++)
                {
                    var nb = state.Sect.MountainGrid.GetTile(src.X + dx[d], src.Y + dy[d]);
                    if (nb is null) continue;
                    var terrainName = nb.Terrain.ToString();
                    var match = (nb.BuildingDefId is not null && syn.TargetIds.Contains(nb.BuildingDefId, StringComparer.OrdinalIgnoreCase))
                                || syn.TargetIds.Contains(terrainName, StringComparer.OrdinalIgnoreCase);
                    if (!match) continue;

                    links.Add(new ActiveSynergyLink(syn.Id, syn.Name, syn.Description, src.X, src.Y, nb.X, nb.Y));
                    if (triggered.Add((syn.Id, src.X, src.Y)))
                    {
                        silverPct += syn.SilverPercentBonus;
                        flatOre += syn.OreBonus;
                        flatHerb += syn.HerbBonus;
                        realmBonus += syn.RealmExpPercentBonus;
                        skillBonus += syn.SkillExpPercentBonus;
                        monthlyRep += syn.ReputationMonthlyBonus;
                        extraInjury += syn.ExtraInjuryRecovery;
                    }
                }
            }
        }

        return new MountainBonusSummary(links, flatSilver, flatOre, flatHerb, silverPct, realmBonus, skillBonus, extraDisciples, extraInjury, monthlyRep);
    }

    public IReadOnlyList<AdjacencySynergyDef> PreviewBuildSynergyDetails(GameState state, int x, int y, string buildingDefId)
    {
        if (_constructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var matched = new List<AdjacencySynergyDef>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int[] dx = [1, -1, 0, 0];
        int[] dy = [0, 0, 1, -1];

        foreach (var syn in _constructionCatalog.Synergies)
        {
            var hits = false;
            for (var d = 0; d < 4 && !hits; d++)
            {
                var nb = state.Sect.MountainGrid.GetTile(x + dx[d], y + dy[d]);
                if (nb is null) continue;

                // Case 1: New building is the synergy source, neighbor is target
                if (string.Equals(syn.SourceBuildingId, buildingDefId, StringComparison.OrdinalIgnoreCase))
                {
                    var terrainName = nb.Terrain.ToString();
                    if ((nb.BuildingDefId is not null && syn.TargetIds.Contains(nb.BuildingDefId, StringComparer.OrdinalIgnoreCase))
                        || syn.TargetIds.Contains(terrainName, StringComparer.OrdinalIgnoreCase))
                    {
                        hits = true;
                    }
                }
                // Case 2: Neighbor is the synergy source, new building is target
                else if (nb.BuildingDefId is not null
                         && string.Equals(syn.SourceBuildingId, nb.BuildingDefId, StringComparison.OrdinalIgnoreCase)
                         && syn.TargetIds.Contains(buildingDefId, StringComparer.OrdinalIgnoreCase))
                {
                    hits = true;
                }
            }

            if (hits && seenIds.Add(syn.Id))
            {
                matched.Add(syn);
            }
        }

        return matched;
    }

    public IReadOnlyList<string> PreviewBuildSynergies(GameState state, int x, int y, string buildingDefId)
        => PreviewBuildSynergyDetails(state, x, y, buildingDefId).Select(s => s.Name).ToList();

    public IReadOnlyList<AdjacencySynergyDef> GetTerrainSynergies(TileTerrain terrain)
    {
        if (_constructionCatalog is null || terrain is TileTerrain.Plain or TileTerrain.Boulders)
            return [];

        var terrainName = terrain.ToString();
        return _constructionCatalog.Synergies
            .Where(s => s.TargetIds.Contains(terrainName, StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    public string? GetTerrainAffinityHint(TileTerrain terrain) => terrain switch
    {
        TileTerrain.SpiritSpring => "鄰醫館/石碑",
        TileTerrain.OreVein => "鄰工坊/礦井",
        TileTerrain.BambooGrove => "鄰藏經/劍塚",
        TileTerrain.Boulders => "開墾 +4礦",
        _ => null
    };

    public IReadOnlyList<SynergyPreviewLink> PreviewTileSynergyLinksForBuilding(GameState state, int x, int y, string buildingDefId)
    {
        if (_constructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var links = new List<SynergyPreviewLink>();
        var seen = new HashSet<(int X2, int Y2, string Name)>();
        int[] dx = [1, -1, 0, 0];
        int[] dy = [0, 0, 1, -1];

        foreach (var syn in _constructionCatalog.Synergies)
        {
            for (var d = 0; d < 4; d++)
            {
                var nb = state.Sect.MountainGrid.GetTile(x + dx[d], y + dy[d]);
                if (nb is null) continue;

                var hits = false;
                if (string.Equals(syn.SourceBuildingId, buildingDefId, StringComparison.OrdinalIgnoreCase))
                {
                    var terrainName = nb.Terrain.ToString();
                    hits = (nb.BuildingDefId is not null && syn.TargetIds.Contains(nb.BuildingDefId, StringComparer.OrdinalIgnoreCase))
                           || syn.TargetIds.Contains(terrainName, StringComparer.OrdinalIgnoreCase);
                }
                else if (nb.BuildingDefId is not null
                         && string.Equals(syn.SourceBuildingId, nb.BuildingDefId, StringComparison.OrdinalIgnoreCase)
                         && syn.TargetIds.Contains(buildingDefId, StringComparer.OrdinalIgnoreCase))
                {
                    hits = true;
                }

                if (hits && seen.Add((nb.X, nb.Y, syn.Name)))
                {
                    links.Add(new SynergyPreviewLink(x, y, nb.X, nb.Y, syn.Name));
                }
            }
        }

        return links;
    }

    public IReadOnlyList<SynergyPreviewLink> PreviewBestTileSynergyLinks(GameState state, int x, int y)
    {
        if (_constructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var links = new List<SynergyPreviewLink>();
        var seenCoords = new HashSet<(int X2, int Y2)>();

        foreach (var def in _constructionCatalog.Buildings)
        {
            var builtCount = state.Sect.MountainGrid.Tiles.Count(t => t.BuildingDefId == def.Id);
            if (builtCount >= def.MaxCount) continue;

            foreach (var link in PreviewTileSynergyLinksForBuilding(state, x, y, def.Id))
            {
                if (seenCoords.Add((link.X2, link.Y2)))
                {
                    links.Add(link);
                }
            }
        }

        return links;
    }

    public DecadeYieldPreview PreviewNextDecadeYield(GameState state)
    {
        var mBonus = EvaluateMountainBonuses(state);
        var (silverGain, oreGain, herbGain) = ComputeDecadeIncome(state, mBonus);
        var (_, _, _, dutyRep, _) = ComputeHallDutyTotals(state);
        var isMonthEnd = state.Clock.Decade == 3;
        var salary = isMonthEnd ? state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead) * 20 : 0;
        var brSilver = isMonthEnd ? state.World.Branches.Sum(b => b.MonthlySilver) : 0;
        var brRep = isMonthEnd ? state.World.Branches.Sum(b => b.MonthlyReputation) : 0;
        var synRep = isMonthEnd ? mBonus.MonthlyReputationBonus + GetActiveTalentModifiers(state).ExtraReputationMonthly : 0;
        var mainHallRep = isMonthEnd ? ComputeMainHallMonthlyReputationBonus(state) : 0;
        return new DecadeYieldPreview(silverGain, oreGain, herbGain, mBonus.ActiveLinks.Count, salary, brSilver, brRep, synRep, isMonthEnd, dutyRep, mainHallRep);
    }

    public int CountReadyBreakthroughs(GameState state)
    {
        var count = 0;
        foreach (var d in state.Disciples)
        {
            if (d.InjuryStatus == InjuryStatus.Dead) continue;
            var realm = progCatalog.GetRealm(d.RealmId);
            if (realm.NextRealmId is not null
                && d.RealmExp >= realm.RequiredExpToNext
                && state.Sect.Resources.BreakthroughPills >= realm.RequiredPillsToNext)
            {
                count++;
            }
        }
        return count;
    }

    public CampaignActionResult ApplySmartSchedule(GameState state)
    {
        int recCount = 0, skillCount = 0, realmCount = 0;
        foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
        {
            if (d.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury)
            {
                d.ScheduledActivity = DiscipleActivity.Recuperate;
                d.ScheduledSkillId = null;
                recCount++;
                continue;
            }

            var realm = progCatalog.GetRealm(d.RealmId);
            var readyOrMax = realm.NextRealmId is null || d.RealmExp >= realm.RequiredExpToNext;
            if (readyOrMax)
            {
                var equipped = new[] { d.Loadout.ActiveSkillId, d.Loadout.InternalArtId, d.Loadout.PassiveRuleId };
                var targetSkill = equipped
                    .Select(id => d.LearnedSkills.GetValueOrDefault(id))
                    .Where(m => m is not null && m.Level < progCatalog.MaxMasteryLevel)
                    .OrderBy(m => m!.Level)
                    .ThenBy(m => m!.Exp)
                    .FirstOrDefault();

                if (targetSkill is not null)
                {
                    d.ScheduledActivity = DiscipleActivity.TrainSkill;
                    d.ScheduledSkillId = targetSkill.SkillId;
                    skillCount++;
                    continue;
                }
            }

            d.ScheduledActivity = DiscipleActivity.TrainRealm;
            d.ScheduledSkillId = null;
            realmCount++;
        }

        var msg = $"已一鍵智慧排程：閉關 {realmCount} 人、演練 {skillCount} 人、療傷 {recCount} 人。";
        return CampaignActionResult.Ok(msg, msg);
    }

    public (int SilverGain, int OreGain, int HerbGain, int ReputationGain) ComputeHallDutyContribution(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus == InjuryStatus.Dead)
            return (0, 0, 0, 0);

        if (disc.AssignedHallId is not null
            && state.Sect.Halls.TryGetValue(disc.AssignedHallId, out var hall)
            && hall.Level > 0)
        {
            var levelScale = 1.0 + Math.Max(0, hall.Level - 1) * 0.20;
            var mult = GetHallHeadBonusMultiplier(state, disc.AssignedHallId) * levelScale;
            return disc.AssignedHallId switch
            {
                "CommerceHall" => ((int)Math.Round(25 * mult), 0, 0, 0),
                "WorkshopHall" => (0, (int)Math.Round(2 * mult), 0, 0),
                "InfirmaryHall" => (0, 0, (int)Math.Round(2 * mult), 0),
                "MainHall" => (0, 0, 0, (int)Math.Round(2 * mult)),
                "TrainingHall" or "LibraryHall" => ((int)Math.Round(15 * mult), 0, 0, Math.Max(1, (int)Math.Round(1 * mult))),
                _ => (15, 0, 0, 0)
            };
        }

        var hasWorkshop = (state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) > 0;
        return hasWorkshop ? (15, 1, 0, 0) : (25, 0, 0, 0);
    }

    private (int SilverGain, int OreGain, int HerbGain, int ReputationGain, int DutyCount) ComputeHallDutyTotals(GameState state)
    {
        int silver = 0, ore = 0, herb = 0, rep = 0, count = 0;
        foreach (var disc in state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead && d.ScheduledActivity == DiscipleActivity.HallDuty))
        {
            var (ds, do_, dh, dr) = ComputeHallDutyContribution(state, disc);
            silver += ds;
            ore += do_;
            herb += dh;
            rep += dr;
            count++;
        }
        return (silver, ore, herb, rep, count);
    }

    private int ComputeMainHallMonthlyReputationBonus(GameState state)
    {
        var mainHall = state.Sect.Halls.GetValueOrDefault("MainHall");
        if (mainHall is null || mainHall.Level <= 0 || mainHall.HeadDiscipleId is null) return 0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == mainHall.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead);
        if (head is null) return 0;
        return Math.Max(2, (int)Math.Round(4 * GetHallHeadBonusMultiplier(state, "MainHall")));
    }

    public string GetHallHeadEffectSummary(GameState state, string hallId)
    {
        var hall = state.Sect.Halls.GetValueOrDefault(hallId);
        if (hall is null || hall.Level <= 0)
            return "尚未建造（請先至「山門建設」建造）";

        var head = hall.HeadDiscipleId is null
            ? null
            : state.Disciples.FirstOrDefault(d => d.Id == hall.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead);
        if (head is null)
            return "未指派堂主（指派後可享 +10% 基礎效率＋特質加成）";

        var mult = GetHallHeadBonusMultiplier(state, hallId);
        return hallId switch
        {
            "MainHall" => $"堂主生效：月結聲望 +{ComputeMainHallMonthlyReputationBonus(state)}",
            "TrainingHall" => $"堂主生效：修為/演練倍率 ×{mult:F2}",
            "LibraryHall" => $"堂主生效：演練熟練倍率 ×{mult:F2}",
            "CommerceHall" => $"堂主生效：銀兩產出倍率 ×{mult:F2}",
            "WorkshopHall" => $"堂主生效：礦材產出倍率 ×{mult:F2}" + (HallHeadHasCraftDoubleAffixBonus(state, "WorkshopHall") ? " · 雙詞條機率提升" : ""),
            "InfirmaryHall" => $"堂主生效：藥材產出倍率 ×{mult:F2}" + (GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") > 0 ? $" · 療傷 +{GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall")}旬" : ""),
            _ => $"堂主生效：效率倍率 ×{mult:F2}"
        };
    }

    private (int TrainBaseExp, double TrainHeadMult, double LibMult, double RealmBonusMult) ComputeDecadeTrainingRates(GameState state)
    {
        var trainHall = state.Sect.Halls["TrainingHall"];
        var libHall = state.Sect.Halls["LibraryHall"];
        var mBonus = EvaluateMountainBonuses(state);
        var tMods = GetActiveTalentModifiers(state);
        var trainBaseExp = 55 + Math.Max(0, trainHall.Level - 1) * 28;
        var trainHeadMult = GetHallHeadBonusMultiplier(state, "TrainingHall");
        var libHeadMult = GetHallHeadBonusMultiplier(state, "LibraryHall");
        var libMult = (1.0 + Math.Max(0, libHall.Level - 1) * 0.15 + mBonus.SkillExpBonusRate + tMods.SkillExpBonusRate) * libHeadMult;
        var realmBonusMult = 1.0 + mBonus.RealmExpBonusRate + tMods.RealmExpBonusRate;
        return (trainBaseExp, trainHeadMult, libMult, realmBonusMult);
    }

    private int ComputeRealmExpBase(GameState state)
    {
        var rates = ComputeDecadeTrainingRates(state);
        return (int)Math.Round(rates.TrainBaseExp * rates.TrainHeadMult * rates.RealmBonusMult);
    }

    private int ComputeSkillExpBase(GameState state)
    {
        var rates = ComputeDecadeTrainingRates(state);
        return (int)Math.Round(rates.TrainBaseExp * rates.TrainHeadMult * rates.LibMult);
    }

    public DiscipleSchedulePreview PreviewDiscipleDecadeOutcome(GameState state, DiscipleState disc)
    {
        if (disc.InjuryStatus == InjuryStatus.Dead)
            return new DiscipleSchedulePreview("已陣亡", IsWarning: true);

        var infHall = state.Sect.Halls["InfirmaryHall"];
        var mBonus = EvaluateMountainBonuses(state);
        var tMods = GetActiveTalentModifiers(state);

        switch (disc.ScheduledActivity)
        {
            case DiscipleActivity.TrainRealm:
            {
                var realm = progCatalog.GetRealm(disc.RealmId);
                if (realm.NextRealmId is null)
                    return new DiscipleSchedulePreview("⚠ 境界已滿（建議改排）", IsWarning: true);
                var baseExp = ComputeRealmExpBase(state);
                var exp = progService.EstimateRealmExpGain(disc, baseExp);
                return new DiscipleSchedulePreview($"修為 +{exp}/旬");
            }
            case DiscipleActivity.TrainSkill:
            {
                var skillId = disc.ScheduledSkillId ?? disc.Loadout.ActiveSkillId;
                progService.TryGetSkillInfo(skillId, out var sName, out _);
                var m = disc.LearnedSkills.GetValueOrDefault(skillId);
                if (m is not null && m.Level >= progCatalog.MaxMasteryLevel)
                    return new DiscipleSchedulePreview($"⚠ 《{sName}》已滿層（建議改排）", IsWarning: true);
                var baseExp = ComputeSkillExpBase(state);
                var exp = progService.EstimateSkillExpGain(disc, skillId, baseExp);
                return new DiscipleSchedulePreview($"演練《{sName}》+{exp}/旬");
            }
            case DiscipleActivity.HallDuty:
            {
                var (s, o, h, r) = ComputeHallDutyContribution(state, disc);
                var parts = new List<string>(4);
                if (s > 0) parts.Add($"銀+{s}");
                if (o > 0) parts.Add($"礦+{o}");
                if (h > 0) parts.Add($"藥+{h}");
                if (r > 0) parts.Add($"望+{r}");
                return new DiscipleSchedulePreview(parts.Count > 0 ? $"值守產出：{string.Join(" / ", parts)}" : "值守無額外產出");
            }
            case DiscipleActivity.Recuperate:
            {
                if (disc.InjuryStatus == InjuryStatus.Healthy)
                    return new DiscipleSchedulePreview("⚠ 無傷勢（療傷無收益）", IsWarning: true);
                var recovery = 1 + (infHall.Level >= 2 ? 1 : 0) + GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") + mBonus.ExtraInjuryRecovery + tMods.InjuryRecoveryBonus + 1;
                return new DiscipleSchedulePreview($"療傷 -{recovery}旬");
            }
            default:
                return new DiscipleSchedulePreview("無排程");
        }
    }

    private (int SilverGain, int OreGain, int HerbGain) ComputeDecadeIncome(GameState state, MountainBonusSummary mBonus)
    {
        var commHall = state.Sect.Halls["CommerceHall"];
        var workHall = state.Sect.Halls["WorkshopHall"];
        var infHall = state.Sect.Halls["InfirmaryHall"];
        var commMult = GetHallHeadBonusMultiplier(state, "CommerceHall");
        var workMult = GetHallHeadBonusMultiplier(state, "WorkshopHall");
        var infMult = GetHallHeadBonusMultiplier(state, "InfirmaryHall");
        var commBase = commHall.Level > 0 ? 75 + (commHall.Level - 1) * 45 : 20;
        var workBase = workHall.Level > 0 ? 5 + (workHall.Level - 1) * 3 : 1;
        var infBase = infHall.Level > 0 ? 5 + (infHall.Level - 1) * 3 : 1;
        var (dutySilver, dutyOre, dutyHerb, _, _) = ComputeHallDutyTotals(state);
        var tMods = GetActiveTalentModifiers(state);
        var silverGain = (int)Math.Round(((commBase + state.Sect.Resources.OuterDisciples * 4 + mBonus.FlatSilverPerDecade) * commMult * (1.0 + mBonus.SilverPercentBonus) + dutySilver) * (1.0 + tMods.SilverIncomeBonusRate));
        var oreGain = (int)Math.Round((workBase + mBonus.FlatOrePerDecade) * workMult) + dutyOre;
        var herbGain = (int)Math.Round((infBase + mBonus.FlatHerbPerDecade) * infMult) + dutyHerb;
        return (silverGain, oreGain, herbGain);
    }

    public GameState CreateNewCampaignWithOrigin(
        NarrativeCatalog narrativeCatalog,
        string sectName,
        string originId,
        int? seedOverride = null,
        IReadOnlyList<string>? selectedTalentIds = null)
    {
        _narrativeCatalog ??= narrativeCatalog;
        var state = CreateNewCampaign(seedOverride);
        var origin = narrativeCatalog.GetOrigin(originId);

        state.Sect.Name = string.IsNullOrWhiteSpace(sectName) ? state.Sect.Name : sectName.Trim();
        state.Sect.OriginId = origin.Id;
        state.Sect.SelectedTalentIds = selectedTalentIds is null
            ? []
            : selectedTalentIds
                .Where(id => !string.IsNullOrWhiteSpace(id) && narrativeCatalog.TryGetTalent(id) is not null)
                .Distinct(StringComparer.Ordinal)
                .Take(MaxSelectedTalents)
                .ToList();

        state.Sect.Resources.Silver += origin.SilverBonus;
        state.Sect.Resources.Ore += origin.OreBonus;
        state.Sect.Resources.Herb += origin.HerbBonus;
        state.Sect.Resources.ManualScroll += origin.ManualScrollBonus;
        state.Sect.Resources.BreakthroughPills += origin.PillBonus;
        state.Sect.Resources.Reputation += origin.ReputationBonus;

        var tMods = GetActiveTalentModifiers(state);
        if (tMods.StartingScrollBonus > 0)
        {
            state.Sect.Resources.ManualScroll += tMods.StartingScrollBonus;
        }
        SyncSectTalentCombatBonuses(state);

        if (origin.StartingLibraryLevel > 1 && state.Sect.Halls.TryGetValue("LibraryHall", out var lib))
        {
            lib.Level = Math.Max(lib.Level, origin.StartingLibraryLevel);
            var libTile = state.Sect.MountainGrid.GetTile(2, 2);
            if (libTile is not null && libTile.BuildingDefId is null)
            {
                libTile.BuildingDefId = "LibraryHall";
                libTile.Level = lib.Level;
            }
            SyncHallsFromGrid(state);
        }

        foreach (var manualId in origin.UnlockManualIds)
        {
            if (!state.Sect.UnlockedManualIds.Contains(manualId))
            {
                state.Sect.UnlockedManualIds.Add(manualId);
            }
        }

        foreach (var eqDefId in origin.GrantEquipmentDefIds)
        {
            state.Sect.InventoryItems.Add(new EquipmentItemState
            {
                InstanceId = $"item_{state.World.NextIdCounter++}_{eqDefId}",
                EquipmentDefId = eqDefId
            });
        }

        if (origin.AllDisciplesRealmExpBonus > 0)
        {
            foreach (var d in state.Disciples)
            {
                d.RealmExp += origin.AllDisciplesRealmExpBonus;
            }
        }

        foreach (var f in state.World.Factions)
        {
            if (f.Alignment == "正道")
                f.Relation = Math.Clamp(f.Relation + origin.OrthodoxRelationDelta, -100, 100);
            else if (f.Alignment is "魔道" or "邪道")
                f.Relation = Math.Clamp(f.Relation + origin.EvilRelationDelta, -100, 100);
        }

        UpdateSectTier(state);
        state.World.ChronicleLog.Clear();
        var talentNames = state.Sect.SelectedTalentIds
            .Select(id => narrativeCatalog.TryGetTalent(id)?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        var talentSuffix = talentNames.Count > 0 ? $"（天賦：{string.Join(" · ", talentNames)}）" : "";
        AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】以《{origin.Name}》開宗立派——{origin.Tagline}！{talentSuffix}");
        return state;
    }

    private static readonly string[] DraftSurnames =
    [
        "沈", "柳", "顧", "石", "蘇", "林", "葉", "蕭", "陳",
        "趙", "江", "陸", "秦", "楚", "莫", "韓", "唐", "謝"
    ];

    private static readonly string[] DraftGivenNames =
    [
        "無咎", "長風", "如煙", "撼山", "念慈", "凌雲", "孤城", "青竹", "玄機", "驚鴻",
        "問天", "若水", "斷秋", "懷璧", "清霜", "聽雨", "明遠", "子陵", "景行", "星河"
    ];

    public static string GetRoleDisplayName(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => "前排護衛",
        RoleTemplate.Striker => "強攻輸出",
        RoleTemplate.Assassin => "靈動刺客",
        RoleTemplate.Support => "策應輔助",
        _ => role.ToString()
    };

    public IReadOnlyList<DiscipleState> GenerateStarterDisciplePool(int seed, int count = StarterDraftPoolSize)
    {
        if (count <= 0) return [];
        var rng = DeterministicSeed.CreateRng(seed, "starter_draft");
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<DiscipleState>(count);

        RoleTemplate[] guaranteedRoles =
        [
            RoleTemplate.Vanguard,
            RoleTemplate.Vanguard,
            RoleTemplate.Striker,
            RoleTemplate.Assassin,
            RoleTemplate.Support
        ];
        RoleTemplate[] allRoles =
        [
            RoleTemplate.Vanguard,
            RoleTemplate.Striker,
            RoleTemplate.Assassin,
            RoleTemplate.Support
        ];

        string PickUniqueName()
        {
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var full = DraftSurnames[rng.Next(DraftSurnames.Length)] + DraftGivenNames[rng.Next(DraftGivenNames.Length)];
                if (usedNames.Add(full)) return full;
            }
            var fallback = $"俠客{usedNames.Count + 1}";
            usedNames.Add(fallback);
            return fallback;
        }

        string PickBasicActive(RoleTemplate role)
        {
            string[] preferred = role switch
            {
                RoleTemplate.Vanguard => ["act_basic_spear", "act_basic_palm"],
                RoleTemplate.Striker => ["act_basic_sword", "act_basic_blade"],
                RoleTemplate.Assassin => ["act_basic_blade", "act_basic_sword"],
                _ => ["act_basic_palm", "act_basic_spear"]
            };
            var valid = preferred
                .Where(id => battleCatalog.ActiveSkills.Any(s => s.Id == id && s.Tier == MartialTier.Basic))
                .ToList();
            if (valid.Count > 0) return valid[rng.Next(valid.Count)];
            var anyBasic = battleCatalog.ActiveSkills.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToList();
            return anyBasic.Count > 0 ? anyBasic[rng.Next(anyBasic.Count)] : "act_basic_sword";
        }

        string PickBasicInternal(RoleTemplate role)
        {
            string[] preferred = role switch
            {
                RoleTemplate.Vanguard => ["int_basic_body"],
                RoleTemplate.Support => ["int_basic_breath", "int_basic_body"],
                _ => ["int_basic_breath"]
            };
            var valid = preferred
                .Where(id => battleCatalog.InternalArts.Any(s => s.Id == id && s.Tier == MartialTier.Basic))
                .ToList();
            if (valid.Count > 0) return valid[rng.Next(valid.Count)];
            var anyBasic = battleCatalog.InternalArts.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToList();
            return anyBasic.Count > 0 ? anyBasic[rng.Next(anyBasic.Count)] : "int_basic_breath";
        }

        string PickBasicPassive(RoleTemplate role)
        {
            string[] preferred = role switch
            {
                RoleTemplate.Vanguard => ["pas_basic_focus"],
                RoleTemplate.Striker => ["pas_basic_footwork", "pas_basic_focus"],
                RoleTemplate.Assassin => ["pas_basic_footwork"],
                _ => ["pas_basic_focus"]
            };
            var valid = preferred
                .Where(id => battleCatalog.PassiveRules.Any(s => s.Id == id && s.Tier == MartialTier.Basic))
                .ToList();
            if (valid.Count > 0) return valid[rng.Next(valid.Count)];
            var anyBasic = battleCatalog.PassiveRules.Where(s => s.Tier == MartialTier.Basic).Select(s => s.Id).ToList();
            return anyBasic.Count > 0 ? anyBasic[rng.Next(anyBasic.Count)] : "pas_basic_footwork";
        }

        string PickTitle(RoleTemplate role)
        {
            string[] pool = role switch
            {
                RoleTemplate.Vanguard => ["開山護法·玄鐵重鋒", "開山護法·山嶽守衛", "鎮門護衛·不動如山"],
                RoleTemplate.Striker => ["內門劍客·疾風銳刃", "內門刀客·破軍先鋒", "開山鋒刃·氣貫長虹"],
                RoleTemplate.Assassin => ["暗影刀客·無聲掠影", "暗影刺客·鬼魅穿雲", "冷鋒游俠·一擊必殺"],
                _ => ["丹心策士·清風調和", "妙手策士·濟世安邦", "隨行醫修·護心養氣"]
            };
            return pool[rng.Next(pool.Length)];
        }

        for (var i = 0; i < count; i++)
        {
            var role = i < guaranteedRoles.Length ? guaranteedRoles[i] : allRoles[rng.Next(allRoles.Length)];
            var (maxHp, atk, def, speed, maxGuard) = role switch
            {
                RoleTemplate.Vanguard => (
                    rng.Next(660, 741),
                    rng.Next(54, 65),
                    rng.Next(32, 41),
                    rng.Next(45, 53),
                    rng.Next(110, 126)),
                RoleTemplate.Striker => (
                    rng.Next(560, 621),
                    rng.Next(66, 75),
                    rng.Next(24, 31),
                    rng.Next(54, 62),
                    rng.Next(90, 103)),
                RoleTemplate.Assassin => (
                    rng.Next(510, 571),
                    rng.Next(65, 74),
                    rng.Next(21, 28),
                    rng.Next(58, 67),
                    rng.Next(80, 93)),
                _ => (
                    rng.Next(580, 651),
                    rng.Next(56, 65),
                    rng.Next(27, 34),
                    rng.Next(51, 59),
                    rng.Next(94, 107))
            };

            var potential = Math.Round(0.95 + rng.NextDouble() * 0.40, 2);
            var traitIds = progCatalog.Traits
                .OrderBy(_ => rng.Next())
                .Take(2)
                .Select(t => t.Id)
                .ToList();

            var actId = PickBasicActive(role);
            var intId = PickBasicInternal(role);
            var pasId = PickBasicPassive(role);

            var disc = new DiscipleState
            {
                Id = $"draft_{seed}_{i + 1}",
                Name = PickUniqueName(),
                Title = PickTitle(role),
                RealmId = "realm_1",
                RealmExp = 0,
                Potential = potential,
                MaxHp = maxHp,
                Atk = atk,
                Def = def,
                Speed = speed,
                MaxGuard = maxGuard,
                MaxQi = 100,
                InjuryStatus = InjuryStatus.Healthy,
                InjuryDecadesLeft = 0,
                TraitIds = traitIds,
                Loadout = new DiscipleLoadout
                {
                    Role = role,
                    ActiveSkillId = actId,
                    InternalArtId = intId,
                    PassiveRuleId = pasId
                }
            };
            disc.LearnedSkills[actId] = new SkillMasteryState { SkillId = actId, Level = 1, Exp = 0 };
            disc.LearnedSkills[intId] = new SkillMasteryState { SkillId = intId, Level = 1, Exp = 0 };
            disc.LearnedSkills[pasId] = new SkillMasteryState { SkillId = pasId, Level = 1, Exp = 0 };
            result.Add(disc);
        }

        return result;
    }

    public GameState CreateNewCampaignCustom(
        NarrativeCatalog narrativeCatalog,
        string sectName,
        string originId,
        IReadOnlyList<string>? selectedTalentIds,
        IReadOnlyList<DiscipleState>? draftedDisciples,
        int? seedOverride = null)
    {
        var state = CreateNewCampaignWithOrigin(narrativeCatalog, sectName, originId, seedOverride, selectedTalentIds);
        var origin = narrativeCatalog.GetOrigin(originId);

        if (draftedDisciples is not null && draftedDisciples.Count > 0)
        {
            var picked = draftedDisciples.Take(StarterDraftPickCount).ToList();
            var normalized = new List<DiscipleState>(picked.Count);
            for (var i = 0; i < picked.Count; i++)
            {
                var src = picked[i];
                var actId = string.IsNullOrWhiteSpace(src.Loadout.ActiveSkillId) ? "act_basic_sword" : src.Loadout.ActiveSkillId;
                var intId = string.IsNullOrWhiteSpace(src.Loadout.InternalArtId) ? "int_basic_breath" : src.Loadout.InternalArtId;
                var pasId = string.IsNullOrWhiteSpace(src.Loadout.PassiveRuleId) ? "pas_basic_footwork" : src.Loadout.PassiveRuleId;

                var clone = new DiscipleState
                {
                    Id = $"ply_{i + 1}",
                    Name = src.Name,
                    Title = src.Title,
                    RealmId = "realm_1",
                    RealmExp = origin.AllDisciplesRealmExpBonus,
                    Potential = src.Potential,
                    MaxHp = src.MaxHp,
                    Atk = src.Atk,
                    Def = src.Def,
                    Speed = src.Speed,
                    MaxGuard = src.MaxGuard,
                    MaxQi = src.MaxQi > 0 ? src.MaxQi : 100,
                    InjuryStatus = InjuryStatus.Healthy,
                    InjuryDecadesLeft = 0,
                    TraitIds = [.. src.TraitIds],
                    Loadout = new DiscipleLoadout
                    {
                        Role = src.Loadout.Role,
                        Tactic = src.Loadout.Tactic,
                        ActiveSkillId = actId,
                        InternalArtId = intId,
                        PassiveRuleId = pasId
                    }
                };
                clone.LearnedSkills[actId] = new SkillMasteryState { SkillId = actId, Level = 1, Exp = 0 };
                clone.LearnedSkills[intId] = new SkillMasteryState { SkillId = intId, Level = 1, Exp = 0 };
                clone.LearnedSkills[pasId] = new SkillMasteryState { SkillId = pasId, Level = 1, Exp = 0 };
                normalized.Add(clone);
            }
            state.Disciples = normalized;
        }

        SyncSectTalentCombatBonuses(state);
        state.World.ChronicleLog.Clear();
        var talentNames = state.Sect.SelectedTalentIds
            .Select(id => narrativeCatalog.TryGetTalent(id)?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        var talentSuffix = talentNames.Count > 0 ? $"（天賦：{string.Join(" · ", talentNames)}）" : "";
        var rosterNames = string.Join("、", state.Disciples.Select(d => d.Name));
        AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】以《{origin.Name}》開宗立派——{origin.Tagline}！{talentSuffix}（開山弟子：{rosterNames}）");
        return state;
    }

    public QiyuEventDef? TryTriggerRandomQiyu(GameState state, NarrativeCatalog narrativeCatalog, Random rng, bool force = false)
    {
        if (narrativeCatalog.QiyuEvents.Count == 0) return null;
        if (!force && state.World.PendingQiyuEventId is not null)
        {
            return narrativeCatalog.GetQiyuEvent(state.World.PendingQiyuEventId);
        }

        var unseen = narrativeCatalog.QiyuEvents
            .Where(q => !state.World.SeenQiyuEventIds.Contains(q.Id))
            .ToList();
        var pool = unseen.Count > 0 ? unseen : narrativeCatalog.QiyuEvents;
        var chosen = pool[rng.Next(pool.Count)];
        state.World.PendingQiyuEventId = chosen.Id;
        return chosen;
    }

    public bool CanExploreQiyuThisDecade(GameState state, out string? disabledReason)
    {
        if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
        {
            disabledReason = null;
            return true;
        }
        if (state.World.ExploredThisDecade)
        {
            disabledReason = "本旬已探訪過江湖，請推進至下旬後再行出發。";
            return false;
        }
        if (state.Clock.Phase == CampaignPhase.GameOver)
        {
            disabledReason = "本局已結束。";
            return false;
        }
        disabledReason = null;
        return true;
    }

    public QiyuEventDef? ExploreQiyuThisDecade(GameState state, NarrativeCatalog narrativeCatalog, Random rng)
    {
        if (narrativeCatalog.QiyuEvents.Count == 0) return null;
        if (!string.IsNullOrEmpty(state.World.PendingQiyuEventId))
        {
            return narrativeCatalog.GetQiyuEvent(state.World.PendingQiyuEventId);
        }
        if (state.World.ExploredThisDecade || state.Clock.Phase == CampaignPhase.GameOver)
            return null;

        var triggered = TryTriggerRandomQiyu(state, narrativeCatalog, rng, force: false);
        if (triggered is not null)
        {
            state.World.ExploredThisDecade = true;
        }
        return triggered;
    }

    public bool CanSelectQiyuChoice(GameState state, QiyuChoiceDef choice, out string? failReason)
    {
        var req = choice.Requirement;
        var res = state.Sect.Resources;

        var neededSilver = Math.Max(req.MinSilver, choice.Outcome.SilverDelta < 0 ? -choice.Outcome.SilverDelta : 0);
        if (neededSilver > 0 && res.Silver < neededSilver)
        {
            failReason = $"銀兩不足（需 {neededSilver}，目前 {res.Silver}）";
            return false;
        }

        var neededHerb = Math.Max(req.MinHerb, choice.Outcome.HerbDelta < 0 ? -choice.Outcome.HerbDelta : 0);
        if (neededHerb > 0 && res.Herb < neededHerb)
        {
            failReason = $"藥材不足（需 {neededHerb}，目前 {res.Herb}）";
            return false;
        }

        var neededOre = Math.Max(req.MinOre, choice.Outcome.OreDelta < 0 ? -choice.Outcome.OreDelta : 0);
        if (neededOre > 0 && res.Ore < neededOre)
        {
            failReason = $"礦材不足（需 {neededOre}，目前 {res.Ore}）";
            return false;
        }

        if (req.MinReputation > 0 && res.Reputation < req.MinReputation)
        {
            failReason = $"聲望不足（需 {req.MinReputation}，目前 {res.Reputation}）";
            return false;
        }

        if (!string.IsNullOrEmpty(req.RequiredTraitId))
        {
            var hasTrait = state.Disciples.Any(d => d.InjuryStatus != InjuryStatus.Dead && d.TraitIds.Contains(req.RequiredTraitId));
            if (!hasTrait)
            {
                var traitName = progCatalog.GetTrait(req.RequiredTraitId).Name;
                failReason = $"門下無【{traitName}】特質弟子";
                return false;
            }
        }

        failReason = null;
        return true;
    }

    public CampaignActionResult ResolveQiyuChoice(
        GameState state,
        NarrativeCatalog narrativeCatalog,
        string eventId,
        int choiceIndex)
    {
        var ev = narrativeCatalog.QiyuEvents.FirstOrDefault(q => q.Id == eventId);
        if (ev is null) return CampaignActionResult.Fail("找不到指定奇遇事件。");
        if (choiceIndex < 0 || choiceIndex >= ev.Choices.Count) return CampaignActionResult.Fail("無效的奇遇選項。");

        var choice = ev.Choices[choiceIndex];
        if (!CanSelectQiyuChoice(state, choice, out var failReason))
            return CampaignActionResult.Fail(failReason ?? "不符合選項條件。");

        var o = choice.Outcome;
        var r = state.Sect.Resources;
        r.Silver = Math.Max(0, r.Silver + o.SilverDelta);
        r.Ore = Math.Max(0, r.Ore + o.OreDelta);
        r.Herb = Math.Max(0, r.Herb + o.HerbDelta);
        r.ManualScroll = Math.Max(0, r.ManualScroll + o.ManualScrollDelta);
        r.BreakthroughPills = Math.Max(0, r.BreakthroughPills + o.PillDelta);
        r.Reputation = Math.Max(0, r.Reputation + o.ReputationDelta);

        if (o.AllRealmExpDelta != 0)
        {
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            {
                d.RealmExp = Math.Max(0, d.RealmExp + o.AllRealmExpDelta);
            }
        }

        if (o.HealAllDecades > 0)
        {
            foreach (var d in state.Disciples.Where(x => x.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury))
            {
                d.InjuryDecadesLeft = Math.Max(0, d.InjuryDecadesLeft - o.HealAllDecades);
                if (d.InjuryDecadesLeft == 0) d.InjuryStatus = InjuryStatus.Healthy;
            }
        }

        if (!string.IsNullOrEmpty(o.GrantEquipmentDefId))
        {
            state.Sect.InventoryItems.Add(new EquipmentItemState
            {
                InstanceId = $"item_{state.World.NextIdCounter++}_{o.GrantEquipmentDefId}",
                EquipmentDefId = o.GrantEquipmentDefId
            });
        }

        if (!string.IsNullOrEmpty(o.TargetFactionId) && o.RelationDelta != 0)
        {
            var fac = state.World.Factions.FirstOrDefault(f => f.Id == o.TargetFactionId);
            if (fac is not null) fac.Relation = Math.Clamp(fac.Relation + o.RelationDelta, -100, 100);
        }

        state.World.PendingQiyuEventId = null;
        if (!state.World.SeenQiyuEventIds.Contains(eventId))
        {
            state.World.SeenQiyuEventIds.Add(eventId);
        }

        UpdateSectTier(state);
        CheckCrisisTrigger(state);
        var logMsg = $"【奇遇 · {ev.Title}】{o.ResultText}";
        AddChronicle(state, logMsg);
        return CampaignActionResult.Ok(o.ResultText, logMsg);
    }

    public void RestoreCustomSkillsToCatalog(GameState state)
    {
        foreach (var custom in state.Sect.CustomActiveSkills)
        {
            if (!battleCatalog.ActiveSkills.Any(x => x.Id == custom.Id))
            {
                battleCatalog.ActiveSkills.Add(custom);
            }
        }
        battleCatalog.RebuildIndexes();
    }

    public int GetMaxCoreDisciples(GameState state)
    {
        var lv = state.Sect.Halls.GetValueOrDefault("MainHall")?.Level ?? 1;
        return 5 + Math.Max(0, lv - 1) * 2 + EvaluateMountainBonuses(state).ExtraMaxDisciples;
    }

    public CampaignActionResult UpgradeHall(GameState state, string hallId)
    {
        if (!state.Sect.Halls.TryGetValue(hallId, out var hall))
            return CampaignActionResult.Fail("找不到指定堂口。");

        if (_constructionCatalog is not null && state.Sect.MountainGrid.Tiles.Count > 0)
        {
            var tile = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.BuildingDefId == hallId);
            if (tile is null)
                return CampaignActionResult.Fail($"請先至「山門建設」選地建造【{worldCatalog.GetHall(hallId).Name}】！");
            return UpgradeTileBuilding(state, tile.X, tile.Y);
        }

        var def = worldCatalog.GetHall(hallId);
        if (hall.Level >= def.MaxLevel)
            return CampaignActionResult.Fail($"【{def.Name}】已達最高等級（Lv.{def.MaxLevel}）。");

        var silverCost = def.UpgradeSilverCosts[hall.Level];
        var oreCost = def.UpgradeOreCosts[hall.Level];
        if (state.Sect.Resources.Silver < silverCost || state.Sect.Resources.Ore < oreCost)
            return CampaignActionResult.Fail($"資源不足（需銀兩 {silverCost}、礦材 {oreCost}）。");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.Ore -= oreCost;
        hall.Level++;
        var msg = $"【{def.Name}】升至 Lv.{hall.Level}！（消耗 {silverCost} 銀兩、{oreCost} 礦材）";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public string GetBuildingUpgradeEffectPreview(string buildingDefId, int currentLevel, int nextLevel)
    {
        var cur = Math.Max(0, currentLevel - 1);
        var nxt = Math.Max(0, nextLevel - 1);

        switch (buildingDefId)
        {
            case "MainHall":
                return $"核心弟子編制 {5 + cur * 2}→{5 + nxt * 2}";
            case "TrainingHall":
                return $"基礎修為/演練 {55 + cur * 28}→{55 + nxt * 28}/旬";
            case "LibraryHall":
                return $"演練熟練加成 +{(int)Math.Round(cur * 15.0)}%→+{(int)Math.Round(nxt * 15.0)}%";
            case "CommerceHall":
                return $"基礎產銀 {75 + cur * 45}→{75 + nxt * 45}/旬";
            case "WorkshopHall":
            {
                var text = $"基礎產礦 {5 + cur * 3}→{5 + nxt * 3}/旬";
                if (currentLevel < 2 && nextLevel >= 2)
                    text += "、解鎖雙詞條與傳世神兵鍛造";
                return text;
            }
            case "InfirmaryHall":
            {
                var text = $"基礎產藥 {5 + cur * 3}→{5 + nxt * 3}/旬";
                if (currentLevel < 2 && nextLevel >= 2)
                    text += "、全門療傷速度 +1旬/旬";
                return text;
            }
        }

        var def = _constructionCatalog?.Buildings.FirstOrDefault(b => b.Id == buildingDefId);
        if (def is not null)
        {
            var parts = new List<string>();
            if (def.SilverPerDecade != 0)
                parts.Add($"產銀 {def.SilverPerDecade * currentLevel}→{def.SilverPerDecade * nextLevel}/旬");
            if (def.OrePerDecade != 0)
                parts.Add($"產礦 {def.OrePerDecade * currentLevel}→{def.OrePerDecade * nextLevel}/旬");
            if (def.HerbPerDecade != 0)
                parts.Add($"產藥 {def.HerbPerDecade * currentLevel}→{def.HerbPerDecade * nextLevel}/旬");
            if (def.ExtraMaxDisciples != 0)
                parts.Add($"弟子編制 +{def.ExtraMaxDisciples * currentLevel}→+{def.ExtraMaxDisciples * nextLevel}");
            if (def.RealmExpBonusRate != 0)
                parts.Add($"修為加成 +{(int)Math.Round(def.RealmExpBonusRate * currentLevel * 100)}%→+{(int)Math.Round(def.RealmExpBonusRate * nextLevel * 100)}%");
            if (def.SkillExpBonusRate != 0)
                parts.Add($"熟練加成 +{(int)Math.Round(def.SkillExpBonusRate * currentLevel * 100)}%→+{(int)Math.Round(def.SkillExpBonusRate * nextLevel * 100)}%");
            if (parts.Count > 0)
                return string.Join("、", parts);
        }

        return $"等級 Lv.{currentLevel}→Lv.{nextLevel}";
    }

    public CampaignActionResult AssignHallHead(GameState state, string hallId, string? discipleId)
    {
        if (!state.Sect.Halls.TryGetValue(hallId, out var hall))
            return CampaignActionResult.Fail("找不到指定堂口。");

        if (discipleId is not null)
        {
            if (hall.Level <= 0)
                return CampaignActionResult.Fail($"請先於「山門建設」建造【{worldCatalog.GetHall(hallId).Name}】，再指派堂主。");

            var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
            if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
                return CampaignActionResult.Fail("無法指派不存在或已陣亡的弟子。");

            // Clear any previous occupant of this hall
            foreach (var d in state.Disciples.Where(d => d.AssignedHallId == hallId && d.Id != discipleId))
                d.AssignedHallId = null;

            // Remove from any previous hall head slot
            foreach (var h in state.Sect.Halls.Values)
            {
                if (h.HeadDiscipleId == discipleId) h.HeadDiscipleId = null;
            }
            disc.AssignedHallId = hallId;
            hall.HeadDiscipleId = discipleId;
            var msg = $"任命【{disc.Name}】為【{worldCatalog.GetHall(hallId).Name}】堂主。";
            AddChronicle(state, msg);
            return CampaignActionResult.Ok(msg, msg);
        }

        if (hall.HeadDiscipleId is not null)
        {
            var prev = state.Disciples.FirstOrDefault(d => d.Id == hall.HeadDiscipleId);
            if (prev is not null && prev.AssignedHallId == hallId)
                prev.AssignedHallId = null;
        }
        foreach (var d in state.Disciples.Where(d => d.AssignedHallId == hallId))
            d.AssignedHallId = null;
        hall.HeadDiscipleId = null;
        return CampaignActionResult.Ok($"已撤下【{worldCatalog.GetHall(hallId).Name}】堂主。");
    }

    public string GetHallHeadCandidateLabel(string hallId, DiscipleState disc)
    {
        var hallDef = worldCatalog.GetHall(hallId);
        var traitBonus = GetMatchingHallHeadTraitBonus(hallId, disc);
        var pct = (int)Math.Round((0.10 + traitBonus) * 100);
        if (traitBonus > 0 && !string.IsNullOrEmpty(hallDef.PreferredTraitId))
        {
            var tName = progCatalog.GetTrait(hallDef.PreferredTraitId).Name;
            return $"{disc.Name} ★{tName} (+{pct}%)";
        }
        return $"{disc.Name} (+{pct}%)";
    }

    public CampaignActionResult AutoAssignHallHeads(GameState state)
    {
        var builtHalls = state.Sect.Halls.Values.Where(h => h.Level > 0).ToList();
        if (builtHalls.Count == 0)
            return CampaignActionResult.Fail("目前尚無已建造的核心堂口。");

        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        if (alive.Count == 0)
            return CampaignActionResult.Fail("目前無在世弟子可供指派。");

        var previous = builtHalls.ToDictionary(h => h.HallId, h => h.HeadDiscipleId);
        var builtIds = builtHalls.Select(h => h.HallId).ToHashSet();

        string[] phaseAOrder = ["CommerceHall", "WorkshopHall", "InfirmaryHall", "LibraryHall", "TrainingHall", "MainHall"];
        string[] phaseBOrder = ["CommerceHall", "TrainingHall", "LibraryHall", "WorkshopHall", "InfirmaryHall", "MainHall"];

        var orderedPhaseA = phaseAOrder.Where(builtIds.Contains)
            .Concat(builtHalls.Select(h => h.HallId).Where(id => !phaseAOrder.Contains(id)))
            .ToList();
        var orderedPhaseB = phaseBOrder.Where(builtIds.Contains)
            .Concat(builtHalls.Select(h => h.HallId).Where(id => !phaseBOrder.Contains(id)))
            .ToList();

        var assignments = new Dictionary<string, string>();
        var usedDisciples = new HashSet<string>();
        var matchedCount = 0;

        // Phase A: assign specialists whose PreferredTraitId matches each built hall
        foreach (var hallId in orderedPhaseA)
        {
            var best = alive
                .Select((d, idx) => (Disc: d, Index: idx, Bonus: GetMatchingHallHeadTraitBonus(hallId, d)))
                .Where(x => !usedDisciples.Contains(x.Disc.Id) && x.Bonus > 0)
                .OrderByDescending(x => x.Bonus)
                .ThenBy(x => x.Index)
                .FirstOrDefault();
            if (best.Disc is not null)
            {
                assignments[hallId] = best.Disc.Id;
                usedDisciples.Add(best.Disc.Id);
                matchedCount++;
            }
        }

        // Phase B: fill remaining built halls with unassigned alive disciples
        foreach (var hallId in orderedPhaseB)
        {
            if (assignments.ContainsKey(hallId)) continue;
            var fallback = alive.FirstOrDefault(d => !usedDisciples.Contains(d.Id));
            if (fallback is null) break;
            assignments[hallId] = fallback.Id;
            usedDisciples.Add(fallback.Id);
        }

        // Synchronize hall.HeadDiscipleId and disc.AssignedHallId strictly for built halls
        foreach (var hall in builtHalls)
        {
            hall.HeadDiscipleId = assignments.GetValueOrDefault(hall.HallId);
        }
        foreach (var disc in state.Disciples)
        {
            if (disc.AssignedHallId is not null && builtIds.Contains(disc.AssignedHallId))
                disc.AssignedHallId = null;
        }
        foreach (var (hallId, discId) in assignments)
        {
            var disc = state.Disciples.FirstOrDefault(d => d.Id == discId);
            if (disc is not null) disc.AssignedHallId = hallId;
        }

        var changed = builtHalls.Any(h => previous[h.HallId] != h.HeadDiscipleId);
        var msg = $"已一鍵指派堂主：{assignments.Count} 座堂口（其中 {matchedCount} 位特質契合）";
        if (changed)
            AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult SetDiscipleSchedule(GameState state, string discipleId, DiscipleActivity activity, string? skillId = null)
    {
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        disc.ScheduledActivity = activity;
        disc.ScheduledSkillId = activity == DiscipleActivity.TrainSkill
            ? (skillId is not null && disc.LearnedSkills.ContainsKey(skillId) ? skillId : disc.Loadout.ActiveSkillId)
            : null;
        return CampaignActionResult.Ok($"已設定 {disc.Name} 本旬排程為 {GetActivityDisplayName(activity)}。");
    }

    public CampaignActionResult CoachDiscipleRealm(GameState state, string discipleId)
    {
        const int silverCost = 60;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
            return CampaignActionResult.Fail("找不到指定在世弟子。");
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（掌門指點需 {silverCost} 銀兩）。");

        state.Sect.Resources.Silver -= silverCost;
        var res = progService.CultivateRealm(state, discipleId, 55);
        return res.Success
            ? CampaignActionResult.Ok($"消耗 {silverCost} 銀兩：{res.Message}", res.Message)
            : CampaignActionResult.Fail(res.Message);
    }

    public CampaignActionResult CoachDiscipleSkill(GameState state, string discipleId, string skillId)
    {
        const int silverCost = 45;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null || disc.InjuryStatus == InjuryStatus.Dead)
            return CampaignActionResult.Fail("找不到指定在世弟子。");
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（演武陪練需 {silverCost} 銀兩）。");

        state.Sect.Resources.Silver -= silverCost;
        var res = progService.TrainSkill(state, discipleId, skillId, 65);
        return res.Success
            ? CampaignActionResult.Ok($"消耗 {silverCost} 銀兩：{res.Message}", res.Message)
            : CampaignActionResult.Fail(res.Message);
    }

    public CampaignActionResult HireRecruit(GameState state, string candidateId)
    {
        var candidate = state.World.RecruitCandidates.FirstOrDefault(c => c.CandidateId == candidateId);
        if (candidate is null) return CampaignActionResult.Fail("找不到該招募候選弟子。");

        var aliveCount = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead);
        var maxCount = GetMaxCoreDisciples(state);
        if (aliveCount >= maxCount)
            return CampaignActionResult.Fail($"核心弟子編制已滿（{aliveCount}/{maxCount}），請先升級議事殿。");

        if (state.Sect.Resources.Silver < candidate.HireCost)
            return CampaignActionResult.Fail($"銀兩不足（需 {candidate.HireCost}）。");

        state.Sect.Resources.Silver -= candidate.HireCost;
        state.World.RecruitCandidates.Remove(candidate);

        var id = $"ply_rec_{state.World.NextIdCounter++}";
        var disc = new DiscipleState
        {
            Id = id,
            Name = candidate.Name,
            Title = candidate.Title,
            RealmId = "realm_1",
            RealmExp = 0,
            Potential = candidate.Potential,
            MaxHp = candidate.MaxHp,
            Atk = candidate.Atk,
            Def = candidate.Def,
            Speed = candidate.Speed,
            MaxGuard = candidate.MaxGuard,
            MaxQi = 100,
            InjuryStatus = InjuryStatus.Healthy,
            TraitIds = [.. candidate.TraitIds],
            Loadout = new DiscipleLoadout
            {
                Role = candidate.Role,
                ActiveSkillId = candidate.ActiveSkillId,
                InternalArtId = candidate.InternalArtId,
                PassiveRuleId = candidate.PassiveRuleId
            }
        };
        disc.LearnedSkills[candidate.ActiveSkillId] = new SkillMasteryState { SkillId = candidate.ActiveSkillId, Level = 1 };
        disc.LearnedSkills[candidate.InternalArtId] = new SkillMasteryState { SkillId = candidate.InternalArtId, Level = 1 };
        disc.LearnedSkills[candidate.PassiveRuleId] = new SkillMasteryState { SkillId = candidate.PassiveRuleId, Level = 1 };
        state.Disciples.Add(disc);

        var msg = $"招募新核心弟子【{disc.Name}】（潛質 {disc.Potential:F2}，花費 {candidate.HireCost} 銀兩）！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public static (int SilverCost, int OreCost) GetEquipmentCraftCost(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => (90, 6),
        ItemRarity.Fine => (160, 12),
        ItemRarity.Legendary => (420, 28),
        _ => (260, 18)
    };

    public CampaignActionResult CraftEquipment(GameState state, string equipDefId, int? seedOverride = null)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var def = progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == equipDefId);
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

        if (_equipmentExpansion is not null && _equipmentExpansion.Affixes.Count > 0)
        {
            var rng = seedOverride.HasValue
                ? new Random(seedOverride.Value)
                : DeterministicSeed.CreateRng(state.CampaignSeed, "craft", state.World.NextIdCounter);
            var workLv = state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 1;
            var hasArtisan = HallHeadHasCraftDoubleAffixBonus(state, "WorkshopHall");
            var doubleAffixChance = 40 + GetActiveTalentModifiers(state).ExtraAffixChancePercent;
            var affixCount = (workLv >= 2 || hasArtisan || rng.Next(100) < doubleAffixChance) ? 2 : 1;
            if (affixCount >= 2 && instance.RolledRarity < ItemRarity.Rare) instance.RolledRarity = ItemRarity.Rare;

            var rolled = _equipmentExpansion.Affixes.OrderBy(_ => rng.Next()).Take(affixCount).ToList();
            instance.AffixIds.AddRange(rolled.Select(a => a.Id));
            instance.CustomName = $"{string.Join("·", rolled.Select(a => a.Prefix))} {def.Name}";
        }

        state.Sect.InventoryItems.Add(instance);
        var displayName = progService.GetItemDisplayName(instance);
        var msg = $"工坊成功打造【{displayName}】（已收入倉庫）！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult EnhanceEquipment(GameState state, string itemInstanceId)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var item = state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == itemInstanceId);
        if (item is null) return CampaignActionResult.Fail("倉庫中找不到該裝備（請先卸下再強化）。");
        if (item.EnhanceLevel >= 5) return CampaignActionResult.Fail("裝備已達最高強化等級（+5）。");

        const int oreCost = 6;
        const int silverCost = 90;
        if (state.Sect.Resources.Ore < oreCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"強化資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Ore -= oreCost;
        state.Sect.Resources.Silver -= silverCost;
        item.EnhanceLevel++;
        var msg = $"工坊強化成功：【{progService.GetItemDisplayName(item)}】！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult ReforgeEquipmentAffixes(GameState state, string itemInstanceId, int? seedOverride = null)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        if (_equipmentExpansion is null) return CampaignActionResult.Fail("未載入詞條擴充目錄。");
        var item = state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == itemInstanceId);
        if (item is null) return CampaignActionResult.Fail("倉庫中找不到該裝備（請先卸下再洗煉）。");

        const int oreCost = 8;
        const int silverCost = 110;
        if (state.Sect.Resources.Ore < oreCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"洗煉資源不足（需 {silverCost} 銀兩、{oreCost} 礦材）。");

        state.Sect.Resources.Ore -= oreCost;
        state.Sect.Resources.Silver -= silverCost;
        var def = progCatalog.GetEquipment(item.EquipmentDefId);
        var rng = seedOverride.HasValue
            ? new Random(seedOverride.Value)
            : DeterministicSeed.CreateRng(state.CampaignSeed, "reforge", state.World.NextIdCounter++);
        var count = Math.Max(1, item.AffixIds.Count);
        var rolled = _equipmentExpansion.Affixes.OrderBy(_ => rng.Next()).Take(count).ToList();
        item.AffixIds = rolled.Select(a => a.Id).ToList();
        item.CustomName = $"{string.Join("·", rolled.Select(a => a.Prefix))} {def.Name}";
        if (count >= 1 && (item.RolledRarity is null || progService.GetItemRarity(item) == ItemRarity.Common))
        {
            item.RolledRarity = count >= 2 ? ItemRarity.Rare : ItemRarity.Fine;
        }

        var msg = $"工坊洗煉完成：【{progService.GetItemDisplayName(item)}】！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult ForgeLegendaryEquipment(GameState state, string legendaryDefId)
    {
        if (_equipmentExpansion is null) return CampaignActionResult.Fail("未載入傳世神兵目錄。");
        var def = _equipmentExpansion.LegendaryEquipment.FirstOrDefault(l => l.Id == legendaryDefId);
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
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult RefineBreakthroughPill(GameState state)
    {
        if ((state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【工坊丹房】！");
        var herbCost = GetRefinePillHerbCost(state);
        const int silverCost = 80;
        if (state.Sect.Resources.Herb < herbCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"煉丹資源不足（需 {herbCost} 藥材、{silverCost} 銀兩）。");

        state.Sect.Resources.Herb -= herbCost;
        state.Sect.Resources.Silver -= silverCost;
        state.Sect.Resources.BreakthroughPills++;
        var msg = "丹房成功煉製【破境丹 ×1】！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult UnlockManualFromScrolls(GameState state)
    {
        var libLv = state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0;
        if (libLv < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        const int scrollCost = 2;
        if (state.Sect.Resources.ManualScroll < scrollCost)
            return CampaignActionResult.Fail($"殘卷不足（需 {scrollCost} 份）。");

        var lockedPool = battleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(battleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(battleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Where(x => !state.Sect.UnlockedManualIds.Contains(x.Id))
            .ToList();

        if (lockedPool.Count == 0)
            return CampaignActionResult.Fail("藏經閣已收錄現有全部秘籍！");

        var canUnlockMaster = libLv >= 2 || state.Sect.Tier >= SectTier.SecondRate;
        var chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Basic);
        if (string.IsNullOrEmpty(chosen.Id))
        {
            chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Advanced);
        }
        if (string.IsNullOrEmpty(chosen.Id))
        {
            if (!canUnlockMaster)
                return CampaignActionResult.Fail("需將【藏經閣】升至 Lv.2 或晉升【二流門派】後方可復原鎮派絕學。");
            chosen = lockedPool.FirstOrDefault(x => x.Tier == MartialTier.Master);
        }

        if (string.IsNullOrEmpty(chosen.Id))
            return CampaignActionResult.Fail("藏經閣已收錄現有全部秘籍！");

        state.Sect.Resources.ManualScroll -= scrollCost;
        state.Sect.UnlockedManualIds.Add(chosen.Id);
        progService.TryGetSkillInfo(chosen.Id, out var name, out _);
        var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(chosen.Tier);
        var msg = $"藏經閣研讀殘卷，成功復原[{tierLabel}]秘籍【{name}】！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult TreatInjuryWithHerbs(GameState state, string discipleId)
    {
        if ((state.Sect.Halls.GetValueOrDefault("InfirmaryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【醫館】！");
        const int herbCost = 8;
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        if (disc.InjuryStatus is InjuryStatus.Healthy or InjuryStatus.Dead)
            return CampaignActionResult.Fail("該弟子無需急診療傷。");
        if (state.Sect.Resources.Herb < herbCost)
            return CampaignActionResult.Fail($"藥材不足（需 {herbCost} 藥材）。");

        state.Sect.Resources.Herb -= herbCost;
        disc.InjuryDecadesLeft = Math.Max(0, disc.InjuryDecadesLeft - 1);
        if (disc.InjuryDecadesLeft <= 0)
        {
            disc.InjuryStatus = InjuryStatus.Healthy;
            var msg = $"醫館消耗 {herbCost} 藥材，【{disc.Name}】傷勢痊癒！";
            AddChronicle(state, msg);
            return CampaignActionResult.Ok(msg, msg);
        }

        var msg2 = $"醫館消耗 {herbCost} 藥材，【{disc.Name}】傷勢減緩（餘 {disc.InjuryDecadesLeft} 旬）。";
        return CampaignActionResult.Ok(msg2, msg2);
    }

    public string PreviewCustomSkillFusion(
        GameState state,
        string discipleId,
        string primaryActiveSkillId,
        string secondarySkillId)
    {
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return "請先選擇弟子。";

        var baseActive = battleCatalog.ActiveSkills.FirstOrDefault(s => s.Id == primaryActiveSkillId);
        if (baseActive is null) return "主武學必須為已習得外功。";

        var pLv = disc.LearnedSkills.GetValueOrDefault(primaryActiveSkillId)?.Level ?? 0;
        var sLv = disc.LearnedSkills.GetValueOrDefault(secondarySkillId)?.Level ?? 0;
        if (primaryActiveSkillId == secondarySkillId) return "主外功與輔武學不可相同。";
        if (pLv < 5 || sLv < 3)
            return $"尚未達標：需主外功 Lv.5、輔武學 Lv.3（目前主 Lv.{pLv} / 輔 Lv.{sLv}）";

        var secTags = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? battleCatalog.InternalArts.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? [];
        var inheritHint = secTags.Contains(CombatTag.Poison) ? "附加劇毒"
            : secTags.Contains(CombatTag.Bleed) ? "附加流血"
            : secTags.Contains(CombatTag.Stun) ? "點穴0.8s"
            : secTags.Contains(CombatTag.InternalInjury) ? "附加內傷"
            : secTags.Contains(CombatTag.Shield) ? "護盾+65"
            : "雙標籤共鳴";

        var dmg = Math.Round(baseActive.DamageMultiplier * 1.22, 2);
        var qi = Math.Max(35, baseActive.QiCost - 4);
        var cd = Math.Max(1.6, baseActive.CooldownSeconds - 0.3);
        return $"✓ 可自創：威力 ×{dmg:F2} / 耗氣 {qi} / CD {cd:F1}s / 繼承【{inheritHint}】";
    }

    public CampaignActionResult FuseCustomSkill(
        GameState state,
        string discipleId,
        string primaryActiveSkillId,
        string secondarySkillId,
        string customName)
    {
        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        var disc = state.Disciples.FirstOrDefault(d => d.Id == discipleId);
        if (disc is null) return CampaignActionResult.Fail("找不到指定弟子。");
        if (!disc.LearnedSkills.TryGetValue(primaryActiveSkillId, out var primaryMastery) || primaryMastery.Level < 5)
            return CampaignActionResult.Fail("主外功必須先修至第 5 層（登峰造極）才可融會自創。");
        if (!disc.LearnedSkills.TryGetValue(secondarySkillId, out var secMastery) || secMastery.Level < 3)
            return CampaignActionResult.Fail("輔武學至少需達第 3 層（小成）。");
        if (primaryActiveSkillId == secondarySkillId)
            return CampaignActionResult.Fail("主外功與輔武學不可相同。");

        const int scrollCost = 2;
        const int silverCost = 250;
        if (state.Sect.Resources.ManualScroll < scrollCost || state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"自創資源不足（需 {scrollCost} 殘卷、{silverCost} 銀兩）。");

        var baseActive = battleCatalog.ActiveSkills.FirstOrDefault(s => s.Id == primaryActiveSkillId);
        if (baseActive is null) return CampaignActionResult.Fail("主武學必須為外功。");

        state.Sect.Resources.ManualScroll -= scrollCost;
        state.Sect.Resources.Silver -= silverCost;

        var customId = $"custom_{state.World.NextIdCounter++}";
        var finalName = string.IsNullOrWhiteSpace(customName) ? $"{disc.Name}·自創{baseActive.Name}" : customName.Trim();

        // Inherit tags & secondary mechanic effect from secondary skill (true fusion!)
        var mergedTags = new List<CombatTag>(baseActive.Tags);
        var mergedEffects = new List<EffectDef>(baseActive.Effects);
        var secTags = battleCatalog.ActiveSkills.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? battleCatalog.InternalArts.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? battleCatalog.PassiveRules.FirstOrDefault(x => x.Id == secondarySkillId)?.Tags
                      ?? [];
        foreach (var t in secTags)
        {
            if (!mergedTags.Contains(t)) mergedTags.Add(t);
        }
        if (secTags.Contains(CombatTag.Poison)) mergedEffects.Add(new EffectDef(EffectType.ApplyPoison, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Bleed)) mergedEffects.Add(new EffectDef(EffectType.ApplyBleed, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Stun)) mergedEffects.Add(new EffectDef(EffectType.ApplyStun, 0.8, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.InternalInjury)) mergedEffects.Add(new EffectDef(EffectType.ApplyInternalInjury, 1, 0, TargetRule.Attacker));
        else if (secTags.Contains(CombatTag.Shield)) mergedEffects.Add(new EffectDef(EffectType.GrantShield, 65, 0, TargetRule.Self));

        var newSkill = new ActiveSkillDef
        {
            Id = customId,
            Name = finalName,
            Description = $"由【{disc.Name}】以《{baseActive.Name}》為本融會自創之絕學（繼承副武學特性）。",
            Tier = MartialTier.Master,
            Tags = mergedTags,
            QiCost = Math.Max(35, baseActive.QiCost - 4),
            CooldownSeconds = Math.Max(1.6, baseActive.CooldownSeconds - 0.3),
            TargetRule = baseActive.TargetRule,
            DamageMultiplier = Math.Round(baseActive.DamageMultiplier * 1.22, 2),
            GuardDamage = Math.Round(baseActive.GuardDamage * 1.18, 1),
            BonusDamageWhenGuardBroken = baseActive.BonusDamageWhenGuardBroken,
            IsAoE = baseActive.IsAoE,
            Effects = mergedEffects
        };

        state.Sect.CustomActiveSkills.Add(newSkill);
        state.Sect.UnlockedManualIds.Add(customId);
        battleCatalog.ActiveSkills.Add(newSkill);
        battleCatalog.RebuildIndexes();
        disc.LearnedSkills[customId] = new SkillMasteryState { SkillId = customId, Level = 3, Exp = 0 };
        disc.Loadout.ActiveSkillId = customId;

        var msg = $"【{disc.Name}】融會貫通，自創宗門絕學《{finalName}》（直接小成第 3 層）！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public bool CanGiftFaction(GameState state, string factionId, out string? disabledReason)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null)
        {
            disabledReason = "找不到指定門派。";
            return false;
        }
        if (fac.Id == CrimsonAllianceFactionId)
        {
            disabledReason = "【赤血教總壇】乃武林公敵，不接受贈禮交好！";
            return false;
        }
        if (fac.Defeated)
        {
            disabledReason = $"【{fac.Name}】已遭重創，無需再行贈禮。";
            return false;
        }
        const int silverCost = 120;
        if (state.Sect.Resources.Silver < silverCost)
        {
            disabledReason = $"銀兩不足（贈禮需 {silverCost} 銀兩，目前 {state.Sect.Resources.Silver}）。";
            return false;
        }
        disabledReason = null;
        return true;
    }

    public CampaignActionResult GiftFaction(GameState state, string factionId)
    {
        if (!CanGiftFaction(state, factionId, out var disabledReason))
            return CampaignActionResult.Fail(disabledReason ?? "無法贈禮。");

        var fac = state.World.Factions.First(f => f.Id == factionId);
        const int silverCost = 120;
        state.Sect.Resources.Silver -= silverCost;
        var relDelta = 18 + GetActiveTalentModifiers(state).GiftRelationBonus;
        fac.Relation = Math.Clamp(fac.Relation + relDelta, -100, 100);
        var msg = $"贈禮【{fac.Name}】（-{silverCost} 銀兩），關係提升至 {fac.Relation}。";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public string GetFormationDisplayName(string formationId) =>
        battleCatalog.Formations.FirstOrDefault(f => f.Id == formationId)?.Name ?? formationId;

    public string[] GetFactionManualPool(string factionId)
    {
        var fac = worldCatalog.Factions.FirstOrDefault(f => f.Id == factionId);
        return fac is not null ? fac.SignatureManualIds.ToArray() : [];
    }

    public static string FormatMissionRewardSummary(MissionRewardSpec reward)
    {
        var parts = new List<string>(6);
        if (reward.Silver != 0) parts.Add($"{reward.Silver}銀");
        if (reward.Ore != 0) parts.Add($"{reward.Ore}礦");
        if (reward.Herb != 0) parts.Add($"{reward.Herb}藥");
        if (reward.ManualScroll != 0) parts.Add($"{reward.ManualScroll}殘卷");
        if (reward.Pills != 0) parts.Add($"{reward.Pills}丹");
        if (reward.Reputation != 0) parts.Add($"{reward.Reputation}聲望");
        return parts.Count > 0 ? string.Join(" / ", parts) : "無額外資源";
    }

    public static FactionRelationTierInfo GetFactionRelationTier(int relation) =>
        relation switch
        {
            >= 60 => new FactionRelationTierInfo("盟友", "#68D391", "門派換藝享8折 80銀"),
            >= 30 => new FactionRelationTierInfo("親善", "#68D391", "可進行門派換藝"),
            >= 10 => new FactionRelationTierInfo("友善", "#7CC4FA", $"距換藝還差 {30 - relation}"),
            >= -19 => new FactionRelationTierInfo("冷淡", "#9AA6B8", "態度觀望中立"),
            >= -59 => new FactionRelationTierInfo("敵對", "#F5A623", "往來緊張"),
            _ => new FactionRelationTierInfo("死敵", "#E56B6F", "勢不兩立")
        };

    public static int GetFactionManualExchangeCost(int relation) =>
        relation >= 60 ? 80 : 100;

    public static IReadOnlyList<OriginBonusBadge> GetOriginBonusBadges(SectOriginDef origin)
    {
        var badges = new List<OriginBonusBadge>();
        static string Signed(int v) => v > 0 ? $"+{v}" : v.ToString();

        if (origin.SilverBonus != 0)
            badges.Add(new($"銀兩 {Signed(origin.SilverBonus)}", "gold"));
        if (origin.ReputationBonus != 0)
            badges.Add(new($"聲望 {Signed(origin.ReputationBonus)}", "gold"));
        if (origin.OreBonus != 0)
            badges.Add(new($"礦材 {Signed(origin.OreBonus)}", "cyan"));
        if (origin.HerbBonus != 0)
            badges.Add(new($"藥材 {Signed(origin.HerbBonus)}", "green"));
        if (origin.ManualScrollBonus != 0)
            badges.Add(new($"殘卷 {Signed(origin.ManualScrollBonus)}", "cyan"));
        if (origin.PillBonus != 0)
            badges.Add(new($"破境丹 {Signed(origin.PillBonus)}", "cyan"));
        if (origin.StartingLibraryLevel > 1)
            badges.Add(new($"藏經閣 Lv.{origin.StartingLibraryLevel}", "green"));
        if (origin.AllDisciplesRealmExpBonus != 0)
            badges.Add(new($"全門修為 {Signed(origin.AllDisciplesRealmExpBonus)}", "cyan"));
        if (origin.UnlockManualIds.Count > 0)
            badges.Add(new($"額外武學 ×{origin.UnlockManualIds.Count}", "cyan"));
        if (origin.GrantEquipmentDefIds.Count > 0)
            badges.Add(new($"贈神兵 ×{origin.GrantEquipmentDefIds.Count}", "purple"));
        if (origin.OrthodoxRelationDelta != 0)
            badges.Add(new($"正道好感 {Signed(origin.OrthodoxRelationDelta)}", origin.OrthodoxRelationDelta > 0 ? "green" : "red"));
        if (origin.EvilRelationDelta != 0)
            badges.Add(new($"邪派好感 {Signed(origin.EvilRelationDelta)}", origin.EvilRelationDelta > 0 ? "red" : "green"));

        return badges;
    }

    public DiplomacySummary GetDiplomacySummary(GameState state, int totalQiyuCount = 0)
    {
        var exchangeReady = state.World.Factions.Count(f => !f.Defeated && f.Relation >= 30);
        var hostile = state.World.Factions.Count(f => !f.Defeated && f.Relation <= -20);
        var defeated = state.World.Factions.Count(f => f.Defeated);
        var branchCount = state.World.Branches.Count;
        var totalSilver = state.World.Branches.Sum(b => b.MonthlySilver);
        var totalRep = state.World.Branches.Sum(b => b.MonthlyReputation);
        return new DiplomacySummary(
            ExchangeReadyCount: exchangeReady,
            HostileCount: hostile,
            DefeatedCount: defeated,
            BranchCount: branchCount,
            TotalBranchMonthlySilver: totalSilver,
            TotalBranchMonthlyRep: totalRep,
            SeenQiyuCount: state.World.SeenQiyuEventIds.Count,
            TotalQiyuCount: totalQiyuCount);
    }

    public string GetFactionMissionHint(GameState state, string factionId)
    {
        var activeOffer = state.World.MissionOffers.FirstOrDefault(m => m.FactionId == factionId && !m.Completed);
        if (activeOffer is not null)
            return $"目前有委託：{activeOffer.Title}";

        var lockedTpl = worldCatalog.MissionTemplates
            .Where(m => m.FactionId == factionId && m.MinReputation > state.Sect.Resources.Reputation)
            .OrderBy(m => m.MinReputation)
            .FirstOrDefault();
        if (lockedTpl is not null)
            return $"聲望達 {lockedTpl.MinReputation} 可解鎖委託《{lockedTpl.Title}》";

        return "目前無待辦委託（月初刷新）";
    }

    public string? GetNextUnownedMissionDropName(GameState state, MissionOfferState offer)
    {
        foreach (var manualId in offer.Reward.PossibleManualDropIds)
        {
            if (state.Sect.UnlockedManualIds.Contains(manualId)) continue;
            if (progService.TryGetSkillInfo(manualId, out var name, out _))
                return name;
        }
        return null;
    }

    public string? GetMissionDropPreviewText(GameState state, MissionOfferState offer)
    {
        var parts = new List<string>();
        if (offer.Reward.PossibleManualDropIds.Count > 0)
        {
            var nextUnownedId = offer.Reward.PossibleManualDropIds
                .FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
            if (nextUnownedId is not null && progService.TryGetSkillInfo(nextUnownedId, out var mName, out _))
            {
                progService.TryGetSkillTier(nextUnownedId, out var mTier);
                var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(mTier);
                parts.Add($"[{tierLabel}]《{mName}》");
            }
            else if (offer.Reward.PossibleManualDropIds.All(id => state.Sect.UnlockedManualIds.Contains(id)))
            {
                parts.Add("[已收錄→殘卷+1]");
            }
        }

        if (offer.Reward.PossibleEquipmentDropIds.Count > 0)
        {
            var eqDefs = offer.Reward.PossibleEquipmentDropIds
                .Select(id => progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == id))
                .Where(e => e is not null)
                .Cast<EquipmentDef>()
                .ToList();
            if (eqDefs.Count > 0)
            {
                var minRarity = eqDefs.Min(e => e.Rarity);
                var maxRarity = eqDefs.Max(e => e.Rarity);
                // Account for affix upgrade on Common/Fine/Rare drops
                if (_equipmentExpansion is not null && _equipmentExpansion.Affixes.Count > 0)
                {
                    if (offer.IsLethal || offer.RecommendedPower >= 5200)
                    {
                        if (maxRarity < ItemRarity.Rare) maxRarity = ItemRarity.Rare;
                        if (minRarity == ItemRarity.Common) minRarity = ItemRarity.Rare;
                    }
                    else
                    {
                        if (minRarity == ItemRarity.Common) minRarity = ItemRarity.Fine;
                        if (maxRarity < minRarity) maxRarity = minRarity;
                    }
                }
                var minLabel = DiscipleProgressionService.GetItemRarityDisplayName(minRarity);
                var maxLabel = DiscipleProgressionService.GetItemRarityDisplayName(maxRarity);
                var rarityRange = minRarity == maxRarity ? minLabel : $"{minLabel}～{maxLabel}";
                parts.Add($"裝備掉落（{rarityRange}）");
            }
        }

        return parts.Count > 0 ? $"可能繳獲：{string.Join(" / ", parts)}" : null;
    }

    public (int Basic, int Advanced, int Master) GetLockedManualCountsByTier(GameState state)
    {
        var locked = battleCatalog.ActiveSkills.Select(x => (x.Id, x.Tier))
            .Concat(battleCatalog.InternalArts.Select(x => (x.Id, x.Tier)))
            .Concat(battleCatalog.PassiveRules.Select(x => (x.Id, x.Tier)))
            .Where(x => !state.Sect.UnlockedManualIds.Contains(x.Id))
            .ToList();
        return (
            locked.Count(x => x.Tier == MartialTier.Basic),
            locked.Count(x => x.Tier == MartialTier.Advanced),
            locked.Count(x => x.Tier == MartialTier.Master));
    }

    public FactionManualExchangeStatus GetFactionManualExchangeStatus(GameState state, string factionId)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null)
            return new FactionManualExchangeStatus(0, 0, null, null, false, "找不到指定門派。", 100);

        var silverCost = GetFactionManualExchangeCost(state, fac.Relation);
        var pool = GetFactionManualPool(fac.Id);
        var unlockedCount = pool.Count(id => state.Sect.UnlockedManualIds.Contains(id));
        var totalCount = pool.Length;
        var nextManualId = pool.FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
        string? nextManualName = null;
        if (nextManualId is not null && progService.TryGetSkillInfo(nextManualId, out var resolvedName, out _))
            nextManualName = resolvedName;

        if (fac.Id == CrimsonAllianceFactionId)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, "【赤血教總壇】乃魔道魁首，不開放門派換藝。", silverCost);

        if (fac.Defeated)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"【{fac.Name}】已遭重創，無法再行換藝。", silverCost);

        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, "請先於「山門建設」建造【藏經閣】！", silverCost);

        if (fac.Relation < 30)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ 30 方可換藝）。", silverCost);

        if (nextManualId is null)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, null, null, false, $"【{fac.Name}】的招牌秘籍本門已悉數收錄！", silverCost);

        if (state.Sect.Resources.Silver < silverCost)
            return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, false, $"銀兩不足（門派換藝需 {silverCost} 銀兩，目前 {state.Sect.Resources.Silver}）。", silverCost);

        return new FactionManualExchangeStatus(unlockedCount, totalCount, nextManualId, nextManualName, true, null, silverCost);
    }

    public CampaignActionResult ExchangeManualWithFaction(GameState state, string factionId)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null) return CampaignActionResult.Fail("找不到指定門派。");
        if (fac.Id == CrimsonAllianceFactionId)
            return CampaignActionResult.Fail("【赤血教總壇】乃魔道魁首，不開放門派換藝。");
        if (fac.Defeated)
            return CampaignActionResult.Fail($"【{fac.Name}】已遭重創，無法再行換藝。");
        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) < 1)
            return CampaignActionResult.Fail("請先於「山門建設」建造【藏經閣】！");
        if (fac.Relation < 30)
            return CampaignActionResult.Fail($"與【{fac.Name}】關係不足（目前 {fac.Relation}，需 ≥ 30 方可換藝）。");

        var silverCost = GetFactionManualExchangeCost(state, fac.Relation);
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（門派換藝需 {silverCost} 銀兩）。");

        var pool = GetFactionManualPool(fac.Id);

        var manualId = pool.FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
        if (manualId is null)
            return CampaignActionResult.Fail($"【{fac.Name}】的招牌秘籍本門已悉數收錄！");

        state.Sect.Resources.Silver -= silverCost;
        state.Sect.UnlockedManualIds.Add(manualId);
        progService.TryGetSkillInfo(manualId, out var manualName, out _);
        var discountNote = silverCost < 100 ? "（盟友8折）" : "";
        var msg = $"與【{fac.Name}】交流換藝{discountNote}（-{silverCost} 銀兩），獲得招牌秘籍《{manualName}》並收錄藏經閣！";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult EstablishBranch(GameState state, string factionId)
    {
        var fac = state.World.Factions.FirstOrDefault(f => f.Id == factionId);
        if (fac is null) return CampaignActionResult.Fail("找不到指定門派。");
        if (factionId == CrimsonAllianceFactionId && state.World.Crisis is not { Resolved: true, Victory: true })
            return CampaignActionResult.Fail("赤血教總壇尚在蓄謀大劫，未平定前無法設立分舵。");
        if (state.World.Branches.Any(b => b.FactionId == factionId))
            return CampaignActionResult.Fail($"已在【{fac.Name}】地界設有分舵。");
        if (state.Sect.Tier < SectTier.SecondRate && !fac.Defeated)
            return CampaignActionResult.Fail("需達【二流門派】或先擊破該派，方可設立分舵。");

        const int silverCost = 300;
        if (state.Sect.Resources.Silver < silverCost)
            return CampaignActionResult.Fail($"銀兩不足（需 {silverCost}）。");

        state.Sect.Resources.Silver -= silverCost;
        var branch = new BranchState
        {
            BranchId = $"br_{state.World.NextIdCounter++}",
            Name = $"{fac.Name}·分舵",
            FactionId = factionId,
            MonthlySilver = 95,
            MonthlyReputation = 8
        };
        state.World.Branches.Add(branch);
        var msg = $"設立【{branch.Name}】！往後每月自動進貢 +{branch.MonthlySilver} 銀兩、+{branch.MonthlyReputation} 聲望。";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public BattleCampaignOutcome AutoResolveMission(
        GameState state,
        string offerId,
        string playerFormationId,
        IReadOnlyList<BattleSlotPick> picks,
        int? seedOverride = null)
    {
        var offer = state.World.MissionOffers.FirstOrDefault(m => m.OfferId == offerId)
                    ?? throw new InvalidOperationException($"找不到委託：{offerId}");
        var seed = seedOverride ?? DeterministicSeed.Derive(state.CampaignSeed, "mission_battle", state.Clock.Year, state.Clock.Month, state.Clock.Decade);
        var setup = battleAdapter.CompileSetup(state, picks, playerFormationId, offer.EnemyTeam, seed);
        var result = new BattleSimulation(battleCatalog, setup).RunToCompletion();
        var outcome = battleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        UpdateSectTier(state);
        CheckCrisisTrigger(state);
        AddChronicle(state, $"【快算戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
        return outcome with { PlayerSlots = setup.PlayerSlots };
    }

    public BattleCampaignOutcome CompleteLiveMissionBattle(
        GameState state,
        MissionOfferState offer,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult result)
    {
        var outcome = battleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(result.Seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        UpdateSectTier(state);
        CheckCrisisTrigger(state);
        AddChronicle(state, $"【實戰戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
        return outcome;
    }

    public GuideObjective GetCurrentObjective(GameState state)
    {
        const int totalSteps = 7;

        // Step 1: Build CommerceHall next to MainHall
        if ((state.Sect.Halls.GetValueOrDefault("CommerceHall")?.Level ?? 0) == 0)
        {
            var (tx, ty) = PickRecommendedTile(state, (1, 1));
            return new GuideObjective(
                StepId: "build_commerce",
                StepNumber: 1,
                TotalSteps: totalSteps,
                Title: "建造【外務商號】穩固宗門財源",
                Reason: $"建在議事殿旁的 ({tx},{ty}) 可立刻觸發風水「客似雲來」（銀兩 +25%、每月聲望 +4）！",
                ActionLabel: $"前往選地 ({tx},{ty}) →",
                TargetTabIndex: 0,
                HighlightTileX: tx,
                HighlightTileY: ty);
        }

        // Step 2: Build LibraryHall or WorkshopHall
        if ((state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0) == 0
            && (state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0) == 0)
        {
            var (tx, ty) = PickRecommendedTile(state, (3, 2), (1, 0));
            return new GuideObjective(
                StepId: "build_second_hall",
                StepNumber: 2,
                TotalSteps: totalSteps,
                Title: "建造【藏經閣】或【工坊丹房】",
                Reason: $"在 ({tx},{ty}) 建【藏經閣】可一次啟動「文武相濟＋竹林劍韻」雙重風水，或選礦脈建工坊鍛造神兵！",
                ActionLabel: $"前往選地 ({tx},{ty}) →",
                TargetTabIndex: 0,
                HighlightTileX: tx,
                HighlightTileY: ty);
        }

        // Step 3: Equip at least one disciple with starter gear
        var alive = state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead).ToList();
        if (state.Sect.InventoryItems.Count > 0 && alive.All(d => d.WeaponInstance is null && d.ArmorInstance is null))
        {
            return new GuideObjective(
                StepId: "equip_disciples",
                StepNumber: 3,
                TotalSteps: totalSteps,
                Title: "為核心弟子穿戴開山兵器／護甲",
                Reason: "倉庫已有開局兵器護甲，點「自動配裝」或手動替主力穿戴，戰力立刻暴漲！",
                ActionLabel: "前往弟子養成 →",
                TargetTabIndex: 2);
        }

        // Step 4: Complete first mission
        if (state.World.CompletedMissionsCount == 0)
        {
            return new GuideObjective(
                StepId: "first_mission",
                StepNumber: 4,
                TotalSteps: totalSteps,
                Title: "承接第一份江湖委託並實戰演武",
                Reason: "至九州地圖挑一份委託進入「實戰布陣」，可查看戰前勝率推演並賺取銀兩、礦材與聲望！",
                ActionLabel: "前往江湖地圖 →",
                TargetTabIndex: 3);
        }

        // Step 5: Advance first decade
        if (state.Clock.Year == 1 && state.Clock.Month == 1 && state.Clock.Decade == 1)
        {
            return new GuideObjective(
                StepId: "advance_first_decade",
                StepNumber: 5,
                TotalSteps: totalSteps,
                Title: "排程修煉並結束第一旬",
                Reason: "至宗門排程點「一鍵智慧排程」後按「結束本旬」，結算堂口產出、弟子修為與江湖奇遇！",
                ActionLabel: "前往宗門排程 →",
                TargetTabIndex: 1);
        }

        // Step 6: First realm breakthrough
        if (alive.All(d => d.RealmId == "realm_1"))
        {
            return new GuideObjective(
                StepId: "first_breakthrough",
                StepNumber: 6,
                TotalSteps: totalSteps,
                Title: "讓任一名弟子突破至【二流好手】",
                Reason: "累積滿 100 修為後，於弟子養成點擊「衝擊破境」全面提升屬性！",
                ActionLabel: "前往弟子養成 →",
                TargetTabIndex: 2);
        }

        // Step 7: Crisis / ThirdRate / Open-ended
        if (state.World.Crisis is { Active: true, Resolved: false } cr)
        {
            return new GuideObjective(
                StepId: "crisis_or_third_rate",
                StepNumber: 7,
                TotalSteps: totalSteps,
                Title: $"【武林大劫】迎戰赤血教第 {cr.CurrentWave}/{cr.MaxWaves} 波",
                Reason: $"大劫剩餘 {cr.DecadesRemaining} 旬！調配陣法與武學克敵制勝，榮登武林盟主。",
                ActionLabel: "前往迎戰大劫 →",
                TargetTabIndex: 3);
        }

        if (state.Sect.Tier < SectTier.ThirdRate)
        {
            return new GuideObjective(
                StepId: "crisis_or_third_rate",
                StepNumber: 7,
                TotalSteps: totalSteps,
                Title: "累積 40 聲望，晉升【三流門派】",
                Reason: $"目前聲望 {state.Sect.Resources.Reputation}/40。繼續完成委託、補齊堂口與風水連線以備戰武林大劫。",
                ActionLabel: "前往江湖地圖 →",
                TargetTabIndex: 3);
        }

        return new GuideObjective(
            StepId: "crisis_or_third_rate",
            StepNumber: 7,
            TotalSteps: totalSteps,
            Title: "自由經營：壯大宗門，備戰武林大劫",
            Reason: "開宗基礎已成！可自創絕學、鍛造傳世神兵、廣設分舵，迎接赤血教大劫（聲望達 200 或第 3 年爆發）。",
            ActionLabel: "前往江湖地圖 →",
            TargetTabIndex: 3,
            IsCompletedAll: true);
    }

    private static (int X, int Y) PickRecommendedTile(GameState state, params (int X, int Y)[] preferred)
    {
        foreach (var (px, py) in preferred)
        {
            var t = state.Sect.MountainGrid.GetTile(px, py);
            if (t is { Cleared: true, BuildingDefId: null }) return (px, py);
        }
        var fallback = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.Cleared && t.BuildingDefId is null);
        return fallback is not null ? (fallback.X, fallback.Y) : (1, 1);
    }

    public CampaignActionResult TriggerCrisisNow(GameState state)
    {
        if (state.World.Crisis is null) return CampaignActionResult.Fail("缺少終局危機配置。");
        if (state.World.Crisis.Resolved) return CampaignActionResult.Fail("終局大劫已結束。");
        state.World.Crisis.Active = true;
        var msg = $"【武林大劫】{state.World.Crisis.Name}正式爆發！請於倒數結束前擊破全部 {state.World.Crisis.MaxWaves} 波敵軍。";
        AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public BattleCampaignOutcome ResolveCrisisWaveBattle(
        GameState state,
        string playerFormationId,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult? liveResult = null,
        int? seedOverride = null)
    {
        var crisis = state.World.Crisis ?? throw new InvalidOperationException("缺少終局危機狀態。");
        if (!crisis.Active || crisis.Resolved) throw new InvalidOperationException("目前無進行中的終局危機。");

        var waveDef = worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == crisis.CurrentWave);
        var seed = seedOverride ?? DeterministicSeed.Derive(state.CampaignSeed, "crisis_battle", crisis.CurrentWave);
        BattleResult result;
        if (liveResult is not null)
        {
            result = liveResult;
        }
        else
        {
            var setup = battleAdapter.CompileSetup(state, picks, playerFormationId, waveDef.EnemyTeam, seed);
            result = new BattleSimulation(battleCatalog, setup).RunToCompletion();
        }

        var crisisFactionId = string.IsNullOrEmpty(worldCatalog.EndgameCrisis.FactionId)
            ? CrimsonAllianceFactionId
            : worldCatalog.EndgameCrisis.FactionId;
        var outcome = battleAdapter.ApplyOutcome(state, picks, result, waveDef.Reward, crisisFactionId, waveDef.IsLethal, new Random(seed), recommendedPower: waveDef.RecommendedPower);
        if (outcome.Victory)
        {
            if (crisis.CurrentWave >= crisis.MaxWaves)
            {
                crisis.Resolved = true;
                crisis.Victory = true;
                crisis.Active = false;
                state.Sect.Tier = SectTier.AllianceLeader;
                state.Clock.Phase = CampaignPhase.GameOver;
                AddChronicle(state, $"【史詩結局】恭喜！【{state.Sect.Name}】擊潰赤血教全部三波主力，榮登武林盟主！");
            }
            else
            {
                crisis.CurrentWave++;
                crisis.DecadesRemaining = worldCatalog.EndgameCrisis.WaveCountdownDecades;
                AddChronicle(state, $"擊退【{waveDef.Title}】！下一波將於 {crisis.DecadesRemaining} 旬內來襲。");
            }
        }
        else
        {
            AddChronicle(state, $"未能擋下【{waveDef.Title}】，請休整增強戰力後再戰！");
        }

        return outcome;
    }

    public DecadeResolutionReport AdvanceDecade(GameState state, NarrativeCatalog? narrativeCatalog = null)
    {
        var logs = new List<string>();
        var infHall = state.Sect.Halls["InfirmaryHall"];

        var mBonus = EvaluateMountainBonuses(state);
        var tMods = GetActiveTalentModifiers(state);
        var realmExpBase = ComputeRealmExpBase(state);
        var skillExpBase = ComputeSkillExpBase(state);

        // Disciple scheduled actions & injury ticking
        foreach (var disc in state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead))
        {
            if (disc.InjuryStatus != InjuryStatus.Healthy)
            {
                var recovery = 1 + (infHall.Level >= 2 ? 1 : 0) + GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") + mBonus.ExtraInjuryRecovery + tMods.InjuryRecoveryBonus;
                if (disc.ScheduledActivity == DiscipleActivity.Recuperate) recovery++;
                disc.InjuryDecadesLeft = Math.Max(0, disc.InjuryDecadesLeft - recovery);
                if (disc.InjuryDecadesLeft <= 0)
                {
                    disc.InjuryStatus = InjuryStatus.Healthy;
                    logs.Add($"{disc.Name} 傷勢痊癒，重返陣容。");
                }
            }

            if (disc.ScheduledActivity == DiscipleActivity.TrainRealm)
            {
                var r = progService.CultivateRealm(state, disc.Id, realmExpBase);
                if (r.Success) logs.Add(r.Message);
            }
            else if (disc.ScheduledActivity == DiscipleActivity.TrainSkill)
            {
                var skillId = disc.ScheduledSkillId ?? disc.Loadout.ActiveSkillId;
                if (disc.LearnedSkills.TryGetValue(skillId, out var m) && m.Level < progCatalog.MaxMasteryLevel)
                {
                    var r = progService.TrainSkill(state, disc.Id, skillId, skillExpBase);
                    if (r.Success) logs.Add(r.Message);
                }
            }
        }

        // Hall income per decade (scaled by construction state + feng-shui synergies + hall duty)
        var (dutySilver, dutyOre, dutyHerb, dutyRep, dutyCount) = ComputeHallDutyTotals(state);
        var (silverGain, oreGain, herbGain) = ComputeDecadeIncome(state, mBonus);
        state.Sect.Resources.Silver += silverGain;
        state.Sect.Resources.Ore += oreGain;
        state.Sect.Resources.Herb += herbGain;
        if (dutyRep > 0) state.Sect.Resources.Reputation += dutyRep;
        logs.Add($"本旬堂口產出：銀兩 +{silverGain}、礦材 +{oreGain}、藥材 +{herbGain}" + (mBonus.ActiveLinks.Count > 0 ? $"（含 {mBonus.ActiveLinks.Count} 條風水加成）" : "") + "。");
        if (dutyCount > 0)
        {
            var dutyParts = new List<string>(4);
            if (dutySilver > 0) dutyParts.Add($"銀兩 +{dutySilver}");
            if (dutyOre > 0) dutyParts.Add($"礦材 +{dutyOre}");
            if (dutyHerb > 0) dutyParts.Add($"藥材 +{dutyHerb}");
            if (dutyRep > 0) dutyParts.Add($"聲望 +{dutyRep}");
            logs.Add($"【堂口值守】{dutyCount} 名弟子值守貢獻：{string.Join("、", dutyParts)}。");
        }

        var finishedYear = state.Clock.Year;
        var finishedMonth = state.Clock.Month;
        var finishedDecade = state.Clock.Decade;
        var wasMonthEnd = finishedDecade == 3;

        if (wasMonthEnd)
        {
            var salary = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead) * 20;
            state.Sect.Resources.Silver = Math.Max(0, state.Sect.Resources.Silver - salary);
            logs.Add($"【月結】發放核心弟子俸祿 -{salary} 銀兩。");

            if (state.World.Branches.Count > 0)
            {
                var brSilver = state.World.Branches.Sum(b => b.MonthlySilver);
                var brRep = state.World.Branches.Sum(b => b.MonthlyReputation);
                state.Sect.Resources.Silver += brSilver;
                state.Sect.Resources.Reputation += brRep;
                logs.Add($"【分舵進貢】{state.World.Branches.Count} 處分舵上繳 +{brSilver} 銀兩、+{brRep} 聲望。");
            }

            if (mBonus.MonthlyReputationBonus > 0)
            {
                state.Sect.Resources.Reputation += mBonus.MonthlyReputationBonus;
                logs.Add($"【風水名望】客似雲來，本月額外聲望 +{mBonus.MonthlyReputationBonus}。");
            }

            if (tMods.ExtraReputationMonthly > 0)
            {
                state.Sect.Resources.Reputation += tMods.ExtraReputationMonthly;
                logs.Add($"【開山天賦】聚靈福地，本月額外聲望 +{tMods.ExtraReputationMonthly}。");
            }

            var mainHallRep = ComputeMainHallMonthlyReputationBonus(state);
            if (mainHallRep > 0)
            {
                state.Sect.Resources.Reputation += mainHallRep;
                logs.Add($"【議事殿堂主】掌理宗務得宜，本月額外聲望 +{mainHallRep}。");
            }

            AdvanceLivingWorldMonth(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "living_world", state.Clock.Year, state.Clock.Month),
                logs);

            if (UpdateSectTier(state))
            {
                logs.Add($"【門派晉升】恭喜！【{state.Sect.Name}】晉升為【{GetSectTierDisplayName(state.Sect.Tier)}】！");
            }

            RefreshMissionOffers(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "missions", state.Clock.Year, state.Clock.Month, state.Clock.Decade));
            RefreshRecruitCandidates(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "recruits", state.Clock.Year, state.Clock.Month, state.Clock.Decade));
            logs.Add("江湖委託板與招募名冊已於月初刷新。");
        }

        // Advance Crisis countdown
        CheckCrisisTrigger(state);
        if (state.World.Crisis is { Active: true, Resolved: false } crisis)
        {
            crisis.DecadesRemaining = Math.Max(0, crisis.DecadesRemaining - 1);
            if (crisis.DecadesRemaining == 0)
            {
                crisis.Resolved = true;
                crisis.Victory = false;
                state.Clock.Phase = CampaignPhase.GameOver;
                logs.Add("【大劫降臨】倒數歸零未能迎戰，門派重創，血煞浩劫席捲中原……");
            }
            else
            {
                logs.Add($"【大劫倒數】{crisis.Name} 第 {crisis.CurrentWave} 波剩餘 {crisis.DecadesRemaining} 旬！");
            }
        }

        // Advance clock
        state.World.ExploredThisDecade = false;
        state.Clock.Decade++;
        if (state.Clock.Decade > 3)
        {
            state.Clock.Decade = 1;
            state.Clock.Month++;
            if (state.Clock.Month > 12)
            {
                state.Clock.Month = 1;
                state.Clock.Year++;
            }
        }

        foreach (var l in logs) AddChronicle(state, l);

        // Slice 7: 60% chance to trigger a branching Qiyu event each decade (isolated sub-stream)
        string? triggeredQiyuTitle = null;
        if (narrativeCatalog is not null && state.Clock.Phase != CampaignPhase.GameOver && state.World.PendingQiyuEventId is null)
        {
            var qiyuRng = DeterministicSeed.CreateRng(state.CampaignSeed, "qiyu_decade", finishedYear, finishedMonth, finishedDecade);
            if (qiyuRng.Next(0, 100) < 60)
            {
                var qiyu = TryTriggerRandomQiyu(state, narrativeCatalog, qiyuRng);
                if (qiyu is not null)
                {
                    triggeredQiyuTitle = qiyu.Title;
                    logs.Add($"【奇遇觸發】{qiyu.Title}");
                }
            }
        }

        return new DecadeResolutionReport(
            finishedYear,
            finishedMonth,
            finishedDecade,
            wasMonthEnd,
            logs,
            SilverGained: silverGain,
            OreGained: oreGain,
            HerbGained: herbGain,
            ReadyBreakthroughCount: CountReadyBreakthroughs(state),
            TriggeredQiyuTitle: triggeredQiyuTitle);
    }

    public bool UpdateSectTier(GameState state)
    {
        var oldTier = state.Sect.Tier;
        var rep = state.Sect.Resources.Reputation;
        if (state.World.Crisis is { Resolved: true, Victory: true })
        {
            state.Sect.Tier = SectTier.AllianceLeader;
        }
        else if (rep >= 240 && state.Sect.Tier < SectTier.FirstRate) state.Sect.Tier = SectTier.FirstRate;
        else if (rep >= 120 && state.Sect.Tier < SectTier.SecondRate) state.Sect.Tier = SectTier.SecondRate;
        else if (rep >= 40 && state.Sect.Tier < SectTier.ThirdRate) state.Sect.Tier = SectTier.ThirdRate;
        return state.Sect.Tier != oldTier;
    }

    public void RefreshMissionOffers(GameState state, Random rng)
    {
        state.World.MissionOffers.Clear();
        var eligible = worldCatalog.MissionTemplates
            .Where(m => state.Sect.Resources.Reputation >= m.MinReputation)
            .OrderBy(_ => rng.Next())
            .Take(4)
            .ToList();

        if (eligible.Count == 0)
        {
            eligible = worldCatalog.MissionTemplates.Take(3).ToList();
        }

        foreach (var tpl in eligible)
        {
            state.World.MissionOffers.Add(new MissionOfferState
            {
                OfferId = $"off_{state.World.NextIdCounter++}",
                TemplateId = tpl.Id,
                Title = tpl.Title,
                Description = tpl.Description,
                FactionId = tpl.FactionId,
                RecommendedPower = tpl.RecommendedPower,
                IsLethal = tpl.IsLethal,
                VictoryRelationDelta = tpl.VictoryRelationDelta,
                DefeatRelationDelta = tpl.DefeatRelationDelta,
                Completed = false,
                EnemyTeam = new TeamPresetDef
                {
                    Id = tpl.EnemyTeam.Id,
                    Name = tpl.EnemyTeam.Name,
                    FormationId = tpl.EnemyTeam.FormationId,
                    StatScale = tpl.EnemyTeam.StatScale,
                    Slots = tpl.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
                },
                Reward = tpl.Reward
            });
        }
    }

    public void RefreshRecruitCandidates(GameState state, Random rng)
    {
        state.World.RecruitCandidates.Clear();
        var picked = worldCatalog.RecruitTemplates.OrderBy(_ => rng.Next()).Take(3);
        foreach (var r in picked)
        {
            state.World.RecruitCandidates.Add(new RecruitCandidateState
            {
                CandidateId = $"cand_{state.World.NextIdCounter++}",
                Name = r.Name,
                Title = r.Title,
                Potential = r.Potential,
                MaxHp = r.MaxHp,
                Atk = r.Atk,
                Def = r.Def,
                Speed = r.Speed,
                MaxGuard = r.MaxGuard,
                TraitIds = [.. r.TraitIds],
                Role = r.Role,
                ActiveSkillId = r.ActiveSkillId,
                InternalArtId = r.InternalArtId,
                PassiveRuleId = r.PassiveRuleId,
                HireCost = r.HireCost
            });
        }
    }

    private void AdvanceLivingWorldMonth(GameState state, Random rng, List<string> logs)
    {
        // 1. Crimson threat escalation
        if (state.World.Crisis is not { Resolved: true })
        {
            var crimson = state.World.Factions.FirstOrDefault(f => f.Id == CrimsonAllianceFactionId);
            if (crimson is not null)
            {
                crimson.Power = Math.Clamp(crimson.Power + rng.Next(80, 160), 1000, 9999);
                if (state.World.Crisis is not { Active: true })
                {
                    logs.Add($"【江湖傳聞】赤血教總壇暗中集結魔眾，威脅加劇（勢力 {crimson.Power}）。");
                }
            }
        }

        // 2. Living rival power drift
        var rivals = state.World.Factions
            .Where(f => !f.Defeated && f.Id != CrimsonAllianceFactionId)
            .ToList();
        if (rivals.Count > 0)
        {
            var chosen = rivals[rng.Next(rivals.Count)];
            chosen.Power = Math.Clamp(chosen.Power + rng.Next(40, 110), 1000, 9999);
            logs.Add($"【江湖傳聞】{chosen.Name}擴張勢力，實力升至 {chosen.Power}。");
        }

        // 3. Alignment diplomacy ripple
        if (state.Sect.Resources.Reputation >= 40)
        {
            var orthodox = state.World.Factions
                .Where(f => !f.Defeated && f.Alignment == "正道")
                .ToList();
            if (orthodox.Count > 0 && orthodox.Average(f => f.Relation) >= 15)
            {
                var orthoCandidates = orthodox.Where(f => f.Relation < 100).ToList();
                if (orthoCandidates.Count > 0)
                {
                    var ally = orthoCandidates[rng.Next(orthoCandidates.Count)];
                    ally.Relation = Math.Clamp(ally.Relation + 3, -100, 100);
                    logs.Add($"【江湖傳聞】正道同氣連枝，{ally.Name} 對本門更添敬意（關係 +3）。");
                }

                var evilCandidates = state.World.Factions
                    .Where(f => !f.Defeated && f.Alignment == "魔道" && f.Id != CrimsonAllianceFactionId && f.Relation > -100)
                    .ToList();
                if (evilCandidates.Count > 0)
                {
                    var foe = evilCandidates[rng.Next(evilCandidates.Count)];
                    foe.Relation = Math.Clamp(foe.Relation - 3, -100, 100);
                }
            }
        }
    }

    private void CheckCrisisTrigger(GameState state)
    {
        if (state.World.Crisis is null || state.World.Crisis.Active || state.World.Crisis.Resolved) return;
        if (state.Sect.Resources.Reputation >= worldCatalog.EndgameCrisis.TriggerReputation
            || state.Clock.Year >= worldCatalog.EndgameCrisis.TriggerYear)
        {
            state.World.Crisis.Active = true;
            AddChronicle(state, $"【警報】{state.World.Crisis.Name}爆發！赤血教大軍壓境！");
        }
    }

    private double GetMatchingHallHeadTraitBonus(string hallId, DiscipleState head)
    {
        var hallDef = worldCatalog.GetHall(hallId);
        if (string.IsNullOrEmpty(hallDef.PreferredTraitId) || !head.TraitIds.Contains(hallDef.PreferredTraitId))
            return 0.0;

        var trait = progCatalog.GetTrait(hallDef.PreferredTraitId);
        return trait.ProgressionMod.HallOutputBonusRate > 0
            ? trait.ProgressionMod.HallOutputBonusRate
            : 0.20;
    }

    private double GetHallHeadBonusMultiplier(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return 1.0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        if (head is null || head.InjuryStatus == InjuryStatus.Dead) return 1.0;
        var bonus = GetMatchingHallHeadTraitBonus(hallId, head);
        return 1.0 + 0.1 + bonus; // +10% base head bonus + matching preferred trait bonus
    }

    private bool HallHeadHasCraftDoubleAffixBonus(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return false;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        return head is not null
               && head.InjuryStatus != InjuryStatus.Dead
               && head.TraitIds.Any(tid => progCatalog.GetTrait(tid).ProgressionMod.BoostsCraftDoubleAffixWhenHallHead);
    }

    private int GetHallHeadExtraInjuryRecovery(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return 0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        if (head is null || head.InjuryStatus == InjuryStatus.Dead) return 0;
        return head.TraitIds.Sum(tid => progCatalog.GetTrait(tid).ProgressionMod.ExtraHallHeadInjuryRecovery);
    }

    private bool HasHallHeadWithTrait(GameState state, string hallId, string traitId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return false;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        return head is not null && head.InjuryStatus != InjuryStatus.Dead && head.TraitIds.Contains(traitId);
    }

    private static void AddChronicle(GameState state, string message)
    {
        state.World.ChronicleLog.Insert(0, message);
        if (state.World.ChronicleLog.Count > MaxChronicleEntries)
        {
            state.World.ChronicleLog.RemoveAt(state.World.ChronicleLog.Count - 1);
        }
    }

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
