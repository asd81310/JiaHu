using Godot;
using JiaHu.Core.Campaign;

namespace JiaHu.Client;

public partial class TitleAndCreationView : Control
{
    public event Action<string, string, IReadOnlyList<string>>? NewCampaignConfirmed;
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
    private VBoxContainer _titleBox = null!;
    private VBoxContainer _creationBox = null!;
    private Button _continueBtn = null!;
    private LineEdit _sectNameInput = null!;
    private HBoxContainer _originCardsRow = null!;
    private GridContainer _talentGrid = null!;
    private Label _talentCounterLabel = null!;
    private Button _confirmBtn = null!;
    private string _selectedOriginId = "ori_orthodox";
    private readonly List<string> _selectedTalentIds = [];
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
        AnchorsPreset = (int)LayoutPreset.FullRect;
        AnchorRight = 1;
        AnchorBottom = 1;
        BuildUi();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _animTime += (float)delta;
        QueueRedraw();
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
        RebuildOriginCards();
        RebuildTalentCards();
        QueueRedraw();
    }

    public void SetHasSaveFile(bool hasSave, string? saveSummary = null)
    {
        if (_continueBtn is null) return;
        _continueBtn.Disabled = !hasSave;
        _continueBtn.Text = hasSave && !string.IsNullOrEmpty(saveSummary)
            ? $"繼續江湖（{saveSummary}）"
            : "繼續江湖（讀取存檔）";
    }

    public void ShowCreation()
    {
        _titleBox.Visible = false;
        _creationBox.Visible = true;
        RebuildOriginCards();
        RebuildTalentCards();
    }

    public void ShowTitle()
    {
        _titleBox.Visible = true;
        _creationBox.Visible = false;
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

        // Faint twilight atmospheric wash near the mountain horizon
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

        // Soft 16-step radial halo with smooth quadratic falloff
        const int haloRings = 16;
        for (var i = haloRings; i >= 1; i--)
        {
            var t = i / (float)haloRings;
            var radius = (46f + t * 140f) * breathe;
            var alpha = (1f - t) * (1f - t) * 0.032f;
            DrawCircle(center, radius, new Color(haloColor.R, haloColor.G, haloColor.B, alpha));
        }

        // Crisp pale ivory moon disk with subtle warm inner tint
        DrawCircle(center, 41f, new Color(0.95f, 0.90f, 0.76f, 0.92f));
        DrawCircle(center + new Vector2(-3f, -2f), 36f, new Color(0.98f, 0.95f, 0.86f, 0.55f));
        DrawCircle(center + new Vector2(9f, 7f), 14f, new Color(0.85f, 0.79f, 0.66f, 0.14f));
        DrawCircle(center + new Vector2(-10f, 10f), 9f, new Color(0.84f, 0.78f, 0.66f, 0.12f));

        // Faint drifting cloud wisps crossing lower edge of moon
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
        // Layer 1: Distant cool blue-grey peaks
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

        // Mist ribbon separating far and mid peaks
        DrawMistRibbon(w, h * 0.60f, h * 0.11f, 0.10f, 0.4f);

        // Layer 2: Mid-range ink peaks with lighter ridge highlight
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

        // Mist ribbon separating mid and foreground peaks
        DrawMistRibbon(w, h * 0.73f, h * 0.09f, 0.07f, 2.2f);

        // Layer 3: Darker foreground ink peaks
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

        // Traditional L-shaped double-line corner brackets at all 4 corners
        DrawCornerBracket(new Vector2(pad, pad), 1f, 1f, bright);
        DrawCornerBracket(new Vector2(w - pad, pad), -1f, 1f, bright);
        DrawCornerBracket(new Vector2(pad, h - pad), 1f, -1f, bright);
        DrawCornerBracket(new Vector2(w - pad, h - pad), -1f, -1f, bright);

        // Procedural vermilion seal stamp (朱印) at bottom-right inside frame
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

        // Outer L
        DrawLine(corner, corner + new Vector2(dx * outerLen, 0), color, 2.5f);
        DrawLine(corner, corner + new Vector2(0, dy * outerLen), color, 2.5f);

        // Inner L
        var innerStart = corner + new Vector2(dx * innerOffset, dy * innerOffset);
        DrawLine(innerStart, innerStart + new Vector2(dx * innerLen, 0), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);
        DrawLine(innerStart, innerStart + new Vector2(0, dy * innerLen), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);

        // Small decorative square dot in corner pocket
        DrawRect(new Rect2(corner + new Vector2(dx * 5f - 2f, dy * 5f - 2f), new Vector2(4f, 4f)), color, filled: true);
    }

    private void BuildUi()
    {
        var center = new CenterContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        AddChild(center);

        // Title view with subtle translucent ink backdrop plate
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

        var newBtn = ThemeHelper.CreateAccentButton("開宗立派（新遊戲）", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 20);
        newBtn.CustomMinimumSize = new Vector2(0, 54);
        newBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        newBtn.Pressed += ShowCreation;
        _titleBox.AddChild(newBtn);

        _continueBtn = ThemeHelper.CreateAccentButton("繼續江湖（讀取存檔）", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 18);
        _continueBtn.CustomMinimumSize = new Vector2(0, 48);
        _continueBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _continueBtn.Pressed += () => ContinueRequested?.Invoke();
        _titleBox.AddChild(_continueBtn);

        var sandboxBtn = new Button { Text = "自由演武沙盒", CustomMinimumSize = new Vector2(0, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        sandboxBtn.AddThemeFontSizeOverride("font_size", 16);
        sandboxBtn.Pressed += () => SandboxRequested?.Invoke();
        _titleBox.AddChild(sandboxBtn);

        // Bind visibility toggle to plate
        _titleBox.VisibilityChanged += () => titlePlate.Visible = _titleBox.Visible;

        // Creation view
        _creationBox = new VBoxContainer { Visible = false, CustomMinimumSize = new Vector2(1080, 0) };
        _creationBox.AddThemeConstantOverride("separation", 10);
        center.AddChild(_creationBox);

        _creationBox.AddChild(CreateDividedHeading("開宗立派 · 擇定淵源與天賦", 28, ThemeHelper.GoldAccent, 0.36f, outline: true));

        var nameRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        nameRow.AddThemeConstantOverride("separation", 12);
        _creationBox.AddChild(nameRow);
        var nameLbl = new Label { Text = "宗門名號：" };
        nameLbl.AddThemeFontSizeOverride("font_size", 16);
        nameRow.AddChild(nameLbl);
        _sectNameInput = new LineEdit { Text = "青嵐劍派", CustomMinimumSize = new Vector2(280, 36) };
        _sectNameInput.AddThemeFontSizeOverride("font_size", 16);
        nameRow.AddChild(_sectNameInput);

        _originCardsRow = new HBoxContainer();
        _originCardsRow.AddThemeConstantOverride("separation", 14);
        _creationBox.AddChild(_originCardsRow);

        // Talent section header + live counter pill
        var talentHeaderRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        talentHeaderRow.AddThemeConstantOverride("separation", 12);
        var talentLineCol = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.30f);
        talentHeaderRow.AddChild(new ColorRect { Color = talentLineCol, CustomMinimumSize = new Vector2(42, 1), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        var talentTitleLbl = new Label { Text = "開山天賦 · 擇定兩項" };
        talentTitleLbl.AddThemeFontSizeOverride("font_size", 18);
        talentTitleLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        talentHeaderRow.AddChild(talentTitleLbl);

        var counterPill = new PanelContainer();
        counterPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2E2615"), ThemeHelper.GoldAccent, 1, 6, 4));
        _talentCounterLabel = new Label { Text = $"已選 0/{CampaignEngine.MaxSelectedTalents}" };
        _talentCounterLabel.AddThemeFontSizeOverride("font_size", 13);
        _talentCounterLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        counterPill.AddChild(_talentCounterLabel);
        talentHeaderRow.AddChild(counterPill);
        talentHeaderRow.AddChild(new ColorRect { Color = talentLineCol, CustomMinimumSize = new Vector2(42, 1), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        _creationBox.AddChild(talentHeaderRow);

        _talentGrid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _talentGrid.AddThemeConstantOverride("h_separation", 10);
        _talentGrid.AddThemeConstantOverride("v_separation", 8);
        _creationBox.AddChild(_talentGrid);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 16);
        _creationBox.AddChild(btnRow);

        var backBtn = new Button { Text = "返回標題", CustomMinimumSize = new Vector2(150, 42), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.Pressed += ShowTitle;
        btnRow.AddChild(backBtn);

        _confirmBtn = ThemeHelper.CreateAccentButton("踏入江湖！", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 18);
        _confirmBtn.CustomMinimumSize = new Vector2(210, 42);
        _confirmBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _confirmBtn.Pressed += () => NewCampaignConfirmed?.Invoke(_sectNameInput.Text, _selectedOriginId, [.. _selectedTalentIds]);
        btnRow.AddChild(_confirmBtn);

        // Subtle footer version/theme label anchored near bottom center
        var footer = new Label
        {
            Text = "水墨宗門 × 陣法演武",
            HorizontalAlignment = HorizontalAlignment.Center,
            AnchorsPreset = (int)LayoutPreset.BottomWide,
            AnchorTop = 1,
            AnchorBottom = 1,
            AnchorRight = 1,
            OffsetTop = -62,
            OffsetBottom = -36
        };
        footer.AddThemeFontSizeOverride("font_size", 13);
        footer.AddThemeColorOverride("font_color", new Color(ThemeHelper.TextMuted.R, ThemeHelper.TextMuted.G, ThemeHelper.TextMuted.B, 0.72f));
        AddChild(footer);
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

            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(332, 198) };
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#242D3C") : new Color(0.10f, 0.13f, 0.17f, 0.92f),
                selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                selected ? 2 : 1, 10, 0));

            var outerV = new VBoxContainer();
            outerV.AddThemeConstantOverride("separation", 0);
            card.AddChild(outerV);

            // Subtle origin-themed top accent bar (inset cleanly inside rounded card border)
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

            var bodyMargin = new MarginContainer();
            bodyMargin.SizeFlagsVertical = SizeFlags.ExpandFill;
            bodyMargin.AddThemeConstantOverride("margin_left", 14);
            bodyMargin.AddThemeConstantOverride("margin_right", 14);
            bodyMargin.AddThemeConstantOverride("margin_top", 9);
            bodyMargin.AddThemeConstantOverride("margin_bottom", 9);
            outerV.AddChild(bodyMargin);

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 5);
            bodyMargin.AddChild(v);

            var headerRow = new HBoxContainer();
            var title = new Label { Text = origin.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            title.AddThemeFontSizeOverride("font_size", 19);
            title.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            headerRow.AddChild(title);

            var tag = new Label { Text = origin.Tagline };
            tag.AddThemeFontSizeOverride("font_size", 12);
            tag.AddThemeColorOverride("font_color", accent);
            headerRow.AddChild(tag);
            v.AddChild(headerRow);

            // Data-driven color-coded bonus pills
            var pillsFlow = new HFlowContainer();
            pillsFlow.AddThemeConstantOverride("h_separation", 5);
            pillsFlow.AddThemeConstantOverride("v_separation", 4);
            foreach (var badge in CampaignEngine.GetOriginBonusBadges(origin))
            {
                var (textCol, borderCol, bgCol) = GetBadgePalette(badge.Tone);
                var pill = new PanelContainer();
                pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bgCol, borderCol, 1, 4, 3));
                var pillLbl = new Label { Text = badge.Label };
                pillLbl.AddThemeFontSizeOverride("font_size", 11);
                pillLbl.AddThemeColorOverride("font_color", textCol);
                pill.AddChild(pillLbl);
                pillsFlow.AddChild(pill);
            }
            v.AddChild(pillsFlow);

            var desc = new Label { Text = origin.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = SizeFlags.ExpandFill };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            Button pickBtn;
            if (selected)
            {
                pickBtn = ThemeHelper.CreateAccentButton("✓ 已選擇", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 13);
                pickBtn.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
            }
            else
            {
                pickBtn = new Button { Text = "選擇此出身" };
                pickBtn.AddThemeFontSizeOverride("font_size", 13);
            }
            pickBtn.CustomMinimumSize = new Vector2(0, 30);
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
        if (_confirmBtn is not null)
        {
            _confirmBtn.Disabled = count != CampaignEngine.MaxSelectedTalents;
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
                CustomMinimumSize = new Vector2(0, 82),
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
            v.AddThemeConstantOverride("separation", 4);
            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            margin.AddThemeConstantOverride("margin_top", 7);
            margin.AddThemeConstantOverride("margin_bottom", 7);
            margin.AddChild(v);
            cardBtn.AddChild(margin);

            var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            topRow.AddThemeConstantOverride("separation", 6);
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
            nameLbl.AddThemeFontSizeOverride("font_size", 15);
            nameLbl.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            topRow.AddChild(nameLbl);
            v.AddChild(topRow);

            var effectPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            effectPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#332A17") : Color.FromHtml("#18202B"),
                selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                1, 4, 3));
            var effectLbl = new Label { Text = talent.EffectSummary, MouseFilter = MouseFilterEnum.Ignore };
            effectLbl.AddThemeFontSizeOverride("font_size", 12);
            effectLbl.AddThemeColorOverride("font_color", selected ? Color.FromHtml("#F5D88A") : textCol);
            effectPill.AddChild(effectLbl);
            v.AddChild(effectPill);

            var taglineLbl = new Label
            {
                Text = talent.Tagline,
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true
            };
            taglineLbl.AddThemeFontSizeOverride("font_size", 11);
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
}
