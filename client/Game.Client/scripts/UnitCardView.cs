using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class UnitCardView : PanelContainer
{
    public TeamSide Team { get; private set; }
    public int Row { get; private set; }
    public int Col { get; private set; }
    public string? RuntimeId { get; private set; }
    public bool IsDead => _isDead;

    public event Action<TeamSide, int, int>? SlotClicked;

    private Label _headerLabel = null!;
    private Label _roleBadge = null!;
    private Label _statusLabel = null!;
    private HFlowContainer _statusPillRow = null!;
    private Label _skillSummaryLabel = null!;
    private ProgressBar _hpBar = null!;
    private ProgressBar _shieldBar = null!;
    private Label _hpText = null!;
    private ProgressBar _guardBar = null!;
    private ProgressBar _qiBar = null!;
    private ProgressBar _actionBar = null!;
    private Control _contentBox = null!;
    private Label _emptyLabel = null!;

    private bool _selected;
    private bool _occupied;
    private bool _isLive;
    private bool _isDead;
    private bool _isGuardBroken;
    private bool _isStunned;
    private string _lastStatusSignature = "";
    private int _tagLane;
    private int _numLane;
    private Vector2 _basePosition;
    private Tween? _motionTween;
    private Color _teamBorder;

    public void Initialize(TeamSide team, int row, int col)
    {
        Team = team;
        Row = row;
        Col = col;
        _teamBorder = team == TeamSide.Player ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent;

        CustomMinimumSize = new Vector2(210, 152);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 3);
        AddChild(root);
        _contentBox = root;

        var topRow = new HBoxContainer();
        root.AddChild(topRow);

        _headerLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _headerLabel.AddThemeFontSizeOverride("font_size", 16);
        topRow.AddChild(_headerLabel);

        _roleBadge = new Label { Text = "" };
        _roleBadge.AddThemeFontSizeOverride("font_size", 12);
        _roleBadge.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        topRow.AddChild(_roleBadge);

        _hpBar = ThemeHelper.CreateBar(_teamBorder, 13, 100);
        _hpBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _hpBar.TooltipText = "氣血（HP）";
        root.AddChild(CreateLabeledBarRow("血", _hpBar, ThemeHelper.TextMuted));

        _shieldBar = ThemeHelper.CreateBar(Color.FromHtml("#90CDF4"), 5, 100);
        _shieldBar.Value = 0;
        _shieldBar.Visible = false;
        _shieldBar.TooltipText = "護盾";
        root.AddChild(_shieldBar);

        _hpText = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Right };
        _hpText.AddThemeFontSizeOverride("font_size", 11);
        _hpText.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_hpText);

        _guardBar = ThemeHelper.CreateBar(ThemeHelper.GoldAccent, 7, 100);
        _guardBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _guardBar.TooltipText = "韌性（歸零時破韌，承受傷害 +35%）";
        root.AddChild(CreateLabeledBarRow("韌", _guardBar, ThemeHelper.GoldAccent));

        _qiBar = ThemeHelper.CreateBar(ThemeHelper.QiCyan, 6, 100);
        _qiBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _qiBar.TooltipText = "內力／真氣（施展外功所需）";
        root.AddChild(CreateLabeledBarRow("氣", _qiBar, ThemeHelper.QiCyan));

        _actionBar = ThemeHelper.CreateBar(Color.FromHtml("#E2E8F0"), 6, 100);
        _actionBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _actionBar.Value = 0;
        _actionBar.TooltipText = "行動條／蓄勢（滿格即出手）";
        root.AddChild(CreateLabeledBarRow("蓄", _actionBar, Color.FromHtml("#CBD5E0")));

        _statusLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        _statusLabel.AddThemeColorOverride("font_color", ThemeHelper.BleedRed);
        root.AddChild(_statusLabel);

        _statusPillRow = new HFlowContainer
        {
            Visible = false,
            CustomMinimumSize = new Vector2(0, 18)
        };
        _statusPillRow.AddThemeConstantOverride("h_separation", 4);
        _statusPillRow.AddThemeConstantOverride("v_separation", 3);
        root.AddChild(_statusPillRow);

        _skillSummaryLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _skillSummaryLabel.AddThemeFontSizeOverride("font_size", 11);
        _skillSummaryLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_skillSummaryLabel);

        _emptyLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 13);
        _emptyLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(_emptyLabel);

        UpdateEmptyLabelText();
        ApplyCardStyle();
    }

    private static HBoxContainer CreateLabeledBarRow(string tag, ProgressBar bar, Color tagColor)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        row.Alignment = BoxContainer.AlignmentMode.Center;

        var lbl = new Label
        {
            Text = tag,
            CustomMinimumSize = new Vector2(14, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", 10);
        lbl.AddThemeColorOverride("font_color", tagColor with { A = 0.85f });
        row.AddChild(lbl);
        row.AddChild(bar);
        return row;
    }

    public void SetLiveMode(bool isLive)
    {
        _isLive = isLive;
        if (!isLive)
        {
            _isGuardBroken = false;
            _isStunned = false;
            _lastStatusSignature = "";
        }
        UpdateEmptyLabelText();
        _statusLabel.Visible = !isLive;
        _statusPillRow.Visible = isLive;
        ApplyCardStyle();
    }

    private void UpdateEmptyLabelText()
    {
        if (Team == TeamSide.Player && !_isLive)
        {
            _emptyLabel.Text = Row == 0 ? "前排空位\n(點選換位)" : "後排空位\n(點選換位)";
        }
        else
        {
            _emptyLabel.Text = Row == 0 ? "前排空位" : "後排空位";
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            SlotClicked?.Invoke(Team, Row, Col);
        }
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        ApplyCardStyle();
    }

    public void BindEmpty()
    {
        _occupied = false;
        _isDead = false;
        _isGuardBroken = false;
        _isStunned = false;
        _lastStatusSignature = "";
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = false;
        _emptyLabel.Visible = true;
        UpdateEmptyLabelText();
        ApplyCardStyle();
    }

    public void BindPrep(GameCatalog catalog, SlotAssignment slot, double statScale = 1.0)
    {
        _occupied = true;
        _isDead = false;
        _isGuardBroken = false;
        _isStunned = false;
        _lastStatusSignature = "";
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;
        _statusLabel.Visible = true;
        _statusPillRow.Visible = false;

        var disc = catalog.GetDisciple(slot.DiscipleId);
        var act = catalog.GetActiveSkill(slot.ActiveSkillId);
        var art = catalog.GetInternalArt(slot.InternalArtId);
        var pas = catalog.GetPassiveRule(slot.PassiveRuleId);
        var sc = statScale > 0 ? statScale : 1.0;
        var spdSc = 1.0 + (sc - 1.0) * 0.25;
        var maxHp = (disc.MaxHp + art.HpBonus) * sc;
        var atk = (disc.Atk + art.AtkBonus) * sc;
        var spd = (disc.Speed + art.SpeedBonus) * spdSc;

        _headerLabel.Text = disc.Name;
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(slot.Role)}]";
        _hpBar.MaxValue = maxHp;
        _hpBar.Value = maxHp;
        _shieldBar.Visible = false;
        _hpText.Text = $"氣血 {(int)Math.Round(maxHp)} | 攻 {(int)Math.Round(atk)} | 速 {(int)Math.Round(spd)}";
        _guardBar.MaxValue = disc.MaxGuard * sc;
        _guardBar.Value = disc.MaxGuard * sc;
        _qiBar.MaxValue = disc.MaxQi;
        _qiBar.Value = 20;
        _actionBar.Value = 0;
        _statusLabel.Text = Row == 0 ? "前排" : "後排";
        _statusLabel.AddThemeColorOverride("font_color", Row == 0 ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan);
        _skillSummaryLabel.Text = $"外:{act.Name}\n內:{art.Name}\n心:{pas.Name}";
        ApplyCardStyle();
    }

    public void BindCampaignPrep(
        GameCatalog catalog,
        ProgressionCatalog progCatalog,
        DiscipleProgressionService progService,
        DiscipleState disc,
        SlotAssignment slot)
    {
        _occupied = true;
        _isDead = false;
        _isGuardBroken = false;
        _isStunned = false;
        _lastStatusSignature = "";
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;
        _statusLabel.Visible = true;
        _statusPillRow.Visible = false;

        var eff = progService.ComputeEffectiveStats(disc);
        var realm = progCatalog.GetRealm(disc.RealmId);
        var act = catalog.GetActiveSkill(slot.ActiveSkillId);
        var art = catalog.GetInternalArt(slot.InternalArtId);
        var pas = catalog.GetPassiveRule(slot.PassiveRuleId);
        var weaponName = disc.WeaponInstance is null ? "空手" : progService.GetItemDisplayName(disc.WeaponInstance);
        var injText = disc.InjuryStatus == InjuryStatus.Healthy ? "" : $" [{DiscipleProgressionService.GetInjuryDisplayName(disc.InjuryStatus)}]";

        _headerLabel.Text = $"{disc.Name}{injText}";
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(slot.Role)}·{realm.Name}]";
        _hpBar.MaxValue = eff.MaxHp;
        _hpBar.Value = eff.MaxHp;
        _shieldBar.Visible = false;
        _hpText.Text = $"氣血 {(int)eff.MaxHp} | 攻 {(int)eff.Atk} | 速 {(int)eff.Speed}";
        _guardBar.MaxValue = eff.MaxGuard;
        _guardBar.Value = eff.MaxGuard;
        _qiBar.MaxValue = eff.MaxQi;
        _qiBar.Value = 20;
        _actionBar.Value = 0;
        _statusLabel.Text = $"{(Row == 0 ? "前排" : "後排")} · {BattleSimulation.GetTacticDisplayName(slot.Tactic)} · {weaponName}";
        _statusLabel.AddThemeColorOverride("font_color",
            disc.InjuryStatus != InjuryStatus.Healthy ? ThemeHelper.BleedRed : (Row == 0 ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan));
        _skillSummaryLabel.Text = $"外:{act.Name}\n內:{art.Name}\n心:{pas.Name}";
        ApplyCardStyle();
    }

    public void SetPrepCoverBadge(string? label, Color color)
    {
        if (_isLive || !_occupied || string.IsNullOrEmpty(label)) return;
        _statusLabel.Text = $"{_statusLabel.Text} · [{label}]";
        if (color.A > 0)
        {
            _statusLabel.AddThemeColorOverride("font_color", color);
        }
    }

    public void BindBattleUnit(BattleUnit unit)
    {
        _occupied = true;
        _isLive = true;
        _isDead = !unit.IsAlive;
        _isGuardBroken = unit.IsAlive && unit.IsGuardBroken;
        _isStunned = unit.IsAlive && unit.StunRemaining > 0;
        RuntimeId = unit.RuntimeId;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;
        _statusLabel.Visible = false;
        _statusPillRow.Visible = true;

        _headerLabel.Text = unit.Name;
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(unit.Role)}]";
        _hpBar.MaxValue = unit.MaxHp;
        _hpBar.Value = unit.Hp;
        _shieldBar.Visible = unit.Shield > 0;
        _shieldBar.MaxValue = Math.Max(unit.MaxHp * 0.5, unit.Shield);
        _shieldBar.Value = unit.Shield;
        _hpText.Text = unit.IsAlive ? $"{(int)Math.Ceiling(unit.Hp)} / {(int)unit.MaxHp}" : "陣亡";
        _guardBar.MaxValue = unit.MaxGuard;
        _guardBar.Value = unit.Guard;
        _qiBar.MaxValue = unit.MaxQi;
        _qiBar.Value = unit.Qi;
        _actionBar.MaxValue = 100;
        _actionBar.Value = Math.Clamp(unit.ActionGauge, 0, 100);

        UpdateStatusPills(unit);

        _skillSummaryLabel.Text = $"{unit.EquippedActive.Name} / {unit.EquippedPassive.Name}";
        Modulate = unit.IsAlive ? Colors.White : new Color(0.50f, 0.50f, 0.54f, 0.72f);
        ApplyCardStyle();
    }

    private void UpdateStatusPills(BattleUnit unit)
    {
        var badges = new List<(string Text, Color Border, Color Bg)>();
        if (!unit.IsAlive)
        {
            badges.Add(("陣亡", Color.FromHtml("#718096"), Color.FromHtml("#23262E")));
        }
        else
        {
            if (unit.Shield > 0)
                badges.Add(($"盾{(int)Math.Ceiling(unit.Shield)}", ThemeHelper.QiCyan, Color.FromHtml("#162B38")));
            if (unit.StunRemaining > 0)
                badges.Add(("點穴", Color.FromHtml("#63B3ED"), Color.FromHtml("#1A2D42")));
            if (unit.IsGuardBroken)
                badges.Add(("破韌", Color.FromHtml("#F6AD55"), Color.FromHtml("#3A2816")));
            if (unit.BleedStacks > 0)
                badges.Add(($"流血×{unit.BleedStacks}", ThemeHelper.BleedRed, Color.FromHtml("#3B1C20")));
            if (unit.PoisonStacks > 0)
                badges.Add(($"劇毒×{unit.PoisonStacks}", Color.FromHtml("#68D391"), Color.FromHtml("#183024")));
            if (unit.InternalInjuryStacks > 0)
                badges.Add(($"內傷×{unit.InternalInjuryStacks}", Color.FromHtml("#F687B3"), Color.FromHtml("#351C2B")));
        }

        var sig = badges.Count == 0 ? "" : string.Join("|", badges.Select(b => b.Text));
        if (sig == _lastStatusSignature) return;
        _lastStatusSignature = sig;

        foreach (var child in _statusPillRow.GetChildren())
        {
            child.QueueFree();
        }

        foreach (var (text, border, bg) in badges)
        {
            var pill = new PanelContainer();
            pill.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bg, border, 1, 4, 3));
            var lbl = new Label { Text = text };
            lbl.AddThemeFontSizeOverride("font_size", 10);
            lbl.AddThemeColorOverride("font_color", border.Lightened(0.22f));
            pill.AddChild(lbl);
            _statusPillRow.AddChild(pill);
        }
    }

    public void PlayAttackLunge(bool facingRight)
    {
        if (!IsInsideTree()) return;
        if (_motionTween is not null && _motionTween.IsValid())
        {
            _motionTween.Kill();
            Position = _basePosition;
        }
        else
        {
            _basePosition = Position;
        }
        var offset = facingRight ? 18f : -18f;
        _motionTween = CreateTween();
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + offset, 0.09);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.11);
    }

    public void PlayHitFlash()
    {
        if (!IsInsideTree() || _isDead) return;
        var tween = CreateTween();
        Modulate = new Color(1.35f, 0.75f, 0.75f, 1f);
        tween.TweenProperty(this, "modulate", Colors.White, 0.18);
    }

    public void PlayGuardBreakShake()
    {
        if (!IsInsideTree() || _isDead) return;
        if (_motionTween is not null && _motionTween.IsValid())
        {
            _motionTween.Kill();
            Position = _basePosition;
        }
        else
        {
            _basePosition = Position;
        }
        _motionTween = CreateTween();
        _motionTween.TweenProperty(this, "position:x", _basePosition.X - 7f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + 7f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X - 4f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.05);

        var flash = CreateTween();
        Modulate = new Color(1.55f, 1.32f, 0.65f, 1f);
        flash.TweenProperty(this, "modulate", Colors.White, 0.24);
    }

    public void SpawnFloatingText(string text, Color color, bool large = false)
    {
        if (!IsInsideTree()) return;
        var lbl = new Label
        {
            Text = text,
            TopLevel = true,
            ZIndex = 30,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", large ? 19 : 15);
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        lbl.AddThemeConstantOverride("outline_size", 4);

        Vector2 localPos;
        if (large)
        {
            // Dedicated top band for synergy / reaction / guard-break tags (2 non-overlapping rows).
            var lane = _tagLane;
            _tagLane = (_tagLane + 1) % 2;
            var tagWidth = Math.Max(Size.X - 16f, 120f);
            lbl.CustomMinimumSize = new Vector2(tagWidth, 0);
            lbl.Size = new Vector2(tagWidth, 26f);
            localPos = new Vector2(8f, 8f + lane * 24f);
        }
        else
        {
            // Middle-lower clear band of the card (below bars/pills/skill text) to avoid collisions.
            var lane = _numLane;
            _numLane = (_numLane + 1) % 2;
            var colWidth = Math.Max(Size.X * 0.44f, 96f);
            var localX = (lane == 0) ? 10f : Math.Max(10f, Size.X - colWidth - 10f);
            var localY = lane == 0 ? Size.Y * 0.74f : Size.Y * 0.85f;
            lbl.CustomMinimumSize = new Vector2(colWidth, 0);
            lbl.Size = new Vector2(colWidth, 22f);
            localPos = new Vector2(localX, localY);
        }

        // TopLevel = true prevents PanelContainer from overriding Position/Size during layout sorting.
        lbl.GlobalPosition = GlobalPosition + localPos;
        AddChild(lbl);

        var duration = large ? 0.90 : 0.72;
        var rise = large ? 22f : 12f;
        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(lbl, "global_position:y", lbl.GlobalPosition.Y - rise, duration);
        tween.TweenProperty(lbl, "modulate:a", 0.0f, duration).SetDelay(0.2);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(lbl)) lbl.QueueFree();
        }));
    }

    private void ApplyCardStyle()
    {
        Color bg;
        Color border;
        int width;

        if (_selected)
        {
            bg = Color.FromHtml("#2B3445");
            border = ThemeHelper.GoldAccent;
            width = 3;
        }
        else if (!_occupied)
        {
            bg = Color.FromHtml("#171B22");
            border = Color.FromHtml("#2E3746");
            width = 1;
        }
        else if (_isLive && _isDead)
        {
            bg = Color.FromHtml("#15181F");
            border = Color.FromHtml("#39404E");
            width = 1;
        }
        else if (_isLive && _isGuardBroken)
        {
            bg = Color.FromHtml("#2A221A");
            border = Color.FromHtml("#F6AD55");
            width = 3;
        }
        else if (_isLive && _isStunned)
        {
            bg = Color.FromHtml("#1A2633");
            border = Color.FromHtml("#4FC3F7");
            width = 3;
        }
        else
        {
            bg = ThemeHelper.PanelBg;
            border = _teamBorder;
            width = 2;
        }

        AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bg, border, width, 8, 8));
    }
}
