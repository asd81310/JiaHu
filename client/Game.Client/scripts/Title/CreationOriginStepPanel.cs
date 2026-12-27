using Godot;
using JiaHu.Core.Campaign;

namespace JiaHu.Client;

public partial class CreationOriginStepPanel : VBoxContainer
{
    public event Action? BackToTitleRequested;
    public event Action? NextStepRequested;

    private NarrativeCatalog? _narrativeCatalog;
    private LineEdit _sectNameInput = null!;
    private HBoxContainer _originCardsRow = null!;
    private Button _nextToTalentBtn = null!;
    private string _selectedOriginId = "";

    public string SectName => _sectNameInput?.Text ?? "青嵐劍派";
    public string SelectedOriginId => _selectedOriginId;

    public void Initialize()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 14);

        var nameRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        nameRow.AddThemeConstantOverride("separation", 12);
        AddChild(nameRow);
        var nameLbl = new Label { Text = "宗門名號：" };
        nameLbl.AddThemeFontSizeOverride("font_size", 17);
        nameRow.AddChild(nameLbl);
        _sectNameInput = new LineEdit { Text = "青嵐劍派", CustomMinimumSize = new Vector2(300, 40) };
        _sectNameInput.AddThemeFontSizeOverride("font_size", 17);
        nameRow.AddChild(_sectNameInput);

        _originCardsRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _originCardsRow.AddThemeConstantOverride("separation", 16);
        AddChild(_originCardsRow);

        var hintLbl = new Label
        {
            Text = "擇定宗門淵源將影響開局資源、藏經閣起點與正邪門派關係；下一步將挑選兩項開派天賦。",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        hintLbl.AddThemeFontSizeOverride("font_size", 13);
        hintLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(hintLbl);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        AddChild(footer);

        var backBtn = new Button { Text = "返回標題", CustomMinimumSize = new Vector2(150, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += () => BackToTitleRequested?.Invoke();
        footer.AddChild(backBtn);

        _nextToTalentBtn = ThemeHelper.CreateAccentButton("下一步：開派天賦 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 17);
        _nextToTalentBtn.CustomMinimumSize = new Vector2(230, 44);
        _nextToTalentBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _nextToTalentBtn.Pressed += () => NextStepRequested?.Invoke();
        footer.AddChild(_nextToTalentBtn);
    }

    public void BindCatalog(NarrativeCatalog catalog)
    {
        _narrativeCatalog = catalog;
        _selectedOriginId = catalog.Origins.Count > 0 ? catalog.Origins[0].Id : "";
        RebuildCards();
    }

    public void FocusPrimaryAction() => CreationThemePalettes.GrabFocusDeferred(_nextToTalentBtn);

    public void RebuildCards()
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
            var accent = CreationThemePalettes.GetOriginAccentColor(origin);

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
                var (textCol, borderCol, bgCol) = CreationThemePalettes.GetBadgePalette(badge.Tone);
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
                RebuildCards();
            };
            v.AddChild(pickBtn);

            _originCardsRow.AddChild(card);
        }
    }
}
