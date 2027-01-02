using BastionDuel.Core.Ui;

namespace BastionDuel.Game;

/// <summary>
/// Pure UI geometry and confirmation rules for hotkeys, placement bounds and
/// voluntary demolition. Godot-free so it can be unit-tested offline.
/// </summary>
public static class HudShortcutLogic
{
    public const int DemolishConfirmWindowMs = DemolishHoldLogic.WindowMs;

    /// <summary>Share of the demolition gold cost that is refunded (§08 I3).</summary>
    public const float DemolishRefundGoldRatio = DemolishHoldLogic.GoldRefundRatio;

    /// <summary>Wood is never refunded by a demolition (§08 I3).</summary>
    public const bool DemolishRefundsLumber = DemolishHoldLogic.RefundsLumber;

    /// <summary>Hint line for the demolition key cap: refund rule plus live progress.</summary>
    public const string DemolishRefundHint = DemolishHoldLogic.RefundHint;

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

    /// <summary>
    /// Start of the demolition confirm window, derived from its deadline: the
    /// game only keeps the deadline, so the progress fill is computed back from it.
    /// </summary>
    public static long DemolishConfirmStartMs(long confirmUntilMs) => DemolishHoldLogic.StartMs(confirmUntilMs);

    /// <summary>
    /// Key cap fill (0..1) while the demolition confirm window is open: 0 when
    /// the window opens, 1 when it expires, clamped outside the window.
    /// </summary>
    public static float DemolishHoldProgress(long nowMs, long confirmUntilMs) =>
        DemolishHoldLogic.Progress(nowMs, confirmUntilMs);

    /// <summary>Gold given back for a demolition (rounded down); wood is never returned.</summary>
    public static int DemolishRefundGold(int goldCost) => DemolishHoldLogic.RefundGold(goldCost);

    /// <summary>Hint line shown while the demolition confirm window runs.</summary>
    public static string DemolishHoldHint(float progress) => DemolishHoldLogic.HoldHint(progress);

    public static string WorldBuildingFooter(bool isPlayer, bool hasUpgradeBranch) =>
        !isPlayer
            ? "敌方建筑情报（只读）。"
            : hasUpgradeBranch
                ? "选中后按 U 快捷升级；按 Delete 两次确认拆除（返 50% 金，不退木材）；拖动可换位。"
                : "本建筑无可升级分支；按 Delete 两次确认拆除（返 50% 金，不退木材）；拖动可换位。";
}
