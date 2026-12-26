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
    IReadOnlyList<string> InjuredDiscipleSummaries);

public sealed class BattleAdapter(
    GameCatalog battleCatalog,
    ProgressionCatalog progCatalog,
    DiscipleProgressionService progService)
{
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
                Tactic: disc.Loadout.Tactic));
        }

        return new BattleSetup
        {
            Seed = seed,
            PlayerFormationId = playerFormationId,
            EnemyFormationId = enemyTeam.FormationId,
            EnemySlots = enemyTeam.Slots.Select(s => s.Clone()).ToList(),
            CustomPlayerUnits = customUnits
        };
    }

    public BattleCampaignOutcome ApplyOutcome(
        GameState state,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult result,
        MissionRewardSpec reward,
        string? targetFactionId,
        bool isLethal,
        Random rng)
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

        int silver = 0, ore = 0, herb = 0, scroll = 0, pills = 0, repGain = 0;
        string? unlockedManual = null;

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

            summary.Add($"獲得戰利品：銀兩 +{silver}、礦材 +{ore}、藥材 +{herb}、殘卷 +{scroll}、破境丹 +{pills}、聲望 +{repGain}。");

            var dropCandidate = reward.PossibleManualDropIds
                .FirstOrDefault(id => !state.Sect.UnlockedManualIds.Contains(id));
            if (dropCandidate is not null && progService.TryGetSkillInfo(dropCandidate, out var mName, out _))
            {
                state.Sect.UnlockedManualIds.Add(dropCandidate);
                unlockedManual = dropCandidate;
                summary.Add($"意外繳獲秘籍【{mName}】，已收錄藏經閣！");
            }
        }

        if (!string.IsNullOrEmpty(targetFactionId))
        {
            var faction = state.World.Factions.FirstOrDefault(f => f.Id == targetFactionId);
            if (faction is not null)
            {
                faction.Relation = Math.Clamp(faction.Relation - (victory ? 15 : 5), -100, 100);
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
            result, victory, summary, silver, ore, herb, scroll, pills, repGain, unlockedManual, injuredList);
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
            Tags = [.. raw.Tags],
            QiCost = raw.QiCost,
            CooldownSeconds = Math.Max(0.8, raw.CooldownSeconds + delta),
            TargetRule = raw.TargetRule,
            DamageMultiplier = raw.DamageMultiplier,
            GuardDamage = raw.GuardDamage,
            IsAoE = raw.IsAoE,
            Effects = [.. raw.Effects]
        };
    }
}
