namespace BastionDuel.Core.Ui;

/// <summary>
/// Pure math for the two-press demolition confirm (§08 I3): how far
/// the key cap is filled while the confirm window runs open, and what the
/// player gets back. Godot-free so xUnit can test it offline.
/// </summary>
public static class DemolishHoldLogic
{
    /// <summary>Length of the confirm window in milliseconds.</summary>
    public const int WindowMs = 3000;

    /// <summary>Share of the gold cost that is refunded.</summary>
    public const float GoldRefundRatio = 0.5f;

    /// <summary>Wood is never refunded; the hint must say so.</summary>
    public const bool RefundsLumber = false;

    /// <summary>
    /// Hint text shown next to the key cap while the window is open. Same
    /// wording as the world hover footer and the help page: 返 50% 金，不退木材.
    /// </summary>
    public const string RefundHint = "返 50% 金，不退木材";

    /// <summary>Start of the confirm window, derived from its deadline.</summary>
    public static long StartMs(long confirmUntilMs) => confirmUntilMs - WindowMs;

    /// <summary>True while the confirm window is still open.</summary>
    public static bool IsOpen(long nowMs, long confirmUntilMs) => nowMs < confirmUntilMs;

    /// <summary>
    /// Key cap fill in the 0..1 range: 0 when the window opens, 1 when it
    /// expires, clamped outside the window.
    /// </summary>
    public static float Progress(long nowMs, long confirmUntilMs)
    {
        var start = StartMs(confirmUntilMs);
        if (nowMs <= start)
        {
            return 0f;
        }

        if (nowMs >= confirmUntilMs)
        {
            return 1f;
        }

        return (float)((double)(nowMs - start) / WindowMs);
    }

    /// <summary>Gold given back for a demolition (rounded down).</summary>
    public static int RefundGold(int goldCost) =>
        (int)Math.Floor(Math.Max(0, goldCost) * GoldRefundRatio);

    /// <summary>Hint line with the live progress percentage.</summary>
    public static string HoldHint(float progress)
    {
        var pct = (int)Math.Round(Math.Clamp(progress, 0f, 1f) * 100f);
        return $"再按一次确认拆除（{RefundHint}）· {pct}%";
    }
}
