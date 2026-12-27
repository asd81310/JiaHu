using Godot;

namespace JiaHu.Client;

public enum FeedbackTier
{
    Small,
    Medium,
    Large
}

public enum FloatingTextTier
{
    Subtle,
    Normal,
    Skill,
    HeavyCrit,
    KeyBanner
}

public partial class BattleFeedbackController : Node
{
    private const float TraumaDecayPerSec = 2.4f;
    private const float ZoomDecayPerSec = 0.14f;
    private const ulong FlashWindowUsec = 1_000_000;
    private static readonly Vector2 MaxShakeOffset = new(11f, 8f);

    public bool ReducedMotion { get; set; }

    private Control? _target;
    private Vector2 _restPos;
    private bool _hasActiveShake;
    private float _trauma;
    private float _zoomBoost;
    private float _shakeTime;
    private ulong _lastUsec;
    private ulong _hitStopUntilUsec;

    private ColorRect? _flashRect;
    private PanelContainer? _calloutPanel;
    private Label? _calloutLabel;
    private StyleBoxFlat? _calloutStyle;
    private Tween? _flashTween;
    private Tween? _calloutTween;

    private readonly ulong[] _flashTimestamps = new ulong[3];
    private int _flashWriteIndex;

    public bool IsHitStopped => _hitStopUntilUsec > 0 && Time.GetTicksUsec() < _hitStopUntilUsec;

    public void BindTarget(Control target)
    {
        _target = target;
        if (GodotObject.IsInstanceValid(target))
        {
            _restPos = target.Position;
        }
    }

    public void BindOverlay(ColorRect flashRect, PanelContainer calloutPanel, Label calloutLabel)
    {
        _flashRect = flashRect;
        _calloutPanel = calloutPanel;
        _calloutLabel = calloutLabel;
        _calloutStyle = ThemeHelper.MakeBox(Color.FromHtml("#1B2230") with { A = 0.94f }, ThemeHelper.GoldAccent, 2, 8, 6);
        _calloutPanel.AddThemeStyleboxOverride("panel", _calloutStyle);
        _flashRect.Visible = false;
        _calloutPanel.Visible = false;
    }

    public void TriggerTier(FeedbackTier tier, double speedMultiplier)
    {
        switch (tier)
        {
            case FeedbackTier.Small:
                AddTrauma(0.14f);
                break;
            case FeedbackTier.Medium:
                AddTrauma(0.36f);
                TriggerHitStop(0.045, speedMultiplier);
                break;
            case FeedbackTier.Large:
                AddTrauma(0.72f);
                TriggerHitStop(0.085, speedMultiplier, allowExtendIfActive: true);
                TriggerZoomPunch(0.016f);
                break;
        }
    }

    public void AddTrauma(float amount)
    {
        if (ReducedMotion || amount <= 0f) return;
        if (_trauma <= 0f)
        {
            _lastUsec = Time.GetTicksUsec();
            if (_target is not null && GodotObject.IsInstanceValid(_target))
            {
                _restPos = _target.Position;
            }
        }
        _trauma = Math.Min(1f, _trauma + amount);
    }

    public void TriggerZoomPunch(float extraScale = 0.018f)
    {
        if (ReducedMotion || extraScale <= 0f) return;
        if (_zoomBoost <= 0f && _trauma <= 0f)
        {
            _lastUsec = Time.GetTicksUsec();
        }
        _zoomBoost = Math.Min(0.035f, Math.Max(_zoomBoost, extraScale));
        if (_target is not null && GodotObject.IsInstanceValid(_target))
        {
            _target.PivotOffset = _target.Size * 0.5f;
            _target.Scale = Vector2.One * (1f + _zoomBoost);
        }
    }

    public void TriggerHitStop(double durationSeconds, double speedMultiplier, bool allowExtendIfActive = false)
    {
        if (ReducedMotion || durationSeconds <= 0.0) return;
        // Skip hit-stop at 4x turbo speed; halve at 2x so fast playback stays crisp.
        if (speedMultiplier >= 3.5) return;
        if (IsHitStopped && !allowExtendIfActive) return;

        var effective = speedMultiplier >= 1.9 ? durationSeconds * 0.5 : durationSeconds;
        var now = Time.GetTicksUsec();
        var deadline = now + (ulong)Math.Ceiling(effective * 1_000_000.0);
        if (deadline > _hitStopUntilUsec)
        {
            _hitStopUntilUsec = deadline;
        }
    }

    public void TriggerArenaFlash(Color color, float alpha = 0.20f, double duration = 0.22)
    {
        if (!IsInsideTree() || _flashRect is null || !GodotObject.IsInstanceValid(_flashRect)) return;

        // WCAG 2.3.1: keep large-area flashes at or under 3 per 1-second window.
        var now = Time.GetTicksUsec();
        var recentCount = 0;
        for (var i = 0; i < _flashTimestamps.Length; i++)
        {
            if (_flashTimestamps[i] > 0 && now - _flashTimestamps[i] < FlashWindowUsec)
                recentCount++;
        }
        if (recentCount >= 3) return;

        _flashTimestamps[_flashWriteIndex] = now;
        _flashWriteIndex = (_flashWriteIndex + 1) % _flashTimestamps.Length;

        if (_flashTween is not null && _flashTween.IsValid()) _flashTween.Kill();

        var effectiveAlpha = ReducedMotion ? Math.Min(alpha * 0.35f, 0.08f) : Math.Clamp(alpha, 0.04f, 0.30f);
        var effectiveDur = ReducedMotion ? Math.Min(duration, 0.16) : Math.Clamp(duration, 0.12, 0.36);

        _flashRect.Color = color with { A = effectiveAlpha };
        _flashRect.Modulate = Colors.White;
        _flashRect.Visible = true;

        _flashTween = CreateTween();
        _flashTween.SetIgnoreTimeScale(true);
        _flashTween.TweenProperty(_flashRect, "modulate:a", 0.0f, effectiveDur)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        _flashTween.TweenCallback(Callable.From(() =>
        {
            if (_flashRect is not null && GodotObject.IsInstanceValid(_flashRect))
                _flashRect.Visible = false;
        }));
    }

    public void ShowBattleCallout(string text, Color accentColor, Color bgColor, double holdSeconds = 0.85)
    {
        if (!IsInsideTree() || _calloutPanel is null || _calloutLabel is null) return;
        if (!GodotObject.IsInstanceValid(_calloutPanel) || !GodotObject.IsInstanceValid(_calloutLabel)) return;

        if (_calloutTween is not null && _calloutTween.IsValid()) _calloutTween.Kill();

        if (_calloutStyle is not null)
        {
            _calloutStyle.BgColor = bgColor with { A = 0.94f };
            _calloutStyle.BorderColor = accentColor;
        }
        _calloutLabel.Text = text;
        _calloutLabel.AddThemeColorOverride("font_color", accentColor.Lightened(0.20f));
        _calloutPanel.Modulate = Colors.White;
        _calloutPanel.Visible = true;

        _calloutTween = CreateTween();
        _calloutTween.SetIgnoreTimeScale(true);

        if (ReducedMotion)
        {
            _calloutPanel.Scale = Vector2.One;
            _calloutTween.TweenInterval(holdSeconds);
            _calloutTween.TweenProperty(_calloutPanel, "modulate:a", 0.0f, 0.22);
        }
        else
        {
            _calloutPanel.PivotOffset = _calloutPanel.Size * 0.5f;
            _calloutPanel.Scale = new Vector2(1.18f, 0.88f);
            _calloutTween.TweenProperty(_calloutPanel, "scale", Vector2.One, 0.16)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            _calloutTween.TweenInterval(holdSeconds);
            _calloutTween.TweenProperty(_calloutPanel, "modulate:a", 0.0f, 0.24)
                .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        }

        _calloutTween.TweenCallback(Callable.From(() =>
        {
            if (_calloutPanel is not null && GodotObject.IsInstanceValid(_calloutPanel))
            {
                _calloutPanel.Visible = false;
                _calloutPanel.Scale = Vector2.One;
                _calloutPanel.Modulate = Colors.White;
            }
        }));
    }

    public override void _Process(double _delta)
    {
        var now = Time.GetTicksUsec();
        if (_hitStopUntilUsec > 0 && now >= _hitStopUntilUsec)
        {
            _hitStopUntilUsec = 0;
        }

        if (_trauma <= 0f && _zoomBoost <= 0f) return;

        var dt = _lastUsec > 0 && now > _lastUsec
            ? (float)Math.Min((now - _lastUsec) / 1_000_000.0, 0.1)
            : 0.016f;
        _lastUsec = now;

        if (_target is null || !GodotObject.IsInstanceValid(_target))
        {
            _trauma = 0f;
            _zoomBoost = 0f;
            _hasActiveShake = false;
            return;
        }

        if (_trauma > 0f)
        {
            _trauma = Math.Max(0f, _trauma - TraumaDecayPerSec * dt);
            if (_trauma <= 0f)
            {
                if (_hasActiveShake)
                {
                    _target.Position = _restPos;
                    _hasActiveShake = false;
                }
            }
            else
            {
                _hasActiveShake = true;
                var shake = _trauma * _trauma;
                _shakeTime += dt * 36f;
                var sx = 0.6f * MathF.Sin(_shakeTime * 1.7f) + 0.4f * MathF.Sin(_shakeTime * 3.1f);
                var sy = 0.6f * MathF.Sin(_shakeTime * 2.3f) + 0.4f * MathF.Sin(_shakeTime * 4.3f);

                // Sakurai #103: change shake pattern by magnitude (small = vertical-dominant, large = XY).
                var ox = _trauma < 0.35f ? 0f : MaxShakeOffset.X * shake * sx;
                var oy = MaxShakeOffset.Y * shake * sy;
                _target.Position = _restPos + new Vector2(ox, oy);
            }
        }

        if (_zoomBoost > 0f)
        {
            _zoomBoost = Math.Max(0f, _zoomBoost - ZoomDecayPerSec * dt);
            _target.PivotOffset = _target.Size * 0.5f;
            _target.Scale = _zoomBoost <= 0f ? Vector2.One : Vector2.One * (1f + _zoomBoost);
        }
    }

    public void Reset()
    {
        _trauma = 0f;
        _zoomBoost = 0f;
        _hitStopUntilUsec = 0;

        if (_flashTween is not null && _flashTween.IsValid()) _flashTween.Kill();
        if (_calloutTween is not null && _calloutTween.IsValid()) _calloutTween.Kill();

        if (_target is not null && GodotObject.IsInstanceValid(_target))
        {
            if (_hasActiveShake)
            {
                _target.Position = _restPos;
                _hasActiveShake = false;
            }
            _target.Scale = Vector2.One;
        }

        if (_flashRect is not null && GodotObject.IsInstanceValid(_flashRect))
        {
            _flashRect.Visible = false;
            _flashRect.Modulate = Colors.White;
        }

        if (_calloutPanel is not null && GodotObject.IsInstanceValid(_calloutPanel))
        {
            _calloutPanel.Visible = false;
            _calloutPanel.Scale = Vector2.One;
            _calloutPanel.Modulate = Colors.White;
        }
    }

    public override void _ExitTree() => Reset();
}
