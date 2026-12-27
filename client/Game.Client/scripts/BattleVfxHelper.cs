using Godot;

namespace JiaHu.Client;

public static partial class BattleVfxHelper
{
    public static void PlayArenaShake(
        Control host,
        Control? target,
        ref Tween? activeTween,
        ref Vector2 restPos,
        float intensity = 5f,
        double duration = 0.16)
    {
        if (!host.IsInsideTree() || target is null || !GodotObject.IsInstanceValid(target)) return;
        if (activeTween is not null && activeTween.IsValid())
        {
            activeTween.Kill();
            target.Position = restPos;
        }
        else
        {
            restPos = target.Position;
        }

        var step = duration / 4.0;
        activeTween = host.CreateTween();
        activeTween.TweenProperty(target, "position", restPos + new Vector2(-intensity, intensity * 0.45f), step);
        activeTween.TweenProperty(target, "position", restPos + new Vector2(intensity, -intensity * 0.35f), step);
        activeTween.TweenProperty(target, "position", restPos + new Vector2(-intensity * 0.5f, -intensity * 0.25f), step);
        activeTween.TweenProperty(target, "position", restPos, step);
    }

    public static void SpawnWuxiaArc(
        Node host,
        Node2D fxLayer,
        Control fromCard,
        Control toCard,
        Color color,
        bool isHeavy = false,
        bool isSynergy = false)
    {
        if (!host.IsInsideTree() || !GodotObject.IsInstanceValid(fxLayer)) return;
        var p0 = fromCard.GlobalPosition + fromCard.Size * 0.5f;
        var p2 = toCard.GlobalPosition + toCard.Size * 0.5f;
        var delta = p2 - p0;
        var dist = Math.Max(delta.Length(), 40f);
        var mid = (p0 + p2) * 0.5f;

        var archLift = Math.Clamp(dist * (isHeavy ? 0.24f : (isSynergy ? 0.28f : 0.18f)), 32f, 130f);
        var p1 = new Vector2(mid.X, mid.Y - archLift);

        const int segments = 12;
        var points = new Vector2[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var t = i / (float)segments;
            var u = 1f - t;
            points[i] = u * u * p0 + 2f * u * t * p1 + t * t * p2;
        }

        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, 0.22f));
        curve.AddPoint(new Vector2(0.55f, 1.0f));
        curve.AddPoint(new Vector2(1.0f, 0.15f));

        var coreWidth = isHeavy ? 7.5f : (isSynergy ? 6.0f : 4.5f);
        var glowWidth = coreWidth * 2.4f;
        var duration = isHeavy ? 0.36 : 0.28;

        var glow = new Line2D
        {
            Points = points,
            Width = glowWidth,
            WidthCurve = curve,
            DefaultColor = color with { A = 0.28f },
            Antialiased = true,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round
        };
        var core = new Line2D
        {
            Points = points,
            Width = coreWidth,
            WidthCurve = curve,
            DefaultColor = color.Lightened(0.20f),
            Antialiased = true,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round
        };

        fxLayer.AddChild(glow);
        fxLayer.AddChild(core);

        var tween = host.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(core, "modulate:a", 0.0f, duration);
        tween.TweenProperty(core, "width", 1.0f, duration);
        tween.TweenProperty(glow, "modulate:a", 0.0f, duration);
        tween.TweenProperty(glow, "width", 2.0f, duration);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(glow)) glow.QueueFree();
            if (GodotObject.IsInstanceValid(core)) core.QueueFree();
        }));
    }

    public static void SpawnImpactBurst(Node host, Node2D fxLayer, Control targetCard, Color color, bool isGuardBreak = false)
    {
        if (!host.IsInsideTree() || !GodotObject.IsInstanceValid(fxLayer)) return;
        var center = targetCard.GlobalPosition + targetCard.Size * 0.5f;
        var burst = new ImpactBurstNode(color, isGuardBreak)
        {
            Position = center
        };
        fxLayer.AddChild(burst);

        var duration = isGuardBreak ? 0.32 : 0.24;
        var targetScale = isGuardBreak ? 1.45f : 1.15f;
        var tween = host.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(burst, "scale", Vector2.One * targetScale, duration).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        tween.TweenProperty(burst, "modulate:a", 0.0f, duration);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(burst)) burst.QueueFree();
        }));
    }

    private sealed partial class ImpactBurstNode(Color color, bool isGuardBreak) : Node2D
    {
        public override void _Draw()
        {
            var radius = isGuardBreak ? 34f : 22f;
            var ringWidth = isGuardBreak ? 3.5f : 2.2f;
            var coreCol = color.Lightened(0.32f);

            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 24, color with { A = 0.85f }, ringWidth, antialiased: true);

            var arm = isGuardBreak ? 42f : 26f;
            var thin = isGuardBreak ? 4.5f : 3.0f;
            DrawLine(new Vector2(-arm, -arm * 0.28f), new Vector2(arm, arm * 0.28f), coreCol, thin, antialiased: true);
            DrawLine(new Vector2(-arm * 0.28f, arm), new Vector2(arm * 0.28f, -arm), coreCol, thin, antialiased: true);

            var d = isGuardBreak ? 12f : 8f;
            var diamond = new[]
            {
                new Vector2(0, -d),
                new Vector2(d, 0),
                new Vector2(0, d),
                new Vector2(-d, 0)
            };
            DrawColoredPolygon(diamond, Colors.White with { A = 0.9f });
        }
    }
}
