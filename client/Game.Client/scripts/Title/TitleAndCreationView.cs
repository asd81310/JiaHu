using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class TitleAndCreationView : Control
{
    public event Action<string, string, IReadOnlyList<string>, IReadOnlyList<DiscipleState>?>? NewCampaignConfirmed;
    public event Action? ContinueRequested;
    public event Action? SandboxRequested;

    private NarrativeCatalog _narrativeCatalog = null!;
    private VBoxContainer _titleBox = null!;
    private PanelContainer _titlePlate = null!;
    private VBoxContainer _creationBox = null!;
    private HBoxContainer _stepStrip = null!;
    private CreationOriginStepPanel _originStep = null!;
    private CreationTalentStepPanel _talentStep = null!;
    private CreationDiscipleStepPanel _discipleStep = null!;

    private Button _newBtn = null!;
    private Button _continueBtn = null!;
    private int _currentStep;

    public override void _Ready()
    {
        ThemeHelper.ApplyFullRect(this);
        BuildUi();
    }

    public void SetCampaignEngine(CampaignEngine engine, ProgressionCatalog progCatalog) =>
        _discipleStep?.SetEngine(engine, progCatalog, resetPool: false);

    public void Initialize(NarrativeCatalog narrativeCatalog, bool hasSaveFile, string? saveSummary = null)
    {
        _narrativeCatalog = narrativeCatalog;
        SetHasSaveFile(hasSaveFile, saveSummary);
        ShowTitle();
        RebuildStepStrip();
        _originStep.BindCatalog(narrativeCatalog);
        _talentStep.BindCatalog(narrativeCatalog);
        _discipleStep.EnsurePoolReady();
    }

    public void Initialize(
        NarrativeCatalog narrativeCatalog,
        CampaignEngine campaignEngine,
        ProgressionCatalog progCatalog,
        bool hasSaveFile,
        string? saveSummary = null)
    {
        _discipleStep.SetEngine(campaignEngine, progCatalog, resetPool: true);
        Initialize(narrativeCatalog, hasSaveFile, saveSummary);
    }

    public void SetHasSaveFile(bool hasSave, string? saveSummary = null)
    {
        if (_continueBtn is null) return;
        _continueBtn.Disabled = !hasSave;
        _continueBtn.Text = hasSave && !string.IsNullOrEmpty(saveSummary)
            ? $"繼續江湖（{saveSummary}）"
            : "繼續江湖（讀取存檔）";
    }

    public void ShowCreation() => ShowCreationStep(0);

    public void ShowCreationStep(int step)
    {
        _currentStep = Math.Clamp(step, 0, 2);
        _titleBox.Visible = false;
        _creationBox.Visible = true;
        _originStep.Visible = _currentStep == 0;
        _talentStep.Visible = _currentStep == 1;
        _discipleStep.Visible = _currentStep == 2;

        RebuildStepStrip();
        if (_currentStep == 0)
        {
            _originStep.RebuildCards();
            _originStep.FocusPrimaryAction();
        }
        else if (_currentStep == 1)
        {
            var origin = _narrativeCatalog?.Origins.FirstOrDefault(o => o.Id == _originStep.SelectedOriginId);
            _talentStep.UpdateOriginReminder(_originStep.SectName, origin);
            _talentStep.RebuildCards();
            _talentStep.FocusPrimaryAction();
        }
        else
        {
            _discipleStep.EnsurePoolReady();
            _discipleStep.FocusPrimaryAction();
        }
    }

    public void ShowTitle()
    {
        _titleBox.Visible = true;
        _creationBox.Visible = false;
        CreationThemePalettes.GrabFocusDeferred(_newBtn);
    }

    private void BuildUi()
    {
        AddChild(new TitleBackgroundCanvas());

        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        _titlePlate = new PanelContainer { CustomMinimumSize = new Vector2(540, 0) };
        _titlePlate.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            new Color(0.06f, 0.08f, 0.12f, 0.48f),
            new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.22f),
            1, 14, 34));
        _titleBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(460, 0) };
        _titleBox.AddThemeConstantOverride("separation", 18);
        _titlePlate.AddChild(_titleBox);
        center.AddChild(_titlePlate);

        var titleLbl = new Label { Text = "江湖錄", HorizontalAlignment = HorizontalAlignment.Center };
        titleLbl.AddThemeFontSizeOverride("font_size", 78);
        titleLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        titleLbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        titleLbl.AddThemeConstantOverride("outline_size", 10);
        _titleBox.AddChild(titleLbl);

        _titleBox.AddChild(CreationThemePalettes.CreateDividedHeading("開宗立派 · 標籤武學 · 陣法演武", 17, ThemeHelper.TextMuted, 0.42f));
        _titleBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });

        _newBtn = ThemeHelper.CreateAccentButton("開宗立派（新遊戲）", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 20);
        _newBtn.CustomMinimumSize = new Vector2(0, 54);
        _newBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _newBtn.Pressed += ShowCreation;
        _titleBox.AddChild(_newBtn);

        _continueBtn = ThemeHelper.CreateAccentButton("繼續江湖（讀取存檔）", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 18);
        _continueBtn.CustomMinimumSize = new Vector2(0, 48);
        _continueBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _continueBtn.Pressed += OnContinuePressed;
        _titleBox.AddChild(_continueBtn);

        var sandboxBtn = new Button { Text = "自由演武沙盒", CustomMinimumSize = new Vector2(0, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        sandboxBtn.AddThemeFontSizeOverride("font_size", 16);
        sandboxBtn.Pressed += OnSandboxPressed;
        _titleBox.AddChild(sandboxBtn);

        _titleBox.VisibilityChanged += OnTitleVisibilityChanged;

        _creationBox = new VBoxContainer { Visible = false, CustomMinimumSize = new Vector2(1140, 0) };
        _creationBox.AddThemeConstantOverride("separation", 12);
        center.AddChild(_creationBox);

        _creationBox.AddChild(CreationThemePalettes.CreateDividedHeading("開宗立派 · 三步儀軌", 26, ThemeHelper.GoldAccent, 0.36f, outline: true));

        _stepStrip = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _stepStrip.AddThemeConstantOverride("separation", 10);
        _creationBox.AddChild(_stepStrip);

        _originStep = new CreationOriginStepPanel();
        _creationBox.AddChild(_originStep);
        _originStep.Initialize();
        _originStep.BackToTitleRequested += ShowTitle;
        _originStep.NextStepRequested += OnOriginNext;

        _talentStep = new CreationTalentStepPanel { Visible = false };
        _creationBox.AddChild(_talentStep);
        _talentStep.Initialize();
        _talentStep.BackRequested += OnTalentBack;
        _talentStep.NextStepRequested += OnTalentNext;

        _discipleStep = new CreationDiscipleStepPanel { Visible = false };
        _creationBox.AddChild(_discipleStep);
        _discipleStep.Initialize();
        _discipleStep.BackRequested += OnDiscipleBack;
        _discipleStep.Confirmed += OnCreationConfirmed;

        var footer = new Label
        {
            Text = "水墨宗門 × 陣法演武",
            HorizontalAlignment = HorizontalAlignment.Center,
            AnchorsPreset = (int)LayoutPreset.BottomWide,
            AnchorTop = 1,
            AnchorBottom = 1,
            AnchorRight = 1,
            OffsetTop = -56,
            OffsetBottom = -30
        };
        footer.AddThemeFontSizeOverride("font_size", 13);
        footer.AddThemeColorOverride("font_color", new Color(ThemeHelper.TextMuted.R, ThemeHelper.TextMuted.G, ThemeHelper.TextMuted.B, 0.72f));
        AddChild(footer);
    }

    private void RebuildStepStrip()
    {
        if (_stepStrip is null) return;
        foreach (var child in _stepStrip.GetChildren())
        {
            _stepStrip.RemoveChild(child);
            child.QueueFree();
        }

        string[] labels = ["1. 宗門淵源", "2. 開派天賦", "3. 挑選開山弟子"];
        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
            {
                var arrow = new Label { Text = "→" };
                arrow.AddThemeFontSizeOverride("font_size", 15);
                arrow.AddThemeColorOverride("font_color", i <= _currentStep ? Color.FromHtml("#7CE0A0") : ThemeHelper.TextMuted);
                _stepStrip.AddChild(arrow);
            }

            var isCurrent = i == _currentStep;
            var isDone = i < _currentStep;
            var textCol = isCurrent ? Color.FromHtml("#F2CE7E") : isDone ? Color.FromHtml("#7CE0A0") : ThemeHelper.TextMuted;
            var borderCol = isCurrent ? Color.FromHtml("#F2CE7E") : isDone ? Color.FromHtml("#3E8A5E") : ThemeHelper.BorderSubtle;
            var bgCol = isCurrent ? Color.FromHtml("#2E2615") : isDone ? Color.FromHtml("#162B22") : new Color(0.09f, 0.12f, 0.16f, 0.85f);

            var pill = new PanelContainer();
            pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bgCol, borderCol, isCurrent ? 2 : 1, 8, 6));
            var lbl = new Label { Text = isDone ? $"✓ {labels[i]}" : labels[i] };
            lbl.AddThemeFontSizeOverride("font_size", 14);
            lbl.AddThemeColorOverride("font_color", textCol);
            pill.AddChild(lbl);
            _stepStrip.AddChild(pill);
        }
    }

    private void OnContinuePressed() => ContinueRequested?.Invoke();
    private void OnSandboxPressed() => SandboxRequested?.Invoke();
    private void OnTitleVisibilityChanged() => _titlePlate.Visible = _titleBox.Visible;
    private void OnOriginNext() => ShowCreationStep(1);
    private void OnTalentBack() => ShowCreationStep(0);
    private void OnTalentNext() => ShowCreationStep(2);
    private void OnDiscipleBack() => ShowCreationStep(1);

    private void OnCreationConfirmed(IReadOnlyList<DiscipleState>? picked) =>
        NewCampaignConfirmed?.Invoke(
            _originStep.SectName,
            _originStep.SelectedOriginId,
            [.. _talentStep.SelectedTalentIds],
            picked);

    public override void _ExitTree()
    {
        if (_originStep is not null && GodotObject.IsInstanceValid(_originStep))
        {
            _originStep.BackToTitleRequested -= ShowTitle;
            _originStep.NextStepRequested -= OnOriginNext;
        }
        if (_talentStep is not null && GodotObject.IsInstanceValid(_talentStep))
        {
            _talentStep.BackRequested -= OnTalentBack;
            _talentStep.NextStepRequested -= OnTalentNext;
        }
        if (_discipleStep is not null && GodotObject.IsInstanceValid(_discipleStep))
        {
            _discipleStep.BackRequested -= OnDiscipleBack;
            _discipleStep.Confirmed -= OnCreationConfirmed;
        }
    }
}
