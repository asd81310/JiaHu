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

    private CampaignEngine _engine = null!;
    private GameState _state = null!;
    private DiscipleProgressionService _progService = null!;

    private VBoxContainer _missionList = null!;
    private VBoxContainer _factionList = null!;
    private PanelContainer _crisisBox = null!;
    private Label _crisisLabel = null!;
    private Button _crisisFightBtn = null!;
    private Button _crisisTriggerBtn = null!;
    private Label _feedbackLabel = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(CampaignEngine engine, DiscipleProgressionService progService, GameState state)
    {
        _engine = engine;
        _progService = progService;
        _state = state;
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
        _crisisBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2A1B1E"), ThemeHelper.EnemyAccent, 2, 8, 12));
        root.AddChild(_crisisBox);
        var cRow = new HBoxContainer();
        cRow.AddThemeConstantOverride("separation", 10);
        _crisisBox.AddChild(cRow);
        _crisisLabel = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _crisisLabel.AddThemeFontSizeOverride("font_size", 15);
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
        _crisisFightBtn = ThemeHelper.CreateAccentButton("迎戰大劫波次", ThemeHelper.EnemyAccent, Color.FromHtml("#4A2024"), 15);
        _crisisFightBtn.Pressed += () => PlayCrisisWaveRequested?.Invoke();
        cRow.AddChild(_crisisFightBtn);

        _feedbackLabel = new Label { Text = "選擇委託可「親臨演武」手操觀戰，或「一鍵戰報快算」快速推進。" };
        _feedbackLabel.AddThemeFontSizeOverride("font_size", 13);
        _feedbackLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_feedbackLabel);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 12);
        root.AddChild(cols);

        // Left: Mission Board
        var mPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddChild(mPanel);
        var mVBox = new VBoxContainer();
        mVBox.AddThemeConstantOverride("separation", 8);
        mPanel.AddChild(mVBox);
        var mTitle = new Label { Text = "江湖委託板" };
        mTitle.AddThemeFontSizeOverride("font_size", 18);
        mTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        mVBox.AddChild(mTitle);
        var mScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mVBox.AddChild(mScroll);
        _missionList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _missionList.AddThemeConstantOverride("separation", 8);
        mScroll.AddChild(_missionList);

        // Right: Factions & Branches
        var fPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddChild(fPanel);
        var fVBox = new VBoxContainer();
        fVBox.AddThemeConstantOverride("separation", 8);
        fPanel.AddChild(fVBox);
        var fTitle = new Label { Text = "八大江湖門派與分舵自治" };
        fTitle.AddThemeFontSizeOverride("font_size", 18);
        fTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        fVBox.AddChild(fTitle);
        var fScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        fVBox.AddChild(fScroll);
        _factionList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _factionList.AddThemeConstantOverride("separation", 6);
        fScroll.AddChild(_factionList);
    }

    public void RefreshAll()
    {
        if (_state is null) return;

        var crisis = _state.World.Crisis;
        if (crisis is not null)
        {
            if (crisis.Resolved)
            {
                _crisisLabel.Text = crisis.Victory
                    ? "【終局勝利】血煞浩劫已平，青嵐劍派榮登武林盟主！"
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
                _crisisLabel.Text = $"終局大劫【{crisis.Name}】尚未爆發（聲望達 200 或進入第 3 年自動觸發）。";
                _crisisTriggerBtn.Visible = true;
                _crisisFightBtn.Visible = false;
            }
        }

        // Missions
        ClearChildren(_missionList);
        foreach (var m in _state.World.MissionOffers)
        {
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                ThemeHelper.PanelAlt,
                m.IsLethal ? ThemeHelper.EnemyAccent : ThemeHelper.BorderSubtle,
                m.IsLethal ? 2 : 1, 8, 10));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            box.AddChild(v);

            var top = new Label
            {
                Text = $"{m.Title}" + (m.IsLethal ? "  【生死戰】" : "") + (m.Completed ? "  (已完成)" : "")
            };
            top.AddThemeFontSizeOverride("font_size", 16);
            top.AddThemeColorOverride("font_color", m.IsLethal ? ThemeHelper.BleedRed : ThemeHelper.GoldAccent);
            v.AddChild(top);

            var desc = new Label { Text = $"{m.Description}\n推薦戰力：{m.RecommendedPower} | 獎勵：{m.Reward.Silver}銀 / {m.Reward.Reputation}聲望 / {m.Reward.ManualScroll}殘卷 / {m.Reward.Pills}丹", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            var btns = new HBoxContainer();
            btns.AddThemeConstantOverride("separation", 8);
            v.AddChild(btns);

            var playBtn = ThemeHelper.CreateAccentButton("親臨演武", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 13);
            playBtn.Disabled = m.Completed;
            var captured = m;
            playBtn.Pressed += () => PlayMissionRequested?.Invoke(captured);
            btns.AddChild(playBtn);

            var autoBtn = new Button { Text = "一鍵戰報快算", Disabled = m.Completed };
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
            };
            btns.AddChild(autoBtn);

            _missionList.AddChild(box);
        }

        // Factions
        ClearChildren(_factionList);
        foreach (var f in _state.World.Factions)
        {
            var hasBranch = _state.World.Branches.Any(b => b.FactionId == f.Id);
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, hasBranch ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle, 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 3);
            box.AddChild(v);

            var top = new HBoxContainer();
            v.AddChild(top);
            var name = new Label
            {
                Text = $"{f.Name} [{f.Alignment} · {f.StyleTag}]  關係 {f.Relation}" + (hasBranch ? " ★已設分舵" : "") + (f.Defeated ? " (已重創)" : ""),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            name.AddThemeFontSizeOverride("font_size", 14);
            top.AddChild(name);

            var giftBtn = new Button { Text = "贈禮 (120銀)" };
            var fid = f.Id;
            giftBtn.Pressed += () =>
            {
                var r = _engine.GiftFaction(_state, fid);
                _feedbackLabel.Text = r.Message;
                RefreshAll();
                StateChanged?.Invoke();
            };
            top.AddChild(giftBtn);

            var brBtn = new Button { Text = hasBranch ? "已有分舵" : "設分舵 (300銀)", Disabled = hasBranch };
            brBtn.Pressed += () =>
            {
                var r = _engine.EstablishBranch(_state, fid);
                _feedbackLabel.Text = r.Message;
                RefreshAll();
                StateChanged?.Invoke();
            };
            top.AddChild(brBtn);

            var desc = new Label { Text = f.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(desc);

            _factionList.AddChild(box);
        }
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
