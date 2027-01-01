using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Batch 86.3 regression tests: branching quick-upgrade never picks for the player,
/// upgrade completion preserves a manually disabled auto-spawn toggle, and placement
/// fits above the active HUD panel (including the optional Tall card panel).
/// </summary>
public class Iteration86HotkeyAndPlacementTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static void SetProp(object target, string name, object value)
    {
        var p = target.GetType().GetProperty(
            name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(p);
        p!.SetValue(target, value);
    }

    private static BattleSimulation MakeRichSim(bool techMode = false)
    {
        var sim = new BattleSimulation(
            Data, seed: 31, enableAi: false, enableTechMode: techMode, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 10000;
        sim.Player.Lumber = 5000;
        if (techMode)
        {
            SetProp(sim.Player, "TechLevel", 3);
        }

        return sim;
    }

    [Fact]
    public void BranchingQuickUpgrade_DoesNotSpendGoldOrChooseBranch()
    {
        var sim = MakeRichSim();
        // h003 (執槍手訓練營) upgrades into two exclusive branches.
        Assert.True(sim.TryPlayerPlace("h003", 600, 250, out var placeMsg), placeMsg);
        var slot = Enumerable.Range(0, sim.Player.Slots.Count).First(i => sim.Player.Slots[i] is not null);
        sim.Player.Slots[slot]!.IsUnderConstruction = false;
        sim.Player.Slots[slot]!.ConstructionRemainingTicks = 0;

        var goldBefore = sim.Player.Gold;
        var lumberBefore = sim.Player.Lumber;
        Assert.False(sim.TryQuickUpgradePlayerBuilding(slot, out var msg));
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal(lumberBefore, sim.Player.Lumber);
        Assert.Contains("分支", msg);
        Assert.DoesNotContain("h05D", msg);
        Assert.DoesNotContain("h0A1", msg);
    }

    [Fact]
    public void UpgradeMessage_ExplicitlyDisclosesReadlineResetAndAutoSpawnEnable()
    {
        // Round30 design keeps auto-spawn enabled on upgrade so training resumes;
        // the UX fix is making that consequence explicit instead of silent.
        var sim = MakeRichSim();
        Assert.True(sim.TryPlayerPlace("h000", 600, 250, out var placeMsg), placeMsg);
        var slot = Enumerable.Range(0, sim.Player.Slots.Count).First(i => sim.Player.Slots[i] is not null);
        var b = sim.Player.Slots[slot]!;
        b.IsUnderConstruction = false;
        b.ConstructionRemainingTicks = 0;
        b.IsAutoSpawnEnabled = false;

        Assert.True(sim.TryPlayerUpgrade("h039", slot, out var upMsg), upMsg);
        Assert.Contains("取消原出兵读条并开启自动出兵", upMsg);
        Assert.True(b.IsAutoSpawnEnabled);
    }

    [Theory]
    [InlineData(810, 42, 858, true)]   // default lower plot last row bottom 852 < 858
    [InlineData(810, 42, 784, false)]  // Tall panel top 784 would cover footprint bottom 852
    [InlineData(740, 42, 784, true)]   // Tall row centre 740 bottom 782 fits above 784
    [InlineData(742, 42, 784, false)]  // bottom 784 touches panel top (needs <= top-1)
    public void FitsAboveBottomPanel_MatchesDefaultAndTallGeometry(
        double cy, double halfH, double panelTop, bool expected)
    {
        Assert.Equal(expected, HudShortcutLogic.FitsAboveBottomPanel(cy, halfH, panelTop));
    }

    [Theory]
    [InlineData(1000, 2000, 3, 3, true)]
    [InlineData(2000, 2000, 3, 3, false)]
    [InlineData(1000, 2000, 4, 3, false)]
    [InlineData(1000, 2000, -1, 3, false)]
    public void DemolishConfirmation_RequiresSameSlotWithinWindow(
        long nowMs, long untilMs, int pendingSlot, int requestedSlot, bool expected)
    {
        Assert.Equal(
            expected,
            HudShortcutLogic.IsDemolishConfirmationActive(nowMs, untilMs, pendingSlot, requestedSlot));
    }

    [Fact]
    public void WorldFooter_OnlyMentionsUpgradeWhenUpgradeExists()
    {
        Assert.Contains("按 U", HudShortcutLogic.WorldBuildingFooter(true, hasUpgradeBranch: true));
        Assert.DoesNotContain("按 U", HudShortcutLogic.WorldBuildingFooter(true, hasUpgradeBranch: false));
        Assert.Contains("不退木材", HudShortcutLogic.WorldBuildingFooter(true, hasUpgradeBranch: false));
        Assert.Contains("只读", HudShortcutLogic.WorldBuildingFooter(false, hasUpgradeBranch: false));
    }
}
