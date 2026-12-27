using Godot;

namespace JiaHu.Client;

public partial class TitleBackgroundCanvas : Control
{
    private readonly struct StarSpec(float nx, float ny, float radius, float baseAlpha, float phase)
    {
        public readonly float Nx = nx;
        public readonly float Ny = ny;
        public readonly float Radius = radius;
        public readonly float BaseAlpha = baseAlpha;
        public readonly float Phase = phase;
    }

    private readonly struct EmberSpec(float nx, float ny, float speedX, float speedY, float radius, float alpha, bool warm)
    {
        public readonly float Nx = nx;
        public readonly float Ny = ny;
        public readonly float SpeedX = speedX;
        public readonly float SpeedY = speedY;
        public readonly float Radius = radius;
        public readonly float Alpha = alpha;
        public readonly bool Warm = warm;
    }

    private readonly StarSpec[] _stars = GenerateStars();
    private readonly EmberSpec[] _embers = GenerateEmbers();
    private float _animTime;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ThemeHelper.ApplyFullRect(this);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _animTime += (float)delta;
        QueueRedraw();
    }

    private static StarSpec[] GenerateStars()
    {
        var rng = new Random(2026);
        var list = new StarSpec[44];
        for (var i = 0; i < list.Length; i++)
        {
            list[i] = new StarSpec(
                nx: (float)rng.NextDouble(),
                ny: 0.04f + (float)rng.NextDouble() * 0.40f,
                radius: 0.8f + (float)rng.NextDouble() * 1.4f,
                baseAlpha: 0.14f + (float)rng.NextDouble() * 0.36f,
                phase: (float)(rng.NextDouble() * Math.PI * 2));
        }
        return list;
    }

    private static EmberSpec[] GenerateEmbers()
    {
        var rng = new Random(202607);
        var list = new EmberSpec[18];
        for (var i = 0; i < list.Length; i++)
        {
            list[i] = new EmberSpec(
                nx: (float)rng.NextDouble(),
                ny: 0.15f + (float)rng.NextDouble() * 0.80f,
                speedX: (float)(rng.NextDouble() * 0.008 - 0.004),
                speedY: -(0.006f + (float)rng.NextDouble() * 0.010f),
                radius: 1.2f + (float)rng.NextDouble() * 1.8f,
                alpha: 0.08f + (float)rng.NextDouble() * 0.18f,
                warm: i % 3 == 0);
        }
        return list;
    }

    public override void _Draw()
    {
        var w = Size.X;
        var h = Size.Y;
        if (w <= 0 || h <= 0) return;

        DrawSkyGradient(w, h);
        DrawStars(w, h);
        DrawMoonAndWisps(w, h);
        DrawLayeredMountains(w, h);
        DrawAmbientEmbers(w, h);
        DrawWuxiaFrameAndSeal(w, h);
    }

    private void DrawSkyGradient(float w, float h)
    {
        var zenith = Color.FromHtml("#0B0E14");
        var mid = Color.FromHtml("#131B26");
        var horizon = Color.FromHtml("#1C2530");
        const int bands = 24;
        var bandH = h / bands + 1f;

        for (var i = 0; i < bands; i++)
        {
            var t = i / (float)(bands - 1);
            var c = t < 0.52f
                ? zenith.Lerp(mid, t / 0.52f)
                : mid.Lerp(horizon, (t - 0.52f) / 0.48f);
            DrawRect(new Rect2(0, i * (h / bands), w, bandH), c);
        }

        var glowBase = new Color(0.28f, 0.36f, 0.46f, 0.0f);
        var glowPeak = new Color(0.32f, 0.40f, 0.50f, 0.09f);
        const int glowStrips = 10;
        var glowTop = h * 0.42f;
        var glowSpan = h * 0.28f;
        for (var i = 0; i < glowStrips; i++)
        {
            var u = i / (float)(glowStrips - 1);
            var wave = MathF.Sin(u * MathF.PI);
            DrawRect(
                new Rect2(0, glowTop + u * glowSpan, w, glowSpan / glowStrips + 1f),
                glowBase.Lerp(glowPeak, wave));
        }
    }

    private void DrawStars(float w, float h)
    {
        foreach (var s in _stars)
        {
            var twinkle = 0.72f + 0.28f * MathF.Sin(_animTime * 1.1f + s.Phase);
            var col = new Color(0.86f, 0.90f, 0.98f, s.BaseAlpha * twinkle);
            DrawCircle(new Vector2(s.Nx * w, s.Ny * h), s.Radius, col);
        }
    }

    private void DrawMoonAndWisps(float w, float h)
    {
        var center = new Vector2(w * 0.78f, h * 0.23f);
        var breathe = 1f + 0.03f * MathF.Sin(_animTime * 0.65f);
        var haloColor = new Color(0.92f, 0.84f, 0.64f, 1f);

        const int haloRings = 16;
        for (var i = haloRings; i >= 1; i--)
        {
            var t = i / (float)haloRings;
            var radius = (46f + t * 140f) * breathe;
            var alpha = (1f - t) * (1f - t) * 0.032f;
            DrawCircle(center, radius, new Color(haloColor.R, haloColor.G, haloColor.B, alpha));
        }

        DrawCircle(center, 41f, new Color(0.95f, 0.90f, 0.76f, 0.92f));
        DrawCircle(center + new Vector2(-3f, -2f), 36f, new Color(0.98f, 0.95f, 0.86f, 0.55f));
        DrawCircle(center + new Vector2(9f, 7f), 14f, new Color(0.85f, 0.79f, 0.66f, 0.14f));
        DrawCircle(center + new Vector2(-10f, 10f), 9f, new Color(0.84f, 0.78f, 0.66f, 0.12f));

        var drift1 = MathF.Sin(_animTime * 0.18f) * 26f;
        var drift2 = MathF.Sin(_animTime * 0.13f + 1.8f) * 32f;
        DrawMistEllipse(new Vector2(center.X - 24f + drift1, center.Y + 28f), 74f, 8f, new Color(0.11f, 0.15f, 0.21f, 0.26f));
        DrawMistEllipse(new Vector2(center.X + 18f + drift2, center.Y + 35f), 88f, 10f, new Color(0.13f, 0.18f, 0.25f, 0.18f));
        DrawMistEllipse(new Vector2(center.X - 8f - drift1 * 0.6f, center.Y + 21f), 50f, 5f, new Color(0.80f, 0.84f, 0.90f, 0.09f));
    }

    private void DrawMistEllipse(Vector2 center, float rx, float ry, Color color)
    {
        const int segments = 24;
        var pts = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var a = i * MathF.Tau / segments;
            pts[i] = new Vector2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }
        DrawPolygon(pts, [color]);
    }

    private void DrawMistRibbon(float w, float yCenter, float thickness, float alphaPeak, float driftSeed)
    {
        const int strips = 22;
        var top = yCenter - thickness * 0.5f;
        var stripH = thickness / strips + 1f;
        var shift = MathF.Sin(_animTime * 0.15f + driftSeed) * 18f;
        for (var i = 0; i < strips; i++)
        {
            var u = i / (float)(strips - 1);
            var bell = MathF.Sin(u * MathF.PI);
            var c = new Color(0.56f, 0.65f, 0.76f, alphaPeak * bell * bell);
            DrawRect(new Rect2(-24f + shift, top + i * (thickness / strips), w + 48f, stripH), c);
        }
    }

    private void DrawLayeredMountains(float w, float h)
    {
        Vector2[] farRidge =
        [
            new(0, h * 0.66f), new(w * 0.09f, h * 0.54f), new(w * 0.19f, h * 0.61f),
            new(w * 0.31f, h * 0.45f), new(w * 0.44f, h * 0.56f), new(w * 0.58f, h * 0.41f),
            new(w * 0.71f, h * 0.54f), new(w * 0.84f, h * 0.46f), new(w, h * 0.59f)
        ];
        DrawMountainPoly(farRidge, h, Color.FromHtml("#18212E"));
        DrawPolyline(farRidge, new Color(0.42f, 0.52f, 0.66f, 0.16f), 1.5f);
        DrawMistRibbon(w, h * 0.60f, h * 0.11f, 0.10f, 0.4f);

        Vector2[] midRidge =
        [
            new(0, h * 0.72f), new(w * 0.13f, h * 0.56f), new(w * 0.25f, h * 0.66f),
            new(w * 0.40f, h * 0.50f), new(w * 0.55f, h * 0.64f), new(w * 0.69f, h * 0.51f),
            new(w * 0.82f, h * 0.65f), new(w * 0.93f, h * 0.56f), new(w, h * 0.67f)
        ];
        DrawMountainPoly(midRidge, h, Color.FromHtml("#131A24"));
        DrawPolyline(midRidge, new Color(0.55f, 0.63f, 0.74f, 0.14f), 1.6f);
        DrawMistRibbon(w, h * 0.73f, h * 0.09f, 0.07f, 2.2f);

        Vector2[] nearRidge =
        [
            new(0, h * 0.80f), new(w * 0.17f, h * 0.67f), new(w * 0.34f, h * 0.78f),
            new(w * 0.52f, h * 0.63f), new(w * 0.68f, h * 0.77f), new(w * 0.86f, h * 0.66f),
            new(w, h * 0.79f)
        ];
        DrawMountainPoly(nearRidge, h, Color.FromHtml("#0D1118"));
        DrawPolyline(nearRidge, new Color(0.42f, 0.48f, 0.58f, 0.10f), 1.2f);
    }

    private void DrawMountainPoly(Vector2[] ridge, float h, Color fill)
    {
        var poly = new Vector2[ridge.Length + 2];
        poly[0] = new Vector2(0, h);
        for (var i = 0; i < ridge.Length; i++) poly[i + 1] = ridge[i];
        poly[^1] = new Vector2(Size.X, h);
        DrawPolygon(poly, [fill]);
    }

    private void DrawAmbientEmbers(float w, float h)
    {
        foreach (var e in _embers)
        {
            var x = (e.Nx + e.SpeedX * _animTime) % 1f;
            if (x < 0f) x += 1f;
            var y = (e.Ny + e.SpeedY * _animTime) % 1f;
            if (y < 0f) y += 1f;
            var col = e.Warm
                ? new Color(0.92f, 0.74f, 0.40f, e.Alpha)
                : new Color(0.76f, 0.84f, 0.94f, e.Alpha * 0.65f);
            DrawCircle(new Vector2(x * w, y * h), e.Radius, col);
        }
    }

    private void DrawWuxiaFrameAndSeal(float w, float h)
    {
        var outer = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.28f);
        var inner = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.13f);
        var bright = new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.58f);

        const float pad = 24f;
        const float pad2 = 34f;
        DrawRect(new Rect2(pad, pad, w - pad * 2, h - pad * 2), outer, filled: false, width: 1.5f);
        DrawRect(new Rect2(pad2, pad2, w - pad2 * 2, h - pad2 * 2), inner, filled: false, width: 1f);

        DrawCornerBracket(new Vector2(pad, pad), 1f, 1f, bright);
        DrawCornerBracket(new Vector2(w - pad, pad), -1f, 1f, bright);
        DrawCornerBracket(new Vector2(pad, h - pad), 1f, -1f, bright);
        DrawCornerBracket(new Vector2(w - pad, h - pad), -1f, -1f, bright);

        var sealSize = 46f;
        var sealPos = new Vector2(w - pad2 - sealSize - 18f, h - pad2 - sealSize - 16f);
        var sealRect = new Rect2(sealPos, new Vector2(sealSize, sealSize));
        DrawRect(sealRect, Color.FromHtml("#8F2626"), filled: true);
        DrawRect(sealRect, new Color(0.95f, 0.56f, 0.50f, 0.55f), filled: false, width: 1.5f);
        DrawRect(new Rect2(sealPos + new Vector2(3, 3), new Vector2(sealSize - 6, sealSize - 6)), new Color(0.98f, 0.85f, 0.78f, 0.35f), filled: false, width: 1f);

        var font = ThemeDB.FallbackFont;
        var theme = GetTheme();
        if (theme?.DefaultFont is not null) font = theme.DefaultFont;
        DrawString(
            font,
            new Vector2(sealPos.X + 7f, sealPos.Y + 30f),
            "江湖",
            HorizontalAlignment.Center,
            sealSize - 14f,
            15,
            new Color(0.98f, 0.91f, 0.82f, 0.95f));
    }

    private void DrawCornerBracket(Vector2 corner, float dx, float dy, Color color)
    {
        const float outerLen = 36f;
        const float innerOffset = 10f;
        const float innerLen = 22f;

        DrawLine(corner, corner + new Vector2(dx * outerLen, 0), color, 2.5f);
        DrawLine(corner, corner + new Vector2(0, dy * outerLen), color, 2.5f);

        var innerStart = corner + new Vector2(dx * innerOffset, dy * innerOffset);
        DrawLine(innerStart, innerStart + new Vector2(dx * innerLen, 0), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);
        DrawLine(innerStart, innerStart + new Vector2(0, dy * innerLen), new Color(color.R, color.G, color.B, color.A * 0.78f), 1.5f);

        DrawRect(new Rect2(corner + new Vector2(dx * 5f - 2f, dy * 5f - 2f), new Vector2(4f, 4f)), color, filled: true);
    }
}
