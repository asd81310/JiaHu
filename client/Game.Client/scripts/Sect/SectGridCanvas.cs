using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class SectGridCanvas : Control
{
    public event Action<int, int>? TileSelected;

    private ConstructionCatalog? _catalog;
    private CampaignEngine? _engine;
    private GameState? _state;
    private int _selectedX = 1;
    private int _selectedY = 1;
    private (int X, int Y)? _recommendedTile;
    private string? _previewBuildingDefId;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Bind(ConstructionCatalog catalog, CampaignEngine engine, GameState state, int selectedX, int selectedY, (int X, int Y)? recommendedTile = null)
    {
        _catalog = catalog;
        _engine = engine;
        _state = state;
        _selectedX = selectedX;
        _selectedY = selectedY;
        _recommendedTile = recommendedTile;
        QueueRedraw();
    }

    public void SetPreviewBuilding(string? buildingDefId)
    {
        if (_previewBuildingDefId == buildingDefId) return;
        _previewBuildingDefId = buildingDefId;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mb || !mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;
        if (_state is null || _state.Sect.MountainGrid.Width <= 0) return;

        var layout = GetGridRect();
        if (!layout.HasPoint(mb.Position)) return;

        var w = _state.Sect.MountainGrid.Width;
        var h = _state.Sect.MountainGrid.Height;
        var cellW = layout.Size.X / w;
        var cellH = layout.Size.Y / h;
        var gx = Math.Clamp((int)((mb.Position.X - layout.Position.X) / cellW), 0, w - 1);
        var gy = Math.Clamp((int)((mb.Position.Y - layout.Position.Y) / cellH), 0, h - 1);
        _selectedX = gx;
        _selectedY = gy;
        QueueRedraw();
        TileSelected?.Invoke(gx, gy);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Color.FromHtml("#141820"));
        if (_catalog is null || _engine is null || _state is null || _state.Sect.MountainGrid.Tiles.Count == 0) return;

        var grid = _state.Sect.MountainGrid;
        var layout = GetGridRect();
        var cellW = layout.Size.X / grid.Width;
        var cellH = layout.Size.Y / grid.Height;
        const float gap = 8f;
        var font = GetThemeDefaultFont() ?? ThemeDB.FallbackFont;

        // Pass 1: Draw tile backgrounds, borders, and terrain badges
        foreach (var tile in grid.Tiles)
        {
            var rect = new Rect2(
                layout.Position.X + tile.X * cellW + gap * 0.5f,
                layout.Position.Y + tile.Y * cellH + gap * 0.5f,
                cellW - gap,
                cellH - gap);

            var bg = tile.Terrain switch
            {
                TileTerrain.SpiritSpring => Color.FromHtml("#182E3B"),
                TileTerrain.OreVein => Color.FromHtml("#332A1B"),
                TileTerrain.BambooGrove => Color.FromHtml("#193026"),
                TileTerrain.Boulders => Color.FromHtml("#262426"),
                _ => Color.FromHtml("#1D222B")
            };

            var isSelected = tile.X == _selectedX && tile.Y == _selectedY;
            var isRecommended = _recommendedTile is { } rec && rec.X == tile.X && rec.Y == tile.Y && tile.Cleared && tile.BuildingDefId is null;
            var border = isSelected
                ? Colors.White
                : isRecommended
                    ? Color.FromHtml("#68D391")
                    : tile.BuildingDefId is not null
                        ? (_catalog.GetBuilding(tile.BuildingDefId).IsCoreHall ? ThemeHelper.GoldAccent : ThemeHelper.PlayerAccent)
                        : ThemeHelper.BorderSubtle;

            DrawRect(rect, bg, filled: true);
            DrawRect(rect, border, filled: false, width: isSelected || isRecommended ? 3.5f : (tile.BuildingDefId is not null ? 2f : 1f));
            if (isSelected && isRecommended)
            {
                DrawRect(rect.Grow(-4), Color.FromHtml("#68D391"), filled: false, width: 2f);
            }

            var tLabel = GetTerrainDisplayName(tile.Terrain);
            var tColor = tile.Terrain switch
            {
                TileTerrain.SpiritSpring => ThemeHelper.QiCyan,
                TileTerrain.OreVein => ThemeHelper.GoldAccent,
                TileTerrain.BambooGrove => Color.FromHtml("#68D391"),
                TileTerrain.Boulders => Color.FromHtml("#B7948A"),
                _ => ThemeHelper.TextMuted
            };
            DrawString(font, new Vector2(rect.Position.X + 8, rect.Position.Y + 19), tLabel, HorizontalAlignment.Left, -1, 12, tColor);
            DrawString(font, new Vector2(rect.End.X - 36, rect.Position.Y + 19), $"({tile.X},{tile.Y})", HorizontalAlignment.Left, -1, 10, ThemeHelper.TextMuted);
        }

        // Pass 2: Draw golden feng-shui adjacency lines underneath building labels (with border diamond)
        var bonus = _engine.EvaluateMountainBonuses(_state);
        foreach (var link in bonus.ActiveLinks)
        {
            var p1 = new Vector2(layout.Position.X + (link.X1 + 0.5f) * cellW, layout.Position.Y + (link.Y1 + 0.5f) * cellH);
            var p2 = new Vector2(layout.Position.X + (link.X2 + 0.5f) * cellW, layout.Position.Y + (link.Y2 + 0.5f) * cellH);
            var mid = (p1 + p2) * 0.5f;
            DrawLine(p1, p2, new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.55f), width: 3.0f, antialiased: true);
            DrawCircle(mid, 6.5f, ThemeHelper.GoldAccent);
            DrawCircle(mid, 3.0f, Color.FromHtml("#141820"));
        }

        // Pass 2b: Draw dashed emerald preview synergy lines for the selected empty cleared tile
        var selectedTile = grid.GetTile(_selectedX, _selectedY);
        if (selectedTile is { Cleared: true, BuildingDefId: null })
        {
            var previewLinks = _previewBuildingDefId is not null
                ? _engine.PreviewTileSynergyLinksForBuilding(_state, _selectedX, _selectedY, _previewBuildingDefId)
                : _engine.PreviewBestTileSynergyLinks(_state, _selectedX, _selectedY);
            var previewColor = Color.FromHtml("#68D391");
            var lineColor = new Color(previewColor.R, previewColor.G, previewColor.B, 0.75f);
            foreach (var pl in previewLinks)
            {
                var p1 = new Vector2(layout.Position.X + (pl.X1 + 0.5f) * cellW, layout.Position.Y + (pl.Y1 + 0.5f) * cellH);
                var p2 = new Vector2(layout.Position.X + (pl.X2 + 0.5f) * cellW, layout.Position.Y + (pl.Y2 + 0.5f) * cellH);
                var mid = (p1 + p2) * 0.5f;
                DrawDashedLine(p1, p2, lineColor, width: 2.5f, dash: 7f, aligned: true, antialiased: true);
                DrawCircle(mid, 5.5f, Color.FromHtml("#141820"));
                DrawArc(mid, 5.5f, 0f, Mathf.Tau, 16, lineColor, width: 2.0f, antialiased: true);
            }
        }

        // Pass 3: Draw building names / empty hints clearly above synergy lines
        foreach (var tile in grid.Tiles)
        {
            var rect = new Rect2(
                layout.Position.X + tile.X * cellW + gap * 0.5f,
                layout.Position.Y + tile.Y * cellH + gap * 0.5f,
                cellW - gap,
                cellH - gap);

            if (tile.BuildingDefId is not null)
            {
                var def = _catalog.GetBuilding(tile.BuildingDefId);
                var pillW = Math.Min(rect.Size.X * 0.88f, 134f);
                var pillH = def.IsCoreHall ? 58f : 44f;
                var pill = new Rect2(rect.GetCenter().X - pillW * 0.5f, rect.GetCenter().Y - pillH * 0.5f + 4f, pillW, pillH);
                DrawRect(pill, new Color(0.08f, 0.10f, 0.13f, 0.88f), filled: true);
                DrawRect(pill, new Color(ThemeHelper.BorderSubtle.R, ThemeHelper.BorderSubtle.G, ThemeHelper.BorderSubtle.B, 0.55f), filled: false, width: 1f);

                var synCount = bonus.ActiveLinks.Count(l =>
                    (l.X1 == tile.X && l.Y1 == tile.Y) || (l.X2 == tile.X && l.Y2 == tile.Y));
                if (synCount > 0)
                {
                    var badgeText = $"★{synCount}";
                    var bSize = font.GetStringSize(badgeText, HorizontalAlignment.Left, -1, 10);
                    var bRect = new Rect2(pill.End.X - bSize.X - 9f, pill.Position.Y - 8f, bSize.X + 8f, 15f);
                    DrawRect(bRect, Color.FromHtml("#2F2716"), filled: true);
                    DrawRect(bRect, ThemeHelper.GoldAccent, filled: false, width: 1f);
                    DrawString(font, new Vector2(bRect.Position.X + 4f, bRect.End.Y - 3.5f),
                        badgeText, HorizontalAlignment.Left, -1, 10, ThemeHelper.GoldAccent);
                }

                var nameSize = font.GetStringSize(def.Name, HorizontalAlignment.Center, -1, 15);
                var nameBaselineY = pill.Position.Y + (def.IsCoreHall ? 19f : 20f);
                DrawString(font, new Vector2(rect.GetCenter().X - nameSize.X * 0.5f, nameBaselineY),
                    def.Name, HorizontalAlignment.Left, -1, 15,
                    def.IsCoreHall ? ThemeHelper.GoldAccent : ThemeHelper.TextMain);

                var lvText = $"Lv.{tile.Level}/{def.MaxLevel}";
                var lvSize = font.GetStringSize(lvText, HorizontalAlignment.Center, -1, 11);
                var lvBaselineY = nameBaselineY + 16f;
                DrawString(font, new Vector2(rect.GetCenter().X - lvSize.X * 0.5f, lvBaselineY),
                    lvText, HorizontalAlignment.Left, -1, 11, ThemeHelper.PlayerAccent);

                if (def.IsCoreHall)
                {
                    string headText;
                    Color headColor;
                    if (_state.Sect.Halls.TryGetValue(def.Id, out var hs)
                        && hs.HeadDiscipleId is not null
                        && _state.Disciples.FirstOrDefault(d => d.Id == hs.HeadDiscipleId && d.InjuryStatus != InjuryStatus.Dead) is { } head)
                    {
                        headText = $"堂主：{head.Name}";
                        headColor = ThemeHelper.GoldAccent;
                    }
                    else
                    {
                        headText = "未派堂主";
                        headColor = new Color(0.82f, 0.68f, 0.45f, 0.72f);
                    }
                    var hSize = font.GetStringSize(headText, HorizontalAlignment.Center, -1, 11);
                    DrawString(font, new Vector2(rect.GetCenter().X - hSize.X * 0.5f, lvBaselineY + 15f),
                        headText, HorizontalAlignment.Left, -1, 11, headColor);
                }
            }
            else if (!tile.Cleared)
            {
                const string boulderHint = "荒石 (-60銀/+4礦)";
                var s = font.GetStringSize(boulderHint, HorizontalAlignment.Center, -1, 12);
                DrawString(font, new Vector2(rect.GetCenter().X - s.X * 0.5f, rect.GetCenter().Y + 8),
                    boulderHint, HorizontalAlignment.Left, -1, 12, Color.FromHtml("#B7948A"));
            }
            else
            {
                var isRecommended = _recommendedTile is { } rec && rec.X == tile.X && rec.Y == tile.Y;
                if (isRecommended)
                {
                    var badgeW = Math.Min(rect.Size.X * 0.80f, 114f);
                    var badgeRect = new Rect2(rect.GetCenter().X - badgeW * 0.5f, rect.GetCenter().Y - 12f, badgeW, 24f);
                    DrawRect(badgeRect, Color.FromHtml("#1B3B2B"), filled: true);
                    DrawRect(badgeRect, Color.FromHtml("#68D391"), filled: false, width: 1.5f);
                    const string recHint = "★ 推薦建造";
                    var rs = font.GetStringSize(recHint, HorizontalAlignment.Center, -1, 13);
                    DrawString(font, new Vector2(rect.GetCenter().X - rs.X * 0.5f, rect.GetCenter().Y + 5),
                        recHint, HorizontalAlignment.Left, -1, 13, Color.FromHtml("#68D391"));
                }
                else
                {
                    var affinityHint = _engine.GetTerrainAffinityHint(tile.Terrain);
                    const string emptyHint = "空地可建造";
                    var s = font.GetStringSize(emptyHint, HorizontalAlignment.Center, -1, 12);
                    if (affinityHint is not null)
                    {
                        DrawString(font, new Vector2(rect.GetCenter().X - s.X * 0.5f, rect.GetCenter().Y + 1),
                            emptyHint, HorizontalAlignment.Left, -1, 12, new Color(0.6f, 0.65f, 0.72f, 0.55f));
                        var aColor = tile.Terrain switch
                        {
                            TileTerrain.SpiritSpring => new Color(ThemeHelper.QiCyan.R, ThemeHelper.QiCyan.G, ThemeHelper.QiCyan.B, 0.78f),
                            TileTerrain.OreVein => new Color(ThemeHelper.GoldAccent.R, ThemeHelper.GoldAccent.G, ThemeHelper.GoldAccent.B, 0.78f),
                            TileTerrain.BambooGrove => new Color(Color.FromHtml("#68D391").R, Color.FromHtml("#68D391").G, Color.FromHtml("#68D391").B, 0.78f),
                            _ => ThemeHelper.TextMuted
                        };
                        var asz = font.GetStringSize(affinityHint, HorizontalAlignment.Center, -1, 11);
                        DrawString(font, new Vector2(rect.GetCenter().X - asz.X * 0.5f, rect.GetCenter().Y + 18),
                            affinityHint, HorizontalAlignment.Left, -1, 11, aColor);
                    }
                    else
                    {
                        DrawString(font, new Vector2(rect.GetCenter().X - s.X * 0.5f, rect.GetCenter().Y + 8),
                            emptyHint, HorizontalAlignment.Left, -1, 12, new Color(0.6f, 0.65f, 0.72f, 0.55f));
                    }
                }
            }
        }
    }

    private Rect2 GetGridRect()
    {
        const float pad = 18f;
        return new Rect2(pad, pad, Math.Max(100, Size.X - pad * 2), Math.Max(100, Size.Y - pad * 2));
    }

    public static string GetTerrainDisplayName(TileTerrain terrain) => terrain switch
    {
        TileTerrain.SpiritSpring => "靈泉",
        TileTerrain.OreVein => "礦脈",
        TileTerrain.BambooGrove => "竹林",
        TileTerrain.Boulders => "荒石",
        _ => "平地"
    };
}
