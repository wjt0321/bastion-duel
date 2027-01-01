using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Batch 86.2 regression tests: vault shop/placement checks use the exact Core
/// eligibility (tech + gold/lumber + slots), report the real gold cost instead of
/// 0, and placement error feedback is held instead of being overwritten.
/// </summary>
public class Iteration86PlacementCheckTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static void SetProp(object target, string name, object value)
    {
        var p = target.GetType().GetProperty(
            name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (p is not null)
        {
            p.SetValue(target, value);
            return;
        }

        var f = target.GetType().GetField(
            name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(f);
        f!.SetValue(target, value);
    }

    [Fact]
    public void Vault_TechZeroWithEnoughFunds_BlockedByTech_AndReportsRealGoldCost()
    {
        var sim = new BattleSimulation(
            Data, seed: 1, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 2000;
        sim.Player.Lumber = 2000;

        var ok = sim.CheckPlayerPlacementStart("h012", out var message, out var goldCost);
        Assert.False(ok);
        Assert.Contains("3", message);
        Assert.Equal(sim.Data.GetBuilding("h012").GoldCost, goldCost);
        Assert.True(goldCost > 0);
        Assert.Equal(goldCost, sim.GetPlayerPlacementGoldCost("h012"));

        // Read-only check must not charge or place anything.
        Assert.Equal(2000, sim.Player.Gold);
        Assert.Equal(2000, sim.Player.Lumber);
        Assert.DoesNotContain(sim.Player.Slots, b => b is { Definition.Id: "h012" });
    }

    [Fact]
    public void Vault_TechThreeWithFunds_PreviewMatchesActualTryPlayerPlaceDeduction()
    {
        var sim = new BattleSimulation(
            Data, seed: 2, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 3000;
        sim.Player.Lumber = 3000;
        SetProp(sim.Player, "TechLevel", 3);

        Assert.True(sim.CheckPlayerPlacementStart("h012", out _, out var goldCost));
        var lumberCost = sim.Data.GetBuilding("h012").LumberCost;
        Assert.True(lumberCost > 0);

        (double X, double Y)? spot = null;
        for (var x = 260.0; x <= 1900.0 && spot is null; x += 40.0)
        {
            for (var y = 120.0; y <= 840.0; y += 40.0)
            {
                if (sim.CheckPlayerPlacement("h012", x, y, out _, out _))
                {
                    spot = (x, y);
                    break;
                }
            }
        }

        Assert.True(spot.HasValue, "Expected at least one legal vault position.");
        Assert.True(sim.TryPlayerPlace("h012", spot.Value.X, spot.Value.Y, out var placeMsg), placeMsg);
        Assert.Equal(3000 - goldCost, sim.Player.Gold);
        Assert.Equal(3000 - lumberCost, sim.Player.Lumber);
    }

    [Fact]
    public void Vault_ForRaceWithoutVaultSupport_IsRejected()
    {
        var sim = new BattleSimulation(
            Data, seed: 3, enableAi: false, enableTechMode: true, playerRace: "精靈", enemyRace: "人類");
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 5000;
        SetProp(sim.Player, "TechLevel", 3);

        Assert.False(sim.CheckPlayerPlacementStart("h012", out var message, out _));
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void NuclearLauncher_OutsideNuclearMode_IsRejected()
    {
        var sim = new BattleSimulation(
            Data, seed: 4, enableAi: false, enableTechMode: false, enableNuclearMode: false,
            playerRace: "人類", enemyRace: "人類");
        Assert.False(sim.CheckPlayerPlacementStart("h06K", out var message, out _));
        Assert.Contains("核战", message);
    }

    [Theory]
    [InlineData(1000, 2000, 110, 110, 100, 100, true)]    // inside 2s and within 24px
    [InlineData(2100, 2000, 1100, 500, 500, 500, false)]  // expired
    [InlineData(1500, 2000, 1200, 500, 500, 500, false)]  // cursor moved away
    [InlineData(1500, 0, 500, 500, 500, 500, false)]      // cleared hold
    public void PlacementErrorHold_LogicMatchesWindowAndMoveRelease(
        long nowMs, long untilMs, double cx, double cy, double ax, double ay, bool expected)
    {
        Assert.Equal(
            expected,
            PlacementUiLogic.ShouldHoldPlacementError(nowMs, untilMs, cx, cy, ax, ay));
    }
}
