namespace BastionDuel.Core.Ui;

/// <summary>
/// Pure modal-overlay / floating-HUD layering rules shared by Main.cs and xUnit
/// tests. Fixes the 2027-01-02 playtest regressions where the confirm dialog
/// opened behind the full-screen menu (ZIndex 0 below menu, hover HUD at ZIndex
/// 100 above dialog) and onboarding chip ignored modal panels.
/// </summary>
public static class HudOverlayPolicy
{
    /// <summary>Confirm dialog must outrank every floating card and full-screen panel.</summary>
    public const int ConfirmDialogZIndex = 200;

    /// <summary>Floating hover card sits below confirm dialog (200) and above onboarding chip.</summary>
    public const int HoverHudZIndex = 100;

    /// <summary>Onboarding chip sits below hover card and confirm dialog.</summary>
    public const int OnboardingHudZIndex = 90;

    public static bool IsModalOverlayOpen(
        bool confirmOpen,
        bool pauseVisible,
        bool itemShopOpen,
        bool resultVisible,
        bool helpVisible,
        bool encyclopediaVisible,
        bool settingsVisible,
        bool blessingVisible) =>
        confirmOpen || pauseVisible || itemShopOpen || resultVisible ||
        helpVisible || encyclopediaVisible || settingsVisible || blessingVisible;

    /// <summary>Floating hover HUD is hidden whenever a modal overlay is open (or pointer/drag invalid).</summary>
    public static bool ShouldShowHoverHud(bool modalOverlayOpen, bool pointerValid, bool dragging) =>
        !modalOverlayOpen && pointerValid && !dragging;

    /// <summary>Onboarding tips are hidden while a modal overlay is open.</summary>
    public static bool ShouldShowOnboarding(bool inBattle, bool modalOverlayOpen) =>
        inBattle && !modalOverlayOpen;

    /// <summary>Shop tip is never re-shown after the player chose "skip all".</summary>
    public static bool ShouldPresentShopTip(bool guideSkippedAll, bool shopStepDone) =>
        !guideSkippedAll && !shopStepDone;

    /// <summary>
    /// Quiet window after clicking "知道了": without it, the next tip (e.g. shop
    /// tip) pops up at the same spot under the cursor on the very next frame and
    /// feels like the dismiss button did nothing.
    /// </summary>
    public const double OnboardingDismissCooldownSeconds = 6.0;

    public static bool IsOutsideOnboardingCooldown(double nowGameSeconds, double lastDismissGameSeconds) =>
        lastDismissGameSeconds < 0 || nowGameSeconds - lastDismissGameSeconds >= OnboardingDismissCooldownSeconds;

    /// <summary>
    /// Only scripted R-hotkey automation skips the modal (input probe / soak
    /// assert immediate restart). Real button clicks ALWAYS open the dialog,
    /// even during capture or hud-interact probe runs so its layering is tested.
    /// </summary>
    public static bool ShouldAutoExecuteConfirm(ConfirmTrigger trigger, bool scriptedRun) =>
        scriptedRun && trigger == ConfirmTrigger.HotkeyR;
}
