using Godot;
using JiaHu.Core.Campaign;

namespace JiaHu.Client;

public partial class TitleAndCreationView : Control
{
    public event Action<string, string>? NewCampaignConfirmed;
    public event Action? ContinueRequested;
    public event Action? SandboxRequested;

    private NarrativeCatalog _narrativeCatalog = null!;
    private VBoxContainer _titleBox = null!;
    private VBoxContainer _creationBox = null!;
    private Button _continueBtn = null!;
    private LineEdit _sectNameInput = null!;
    private HBoxContainer _originCardsRow = null!;
    private string _selectedOriginId = "ori_orthodox";

    public override void _Ready()
    {
        AnchorsPreset = (int)LayoutPreset.FullRect;
        AnchorRight = 1;
        AnchorBottom = 1;
        BuildUi();
    }

    public void Initialize(NarrativeCatalog narrativeCatalog, bool hasSaveFile, string? saveSummary = null)
    {
        _narrativeCatalog = narrativeCatalog;
        _selectedOriginId = narrativeCatalog.Origins[0].Id;
        SetHasSaveFile(hasSaveFile, saveSummary);
        ShowTitle();
        RebuildOriginCards();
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

        // Ink-wash sky gradient blocks
        DrawRect(new Rect2(0, 0, w, h), Color.FromHtml("#0E1117"));
        DrawRect(new Rect2(0, 0, w, h * 0.45f), Color.FromHtml("#151A24"));

        // Distant pale moon glow
        DrawCircle(new Vector2(w * 0.78f, h * 0.24f), 110f, new Color(0.90f, 0.74f, 0.42f, 0.06f));
        DrawCircle(new Vector2(w * 0.78f, h * 0.24f), 64f, new Color(0.93f, 0.85f, 0.66f, 0.14f));
        DrawCircle(new Vector2(w * 0.78f, h * 0.24f), 42f, new Color(0.96f, 0.92f, 0.80f, 0.22f));

        // Layered procedural ink-wash mountain silhouettes
        DrawPolygon([
            new Vector2(0, h), new Vector2(0, h * 0.68f),
            new Vector2(w * 0.14f, h * 0.48f), new Vector2(w * 0.28f, h * 0.62f),
            new Vector2(w * 0.44f, h * 0.40f), new Vector2(w * 0.62f, h * 0.58f),
            new Vector2(w * 0.80f, h * 0.44f), new Vector2(w, h * 0.64f),
            new Vector2(w, h)
        ], [Color.FromHtml("#161C26")]);

        DrawPolygon([
            new Vector2(0, h), new Vector2(0, h * 0.76f),
            new Vector2(w * 0.18f, h * 0.62f), new Vector2(w * 0.36f, h * 0.74f),
            new Vector2(w * 0.56f, h * 0.56f), new Vector2(w * 0.74f, h * 0.72f),
            new Vector2(w * 0.90f, h * 0.60f), new Vector2(w, h * 0.75f),
            new Vector2(w, h)
        ], [Color.FromHtml("#10141C")]);

        // Subtle gold ornamental frame
        var frameColor = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.25f);
        DrawRect(new Rect2(26, 26, w - 52, h - 52), frameColor, filled: false, width: 2f);
        DrawRect(new Rect2(36, 36, w - 72, h - 72), new Color(frameColor.R, frameColor.G, frameColor.B, 0.12f), filled: false, width: 1f);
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

        // Title view
        _titleBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(460, 0) };
        _titleBox.AddThemeConstantOverride("separation", 18);
        center.AddChild(_titleBox);

        var titleLbl = new Label { Text = "江湖錄", HorizontalAlignment = HorizontalAlignment.Center };
        titleLbl.AddThemeFontSizeOverride("font_size", 76);
        titleLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        titleLbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        titleLbl.AddThemeConstantOverride("outline_size", 8);
        _titleBox.AddChild(titleLbl);

        var subtitleLbl = new Label { Text = "開宗立派 · 標籤武學 · 陣法演武", HorizontalAlignment = HorizontalAlignment.Center };
        subtitleLbl.AddThemeFontSizeOverride("font_size", 18);
        subtitleLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        _titleBox.AddChild(subtitleLbl);

        _titleBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14) });

        var newBtn = ThemeHelper.CreateAccentButton("開宗立派（新遊戲）", ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"), 20);
        newBtn.CustomMinimumSize = new Vector2(0, 54);
        newBtn.Pressed += ShowCreation;
        _titleBox.AddChild(newBtn);

        _continueBtn = ThemeHelper.CreateAccentButton("繼續江湖（讀取存檔）", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 18);
        _continueBtn.CustomMinimumSize = new Vector2(0, 48);
        _continueBtn.Pressed += () => ContinueRequested?.Invoke();
        _titleBox.AddChild(_continueBtn);

        var sandboxBtn = new Button { Text = "自由演武沙盒", CustomMinimumSize = new Vector2(0, 44) };
        sandboxBtn.AddThemeFontSizeOverride("font_size", 16);
        sandboxBtn.Pressed += () => SandboxRequested?.Invoke();
        _titleBox.AddChild(sandboxBtn);

        // Creation view
        _creationBox = new VBoxContainer { Visible = false, CustomMinimumSize = new Vector2(1020, 0) };
        _creationBox.AddThemeConstantOverride("separation", 18);
        center.AddChild(_creationBox);

        var createTitle = new Label { Text = "開宗立派 · 擇定淵源", HorizontalAlignment = HorizontalAlignment.Center };
        createTitle.AddThemeFontSizeOverride("font_size", 32);
        createTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        _creationBox.AddChild(createTitle);

        var nameRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        nameRow.AddThemeConstantOverride("separation", 12);
        _creationBox.AddChild(nameRow);
        var nameLbl = new Label { Text = "宗門名號：" };
        nameLbl.AddThemeFontSizeOverride("font_size", 18);
        nameRow.AddChild(nameLbl);
        _sectNameInput = new LineEdit { Text = "青嵐劍派", CustomMinimumSize = new Vector2(300, 42) };
        _sectNameInput.AddThemeFontSizeOverride("font_size", 18);
        nameRow.AddChild(_sectNameInput);

        _originCardsRow = new HBoxContainer();
        _originCardsRow.AddThemeConstantOverride("separation", 16);
        _creationBox.AddChild(_originCardsRow);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 16);
        _creationBox.AddChild(btnRow);

        var backBtn = new Button { Text = "返回標題", CustomMinimumSize = new Vector2(160, 48) };
        backBtn.Pressed += ShowTitle;
        btnRow.AddChild(backBtn);

        var confirmBtn = ThemeHelper.CreateAccentButton("踏入江湖！", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 20);
        confirmBtn.CustomMinimumSize = new Vector2(220, 48);
        confirmBtn.Pressed += () => NewCampaignConfirmed?.Invoke(_sectNameInput.Text, _selectedOriginId);
        btnRow.AddChild(confirmBtn);
    }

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
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(300, 210) };
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#2B3445") : ThemeHelper.PanelBg,
                selected ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                selected ? 3 : 1, 10, 16));

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 10);
            card.AddChild(v);

            var title = new Label { Text = origin.Name };
            title.AddThemeFontSizeOverride("font_size", 22);
            title.AddThemeColorOverride("font_color", selected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
            v.AddChild(title);

            var tag = new Label { Text = origin.Tagline };
            tag.AddThemeFontSizeOverride("font_size", 14);
            tag.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
            v.AddChild(tag);

            var desc = new Label { Text = origin.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = SizeFlags.ExpandFill };
            desc.AddThemeFontSizeOverride("font_size", 14);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            var pickBtn = new Button { Text = selected ? "✓ 已選擇" : "選擇此出身" };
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
}
