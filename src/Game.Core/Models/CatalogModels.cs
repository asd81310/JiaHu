namespace JiaHu.Core.Models;

public sealed class DiscipleTemplateDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public double MaxHp { get; init; } = 600;
    public double Atk { get; init; } = 60;
    public double Def { get; init; } = 30;
    public double Speed { get; init; } = 50;
    public double MaxGuard { get; init; } = 100;
    public double MaxQi { get; init; } = 100;
    public RoleTemplate DefaultRole { get; init; } = RoleTemplate.Striker;
    public string DefaultActiveSkillId { get; init; } = "";
    public string DefaultInternalArtId { get; init; } = "";
    public string DefaultPassiveRuleId { get; init; } = "";
}

public sealed class SlotAssignment
{
    public string DiscipleId { get; set; } = "";
    public int Row { get; set; }
    public int Col { get; set; }
    public RoleTemplate Role { get; set; } = RoleTemplate.Striker;
    public string ActiveSkillId { get; set; } = "";
    public string InternalArtId { get; set; } = "";
    public string PassiveRuleId { get; set; } = "";
    public TacticCondition Tactic { get; set; } = TacticCondition.Default;

    public SlotAssignment Clone() => new()
    {
        DiscipleId = DiscipleId,
        Row = Row,
        Col = Col,
        Role = Role,
        ActiveSkillId = ActiveSkillId,
        InternalArtId = InternalArtId,
        PassiveRuleId = PassiveRuleId,
        Tactic = Tactic
    };
}

public sealed class TeamPresetDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string FormationId { get; init; } = "";
    public double StatScale { get; init; } = 1.0;
    public List<SlotAssignment> Slots { get; init; } = [];
}

public sealed class StageDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string DifficultyLabel { get; init; } = "";
    public string Description { get; init; } = "";
    public TeamPresetDef EnemyTeam { get; init; } = new();
}

public sealed class CombatScalingDef
{
    public double BleedBasePerStack { get; init; } = 14.0;
    public double PoisonBasePerStack { get; init; } = 11.0;
    public double InternalInjuryBasePerStack { get; init; } = 28.0;
    public double CommanderSwordsBaseDamage { get; init; } = 120.0;
    public double CommanderSwordsBaseGuardDamage { get; init; } = 40.0;
    public double CommanderBellBaseHeal { get; init; } = 180.0;
    public double CommanderBellBaseGuardRestore { get; init; } = 60.0;
    public double ReferenceAtk { get; init; } = 68.0;
    public double ReferenceMaxHp { get; init; } = 650.0;
    public double DotAtkScalingWeight { get; init; } = 0.75;
    public double HealShieldHpScalingWeight { get; init; } = 0.75;
    public double CommanderPowerScalingWeight { get; init; } = 1.0;
}

public sealed class GameCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public CombatScalingDef CombatScaling { get; init; } = new();
    public List<ActiveSkillDef> ActiveSkills { get; init; } = [];
    public List<InternalArtDef> InternalArts { get; init; } = [];
    public List<PassiveRuleDef> PassiveRules { get; init; } = [];
    public List<FormationDef> Formations { get; init; } = [];
    public List<DiscipleTemplateDef> Disciples { get; init; } = [];
    public List<TeamPresetDef> PlayerPresets { get; init; } = [];
    public List<StageDef> Stages { get; init; } = [];

    private Dictionary<string, ActiveSkillDef>? _activeMap;
    private Dictionary<string, InternalArtDef>? _internalMap;
    private Dictionary<string, PassiveRuleDef>? _passiveMap;
    private Dictionary<string, FormationDef>? _formationMap;
    private Dictionary<string, DiscipleTemplateDef>? _discipleMap;

    public ActiveSkillDef GetActiveSkill(string id) =>
        (_activeMap ??= ActiveSkills.ToDictionary(x => x.Id))[id];

    public ActiveSkillDef? TryGetActiveSkill(string id) =>
        (_activeMap ??= ActiveSkills.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public InternalArtDef GetInternalArt(string id) =>
        (_internalMap ??= InternalArts.ToDictionary(x => x.Id))[id];

    public InternalArtDef? TryGetInternalArt(string id) =>
        (_internalMap ??= InternalArts.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public PassiveRuleDef GetPassiveRule(string id) =>
        (_passiveMap ??= PassiveRules.ToDictionary(x => x.Id))[id];

    public PassiveRuleDef? TryGetPassiveRule(string id) =>
        (_passiveMap ??= PassiveRules.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public FormationDef GetFormation(string id) =>
        (_formationMap ??= Formations.ToDictionary(x => x.Id))[id];

    public FormationDef? TryGetFormation(string id) =>
        (_formationMap ??= Formations.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public DiscipleTemplateDef GetDisciple(string id) =>
        (_discipleMap ??= Disciples.ToDictionary(x => x.Id))[id];

    public void RebuildIndexes()
    {
        _activeMap = ActiveSkills.ToDictionary(x => x.Id);
        _internalMap = InternalArts.ToDictionary(x => x.Id);
        _passiveMap = PassiveRules.ToDictionary(x => x.Id);
        _formationMap = Formations.ToDictionary(x => x.Id);
        _discipleMap = Disciples.ToDictionary(x => x.Id);
    }
}
