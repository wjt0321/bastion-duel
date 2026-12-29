using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// h036 carries A028 and A029, both an Aasl aura with Area=600,
/// DataA=-0.6 and shared buff Basl. The production engine previously spawned
/// the guardian but never applied that slow. These tests verify the actual
/// movement step, not just a label or stat.
/// </summary>
public class ProductionTornadoSlowAuraTests
{
    private static GameData Rich()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return data.WithSlice(data.Slice with { StartingGold = 100_000, StartingLumber = 100_000 });
    }

    [Fact]
    public void EternalGuard_SlowsEnemyMovementToFortyPercentOnlyInsideRadius600()
    {
        var sim = new BattleSimulation(Rich(), seed: 5, enableAi: false);
        Assert.True(sim.TryPlayerPlace("h000", 576, 718, out var placed), placed);
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out var toOutpost), toOutpost);
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h036", 0, out var toGuardian), toGuardian);
        SimHarness.StepTicks(sim, 25);
        Assert.Equal("h036", sim.Player.Slots[0]!.Definition.Id);
        Assert.False(sim.Player.Slots[0]!.IsUnderConstruction);
        var guardian = sim.Player.Slots[0]!;
        Assert.True(sim.TrySetPlayerAutoSpawn(guardian.SlotIndex, false, out var stoppedGuardian), stoppedGuardian);

        Assert.True(sim.TryPlayerPlace("h000", 576, 806, out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out var enemyPlaced), enemyPlaced);
        UnitState? walker = null;
        for (var tick = 0; tick < 525 && walker is null; tick++)
        {
            sim.Step();
            walker = sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                       unit.Owner == FactionId.Enemy &&
                                                       unit.Definition.Id == "hfoo");
        }

        Assert.NotNull(walker);
        var friendly = Assert.Single(sim.Units, unit => unit.IsAlive && unit.Owner == FactionId.Player);
        Assert.Equal("hfoo", friendly.Definition.Id);
        Assert.Equal(1.0, sim.GetProductionMoveSpeedFactor(friendly.InstanceId), 6);

        // The 10s production cycle would otherwise feed both sides new waves
        // every 250 ticks. Isolate the walker: stop the friendly barracks,
        // freeze the single friendly hfoo at its spawn, and destroy the enemy
        // barracks so no later wave intercepts the walker before the aura.
        var friendlyBarracks = Assert.Single(
            sim.Player.Slots.OfType<BuildingState>(),
            building => building.Definition.Id == "h000");
        Assert.True(sim.TrySetPlayerAutoSpawn(friendlyBarracks.SlotIndex, false, out var stopped), stopped);
        friendly.StunTicksRemaining = 100_000;
        var enemyBarracks = Assert.Single(
            sim.Enemy.Slots.OfType<BuildingState>(),
            building => building.Definition.Id == "h000");
        SimHarness.DamageProductionBuilding(sim, enemyBarracks, enemyBarracks.MaxHp, FactionId.Player);

        var sawOutside = false;
        for (var tick = 0; tick < 2400; tick++)
        {
            var distance = Math.Sqrt(Math.Pow(walker!.X - guardian.CenterX, 2) +
                                     Math.Pow(walker.Y - guardian.CenterY, 2));
            var factor = sim.GetProductionMoveSpeedFactor(walker!.InstanceId);
            if (distance > 600 + 1e-6)
            {
                Assert.Equal(1.0, factor, 6);
                sawOutside = true;
            }

            if (distance <= 600 - 1e-6)
            {
                Assert.Equal(0.4, factor, 6);
                var before = walker.X;
                sim.Step();
                var expected = walker.EffectiveMoveSpeed * SimConstants.SecondsPerTick * 0.4;
                Assert.Equal(expected, before - walker.X, 6);
                Assert.True(sawOutside, "The walker was already slowed at its spawn; outside-radius control was not exercised.");
                return;
            }

            sim.Step();
        }

        Assert.Fail("The enemy walker never entered the h036 slow aura within 2400 ticks.");
    }
}
