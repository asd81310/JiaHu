using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Common;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class CampaignTurnOrchestrator(CampaignSharedContext ctx)
{
    public GameState CreateNewCampaign(int? seedOverride = null)
    {
        var state = ctx.ProgService.CreateStarterGameState(seedOverride);
        state.World.Factions = ctx.WorldCatalog.Factions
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
            CrisisId = ctx.WorldCatalog.EndgameCrisis.Id,
            Name = ctx.WorldCatalog.EndgameCrisis.Name,
            Active = false,
            CurrentWave = 1,
            MaxWaves = ctx.WorldCatalog.EndgameCrisis.Waves.Count,
            DecadesRemaining = ctx.WorldCatalog.EndgameCrisis.WaveCountdownDecades,
            Resolved = false,
            Victory = false
        };

        ctx.Mountain.InitializeMountainGrid(state);
        ctx.Diplomacy.RefreshMissionOffers(state, DeterministicSeed.CreateRng(state.CampaignSeed, "init_missions"));
        ctx.Diplomacy.RefreshRecruitCandidates(state, DeterministicSeed.CreateRng(state.CampaignSeed, "init_recruits"));
        CampaignSharedContext.AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】開宗立派，誓要在武林中闖出名堂！");
        return state;
    }


    public GameState CreateNewCampaignWithOrigin(
        NarrativeCatalog narrativeCatalog,
        string sectName,
        string originId,
        int? seedOverride = null,
        IReadOnlyList<string>? selectedTalentIds = null)
    {
        ctx.NarrativeCatalog ??= narrativeCatalog;
        var state = CreateNewCampaign(seedOverride);
        var origin = narrativeCatalog.GetOrigin(originId);

        state.Sect.Name = string.IsNullOrWhiteSpace(sectName) ? state.Sect.Name : sectName.Trim();
        state.Sect.OriginId = origin.Id;
        state.Sect.SelectedTalentIds = selectedTalentIds is null
            ? []
            : selectedTalentIds
                .Where(id => !string.IsNullOrWhiteSpace(id) && narrativeCatalog.TryGetTalent(id) is not null)
                .Distinct(StringComparer.Ordinal)
                .Take(CampaignEngine.MaxSelectedTalents)
                .ToList();

        state.Sect.Resources.Silver += origin.SilverBonus;
        state.Sect.Resources.Ore += origin.OreBonus;
        state.Sect.Resources.Herb += origin.HerbBonus;
        state.Sect.Resources.ManualScroll += origin.ManualScrollBonus;
        state.Sect.Resources.BreakthroughPills += origin.PillBonus;
        state.Sect.Resources.Reputation += origin.ReputationBonus;

        var tMods = ctx.GetActiveTalentModifiers(state);
        if (tMods.StartingScrollBonus > 0)
        {
            state.Sect.Resources.ManualScroll += tMods.StartingScrollBonus;
        }
        ctx.SyncSectTalentCombatBonuses(state);

        if (origin.StartingLibraryLevel > 1 && state.Sect.Halls.TryGetValue("LibraryHall", out var lib))
        {
            lib.Level = Math.Max(lib.Level, origin.StartingLibraryLevel);
            var libTile = state.Sect.MountainGrid.GetTile(2, 2);
            if (libTile is not null && libTile.BuildingDefId is null)
            {
                libTile.BuildingDefId = "LibraryHall";
                libTile.Level = lib.Level;
            }
            ctx.Mountain.SyncHallsFromGrid(state);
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

        ctx.Diplomacy.UpdateSectTier(state);
        state.World.ChronicleLog.Clear();
        var talentNames = state.Sect.SelectedTalentIds
            .Select(id => narrativeCatalog.TryGetTalent(id)?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        var talentSuffix = talentNames.Count > 0 ? $"（天賦：{string.Join(" · ", talentNames)}）" : "";
        CampaignSharedContext.AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】以《{origin.Name}》開宗立派——{origin.Tagline}！{talentSuffix}");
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

    public IReadOnlyList<DiscipleState> GenerateStarterDisciplePool(int seed, int count = CampaignEngine.StarterDraftPoolSize)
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

        CombatTag[] GetRoleTags(RoleTemplate role) => role switch
        {
            RoleTemplate.Vanguard => [CombatTag.Guard, CombatTag.GuardBreak, CombatTag.Counter, CombatTag.Shield],
            RoleTemplate.Striker => [CombatTag.Combo, CombatTag.Burst, CombatTag.GuardBreak, CombatTag.Bleed],
            RoleTemplate.Assassin => [CombatTag.Bleed, CombatTag.Poison, CombatTag.Combo, CombatTag.Burst],
            _ => [CombatTag.Sustain, CombatTag.Guard, CombatTag.GuardBreak, CombatTag.Shield]
        };

        string PickBasicActive(RoleTemplate role)
        {
            var preferredTags = GetRoleTags(role);
            var basics = ctx.BattleCatalog.ActiveSkills.Where(s => s.Tier == MartialTier.Basic).ToList();
            var matched = basics.Where(s => s.Tags.Any(preferredTags.Contains)).Select(s => s.Id).ToList();
            if (matched.Count > 0) return matched[rng.Next(matched.Count)];
            if (basics.Count > 0) return basics[rng.Next(basics.Count)].Id;
            return ctx.BattleCatalog.ActiveSkills[0].Id;
        }

        string PickBasicInternal(RoleTemplate role)
        {
            var preferredTags = GetRoleTags(role);
            var basics = ctx.BattleCatalog.InternalArts.Where(s => s.Tier == MartialTier.Basic).ToList();
            var matched = basics.Where(s => s.Tags.Any(preferredTags.Contains)).Select(s => s.Id).ToList();
            if (matched.Count > 0) return matched[rng.Next(matched.Count)];
            if (basics.Count > 0) return basics[rng.Next(basics.Count)].Id;
            return ctx.BattleCatalog.InternalArts[0].Id;
        }

        string PickBasicPassive(RoleTemplate role)
        {
            var preferredTags = GetRoleTags(role);
            var basics = ctx.BattleCatalog.PassiveRules.Where(s => s.Tier == MartialTier.Basic).ToList();
            var matched = basics.Where(s => s.Tags.Any(preferredTags.Contains)).Select(s => s.Id).ToList();
            if (matched.Count > 0) return matched[rng.Next(matched.Count)];
            if (basics.Count > 0) return basics[rng.Next(basics.Count)].Id;
            return ctx.BattleCatalog.PassiveRules[0].Id;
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
            var traitIds = ctx.ProgCatalog.Traits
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
            var picked = draftedDisciples.Take(CampaignEngine.StarterDraftPickCount).ToList();
            var normalized = new List<DiscipleState>(picked.Count);
            for (var i = 0; i < picked.Count; i++)
            {
                var src = picked[i];
                var defaultActive = ctx.BattleCatalog.ActiveSkills.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                                    ?? ctx.BattleCatalog.ActiveSkills[0].Id;
                var defaultInternal = ctx.BattleCatalog.InternalArts.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                                      ?? ctx.BattleCatalog.InternalArts[0].Id;
                var defaultPassive = ctx.BattleCatalog.PassiveRules.FirstOrDefault(s => s.Tier == MartialTier.Basic)?.Id
                                     ?? ctx.BattleCatalog.PassiveRules[0].Id;
                var actId = string.IsNullOrWhiteSpace(src.Loadout.ActiveSkillId) ? defaultActive : src.Loadout.ActiveSkillId;
                var intId = string.IsNullOrWhiteSpace(src.Loadout.InternalArtId) ? defaultInternal : src.Loadout.InternalArtId;
                var pasId = string.IsNullOrWhiteSpace(src.Loadout.PassiveRuleId) ? defaultPassive : src.Loadout.PassiveRuleId;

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

        ctx.SyncSectTalentCombatBonuses(state);
        state.World.ChronicleLog.Clear();
        var talentNames = state.Sect.SelectedTalentIds
            .Select(id => narrativeCatalog.TryGetTalent(id)?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        var talentSuffix = talentNames.Count > 0 ? $"（天賦：{string.Join(" · ", talentNames)}）" : "";
        var rosterNames = string.Join("、", state.Disciples.Select(d => d.Name));
        CampaignSharedContext.AddChronicle(state, $"第 1 年 1 月上旬：【{state.Sect.Name}】以《{origin.Name}》開宗立派——{origin.Tagline}！{talentSuffix}（開山弟子：{rosterNames}）");
        return state;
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
        var setup = ctx.BattleAdapter.CompileSetup(state, picks, playerFormationId, offer.EnemyTeam, seed);
        var result = new BattleSimulation(ctx.BattleCatalog, setup).RunToCompletion();
        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        ctx.Diplomacy.UpdateSectTier(state);
        CheckCrisisTrigger(state);
        CampaignSharedContext.AddChronicle(state, $"【快算戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
        return outcome with { PlayerSlots = setup.PlayerSlots };
    }

    public BattleCampaignOutcome CompleteLiveMissionBattle(
        GameState state,
        MissionOfferState offer,
        IReadOnlyList<BattleSlotPick> picks,
        BattleResult result)
    {
        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, offer.Reward, offer.FactionId, offer.IsLethal, new Random(result.Seed), offer.VictoryRelationDelta, offer.DefeatRelationDelta, offer.RecommendedPower);
        offer.Completed = true;
        state.World.CompletedMissionsCount++;
        ctx.Diplomacy.UpdateSectTier(state);
        CheckCrisisTrigger(state);
        CampaignSharedContext.AddChronicle(state, $"【實戰戰報】{offer.Title}：{(outcome.Victory ? "大勝" : "失利")}（{result.DurationSeconds:F1}s）。");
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
        CampaignSharedContext.AddChronicle(state, msg);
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

        var waveDef = ctx.WorldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == crisis.CurrentWave);
        var seed = seedOverride ?? DeterministicSeed.Derive(state.CampaignSeed, "crisis_battle", crisis.CurrentWave);
        BattleResult result;
        if (liveResult is not null)
        {
            result = liveResult;
        }
        else
        {
            var setup = ctx.BattleAdapter.CompileSetup(state, picks, playerFormationId, waveDef.EnemyTeam, seed);
            result = new BattleSimulation(ctx.BattleCatalog, setup).RunToCompletion();
        }

        var crisisFactionId = string.IsNullOrEmpty(ctx.WorldCatalog.EndgameCrisis.FactionId)
            ? CampaignEngine.CrimsonAllianceFactionId
            : ctx.WorldCatalog.EndgameCrisis.FactionId;
        var outcome = ctx.BattleAdapter.ApplyOutcome(state, picks, result, waveDef.Reward, crisisFactionId, waveDef.IsLethal, new Random(seed), recommendedPower: waveDef.RecommendedPower);
        if (outcome.Victory)
        {
            if (crisis.CurrentWave >= crisis.MaxWaves)
            {
                crisis.Resolved = true;
                crisis.Victory = true;
                crisis.Active = false;
                state.Sect.Tier = SectTier.AllianceLeader;
                state.Clock.Phase = CampaignPhase.GameOver;
                CampaignSharedContext.AddChronicle(state, $"【史詩結局】恭喜！【{state.Sect.Name}】擊潰赤血教全部三波主力，榮登武林盟主！");
            }
            else
            {
                crisis.CurrentWave++;
                crisis.DecadesRemaining = ctx.WorldCatalog.EndgameCrisis.WaveCountdownDecades;
                CampaignSharedContext.AddChronicle(state, $"擊退【{waveDef.Title}】！下一波將於 {crisis.DecadesRemaining} 旬內來襲。");
            }
        }
        else
        {
            CampaignSharedContext.AddChronicle(state, $"未能擋下【{waveDef.Title}】，請休整增強戰力後再戰！");
        }

        return outcome;
    }

    public DecadeResolutionReport AdvanceDecade(GameState state, NarrativeCatalog? narrativeCatalog = null)
    {
        var logs = new List<string>();
        var infHall = state.Sect.Halls["InfirmaryHall"];

        var mBonus = ctx.Mountain.EvaluateMountainBonuses(state);
        var tMods = ctx.GetActiveTalentModifiers(state);
        var realmExpBase = ctx.Economy.ComputeRealmExpBase(state);
        var skillExpBase = ctx.Economy.ComputeSkillExpBase(state);

        // Disciple scheduled actions & injury ticking
        foreach (var disc in state.Disciples.Where(d => d.InjuryStatus != InjuryStatus.Dead))
        {
            if (disc.InjuryStatus != InjuryStatus.Healthy)
            {
                var recovery = 1 + (infHall.Level >= 2 ? 1 : 0) + ctx.GetHallHeadExtraInjuryRecovery(state, "InfirmaryHall") + mBonus.ExtraInjuryRecovery + tMods.InjuryRecoveryBonus;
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
                var r = ctx.ProgService.CultivateRealm(state, disc.Id, realmExpBase);
                if (r.Success) logs.Add(r.Message);
            }
            else if (disc.ScheduledActivity == DiscipleActivity.TrainSkill)
            {
                var skillId = disc.ScheduledSkillId ?? disc.Loadout.ActiveSkillId;
                if (disc.LearnedSkills.TryGetValue(skillId, out var m) && m.Level < ctx.ProgCatalog.MaxMasteryLevel)
                {
                    var r = ctx.ProgService.TrainSkill(state, disc.Id, skillId, skillExpBase);
                    if (r.Success) logs.Add(r.Message);
                }
            }
        }

        // Hall income per decade (scaled by construction state + feng-shui synergies + hall duty)
        var (dutySilver, dutyOre, dutyHerb, dutyRep, dutyCount) = ctx.Economy.ComputeHallDutyTotals(state);
        var (silverGain, oreGain, herbGain) = ctx.Economy.ComputeDecadeIncome(state, mBonus);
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
            var rules = ctx.WorldCatalog.EconomyRules;
            var priorArrears = Math.Max(0, state.Sect.Resources.SalaryArrears);
            var totalDue = EconomyBalanceHelper.ComputeTotalSalaryDue(state, rules);
            var paid = Math.Min(state.Sect.Resources.Silver, totalDue);
            state.Sect.Resources.Silver -= paid;
            var shortfall = Math.Max(0, totalDue - paid);
            state.Sect.Resources.SalaryArrears = shortfall;

            if (shortfall > 0)
            {
                var repPenalty = Math.Min(state.Sect.Resources.Reputation, rules.ArrearsReputationPenaltyPerMonth);
                state.Sect.Resources.Reputation -= repPenalty;
                logs.Add($"【欠薪警示】月結應發俸祿 {totalDue} 銀兩，實發 {paid} 銀兩，積欠 {shortfall} 銀兩！（聲望 -{repPenalty}，下月修煉效率 -{(int)Math.Round(rules.ArrearsTrainingEfficiencyPenaltyRate * 100)}%）");
            }
            else if (priorArrears > 0)
            {
                logs.Add($"【月結】發放核心弟子俸祿並清償舊欠共 -{paid} 銀兩，門下士氣恢復！");
            }
            else
            {
                logs.Add($"【月結】發放核心弟子俸祿 -{paid} 銀兩。");
            }

            if (state.World.Branches.Count > 0)
            {
                var (brSilver, brRep, harassedCount, alliedCount) = EconomyBalanceHelper.ComputeAllBranchesMonthlyNet(state, rules);
                state.Sect.Resources.Silver += brSilver;
                state.Sect.Resources.Reputation += brRep;
                var statusNote = harassedCount > 0
                    ? $"（其中 {harassedCount} 處因交惡受阻減產）"
                    : alliedCount > 0
                        ? $"（含 {alliedCount} 處盟友護持增產）"
                        : "";
                logs.Add($"【分舵淨貢】{state.World.Branches.Count} 處分舵扣除維持費後淨入 +{brSilver} 銀兩、+{brRep} 聲望{statusNote}。");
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

            var mainHallRep = ctx.Economy.ComputeMainHallMonthlyReputationBonus(state);
            if (mainHallRep > 0)
            {
                state.Sect.Resources.Reputation += mainHallRep;
                logs.Add($"【議事殿堂主】掌理宗務得宜，本月額外聲望 +{mainHallRep}。");
            }

            ctx.Diplomacy.AdvanceLivingWorldMonth(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "living_world", state.Clock.Year, state.Clock.Month),
                logs);

            if (ctx.Diplomacy.UpdateSectTier(state))
            {
                logs.Add($"【門派晉升】恭喜！【{state.Sect.Name}】晉升為【{CampaignEngine.GetSectTierDisplayName(state.Sect.Tier)}】！");
            }

            ctx.Diplomacy.RefreshMissionOffers(
                state,
                DeterministicSeed.CreateRng(state.CampaignSeed, "missions", state.Clock.Year, state.Clock.Month, state.Clock.Decade));
            ctx.Diplomacy.RefreshRecruitCandidates(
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

        foreach (var l in logs) CampaignSharedContext.AddChronicle(state, l);

        // Slice 7: 60% chance to trigger a branching Qiyu event each decade (isolated sub-stream)
        string? triggeredQiyuTitle = null;
        if (narrativeCatalog is not null && state.Clock.Phase != CampaignPhase.GameOver && state.World.PendingQiyuEventId is null)
        {
            var qiyuRng = DeterministicSeed.CreateRng(state.CampaignSeed, "qiyu_decade", finishedYear, finishedMonth, finishedDecade);
            if (qiyuRng.Next(0, 100) < 60)
            {
                var qiyu = ctx.Qiyu.TryTriggerRandomQiyu(state, narrativeCatalog, qiyuRng);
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
            ReadyBreakthroughCount: ctx.Economy.CountReadyBreakthroughs(state),
            TriggeredQiyuTitle: triggeredQiyuTitle);
    }


    public void CheckCrisisTrigger(GameState state)
    {
        if (state.World.Crisis is null || state.World.Crisis.Active || state.World.Crisis.Resolved) return;
        if (state.Sect.Resources.Reputation >= ctx.WorldCatalog.EndgameCrisis.TriggerReputation
            || state.Clock.Year >= ctx.WorldCatalog.EndgameCrisis.TriggerYear)
        {
            state.World.Crisis.Active = true;
            CampaignSharedContext.AddChronicle(state, $"【警報】{state.World.Crisis.Name}爆發！赤血教大軍壓境！");
        }
    }

}
