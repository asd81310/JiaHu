using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;

namespace JiaHu.Core.Progression;

public enum DiscipleActivity
{
    TrainRealm,
    TrainSkill,
    HallDuty,
    Recuperate
}

public sealed class CampaignClockState
{
    public int Year { get; set; } = 1;
    public int Month { get; set; } = 1;
    public int Decade { get; set; } = 1;
    public CampaignPhase Phase { get; set; } = CampaignPhase.AssignPhase;

    public void Normalize()
    {
        Year = Math.Max(1, Year);
        Month = Math.Clamp(Month, 1, 12);
        Decade = Math.Clamp(Decade, 1, 3);
    }
}

public sealed class SectResources
{
    public int Silver { get; set; }
    public int Ore { get; set; }
    public int Herb { get; set; }
    public int ManualScroll { get; set; }
    public int BreakthroughPills { get; set; }
    public int Reputation { get; set; }
    public int OuterDisciples { get; set; }
    public int SalaryArrears { get; set; }

    public void Normalize()
    {
        if (Silver < 0) Silver = 0;
        if (Ore < 0) Ore = 0;
        if (Herb < 0) Herb = 0;
        if (ManualScroll < 0) ManualScroll = 0;
        if (BreakthroughPills < 0) BreakthroughPills = 0;
        if (Reputation < 0) Reputation = 0;
        if (OuterDisciples < 0) OuterDisciples = 0;
        if (SalaryArrears < 0) SalaryArrears = 0;
    }
}

public sealed class HallState
{
    public string HallId { get; set; } = "";
    public int Level { get; set; } = 1;
    public string? HeadDiscipleId { get; set; }
}

public sealed class EquipmentItemState
{
    public string InstanceId { get; set; } = "";
    public string EquipmentDefId { get; set; } = "";
    public string? CustomName { get; set; }
    public ItemRarity? RolledRarity { get; set; }
    public List<string> AffixIds { get; set; } = [];
    public int EnhanceLevel { get; set; }

    public void Normalize()
    {
        InstanceId ??= "";
        EquipmentDefId ??= "";
        AffixIds = (AffixIds ?? []).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
        if (EnhanceLevel < 0) EnhanceLevel = 0;
    }
}

public sealed class SectState
{
    public string Name { get; set; } = "";
    public string OriginId { get; set; } = "ori_orthodox";
    public List<string> SelectedTalentIds { get; set; } = [];
    public SectTier Tier { get; set; } = SectTier.Unranked;
    public SectResources Resources { get; set; } = new();
    public Dictionary<string, HallState> Halls { get; set; } = new(StringComparer.Ordinal);
    public List<string> UnlockedManualIds { get; set; } = [];
    public List<EquipmentItemState> InventoryItems { get; set; } = [];
    public List<ActiveSkillDef> CustomActiveSkills { get; set; } = [];
    public List<string> ForgedLegendaryIds { get; set; } = [];
    public SectGridState MountainGrid { get; set; } = new();

    public void Normalize(IList<string>? warnings = null)
    {
        Name ??= "";
        if (string.IsNullOrWhiteSpace(OriginId)) OriginId = "ori_orthodox";
        Resources ??= new();
        Resources.Normalize();

        SelectedTalentIds = (SelectedTalentIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList();
        UnlockedManualIds = (UnlockedManualIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList();
        ForgedLegendaryIds = (ForgedLegendaryIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList();
        CustomActiveSkills = (CustomActiveSkills ?? []).Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id)).ToList();

        var rawItems = InventoryItems ?? [];
        var validItems = new List<EquipmentItemState>(rawItems.Count);
        foreach (var item in rawItems)
        {
            if (item is null)
            {
                warnings?.Add("倉庫包含空白裝備項目，已自動略過。");
                continue;
            }
            item.Normalize();
            validItems.Add(item);
        }
        InventoryItems = validItems;

        var normalizedHalls = new Dictionary<string, HallState>(StringComparer.Ordinal);
        if (Halls is not null)
        {
            foreach (var (key, hall) in Halls)
            {
                if (hall is null || string.IsNullOrWhiteSpace(key)) continue;
                hall.HallId = string.IsNullOrWhiteSpace(hall.HallId) ? key : hall.HallId;
                hall.Level = Math.Max(0, hall.Level);
                normalizedHalls[key] = hall;
            }
        }
        Halls = normalizedHalls;

        MountainGrid ??= new();
        if (MountainGrid.Width <= 0) MountainGrid.Width = 6;
        if (MountainGrid.Height <= 0) MountainGrid.Height = 4;
        var validTiles = new List<SectTileState>();
        if (MountainGrid.Tiles is not null)
        {
            foreach (var tile in MountainGrid.Tiles)
            {
                if (tile is null) continue;
                if (string.IsNullOrWhiteSpace(tile.BuildingDefId)) tile.BuildingDefId = null;
                tile.Level = tile.BuildingDefId is null ? 0 : Math.Max(1, tile.Level);
                validTiles.Add(tile);
            }
        }
        MountainGrid.Tiles = validTiles;
    }
}

public sealed class SkillMasteryState
{
    public string SkillId { get; set; } = "";
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
}

public sealed class DiscipleLoadout
{
    public RoleTemplate Role { get; set; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; set; } = "";
    public string InternalArtId { get; set; } = "";
    public string PassiveRuleId { get; set; } = "";
    public TacticCondition Tactic { get; set; } = TacticCondition.Default;
}

public sealed class DiscipleState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string RealmId { get; set; } = "realm_1";
    public int RealmExp { get; set; }
    public double Potential { get; set; } = 1.0;

    public double MaxHp { get; set; } = 100;
    public double Atk { get; set; } = 15;
    public double Def { get; set; } = 10;
    public double Speed { get; set; } = 50;
    public double MaxGuard { get; set; } = 100;
    public double MaxQi { get; set; } = 100;

    public InjuryStatus InjuryStatus { get; set; } = InjuryStatus.Healthy;
    public int InjuryDecadesLeft { get; set; }

    public List<string> TraitIds { get; set; } = [];
    public Dictionary<string, SkillMasteryState> LearnedSkills { get; set; } = new(StringComparer.Ordinal);

    public EquipmentItemState? WeaponInstance { get; set; }
    public EquipmentItemState? ArmorInstance { get; set; }

    public string? AssignedHallId { get; set; }
    public DiscipleActivity ScheduledActivity { get; set; } = DiscipleActivity.TrainRealm;
    public string? ScheduledSkillId { get; set; }
    public DiscipleLoadout Loadout { get; set; } = new();

    public void Normalize(IList<string>? warnings = null)
    {
        Id ??= "";
        Name ??= "";
        Title ??= "";
        if (string.IsNullOrWhiteSpace(RealmId)) RealmId = "realm_1";
        if (RealmExp < 0) RealmExp = 0;
        if (InjuryDecadesLeft < 0) InjuryDecadesLeft = 0;

        Potential = SanitizePositive(Potential, 1.0);
        MaxHp = SanitizePositive(MaxHp, 100.0);
        Atk = SanitizePositive(Atk, 15.0);
        Def = SanitizeNonNegative(Def, 0.0);
        Speed = SanitizePositive(Speed, 50.0);
        MaxGuard = SanitizePositive(MaxGuard, 100.0);
        MaxQi = SanitizePositive(MaxQi, 100.0);

        TraitIds = (TraitIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList();

        var normalizedSkills = new Dictionary<string, SkillMasteryState>(StringComparer.Ordinal);
        if (LearnedSkills is not null)
        {
            foreach (var (key, mastery) in LearnedSkills)
            {
                if (mastery is null || string.IsNullOrWhiteSpace(key))
                {
                    warnings?.Add($"弟子【{Name}】包含無效武學熟練紀錄，已自動略過。");
                    continue;
                }
                mastery.SkillId = string.IsNullOrWhiteSpace(mastery.SkillId) ? key : mastery.SkillId;
                mastery.Level = Math.Max(1, mastery.Level);
                mastery.Exp = Math.Max(0, mastery.Exp);
                normalizedSkills[key] = mastery;
            }
        }
        LearnedSkills = normalizedSkills;

        WeaponInstance?.Normalize();
        ArmorInstance?.Normalize();

        Loadout ??= new();
        Loadout.ActiveSkillId ??= "";
        Loadout.InternalArtId ??= "";
        Loadout.PassiveRuleId ??= "";
    }

    internal static double SanitizePositive(double value, double fallback) =>
        double.IsFinite(value) && value > 0 ? value : fallback;

    internal static double SanitizeNonNegative(double value, double fallback) =>
        double.IsFinite(value) && value >= 0 ? value : fallback;
}

public sealed class FactionState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Alignment { get; set; } = "";
    public SectTier Tier { get; set; } = SectTier.ThirdRate;
    public string StyleTag { get; set; } = "";
    public int Power { get; set; }
    public int Relation { get; set; }
    public bool Defeated { get; set; }
    public string Description { get; set; } = "";
}

public sealed class MissionOfferState
{
    public string OfferId { get; set; } = "";
    public string TemplateId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string FactionId { get; set; } = "";
    public int RecommendedPower { get; set; }
    public bool IsLethal { get; set; }
    public int VictoryRelationDelta { get; set; } = -15;
    public int DefeatRelationDelta { get; set; } = -5;
    public bool Completed { get; set; }
    public TeamPresetDef EnemyTeam { get; set; } = new();
    public MissionRewardSpec Reward { get; set; } = new();
}

public sealed class RecruitCandidateState
{
    public string CandidateId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public double Potential { get; set; } = 1.0;
    public double MaxHp { get; set; } = 100;
    public double Atk { get; set; } = 15;
    public double Def { get; set; } = 10;
    public double Speed { get; set; } = 50;
    public double MaxGuard { get; set; } = 100;
    public List<string> TraitIds { get; set; } = [];
    public RoleTemplate Role { get; set; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; set; } = "";
    public string InternalArtId { get; set; } = "";
    public string PassiveRuleId { get; set; } = "";
    public int HireCost { get; set; }
}

public sealed class BranchState
{
    public string BranchId { get; set; } = "";
    public string Name { get; set; } = "";
    public string FactionId { get; set; } = "";
    public string? HeadDiscipleId { get; set; }
    public int MonthlySilver { get; set; } = 90;
    public int MonthlyReputation { get; set; } = 8;
}

public sealed class EndgameCrisisState
{
    public string CrisisId { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Active { get; set; }
    public int CurrentWave { get; set; } = 1;
    public int MaxWaves { get; set; } = 3;
    public int DecadesRemaining { get; set; }
    public bool Resolved { get; set; }
    public bool Victory { get; set; }
}

public sealed class WorldState
{
    public List<FactionState> Factions { get; set; } = [];
    public List<MissionOfferState> MissionOffers { get; set; } = [];
    public List<RecruitCandidateState> RecruitCandidates { get; set; } = [];
    public List<BranchState> Branches { get; set; } = [];
    public EndgameCrisisState? Crisis { get; set; }
    public string? PendingQiyuEventId { get; set; }
    public bool ExploredThisDecade { get; set; }
    public List<string> SeenQiyuEventIds { get; set; } = [];
    public List<string> ChronicleLog { get; set; } = [];
    public int CompletedMissionsCount { get; set; }
    public int NextIdCounter { get; set; } = 100;

    public void Normalize(IList<string>? warnings = null)
    {
        Factions = (Factions ?? []).Where(f => f is not null).ToList();
        var offers = (MissionOffers ?? []).Where(m => m is not null).ToList();
        foreach (var offer in offers)
        {
            offer.EnemyTeam ??= new();
            offer.Reward ??= new();
        }
        MissionOffers = offers;

        var candidates = (RecruitCandidates ?? []).Where(c => c is not null).ToList();
        foreach (var c in candidates)
        {
            c.TraitIds ??= [];
            c.Potential = DiscipleState.SanitizePositive(c.Potential, 1.0);
            c.MaxHp = DiscipleState.SanitizePositive(c.MaxHp, 100.0);
            c.Atk = DiscipleState.SanitizePositive(c.Atk, 15.0);
            c.Def = DiscipleState.SanitizeNonNegative(c.Def, 0.0);
            c.Speed = DiscipleState.SanitizePositive(c.Speed, 50.0);
            c.MaxGuard = DiscipleState.SanitizePositive(c.MaxGuard, 100.0);
            if (c.HireCost < 0) c.HireCost = 0;
        }
        RecruitCandidates = candidates;

        var branches = (Branches ?? []).Where(b => b is not null).ToList();
        foreach (var b in branches)
        {
            if (b.MonthlySilver < 0) b.MonthlySilver = 0;
            if (b.MonthlyReputation < 0) b.MonthlyReputation = 0;
        }
        Branches = branches;

        SeenQiyuEventIds = (SeenQiyuEventIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        ChronicleLog = (ChronicleLog ?? []).Where(line => line is not null).ToList();

        if (Crisis is not null)
        {
            Crisis.CurrentWave = Math.Max(1, Crisis.CurrentWave);
            Crisis.MaxWaves = Math.Max(1, Crisis.MaxWaves);
            Crisis.DecadesRemaining = Math.Max(0, Crisis.DecadesRemaining);
        }

        if (CompletedMissionsCount < 0) CompletedMissionsCount = 0;
        if (NextIdCounter < 100)
        {
            NextIdCounter = 100;
            warnings?.Add("存檔流水號異常，已重置為 100。");
        }
    }
}

public sealed class GameState
{
    public int SchemaVersion { get; set; } = CoreInfo.SchemaVersion;
    public int CampaignSeed { get; set; }
    public CampaignClockState Clock { get; set; } = new();
    public SectState Sect { get; set; } = new();
    public List<DiscipleState> Disciples { get; set; } = [];
    public WorldState World { get; set; } = new();

    public void Normalize(IList<string>? warnings = null)
    {
        Clock ??= new();
        Sect ??= new();
        World ??= new();

        var validDisciples = new List<DiscipleState>();
        if (Disciples is not null)
        {
            foreach (var d in Disciples)
            {
                if (d is null)
                {
                    warnings?.Add("存檔弟子名冊包含空白項目，已自動略過。");
                    continue;
                }
                d.Normalize(warnings);
                validDisciples.Add(d);
            }
        }
        Disciples = validDisciples;

        Clock.Normalize();
        Sect.Normalize(warnings);
        World.Normalize(warnings);

        // Reconcile bidirectional HallState.HeadDiscipleId <-> DiscipleState.AssignedHallId links.
        var discipleIds = Disciples
            .Select(d => d.Id)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var hall in Sect.Halls.Values)
        {
            if (hall.HeadDiscipleId is not null && (hall.Level <= 0 || !discipleIds.Contains(hall.HeadDiscipleId)))
            {
                warnings?.Add($"堂口【{hall.HallId}】的堂主指派無效，已自動解除。");
                hall.HeadDiscipleId = null;
            }
        }

        foreach (var disc in Disciples)
        {
            if (string.IsNullOrWhiteSpace(disc.AssignedHallId))
            {
                disc.AssignedHallId = null;
                continue;
            }

            if (!Sect.Halls.TryGetValue(disc.AssignedHallId, out var hall) || hall.Level <= 0)
            {
                warnings?.Add($"弟子【{disc.Name}】所屬堂口不存在或未建成，已解除指派。");
                disc.AssignedHallId = null;
                continue;
            }

            if (hall.HeadDiscipleId != disc.Id)
            {
                if (hall.HeadDiscipleId is null)
                {
                    hall.HeadDiscipleId = disc.Id;
                }
                else
                {
                    warnings?.Add($"弟子【{disc.Name}】的堂主關聯與【{hall.HallId}】衝突，已自動解除。");
                    disc.AssignedHallId = null;
                }
            }
        }
    }
}

public sealed record EffectiveDiscipleStats(
    double MaxHp,
    double Atk,
    double Def,
    double Speed,
    double MaxGuard,
    double MaxQi,
    double InjuryMultiplier,
    double ActiveSkillPowerMult,
    double InternalPowerMult,
    double PassivePowerMult,
    int CombatPowerScore,
    IReadOnlyList<string> UnlockedTier3Skills,
    IReadOnlyList<string> UnlockedTier5Skills,
    IReadOnlyList<PassiveRuleDef> ExtraCombatRules);
