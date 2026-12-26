using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class Main : Control
{
    private GameCatalog _catalog = null!;
    private ProgressionCatalog _progCatalog = null!;
    private WorldCatalog _worldCatalog = null!;
    private NarrativeCatalog _narrativeCatalog = null!;
    private EquipmentExpansionCatalog _equipmentExpansion = null!;
    private ConstructionCatalog _constructionCatalog = null!;
    private DiscipleProgressionService _progService = null!;
    private BattleAdapter _battleAdapter = null!;
    private CampaignEngine _campaignEngine = null!;
    private GameState _gameState = null!;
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

    private (TeamSide Team, int Row, int Col)? _selectedSlot;

    // UI references
    private OptionButton _stageOption = null!;
    private OptionButton _formationOption = null!;
    private LineEdit _seedInput = null!;
    private Button _startStopBtn = null!;
    private Label _formationDescLabel = null!;
    private Label _forecastLabel = null!;
    private Label _battleInsightLabel = null!;
    private Label _liveBattleStatusLabel = null!;
    private int _liveSynergyCount;
    private Button _tabBuildBtn = null!;
    private Button _tabCultBtn = null!;
    private Button _tabWorldBtn = null!;
    private PanelContainer _guideStripPanel = null!;
    private Label _guideTitleLabel = null!;
    private Label _guideReasonLabel = null!;
    private Button _guideActionBtn = null!;
    private Button _guideShowBtn = null!;
    private bool _guideDismissed;
    private int _currentTabIndex;

    private readonly Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> _cardGrid = [];
    private readonly Dictionary<string, UnitCardView> _runtimeCardMap = [];

    private PanelContainer _commanderPanel = null!;
    private HBoxContainer _commanderBar = null!;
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
    private ResultBreakdownPanel _resultPanel = null!;

    private Control _appRoot = null!;
    private TitleAndCreationView _titleView = null!;
    private QiyuEventModal _qiyuModal = null!;
    private DecadeSummaryModal _decadeSummaryModal = null!;
    private CampaignEndingModal _endingModal = null!;
    private bool _endingShown;
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private Tween? _toastTween;
    private Node2D _fxLayer = null!;
    private Control _battleModeRoot = null!;
    private PanelContainer _battleToolbarPanel = null!;
    private HBoxContainer _sandboxControlsRow = null!;
    private Button _backToWorldBtn = null!;
    private Button _smartDeployBtn = null!;
    private SectMountainView _mountainView = null!;
    private SectDashboardView _sectView = null!;
    private DiscipleCultivationView _cultivationView = null!;
    private WorldFactionsView _worldView = null!;
    private Label _campaignHeaderLabel = null!;

    public override void _Ready()
    {
        Theme = ThemeHelper.CreateWuxiaTheme();
        _catalog = LoadCatalog();
        _progCatalog = LoadProgressionCatalog(_catalog);
        _worldCatalog = LoadWorldCatalog(_catalog, _progCatalog);
        _narrativeCatalog = LoadNarrativeCatalog(_catalog, _progCatalog, _worldCatalog);
        _equipmentExpansion = LoadEquipmentExpansion();
        _constructionCatalog = LoadConstructionCatalog();
        _progService = new DiscipleProgressionService(_catalog, _progCatalog);
        _battleAdapter = new BattleAdapter(_catalog, _progCatalog, _progService);
        _campaignEngine = new CampaignEngine(_catalog, _progCatalog, _worldCatalog, _progService, _battleAdapter);
        _campaignEngine.AttachEquipmentExpansion(_equipmentExpansion);
        _campaignEngine.AttachConstructionCatalog(_constructionCatalog);
        _gameState = _campaignEngine.CreateNewCampaign();

        GD.Print($"JiaHu Spike01 catalog loaded: {_catalog.ActiveSkills.Count} active, {_catalog.InternalArts.Count} internal, {_catalog.PassiveRules.Count} passive, {_catalog.Stages.Count} stages.");
        GD.Print($"JiaHu Slice01 progression loaded: {_progCatalog.Realms.Count} realms, {_progCatalog.Traits.Count} traits, {_progCatalog.EquipmentDefs.Count} equipment.");
        GD.Print($"JiaHu Slices02-04 world loaded: {_worldCatalog.Halls.Count} halls, {_worldCatalog.Factions.Count} factions, {_worldCatalog.MissionTemplates.Count} missions, {_worldCatalog.EndgameCrisis.Waves.Count} crisis waves.");
        GD.Print($"JiaHu Slices05-07 narrative loaded: {_narrativeCatalog.Origins.Count} origins, {_narrativeCatalog.MapNodes.Count} map nodes, {_narrativeCatalog.QiyuEvents.Count} qiyu events.");
        GD.Print($"JiaHu Slice10 construction loaded: {_constructionCatalog.Buildings.Count} buildings, {_constructionCatalog.Synergies.Count} synergies.");
        GD.Print($"JiaHu Slice12 equipment loaded: {_equipmentExpansion.Affixes.Count} affixes, {_equipmentExpansion.LegendaryEquipment.Count} legendaries.");

        BuildLayout();
        LoadPreset(_catalog.PlayerPresets[0]);
        RefreshPrepView();
        ShowTitleOverlay(true);

        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--visual-qa=", StringComparison.OrdinalIgnoreCase))
            {
                var outDir = arg["--visual-qa=".Length..].Trim('"');
                _ = RunVisualQaAsync(outDir);
                break;
            }
        }
    }

    private async Task RunVisualQaAsync(string outDir)
    {
        try
        {
            Directory.CreateDirectory(outDir);

            // 1. Title & Creation
            ShowTitleOverlay(true);
            _titleView.ShowCreation();
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "01_title_and_creation.png"));

            // Start campaign with Origin
            _gameState = _campaignEngine.CreateNewCampaignWithOrigin(_narrativeCatalog, "青嵐劍派", "ori_orthodox", 20261226);
            _mountainView.BindState(_gameState);
            _sectView.BindState(_gameState);
            _cultivationView.BindState(_gameState);
            _worldView.BindState(_gameState);
            ShowTitleOverlay(false);

            // 2. Opening guided start (BEFORE building anything)
            _guideDismissed = false;
            _mountainView.SelectTile(1, 1);
            SwitchTab(0);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "02_opening_guided_start.png"));

            // 2a. Build CommerceHall (1,1) and LibraryHall (3,2) -> double feng-shui + Step 3/7
            _campaignEngine.BuildStructureOnTile(_gameState, 1, 1, "CommerceHall");
            _campaignEngine.BuildStructureOnTile(_gameState, 3, 2, "LibraryHall");
            _mountainView.SelectTile(3, 2);
            RefreshCampaignStateAcrossViews();
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "02b_sect_mountain_built.png"));

            // 2b. Sect Dashboard
            SwitchTab(1);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "03_sect_dashboard.png"));

            // 2c. Advance Decade & showcase DecadeSummaryModal
            var rep = _campaignEngine.AdvanceDecade(_gameState, _narrativeCatalog);
            RefreshCampaignStateAcrossViews();
            _decadeSummaryModal.ShowReport(rep);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "03b_decade_summary_modal.png"));
            _decadeSummaryModal.Visible = false;

            // 4. Disciple Cultivation
            SwitchTab(2);
            var d0 = _gameState.Disciples[0];
            _progService.CultivateRealm(_gameState, d0.Id, 120);
            _progService.TrainSkill(_gameState, d0.Id, d0.Loadout.ActiveSkillId, 140);
            var blade = _gameState.Sect.InventoryItems.FirstOrDefault(i => i.EquipmentDefId == "eq_blood_fang");
            if (blade is not null) _progService.EquipItem(_gameState, d0.Id, blade.InstanceId);
            RefreshCampaignStateAcrossViews();
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "04_disciple_cultivation.png"));

            // 5. Interactive Kyushu World Map
            SwitchTab(3);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "05_world_map.png"));

            // 5b. Qiyu Event Modal Outcome screen
            var sampleQiyu = _narrativeCatalog.QiyuEvents[0];
            _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, sampleQiyu);
            _qiyuModal.ShowOutcome(sampleQiyu.Choices[1].Outcome, CampaignActionResult.Ok(sampleQiyu.Choices[1].Outcome.ResultText));
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "05b_qiyu_result_modal.png"));
            _qiyuModal.Visible = false;

            // 6. Campaign Pre-Fight Deployment
            OpenCampaignMissionPrep(_gameState.World.MissionOffers[0]);
            OnSlotClicked(TeamSide.Player, 0, 0);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "06_campaign_battle_prep.png"));

            // 7. Live Battle
            StartBattle();
            for (var i = 0; i < 16; i++)
            {
                if (_sim is not null && !_sim.IsEnded)
                {
                    var evts = _sim.StepTick();
                    ApplyBattleEvents(evts, animate: true);
                }
            }
            RefreshBattleHud();
            await WaitFramesAsync(6);
            SaveScreenshot(Path.Combine(outDir, "07_battle_live_polished.png"));

            // 8. Post-battle breakdown panel
            SkipBattleToEnd();
            await WaitFramesAsync(10);
            SaveScreenshot(Path.Combine(outDir, "08_result_breakdown.png"));

            // 8b. Epilogue scorecard preview
            _resultPanel.Visible = false;
            if (_gameState.World.Crisis is not null) _gameState.World.Crisis.Victory = true;
            _endingModal.ShowEnding(_gameState, _campaignEngine, _progCatalog);
            await WaitFramesAsync(8);
            SaveScreenshot(Path.Combine(outDir, "08b_campaign_ending_modal.png"));
            _endingModal.Visible = false;

            GD.Print($"Visual QA completed: 8 screenshots saved to {outDir}");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"Visual QA failed: {ex}");
            GetTree().Quit(1);
        }
    }

    private async Task WaitFramesAsync(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private void SaveScreenshot(string path)
    {
        var img = GetViewport().GetTexture().GetImage();
        var err = img.SavePng(path);
        GD.Print($"QA screenshot: {path} ({img.GetWidth()}x{img.GetHeight()}, err={err})");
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

    private static GameCatalog LoadCatalog()
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "spike01_catalog.json"));
        if (File.Exists(candidate1)) return CatalogLoader.LoadFromFile(candidate1);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "spike01_catalog.json");
        return CatalogLoader.LoadFromFile(candidate2);
    }

    private static ProgressionCatalog LoadProgressionCatalog(GameCatalog battleCatalog)
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "slice01_progression.json"));
        if (File.Exists(candidate1)) return ProgressionCatalogLoader.LoadFromFile(candidate1, battleCatalog);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "slice01_progression.json");
        return ProgressionCatalogLoader.LoadFromFile(candidate2, battleCatalog);
    }

    private static WorldCatalog LoadWorldCatalog(GameCatalog battleCatalog, ProgressionCatalog progCatalog)
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "slice02_04_world.json"));
        if (File.Exists(candidate1)) return WorldCatalogLoader.LoadFromFile(candidate1, battleCatalog, progCatalog);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "slice02_04_world.json");
        return WorldCatalogLoader.LoadFromFile(candidate2, battleCatalog, progCatalog);
    }

    private static NarrativeCatalog LoadNarrativeCatalog(GameCatalog battleCatalog, ProgressionCatalog progCatalog, WorldCatalog worldCatalog)
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "slice05_07_events.json"));
        if (File.Exists(candidate1)) return NarrativeCatalogLoader.LoadFromFile(candidate1, battleCatalog, progCatalog, worldCatalog);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "slice05_07_events.json");
        return NarrativeCatalogLoader.LoadFromFile(candidate2, battleCatalog, progCatalog, worldCatalog);
    }

    private static EquipmentExpansionCatalog LoadEquipmentExpansion()
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "slice12_equipment.json"));
        if (File.Exists(candidate1)) return EquipmentAffixCatalogLoader.LoadFromFile(candidate1);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "slice12_equipment.json");
        return EquipmentAffixCatalogLoader.LoadFromFile(candidate2);
    }

    private static ConstructionCatalog LoadConstructionCatalog()
    {
        var candidate1 = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "data", "slice10_construction.json"));
        if (File.Exists(candidate1)) return ConstructionCatalogLoader.LoadFromFile(candidate1);

        var candidate2 = Path.Combine(AppContext.BaseDirectory, "data", "slice10_construction.json");
        return ConstructionCatalogLoader.LoadFromFile(candidate2);
    }

    private static string GetSavePath() =>
        Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "saves", "campaign_slot1.json"));

    private void BuildLayout()
    {
        var bg = new ColorRect
        {
            Color = ThemeHelper.BgInk,
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        AddChild(bg);

        var outer = new VBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        outer.AddThemeConstantOverride("separation", 10);
        var margin = new MarginContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        margin.AddChild(outer);
        AddChild(margin);
        _appRoot = margin;

        // Global Nav Bar (clean across all 4 tabs)
        var topPanel = new PanelContainer();
        outer.AddChild(topPanel);
        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 10);
        topPanel.AddChild(topBar);

        var title = new Label { Text = "江湖錄" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        topBar.AddChild(title);

        _tabBuildBtn = ThemeHelper.CreateAccentButton("1. 山門建設", Color.FromHtml("#68D391"), Color.FromHtml("#1B3328"), 13);
        _tabBuildBtn.Pressed += () => SwitchTab(0);
        topBar.AddChild(_tabBuildBtn);

        var tabSectBtn = ThemeHelper.CreateAccentButton("2. 宗門排程", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 13);
        tabSectBtn.Pressed += () => SwitchTab(1);
        topBar.AddChild(tabSectBtn);

        _tabCultBtn = ThemeHelper.CreateAccentButton("3. 弟子養成", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 13);
        _tabCultBtn.Pressed += () => SwitchTab(2);
        topBar.AddChild(_tabCultBtn);

        _tabWorldBtn = ThemeHelper.CreateAccentButton("4. 江湖地圖", Color.FromHtml("#B794F4"), Color.FromHtml("#2D2140"), 13);
        _tabWorldBtn.Pressed += () => SwitchTab(3);
        topBar.AddChild(_tabWorldBtn);

        var tabBattleBtn = ThemeHelper.CreateAccentButton("5. 陣法演武", ThemeHelper.EnemyAccent, Color.FromHtml("#402124"), 13);
        tabBattleBtn.Pressed += () => SwitchTab(4);
        topBar.AddChild(tabBattleBtn);

        _guideShowBtn = new Button { Text = "指引", Visible = false };
        _guideShowBtn.Pressed += () =>
        {
            _guideDismissed = false;
            RefreshGuideStrip();
        };
        topBar.AddChild(_guideShowBtn);

        var titleReturnBtn = new Button { Text = "回主選單" };
        titleReturnBtn.Pressed += () => ShowTitleOverlay(true);
        topBar.AddChild(titleReturnBtn);

        topBar.AddChild(new VSeparator());

        _campaignHeaderLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        _campaignHeaderLabel.AddThemeFontSizeOverride("font_size", 13);
        _campaignHeaderLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        topBar.AddChild(_campaignHeaderLabel);

        // Persistent Opening Guide Strip (visible on tabs 0-3 unless dismissed)
        _guideStripPanel = new PanelContainer();
        _guideStripPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#1B2823"), Color.FromHtml("#68D391"), 1, 8, 8));
        outer.AddChild(_guideStripPanel);
        var guideRow = new HBoxContainer();
        guideRow.AddThemeConstantOverride("separation", 12);
        _guideStripPanel.AddChild(guideRow);
        var guideTextCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        guideTextCol.AddThemeConstantOverride("separation", 1);
        guideRow.AddChild(guideTextCol);
        _guideTitleLabel = new Label { Text = "" };
        _guideTitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _guideTitleLabel.AddThemeColorOverride("font_color", Color.FromHtml("#68D391"));
        guideTextCol.AddChild(_guideTitleLabel);
        _guideReasonLabel = new Label { Text = "", ClipText = true };
        _guideReasonLabel.AddThemeFontSizeOverride("font_size", 12);
        _guideReasonLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        guideTextCol.AddChild(_guideReasonLabel);
        _guideActionBtn = ThemeHelper.CreateAccentButton("前往 →", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 13);
        _guideActionBtn.Pressed += () =>
        {
            var obj = _campaignEngine.GetCurrentObjective(_gameState);
            SwitchTab(obj.TargetTabIndex);
            if (obj.TargetTabIndex == 0 && obj.HighlightTileX is int tx && obj.HighlightTileY is int ty)
            {
                _mountainView.SelectTile(tx, ty);
            }
        };
        guideRow.AddChild(_guideActionBtn);
        var guideHideBtn = new Button { Text = "收合" };
        guideHideBtn.Pressed += () =>
        {
            _guideDismissed = true;
            RefreshGuideStrip();
        };
        guideRow.AddChild(guideHideBtn);

        // Battle-only Sub-Toolbar (hidden on tabs 0-3)
        _battleToolbarPanel = new PanelContainer();
        outer.AddChild(_battleToolbarPanel);
        var battleBar = new HBoxContainer();
        battleBar.AddThemeConstantOverride("separation", 10);
        _battleToolbarPanel.AddChild(battleBar);

        _backToWorldBtn = new Button { Text = "← 返回江湖地圖", Visible = false };
        _backToWorldBtn.Pressed += () =>
        {
            if (_inBattle) ExitBattleToPrep();
            SwitchTab(3);
        };
        battleBar.AddChild(_backToWorldBtn);

        _smartDeployBtn = ThemeHelper.CreateAccentButton("智慧排陣", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        _smartDeployBtn.Visible = false;
        _smartDeployBtn.Pressed += () =>
        {
            if (_inBattle || !_isCampaignPrepMode) return;
            PopulateCampaignPrepSlots(BuildDefaultCampaignPicks());
            RefreshPrepView();
            ShowToast("已依職責自動分配前後排！", ThemeHelper.QiCyan);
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
        outer.AddChild(_formationDescLabel);

        _forecastLabel = new Label { Text = "", Visible = false };
        _forecastLabel.AddThemeFontSizeOverride("font_size", 14);
        _forecastLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        outer.AddChild(_forecastLabel);

        _battleInsightLabel = new Label
        {
            Text = "",
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _battleInsightLabel.AddThemeFontSizeOverride("font_size", 12);
        _battleInsightLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        outer.AddChild(_battleInsightLabel);

        _liveBattleStatusLabel = new Label { Text = "", Visible = false };
        _liveBattleStatusLabel.AddThemeFontSizeOverride("font_size", 13);
        _liveBattleStatusLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        outer.AddChild(_liveBattleStatusLabel);

        // Main Split (Battle Mode Root)
        var mainSplit = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mainSplit.AddThemeConstantOverride("separation", 14);
        outer.AddChild(mainSplit);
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

        _pauseBtn = new Button { Text = "暫停" };
        _pauseBtn.Pressed += () =>
        {
            _paused = !_paused;
            _pauseBtn.Text = _paused ? "繼續" : "暫停";
        };
        _commanderBar.AddChild(_pauseBtn);

        _spd1Btn = new Button { Text = "1x" };
        _spd2Btn = new Button { Text = "2x" };
        _spd4Btn = new Button { Text = "4x" };
        _spd1Btn.Pressed += () => _speedMultiplier = 1.0;
        _spd2Btn.Pressed += () => _speedMultiplier = 2.0;
        _spd4Btn.Pressed += () => _speedMultiplier = 4.0;
        _commanderBar.AddChild(_spd1Btn);
        _commanderBar.AddChild(_spd2Btn);
        _commanderBar.AddChild(_spd4Btn);

        _skipBtn = new Button { Text = "跳過結算" };
        _skipBtn.Pressed += SkipBattleToEnd;
        _commanderBar.AddChild(_skipBtn);

        _commanderBar.AddChild(new VSeparator());

        _stanceAssaultBtn = new Button { Text = "鋒矢強攻" };
        _stanceGuardBtn = new Button { Text = "龜甲守禦" };
        _stanceSpreadBtn = new Button { Text = "散陣避鋒" };
        _stanceAssaultBtn.Pressed += () => TryChangeStance(StanceType.Assault);
        _stanceGuardBtn.Pressed += () => TryChangeStance(StanceType.Guard);
        _stanceSpreadBtn.Pressed += () => TryChangeStance(StanceType.Spread);
        _commanderBar.AddChild(_stanceAssaultBtn);
        _commanderBar.AddChild(_stanceGuardBtn);
        _commanderBar.AddChild(_stanceSpreadBtn);

        _commanderBar.AddChild(new VSeparator());

        _momentumLabel = new Label { Text = "氣勢 0%" };
        _commanderBar.AddChild(_momentumLabel);
        _momentumBar = ThemeHelper.CreateBar(Color.FromHtml("#B794F4"), 16, 100);
        _momentumBar.CustomMinimumSize = new Vector2(120, 16);
        _momentumBar.Value = 0;
        _commanderBar.AddChild(_momentumBar);

        _cmdSwordsBtn = ThemeHelper.CreateAccentButton("萬劍歸宗", Color.FromHtml("#B794F4"), Color.FromHtml("#2D2140"), 14);
        _cmdSwordsBtn.Pressed += () => TryCastUltimate(CommanderSkillType.TenThousandSwords);
        _commanderBar.AddChild(_cmdSwordsBtn);

        _cmdBellBtn = ThemeHelper.CreateAccentButton("護山金鐘", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 14);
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
            _inspector.InspectCampaignDisciple(disc, slot);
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

        // Post-battle breakdown overlay
        _resultPanel = new ResultBreakdownPanel();
        _resultPanel.RematchRequested += () =>
        {
            ExitBattleToPrep();
            TryShowEndingModal();
        };
        _resultPanel.NextStageRequested += () =>
        {
            ExitBattleToPrep();
            if (_stageIndex + 1 < _catalog.Stages.Count)
            {
                _stageIndex++;
                _stageOption.Selected = _stageIndex;
            }
            RefreshPrepView();
        };
        _resultPanel.ReturnToWorldRequested += () =>
        {
            ExitBattleToPrep();
            SwitchTab(3);
            TryShowEndingModal();
        };
        AddChild(_resultPanel);

        // Slice 10: Sect Mountain Construction Grid View
        _mountainView = new SectMountainView { Visible = false };
        _mountainView.StateChanged += RefreshCampaignStateAcrossViews;
        outer.AddChild(_mountainView);
        _mountainView.Initialize(_constructionCatalog, _campaignEngine, _gameState);

        // Slice 3: Sect Dashboard View
        _sectView = new SectDashboardView { Visible = false };
        _sectView.StateChanged += () =>
        {
            RefreshCampaignStateAcrossViews();
            TryShowPendingQiyuModal();
        };
        _sectView.TriggerQiyuRequested += () =>
        {
            var q = _campaignEngine.TryTriggerRandomQiyu(_gameState, _narrativeCatalog, new Random(), force: true);
            if (q is not null) _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, q);
        };
        _sectView.AdvanceDecadeRequested += () =>
        {
            var rep = _campaignEngine.AdvanceDecade(_gameState, _narrativeCatalog);
            if (rep.WasMonthEnd) SaveCampaign(silent: true);
            RefreshCampaignStateAcrossViews();
            _decadeSummaryModal.ShowReport(rep);
        };
        _sectView.SaveRequested += () => SaveCampaign();
        _sectView.LoadRequested += LoadCampaign;
        outer.AddChild(_sectView);
        _sectView.Initialize(_progCatalog, _worldCatalog, _progService, _campaignEngine, _gameState);

        // Slice 1: Disciple Cultivation View
        _cultivationView = new DiscipleCultivationView { Visible = false };
        _cultivationView.StateChanged += RefreshCampaignStateAcrossViews;
        _cultivationView.TreatRequested += did =>
        {
            var r = _campaignEngine.TreatInjuryWithHerbs(_gameState, did);
            _cultivationView.AppendExternalLog(r.Message);
            RefreshCampaignStateAcrossViews();
        };
        outer.AddChild(_cultivationView);
        _cultivationView.Initialize(_catalog, _progCatalog, _progService, _campaignEngine, _gameState);

        // Slice 4 & 6: World Factions & Kyushu Map View
        _worldView = new WorldFactionsView { Visible = false };
        _worldView.StateChanged += RefreshCampaignStateAcrossViews;
        _worldView.PlayMissionRequested += OpenCampaignMissionPrep;
        _worldView.PlayCrisisWaveRequested += OpenCrisisWavePrep;
        _worldView.MissionAutoResolved += outcome =>
        {
            _resultPanel.ShowResult(outcome.Result, false, outcome.SummaryLines, isCampaignBattle: true);
        };
        outer.AddChild(_worldView);
        _worldView.Initialize(_campaignEngine, _narrativeCatalog, _progService, _gameState);

        // Transient Sword-Qi FX Layer
        _fxLayer = new Node2D { ZIndex = 40 };
        AddChild(_fxLayer);

        // Floating Toast Notification
        _toastPanel = new PanelContainer
        {
            Visible = false,
            ZIndex = 90,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -220,
            OffsetRight = 220,
            OffsetTop = 64,
            OffsetBottom = 104
        };
        _toastPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#18222B"), ThemeHelper.GoldAccent, 2, 8, 10));
        _toastLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _toastLabel.AddThemeFontSizeOverride("font_size", 15);
        _toastLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        _toastPanel.AddChild(_toastLabel);
        AddChild(_toastPanel);

        // Slice 7: Qiyu Event Modal
        _qiyuModal = new QiyuEventModal();
        _qiyuModal.ChoiceResolved += _ => RefreshCampaignStateAcrossViews();
        AddChild(_qiyuModal);

        // Decade Summary Modal
        _decadeSummaryModal = new DecadeSummaryModal();
        _decadeSummaryModal.Closed += () =>
        {
            TryShowPendingQiyuModal();
            TryShowEndingModal();
        };
        _decadeSummaryModal.GoToCultivationRequested += () =>
        {
            SwitchTab(2);
            TryShowPendingQiyuModal();
            TryShowEndingModal();
        };
        AddChild(_decadeSummaryModal);

        // Campaign Ending Modal
        _endingModal = new CampaignEndingModal();
        _endingModal.NewGameRequested += () =>
        {
            ShowTitleOverlay(true);
            _titleView.ShowCreation();
        };
        AddChild(_endingModal);

        // Slice 5: Title & Origin Creation View
        _titleView = new TitleAndCreationView { ZIndex = 70 };
        _titleView.NewCampaignConfirmed += (sectName, originId) =>
        {
            _endingShown = false;
            _gameState = _campaignEngine.CreateNewCampaignWithOrigin(_narrativeCatalog, sectName, originId);
            _guideDismissed = false;
            _mountainView.BindState(_gameState);
            _sectView.BindState(_gameState);
            _cultivationView.BindState(_gameState);
            _worldView.BindState(_gameState);
            _mountainView.SelectTile(1, 1);
            ShowTitleOverlay(false);
            SwitchTab(0);
            RefreshCampaignHeader();
        };
        _titleView.ContinueRequested += () =>
        {
            LoadCampaign();
            ShowTitleOverlay(false);
            SwitchTab(0);
        };
        _titleView.SandboxRequested += () =>
        {
            _isCampaignPrepMode = false;
            _activeMission = null;
            _activeCrisisWave = false;
            ShowTitleOverlay(false);
            SwitchTab(4);
        };
        AddChild(_titleView);
        _titleView.Initialize(_narrativeCatalog, File.Exists(GetSavePath()), TryGetSaveSummary());

        SetCommanderButtonsEnabled(false);
        RefreshCampaignHeader();
    }

    private void ShowTitleOverlay(bool show)
    {
        _titleView.Visible = show;
        _appRoot.Visible = !show;
        if (show)
        {
            _titleView.SetHasSaveFile(File.Exists(GetSavePath()), TryGetSaveSummary());
            _titleView.ShowTitle();
            if (_inBattle && !_paused)
            {
                _paused = true;
                _pauseBtn.Text = "繼續";
            }
        }
    }

    private void TryShowPendingQiyuModal()
    {
        if (string.IsNullOrEmpty(_gameState.World.PendingQiyuEventId)) return;
        if (_qiyuModal.Visible) return;
        var ev = _narrativeCatalog.GetQiyuEvent(_gameState.World.PendingQiyuEventId);
        _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, ev);
    }

    private void TryShowEndingModal()
    {
        if (_endingShown || _gameState.Clock.Phase != CampaignPhase.GameOver) return;
        if (_endingModal.Visible) return;
        _endingShown = true;
        _endingModal.ShowEnding(_gameState, _campaignEngine, _progCatalog);
    }

    private void SwitchTab(int tabIndex)
    {
        if (tabIndex != 4 && _inBattle && !_paused)
        {
            _paused = true;
            _pauseBtn.Text = "繼續";
        }

        _currentTabIndex = tabIndex;
        _mountainView.Visible = tabIndex == 0;
        _sectView.Visible = tabIndex == 1;
        _cultivationView.Visible = tabIndex == 2;
        _worldView.Visible = tabIndex == 3;
        _battleModeRoot.Visible = tabIndex == 4;
        _battleToolbarPanel.Visible = tabIndex == 4;
        _formationDescLabel.Visible = tabIndex == 4;
        _commanderPanel.Visible = tabIndex == 4 && _inBattle;
        _forecastLabel.Visible = tabIndex == 4 && !_inBattle && _isCampaignPrepMode;
        _battleInsightLabel.Visible = _forecastLabel.Visible;
        _liveBattleStatusLabel.Visible = tabIndex == 4 && _inBattle;
        if (_sandboxControlsRow is not null) _sandboxControlsRow.Visible = !_isCampaignPrepMode;
        if (_backToWorldBtn is not null) _backToWorldBtn.Visible = _isCampaignPrepMode;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = _isCampaignPrepMode && !_inBattle;

        if (tabIndex == 0) _mountainView.RefreshAll();
        else if (tabIndex == 1) _sectView.RefreshAll();
        else if (tabIndex == 2) _cultivationView.RefreshAll();
        else if (tabIndex == 3) _worldView.RefreshAll();
        RefreshCampaignHeader();
    }

    private void RefreshCampaignStateAcrossViews()
    {
        RefreshCampaignHeader();
        _mountainView.RefreshAll();
        _sectView.RefreshAll();
        _cultivationView.RefreshAll();
        _worldView.RefreshAll();
    }

    private void RefreshCampaignHeader()
    {
        var r = _gameState.Sect.Resources;
        _campaignHeaderLabel.Text =
            $"【{_gameState.Sect.Name} · {CampaignEngine.GetSectTierDisplayName(_gameState.Sect.Tier)}】  " +
            $"第 {_gameState.Clock.Year} 年 {_gameState.Clock.Month} 月 {CampaignEngine.GetDecadeDisplayName(_gameState.Clock.Decade)}   |   " +
            $"銀兩 {r.Silver}  |  礦 {r.Ore}  |  藥 {r.Herb}  |  殘卷 {r.ManualScroll}  |  破境丹 {r.BreakthroughPills}  |  聲望 {r.Reputation}  |  弟子 {_gameState.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead)}/{_campaignEngine.GetMaxCoreDisciples(_gameState)}";

        var readyBreaks = _campaignEngine.CountReadyBreakthroughs(_gameState);
        var injuredCount = _gameState.Disciples.Count(d => d.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury);
        var cultHints = new List<string>();
        if (readyBreaks > 0) cultHints.Add($"{readyBreaks}可破境");
        if (injuredCount > 0) cultHints.Add($"{injuredCount}傷");
        _tabCultBtn.Text = cultHints.Count > 0 ? $"3. 弟子養成 ({string.Join("/", cultHints)})" : "3. 弟子養成";

        var openMissions = _gameState.World.MissionOffers.Count(m => !m.Completed);
        if (_gameState.World.Crisis is { Active: true, Resolved: false } cr)
            _tabWorldBtn.Text = $"4. 江湖地圖 (!大劫{cr.DecadesRemaining}旬)";
        else if (openMissions > 0)
            _tabWorldBtn.Text = $"4. 江湖地圖 ({openMissions}委託)";
        else
            _tabWorldBtn.Text = "4. 江湖地圖";

        var emptyCoreCount = _gameState.Sect.Halls.Values.Count(h => h.Level == 0);
        _tabBuildBtn.Text = emptyCoreCount > 0 ? $"1. 山門建設 ({emptyCoreCount}堂待建)" : "1. 山門建設";
        RefreshGuideStrip();
    }

    private void RefreshGuideStrip()
    {
        if (_guideStripPanel is null || _campaignEngine is null || _gameState is null) return;
        var obj = _campaignEngine.GetCurrentObjective(_gameState);
        _guideTitleLabel.Text = obj.IsCompletedAll ? $"【掌門方針】{obj.Title}" : $"【開宗指引 {obj.StepNumber}/{obj.TotalSteps}】{obj.Title}";
        _guideReasonLabel.Text = obj.Reason;
        _guideActionBtn.Text = obj.ActionLabel;
        _mountainView.SetRecommendedTile(obj.HighlightTileX, obj.HighlightTileY);

        var showStrip = !_guideDismissed && _currentTabIndex != 4;
        _guideStripPanel.Visible = showStrip;
        _guideShowBtn.Visible = _guideDismissed && _currentTabIndex != 4;
    }

    private static string? TryGetSaveSummary()
    {
        var path = GetSavePath();
        return File.Exists(path) ? GameStateSerializer.TryReadSummary(File.ReadAllText(path)) : null;
    }

    private void ShowToast(string text, Color? accent = null)
    {
        if (!IsInsideTree() || _toastPanel is null) return;
        var col = accent ?? ThemeHelper.GoldAccent;
        _toastPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#18222B"), col, 2, 8, 10));
        _toastLabel.Text = text;
        _toastLabel.AddThemeColorOverride("font_color", col);
        _toastPanel.Modulate = Colors.White;
        _toastPanel.Visible = true;
        _toastTween?.Kill();
        _toastTween = CreateTween();
        _toastTween.TweenInterval(1.8);
        _toastTween.TweenProperty(_toastPanel, "modulate:a", 0.0f, 0.5);
        _toastTween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(_toastPanel)) _toastPanel.Visible = false;
        }));
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey k || !k.Pressed || k.Echo) return;

        if (k.Keycode == Key.Escape)
        {
            if (_decadeSummaryModal.Visible)
            {
                _decadeSummaryModal.Visible = false;
                TryShowPendingQiyuModal();
                TryShowEndingModal();
                return;
            }
            if (_endingModal.Visible)
            {
                _endingModal.Visible = false;
                return;
            }
        }

        if (!_inBattle || _sim is null || _sim.IsEnded) return;
        switch (k.Keycode)
        {
            case Key.Space:
                _paused = !_paused;
                _pauseBtn.Text = _paused ? "繼續" : "暫停";
                break;
            case Key.Key1:
                _speedMultiplier = 1.0;
                break;
            case Key.Key2:
                _speedMultiplier = 2.0;
                break;
            case Key.Key3:
                _speedMultiplier = 4.0;
                break;
        }
    }

    private void SaveCampaign(bool silent = false)
    {
        var path = GetSavePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, GameStateSerializer.Serialize(_gameState));
        GD.Print($"Campaign saved to {path}");
        if (!silent) ShowToast("進度已儲存！", Color.FromHtml("#68D391"));
    }

    private void LoadCampaign()
    {
        var path = GetSavePath();
        if (!File.Exists(path)) return;
        _endingShown = false;
        _gameState = GameStateSerializer.Deserialize(File.ReadAllText(path));
        _campaignEngine.RestoreCustomSkillsToCatalog(_gameState);
        _campaignEngine.SyncHallsFromGrid(_gameState);
        _mountainView.BindState(_gameState);
        _sectView.BindState(_gameState);
        _cultivationView.BindState(_gameState);
        _worldView.BindState(_gameState);
        RefreshCampaignHeader();
        GD.Print($"Campaign loaded from {path}");
        ShowToast("已讀取存檔！", ThemeHelper.QiCyan);
    }

    private void OpenCampaignMissionPrep(MissionOfferState offer)
    {
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return;

        _activeMission = offer;
        _activeCrisisWave = false;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        SwitchTab(4);
        RefreshPrepView();
    }

    private void OpenCrisisWavePrep()
    {
        var crisis = _gameState.World.Crisis;
        if (crisis is null || !crisis.Active || crisis.Resolved) return;
        var picks = BuildDefaultCampaignPicks();
        if (picks.Count == 0) return;

        _activeMission = null;
        _activeCrisisWave = true;
        _isCampaignPrepMode = true;
        PopulateCampaignPrepSlots(picks);
        SwitchTab(4);
        RefreshPrepView();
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
        SwitchTab(4);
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
        _resultPanel.Visible = false;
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
        foreach (var card in _cardGrid.Values) card.BindEmpty();
        foreach (var u in _sim.PlayerUnits.Concat(_sim.EnemyUnits))
        {
            if (_cardGrid.TryGetValue((u.Team, u.Row, u.Col), out var card))
            {
                card.BindBattleUnit(u);
                _runtimeCardMap[u.RuntimeId] = card;
            }
        }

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

    private void OnSlotClicked(TeamSide team, int row, int col)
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
            if (disc is not null) _inspector.InspectCampaignDisciple(disc, slot);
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
            _inspector.InspectSlot(slot, readOnly: false);
            _inspector.SetSwapCandidates([]);
        }
        RefreshCardSelections();
    }

    private void RefreshPrepView()
    {
        var enemyTeam = GetCurrentPrepEnemyTeam();
        var activeSlots = GetCurrentPrepPlayerSlots();
        UpdateFormationDesc();
        if (_sandboxControlsRow is not null) _sandboxControlsRow.Visible = !_isCampaignPrepMode;
        if (_backToWorldBtn is not null) _backToWorldBtn.Visible = _isCampaignPrepMode;
        if (_smartDeployBtn is not null) _smartDeployBtn.Visible = _isCampaignPrepMode && !_inBattle;

        foreach (var (key, card) in _cardGrid)
        {
            var list = key.Team == TeamSide.Player ? activeSlots : enemyTeam.Slots;
            var slot = list.FirstOrDefault(s => s.Row == key.Row && s.Col == key.Col);
            if (slot is null)
            {
                card.BindEmpty();
            }
            else if (_isCampaignPrepMode && key.Team == TeamSide.Player)
            {
                var disc = _gameState.Disciples.FirstOrDefault(d => d.Id == slot.DiscipleId);
                if (disc is not null) card.BindCampaignPrep(_catalog, _progCatalog, _progService, disc, slot);
                else card.BindPrep(_catalog, slot);
            }
            else if (key.Team == TeamSide.Enemy)
            {
                card.BindPrep(_catalog, slot, enemyTeam.StatScale);
            }
            else
            {
                card.BindPrep(_catalog, slot);
            }
        }

        UpdateBattleForecast();
        RefreshCardSelections();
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

    private void StartBattle()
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

    private void ExitBattleToPrep()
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
        _resultPanel.Visible = false;
        SetCommanderButtonsEnabled(false);
        RefreshPrepView();
    }

    private void SkipBattleToEnd()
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

    private void ApplyBattleEvents(IReadOnlyList<BattleEvent> events, bool animate = true)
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
                                    SpawnSwordQiLine(attackerCard, tc, fxColor);
                            }
                        }
                    }
                    break;

                case DamageEvent dmg:
                    if (animate && _runtimeCardMap.TryGetValue(dmg.TargetUnitId, out var targetCard))
                    {
                        targetCard.PlayHitFlash();
                        var col = dmg.IsTrueDamage ? ThemeHelper.BleedRed : Colors.White;
                        var label = string.IsNullOrEmpty(dmg.TagLabel) ? $"-{(int)dmg.Amount}" : $"{dmg.TagLabel} -{(int)dmg.Amount}";
                        targetCard.SpawnFloatingText(label, col, large: dmg.IsTrueDamage || dmg.TagLabel == "反擊");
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
                            SpawnSwordQiLine(synCard, synTargetCard, ThemeHelper.GoldAccent);
                    }
                    break;

                case GuardBrokenEvent gb:
                    _combatLog.AppendText($"[color=#F6AD55][{gb.TimeSeconds:F1}s] {gb.TargetName} 護體破韌！[/color]\n");
                    if (animate && _runtimeCardMap.TryGetValue(gb.TargetId, out var gbCard))
                    {
                        gbCard.SpawnFloatingText("破韌!", ThemeHelper.GoldAccent, large: true);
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
                            var origin = _runtimeCardMap.Values.FirstOrDefault(c => c.Team == TeamSide.Player && c.Visible);
                            foreach (var ec in _runtimeCardMap.Values.Where(c => c.Team == TeamSide.Enemy && c.Visible))
                            {
                                if (origin is not null) SpawnSwordQiLine(origin, ec, Color.FromHtml("#B794F4"));
                                ec.PlayHitFlash();
                            }
                        }
                        else if (cs.SkillName.Contains("金鐘"))
                        {
                            foreach (var pc in _runtimeCardMap.Values.Where(c => c.Team == TeamSide.Player && c.Visible))
                            {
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
                    var isCampaignBattle = false;
                    if (_activeCrisisWave && _activeCampaignPicks is not null)
                    {
                        var outcome = _campaignEngine.ResolveCrisisWaveBattle(_gameState, _playerFormationId, _activeCampaignPicks, ended.Result);
                        campaignLines = outcome.SummaryLines;
                        isCampaignBattle = true;
                        _activeCrisisWave = false;
                        _activeCampaignPicks = null;
                        SaveCampaign(silent: true);
                        RefreshCampaignStateAcrossViews();
                    }
                    else if (_activeMission is not null && _activeCampaignPicks is not null)
                    {
                        var outcome = _campaignEngine.CompleteLiveMissionBattle(_gameState, _activeMission, _activeCampaignPicks, ended.Result);
                        campaignLines = outcome.SummaryLines;
                        isCampaignBattle = true;
                        _activeMission = null;
                        _activeCampaignPicks = null;
                        SaveCampaign(silent: true);
                        RefreshCampaignStateAcrossViews();
                    }
                    _resultPanel.ShowResult(
                        ended.Result,
                        _stageIndex + 1 < _catalog.Stages.Count,
                        campaignLines,
                        isCampaignBattle,
                        playerSlots: GetCurrentPrepPlayerSlots(),
                        catalog: _catalog);
                    break;
            }
        }
    }

    private void RefreshBattleHud()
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
        _momentumLabel.Text = $"氣勢 {(int)_sim.PlayerMomentum}%";

        var pAlive = _sim.PlayerUnits.Count(u => u.IsAlive);
        var eAlive = _sim.EnemyUnits.Count(u => u.IsAlive);
        var stanceName = _sim.PlayerStance switch
        {
            StanceType.Assault => "鋒矢強攻",
            StanceType.Guard => "龜甲守禦",
            StanceType.Spread => "散陣避鋒",
            _ => _sim.PlayerStance.ToString()
        };
        _liveBattleStatusLabel.Text =
            $"戰時 {_sim.ElapsedSeconds:F1}s  |  我方存活 {pAlive}/{_sim.PlayerUnits.Count} vs 敵方存活 {eAlive}/{_sim.EnemyUnits.Count}  |  連攜觸發 {_liveSynergyCount} 次  |  當前陣勢：{stanceName}";

        var canUlt = !_sim.IsEnded && _sim.PlayerMomentum >= 100.0;
        _cmdSwordsBtn.Disabled = !canUlt;
        _cmdBellBtn.Disabled = !canUlt;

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

    private void SpawnSwordQiLine(Control fromCard, Control toCard, Color color)
    {
        if (!IsInsideTree() || !IsInstanceValid(_fxLayer)) return;
        var p1 = fromCard.GlobalPosition + fromCard.Size * 0.5f;
        var p2 = toCard.GlobalPosition + toCard.Size * 0.5f;
        var line = new Line2D
        {
            Points = [p1, p2],
            Width = 5f,
            DefaultColor = color
        };
        _fxLayer.AddChild(line);
        var tween = CreateTween();
        tween.TweenProperty(line, "modulate:a", 0.0f, 0.28);
        tween.TweenProperty(line, "width", 1.0f, 0.28);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(line)) line.QueueFree();
        }));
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
