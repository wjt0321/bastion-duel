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
}
