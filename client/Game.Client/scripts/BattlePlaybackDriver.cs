using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

internal sealed class BattlePlaybackDriver(
    GameCatalog catalog,
    CampaignEngine campaignEngine,
    BattlePrepCoordinator prep,
    BattleCommanderHud commanderHud,
    BattleFeedbackController feedback,
    BattleEventPresenter presenter,
    Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> cardGrid,
    RichTextLabel combatLog,
    Label liveBattleStatusLabel,
    Label formationDescLabel,
    Action<StanceType, bool> updateStanceVisuals,
    Action<BattleResult, bool, IReadOnlyList<string>?, bool, IReadOnlyList<SlotAssignment>?, BattleCampaignOutcome?> onBattleEnded,
    Action onCampaignSettled)
{
    private readonly Dictionary<string, UnitCardView> _runtimeCardMap = [];
    private GameState _gameState = null!;
    private BattleSimulation? _sim;
    private bool _inBattle;
    private bool _paused;
    private double _speedMultiplier = 1.0;
    private double _tickAccumulator;
    private int _liveSynergyCount;
    private StanceType _lastRenderedStance = StanceType.Assault;
    private int _lastAliveSignature = -1;

    public bool InBattle => _inBattle;
    public bool CanAcceptInput => _inBattle && _sim is not null && !_sim.IsEnded;
    public BattleSimulation? Simulation => _sim;
    public double SpeedMultiplier => _speedMultiplier;
    public bool Paused => _paused;

    public void BindState(GameState state) => _gameState = state;

    public void LaunchSimulation(BattleSetup setup, string label)
    {
        _sim = new BattleSimulation(catalog, setup);
        _inBattle = true;
        _paused = false;
        _tickAccumulator = 0.0;
        _liveSynergyCount = 0;
        _lastAliveSignature = -1;
        _lastRenderedStance = _sim.PlayerStance;

        commanderHud.ResetTransientState();
        commanderHud.SetPauseText(false);
        combatLog.Clear();
        combatLog.AppendText($"[color=#E6B85C]演武開始！【{label}】（種子 {setup.Seed}）[/color]\n");
        var pForm = catalog.GetFormation(setup.PlayerFormationId);
        var eForm = catalog.GetFormation(setup.EnemyFormationId);
        formationDescLabel.Text =
            $"目前戰役：【{label}】  |  我方陣法【{pForm.Name}】：{pForm.Description}  |  敵方陣法【{eForm.Name}】";

        _runtimeCardMap.Clear();
        foreach (var card in cardGrid.Values)
        {
            card.SetLiveMode(true);
            card.BindEmpty();
        }
        foreach (var u in _sim.PlayerUnits.Concat(_sim.EnemyUnits))
        {
            if (cardGrid.TryGetValue((u.Team, u.Row, u.Col), out var card))
            {
                card.BindBattleUnit(u);
                _runtimeCardMap[u.RuntimeId] = card;
            }
        }

        updateStanceVisuals(_sim.PlayerStance, false);
        commanderHud.UpdateTooltips(_sim);
        commanderHud.UpdateSpeedAndPauseStyles(_speedMultiplier, _paused);
        commanderHud.SetControlsEnabled(true);
        RefreshBattleHud();
    }

    public void ResetForPrepExit()
    {
        _inBattle = false;
        _sim = null;
        _lastAliveSignature = -1;
        commanderHud.ResetTransientState();
        commanderHud.SetControlsEnabled(false);
        commanderHud.UpdateSpeedAndPauseStyles(_speedMultiplier, _paused);
    }

    public void StepProcess(double delta)
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return;

        var steps = 0;
        if (!_paused && !feedback.IsHitStopped)
        {
            _tickAccumulator += delta * _speedMultiplier;
            while (_tickAccumulator >= BattleSimulation.TickDelta && !_sim.IsEnded && steps < 10)
            {
                _tickAccumulator -= BattleSimulation.TickDelta;
                var events = _sim.StepTick();
                ApplyBattleEvents(events);
                steps++;
            }
        }

        if (steps > 0)
        {
            RefreshBattleHud();
        }
        else if (!_sim.IsEnded && _sim.PlayerMomentum >= 100.0)
        {
            commanderHud.UpdateUltimatePulseOnly(feedback.ReducedMotion);
        }
    }

    public void StepLiveTicks(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            if (_sim is not null && !_sim.IsEnded)
            {
                ApplyBattleEvents(_sim.StepTick(), animate: true);
            }
        }
        RefreshBattleHud();
    }

    public void SkipBattleToEnd()
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return;
        while (!_sim.IsEnded)
        {
            ApplyBattleEvents(_sim.StepTick(), animate: false);
        }
        RefreshBattleHud();
    }

    public void TogglePause()
    {
        _paused = !_paused;
        commanderHud.SetPauseText(_paused);
        commanderHud.UpdateSpeedAndPauseStyles(_speedMultiplier, _paused);
    }

    public void SetSpeed(double multiplier)
    {
        _speedMultiplier = multiplier;
        commanderHud.UpdateSpeedAndPauseStyles(_speedMultiplier, _paused);
    }

    public void PauseIfRunning()
    {
        if (_inBattle && !_paused)
        {
            TogglePause();
        }
    }

    public bool TryChangeStance(StanceType stance, bool animate = true)
    {
        if (_sim is null || _sim.IsEnded) return false;
        var events = new List<BattleEvent>();
        if (_sim.TrySetStance(TeamSide.Player, stance, events))
        {
            ApplyBattleEvents(events, animate);
            RefreshBattleHud();
            return true;
        }
        return false;
    }

    public void TryCastUltimate(CommanderSkillType skillType)
    {
        if (_sim is null || _sim.IsEnded) return;
        var events = new List<BattleEvent>();
        if (_sim.TryCastCommanderSkill(TeamSide.Player, skillType, events))
        {
            ApplyBattleEvents(events);
            RefreshBattleHud();
        }
    }

    public void ApplyBattleEvents(IReadOnlyList<BattleEvent> events, bool animate = true)
    {
        foreach (var evt in events)
        {
            if (evt is BattleEndedEvent ended)
            {
                combatLog.AppendText($"[color=#E6B85C][{ended.TimeSeconds:F1}s] 演武結束！勝方：{(ended.Result.Winner == TeamSide.Player ? "我方" : "敵方")}[/color]\n");
                IReadOnlyList<string>? campaignLines = null;
                BattleCampaignOutcome? liveOutcome = null;
                var isCampaignBattle = false;
                if (prep.ActiveCrisisWave && prep.ActiveCampaignPicks is not null)
                {
                    liveOutcome = campaignEngine.ResolveCrisisWaveBattle(_gameState, prep.PlayerFormationId, prep.ActiveCampaignPicks, ended.Result);
                    campaignLines = liveOutcome.SummaryLines;
                    isCampaignBattle = true;
                    prep.ClearActiveCampaignContext();
                    onCampaignSettled();
                }
                else if (prep.ActiveMission is not null && prep.ActiveCampaignPicks is not null)
                {
                    liveOutcome = campaignEngine.CompleteLiveMissionBattle(_gameState, prep.ActiveMission, prep.ActiveCampaignPicks, ended.Result);
                    campaignLines = liveOutcome.SummaryLines;
                    isCampaignBattle = true;
                    prep.ClearActiveCampaignContext();
                    onCampaignSettled();
                }
                onBattleEnded(
                    ended.Result,
                    prep.HasNextSandboxStage,
                    campaignLines,
                    isCampaignBattle,
                    prep.GetCurrentPrepPlayerSlots(),
                    liveOutcome);
                continue;
            }

            presenter.PresentEvent(evt, _sim, _runtimeCardMap, _speedMultiplier, animate, () => _liveSynergyCount++);
            if (evt is StanceChangedEvent { Team: TeamSide.Player } st)
            {
                updateStanceVisuals(st.Stance, animate);
            }
        }
    }

    public void RefreshBattleHud()
    {
        if (_sim is null) return;

        foreach (var u in _sim.PlayerUnits.Concat(_sim.EnemyUnits))
        {
            if (_runtimeCardMap.TryGetValue(u.RuntimeId, out var card))
            {
                card.BindBattleUnit(u);
            }
        }

        commanderHud.UpdateFromSimulation(_sim, feedback.ReducedMotion, () => presenter.PresentUltimateReady(_speedMultiplier));

        var pAlive = _sim.PlayerUnits.Count(u => u.IsAlive);
        var eAlive = _sim.EnemyUnits.Count(u => u.IsAlive);
        var aliveSig = pAlive * 100 + eAlive;
        if (aliveSig != _lastAliveSignature)
        {
            _lastAliveSignature = aliveSig;
            commanderHud.UpdateTooltips(_sim);
        }

        var stanceName = BattleSimulation.GetStanceDisplayName(_sim.PlayerStance);
        liveBattleStatusLabel.Text =
            $"戰時 {_sim.ElapsedSeconds:F1}s  |  我方存活 {pAlive}/{_sim.PlayerUnits.Count} vs 敵方存活 {eAlive}/{_sim.EnemyUnits.Count}  |  連攜觸發 {_liveSynergyCount} 次  |  當前陣勢：{stanceName}";

        if (_sim.PlayerStance != _lastRenderedStance)
        {
            _lastRenderedStance = _sim.PlayerStance;
            updateStanceVisuals(_sim.PlayerStance, false);
        }
    }
}
