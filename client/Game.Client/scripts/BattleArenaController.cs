using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class BattleArenaController : VBoxContainer
{
    public event Action? RequestBattleTab;
    public event Action? ReturnToWorldRequested;
    public event Action? CampaignStateChanged;
    public event Action? AutoSaveRequested;
    public event Action<string, Color?>? ToastRequested;
    public event Action<BattleResult, bool, IReadOnlyList<string>?, bool, IReadOnlyList<SlotAssignment>?, BattleCampaignOutcome?>? ShowResultRequested;
    public event Action? HideResultRequested;

    private GameCatalog _catalog = null!;
    private ProgressionCatalog _progCatalog = null!;
    private WorldCatalog _worldCatalog = null!;
    private DiscipleProgressionService _progService = null!;
    private BattleAdapter _battleAdapter = null!;
    private CampaignEngine _campaignEngine = null!;
    private GameState _gameState = null!;
    private Node2D _fxLayer = null!;
    private int _seed = 2026;

    private OptionButton _stageOption = null!;
    private OptionButton _formationOption = null!;
    private LineEdit _seedInput = null!;
    private Button _startStopBtn = null!;
    private Label _formationDescLabel = null!;
    private BattlePrepBriefBar _prepBriefBar = null!;
    private Label _liveBattleStatusLabel = null!;

    private readonly Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> _cardGrid = [];

    private BattleCommanderHud _commanderHud = null!;
    private HBoxContainer _arenaHBox = null!;
    private BattleFeedbackController _feedback = null!;
    private BattleAudioSynth _audio = null!;
    private BattleEventPresenter _presenter = null!;
    private ColorRect _arenaFlashRect = null!;
    private PanelContainer _arenaCalloutPanel = null!;
    private Label _arenaCalloutLabel = null!;
    private PanelContainer _playerArenaFrame = null!;
    private StyleBoxFlat _playerArenaFrameStyle = null!;
    private PanelContainer _playerStanceBadgePanel = null!;
    private StyleBoxFlat _playerStanceBadgeStyle = null!;
    private Label _playerStanceBadgeLabel = null!;
    private Tween? _stanceBadgeTween;

    private PrepInspectorPanel _inspector = null!;
    private RichTextLabel _combatLog = null!;
    private PanelContainer _logPanel = null!;
    private PanelContainer _battleToolbarPanel = null!;
    private HBoxContainer _sandboxControlsRow = null!;
    private Button _backToWorldBtn = null!;
    private Button _smartDeployBtn = null!;
    private HBoxContainer _battleModeRoot = null!;

    private BattlePrepCoordinator _prep = null!;
    private BattlePlaybackDriver _playback = null!;

    public bool InBattle => _playback?.InBattle ?? false;
    public bool IsCampaignPrepMode => _prep?.IsCampaignPrepMode ?? false;
    public BattleSimulation? Simulation => _playback?.Simulation;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 10);
    }

    public void Initialize(
        GameCatalog catalog,
        ProgressionCatalog progCatalog,
        WorldCatalog worldCatalog,
        DiscipleProgressionService progService,
        BattleAdapter battleAdapter,
        CampaignEngine campaignEngine,
        GameState gameState,
        Node2D fxLayer)
    {
        _catalog = catalog;
        _progCatalog = progCatalog;
        _worldCatalog = worldCatalog;
        _progService = progService;
        _battleAdapter = battleAdapter;
        _campaignEngine = campaignEngine;
        _gameState = gameState;
        _fxLayer = fxLayer;

        BuildUi();

        _prep = new BattlePrepCoordinator(
            _catalog, _progCatalog, _worldCatalog, _progService, _battleAdapter,
            _cardGrid, _inspector, _stageOption, _formationOption, _formationDescLabel,
            _prepBriefBar, _sandboxControlsRow, _backToWorldBtn, _smartDeployBtn, _startStopBtn, _battleModeRoot);
        _prep.BindState(_gameState);

        _playback = new BattlePlaybackDriver(
            _catalog, _campaignEngine, _prep, _commanderHud, _feedback, _presenter,
            _cardGrid, _combatLog, _liveBattleStatusLabel, _formationDescLabel,
            UpdatePlayerStanceVisuals,
            (res, hasNext, lines, isCampaign, slots, outcome) =>
                ShowResultRequested?.Invoke(res, hasNext, lines, isCampaign, slots, outcome),
            () =>
            {
                AutoSaveRequested?.Invoke();
                CampaignStateChanged?.Invoke();
            });
        _playback.BindState(_gameState);

        _prep.LoadPreset(_catalog.PlayerPresets[0]);
        RefreshPrepView();
    }

    public void BindState(GameState state)
    {
        _gameState = state;
        _prep?.BindState(state);
        _playback?.BindState(state);
    }

    public void EnterSandboxMode() => _prep.EnterSandboxMode(InBattle);
    public void PauseIfRunning() => _playback.PauseIfRunning();

    public void AdvanceToNextSandboxStage()
    {
        ExitBattleToPrep();
        _prep.AdvanceToNextSandboxStage();
        RefreshPrepView();
    }

    public void RefreshVisibilityForTab(bool isBattleTab)
    {
        Visible = isBattleTab;
        if (_battleToolbarPanel is not null) _battleToolbarPanel.Visible = isBattleTab;
        if (_formationDescLabel is not null) _formationDescLabel.Visible = isBattleTab;
        if (_prepBriefBar is not null) _prepBriefBar.Visible = isBattleTab && !InBattle && IsCampaignPrepMode;
        if (_liveBattleStatusLabel is not null) _liveBattleStatusLabel.Visible = isBattleTab && InBattle;
        if (_sandboxControlsRow is not null) _sandboxControlsRow.Visible = !IsCampaignPrepMode;
        if (_backToWorldBtn is not null) _backToWorldBtn.Visible = IsCampaignPrepMode;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = IsCampaignPrepMode && !InBattle;
    }

    public bool HandleBattleKeyInput(Key keycode) =>
        _commanderHud.HandleBattleKeyInput(keycode, _playback.CanAcceptInput);

    public void StepLiveBattleForQa(int ticks)
    {
        StartBattle();
        _playback.StepLiveTicks(ticks);
    }

    public override void _Process(double delta) => _playback?.StepProcess(delta);

    private void BuildUi()
    {
        _battleToolbarPanel = new PanelContainer();
        AddChild(_battleToolbarPanel);
        var battleBar = new HBoxContainer();
        battleBar.AddThemeConstantOverride("separation", 10);
        _battleToolbarPanel.AddChild(battleBar);

        _backToWorldBtn = new Button { Text = "← 返回江湖地圖", Visible = false };
        _backToWorldBtn.Pressed += () =>
        {
            if (InBattle) ExitBattleToPrep();
            ReturnToWorldRequested?.Invoke();
        };
        battleBar.AddChild(_backToWorldBtn);

        _smartDeployBtn = ThemeHelper.CreateAccentButton("智慧排陣", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        _smartDeployBtn.Visible = false;
        _smartDeployBtn.Pressed += () =>
        {
            _prep.ApplySmartDeploy(InBattle);
            if (!InBattle && IsCampaignPrepMode)
                ToastRequested?.Invoke("已依職責自動分配前後排並推薦陣法！", ThemeHelper.QiCyan);
        };
        battleBar.AddChild(_smartDeployBtn);

        _formationOption = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        foreach (var f in _catalog.Formations) _formationOption.AddItem(f.Name);
        _formationOption.ItemSelected += idx =>
        {
            if (InBattle) return;
            _prep.SetPlayerFormationId(_catalog.Formations[(int)idx].Id);
            _prep.UpdateFormationDesc();
            _prep.UpdateBattleForecast(InBattle);
        };
        battleBar.AddChild(_formationOption);

        _sandboxControlsRow = new HBoxContainer();
        _sandboxControlsRow.AddThemeConstantOverride("separation", 10);
        battleBar.AddChild(_sandboxControlsRow);

        _stageOption = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
        foreach (var st in _catalog.Stages) _stageOption.AddItem(st.Name);
        _stageOption.ItemSelected += idx =>
        {
            if (InBattle) return;
            _prep.SetStageIndex((int)idx);
            RefreshPrepView();
        };
        _sandboxControlsRow.AddChild(_stageOption);

        foreach (var preset in _catalog.PlayerPresets)
        {
            var captured = preset;
            var btn = new Button { Text = preset.Name };
            btn.Pressed += () =>
            {
                if (InBattle) ExitBattleToPrep();
                _prep.LoadPreset(captured);
                RefreshPrepView();
            };
            _sandboxControlsRow.AddChild(btn);
        }

        battleBar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 6);
        seedRow.AddChild(new Label { Text = "種子:" });
        _seedInput = new LineEdit { Text = _seed.ToString(), CustomMinimumSize = new Vector2(84, 0) };
        seedRow.AddChild(_seedInput);
        var randSeedBtn = new Button { Text = "隨機" };
        randSeedBtn.Pressed += () =>
        {
            _seed = Random.Shared.Next(100, 99999);
            _seedInput.Text = _seed.ToString();
        };
        seedRow.AddChild(randSeedBtn);
        _sandboxControlsRow.AddChild(seedRow);

        _startStopBtn = ThemeHelper.CreateAccentButton("開始演武", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 16);
        _startStopBtn.CustomMinimumSize = new Vector2(130, 0);
        _startStopBtn.Pressed += () =>
        {
            if (InBattle) ExitBattleToPrep();
            else StartBattle();
        };
        battleBar.AddChild(_startStopBtn);

        _formationDescLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _formationDescLabel.AddThemeFontSizeOverride("font_size", 13);
        _formationDescLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(_formationDescLabel);

        _prepBriefBar = new BattlePrepBriefBar { Visible = false };
        AddChild(_prepBriefBar);

        _liveBattleStatusLabel = new Label { Text = "", Visible = false };
        _liveBattleStatusLabel.AddThemeFontSizeOverride("font_size", 13);
        _liveBattleStatusLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        AddChild(_liveBattleStatusLabel);

        var mainSplit = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mainSplit.AddThemeConstantOverride("separation", 14);
        AddChild(mainSplit);
        _battleModeRoot = mainSplit;

        var arenaColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        arenaColumn.AddThemeConstantOverride("separation", 10);
        mainSplit.AddChild(arenaColumn);

        var arenaPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        arenaPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#181C24"), ThemeHelper.BorderSubtle, 1, 10, 14));
        arenaColumn.AddChild(arenaPanel);

        var arenaHBox = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        arenaHBox.AddThemeConstantOverride("separation", 24);
        arenaPanel.AddChild(arenaHBox);
        _arenaHBox = arenaHBox;

        var arenaOverlay = new Control { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 20 };
        ThemeHelper.ApplyFullRect(arenaOverlay);
        arenaPanel.AddChild(arenaOverlay);

        _arenaFlashRect = new ColorRect { Visible = false, MouseFilter = MouseFilterEnum.Ignore, Color = Colors.Transparent };
        ThemeHelper.ApplyFullRect(_arenaFlashRect);
        arenaOverlay.AddChild(_arenaFlashRect);

        _arenaCalloutPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -270,
            OffsetRight = 270,
            OffsetTop = -10,
            OffsetBottom = 26
        };
        _arenaCalloutLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _arenaCalloutLabel.AddThemeFontSizeOverride("font_size", 14);
        _arenaCalloutLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _arenaCalloutLabel.AddThemeConstantOverride("outline_size", 3);
        _arenaCalloutPanel.AddChild(_arenaCalloutLabel);
        arenaOverlay.AddChild(_arenaCalloutPanel);

        _feedback = new BattleFeedbackController();
        AddChild(_feedback);
        _feedback.BindTarget(_arenaHBox);
        _feedback.BindOverlay(_arenaFlashRect, _arenaCalloutPanel, _arenaCalloutLabel);

        _audio = new BattleAudioSynth();
        AddChild(_audio);

        _playerArenaFrameStyle = ThemeHelper.MakeBox(Color.FromHtml("#181C24") with { A = 0.2f }, ThemeHelper.BorderSubtle with { A = 0.45f }, 2, 10, 6);
        _playerArenaFrame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _playerArenaFrame.AddThemeStyleboxOverride("panel", _playerArenaFrameStyle);
        _playerArenaFrame.AddChild(BuildTeamGrid(TeamSide.Player, "我方陣營（右列前排）"));
        arenaHBox.AddChild(_playerArenaFrame);

        var vsLabel = new Label
        {
            Text = "VS",
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(56, 0)
        };
        vsLabel.AddThemeFontSizeOverride("font_size", 28);
        vsLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        arenaHBox.AddChild(vsLabel);

        arenaHBox.AddChild(BuildTeamGrid(TeamSide.Enemy, "敵方陣營（左列前排）"));

        _commanderHud = new BattleCommanderHud { Visible = false };
        arenaColumn.AddChild(_commanderHud);
        _commanderHud.Initialize();
        _commanderHud.PauseToggleRequested += OnHudPauseToggle;
        _commanderHud.SpeedSelected += OnHudSpeedSelected;
        _commanderHud.SkipRequested += SkipBattleToEnd;
        _commanderHud.StanceRequested += OnHudStanceRequested;
        _commanderHud.UltimateRequested += OnHudUltimateRequested;
        _commanderHud.ReducedMotionToggled += OnHudReducedMotionToggled;
        _commanderHud.MuteToggled += OnHudMuteToggled;

        var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        sidebar.AddThemeConstantOverride("separation", 10);
        mainSplit.AddChild(sidebar);

        _inspector = new PrepInspectorPanel();
        _inspector.AssignmentChanged += OnInspectorAssignmentChanged;
        _inspector.CampaignSwapRequested += OnInspectorCampaignSwapRequested;
        sidebar.AddChild(_inspector);
        _inspector.SetCatalog(_catalog);

        _logPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        var logVBox = new VBoxContainer();
        _logPanel.AddChild(logVBox);
        var logTitle = new Label { Text = "即時演武戰報" };
        logTitle.AddThemeFontSizeOverride("font_size", 16);
        logTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        logVBox.AddChild(logTitle);
        _combatLog = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        logVBox.AddChild(_combatLog);
        sidebar.AddChild(_logPanel);

        _presenter = new BattleEventPresenter(_feedback, _audio, _fxLayer, _combatLog);
    }

    private Control BuildTeamGrid(TeamSide side, string headerText)
    {
        var wrap = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        wrap.AddThemeConstantOverride("separation", 8);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 8);
        var header = new Label { Text = headerText, HorizontalAlignment = HorizontalAlignment.Center };
        header.AddThemeFontSizeOverride("font_size", 16);
        header.AddThemeColorOverride("font_color", side == TeamSide.Player ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent);
        headerRow.AddChild(header);

        if (side == TeamSide.Player)
        {
            _playerStanceBadgeStyle = ThemeHelper.MakeBox(Color.FromHtml("#331D20"), ThemeHelper.EnemyAccent, 1, 5, 4);
            _playerStanceBadgePanel = new PanelContainer { Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            _playerStanceBadgePanel.AddThemeStyleboxOverride("panel", _playerStanceBadgeStyle);
            _playerStanceBadgeLabel = new Label { Text = "鋒矢強攻" };
            _playerStanceBadgeLabel.AddThemeFontSizeOverride("font_size", 11);
            _playerStanceBadgePanel.AddChild(_playerStanceBadgeLabel);
            headerRow.AddChild(_playerStanceBadgePanel);
        }
        wrap.AddChild(headerRow);

        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        wrap.AddChild(grid);

        for (var col = 0; col < 3; col++)
        {
            var rowOrder = side == TeamSide.Player ? new[] { 1, 0 } : new[] { 0, 1 };
            foreach (var row in rowOrder)
            {
                var card = new UnitCardView();
                grid.AddChild(card);
                card.Initialize(side, row, col);
                card.SlotClicked += OnSlotClicked;
                _cardGrid[(side, row, col)] = card;
            }
        }
        return wrap;
    }

    public void OpenCampaignMissionPrep(MissionOfferState offer)
    {
        if (!_prep.OpenCampaignMissionPrep(offer)) return;
        RequestBattleTab?.Invoke();
        RefreshPrepView();
    }

    public void OpenCrisisWavePrep()
    {
        if (!_prep.OpenCrisisWavePrep()) return;
        RequestBattleTab?.Invoke();
        RefreshPrepView();
    }

    public void OnSlotClicked(TeamSide team, int row, int col) => _prep.OnSlotClicked(team, row, col, InBattle);
    public void RefreshPrepView() => _prep.RefreshPrepView(InBattle);

    public void StartBattle()
    {
        ClearAllTransientBattleEffects();
        if (int.TryParse(_seedInput.Text, out var parsed)) _seed = parsed;
        else _seedInput.Text = _seed.ToString();

        var (setup, label) = _prep.BuildBattleSetup(_seed);
        RequestBattleTab?.Invoke();
        _liveBattleStatusLabel.Visible = true;
        _commanderHud.Visible = true;
        _startStopBtn.Text = "返回布陣";
        _stageOption.Disabled = true;
        _formationOption.Disabled = true;
        _inspector.Visible = false;
        _logPanel.Visible = true;
        HideResultRequested?.Invoke();
        _prepBriefBar.Visible = false;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = false;
        _prep.ClearSelection();
        _prep.RefreshCardSelections();
        _playback.LaunchSimulation(setup, label);
    }

    public void ExitBattleToPrep()
    {
        ClearAllTransientBattleEffects();
        _playback.ResetForPrepExit();
        _liveBattleStatusLabel.Visible = false;
        _commanderHud.Visible = false;
        _playerStanceBadgePanel.Visible = false;
        _playerArenaFrameStyle.BorderColor = ThemeHelper.BorderSubtle with { A = 0.45f };
        _playerArenaFrameStyle.BgColor = Color.FromHtml("#181C24") with { A = 0.2f };
        _startStopBtn.Text = "開始演武";
        _stageOption.Disabled = false;
        _formationOption.Disabled = false;
        _inspector.Visible = true;
        _logPanel.Visible = false;
        HideResultRequested?.Invoke();
        foreach (var card in _cardGrid.Values) card.SetLiveMode(false);
        RefreshPrepView();
    }

    public void SkipBattleToEnd()
    {
        if (!InBattle || _playback.Simulation is null || _playback.Simulation.IsEnded) return;
        ClearAllTransientBattleEffects();
        _playback.SkipBattleToEnd();
    }

    public void ApplyBattleEvents(IReadOnlyList<BattleEvent> events, bool animate = true) =>
        _playback.ApplyBattleEvents(events, animate);

    public void RefreshBattleHud() => _playback.RefreshBattleHud();
    public void UpdateSpeedButtonStyles() => _commanderHud?.UpdateSpeedAndPauseStyles(_playback.SpeedMultiplier, _playback.Paused);

    private void UpdatePlayerStanceVisuals(StanceType stance, bool pop)
    {
        var (text, accent, bg) = stance switch
        {
            StanceType.Assault => ("鋒矢強攻", ThemeHelper.EnemyAccent, Color.FromHtml("#331D20")),
            StanceType.Guard => ("龜甲守禦", ThemeHelper.GoldAccent, Color.FromHtml("#332917")),
            _ => ("散陣避鋒", ThemeHelper.QiCyan, Color.FromHtml("#152A36"))
        };
        _playerStanceBadgePanel.Visible = InBattle;
        _playerStanceBadgeLabel.Text = text;
        _playerStanceBadgeLabel.AddThemeColorOverride("font_color", accent.Lightened(0.20f));
        _playerStanceBadgeStyle.BgColor = bg;
        _playerStanceBadgeStyle.BorderColor = accent;
        _playerArenaFrameStyle.BorderColor = accent with { A = 0.72f };
        _playerArenaFrameStyle.BgColor = bg with { A = 0.14f };

        if (pop && !_feedback.ReducedMotion && _playerStanceBadgePanel.IsInsideTree())
        {
            if (_stanceBadgeTween is not null && _stanceBadgeTween.IsValid()) _stanceBadgeTween.Kill();
            _playerStanceBadgePanel.PivotOffset = _playerStanceBadgePanel.Size * 0.5f;
            _playerStanceBadgePanel.Scale = new Vector2(1.28f, 1.28f);
            _stanceBadgeTween = CreateTween();
            _stanceBadgeTween.SetIgnoreTimeScale(true);
            _stanceBadgeTween.TweenProperty(_playerStanceBadgePanel, "scale", Vector2.One, 0.22)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        }
    }

    private void ClearAllTransientBattleEffects()
    {
        BattleVfxHelper.ClearLayer(_fxLayer);
        if (_feedback is not null && GodotObject.IsInstanceValid(_feedback)) _feedback.Reset();
        if (_audio is not null && GodotObject.IsInstanceValid(_audio)) _audio.StopAll();
        if (_stanceBadgeTween is not null && _stanceBadgeTween.IsValid()) _stanceBadgeTween.Kill();
        _commanderHud?.ResetTransientState();
        if (_playerStanceBadgePanel is not null && GodotObject.IsInstanceValid(_playerStanceBadgePanel))
            _playerStanceBadgePanel.Scale = Vector2.One;
        foreach (var card in _cardGrid.Values)
        {
            if (GodotObject.IsInstanceValid(card)) card.ResetTransientEffects();
        }
    }

    private void OnInspectorAssignmentChanged() => _prep.OnInspectorAssignmentChanged(InBattle);
    private void OnInspectorCampaignSwapRequested(string newDiscipleId) => _prep.OnInspectorCampaignSwapRequested(newDiscipleId, InBattle);
    private void OnHudPauseToggle() => _playback.TogglePause();
    private void OnHudSpeedSelected(double spd) => _playback.SetSpeed(spd);
    private void OnHudStanceRequested(StanceType stance) => _playback.TryChangeStance(stance);
    private void OnHudUltimateRequested(CommanderSkillType skill) => _playback.TryCastUltimate(skill);
    private void OnHudReducedMotionToggled(bool pressed) { _feedback.ReducedMotion = pressed; if (pressed) _feedback.Reset(); _commanderHud.UpdateReducedMotionStyle(pressed); }
    private void OnHudMuteToggled(bool pressed) { _audio.Muted = pressed; if (pressed) _audio.StopAll(); _commanderHud.UpdateMuteButtonStyle(pressed); }

    public override void _ExitTree()
    {
        ClearAllTransientBattleEffects();
        if (_commanderHud is not null && GodotObject.IsInstanceValid(_commanderHud))
        {
            _commanderHud.PauseToggleRequested -= OnHudPauseToggle;
            _commanderHud.SpeedSelected -= OnHudSpeedSelected;
            _commanderHud.SkipRequested -= SkipBattleToEnd;
            _commanderHud.StanceRequested -= OnHudStanceRequested;
            _commanderHud.UltimateRequested -= OnHudUltimateRequested;
            _commanderHud.ReducedMotionToggled -= OnHudReducedMotionToggled;
            _commanderHud.MuteToggled -= OnHudMuteToggled;
        }
        if (_inspector is not null && GodotObject.IsInstanceValid(_inspector))
        {
            _inspector.AssignmentChanged -= OnInspectorAssignmentChanged;
            _inspector.CampaignSwapRequested -= OnInspectorCampaignSwapRequested;
        }
        foreach (var card in _cardGrid.Values)
        {
            if (GodotObject.IsInstanceValid(card)) card.SlotClicked -= OnSlotClicked;
        }
    }

    internal int GetActiveVfxNodeCount() =>
        GodotObject.IsInstanceValid(_fxLayer) ? _fxLayer.GetChildCount() : 0;

    internal int GetActiveFloatingLabelCount() =>
        _cardGrid.Values.Where(GodotObject.IsInstanceValid).Sum(c => c.ActiveFloatingLabelCount);

    internal bool IsFeedbackHitStopped() =>
        _feedback is not null && GodotObject.IsInstanceValid(_feedback) && _feedback.IsHitStopped;

    internal bool TriggerStanceForQa(StanceType stance) =>
        InBattle && _playback.TryChangeStance(stance, animate: true);
}
