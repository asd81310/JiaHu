using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

internal sealed class BattlePrepCoordinator(
    GameCatalog catalog,
    ProgressionCatalog progCatalog,
    WorldCatalog worldCatalog,
    DiscipleProgressionService progService,
    BattleAdapter battleAdapter,
    Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> cardGrid,
    PrepInspectorPanel inspector,
    OptionButton stageOption,
    OptionButton formationOption,
    Label formationDescLabel,
    BattlePrepBriefBar prepBriefBar,
    HBoxContainer sandboxControlsRow,
    Button backToWorldBtn,
    Button smartDeployBtn,
    Button startStopBtn,
    Control battleModeRoot)
{
    private GameState _gameState = null!;
    private MissionOfferState? _activeMission;
    private bool _activeCrisisWave;
    private bool _isCampaignPrepMode;
    private List<BattleSlotPick>? _activeCampaignPicks;
    private readonly List<SlotAssignment> _campaignPrepSlots = [];
    private readonly List<SlotAssignment> _playerSlots = [];
    private string _playerFormationId = "";
    private int _stageIndex;
    private (TeamSide Team, int Row, int Col)? _selectedSlot;

    public bool IsCampaignPrepMode => _isCampaignPrepMode;
    public MissionOfferState? ActiveMission => _activeMission;
    public bool ActiveCrisisWave => _activeCrisisWave;
    public List<BattleSlotPick>? ActiveCampaignPicks => _activeCampaignPicks;
    public string PlayerFormationId => _playerFormationId;
    public bool HasNextSandboxStage => _stageIndex + 1 < catalog.Stages.Count;

    public void BindState(GameState state) => _gameState = state;

    public void SetStageIndex(int index)
    {
        _stageIndex = index;
        _selectedSlot = null;
    }

    public void SetPlayerFormationId(string formationId) => _playerFormationId = formationId;
    public void ClearSelection() => _selectedSlot = null;

    public void ClearActiveCampaignContext()
    {
        _activeMission = null;
        _activeCrisisWave = false;
        _activeCampaignPicks = null;
    }

    public void EnterSandboxMode(bool inBattle)
    {
        _isCampaignPrepMode = false;
        _activeMission = null;
        _activeCrisisWave = false;
        RefreshPrepView(inBattle);
    }

    public void AdvanceToNextSandboxStage()
    {
        if (_stageIndex + 1 < catalog.Stages.Count)
        {
            _stageIndex++;
            stageOption.Selected = _stageIndex;
        }
    }

    public void LoadPreset(TeamPresetDef preset)
    {
        _playerFormationId = preset.FormationId;
        formationOption.Selected = catalog.Formations.FindIndex(f => f.Id == _playerFormationId);
        _playerSlots.Clear();
        foreach (var s in preset.Slots) _playerSlots.Add(s.Clone());
        _selectedSlot = null;
        UpdateFormationDesc();
    }

    public bool OpenCampaignMissionPrep(MissionOfferState offer)
    {
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return false;

        _activeMission = offer;
        _activeCrisisWave = false;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        ApplyRecommendedFormation();
        return true;
    }

    public bool OpenCrisisWavePrep()
    {
        var crisis = _gameState.World.Crisis;
        if (crisis is null || !crisis.Active || crisis.Resolved) return false;
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return false;

        _activeMission = null;
        _activeCrisisWave = true;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        ApplyRecommendedFormation();
        return true;
    }

    public void ApplySmartDeploy(bool inBattle)
    {
        if (inBattle || !_isCampaignPrepMode) return;
        PopulateCampaignPrepSlots(BuildDefaultCampaignPicks());
        ApplyRecommendedFormation();
        RefreshPrepView(inBattle);
    }

    public void ApplyRecommendedFormation()
    {
        var recommendedId = BattleInsightAnalyzer.RecommendBestFormationId(catalog, _campaignPrepSlots);
        var idx = catalog.Formations.FindIndex(f => f.Id == recommendedId);
        if (idx >= 0)
        {
            _playerFormationId = recommendedId;
            formationOption.Selected = idx;
        }
    }

    public void PopulateCampaignPrepSlots(List<BattleSlotPick> picks)
    {
        _campaignPrepSlots.Clear();
        foreach (var p in picks)
        {
            var d = _gameState.Disciples.First(x => x.Id == p.DiscipleId);
            _campaignPrepSlots.Add(new SlotAssignment
            {
                DiscipleId = d.Id,
                Row = p.Row,
                Col = p.Col,
                Role = d.Loadout.Role,
                Tactic = d.Loadout.Tactic,
                ActiveSkillId = d.Loadout.ActiveSkillId,
                InternalArtId = d.Loadout.InternalArtId,
                PassiveRuleId = d.Loadout.PassiveRuleId
            });
        }
        startStopBtn.Text = "開始實戰演武";
    }

    public List<BattleSlotPick> BuildDefaultCampaignPicks() =>
        BattleAdapter.BuildRoleAwarePicks(_gameState, progService);

    public TeamPresetDef GetCurrentPrepEnemyTeam()
    {
        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true } c)
            return worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave).EnemyTeam;
        if (_isCampaignPrepMode && _activeMission is not null)
            return _activeMission.EnemyTeam;
        return catalog.Stages[_stageIndex].EnemyTeam;
    }

    public List<SlotAssignment> GetCurrentPrepPlayerSlots() =>
        _isCampaignPrepMode ? _campaignPrepSlots : _playerSlots;

    public void UpdateFormationDesc()
    {
        var pForm = catalog.GetFormation(_playerFormationId);
        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true } c)
        {
            var waveDef = worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave);
            var eForm = catalog.GetFormation(waveDef.EnemyTeam.FormationId);
            formationDescLabel.Text =
                $"【實戰布陣 · 大劫】{waveDef.Title}  |  我方【{pForm.Name}】：{pForm.Description}  vs  敵方【{eForm.Name}】：{eForm.Description}";
        }
        else if (_isCampaignPrepMode && _activeMission is not null)
        {
            var eForm = catalog.GetFormation(_activeMission.EnemyTeam.FormationId);
            formationDescLabel.Text =
                $"【實戰布陣 · 委託】{_activeMission.Title}  |  我方【{pForm.Name}】：{pForm.Description}  vs  敵方【{eForm.Name}】：{eForm.Description}";
        }
        else
        {
            var stage = catalog.Stages[_stageIndex];
            var eForm = catalog.GetFormation(stage.EnemyTeam.FormationId);
            formationDescLabel.Text =
                $"我方陣法【{pForm.Name}】：{pForm.Description}   |   敵方【{stage.Name} · {eForm.Name}】：{eForm.Description}";
        }
    }

    public void OnInspectorAssignmentChanged(bool inBattle)
    {
        if (_isCampaignPrepMode && _selectedSlot is { Team: TeamSide.Player } sel)
        {
            var slot = _campaignPrepSlots.FirstOrDefault(s => s.Row == sel.Row && s.Col == sel.Col);
            var disc = slot is null ? null : _gameState.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
            if (slot is not null && disc is not null)
            {
                disc.Loadout.Role = slot.Role;
                disc.Loadout.Tactic = slot.Tactic;
                disc.Loadout.ActiveSkillId = slot.ActiveSkillId;
                disc.Loadout.InternalArtId = slot.InternalArtId;
                disc.Loadout.PassiveRuleId = slot.PassiveRuleId;
            }
        }
        RefreshPrepView(inBattle);
    }

    public void OnInspectorCampaignSwapRequested(string newDiscipleId, bool inBattle)
    {
        if (!_isCampaignPrepMode || _selectedSlot is not { Team: TeamSide.Player } sel) return;
        var slot = _campaignPrepSlots.FirstOrDefault(s => s.Row == sel.Row && s.Col == sel.Col);
        var disc = _gameState.Disciples.FirstOrDefault(d => d.Id == newDiscipleId);
        if (slot is null || disc is null) return;
        slot.DiscipleId = disc.Id;
        slot.Role = disc.Loadout.Role;
        slot.Tactic = disc.Loadout.Tactic;
        slot.ActiveSkillId = disc.Loadout.ActiveSkillId;
        slot.InternalArtId = disc.Loadout.InternalArtId;
        slot.PassiveRuleId = disc.Loadout.PassiveRuleId;
        RefreshPrepView(inBattle);
        inspector.InspectCampaignDisciple(disc, slot, _campaignPrepSlots);
    }

    public void OnSlotClicked(TeamSide team, int row, int col, bool inBattle)
    {
        if (inBattle) return;

        var enemyTeam = GetCurrentPrepEnemyTeam();
        if (team == TeamSide.Enemy)
        {
            var enemySlot = enemyTeam.Slots.FirstOrDefault(s => s.Row == row && s.Col == col);
            _selectedSlot = (team, row, col);
            inspector.InspectSlot(enemySlot, readOnly: true);
            RefreshCardSelections();
            return;
        }

        var activeSlots = GetCurrentPrepPlayerSlots();
        if (_selectedSlot is { Team: TeamSide.Player } prev && (prev.Row != row || prev.Col != col))
        {
            var a = activeSlots.FirstOrDefault(s => s.Row == prev.Row && s.Col == prev.Col);
            var b = activeSlots.FirstOrDefault(s => s.Row == row && s.Col == col);
            if (a is not null)
            {
                if (b is not null)
                {
                    b.Row = prev.Row;
                    b.Col = prev.Col;
                }
                a.Row = row;
                a.Col = col;
                _selectedSlot = (TeamSide.Player, row, col);
                RefreshPrepView(inBattle);
                return;
            }
        }

        var slot = activeSlots.FirstOrDefault(s => s.Row == row && s.Col == col);
        _selectedSlot = (TeamSide.Player, row, col);
        if (_isCampaignPrepMode && slot is not null)
        {
            var disc = _gameState.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
            if (disc is not null) inspector.InspectCampaignDisciple(disc, slot, activeSlots);
            else inspector.InspectSlot(slot, readOnly: true);

            var deployedIds = _campaignPrepSlots.Select(s => s.DiscipleId).ToHashSet(StringComparer.Ordinal);
            var bench = _gameState.Disciples
                .Where(d => d.InjuryStatus != InjuryStatus.Dead && !deployedIds.Contains(d.Id))
                .Select(d => (d.Id, $"{d.Name} (戰力 {progService.ComputeEffectiveStats(d).CombatPowerScore})"))
                .ToList();
            inspector.SetSwapCandidates(bench);
        }
        else
        {
            inspector.InspectSlot(slot, readOnly: false, activeSlots);
            inspector.SetSwapCandidates([]);
        }
        RefreshCardSelections();
    }

    public void RefreshPrepView(bool inBattle)
    {
        var enemyTeam = GetCurrentPrepEnemyTeam();
        var activeSlots = GetCurrentPrepPlayerSlots();
        Dictionary<string, string>? nameOverrides = null;
        if (_isCampaignPrepMode)
        {
            nameOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var s in activeSlots)
            {
                var d = _gameState.Disciples.FirstOrDefault(x => x.Id == s.DiscipleId);
                if (d is not null) nameOverrides[s.DiscipleId] = d.Name;
            }
        }

        inspector.SetPrepContext(activeSlots, enemyTeam.Slots, nameOverrides);
        UpdateFormationDesc();
        sandboxControlsRow.Visible = !_isCampaignPrepMode;
        backToWorldBtn.Visible = _isCampaignPrepMode;
        smartDeployBtn.Visible = _isCampaignPrepMode && !inBattle;

        var previews = TargetSelector.ComputeOpeningTargetPreviews(catalog, activeSlots, enemyTeam.Slots, nameOverrides);
        var previewByAttacker = previews.ToDictionary(p => p.AttackerKey, StringComparer.Ordinal);
        var incomingCountByTarget = previews
            .GroupBy(p => p.PrimaryTargetKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        foreach (var (key, card) in cardGrid)
        {
            card.SetLiveMode(false);
            var list = key.Team == TeamSide.Player ? activeSlots : enemyTeam.Slots;
            var slot = list.FirstOrDefault(s => s.Row == key.Row && s.Col == key.Col);
            if (slot is null)
            {
                card.BindEmpty();
                continue;
            }

            if (_isCampaignPrepMode && key.Team == TeamSide.Player)
            {
                var disc = _gameState.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
                if (disc is not null) card.BindCampaignPrep(catalog, progCatalog, progService, disc, slot);
                else card.BindPrep(catalog, slot);
                ApplyPrepCoverBadge(card, slot, activeSlots);
            }
            else if (key.Team == TeamSide.Enemy)
            {
                card.BindPrep(catalog, slot, enemyTeam.StatScale);
            }
            else
            {
                card.BindPrep(catalog, slot);
                ApplyPrepCoverBadge(card, slot, activeSlots);
            }

            var slotKey = TargetSelector.MakeSlotKey(key.Team, key.Row, key.Col);
            previewByAttacker.TryGetValue(slotKey, out var outgoing);
            incomingCountByTarget.TryGetValue(slotKey, out var incomingCount);
            ApplyTargetHint(card, key.Team, slot, outgoing, incomingCount);
        }

        UpdateBattleForecast(inBattle);
        RefreshCardSelections();
    }

    public void UpdateBattleForecast(bool inBattle)
    {
        if (!_isCampaignPrepMode || inBattle)
        {
            prepBriefBar.Visible = false;
            return;
        }

        var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
        if (picks.Count == 0)
        {
            prepBriefBar.Visible = false;
            return;
        }

        var enemyTeam = GetCurrentPrepEnemyTeam();
        var seed = _activeCrisisWave && _gameState.World.Crisis is { Active: true } c
            ? DeterministicSeed.Derive(_gameState.CampaignSeed, "crisis_battle", c.CurrentWave)
            : DeterministicSeed.Derive(_gameState.CampaignSeed, "mission_battle", _gameState.Clock.Year, _gameState.Clock.Month, _gameState.Clock.Decade);
        var report = battleAdapter.ForecastBattle(_gameState, picks, _playerFormationId, enemyTeam, seed, samples: 5);
        prepBriefBar.UpdateForecast(report);
        prepBriefBar.Visible = battleModeRoot.Visible;
    }

    public void RefreshCardSelections()
    {
        foreach (var (key, card) in cardGrid)
        {
            card.SetSelected(_selectedSlot == key);
        }
    }

    public (BattleSetup Setup, string Label) BuildBattleSetup(int sandboxSeed)
    {
        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true, Resolved: false } c)
        {
            var waveDef = worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave);
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = DeterministicSeed.Derive(_gameState.CampaignSeed, "crisis_battle", c.CurrentWave);
            return (battleAdapter.CompileSetup(_gameState, picks, _playerFormationId, waveDef.EnemyTeam, seed), waveDef.Title);
        }

        if (_isCampaignPrepMode && _activeMission is not null)
        {
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = DeterministicSeed.Derive(_gameState.CampaignSeed, "mission_battle", _gameState.Clock.Year, _gameState.Clock.Month, _gameState.Clock.Decade);
            return (battleAdapter.CompileSetup(_gameState, picks, _playerFormationId, _activeMission.EnemyTeam, seed), _activeMission.Title);
        }

        _activeMission = null;
        _activeCrisisWave = false;
        _activeCampaignPicks = null;
        _isCampaignPrepMode = false;

        var stage = catalog.Stages[_stageIndex];
        var sandboxSetup = new BattleSetup
        {
            Seed = sandboxSeed,
            PlayerFormationId = _playerFormationId,
            PlayerSlots = _playerSlots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        };
        return (sandboxSetup, stage.Name);
    }

    private static void ApplyPrepCoverBadge(UnitCardView card, SlotAssignment slot, IReadOnlyList<SlotAssignment> playerSlots)
    {
        if (slot.Row == 0)
        {
            var coversBackline = playerSlots.Any(s => s.Row == 1 && s.Col == slot.Col);
            if (!coversBackline) return;
            if (slot.PassiveRuleId == BattleInsightAnalyzer.GuardInterceptPassiveId)
            {
                card.SetPrepCoverBadge("反擊援護", ThemeHelper.GoldAccent);
            }
            else if (slot.Role == RoleTemplate.Vanguard)
            {
                card.SetPrepCoverBadge("擋護中", ThemeHelper.QiCyan);
            }
        }
        else if (slot.Row == 1)
        {
            var frontInCol = playerSlots.FirstOrDefault(s => s.Row == 0 && s.Col == slot.Col);
            if (frontInCol is null ||
                (frontInCol.PassiveRuleId != BattleInsightAnalyzer.GuardInterceptPassiveId &&
                 frontInCol.Role != RoleTemplate.Vanguard))
            {
                card.SetPrepCoverBadge("無援護", ThemeHelper.BleedRed);
            }
        }
    }

    private static void ApplyTargetHint(
        UnitCardView card,
        TeamSide team,
        SlotAssignment slot,
        OpeningTargetPreview? outgoing,
        int incomingCount)
    {
        if (team == TeamSide.Player)
        {
            if (outgoing is not null)
            {
                var text = incomingCount > 0
                    ? $"→ {outgoing.PrimaryTargetName} · ⚠被鎖定×{incomingCount}"
                    : $"→ {outgoing.PrimaryTargetName}";
                var color = incomingCount > 0 && slot.Row == 1
                    ? ThemeHelper.BleedRed
                    : (outgoing.IsTargetingBackline ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan);
                card.SetPrepTargetHint(text, color);
            }
            else if (incomingCount > 0)
            {
                card.SetPrepTargetHint($"⚠被鎖定×{incomingCount}", ThemeHelper.BleedRed);
            }
            else
            {
                card.SetPrepTargetHint(null, Colors.Transparent);
            }
        }
        else if (outgoing is not null)
        {
            var isUnprotectedSnipe = outgoing.IsTargetingBackline && !outgoing.IsCoveredByFrontline;
            var text = isUnprotectedSnipe
                ? $"→ {outgoing.PrimaryTargetName}(!)"
                : $"→ {outgoing.PrimaryTargetName}";
            var color = isUnprotectedSnipe
                ? ThemeHelper.BleedRed
                : (outgoing.IsCoveredByFrontline ? ThemeHelper.GoldAccent : Color.FromHtml("#CBD5E0"));
            card.SetPrepTargetHint(text, color);
        }
        else
        {
            card.SetPrepTargetHint(null, Colors.Transparent);
        }
    }
}
