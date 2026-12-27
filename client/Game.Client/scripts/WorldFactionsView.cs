using Godot;
using JiaHu.Core.Bridge;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class WorldFactionsView : Control
{
    public event Action? StateChanged;
    public event Action<MissionOfferState>? PlayMissionRequested;
    public event Action? PlayCrisisWaveRequested;
    public event Action<BattleCampaignOutcome>? MissionAutoResolved;
    public event Action? TriggerQiyuRequested;

    private CampaignEngine _engine = null!;
    private NarrativeCatalog _narrativeCatalog = null!;
    private GameState _state = null!;
    private DiscipleProgressionService _progService = null!;
    private string _selectedNodeId = "player_sect";

    private WorldMapCanvas _mapCanvas = null!;
    private Label _nodeTitleLabel = null!;
    private Label _nodeStanceBadge = null!;
    private Label _nodeDescLabel = null!;
    private HBoxContainer _nodeActionsRow = null!;
    private Label _missionTitleLabel = null!;
    private VBoxContainer _missionList = null!;
    private PanelContainer _crisisBox = null!;
    private Label _crisisLabel = null!;
    private Button _crisisFightBtn = null!;
    private Button _crisisTriggerBtn = null!;
    private Button _qiyuBtn = null!;
    private Label _feedbackLabel = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(CampaignEngine engine, NarrativeCatalog narrativeCatalog, DiscipleProgressionService progService, GameState state)
    {
        _engine = engine;
        _narrativeCatalog = narrativeCatalog;
        _progService = progService;
        _state = state;
        _selectedNodeId = "player_sect";
        RefreshAll();
    }

    public void BindState(GameState state)
    {
        _state = state;
        RefreshAll();
    }

    private void BuildUi()
    {
        var root = new VBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        root.AddThemeConstantOverride("separation", 10);
        AddChild(root);

        // Crisis Banner
        _crisisBox = new PanelContainer();
        _crisisBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2A1B1E"), ThemeHelper.EnemyAccent, 2, 8, 10));
        root.AddChild(_crisisBox);
        var cRow = new HBoxContainer();
        cRow.AddThemeConstantOverride("separation", 10);
        _crisisBox.AddChild(cRow);
        _crisisLabel = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _crisisLabel.AddThemeFontSizeOverride("font_size", 14);
        cRow.AddChild(_crisisLabel);
        _crisisTriggerBtn = new Button { Text = "提前引發大劫" };
        _crisisTriggerBtn.Pressed += () =>
        {
            var r = _engine.TriggerCrisisNow(_state);
            _feedbackLabel.Text = r.Message;
            RefreshAll();
            StateChanged?.Invoke();
        };
        cRow.AddChild(_crisisTriggerBtn);
        _crisisFightBtn = ThemeHelper.CreateAccentButton("迎戰大劫波次", ThemeHelper.EnemyAccent, Color.FromHtml("#4A2024"), 14);
        _crisisFightBtn.Pressed += () => PlayCrisisWaveRequested?.Invoke();
        cRow.AddChild(_crisisFightBtn);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(headerRow);

        _feedbackLabel = new Label
        {
            Text = "點擊地圖節點可查看門派外交與分舵；選擇委託可先進入「實戰布陣」再開戰。",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _feedbackLabel.AddThemeFontSizeOverride("font_size", 13);
        _feedbackLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        headerRow.AddChild(_feedbackLabel);

        _qiyuBtn = ThemeHelper.CreateAccentButton("江湖探訪（奇遇）", ThemeHelper.GoldAccent, Color.FromHtml("#3A2F1D"), 13);
        _qiyuBtn.Pressed += () => TriggerQiyuRequested?.Invoke();
        headerRow.AddChild(_qiyuBtn);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 12);
        root.AddChild(cols);

        // Left: Interactive Kyushu World Map
        var mapPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.45f, SizeFlagsVertical = SizeFlags.ExpandFill };
        mapPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#151921"), ThemeHelper.BorderSubtle, 2, 10, 6));
        cols.AddChild(mapPanel);
        _mapCanvas = new WorldMapCanvas();
        _mapCanvas.NodeSelected += nodeId =>
        {
            _selectedNodeId = nodeId;
            RefreshSelectedNodePanel();
        };
        mapPanel.AddChild(_mapCanvas);

        // Right: Selected Node Detail + Mission Board
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.0f, SizeFlagsVertical = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 10);
        cols.AddChild(rightCol);

        var nodePanel = new PanelContainer();
        nodePanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 12));
        rightCol.AddChild(nodePanel);
        var nodeVBox = new VBoxContainer();
        nodeVBox.AddThemeConstantOverride("separation", 6);
        nodePanel.AddChild(nodeVBox);
        var nodeTitleRow = new HBoxContainer();
        nodeTitleRow.AddThemeConstantOverride("separation", 8);
        nodeVBox.AddChild(nodeTitleRow);
        _nodeTitleLabel = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _nodeTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _nodeTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        nodeTitleRow.AddChild(_nodeTitleLabel);
        _nodeStanceBadge = new Label { Text = "", Visible = false };
        _nodeStanceBadge.AddThemeFontSizeOverride("font_size", 14);
        nodeTitleRow.AddChild(_nodeStanceBadge);
        _nodeDescLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _nodeDescLabel.AddThemeFontSizeOverride("font_size", 13);
        _nodeDescLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        nodeVBox.AddChild(_nodeDescLabel);
        _nodeActionsRow = new HBoxContainer();
        _nodeActionsRow.AddThemeConstantOverride("separation", 8);
        nodeVBox.AddChild(_nodeActionsRow);

        var mPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        rightCol.AddChild(mPanel);
        var mVBox = new VBoxContainer();
        mVBox.AddThemeConstantOverride("separation", 6);
        mPanel.AddChild(mVBox);
        _missionTitleLabel = new Label { Text = "江湖委託板" };
        _missionTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _missionTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        mVBox.AddChild(_missionTitleLabel);
        var mScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mVBox.AddChild(mScroll);
        _missionList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _missionList.AddThemeConstantOverride("separation", 8);
        mScroll.AddChild(_missionList);
    }

    public void RefreshAll()
    {
        if (_state is null || _narrativeCatalog is null) return;

        var crisis = _state.World.Crisis;
        if (crisis is not null)
        {
            if (crisis.Resolved)
            {
                _crisisLabel.Text = crisis.Victory
                    ? "【終局勝利】血煞浩劫已平，本門榮登武林盟主！"
                    : "【終局失敗】血煞浩劫席捲中原，門派重創。";
                _crisisTriggerBtn.Visible = false;
                _crisisFightBtn.Visible = false;
            }
            else if (crisis.Active)
            {
                _crisisLabel.Text = $"【武林大劫】{crisis.Name} 第 {crisis.CurrentWave}/{crisis.MaxWaves} 波來襲！倒數 {crisis.DecadesRemaining} 旬";
                _crisisTriggerBtn.Visible = false;
                _crisisFightBtn.Visible = true;
            }
            else
            {
                _crisisLabel.Text = $"戒備進度：聲望 {_state.Sect.Resources.Reputation} / 200（達標或第 3 年將爆發【{crisis.Name}】）";
                _crisisTriggerBtn.Visible = _state.Sect.Tier >= SectTier.SecondRate || _state.Sect.Resources.Reputation >= 120;
                _crisisFightBtn.Visible = false;
            }
        }

        _mapCanvas.Bind(_narrativeCatalog, _state, _selectedNodeId);
        RefreshSelectedNodePanel();

        if (!string.IsNullOrEmpty(_state.World.PendingQiyuEventId))
        {
            _qiyuBtn.Text = "待處理奇遇（開啟）";
            _qiyuBtn.Disabled = false;
            _qiyuBtn.TooltipText = "目前有尚未決斷的江湖奇遇，點擊重新開啟（不會重新抽取）。";
        }
        else if (_state.World.ExploredThisDecade)
        {
            _qiyuBtn.Text = "本旬已探訪";
            _qiyuBtn.Disabled = true;
            _qiyuBtn.TooltipText = "本旬已探訪過江湖，推進至下旬後可再次出發。";
        }
        else
        {
            _qiyuBtn.Text = "江湖探訪（奇遇）";
            _qiyuBtn.Disabled = _state.Clock.Phase == CampaignPhase.GameOver;
            _qiyuBtn.TooltipText = "派遣弟子探訪九州江湖（每旬限 1 次）";
        }

        var hasAliveDisciples = _state.Disciples.Any(d => d.InjuryStatus != InjuryStatus.Dead);
        var squadPower = _state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .OrderByDescending(d => _progService.ComputeEffectiveStats(d).CombatPowerScore)
            .Take(5)
            .Sum(d => _progService.ComputeEffectiveStats(d).CombatPowerScore);
        _missionTitleLabel.Text = $"江湖委託板（我方主力戰力 {squadPower}）";

        // Missions
        ClearChildren(_missionList);
        foreach (var m in _state.World.MissionOffers)
        {
            var isHighlighted = m.FactionId == _selectedNodeId;
            var facName = _state.World.Factions.FirstOrDefault(f => f.Id == m.FactionId)?.Name ?? "江湖勢力";
            var enemyCount = m.EnemyTeam.Slots.Count;
            var formationName = _engine.GetFormationDisplayName(m.EnemyTeam.FormationId);
            var diffBadge = squadPower >= m.RecommendedPower * 1.15 ? "[把握十足]"
                : squadPower >= m.RecommendedPower * 0.85 ? "[勢均力敵]"
                : "[高危警告]";
            var diffColor = squadPower >= m.RecommendedPower * 1.15 ? Color.FromHtml("#68D391")
                : squadPower >= m.RecommendedPower * 0.85 ? ThemeHelper.GoldAccent
                : ThemeHelper.BleedRed;
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                isHighlighted ? Color.FromHtml("#2B3445") : ThemeHelper.PanelAlt,
                m.IsLethal ? ThemeHelper.EnemyAccent : (isHighlighted ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle),
                m.IsLethal || isHighlighted ? 2 : 1, 8, 10));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            box.AddChild(v);

            var topRow = new HBoxContainer();
            topRow.AddThemeConstantOverride("separation", 6);
            v.AddChild(topRow);
            var top = new Label
            {
                Text = $"{m.Title}" + (m.IsLethal ? "  【生死戰】" : "") + (m.Completed ? "  (已完成)" : ""),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            top.AddThemeFontSizeOverride("font_size", 15);
            top.AddThemeColorOverride("font_color", m.IsLethal ? ThemeHelper.BleedRed : ThemeHelper.GoldAccent);
            topRow.AddChild(top);
            var diffLbl = new Label { Text = diffBadge };
            diffLbl.AddThemeFontSizeOverride("font_size", 12);
            diffLbl.AddThemeColorOverride("font_color", diffColor);
            topRow.AddChild(diffLbl);

            var dropPreview = _engine.GetMissionDropPreviewText(_state, m);
            var dropLine = dropPreview is not null ? $"  |  {dropPreview}" : "";
            var lethalNote = m.IsLethal ? "（戰勝重創該派）" : "";
            var winDeltaStr = m.VictoryRelationDelta > 0 ? $"+{m.VictoryRelationDelta}" : m.VictoryRelationDelta.ToString();
            var loseDeltaStr = m.DefeatRelationDelta > 0 ? $"+{m.DefeatRelationDelta}" : m.DefeatRelationDelta.ToString();
            var desc = new Label
            {
                Text = $"勢力：{facName}  |  敵陣：{enemyCount} 人 · 【{formationName}】  |  推薦戰力：{m.RecommendedPower}\n獎勵：{CampaignEngine.FormatMissionRewardSummary(m.Reward)}{dropLine}\n外交：戰勝 {winDeltaStr} / 戰敗 {loseDeltaStr}{lethalNote}  |  {m.Description}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            var btns = new HBoxContainer();
            btns.AddThemeConstantOverride("separation", 8);
            v.AddChild(btns);

            var playBtn = ThemeHelper.CreateAccentButton("親臨演武（先布陣）", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 13);
            playBtn.Disabled = m.Completed;
            var captured = m;
            playBtn.Pressed += () => PlayMissionRequested?.Invoke(captured);
            btns.AddChild(playBtn);

            var autoBtn = new Button
            {
                Text = "一鍵戰報快算",
                Disabled = m.Completed || !hasAliveDisciples,
                TooltipText = m.Completed ? "此委託已完成" : (!hasAliveDisciples ? "無存活可出戰弟子" : "使用主力弟子自動推演戰報")
            };
            autoBtn.Pressed += () =>
            {
                var picks = BuildDefaultAlivePicks();
                if (picks.Count == 0)
                {
                    _feedbackLabel.Text = "目前無存活可出戰弟子。";
                    return;
                }
                var outcome = _engine.AutoResolveMission(_state, captured.OfferId, "frm_spearhead", picks);
                _feedbackLabel.Text = string.Join(" ", outcome.SummaryLines);
                RefreshAll();
                StateChanged?.Invoke();
                MissionAutoResolved?.Invoke(outcome);
            };
            btns.AddChild(autoBtn);

            _missionList.AddChild(box);
        }
    }

    private void RefreshSelectedNodePanel()
    {
        ClearChildren(_nodeActionsRow);
        if (_state is null || _narrativeCatalog is null) return;

        if (_selectedNodeId == "player_sect")
        {
            var summary = _engine.GetDiplomacySummary(_state, _narrativeCatalog.QiyuEvents.Count);
            _nodeTitleLabel.Text = $"【本門】{_state.Sect.Name}";
            _nodeStanceBadge.Visible = false;

            var branchLine = summary.BranchCount > 0
                ? $"分舵月貢（{summary.BranchCount} 處）：+{summary.TotalBranchMonthlySilver} 銀 / +{summary.TotalBranchMonthlyRep} 聲望  ·  {string.Join("、", _state.World.Branches.Select(b => b.Name.Replace("·分舵", "")))}"
                : "分舵月貢：尚未設立（達【二流門派】或擊破該派後花費 300 銀設立）";
            var crimson = _state.World.Factions.FirstOrDefault(f => f.Id == CampaignEngine.CrimsonAllianceFactionId);
            var threatLine = crimson is not null
                ? $"\n赤血教威脅：勢力 {crimson.Power}"
                : "";
            _nodeDescLabel.Text =
                $"位階：{CampaignEngine.GetSectTierDisplayName(_state.Sect.Tier)}  |  江湖奇遇見聞：{summary.SeenQiyuCount}/{summary.TotalQiyuCount}\n" +
                $"外交態勢：可換藝 {summary.ExchangeReadyCount} · 敵對 {summary.HostileCount} · 重創 {summary.DefeatedCount}\n" +
                branchLine + threatLine;
            return;
        }

        var fac = _state.World.Factions.FirstOrDefault(f => f.Id == _selectedNodeId);
        if (fac is null) return;
        var tier = CampaignEngine.GetFactionRelationTier(fac.Relation);
        var hasBranch = _state.World.Branches.Any(b => b.FactionId == fac.Id);
        var manualStatus = _engine.GetFactionManualExchangeStatus(_state, fac.Id);
        var silver = _state.Sect.Resources.Silver;
        var milestoneHint = fac.Relation < 30
            ? $"距換藝還差 {30 - fac.Relation}"
            : fac.Relation < 60
                ? $"距盟友8折還差 {60 - fac.Relation}"
                : "已享換藝8折 (80銀)";
        var nextManualHint = manualStatus.NextManualName is not null
            ? $"下一本：《{manualStatus.NextManualName}》"
            : "已悉數收錄";

        _nodeTitleLabel.Text = $"{fac.Name} [{fac.Alignment} · {fac.StyleTag}]";
        _nodeStanceBadge.Text = $"[{tier.Label}]";
        _nodeStanceBadge.AddThemeColorOverride("font_color", Color.FromHtml(tier.ColorHex));
        _nodeStanceBadge.Visible = true;
        var missionHint = _engine.GetFactionMissionHint(_state, fac.Id);
        var manualLine = fac.Id == CampaignEngine.CrimsonAllianceFactionId
            ? "招牌秘籍：魔道魁首（不開放換藝）"
            : $"招牌秘籍：{manualStatus.UnlockedCount}/{manualStatus.TotalCount} 門（{nextManualHint}）";
        _nodeDescLabel.Text =
            $"關係：{(fac.Relation > 0 ? $"+{fac.Relation}" : fac.Relation.ToString())}（{milestoneHint}）  |  勢力強度：{fac.Power}\n" +
            $"{manualLine}  |  {(hasBranch ? "★已設分舵（+95銀/+8聲望/月）" : "未設分舵")}\n" +
            $"委託動態：{missionHint}\n" +
            fac.Description;

        var canGift = _engine.CanGiftFaction(_state, fac.Id, out var giftDisabledReason);
        var giftBtn = new Button
        {
            Text = "贈禮交好 (120銀)",
            Disabled = !canGift,
            TooltipText = canGift
                ? $"消耗 120 銀兩，與【{fac.Name}】+18 關係"
                : (giftDisabledReason ?? "暫無法贈禮")
        };
        giftBtn.Pressed += () =>
        {
            var r = _engine.GiftFaction(_state, fac.Id);
            _feedbackLabel.Text = r.Message;
            RefreshAll();
            StateChanged?.Invoke();
        };
        _nodeActionsRow.AddChild(giftBtn);

        var allCollected = manualStatus.TotalCount > 0 && manualStatus.UnlockedCount >= manualStatus.TotalCount;
        var discountTag = manualStatus.SilverCost < 100 ? " 8折" : "";
        var exchangeLabel = allCollected ? "已悉數收錄" : $"門派換藝 ({manualStatus.SilverCost}銀{discountTag})";
        var exchangeBtn = ThemeHelper.CreateAccentButton(exchangeLabel, ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        exchangeBtn.Disabled = !manualStatus.CanExchange;
        exchangeBtn.TooltipText = manualStatus.CanExchange
            ? $"消耗 {manualStatus.SilverCost} 銀兩交換【{fac.Name}】招牌秘籍" + (manualStatus.NextManualName is not null ? $"《{manualStatus.NextManualName}》" : "")
            : (manualStatus.DisabledReason ?? "暫無法換藝");
        exchangeBtn.Pressed += () =>
        {
            var r = _engine.ExchangeManualWithFaction(_state, fac.Id);
            _feedbackLabel.Text = r.Message;
            RefreshAll();
            StateChanged?.Invoke();
        };
        _nodeActionsRow.AddChild(exchangeBtn);

        var crimsonBlocked = fac.Id == CampaignEngine.CrimsonAllianceFactionId && _state.World.Crisis is not { Resolved: true, Victory: true };
        var meetsTierOrDefeated = _state.Sect.Tier >= SectTier.SecondRate || fac.Defeated;
        var hasBranchSilver = silver >= 300;
        var canBranch = !hasBranch && !crimsonBlocked && meetsTierOrDefeated && hasBranchSilver;
        string branchTooltip;
        if (hasBranch)
            branchTooltip = $"已在【{fac.Name}】地界設有分舵（每月進貢 +95 銀兩、+8 聲望）";
        else if (crimsonBlocked)
            branchTooltip = "赤血教總壇尚在蓄謀大劫，未平定前無法設立分舵。";
        else if (!meetsTierOrDefeated)
            branchTooltip = "需達【二流門派】或先擊破該派，方可設立分舵";
        else if (!hasBranchSilver)
            branchTooltip = $"銀兩不足（設立分舵需 300 銀兩，目前 {silver}）";
        else
            branchTooltip = $"消耗 300 銀兩於【{fac.Name}】設立分舵（每月進貢 +95 銀兩、+8 聲望）";

        var brBtn = new Button
        {
            Text = hasBranch ? "已有分舵" : "設立分舵 (300銀)",
            Disabled = !canBranch,
            TooltipText = branchTooltip
        };
        brBtn.Pressed += () =>
        {
            var r = _engine.EstablishBranch(_state, fac.Id);
            _feedbackLabel.Text = r.Message;
            RefreshAll();
            StateChanged?.Invoke();
        };
        _nodeActionsRow.AddChild(brBtn);
    }

    private List<BattleSlotPick> BuildDefaultAlivePicks()
    {
        var alive = _state.Disciples
            .Where(d => d.InjuryStatus != InjuryStatus.Dead)
            .OrderByDescending(d => _progService.ComputeEffectiveStats(d).CombatPowerScore)
            .Take(5)
            .ToList();

        var picks = new List<BattleSlotPick>();
        for (var i = 0; i < alive.Count; i++)
        {
            picks.Add(new BattleSlotPick(alive[i].Id, i < 2 ? 0 : 1, i < 2 ? i : i - 2));
        }
        return picks;
    }

    private static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
