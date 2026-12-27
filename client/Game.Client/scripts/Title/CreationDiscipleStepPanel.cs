using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class CreationDiscipleStepPanel : VBoxContainer
{
    public event Action? BackRequested;
    public event Action<IReadOnlyList<DiscipleState>?>? Confirmed;

    private CampaignEngine? _campaignEngine;
    private ProgressionCatalog? _progCatalog;

    private PanelContainer _discipleCounterPill = null!;
    private Label _discipleCounterLabel = null!;
    private PanelContainer _roleSummaryPill = null!;
    private Label _roleSummaryLabel = null!;
    private GridContainer _discipleGrid = null!;
    private Button _confirmBtn = null!;

    private int _draftSeed = 20261226;
    private List<DiscipleState> _draftPool = [];
    private readonly HashSet<string> _selectedDiscipleIds = new(StringComparer.Ordinal);
    private Tween? _counterPulseTween;

    public void Initialize()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 10);

        var headerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        headerRow.AddThemeConstantOverride("separation", 12);
        AddChild(headerRow);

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

        headerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var rerollBtn = ThemeHelper.CreateAccentButton("重尋英才 (刷新候選)", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        rerollBtn.CustomMinimumSize = new Vector2(190, 36);
        rerollBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        rerollBtn.Pressed += () => ResetAndGeneratePool(_draftSeed + 7919);
        headerRow.AddChild(rerollBtn);

        _discipleGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _discipleGrid.AddThemeConstantOverride("h_separation", 10);
        _discipleGrid.AddThemeConstantOverride("v_separation", 10);
        AddChild(_discipleGrid);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        AddChild(footer);

        var backBtn = new Button { Text = "← 上一步：開派天賦", CustomMinimumSize = new Vector2(200, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        backBtn.AddThemeFontSizeOverride("font_size", 15);
        backBtn.Pressed += () => BackRequested?.Invoke();
        footer.AddChild(backBtn);

        _confirmBtn = ThemeHelper.CreateAccentButton("踏入江湖！", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 18);
        _confirmBtn.CustomMinimumSize = new Vector2(220, 44);
        _confirmBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
        _confirmBtn.Pressed += () =>
        {
            var picked = _draftPool.Where(d => _selectedDiscipleIds.Contains(d.Id)).ToList();
            Confirmed?.Invoke(picked.Count > 0 ? picked : null);
        };
        footer.AddChild(_confirmBtn);
    }

    public void SetEngine(CampaignEngine engine, ProgressionCatalog progCatalog, bool resetPool = false)
    {
        _campaignEngine = engine;
        _progCatalog = progCatalog;
        if (resetPool || _draftPool.Count == 0)
        {
            ResetAndGeneratePool(resetPool ? 20261226 : _draftSeed);
        }
    }

    public void EnsurePoolReady()
    {
        if (_draftPool.Count == 0 && _campaignEngine is not null)
        {
            ResetAndGeneratePool(_draftSeed);
        }
        else
        {
            RebuildCards();
        }
    }

    public void ResetAndGeneratePool(int seed)
    {
        if (_campaignEngine is null) return;
        _draftSeed = seed;
        _draftPool = _campaignEngine.GenerateStarterDisciplePool(seed, CampaignEngine.StarterDraftPoolSize).ToList();
        _selectedDiscipleIds.Clear();
        foreach (var d in _draftPool.Take(CampaignEngine.StarterDraftPickCount))
        {
            _selectedDiscipleIds.Add(d.Id);
        }
        RebuildCards();
    }

    public void FocusPrimaryAction() => CreationThemePalettes.GrabFocusDeferred(_confirmBtn);

    public void RebuildCards()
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

        _discipleCounterLabel.Text = $"已選 {count}/{CampaignEngine.StarterDraftPickCount}";
        _discipleCounterLabel.AddThemeColorOverride("font_color", isFull ? Color.FromHtml("#7CE0A0") : Color.FromHtml("#F6AD55"));
        _discipleCounterPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            isFull ? Color.FromHtml("#162B22") : Color.FromHtml("#2E2615"),
            isFull ? Color.FromHtml("#3E8A5E") : ThemeHelper.GoldAccent,
            1, 6, 6));

        var summary = $"前排護衛 {vanguards} · 強攻輸出 {strikers} · 靈動刺客 {assassins} · 策應輔助 {supports}";
        if (vanguards == 0 && count > 0) summary += "（⚠ 建議至少 1 護衛）";
        _roleSummaryLabel.Text = summary;
        _roleSummaryLabel.AddThemeColorOverride("font_color", hasWarning ? Color.FromHtml("#F6AD55") : Color.FromHtml("#DCE3EE"));
        _roleSummaryPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            hasWarning ? Color.FromHtml("#2F2316") : Color.FromHtml("#141B25"),
            hasWarning ? Color.FromHtml("#B87A35") : ThemeHelper.BorderSubtle,
            1, 6, 6));

        _confirmBtn.Disabled = !isFull;

        foreach (var disc in _draftPool)
        {
            _discipleGrid.AddChild(BuildDiscipleCard(disc, isFull));
        }
    }

    private Button BuildDiscipleCard(DiscipleState disc, bool isFull)
    {
        var selected = _selectedDiscipleIds.Contains(disc.Id);
        var (roleShort, roleTextCol, roleBorderCol, roleBgCol) = CreationThemePalettes.GetRolePalette(disc.Loadout.Role);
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
        ThemeHelper.ApplyFullRect(margin);
        margin.AddThemeConstantOverride("margin_left", 11);
        margin.AddThemeConstantOverride("margin_right", 11);
        margin.AddThemeConstantOverride("margin_top", 9);
        margin.AddThemeConstantOverride("margin_bottom", 9);
        cardBtn.AddChild(margin);

        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 6);
        margin.AddChild(v);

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

        var statLbl = new Label
        {
            Text = $"血{disc.MaxHp} 攻{disc.Atk} 防{disc.Def} 速{disc.Speed} 韌{disc.MaxGuard}",
            MouseFilter = MouseFilterEnum.Ignore
        };
        statLbl.AddThemeFontSizeOverride("font_size", 11);
        statLbl.AddThemeColorOverride("font_color", Color.FromHtml("#CBD5E1"));
        v.AddChild(statLbl);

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

        var skillRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        skillRow.AddThemeConstantOverride("separation", 5);
        var tierPill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        tierPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#1A2320"), Color.FromHtml("#3E7059"), 1, 3, 2));
        var tierLbl = new Label { Text = "入門", MouseFilter = MouseFilterEnum.Ignore };
        tierLbl.AddThemeFontSizeOverride("font_size", 10);
        tierLbl.AddThemeColorOverride("font_color", Color.FromHtml("#7CE0A0"));
        tierPill.AddChild(tierLbl);
        skillRow.AddChild(tierPill);

        var skillText = $"{ResolveSkillName(disc.Loadout.ActiveSkillId)} / {ResolveSkillName(disc.Loadout.InternalArtId)} / {ResolveSkillName(disc.Loadout.PassiveRuleId)}";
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
            if (_selectedDiscipleIds.Contains(did)) _selectedDiscipleIds.Remove(did);
            else if (_selectedDiscipleIds.Count < CampaignEngine.StarterDraftPickCount) _selectedDiscipleIds.Add(did);
            else
            {
                PulseDiscipleCounter();
                return;
            }
            RebuildCards();
        };

        return cardBtn;
    }

    private string ResolveSkillName(string skillId) =>
        _campaignEngine?.GetSkillDisplayName(skillId) ?? skillId;

    private void PulseDiscipleCounter()
    {
        if (!IsInsideTree() || _discipleCounterPill is null) return;
        _counterPulseTween?.Kill();
        _discipleCounterPill.PivotOffset = _discipleCounterPill.Size * 0.5f;
        _counterPulseTween = CreateTween();
        _counterPulseTween.TweenProperty(_discipleCounterPill, "scale", new Vector2(1.12f, 1.12f), 0.08);
        _counterPulseTween.TweenProperty(_discipleCounterPill, "scale", Vector2.One, 0.12);
    }

    public override void _ExitTree()
    {
        if (_counterPulseTween is not null && _counterPulseTween.IsValid()) _counterPulseTween.Kill();
    }
}
