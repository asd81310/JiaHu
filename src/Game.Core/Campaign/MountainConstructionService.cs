using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class MountainConstructionService(CampaignSharedContext ctx)
{
    public int GetBuildSilverCost(GameState state, BuildingDef def)
    {
        var mods = ctx.GetActiveTalentModifiers(state);
        return Math.Max(1, (int)Math.Round(def.BuildSilverCost * (1.0 - mods.BuildSilverDiscountRate)));
    }


    public void InitializeMountainGrid(GameState state)
    {
        if (ctx.ConstructionCatalog is null) return;
        state.Sect.MountainGrid = new SectGridState
        {
            Width = ctx.ConstructionCatalog.GridWidth,
            Height = ctx.ConstructionCatalog.GridHeight,
            Tiles = ctx.ConstructionCatalog.StarterLayout.Select(t => new SectTileState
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
        if (ctx.ConstructionCatalog is null) return;

        if (state.Sect.MountainGrid.Tiles.Count == 0)
        {
            var legacyHalls = state.Sect.Halls
                .Where(kv => kv.Value is not null)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);

            state.Sect.MountainGrid = new SectGridState
            {
                Width = ctx.ConstructionCatalog.GridWidth,
                Height = ctx.ConstructionCatalog.GridHeight,
                Tiles = ctx.ConstructionCatalog.StarterLayout.Select(t => new SectTileState
                {
                    X = t.X,
                    Y = t.Y,
                    Terrain = t.Terrain,
                    Cleared = t.Terrain != TileTerrain.Boulders,
                    BuildingDefId = t.BuildingDefId,
                    Level = t.Level
                }).ToList()
            };

            foreach (var (hallId, legacy) in legacyHalls)
            {
                if (legacy.Level <= 0) continue;
                if (ctx.ConstructionCatalog.TryGetBuilding(hallId) is null) continue;

                var existingTile = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.BuildingDefId == hallId);
                if (existingTile is not null)
                {
                    existingTile.Level = Math.Max(existingTile.Level, legacy.Level);
                    continue;
                }

                var emptyTile = state.Sect.MountainGrid.Tiles.FirstOrDefault(t => t.Cleared && t.BuildingDefId is null);
                if (emptyTile is not null)
                {
                    emptyTile.BuildingDefId = hallId;
                    emptyTile.Level = legacy.Level;
                }
            }
        }

        foreach (var hallDef in ctx.ConstructionCatalog.Buildings.Where(b => b.IsCoreHall))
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

        if (state.Sect.Resources.Silver < CampaignEngine.BoulderClearSilverCost)
            return CampaignActionResult.Fail($"開墾銀兩不足（需 {CampaignEngine.BoulderClearSilverCost} 銀兩）。");

        state.Sect.Resources.Silver -= CampaignEngine.BoulderClearSilverCost;
        state.Sect.Resources.Ore += 4;
        tile.Terrain = TileTerrain.Plain;
        tile.Cleared = true;
        var msg = $"開墾山門 ({x},{y}) 荒石完畢，獲贈礦材 +4！";
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult BuildStructureOnTile(GameState state, int x, int y, string buildingDefId)
    {
        if (ctx.ConstructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null) return CampaignActionResult.Fail("無效的山門地塊座標。");
        if (!tile.Cleared) return CampaignActionResult.Fail("請先開墾此處荒石再進行建造。");
        if (tile.BuildingDefId is not null) return CampaignActionResult.Fail("該地塊已有建築。");

        var def = ctx.ConstructionCatalog.Buildings.FirstOrDefault(b => b.Id == buildingDefId);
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
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult UpgradeTileBuilding(GameState state, int x, int y)
    {
        if (ctx.ConstructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile?.BuildingDefId is null) return CampaignActionResult.Fail("該地塊尚無建築。");

        var def = ctx.ConstructionCatalog.GetBuilding(tile.BuildingDefId);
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
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public CampaignActionResult DemolishTileBuilding(GameState state, int x, int y)
    {
        if (ctx.ConstructionCatalog is null) return CampaignActionResult.Fail("未載入山門建設配置。");
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile?.BuildingDefId is null) return CampaignActionResult.Fail("該地塊尚無建築。");
        if (tile.BuildingDefId == "MainHall") return CampaignActionResult.Fail("議事殿為宗門根基，不可拆除。");

        var def = ctx.ConstructionCatalog.GetBuilding(tile.BuildingDefId);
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
        CampaignSharedContext.AddChronicle(state, msg);
        return CampaignActionResult.Ok(msg, msg);
    }

    public MountainBonusSummary EvaluateMountainBonuses(GameState state)
    {
        if (ctx.ConstructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0)
            return new MountainBonusSummary([], 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var links = new List<ActiveSynergyLink>();
        int flatSilver = 0, flatOre = 0, flatHerb = 0, extraDisciples = 0, extraInjury = 0, monthlyRep = 0;
        double silverPct = 0, realmBonus = 0, skillBonus = 0;

        foreach (var t in state.Sect.MountainGrid.Tiles)
        {
            if (t.BuildingDefId is null) continue;
            var def = ctx.ConstructionCatalog.TryGetBuilding(t.BuildingDefId);
            if (def is null) continue;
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

        foreach (var syn in ctx.ConstructionCatalog.Synergies)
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
        if (ctx.ConstructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var matched = new List<AdjacencySynergyDef>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int[] dx = [1, -1, 0, 0];
        int[] dy = [0, 0, 1, -1];

        foreach (var syn in ctx.ConstructionCatalog.Synergies)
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
        if (ctx.ConstructionCatalog is null || terrain is TileTerrain.Plain or TileTerrain.Boulders)
            return [];

        var terrainName = terrain.ToString();
        return ctx.ConstructionCatalog.Synergies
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
        if (ctx.ConstructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var links = new List<SynergyPreviewLink>();
        var seen = new HashSet<(int X2, int Y2, string Name)>();
        int[] dx = [1, -1, 0, 0];
        int[] dy = [0, 0, 1, -1];

        foreach (var syn in ctx.ConstructionCatalog.Synergies)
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
        if (ctx.ConstructionCatalog is null || state.Sect.MountainGrid.Tiles.Count == 0) return [];
        var tile = state.Sect.MountainGrid.GetTile(x, y);
        if (tile is null || !tile.Cleared || tile.BuildingDefId is not null) return [];

        var links = new List<SynergyPreviewLink>();
        var seenCoords = new HashSet<(int X2, int Y2)>();

        foreach (var def in ctx.ConstructionCatalog.Buildings)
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

}
