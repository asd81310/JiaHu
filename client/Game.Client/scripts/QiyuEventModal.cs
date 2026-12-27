using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class QiyuEventModal : ColorRect
{
    public event Action<CampaignActionResult>? ChoiceResolved;

    private Label _titleLabel = null!;
    private Label _regionLabel = null!;
    private Label _descLabel = null!;
    private VBoxContainer _choicesBox = null!;

    private CampaignEngine? _engine;
    private NarrativeCatalog? _narrativeCatalog;
    private GameState? _state;
    private string? _eventId;

    public override void _Ready()
    {
        Color = new Color(0.03f, 0.04f, 0.06f, 0.80f);
        ThemeHelper.ApplyFullRect(this);
        Visible = false;
        ZIndex = 60;

        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        var vpW = GetViewportRect().Size.X;
        var cardW = vpW > 0 ? Math.Min(760f, Math.Max(520f, vpW - 64f)) : 760f;
        var card = new PanelContainer { CustomMinimumSize = new Vector2(cardW, 0) };
        card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 12, 24));
        center.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 14);
        card.AddChild(root);

        var tag = new Label { Text = "◆ 江湖奇遇 ◆", HorizontalAlignment = HorizontalAlignment.Center };
        tag.AddThemeFontSizeOverride("font_size", 14);
        tag.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        root.AddChild(tag);

        _titleLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _titleLabel.AddThemeFontSizeOverride("font_size", 26);
        _titleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        root.AddChild(_titleLabel);

        _regionLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _regionLabel.AddThemeFontSizeOverride("font_size", 13);
        _regionLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_regionLabel);

        var descBox = new PanelContainer();
        descBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 14));
        root.AddChild(descBox);

        _descLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _descLabel.AddThemeFontSizeOverride("font_size", 16);
        descBox.AddChild(_descLabel);

        _choicesBox = new VBoxContainer();
        _choicesBox.AddThemeConstantOverride("separation", 8);
        root.AddChild(_choicesBox);
    }

    public void ShowEvent(CampaignEngine engine, NarrativeCatalog narrativeCatalog, GameState state, QiyuEventDef ev)
    {
        _engine = engine;
        _narrativeCatalog = narrativeCatalog;
        _state = state;
        _eventId = ev.Id;

        _titleLabel.Text = ev.Title;
        _regionLabel.Text = $"發生地點：{ev.Region}";
        _descLabel.Text = ev.Description;

        foreach (var child in _choicesBox.GetChildren())
        {
            _choicesBox.RemoveChild(child);
            child.QueueFree();
        }

        Button? firstEnabled = null;
        for (var i = 0; i < ev.Choices.Count; i++)
        {
            var choice = ev.Choices[i];
            var canPick = engine.CanSelectQiyuChoice(state, choice, out var failReason);
            var hintText = BuildChoiceHintTag(choice, state);
            var traitAttr = "";
            if (canPick && !string.IsNullOrEmpty(choice.Requirement.RequiredTraitId))
            {
                var matcher = state.Disciples.FirstOrDefault(d =>
                    d.InjuryStatus != InjuryStatus.Dead && d.TraitIds.Contains(choice.Requirement.RequiredTraitId));
                if (matcher is not null)
                    traitAttr = $"可由【{matcher.Name}】出面";
            }
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(traitAttr)) parts.Add(traitAttr);
            if (!string.IsNullOrEmpty(hintText)) parts.Add(hintText);
            var displayLabel = parts.Count == 0 ? choice.Label : $"{choice.Label}  [{string.Join(" · ", parts)}]";
            var btn = new Button
            {
                Text = canPick ? displayLabel : $"{displayLabel}（{failReason}）",
                Disabled = !canPick,
                TooltipText = canPick ? traitAttr : (failReason ?? ""),
                CustomMinimumSize = new Vector2(0, 44),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            btn.AddThemeFontSizeOverride("font_size", 15);
            if (!string.IsNullOrEmpty(choice.Requirement.RequiredTraitId) && canPick)
            {
                btn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#1D383A"), ThemeHelper.GoldAccent, 2, 6, 8));
            }
            var idx = i;
            btn.Pressed += () =>
            {
                if (_engine is null || _narrativeCatalog is null || _state is null || _eventId is null) return;
                var res = _engine.ResolveQiyuChoice(_state, _narrativeCatalog, _eventId, idx);
                ShowOutcome(choice.Outcome, res);
            };
            _choicesBox.AddChild(btn);
            if (canPick && firstEnabled is null) firstEnabled = btn;
        }

        Visible = true;
        if (firstEnabled is not null)
        {
            var target = firstEnabled;
            Callable.From(() =>
            {
                if (IsInstanceValid(target) && target.IsInsideTree() && target.Visible && !target.Disabled)
                    target.GrabFocus();
            }).CallDeferred();
        }
    }

    public void ShowOutcome(QiyuChoiceOutcomeDef o, CampaignActionResult res)
    {
        _descLabel.Text = res.Message;

        foreach (var child in _choicesBox.GetChildren())
        {
            _choicesBox.RemoveChild(child);
            child.QueueFree();
        }

        var chips = new List<(string Text, Color Color)>();
        void AddDelta(string label, int val)
        {
            if (val == 0) return;
            chips.Add(($"{label} {(val > 0 ? $"+{val}" : val.ToString())}", val > 0 ? Color.FromHtml("#68D391") : ThemeHelper.BleedRed));
        }

        AddDelta("銀兩", o.SilverDelta);
        AddDelta("礦材", o.OreDelta);
        AddDelta("藥材", o.HerbDelta);
        AddDelta("殘卷", o.ManualScrollDelta);
        AddDelta("破境丹", o.PillDelta);
        AddDelta("聲望", o.ReputationDelta);
        AddDelta("全體修為", o.AllRealmExpDelta);
        if (o.RelationDelta != 0)
        {
            var facName = !string.IsNullOrEmpty(o.TargetFactionId)
                ? _state?.World.Factions.FirstOrDefault(f => f.Id == o.TargetFactionId)?.Name ?? "外交關係"
                : "外交關係";
            AddDelta(facName, o.RelationDelta);
        }
        if (o.HealAllDecades > 0) chips.Add(($"全員療傷 -{o.HealAllDecades}旬", ThemeHelper.QiCyan));
        if (!string.IsNullOrEmpty(o.GrantEquipmentDefId)) chips.Add(("獲贈裝備入庫", ThemeHelper.GoldAccent));

        if (chips.Count > 0)
        {
            var flow = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
            flow.AddThemeConstantOverride("h_separation", 8);
            flow.AddThemeConstantOverride("v_separation", 8);
            foreach (var (text, col) in chips)
            {
                var pill = new PanelContainer();
                pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, col, 1, 6, 8));
                var lbl = new Label { Text = text };
                lbl.AddThemeFontSizeOverride("font_size", 14);
                lbl.AddThemeColorOverride("font_color", col);
                pill.AddChild(lbl);
                flow.AddChild(pill);
            }
            _choicesBox.AddChild(flow);
        }

        var doneBtn = ThemeHelper.CreateAccentButton("收下並繼續", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 15);
        doneBtn.FocusMode = FocusModeEnum.All;
        doneBtn.CustomMinimumSize = new Vector2(0, 44);
        doneBtn.Pressed += () =>
        {
            Visible = false;
            ChoiceResolved?.Invoke(res);
        };
        _choicesBox.AddChild(doneBtn);
        Callable.From(() =>
        {
            if (IsInstanceValid(doneBtn) && doneBtn.IsInsideTree() && doneBtn.Visible)
                doneBtn.GrabFocus();
        }).CallDeferred();
    }

    private static string BuildChoiceHintTag(QiyuChoiceDef choice, GameState state)
    {
        var o = choice.Outcome;
        var label = choice.Label;
        var parts = new List<string>();

        if (o.SilverDelta < 0 && !label.Contains("銀")) parts.Add($"{o.SilverDelta}銀");
        if (o.HerbDelta < 0 && !label.Contains("藥材")) parts.Add($"{o.HerbDelta}藥材");
        if (o.OreDelta < 0 && !label.Contains("礦")) parts.Add($"{o.OreDelta}礦");
        if (o.RelationDelta != 0 && !string.IsNullOrEmpty(o.TargetFactionId))
        {
            var facName = state.World.Factions.FirstOrDefault(f => f.Id == o.TargetFactionId)?.Name;
            if (!string.IsNullOrEmpty(facName) && !label.Contains(facName))
            {
                var relStr = o.RelationDelta > 0 ? $"+{o.RelationDelta}" : o.RelationDelta.ToString();
                parts.Add($"{facName}{relStr}");
            }
        }

        return string.Join(" · ", parts);
    }
}
