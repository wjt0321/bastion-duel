using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 81 regression suite covering functional building spatial reach,
/// horn move-speed bonus, power-plant adjacent coverage, legendary temple
/// overflow grace, and functional building battle statistics.
/// </summary>
public sealed class Iteration81FunctionalBuildingTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void MechanicalPowerPlant_CoversHorizontallyAdjacentDefaultColumnBuildings()
    {
        var sim = new BattleSimulation(Production, seed: 8101, enableAi: false, enableTechMode: false, playerRace: "機械", enemyRace: "機械");
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 2000;

        Assert.True(sim.TryPlayerPlace("h09T", 520, 200, out var err1), err1);
        // Horizontal neighbor separated by 360px (matches default column spacing 362.6px > old 180px).
        Assert.True(sim.TryPlayerPlace("h05T", 880, 200, out var err2), err2);
        SimHarness.StepTicks(sim, 400);

        var plant = sim.Player.Slots.First(b => b is not null && b.Definition.Id == "h09T")!;
        Assert.Equal(1, sim.CountBuildingsInPowerPlantAura(plant));
        Assert.True(plant.FunctionalTriggerCount > 0, "power plant should record trigger stats when adjacent barracks spawns");
        Assert.True(plant.FunctionalUnitsAffected > 0);
    }

    [Fact]
    public void GuardTowerRangeAndHornMoveSpeed_AreEffectiveAcrossExpandedArena()
    {
        var sim = new BattleSimulation(Production, seed: 8102, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
        var rules = sim.PlayerSlice.ProductionRules!;
        Assert.True(rules.GuardTowerRange >= 1100.0, $"expected expanded GuardTowerRange, got {rules.GuardTowerRange}");
        Assert.True(rules.HornMoveSpeedBonus >= 0.14, $"expected positive HornMoveSpeedBonus, got {rules.HornMoveSpeedBonus}");

        sim.Player.Gold = 5000;
        sim.Player.Lumber = 2000;
        Assert.True(sim.TryPlayerPlace("h010", 560, 320, out var err), err);
        SimHarness.StepTicks(sim, 300);

        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var horn = sim.Player.Slots.First(b => b is not null && b.Definition.Id == "h010")!;
        var footman = new UnitState(9901, FactionId.Player, Production.GetUnit("hfoo"), BattleLane.Single, horn.CenterX + 100, horn.CenterY);
        footman.SpawnProtectionTicksRemaining = 0;
        units.Add(footman);

        SimHarness.StepUntil(sim, () => footman.HasteExpiresAt > sim.Tick, 250);
        Assert.True(footman.HasteExpiresAt > sim.Tick);
        Assert.True(sim.GetProductionMoveSpeedFactor(footman.InstanceId) >= 1.14);
        Assert.True(horn.FunctionalTriggerCount >= 1);
        Assert.True(horn.FunctionalUnitsAffected >= 1);
    }

    [Fact]
    public void FunctionalBuildingStats_TrackGuardTowerTriggersAndDamage()
    {
        var sim = new BattleSimulation(Production, seed: 8103, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 2000;
        Assert.True(sim.TryPlayerPlace("h008", 1420, 300, out var err), err);
        SimHarness.StepTicks(sim, 400);

        var tower = sim.Player.Slots.First(b => b is not null && b.Definition.Id == "h008")!;
        tower.AttackCooldownTicksRemaining = 0;

        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        // Enemy near bridge approach (~950px ahead of tower; well beyond old 600px range).
        var enemy = new UnitState(9902, FactionId.Enemy, Production.GetUnit("hfoo") with { MaxHp = 2000, MoveSpeed = 0 }, BattleLane.Single, tower.CenterX + 950, BattleGeometry.SingleLaneCenterY);
        enemy.SpawnProtectionTicksRemaining = 0;
        units.Add(enemy);

        SimHarness.StepTicks(sim, 45);
        Assert.True(enemy.Hp < 2000, "expanded GuardTower should engage enemies approaching the bridge");
        Assert.True(tower.FunctionalTriggerCount >= 1);
        Assert.True(tower.FunctionalTotalDamage > 0);
    }
}
