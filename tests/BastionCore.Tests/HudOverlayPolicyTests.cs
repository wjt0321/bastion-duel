using BastionDuel.Core.Ui;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Regression tests for the 2027-01-02 modal layering / floating HUD / onboarding
/// close bugs: confirm dialog must sit above menu and hover card, hover card and
/// onboarding must disappear behind modal overlays, and real button triggers must
/// never silently execute quit/restart without confirmation.
/// </summary>
public sealed class HudOverlayPolicyTests
{
    [Fact]
    public void ZIndicesKeepConfirmDialogAboveHoverCardAndOnboarding()
    {
        Assert.True(HudOverlayPolicy.ConfirmDialogZIndex > HudOverlayPolicy.HoverHudZIndex);
        Assert.True(HudOverlayPolicy.HoverHudZIndex > HudOverlayPolicy.OnboardingHudZIndex);
    }

    [Theory]
    [InlineData(true, false, false, false, false, false, false, false)]
    [InlineData(false, true, false, false, false, false, false, false)]
    [InlineData(false, false, true, false, false, false, false, false)]
    [InlineData(false, false, false, true, false, false, false, false)]
    [InlineData(false, false, false, false, true, false, false, false)]
    [InlineData(false, false, false, false, false, true, false, false)]
    [InlineData(false, false, false, false, false, false, true, false)]
    [InlineData(false, false, false, false, false, false, false, true)]
    public void AnyModalOverlayIsDetected(
        bool confirm, bool pause, bool shop, bool result, bool help, bool encyclopedia, bool settings, bool blessing)
    {
        Assert.True(HudOverlayPolicy.IsModalOverlayOpen(
            confirm, pause, shop, result, help, encyclopedia, settings, blessing));
    }

    [Fact]
    public void NoModalOverlayMeansNotModal()
    {
        Assert.False(HudOverlayPolicy.IsModalOverlayOpen(false, false, false, false, false, false, false, false));
    }

    [Fact]
    public void HoverHudIsSuppressedByModalAndInvalidPointerOrDrag()
    {
        Assert.True(HudOverlayPolicy.ShouldShowHoverHud(modalOverlayOpen: false, pointerValid: true, dragging: false));
        Assert.False(HudOverlayPolicy.ShouldShowHoverHud(modalOverlayOpen: true, pointerValid: true, dragging: false));
        Assert.False(HudOverlayPolicy.ShouldShowHoverHud(modalOverlayOpen: false, pointerValid: false, dragging: false));
        Assert.False(HudOverlayPolicy.ShouldShowHoverHud(modalOverlayOpen: false, pointerValid: true, dragging: true));
    }

    [Fact]
    public void OnboardingHiddenBehindModalAndShopTipRespectsSkipAll()
    {
        Assert.True(HudOverlayPolicy.ShouldShowOnboarding(inBattle: true, modalOverlayOpen: false));
        Assert.False(HudOverlayPolicy.ShouldShowOnboarding(inBattle: true, modalOverlayOpen: true));
        Assert.False(HudOverlayPolicy.ShouldShowOnboarding(inBattle: false, modalOverlayOpen: false));

        Assert.True(HudOverlayPolicy.ShouldPresentShopTip(guideSkippedAll: false, shopStepDone: false));
        Assert.False(HudOverlayPolicy.ShouldPresentShopTip(guideSkippedAll: true, shopStepDone: false));
        Assert.False(HudOverlayPolicy.ShouldPresentShopTip(guideSkippedAll: false, shopStepDone: true));
    }

    [Fact]
    public void OnlyScriptedHotkeyRAutoExecutesAndButtonsAlwaysConfirm()
    {
        Assert.True(HudOverlayPolicy.ShouldAutoExecuteConfirm(ConfirmTrigger.HotkeyR, scriptedRun: true));
        Assert.False(HudOverlayPolicy.ShouldAutoExecuteConfirm(ConfirmTrigger.HotkeyR, scriptedRun: false));
        Assert.False(HudOverlayPolicy.ShouldAutoExecuteConfirm(ConfirmTrigger.TopBarExit, scriptedRun: true));
        Assert.False(HudOverlayPolicy.ShouldAutoExecuteConfirm(ConfirmTrigger.PausePanelMenu, scriptedRun: true));
        Assert.False(HudOverlayPolicy.ShouldAutoExecuteConfirm(ConfirmTrigger.PausePanelRestart, scriptedRun: true));
    }

    [Fact]
    public void ReturnToMenuDialogConfirmsMenuNotQuit()
    {
        Assert.Equal(ConfirmDialogLogic.MenuAction, ConfirmDialogLogic.DefaultConfirmAction(ConfirmKind.ReturnToMenu));
        Assert.Equal(
            ConfirmDialogLogic.MenuAction,
            ConfirmDialogLogic.ResolveKey(ConfirmKind.ReturnToMenu, ConfirmKeyRole.Enter, dialogOpen: true));
        Assert.Equal(
            ConfirmDialogLogic.ResumeAction,
            ConfirmDialogLogic.Buttons(ConfirmKind.ReturnToMenu).Last().ActionKey);
        Assert.DoesNotContain(ConfirmDialogLogic.Buttons(ConfirmKind.ReturnToMenu), b => b.ActionKey == ConfirmDialogLogic.QuitAction);
    }

    [Fact]
    public void SkipAllMarksGuideDoneAndDismissStepMarksOnlyCurrentBit()
    {
        var sim = CreateMinimalSim();
        var ctx = new BastionDuel.Game.GuideFrameContext(false, false, false);

        var state = new BastionDuel.Game.OnboardingGuideState();
        var tip = state.Evaluate(sim, ctx, _ => "1");
        Assert.NotNull(tip);
        Assert.Equal(BastionDuel.Game.OnboardingStep.BuildFirstProduction, tip!.Step);

        state.DismissCurrentStep();
        Assert.Equal(BastionDuel.Game.OnboardingGuideState.BuildFirstBit, state.CompletedMask & BastionDuel.Game.OnboardingGuideState.BuildFirstBit);
        Assert.False(state.SkippedAll);
        var nextTip = state.Evaluate(sim, ctx, _ => "1");
        Assert.True(nextTip is null || nextTip.Step != BastionDuel.Game.OnboardingStep.BuildFirstProduction);

        state.SkipAll();
        Assert.True(state.SkippedAll);
        Assert.True(state.Done);
        Assert.Null(state.Evaluate(sim, ctx, _ => "1"));
        Assert.False(HudOverlayPolicy.ShouldPresentShopTip(state.SkippedAll, shopStepDone: false));
    }

    [Fact]
    public void DismissCooldownPreventsInstantNextTipUnderCursor()
    {
        Assert.True(HudOverlayPolicy.IsOutsideOnboardingCooldown(nowGameSeconds: 10, lastDismissGameSeconds: -1));
        Assert.False(HudOverlayPolicy.IsOutsideOnboardingCooldown(nowGameSeconds: 10, lastDismissGameSeconds: 9));
        Assert.False(HudOverlayPolicy.IsOutsideOnboardingCooldown(nowGameSeconds: 14.9, lastDismissGameSeconds: 9));
        Assert.True(HudOverlayPolicy.IsOutsideOnboardingCooldown(nowGameSeconds: 15.1, lastDismissGameSeconds: 9));

        var sim = CreateMinimalSim();
        var ctx = new BastionDuel.Game.GuideFrameContext(false, false, false);
        var state = new BastionDuel.Game.OnboardingGuideState();
        Assert.NotNull(state.Evaluate(sim, ctx, _ => "1"));
        state.DismissCurrentStep(sim.Tick);

        // Immediately after dismiss: silent cooldown window, no replacement tip.
        for (var i = 0; i < 30; i++)
        {
            Assert.Null(state.Evaluate(sim, ctx, _ => "1"));
            sim.Step();
        }

        // After cooldown expires: a later lesson may appear, never the dismissed one.
        for (var i = 0; i < BastionDuel.Game.OnboardingGuideState.DismissCooldownTicks + 5; i++)
        {
            sim.Step();
        }
        var after = state.Evaluate(sim, ctx, _ => "1");
        Assert.True(after is null || after.Step != BastionDuel.Game.OnboardingStep.BuildFirstProduction);
    }

    private static BastionDuel.Core.Simulation.BattleSimulation CreateMinimalSim()
    {
        var data = BastionDuel.Core.Data.GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return new BastionDuel.Core.Simulation.BattleSimulation(
            data, seed: 12345, enableAi: false,
            enableTechMode: false, enableNuclearMode: false,
            playerRace: "人類", enemyRace: "人類");
    }
}
