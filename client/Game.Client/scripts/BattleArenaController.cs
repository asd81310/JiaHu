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
    private Tween? _arenaShakeTween;
    private Vector2 _arenaRestPos;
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

        if (!_paused)
        {
            _tickAccumulator += delta * _speedMultiplier;
            var steps = 0;
            while (_tickAccumulator >= BattleSimulation.TickDelta && !_sim.IsEnded && steps < 10)
            {
                _tickAccumulator -= BattleSimulation.TickDelta;
                var events = _sim.StepTick();
                ApplyBattleEvents(events);
                steps++;
            }
        }

        RefreshBattleHud();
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

        var arenaPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        arenaPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#181C24"), ThemeHelper.BorderSubtle, 1, 10, 14));
        arenaColumn.AddChild(arenaPanel);

        var arenaHBox = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        arenaHBox.AddThemeConstantOverride("separation", 24);
        arenaPanel.AddChild(arenaHBox);
        _arenaHBox = arenaHBox;

        // Player grid (Back Col on left, Front Col facing center)
        arenaHBox.AddChild(BuildTeamGrid(TeamSide.Player, "我方陣營（右列前排）"));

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
            TooltipText = BattleSimulation.GetStanceEffectSummary(StanceType.Assault)
        };
        _stanceGuardBtn = new Button
        {
            Text = "龜甲守禦",
            TooltipText = BattleSimulation.GetStanceEffectSummary(StanceType.Guard)
        };
        _stanceSpreadBtn = new Button
        {
            Text = "散陣避鋒",
            TooltipText = BattleSimulation.GetStanceEffectSummary(StanceType.Spread)
        };
        _stanceAssaultBtn.Pressed += () => TryChangeStance(StanceType.Assault);
        _stanceGuardBtn.Pressed += () => TryChangeStance(StanceType.Guard);
        _stanceSpreadBtn.Pressed += () => TryChangeStance(StanceType.Spread);
        _commanderBar.AddChild(_stanceAssaultBtn);
        _commanderBar.AddChild(_stanceGuardBtn);
        _commanderBar.AddChild(_stanceSpreadBtn);

        _commanderBar.AddChild(new VSeparator());

        const string momentumTooltip = "施展外功、觸發連攜、援護與承受傷害皆可累積氣勢；達 100% 時可施放掌門絕學（萬劍歸宗 / 護山金鐘）";
        _momentumLabel = new Label
        {
            Text = "氣勢 0%",
            TooltipText = momentumTooltip,
            MouseFilter = MouseFilterEnum.Pass
        };
        _commanderBar.AddChild(_momentumLabel);
        _momentumBar = ThemeHelper.CreateBar(Color.FromHtml("#B794F4"), 16, 100);
        _momentumBar.CustomMinimumSize = new Vector2(120, 16);
        _momentumBar.Value = 0;
        _momentumBar.TooltipText = momentumTooltip;
        _commanderBar.AddChild(_momentumBar);

        _cmdSwordsBtn = ThemeHelper.CreateAccentButton("萬劍歸宗", Color.FromHtml("#B794F4"), Color.FromHtml("#2D2140"), 14);
        _cmdSwordsBtn.TooltipText = BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.TenThousandSwords);
        _cmdSwordsBtn.Pressed += () => TryCastUltimate(CommanderSkillType.TenThousandSwords);
        _commanderBar.AddChild(_cmdSwordsBtn);

        _cmdBellBtn = ThemeHelper.CreateAccentButton("護山金鐘", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 14);
        _cmdBellBtn.TooltipText = BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.MountainBell);
        _cmdBellBtn.Pressed += () => TryCastUltimate(CommanderSkillType.MountainBell);
        _commanderBar.AddChild(_cmdBellBtn);

        // Right Sidebar: Inspector (Prep) & Combat Log (Battle)
        var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        sidebar.AddThemeConstantOverride("separation", 10);
        mainSplit.AddChild(sidebar);

        _inspector = new PrepInspectorPanel();
        _inspector.AssignmentChanged += () =>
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
        };
        _inspector.CampaignSwapRequested += newDiscipleId =>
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
        };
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
        RequestBattleTab?.Invoke();
        _sim = new BattleSimulation(_catalog, setup);
        _inBattle = true;
        _paused = false;
        _tickAccumulator = 0.0;
        _liveSynergyCount = 0;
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

        UpdateSpeedButtonStyles();
        SetCommanderButtonsEnabled(true);
        RefreshBattleHud();
    }

    private Control BuildTeamGrid(TeamSide side, string headerText)
    {
        var wrap = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        wrap.AddThemeConstantOverride("separation", 8);

        var header = new Label
        {
            Text = headerText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        header.AddThemeFontSizeOverride("font_size", 16);
        header.AddThemeColorOverride("font_color", side == TeamSide.Player ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent);
        wrap.AddChild(header);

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
            ? _gameState.CampaignSeed + 7000 + c.CurrentWave * 31
            : _gameState.CampaignSeed + _gameState.Clock.Year * 100 + _gameState.Clock.Month * 10 + _gameState.Clock.Decade;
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
        if (int.TryParse(_seedInput.Text, out var parsed)) _seed = parsed;
        else _seedInput.Text = _seed.ToString();

        if (_isCampaignPrepMode && _activeCrisisWave && _gameState.World.Crisis is { Active: true, Resolved: false } c)
        {
            var waveDef = _worldCatalog.EndgameCrisis.Waves.First(w => w.WaveNumber == c.CurrentWave);
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = _gameState.CampaignSeed + 7000 + c.CurrentWave * 31;
            var setup = _battleAdapter.CompileSetup(_gameState, picks, _playerFormationId, waveDef.EnemyTeam, seed);
            LaunchSimulation(setup, waveDef.Title);
            return;
        }

        if (_isCampaignPrepMode && _activeMission is not null)
        {
            var picks = _campaignPrepSlots.Select(s => new BattleSlotPick(s.DiscipleId, s.Row, s.Col)).ToList();
            _activeCampaignPicks = picks;
            var seed = _gameState.CampaignSeed + _gameState.Clock.Year * 100 + _gameState.Clock.Month * 10 + _gameState.Clock.Decade;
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
        _inBattle = false;
        _sim = null;
        _liveBattleStatusLabel.Visible = false;
        _commanderPanel.Visible = false;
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
        while (!_sim.IsEnded)
        {
            var events = _sim.StepTick();
            ApplyBattleEvents(events, animate: false);
        }
        RefreshBattleHud();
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
            switch (evt)
            {
                case UnitActedEvent acted when animate:
                    if (_runtimeCardMap.TryGetValue(acted.AttackerId, out var attackerCard))
                    {
                        attackerCard.PlayAttackLunge(acted.Team == TeamSide.Player);
                        if (acted.IsActiveSkill)
                        {
                            var fxColor = acted.Team == TeamSide.Player ? ThemeHelper.QiCyan : ThemeHelper.BleedRed;
                            foreach (var tid in acted.TargetIds)
                            {
                                if (_runtimeCardMap.TryGetValue(tid, out var tc))
                                {
                                    BattleVfxHelper.SpawnWuxiaArc(this, _fxLayer, attackerCard, tc, fxColor);
                                    BattleVfxHelper.SpawnImpactBurst(this, _fxLayer, tc, fxColor, isGuardBreak: false);
                                }
                            }
                        }
                    }
                    break;

                case DamageEvent dmg:
                    if (animate && _runtimeCardMap.TryGetValue(dmg.TargetUnitId, out var targetCard))
                    {
                        targetCard.PlayHitFlash();
                        var isHeavy = dmg.Amount >= 100 || dmg.TagLabel == "反擊" || dmg.TagLabel == "破韌";
                        Color col;
                        if (dmg.IsTrueDamage)
                            col = ThemeHelper.BleedRed;
                        else if (isHeavy)
                            col = ThemeHelper.GoldAccent;
                        else if (targetCard.Team == TeamSide.Enemy)
                            col = Color.FromHtml("#FFF7E6");
                        else
                            col = Color.FromHtml("#FEB2B2");
                        var label = string.IsNullOrEmpty(dmg.TagLabel) ? $"-{(int)dmg.Amount}" : $"{dmg.TagLabel} -{(int)dmg.Amount}";
                        targetCard.SpawnFloatingText(label, col, large: dmg.IsTrueDamage || isHeavy);
                    }
                    break;

                case SynergyEvent syn:
                    _liveSynergyCount++;
                    _combatLog.AppendText($"[color=#E6B85C][{syn.TimeSeconds:F1}s] {syn.UnitName} 觸發【{syn.RuleName}】{syn.LabelText}[/color]\n");
                    if (animate && _runtimeCardMap.TryGetValue(syn.UnitId, out var synCard))
                    {
                        synCard.SpawnFloatingText(syn.LabelText, ThemeHelper.GoldAccent, large: true);
                        UnitCardView? synTargetCard = null;
                        if (!string.IsNullOrEmpty(syn.TargetId) && _runtimeCardMap.TryGetValue(syn.TargetId, out var directTarget) && directTarget.Visible)
                        {
                            synTargetCard = directTarget;
                        }
                        else if (_sim is not null)
                        {
                            var livingOpponent = (synCard.Team == TeamSide.Player ? _sim.EnemyUnits : _sim.PlayerUnits)
                                .FirstOrDefault(u => u.IsAlive);
                            if (livingOpponent is not null && _runtimeCardMap.TryGetValue(livingOpponent.RuntimeId, out var fallbackCard) && fallbackCard.Visible)
                                synTargetCard = fallbackCard;
                        }
                        if (synTargetCard is not null && synTargetCard != synCard)
                            BattleVfxHelper.SpawnWuxiaArc(this, _fxLayer, synCard, synTargetCard, ThemeHelper.GoldAccent, isSynergy: true);
                    }
                    break;

                case GuardBrokenEvent gb:
                    _combatLog.AppendText($"[color=#F6AD55][{gb.TimeSeconds:F1}s] {gb.TargetName} 護體破韌！[/color]\n");
                    if (animate && _runtimeCardMap.TryGetValue(gb.TargetId, out var gbCard))
                    {
                        gbCard.SpawnFloatingText("破韌!", ThemeHelper.GoldAccent, large: true);
                        gbCard.PlayGuardBreakShake();
                        BattleVfxHelper.SpawnImpactBurst(this, _fxLayer, gbCard, ThemeHelper.GoldAccent, isGuardBreak: true);
                        BattleVfxHelper.PlayArenaShake(this, _arenaHBox, ref _arenaShakeTween, ref _arenaRestPos, 6f, 0.18);
                    }
                    break;

                case HealEvent heal:
                    if (animate && _runtimeCardMap.TryGetValue(heal.TargetUnitId, out var healCard))
                    {
                        healCard.SpawnFloatingText($"+{(int)heal.Amount}", Color.FromHtml("#68D391"));
                    }
                    break;

                case StanceChangedEvent st:
                    _combatLog.AppendText($"[color=#4FC3F7][{st.TimeSeconds:F1}s] 我方變陣：{st.DisplayName}[/color]\n");
                    break;

                case CommanderSkillEvent cs:
                    _combatLog.AppendText($"[color=#B794F4][{cs.TimeSeconds:F1}s] 掌門施展【{cs.SkillName}】！[/color]\n");
                    if (animate)
                    {
                        if (cs.SkillName.Contains("萬劍"))
                        {
                            BattleVfxHelper.PlayArenaShake(this, _arenaHBox, ref _arenaShakeTween, ref _arenaRestPos, 7f, 0.20);
                            var origin = _runtimeCardMap.Values.FirstOrDefault(c => c.Team == TeamSide.Player && c.Visible);
                            foreach (var ec in _runtimeCardMap.Values.Where(c => c.Team == TeamSide.Enemy && c.Visible))
                            {
                                if (origin is not null) BattleVfxHelper.SpawnWuxiaArc(this, _fxLayer, origin, ec, Color.FromHtml("#B794F4"), isHeavy: true);
                                BattleVfxHelper.SpawnImpactBurst(this, _fxLayer, ec, Color.FromHtml("#B794F4"), isGuardBreak: false);
                                ec.PlayHitFlash();
                            }
                        }
                        else if (cs.SkillName.Contains("金鐘"))
                        {
                            foreach (var pc in _runtimeCardMap.Values.Where(c => c.Team == TeamSide.Player && c.Visible))
                            {
                                BattleVfxHelper.SpawnImpactBurst(this, _fxLayer, pc, ThemeHelper.GoldAccent, isGuardBreak: false);
                                pc.SpawnFloatingText("護山金鐘!", ThemeHelper.GoldAccent, large: true);
                            }
                        }
                    }
                    break;

                case UnitDefeatedEvent def:
                    _combatLog.AppendText($"[color=#E05A5A][{def.TimeSeconds:F1}s] {def.UnitName} 重傷退場！[/color]\n");
                    break;

                case BattleEndedEvent ended:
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
                    break;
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

        var pAlive = _sim.PlayerUnits.Count(u => u.IsAlive);
        var eAlive = _sim.EnemyUnits.Count(u => u.IsAlive);
        var stanceName = BattleSimulation.GetStanceDisplayName(_sim.PlayerStance);
        _liveBattleStatusLabel.Text =
            $"戰時 {_sim.ElapsedSeconds:F1}s  |  我方存活 {pAlive}/{_sim.PlayerUnits.Count} vs 敵方存活 {eAlive}/{_sim.EnemyUnits.Count}  |  連攜觸發 {_liveSynergyCount} 次  |  當前陣勢：{stanceName}";

        _cmdSwordsBtn.Disabled = !canUlt;
        _cmdBellBtn.Disabled = !canUlt;
        if (canUlt)
        {
            var pulse = 0.85f + 0.15f * (float)Math.Sin(Time.GetTicksMsec() * 0.008);
            var swordsBorder = Color.FromHtml("#D6BCFA").Lightened(pulse * 0.25f);
            var bellBorder = ThemeHelper.GoldAccent.Lightened(pulse * 0.25f);
            _cmdSwordsBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#443063"), swordsBorder, 2, 6, 8));
            _cmdBellBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#574620"), bellBorder, 2, 6, 8));
        }
        else
        {
            _cmdSwordsBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#2D2140"), Color.FromHtml("#B794F4"), 2, 6, 8));
            _cmdBellBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#3A311E"), ThemeHelper.GoldAccent, 2, 6, 8));
        }

        var cd = _sim.PlayerStanceCooldown;
        var cdSuffix = cd > 0 ? $" ({cd:F1}s)" : "";
        _stanceAssaultBtn.Text = (_sim.PlayerStance == StanceType.Assault ? "● " : "") + "鋒矢強攻" + cdSuffix;
        _stanceGuardBtn.Text = (_sim.PlayerStance == StanceType.Guard ? "● " : "") + "龜甲守禦" + cdSuffix;
        _stanceSpreadBtn.Text = (_sim.PlayerStance == StanceType.Spread ? "● " : "") + "散陣避鋒" + cdSuffix;

        var stanceDisabled = _sim.IsEnded || cd > 0;
        _stanceAssaultBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Assault;
        _stanceGuardBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Guard;
        _stanceSpreadBtn.Disabled = stanceDisabled || _sim.PlayerStance == StanceType.Spread;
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
