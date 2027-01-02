using BastionDuel.Core.Data;
using Godot;

namespace BastionDuel.Game;

/// <summary>One production button cell placed by <see cref="ProductionBarLayout"/>.</summary>
public sealed record ProductionBarCell(
    string BuildingId,
    int ActionIndex,
    Rect2 Rect,
    string Badge,
    int Row,
    int FamilyIndex);

/// <summary>Arrow/branch marker drawn in the gap between two chained cells.</summary>
public sealed record ProductionBarConnector(
    Rect2 From,
    Rect2 To,
    string Label,
    UiKit.ActionFamily Family);

/// <summary>Outline around one upgrade-line family on rows 0/1.</summary>
public sealed record ProductionBarFamily(
    int FamilyIndex,
    int Row,
    UiKit.ActionFamily Family,
    Rect2 Bounds);

/// <summary>
/// Data-driven bottom-bar arrangement for the production HUD. Buildings are
/// grouped into upgrade-line families from BuildingDefinition.PreviousBuildingId:
/// 3+ node families share the top row, 2-node families the middle row next to
/// the legend, and standalone buildings the bottom row. The layout is derived
/// only from the active slice, so both races get the same visual grammar
/// without hardcoded per-building coordinates.
/// </summary>
public sealed class ProductionBarLayout
{
    public const float BarX = 16f;
    public const float BarWidth = 1448f;
    public const float FirstRowY = 860f;
    public const float RowHeight = 64f;
    public const float RowPitch = 72f;
    public const float ChainGap = 14f;
    public const float FamilyGap = 32f;
    public const float StandaloneGap = 8f;
    public const float FallbackCellWidth = 200f;
    public const float MaxCellWidth = 200f;
    public const float MinLegendWidth = 408f;
    public const float WideCardWidth = 190f;

    /// <summary>
    /// 87.4.2: one portrait edge for the whole dock, so no two cards show the
    /// unit at a different scale (教主插单「立绘大小不一」).
    /// </summary>
    public static float PortraitSizeFor(float minCellWidth) =>
        minCellWidth >= WideCardWidth ? 54f : 40f;

    private sealed class FamilyTemp
    {
        public FamilyTemp(string rootId)
        {
            RootId = rootId;
        }

        public string RootId { get; }
        public List<string> Nodes { get; } = new();
        public Dictionary<string, int> Depths { get; } = new(StringComparer.Ordinal);
    }

    private readonly ProductionBarCell[] _cells;
    private readonly List<ProductionBarConnector> _connectors = new();
    private readonly List<ProductionBarFamily> _families = new();

    private ProductionBarLayout(int actionCount, Rect2 legendRect)
    {
        _cells = new ProductionBarCell[actionCount];
        LegendRect = legendRect;
    }

    public IReadOnlyList<ProductionBarCell> Cells => _cells;
    public IReadOnlyList<ProductionBarConnector> Connectors => _connectors;
    public IReadOnlyList<ProductionBarFamily> Families => _families;
    public Rect2 LegendRect { get; }

    public Vector2 PositionFor(int actionIndex) => _cells[actionIndex].Rect.Position;
    public Vector2 SizeFor(int actionIndex) => _cells[actionIndex].Rect.Size;
    public string BadgeForAction(int actionIndex) => _cells[actionIndex].Badge;

    /// <summary>
    /// Level / branch marker shown in front of every building name.
    /// Derived from PreviousBuildingId: I/II/III are chain levels, A/B marks
    /// sibling forks that share one level, and standalone buildings get "独".
    /// </summary>
    public static string BadgeFor(GameData data, string buildingId)
    {
        var definition = data.GetBuilding(buildingId);
        var directParent = definition.PreviousBuildingId;
        var depth = 0;
        var current = directParent;
        var guard = 0;
        while (current is not null &&
               data.Buildings.TryGetValue(current, out var parentDefinition) &&
               guard++ < 16)
        {
            depth++;
            current = parentDefinition.PreviousBuildingId;
        }

        var hasChildren = false;
        foreach (var candidate in data.Buildings.Values)
        {
            if (string.Equals(candidate.PreviousBuildingId, buildingId, StringComparison.Ordinal))
            {
                hasChildren = true;
                break;
            }
        }

        if (depth == 0 && !hasChildren)
        {
            return "独";
        }

        var stars = StarLevel(depth + 1);
        if (directParent is not null)
        {
            var siblings = new List<string>();
            foreach (var candidate in data.Buildings.Values)
            {
                if (string.Equals(candidate.PreviousBuildingId, directParent, StringComparison.Ordinal))
                {
                    siblings.Add(candidate.Id);
                }
            }

            siblings.Sort(StringComparer.Ordinal);
            if (siblings.Count > 1)
            {
                var index = siblings.IndexOf(buildingId);
                if (index >= 0 && index < 26)
                {
                    return stars + (char)('A' + index);
                }
            }
        }

        return stars;
    }

    public static ProductionBarLayout Build(GameData data, SliceConfig slice)
    {
        var ids = slice.Buildings;
        var indexOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < ids.Count; index++)
        {
            indexOf[ids[index]] = index;
        }

        var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var roots = new List<string>();
        foreach (var id in ids)
        {
            var previous = data.GetBuilding(id).PreviousBuildingId;
            if (previous is null || !indexOf.ContainsKey(previous))
            {
                roots.Add(id);
                continue;
            }

            if (!children.TryGetValue(previous, out var list))
            {
                list = new List<string>();
                children[previous] = list;
            }

            list.Add(id);
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var familyTemps = new List<FamilyTemp>();
        void AddFamily(string rootId)
        {
            if (!visited.Add(rootId))
            {
                return;
            }

            var family = new FamilyTemp(rootId);
            void Visit(string id, int depth)
            {
                family.Nodes.Add(id);
                family.Depths[id] = depth;
                if (!children.TryGetValue(id, out var childIds))
                {
                    return;
                }

                foreach (var childId in childIds)
                {
                    if (visited.Add(childId))
                    {
                        Visit(childId, depth + 1);
                    }
                }
            }

            Visit(rootId, 0);
            familyTemps.Add(family);
        }

        foreach (var root in roots)
        {
            AddFamily(root);
        }

        foreach (var id in ids)
        {
            if (!visited.Contains(id))
            {
                AddFamily(id);
            }
        }

        var row0 = familyTemps
            .Where(family => family.Nodes.Count >= 3)
            .OrderBy(family => indexOf[family.RootId])
            .ToList();
        var row1 = familyTemps
            .Where(family => family.Nodes.Count == 2)
            .OrderBy(family => indexOf[family.RootId])
            .ToList();
        var row2 = familyTemps
            .Where(family => family.Nodes.Count == 1)
            .OrderBy(family => indexOf[family.RootId])
            .ToList();

        // Both chained rows share one cell width, derived from the tighter
        // row. A race with many two-node chains (機械: 4 cells on row 0 and
        // 8 on row 1) then stays inside the fixed bar instead of overflowing
        // into the tool column.
        var cellWidth = FallbackCellWidth;
        var row0Cells = row0.Sum(family => family.Nodes.Count);
        var row1Cells = row1.Sum(family => family.Nodes.Count);
        var widthLimit = double.MaxValue;
        if (row0Cells > 0)
        {
            var internalGaps = row0.Sum(family => Math.Max(0, family.Nodes.Count - 1));
            var familyGaps = Math.Max(0, row0.Count - 1);
            widthLimit = Math.Min(widthLimit, (BarWidth - internalGaps * ChainGap - familyGaps * FamilyGap) / row0Cells);
        }

        if (row1Cells > 0)
        {
            var internalGaps = row1.Sum(family => Math.Max(0, family.Nodes.Count - 1));
            var familyGaps = Math.Max(0, row1.Count - 1);
            widthLimit = Math.Min(widthLimit, (BarWidth - internalGaps * ChainGap - familyGaps * FamilyGap) / row1Cells);
        }

        if (widthLimit < double.MaxValue)
        {
            cellWidth = (float)widthLimit;
        }

        cellWidth = Math.Min(cellWidth, MaxCellWidth);

        var row0InternalGaps = row0.Sum(family => Math.Max(0, family.Nodes.Count - 1));
        var row0End = BarX + row0Cells * cellWidth +
                      row0InternalGaps * ChainGap +
                      Math.Max(0, row0.Count - 1) * FamilyGap;
        var row1InternalGaps = row1.Sum(family => Math.Max(0, family.Nodes.Count - 1));
        var row1End = BarX + row1Cells * cellWidth +
                      row1InternalGaps * ChainGap +
                      Math.Max(0, row1.Count - 1) * FamilyGap;
        var barRight = BarX + BarWidth;
        // The legend docks beside row 1 when there is room; when row 1 fills
        // the bar it docks beside row 0 instead of being squeezed to zero.
        var legendStart = row1.Count > 0 ? row1End + 16f : BarX;
        var legendY = FirstRowY + RowPitch;
        if (row1.Count > 0 && barRight - legendStart < MinLegendWidth)
        {
            legendStart = row0.Count > 0 ? row0End + 16f : BarX;
            legendY = FirstRowY;
        }

        var layout = new ProductionBarLayout(ids.Count, new Rect2(
            legendStart,
            legendY,
            Math.Max(0f, barRight - legendStart),
            RowHeight));

        var nextFamilyIndex = 0;
        void PlaceChainedRow(List<FamilyTemp> group, float y, int row)
        {
            var x = BarX;
            var firstFamily = true;
            foreach (var family in group)
            {
                if (!firstFamily)
                {
                    x += FamilyGap;
                }

                firstFamily = false;
                var familyIndex = nextFamilyIndex++;
                var firstNode = true;
                Rect2? previousRect = null;
                string? previousId = null;
                var familyColor = UiLayout.ProductionActionFamily(family.RootId);
                Rect2? bounds = null;
                foreach (var id in family.Nodes)
                {
                    if (!firstNode)
                    {
                        x += ChainGap;
                    }

                    var rect = new Rect2(x, y, cellWidth, RowHeight);
                    layout._cells[indexOf[id]] = new ProductionBarCell(
                        id,
                        indexOf[id],
                        rect,
                        BadgeForFamilyNode(data, id, family, children),
                        row,
                        familyIndex);
                    if (previousRect is { } from && previousId is not null)
                    {
                        var sameParent =
                            data.GetBuilding(previousId).PreviousBuildingId is { } parent &&
                            string.Equals(
                                parent,
                                data.GetBuilding(id).PreviousBuildingId,
                                StringComparison.Ordinal);
                        layout._connectors.Add(new ProductionBarConnector(
                            from,
                            rect,
                            sameParent ? "或" : "→",
                            familyColor));
                    }

                    previousRect = rect;
                    previousId = id;
                    bounds = bounds is { } currentBounds ? currentBounds.Merge(rect) : rect;
                    x += cellWidth;
                    firstNode = false;
                }

                if (bounds is { } familyBounds)
                {
                    layout._families.Add(new ProductionBarFamily(
                        familyIndex,
                        row,
                        familyColor,
                        familyBounds));
                }
            }
        }

        PlaceChainedRow(row0, FirstRowY, row: 0);
        PlaceChainedRow(row1, FirstRowY + RowPitch, row: 1);

        if (row2.Count > 0)
        {
            var width = Math.Min(MaxCellWidth, (BarWidth - (row2.Count - 1) * StandaloneGap) / row2.Count);
            var x = BarX;
            var y = FirstRowY + 2f * RowPitch;
            foreach (var family in row2)
            {
                var id = family.Nodes[0];
                var rect = new Rect2(x, y, width, RowHeight);
                var familyIndex = nextFamilyIndex++;
                layout._cells[indexOf[id]] = new ProductionBarCell(
                    id,
                    indexOf[id],
                    rect,
                    "独",
                    2,
                    familyIndex);
                x += width + StandaloneGap;
            }
        }

        for (var index = 0; index < layout._cells.Length; index++)
        {
            if (layout._cells[index] is null)
            {
                throw new InvalidOperationException(
                    $"Production bar layout is missing building '{ids[index]}'.");
            }
        }

        return layout;
    }

    private static string BadgeForFamilyNode(
        GameData data,
        string buildingId,
        FamilyTemp family,
        Dictionary<string, List<string>> children)
    {
        var level = family.Depths[buildingId] + 1;
        var badge = StarLevel(level);
        var parent = data.GetBuilding(buildingId).PreviousBuildingId;
        if (parent is not null &&
            children.TryGetValue(parent, out var siblings) &&
            siblings.Count > 1)
        {
            // Same Ordinal ordering as BadgeFor so the cell, the hover HUD
            // and the capture probe agree on sibling letters.
            var index = siblings
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList()
                .IndexOf(buildingId);
            if (index >= 0 && index < 26)
            {
                badge += (char)('A' + index);
            }
        }

        return badge;
    }

    private static string StarLevel(int level) => level switch
    {
        1 => "★",
        2 => "★★",
        3 => "★★★",
        4 => "★★★★",
        5 => "★★★★★",
        6 => "★★★★★★",
        _ => new string('★', Math.Clamp(level, 1, 6)),
    };
}
