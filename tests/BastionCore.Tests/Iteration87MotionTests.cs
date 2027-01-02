using BastionDuel.Core.Ui;

namespace BastionDuel.Core.Tests;

/// <summary>
/// §07 M1–M9: the motion spec as testable numbers. Every effect in the
/// table has at least one assertion here; the engine-side wiring (tweens, draw
/// passes) is guarded by tests/test_ui_motion_guard.py.
/// </summary>
public sealed class Iteration87MotionTests
{
    // ------------------------------------------------------------------
    // M1 面板入场 180ms 淡入 + 0.96 → 1.0
    // ------------------------------------------------------------------

    [Fact]
    public void M1PanelEnterFadesAndScalesInOver180Ms()
    {
        Assert.Equal(0.18, UiMotionLogic.PanelEnterSeconds, 6);
        Assert.Equal(0.0, UiMotionLogic.PanelEnterAlpha(0.0), 6);
        Assert.Equal(0.5, UiMotionLogic.PanelEnterAlpha(0.09), 6);
        Assert.Equal(1.0, UiMotionLogic.PanelEnterAlpha(0.18), 6);
        Assert.Equal(1.0, UiMotionLogic.PanelEnterAlpha(5.0), 6);

        Assert.Equal(0.96, UiMotionLogic.PanelEnterScale(0.0), 6);
        Assert.Equal(0.98, UiMotionLogic.PanelEnterScale(0.09), 6);
        Assert.Equal(1.0, UiMotionLogic.PanelEnterScale(0.18), 6);
    }

    // ------------------------------------------------------------------
    // M2 面板退场 120ms 淡出
    // ------------------------------------------------------------------

    [Fact]
    public void M2PanelExitFadesOutOver120Ms()
    {
        Assert.Equal(0.12, UiMotionLogic.PanelExitSeconds, 6);
        Assert.Equal(1.0, UiMotionLogic.PanelExitAlpha(0.0), 6);
        Assert.Equal(0.5, UiMotionLogic.PanelExitAlpha(0.06), 6);
        Assert.Equal(0.0, UiMotionLogic.PanelExitAlpha(0.12), 6);
        Assert.Equal(0.0, UiMotionLogic.PanelExitAlpha(5.0), 6);
    }

    // ------------------------------------------------------------------
    // M3 按钮按下 0.96（80ms），松开 120ms 回弹
    // ------------------------------------------------------------------

    [Fact]
    public void M3ButtonPressUsesSpecDurationsAndScale()
    {
        Assert.Equal(0.08, UiMotionLogic.PressSeconds, 6);
        Assert.Equal(0.12, UiMotionLogic.ReleaseSeconds, 6);
        Assert.Equal(0.96, UiMotionLogic.PressScale, 6);
    }

    // ------------------------------------------------------------------
    // M4 卡片悬停 上抬 2px + 边缘发光 120ms
    // ------------------------------------------------------------------

    [Fact]
    public void M4CardHoverLiftsTwoPxAndGlowsOver120Ms()
    {
        Assert.Equal(0.12, UiMotionLogic.CardHoverSeconds, 6);
        Assert.Equal(0.0, UiMotionLogic.CardHoverLift(0.0), 6);
        Assert.Equal(1.0, UiMotionLogic.CardHoverLift(0.06), 6);
        Assert.Equal(2.0, UiMotionLogic.CardHoverLift(0.12), 6);
        Assert.Equal(2.0, UiMotionLogic.CardHoverLift(1.0), 6);

        Assert.Equal(0.0, UiMotionLogic.CardHoverGlow(0.0), 6);
        Assert.Equal(1.0, UiMotionLogic.CardHoverGlow(0.12), 6);
    }

    // ------------------------------------------------------------------
    // M5 资源数字 300ms 补间 + 上浮 4px 淡出
    // ------------------------------------------------------------------

    [Fact]
    public void M5ResourceNumberTweensAndOldValueFloatsAway()
    {
        Assert.Equal(0.30, UiMotionLogic.ResourceTweenSeconds, 6);
        Assert.Equal(100.0, UiMotionLogic.ResourceTweenValue(100.0, 200.0, 0.0), 6);
        Assert.Equal(150.0, UiMotionLogic.ResourceTweenValue(100.0, 200.0, 0.15), 6);
        Assert.Equal(200.0, UiMotionLogic.ResourceTweenValue(100.0, 200.0, 0.30), 6);
        Assert.Equal(200.0, UiMotionLogic.ResourceTweenValue(100.0, 200.0, 2.0), 6);

        Assert.Equal(0.0, UiMotionLogic.ResourceFloatOffset(0.0), 6);
        Assert.Equal(2.0, UiMotionLogic.ResourceFloatOffset(0.15), 6);
        Assert.Equal(4.0, UiMotionLogic.ResourceFloatOffset(0.30), 6);
        Assert.Equal(1.0, UiMotionLogic.ResourceGhostAlpha(0.0), 6);
        Assert.Equal(0.0, UiMotionLogic.ResourceGhostAlpha(0.30), 6);
    }

    // ------------------------------------------------------------------
    // M6 主堡血条延迟白条：400ms 保持 + 600ms 收缩
    // ------------------------------------------------------------------

    [Fact]
    public void M6CastleLagBarHoldsThenShrinks()
    {
        Assert.Equal(0.40, UiMotionLogic.CastleLagHoldSeconds, 6);
        Assert.Equal(0.60, UiMotionLogic.CastleLagShrinkSeconds, 6);

        Assert.Equal(1.0, UiMotionLogic.CastleLagFraction(1.0, 0.5, 0.0), 6);
        Assert.Equal(1.0, UiMotionLogic.CastleLagFraction(1.0, 0.5, 0.40), 6);
        Assert.Equal(0.75, UiMotionLogic.CastleLagFraction(1.0, 0.5, 0.70), 6);
        Assert.Equal(0.5, UiMotionLogic.CastleLagFraction(1.0, 0.5, 1.00), 6);
        Assert.Equal(0.5, UiMotionLogic.CastleLagFraction(1.0, 0.5, 3.00), 6);
    }

    [Fact]
    public void M6CastleLagBarNeverDrawsBelowCurrentHealth()
    {
        // Healing or a stale start value must never widen the bar past real health.
        Assert.Equal(0.4, UiMotionLogic.CastleLagFraction(0.3, 0.4, 0.0), 6);
        Assert.Equal(0.4, UiMotionLogic.CastleLagFraction(0.4, 0.4, 0.5), 6);
    }

    // ------------------------------------------------------------------
    // M7 警报横幅 滑入 200ms / 停留 2.5s / 滑出 200ms
    // ------------------------------------------------------------------

    [Fact]
    public void M7BannerSlidesInHoldsAndSlidesOut()
    {
        Assert.Equal(2.9, UiMotionLogic.BannerTotalSeconds, 6);
        Assert.Equal(0.0, UiMotionLogic.BannerAlpha(0.0), 6);
        Assert.Equal(0.5, UiMotionLogic.BannerAlpha(0.10), 6);
        Assert.Equal(1.0, UiMotionLogic.BannerAlpha(0.20), 6);
        Assert.Equal(1.0, UiMotionLogic.BannerAlpha(2.70), 6);
        Assert.Equal(0.5, UiMotionLogic.BannerAlpha(2.80), 6);
        Assert.Equal(0.0, UiMotionLogic.BannerAlpha(2.90), 6);

        Assert.Equal(12.0, UiMotionLogic.BannerOffsetY(0.0), 6);
        Assert.Equal(0.0, UiMotionLogic.BannerOffsetY(0.20), 6);
        Assert.Equal(0.0, UiMotionLogic.BannerOffsetY(2.70), 6);
        Assert.Equal(12.0, UiMotionLogic.BannerOffsetY(2.90), 6);
    }

    // ------------------------------------------------------------------
    // M8 Toast / 敌方商店播报 上浮 12px + 淡出 1.6s
    // ------------------------------------------------------------------

    [Fact]
    public void M8ToastHoldsThenFloatsUpAndFades()
    {
        Assert.Equal(1.6, UiMotionLogic.ToastFadeSeconds, 6);
        Assert.Equal(4.0, UiMotionLogic.ToastTotalSeconds, 6);
        Assert.Equal(1.0, UiMotionLogic.ToastAlpha(0.10), 6);
        Assert.Equal(1.0, UiMotionLogic.ToastAlpha(2.40), 6);
        Assert.Equal(0.5, UiMotionLogic.ToastAlpha(3.20), 6);
        Assert.Equal(0.0, UiMotionLogic.ToastAlpha(4.00), 6);

        Assert.Equal(0.0, UiMotionLogic.ToastOffsetY(2.40), 6);
        Assert.Equal(6.0, UiMotionLogic.ToastOffsetY(3.20), 6);
        Assert.Equal(12.0, UiMotionLogic.ToastOffsetY(4.00), 6);
    }

    // ------------------------------------------------------------------
    // M9 确认弹窗 入场 180ms + 背景压暗 40%
    // ------------------------------------------------------------------

    [Fact]
    public void M9ConfirmBackdropDarkensToFortyPercentOver180Ms()
    {
        Assert.Equal(0.18, UiMotionLogic.ConfirmEnterSeconds, 6);
        Assert.Equal(0.40, UiMotionLogic.ConfirmBackdropMaxAlpha, 6);
        Assert.Equal(0.0, UiMotionLogic.ConfirmBackdropAlpha(0.0), 6);
        Assert.Equal(0.20, UiMotionLogic.ConfirmBackdropAlpha(0.09), 6);
        Assert.Equal(0.40, UiMotionLogic.ConfirmBackdropAlpha(0.18), 6);
        Assert.Equal(0.40, UiMotionLogic.ConfirmBackdropAlpha(3.0), 6);
    }

    // ------------------------------------------------------------------
    // 健壮性：所有曲线自己夹紧，调用方不需要再判越界
    // ------------------------------------------------------------------

    [Fact]
    public void EveryCurveClampsOutOfRangeAges()
    {
        Assert.Equal(0.0, UiMotionLogic.PanelEnterAlpha(-1.0), 6);
        Assert.Equal(0.0, UiMotionLogic.PanelExitAlpha(-1.0) - 1.0, 6);
        Assert.Equal(1.0, UiMotionLogic.PanelExitAlpha(-1.0), 6);
        Assert.Equal(0.0, UiMotionLogic.CardHoverLift(-0.5), 6);
        Assert.Equal(0.0, UiMotionLogic.ResourceFloatOffset(-0.5), 6);
        Assert.Equal(0.0, UiMotionLogic.BannerAlpha(-0.5), 6);
        Assert.Equal(0.0, UiMotionLogic.ToastAlpha(-0.5), 6);
        Assert.Equal(0.0, UiMotionLogic.ConfirmBackdropAlpha(-0.5), 6);
        Assert.Equal(0.0, UiMotionLogic.Clamp01(double.NegativeInfinity), 6);
        Assert.Equal(1.0, UiMotionLogic.Clamp01(double.PositiveInfinity), 6);
    }
}