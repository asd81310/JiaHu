using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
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
    private BattleSimulation? _sim;

    private MissionOfferState? _activeMission;
    private bool _activeCrisisWave;
    private bool _isCampaignPrepMode;
    private List<BattleSlotPick>? _activeCampaignPicks;
    private readonly List<SlotAssignment> _campaignPrepSlots = [];
    private readonly List<SlotAssignment> _playerSlots = [];
    private string _playerFormationId = "";
    private int _stageIndex;
    private int _seed = 2026;

    private bool _inBattle;
    private bool _paused;
    private double _speedMultiplier = 1.0;
    private double _tickAccumulator;
    private int _liveSynergyCount;
    private (TeamSide Team, int Row, int Col)? _selectedSlot;

    private OptionButton _stageOption = null!;
    private OptionButton _formationOption = null!;
    private LineEdit _seedInput = null!;
    private Button _startStopBtn = null!;
    private Label _formationDescLabel = null!;
    private Label _forecastLabel = null!;
    private Label _battleInsightLabel = null!;
    private Label _liveBattleStatusLabel = null!;

    private readonly Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> _cardGrid = [];
    private readonly Dictionary<string, UnitCardView> _runtimeCardMap = [];

    private PanelContainer _commanderPanel = null!;
    private HBoxContainer _commanderBar = null!;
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
    private StyleBoxFlat _cmdSwordsStyle = null!;
    private StyleBoxFlat _cmdBellStyle = null!;
    private StyleBoxFlat _stanceAssaultStyle = null!;
    private StyleBoxFlat _stanceGuardStyle = null!;
    private StyleBoxFlat _stanceSpreadStyle = null!;
    private Button _reducedMotionBtn = null!;
    private Button _muteAudioBtn = null!;
    private Button _pauseBtn = null!;
    private Button _spd1Btn = null!;
    private Button _spd2Btn = null!;
    private Button _spd4Btn = null!;
    private Button _skipBtn = null!;
    private Button _stanceAssaultBtn = null!;
    private Button _stanceGuardBtn = null!;
    private Button _stanceSpreadBtn = null!;
    private ProgressBar _momentumBar = null!;
    private Label _momentumLabel = null!;
    private Button _cmdSwordsBtn = null!;
    private Button _cmdBellBtn = null!;
    private bool _wasMomentumReady;
    private bool _lastUltVisualState;
    private StanceType _lastRenderedStance = StanceType.Assault;
    private int _lastAliveSignature = -1;
    private Tween? _stanceBadgeTween;
    private Tween? _ultReadyTween;

    private PrepInspectorPanel _inspector = null!;
    private RichTextLabel _combatLog = null!;
    private PanelContainer _logPanel = null!;
    private PanelContainer _battleToolbarPanel = null!;
    private HBoxContainer _sandboxControlsRow = null!;
    private Button _backToWorldBtn = null!;
    private Button _smartDeployBtn = null!;
    private HBoxContainer _battleModeRoot = null!;

    public bool InBattle => _inBattle;
    public bool IsCampaignPrepMode => _isCampaignPrepMode;
    public BattleSimulation? Simulation => _sim;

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
        LoadPreset(_catalog.PlayerPresets[0]);
        RefreshPrepView();
        SetCommanderButtonsEnabled(false);
    }

    public void BindState(GameState state) => _gameState = state;

    public void EnterSandboxMode()
    {
        _isCampaignPrepMode = false;
        _activeMission = null;
        _activeCrisisWave = false;
        RefreshPrepView();
    }

    public void PauseIfRunning()
    {
        if (_inBattle && !_paused)
        {
            _paused = true;
            _pauseBtn.Text = "繼續";
            UpdateSpeedButtonStyles();
        }
    }

    public void AdvanceToNextSandboxStage()
    {
        ExitBattleToPrep();
        if (_stageIndex + 1 < _catalog.Stages.Count)
        {
            _stageIndex++;
            _stageOption.Selected = _stageIndex;
        }
        RefreshPrepView();
    }

    public void RefreshVisibilityForTab(bool isBattleTab)
    {
        Visible = isBattleTab;
        if (_battleToolbarPanel is not null) _battleToolbarPanel.Visible = isBattleTab;
        if (_formationDescLabel is not null) _formationDescLabel.Visible = isBattleTab;
        if (_forecastLabel is not null) _forecastLabel.Visible = isBattleTab && !_inBattle && _isCampaignPrepMode;
        if (_battleInsightLabel is not null) _battleInsightLabel.Visible = isBattleTab && !_inBattle && _isCampaignPrepMode;
        if (_liveBattleStatusLabel is not null) _liveBattleStatusLabel.Visible = isBattleTab && _inBattle;
        if (_sandboxControlsRow is not null) _sandboxControlsRow.Visible = !_isCampaignPrepMode;
        if (_backToWorldBtn is not null) _backToWorldBtn.Visible = _isCampaignPrepMode;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = _isCampaignPrepMode && !_inBattle;
    }

    public bool HandleBattleKeyInput(Key keycode)
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return false;
        switch (keycode)
        {
            case Key.Space:
                _paused = !_paused;
                _pauseBtn.Text = _paused ? "繼續" : "暫停";
                UpdateSpeedButtonStyles();
                return true;
            case Key.Key1:
                _speedMultiplier = 1.0;
                UpdateSpeedButtonStyles();
                return true;
            case Key.Key2:
                _speedMultiplier = 2.0;
                UpdateSpeedButtonStyles();
                return true;
            case Key.Key3:
                _speedMultiplier = 4.0;
                UpdateSpeedButtonStyles();
                return true;
            case Key.Q:
                TryChangeStance(StanceType.Assault);
                return true;
            case Key.W:
                TryChangeStance(StanceType.Guard);
                return true;
            case Key.E:
                TryChangeStance(StanceType.Spread);
                return true;
            case Key.R:
                TryCastUltimate(CommanderSkillType.TenThousandSwords);
                return true;
            case Key.F:
                TryCastUltimate(CommanderSkillType.MountainBell);
                return true;
            default:
                return false;
        }
    }

    public void StepLiveBattleForQa(int ticks)
    {
        StartBattle();
        for (var i = 0; i < ticks; i++)
        {
            if (_sim is not null && !_sim.IsEnded)
            {
                var evts = _sim.StepTick();
                ApplyBattleEvents(evts, animate: true);
            }
        }
        RefreshBattleHud();
    }

    public override void _Process(double delta)
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return;

        var steps = 0;
        if (!_paused && !_feedback.IsHitStopped)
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
            UpdateUltimatePulseOnly();
        }
    }

    private void BuildUi()
    {
        // Battle-only Sub-Toolbar (hidden on tabs 0-3)
        _battleToolbarPanel = new PanelContainer();
        AddChild(_battleToolbarPanel);
        var battleBar = new HBoxContainer();
        battleBar.AddThemeConstantOverride("separation", 10);
        _battleToolbarPanel.AddChild(battleBar);

        _backToWorldBtn = new Button { Text = "← 返回江湖地圖", Visible = false };
        _backToWorldBtn.Pressed += () =>
        {
            if (_inBattle) ExitBattleToPrep();
            ReturnToWorldRequested?.Invoke();
        };
        battleBar.AddChild(_backToWorldBtn);

        _smartDeployBtn = ThemeHelper.CreateAccentButton("智慧排陣", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        _smartDeployBtn.Visible = false;
        _smartDeployBtn.Pressed += () =>
        {
            if (_inBattle || !_isCampaignPrepMode) return;
            PopulateCampaignPrepSlots(BuildDefaultCampaignPicks());
            ApplyRecommendedFormation();
            RefreshPrepView();
            ToastRequested?.Invoke("已依職責自動分配前後排並推薦陣法！", ThemeHelper.QiCyan);
        };
        battleBar.AddChild(_smartDeployBtn);

        _formationOption = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        foreach (var f in _catalog.Formations) _formationOption.AddItem(f.Name);
        _formationOption.ItemSelected += idx =>
        {
            if (_inBattle) return;
            _playerFormationId = _catalog.Formations[(int)idx].Id;
            UpdateFormationDesc();
            UpdateBattleForecast();
        };
        battleBar.AddChild(_formationOption);

        _sandboxControlsRow = new HBoxContainer();
        _sandboxControlsRow.AddThemeConstantOverride("separation", 10);
        battleBar.AddChild(_sandboxControlsRow);

        _stageOption = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
        foreach (var st in _catalog.Stages) _stageOption.AddItem(st.Name);
        _stageOption.ItemSelected += idx =>
        {
            if (_inBattle) return;
            _stageIndex = (int)idx;
            _selectedSlot = null;
            RefreshPrepView();
        };
        _sandboxControlsRow.AddChild(_stageOption);

        foreach (var preset in _catalog.PlayerPresets)
        {
            var captured = preset;
            var btn = new Button { Text = preset.Name };
            btn.Pressed += () =>
            {
                if (_inBattle) ExitBattleToPrep();
                LoadPreset(captured);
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
            if (_inBattle) ExitBattleToPrep();
            else StartBattle();
        };
        battleBar.AddChild(_startStopBtn);

        _formationDescLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _formationDescLabel.AddThemeFontSizeOverride("font_size", 13);
        _formationDescLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(_formationDescLabel);

        _forecastLabel = new Label { Text = "", Visible = false };
        _forecastLabel.AddThemeFontSizeOverride("font_size", 14);
        _forecastLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        AddChild(_forecastLabel);

        _battleInsightLabel = new Label
        {
            Text = "",
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _battleInsightLabel.AddThemeFontSizeOverride("font_size", 12);
        _battleInsightLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        AddChild(_battleInsightLabel);

        _liveBattleStatusLabel = new Label { Text = "", Visible = false };
        _liveBattleStatusLabel.AddThemeFontSizeOverride("font_size", 13);
        _liveBattleStatusLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        AddChild(_liveBattleStatusLabel);

        // Main Split (Battle Mode Root)
        var mainSplit = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mainSplit.AddThemeConstantOverride("separation", 14);
        AddChild(mainSplit);
        _battleModeRoot = mainSplit;

        // Left: Arena + Commander Bar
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

        var arenaOverlay = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 20,
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        arenaPanel.AddChild(arenaOverlay);

        _arenaFlashRect = new ColorRect
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            Color = Colors.Transparent,
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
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
        _arenaCalloutLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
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

        // Player grid (Back Col on left, Front Col facing center) wrapped in stance aura frame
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

        // Enemy grid (Front Col facing center, Back Col on right)
        arenaHBox.AddChild(BuildTeamGrid(TeamSide.Enemy, "敵方陣營（左列前排）"));

        // Commander Bar (shown only during active combat, hidden in prep)
        _commanderPanel = new PanelContainer { Visible = false };
        arenaColumn.AddChild(_commanderPanel);
        _commanderBar = new HBoxContainer();
        _commanderBar.AddThemeConstantOverride("separation", 8);
        _commanderPanel.AddChild(_commanderBar);

        _pauseBtn = new Button { Text = "暫停", TooltipText = "暫停／繼續演武（空白鍵）" };
        _pauseBtn.Pressed += () =>
        {
            _paused = !_paused;
            _pauseBtn.Text = _paused ? "繼續" : "暫停";
            UpdateSpeedButtonStyles();
        };
        _commanderBar.AddChild(_pauseBtn);

        _spd1Btn = new Button { Text = "1x", TooltipText = "1倍速演武（按鍵 1）" };
        _spd2Btn = new Button { Text = "2x", TooltipText = "2倍速演武（按鍵 2）" };
        _spd4Btn = new Button { Text = "4x", TooltipText = "4倍速演武（按鍵 3）" };
        _spd1Btn.Pressed += () => { _speedMultiplier = 1.0; UpdateSpeedButtonStyles(); };
        _spd2Btn.Pressed += () => { _speedMultiplier = 2.0; UpdateSpeedButtonStyles(); };
        _spd4Btn.Pressed += () => { _speedMultiplier = 4.0; UpdateSpeedButtonStyles(); };
        _commanderBar.AddChild(_spd1Btn);
        _commanderBar.AddChild(_spd2Btn);
        _commanderBar.AddChild(_spd4Btn);
        UpdateSpeedButtonStyles();

        _skipBtn = new Button { Text = "跳過結算", TooltipText = "立即模擬至本場演武結束" };
        _skipBtn.Pressed += SkipBattleToEnd;
        _commanderBar.AddChild(_skipBtn);

        _commanderBar.AddChild(new VSeparator());

        _stanceAssaultBtn = new Button
        {
            Text = "鋒矢強攻",
            TooltipText = $"[Q] {BattleSimulation.GetStanceEffectSummary(StanceType.Assault)}"
        };
        _stanceGuardBtn = new Button
        {
            Text = "龜甲守禦",
            TooltipText = $"[W] {BattleSimulation.GetStanceEffectSummary(StanceType.Guard)}"
        };
        _stanceSpreadBtn = new Button
        {
            Text = "散陣避鋒",
            TooltipText = $"[E] {BattleSimulation.GetStanceEffectSummary(StanceType.Spread)}"
        };
        _stanceAssaultStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceGuardStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceSpreadStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceAssaultBtn.AddThemeStyleboxOverride("normal", _stanceAssaultStyle);
        _stanceGuardBtn.AddThemeStyleboxOverride("normal", _stanceGuardStyle);
        _stanceSpreadBtn.AddThemeStyleboxOverride("normal", _stanceSpreadStyle);
        _stanceAssaultBtn.Pressed += () => TryChangeStance(StanceType.Assault);
        _stanceGuardBtn.Pressed += () => TryChangeStance(StanceType.Guard);
        _stanceSpreadBtn.Pressed += () => TryChangeStance(StanceType.Spread);
        _commanderBar.AddChild(_stanceAssaultBtn);
        _commanderBar.AddChild(_stanceGuardBtn);
        _commanderBar.AddChild(_stanceSpreadBtn);

        _commanderBar.AddChild(new VSeparator());

        const string momentumTooltip = "施展外功、觸發連攜、援護與承受傷害皆可累積氣勢；達 100% 時可施放掌門絕學（[R]萬劍歸宗 / [F]護山金鐘）";
        _momentumLabel = new Label
        {
            Text = "氣勢 0%",
            TooltipText = momentumTooltip,
            MouseFilter = MouseFilterEnum.Pass
        };
        _commanderBar.AddChild(_momentumLabel);
        _momentumBar = ThemeHelper.CreateBar(Color.FromHtml("#B794F4"), 16, 100);
        _momentumBar.CustomMinimumSize = new Vector2(105, 16);
        _momentumBar.Value = 0;
        _momentumBar.TooltipText = momentumTooltip;
        _commanderBar.AddChild(_momentumBar);

        _cmdSwordsStyle = ThemeHelper.MakeBox(Color.FromHtml("#2D2140"), Color.FromHtml("#B794F4"), 2, 6, 8);
        _cmdSwordsBtn = ThemeHelper.CreateAccentButton("萬劍歸宗", Color.FromHtml("#B794F4"), Color.FromHtml("#2D2140"), 14);
        _cmdSwordsBtn.AddThemeStyleboxOverride("normal", _cmdSwordsStyle);
        _cmdSwordsBtn.TooltipText = $"[R] {BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.TenThousandSwords)}";
        _cmdSwordsBtn.Pressed += () => TryCastUltimate(CommanderSkillType.TenThousandSwords);
        _commanderBar.AddChild(_cmdSwordsBtn);

        _cmdBellStyle = ThemeHelper.MakeBox(Color.FromHtml("#3A311E"), ThemeHelper.GoldAccent, 2, 6, 8);
        _cmdBellBtn = ThemeHelper.CreateAccentButton("護山金鐘", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 14);
        _cmdBellBtn.AddThemeStyleboxOverride("normal", _cmdBellStyle);
        _cmdBellBtn.TooltipText = $"[F] {BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.MountainBell)}";
        _cmdBellBtn.Pressed += () => TryCastUltimate(CommanderSkillType.MountainBell);
        _commanderBar.AddChild(_cmdBellBtn);

        _reducedMotionBtn = new Button
        {
            Text = "減震護眼",
            ToggleMode = true,
            TooltipText = "開啟後停用鏡頭震動、頓幀與強烈閃光（無障礙選項）"
        };
        _reducedMotionBtn.Toggled += pressed =>
        {
            _feedback.ReducedMotion = pressed;
            if (pressed) _feedback.Reset();
            UpdateReducedMotionStyle();
        };
        _commanderBar.AddChild(_reducedMotionBtn);
        UpdateReducedMotionStyle();

        _muteAudioBtn = new Button
        {
            Text = "音效",
            ToggleMode = true,
            TooltipText = "切換戰鬥音效靜音"
        };
        _muteAudioBtn.Toggled += pressed =>
        {
            _audio.Muted = pressed;
            if (pressed) _audio.StopAll();
            _muteAudioBtn.Text = pressed ? "靜音" : "音效";
            UpdateMuteButtonStyle();
        };
        _commanderBar.AddChild(_muteAudioBtn);
        UpdateMuteButtonStyle();

        // Right Sidebar: Inspector (Prep) & Combat Log (Battle)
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
        _combatLog = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        logVBox.AddChild(_combatLog);
        sidebar.AddChild(_logPanel);

        _presenter = new BattleEventPresenter(_feedback, _audio, _fxLayer, _combatLog);
    }

    private void OnInspectorAssignmentChanged()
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
        RefreshPrepView();
    }

    private void OnInspectorCampaignSwapRequested(string newDiscipleId)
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
        RefreshPrepView();
        _inspector.InspectCampaignDisciple(disc, slot, _campaignPrepSlots);
    }

    public void OpenCampaignMissionPrep(MissionOfferState offer)
    {
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return;

        _activeMission = offer;
        _activeCrisisWave = false;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        ApplyRecommendedFormation();
        RequestBattleTab?.Invoke();
        RefreshPrepView();
    }

    public void OpenCrisisWavePrep()
    {
        var crisis = _gameState.World.Crisis;
        if (crisis is null || !crisis.Active || crisis.Resolved) return;
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return;

        _activeMission = null;
        _activeCrisisWave = true;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        ApplyRecommendedFormation();
        RequestBattleTab?.Invoke();
        RefreshPrepView();
    }

    private void ApplyRecommendedFormation()
    {
        var recommendedId = BattleInsightAnalyzer.RecommendBestFormationId(_catalog, _campaignPrepSlots);
        var idx = _catalog.Formations.FindIndex(f => f.Id == recommendedId);
        if (idx >= 0)
        {
            _playerFormationId = recommendedId;
            _formationOption.Selected = idx;
        }
    }

    private void PopulateCampaignPrepSlots(List<BattleSlotPick> picks)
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
        _startStopBtn.Text = "開始實戰演武";
    }

    private List<BattleSlotPick> BuildDefaultCampaignPicks() =>
        BattleAdapter.BuildRoleAwarePicks(_gameState, _progService);

    private void LaunchSimulation(BattleSetup setup, string label)
    {
        ClearAllTransientBattleEffects();
        RequestBattleTab?.Invoke();
        _sim = new BattleSimulation(_catalog, setup);
        _inBattle = true;
        _paused = false;
        _tickAccumulator = 0.0;
        _liveSynergyCount = 0;
        _wasMomentumReady = false;
        _lastUltVisualState = false;
        _lastAliveSignature = -1;
        _lastRenderedStance = _sim.PlayerStance;
        _liveBattleStatusLabel.Visible = true;
        _commanderPanel.Visible = true;
        _pauseBtn.Text = "暫停";
        _startStopBtn.Text = "返回布陣";
        _stageOption.Disabled = true;
        _formationOption.Disabled = true;
        _inspector.Visible = false;
        _logPanel.Visible = true;
        _combatLog.Clear();
        _combatLog.AppendText($"[color=#E6B85C]演武開始！【{label}】（種子 {setup.Seed}）[/color]\n");
        HideResultRequested?.Invoke();
        _forecastLabel.Visible = false;
        _battleInsightLabel.Visible = false;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = false;
        var pForm = _catalog.GetFormation(setup.PlayerFormationId);
        var eForm = _catalog.GetFormation(setup.EnemyFormationId);
        _formationDescLabel.Text =
            $"目前戰役：【{label}】  |  我方陣法【{pForm.Name}】：{pForm.Description}  |  敵方陣法【{eForm.Name}】";

        _selectedSlot = null;
        RefreshCardSelections();

        _runtimeCardMap.Clear();
        foreach (var card in _cardGrid.Values)
        {
            card.SetLiveMode(true);
            card.BindEmpty();
        }
        foreach (var u in _sim.PlayerUnits.Concat(_sim.EnemyUnits))
        {
            if (_cardGrid.TryGetValue((u.Team, u.Row, u.Col), out var card))
            {
                card.BindBattleUnit(u);
                _runtimeCardMap[u.RuntimeId] = card;
            }
        }

        UpdatePlayerStanceVisuals(_sim.PlayerStance, pop: false);
        UpdateCommanderTooltips();
        UpdateSpeedButtonStyles();
        SetCommanderButtonsEnabled(true);
        RefreshBattleHud();
    }

    private Control BuildTeamGrid(TeamSide side, string headerText)
    {
        var wrap = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        wrap.AddThemeConstantOverride("separation", 8);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 8);
        var header = new Label
        {
            Text = headerText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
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
            // Left team: visual left=Back(1), visual right=Front(0)
            // Right team: visual left=Front(0), visual right=Back(1)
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

    private void LoadPreset(TeamPresetDef preset)
    {
        _playerFormationId = preset.FormationId;
        _formationOption.Selected = _catalog.Formations.FindIndex(f => f.Id == _playerFormationId);
        _playerSlots.Clear();
        foreach (var s in preset.Slots) _playerSlots.Add(s.Clone());
        _selectedSlot = null;
        UpdateFormationDesc();
    }

    private void UpdateFormationDesc()
    {
        var pForm = _catalog.GetFormation(_playerFormationId);
        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true } c)
        {
            var waveDef = _worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave);
            var eForm = _catalog.GetFormation(waveDef.EnemyTeam.FormationId);
            _formationDescLabel.Text =
                $"【實戰布陣 · 大劫】{waveDef.Title}  |  我方【{pForm.Name}】：{pForm.Description}  vs  敵方【{eForm.Name}】：{eForm.Description}";
        }
        else if (_isCampaignPrepMode && _activeMission is not null)
        {
            var eForm = _catalog.GetFormation(_activeMission.EnemyTeam.FormationId);
            _formationDescLabel.Text =
                $"【實戰布陣 · 委託】{_activeMission.Title}  |  我方【{pForm.Name}】：{pForm.Description}  vs  敵方【{eForm.Name}】：{eForm.Description}";
        }
        else
        {
            var stage = _catalog.Stages[_stageIndex];
            var eForm = _catalog.GetFormation(stage.EnemyTeam.FormationId);
            _formationDescLabel.Text =
                $"我方陣法【{pForm.Name}】：{pForm.Description}   |   敵方【{stage.Name} · {eForm.Name}】：{eForm.Description}";
        }
    }

    private TeamPresetDef GetCurrentPrepEnemyTeam()
    {
        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true } c)
            return _worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave).EnemyTeam;
        if (_isCampaignPrepMode && _activeMission is not null)
            return _activeMission.EnemyTeam;
        return _catalog.Stages[_stageIndex].EnemyTeam;
    }

    private List<SlotAssignment> GetCurrentPrepPlayerSlots() =>
        _isCampaignPrepMode ? _campaignPrepSlots : _playerSlots;

    public void OnSlotClicked(TeamSide team, int row, int col)
    {
        if (_inBattle) return;

        var enemyTeam = GetCurrentPrepEnemyTeam();
        if (team == TeamSide.Enemy)
        {
            var enemySlot = enemyTeam.Slots.FirstOrDefault(s => s.Row == row && s.Col == col);
            _selectedSlot = (team, row, col);
            _inspector.InspectSlot(enemySlot, readOnly: true);
            RefreshCardSelections();
            return;
        }

        var activeSlots = GetCurrentPrepPlayerSlots();
        // Player side: select or swap/move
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
                RefreshPrepView();
                return;
            }
        }

        var slot = activeSlots.FirstOrDefault(s => s.Row == row && s.Col == col);
        _selectedSlot = (TeamSide.Player, row, col);
        if (_isCampaignPrepMode && slot is not null)
        {
            var disc = _gameState.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
            if (disc is not null) _inspector.InspectCampaignDisciple(disc, slot, activeSlots);
            else _inspector.InspectSlot(slot, readOnly: true);

            var deployedIds = _campaignPrepSlots.Select(s => s.DiscipleId).ToHashSet(StringComparer.Ordinal);
            var bench = _gameState.Disciples
                .Where(d => d.InjuryStatus != InjuryStatus.Dead && !deployedIds.Contains(d.Id))
                .Select(d => (d.Id, $"{d.Name} (戰力 {_progService.ComputeEffectiveStats(d).CombatPowerScore})"))
                .ToList();
            _inspector.SetSwapCandidates(bench);
        }
        else
        {
            _inspector.InspectSlot(slot, readOnly: false, activeSlots);
            _inspector.SetSwapCandidates([]);
        }
        RefreshCardSelections();
    }

    public void RefreshPrepView()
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

        _inspector.SetPrepContext(activeSlots, enemyTeam.Slots, nameOverrides);
        UpdateFormationDesc();
        if (_sandboxControlsRow is not null) _sandboxControlsRow.Visible = !_isCampaignPrepMode;
        if (_backToWorldBtn is not null) _backToWorldBtn.Visible = _isCampaignPrepMode;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = _isCampaignPrepMode && !_inBattle;

        var previews = TargetSelector.ComputeOpeningTargetPreviews(_catalog, activeSlots, enemyTeam.Slots, nameOverrides);
        var previewByAttacker = previews.ToDictionary(p => p.AttackerKey, StringComparer.Ordinal);
        var incomingCountByTarget = previews
            .GroupBy(p => p.PrimaryTargetKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        foreach (var (key, card) in _cardGrid)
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
                if (disc is not null) card.BindCampaignPrep(_catalog, _progCatalog, _progService, disc, slot);
                else card.BindPrep(_catalog, slot);
                ApplyPrepCoverBadge(card, slot, activeSlots);
            }
            else if (key.Team == TeamSide.Enemy)
            {
                card.BindPrep(_catalog, slot, enemyTeam.StatScale);
            }
            else
            {
                card.BindPrep(_catalog, slot);
                if (key.Team == TeamSide.Player)
                {
                    ApplyPrepCoverBadge(card, slot, activeSlots);
                }
            }

            var slotKey = TargetSelector.MakeSlotKey(key.Team, key.Row, key.Col);
            previewByAttacker.TryGetValue(slotKey, out var outgoing);
            incomingCountByTarget.TryGetValue(slotKey, out var incomingCount);

            if (key.Team == TeamSide.Player)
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

        UpdateBattleForecast();
        RefreshCardSelections();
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

    private void UpdateBattleForecast()
    {
        if (!_isCampaignPrepMode || _inBattle)
        {
            _forecastLabel.Visible = false;
            _battleInsightLabel.Visible = false;
            return;
        }

        var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
        if (picks.Count == 0)
        {
            _forecastLabel.Visible = false;
            _battleInsightLabel.Visible = false;
            return;
        }

        var enemyTeam = GetCurrentPrepEnemyTeam();
        var seed = _activeCrisisWave && _gameState.World.Crisis is { Active: true } c
            ? DeterministicSeed.Derive(_gameState.CampaignSeed, "crisis_battle", c.CurrentWave)
            : DeterministicSeed.Derive(_gameState.CampaignSeed, "mission_battle", _gameState.Clock.Year, _gameState.Clock.Month, _gameState.Clock.Decade);
        var report = _battleAdapter.ForecastBattle(_gameState, picks, _playerFormationId, enemyTeam, seed, samples: 5);
        var riskText = report.AtRiskUnitNames is { Count: > 0 }
            ? $"高危：{string.Join("、", report.AtRiskUnitNames)}"
            : "預估零戰損";
        var threatText = report.EnemyThreatHints.Count > 0 ? $"  |  敵方威脅：{string.Join(" / ", report.EnemyThreatHints)}" : "";
        _forecastLabel.Text =
            $"【戰前推演 · {report.VerdictLabel}】模擬勝率 {report.WinRatePercent:F0}% ({report.SimulatedWins}/{report.SimulatedTotal})  |  均時 {report.AverageDurationSeconds:F1}s  |  {riskText}  |  戰力 {report.PlayerPower} vs {report.EnemyPower}{threatText}";
        _forecastLabel.AddThemeColorOverride("font_color",
            report.WinRatePercent >= 60 ? Color.FromHtml("#68D391") :
            report.WinRatePercent >= 40 ? ThemeHelper.GoldAccent :
            ThemeHelper.EnemyAccent);
        _forecastLabel.Visible = _battleModeRoot.Visible;

        var insightParts = new List<string>();
        if (report.SynergyNotes is { Count: > 0 })
            insightParts.Add(string.Join(" · ", report.SynergyNotes));
        if (report.CounterTips is { Count: > 0 })
            insightParts.Add("對策：" + string.Join("；", report.CounterTips));

        _battleInsightLabel.Text = string.Join("  |  ", insightParts);
        _battleInsightLabel.Visible = _forecastLabel.Visible && insightParts.Count > 0;
    }

    private void RefreshCardSelections()
    {
        foreach (var (key, card) in _cardGrid)
        {
            card.SetSelected(_selectedSlot == key);
        }
    }

    public void StartBattle()
    {
        _feedback.Reset();
        if (int.TryParse(_seedInput.Text, out var parsed)) _seed = parsed;
        else _seedInput.Text = _seed.ToString();

        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true, Resolved: false } c)
        {
            var waveDef = _worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave);
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = DeterministicSeed.Derive(_gameState.CampaignSeed, "crisis_battle", c.CurrentWave);
            var setup = _battleAdapter.CompileSetup(_gameState, picks, _playerFormationId, waveDef.EnemyTeam, seed);
            LaunchSimulation(setup, waveDef.Title);
            return;
        }

        if (_isCampaignPrepMode && _activeMission is not null)
        {
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = DeterministicSeed.Derive(_gameState.CampaignSeed, "mission_battle", _gameState.Clock.Year, _gameState.Clock.Month, _gameState.Clock.Decade);
            var setup = _battleAdapter.CompileSetup(_gameState, picks, _playerFormationId, _activeMission.EnemyTeam, seed);
            LaunchSimulation(setup, _activeMission.Title);
            return;
        }

        _activeMission = null;
        _activeCrisisWave = false;
        _activeCampaignPicks = null;
        _isCampaignPrepMode = false;

        var stage = _catalog.Stages[_stageIndex];
        var sandboxSetup = new BattleSetup
        {
            Seed = _seed,
            PlayerFormationId = _playerFormationId,
            PlayerSlots = _playerSlots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        };
        LaunchSimulation(sandboxSetup, stage.Name);
    }

    public void ExitBattleToPrep()
    {
        ClearAllTransientBattleEffects();
        _inBattle = false;
        _sim = null;
        _wasMomentumReady = false;
        _lastUltVisualState = false;
        _lastAliveSignature = -1;
        _liveBattleStatusLabel.Visible = false;
        _commanderPanel.Visible = false;
        _playerStanceBadgePanel.Visible = false;
        _playerArenaFrameStyle.BorderColor = ThemeHelper.BorderSubtle with { A = 0.45f };
        _playerArenaFrameStyle.BgColor = Color.FromHtml("#181C24") with { A = 0.2f };
        _startStopBtn.Text = "開始演武";
        _stageOption.Disabled = false;
        _formationOption.Disabled = false;
        _inspector.Visible = true;
        _logPanel.Visible = false;
        HideResultRequested?.Invoke();
        SetCommanderButtonsEnabled(false);
        UpdateSpeedButtonStyles();
        foreach (var card in _cardGrid.Values) card.SetLiveMode(false);
        RefreshPrepView();
    }

    public void SkipBattleToEnd()
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return;
        ClearAllTransientBattleEffects();
        while (!_sim.IsEnded)
        {
            var events = _sim.StepTick();
            ApplyBattleEvents(events, animate: false);
        }
        RefreshBattleHud();
    }

    private void ClearAllTransientBattleEffects()
    {
        BattleVfxHelper.ClearLayer(_fxLayer);
        if (_feedback is not null && GodotObject.IsInstanceValid(_feedback)) _feedback.Reset();
        if (_audio is not null && GodotObject.IsInstanceValid(_audio)) _audio.StopAll();
        if (_stanceBadgeTween is not null && _stanceBadgeTween.IsValid()) _stanceBadgeTween.Kill();
        if (_ultReadyTween is not null && _ultReadyTween.IsValid()) _ultReadyTween.Kill();
        if (_playerStanceBadgePanel is not null && GodotObject.IsInstanceValid(_playerStanceBadgePanel))
            _playerStanceBadgePanel.Scale = Vector2.One;
        if (_momentumBar is not null && GodotObject.IsInstanceValid(_momentumBar))
            _momentumBar.Scale = Vector2.One;
        foreach (var card in _cardGrid.Values)
        {
            if (GodotObject.IsInstanceValid(card)) card.ResetTransientEffects();
        }
    }

    public override void _ExitTree()
    {
        ClearAllTransientBattleEffects();
        if (_inspector is not null && GodotObject.IsInstanceValid(_inspector))
        {
            _inspector.AssignmentChanged -= OnInspectorAssignmentChanged;
            _inspector.CampaignSwapRequested -= OnInspectorCampaignSwapRequested;
        }
        foreach (var card in _cardGrid.Values)
        {
            if (GodotObject.IsInstanceValid(card))
            {
                card.SlotClicked -= OnSlotClicked;
            }
        }
    }

    internal int GetActiveVfxNodeCount() =>
        GodotObject.IsInstanceValid(_fxLayer) ? _fxLayer.GetChildCount() : 0;

    internal int GetActiveFloatingLabelCount() =>
        _cardGrid.Values.Where(GodotObject.IsInstanceValid).Sum(c => c.ActiveFloatingLabelCount);

    internal bool IsFeedbackHitStopped() =>
        _feedback is not null && GodotObject.IsInstanceValid(_feedback) && _feedback.IsHitStopped;

    internal bool TriggerStanceForQa(StanceType stance)
    {
        if (!_inBattle || _sim is null || _sim.IsEnded) return false;
        var events = new List<BattleEvent>();
        if (_sim.TrySetStance(TeamSide.Player, stance, events))
        {
            ApplyBattleEvents(events, animate: true);
            RefreshBattleHud();
            return true;
        }
        return false;
    }

    private void TryChangeStance(StanceType stance)
    {
        if (_sim is null || _sim.IsEnded) return;
        var events = new List<BattleEvent>();
        if (_sim.TrySetStance(TeamSide.Player, stance, events))
        {
            ApplyBattleEvents(events);
            RefreshBattleHud();
        }
    }

    private void TryCastUltimate(CommanderSkillType skillType)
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
                _combatLog.AppendText($"[color=#E6B85C][{ended.TimeSeconds:F1}s] 演武結束！勝方：{(ended.Result.Winner == TeamSide.Player ? "我方" : "敵方")}[/color]\n");
                IReadOnlyList<string>? campaignLines = null;
                BattleCampaignOutcome? liveOutcome = null;
                var isCampaignBattle = false;
                if (_activeCrisisWave && _activeCampaignPicks is not null)
                {
                    liveOutcome = _campaignEngine.ResolveCrisisWaveBattle(_gameState, _playerFormationId, _activeCampaignPicks, ended.Result);
                    campaignLines = liveOutcome.SummaryLines;
                    isCampaignBattle = true;
                    _activeCrisisWave = false;
                    _activeCampaignPicks = null;
                    AutoSaveRequested?.Invoke();
                    CampaignStateChanged?.Invoke();
                }
                else if (_activeMission is not null && _activeCampaignPicks is not null)
                {
                    liveOutcome = _campaignEngine.CompleteLiveMissionBattle(_gameState, _activeMission, _activeCampaignPicks, ended.Result);
                    campaignLines = liveOutcome.SummaryLines;
                    isCampaignBattle = true;
                    _activeMission = null;
                    _activeCampaignPicks = null;
                    AutoSaveRequested?.Invoke();
                    CampaignStateChanged?.Invoke();
                }
                ShowResultRequested?.Invoke(
                    ended.Result,
                    _stageIndex + 1 < _catalog.Stages.Count,
                    campaignLines,
                    isCampaignBattle,
                    GetCurrentPrepPlayerSlots(),
                    liveOutcome);
                continue;
            }

            _presenter.PresentEvent(evt, _sim, _runtimeCardMap, _speedMultiplier, animate, () => _liveSynergyCount++);
            if (evt is StanceChangedEvent { Team: TeamSide.Player } st)
            {
                UpdatePlayerStanceVisuals(st.Stance, pop: animate);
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

        _momentumBar.Value = _sim.PlayerMomentum;
        var canUlt = !_sim.IsEnded && _sim.PlayerMomentum >= 100.0;
        _momentumLabel.Text = canUlt ? "氣勢 滿（可施放絕學）" : $"氣勢 {(int)_sim.PlayerMomentum}%";
        _momentumLabel.AddThemeColorOverride("font_color", canUlt ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);

        if (canUlt && !_wasMomentumReady)
        {
            _presenter.PresentUltimateReady(_speedMultiplier);
            if (!_feedback.ReducedMotion)
            {
                if (_ultReadyTween is not null && _ultReadyTween.IsValid()) _ultReadyTween.Kill();
                _momentumBar.PivotOffset = _momentumBar.Size * 0.5f;
                _momentumBar.Scale = new Vector2(1.06f, 1.32f);
                _ultReadyTween = CreateTween();
                _ultReadyTween.SetIgnoreTimeScale(true);
                _ultReadyTween.TweenProperty(_momentumBar, "scale", Vector2.One, 0.24)
                    .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            }
        }
        _wasMomentumReady = canUlt;

        var pAlive = _sim.PlayerUnits.Count(u => u.IsAlive);
        var eAlive = _sim.EnemyUnits.Count(u => u.IsAlive);
        var aliveSig = pAlive * 100 + eAlive;
        if (aliveSig != _lastAliveSignature)
        {
            _lastAliveSignature = aliveSig;
            UpdateCommanderTooltips();
        }

        var stanceName = BattleSimulation.GetStanceDisplayName(_sim.PlayerStance);
        _liveBattleStatusLabel.Text =
            $"戰時 {_sim.ElapsedSeconds:F1}s  |  我方存活 {pAlive}/{_sim.PlayerUnits.Count} vs 敵方存活 {eAlive}/{_sim.EnemyUnits.Count}  |  連攜觸發 {_liveSynergyCount} 次  |  當前陣勢：{stanceName}";

        if (_sim.PlayerStance != _lastRenderedStance)
        {
            UpdatePlayerStanceVisuals(_sim.PlayerStance, pop: false);
        }

        _cmdSwordsBtn.Disabled = !canUlt;
        _cmdBellBtn.Disabled = !canUlt;
        if (canUlt)
        {
            _lastUltVisualState = true;
            UpdateUltimatePulseOnly();
        }
        else if (_lastUltVisualState)
        {
            _lastUltVisualState = false;
            _cmdSwordsStyle.BgColor = Color.FromHtml("#2D2140");
            _cmdSwordsStyle.BorderColor = Color.FromHtml("#B794F4");
            _cmdBellStyle.BgColor = Color.FromHtml("#3A311E");
            _cmdBellStyle.BorderColor = ThemeHelper.GoldAccent;
        }

        var cd = _sim.PlayerStanceCooldown;
        var cdSuffix = cd > 0 ? $" ({cd:F1}s)" : "";
        _stanceAssaultBtn.Text = (_sim.PlayerStance == StanceType.Assault ? "● " : "") + "鋒矢強攻" + cdSuffix;
        _stanceGuardBtn.Text = (_sim.PlayerStance == StanceType.Guard ? "● " : "") + "龜甲守禦" + cdSuffix;
        _stanceSpreadBtn.Text = (_sim.PlayerStance == StanceType.Spread ? "● " : "") + "散陣避鋒" + cdSuffix;

        UpdateStanceButtonHighlight(_stanceAssaultStyle, _sim.PlayerStance == StanceType.Assault, ThemeHelper.EnemyAccent, Color.FromHtml("#3A1F23"));
        UpdateStanceButtonHighlight(_stanceGuardStyle, _sim.PlayerStance == StanceType.Guard, ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"));
        UpdateStanceButtonHighlight(_stanceSpreadStyle, _sim.PlayerStance == StanceType.Spread, ThemeHelper.QiCyan, Color.FromHtml("#16303D"));

        var stanceDisabled = _sim.IsEnded || cd > 0;
        _stanceAssaultBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Assault;
        _stanceGuardBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Guard;
        _stanceSpreadBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Spread;
    }

    private void UpdateUltimatePulseOnly()
    {
        var pulse = _feedback.ReducedMotion
            ? 0.6f
            : 0.85f + 0.15f * (float)Math.Sin(Time.GetTicksMsec() * 0.008);
        _cmdSwordsStyle.BgColor = Color.FromHtml("#443063");
        _cmdSwordsStyle.BorderColor = Color.FromHtml("#D6BCFA").Lightened(pulse * 0.25f);
        _cmdBellStyle.BgColor = Color.FromHtml("#574620");
        _cmdBellStyle.BorderColor = ThemeHelper.GoldAccent.Lightened(pulse * 0.25f);
    }

    private static void UpdateStanceButtonHighlight(StyleBoxFlat style, bool active, Color accent, Color activeBg)
    {
        style.BgColor = active ? activeBg : ThemeHelper.PanelAlt;
        style.BorderColor = active ? accent : ThemeHelper.BorderSubtle;
        var bw = active ? 2 : 1;
        style.BorderWidthLeft = bw;
        style.BorderWidthRight = bw;
        style.BorderWidthTop = bw;
        style.BorderWidthBottom = bw;
    }

    private void UpdatePlayerStanceVisuals(StanceType stance, bool pop)
    {
        _lastRenderedStance = stance;
        var (text, accent, bg) = stance switch
        {
            StanceType.Assault => ("鋒矢強攻", ThemeHelper.EnemyAccent, Color.FromHtml("#331D20")),
            StanceType.Guard => ("龜甲守禦", ThemeHelper.GoldAccent, Color.FromHtml("#332917")),
            _ => ("散陣避鋒", ThemeHelper.QiCyan, Color.FromHtml("#152A36"))
        };
        _playerStanceBadgePanel.Visible = _inBattle;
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

    private void UpdateCommanderTooltips()
    {
        if (_sim is null) return;
        _cmdSwordsBtn.TooltipText = $"[R] {_sim.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.TenThousandSwords)}";
        _cmdBellBtn.TooltipText = $"[F] {_sim.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.MountainBell)}";
    }

    public void UpdateSpeedButtonStyles()
    {
        if (_pauseBtn is null || _spd1Btn is null || _spd2Btn is null || _spd4Btn is null) return;

        static void ApplySpeedStyle(Button btn, bool active)
        {
            var bg = active ? Color.FromHtml("#3B3019") : ThemeHelper.PanelAlt;
            var border = active ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle;
            var width = active ? 2 : 1;
            btn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, width, 6, 8));
            btn.AddThemeColorOverride("font_color", active ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
        }

        ApplySpeedStyle(_spd1Btn, Math.Abs(_speedMultiplier - 1.0) < 0.01);
        ApplySpeedStyle(_spd2Btn, Math.Abs(_speedMultiplier - 2.0) < 0.01);
        ApplySpeedStyle(_spd4Btn, Math.Abs(_speedMultiplier - 4.0) < 0.01);

        if (_paused)
        {
            var amber = Color.FromHtml("#F6AD55");
            _pauseBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#3D2B17"), amber, 2, 6, 8));
            _pauseBtn.AddThemeColorOverride("font_color", amber);
        }
        else
        {
            _pauseBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            _pauseBtn.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        }
    }


    private void UpdateReducedMotionStyle()
    {
        if (_reducedMotionBtn is null) return;
        var active = _feedback.ReducedMotion;
        var bg = active ? Color.FromHtml("#1D383A") : ThemeHelper.PanelAlt;
        var border = active ? ThemeHelper.PlayerAccent : ThemeHelper.BorderSubtle;
        _reducedMotionBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, active ? 2 : 1, 6, 8));
        _reducedMotionBtn.AddThemeColorOverride("font_color", active ? ThemeHelper.PlayerAccent : ThemeHelper.TextMuted);
    }

    private void UpdateMuteButtonStyle()
    {
        if (_muteAudioBtn is null) return;
        var muted = _audio.Muted;
        var bg = muted ? Color.FromHtml("#332224") : ThemeHelper.PanelAlt;
        var border = muted ? ThemeHelper.EnemyAccent : ThemeHelper.BorderSubtle;
        _muteAudioBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, muted ? 2 : 1, 6, 8));
        _muteAudioBtn.AddThemeColorOverride("font_color", muted ? ThemeHelper.EnemyAccent : ThemeHelper.TextMuted);
    }

    private void SetCommanderButtonsEnabled(bool enabled)
    {
        _pauseBtn.Disabled = !enabled;
        _spd1Btn.Disabled = !enabled;
        _spd2Btn.Disabled = !enabled;
        _spd4Btn.Disabled = !enabled;
        _skipBtn.Disabled = !enabled;
        _stanceAssaultBtn.Disabled = !enabled;
        _stanceGuardBtn.Disabled = !enabled;
        _stanceSpreadBtn.Disabled = !enabled;
        _cmdSwordsBtn.Disabled = true;
        _cmdBellBtn.Disabled = true;
    }
}
