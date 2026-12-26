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
    private string? _hoveredNodeId;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_hoveredNodeId is not null)
            {
                _hoveredNodeId = null;
                MouseDefaultCursorShape = CursorShape.Arrow;
                QueueRedraw();
            }
        };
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
        if (_narrativeCatalog is null) return;

        if (@event is InputEventMouseMotion mm)
        {
            string? hitId = null;
            foreach (var node in _narrativeCatalog.MapNodes)
            {
                var pos = new Vector2(node.X * Size.X, node.Y * Size.Y);
                if (mm.Position.DistanceTo(pos) <= 44f)
                {
                    hitId = node.Id;
                    break;
                }
            }

            if (hitId != _hoveredNodeId)
            {
                _hoveredNodeId = hitId;
                MouseDefaultCursorShape = hitId is not null ? CursorShape.PointingHand : CursorShape.Arrow;
                QueueRedraw();
            }
            return;
        }

        if (@event is not InputEventMouseButton mb || !mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;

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

        // Procedural ink-wash mountain ridge silhouettes (north, west, south)
        var ridgeColor = new Color(0.11f, 0.14f, 0.19f, 0.72f);
        var ridgeHighlight = new Color(0.28f, 0.35f, 0.45f, 0.16f);
        var northRidge = new[]
        {
            new Vector2(Size.X * 0.18f, Size.Y * 0.19f),
            new Vector2(Size.X * 0.25f, Size.Y * 0.10f),
            new Vector2(Size.X * 0.32f, Size.Y * 0.16f),
            new Vector2(Size.X * 0.39f, Size.Y * 0.08f),
            new Vector2(Size.X * 0.47f, Size.Y * 0.17f),
            new Vector2(Size.X * 0.54f, Size.Y * 0.12f),
            new Vector2(Size.X * 0.62f, Size.Y * 0.20f)
        };
        DrawPolygon(northRidge, [ridgeColor]);
        DrawPolyline(northRidge, ridgeHighlight, width: 1.2f, antialiased: true);

        var westRidge = new[]
        {
            new Vector2(Size.X * 0.03f, Size.Y * 0.62f),
            new Vector2(Size.X * 0.08f, Size.Y * 0.48f),
            new Vector2(Size.X * 0.13f, Size.Y * 0.55f),
            new Vector2(Size.X * 0.18f, Size.Y * 0.46f),
            new Vector2(Size.X * 0.23f, Size.Y * 0.64f)
        };
        DrawPolygon(westRidge, [ridgeColor]);
        DrawPolyline(westRidge, ridgeHighlight, width: 1.2f, antialiased: true);

        var southRidge = new[]
        {
            new Vector2(Size.X * 0.38f, Size.Y * 0.86f),
            new Vector2(Size.X * 0.46f, Size.Y * 0.77f),
            new Vector2(Size.X * 0.54f, Size.Y * 0.82f),
            new Vector2(Size.X * 0.63f, Size.Y * 0.74f),
            new Vector2(Size.X * 0.72f, Size.Y * 0.83f),
            new Vector2(Size.X * 0.80f, Size.Y * 0.78f),
            new Vector2(Size.X * 0.87f, Size.Y * 0.87f)
        };
        DrawPolygon(southRidge, [new Color(0.14f, 0.11f, 0.14f, 0.68f)]);
        DrawPolyline(southRidge, new Color(0.42f, 0.24f, 0.26f, 0.18f), width: 1.2f, antialiased: true);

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

        // Minimal cardinal compass mark in top-left corner
        var font = ThemeDB.FallbackFont;
        var textFont = GetThemeDefaultFont() ?? font;
        var cCenter = new Vector2(46f, 46f);
        DrawCircle(cCenter, 22f, new Color(0.06f, 0.08f, 0.11f, 0.55f));
        DrawArc(cCenter, 22f, 0, Mathf.Tau, 32, new Color(0.90f, 0.72f, 0.36f, 0.32f), 1.2f);
        DrawLine(cCenter + new Vector2(-14, 0), cCenter + new Vector2(14, 0), new Color(0.68f, 0.62f, 0.48f, 0.42f), 1f);
        DrawLine(cCenter + new Vector2(0, -14), cCenter + new Vector2(0, 14), new Color(0.68f, 0.62f, 0.48f, 0.42f), 1f);
        DrawPolygon([cCenter + new Vector2(0, -15), cCenter + new Vector2(-3.5f, -5), cCenter + new Vector2(3.5f, -5)], [ThemeHelper.GoldAccent]);
        DrawString(textFont, cCenter + new Vector2(-5, -24), "北", HorizontalAlignment.Left, -1, 10, ThemeHelper.GoldAccent);
        DrawString(textFont, cCenter + new Vector2(-5, 34), "南", HorizontalAlignment.Left, -1, 10, ThemeHelper.TextMuted);
        DrawString(textFont, cCenter + new Vector2(-34, 4), "西", HorizontalAlignment.Left, -1, 10, ThemeHelper.TextMuted);
        DrawString(textFont, cCenter + new Vector2(25, 4), "東", HorizontalAlignment.Left, -1, 10, ThemeHelper.TextMuted);

        if (_narrativeCatalog is null || _state is null) return;

        var nodeMap = _narrativeCatalog.MapNodes.ToDictionary(n => n.Id);
        var branchFactionIds = _state.World.Branches.Select(b => b.FactionId).ToHashSet();

        // Draw roads (warmer dashes for roads connected to player_sect or a faction with an established branch)
        foreach (var edge in _narrativeCatalog.MapEdges)
        {
            var a = nodeMap[edge.FromId];
            var b = nodeMap[edge.ToId];
            var p1 = new Vector2(a.X * Size.X, a.Y * Size.Y);
            var p2 = new Vector2(b.X * Size.X, b.Y * Size.Y);
            var isWarmRoad = edge.FromId == "player_sect" || edge.ToId == "player_sect"
                || branchFactionIds.Contains(edge.FromId) || branchFactionIds.Contains(edge.ToId);
            DrawDashedLine(
                p1,
                p2,
                isWarmRoad ? new Color(0.92f, 0.76f, 0.42f, 0.58f) : new Color(0.68f, 0.62f, 0.48f, 0.28f),
                width: isWarmRoad ? 2.4f : 1.8f,
                dash: 8f);
        }

        // Draw nodes
        foreach (var node in _narrativeCatalog.MapNodes)
        {
            var pos = new Vector2(node.X * Size.X, node.Y * Size.Y);
            var isPlayer = node.Id == "player_sect";
            var isSelected = node.Id == _selectedNodeId;
            var isHovered = node.Id == _hoveredNodeId;
            var faction = isPlayer ? null : _state.World.Factions.FirstOrDefault(f => f.Id == node.Id);
            var hasMission = !isPlayer && _state.World.MissionOffers.Any(m => !m.Completed && m.FactionId == node.Id);
            var branch = isPlayer ? null : _state.World.Branches.FirstOrDefault(b => b.FactionId == node.Id);
            var hasBranch = branch is not null;
            var isCrisisNode = node.Id == "fac_crimson_alliance" && _state.World.Crisis is { Active: true, Resolved: false };

            if (isHovered)
            {
                DrawCircle(pos, 39f, new Color(1.0f, 0.94f, 0.76f, 0.14f));
                DrawArc(pos, 39f, 0, Mathf.Tau, 32, new Color(1.0f, 0.90f, 0.62f, 0.52f), 1.6f);
            }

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
                var tier = CampaignEngine.GetFactionRelationTier(faction.Relation);
                var relVal = faction.Relation > 0 ? $"+{faction.Relation}" : faction.Relation.ToString();
                var relText = $"{tier.Label} {relVal}";
                var relCol = Color.FromHtml(tier.ColorHex);
                var relSize = textFont.GetStringSize(relText, HorizontalAlignment.Center, -1, 10);
                var relPos = new Vector2(pos.X - relSize.X * 0.5f, pos.Y + 64f);
                DrawRect(new Rect2(relPos.X - 4, relPos.Y - 10, relSize.X + 8, 14), new Color(0.06f, 0.08f, 0.11f, 0.82f));
                DrawString(textFont, relPos, relText, HorizontalAlignment.Left, -1, 10, relCol);
            }

            if (branch is not null)
            {
                var brText = $"★分舵 +{branch.MonthlySilver}/月";
                var brSize = textFont.GetStringSize(brText, HorizontalAlignment.Center, -1, 10);
                var brPos = new Vector2(pos.X - brSize.X * 0.5f, pos.Y + 79f);
                DrawRect(new Rect2(brPos.X - 5, brPos.Y - 10, brSize.X + 10, 14), new Color(0.18f, 0.15f, 0.08f, 0.90f));
                DrawRect(new Rect2(brPos.X - 5, brPos.Y - 10, brSize.X + 10, 14), ThemeHelper.GoldAccent, filled: false, width: 0.8f);
                DrawString(textFont, brPos, brText, HorizontalAlignment.Left, -1, 10, ThemeHelper.GoldAccent);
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
            ("中立  ", ThemeHelper.TextMuted, true, Color.FromHtml("#8FA2B7")),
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
