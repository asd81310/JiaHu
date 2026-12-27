using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class TitleAndCreationView : Control
{
    public event Action<string, string, IReadOnlyList<string>, IReadOnlyList<DiscipleState>?>? NewCampaignConfirmed;
    public event Action? ContinueRequested;
    public event Action? SandboxRequested;

    private readonly struct StarSpec(float nx, float ny, float radius, float baseAlpha, float phase)
    {
        public readonly float Nx = nx;
        public readonly float Ny = ny;
        public readonly float Radius = radius;
        public readonly float BaseAlpha = baseAlpha;
        public readonly float Phase = phase;
    }

    private readonly struct EmberSpec(float nx, float ny, float speedX, float speedY, float radius, float alpha, bool warm)
    {
        public readonly float Nx = nx;
        public readonly float Ny = ny;
        public readonly float SpeedX = speedX;
        public readonly float SpeedY = speedY;
        public readonly float Radius = radius;
        public readonly float Alpha = alpha;
        public readonly bool Warm = warm;
    }

    private readonly StarSpec[] _stars = GenerateStars();
    private readonly EmberSpec[] _embers = GenerateEmbers();

    private NarrativeCatalog _narrativeCatalog = null!;
    private CampaignEngine? _campaignEngine;
    private ProgressionCatalog? _progCatalog;

    private VBoxContainer _titleBox = null!;
    private VBoxContainer _creationBox = null!;
    private HBoxContainer _stepStrip = null!;
    private VBoxContainer _stepOriginBox = null!;
    private VBoxContainer _stepTalentBox = null!;
    private VBoxContainer _stepDiscipleBox = null!;

    private Button _newBtn = null!;
    private Button _continueBtn = null!;
    private LineEdit _sectNameInput = null!;
    private HBoxContainer _originCardsRow = null!;
    private Button _nextToTalentBtn = null!;

    private Label _originReminderLabel = null!;
    private GridContainer _talentGrid = null!;
    private Label _talentCounterLabel = null!;
    private Button _nextToDiscipleBtn = null!;

    private PanelContainer _discipleCounterPill = null!;
    private Label _discipleCounterLabel = null!;
    private PanelContainer _roleSummaryPill = null!;
    private Label _roleSummaryLabel = null!;
    private GridContainer _discipleGrid = null!;
    private Button _confirmBtn = null!;

    private int _currentStep;
    private int _draftSeed = 20261226;
    private string _selectedOriginId = "ori_orthodox";
    private readonly List<string> _selectedTalentIds = [];
    private List<DiscipleState> _draftPool = [];
    private readonly HashSet<string> _selectedDiscipleIds = new(StringComparer.Ordinal);
    private Tween? _counterPulseTween;
    private float _animTime;

    private static StarSpec[] GenerateStars()
    {
        var rng = new Random(2026);
        var list = new StarSpec[44];
        for (var i = 0; i < list.Length; i++)
        {
            list[i] = new StarSpec(
                nx: (float)rng.NextDouble(),
                ny: 0.04f + (float)rng.NextDouble() * 0.40f,
                radius: 0.8f + (float)rng.NextDouble() * 1.4f,
                baseAlpha: 0.14f + (float)rng.NextDouble() * 0.36f,
                phase: (float)(rng.NextDouble() * Math.PI * 2));
        }
        return list;
    }

    private static EmberSpec[] GenerateEmbers()
    {
        var rng = new Random(202607);
        var list = new EmberSpec[18];
        for (var i = 0; i < list.Length; i++)
        {
            list[i] = new EmberSpec(
                nx: (float)rng.NextDouble(),
                ny: 0.15f + (float)rng.NextDouble() * 0.80f,
                speedX: (float)(rng.NextDouble() * 0.008 - 0.004),
                speedY: -(0.006f + (float)rng.NextDouble() * 0.010f),
                radius: 1.2f + (float)rng.NextDouble() * 1.8f,
                alpha: 0.08f + (float)rng.NextDouble() * 0.18f,
                warm: i % 3 == 0);
        }
        return list;
    }

    public override void _Ready()
    {
        ThemeHelper.ApplyFullRect(this);
        BuildUi();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _animTime += (float)delta;
        QueueRedraw();
    }

    public void SetCampaignEngine(CampaignEngine engine, ProgressionCatalog progCatalog)
    {
        _campaignEngine = engine;
        _progCatalog = progCatalog;
        if (_draftPool.Count == 0)
        {
            RegenerateDraftPool(_draftSeed);
        }
    }

    public void Initialize(NarrativeCatalog narrativeCatalog, bool hasSaveFile, string? saveSummary = null)
    {
        _narrativeCatalog = narrativeCatalog;
        _selectedOriginId = narrativeCatalog.Origins[0].Id;
        _selectedTalentIds.Clear();
        foreach (var t in narrativeCatalog.Talents.Take(CampaignEngine.MaxSelectedTalents))
        {
            _selectedTalentIds.Add(t.Id);
        }
        SetHasSaveFile(hasSaveFile, saveSummary);
        ShowTitle();
        RebuildStepStrip();
        RebuildOriginCards();
        RebuildTalentCards();
        if (_campaignEngine is not null && _draftPool.Count == 0)
        {
            RegenerateDraftPool(_draftSeed);
        }
        QueueRedraw();
    }

    public void Initialize(
        NarrativeCatalog narrativeCatalog,
        CampaignEngine campaignEngine,
        ProgressionCatalog progCatalog,
        bool hasSaveFile,
        string? saveSummary = null)
    {
        _campaignEngine = campaignEngine;
        _progCatalog = progCatalog;
        _draftSeed = 20261226;
        _draftPool.Clear();
        _selectedDiscipleIds.Clear();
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
        _stepOriginBox.Visible = _currentStep == 0;
        _stepTalentBox.Visible = _currentStep == 1;
        _stepDiscipleBox.Visible = _currentStep == 2;

        RebuildStepStrip();
        if (_currentStep == 0)
        {
            RebuildOriginCards();
            GrabFocusDeferred(_nextToTalentBtn);
        }
        else if (_currentStep == 1)
        {
            UpdateOriginReminder();
            RebuildTalentCards();
            GrabFocusDeferred(_nextToDiscipleBtn);
        }
        else
        {
            if (_draftPool.Count == 0 && _campaignEngine is not null)
            {
                RegenerateDraftPool(_draftSeed);
            }
            else
            {
                RebuildDiscipleCards();
            }
            GrabFocusDeferred(_confirmBtn);
        }
    }

    public void ShowTitle()
    {
        _titleBox.Visible = true;
        _creationBox.Visible = false;
        GrabFocusDeferred(_newBtn);
    }

    private static void GrabFocusDeferred(Control? target)
    {
        if (target is null) return;
        Callable.From(() =>
        {
            if (IsInstanceValid(target) && target.IsInsideTree() && target.Visible)
                target.GrabFocus();
        }).CallDeferred();
    }

    private void RegenerateDraftPool(int seed)
    {
        if (_campaignEngine is null) return;
        _draftSeed = seed;
        _draftPool = _campaignEngine.GenerateStarterDisciplePool(seed, CampaignEngine.StarterDraftPoolSize).ToList();
        _selectedDiscipleIds.Clear();
        foreach (var d in _draftPool.Take(CampaignEngine.StarterDraftPickCount))
        {
            _selectedDiscipleIds.Add(d.Id);
        }
        RebuildDiscipleCards();
    }

    public override void _Draw()
    {
        var w = Size.X;
        var h = Size.Y;
        if (w <= 0 || h <= 0) return;

        DrawSkyGradient(w, h);
        DrawStars(w, h);
        DrawMoonAndWisps(w, h);
        DrawLayeredMountains(w, h);
        DrawAmbientEmbers(w, h);
        DrawWuxiaFrameAndSeal(w, h);
    }

    private void DrawSkyGradient(float w, float h)
    {
        var zenith = Color.FromHtml("#0B0E14");
        var mid = Color.FromHtml("#131B26");
        var horizon = Color.FromHtml("#1C2530");
        const int bands = 24;
        var bandH = h / bands + 1f;

        for (var i = 0; i < bands; i++)
        {
            var t = i / (float)(bands - 1);
            var c = t < 0.52f
                ? zenith.Lerp(mid, t / 0.52f)
                : mid.Lerp(horizon, (t - 0.52f) / 0.48f);
            DrawRect(new Rect2(0, i * (h / bands), w, bandH), c);
        }

        var glowBase = new Color(0.28f, 0.36f, 0.46f, 0.0f);
        var glowPeak = new Color(0.32f, 0.40f, 0.50f, 0.09f);
        const int glowStrips = 10;
        var glowTop = h * 0.42f;
        var glowSpan = h * 0.28f;
        for (var i = 0; i < glowStrips; i++)
        {
            var u = i / (float)(glowStrips - 1);
            var wave = MathF.Sin(u * MathF.PI);
            DrawRect(
                new Rect2(0, glowTop + u * glowSpan, w, glowSpan / glowStrips + 1f),
                glowBase.Lerp(glowPeak, wave));
        }
    }

    private void DrawStars(float w, float h)
    {
        foreach (var s in _stars)
        {
            var twinkle = 0.72f + 0.28f * MathF.Sin(_animTime * 1.1f + s.Phase);
            var col = new Color(0.86f, 0.90f, 0.98f, s.BaseAlpha * twinkle);
            DrawCircle(new Vector2(s.Nx * w, s.Ny * h), s.Radius, col);
        }
    }

    private void DrawMoonAndWisps(float w, float h)
    {
        var center = new Vector2(w * 0.78f, h * 0.23f);
        var breathe = 1f + 0.03f * MathF.Sin(_animTime * 0.65f);
        var haloColor = new Color(0.92f, 0.84f, 0.64f, 1f);

        const int haloRings = 16;
        for (var i = haloRings; i >= 1; i--)
        {
            var t = i / (float)haloRings;
            var radius = (46f + t * 140f) * breathe;
            var alpha = (1f - t) * (1f - t) * 0.032f;
            DrawCircle(center, radius, new Color(haloColor.R, haloColor.G, haloColor.B, alpha));
        }

        DrawCircle(center, 41f, new Color(0.95f, 0.90f, 0.76f, 0.92f));
        DrawCircle(center + new Vector2(-3f, -2f), 36f, new Color(0.98f, 0.95f, 0.86f, 0.55f));
        DrawCircle(center + new Vector2(9f, 7f), 14f, new Color(0.85f, 0.79f, 0.66f, 0.14f));
        DrawCircle(center + new Vector2(-10f, 10f), 9f, new Color(0.84f, 0.78f, 0.66f, 0.12f));

        var drift1 = MathF.Sin(_animTime * 0.18f) * 26f;
        var drift2 = MathF.Sin(_animTime * 0.13f + 1.8f) * 32f;
        DrawMistEllipse(new Vector2(center.X - 24f + drift1, center.Y + 28f), 74f, 8f, new Color(0.11f, 0.15f, 0.21f, 0.26f));
        DrawMistEllipse(new Vector2(center.X + 18f + drift2, center.Y + 35f), 88f, 10f, new Color(0.13f, 0.18f, 0.25f, 0.18f));
        DrawMistEllipse(new Vector2(center.X - 8f - drift1 * 0.6f, center.Y + 21f), 50f, 5f, new Color(0.80f, 0.84f, 0.90f, 0.09f));
    }

    private void DrawMistEllipse(Vector2 center, float rx, float ry, Color color)
    {
        const int segments = 24;
        var pts = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var a = i * MathF.Tau / segments;
            pts[i] = new Vector2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }
        DrawPolygon(pts, [color]);
    }

    private void DrawMistRibbon(float w, float yCenter, float thickness, float alphaPeak, float driftSeed)
    {
        const int strips = 22;
        var top = yCenter - thickness * 0.5f;
        var stripH = thickness / strips + 1f;
        var shift = MathF.Sin(_animTime * 0.15f + driftSeed) * 18f;
        for (var i = 0; i < strips; i++)
        {
            var u = i / (float)(strips - 1);
            var bell = MathF.Sin(u * MathF.PI);
            var c = new Color(0.56f, 0.65f, 0.76f, alphaPeak * bell * bell);
            DrawRect(new Rect2(-24f + shift, top + i * (thickness / strips), w + 48f, stripH), c);
        }
    }

    private void DrawLayeredMountains(float w, float h)
    {
        Vector2[] farRidge =
        [
            new(0, h * 0.66f),
            new(w * 0.09f, h * 0.54f),
            new(w * 0.19f, h * 0.61f),
            new(w * 0.31f, h * 0.45f),
            new(w * 0.44f, h * 0.56f),
            new(w * 0.58f, h * 0.41f),
            new(w * 0.71f, h * 0.54f),
            new(w * 0.84f, h * 0.46f),
            new(w, h * 0.59f)
        ];
        DrawMountainPoly(farRidge, h, Color.FromHtml("#18212E"));
        DrawPolyline(farRidge, new Color(0.42f, 0.52f, 0.66f, 0.16f), 1.5f);

        DrawMistRibbon(w, h * 0.60f, h * 0.11f, 0.10f, 0.4f);

        Vector2[] midRidge =
        [
            new(0, h * 0.72f),
            new(w * 0.13f, h * 0.56f),
            new(w * 0.25f, h * 0.66f),
            new(w * 0.40f, h * 0.50f),
            new(w * 0.55f, h * 0.64f),
            new(w * 0.69f, h * 0.51f),
            new(w * 0.82f, h * 0.65f),
            new(w * 0.93f, h * 0.56f),
            new(w, h * 0.67f)
        ];
        DrawMountainPoly(midRidge, h, Color.FromHtml("#131A24"));
        DrawPolyline(midRidge, new Color(0.55f, 0.63f, 0.74f, 0.14f), 1.6f);

        DrawMistRibbon(w, h * 0.73f, h * 0.09f, 0.07f, 2.2f);

        Vector2[] nearRidge =
        [
            new(0, h * 0.80f),
            new(w * 0.17f, h * 0.67f),
            new(w * 0.34f, h * 0.78f),
            new(w * 0.52f, h * 0.63f),
            new(w * 0.68f, h * 0.77f),
            new(w * 0.86f, h * 0.66f),
            new(w, h * 0.79f)
        ];
        DrawMountainPoly(nearRidge, h, Color.FromHtml("#0D1118"));
        DrawPolyline(nearRidge, new Color(0.42f, 0.48f, 0.58f, 0.10f), 1.2f);
    }

    private void DrawMountainPoly(Vector2[] ridge, float h, Color fill)
    {
        var poly = new Vector2[ridge.Length + 2];
        poly[0] = new Vector2(0, h);
        for (var i = 0; i < ridge.Length; i++)
            poly[i + 1] = ridge[i];
        poly[^1] = new Vector2(Size.X, h);
        DrawPolygon(poly, [fill]);
    }

    private void DrawAmbientEmbers(float w, float h)
    {
        foreach (var e in _embers)
        {
            var x = (e.Nx + e.SpeedX * _animTime) % 1f;
            if (x < 0f) x += 1f;
            var y = (e.Ny + e.SpeedY * _animTime) % 1f;
            if (y < 0f) y += 1f;
            var col = e.Warm
                ? new Color(0.92f, 0.74f, 0.40f, e.Alpha)
                : new Color(0.76f, 0.84f, 0.94f, e.Alpha * 0.65f);
            DrawCircle(new Vector2(x * w, y * h), e.Radius, col);
        }
    }

    private void DrawWuxiaFrameAndSeal(float w, float h)
    {
        var outer = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.28f);
        var inner = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.13f);
        var bright = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.58f);

        const float pad = 24f;
        const float pad2 = 34f;
        DrawRect(new Rect2(pad, pad, w - pad * 2, h - pad * 2), outer, filled: false, width: 1.5f);
        DrawRect(new Rect2(pad2, pad2, w - pad2 * 2, h - pad2 * 2), inner, filled: false, width: 1f);

        DrawCornerBracket(new Vector2(pad, pad), 1f, 1f, bright);
        DrawCornerBracket(new Vector2(w - pad, pad), -1f, 1f, bright);
        DrawCornerBracket(new Vector2(pad, h - pad), 1f, -1f, bright);
        DrawCornerBracket(new Vector2(w - pad, h - pad), -1f, -1f, bright);

        var sealSize = 46f;
        var sealPos = new Vector2(w - pad2 - sealSize - 18f, h - pad2 - sealSize - 16f);
        var sealRect = new Rect2(sealPos, new Vector2(sealSize, sealSize));
        DrawRect(sealRect, Color.FromHtml("#8F2626"), filled: true);
        DrawRect(sealRect, new Color(0.95f, 0.56f, 0.50f, 0.55f), filled: false, width: 1.5f);
        DrawRect(new Rect2(sealPos + new Vector2(3, 3), new Vector2(sealSize - 6, sealSize - 6)), new Color(0.98f, 0.85f, 0.78f, 0.35f), filled: false, width: 1f);

        var font = ThemeDB.FallbackFont;
        var theme = GetTheme();
        if (theme?.DefaultFont is not null) font = theme.DefaultFont;
        DrawString(
            font,
            new Vector2(sealPos.X + 7f, sealPos.Y + 30f),
            "江湖",
            HorizontalAlignment.Center,
            sealSize - 14f,
            15,
            new Color(0.98f, 0.91f, 0.82f, 0.95f));
    }

    private void DrawCornerBracket(Vector2 corner, float dx, float dy, Color color)
    {
        const float outerLen = 36f;
        const float innerOffset = 10f;
        const float innerLen = 22f;

        DrawLine(corner, corner + new Vector2(dx * outerLen, 0), color, 2.5f);
        DrawLine(corner, corner + new Vector2(0, dy * outerLen), color, 2.5f);

        var innerStart = corner + new Vector2(dx * innerOffset, dy * innerOffset);
        DrawLine(innerStart, innerStart + new Vector2(dx * innerLen, 0), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);
        DrawLine(innerStart, innerStart + new Vector2(0, dy * innerLen), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);

        DrawRect(new Rect2(corner + new Vector2(dx * 5f - 2f, dy * 5f - 2f), new Vector2(4f, 4f)), color, filled: true);
    }

    private void BuildUi()
    {
        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        // Title view
        var titlePlate = new PanelContainer { CustomMinimumSize = new Vector2(540, 0) };
        titlePlate.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            new Color(0.06f, 0.08f, 0.12f, 0.48f),
            new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.22f),
            1, 14, 34));
        _titleBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(460, 0) };
        _titleBox.AddThemeConstantOverride("separation", 18);
        titlePlate.AddChild(_titleBox);
        center.AddChild(titlePlate);

        var titleLbl = new Label { Text = "江湖錄", HorizontalAlignment = HorizontalAlignment.Center };
        titleLbl.AddThemeFontSizeOverride("font_size", 78);
        titleLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        titleLbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        titleLbl.AddThemeConstantOverride("outline_size", 10);
        _titleBox.AddChild(titleLbl);

        _titleBox.AddChild(CreateDividedHeading("開宗立派 · 標籤武學 · 陣法演武", 17, ThemeHelper.TextMuted, 0.42f));
        _titleBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });

        _newBtn = ThemeHelper.CreateAccentButton("開宗立派（新遊戲）", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 20);
        _newBtn.CustomMinimumSize = new Vector2(0, 54);
        _newBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _newBtn.Pressed += ShowCreation;
        _titleBox.AddChild(_newBtn);

        _continueBtn = ThemeHelper.CreateAccentButton("繼續江湖（讀取存檔）", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 18);
        _continueBtn.CustomMinimumSize = new Vector2(0, 48);
        _continueBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _continueBtn.Pressed += () => ContinueRequested?.Invoke();
        _titleBox.AddChild(_continueBtn);

        var sandboxBtn = new Button { Text = "自由演武沙盒", CustomMinimumSize = new Vector2(0, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        sandboxBtn.AddThemeFontSizeOverride("font_size", 16);
        sandboxBtn.Pressed += () => SandboxRequested?.Invoke();
        _titleBox.AddChild(sandboxBtn);

        _titleBox.VisibilityChanged += () => titlePlate.Visible = _titleBox.Visible;

        // 3-step Creation Wizard
        _creationBox = new VBoxContainer { Visible = false, CustomMinimumSize = new Vector2(1140, 0) };
        _creationBox.AddThemeConstantOverride("separation", 12);
        center.AddChild(_creationBox);

        _creationBox.AddChild(CreateDividedHeading("開宗立派 · 三步儀軌", 26, ThemeHelper.GoldAccent, 0.36f, outline: true));

        _stepStrip = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _stepStrip.AddThemeConstantOverride("separation", 10);
        _creationBox.AddChild(_stepStrip);

        BuildStep1Origin();
        BuildStep2Talents();
        BuildStep3Disciples();

        // Subtle footer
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

    private void BuildStep1Origin()
    {
        _stepOriginBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stepOriginBox.AddThemeConstantOverride("separation", 14);
        _creationBox.AddChild(_stepOriginBox);

        var nameRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        nameRow.AddThemeConstantOverride("separation", 12);
        _stepOriginBox.AddChild(nameRow);
        var nameLbl = new Label { Text = "宗門名號：" };
        nameLbl.AddThemeFontSizeOverride("font_size", 17);
        nameRow.AddChild(nameLbl);
        _sectNameInput = new LineEdit { Text = "青嵐劍派", CustomMinimumSize = new Vector2(300, 40) };
        _sectNameInput.AddThemeFontSizeOverride("font_size", 17);
        nameRow.AddChild(_sectNameInput);

        _originCardsRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _originCardsRow.AddThemeConstantOverride("separation", 16);
        _stepOriginBox.AddChild(_originCardsRow);

        var hintLbl = new Label
        {
            Text = "擇定宗門淵源將影響開局資源、藏經閣起點與正邪門派關係；下一步將挑選兩項開派天賦。",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        hintLbl.AddThemeFontSizeOverride("font_size", 13);
        hintLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        _stepOriginBox.AddChild(hintLbl);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        _stepOriginBox.AddChild(footer);

        var backBtn = new Button { Text = "返回標題", CustomMinimumSize = new Vector2(150, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += ShowTitle;
        footer.AddChild(backBtn);

        _nextToTalentBtn = ThemeHelper.CreateAccentButton("下一步：開派天賦 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 17);
        _nextToTalentBtn.CustomMinimumSize = new Vector2(230, 44);
        _nextToTalentBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _nextToTalentBtn.Pressed += () => ShowCreationStep(1);
        footer.AddChild(_nextToTalentBtn);
    }

    private void BuildStep2Talents()
    {
        _stepTalentBox = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stepTalentBox.AddThemeConstantOverride("separation", 12);
        _creationBox.AddChild(_stepTalentBox);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 14);
        _stepTalentBox.AddChild(headerRow);

        var reminderPill = new PanelContainer();
        reminderPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#141B25"), ThemeHelper.BorderSubtle, 1, 6, 6));
        _originReminderLabel = new Label { Text = "已選淵源：—" };
        _originReminderLabel.AddThemeFontSizeOverride("font_size", 13);
        _originReminderLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        reminderPill.AddChild(_originReminderLabel);
        headerRow.AddChild(reminderPill);

        var titleLbl = new Label { Text = "擇定兩項開派天賦" };
        titleLbl.AddThemeFontSizeOverride("font_size", 18);
        titleLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        headerRow.AddChild(titleLbl);

        var counterPill = new PanelContainer();
        counterPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2E2615"), ThemeHelper.GoldAccent, 1, 6, 5));
        _talentCounterLabel = new Label { Text = $"已選 0/{CampaignEngine.MaxSelectedTalents}" };
        _talentCounterLabel.AddThemeFontSizeOverride("font_size", 14);
        _talentCounterLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        counterPill.AddChild(_talentCounterLabel);
        headerRow.AddChild(counterPill);

        _talentGrid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _talentGrid.AddThemeConstantOverride("h_separation", 12);
        _talentGrid.AddThemeConstantOverride("v_separation", 10);
        _stepTalentBox.AddChild(_talentGrid);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        _stepTalentBox.AddChild(footer);

        var backBtn = new Button { Text = "← 上一步：宗門淵源", CustomMinimumSize = new Vector2(200, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += () => ShowCreationStep(0);
        footer.AddChild(backBtn);

        _nextToDiscipleBtn = ThemeHelper.CreateAccentButton("下一步：挑選弟子 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 17);
        _nextToDiscipleBtn.CustomMinimumSize = new Vector2(230, 44);
        _nextToDiscipleBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _nextToDiscipleBtn.Pressed += () => ShowCreationStep(2);
        footer.AddChild(_nextToDiscipleBtn);
    }

    private void BuildStep3Disciples()
    {
        _stepDiscipleBox = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stepDiscipleBox.AddThemeConstantOverride("separation", 10);
        _creationBox.AddChild(_stepDiscipleBox);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 12);
        _stepDiscipleBox.AddChild(headerRow);

        _discipleCounterPill = new PanelContainer();
        _discipleCounterPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2E2615"), ThemeHelper.GoldAccent, 1, 6, 6));
        _discipleCounterLabel = new Label { Text = $"已選 0/{CampaignEngine.StarterDraftPickCount}" };
        _discipleCounterLabel.AddThemeFontSizeOverride("font_size", 14);
        _discipleCounterLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        _discipleCounterPill.AddChild(_discipleCounterLabel);
        headerRow.AddChild(_discipleCounterPill);

        _roleSummaryPill = new PanelContainer();
        _roleSummaryPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#141B25"), ThemeHelper.BorderSubtle, 1, 6, 6));
        _roleSummaryLabel = new Label { Text = "前排護衛 0 · 強攻輸出 0 · 靈動刺客 0 · 策應輔助 0" };
        _roleSummaryLabel.AddThemeFontSizeOverride("font_size", 13);
        _roleSummaryLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        _roleSummaryPill.AddChild(_roleSummaryLabel);
        headerRow.AddChild(_roleSummaryPill);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        headerRow.AddChild(spacer);

        var rerollBtn = ThemeHelper.CreateAccentButton("重尋英才 (刷新候選)", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        rerollBtn.CustomMinimumSize = new Vector2(190, 36);
        rerollBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        rerollBtn.Pressed += () => RegenerateDraftPool(_draftSeed + 7919);
        headerRow.AddChild(rerollBtn);

        _discipleGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _discipleGrid.AddThemeConstantOverride("h_separation", 10);
        _discipleGrid.AddThemeConstantOverride("v_separation", 10);
        _stepDiscipleBox.AddChild(_discipleGrid);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        _stepDiscipleBox.AddChild(footer);

        var backBtn = new Button { Text = "← 上一步：開派天賦", CustomMinimumSize = new Vector2(200, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += () => ShowCreationStep(1);
        footer.AddChild(backBtn);

        _confirmBtn = ThemeHelper.CreateAccentButton("踏入江湖！", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 18);
        _confirmBtn.CustomMinimumSize = new Vector2(220, 44);
        _confirmBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _confirmBtn.Pressed += () =>
        {
            var picked = _draftPool.Where(d => _selectedDiscipleIds.Contains(d.Id)).ToList();
            NewCampaignConfirmed?.Invoke(
                _sectNameInput.Text,
                _selectedOriginId,
                [.. _selectedTalentIds],
                picked.Count > 0 ? picked : null);
        };
        footer.AddChild(_confirmBtn);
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
            var textCol = isCurrent
                ? Color.FromHtml("#F2CE7E")
                : isDone
                    ? Color.FromHtml("#7CE0A0")
                    : ThemeHelper.TextMuted;
            var borderCol = isCurrent
                ? Color.FromHtml("#F2CE7E")
                : isDone
                    ? Color.FromHtml("#3E8A5E")
                    : ThemeHelper.BorderSubtle;
            var bgCol = isCurrent
                ? Color.FromHtml("#2E2615")
                : isDone
                    ? Color.FromHtml("#162B22")
                    : new Color(0.09f, 0.12f, 0.16f, 0.85f);

            var pill = new PanelContainer();
            pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bgCol, borderCol, isCurrent ? 2 : 1, 8, 6));
            var lbl = new Label { Text = isDone ? $"✓ {labels[i]}" : labels[i] };
            lbl.AddThemeFontSizeOverride("font_size", 14);
            lbl.AddThemeColorOverride("font_color", textCol);
            pill.AddChild(lbl);
            _stepStrip.AddChild(pill);
        }
    }

    private void UpdateOriginReminder()
    {
        if (_narrativeCatalog is null || _originReminderLabel is null) return;
        var origin = _narrativeCatalog.Origins.FirstOrDefault(o => o.Id == _selectedOriginId);
        if (origin is not null)
        {
            var sectName = string.IsNullOrWhiteSpace(_sectNameInput?.Text) ? "未命名" : _sectNameInput.Text.Trim();
            _originReminderLabel.Text = $"宗門：{sectName} · 淵源：{origin.Name}（{origin.Tagline}）";
        }
    }

    private static HBoxContainer CreateDividedHeading(string text, int fontSize, Color textColor, float lineAlpha, bool outline = false)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);

        var lineColor = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, lineAlpha);
        row.AddChild(new ColorRect { Color = lineColor, CustomMinimumSize = new Vector2(56, 1), SizeFlagsVertical = SizeFlags.ShrinkCenter });

        var lbl = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", textColor);
        if (outline)
        {
            lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
            lbl.AddThemeConstantOverride("outline_size", 6);
        }
        row.AddChild(lbl);

        row.AddChild(new ColorRect { Color = lineColor, CustomMinimumSize = new Vector2(56, 1), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        return row;
    }

    private static Color GetOriginAccentColor(string originId) => originId switch
    {
        "ori_crimson" => Color.FromHtml("#E05A5A"),
        "ori_hermit" => Color.FromHtml("#48B5A0"),
        _ => ThemeHelper.GoldAccent
    };

    private static (Color Text, Color Border, Color Bg) GetBadgePalette(string tone) => tone switch
    {
        "gold" => (Color.FromHtml("#F2CE7E"), Color.FromHtml("#A88438"), Color.FromHtml("#2E2615")),
        "green" => (Color.FromHtml("#7CE0A0"), Color.FromHtml("#3E8A5E"), Color.FromHtml("#162B22")),
        "red" => (Color.FromHtml("#F48A8A"), Color.FromHtml("#A44444"), Color.FromHtml("#301A1D")),
        "purple" => (Color.FromHtml("#D6A8F5"), Color.FromHtml("#7B539E"), Color.FromHtml("#261B33")),
        _ => (Color.FromHtml("#84C9FA"), Color.FromHtml("#3E6E94"), Color.FromHtml("#162532"))
    };

    private static (string ShortLabel, Color Text, Color Border, Color Bg) GetRolePalette(RoleTemplate role) => role switch
    {
        RoleTemplate.Vanguard => ("護衛", Color.FromHtml("#84C9FA"), Color.FromHtml("#3E6E94"), Color.FromHtml("#162532")),
        RoleTemplate.Striker => ("輸出", Color.FromHtml("#F48A8A"), Color.FromHtml("#A44444"), Color.FromHtml("#301A1D")),
        RoleTemplate.Assassin => ("刺客", Color.FromHtml("#D6A8F5"), Color.FromHtml("#7B539E"), Color.FromHtml("#261B33")),
        _ => ("策應", Color.FromHtml("#7CE0A0"), Color.FromHtml("#3E8A5E"), Color.FromHtml("#162B22"))
    };

    private void RebuildOriginCards()
    {
        if (_narrativeCatalog is null) return;
        foreach (var child in _originCardsRow.GetChildren())
        {
            _originCardsRow.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var origin in _narrativeCatalog.Origins)
        {
            var selected = origin.Id == _selectedOriginId;
            var accent = GetOriginAccentColor(origin.Id);

            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(356, 250) };
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#242D3C") : new Color(0.10f, 0.13f, 0.17f, 0.92f),
                selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                selected ? 2 : 1, 10, 0));

            var outerV = new VBoxContainer();
            outerV.AddThemeConstantOverride("separation", 0);
            card.AddChild(outerV);

            var accentMargin = new MarginContainer();
            accentMargin.AddThemeConstantOverride("margin_left", 16);
            accentMargin.AddThemeConstantOverride("margin_right", 16);
            accentMargin.AddThemeConstantOverride("margin_top", 2);
            accentMargin.AddChild(new ColorRect
            {
                Color = new Color(accent.R, accent.G, accent.B, selected ? 0.95f : 0.65f),
                CustomMinimumSize = new Vector2(0, 3)
            });
            outerV.AddChild(accentMargin);

            var bodyMargin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            bodyMargin.AddThemeConstantOverride("margin_left", 16);
            bodyMargin.AddThemeConstantOverride("margin_right", 16);
            bodyMargin.AddThemeConstantOverride("margin_top", 12);
            bodyMargin.AddThemeConstantOverride("margin_bottom", 12);
            outerV.AddChild(bodyMargin);

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 8);
            bodyMargin.AddChild(v);

            var headerRow = new HBoxContainer();
            var title = new Label { Text = origin.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            title.AddThemeFontSizeOverride("font_size", 21);
            title.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            headerRow.AddChild(title);

            var tag = new Label { Text = origin.Tagline };
            tag.AddThemeFontSizeOverride("font_size", 13);
            tag.AddThemeColorOverride("font_color", accent);
            headerRow.AddChild(tag);
            v.AddChild(headerRow);

            var pillsFlow = new HFlowContainer();
            pillsFlow.AddThemeConstantOverride("h_separation", 6);
            pillsFlow.AddThemeConstantOverride("v_separation", 5);
            foreach (var badge in CampaignEngine.GetOriginBonusBadges(origin))
            {
                var (textCol, borderCol, bgCol) = GetBadgePalette(badge.Tone);
                var pill = new PanelContainer();
                pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bgCol, borderCol, 1, 4, 4));
                var pillLbl = new Label { Text = badge.Label };
                pillLbl.AddThemeFontSizeOverride("font_size", 12);
                pillLbl.AddThemeColorOverride("font_color", textCol);
                pill.AddChild(pillLbl);
                pillsFlow.AddChild(pill);
            }
            v.AddChild(pillsFlow);

            var desc = new Label { Text = origin.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = SizeFlags.ExpandFill };
            desc.AddThemeFontSizeOverride("font_size", 13);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            Button pickBtn;
            if (selected)
            {
                pickBtn = ThemeHelper.CreateAccentButton("✓ 已選擇", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 14);
                pickBtn.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
            }
            else
            {
                pickBtn = new Button { Text = "選擇此出身" };
                pickBtn.AddThemeFontSizeOverride("font_size", 14);
            }
            pickBtn.CustomMinimumSize = new Vector2(0, 34);
            pickBtn.MouseDefaultCursorShape = CursorShape.PointingHand;

            var oid = origin.Id;
            pickBtn.Pressed += () =>
            {
                _selectedOriginId = oid;
                RebuildOriginCards();
            };
            v.AddChild(pickBtn);

            _originCardsRow.AddChild(card);
        }
    }

    private void RebuildTalentCards()
    {
        if (_narrativeCatalog is null || _talentGrid is null) return;
        foreach (var child in _talentGrid.GetChildren())
        {
            _talentGrid.RemoveChild(child);
            child.QueueFree();
        }

        var count = _selectedTalentIds.Count;
        var isFull = count >= CampaignEngine.MaxSelectedTalents;
        if (_talentCounterLabel is not null)
        {
            _talentCounterLabel.Text = $"已選 {count}/{CampaignEngine.MaxSelectedTalents}";
            _talentCounterLabel.AddThemeColorOverride("font_color", isFull ? Color.FromHtml("#7CE0A0") : ThemeHelper.GoldAccent);
        }
        if (_nextToDiscipleBtn is not null)
        {
            _nextToDiscipleBtn.Disabled = count != CampaignEngine.MaxSelectedTalents;
        }

        foreach (var talent in _narrativeCatalog.Talents)
        {
            var selected = _selectedTalentIds.Contains(talent.Id);
            var (textCol, borderCol, bgCol) = GetBadgePalette(talent.Tone);
            var cardBorder = selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle;
            var cardBg = selected
                ? Color.FromHtml("#262D3B")
                : new Color(0.09f, 0.12f, 0.16f, isFull ? 0.72f : 0.90f);

            var cardBtn = new Button
            {
                Flat = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 112),
                MouseDefaultCursorShape = CursorShape.PointingHand,
                TooltipText = talent.Description
            };
            var normalStyle = ThemeHelper.MakeBox(cardBg, cardBorder, selected ? 2 : 1, 8, 8);
            var hoverStyle = ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#2C3546") : Color.FromHtml("#1B222D"),
                selected ? ThemeHelper.GoldAccent : borderCol,
                selected ? 2 : 1, 8, 8);
            cardBtn.AddThemeStyleboxOverride("normal", normalStyle);
            cardBtn.AddThemeStyleboxOverride("hover", hoverStyle);
            cardBtn.AddThemeStyleboxOverride("pressed", hoverStyle);
            cardBtn.AddThemeStyleboxOverride("focus", normalStyle);

            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            v.SetAnchorsPreset(LayoutPreset.FullRect);
            v.AddThemeConstantOverride("separation", 6);
            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 12);
            margin.AddThemeConstantOverride("margin_right", 12);
            margin.AddThemeConstantOverride("margin_top", 10);
            margin.AddThemeConstantOverride("margin_bottom", 10);
            margin.AddChild(v);
            cardBtn.AddChild(margin);

            var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            topRow.AddThemeConstantOverride("separation", 8);
            var catPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            catPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bgCol, borderCol, 1, 4, 3));
            var catLbl = new Label { Text = talent.Category, MouseFilter = MouseFilterEnum.Ignore };
            catLbl.AddThemeFontSizeOverride("font_size", 11);
            catLbl.AddThemeColorOverride("font_color", textCol);
            catPill.AddChild(catLbl);
            topRow.AddChild(catPill);

            var nameLbl = new Label
            {
                Text = selected ? $"✓ {talent.Name}" : talent.Name,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 16);
            nameLbl.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            topRow.AddChild(nameLbl);
            v.AddChild(topRow);

            var effectPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            effectPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#332A17") : Color.FromHtml("#18202B"),
                selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                1, 4, 4));
            var effectLbl = new Label { Text = talent.EffectSummary, MouseFilter = MouseFilterEnum.Ignore };
            effectLbl.AddThemeFontSizeOverride("font_size", 12);
            effectLbl.AddThemeColorOverride("font_color", selected ? Color.FromHtml("#F5D88A") : textCol);
            effectPill.AddChild(effectLbl);
            v.AddChild(effectPill);

            var taglineLbl = new Label
            {
                Text = talent.Tagline,
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            taglineLbl.AddThemeFontSizeOverride("font_size", 12);
            taglineLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(taglineLbl);

            var tid = talent.Id;
            cardBtn.Pressed += () =>
            {
                if (_selectedTalentIds.Contains(tid))
                {
                    _selectedTalentIds.Remove(tid);
                }
                else if (_selectedTalentIds.Count < CampaignEngine.MaxSelectedTalents)
                {
                    _selectedTalentIds.Add(tid);
                }
                else
                {
                    return;
                }
                RebuildTalentCards();
            };

            _talentGrid.AddChild(cardBtn);
        }
    }

    private void RebuildDiscipleCards()
    {
        if (_discipleGrid is null) return;
        foreach (var child in _discipleGrid.GetChildren())
        {
            _discipleGrid.RemoveChild(child);
            child.QueueFree();
        }

        var selectedList = _draftPool.Where(d => _selectedDiscipleIds.Contains(d.Id)).ToList();
        var count = selectedList.Count;
        var isFull = count == CampaignEngine.StarterDraftPickCount;

        var vanguards = selectedList.Count(d => d.Loadout.Role == RoleTemplate.Vanguard);
        var strikers = selectedList.Count(d => d.Loadout.Role == RoleTemplate.Striker);
        var assassins = selectedList.Count(d => d.Loadout.Role == RoleTemplate.Assassin);
        var supports = selectedList.Count(d => d.Loadout.Role == RoleTemplate.Support);
        var hasWarning = !isFull || vanguards == 0;

        if (_discipleCounterLabel is not null)
        {
            _discipleCounterLabel.Text = $"已選 {count}/{CampaignEngine.StarterDraftPickCount}";
            _discipleCounterLabel.AddThemeColorOverride("font_color", isFull ? Color.FromHtml("#7CE0A0") : Color.FromHtml("#F6AD55"));
        }
        if (_discipleCounterPill is not null)
        {
            _discipleCounterPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                isFull ? Color.FromHtml("#162B22") : Color.FromHtml("#2E2615"),
                isFull ? Color.FromHtml("#3E8A5E") : ThemeHelper.GoldAccent,
                1, 6, 6));
        }

        if (_roleSummaryLabel is not null && _roleSummaryPill is not null)
        {
            var summary = $"前排護衛 {vanguards} · 強攻輸出 {strikers} · 靈動刺客 {assassins} · 策應輔助 {supports}";
            if (vanguards == 0 && count > 0) summary += "（⚠ 建議至少 1 護衛）";
            _roleSummaryLabel.Text = summary;
            _roleSummaryLabel.AddThemeColorOverride("font_color", hasWarning ? Color.FromHtml("#F6AD55") : Color.FromHtml("#DCE3EE"));
            _roleSummaryPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                hasWarning ? Color.FromHtml("#2F2316") : Color.FromHtml("#141B25"),
                hasWarning ? Color.FromHtml("#B87A35") : ThemeHelper.BorderSubtle,
                1, 6, 6));
        }

        if (_confirmBtn is not null)
        {
            _confirmBtn.Disabled = !isFull;
        }

        foreach (var disc in _draftPool)
        {
            var selected = _selectedDiscipleIds.Contains(disc.Id);
            var (roleShort, roleTextCol, roleBorderCol, roleBgCol) = GetRolePalette(disc.Loadout.Role);
            var cardBorder = selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle;
            var cardBg = selected
                ? Color.FromHtml("#222C3B")
                : new Color(0.09f, 0.12f, 0.16f, isFull ? 0.72f : 0.92f);

            var cardBtn = new Button
            {
                Flat = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 178),
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            var normalStyle = ThemeHelper.MakeBox(cardBg, cardBorder, selected ? 2 : 1, 8, 0);
            var hoverStyle = ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#2A3546") : Color.FromHtml("#1A222E"),
                selected ? ThemeHelper.GoldAccent : roleBorderCol,
                selected ? 2 : 1, 8, 0);
            cardBtn.AddThemeStyleboxOverride("normal", normalStyle);
            cardBtn.AddThemeStyleboxOverride("hover", hoverStyle);
            cardBtn.AddThemeStyleboxOverride("pressed", hoverStyle);
            cardBtn.AddThemeStyleboxOverride("focus", normalStyle);

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 11);
            margin.AddThemeConstantOverride("margin_right", 11);
            margin.AddThemeConstantOverride("margin_top", 9);
            margin.AddThemeConstantOverride("margin_bottom", 9);
            cardBtn.AddChild(margin);

            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 6);
            margin.AddChild(v);

            // Row 1: Name + Check + Role Pill
            var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            topRow.AddThemeConstantOverride("separation", 6);
            var nameLbl = new Label
            {
                Text = selected ? $"✓ {disc.Name}" : disc.Name,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 16);
            nameLbl.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            topRow.AddChild(nameLbl);

            var rolePill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            rolePill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(roleBgCol, roleBorderCol, 1, 4, 3));
            var roleLbl = new Label { Text = roleShort, MouseFilter = MouseFilterEnum.Ignore };
            roleLbl.AddThemeFontSizeOverride("font_size", 11);
            roleLbl.AddThemeColorOverride("font_color", roleTextCol);
            rolePill.AddChild(roleLbl);
            topRow.AddChild(rolePill);
            v.AddChild(topRow);

            // Row 2: Potential badge + Selected tag
            var subRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            subRow.AddThemeConstantOverride("separation", 6);
            var highPot = disc.Potential >= 1.20;
            var potPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            potPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                highPot ? Color.FromHtml("#2E2615") : Color.FromHtml("#151C26"),
                highPot ? Color.FromHtml("#A88438") : ThemeHelper.BorderSubtle,
                1, 4, 2));
            var potLbl = new Label { Text = $"資質 {disc.Potential:F2}", MouseFilter = MouseFilterEnum.Ignore };
            potLbl.AddThemeFontSizeOverride("font_size", 11);
            potLbl.AddThemeColorOverride("font_color", highPot ? Color.FromHtml("#F2CE7E") : ThemeHelper.TextMuted);
            potPill.AddChild(potLbl);
            subRow.AddChild(potPill);

            if (selected)
            {
                var pickedLbl = new Label { Text = "已入選", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
                pickedLbl.AddThemeFontSizeOverride("font_size", 11);
                pickedLbl.AddThemeColorOverride("font_color", Color.FromHtml("#7CE0A0"));
                subRow.AddChild(pickedLbl);
            }
            v.AddChild(subRow);

            // Row 3: Compact stats
            var statLbl = new Label
            {
                Text = $"血{disc.MaxHp} 攻{disc.Atk} 防{disc.Def} 速{disc.Speed} 韌{disc.MaxGuard}",
                MouseFilter = MouseFilterEnum.Ignore
            };
            statLbl.AddThemeFontSizeOverride("font_size", 11);
            statLbl.AddThemeColorOverride("font_color", Color.FromHtml("#CBD5E1"));
            v.AddChild(statLbl);

            // Row 4: 2 Trait pills with tooltip
            var traitsRow = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
            traitsRow.AddThemeConstantOverride("h_separation", 4);
            traitsRow.AddThemeConstantOverride("v_separation", 3);
            var tipParts = new List<string> { $"{disc.Name}（{disc.Title}）" };
            if (_progCatalog is not null)
            {
                foreach (var tid in disc.TraitIds)
                {
                    var tr = _progCatalog.Traits.FirstOrDefault(t => t.Id == tid);
                    if (tr is null) continue;
                    tipParts.Add($"【{tr.Name}】{tr.Description}");
                    var tp = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                    tp.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#17202B"), Color.FromHtml("#3A4A5E"), 1, 4, 2));
                    var tl = new Label { Text = tr.Name, MouseFilter = MouseFilterEnum.Ignore };
                    tl.AddThemeFontSizeOverride("font_size", 11);
                    tl.AddThemeColorOverride("font_color", Color.FromHtml("#A8C6E8"));
                    tp.AddChild(tl);
                    traitsRow.AddChild(tp);
                }
            }
            cardBtn.TooltipText = string.Join("\n", tipParts);
            v.AddChild(traitsRow);

            // Row 5: Basic starter skills trio
            var skillRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            skillRow.AddThemeConstantOverride("separation", 5);
            var tierPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            tierPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#1A2320"), Color.FromHtml("#3E7059"), 1, 3, 2));
            var tierLbl = new Label { Text = "入門", MouseFilter = MouseFilterEnum.Ignore };
            tierLbl.AddThemeFontSizeOverride("font_size", 10);
            tierLbl.AddThemeColorOverride("font_color", Color.FromHtml("#7CE0A0"));
            tierPill.AddChild(tierLbl);
            skillRow.AddChild(tierPill);

            var skillText = $"{ShortSkillName(disc.Loadout.ActiveSkillId)} / {ShortSkillName(disc.Loadout.InternalArtId)} / {ShortSkillName(disc.Loadout.PassiveRuleId)}";
            var skillLbl = new Label
            {
                Text = skillText,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            skillLbl.AddThemeFontSizeOverride("font_size", 11);
            skillLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            skillRow.AddChild(skillLbl);
            v.AddChild(skillRow);

            var did = disc.Id;
            cardBtn.Pressed += () =>
            {
                if (_selectedDiscipleIds.Contains(did))
                {
                    _selectedDiscipleIds.Remove(did);
                }
                else if (_selectedDiscipleIds.Count < CampaignEngine.StarterDraftPickCount)
                {
                    _selectedDiscipleIds.Add(did);
                }
                else
                {
                    PulseDiscipleCounter();
                    return;
                }
                RebuildDiscipleCards();
            };

            _discipleGrid.AddChild(cardBtn);
        }
    }

    private void PulseDiscipleCounter()
    {
        if (!IsInsideTree() || _discipleCounterPill is null) return;
        _counterPulseTween?.Kill();
        _discipleCounterPill.PivotOffset = _discipleCounterPill.Size * 0.5f;
        _counterPulseTween = CreateTween();
        _counterPulseTween.TweenProperty(_discipleCounterPill, "scale", new Vector2(1.12f, 1.12f), 0.08);
        _counterPulseTween.TweenProperty(_discipleCounterPill, "scale", Vector2.One, 0.12);
    }

    private static string ShortSkillName(string skillId) => skillId switch
    {
        "act_basic_sword" => "青嵐劍法",
        "act_basic_blade" => "基礎刀法",
        "act_basic_palm" => "基礎掌法",
        "act_basic_spear" => "基礎槍法",
        "int_basic_breath" => "吐納訣",
        "int_basic_body" => "煉體訣",
        "pas_basic_footwork" => "靈步",
        "pas_basic_focus" => "守勢",
        _ => skillId
    };
}
