using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;

namespace JiaHu.Client;

public partial class BattleCommanderHud : PanelContainer
{
    public event Action? PauseToggleRequested;
    public event Action<double>? SpeedSelected;
    public event Action? SkipRequested;
    public event Action<StanceType>? StanceRequested;
    public event Action<CommanderSkillType>? UltimateRequested;
    public event Action<bool>? ReducedMotionToggled;
    public event Action<bool>? MuteToggled;

    private Button _pauseBtn = null!;
    private Button _spd1Btn = null!;
    private Button _spd2Btn = null!;
    private Button _spd4Btn = null!;
    private Button _skipBtn = null!;
    private Button _stanceAssaultBtn = null!;
    private Button _stanceGuardBtn = null!;
    private Button _stanceSpreadBtn = null!;
    private ProgressBar _momentumBar = null!;
    private Label _momentumLabel = null!;
    private Button _cmdSwordsBtn = null!;
    private Button _cmdBellBtn = null!;
    private Button _reducedMotionBtn = null!;
    private Button _muteAudioBtn = null!;

    private StyleBoxFlat _cmdSwordsStyle = null!;
    private StyleBoxFlat _cmdBellStyle = null!;
    private StyleBoxFlat _stanceAssaultStyle = null!;
    private StyleBoxFlat _stanceGuardStyle = null!;
    private StyleBoxFlat _stanceSpreadStyle = null!;

    private bool _wasMomentumReady;
    private bool _lastUltVisualState;
    private Tween? _ultReadyTween;

    public void Initialize()
    {
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        AddChild(bar);

        _pauseBtn = new Button { Text = "暫停", TooltipText = "暫停／繼續演武（空白鍵）" };
        _pauseBtn.Pressed += OnPausePressed;
        bar.AddChild(_pauseBtn);

        _spd1Btn = new Button { Text = "1x", TooltipText = "1倍速演武（按鍵 1）" };
        _spd2Btn = new Button { Text = "2x", TooltipText = "2倍速演武（按鍵 2）" };
        _spd4Btn = new Button { Text = "4x", TooltipText = "4倍速演武（按鍵 3）" };
        _spd1Btn.Pressed += OnSpd1Pressed;
        _spd2Btn.Pressed += OnSpd2Pressed;
        _spd4Btn.Pressed += OnSpd4Pressed;
        bar.AddChild(_spd1Btn);
        bar.AddChild(_spd2Btn);
        bar.AddChild(_spd4Btn);

        _skipBtn = new Button { Text = "跳過結算", TooltipText = "立即模擬至本場演武結束" };
        _skipBtn.Pressed += OnSkipPressed;
        bar.AddChild(_skipBtn);

        bar.AddChild(new VSeparator());

        _stanceAssaultBtn = new Button
        {
            Text = "鋒矢強攻",
            TooltipText = $"[Q] {BattleSimulation.GetStanceEffectSummary(StanceType.Assault)}"
        };
        _stanceGuardBtn = new Button
        {
            Text = "龜甲守禦",
            TooltipText = $"[W] {BattleSimulation.GetStanceEffectSummary(StanceType.Guard)}"
        };
        _stanceSpreadBtn = new Button
        {
            Text = "散陣避鋒",
            TooltipText = $"[E] {BattleSimulation.GetStanceEffectSummary(StanceType.Spread)}"
        };
        _stanceAssaultStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceGuardStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceSpreadStyle = ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8);
        _stanceAssaultBtn.AddThemeStyleboxOverride("normal", _stanceAssaultStyle);
        _stanceGuardBtn.AddThemeStyleboxOverride("normal", _stanceGuardStyle);
        _stanceSpreadBtn.AddThemeStyleboxOverride("normal", _stanceSpreadStyle);
        _stanceAssaultBtn.Pressed += OnStanceAssaultPressed;
        _stanceGuardBtn.Pressed += OnStanceGuardPressed;
        _stanceSpreadBtn.Pressed += OnStanceSpreadPressed;
        bar.AddChild(_stanceAssaultBtn);
        bar.AddChild(_stanceGuardBtn);
        bar.AddChild(_stanceSpreadBtn);

        bar.AddChild(new VSeparator());

        const string momentumTooltip = "施展外功、觸發連攜、援護與承受傷害皆可累積氣勢；達 100% 時可施放掌門絕學（[R]萬劍歸宗 / [F]護山金鐘）";
        _momentumLabel = new Label
        {
            Text = "氣勢 0%",
            TooltipText = momentumTooltip,
            MouseFilter = MouseFilterEnum.Pass
        };
        bar.AddChild(_momentumLabel);
        _momentumBar = ThemeHelper.CreateBar(Color.FromHtml("#B794F4"), 16, 100);
        _momentumBar.CustomMinimumSize = new Vector2(105, 16);
        _momentumBar.Value = 0;
        _momentumBar.TooltipText = momentumTooltip;
        bar.AddChild(_momentumBar);

        _cmdSwordsStyle = ThemeHelper.MakeBox(Color.FromHtml("#2D2140"), Color.FromHtml("#B794F4"), 2, 6, 8);
        _cmdSwordsBtn = ThemeHelper.CreateAccentButton("萬劍歸宗", Color.FromHtml("#B794F4"), Color.FromHtml("#2D2140"), 14);
        _cmdSwordsBtn.AddThemeStyleboxOverride("normal", _cmdSwordsStyle);
        _cmdSwordsBtn.TooltipText = $"[R] {BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.TenThousandSwords)}";
        _cmdSwordsBtn.Pressed += OnCmdSwordsPressed;
        bar.AddChild(_cmdSwordsBtn);

        _cmdBellStyle = ThemeHelper.MakeBox(Color.FromHtml("#3A311E"), ThemeHelper.GoldAccent, 2, 6, 8);
        _cmdBellBtn = ThemeHelper.CreateAccentButton("護山金鐘", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 14);
        _cmdBellBtn.AddThemeStyleboxOverride("normal", _cmdBellStyle);
        _cmdBellBtn.TooltipText = $"[F] {BattleSimulation.GetCommanderSkillEffectSummary(CommanderSkillType.MountainBell)}";
        _cmdBellBtn.Pressed += OnCmdBellPressed;
        bar.AddChild(_cmdBellBtn);

        _reducedMotionBtn = new Button
        {
            Text = "減震護眼",
            ToggleMode = true,
            TooltipText = "開啟後停用鏡頭震動、頓幀與強烈閃光（無障礙選項）"
        };
        _reducedMotionBtn.Toggled += OnReducedMotionToggled;
        bar.AddChild(_reducedMotionBtn);

        _muteAudioBtn = new Button
        {
            Text = "音效",
            ToggleMode = true,
            TooltipText = "切換戰鬥音效靜音"
        };
        _muteAudioBtn.Toggled += OnMuteAudioToggled;
        bar.AddChild(_muteAudioBtn);

        UpdateSpeedAndPauseStyles(1.0, false);
        UpdateReducedMotionStyle(false);
        UpdateMuteButtonStyle(false);
        SetControlsEnabled(false);
    }

    public bool HandleBattleKeyInput(Key keycode, bool canAcceptInput)
    {
        if (!canAcceptInput) return false;
        switch (keycode)
        {
            case Key.Space:
                PauseToggleRequested?.Invoke();
                return true;
            case Key.Key1:
                SpeedSelected?.Invoke(1.0);
                return true;
            case Key.Key2:
                SpeedSelected?.Invoke(2.0);
                return true;
            case Key.Key3:
                SpeedSelected?.Invoke(4.0);
                return true;
            case Key.Q:
                StanceRequested?.Invoke(StanceType.Assault);
                return true;
            case Key.W:
                StanceRequested?.Invoke(StanceType.Guard);
                return true;
            case Key.E:
                StanceRequested?.Invoke(StanceType.Spread);
                return true;
            case Key.R:
                UltimateRequested?.Invoke(CommanderSkillType.TenThousandSwords);
                return true;
            case Key.F:
                UltimateRequested?.Invoke(CommanderSkillType.MountainBell);
                return true;
            default:
                return false;
        }
    }

    public void SetPauseText(bool paused) => _pauseBtn.Text = paused ? "繼續" : "暫停";

    public void SetControlsEnabled(bool enabled)
    {
        _pauseBtn.Disabled = !enabled;
        _spd1Btn.Disabled = !enabled;
        _spd2Btn.Disabled = !enabled;
        _spd4Btn.Disabled = !enabled;
        _skipBtn.Disabled = !enabled;
        _stanceAssaultBtn.Disabled = !enabled;
        _stanceGuardBtn.Disabled = !enabled;
        _stanceSpreadBtn.Disabled = !enabled;
        _cmdSwordsBtn.Disabled = true;
        _cmdBellBtn.Disabled = true;
    }

    public void UpdateTooltips(BattleSimulation sim)
    {
        _cmdSwordsBtn.TooltipText = $"[R] {sim.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.TenThousandSwords)}";
        _cmdBellBtn.TooltipText = $"[F] {sim.GetCommanderSkillPreview(TeamSide.Player, CommanderSkillType.MountainBell)}";
    }

    public void UpdateFromSimulation(BattleSimulation sim, bool reducedMotion, Action onUltimateBecameReady)
    {
        _momentumBar.Value = sim.PlayerMomentum;
        var canUlt = !sim.IsEnded && sim.PlayerMomentum >= 100.0;
        _momentumLabel.Text = canUlt ? "氣勢 滿（可施放絕學）" : $"氣勢 {(int)sim.PlayerMomentum}%";
        _momentumLabel.AddThemeColorOverride("font_color", canUlt ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);

        if (canUlt && !_wasMomentumReady)
        {
            onUltimateBecameReady();
            if (!reducedMotion)
            {
                if (_ultReadyTween is not null && _ultReadyTween.IsValid()) _ultReadyTween.Kill();
                _momentumBar.PivotOffset = _momentumBar.Size * 0.5f;
                _momentumBar.Scale = new Vector2(1.06f, 1.32f);
                _ultReadyTween = CreateTween();
                _ultReadyTween.SetIgnoreTimeScale(true);
                _ultReadyTween.TweenProperty(_momentumBar, "scale", Vector2.One, 0.24)
                    .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            }
        }
        _wasMomentumReady = canUlt;

        _cmdSwordsBtn.Disabled = !canUlt;
        _cmdBellBtn.Disabled = !canUlt;
        if (canUlt)
        {
            _lastUltVisualState = true;
            UpdateUltimatePulseOnly(reducedMotion);
        }
        else if (_lastUltVisualState)
        {
            _lastUltVisualState = false;
            _cmdSwordsStyle.BgColor = Color.FromHtml("#2D2140");
            _cmdSwordsStyle.BorderColor = Color.FromHtml("#B794F4");
            _cmdBellStyle.BgColor = Color.FromHtml("#3A311E");
            _cmdBellStyle.BorderColor = ThemeHelper.GoldAccent;
        }

        var cd = sim.PlayerStanceCooldown;
        var cdSuffix = cd > 0 ? $" ({cd:F1}s)" : "";
        _stanceAssaultBtn.Text = (sim.PlayerStance == StanceType.Assault ? "● " : "") + "鋒矢強攻" + cdSuffix;
        _stanceGuardBtn.Text = (sim.PlayerStance == StanceType.Guard ? "● " : "") + "龜甲守禦" + cdSuffix;
        _stanceSpreadBtn.Text = (sim.PlayerStance == StanceType.Spread ? "● " : "") + "散陣避鋒" + cdSuffix;

        UpdateStanceButtonHighlight(_stanceAssaultStyle, sim.PlayerStance == StanceType.Assault, ThemeHelper.EnemyAccent, Color.FromHtml("#3A1F23"));
        UpdateStanceButtonHighlight(_stanceGuardStyle, sim.PlayerStance == StanceType.Guard, ThemeHelper.GoldAccent, Color.FromHtml("#3B3019"));
        UpdateStanceButtonHighlight(_stanceSpreadStyle, sim.PlayerStance == StanceType.Spread, ThemeHelper.QiCyan, Color.FromHtml("#16303D"));

        var stanceDisabled = sim.IsEnded || cd > 0;
        _stanceAssaultBtn.Disabled = stanceDisabled || sim.PlayerStance == StanceType.Assault;
        _stanceGuardBtn.Disabled = stanceDisabled || sim.PlayerStance == StanceType.Guard;
        _stanceSpreadBtn.Disabled = stanceDisabled || sim.PlayerStance == StanceType.Spread;
    }

    public void UpdateUltimatePulseOnly(bool reducedMotion)
    {
        var pulse = reducedMotion
            ? 0.6f
            : 0.85f + 0.15f * (float)Math.Sin(Time.GetTicksMsec() * 0.008);
        _cmdSwordsStyle.BgColor = Color.FromHtml("#443063");
        _cmdSwordsStyle.BorderColor = Color.FromHtml("#D6BCFA").Lightened(pulse * 0.25f);
        _cmdBellStyle.BgColor = Color.FromHtml("#574620");
        _cmdBellStyle.BorderColor = ThemeHelper.GoldAccent.Lightened(pulse * 0.25f);
    }

    public void UpdateSpeedAndPauseStyles(double speedMultiplier, bool paused)
    {
        if (_pauseBtn is null || _spd1Btn is null || _spd2Btn is null || _spd4Btn is null) return;

        static void ApplySpeedStyle(Button btn, bool active)
        {
            var bg = active ? Color.FromHtml("#3B3019") : ThemeHelper.PanelAlt;
            var border = active ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle;
            var width = active ? 2 : 1;
            btn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, width, 6, 8));
            btn.AddThemeColorOverride("font_color", active ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);
        }

        ApplySpeedStyle(_spd1Btn, Math.Abs(speedMultiplier - 1.0) < 0.01);
        ApplySpeedStyle(_spd2Btn, Math.Abs(speedMultiplier - 2.0) < 0.01);
        ApplySpeedStyle(_spd4Btn, Math.Abs(speedMultiplier - 4.0) < 0.01);

        if (paused)
        {
            var amber = Color.FromHtml("#F6AD55");
            _pauseBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(Color.FromHtml("#3D2B17"), amber, 2, 6, 8));
            _pauseBtn.AddThemeColorOverride("font_color", amber);
        }
        else
        {
            _pauseBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            _pauseBtn.AddThemeColorOverride("font_color", ThemeHelper.TextMain);
        }
    }

    public void UpdateReducedMotionStyle(bool active)
    {
        if (_reducedMotionBtn is null) return;
        var bg = active ? Color.FromHtml("#1D383A") : ThemeHelper.PanelAlt;
        var border = active ? ThemeHelper.PlayerAccent : ThemeHelper.BorderSubtle;
        _reducedMotionBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, active ? 2 : 1, 6, 8));
        _reducedMotionBtn.AddThemeColorOverride("font_color", active ? ThemeHelper.PlayerAccent : ThemeHelper.TextMuted);
    }

    public void UpdateMuteButtonStyle(bool muted)
    {
        if (_muteAudioBtn is null) return;
        _muteAudioBtn.Text = muted ? "靜音" : "音效";
        var bg = muted ? Color.FromHtml("#332224") : ThemeHelper.PanelAlt;
        var border = muted ? ThemeHelper.EnemyAccent : ThemeHelper.BorderSubtle;
        _muteAudioBtn.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(bg, border, muted ? 2 : 1, 6, 8));
        _muteAudioBtn.AddThemeColorOverride("font_color", muted ? ThemeHelper.EnemyAccent : ThemeHelper.TextMuted);
    }

    public void ResetTransientState()
    {
        _wasMomentumReady = false;
        _lastUltVisualState = false;
        if (_ultReadyTween is not null && _ultReadyTween.IsValid()) _ultReadyTween.Kill();
        if (_momentumBar is not null && GodotObject.IsInstanceValid(_momentumBar))
            _momentumBar.Scale = Vector2.One;
    }

    private static void UpdateStanceButtonHighlight(StyleBoxFlat style, bool active, Color accent, Color activeBg)
    {
        style.BgColor = active ? activeBg : ThemeHelper.PanelAlt;
        style.BorderColor = active ? accent : ThemeHelper.BorderSubtle;
        var bw = active ? 2 : 1;
        style.BorderWidthLeft = bw;
        style.BorderWidthRight = bw;
        style.BorderWidthTop = bw;
        style.BorderWidthBottom = bw;
    }

    private void OnPausePressed() => PauseToggleRequested?.Invoke();
    private void OnSpd1Pressed() => SpeedSelected?.Invoke(1.0);
    private void OnSpd2Pressed() => SpeedSelected?.Invoke(2.0);
    private void OnSpd4Pressed() => SpeedSelected?.Invoke(4.0);
    private void OnSkipPressed() => SkipRequested?.Invoke();
    private void OnStanceAssaultPressed() => StanceRequested?.Invoke(StanceType.Assault);
    private void OnStanceGuardPressed() => StanceRequested?.Invoke(StanceType.Guard);
    private void OnStanceSpreadPressed() => StanceRequested?.Invoke(StanceType.Spread);
    private void OnCmdSwordsPressed() => UltimateRequested?.Invoke(CommanderSkillType.TenThousandSwords);
    private void OnCmdBellPressed() => UltimateRequested?.Invoke(CommanderSkillType.MountainBell);
    private void OnReducedMotionToggled(bool pressed) => ReducedMotionToggled?.Invoke(pressed);
    private void OnMuteAudioToggled(bool pressed) => MuteToggled?.Invoke(pressed);

    public override void _ExitTree()
    {
        if (_ultReadyTween is not null && _ultReadyTween.IsValid()) _ultReadyTween.Kill();
    }
}
