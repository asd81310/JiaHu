using JiaHu.Core.Battle;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Bridge;

public sealed record BattleSlotPick(string DiscipleId, int Row, int Col);

public sealed class MissionRewardSpec
{
    public int Silver { get; init; }
    public int Ore { get; init; }
    public int Herb { get; init; }
    public int ManualScroll { get; init; }
    public int Pills { get; init; }
    public int Reputation { get; init; }
    public List<string> PossibleManualDropIds { get; init; } = [];
    public List<string> PossibleEquipmentDropIds { get; init; } = [];
}

public sealed record BattleCampaignOutcome(
    BattleResult Result,
    bool Victory,
    IReadOnlyList<string> SummaryLines,
    int SilverGained,
    int OreGained,
    int HerbGained,
    int ScrollGained,
    int PillsGained,
    int ReputationGained,
    string? UnlockedManualId,
    IReadOnlyList<string> InjuredDiscipleSummaries,
    IReadOnlyList<SlotAssignment>? PlayerSlots = null,
    string? UnlockedManualName = null,
    MartialTier? UnlockedManualTier = null,
    string? DroppedEquipmentName = null,
    ItemRarity? DroppedEquipmentRarity = null,
    string? DroppedEquipmentAffixSummary = null,
    int DuplicateManualBonusScrolls = 0);

public sealed record BattleForecastReport(
    int PlayerPower,
    int EnemyPower,
    int SimulatedWins,
    int SimulatedTotal,
    double WinRatePercent,
    string VerdictLabel,
    IReadOnlyList<string> EnemyThreatHints,
    double AverageDurationSeconds = 0.0,
    IReadOnlyList<string>? AtRiskUnitNames = null,
    IReadOnlyList<string>? SynergyNotes = null,
    IReadOnlyList<string>? CounterTips = null);

public sealed class BattleAdapter(
    GameCatalog battleCatalog,
    ProgressionCatalog progCatalog,
    DiscipleProgressionService progService)
{
    private EquipmentExpansionCatalog? _equipmentExpansion;

    public void AttachEquipmentExpansion(EquipmentExpansionCatalog expansion)
    {
        _equipmentExpansion = expansion;
    }

    public static List<BattleSlotPick> BuildRoleAwarePicks(GameState state, DiscipleProgressionService progService)
    {
        var top5 = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .OrderByDescending(d => progService.ComputeEffectiveStats(d).CombatPowerScore)
            .Take(5)
            .ToList();

        if (top5.Count == 0) return [];

        var front = new List<DiscipleState>();
        var back = new List<DiscipleState>();

        foreach (var d in top5.Where(x => x.Loadout.Role == RoleTemplate.Vanguard))
        {
            if (front.Count < 3) front.Add(d);
            else back.Add(d);
        }

        var remaining = top5.Where(d => !front.Contains(d) && !back.Contains(d))
            .OrderByDescending(d =>
            {
                var eff = progService.ComputeEffectiveStats(d);
                return eff.Def * 3 + eff.MaxHp * 0.1;
            })
            .ToList();

        foreach (var d in remaining)
        {
            if (front.Count < 2 && back.Count + (remaining.Count - (front.Count == 0 ? 1 : 0)) > 0)
            {
                front.Add(d);
            }
            else if (back.Count < 3)
            {
                back.Add(d);
            }
            else
            {
                front.Add(d);
            }
        }

        var picks = new List<BattleSlotPick>(top5.Count);
        for (var i = 0; i < front.Count; i++) picks.Add(new BattleSlotPick(front[i].Id, 0, i));
        for (var i = 0; i < back.Count; i++) picks.Add(new BattleSlotPick(back[i].Id, 1, i));
        return picks;
    }
    public BattleSetup CompileSetup(
        GameState state,
        IReadOnlyList<BattleSlotPick> picks,
        string playerFormationId,
        TeamPresetDef enemyTeam,
        int seed)
    {
        if (picks.Count == 0 || picks.Count > 5)
        {
            throw new InvalidOperationException($"出戰人數必須為 1～5 人，目前為 {picks.Count} 人。");
        }

        var usedPositions = new HashSet<(int Row, int Col)>();
        var customUnits = new List<CustomBattleUnitSpec>(picks.Count);

        foreach (var pick in picks)
        {
            if (pick.Row < 0 || pick.Row > 1 || pick.Col < 0 || pick.Col > 2)
            {
                throw new InvalidOperationException($"無效的陣型位置：({pick.Row}, {pick.Col})。");
            }
            if (!usedPositions.Add((pick.Row, pick.Col)))
            {
                throw new InvalidOperationException($"陣型位置重複：({pick.Row}, {pick.Col})。");
            }

            var disc = state.Disciples.FirstOrDefault(d => d.Id == pick.DiscipleId)
                       ?? throw new InvalidOperationException($"找不到出戰弟子：{pick.DiscipleId}");
            if (disc.InjuryStatus == InjuryStatus.Dead)
            {
                throw new InvalidOperationException($"弟子【{disc.Name}】已陣亡，無法出戰。");
            }

            var eff = progService.ComputeEffectiveStats(disc);
            var rawActive = battleCatalog.GetActiveSkill(disc.Loadout.ActiveSkillId);
            var adjustedActive = ApplyTierCooldownDelta(rawActive, disc);
            var internalArt = battleCatalog.GetInternalArt(disc.Loadout.InternalArtId);
            var passiveRule = battleCatalog.GetPassiveRule(disc.Loadout.PassiveRuleId);

            customUnits.Add(new CustomBattleUnitSpec(
                DiscipleId: disc.Id,
                Name: disc.Name,
                Title: disc.Title,
                Row: pick.Row,
                Col: pick.Col,
                Role: disc.Loadout.Role,
                MaxHp: eff.MaxHp,
                Atk: eff.Atk,
                Def: eff.Def,
                Speed: eff.Speed,
                MaxGuard: eff.MaxGuard,
                MaxQi: eff.MaxQi,
                ActiveSkill: adjustedActive,
                InternalArt: internalArt,
                PassiveRule: passiveRule,
                ActiveSkillPowerMult: eff.ActiveSkillPowerMult,
                ExtraPassiveRules: eff.ExtraCombatRules,
                Tactic: disc.Loadout.Tactic,
                PowerScale: progCatalog.GetRealm(disc.RealmId).StatMultiplier));
        }

        List<CustomBattleUnitSpec>? customEnemies = null;
        if (enemyTeam.StatScale > 0 && Math.Abs(enemyTeam.StatScale - 1.0) > 0.001)
        {
            var sc = enemyTeam.StatScale;
            var spdSc = 1.0 + (sc - 1.0) * 0.25;
            var skillMult = Math.Clamp(1.0 + (sc - 1.0) * 0.45, 0.8, 1.55);
            customEnemies = new List<CustomBattleUnitSpec>(enemyTeam.Slots.Count);
            foreach (var es in enemyTeam.Slots)
            {
                var tpl = battleCatalog.GetDisciple(es.DiscipleId);
                var art = battleCatalog.GetInternalArt(es.InternalArtId);
                var act = battleCatalog.GetActiveSkill(es.ActiveSkillId);
                var pas = battleCatalog.GetPassiveRule(es.PassiveRuleId);
                customEnemies.Add(new CustomBattleUnitSpec(
                    DiscipleId: tpl.Id,
                    Name: tpl.Name,
                    Title: tpl.Title,
                    Row: es.Row,
                    Col: es.Col,
                    Role: es.Role,
                    MaxHp: Math.Round((tpl.MaxHp + art.HpBonus) * sc, 1),
                    Atk: Math.Round((tpl.Atk + art.AtkBonus) * sc, 1),
                    Def: Math.Round((tpl.Def + art.DefBonus) * sc, 1),
                    Speed: Math.Round((tpl.Speed + art.SpeedBonus) * spdSc, 1),
                    MaxGuard: Math.Round(tpl.MaxGuard * sc, 1),
                    MaxQi: tpl.MaxQi,
                    ActiveSkill: act,
                    InternalArt: art,
                    PassiveRule: pas,
                    ActiveSkillPowerMult: skillMult,
                    ExtraPassiveRules: [],
                    Tactic: es.Tactic,
                    PowerScale: sc));
            }
        }

        return new BattleSetup
        {
            Seed = seed,
            PlayerFormationId = playerFormationId,
            EnemyFormationId = enemyTeam.FormationId,
            EnemySlots = enemyTeam.Slots.Select(s => s.Clone()).ToList(),
            CustomPlayerUnits = customUnits,
            CustomEnemyUnits = customEnemies
        };
    }

    public BattleForecastReport ForecastBattle(
        GameState state,
        IReadOnlyList<BattleSlotPick> picks,
        string playerFormationId,
        TeamPresetDef enemyTeam,
        int baseSeed,
        int samples = 5)
    {
        var totalSamples = Math.Max(1, samples);
        var playerPower = 0;
        foreach (var pick in picks)
        {
            var disc = state.Disciples.FirstOrDefault(d => d.Id == pick.DiscipleId);
            if (disc is not null && disc.InjuryStatus != InjuryStatus.Dead)
            {
                playerPower += progService.ComputeEffectiveStats(disc).CombatPowerScore;
            }
        }

        var enemyPower = 0;
        var hints = new HashSet<string>(StringComparer.Ordinal);
        var eScale = enemyTeam.StatScale > 0 ? enemyTeam.StatScale : 1.0;
        var eSpdScale = 1.0 + (eScale - 1.0) * 0.25;
        var eSkillMult = Math.Clamp(1.0 + (eScale - 1.0) * 0.45, 0.8, 1.55);
        foreach (var slot in enemyTeam.Slots)
        {
            var ed = battleCatalog.GetDisciple(slot.DiscipleId);
            var act = battleCatalog.GetActiveSkill(slot.ActiveSkillId);
            var art = battleCatalog.GetInternalArt(slot.InternalArtId);
            var pas = battleCatalog.GetPassiveRule(slot.PassiveRuleId);
            var eHp = (ed.MaxHp + art.HpBonus) * eScale;
            var eAtk = (ed.Atk + art.AtkBonus) * eScale;
            var eDef = (ed.Def + art.DefBonus) * eScale;
            var eSpd = (ed.Speed + art.SpeedBonus) * eSpdScale;
            var eGuard = ed.MaxGuard * eScale;
            enemyPower += (int)Math.Round(
                eHp * 0.4
                + eAtk * 4.5
                + eDef * 3.0
                + eSpd * 2.5
                + eGuard * 1.5
                + (eSkillMult - 1.0) * 180.0);

            var allTags = act.Tags.Concat(art.Tags).Concat(pas.Tags).ToList();
            if (act.IsAoE) hints.Add("群攻");
            if (allTags.Contains(CombatTag.Bleed)) hints.Add("流血");
            if (allTags.Contains(CombatTag.Poison)) hints.Add("劇毒");
            if (allTags.Contains(CombatTag.Stun)) hints.Add("點穴");
            if (allTags.Contains(CombatTag.InternalInjury)) hints.Add("內傷");
            if (allTags.Contains(CombatTag.Shield)) hints.Add("護盾");
            if (allTags.Contains(CombatTag.GuardBreak)) hints.Add("破韌");
            if (allTags.Contains(CombatTag.Counter)) hints.Add("反擊");
        }

        var wins = 0;
        var totalDuration = 0.0;
        var riskCounts = new Dictionary<int, int>();
        var orderedPicks = picks.OrderBy(p => p.Row).ThenBy(p => p.Col).ToList();

        for (var i = 0; i < totalSamples; i++)
        {
            var setup = CompileSetup(state, picks, playerFormationId, enemyTeam, baseSeed + i * 17);
            var res = new BattleSimulation(battleCatalog, setup).RunToCompletion();
            if (res.Winner == TeamSide.Player) wins++;
            totalDuration += res.DurationSeconds;

            var pReps = res.UnitReports.Where(u => u.Team == TeamSide.Player).ToList();
            for (var j = 0; j < Math.Min(orderedPicks.Count, pReps.Count); j++)
            {
                var rep = pReps[j];
                if (!rep.Alive || (rep.MaxHp > 0 && rep.RemainingHp / rep.MaxHp < 0.30))
                {
                    riskCounts[j] = riskCounts.GetValueOrDefault(j) + 1;
                }
            }
        }

        var avgDuration = Math.Round(totalDuration / totalSamples, 1);
        var riskThreshold = Math.Max(1, (int)Math.Ceiling(totalSamples * 0.40));
        var atRiskNames = new List<string>();
        foreach (var (idx, count) in riskCounts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key))
        {
            if (count >= riskThreshold && idx < orderedPicks.Count)
            {
                var disc = state.Disciples.FirstOrDefault(d => d.Id == orderedPicks[idx].DiscipleId);
                if (disc is not null) atRiskNames.Add(disc.Name);
            }
        }

        var playerSlots = new List<SlotAssignment>(picks.Count);
        var nameOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pick in picks)
        {
            var disc = state.Disciples.FirstOrDefault(d => d.Id == pick.DiscipleId);
            if (disc is null || disc.InjuryStatus == InjuryStatus.Dead) continue;
            nameOverrides[disc.Id] = disc.Name;
            playerSlots.Add(new SlotAssignment
            {
                DiscipleId = disc.Id,
                Row = pick.Row,
                Col = pick.Col,
                Role = disc.Loadout.Role,
                ActiveSkillId = disc.Loadout.ActiveSkillId,
                InternalArtId = disc.Loadout.InternalArtId,
                PassiveRuleId = disc.Loadout.PassiveRuleId,
                Tactic = disc.Loadout.Tactic
            });
        }

        var threatHints = hints.Take(4).ToList();
        var playerFormation = battleCatalog.GetFormation(playerFormationId);
        var enemyFormation = battleCatalog.GetFormation(enemyTeam.FormationId);
        var prepInsight = BattleInsightAnalyzer.AnalyzePrep(
            battleCatalog,
            playerFormation,
            playerSlots,
            enemyFormation,
            threatHints,
            avgDuration,
            atRiskNames,
            nameOverrides,
            enemyTeam.Slots);

        var winRate = Math.Round((double)wins / totalSamples * 100.0, 0);
        var verdict = winRate switch
        {
            >= 80 => "穩操勝券",
            >= 60 => "略佔上風",
            >= 40 => "勢均力敵",
            >= 20 => "凶多吉少",
            _ => "兇險莫測"
        };

        return new BattleForecastReport(
            playerPower,
            enemyPower,
            wins,
            totalSamples,
            winRate,
            verdict,
            threatHints,
            AverageDurationSeconds: avgDuration,
            AtRiskUnitNames: atRiskNames,
            SynergyNotes: prepInsight.SynergyNotes,
            CounterTips: prepInsight.CounterTips);
    }

    public BattleCampaignOutcome ApplyOutcome(
        GameState state,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult result,
        MissionRewardSpec reward,
        string? targetFactionId,
        bool isLethal,
        Random rng,
        int victoryRelationDelta = -15,
        int defeatRelationDelta = -5,
        int recommendedPower = 0)
    {
        var victory = result.Winner == TeamSide.Player;
        var summary = new List<string>();
        var injuredList = new List<string>();

        var playerReports = result.UnitReports.Where(u => u.Team == TeamSide.Player).ToList();
        var realmExp = victory ? 40 : 18;
        var baseSkillExp = victory ? 45 : 22;

        // Map player units by matching sorted (row,col) runtime id order
        var orderedPicks = picks.OrderBy(p => p.Row).ThenBy(p => p.Col).ToList();
        for (var i = 0; i < Math.Min(orderedPicks.Count, playerReports.Count); i++)
        {
            var pick = orderedPicks[i];
            var rep = playerReports[i];
            var disc = state.Disciples.FirstOrDefault(d => d.Id == pick.DiscipleId);
            if (disc is null) continue;

            // Realm & skill mastery gains
            progService.CultivateRealm(state, disc.Id, realmExp);
            var activeBonus = rep.DamageDealt > 300 ? 15 : 0;
            var passiveBonus = rep.SynergyTriggers * 6;
            progService.TrainSkill(state, disc.Id, disc.Loadout.ActiveSkillId, baseSkillExp + activeBonus);
            progService.TrainSkill(state, disc.Id, disc.Loadout.InternalArtId, baseSkillExp - 8);
            progService.TrainSkill(state, disc.Id, disc.Loadout.PassiveRuleId, baseSkillExp - 5 + passiveBonus);

            // Injury check
            if (!rep.Alive)
            {
                if (isLethal && rng.Next(0, 100) < 35)
                {
                    progService.SetInjury(state, disc.Id, InjuryStatus.Dead, 0);
                    injuredList.Add($"{disc.Name} 戰死沙場");
                }
                else
                {
                    progService.SetInjury(state, disc.Id, InjuryStatus.SevereInjury, 2);
                    injuredList.Add($"{disc.Name} 重傷（{disc.InjuryDecadesLeft} 旬）");
                }
            }
            else if (rep.RemainingHp / rep.MaxHp < 0.25)
            {
                progService.SetInjury(state, disc.Id, InjuryStatus.LightInjury, 1);
                injuredList.Add($"{disc.Name} 輕傷（{disc.InjuryDecadesLeft} 旬）");
            }
        }

        summary.Add(victory ? "演武勝利！出戰弟子獲得實戰修為與武學熟練度。" : "演武失利！出戰弟子仍獲得少量感悟。");

        int silver = 0, ore = 0, herb = 0, scroll = 0, pills = 0, repGain = 0, duplicateBonusScrolls = 0;
        string? unlockedManual = null;
        string? unlockedManualName = null;
        MartialTier? unlockedManualTier = null;
        string? droppedEqName = null;
        ItemRarity? droppedEqRarity = null;
        string? droppedEqAffixSummary = null;

        if (victory)
        {
            silver = reward.Silver;
            ore = reward.Ore;
            herb = reward.Herb;
            scroll = reward.ManualScroll;
            pills = reward.Pills;
            repGain = reward.Reputation;

            state.Sect.Resources.Silver += silver;
            state.Sect.Resources.Ore += ore;
            state.Sect.Resources.Herb += herb;
            state.Sect.Resources.ManualScroll += scroll;
            state.Sect.Resources.BreakthroughPills += pills;
            state.Sect.Resources.Reputation += repGain;

            var lootParts = new List<string>();
            if (silver > 0) lootParts.Add($"銀兩 +{silver}");
            if (ore > 0) lootParts.Add($"礦材 +{ore}");
            if (herb > 0) lootParts.Add($"藥材 +{herb}");
            if (scroll > 0) lootParts.Add($"殘卷 +{scroll}");
            if (pills > 0) lootParts.Add($"破境丹 +{pills}");
            if (repGain > 0) lootParts.Add($"聲望 +{repGain}");
            if (lootParts.Count > 0)
            {
                summary.Add($"獲得戰利品：{string.Join("、", lootParts)}。");
            }

            if (reward.PossibleManualDropIds.Count > 0)
            {
                var dropCandidate = reward.PossibleManualDropIds
                    .FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
                if (dropCandidate is not null && progService.TryGetSkillInfo(dropCandidate, out var mName, out _))
                {
                    progService.TryGetSkillTier(dropCandidate, out var mTier);
                    var tierLabel = DiscipleProgressionService.GetMartialTierDisplayName(mTier);
                    state.Sect.UnlockedManualIds.Add(dropCandidate);
                    unlockedManual = dropCandidate;
                    unlockedManualName = mName;
                    unlockedManualTier = mTier;
                    summary.Add($"意外繳獲[{tierLabel}]秘籍【{mName}】，已收錄藏經閣！");
                }
                else if (reward.PossibleManualDropIds.All(id => state.Sect.UnlockedManualIds.Contains(id)))
                {
                    scroll += 1;
                    state.Sect.Resources.ManualScroll += 1;
                    duplicateBonusScrolls = 1;
                    summary.Add("原定秘籍已收錄，轉化為殘卷 +1（已併入戰利品）！");
                }
            }

            if (reward.PossibleEquipmentDropIds.Count > 0)
            {
                var validDefs = reward.PossibleEquipmentDropIds
                    .Select(id => progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == id))
                    .Where(e => e is not null)
                    .Cast<EquipmentDef>()
                    .ToList();
                if (validDefs.Count > 0)
                {
                    var dropRng = new Random(result.Seed ^ (state.World.NextIdCounter * 31));
                    var eqDef = validDefs[dropRng.Next(validDefs.Count)];
                    var instance = new EquipmentItemState
                    {
                        InstanceId = $"loot_{state.World.NextIdCounter++}_{eqDef.Id}",
                        EquipmentDefId = eqDef.Id,
                        RolledRarity = eqDef.Rarity
                    };

                    if (_equipmentExpansion is not null && _equipmentExpansion.Affixes.Count > 0 && eqDef.Rarity != ItemRarity.Legendary)
                    {
                        var affixCount = (isLethal || recommendedPower >= 5200) ? 2 : 1;
                        var rolled = _equipmentExpansion.Affixes
                            .OrderBy(_ => dropRng.Next())
                            .Take(affixCount)
                            .ToList();
                        if (rolled.Count > 0)
                        {
                            instance.AffixIds.AddRange(rolled.Select(a => a.Id));
                            instance.CustomName = $"{string.Join("·", rolled.Select(a => a.Prefix))} {eqDef.Name}";
                            if (affixCount >= 2 && instance.RolledRarity < ItemRarity.Rare)
                            {
                                instance.RolledRarity = ItemRarity.Rare;
                            }
                            else if (affixCount >= 1 && instance.RolledRarity == ItemRarity.Common)
                            {
                                instance.RolledRarity = ItemRarity.Fine;
                            }
                        }
                    }

                    state.Sect.InventoryItems.Add(instance);
                    var displayName = progService.GetItemDisplayName(instance);
                    var finalRarity = progService.GetItemRarity(instance);
                    var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(finalRarity);
                    droppedEqName = displayName;
                    droppedEqRarity = finalRarity;
                    droppedEqAffixSummary = progService.GetItemStatSummary(instance);
                    summary.Add($"繳獲戰利品裝備：[{rarityLabel}]《{displayName}》已收入倉庫！");
                }
            }
        }

        if (!string.IsNullOrEmpty(targetFactionId))
        {
            var faction = state.World.Factions.FirstOrDefault(f => f.Id == targetFactionId);
            if (faction is not null)
            {
                var oldRel = faction.Relation;
                var oldTier = CampaignEngine.GetFactionRelationTier(oldRel);
                var delta = victory ? victoryRelationDelta : defeatRelationDelta;
                faction.Relation = Math.Clamp(faction.Relation + delta, -100, 100);
                var actualDelta = faction.Relation - oldRel;
                if (actualDelta != 0)
                {
                    var newTier = CampaignEngine.GetFactionRelationTier(faction.Relation);
                    var deltaStr = actualDelta > 0 ? $"+{actualDelta}" : actualDelta.ToString();
                    var tierShift = oldTier.Label != newTier.Label
                        ? $"（態勢轉變：{oldTier.Label} → {newTier.Label}！）"
                        : "";
                    summary.Add($"外交變動：【{faction.Name}】關係 {deltaStr}（{oldRel} → {faction.Relation}，{newTier.Label}）{tierShift}");
                }
                if (victory && isLethal)
                {
                    faction.Defeated = true;
                    summary.Add($"門派【{faction.Name}】主力重創，已喪失威脅！");
                }
            }
        }

        if (injuredList.Count > 0)
        {
            summary.Add("傷亡回報：" + string.Join("、", injuredList));
        }

        return new BattleCampaignOutcome(
            result, victory, summary, silver, ore, herb, scroll, pills, repGain, unlockedManual, injuredList,
            UnlockedManualName: unlockedManualName,
            UnlockedManualTier: unlockedManualTier,
            DroppedEquipmentName: droppedEqName,
            DroppedEquipmentRarity: droppedEqRarity,
            DroppedEquipmentAffixSummary: droppedEqAffixSummary,
            DuplicateManualBonusScrolls: duplicateBonusScrolls);
    }

    private ActiveSkillDef ApplyTierCooldownDelta(ActiveSkillDef raw, DiscipleState disc)
    {
        if (!disc.LearnedSkills.TryGetValue(raw.Id, out var mastery)) return raw;
        var bonus = progCatalog.TryGetSkillTierBonus(raw.Id);
        if (bonus is null) return raw;

        double delta = 0;
        if (mastery.Level >= 5) delta = bonus.Tier5CooldownDelta;
        else if (mastery.Level >= 3) delta = bonus.Tier3CooldownDelta;
        if (Math.Abs(delta) < 0.001) return raw;

        return new ActiveSkillDef
        {
            Id = raw.Id,
            Name = raw.Name,
            Description = raw.Description,
            Tier = raw.Tier,
            Tags = [.. raw.Tags],
            QiCost = raw.QiCost,
            CooldownSeconds = Math.Max(0.8, raw.CooldownSeconds + delta),
            TargetRule = raw.TargetRule,
            DamageMultiplier = raw.DamageMultiplier,
            GuardDamage = raw.GuardDamage,
            BonusDamageWhenGuardBroken = raw.BonusDamageWhenGuardBroken,
            IsAoE = raw.IsAoE,
            Effects = [.. raw.Effects]
        };
    }
}
