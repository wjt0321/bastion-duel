using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration63FeaturesTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void TrySetAllPlayerAutoSpawn_TogglesAllCompletedSpawnersAndIgnoresConstructing()
    {
        var sim = new BattleSimulation(Data, 101, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "獸人");
        Assert.False(sim.HasAnyPlayerSpawner());
        Assert.False(sim.TrySetAllPlayerAutoSpawn(false, out var emptyMsg));
        Assert.Contains("尚无", emptyMsg);

        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 12 * SimConstants.TicksPerSecond);
        Assert.True(sim.HasAnyPlayerSpawner());
        Assert.True(sim.HasAnyPlayerAutoSpawnEnabled());

        // Start a 3rd barracks right before toggling.
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.Player.Slots[2]!.IsUnderConstruction);

        Assert.True(sim.TrySetAllPlayerAutoSpawn(false, out var offMsg));
        Assert.Contains("全部 2 座", offMsg);
        Assert.False(sim.Player.Slots[0]!.IsAutoSpawnEnabled);
        Assert.False(sim.Player.Slots[1]!.IsAutoSpawnEnabled);
        Assert.False(sim.HasAnyPlayerAutoSpawnEnabled());

        Assert.True(sim.TrySetAllPlayerAutoSpawn(true, out var onMsg));
        Assert.Contains("全部 2 座", onMsg);
        Assert.True(sim.Player.Slots[0]!.IsAutoSpawnEnabled);
        Assert.True(sim.Player.Slots[1]!.IsAutoSpawnEnabled);
    }

    [Fact]
    public void TryQuickUpgradePlayerBuilding_UpgradesSingleAndBranchingBuildingsSafely()
    {
        var sim = new BattleSimulation(Data, 202, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "獸人");
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h003", out _));
        SimHarness.StepTicks(sim, 12 * SimConstants.TicksPerSecond);

        var richSim = new BattleSimulation(
            Data,
            202,
            enableAi: false,
            enableTechMode: false,
            playerRace: "人類",
            enemyRace: "獸人",
            matchMutators: new MatchMutators(DoubleEconomy: true));
        Assert.True(richSim.TryPlayerAction("h000", out _));
        Assert.True(richSim.TryPlayerAction("h003", out _));
        SimHarness.StepTicks(richSim, 12 * SimConstants.TicksPerSecond);

        // Single-branch upgrade: h000 -> h039.
        Assert.True(richSim.TryQuickUpgradePlayerBuilding(0, out _));
        Assert.Equal("h039", richSim.Player.Slots[0]!.Definition.Id);

        // Dual-branch upgrade must not silently choose a branch (86.3 safety rule).
        var goldBeforeBranch = richSim.Player.Gold;
        Assert.False(richSim.TryQuickUpgradePlayerBuilding(1, out var branchMsg));
        Assert.Equal("h003", richSim.Player.Slots[1]!.Definition.Id);
        Assert.Equal(goldBeforeBranch, richSim.Player.Gold);
        Assert.Contains("分支", branchMsg);

        // Drain player gold/lumber to test clean no-raw-ID error message.
        sim.Player.Gold = 0;
        sim.Player.Lumber = 0;
        var rawCode = new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b");
        Assert.False(sim.TryQuickUpgradePlayerBuilding(1, out var failMsg));
        Assert.DoesNotMatch(rawCode, failMsg);
    }

    [Fact]
    public void CombatPopups_RecordEventsExpireCleanlyAndStayDeterministic()
    {
        var simA = new BattleSimulation(Data, 303, enableAi: true, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var simB = new BattleSimulation(Data, 303, enableAi: true, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        SimHarness.StepTicks(simA, 60 * SimConstants.TicksPerSecond);
        SimHarness.StepTicks(simB, 60 * SimConstants.TicksPerSecond);

        Assert.Equal(simA.RngState, simB.RngState);
        Assert.Equal(simA.Player.Kills, simB.Player.Kills);
        Assert.Equal(simA.RecentCombatPopups.Count, simB.RecentCombatPopups.Count);

        foreach (var popup in simA.RecentCombatPopups)
        {
            Assert.True(simA.Tick - popup.Tick <= BattleSimulation.CombatPopupLifetimeTicks);
        }
    }
}
