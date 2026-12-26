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
    private bool _isDead;
    private int _tagLane;
    private int _numLane;
    private Vector2 _basePosition;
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
        root.AddThemeConstantOverride("separation", 4);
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

        _hpBar = ThemeHelper.CreateBar(_teamBorder, 14, 100);
        root.AddChild(_hpBar);

        _shieldBar = ThemeHelper.CreateBar(Color.FromHtml("#90CDF4"), 5, 100);
        _shieldBar.Value = 0;
        _shieldBar.Visible = false;
        root.AddChild(_shieldBar);

        _hpText = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Right };
        _hpText.AddThemeFontSizeOverride("font_size", 11);
        _hpText.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_hpText);

        _guardBar = ThemeHelper.CreateBar(ThemeHelper.GoldAccent, 7, 100);
        root.AddChild(_guardBar);

        _qiBar = ThemeHelper.CreateBar(ThemeHelper.QiCyan, 6, 100);
        root.AddChild(_qiBar);

        _actionBar = ThemeHelper.CreateBar(Color.FromHtml("#E2E8F0"), 4, 100);
        _actionBar.Value = 0;
        root.AddChild(_actionBar);

        _statusLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        _statusLabel.AddThemeColorOverride("font_color", ThemeHelper.BleedRed);
        root.AddChild(_statusLabel);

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
            Text = team == TeamSide.Player
                ? (row == 0 ? "前排空位\n(點選換位)" : "後排空位\n(點選換位)")
                : (row == 0 ? "前排空位" : "後排空位"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 13);
        _emptyLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(_emptyLabel);

        ApplyCardStyle();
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
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = false;
        _emptyLabel.Visible = true;
        ApplyCardStyle();
    }

    public void BindPrep(GameCatalog catalog, SlotAssignment slot, double statScale = 1.0)
    {
        _occupied = true;
        _isDead = false;
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;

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
        RuntimeId = null;
        Modulate = Colors.White;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;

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

    public void BindBattleUnit(BattleUnit unit)
    {
        _occupied = true;
        _isDead = !unit.IsAlive;
        RuntimeId = unit.RuntimeId;
        _contentBox.Visible = true;
        _emptyLabel.Visible = false;

        _headerLabel.Text = unit.Name;
        _roleBadge.Text = $"[{BattleSimulation.GetRoleDisplayName(unit.Role)}]";
        _hpBar.MaxValue = unit.MaxHp;
        _hpBar.Value = unit.Hp;
        _shieldBar.Visible = unit.Shield > 0;
        _shieldBar.MaxValue = Math.Max(unit.MaxHp * 0.5, unit.Shield);
        _shieldBar.Value = unit.Shield;
        _hpText.Text = unit.IsAlive ? $"{(int)Math.Ceiling(unit.Hp)} / {(int)unit.MaxHp}" : "重傷退場";
        _guardBar.MaxValue = unit.MaxGuard;
        _guardBar.Value = unit.Guard;
        _qiBar.MaxValue = unit.MaxQi;
        _qiBar.Value = unit.Qi;
        _actionBar.MaxValue = 100;
        _actionBar.Value = Math.Clamp(unit.ActionGauge, 0, 100);

        var tags = new List<string>();
        if (unit.Shield > 0) tags.Add($"盾{(int)Math.Ceiling(unit.Shield)}");
        if (unit.StunRemaining > 0) tags.Add("點穴!");
        if (unit.IsGuardBroken) tags.Add("破韌!");
        if (unit.BleedStacks > 0) tags.Add($"血x{unit.BleedStacks}");
        if (unit.PoisonStacks > 0) tags.Add($"毒x{unit.PoisonStacks}");
        if (unit.InternalInjuryStacks > 0) tags.Add($"內傷x{unit.InternalInjuryStacks}");
        _statusLabel.Text = tags.Count > 0 ? string.Join(" ", tags) : (unit.IsAlive ? "穩健" : "敗陣");
        _statusLabel.AddThemeColorOverride("font_color",
            unit.StunRemaining > 0 || unit.IsGuardBroken ? ThemeHelper.GoldAccent :
            unit.PoisonStacks > 0 ? Color.FromHtml("#9AE6B4") :
            unit.BleedStacks > 0 || unit.InternalInjuryStacks > 0 ? ThemeHelper.BleedRed :
            unit.Shield > 0 ? ThemeHelper.QiCyan :
            ThemeHelper.TextMuted);

        _skillSummaryLabel.Text = $"{unit.EquippedActive.Name} / {unit.EquippedPassive.Name}";
        Modulate = unit.IsAlive ? Colors.White : new Color(0.55f, 0.55f, 0.58f, 0.72f);
        ApplyCardStyle();
    }

    public void PlayAttackLunge(bool facingRight)
    {
        if (!IsInsideTree()) return;
        _basePosition = Position;
        var offset = facingRight ? 18f : -18f;
        var tween = CreateTween();
        tween.TweenProperty(this, "position:x", _basePosition.X + offset, 0.09);
        tween.TweenProperty(this, "position:x", _basePosition.X, 0.11);
    }

    public void PlayHitFlash()
    {
        if (!IsInsideTree() || _isDead) return;
        var tween = CreateTween();
        Modulate = new Color(1.35f, 0.75f, 0.75f, 1f);
        tween.TweenProperty(this, "modulate", Colors.White, 0.18);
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
            localPos = new Vector2(8f, 12f + lane * 26f);
        }
        else
        {
            // Dedicated lower band for damage / heal numbers (3 staggered rows x 2 columns).
            var lane = _numLane;
            _numLane = (_numLane + 1) % 3;
            var colWidth = Math.Max(Size.X * 0.44f, 96f);
            var localX = (lane % 2 == 0) ? 10f : Math.Max(10f, Size.X - colWidth - 10f);
            lbl.CustomMinimumSize = new Vector2(colWidth, 0);
            lbl.Size = new Vector2(colWidth, 22f);
            localPos = new Vector2(localX, 72f + lane * 28f);
        }

        // TopLevel = true prevents PanelContainer from overriding Position/Size during layout sorting.
        lbl.GlobalPosition = GlobalPosition + localPos;
        AddChild(lbl);

        var duration = large ? 0.90 : 0.72;
        var rise = large ? 22f : 18f;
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
        else
        {
            bg = ThemeHelper.PanelBg;
            border = _teamBorder;
            width = 2;
        }

        AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(bg, border, width, 8, 8));
    }
}
