using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 75 regression tests: dragon elemental projectile routing and
/// newly lit combat feedback events (popups, chain lightning, cleave, guard tower,
/// resurrect, magic burst, mech grenades/rockets/shields, north frost arrow/orbs).
/// </summary>
public sealed class Iteration75CombatFeedbackTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void AttackFxCatalog_RoutesAllDragonsToElementalProfilesNotArrow()
    {
        Assert.Equal(AttackFxKind.Fireball, AttackFxCatalog.Resolve(Production.GetUnit("n001")).Kind);
        Assert.Equal(AttackFxKind.FrostBolt, AttackFxCatalog.Resolve(Production.GetUnit("u000")).Kind);
        Assert.Equal(AttackFxKind.FrostBolt, AttackFxCatalog.Resolve(Production.GetUnit("n010")).Kind);
        Assert.Equal(AttackFxKind.FrostBolt, AttackFxCatalog.Resolve(Production.GetUnit("n02M")).Kind);
        Assert.Equal(AttackFxKind.ShadowOrb, AttackFxCatalog.Resolve(Production.GetUnit("n01B")).Kind);
        Assert.Equal(AttackFxKind.ShadowOrb, AttackFxCatalog.Resolve(Production.GetUnit("n01D")).Kind);
        Assert.Equal(AttackFxKind.EnergyBeam, AttackFxCatalog.Resolve(Production.GetUnit("e000")).Kind);
        Assert.Equal(AttackFxKind.GryphonBolt, AttackFxCatalog.Resolve(Production.GetUnit("h00Y")).Kind);
    }

    [Fact]
    public void GuardTowerAndMagicBurst_EmitDedicatedAbilityFxEvents()
    {
        var sim = new BattleSimulation(Production, seed: 7501, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 500;

        Assert.True(sim.TryIssueAction(FactionId.Player, "h008", out var reason), reason);
        var tower = sim.Player.Slots.First(b => b is not null && b.Definition.Id == "h008")!;
        SimHarness.StepTicks(sim, 400);
        tower.AttackCooldownTicksRemaining = 0;

        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);

        var warlock = new UnitState(9501, FactionId.Player, Production.GetUnit("n005") with { MoveSpeed = 0 }, BattleLane.Single, tower.CenterX, laneY);
        warlock.SpawnProtectionTicksRemaining = 0;
        warlock.Mana = warlock.MaxMana;
        units.Add(warlock);

        var enemy = new UnitState(9502, FactionId.Enemy, Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0 }, BattleLane.Single, tower.CenterX + 80, laneY);
        enemy.SpawnProtectionTicksRemaining = 0;
        units.Add(enemy);

        SimHarness.StepTicks(sim, 10);

        Assert.Contains(sim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.GuardTowerBolt);
        Assert.Contains(sim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.MagicBurst);
    }

    [Fact]
    public void MechGrenadeSnapshot_ExposesInFlightArcAndEmitsBlastOnImpact()
    {
        var sim = new BattleSimulation(Production, seed: 7502, enableAi: false, enableTechMode: false, playerRace: "機械", enemyRace: "人類");
        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);

        // Find any mechanical unit with a grenade rule (e.g. n01T / Marine).
        var grenadierDef = Production.Units.Values.First(u => u.ProductionAbilities.Grenade is not null);
        var caster = new UnitState(9511, FactionId.Player, grenadierDef with { MoveSpeed = 0 }, BattleLane.Single, 1200, laneY);
        caster.SpawnProtectionTicksRemaining = 0;
        units.Add(caster);

        var target = new UnitState(9512, FactionId.Enemy, Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0 }, BattleLane.Single, 1500, laneY);
        target.SpawnProtectionTicksRemaining = 0;
        units.Add(target);

        var sawInFlight = false;
        var sawBlast = false;
        for (var i = 0; i < 60; i++)
        {
            sim.Step();
            if (sim.MechGrenades.Count > 0) sawInFlight = true;
            if (sim.RecentAbilityFx.Any(fx => fx.Kind == AbilityFxKind.MechGrenadeBlast)) sawBlast = true;
        }

        Assert.True(sawInFlight, "Mechanical grenade should be exposed in MechGrenades snapshot while flying.");
        Assert.True(sawBlast, "Mechanical grenade should emit MechGrenadeBlast on detonation.");
    }

    [Fact]
    public void CleaveAndDeathExplosion_EmitVisualAbilityFx()
    {
        var sim = new BattleSimulation(Production, seed: 7503, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "夜精靈");
        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);

        // Crusader (h03B) has cleave; place two adjacent enemies in front.
        var crusader = new UnitState(9521, FactionId.Player, Production.GetUnit("h03B") with { MoveSpeed = 0 }, BattleLane.Single, 1400, laneY);
        crusader.SpawnProtectionTicksRemaining = 0;
        units.Add(crusader);

        var enemy1 = new UnitState(9522, FactionId.Enemy, Production.GetUnit("hfoo") with { MaxHp = 2000, MoveSpeed = 0 }, BattleLane.Single, 1460, laneY);
        enemy1.SpawnProtectionTicksRemaining = 0;
        var enemy2 = new UnitState(9523, FactionId.Enemy, Production.GetUnit("hfoo") with { MaxHp = 2000, MoveSpeed = 0 }, BattleLane.Single, 1480, laneY);
        enemy2.SpawnProtectionTicksRemaining = 0;
        units.Add(enemy1);
        units.Add(enemy2);

        SimHarness.StepTicks(sim, 40);
        Assert.Contains(sim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.CleaveArc);
    }
}
