using JiaHu.Core.Bridge;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

internal sealed class CampaignSharedContext(
    GameCatalog battleCatalog,
    ProgressionCatalog progCatalog,
    WorldCatalog worldCatalog,
    DiscipleProgressionService progService,
    BattleAdapter battleAdapter)
{
    public const int MaxChronicleEntries = 80;

    public GameCatalog BattleCatalog { get; } = battleCatalog;
    public ProgressionCatalog ProgCatalog { get; } = progCatalog;
    public WorldCatalog WorldCatalog { get; } = worldCatalog;
    public DiscipleProgressionService ProgService { get; } = progService;
    public BattleAdapter BattleAdapter { get; } = battleAdapter;

    public EquipmentExpansionCatalog? EquipmentExpansion { get; set; }
    public ConstructionCatalog? ConstructionCatalog { get; set; }
    public NarrativeCatalog? NarrativeCatalog { get; set; }

    public MountainConstructionService Mountain { get; set; } = null!;
    public SectHallScheduleService Schedule { get; set; } = null!;
    public SectManagementService Management { get; set; } = null!;
    public EquipmentCraftingService Crafting { get; set; } = null!;
    public AlchemyAndManualService Alchemy { get; set; } = null!;
    public WorldDiplomacyService Diplomacy { get; set; } = null!;
    public QiyuEventService Qiyu { get; set; } = null!;
    public CampaignCreationService Creation { get; set; } = null!;
    public CampaignBattleAndGuideService BattleGuide { get; set; } = null!;
    public CampaignTurnOrchestrator Turns { get; set; } = null!;

    public string CrisisFactionId => WorldCatalog.EndgameCrisis.FactionId;

    public SectTalentModifiers GetActiveTalentModifiers(GameState state)
    {
        if (NarrativeCatalog is null || state.Sect.SelectedTalentIds.Count == 0)
            return SectTalentModifiers.Empty;

        double activePower = 0, maxHp = 0, defRate = 0, silverIncome = 0, realmExp = 0, skillExp = 0, buildDiscount = 0;
        int startScroll = 0, pillHerbDisc = 0, injuryBonus = 0, craftOreDisc = 0, extraAffix = 0, giftRel = 0, exchDisc = 0, monthlyRep = 0;

        foreach (var id in state.Sect.SelectedTalentIds.Distinct(StringComparer.Ordinal))
        {
            var t = NarrativeCatalog.TryGetTalent(id);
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
        ProgService.SetSectTalentCombatBonuses(mods.ActiveSkillPowerBonusRate, mods.MaxHpBonusRate, mods.DefBonusRate);
    }

    public double GetMatchingHallHeadTraitBonus(string hallId, DiscipleState head)
    {
        var hallDef = WorldCatalog.Halls.FirstOrDefault(h => h.Id == hallId);
        if (hallDef is null || string.IsNullOrEmpty(hallDef.PreferredTraitId)) return 0.0;
        if (!head.TraitIds.Contains(hallDef.PreferredTraitId)) return 0.0;

        var trait = ProgCatalog.GetTrait(hallDef.PreferredTraitId);
        return trait.ProgressionMod.HallOutputBonusRate > 0
            ? trait.ProgressionMod.HallOutputBonusRate
            : 0.20;
    }

    public double GetHallHeadBonusMultiplier(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return 1.0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        if (head is null || head.InjuryStatus == InjuryStatus.Dead) return 1.0;
        var bonus = GetMatchingHallHeadTraitBonus(hallId, head);
        return 1.0 + 0.1 + bonus;
    }

    public bool HallHeadHasCraftDoubleAffixBonus(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return false;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        return head is not null
               && head.InjuryStatus != InjuryStatus.Dead
               && head.TraitIds.Any(tid => ProgCatalog.GetTrait(tid).ProgressionMod.BoostsCraftDoubleAffixWhenHallHead);
    }

    public int GetHallHeadExtraInjuryRecovery(GameState state, string hallId)
    {
        var headId = state.Sect.Halls.GetValueOrDefault(hallId)?.HeadDiscipleId;
        if (headId is null) return 0;
        var head = state.Disciples.FirstOrDefault(d => d.Id == headId);
        if (head is null || head.InjuryStatus == InjuryStatus.Dead) return 0;
        return head.TraitIds.Sum(tid => ProgCatalog.GetTrait(tid).ProgressionMod.ExtraHallHeadInjuryRecovery);
    }

    public static void AddChronicle(GameState state, string message)
    {
        state.World.ChronicleLog.Insert(0, message);
        if (state.World.ChronicleLog.Count > MaxChronicleEntries)
        {
            state.World.ChronicleLog.RemoveAt(state.World.ChronicleLog.Count - 1);
        }
    }
}
