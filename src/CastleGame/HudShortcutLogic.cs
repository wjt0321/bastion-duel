namespace BastionDuel.Game;

/// <summary>
/// Pure UI geometry and confirmation rules for hotkeys, placement bounds and
/// voluntary demolition. Godot-free so it can be unit-tested offline.
/// </summary>
public static class HudShortcutLogic
{
    public const int DemolishConfirmWindowMs = 3000;

    /// <summary>
    /// A placed footprint's bottom edge must stay above the bottom HUD panel top.
    /// In the default layout the Core plot bottom (852) already sits below 858, so
    /// this never rejects anything default mode allows; in the experimental Tall
    /// card style (panel top 784) it prevents hiding footprints beneath the panel.
    /// </summary>
    public static bool FitsAboveBottomPanel(double centerY, double halfHeight, double bottomPanelTop) =>
        double.IsFinite(centerY) &&
        double.IsFinite(halfHeight) &&
        centerY + halfHeight <= bottomPanelTop - 1.0;

    public static bool IsDemolishConfirmationActive(
        long nowMs,
        long confirmUntilMs,
        int pendingSlot,
        int requestedSlot) =>
        pendingSlot >= 0 &&
        pendingSlot == requestedSlot &&
        nowMs < confirmUntilMs;

    public static string WorldBuildingFooter(bool isPlayer, bool hasUpgradeBranch) =>
        !isPlayer
            ? "敌方建筑情报（只读）。"
            : hasUpgradeBranch
                ? "选中后按 U 快捷升级；按 Delete 两次确认拆除（返 50% 金，不退木材）；拖动可换位。"
                : "本建筑无可升级分支；按 Delete 两次确认拆除（返 50% 金，不退木材）；拖动可换位。";
}
