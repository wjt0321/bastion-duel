using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.4 regression tests: plant damage bonus actually scales weapon
/// output, plant cleanse dispels unit debuffs, shields never fizzle, initial
/// functional delays never count as fake triggers, chaos towers use standard
/// per-instance cooldowns without slot leakage, and functional damage stats
/// are credited at real damage application instead of paper pre-recording.
/// </summary>
public sealed class Iteration86FunctionalBuildingTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static BattleSimulation NewSim(
        string playerRace = "機械",
        string enemyRace = "人類",
        ulong seed = 8604) =>
        new(Production, seed, enableAi: false, enableTechMode: false, playerRace: playerRace, enemyRace: enemyRace);

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static void ClearBattlefield(BattleSimulation sim)
    {
        MutableUnits(sim).Clear();
        foreach (var faction in new[] { sim.Player, sim.Enemy })
        {
            for (var i = 0; i < faction.SlotsMutable.Length; i++)
            {
                faction.SlotsMutable[i] = null;
            }
        }
    }

    private static UnitDefinition DummyDef(int maxHp = 100000) =>
        Production.GetUnit("hfoo") with
        {
            Id = "zz_test_dummy",
            MaxHp = maxHp,
            MoveSpeed = 0,
            Armor = 0,
            HpRegen = 0.0,
            Abilities = UnitAbilityRules.Empty,
            Passives = Array.Empty<UnitPassiveDefinition>(),
        };

    private static UnitState AddUnit(
        BattleSimulation sim,
        FactionId owner,
        double x,
        double y,
        long instanceId,
        UnitDefinition? definition = null)
    {
        var unit = new UnitState(instanceId, owner, definition ?? DummyDef(), BattleLane.Single, x, y)
        {
            SpawnProtectionTicksRemaining = 0,
        };
        MutableUnits(sim).Add(unit);
        return unit;
    }

    private static BuildingState AddCompletedBuilding(
        BattleSimulation sim,
        FactionId owner,
        string buildingId,
        int slotIndex,
        double centerX)
    {
        var building = new BuildingState(
            owner,
            slotIndex,
            Production.GetBuilding(buildingId),
            centerX,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            IsUnderConstruction = false,
        };
        sim.GetFaction(owner).SlotsMutable[slotIndex] = building;
        return building;
    }

    private static object? InvokePrivate(BattleSimulation sim, string name, params object?[] args)
    {
        var method = typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(BattleSimulation), name);
        return method.Invoke(sim, args);
    }

    [Fact]
    public void UnitWeaponDamageScale_MultipliesByMechDamageBonus()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, FactionId.Player, 600, 400, 1);
        var target = AddUnit(sim, FactionId.Enemy, 700, 400, 2);

        attacker.MechDamageBonus = 0.0;
        var baseline = (double)InvokePrivate(sim, "UnitWeaponDamageScale", attacker, target)!;

        attacker.MechDamageBonus = 0.25;
        var withPlant = (double)InvokePrivate(sim, "UnitWeaponDamageScale", attacker, target)!;
        Assert.Equal(baseline * 1.25, withPlant, 8);

        attacker.MechDamageBonus = 0.60;
        var withStackedPlants = (double)InvokePrivate(sim, "UnitWeaponDamageScale", attacker, target)!;
        Assert.Equal(baseline * 1.60, withStackedPlants, 8);
    }

    [Fact]
    public void WeaponDamage_MechDamageBonusIncreasesRealAttackDamage()
    {
        static double DamageDealt(double bonus)
        {
            var sim = NewSim(playerRace: "人類", seed: 777);
            ClearBattlefield(sim);
            var attacker = AddUnit(sim, FactionId.Player, 600, 300, 11);
            var target = AddUnit(sim, FactionId.Enemy, 640, 300, 12, DummyDef(1000000));
            attacker.MechDamageBonus = bonus;
            var attack = attacker.Definition.PrimaryAttack;
            for (var i = 0; i < 10; i++)
            {
                InvokePrivate(sim, "ApplyAttackToUnit", attacker, target, attack);
            }

            return target.MaxHp - target.Hp;
        }

        var baseline = DamageDealt(0.0);
        var boosted = DamageDealt(0.35);
        Assert.True(baseline > 0.0, "baseline weapon hits must deal damage");
        Assert.InRange(boosted / baseline, 1.33, 1.37);
    }

    [Fact]
    public void Cleanse_DispelsOnlyAlliedDebuffsInRadiusAndKeepsPositiveStates()
    {
        var sim = NewSim();
        ClearBattlefield(sim);
        var plant = AddCompletedBuilding(sim, FactionId.Player, "h09T", 0, 500);

        var victim = AddUnit(sim, FactionId.Player, 560, plant.CenterY, 101);
        victim.StunTicksRemaining = 50;
        victim.SleepTicksRemaining = 40;
        victim.SheepTicksRemaining = 30;
        victim.RootTicksRemaining = 60;
        victim.SlowTicksRemaining = 50;
        victim.SlowMoveSpeedFactor = 0.5;
        victim.SlowAttackSpeedFactor = 0.6;
        victim.VenomTicksRemaining = 40;
        victim.VenomMoveSpeedFactor = 0.7;
        victim.VenomAttackSpeedFactor = 0.7;
        victim.GroundedTicksRemaining = 20;
        victim.NorthEntangleTicksRemaining = 50;
        victim.NorthEntangleDamagePerSecond = 10.0;
        victim.NorthEntangleNextTickInTicks = 10;
        victim.FaerieFireTicksRemaining = 50;
        victim.FaerieFireArmorReduction = 5.0;
        victim.VoodooArmorShredTicksRemaining = 50;
        victim.VoodooArmorShredAmount = 3.0;
        victim.NorthWeakenTicksRemaining = 50;
        victim.NorthWeakenDamageFactor = 0.7;
        victim.SpawnProtectionTicksRemaining = 25;
        victim.ShieldLevel = 2;
        victim.HasteExpiresAt = sim.Tick + 100;

        var cleanAlly = AddUnit(sim, FactionId.Player, 550, plant.CenterY, 102);
        var farAlly = AddUnit(sim, FactionId.Player, plant.CenterX + 260, plant.CenterY, 103);
        farAlly.StunTicksRemaining = 50;
        var enemyInside = AddUnit(sim, FactionId.Enemy, 560, plant.CenterY, 104);
        enemyInside.StunTicksRemaining = 50;

        var cleared = (int)InvokePrivate(sim, "ClearUnitDebuffsInRadius", FactionId.Player, plant.CenterX, plant.CenterY, 252.0)!;

        Assert.Equal(1, cleared);
        Assert.Equal(0, victim.StunTicksRemaining);
        Assert.Equal(0, victim.SleepTicksRemaining);
        Assert.Equal(0, victim.SheepTicksRemaining);
        Assert.Equal(0, victim.RootTicksRemaining);
        Assert.Equal(0, victim.SlowTicksRemaining);
        Assert.Equal(1.0, victim.SlowMoveSpeedFactor, 6);
        Assert.Equal(1.0, victim.SlowAttackSpeedFactor, 6);
        Assert.Equal(0, victim.VenomTicksRemaining);
        Assert.Equal(1.0, victim.VenomMoveSpeedFactor, 6);
        Assert.Equal(1.0, victim.VenomAttackSpeedFactor, 6);
        Assert.Equal(0, victim.GroundedTicksRemaining);
        Assert.Equal(0, victim.NorthEntangleTicksRemaining);
        Assert.Equal(0.0, victim.NorthEntangleDamagePerSecond, 6);
        Assert.Equal(0, victim.FaerieFireTicksRemaining);
        Assert.Equal(0.0, victim.FaerieFireArmorReduction, 6);
        Assert.Equal(0, victim.VoodooArmorShredTicksRemaining);
        Assert.Equal(0.0, victim.VoodooArmorShredAmount, 6);
        Assert.Equal(0, victim.NorthWeakenTicksRemaining);
        Assert.Equal(1.0, victim.NorthWeakenDamageFactor, 6);

        Assert.Equal(25, victim.SpawnProtectionTicksRemaining);
        Assert.Equal(2, victim.ShieldLevel);
        Assert.Equal(sim.Tick + 100, victim.HasteExpiresAt);

        Assert.Equal(50, farAlly.StunTicksRemaining);
        Assert.Equal(50, enemyInside.StunTicksRemaining);
        Assert.Equal(0, cleanAlly.StunTicksRemaining);
    }

    [Fact]
    public void PowerPlantCleanse_CountsTriggersOnlyWhenItActuallyDispels()
    {
        var sim = NewSim(playerRace: "機械", enemyRace: "人類", seed: 8605);
        ClearBattlefield(sim);
        var plant = AddCompletedBuilding(sim, FactionId.Player, "h09T", 0, 500);
        var ally = AddUnit(sim, FactionId.Player, 560, plant.CenterY, 201);

        SimHarness.StepTicks(sim, 500);
        Assert.Equal(0, plant.FunctionalTriggerCount);
        Assert.Equal(0, plant.FunctionalUnitsAffected);

        // Re-apply a long slow every tick until cleanse dispels it; never expires naturally.
        var dispelled = false;
        for (var tick = 0; tick < 2000 && !dispelled; tick++)
        {
            ally.SlowTicksRemaining = 10000;
            ally.SlowMoveSpeedFactor = 0.5;
            sim.Step();
            dispelled = ally.SlowTicksRemaining == 0;
        }

        Assert.True(dispelled, "power plant cleanse must eventually dispel the allied slow");
        Assert.Equal(1.0, ally.SlowMoveSpeedFactor, 6);
        Assert.True(plant.FunctionalTriggerCount >= 1, "successful dispel must count as a trigger");
        Assert.True(plant.FunctionalUnitsAffected >= 1);
    }

    [Fact]
    public void ShieldGenerator_DoesNotFizzleOrConsumeCooldownWhenNobodyNeedsShield()
    {
        var sim = NewSim(playerRace: "機械", enemyRace: "人類", seed: 8606);
        ClearBattlefield(sim);
        var blue = AddCompletedBuilding(sim, FactionId.Player, "h06J", 0, 350);
        var u1 = AddUnit(sim, FactionId.Player, 330, plantSafeY(blue), 301);
        var u2 = AddUnit(sim, FactionId.Player, 380, plantSafeY(blue), 302);

        static double plantSafeY(BuildingState b) => b.CenterY;

        SimHarness.StepUntil(sim, () => u1.ShieldLevel > 0 && u2.ShieldLevel > 0, 700);
        Assert.Equal(1, u1.ShieldLevel);
        Assert.Equal(1, u2.ShieldLevel);

        // Let current cooldown finish, then stay ready for another 10s with both units shielded.
        while (blue.AttackCooldownTicksRemaining > 0)
        {
            sim.Step();
        }

        var triggersAfterFullCoverage = blue.FunctionalTriggerCount;
        var affectedAfterFullCoverage = blue.FunctionalUnitsAffected;
        SimHarness.StepTicks(sim, 250);

        Assert.Equal(1, u1.ShieldLevel);
        Assert.Equal(1, u2.ShieldLevel);
        Assert.Equal(triggersAfterFullCoverage, blue.FunctionalTriggerCount);
        Assert.Equal(affectedAfterFullCoverage, blue.FunctionalUnitsAffected);

        // Drop one shield layer -> next ready cast tops it up immediately and counts once.
        u2.ShieldLevel = 0;
        SimHarness.StepUntil(sim, () => u2.ShieldLevel == 1, 60);
        Assert.Equal(1, u2.ShieldLevel);
        Assert.Equal(triggersAfterFullCoverage + 1, blue.FunctionalTriggerCount);
        Assert.Equal(affectedAfterFullCoverage + 1, blue.FunctionalUnitsAffected);
    }

    [Fact]
    public void UndeadAndFallenInitialDelays_DoNotCountAsFakeTriggersOnCompletionTick()
    {
        var undead = NewSim(playerRace: "不死", enemyRace: "人類", seed: 8607);
        ClearBattlefield(undead);
        var temple = AddCompletedBuilding(undead, FactionId.Player, "h056", 0, 450);
        var pitId = undead.PlayerSlice.ProductionRules!.UndeadRules!.DeathPit.BuildingId;
        var pit = AddCompletedBuilding(undead, FactionId.Player, pitId, 1, 650);

        SimHarness.StepTicks(undead, 11);
        Assert.Equal(0, temple.FunctionalTriggerCount);
        Assert.Equal(0, pit.FunctionalTriggerCount);
        Assert.True(temple.AttackCooldownTicksRemaining > 0);
        Assert.True(pit.AttackCooldownTicksRemaining > 0);

        var fallen = NewSim(playerRace: "墮落", enemyRace: "人類", seed: 8608);
        ClearBattlefield(fallen);
        var forgotten = AddCompletedBuilding(fallen, FactionId.Player, "h04R", 0, 450);
        var eye = AddCompletedBuilding(fallen, FactionId.Player, "h04T", 1, 650);

        SimHarness.StepTicks(fallen, 11);
        Assert.Equal(0, forgotten.FunctionalTriggerCount);
        Assert.Equal(0, eye.FunctionalTriggerCount);
        Assert.True(forgotten.AttackCooldownTicksRemaining > 0);
        Assert.True(eye.AttackCooldownTicksRemaining > 0);
    }

    [Fact]
    public void ChaosObelisk_UsesStandardCooldownTracksDotDamageAndDoesNotLeakAcrossSlots()
    {
        var sim = NewSim(playerRace: "混亂", enemyRace: "人類", seed: 8609);
        ClearBattlefield(sim);
        var obelisk = AddCompletedBuilding(sim, FactionId.Player, "h01M", 2, 450);
        var organic = AddUnit(sim, FactionId.Enemy, 900, BattleGeometry.LaneCenterY(BattleLane.Single), 401);

        // Tick 1 initializes standard cooldown without counting a trigger.
        sim.Step();
        Assert.Equal(0, obelisk.FunctionalTriggerCount);
        var initialCd = obelisk.AttackCooldownTicksRemaining;
        Assert.True(initialCd > 0);

        // Standard per-tick decrement from the outer loop.
        sim.Step();
        Assert.Equal(initialCd - 1, obelisk.AttackCooldownTicksRemaining);
        Assert.Equal(0, obelisk.FunctionalTriggerCount);

        // Force ready -> casts parasite once, enters standard cooldown, deals tracked DoT damage.
        obelisk.AttackCooldownTicksRemaining = 1;
        sim.Step();
        Assert.Equal(1, obelisk.FunctionalTriggerCount);
        Assert.True(obelisk.AttackCooldownTicksRemaining > initialCd - 2);

        SimHarness.StepTicks(sim, 30);
        Assert.True(organic.MaxHp > organic.Hp, "parasite DoT must damage the target");
        Assert.Equal(organic.MaxHp - organic.Hp, obelisk.FunctionalTotalDamage, 4);

        // Replace the slot with a fresh instance: new instance gets its own full initial cycle, never inherits.
        var fresh = AddCompletedBuilding(sim, FactionId.Player, "h01M", 2, 450);
        sim.Step();
        Assert.Equal(0, fresh.FunctionalTriggerCount);
        Assert.True(fresh.AttackCooldownTicksRemaining >= initialCd - 1);
        Assert.Equal(1, obelisk.FunctionalTriggerCount);
    }

    [Fact]
    public void ChaosDestructionTower_CountsTriggerAndRealBuildingDamage()
    {
        var sim = NewSim(playerRace: "混亂", enemyRace: "人類", seed: 8610);
        ClearBattlefield(sim);
        var tower = AddCompletedBuilding(sim, FactionId.Player, "h01E", 0, 400);
        var normalBuildingId = Production.GetRaceSlice("人類").Buildings
            .Select(id => Production.GetBuilding(id))
            .First(b => !b.IsLegendary).Id;
        var victim = new BuildingState(FactionId.Enemy, 1, Production.GetBuilding(normalBuildingId), 1200, 400)
        {
            IsUnderConstruction = false,
        };
        sim.Enemy.SlotsMutable[1] = victim;
        var hpBefore = victim.Hp;

        sim.Step();
        Assert.Equal(0, tower.FunctionalTriggerCount);

        tower.AttackCooldownTicksRemaining = 1;
        sim.Step();

        Assert.True(victim.IsDestroyed);
        Assert.Equal(1, tower.FunctionalTriggerCount);
        Assert.Equal(hpBefore, tower.FunctionalTotalDamage, 4);
    }

    [Fact]
    public void RemoteCannon_DoesNotPreRecordPaperDamageAndCreditsRealImpactDamage()
    {
        var sim = NewSim(playerRace: "人類", enemyRace: "人類", seed: 8611);
        ClearBattlefield(sim);
        sim.Player.Gold = 20000;
        sim.Player.Lumber = 5000;

        if (!sim.TryPlayerPlace("h001", 600, 300, out _))
        {
            Assert.True(sim.TryPlayerAction("h001", out var actionError), actionError);
        }

        var cannon = sim.Player.Slots.OfType<BuildingState>().First(b => b.Definition.Id == "h001");
        cannon.IsUnderConstruction = false;
        cannon.AttackCooldownTicksRemaining = 1;
        cannon.ArtilleryTarget = (1100.0, 300.0);

        var target = AddUnit(sim, FactionId.Enemy, 1100, 300, 501, DummyDef(200000));
        var hpBefore = target.Hp;

        sim.Step();
        Assert.Single(sim.CannonShots);
        Assert.Equal(cannon, sim.CannonShots[0].SourceBuilding);
        Assert.Equal(0.0, cannon.FunctionalTotalDamage, 6);
        Assert.Equal(1, cannon.FunctionalTriggerCount);
        Assert.Equal(hpBefore, target.Hp, 6);

        for (var guard = 0; guard < 200 && sim.CannonShots.Count > 0; guard++)
        {
            sim.Step();
        }

        Assert.Empty(sim.CannonShots);
        Assert.True(target.Hp < hpBefore, "cannon shell must damage stationary ground target");
        Assert.Equal(hpBefore - target.Hp, cannon.FunctionalTotalDamage, 6);
    }

    [Fact]
    public void DeathPitAndElfBeam_AccumulateRealDamageAtDamageSite()
    {
        var undead = NewSim(playerRace: "不死", enemyRace: "人類", seed: 8612);
        ClearBattlefield(undead);
        var pitRule = undead.PlayerSlice.ProductionRules!.UndeadRules!.DeathPit;
        var pit = AddCompletedBuilding(undead, FactionId.Player, pitRule.BuildingId, 0, 500);
        var victim = AddUnit(undead, FactionId.Enemy, pit.CenterX + Math.Min(50.0, pitRule.TargetRadius / 2), pit.CenterY, 601);
        var hpBefore = victim.Hp;

        // First tick arms the 12s initial delay (already covered by fake-trigger test); then force ready to fire.
        undead.Step();
        Assert.Equal(0, pit.FunctionalTriggerCount);
        pit.AttackCooldownTicksRemaining = 1;
        undead.Step();

        Assert.Equal(1, pit.FunctionalTriggerCount);
        Assert.True(pit.FunctionalTotalDamage > 0.0);
        Assert.Equal(hpBefore - Math.Max(0.0, victim.Hp), pit.FunctionalTotalDamage, 6);

        var elf = NewSim(playerRace: "精靈", enemyRace: "人類", seed: 8613);
        ClearBattlefield(elf);
        var beam = AddCompletedBuilding(elf, FactionId.Player, "h005", 0, 500);
        var beamVictim = AddUnit(elf, FactionId.Enemy, beam.CenterX + 80, beam.CenterY, 602, DummyDef(50000));
        SimHarness.StepUntil(elf, () => beam.FunctionalTriggerCount > 0, 600);

        Assert.True(beam.FunctionalTriggerCount >= 1);
        Assert.True(beamVictim.MaxHp - beamVictim.Hp > 0.0);
        Assert.Equal(beamVictim.MaxHp - Math.Max(0.0, beamVictim.Hp), beam.FunctionalTotalDamage, 4);
    }
}
