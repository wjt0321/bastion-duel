using BastionDuel.Core.Ui;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// §08 I1/I2 (confirmation dialog), I3 (demolition progress) and
/// §5.9 (world label geometry).
/// </summary>
public sealed class Iteration87InteractionAndLabelTests
{
    // ------------------------------------------------------------------
    // I1 / I2 确认弹窗
    // ------------------------------------------------------------------

    [Fact]
    public void ExitDialogOffersQuitAndCancel()
    {
        var buttons = ConfirmDialogLogic.Buttons(ConfirmKind.ExitGame);
        Assert.Equal(new[] { "quit", "cancel" }, buttons.Select(b => b.ActionKey));
        Assert.True(buttons.Single(b => b.ActionKey == ConfirmDialogLogic.QuitAction).IsDestructive);
        Assert.False(buttons.Single(b => b.ActionKey == ConfirmDialogLogic.CancelAction).IsDestructive);
    }

    [Fact]
    public void RestartDialogOffersRestartAndCancel()
    {
        var buttons = ConfirmDialogLogic.Buttons(ConfirmKind.RestartBattle);
        Assert.Equal(new[] { "restart", "cancel" }, buttons.Select(b => b.ActionKey));
        Assert.True(buttons.Single(b => b.ActionKey == ConfirmDialogLogic.RestartAction).IsDestructive);
        Assert.True(ConfirmDialogLogic.IsCancel(ConfirmDialogLogic.CancelAction));
        Assert.False(ConfirmDialogLogic.IsCancel(ConfirmDialogLogic.RestartAction));
    }

    [Fact]
    public void EscapeCancelsAndEnterConfirms()
    {
        Assert.Equal(
            ConfirmDialogLogic.CancelAction,
            ConfirmDialogLogic.ResolveKey(ConfirmKind.ExitGame, ConfirmKeyRole.Escape, dialogOpen: true));
        Assert.Equal(
            ConfirmDialogLogic.QuitAction,
            ConfirmDialogLogic.ResolveKey(ConfirmKind.ExitGame, ConfirmKeyRole.Enter, dialogOpen: true));
        Assert.Equal(
            ConfirmDialogLogic.RestartAction,
            ConfirmDialogLogic.ResolveKey(ConfirmKind.RestartBattle, ConfirmKeyRole.Enter, dialogOpen: true));
        Assert.Equal(
            ConfirmDialogLogic.CancelAction,
            ConfirmDialogLogic.ResolveKey(ConfirmKind.RestartBattle, ConfirmKeyRole.Escape, dialogOpen: true));
        Assert.Null(ConfirmDialogLogic.ResolveKey(ConfirmKind.ExitGame, ConfirmKeyRole.None, dialogOpen: true));
    }

    [Fact]
    public void ClosedDialogLetsTheKeyPassThrough()
    {
        Assert.Null(ConfirmDialogLogic.ResolveKey(ConfirmKind.ExitGame, ConfirmKeyRole.Escape, dialogOpen: false));
        Assert.Null(ConfirmDialogLogic.ResolveKey(ConfirmKind.RestartBattle, ConfirmKeyRole.Enter, dialogOpen: false));
    }

    [Fact]
    public void UnpausedStateUsesTopBarAndToolSlotTriggers()
    {
        Assert.Equal(
            ConfirmKind.ExitGame,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.TopBarExit, paused: false)!.Value);
        Assert.Equal(
            ConfirmKind.RestartBattle,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.ToolSlotRestart, paused: false)!.Value);
        Assert.Equal(
            ConfirmKind.RestartBattle,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.HotkeyR, paused: false)!.Value);
        Assert.Null(ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelRestart, paused: false));
        Assert.Null(ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelQuit, paused: false));
        Assert.Null(ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelMenu, paused: false));
    }

    [Fact]
    public void PausedStateOnlyOffersPausePanelTriggers()
    {
        Assert.Equal(
            ConfirmKind.RestartBattle,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelRestart, paused: true)!.Value);
        Assert.Equal(
            ConfirmKind.ExitGame,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelQuit, paused: true)!.Value);
        Assert.Equal(
            ConfirmKind.ReturnToMenu,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.PausePanelMenu, paused: true)!.Value);
        Assert.Null(ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.TopBarExit, paused: true));
        Assert.Null(ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.ToolSlotRestart, paused: true));
        // R stays live while paused (§08 I2).
        Assert.Equal(
            ConfirmKind.RestartBattle,
            ConfirmDialogLogic.KindForTrigger(ConfirmTrigger.HotkeyR, paused: true)!.Value);
    }

    // ------------------------------------------------------------------
    // I3 拆除二次按键进度
    // ------------------------------------------------------------------

    [Fact]
    public void DemolishProgressFillsTheKeyCapOverTheWindow()
    {
        const long until = 10_000L;
        var start = HudShortcutLogic.DemolishConfirmStartMs(until);
        Assert.Equal(7_000L, start);

        Assert.Equal(0f, HudShortcutLogic.DemolishHoldProgress(start, until), 3);
        Assert.Equal(0.5f, HudShortcutLogic.DemolishHoldProgress(8_500L, until), 3);
        Assert.Equal(1f, HudShortcutLogic.DemolishHoldProgress(10_000L, until), 3);
    }

    [Fact]
    public void DemolishProgressIsClampedOutsideTheWindow()
    {
        const long until = 10_000L;
        Assert.Equal(0f, HudShortcutLogic.DemolishHoldProgress(6_000L, until), 3);
        Assert.Equal(1f, HudShortcutLogic.DemolishHoldProgress(12_000L, until), 3);
    }

    [Fact]
    public void DemolishRefundsHalfGoldAndNeverWood()
    {
        Assert.Equal(3000, HudShortcutLogic.DemolishConfirmWindowMs);
        Assert.Equal(0.5f, HudShortcutLogic.DemolishRefundGoldRatio);
        Assert.False(HudShortcutLogic.DemolishRefundsLumber);
        Assert.Equal(50, HudShortcutLogic.DemolishRefundGold(100));
        Assert.Equal(0, HudShortcutLogic.DemolishRefundGold(1));
        Assert.Equal(125, HudShortcutLogic.DemolishRefundGold(250));
    }

    [Fact]
    public void DemolishHintStatesTheRefundRuleAndTheProgress()
    {
        var hint = HudShortcutLogic.DemolishHoldHint(0.62f);
        Assert.Contains("返 50% 金，不退木材", hint);
        Assert.Contains("62%", hint);
        Assert.Contains("返 50% 金，不退木材", HudShortcutLogic.WorldBuildingFooter(true, true));
    }

    // ------------------------------------------------------------------
    // §5.9 世界标签
    // ------------------------------------------------------------------

    [Fact]
    public void LabelIsClampedInsideTheScreenWithEightPixelMargin()
    {
        var rect = new BuildingLabelLayout.Box(1900f, 100f, 120f, 20f);
        var clamped = BuildingLabelLayout.ClampToScreen(rect, 1920f, 1080f);
        Assert.True(clamped.X >= BuildingLabelLayout.ScreenMarginX - 0.01f);
        Assert.True(clamped.EndX <= 1920f - BuildingLabelLayout.ScreenMarginX + 0.01f);

        var left = BuildingLabelLayout.ClampToScreen(
            new BuildingLabelLayout.Box(-40f, 100f, 120f, 20f), 1920f, 1080f);
        Assert.Equal(BuildingLabelLayout.ScreenMarginX, left.X, 3);
    }

    [Fact]
    public void OverlappingLabelsShiftAtMostTwoRows()
    {
        var requests = new[]
        {
            new BuildingLabelLayout.LabelRequest(
                1,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 20f),
                BuildingLabelLayout.LabelPriority.SelectedOrHovered),
            new BuildingLabelLayout.LabelRequest(
                2,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 20f),
                BuildingLabelLayout.LabelPriority.Other),
        };

        var placements = BuildingLabelLayout.ResolveWorldLabels(requests, 1920f, 1080f);
        Assert.Equal(2, placements.Count);
        // Results keep the input order.
        Assert.Equal(1, placements[0].Id);
        Assert.Equal(2, placements[1].Id);

        var first = placements[0];
        var second = placements[1];
        Assert.False(first.Hidden);
        Assert.False(second.Hidden);
        Assert.Equal(0, first.RowShift);
        Assert.True(second.RowShift >= 1);
        Assert.True(second.RowShift <= BuildingLabelLayout.MaxRowShift);
        Assert.False(first.Rect.Intersects(second.Rect));
    }

    [Fact]
    public void StillOverlappingLowerPriorityLabelIsHidden()
    {
        var requests = new[]
        {
            new BuildingLabelLayout.LabelRequest(
                1,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 100f),
                BuildingLabelLayout.LabelPriority.UnderConstruction),
            new BuildingLabelLayout.LabelRequest(
                2,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 100f),
                BuildingLabelLayout.LabelPriority.Other),
        };

        var placements = BuildingLabelLayout.ResolveWorldLabels(requests, 1920f, 1080f);
        var kept = placements.Single(p => p.Id == 1);
        var hidden = placements.Single(p => p.Id == 2);

        Assert.False(kept.Hidden);
        Assert.True(hidden.Hidden);
        Assert.Equal(BuildingLabelLayout.MaxRowShift, hidden.RowShift);
    }

    [Fact]
    public void HigherPriorityLabelKeepsItsPreferredSpot()
    {
        var requests = new[]
        {
            new BuildingLabelLayout.LabelRequest(
                1,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 100f),
                BuildingLabelLayout.LabelPriority.Other),
            new BuildingLabelLayout.LabelRequest(
                2,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 100f),
                BuildingLabelLayout.LabelPriority.SelectedOrHovered),
        };

        var placements = BuildingLabelLayout.ResolveWorldLabels(requests, 1920f, 1080f);
        var low = placements.Single(p => p.Id == 1);
        var high = placements.Single(p => p.Id == 2);

        Assert.False(high.Hidden);
        Assert.Equal(0, high.RowShift);
        Assert.Equal(500f, high.Rect.Y, 3);
        Assert.True(low.Hidden);
    }

    [Fact]
    public void NonOverlappingLabelsAreNotMoved()
    {
        var requests = new[]
        {
            new BuildingLabelLayout.LabelRequest(
                1,
                new BuildingLabelLayout.Box(100f, 500f, 120f, 20f),
                BuildingLabelLayout.LabelPriority.Other),
            new BuildingLabelLayout.LabelRequest(
                2,
                new BuildingLabelLayout.Box(100f, 700f, 120f, 20f),
                BuildingLabelLayout.LabelPriority.Other),
        };

        var placements = BuildingLabelLayout.ResolveWorldLabels(requests, 1920f, 1080f);
        Assert.All(placements, p => Assert.Equal(0, p.RowShift));
        Assert.All(placements, p => Assert.False(p.Hidden));
    }
}
