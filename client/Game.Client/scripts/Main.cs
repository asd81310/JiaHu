using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Data;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class Main : Control
{
    private GameCatalog _catalog = null!;
    private ProgressionCatalog _progCatalog = null!;
    private DiscipleProgressionService _progService = null!;
    private GameState _gameState = null!;
    private BattleSimulation? _sim;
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

    private readonly Dictionary<(TeamSide Team, int Row, int Col), UnitCardView> _cardGrid = [];
    private readonly Dictionary<string, UnitCardView> _runtimeCardMap = [];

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

    private Control _battleModeRoot = null!;
    private DiscipleCultivationView _cultivationView = null!;
    private Button _tabBattleBtn = null!;
    private Button _tabCultivationBtn = null!;

    public override void _Ready()
    {
        Theme = ThemeHelper.CreateWuxiaTheme();
        _catalog = LoadCatalog();
        _progCatalog = LoadProgressionCatalog(_catalog);
        _progService = new DiscipleProgressionService(_catalog, _progCatalog);
        _gameState = _progService.CreateStarterGameState();

        GD.Print($"JiaHu Spike01 catalog loaded: {_catalog.ActiveSkills.Count} active, {_catalog.InternalArts.Count} internal, {_catalog.PassiveRules.Count} passive, {_catalog.Stages.Count} stages.");
        GD.Print($"JiaHu Slice01 progression loaded: {_progCatalog.Realms.Count} realms, {_progCatalog.Traits.Count} traits, {_progCatalog.EquipmentDefs.Count} equipment.");

        BuildLayout();
        LoadPreset(_catalog.PlayerPresets[0]);
        RefreshPrepView();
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

        // Top Bar
        var topPanel = new PanelContainer();
        outer.AddChild(topPanel);
        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 10);
        topPanel.AddChild(topBar);

        var title = new Label { Text = "江湖錄" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        topBar.AddChild(title);

        _tabBattleBtn = ThemeHelper.CreateAccentButton("陣法演武 (Spike 01)", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 14);
        _tabBattleBtn.Pressed += () => SwitchMode(showCultivation: false);
        topBar.AddChild(_tabBattleBtn);

        _tabCultivationBtn = ThemeHelper.CreateAccentButton("弟子養成 (Slice 1)", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        _tabCultivationBtn.Pressed += () => SwitchMode(showCultivation: true);
        topBar.AddChild(_tabCultivationBtn);

        _stageOption = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
        foreach (var st in _catalog.Stages) _stageOption.AddItem(st.Name);
        _stageOption.ItemSelected += idx =>
        {
            if (_inBattle) return;
            _stageIndex = (int)idx;
            _selectedSlot = null;
            RefreshPrepView();
        };
        topBar.AddChild(_stageOption);

        _formationOption = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        foreach (var f in _catalog.Formations) _formationOption.AddItem(f.Name);
        _formationOption.ItemSelected += idx =>
        {
            if (_inBattle) return;
            _playerFormationId = _catalog.Formations[(int)idx].Id;
            UpdateFormationDesc();
        };
        topBar.AddChild(_formationOption);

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
            topBar.AddChild(btn);
        }

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topBar.AddChild(spacer);

        var seedLbl = new Label { Text = "種子:" };
        topBar.AddChild(seedLbl);
        _seedInput = new LineEdit { Text = _seed.ToString(), CustomMinimumSize = new Vector2(84, 0) };
        topBar.AddChild(_seedInput);

        var randSeedBtn = new Button { Text = "隨機" };
        randSeedBtn.Pressed += () =>
        {
            _seed = Random.Shared.Next(100, 99999);
            _seedInput.Text = _seed.ToString();
        };
        topBar.AddChild(randSeedBtn);

        _startStopBtn = ThemeHelper.CreateAccentButton("開始演武", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 18);
        _startStopBtn.CustomMinimumSize = new Vector2(140, 0);
        _startStopBtn.Pressed += () =>
        {
            if (_inBattle) ExitBattleToPrep();
            else StartBattle();
        };
        topBar.AddChild(_startStopBtn);

        _formationDescLabel = new Label { Text = "" };
        _formationDescLabel.AddThemeFontSizeOverride("font_size", 13);
        _formationDescLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        outer.AddChild(_formationDescLabel);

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

        // Commander Bar
        var cmdPanel = new PanelContainer();
        arenaColumn.AddChild(cmdPanel);
        _commanderBar = new HBoxContainer();
        _commanderBar.AddThemeConstantOverride("separation", 8);
        cmdPanel.AddChild(_commanderBar);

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
        _inspector.AssignmentChanged += RefreshPrepView;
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
        _resultPanel.RematchRequested += ExitBattleToPrep;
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
        AddChild(_resultPanel);

        // Slice 1: Disciple Cultivation View
        _cultivationView = new DiscipleCultivationView { Visible = false };
        outer.AddChild(_cultivationView);
        _cultivationView.Initialize(_catalog, _progCatalog, _progService, _gameState);

        SetCommanderButtonsEnabled(false);
    }

    private void SwitchMode(bool showCultivation)
    {
        if (showCultivation && _inBattle && !_paused)
        {
            _paused = true;
            _pauseBtn.Text = "繼續";
        }

        _battleModeRoot.Visible = !showCultivation;
        _formationDescLabel.Visible = !showCultivation;
        _cultivationView.Visible = showCultivation;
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
                card.Initialize(side, row, col);
                card.SlotClicked += OnSlotClicked;
                _cardGrid[(side, row, col)] = card;
                grid.AddChild(card);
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
        var stage = _catalog.Stages[_stageIndex];
        var eForm = _catalog.GetFormation(stage.EnemyTeam.FormationId);
        _formationDescLabel.Text =
            $"我方陣法【{pForm.Name}】：{pForm.Description}   |   敵方【{stage.Name} · {eForm.Name}】：{stage.Description}";
    }

    private void OnSlotClicked(TeamSide team, int row, int col)
    {
        if (_inBattle) return;

        var stage = _catalog.Stages[_stageIndex];
        if (team == TeamSide.Enemy)
        {
            var enemySlot = stage.EnemyTeam.Slots.FirstOrDefault(s => s.Row == row && s.Col == col);
            _selectedSlot = (team, row, col);
            _inspector.InspectSlot(enemySlot, readOnly: true);
            RefreshCardSelections();
            return;
        }

        // Player side: select or swap/move
        if (_selectedSlot is { Team: TeamSide.Player } prev && (prev.Row != row || prev.Col != col))
        {
            var a = _playerSlots.FirstOrDefault(s => s.Row == prev.Row && s.Col == prev.Col);
            var b = _playerSlots.FirstOrDefault(s => s.Row == row && s.Col == col);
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

        var slot = _playerSlots.FirstOrDefault(s => s.Row == row && s.Col == col);
        _selectedSlot = (TeamSide.Player, row, col);
        _inspector.InspectSlot(slot, readOnly: false);
        RefreshCardSelections();
    }

    private void RefreshPrepView()
    {
        var stage = _catalog.Stages[_stageIndex];
        UpdateFormationDesc();

        foreach (var (key, card) in _cardGrid)
        {
            var list = key.Team == TeamSide.Player ? _playerSlots : stage.EnemyTeam.Slots;
            var slot = list.FirstOrDefault(s => s.Row == key.Row && s.Col == key.Col);
            if (slot is null) card.BindEmpty();
            else card.BindPrep(_catalog, slot);
        }

        RefreshCardSelections();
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

        var stage = _catalog.Stages[_stageIndex];
        _sim = new BattleSimulation(_catalog, new BattleSetup
        {
            Seed = _seed,
            PlayerFormationId = _playerFormationId,
            PlayerSlots = _playerSlots.Select(s => s.Clone()).ToList(),
            EnemyFormationId = stage.EnemyTeam.FormationId,
            EnemySlots = stage.EnemyTeam.Slots.Select(s => s.Clone()).ToList()
        });

        _inBattle = true;
        _paused = false;
        _tickAccumulator = 0.0;
        _pauseBtn.Text = "暫停";
        _startStopBtn.Text = "返回布陣";
        _stageOption.Disabled = true;
        _formationOption.Disabled = true;
        _inspector.Visible = false;
        _logPanel.Visible = true;
        _combatLog.Clear();
        _combatLog.AppendText($"[color=#E6B85C]演武開始！對戰 {stage.Name}（種子 {_seed}）[/color]\n");
        _resultPanel.Visible = false;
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

    private void ExitBattleToPrep()
    {
        _inBattle = false;
        _sim = null;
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
                    _combatLog.AppendText($"[color=#E6B85C][{syn.TimeSeconds:F1}s] {syn.UnitName} 觸發【{syn.RuleName}】{syn.LabelText}[/color]\n");
                    if (animate && _runtimeCardMap.TryGetValue(syn.UnitId, out var synCard))
                    {
                        synCard.SpawnFloatingText(syn.LabelText, ThemeHelper.GoldAccent, large: true);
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
                    break;

                case UnitDefeatedEvent def:
                    _combatLog.AppendText($"[color=#E05A5A][{def.TimeSeconds:F1}s] {def.UnitName} 重傷退場！[/color]\n");
                    break;

                case BattleEndedEvent ended:
                    _combatLog.AppendText($"[color=#E6B85C][{ended.TimeSeconds:F1}s] 演武結束！勝方：{(ended.Result.Winner == TeamSide.Player ? "我方" : "敵方")}[/color]\n");
                    _resultPanel.ShowResult(ended.Result, _stageIndex + 1 < _catalog.Stages.Count);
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
