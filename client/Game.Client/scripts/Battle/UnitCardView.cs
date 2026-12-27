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
    private PanelContainer _rowChip = null!;
    private Label _rowChipLabel = null!;
    private Label _roleBadge = null!;
    private Label _statusLabel = null!;
    private Label _prepTargetHintLabel = null!;
    private HFlowContainer _statusPillRow = null!;
    private RoleCrestOverlay _crestOverlay = null!;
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
    private RoleTemplate _role;
    private double _hpRatio = 1.0;
    private double _qiRatio;
    private double _actionRatio;
    private int _row;
    private int _lastRowChip = -1;
    private int _hpBarBucket = -1;
    private string _lastStatusSignature = "";
    private int _tagLane;
    private int _numLane;
    private int _hitSeq;
    private bool _hasActiveMotion;
    private Vector2 _basePosition;
    private StyleBoxFlat? _cardStyleBox;
    private int _lastStyleKey = int.MinValue;
    private Tween? _motionTween;
    private Tween? _flashTween;
    private Tween? _scaleTween;
    private readonly List<Label> _floatingLabels = [];
    private Color _teamBorder;

    public int ActiveFloatingLabelCount
    {
        get
        {
            PruneFloatingLabels();
            return _floatingLabels.Count;
        }
    }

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
        topRow.AddThemeConstantOverride("separation", 5);
        root.AddChild(topRow);

        _headerLabel = new Label
        {
            Text = "",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _headerLabel.AddThemeFontSizeOverride("font_size", 16);
        topRow.AddChild(_headerLabel);

        _rowChip = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        _rowChipLabel = new Label
        {
            Text = row == 0 ? "前" : "後",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _rowChipLabel.AddThemeFontSizeOverride("font_size", 10);
        _rowChip.AddChild(_rowChipLabel);
        topRow.AddChild(_rowChip);
        UpdateRowChip(row);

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
        _hpText.AddThemeFontSizeOverride("font_size", 12);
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

        _crestOverlay = new RoleCrestOverlay
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 48)
        };
        root.AddChild(_crestOverlay);

        _prepTargetHintLabel = new Label
        {
            Text = "",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = 8f,
            OffsetRight = -8f,
            OffsetTop = 1f,
            OffsetBottom = 17f
        };
        _prepTargetHintLabel.AddThemeFontSizeOverride("font_size", 11);
        _prepTargetHintLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _prepTargetHintLabel.AddThemeConstantOverride("outline_size", 2);
        _crestOverlay.AddChild(_prepTargetHintLabel);

        _skillSummaryLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _skillSummaryLabel.AddThemeFontSizeOverride("font_size", 11);
        _skillSummaryLabel.AddThemeColorOverride("font_color", Color.FromHtml("#BAC4D4"));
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
        _emptyLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted with { A = 0.45f });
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
        ResetTransientEffects();
        if (!isLive)
        {
            _isGuardBroken = false;
            _isStunned = false;
            _lastStatusSignature = "";
            UpdateHpBarBucket(0);
        }
        UpdateEmptyLabelText();
        _statusLabel.Visible = !isLive;
        _statusPillRow.Visible = isLive;
        if (isLive)
        {
            _prepTargetHintLabel.Visible = false;
            _prepTargetHintLabel.Text = "";
        }
        SyncCrestOverlay();
        ApplyCardStyle();
    }

    private void UpdateRowChip(int row)
    {
        _row = row;
        if (_lastRowChip == row) return;
        _lastRowChip = row;
        var isFront = row == 0;
        _rowChipLabel.Text = isFront ? "前" : "後";
        var accent = isFront ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan;
        var bg = isFront ? Color.FromHtml("#332917") : Color.FromHtml("#152A36");
        _rowChip.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bg, accent with { A = 0.72f }, 1, 3, 2));
        _rowChipLabel.AddThemeColorOverride("font_color", accent);
    }

    private void UpdateHpBarBucket(int bucket)
    {
        if (_hpBarBucket == bucket) return;
        _hpBarBucket = bucket;
        var fillColor = bucket switch
        {
            2 => Color.FromHtml("#FF5C5C"),
            1 => Team == TeamSide.Player ? Color.FromHtml("#ECC94B") : Color.FromHtml("#F6AD55"),
            _ => _teamBorder
        };
        ThemeHelper.UpdateBarFill(_hpBar, fillColor);
    }

    private void SyncCrestOverlay()
    {
        if (_crestOverlay is null) return;
        _crestOverlay.UpdateState(_role, Team, _isLive, _isDead, _qiRatio, _actionRatio);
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
        _hpRatio = 1.0;
        _qiRatio = 0.0;
        _actionRatio = 0.0;
        _row = Row;
        _lastStatusSignature = "";
        RuntimeId = null;
        ResetTransientEffects();
        _contentBox.Visible = false;
        _emptyLabel.Visible = true;
        _prepTargetHintLabel.Visible = false;
        _prepTargetHintLabel.Text = "";
        UpdateEmptyLabelText();
        UpdateHpBarBucket(0);
        ApplyCardStyle();
    }

    public void BindPrep(GameCatalog catalog, SlotAssignment slot, double statScale = 1.0)
    {
        _occupied = true;
        _isDead = false;
        _isGuardBroken = false;
        _isStunned = false;
        _role = slot.Role;
        _hpRatio = 1.0;
        _qiRatio = 0.2;
        _actionRatio = 0.0;
        _lastStatusSignature = "";
        RuntimeId = null;
        ZIndex = 0;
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
        UpdateRowChip(Row);
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(slot.Role)}]";
        _hpBar.MaxValue = maxHp;
        _hpBar.Value = maxHp;
        UpdateHpBarBucket(0);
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
        SyncCrestOverlay();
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
        _role = slot.Role;
        _hpRatio = 1.0;
        _qiRatio = 0.2;
        _actionRatio = 0.0;
        _lastStatusSignature = "";
        RuntimeId = null;
        ZIndex = 0;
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
        UpdateRowChip(Row);
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(slot.Role)}·{realm.Name}]";
        _hpBar.MaxValue = eff.MaxHp;
        _hpBar.Value = eff.MaxHp;
        UpdateHpBarBucket(0);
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
        SyncCrestOverlay();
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

    public void SetPrepTargetHint(string? text, Color color)
    {
        if (_isLive || !_occupied || string.IsNullOrWhiteSpace(text))
        {
            _prepTargetHintLabel.Text = "";
            _prepTargetHintLabel.Visible = false;
            return;
        }

        _prepTargetHintLabel.Text = text;
        _prepTargetHintLabel.TooltipText = text;
        _prepTargetHintLabel.AddThemeColorOverride("font_color", color.A > 0 ? color : ThemeHelper.QiCyan);
        _prepTargetHintLabel.Visible = true;
    }

    public void BindBattleUnit(BattleUnit unit)
    {
        _occupied = true;
        _isLive = true;
        _isDead = !unit.IsAlive;
        _isGuardBroken = unit.IsAlive && unit.IsGuardBroken;
        _isStunned = unit.IsAlive && unit.StunRemaining > 0;
        _role = unit.Role;
        _hpRatio = unit.MaxHp > 0 ? Math.Clamp(unit.Hp / unit.MaxHp, 0.0, 1.0) : 0.0;
        _qiRatio = unit.MaxQi > 0 ? Math.Clamp(unit.Qi / unit.MaxQi, 0.0, 1.0) : 0.0;
        _actionRatio = Math.Clamp(unit.ActionGauge / 100.0, 0.0, 1.0);
        RuntimeId = unit.RuntimeId;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;
        _statusLabel.Visible = false;
        _statusPillRow.Visible = true;

        _headerLabel.Text = unit.Name;
        UpdateRowChip(unit.Row);
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(unit.Role)}]";
        _hpBar.MaxValue = unit.MaxHp;
        _hpBar.Value = unit.Hp;
        var bucket = !unit.IsAlive ? 0 : (_hpRatio <= 0.30 ? 2 : (_hpRatio <= 0.60 ? 1 : 0));
        UpdateHpBarBucket(bucket);
        _shieldBar.Visible = unit.Shield > 0;
        _shieldBar.MaxValue = Math.Max(unit.MaxHp * 0.5, unit.Shield);
        _shieldBar.Value = unit.Shield;
        _hpText.Text = unit.IsAlive
            ? $"{(int)Math.Ceiling(unit.Hp)} / {(int)unit.MaxHp} ({(int)Math.Round(_hpRatio * 100)}%)"
            : "陣亡";
        _guardBar.MaxValue = unit.MaxGuard;
        _guardBar.Value = unit.Guard;
        _qiBar.MaxValue = unit.MaxQi;
        _qiBar.Value = unit.Qi;
        _actionBar.MaxValue = 100;
        _actionBar.Value = Math.Clamp(unit.ActionGauge, 0, 100);

        UpdateStatusPills(unit);

        _skillSummaryLabel.Text = $"{unit.EquippedActive.Name} / {unit.EquippedPassive.Name}";
        Modulate = unit.IsAlive ? Colors.White : new Color(0.55f, 0.55f, 0.60f, 0.78f);
        SyncCrestOverlay();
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
            _statusPillRow.RemoveChild(child);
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

    private void PruneFloatingLabels()
    {
        for (var i = _floatingLabels.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_floatingLabels[i]))
            {
                _floatingLabels.RemoveAt(i);
            }
        }
    }

    public void ResetTransientEffects()
    {
        if (_motionTween is not null && _motionTween.IsValid()) _motionTween.Kill();
        if (_flashTween is not null && _flashTween.IsValid()) _flashTween.Kill();
        if (_scaleTween is not null && _scaleTween.IsValid()) _scaleTween.Kill();
        if (_hasActiveMotion)
        {
            Position = _basePosition;
            _hasActiveMotion = false;
        }

        foreach (var lbl in _floatingLabels)
        {
            if (GodotObject.IsInstanceValid(lbl))
            {
                lbl.GetParent()?.RemoveChild(lbl);
                lbl.QueueFree();
            }
        }
        _floatingLabels.Clear();
        _tagLane = 0;
        _numLane = 0;
        Scale = Vector2.One;
        ZIndex = 0;
        Modulate = (_isLive && _isDead) ? new Color(0.55f, 0.55f, 0.60f, 0.78f) : Colors.White;
    }

    public override void _ExitTree() => ResetTransientEffects();

    public void PlayAttackLunge(bool facingRight, bool reducedMotion = false)
    {
        if (!IsInsideTree()) return;
        if (_motionTween is not null && _motionTween.IsValid())
        {
            _motionTween.Kill();
            if (_hasActiveMotion) Position = _basePosition;
        }
        else
        {
            _basePosition = Position;
        }
        _hasActiveMotion = true;

        if (reducedMotion)
        {
            var softOffset = facingRight ? 8f : -8f;
            _motionTween = CreateTween();
            _motionTween.SetIgnoreTimeScale(true);
            _motionTween.TweenProperty(this, "position:x", _basePosition.X + softOffset, 0.08);
            _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.10);
            _motionTween.TweenCallback(Callable.From(() =>
            {
                if (IsInstanceValid(this)) _hasActiveMotion = false;
            }));
            return;
        }

        // Sakurai motion principle: brief anticipation pullback -> snappy strike -> eased follow-through.
        ZIndex = 12;
        var dir = facingRight ? 1f : -1f;
        _motionTween = CreateTween();
        _motionTween.SetIgnoreTimeScale(true);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X - 4f * dir, 0.03)
            .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + 18f * dir, 0.05)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.12)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        _motionTween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(this))
            {
                ZIndex = 0;
                _hasActiveMotion = false;
            }
        }));
    }

    public void PlayHitFlash(bool heavy = false, bool reducedMotion = false) =>
        PlayElementalFlash(
            heavy ? new Color(1.45f, 0.82f, 0.62f, 1f) : new Color(1.30f, 0.72f, 0.72f, 1f),
            heavy,
            reducedMotion);

    public void PlayElementalFlash(Color tint, bool heavy = false, bool reducedMotion = false)
    {
        if (!IsInsideTree() || _isDead) return;
        if (_flashTween is not null && _flashTween.IsValid()) _flashTween.Kill();
        _flashTween = CreateTween();
        _flashTween.SetIgnoreTimeScale(true);

        if (reducedMotion)
        {
            Modulate = tint.Lerp(Colors.White, 0.65f);
            _flashTween.TweenProperty(this, "modulate", Colors.White, 0.16);
            return;
        }

        Modulate = tint;
        _flashTween.TweenProperty(this, "modulate", Colors.White, heavy ? 0.22 : 0.17);

        if (_scaleTween is not null && _scaleTween.IsValid()) _scaleTween.Kill();
        PivotOffset = Size * 0.5f;
        Scale = heavy ? new Vector2(1.08f, 0.92f) : new Vector2(1.04f, 0.96f);
        _scaleTween = CreateTween();
        _scaleTween.SetIgnoreTimeScale(true);
        _scaleTween.TweenProperty(this, "scale", Vector2.One, heavy ? 0.18 : 0.14)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
    }

    public void PlayInterceptBrace(bool facingRight, bool reducedMotion = false)
    {
        if (!IsInsideTree() || _isDead) return;
        PlayElementalFlash(new Color(0.85f, 1.32f, 1.48f, 1f), heavy: false, reducedMotion);
        if (reducedMotion) return;

        if (_motionTween is not null && _motionTween.IsValid())
        {
            _motionTween.Kill();
            if (_hasActiveMotion) Position = _basePosition;
        }
        else
        {
            _basePosition = Position;
        }
        _hasActiveMotion = true;
        var dir = facingRight ? 1f : -1f;
        _motionTween = CreateTween();
        _motionTween.SetIgnoreTimeScale(true);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + 7f * dir, 0.05)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.12)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        _motionTween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(this)) _hasActiveMotion = false;
        }));
    }

    public void PlayGuardBreakShake(bool reducedMotion = false)
    {
        if (!IsInsideTree() || _isDead) return;
        if (_flashTween is not null && _flashTween.IsValid()) _flashTween.Kill();
        _flashTween = CreateTween();
        _flashTween.SetIgnoreTimeScale(true);
        Modulate = reducedMotion ? new Color(1.15f, 1.08f, 0.85f, 1f) : new Color(1.55f, 1.32f, 0.65f, 1f);
        _flashTween.TweenProperty(this, "modulate", Colors.White, 0.24);
        if (reducedMotion) return;

        if (_motionTween is not null && _motionTween.IsValid())
        {
            _motionTween.Kill();
            if (_hasActiveMotion) Position = _basePosition;
        }
        else
        {
            _basePosition = Position;
        }
        _hasActiveMotion = true;
        ZIndex = 10;
        _motionTween = CreateTween();
        _motionTween.SetIgnoreTimeScale(true);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X - 8f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + 7f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X - 4f, 0.04);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X + 2f, 0.03);
        _motionTween.TweenProperty(this, "position:x", _basePosition.X, 0.04);
        _motionTween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(this))
            {
                ZIndex = 0;
                _hasActiveMotion = false;
            }
        }));
    }

    public void SpawnFloatingText(string text, Color color, bool large = false) =>
        SpawnFloatingText(text, color, large ? FloatingTextTier.KeyBanner : FloatingTextTier.Normal);

    public void SpawnFloatingText(string text, Color color, FloatingTextTier tier)
    {
        if (!IsInsideTree()) return;
        PruneFloatingLabels();
        while (_floatingLabels.Count >= 6)
        {
            var oldest = _floatingLabels[0];
            _floatingLabels.RemoveAt(0);
            if (GodotObject.IsInstanceValid(oldest))
            {
                oldest.GetParent()?.RemoveChild(oldest);
                oldest.QueueFree();
            }
        }

        var (fontSize, outlineSize, popScale, rise, duration, isTopBand) = tier switch
        {
            FloatingTextTier.Subtle => (13, 3, 1.10f, 14f, 0.62, false),
            FloatingTextTier.Normal => (15, 4, 1.22f, 18f, 0.74, false),
            FloatingTextTier.Skill => (17, 4, 1.34f, 22f, 0.84, false),
            FloatingTextTier.HeavyCrit => (21, 5, 1.56f, 28f, 0.96, true),
            FloatingTextTier.KeyBanner => (20, 5, 1.46f, 24f, 1.00, true),
            _ => (15, 4, 1.22f, 18f, 0.74, false)
        };

        var lbl = new Label
        {
            Text = text,
            TopLevel = true,
            ZIndex = isTopBand ? 34 : 30,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        lbl.AddThemeConstantOverride("outline_size", outlineSize);

        Vector2 localPos;
        if (isTopBand)
        {
            var lane = _tagLane;
            _tagLane = (_tagLane + 1) % 2;
            var tagWidth = Math.Max(Size.X - 16f, 120f);
            lbl.CustomMinimumSize = new Vector2(tagWidth, 0);
            lbl.Size = new Vector2(tagWidth, 28f);
            var baseY = tier == FloatingTextTier.HeavyCrit ? 22f : 8f;
            var clampedY = Math.Clamp(baseY + lane * 24f, 8f, Math.Max(14f, Size.Y * 0.36f));
            localPos = new Vector2(8f, clampedY);
        }
        else
        {
            var lane = _numLane;
            _numLane = (_numLane + 1) % 2;
            var jitter = ((_hitSeq++ % 3) - 1) * 6f;
            var colWidth = Math.Max(Size.X * 0.44f, 96f);
            var maxX = Math.Max(10f, Size.X - colWidth - 10f);
            var baseX = (lane == 0) ? 10f : maxX;
            var localX = Math.Clamp(baseX + jitter, 10f, maxX);
            var localY = Math.Clamp(Size.Y * (lane == 0 ? 0.50f : 0.62f), 64f, Math.Max(68f, Size.Y - 62f));
            lbl.CustomMinimumSize = new Vector2(colWidth, 0);
            lbl.Size = new Vector2(colWidth, 24f);
            localPos = new Vector2(localX, localY);
        }

        // TopLevel = true prevents PanelContainer from overriding Position/Size during layout sorting.
        lbl.GlobalPosition = GlobalPosition + localPos;
        lbl.PivotOffset = lbl.Size * 0.5f;
        lbl.Scale = new Vector2(popScale, popScale);
        AddChild(lbl);
        _floatingLabels.Add(lbl);

        var tween = lbl.CreateTween();
        tween.SetIgnoreTimeScale(true);
        tween.SetParallel(true);
        tween.TweenProperty(lbl, "scale", Vector2.One, 0.16).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tween.TweenProperty(lbl, "global_position:y", lbl.GlobalPosition.Y - rise, duration);
        tween.TweenProperty(lbl, "modulate:a", 0.0f, Math.Max(0.24, duration - 0.24)).SetDelay(0.24);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            _floatingLabels.Remove(lbl);
            if (IsInstanceValid(lbl)) lbl.QueueFree();
        }));
    }

    private void ApplyCardStyle()
    {
        var stateCode = _selected ? 1
            : (!_occupied ? 2
            : (_isLive && _isDead ? 3
            : (_isLive && _isGuardBroken ? 4
            : (_isLive && _isStunned ? 5
            : (_isLive && _hpRatio <= 0.30 ? 6 : 7)))));
        var isReadyGlow = _occupied && _isLive && !_isDead && !_selected && (_actionRatio >= 0.88 || _qiRatio >= 0.90);
        var styleKey = stateCode * 10 + (isReadyGlow ? 1 : 0);
        if (_cardStyleBox is not null && styleKey == _lastStyleKey) return;
        _lastStyleKey = styleKey;

        Color bg;
        Color border;
        int width;
        switch (stateCode)
        {
            case 1:
                bg = Color.FromHtml("#2B3445"); border = ThemeHelper.GoldAccent; width = 3; break;
            case 2:
                bg = Color.FromHtml("#13171D"); border = Color.FromHtml("#232A35"); width = 1; break;
            case 3:
                bg = Color.FromHtml("#15181F"); border = Color.FromHtml("#39404E"); width = 1; break;
            case 4:
                bg = Color.FromHtml("#2A221A"); border = Color.FromHtml("#F6AD55"); width = 3; break;
            case 5:
                bg = Color.FromHtml("#1A2633"); border = Color.FromHtml("#4FC3F7"); width = 3; break;
            case 6:
                bg = Color.FromHtml("#2B1A1E"); border = Color.FromHtml("#FF5C5C"); width = 2; break;
            default:
                bg = ThemeHelper.PanelBg; border = _teamBorder; width = 2; break;
        }

        if (isReadyGlow)
        {
            border = border.Lerp(ThemeHelper.GoldAccent, 0.35f);
        }

        if (_cardStyleBox is null)
        {
            _cardStyleBox = ThemeHelper.MakeBox(bg, border, width, 8, 8);
            AddThemeStyleboxOverride("panel", _cardStyleBox);
        }
        else
        {
            _cardStyleBox.BgColor = bg;
            _cardStyleBox.BorderColor = border;
            _cardStyleBox.BorderWidthLeft = width;
            _cardStyleBox.BorderWidthRight = width;
            _cardStyleBox.BorderWidthTop = width;
            _cardStyleBox.BorderWidthBottom = width;
        }
    }

    private sealed partial class RoleCrestOverlay : Control
    {
        private RoleTemplate _role;
        private TeamSide _team;
        private bool _isLive;
        private bool _isDead;
        private double _qiRatio;
        private double _actionRatio;

        public void UpdateState(RoleTemplate role, TeamSide team, bool isLive, bool isDead, double qiRatio, double actionRatio)
        {
            var wasReady = _isLive && !_isDead && (_qiRatio >= 0.80 || _actionRatio >= 0.90);
            var isReady = isLive && !isDead && (qiRatio >= 0.80 || actionRatio >= 0.90);
            var wasSheen = _isLive && !_isDead && _actionRatio >= 0.85;
            var isSheen = isLive && !isDead && actionRatio >= 0.85;

            var changed = _role != role || _team != team || _isLive != isLive || _isDead != isDead
                || wasReady != isReady || wasSheen != isSheen;

            _role = role;
            _team = team;
            _isLive = isLive;
            _isDead = isDead;
            _qiRatio = qiRatio;
            _actionRatio = actionRatio;

            if (changed) QueueRedraw();
        }

        public override void _Draw()
        {
            var w = Size.X;
            var h = Size.Y;
            if (w < 40f || h < 24f) return;

            var center = new Vector2(w * 0.5f, h * 0.5f);
            var radius = Math.Clamp(Math.Min(w * 0.16f, h * 0.40f), 16f, 34f);

            var teamAccent = _team == TeamSide.Player ? ThemeHelper.PlayerAccent : ThemeHelper.EnemyAccent;
            var roleTint = _role switch
            {
                RoleTemplate.Vanguard => ThemeHelper.GoldAccent,
                RoleTemplate.Striker => Color.FromHtml("#F56565"),
                RoleTemplate.Assassin => Color.FromHtml("#B794F4"),
                RoleTemplate.Support => ThemeHelper.QiCyan,
                _ => ThemeHelper.GoldAccent
            };
            var crestColor = teamAccent.Lerp(roleTint, 0.45f);
            var alpha = _isDead ? 0.10f : ((_isLive && (_qiRatio >= 0.80 || _actionRatio >= 0.90)) ? 0.42f : 0.26f);
            var stroke = crestColor with { A = alpha };
            var fill = crestColor with { A = alpha * 0.22f };

            // Subtle horizontal ink rule and corner tick marks for wuxia plaque framing
            var ruleColor = ThemeHelper.BorderSubtle with { A = _isDead ? 0.18f : 0.42f };
            var ruleY = center.Y;
            var innerGap = radius + 16f;
            if (w * 0.5f - innerGap > 14f)
            {
                DrawLine(new Vector2(10f, ruleY), new Vector2(center.X - innerGap, ruleY), ruleColor, 1f, antialiased: true);
                DrawLine(new Vector2(center.X + innerGap, ruleY), new Vector2(w - 10f, ruleY), ruleColor, 1f, antialiased: true);
            }

            var tick = 7f;
            var tickCol = crestColor with { A = _isDead ? 0.10f : 0.28f };
            // Top-left & top-right corner ticks
            DrawLine(new Vector2(4f, 4f), new Vector2(4f + tick, 4f), tickCol, 1f);
            DrawLine(new Vector2(4f, 4f), new Vector2(4f, 4f + tick), tickCol, 1f);
            DrawLine(new Vector2(w - 4f, 4f), new Vector2(w - 4f - tick, 4f), tickCol, 1f);
            DrawLine(new Vector2(w - 4f, 4f), new Vector2(w - 4f, 4f + tick), tickCol, 1f);
            // Bottom-left & bottom-right corner ticks
            DrawLine(new Vector2(4f, h - 4f), new Vector2(4f + tick, h - 4f), tickCol, 1f);
            DrawLine(new Vector2(4f, h - 4f), new Vector2(4f, h - 4f - tick), tickCol, 1f);
            DrawLine(new Vector2(w - 4f, h - 4f), new Vector2(w - 4f - tick, h - 4f), tickCol, 1f);
            DrawLine(new Vector2(w - 4f, h - 4f), new Vector2(w - 4f, h - 4f - tick), tickCol, 1f);

            // Subtle inner diagonal highlight sheen when about to act
            if (_isLive && !_isDead && _actionRatio >= 0.85)
            {
                var sheenCol = ThemeHelper.GoldAccent with { A = 0.08f };
                var band = w * 0.22f;
                var sheenPoly = new[]
                {
                    new Vector2(center.X - band * 0.8f, 0f),
                    new Vector2(center.X - band * 0.1f, 0f),
                    new Vector2(center.X + band * 0.5f, h),
                    new Vector2(center.X - band * 0.2f, h)
                };
                DrawColoredPolygon(sheenPoly, sheenCol);
            }

            // Procedural Role Emblem
            switch (_role)
            {
                case RoleTemplate.Vanguard:
                    DrawVanguardShield(center, radius, stroke, fill);
                    break;
                case RoleTemplate.Striker:
                    DrawStrikerBlades(center, radius, stroke, fill);
                    break;
                case RoleTemplate.Assassin:
                    DrawAssassinCrescents(center, radius, stroke);
                    break;
                case RoleTemplate.Support:
                    DrawSupportLotus(center, radius, stroke, fill);
                    break;
                default:
                    DrawArc(center, radius * 0.8f, 0f, Mathf.Tau, 24, stroke, 1.8f, antialiased: true);
                    break;
            }
        }

        private void DrawVanguardShield(Vector2 c, float r, Color stroke, Color fill)
        {
            var pts = new[]
            {
                c + new Vector2(0f, -r),
                c + new Vector2(r * 0.82f, -r * 0.62f),
                c + new Vector2(r * 0.72f, r * 0.25f),
                c + new Vector2(0f, r),
                c + new Vector2(-r * 0.72f, r * 0.25f),
                c + new Vector2(-r * 0.82f, -r * 0.62f)
            };
            DrawColoredPolygon(pts, fill);
            for (var i = 0; i < pts.Length; i++)
            {
                DrawLine(pts[i], pts[(i + 1) % pts.Length], stroke, 2.0f, antialiased: true);
            }
            // Central vertical rib
            DrawLine(c + new Vector2(0f, -r * 0.72f), c + new Vector2(0f, r * 0.78f), stroke, 1.6f, antialiased: true);
        }

        private void DrawStrikerBlades(Vector2 c, float r, Color stroke, Color fill)
        {
            // Diamond spearhead backdrop
            var d = r * 0.56f;
            var diamond = new[]
            {
                c + new Vector2(0f, -d),
                c + new Vector2(d, 0f),
                c + new Vector2(0f, d),
                c + new Vector2(-d, 0f)
            };
            DrawColoredPolygon(diamond, fill);
            for (var i = 0; i < diamond.Length; i++)
            {
                DrawLine(diamond[i], diamond[(i + 1) % diamond.Length], stroke with { A = stroke.A * 0.85f }, 1.4f, antialiased: true);
            }
            // Crossed blades
            DrawLine(c + new Vector2(-r * 0.88f, -r * 0.88f), c + new Vector2(r * 0.88f, r * 0.88f), stroke, 2.3f, antialiased: true);
            DrawLine(c + new Vector2(r * 0.88f, -r * 0.88f), c + new Vector2(-r * 0.88f, r * 0.88f), stroke, 2.3f, antialiased: true);
            // Cross guards near handles
            DrawLine(c + new Vector2(-r * 0.58f, r * 0.28f), c + new Vector2(-r * 0.28f, r * 0.58f), stroke, 1.8f, antialiased: true);
            DrawLine(c + new Vector2(r * 0.58f, r * 0.28f), c + new Vector2(r * 0.28f, r * 0.58f), stroke, 1.8f, antialiased: true);
        }

        private void DrawAssassinCrescents(Vector2 c, float r, Color stroke)
        {
            // Twin crescent dagger arcs
            DrawArc(c + new Vector2(-r * 0.18f, 0f), r * 0.86f, Mathf.Pi * 0.65f, Mathf.Pi * 1.42f, 20, stroke, 2.4f, antialiased: true);
            DrawArc(c + new Vector2(r * 0.18f, 0f), r * 0.86f, -Mathf.Pi * 0.35f, Mathf.Pi * 0.42f, 20, stroke, 2.4f, antialiased: true);
            // Angled central needle
            DrawLine(c + new Vector2(-r * 0.42f, r * 0.68f), c + new Vector2(r * 0.42f, -r * 0.68f), stroke with { A = stroke.A * 0.9f }, 1.6f, antialiased: true);
            DrawCircle(c, 2.8f, stroke);
        }

        private void DrawSupportLotus(Vector2 c, float r, Color stroke, Color fill)
        {
            DrawArc(c, r * 0.84f, 0f, Mathf.Tau, 28, stroke with { A = stroke.A * 0.72f }, 1.5f, antialiased: true);
            // Four directional lotus petals
            var pr = r * 0.42f;
            var offset = r * 0.42f;
            var dirs = new[]
            {
                new Vector2(0f, -offset),
                new Vector2(offset, 0f),
                new Vector2(0f, offset),
                new Vector2(-offset, 0f)
            };
            foreach (var dir in dirs)
            {
                var p = c + dir;
                DrawCircle(p, pr * 0.68f, fill);
                DrawArc(p, pr * 0.68f, 0f, Mathf.Tau, 18, stroke, 1.6f, antialiased: true);
            }
            // Inner taiji core dot
            DrawCircle(c, 3.5f, stroke);
        }
    }
}
