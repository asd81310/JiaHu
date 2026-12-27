using JiaHu.Core.Common;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class CampaignCreationService(CampaignSharedContext ctx)
{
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
                RoleTemplate.Vanguard => (rng.Next(660, 741), rng.Next(54, 65), rng.Next(32, 41), rng.Next(45, 53), rng.Next(110, 126)),
                RoleTemplate.Striker => (rng.Next(560, 621), rng.Next(66, 75), rng.Next(24, 31), rng.Next(54, 62), rng.Next(90, 103)),
                RoleTemplate.Assassin => (rng.Next(510, 571), rng.Next(65, 74), rng.Next(21, 28), rng.Next(58, 67), rng.Next(80, 93)),
                _ => (rng.Next(580, 651), rng.Next(56, 65), rng.Next(27, 34), rng.Next(51, 59), rng.Next(94, 107))
            };

            var potential = Math.Round(0.95 + rng.NextDouble() * 0.40, 2);
            var traitIds = ctx.ProgCatalog.Traits.OrderBy(_ => rng.Next()).Take(2).Select(t => t.Id).ToList();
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
}
