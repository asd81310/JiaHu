using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class WorldMapCanvas : Control
{
    public event Action<string>? NodeSelected;

    private NarrativeCatalog? _narrativeCatalog;
    private GameState? _state;
    private string _selectedNodeId = "player_sect";

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Bind(NarrativeCatalog narrativeCatalog, GameState state, string selectedNodeId)
    {
        _narrativeCatalog = narrativeCatalog;
        _state = state;
        _selectedNodeId = selectedNodeId;
        QueueRedraw();
    }

    public void SetSelectedNode(string nodeId)
    {
        _selectedNodeId = nodeId;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mb || !mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;
        if (_narrativeCatalog is null) return;

        foreach (var node in _narrativeCatalog.MapNodes)
        {
            var pos = new Vector2(node.X * Size.X, node.Y * Size.Y);
            if (mb.Position.DistanceTo(pos) <= 44f)
            {
                _selectedNodeId = node.Id;
                QueueRedraw();
                NodeSelected?.Invoke(node.Id);
                return;
            }
        }
    }

    public override void _Draw()
    {
        if (Size.X <= 10 || Size.Y <= 10) return;

        // Ink-wash parchment dark slate backdrop
        DrawRect(new Rect2(Vector2.Zero, Size), Color.FromHtml("#151921"));
        DrawRect(new Rect2(10, 10, Size.X - 20, Size.Y - 20), new Color(0.90f, 0.72f, 0.36f, 0.16f), filled: false, width: 1.5f);

        // Subtle procedural topographic contours
        DrawArc(new Vector2(Size.X * 0.25f, Size.Y * 0.30f), 140f, 0, Mathf.Tau, 48, new Color(0.28f, 0.35f, 0.45f, 0.18f), 1.5f);
        DrawArc(new Vector2(Size.X * 0.74f, Size.Y * 0.48f), 120f, 0, Mathf.Tau, 48, new Color(0.28f, 0.35f, 0.45f, 0.18f), 1.5f);
        DrawArc(new Vector2(Size.X * 0.56f, Size.Y * 0.78f), 110f, 0, Mathf.Tau, 48, new Color(0.45f, 0.22f, 0.24f, 0.20f), 1.5f);

        // Stylized river across Kyushu
        var river = new[]
        {
            new Vector2(0, Size.Y * 0.42f),
            new Vector2(Size.X * 0.22f, Size.Y * 0.50f),
            new Vector2(Size.X * 0.44f, Size.Y * 0.46f),
            new Vector2(Size.X * 0.66f, Size.Y * 0.58f),
            new Vector2(Size.X, Size.Y * 0.54f)
        };
        DrawPolyline(river, new Color(0.22f, 0.46f, 0.62f, 0.28f), width: 14f, antialiased: true);
        DrawPolyline(river, new Color(0.32f, 0.60f, 0.78f, 0.22f), width: 4f, antialiased: true);

        if (_narrativeCatalog is null || _state is null) return;

        var font = ThemeDB.FallbackFont;
        var nodeMap = _narrativeCatalog.MapNodes.ToDictionary(n => n.Id);

        // Draw roads
        foreach (var edge in _narrativeCatalog.MapEdges)
        {
            var a = nodeMap[edge.FromId];
            var b = nodeMap[edge.ToId];
            var p1 = new Vector2(a.X * Size.X, a.Y * Size.Y);
            var p2 = new Vector2(b.X * Size.X, b.Y * Size.Y);
            DrawDashedLine(p1, p2, new Color(0.68f, 0.62f, 0.48f, 0.35f), width: 2f, dash: 8f);
        }

        // Draw nodes
        foreach (var node in _narrativeCatalog.MapNodes)
        {
            var pos = new Vector2(node.X * Size.X, node.Y * Size.Y);
            var isPlayer = node.Id == "player_sect";
            var isSelected = node.Id == _selectedNodeId;
            var faction = isPlayer ? null : _state.World.Factions.FirstOrDefault(f => f.Id == node.Id);
            var hasMission = !isPlayer && _state.World.MissionOffers.Any(m => !m.Completed && m.FactionId == node.Id);
            var hasBranch = !isPlayer && _state.World.Branches.Any(b => b.FactionId == node.Id);
            var isCrisisNode = node.Id == "fac_crimson_alliance" && _state.World.Crisis is { Active: true, Resolved: false };

            if (isCrisisNode)
            {
                DrawCircle(pos, 46f, new Color(0.9f, 0.25f, 0.25f, 0.20f));
                DrawArc(pos, 40f, 0, Mathf.Tau, 32, ThemeHelper.EnemyAccent, 2.5f);
            }

            if (hasMission)
            {
                DrawArc(pos, 32f, 0, Mathf.Tau, 32, ThemeHelper.GoldAccent, 2.5f);
            }

            var isDefeated = faction?.Defeated == true;
            var canExchange = faction is { Defeated: false, Relation: >= 30 };

            if (canExchange)
            {
                DrawArc(pos, 26f, 0, Mathf.Tau, 32, Color.FromHtml("#68D391"), 2f);
            }

            if (isSelected)
            {
                DrawArc(pos, 36f, 0, Mathf.Tau, 32, Colors.White, 2f);
            }

            var coreColor = isPlayer
                ? ThemeHelper.GoldAccent
                : isDefeated
                    ? Color.FromHtml("#4A5568")
                    : faction?.Alignment switch
                    {
                        "正道" => ThemeHelper.PlayerAccent,
                        "魔道" => ThemeHelper.EnemyAccent,
                        "邪道" => Color.FromHtml("#D97757"),
                        "朝廷" => Color.FromHtml("#B794F4"),
                        _ => Color.FromHtml("#8FA2B7")
                    };

            DrawCircle(pos, isPlayer ? 22f : 18f, Color.FromHtml("#10141C"));
            DrawCircle(pos, isPlayer ? 17f : 13f, coreColor);

            var labelText = isPlayer ? _state.Sect.Name : node.DisplayName;
            if (isDefeated) labelText += " [已重創]";
            if (hasBranch) labelText = $"★ {labelText}";
            if (hasMission) labelText = $"⚔ {labelText}";

            var textFont = GetThemeDefaultFont() ?? font;
            var labelSize = textFont.GetStringSize(labelText, HorizontalAlignment.Center, -1, 14);
            var textPos = new Vector2(pos.X - labelSize.X * 0.5f, pos.Y + 34f);
            DrawRect(new Rect2(textPos.X - 6, textPos.Y - 14, labelSize.X + 12, 20), new Color(0.06f, 0.08f, 0.11f, 0.85f));
            DrawString(textFont, textPos, labelText, HorizontalAlignment.Left, -1, 14,
                isDefeated ? ThemeHelper.TextMuted : (isSelected ? ThemeHelper.GoldAccent : ThemeHelper.TextMain));

            var regSize = textFont.GetStringSize(node.RegionName, HorizontalAlignment.Center, -1, 11);
            DrawString(textFont, new Vector2(pos.X - regSize.X * 0.5f, pos.Y + 50f), node.RegionName,
                HorizontalAlignment.Left, -1, 11, ThemeHelper.TextMuted);

            if (faction is not null)
            {
                var relText = $"關係 {(faction.Relation > 0 ? $"+{faction.Relation}" : faction.Relation.ToString())}";
                var relCol = faction.Relation >= 30 ? Color.FromHtml("#68D391")
                    : faction.Relation <= -20 ? ThemeHelper.BleedRed
                    : ThemeHelper.TextMuted;
                var relSize = textFont.GetStringSize(relText, HorizontalAlignment.Center, -1, 10);
                var relPos = new Vector2(pos.X - relSize.X * 0.5f, pos.Y + 64f);
                DrawRect(new Rect2(relPos.X - 4, relPos.Y - 10, relSize.X + 8, 14), new Color(0.06f, 0.08f, 0.11f, 0.78f));
                DrawString(textFont, relPos, relText, HorizontalAlignment.Left, -1, 10, relCol);
            }
        }

        // Bottom legend inside map canvas with faction-colored dots
        var lFont = GetThemeDefaultFont() ?? font;
        const int legendFontSize = 11;
        var legendSegments = new (string Text, Color Color, bool HasDot, Color DotColor)[]
        {
            ("正道  ", ThemeHelper.TextMuted, true, ThemeHelper.PlayerAccent),
            ("魔道  ", ThemeHelper.TextMuted, true, ThemeHelper.EnemyAccent),
            ("邪道  ", ThemeHelper.TextMuted, true, Color.FromHtml("#D97757")),
            ("朝廷  ", ThemeHelper.TextMuted, true, Color.FromHtml("#B794F4")),
            ("│  綠圈=可換藝(關係≥30)  金圈=有委託  ⚔委託  ★分舵", ThemeHelper.TextMuted, false, Colors.Transparent)
        };

        const float dotRadius = 4f;
        const float dotGap = 4f;
        float totalWidth = 0f;
        var segWidths = new float[legendSegments.Length];
        for (var i = 0; i < legendSegments.Length; i++)
        {
            var seg = legendSegments[i];
            var textW = lFont.GetStringSize(seg.Text, HorizontalAlignment.Left, -1, legendFontSize).X;
            var w = textW + (seg.HasDot ? dotRadius * 2f + dotGap : 0f);
            segWidths[i] = w;
            totalWidth += w;
        }

        DrawRect(new Rect2(14, Size.Y - 34, Size.X - 28, 22), new Color(0.06f, 0.08f, 0.11f, 0.80f));
        var cursorX = (Size.X - totalWidth) * 0.5f;
        const float baselineOffset = 19f;
        const float dotCenterOffset = 23f;
        for (var i = 0; i < legendSegments.Length; i++)
        {
            var seg = legendSegments[i];
            if (seg.HasDot)
            {
                DrawCircle(new Vector2(cursorX + dotRadius, Size.Y - dotCenterOffset), dotRadius, seg.DotColor);
                cursorX += dotRadius * 2f + dotGap;
            }
            DrawString(lFont, new Vector2(cursorX, Size.Y - baselineOffset), seg.Text, HorizontalAlignment.Left, -1, legendFontSize, seg.Color);
            cursorX += lFont.GetStringSize(seg.Text, HorizontalAlignment.Left, -1, legendFontSize).X;
        }
    }
}
