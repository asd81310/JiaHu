using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class TopCampaignBar : PanelContainer
{
    public event Action<int>? TabSelected;
    public event Action? AdvanceDecadeRequested;
    public event Action? PayArrearsRequested;
    public event Action? ShowGuideRequested;
    public event Action? ReturnToTitleRequested;

    private sealed record TabSpec(Button Button, Color Accent, Color ActiveBg, Color InactiveBg);

    private readonly List<TabSpec> _tabs = [];
    private Button _quickAdvanceBtn = null!;
    private Button _guideShowBtn = null!;
    private Label _sectClockLabel = null!;

    private PanelContainer _silverPill = null!;
    private Label _silverLabel = null!;
    private Label _oreLabel = null!;
    private Label _herbLabel = null!;
    private Label _scrollLabel = null!;
    private PanelContainer _pillBadge = null!;
    private Label _pillLabel = null!;
    private Label _repLabel = null!;
    private Label _discLabel = null!;

    private HBoxContainer _arrearsBox = null!;
    private Label _arrearsLabel = null!;
    private Button _payArrearsBtn = null!;

    private int _activeTabIndex;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelBg, ThemeHelper.BorderSubtle, 1, 8, 8));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        // Row 1: Navigation & Quick Advance
        var navRow = new HBoxContainer();
        navRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(navRow);

        var title = new Label { Text = "江湖錄" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        navRow.AddChild(title);

        AddTabButton(navRow, 0, "1. 山門建設", ThemeHelper.SuccessGreen, Color.FromHtml("#224234"), Color.FromHtml("#16251E"));
        AddTabButton(navRow, 1, "2. 宗門排程", ThemeHelper.GoldAccent, Color.FromHtml("#4A3A1E"), Color.FromHtml("#292114"));
        AddTabButton(navRow, 2, "3. 弟子養成", ThemeHelper.PlayerAccent, Color.FromHtml("#214749"), Color.FromHtml("#15282B"));
        AddTabButton(navRow, 3, "4. 江湖地圖", Color.FromHtml("#B794F4"), Color.FromHtml("#3A2954"), Color.FromHtml("#231932"));
        AddTabButton(navRow, 4, "5. 陣法演武", ThemeHelper.EnemyAccent, Color.FromHtml("#4F262B"), Color.FromHtml("#2C171A"));

        navRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _quickAdvanceBtn = ThemeHelper.CreateAccentButton("結束本旬 →", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 13);
        _quickAdvanceBtn.Pressed += () => AdvanceDecadeRequested?.Invoke();
        navRow.AddChild(_quickAdvanceBtn);

        _guideShowBtn = new Button { Text = "指引", Visible = false };
        _guideShowBtn.AddThemeFontSizeOverride("font_size", 13);
        _guideShowBtn.Pressed += () => ShowGuideRequested?.Invoke();
        navRow.AddChild(_guideShowBtn);

        var titleReturnBtn = new Button { Text = "回主選單" };
        titleReturnBtn.AddThemeFontSizeOverride("font_size", 13);
        titleReturnBtn.Pressed += () => ReturnToTitleRequested?.Invoke();
        navRow.AddChild(titleReturnBtn);

        // Row 2: 3-Second Resource & Alert Strip
        var statusRow = new HBoxContainer();
        statusRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(statusRow);

        _sectClockLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _sectClockLabel.AddThemeFontSizeOverride("font_size", 13);
        _sectClockLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        statusRow.AddChild(_sectClockLabel);

        var pillsRow = new HBoxContainer();
        pillsRow.AddThemeConstantOverride("separation", 6);
        statusRow.AddChild(pillsRow);

        (_silverPill, _silverLabel) = ThemeHelper.CreateBadgePill("銀兩 0", ThemeHelper.GoldAccent, Color.FromHtml("#262015"), 12);
        pillsRow.AddChild(_silverPill);

        var (orePill, oreLbl) = ThemeHelper.CreateBadgePill("礦 0", Color.FromHtml("#CBD5E1"), Color.FromHtml("#1D232D"), 12);
        _oreLabel = oreLbl;
        pillsRow.AddChild(orePill);

        var (herbPill, herbLbl) = ThemeHelper.CreateBadgePill("藥 0", ThemeHelper.SuccessGreen, Color.FromHtml("#182820"), 12);
        _herbLabel = herbLbl;
        pillsRow.AddChild(herbPill);

        var (scrollPill, scrollLbl) = ThemeHelper.CreateBadgePill("殘卷 0", ThemeHelper.QiCyan, Color.FromHtml("#162530"), 12);
        _scrollLabel = scrollLbl;
        pillsRow.AddChild(scrollPill);

        (_pillBadge, _pillLabel) = ThemeHelper.CreateBadgePill("破境丹 0", Color.FromHtml("#D6BCFA"), Color.FromHtml("#231B30"), 12);
        pillsRow.AddChild(_pillBadge);

        var (repPill, repLbl) = ThemeHelper.CreateBadgePill("聲望 0", ThemeHelper.WarnAmber, Color.FromHtml("#2B2115"), 12);
        _repLabel = repLbl;
        pillsRow.AddChild(repPill);

        var (discPill, discLbl) = ThemeHelper.CreateBadgePill("弟子 0/5", ThemeHelper.PlayerAccent, Color.FromHtml("#162628"), 12);
        _discLabel = discLbl;
        pillsRow.AddChild(discPill);

        _arrearsBox = new HBoxContainer { Visible = false };
        _arrearsBox.AddThemeConstantOverride("separation", 4);
        var (arrPill, arrLbl) = ThemeHelper.CreateBadgePill("⚠ 欠薪 0", ThemeHelper.BleedRed, Color.FromHtml("#33181C"), 12);
        _arrearsLabel = arrLbl;
        _arrearsBox.AddChild(arrPill);
        _payArrearsBtn = ThemeHelper.CreateAccentButton("補發", ThemeHelper.BleedRed, Color.FromHtml("#4A2024"), 12);
        _payArrearsBtn.Pressed += () => PayArrearsRequested?.Invoke();
        _arrearsBox.AddChild(_payArrearsBtn);
        pillsRow.AddChild(_arrearsBox);

        ApplyTabVisuals();
    }

    private void AddTabButton(HBoxContainer parent, int tabIndex, string label, Color accent, Color activeBg, Color inactiveBg)
    {
        var btn = ThemeHelper.CreateAccentButton(label, accent, inactiveBg, 13);
        btn.Pressed += () => TabSelected?.Invoke(tabIndex);
        parent.AddChild(btn);
        _tabs.Add(new TabSpec(btn, accent, activeBg, inactiveBg));
    }

    public void SetActiveTab(int tabIndex)
    {
        _activeTabIndex = tabIndex;
        ApplyTabVisuals();
        if (_quickAdvanceBtn is not null)
        {
            _quickAdvanceBtn.Visible = tabIndex != 4;
        }
    }

    public void SetGuideShowVisible(bool visible)
    {
        if (_guideShowBtn is not null)
            _guideShowBtn.Visible = visible;
    }

    public void Refresh(GameState state, CampaignEngine engine, NarrativeCatalog narrativeCatalog, ProgressionCatalog progCatalog)
    {
        var r = state.Sect.Resources;
        var talentNames = state.Sect.SelectedTalentIds
            .Select(id => narrativeCatalog.TryGetTalent(id)?.Name)
            .Where(n => !string.IsNullOrEmpty(n))
            .ToList();
        var talentTag = talentNames.Count > 0 ? $" · {string.Join("/", talentNames)}" : "";
        var decadeName = CampaignEngine.GetDecadeDisplayName(state.Clock.Decade);
        var fullHeader = $"【{state.Sect.Name} · {CampaignEngine.GetSectTierDisplayName(state.Sect.Tier)}{talentTag}】  第 {state.Clock.Year} 年 {state.Clock.Month} 月 {decadeName}";
        _sectClockLabel.Text = fullHeader;
        _sectClockLabel.TooltipText = fullHeader;

        var yp = engine.PreviewNextDecadeYield(state);
        var monthEndShort = yp.IsMonthEndNext
            ? (r.Silver + yp.SilverGain + yp.MonthlyBranchSilverIfEnd < yp.MonthlySalaryIfEnd)
            : false;

        _silverLabel.Text = monthEndShort ? $"⚠ 銀兩 {r.Silver}" : $"銀兩 {r.Silver}";
        _silverLabel.AddThemeColorOverride("font_color", monthEndShort ? ThemeHelper.WarnAmber : ThemeHelper.GoldAccent);
        _silverPill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            monthEndShort ? Color.FromHtml("#332312") : Color.FromHtml("#262015"),
            monthEndShort ? ThemeHelper.WarnAmber : ThemeHelper.GoldAccent with { A = 0.78f },
            monthEndShort ? 2 : 1, 6, 5));
        _silverPill.TooltipText = yp.IsMonthEndNext
            ? $"下旬月結：預估銀+{yp.SilverGain}、分舵淨+{yp.MonthlyBranchSilverIfEnd}、應付俸祿-{yp.MonthlySalaryIfEnd}"
            : $"每旬預估產銀 +{yp.SilverGain}";

        _oreLabel.Text = $"礦 {r.Ore}";
        _herbLabel.Text = $"藥 {r.Herb}";
        _scrollLabel.Text = $"殘卷 {r.ManualScroll}";

        var needPillCount = state.Disciples.Count(d =>
        {
            if (d.InjuryStatus == InjuryStatus.Dead) return false;
            var realm = progCatalog.GetRealm(d.RealmId);
            return realm.NextRealmId is not null && d.RealmExp >= realm.RequiredExpToNext && r.BreakthroughPills < realm.RequiredPillsToNext;
        });
        _pillLabel.Text = needPillCount > 0 ? $"破境丹 {r.BreakthroughPills}!" : $"破境丹 {r.BreakthroughPills}";
        _pillLabel.AddThemeColorOverride("font_color", needPillCount > 0 ? ThemeHelper.WarnAmber : Color.FromHtml("#D6BCFA"));
        _pillBadge.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
            needPillCount > 0 ? Color.FromHtml("#332312") : Color.FromHtml("#231B30"),
            needPillCount > 0 ? ThemeHelper.WarnAmber : Color.FromHtml("#D6BCFA") with { A = 0.78f },
            needPillCount > 0 ? 2 : 1, 6, 5));
        _pillBadge.TooltipText = needPillCount > 0
            ? $"有 {needPillCount} 名弟子修為已滿但缺破境丹（可於工坊丹房煉製）"
            : "突破境界所需丹藥";

        _repLabel.Text = $"聲望 {r.Reputation}";
        var alive = state.Disciples.Count(d => d.InjuryStatus != InjuryStatus.Dead);
        var maxDisc = engine.GetMaxCoreDisciples(state);
        _discLabel.Text = $"弟子 {alive}/{maxDisc}";

        if (r.SalaryArrears > 0)
        {
            _arrearsBox.Visible = true;
            _arrearsLabel.Text = $"⚠ 欠薪 {r.SalaryArrears}銀(-25%修煉)";
            _payArrearsBtn.Disabled = r.Silver <= 0;
            _payArrearsBtn.TooltipText = r.Silver <= 0
                ? $"銀兩不足，尚欠俸祿 {r.SalaryArrears} 銀兩"
                : $"補發積欠俸祿（最多扣 {Math.Min(r.Silver, r.SalaryArrears)} 銀兩）";
        }
        else
        {
            _arrearsBox.Visible = false;
        }

        // Quick advance button
        _quickAdvanceBtn.Visible = _activeTabIndex != 4;
        _quickAdvanceBtn.Disabled = state.Clock.Phase == CampaignPhase.GameOver;
        _quickAdvanceBtn.Text = yp.IsMonthEndNext ? $"結束{decadeName}(月結) →" : $"結束{decadeName} →";
        var tip = $"立即推進至下一旬\n預估產出：銀+{yp.SilverGain} / 礦+{yp.OreGain} / 藥+{yp.HerbGain}";
        if (yp.DutyReputationGain > 0) tip += $" / 望+{yp.DutyReputationGain}";
        if (yp.IsMonthEndNext)
            tip += $"\n月結：俸祿-{yp.MonthlySalaryIfEnd} / 分舵淨+{yp.MonthlyBranchSilverIfEnd}銀+{yp.MonthlyBranchRepIfEnd}望";
        _quickAdvanceBtn.TooltipText = tip;

        // Tab badges
        var emptyCoreCount = state.Sect.Halls.Values.Count(h => h.Level == 0);
        var readyBreaks = engine.CountReadyBreakthroughs(state);
        var injuredCount = state.Disciples.Count(d => d.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury);
        var openMissions = state.World.MissionOffers.Count(m => !m.Completed);

        var cultHints = new List<string>();
        if (readyBreaks > 0) cultHints.Add($"{readyBreaks}可破境");
        if (injuredCount > 0) cultHints.Add($"{injuredCount}傷");

        SetTabText(0, emptyCoreCount > 0 ? $"1. 山門建設 ({emptyCoreCount}待建)" : "1. 山門建設");
        SetTabText(1, "2. 宗門排程");
        SetTabText(2, cultHints.Count > 0 ? $"3. 弟子養成 ({string.Join("/", cultHints)})" : "3. 弟子養成");
        if (state.World.Crisis is { Active: true, Resolved: false } cr)
            SetTabText(3, $"4. 江湖地圖 (!大劫{cr.DecadesRemaining}旬)");
        else if (openMissions > 0)
            SetTabText(3, $"4. 江湖地圖 ({openMissions}委託)");
        else
            SetTabText(3, "4. 江湖地圖");
        SetTabText(4, "5. 陣法演武");
        ApplyTabVisuals();
    }

    private void SetTabText(int idx, string text)
    {
        if (idx < 0 || idx >= _tabs.Count) return;
        var prefix = idx == _activeTabIndex ? "▸ " : "";
        _tabs[idx].Button.Text = prefix + text;
    }

    private void ApplyTabVisuals()
    {
        for (var i = 0; i < _tabs.Count; i++)
        {
            var spec = _tabs[i];
            var isActive = i == _activeTabIndex;
            spec.Button.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(
                isActive ? spec.ActiveBg : spec.InactiveBg,
                isActive ? ThemeHelper.GoldAccent : spec.Accent with { A = 0.55f },
                isActive ? 2 : 1, 6, 8));
            spec.Button.Modulate = isActive ? Colors.White : new Color(0.84f, 0.87f, 0.92f, 0.90f);
        }
    }
}
