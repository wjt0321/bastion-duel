namespace BastionDuel.Game;

/// <summary>
/// Pure layout math for pixel building name badges and upgrade tags.
/// Name badges live inside the building layer (bottom band of the footprint /
/// lower sprite facade, directly above HP/spawn bars) instead of floating above
/// the roof where they collide with the top HUD, zone captions, or neighbour
/// sprites. Godot-free so xUnit tests can link this file directly.
/// </summary>
public static class BuildingLabelLayout
{
    public const float FootOffsetBelowFootprint = 8f;
    public const float BadgeHeight = 20f;
    public const float BadgeMinWidth = 64f;
    public const float BadgePaddingX = 16f;
    public const float BadgeBottomOffsetFromFoot = 8f;
    public const float TagHeight = 20f;
    public const float TagTopOffsetFromFoot = 20f;

    public readonly record struct Box(float X, float Y, float Width, float Height)
    {
        public float EndX => X + Width;
        public float EndY => Y + Height;

        public bool Intersects(Box other) =>
            X < other.EndX && EndX > other.X && Y < other.EndY && EndY > other.Y;

        public bool Inside(Box outer, float tolerance = 0.01f) =>
            X >= outer.X - tolerance && EndX <= outer.EndX + tolerance &&
            Y >= outer.Y - tolerance && EndY <= outer.EndY + tolerance;
    }

    public static float FootY(float footRectY, float footRectH) => footRectY + footRectH + FootOffsetBelowFootprint;

    public static Box ComputeNameBadge(float footRectX, float footRectY, float footRectW, float footRectH, float measuredTextWidth)
    {
        var maxWidth = Math.Max(1f, footRectW);
        var minWidth = Math.Min(BadgeMinWidth, maxWidth);
        var width = Math.Clamp(measuredTextWidth + BadgePaddingX, minWidth, maxWidth);
        // Bottom edge lands on footprint bottom (= footY - 8), which is also
        // 12px above the HP bar (drawn at footY + 4) and inside the footprint.
        var bottom = FootY(footRectY, footRectH) - BadgeBottomOffsetFromFoot;
        var height = Math.Min(BadgeHeight, Math.Max(1f, footRectH));
        var centerX = footRectX + footRectW * 0.5f;
        return new Box(centerX - width * 0.5f, bottom - height, width, height);
    }

    public static Box ComputeUpgradeTag(float footRectX, float footRectY, float footRectW, float footRectH, float measuredTextWidth)
    {
        var width = Math.Max(96f, measuredTextWidth + 18f);
        var footY = FootY(footRectY, footRectH);
        var centerX = footRectX + footRectW * 0.5f;
        // HP bar footY+4 (h6) and spawn bar footY+12 (h4) end at footY+16;
        // tag starts at footY+20 so it never paints over either bar.
        return new Box(centerX - width * 0.5f, footY + TagTopOffsetFromFoot, width, TagHeight);
    }

    // ------------------------------------------------------------------
    // §5.9 世界标签：夹紧屏幕内 + 纵向防重叠 + 按优先级隐藏
    // ------------------------------------------------------------------

    /// <summary>Margin kept on both sides of the screen for a world label.</summary>
    public const float ScreenMarginX = 8f;

    /// <summary>Margin kept above and below the screen for a world label.</summary>
    public const float ScreenMarginY = 8f;

    /// <summary>How many rows a label may be pushed up to dodge a neighbour.</summary>
    public const int MaxRowShift = 2;

    /// <summary>One row of vertical shift (badge height plus a 2px gap).</summary>
    public const float RowShiftHeight = BadgeHeight + 2f;

    /// <summary>
    /// Priority when two labels still collide after the row shift
    /// (§5.9: 选中 / 悬停 &gt; 施工中 &gt; 升级候选 &gt; 其他).
    /// </summary>
    public enum LabelPriority
    {
        Other = 0,
        UpgradeCandidate = 1,
        UnderConstruction = 2,
        SelectedOrHovered = 3,
    }

    /// <summary>One world label before placement.</summary>
    public readonly record struct LabelRequest(int Id, Box Rect, LabelPriority Priority);

    /// <summary>One world label after placement (hidden labels keep their clamped rect).</summary>
    public readonly record struct LabelPlacement(int Id, Box Rect, int RowShift, bool Hidden, LabelPriority Priority);

    /// <summary>
    /// Clamp a label into the screen, keeping 8px on the left and right edge
    /// (§5.9). A label wider than the usable width stays flush left.
    /// </summary>
    public static Box ClampToScreen(Box rect, float screenWidth, float screenHeight)
    {
        var left = ScreenMarginX;
        var right = screenWidth - ScreenMarginX;
        var x = right - rect.Width >= left
            ? Math.Clamp(rect.X, left, right - rect.Width)
            : left;

        var top = ScreenMarginY;
        var bottom = screenHeight - ScreenMarginY;
        var y = bottom - rect.Height >= top
            ? Math.Clamp(rect.Y, top, bottom - rect.Height)
            : top;

        return new Box(x, y, rect.Width, rect.Height);
    }

    /// <summary>
    /// Place a set of world labels: clamp them into the screen, push overlapping
    /// labels up by at most two rows, and hide the lower-priority one when they
    /// still collide. Results come back in the input order.
    /// </summary>
    public static IReadOnlyList<LabelPlacement> ResolveWorldLabels(
        IReadOnlyList<LabelRequest> requests,
        float screenWidth,
        float screenHeight)
    {
        if (requests is null || requests.Count == 0)
        {
            return Array.Empty<LabelPlacement>();
        }

        var ordered = requests
            .Select((request, index) => (request, index))
            .OrderByDescending(x => (int)x.request.Priority)
            .ThenBy(x => x.request.Rect.Y)
            .ThenBy(x => x.index)
            .ToList();

        var placed = new List<Box>(ordered.Count);
        var results = new LabelPlacement[requests.Count];
        foreach (var (request, index) in ordered)
        {
            var rect = ClampToScreen(request.Rect, screenWidth, screenHeight);
            var shift = 0;
            var candidate = rect;
            while (shift < MaxRowShift && placed.Any(other => other.Intersects(candidate)))
            {
                shift++;
                candidate = new Box(
                    rect.X,
                    Math.Max(rect.Y - shift * RowShiftHeight, ScreenMarginY),
                    rect.Width,
                    rect.Height);
            }

            if (placed.Any(other => other.Intersects(candidate)))
            {
                // Still colliding after the row shift: the higher-priority label
                // keeps the spot, this one is hidden.
                results[index] = new LabelPlacement(request.Id, rect, shift, true, request.Priority);
                continue;
            }

            placed.Add(candidate);
            results[index] = new LabelPlacement(request.Id, candidate, shift, false, request.Priority);
        }

        return results;
    }
}
