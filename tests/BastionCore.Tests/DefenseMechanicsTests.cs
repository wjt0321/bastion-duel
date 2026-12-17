using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

public class DefenseMechanicsTests
{
    [Fact]
    public void ChanceThresholds_DistinguishRatiosAndPercent()
    {
        // AEev stores ratios (0.10/0.15) while Adef/AIsb/Passives use percent (50/60/25/10).
        // Passing a raw ratio as a percent must not accidentally become a 10%/15% roll.
        Assert.False(AbilityRules.RollSucceeds(1, 0.10));
        Assert.False(AbilityRules.RollSucceeds(1, 0.15));
        Assert.False(AbilityRules.RollSucceeds(1, 0.0));

        Assert.True(AbilityRules.RollSucceeds(10, 10.0));
        Assert.False(AbilityRules.RollSucceeds(11, 10.0));
        Assert.True(AbilityRules.RollSucceeds(15, 15.0));
        Assert.False(AbilityRules.RollSucceeds(16, 15.0));
        Assert.True(AbilityRules.RollSucceeds(50, 50.0));
        Assert.False(AbilityRules.RollSucceeds(51, 50.0));
        Assert.True(AbilityRules.RollSucceeds(60, 60.0));
        Assert.False(AbilityRules.RollSucceeds(61, 60.0));
        Assert.True(AbilityRules.RollSucceeds(100, 100.0));

        // The ref-based helpers must consume the caller's deterministic stream.
        for (ulong seed = 1; seed <= 25; seed++)
        {
            var evasionRng = new DeterministicRng(seed);
            var expectedEvasionRng = new DeterministicRng(seed);
            var expectedEvasion = expectedEvasionRng.NextInt(1, 100) <= 15;
            Assert.Equal(expectedEvasion, AbilityRules.Evades(15.0, ref evasionRng));
            Assert.Equal(expectedEvasionRng.NextUInt64(), evasionRng.NextUInt64());

            var reflectRng = new DeterministicRng(seed);
            var expectedReflectRng = new DeterministicRng(seed);
            var expectedReflect = expectedReflectRng.NextInt(1, 100) <= 60;
            Assert.Equal(expectedReflect, AbilityRules.Reflects(60.0, ref reflectRng));
            Assert.Equal(expectedReflectRng.NextUInt64(), reflectRng.NextUInt64());
        }
    }

    [Fact]
    public void Evasion_OnlyAvoidsWeaponDamage()
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            FindAbility(abilities, "A0B9")["levels"]![0]!["data"]!["A"] = 1.0;
            FindAbility(abilities, "A00U")["levels"]![0]!["data"]!["A"] = 1.0;
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "hrif"), 100);
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 7, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        var rifleman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hrif");

        // Every rifle shot is evaded at 100% AEev; no chip damage or armor roll happens.
        StepTicks(sim, 250);
        Assert.Equal(protector.MaxHp, protector.Hp, precision: 12);
        Assert.Equal(footman.MaxHp, footman.Hp, precision: 12);

        // Spell damage bypasses evasion and armor; Adef's magic/spell factor still applies.
        sim.ApplySpellDamage(rifleman, footman, 100);
        Assert.Equal(150.0, footman.Hp, precision: 12);
        sim.ApplySpellDamage(rifleman, protector, 100);
        Assert.Equal(525.0, protector.Hp, precision: 12); // 100 * A03G magic/spell 0.5

        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        StepTicks(sim, 150);
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 12);
        sim.ApplySpellDamage(rifleman, guardian, 100);
        // Task 5: A0DO magic/spell 0.35 × real A0AH 0.30 = 0.105 frozen combined factor.
        Assert.Equal(1489.5, guardian.Hp, precision: 12);
    }

    [Fact]
    public void Defend_ReflectsOrReducesPierce()
    {
        // Non-reflected ranged pierce (0 armor): 100 * Adef pierce factor * 0.70 pierce-vs-large.
        var (reducedProtector, reducedProtectorRifle) = RunFixedDuel("h003", "h039", "h03A", reflect: false);
        Assert.Equal(28.0, reducedProtector.MaxHp - reducedProtector.Hp, precision: 9); // 100 * 0.40 * 0.70
        Assert.Equal(reducedProtectorRifle.MaxHp, reducedProtectorRifle.Hp, precision: 12);

        // Task 5: guardian base armor is zeroed by the fixture, A0DW adds its +5
        // aura armor (factor 1/1.3), and A0DY then floors the reduced weapon hit:
        // max(100 × 0.35 Adef × 0.70 pierce-vs-large × 1/1.3 − 35, 15) = 15.
        // (A0AH never applies to weapon damage.)
        var (reducedGuardian, reducedGuardianRifle) = RunFixedDuel("h003", "h036", "h027", reflect: false);
        Assert.Equal(15.0, reducedGuardian.MaxHp - reducedGuardian.Hp, precision: 9);
        Assert.Equal(reducedGuardianRifle.MaxHp, reducedGuardianRifle.Hp, precision: 12);

        // Reflected ranged pierce: defender takes 0 and attacker takes the 100 base hit,
        // even though A02L is forced to 100% crit in the temp copy.
        var (defendedProtector, reflectRifleVsProtector) = RunFixedDuel("h003", "h039", "h03A", reflect: true);
        Assert.Equal(defendedProtector.MaxHp, defendedProtector.Hp, precision: 12);
        Assert.Equal(100.0, reflectRifleVsProtector.MaxHp - reflectRifleVsProtector.Hp, precision: 9);

        var (defendedGuardian, reflectRifleVsGuardian) = RunFixedDuel("h003", "h036", "h027", reflect: true);
        Assert.Equal(defendedGuardian.MaxHp, defendedGuardian.Hp, precision: 12);
        Assert.Equal(100.0, reflectRifleVsGuardian.MaxHp - reflectRifleVsGuardian.Hp, precision: 9);

        // Magic missile weapons are not reflected: 100 * 0.50 A03G magic factor * 1.75 magic-vs-large.
        var (magicTarget, fireMage) = RunFixedDuel("h006", "h039", "h03A", reflect: true);
        Assert.Equal(87.5, magicTarget.MaxHp - magicTarget.Hp, precision: 9);
        Assert.Equal(fireMage.MaxHp, fireMage.Hp, precision: 12);

        // Melee normal attacks are not reflected: 100 * 1.00 normal-vs-large.
        var (meleeTarget, meleeFootman) = RunFixedDuel("h000", "h039", "h03A", reflect: true, waitForDefenderHit: true);
        Assert.Equal(100.0, meleeTarget.MaxHp - meleeTarget.Hp, precision: 9);
        // h03A counterattacks for 45..60 (reduced by 4 armor), never a 100-point reflect.
        Assert.True(meleeFootman.Hp > meleeFootman.MaxHp - 100.0);
    }

    [Fact]
    public void Defend_SlowsOnlyOwnerFromSpawnUntilDeath()
    {
        var data = LoadWith(gold: 5000);
        var sim = new BattleSimulation(data, seed: 13, enableAi: false);

        // Player slot 0 (top): hfoo -> h03A; slot 1 (bottom): hfoo -> h03A -> h027;
        // slot 2 (top): second hfoo line; slot 3 (bottom): hfoo. Enemy uses melee h000
        // so no unit stops to attack during the 75-tick movement measurement.
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h039", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h039", out _));
        StepTicks(sim, 25);

        // Measure one free-movement tick while both armies are still far apart.
        var before = sim.Units.ToDictionary(unit => unit.InstanceId, unit => unit.X);
        sim.Step();
        Assert.All(sim.Units, unit => Assert.InRange(Math.Abs(unit.X - before[unit.InstanceId]), 2.99, 11.0));
        foreach (var unit in sim.Units)
        {
            var dx = Math.Abs(unit.X - before[unit.InstanceId]);
            if (unit.Definition.Abilities.Defense is { } defense)
            {
                Assert.Equal(250.0 * defense.MoveSpeedFactor * SimConstants.SecondsPerTick, dx, precision: 9);
            }
            else
            {
                Assert.Equal(unit.Definition.MoveSpeed * SimConstants.SecondsPerTick, dx, precision: 9);
            }
        }

        Assert.True(sim.TryIssueAction(FactionId.Player, "h036", out _));
        StepTicks(sim, 25);

        var defenders = sim.Units
            .Where(unit => unit.Definition.Id is "h03A" or "h027")
            .ToArray();
        Assert.Equal(3, defenders.Length);
        Assert.All(defenders, unit => Assert.Equal(75.0, unit.EffectiveMoveSpeed, precision: 12));
        Assert.All(
            sim.Units.Where(unit => unit.Definition.Id is "hfoo" or "hrif"),
            unit => Assert.Equal(270.0, unit.EffectiveMoveSpeed, precision: 12));

        // Death removes the owner without leaving any slow on allies or enemies.
        var enemyFootman = sim.Units.First(unit => unit.Owner == FactionId.Enemy);
        foreach (var defender in defenders)
        {
            sim.ApplySpellDamage(enemyFootman, defender, 100000);
        }

        StepTicks(sim, 5);
        Assert.DoesNotContain(sim.Units, unit => unit.Definition.Abilities.Defense is not null);
        Assert.All(sim.Units, unit => Assert.Equal(270.0, unit.EffectiveMoveSpeed, precision: 12));
    }

    private static (UnitState Defender, UnitState Attacker) RunFixedDuel(
        string playerBuilding,
        string enemyUpgrade,
        string defenderId,
        bool reflect,
        bool waitForDefenderHit = false)
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            var chance = reflect ? 100 : 0;
            FindAbility(abilities, "A03G")["levels"]![0]!["data"]!["F"] = chance;
            FindAbility(abilities, "A0DO")["levels"]![0]!["data"]!["F"] = chance;
            FindAbility(abilities, "A02L")["levels"]![0]!["data"]!["A"] = reflect ? 100 : 10;
            FindAbility(abilities, "A02L")["levels"]![0]!["data"]!["B"] = reflect ? 1.5 : 1.0;
            // Isolate the h013 weapon duel from A0CA's 700-range periodic cast.
            FindAbility(abilities, "A0CA")["levels"]![0]!["area"] = 1;
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "hrif"), 100);
            SetFixedDamage(FindUnit(units, "h013"), 100);
            SetFixedDamage(FindUnit(units, "hfoo"), 100);
            SetZeroArmor(FindUnit(units, "h03A"));
            SetZeroArmor(FindUnit(units, "h027"));
            // Isolate the hit from the defender's same-tick regen (attacker updates first).
            FindUnit(units, "h03A")["hp_regen"] = 0;
            FindUnit(units, "h027")["hp_regen"] = 0;
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, playerBuilding, out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var attacker = sim.Units.First(unit => unit.Owner == FactionId.Player);
        var initialFootman = sim.Units.First(unit => unit.Owner == FactionId.Enemy);
        sim.ApplySpellDamage(attacker, initialFootman, 100000);
        StepTicks(sim, 1);

        if (enemyUpgrade == "h036")
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
            StepTicks(sim, 25);
            foreach (var intermediate in sim.Units.Where(unit => unit.Owner == FactionId.Enemy).ToArray())
            {
                sim.ApplySpellDamage(attacker, intermediate, 100000);
            }

            StepTicks(sim, 1);
        }

        Assert.True(sim.TryIssueAction(FactionId.Enemy, enemyUpgrade, out _));
        StepTicks(sim, 25);
        var defender = Assert.Single(
            sim.Units,
            unit => unit.Owner == FactionId.Enemy && unit.Definition.Id == defenderId);

        StepUntil(
            sim,
            () => defender.Hp < defender.MaxHp ||
                  (!waitForDefenderHit && attacker.Hp < attacker.MaxHp),
            1500);
        return (defender, attacker);
    }

    private static SliceConfig LoadEconomy(GameData data) =>
        data.WithSlice(data.Slice with { StartingGold = 5000 }).Slice;

    private static JsonObject FindAbility(JsonObject document, string id) =>
        document["records"]!
            .AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == id)!
            .AsObject();

    private static JsonObject FindUnit(JsonObject document, string id) =>
        document["records"]!
            .AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == id)!
            .AsObject();

    private static void SetFixedDamage(JsonObject unit, int damage)
    {
        var dice = unit["attacks"]![0]!["damage"]!.AsObject();
        dice["dice"] = 1;
        dice["sides"] = 1;
        dice["plus"] = damage - 1;
    }

    private static void SetZeroArmor(JsonObject unit) => unit["armor"] = 0;
}
