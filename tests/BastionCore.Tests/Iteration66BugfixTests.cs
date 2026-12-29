using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration66BugfixTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly MethodInfo SpawnMethod =
        typeof(BattleSimulation).GetMethod("SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly PropertyInfo SpawnProtectionProp =
        typeof(UnitState).GetProperty("SpawnProtectionTicksRemaining", BindingFlags.Instance | BindingFlags.Public)!;

    private static readonly FieldInfo UnitsField =
        typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static BattleSimulation CreateSim(
        AiDifficulty difficulty,
        MatchMutators? mutators = null,
        ulong seed = 6601) =>
        new(
            Data,
            seed,
            enableAi: true,
            enableTechMode: true,
            playerRace: "人類",
            enemyRace: "人類",
            aiDifficulty: difficulty,
            matchMutators: mutators);

    private static UnitState SpawnUnprotectedPlayerUnit(BattleSimulation sim, double x)
    {
        var footman = Data.GetUnit("hfoo");
        var unit = (UnitState)SpawnMethod.Invoke(
            sim,
            new object?[] { FactionId.Player, footman, x, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        SpawnProtectionProp.SetValue(unit, 0);
        return unit;
    }

    private static void ClearPlayerUnits(BattleSimulation sim)
    {
        var units = (List<UnitState>)UnitsField.GetValue(sim)!;
        units.RemoveAll(u => u.Owner == FactionId.Player);
    }

    [Theory]
    [InlineData(AiDifficulty.Casual, false)]
    [InlineData(AiDifficulty.Standard, true)]
    [InlineData(AiDifficulty.Hard, true)]
    public void EnemyAi_StandardAndHard_FireTacticalStrike_WhileCasualDoesNot(
        AiDifficulty difficulty,
        bool shouldFire)
    {
        var sim = CreateSim(difficulty);
        SimHarness.StepTicks(sim, (int)(BattleSimulation.TacticalStrikeUnlockSeconds * SimConstants.TicksPerSecond) + 2);
        Assert.Equal(1, sim.Enemy.TacticalStrikeCharges);

        ClearPlayerUnits(sim);
        for (var i = 0; i < 4; i++)
        {
            SpawnUnprotectedPlayerUnit(sim, 2900.0 + i * 25.0);
        }

        sim.Step();

        if (shouldFire)
        {
            Assert.Equal(0, sim.Enemy.TacticalStrikeCharges);
            var strike = Assert.Single(sim.TacticalStrikes);
            Assert.Equal(FactionId.Enemy, strike.Owner);
            Assert.InRange(strike.TargetX, 2850.0, 3050.0);
        }
        else
        {
            Assert.Equal(1, sim.Enemy.TacticalStrikeCharges);
            Assert.Empty(sim.TacticalStrikes);
        }
    }

    [Fact]
    public void EnemyAi_TacticalBarrage_RespectsCooldownBetweenStrikes()
    {
        var barrage = new MatchMutators(TacticalBarrage: true);
        var sim = CreateSim(AiDifficulty.Standard, barrage);
        Assert.Equal(3, sim.Enemy.TacticalStrikeCharges);

        SimHarness.StepTicks(
            sim,
            (int)(MatchMutators.TacticalBarrageUnlockSeconds * SimConstants.TicksPerSecond) + 2);
        Assert.Equal(3, sim.Enemy.TacticalStrikeCharges);

        ClearPlayerUnits(sim);
        for (var i = 0; i < 4; i++)
        {
            SpawnUnprotectedPlayerUnit(sim, 3550.0 + i * 20.0);
        }

        // First tick fires exactly one strike.
        sim.Step();
        Assert.Equal(2, sim.Enemy.TacticalStrikeCharges);
        Assert.Single(sim.TacticalStrikes);

        // Immediately following ticks must NOT consume another charge while on cooldown.
        ClearPlayerUnits(sim);
        for (var i = 0; i < 4; i++)
        {
            SpawnUnprotectedPlayerUnit(sim, 3550.0 + i * 20.0);
        }
        SimHarness.StepTicks(sim, 10);
        Assert.Equal(2, sim.Enemy.TacticalStrikeCharges);

        // After cooldown expires, another cluster triggers the next strike.
        SimHarness.StepTicks(sim, BattleSimulation.EnemyTacticalStrikeCooldownTicks);
        ClearPlayerUnits(sim);
        for (var i = 0; i < 4; i++)
        {
            SpawnUnprotectedPlayerUnit(sim, 3550.0 + i * 20.0);
        }
        sim.Step();
        Assert.Equal(1, sim.Enemy.TacticalStrikeCharges);
    }

    [Fact]
    public void EnemyAi_TargetsDensestCluster()
    {
        var sim = CreateSim(AiDifficulty.Hard);
        SimHarness.StepTicks(sim, (int)(BattleSimulation.TacticalStrikeUnlockSeconds * SimConstants.TicksPerSecond) + 2);
        Assert.Equal(1, sim.Enemy.TacticalStrikeCharges);

        ClearPlayerUnits(sim);
        // Isolated decoy unit far from the real cluster.
        SpawnUnprotectedPlayerUnit(sim, 2650.0);
        // Dense cluster of 4 units around x=3600.
        for (var i = 0; i < 4; i++)
        {
            SpawnUnprotectedPlayerUnit(sim, 3580.0 + i * 15.0);
        }

        sim.Step();

        Assert.Equal(0, sim.Enemy.TacticalStrikeCharges);
        var strike = Assert.Single(sim.TacticalStrikes);
        Assert.Equal(FactionId.Enemy, strike.Owner);
        Assert.True(Math.Abs(strike.TargetX - 3600.0) <= 100.0, $"Expected strike near 3600, got {strike.TargetX:0.0}");
    }
}
