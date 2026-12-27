using Godot;
using JiaHu.Core.Models;

namespace JiaHu.Client;

public static partial class BattleVfxHelper
{
    private const int MaxActiveVfxNodes = 48;
    private static readonly Color InkOutline = Color.FromHtml("#0B0E14") with { A = 0.78f };

    public static void ClearLayer(Node2D? fxLayer)
    {
        if (fxLayer is null || !GodotObject.IsInstanceValid(fxLayer)) return;
        foreach (var child in fxLayer.GetChildren())
        {
            fxLayer.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static void EnforceVfxCap(Node2D fxLayer)
    {
        while (fxLayer.GetChildCount() >= MaxActiveVfxNodes)
        {
            var oldest = fxLayer.GetChild(0);
            fxLayer.RemoveChild(oldest);
            oldest.QueueFree();
        }
    }

    private static void AttachSelfDestructTween(Node2D root, Action<Tween> build, double cleanupDelay = 0.0)
    {
        var tween = root.CreateTween();
        tween.SetIgnoreTimeScale(true);
        build(tween);
        if (cleanupDelay > 0.0) tween.Chain().TweenInterval(cleanupDelay);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(root)) root.QueueFree();
        }));
    }

    private static Line2D MakeInkArc(Vector2[] points, float width, Curve curve, Color color) =>
        new()
        {
            Points = points,
            Width = width,
            WidthCurve = curve,
            DefaultColor = color,
            Antialiased = true,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round
        };

    public static void SpawnWuxiaArc(
        Node2D fxLayer,
        Control fromCard,
        Control toCard,
        Color color,
        bool isHeavy = false,
        bool isSynergy = false)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree()) return;
        if (!GodotObject.IsInstanceValid(fromCard) || !GodotObject.IsInstanceValid(toCard)) return;
        EnforceVfxCap(fxLayer);

        var p0 = fromCard.GlobalPosition + fromCard.Size * 0.5f;
        var p2 = toCard.GlobalPosition + toCard.Size * 0.5f;
        var dist = Math.Max((p2 - p0).Length(), 40f);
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

        var coreWidth = isHeavy ? 8.0f : (isSynergy ? 6.2f : 4.5f);
        var duration = isHeavy ? 0.36 : 0.28;

        var root = new Node2D();
        var glow = MakeInkArc(points, coreWidth * 2.4f, curve, color with { A = 0.28f });
        var ink = MakeInkArc(points, coreWidth + 3.2f, curve, InkOutline);
        var core = MakeInkArc(points, coreWidth, curve, color.Lightened(0.24f));
        root.AddChild(glow);
        root.AddChild(ink);
        root.AddChild(core);
        fxLayer.AddChild(root);

        AttachSelfDestructTween(root, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(core, "modulate:a", 0.0f, duration);
            tween.TweenProperty(core, "width", 1.0f, duration);
            tween.TweenProperty(ink, "modulate:a", 0.0f, duration);
            tween.TweenProperty(ink, "width", 2.0f, duration);
            tween.TweenProperty(glow, "modulate:a", 0.0f, duration);
            tween.TweenProperty(glow, "width", 2.0f, duration);
        });
    }

    public static void SpawnImpactBurst(Node2D fxLayer, Control targetCard, Color color, bool isGuardBreak = false)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(targetCard)) return;
        EnforceVfxCap(fxLayer);

        var burst = new ImpactBurstNode(color, isGuardBreak ? 1.38f : 1.0f)
        {
            Position = targetCard.GlobalPosition + targetCard.Size * 0.5f
        };
        fxLayer.AddChild(burst);

        var duration = isGuardBreak ? 0.30 : 0.22;
        var targetScale = isGuardBreak ? 1.42f : 1.15f;
        AttachSelfDestructTween(burst, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(burst, "scale", Vector2.One * targetScale, duration)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(burst, "modulate:a", 0.0f, duration);
        });
    }

    public static void SpawnHeavyStrikeBurst(Node2D fxLayer, Control targetCard, Color color)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(targetCard)) return;
        EnforceVfxCap(fxLayer);

        var burst = new ImpactBurstNode(color, 1.55f)
        {
            Position = targetCard.GlobalPosition + targetCard.Size * 0.5f
        };
        fxLayer.AddChild(burst);

        AttachSelfDestructTween(burst, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(burst, "scale", Vector2.One * 1.55f, 0.28)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tween.TweenProperty(burst, "modulate:a", 0.0f, 0.28);
        });
    }

    public static void SpawnGuardBreakShatter(Node2D fxLayer, Control targetCard)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(targetCard)) return;
        EnforceVfxCap(fxLayer);

        var node = new GuardBreakShatterNode
        {
            Position = targetCard.GlobalPosition + targetCard.Size * 0.5f
        };
        fxLayer.AddChild(node);

        AttachSelfDestructTween(node, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(node, "scale", Vector2.One * 1.80f, 0.36)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tween.TweenProperty(node, "modulate:a", 0.0f, 0.36).SetDelay(0.06);
        });
    }

    // Sakurai #056: flash -> elemental burst -> dark ink smoke ring settling out.
    public static void SpawnDetonationBurst(Node2D fxLayer, Control targetCard, Color color)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(targetCard)) return;
        EnforceVfxCap(fxLayer);

        var center = targetCard.GlobalPosition + targetCard.Size * 0.5f;
        var root = new Node2D { Position = center };

        var smoke = new SmokeRingNode { Scale = Vector2.One * 0.7f };
        var blast = new ImpactBurstNode(color, 1.45f) { Scale = Vector2.One * 0.85f };
        root.AddChild(smoke);
        root.AddChild(blast);
        fxLayer.AddChild(root);

        AttachSelfDestructTween(root, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(blast, "scale", Vector2.One * 1.65f, 0.24)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tween.TweenProperty(blast, "modulate:a", 0.0f, 0.26).SetDelay(0.05);
            tween.TweenProperty(smoke, "scale", Vector2.One * 2.05f, 0.40)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(smoke, "modulate:a", 0.0f, 0.34).SetDelay(0.08);
        });
    }

    public static void SpawnInterceptShield(Node2D fxLayer, Control protectorCard, Control? protectedCard = null)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(protectorCard)) return;
        EnforceVfxCap(fxLayer);

        var pCenter = protectorCard.GlobalPosition + protectorCard.Size * 0.5f;
        var root = new Node2D();
        if (protectedCard is not null && GodotObject.IsInstanceValid(protectedCard) && protectedCard != protectorCard)
        {
            var tCenter = protectedCard.GlobalPosition + protectedCard.Size * 0.5f;
            var link = new Line2D
            {
                Points = [pCenter, tCenter],
                Width = 4.0f,
                DefaultColor = ThemeHelper.QiCyan with { A = 0.85f },
                Antialiased = true
            };
            root.AddChild(link);
        }

        var shield = new ShieldArcNode { Position = pCenter };
        root.AddChild(shield);
        fxLayer.AddChild(root);

        AttachSelfDestructTween(root, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(shield, "scale", Vector2.One * 1.32f, 0.26)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            tween.TweenProperty(root, "modulate:a", 0.0f, 0.28).SetDelay(0.06);
        });
    }

    public static void SpawnTenThousandSwordsVolley(Node2D fxLayer, Control? originCard, IReadOnlyList<Control> enemyCards)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree()) return;
        var violet = Color.FromHtml("#B794F4");
        foreach (var ec in enemyCards)
        {
            if (!GodotObject.IsInstanceValid(ec)) continue;
            if (originCard is not null && GodotObject.IsInstanceValid(originCard))
            {
                SpawnWuxiaArc(fxLayer, originCard, ec, violet, isHeavy: true);
            }
            EnforceVfxCap(fxLayer);
            var rain = new SwordRainNode(violet)
            {
                Position = ec.GlobalPosition + ec.Size * 0.5f
            };
            fxLayer.AddChild(rain);
            AttachSelfDestructTween(rain, tween =>
            {
                tween.SetParallel(true);
                tween.TweenProperty(rain, "position:y", rain.Position.Y + 26f, 0.26)
                    .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
                tween.TweenProperty(rain, "modulate:a", 0.0f, 0.26).SetDelay(0.10);
            });
            SpawnHeavyStrikeBurst(fxLayer, ec, ThemeHelper.GoldAccent);
        }
    }

    public static void SpawnMountainBellDome(Node2D fxLayer, IReadOnlyList<Control> allyCards)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree()) return;
        var valid = allyCards.Where(GodotObject.IsInstanceValid).ToList();
        if (valid.Count == 0) return;

        var sum = Vector2.Zero;
        foreach (var c in valid) sum += c.GlobalPosition + c.Size * 0.5f;
        var center = sum / valid.Count;

        EnforceVfxCap(fxLayer);
        var dome = new BellDomeNode { Position = center };
        fxLayer.AddChild(dome);
        AttachSelfDestructTween(dome, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(dome, "scale", Vector2.One * 1.45f, 0.45)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tween.TweenProperty(dome, "modulate:a", 0.0f, 0.36).SetDelay(0.12);
        });

        foreach (var ally in valid)
        {
            SpawnImpactBurst(fxLayer, ally, ThemeHelper.GoldAccent, isGuardBreak: false);
        }
    }

    public static void SpawnStanceWave(Node2D fxLayer, IReadOnlyList<Control> allyCards, StanceType stance, Color accent)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree()) return;
        var valid = allyCards.Where(GodotObject.IsInstanceValid).ToList();
        if (valid.Count == 0) return;

        var sum = Vector2.Zero;
        foreach (var c in valid) sum += c.GlobalPosition + c.Size * 0.5f;
        var center = sum / valid.Count;

        EnforceVfxCap(fxLayer);
        var wave = new StanceWaveNode(stance, accent) { Position = center };
        fxLayer.AddChild(wave);
        AttachSelfDestructTween(wave, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(wave, "scale", Vector2.One * 1.55f, 0.34)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(wave, "modulate:a", 0.0f, 0.30).SetDelay(0.06);
        });
    }

    public static void SpawnDefeatBurst(Node2D fxLayer, Control targetCard, Color color)
    {
        if (!GodotObject.IsInstanceValid(fxLayer) || !fxLayer.IsInsideTree() || !GodotObject.IsInstanceValid(targetCard)) return;
        EnforceVfxCap(fxLayer);

        var burst = new DefeatBurstNode(color)
        {
            Position = targetCard.GlobalPosition + targetCard.Size * 0.5f
        };
        fxLayer.AddChild(burst);

        const double duration = 0.40;
        AttachSelfDestructTween(burst, tween =>
        {
            tween.SetParallel(true);
            tween.TweenProperty(burst, "scale", Vector2.One * 1.80f, duration)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tween.TweenProperty(burst, "modulate:a", 0.0f, duration);
        });
    }

    private sealed partial class ImpactBurstNode(Color color, float sizeScale) : Node2D
    {
        public override void _Draw()
        {
            var radius = 22f * sizeScale;
            var ringWidth = 2.4f * Math.Max(1f, sizeScale * 0.85f);
            var coreCol = color.Lightened(0.32f);
            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 24, InkOutline, ringWidth + 3.0f, antialiased: true);
            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 24, color with { A = 0.90f }, ringWidth, antialiased: true);

            var arm = 27f * sizeScale;
            var thin = 3.0f * Math.Max(1f, sizeScale * 0.9f);
            DrawLine(new Vector2(-arm, -arm * 0.28f), new Vector2(arm, arm * 0.28f), InkOutline, thin + 3.0f, antialiased: true);
            DrawLine(new Vector2(-arm * 0.28f, arm), new Vector2(arm * 0.28f, -arm), InkOutline, thin + 3.0f, antialiased: true);
            DrawLine(new Vector2(-arm, -arm * 0.28f), new Vector2(arm, arm * 0.28f), coreCol, thin, antialiased: true);
            DrawLine(new Vector2(-arm * 0.28f, arm), new Vector2(arm * 0.28f, -arm), coreCol, thin, antialiased: true);

            var sparkInner = radius * 0.72f;
            var sparkOuter = radius * 1.32f;
            for (var i = 0; i < 4; i++)
            {
                var ang = Mathf.Pi * 0.25f + i * Mathf.Pi * 0.5f;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                DrawLine(dir * sparkInner, dir * sparkOuter, InkOutline, 4.0f, antialiased: true);
                DrawLine(dir * sparkInner, dir * sparkOuter, coreCol, 2.0f, antialiased: true);
            }

            var d = 8.5f * Math.Min(sizeScale, 1.4f);
            DrawColoredPolygon([new Vector2(0, -d), new Vector2(d, 0), new Vector2(0, d), new Vector2(-d, 0)], Colors.White with { A = 0.92f });
        }
    }

    private sealed partial class GuardBreakShatterNode : Node2D
    {
        public override void _Draw()
        {
            const float r = 38f;
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 28, InkOutline, 7.0f, antialiased: true);
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 28, ThemeHelper.GoldAccent, 3.6f, antialiased: true);
            for (var i = 0; i < 6; i++)
            {
                var ang = i * (Mathf.Tau / 6f) + 0.22f;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var ortho = new Vector2(-dir.Y, dir.X);
                var shard = new[] { dir * 16f, dir * 42f + ortho * 5.5f, dir * 48f, dir * 42f - ortho * 5.5f };
                DrawColoredPolygon(shard, InkOutline);
                var inner = new[] { dir * 18f, dir * 39f + ortho * 3.5f, dir * 44f, dir * 39f - ortho * 3.5f };
                DrawColoredPolygon(inner, i % 2 == 0 ? ThemeHelper.GoldAccent.Lightened(0.25f) : Colors.White with { A = 0.92f });
            }
        }
    }

    private sealed partial class SmokeRingNode : Node2D
    {
        public override void _Draw()
        {
            DrawArc(Vector2.Zero, 30f, 0f, Mathf.Tau, 28, Color.FromHtml("#0B0E14") with { A = 0.65f }, 9.0f, antialiased: true);
            DrawArc(Vector2.Zero, 22f, 0f, Mathf.Tau, 20, Color.FromHtml("#2D3748") with { A = 0.45f }, 4.5f, antialiased: true);
        }
    }

    private sealed partial class ShieldArcNode : Node2D
    {
        public override void _Draw()
        {
            var col = ThemeHelper.QiCyan.Lightened(0.18f);
            DrawArc(Vector2.Zero, 42f, -Mathf.Pi * 0.44f, Mathf.Pi * 0.44f, 18, InkOutline, 10.0f, antialiased: true);
            DrawArc(Vector2.Zero, 42f, -Mathf.Pi * 0.44f, Mathf.Pi * 0.44f, 18, col, 5.2f, antialiased: true);
            DrawArc(Vector2.Zero, 32f, -Mathf.Pi * 0.34f, Mathf.Pi * 0.34f, 14, ThemeHelper.GoldAccent with { A = 0.85f }, 2.6f, antialiased: true);
        }
    }

    private sealed partial class SwordRainNode(Color color) : Node2D
    {
        public override void _Draw()
        {
            var bright = color.Lightened(0.32f);
            for (var i = -1; i <= 1; i++)
            {
                var ox = i * 18f;
                var oy = Math.Abs(i) * -10f;
                DrawLine(new Vector2(ox + 10f, oy - 54f), new Vector2(ox - 6f, oy + 18f), InkOutline, 6.5f, antialiased: true);
                DrawLine(new Vector2(ox + 10f, oy - 54f), new Vector2(ox - 6f, oy + 18f), bright, 3.0f, antialiased: true);
                DrawLine(new Vector2(ox - 12f, oy + 6f), new Vector2(ox + 2f, oy + 12f), ThemeHelper.GoldAccent, 2.2f, antialiased: true);
            }
        }
    }

    private sealed partial class BellDomeNode : Node2D
    {
        public override void _Draw()
        {
            DrawArc(Vector2.Zero, 150f, 0f, Mathf.Tau, 40, InkOutline, 8.0f, antialiased: true);
            DrawArc(Vector2.Zero, 150f, 0f, Mathf.Tau, 40, ThemeHelper.GoldAccent, 4.2f, antialiased: true);
            DrawArc(Vector2.Zero, 112f, 0f, Mathf.Tau, 32, ThemeHelper.GoldAccent.Lightened(0.28f) with { A = 0.72f }, 2.4f, antialiased: true);
        }
    }

    private sealed partial class StanceWaveNode(StanceType stance, Color accent) : Node2D
    {
        public override void _Draw()
        {
            var bright = accent.Lightened(0.24f);
            switch (stance)
            {
                case StanceType.Assault:
                    Vector2[] chev = [new(-42f, -72f), new(58f, 0f), new(-42f, 72f)];
                    DrawPolyline(chev, InkOutline, 9.0f, antialiased: true);
                    DrawPolyline(chev, bright, 4.5f, antialiased: true);
                    break;
                case StanceType.Guard:
                    var pts = new Vector2[7];
                    for (var i = 0; i <= 6; i++)
                    {
                        var a = i * (Mathf.Tau / 6f) - Mathf.Pi * 0.5f;
                        pts[i] = new Vector2(MathF.Cos(a) * 92f, MathF.Sin(a) * 92f);
                    }
                    DrawPolyline(pts, InkOutline, 8.5f, antialiased: true);
                    DrawPolyline(pts, bright, 4.0f, antialiased: true);
                    break;
                default:
                    DrawArc(Vector2.Zero, 112f, -Mathf.Pi * 0.42f, Mathf.Pi * 0.42f, 24, InkOutline, 8.0f, antialiased: true);
                    DrawArc(Vector2.Zero, 112f, -Mathf.Pi * 0.42f, Mathf.Pi * 0.42f, 24, bright, 3.8f, antialiased: true);
                    DrawArc(Vector2.Zero, 112f, Mathf.Pi * 0.58f, Mathf.Pi * 1.42f, 24, InkOutline, 8.0f, antialiased: true);
                    DrawArc(Vector2.Zero, 112f, Mathf.Pi * 0.58f, Mathf.Pi * 1.42f, 24, bright, 3.8f, antialiased: true);
                    break;
            }
        }
    }

    private sealed partial class DefeatBurstNode(Color color) : Node2D
    {
        public override void _Draw()
        {
            const float radius = 38f;
            var bright = color.Lightened(0.30f);
            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 28, InkOutline, 6.5f, antialiased: true);
            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 28, color with { A = 0.92f }, 3.2f, antialiased: true);
            DrawArc(Vector2.Zero, radius * 0.58f, 0f, Mathf.Tau, 20, bright with { A = 0.70f }, 1.8f, antialiased: true);
            for (var i = 0; i < 6; i++)
            {
                var ang = i * (Mathf.Tau / 6f);
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                DrawLine(dir * (radius * 0.45f), dir * (radius * 1.45f), InkOutline, 5.0f, antialiased: true);
                DrawLine(dir * (radius * 0.45f), dir * (radius * 1.45f), bright, 2.4f, antialiased: true);
            }
        }
    }
}
