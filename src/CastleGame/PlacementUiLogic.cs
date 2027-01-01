namespace BastionDuel.Game;

/// <summary>
/// Pure rule for keeping a failed placement error message and red preview alive
/// briefly after a click, so the next frame's preview refresh does not instantly
/// overwrite it with green "left click to buy" text while the cursor stays put.
/// </summary>
public static class PlacementUiLogic
{
    public const int PlacementErrorHoldMs = 2000;
    public const double PlacementErrorMoveReleaseRadius = 24.0;

    public static bool ShouldHoldPlacementError(
        long nowMs,
        long holdUntilMs,
        double currentX,
        double currentY,
        double anchorX,
        double anchorY)
    {
        if (nowMs >= holdUntilMs)
        {
            return false;
        }

        var dx = currentX - anchorX;
        var dy = currentY - anchorY;
        return dx * dx + dy * dy < PlacementErrorMoveReleaseRadius * PlacementErrorMoveReleaseRadius;
    }
}
