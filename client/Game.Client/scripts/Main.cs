using Godot;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Common;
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

    private Control _appRoot = null!;
    private TitleAndCreationView _titleView = null!;
    private QiyuEventModal _qiyuModal = null!;
    private DecadeSummaryModal _decadeSummaryModal = null!;
    private CampaignEndingModal _endingModal = null!;
    private ResultBreakdownPanel _resultPanel = null!;
    private bool _endingShown;
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private Tween? _toastTween;
    private Node2D _fxLayer = null!;

    private BattleArenaController _battleArena = null!;
    private SectMountainView _mountainView = null!;
    private SectDashboardView _sectView = null!;
    private DiscipleCultivationView _cultivationView = null!;
    private WorldFactionsView _worldView = null!;

    private TopCampaignBar _topBar = null!;
    private PanelContainer _guideStripPanel = null!;
    private Label _guideTitleLabel = null!;
    private Label _guideReasonLabel = null!;
    private Button _guideActionBtn = null!;
    private bool _guideDismissed;
    private int _currentTabIndex;

    public override void _Ready()
    {
        Theme = ThemeHelper.CreateWuxiaTheme();
        _catalog = CampaignSaveManager.LoadCatalog();
        _progCatalog = CampaignSaveManager.LoadProgressionCatalog(_catalog);
        _worldCatalog = CampaignSaveManager.LoadWorldCatalog(_catalog, _progCatalog);
        _narrativeCatalog = CampaignSaveManager.LoadNarrativeCatalog(_catalog, _progCatalog, _worldCatalog);
        _equipmentExpansion = CampaignSaveManager.LoadEquipmentExpansion();
        _constructionCatalog = CampaignSaveManager.LoadConstructionCatalog();
        _progService = new DiscipleProgressionService(_catalog, _progCatalog);
        _battleAdapter = new BattleAdapter(_catalog, _progCatalog, _progService);
        _campaignEngine = new CampaignEngine(_catalog, _progCatalog, _worldCatalog, _progService, _battleAdapter);
        _campaignEngine.AttachEquipmentExpansion(_equipmentExpansion);
        _campaignEngine.AttachConstructionCatalog(_constructionCatalog);
        _campaignEngine.AttachNarrativeCatalog(_narrativeCatalog);
        _gameState = _campaignEngine.CreateNewCampaign();
        _campaignEngine.SyncSectTalentCombatBonuses(_gameState);

        GD.Print($"JiaHu Spike01 catalog loaded: {_catalog.ActiveSkills.Count} active, {_catalog.InternalArts.Count} internal, {_catalog.PassiveRules.Count} passive, {_catalog.Stages.Count} stages.");
        GD.Print($"JiaHu Slice01 progression loaded: {_progCatalog.Realms.Count} realms, {_progCatalog.Traits.Count} traits, {_progCatalog.EquipmentDefs.Count} equipment.");
        GD.Print($"JiaHu Slices02-04 world loaded: {_worldCatalog.Halls.Count} halls, {_worldCatalog.Factions.Count} factions, {_worldCatalog.MissionTemplates.Count} missions, {_worldCatalog.EndgameCrisis.Waves.Count} crisis waves.");
        GD.Print($"JiaHu Slices05-07 narrative loaded: {_narrativeCatalog.Origins.Count} origins, {_narrativeCatalog.Talents.Count} talents, {_narrativeCatalog.MapNodes.Count} map nodes, {_narrativeCatalog.QiyuEvents.Count} qiyu events.");
        GD.Print($"JiaHu Slice10 construction loaded: {_constructionCatalog.Buildings.Count} buildings, {_constructionCatalog.Synergies.Count} synergies.");
        GD.Print($"JiaHu Slice12 equipment loaded: {_equipmentExpansion.Affixes.Count} affixes, {_equipmentExpansion.LegendaryEquipment.Count} legendaries.");

        BuildLayout();
        ShowTitleOverlay(true);

        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--visual-qa=", StringComparison.OrdinalIgnoreCase))
            {
                var outDir = arg["--visual-qa=".Length..].Trim('"');
                _ = VisualQaRunner.RunAsync(this, outDir);
                break;
            }
        }
    }

    private void BuildLayout()
    {
        var bg = new ColorRect { Color = ThemeHelper.BgInk };
        ThemeHelper.ApplyFullRect(bg);
        AddChild(bg);

        var outer = new VBoxContainer();
        ThemeHelper.ApplyFullRect(outer);
        outer.AddThemeConstantOverride("separation", 8);
        var margin = new MarginContainer();
        ThemeHelper.ApplyFullRect(margin);
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        margin.AddChild(outer);
        AddChild(margin);
        _appRoot = margin;

        // Global 2-Row Nav & Resource Bar
        _topBar = new TopCampaignBar();
        _topBar.TabSelected += SwitchTab;
        _topBar.AdvanceDecadeRequested += AdvanceDecadeAndShowModal;
        _topBar.PayArrearsRequested += () =>
        {
            var r = _campaignEngine.PaySalaryArrears(_gameState);
            ShowToast(r.Message, r.Success ? ThemeHelper.SuccessGreen : ThemeHelper.BleedRed);
            RefreshCampaignStateAcrossViews();
        };
        _topBar.ShowGuideRequested += () =>
        {
            _guideDismissed = false;
            RefreshGuideStrip();
        };
        _topBar.ReturnToTitleRequested += () => ShowTitleOverlay(true);
        outer.AddChild(_topBar);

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

        // Transient Sword-Qi FX Layer
        _fxLayer = new Node2D { ZIndex = 40 };
        AddChild(_fxLayer);

        // Battle Arena Controller (Tab 4)
        _battleArena = new BattleArenaController { Visible = false };
        _battleArena.RequestBattleTab += () => SwitchTab(4);
        _battleArena.ReturnToWorldRequested += () => SwitchTab(3);
        _battleArena.CampaignStateChanged += RefreshCampaignStateAcrossViews;
        _battleArena.AutoSaveRequested += () => SaveCampaign(silent: true);
        _battleArena.ToastRequested += (msg, col) => ShowToast(msg, col);
        _battleArena.HideResultRequested += () =>
        {
            _resultPanel.Visible = false;
            SyncModalFocusTrap();
        };
        _battleArena.ShowResultRequested += (res, hasNext, lines, isCampaign, playerSlots, outcome) =>
        {
            _resultPanel.ShowResult(
                res,
                hasNext,
                lines,
                isCampaignBattle: isCampaign,
                playerSlots: playerSlots,
                catalog: _catalog,
                campaignOutcome: outcome);
            SyncModalFocusTrap();
        };
        outer.AddChild(_battleArena);
        _battleArena.Initialize(_catalog, _progCatalog, _worldCatalog, _progService, _battleAdapter, _campaignEngine, _gameState, _fxLayer);

        // Post-battle breakdown overlay
        _resultPanel = new ResultBreakdownPanel();
        _resultPanel.RematchRequested += () =>
        {
            _battleArena.ExitBattleToPrep();
            TryShowEndingModal();
            SyncModalFocusTrap();
        };
        _resultPanel.NextStageRequested += () =>
        {
            _battleArena.AdvanceToNextSandboxStage();
            SyncModalFocusTrap();
        };
        _resultPanel.ReturnToWorldRequested += () =>
        {
            _battleArena.ExitBattleToPrep();
            SwitchTab(3);
            TryShowEndingModal();
            SyncModalFocusTrap();
        };
        _resultPanel.GoToCultivationRequested += () =>
        {
            _battleArena.ExitBattleToPrep();
            SwitchTab(2);
            _cultivationView.SelectFirstActionableDisciple(preferBreakthrough: true);
            TryShowEndingModal();
            SyncModalFocusTrap();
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
        _sectView.TriggerQiyuRequested += TriggerRandomQiyuModal;
        _sectView.AdvanceDecadeRequested += AdvanceDecadeAndShowModal;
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
        _worldView.TriggerQiyuRequested += TriggerRandomQiyuModal;
        _worldView.PlayMissionRequested += offer => _battleArena.OpenCampaignMissionPrep(offer);
        _worldView.PlayCrisisWaveRequested += () => _battleArena.OpenCrisisWavePrep();
        _worldView.MissionAutoResolved += outcome =>
        {
            _resultPanel.ShowResult(
                outcome.Result,
                false,
                outcome.SummaryLines,
                isCampaignBattle: true,
                playerSlots: outcome.PlayerSlots,
                catalog: _catalog,
                campaignOutcome: outcome);
            SyncModalFocusTrap();
        };
        outer.AddChild(_worldView);
        _worldView.Initialize(_campaignEngine, _narrativeCatalog, _progService, _gameState);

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
        _qiyuModal.ChoiceResolved += _ =>
        {
            RefreshCampaignStateAcrossViews();
            SyncModalFocusTrap();
        };
        AddChild(_qiyuModal);

        // Decade Summary Modal
        _decadeSummaryModal = new DecadeSummaryModal();
        _decadeSummaryModal.Closed += () =>
        {
            TryShowPendingQiyuModal();
            TryShowEndingModal();
            SyncModalFocusTrap();
        };
        _decadeSummaryModal.GoToCultivationRequested += () =>
        {
            SwitchTab(2);
            _cultivationView.SelectFirstActionableDisciple(preferBreakthrough: true);
            TryShowPendingQiyuModal();
            TryShowEndingModal();
            SyncModalFocusTrap();
        };
        _decadeSummaryModal.GoToInjuredRequested += () =>
        {
            SwitchTab(2);
            _cultivationView.SelectFirstActionableDisciple(preferBreakthrough: false, preferInjured: true);
            TryShowPendingQiyuModal();
            TryShowEndingModal();
            SyncModalFocusTrap();
        };
        _decadeSummaryModal.BatchBreakthroughRequested += () =>
        {
            var r = _campaignEngine.AttemptAllReadyBreakthroughs(_gameState);
            ShowToast(r.Message, r.Success ? ThemeHelper.GoldAccent : ThemeHelper.WarnAmber);
            RefreshCampaignStateAcrossViews();
            _decadeSummaryModal.RefreshActionStrips(_gameState, _campaignEngine);
        };
        _decadeSummaryModal.PayArrearsRequested += () =>
        {
            var r = _campaignEngine.PaySalaryArrears(_gameState);
            ShowToast(r.Message, r.Success ? ThemeHelper.SuccessGreen : ThemeHelper.BleedRed);
            RefreshCampaignStateAcrossViews();
            _decadeSummaryModal.RefreshActionStrips(_gameState, _campaignEngine);
        };
        AddChild(_decadeSummaryModal);

        // Campaign Ending Modal
        _endingModal = new CampaignEndingModal();
        _endingModal.KeepInspectingRequested += SyncModalFocusTrap;
        _endingModal.NewGameRequested += () =>
        {
            ShowTitleOverlay(true);
            _titleView.ShowCreation();
        };
        AddChild(_endingModal);

        // Slice 5: Title & 3-Step Origin/Talent/Disciple Creation View
        _titleView = new TitleAndCreationView { ZIndex = 70 };
        _titleView.NewCampaignConfirmed += (sectName, originId, talentIds, draftedDisciples) =>
        {
            _endingShown = false;
            _gameState = _campaignEngine.CreateNewCampaignCustom(_narrativeCatalog, sectName, originId, talentIds, draftedDisciples);
            _guideDismissed = false;
            BindStateToAllViews();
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
            _battleArena.EnterSandboxMode();
            ShowTitleOverlay(false);
            SwitchTab(4);
        };
        AddChild(_titleView);
        _titleView.Initialize(_narrativeCatalog, _campaignEngine, _progCatalog, CampaignSaveManager.HasSaveFile(), CampaignSaveManager.TryGetSaveSummary());

        RefreshCampaignHeader();
    }

    private void BindStateToAllViews()
    {
        _battleArena.BindState(_gameState);
        _mountainView.BindState(_gameState);
        _sectView.BindState(_gameState);
        _cultivationView.BindState(_gameState);
        _worldView.BindState(_gameState);
    }

    private void ShowTitleOverlay(bool show)
    {
        _titleView.Visible = show;
        _appRoot.Visible = !show;
        if (show)
        {
            _titleView.SetHasSaveFile(CampaignSaveManager.HasSaveFile(), CampaignSaveManager.TryGetSaveSummary());
            _titleView.ShowTitle();
            _battleArena.PauseIfRunning();
        }
        SyncModalFocusTrap();
    }

    private void SyncModalFocusTrap()
    {
        if (_appRoot is null || !IsInstanceValid(_appRoot)) return;
        var modalOpen = (_titleView?.Visible ?? false)
            || (_qiyuModal?.Visible ?? false)
            || (_decadeSummaryModal?.Visible ?? false)
            || (_endingModal?.Visible ?? false)
            || (_resultPanel?.Visible ?? false);
        _appRoot.FocusBehaviorRecursive = modalOpen
            ? FocusBehaviorRecursiveEnum.Disabled
            : FocusBehaviorRecursiveEnum.Inherited;
        _appRoot.MouseBehaviorRecursive = modalOpen
            ? MouseBehaviorRecursiveEnum.Disabled
            : MouseBehaviorRecursiveEnum.Inherited;
    }

    private void TriggerRandomQiyuModal()
    {
        var seed = DeterministicSeed.Derive(
            _gameState.CampaignSeed,
            "qiyu_explore",
            _gameState.Clock.Year * 100 + _gameState.Clock.Month * 10 + _gameState.Clock.Decade,
            _gameState.World.SeenQiyuEventIds.Count);
        var rng = new Random(seed);
        var q = _campaignEngine.ExploreQiyuThisDecade(_gameState, _narrativeCatalog, rng);
        if (q is not null)
        {
            _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, q);
            RefreshCampaignStateAcrossViews();
            SyncModalFocusTrap();
        }
        else if (!_campaignEngine.CanExploreQiyuThisDecade(_gameState, out var reason) && !string.IsNullOrEmpty(reason))
        {
            ShowToast(reason, ThemeHelper.TextMuted);
        }
    }

    private void TryShowPendingQiyuModal()
    {
        if (string.IsNullOrEmpty(_gameState.World.PendingQiyuEventId)) return;
        if (_qiyuModal.Visible) return;
        var ev = _narrativeCatalog.GetQiyuEvent(_gameState.World.PendingQiyuEventId);
        _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, ev);
        SyncModalFocusTrap();
    }

    private void TryShowEndingModal()
    {
        if (_endingShown || _gameState.Clock.Phase != CampaignPhase.GameOver) return;
        if (_endingModal.Visible) return;
        _endingShown = true;
        _endingModal.ShowEnding(_gameState, _campaignEngine, _progCatalog);
        SyncModalFocusTrap();
    }

    private void SwitchTab(int tabIndex)
    {
        if (tabIndex != 4) _battleArena.PauseIfRunning();

        _currentTabIndex = tabIndex;
        _mountainView.Visible = tabIndex == 0;
        _sectView.Visible = tabIndex == 1;
        _cultivationView.Visible = tabIndex == 2;
        _worldView.Visible = tabIndex == 3;
        _battleArena.RefreshVisibilityForTab(tabIndex == 4);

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

    private void AdvanceDecadeAndShowModal()
    {
        if (_gameState.Clock.Phase == CampaignPhase.GameOver) return;
        var rep = _campaignEngine.AdvanceDecade(_gameState, _narrativeCatalog);
        if (rep.WasMonthEnd) SaveCampaign(silent: true);
        RefreshCampaignStateAcrossViews();
        _decadeSummaryModal.ShowReport(rep, _gameState, _campaignEngine);
        SyncModalFocusTrap();
    }

    private void RefreshCampaignHeader()
    {
        _topBar.SetActiveTab(_currentTabIndex);
        _topBar.Refresh(_gameState, _campaignEngine, _narrativeCatalog, _progCatalog);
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
        _topBar.SetGuideShowVisible(_guideDismissed && _currentTabIndex != 4);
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
                SyncModalFocusTrap();
                return;
            }
            if (_resultPanel.Visible)
            {
                _resultPanel.Visible = false;
                _battleArena.ExitBattleToPrep();
                TryShowEndingModal();
                SyncModalFocusTrap();
                return;
            }
            if (_endingModal.Visible)
            {
                _endingModal.Visible = false;
                SyncModalFocusTrap();
                return;
            }
        }

        _battleArena.HandleBattleKeyInput(k.Keycode);
    }

    private void SaveCampaign(bool silent = false)
    {
        var path = CampaignSaveManager.Save(_gameState, isAutosave: silent);
        GD.Print($"Campaign saved to {path} (autosave={silent})");
        if (!silent) ShowToast("進度已儲存至手動存檔！", Color.FromHtml("#68D391"));
    }

    private void LoadCampaign()
    {
        var outcome = CampaignSaveManager.Load(_campaignEngine);
        switch (outcome.Report.Status)
        {
            case JiaHu.Core.Data.SaveLoadStatus.NotFound:
                ShowToast("尚未找到存檔。", ThemeHelper.TextMuted);
                return;
            case JiaHu.Core.Data.SaveLoadStatus.FutureVersionRejected:
                ShowToast(outcome.Report.ErrorMessage ?? "存檔來自較新版本，無法讀取。", ThemeHelper.BleedRed);
                return;
            case JiaHu.Core.Data.SaveLoadStatus.AllCorrupted:
                ShowToast(outcome.Report.ErrorMessage ?? "存檔與備份檔均已損壞，無法讀取。", ThemeHelper.BleedRed);
                return;
        }

        if (outcome.State is null) return;

        _endingShown = false;
        _gameState = outcome.State;
        BindStateToAllViews();
        RefreshCampaignHeader();
        GD.Print($"Campaign loaded from {outcome.Path} (backup={outcome.Report.RecoveredFromBackup}, autosave={outcome.IsAutosave}, schema=v{outcome.Report.OriginalSchemaVersion}->v{outcome.Report.FinalSchemaVersion}, warnings={outcome.Report.Warnings.Count + outcome.ReconcileWarnings.Count})");

        if (outcome.Report.RecoveredFromBackup)
        {
            ShowToast("主存檔異常，已從備份檔自動還原！", ThemeHelper.GoldAccent);
        }
        else if (outcome.Report.WasMigrated)
        {
            var slotName = outcome.IsAutosave ? "自動存檔" : "手動存檔";
            ShowToast($"已讀取{slotName}（舊版存檔 v{outcome.Report.OriginalSchemaVersion} → v{outcome.Report.FinalSchemaVersion} 遷移完成）！", ThemeHelper.SuccessGreen);
        }
        else
        {
            var slotName = outcome.IsAutosave ? "自動存檔" : "手動存檔";
            ShowToast($"已讀取{slotName}！", ThemeHelper.QiCyan);
        }
    }

    public override void _ExitTree()
    {
        if (_toastTween is not null && _toastTween.IsValid()) _toastTween.Kill();
    }

    // Visual QA Hooks (used only by VisualQaRunner)
    internal void QaShowTitleOverlay(bool show) => ShowTitleOverlay(show);
    internal void QaShowCreationStep(int step) => _titleView.ShowCreationStep(step);
    internal void QaSwitchTab(int tabIndex) => SwitchTab(tabIndex);
    internal void QaResetGuideAndSelectTile(int x, int y) { _guideDismissed = false; _mountainView.SelectTile(x, y); }
    internal void QaStartCustomCampaign()
    {
        var qaDraft = _campaignEngine.GenerateStarterDisciplePool(20261226).Take(CampaignEngine.StarterDraftPickCount).ToList();
        _gameState = _campaignEngine.CreateNewCampaignCustom(_narrativeCatalog, "青嵐劍派", "ori_orthodox", ["tal_sword_qi", "tal_merchant_vein"], qaDraft, 20261226);
        BindStateToAllViews();
    }
    internal void QaBuildStarterHalls()
    {
        _campaignEngine.BuildStructureOnTile(_gameState, 1, 1, "CommerceHall");
        _campaignEngine.BuildStructureOnTile(_gameState, 3, 2, "LibraryHall");
        _mountainView.SelectTile(3, 2);
        RefreshCampaignStateAcrossViews();
    }
    internal void QaAdvanceAndShowDecadeModal()
    {
        var rep = _campaignEngine.AdvanceDecade(_gameState, _narrativeCatalog);
        RefreshCampaignStateAcrossViews();
        _decadeSummaryModal.ShowReport(rep, _gameState, _campaignEngine);
    }
    internal void QaHideDecadeModal() => _decadeSummaryModal.Visible = false;
    internal void QaBoostDiscipleForPreview()
    {
        var d0 = _gameState.Disciples[0];
        _progService.CultivateRealm(_gameState, d0.Id, 120);
        _progService.TrainSkill(_gameState, d0.Id, d0.Loadout.ActiveSkillId, 140);
        var blade = _gameState.Sect.InventoryItems.FirstOrDefault(i => i.EquipmentDefId == "eq_blood_fang");
        if (blade is not null) _progService.EquipItem(_gameState, d0.Id, blade.InstanceId);
        RefreshCampaignStateAcrossViews();
    }
    internal void QaShowSampleQiyuOutcome()
    {
        var sampleQiyu = _narrativeCatalog.QiyuEvents[0];
        _qiyuModal.ShowEvent(_campaignEngine, _narrativeCatalog, _gameState, sampleQiyu);
        _qiyuModal.ShowOutcome(sampleQiyu.Choices[1].Outcome, CampaignActionResult.Ok(sampleQiyu.Choices[1].Outcome.ResultText));
    }
    internal void QaHideQiyuModal() => _qiyuModal.Visible = false;
    internal void QaOpenFirstMissionPrep()
    {
        _battleArena.OpenCampaignMissionPrep(_gameState.World.MissionOffers[0]);
        _battleArena.OnSlotClicked(TeamSide.Player, 0, 0);
    }
    internal void QaStartAndStepLiveBattle(int ticks) => _battleArena.StepLiveBattleForQa(ticks);
    internal bool QaTriggerStanceForQa(StanceType stance) => _battleArena.TriggerStanceForQa(stance);
    internal void QaExitBattleToPrep() => _battleArena.ExitBattleToPrep();
    internal (int FxCount, int LabelCount, bool IsHitStopped) QaGetBattleHygieneStats() =>
        (_battleArena.GetActiveVfxNodeCount(), _battleArena.GetActiveFloatingLabelCount(), _battleArena.IsFeedbackHitStopped());
    internal void QaSkipBattleToEnd() => _battleArena.SkipBattleToEnd();
    internal void QaShowSampleEndingModal()
    {
        _resultPanel.Visible = false;
        if (_gameState.World.Crisis is not null) _gameState.World.Crisis.Victory = true;
        _endingModal.ShowEnding(_gameState, _campaignEngine, _progCatalog);
    }
    internal void QaHideEndingModal() => _endingModal.Visible = false;
}
