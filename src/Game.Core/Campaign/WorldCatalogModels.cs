using JiaHu.Core.Bridge;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Core.Campaign;

public sealed class HallDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public int MaxLevel { get; init; } = 3;
    public List<int> UpgradeSilverCosts { get; init; } = [];
    public List<int> UpgradeOreCosts { get; init; } = [];
    public double BaseEffectValue { get; init; }
    public double PerLevelEffectValue { get; init; }
    public string PreferredTraitId { get; init; } = "";
}

public sealed class FactionDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Alignment { get; init; } = "";
    public SectTier Tier { get; init; } = SectTier.ThirdRate;
    public string StyleTag { get; init; } = "";
    public int InitialRelation { get; init; }
    public int BasePower { get; init; }
    public string Description { get; init; } = "";
    public List<string> SignatureManualIds { get; init; } = [];
}

public sealed class MissionTemplateDef
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string FactionId { get; init; } = "";
    public int MinReputation { get; init; }
    public int RecommendedPower { get; init; }
    public bool IsLethal { get; init; }
    public int VictoryRelationDelta { get; init; } = -15;
    public int DefeatRelationDelta { get; init; } = -5;
    public MissionRewardSpec Reward { get; init; } = new();
    public TeamPresetDef EnemyTeam { get; init; } = new();
}

public sealed class RecruitTemplateDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public double Potential { get; init; } = 1.0;
    public double MaxHp { get; init; } = 600;
    public double Atk { get; init; } = 60;
    public double Def { get; init; } = 30;
    public double Speed { get; init; } = 50;
    public double MaxGuard { get; init; } = 100;
    public List<string> TraitIds { get; init; } = [];
    public RoleTemplate Role { get; init; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; init; } = "";
    public string InternalArtId { get; init; } = "";
    public string PassiveRuleId { get; init; } = "";
    public int HireCost { get; init; } = 220;
}

public sealed class CrisisWaveDef
{
    public int WaveNumber { get; init; }
    public string Title { get; init; } = "";
    public int RecommendedPower { get; init; }
    public bool IsLethal { get; init; }
    public MissionRewardSpec Reward { get; init; } = new();
    public TeamPresetDef EnemyTeam { get; init; } = new();
}

public sealed class EndgameCrisisDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string FactionId { get; init; } = "fac_crimson_alliance";
    public int TriggerReputation { get; init; } = 200;
    public int TriggerYear { get; init; } = 3;
    public int WaveCountdownDecades { get; init; } = 6;
    public List<CrisisWaveDef> Waves { get; init; } = [];
}

public sealed class EconomyRulesDef
{
    public int BaseSalaryPerDisciple { get; init; } = 20;
    public int ArrearsReputationPenaltyPerMonth { get; init; } = 6;
    public double ArrearsTrainingEfficiencyPenaltyRate { get; init; } = 0.25;
    public int BranchBaseEstablishSilverCost { get; init; } = 480;
    public int BranchEscalatingSilverCostPerExisting { get; init; } = 120;
    public int BranchBaseMonthlySilver { get; init; } = 70;
    public int BranchBaseMonthlyReputation { get; init; } = 6;
    public int BranchMonthlyUpkeepSilver { get; init; } = 15;
    public int BranchMinRelationToEstablish { get; init; } = 10;
    public int BranchHostileRelationThreshold { get; init; } = 0;
    public double BranchHostileTributeMultiplier { get; init; } = 0.5;
    public int BranchAllyRelationThreshold { get; init; } = 60;
    public double BranchAllyTributeMultiplier { get; init; } = 1.25;
    public int BranchCapUnranked { get; init; } = 0;
    public int BranchCapThirdRate { get; init; } = 1;
    public int BranchCapSecondRate { get; init; } = 2;
    public int BranchCapFirstRate { get; init; } = 4;
    public int BranchCapAllianceLeader { get; init; } = 8;
}

public sealed class WorldCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public EconomyRulesDef EconomyRules { get; init; } = new();
    public List<HallDef> Halls { get; init; } = [];
    public List<FactionDef> Factions { get; init; } = [];
    public List<MissionTemplateDef> MissionTemplates { get; init; } = [];
    public List<RecruitTemplateDef> RecruitTemplates { get; init; } = [];
    public EndgameCrisisDef EndgameCrisis { get; init; } = new();

    private Dictionary<string, HallDef>? _hallMap;
    private Dictionary<string, FactionDef>? _factionMap;

    public HallDef GetHall(string id) => (_hallMap ??= Halls.ToDictionary(x => x.Id))[id];
    public FactionDef GetFaction(string id) => (_factionMap ??= Factions.ToDictionary(x => x.Id))[id];

    public void RebuildIndexes()
    {
        _hallMap = Halls.ToDictionary(x => x.Id);
        _factionMap = Factions.ToDictionary(x => x.Id);
    }
}
