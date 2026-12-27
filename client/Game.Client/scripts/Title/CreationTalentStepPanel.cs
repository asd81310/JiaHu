using Godot;
using JiaHu.Core.Campaign;

namespace JiaHu.Client;

public partial class CreationTalentStepPanel : VBoxContainer
{
    public event Action? BackRequested;
    public event Action? NextStepRequested;

    private NarrativeCatalog? _narrativeCatalog;
    private Label _originReminderLabel = null!;
    private GridContainer _talentGrid = null!;
    private Label _talentCounterLabel = null!;
    private Button _nextToDiscipleBtn = null!;
    private readonly List<string> _selectedTalentIds = [];

    public IReadOnlyList<string> SelectedTalentIds => _selectedTalentIds;

    public void Initialize()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 12);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 14);
        AddChild(headerRow);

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
        AddChild(_talentGrid);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        AddChild(footer);

        var backBtn = new Button { Text = "← 上一步：宗門淵源", CustomMinimumSize = new Vector2(200, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += () => BackRequested?.Invoke();
        footer.AddChild(backBtn);

        _nextToDiscipleBtn = ThemeHelper.CreateAccentButton("下一步：挑選弟子 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 17);
        _nextToDiscipleBtn.CustomMinimumSize = new Vector2(230, 44);
        _nextToDiscipleBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _nextToDiscipleBtn.Pressed += () => NextStepRequested?.Invoke();
        footer.AddChild(_nextToDiscipleBtn);
    }

    public void BindCatalog(NarrativeCatalog catalog)
    {
        _narrativeCatalog = catalog;
        _selectedTalentIds.Clear();
        foreach (var t in catalog.Talents.Take(CampaignEngine.MaxSelectedTalents))
        {
            _selectedTalentIds.Add(t.Id);
        }
        RebuildCards();
    }

    public void UpdateOriginReminder(string sectName, SectOriginDef? origin)
    {
        if (origin is null || _originReminderLabel is null) return;
        var name = string.IsNullOrWhiteSpace(sectName) ? "未命名" : sectName.Trim();
        _originReminderLabel.Text = $"宗門：{name} · 淵源：{origin.Name}（{origin.Tagline}）";
    }

    public void FocusPrimaryAction() => CreationThemePalettes.GrabFocusDeferred(_nextToDiscipleBtn);

    public void RebuildCards()
    {
        if (_narrativeCatalog is null || _talentGrid is null) return;
        foreach (var child in _talentGrid.GetChildren())
        {
            _talentGrid.RemoveChild(child);
            child.QueueFree();
        }

        var count = _selectedTalentIds.Count;
        var isFull = count >= CampaignEngine.MaxSelectedTalents;
        _talentCounterLabel.Text = $"已選 {count}/{CampaignEngine.MaxSelectedTalents}";
        _talentCounterLabel.AddThemeColorOverride("font_color", isFull ? Color.FromHtml("#7CE0A0") : ThemeHelper.GoldAccent);
        _nextToDiscipleBtn.Disabled = count != CampaignEngine.MaxSelectedTalents;

        foreach (var talent in _narrativeCatalog.Talents)
        {
            var selected = _selectedTalentIds.Contains(talent.Id);
            var (textCol, borderCol, bgCol) = CreationThemePalettes.GetBadgePalette(talent.Tone);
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

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            ThemeHelper.ApplyFullRect(margin);
            margin.AddThemeConstantOverride("margin_left", 12);
            margin.AddThemeConstantOverride("margin_right", 12);
            margin.AddThemeConstantOverride("margin_top", 10);
            margin.AddThemeConstantOverride("margin_bottom", 10);
            cardBtn.AddChild(margin);

            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 6);
            margin.AddChild(v);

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
                if (_selectedTalentIds.Contains(tid)) _selectedTalentIds.Remove(tid);
                else if (_selectedTalentIds.Count < CampaignEngine.MaxSelectedTalents) _selectedTalentIds.Add(tid);
                else return;
                RebuildCards();
            };

            _talentGrid.AddChild(cardBtn);
        }
    }
}
