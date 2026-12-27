using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class CampaignEndingModal : ColorRect
{
    public event Action? NewGameRequested;
    public event Action? KeepInspectingRequested;

    private Label _badgeLabel = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private GridContainer _statsGrid = null!;
    private Button _newBtn = null!;

    public override void _Ready()
    {
        Color = new Color(0.03f, 0.04f, 0.06f, 0.86f);
        ThemeHelper.ApplyFullRect(this);
        Visible = false;
        ZIndex = 65;

        var center = new CenterContainer();
        ThemeHelper.ApplyFullRect(center);
        AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(780, 0) };
        card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.GoldAccent, 2, 14, 26));
        center.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 14);
        card.AddChild(root);

        _badgeLabel = new Label { Text = "◆ 終局結算 ◆", HorizontalAlignment = HorizontalAlignment.Center };
        _badgeLabel.AddThemeFontSizeOverride("font_size", 14);
        _badgeLabel.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        root.AddChild(_badgeLabel);

        _titleLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _titleLabel.AddThemeFontSizeOverride("font_size", 32);
        root.AddChild(_titleLabel);

        _subtitleLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _subtitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _subtitleLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_subtitleLabel);

        var statsPanel = new PanelContainer();
        statsPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 10, 14));
        root.AddChild(statsPanel);
        _statsGrid = new GridContainer { Columns = 2 };
        _statsGrid.AddThemeConstantOverride("h_separation", 24);
        _statsGrid.AddThemeConstantOverride("v_separation", 10);
        statsPanel.AddChild(_statsGrid);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 16);
        root.AddChild(footer);

        var stayBtn = new Button { Text = "留在本局檢視", CustomMinimumSize = new Vector2(150, 42), FocusMode = FocusModeEnum.All };
        stayBtn.Pressed += () =>
        {
            Visible = false;
            KeepInspectingRequested?.Invoke();
        };
        footer.AddChild(stayBtn);

        _newBtn = ThemeHelper.CreateAccentButton("再啟新局", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 15);
        _newBtn.FocusMode = FocusModeEnum.All;
        _newBtn.CustomMinimumSize = new Vector2(150, 42);
        _newBtn.Pressed += () =>
        {
            Visible = false;
            NewGameRequested?.Invoke();
        };
        footer.AddChild(_newBtn);
    }

    public void ShowEnding(GameState state, CampaignEngine engine, ProgressionCatalog progCatalog)
    {
        var victory = state.World.Crisis?.Victory == true;
        _titleLabel.Text = victory ? "【武林盟主 · 千秋霸業】" : "【山門蒙塵 · 捲土重來】";
        _titleLabel.AddThemeColorOverride("font_color", victory ? ThemeHelper.GoldAccent : ThemeHelper.EnemyAccent);
        _subtitleLabel.Text = victory
            ? $"【{state.Sect.Name}】力挫赤血教三波主力，正邪百派齊聲歸附，名垂江湖！"
            : $"【{state.Sect.Name}】未能抵禦血煞浩劫，暫避鋒芒以待來日重振山門。";

        foreach (var child in _statsGrid.GetChildren())
        {
            _statsGrid.RemoveChild(child);
            child.QueueFree();
        }

        var synergies = engine.EvaluateMountainBonuses(state).ActiveLinks.Select(l => l.SynergyId).Distinct().Count();
        var topDisc = state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .OrderByDescending(d => int.Parse(d.RealmId.Split('_')[1]))
            .ThenByDescending(d => d.RealmExp)
            .FirstOrDefault();
        var topDiscText = topDisc is null
            ? "無"
            : $"{topDisc.Name} ({progCatalog.GetRealm(topDisc.RealmId).Name})";

        AddStat("宗門名號", state.Sect.Name);
        AddStat("歷時歲月", $"第 {state.Clock.Year} 年 {state.Clock.Month} 月 {CampaignEngine.GetDecadeDisplayName(state.Clock.Decade)}");
        AddStat("最終位階", $"{CampaignEngine.GetSectTierDisplayName(state.Sect.Tier)}（聲望 {state.Sect.Resources.Reputation}）");
        AddStat("完成委託", $"{state.World.CompletedMissionsCount} 件");
        AddStat("風水羈絆", $"{synergies} 種啟動");
        AddStat("分舵數量", $"{state.World.Branches.Count} 處");
        AddStat("自創絕學", $"{state.Sect.CustomActiveSkills.Count} 門");
        AddStat("門下魁首", topDiscText);

        Visible = true;
        Callable.From(() =>
        {
            if (IsInstanceValid(_newBtn) && _newBtn.IsInsideTree() && _newBtn.Visible)
                _newBtn.GrabFocus();
        }).CallDeferred();
    }

    private void AddStat(string label, string value)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var k = new Label { Text = $"{label}：", CustomMinimumSize = new Vector2(96, 0) };
        k.AddThemeFontSizeOverride("font_size", 14);
        k.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        var v = new Label { Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeFontSizeOverride("font_size", 15);
        v.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        row.AddChild(k);
        row.AddChild(v);
        _statsGrid.AddChild(row);
    }
}
