using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 80 regression suite covering unified ActiveStatusBadge aggregation
/// across UnitState, CombatStatuses, and race mechanics.
/// </summary>
public sealed class Iteration80StatusIconographyTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void ActiveStatusBadges_AggregatesControlsDebuffsShieldsAndPositiveBuffs()
    {
        var sim = new BattleSimulation(Production, seed: 8001, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "機械");
        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;

        var def = Production.GetUnit("hfoo");
        var unit = new UnitState(9801, FactionId.Player, def, BattleLane.Single, 2000, BattleGeometry.LaneCenterY(BattleLane.Single));
        unit.StunTicksRemaining = 50; // 2.0s
        unit.SlowTicksRemaining = 75; // 3.0s
        unit.VenomTicksRemaining = 100; // 4.0s
        unit.ShieldLevel = 2;
        unit.HasteExpiresAt = sim.Tick + 125; // 5.0s
        unit.MechDamageBonus = 15;
        units.Add(unit);

        var badges = sim.GetActiveStatusBadges(unit);
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.Stun && !b.IsPositive && b.IconKey == "status_stun" && b.RemainingSeconds > 1.5f);
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.Slow && !b.IsPositive && b.IconKey == "status_slow");
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.Poison && !b.IsPositive && b.IconKey == "status_poison");
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.ShieldRed && b.IsPositive && b.IconKey == "status_shield_red");
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.Haste && b.IsPositive && b.IconKey == "status_haste");
        Assert.Contains(badges, b => b.Kind == StatusBadgeKind.BuffAttack && b.IsPositive && b.IconKey == "status_buff_atk");

        // Controls sort ahead of buffs so battlefield 4-chip cap always surfaces CC first.
        Assert.Equal(StatusBadgeKind.Stun, badges[0].Kind);
    }

    [Fact]
    public void ActiveStatusBadges_ReturnsEmptyForCleanUnit()
    {
        var sim = new BattleSimulation(Production, seed: 8002, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
        var def = Production.GetUnit("hfoo");
        var unit = new UnitState(9802, FactionId.Player, def, BattleLane.Single, 2000, BattleGeometry.LaneCenterY(BattleLane.Single));

        var badges = sim.GetActiveStatusBadges(unit);
        Assert.Empty(badges);
    }
}
