namespace BastionDuel.Core.Ui;

/// <summary>
/// 87.6 motion spec (§07 M1–M9) as pure numbers, so the whole table can be
/// unit-tested without the engine. Engine code reads these constants and curves:
/// tween wiring lives in BastionDuel.Game.UiMotion and the BattleView draw passes.
///
/// Every age argument is seconds since the effect started. Every curve clamps its
/// own progress, so callers never need to guard out-of-range ages.
/// </summary>
public static class UiMotionLogic
{
    // M1 面板入场：180ms 淡入 + 0.96 → 1.0 缩放
    public const double PanelEnterSeconds = 0.18;
    public const double PanelEnterFromScale = 0.96;

    // M2 面板退场：120ms 淡出
    public const double PanelExitSeconds = 0.12;

    // M3 按钮按下：缩放 0.96（80ms），松开 120ms 回弹
    public const double PressSeconds = 0.08;
    public const double ReleaseSeconds = 0.12;
    public const double PressScale = 0.96;

    // M4 卡片悬停：上抬 2px + 边缘发光 120ms
    public const double CardHoverSeconds = 0.12;
    public const double CardHoverLiftPx = 2.0;

    // M5 金 / 木 / 击杀 / 兵口数字变化：300ms 补间 + 上浮 4px 淡出
    public const double ResourceTweenSeconds = 0.30;
    public const double ResourceFloatPx = 4.0;

    // M6 主堡血条延迟白条：掉血先出白条，400ms 后 600ms 收缩
    public const double CastleLagHoldSeconds = 0.40;
    public const double CastleLagShrinkSeconds = 0.60;

    // M7 警报横幅：滑入 200ms / 停留 2.5s / 滑出 200ms
    public const double BannerInSeconds = 0.20;
    public const double BannerHoldSeconds = 2.5;
    public const double BannerOutSeconds = 0.20;
    public const double BannerSlidePx = 12.0;

    // M8 Toast / 敌方商店播报：上浮 12px + 淡出 1.6s（先停留 2.4s，总长 4s）
    public const double ToastHoldSeconds = 2.4;
    public const double ToastFadeSeconds = 1.6;
    public const double ToastFloatPx = 12.0;

    // M9 确认弹窗：入场 180ms + 背景压暗 40%
    public const double ConfirmEnterSeconds = 0.18;
    public const double ConfirmBackdropMaxAlpha = 0.40;

    /// <summary>M7 total on-screen time: slide in + hold + slide out.</summary>
    public static double BannerTotalSeconds => BannerInSeconds + BannerHoldSeconds + BannerOutSeconds;

    /// <summary>M8 total on-screen time: hold + float out.</summary>
    public static double ToastTotalSeconds => ToastHoldSeconds + ToastFadeSeconds;

    public static double Clamp01(double value) => value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value;

    /// <summary>M1 alpha 0 → 1 over 180ms.</summary>
    public static double PanelEnterAlpha(double age) => Clamp01(age / PanelEnterSeconds);

    /// <summary>M1 scale 0.96 → 1.0 over 180ms (the tween adds the overshoot).</summary>
    public static double PanelEnterScale(double age) =>
        PanelEnterFromScale + ((1.0 - PanelEnterFromScale) * Clamp01(age / PanelEnterSeconds));

    /// <summary>M2 alpha 1 → 0 over 120ms.</summary>
    public static double PanelExitAlpha(double age) => 1.0 - Clamp01(age / PanelExitSeconds);

    /// <summary>M4 lift 0 → 2px over 120ms.</summary>
    public static double CardHoverLift(double age) => CardHoverLiftPx * Clamp01(age / CardHoverSeconds);

    /// <summary>M4 edge glow 0 → 1 over 120ms.</summary>
    public static double CardHoverGlow(double age) => Clamp01(age / CardHoverSeconds);

    /// <summary>M5 displayed number: from → to over 300ms.</summary>
    public static double ResourceTweenValue(double from, double to, double age) =>
        from + ((to - from) * Clamp01(age / ResourceTweenSeconds));

    /// <summary>M5 old number floats up 0 → 4px over the same 300ms.</summary>
    public static double ResourceFloatOffset(double age) => ResourceFloatPx * Clamp01(age / ResourceTweenSeconds);

    /// <summary>M5 old number fades 1 → 0 over the same 300ms.</summary>
    public static double ResourceGhostAlpha(double age) => 1.0 - Clamp01(age / ResourceTweenSeconds);

    /// <summary>
    /// M6 white lag bar: holds the pre-damage fraction for 400ms, then shrinks to the
    /// current fraction over 600ms. Never below the current fraction, so healing or a
    /// stale start value cannot draw a bar wider than the real one.
    /// </summary>
    public static double CastleLagFraction(double startFraction, double currentFraction, double age)
    {
        if (startFraction <= currentFraction)
        {
            return currentFraction;
        }

        if (age <= CastleLagHoldSeconds)
        {
            return startFraction;
        }

        var shrink = Clamp01((age - CastleLagHoldSeconds) / CastleLagShrinkSeconds);
        return startFraction + ((currentFraction - startFraction) * shrink);
    }

    /// <summary>M7 alpha: 200ms in, 2.5s at full, 200ms out.</summary>
    public static double BannerAlpha(double age)
    {
        if (age <= 0.0)
        {
            return 0.0;
        }

        if (age < BannerInSeconds)
        {
            return age / BannerInSeconds;
        }

        if (age <= BannerInSeconds + BannerHoldSeconds)
        {
            return 1.0;
        }

        return 1.0 - Clamp01((age - BannerInSeconds - BannerHoldSeconds) / BannerOutSeconds);
    }

    /// <summary>M7 vertical offset (upwards, in px): 12px while sliding in or out.</summary>
    public static double BannerOffsetY(double age) => (1.0 - BannerAlpha(age)) * BannerSlidePx;

    /// <summary>M8 alpha: full for 2.4s, then 1 → 0 over 1.6s.</summary>
    public static double ToastAlpha(double age)
    {
        if (age <= 0.0)
        {
            return 0.0;
        }

        if (age <= ToastHoldSeconds)
        {
            return 1.0;
        }

        return 1.0 - Clamp01((age - ToastHoldSeconds) / ToastFadeSeconds);
    }

    /// <summary>M8 float 0 → 12px during the 1.6s fade.</summary>
    public static double ToastOffsetY(double age)
    {
        if (age <= ToastHoldSeconds)
        {
            return 0.0;
        }

        return ToastFloatPx * Clamp01((age - ToastHoldSeconds) / ToastFadeSeconds);
    }

    /// <summary>M9 backdrop alpha 0 → 0.40 over 180ms.</summary>
    public static double ConfirmBackdropAlpha(double age) =>
        ConfirmBackdropMaxAlpha * Clamp01(age / ConfirmEnterSeconds);
}