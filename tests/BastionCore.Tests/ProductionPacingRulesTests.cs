using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Round 34 pacing bundle: 10s base production override, 1.5s spawn
/// protection, 16-unit alive cap and 0.6 unit weapon damage scale.
/// </summary>
public class ProductionPacingRulesTests
{
    private static readonly GameData Profile =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static GameData Rich()
    {
        return Profile.WithSlice(Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = Profile.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
    }

    private static BattleSimulation NewSim(GameData data, ulong seed = 13) =>
        new(data, seed, enableAi: false);

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        long instanceId)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition,
            BattleLane.Single,
            x,
            BattleGeometry.SingleLaneCenterY);
        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

    private static object? CallPrivate(BattleSimulation sim, string name, params object?[] args)
    {
        var method = typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(BattleSimulation), name);
        try
        {
            var parameters = method.GetParameters();
        if (args.Length < parameters.Length)
        {
            var padded = (object?[])args.Clone();
            Array.Resize(ref padded, parameters.Length);
            for (var i = args.Length; i < parameters.Length; i++)
            {
                padded[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : Type.Missing;
            }

            args = padded;
        }

        return method.Invoke(sim, args);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    [Fact]
    public void ProductionPresets_OverrideBaseCyclesAtTenSecondsAndUpgradeCycles()
    {
        var human = Profile.GetRaceSlice("人類");
        var nightElf = Profile.GetRaceSlice("夜精靈");
        var humanRules = Assert.IsType<ProductionRules>(human.ProductionRules);
        var elfRules = Assert.IsType<ProductionRules>(nightElf.ProductionRules);

        Assert.Equal(1.5, humanRules.SpawnProtectionSeconds);
        Assert.Equal(0.6, humanRules.UnitWeaponDamageMultiplier);
        Assert.Equal(16, humanRules.MaxAliveUnits);
        Assert.Equal(13, humanRules.SpawnIntervalSecondsByBuildingId.Count);
        foreach (var id in new[] { "h000", "h003", "h037", "h015", "h006", "h004", "h00K" })
        {
            Assert.Equal(10.0, humanRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        var humanUpgrades = new Dictionary<string, double>
        {
            ["h039"] = 11.0,
            ["h036"] = 14.0,
            ["h05D"] = 11.0,
            ["h0A1"] = 11.0,
            ["h038"] = 14.0,
            ["h09J"] = 14.0,
        };
        foreach (var (id, seconds) in humanUpgrades)
        {
            Assert.Equal(seconds, humanRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        Assert.Equal(1.5, elfRules.SpawnProtectionSeconds);
        Assert.Equal(0.6, elfRules.UnitWeaponDamageMultiplier);
        Assert.Equal(16, elfRules.MaxAliveUnits);
        Assert.Equal(13, elfRules.SpawnIntervalSecondsByBuildingId.Count);
        foreach (var id in new[] { "h00S", "h07M", "h088", "h07O", "h00B", "h073", "h011" })
        {
            Assert.Equal(10.0, elfRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        var elfUpgrades = new Dictionary<string, double>
        {
            ["h03D"] = 16.0,
            ["h03E"] = 26.0,
            ["h07L"] = 16.0,
            ["h028"] = 28.0,
            ["h07D"] = 18.0,
            ["h07N"] = 20.0,
        };
        foreach (var (id, seconds) in elfUpgrades)
        {
            Assert.Equal(seconds, elfRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        var mech = Profile.GetRaceSlice("機械");
        var mechRules = Assert.IsType<ProductionRules>(mech.ProductionRules);
        Assert.Equal(1.5, mechRules.SpawnProtectionSeconds);
        Assert.Equal(0.6, mechRules.UnitWeaponDamageMultiplier);
        Assert.Equal(16, mechRules.MaxAliveUnits);
        Assert.Equal(13, mechRules.SpawnIntervalSecondsByBuildingId.Count);
        foreach (var id in new[] { "h05T", "h05U", "h05M", "h05J", "h05V", "h05X", "h05L" })
        {
            Assert.Equal(10.0, mechRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        var mechUpgrades = new Dictionary<string, double>
        {
            ["h09P"] = 16.0,
            ["h09L"] = 16.0,
            ["h097"] = 28.0,
            ["h09I"] = 18.0,
            ["h09B"] = 18.0,
            ["h09H"] = 26.0,
        };
        foreach (var (id, seconds) in mechUpgrades)
        {
            Assert.Equal(seconds, mechRules.SpawnIntervalSecondsByBuildingId[id]);
        }

        // Canonical units.json keeps the audited 20-56s values; the effective
        // cycle is the preset override layered on top by IntervalTicksFor.
        Assert.Equal(20.0, Profile.GetUnit("hfoo").SpawnIntervalSeconds);
        Assert.Equal(41.0, Profile.GetUnit("h03C").SpawnIntervalSeconds);

        var sim = NewSim(Rich());
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h037", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(250, sim.Player.Slots[0]!.SpawnIntervalTicks);
        Assert.Equal(250, sim.Player.Slots[0]!.SpawnRemainingTicks);
        Assert.Equal(250, sim.Player.Slots[1]!.SpawnRemainingTicks);

        Assert.True(sim.TryPlayerUpgrade("h038", 1, out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(350, sim.Player.Slots[1]!.SpawnIntervalTicks);
        Assert.Equal(350, sim.Player.Slots[1]!.SpawnRemainingTicks);
    }

    [Fact]
    public void SpawnProtection_BlocksSpellAndWeaponDamageUntilExpiry()
    {
        var sim = NewSim(Rich());
        Assert.True(sim.TryPlayerAction("h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        UnitState? rifleman = null;
        UnitState? victim = null;
        for (var tick = 0; tick < 400 && (rifleman is null || victim is null); tick++)
        {
            sim.Step();
            rifleman ??= sim.Units.FirstOrDefault(unit =>
                unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "hrif");
            victim ??= sim.Units.FirstOrDefault(unit =>
                unit.IsAlive && unit.Owner == FactionId.Enemy && unit.Definition.Id == "hfoo");
        }

        Assert.NotNull(rifleman);
        Assert.NotNull(victim);
        Assert.Equal(275, sim.Tick);
        Assert.True(victim!.IsSpawnProtected);

        var hpBefore = victim.Hp;
        sim.ApplySpellDamage(rifleman!, victim, 100);
        Assert.Equal(hpBefore, victim.Hp, 6);

        // Put the rifleman in range of a held enemy while the shield is up.
        rifleman!.X = 500;
        rifleman.Y = BattleGeometry.SingleLaneCenterY;
        victim.X = 640;
        victim.Y = BattleGeometry.SingleLaneCenterY;
        victim.StunTicksRemaining = 100;
        SimHarness.StepTicks(sim, 20);
        Assert.True(victim.IsSpawnProtected);
        Assert.Equal(hpBefore, victim.Hp, 6);

        SimHarness.StepTicks(sim, 30);
        Assert.False(victim.IsSpawnProtected);
        Assert.True(victim.Hp < hpBefore, "Rifleman should hit once spawn protection expires.");

        var hpAfterWeapon = victim.Hp;
        sim.ApplySpellDamage(rifleman, victim, 10);
        Assert.True(victim.Hp < hpAfterWeapon, "Spell damage should land once spawn protection expires.");
    }

    [Fact]
    public void MaxAliveUnits_SixteenCapsTempleCopiesAndFreezesSpawnTimer()
    {
        Assert.Equal(16, Profile.Slice.ProductionRules!.MaxAliveUnits);
        var data = Profile.WithSlice(Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = Profile.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
            ProductionRules = Profile.Slice.ProductionRules with
            {
                StartingFoodCap = 4,
                HeroTempleDuplicateChancePercent = 100,
            },
        });
        var sim = new BattleSimulation(data, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h05G", out _));
        Assert.True(sim.TryPlayerAction("h05G", out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 25 + 1500); // tick 1525: five waves of 3 + the 16th unit

        Assert.Equal(16, sim.Player.UnitsSpawned);
        Assert.Equal(16, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        Assert.All(sim.Units, unit => Assert.Equal("hfoo", unit.Definition.Id));

        var barracks = Assert.Single(
            sim.Player.Slots.OfType<BuildingState>(),
            building => building.Definition.Id == "h000");
        Assert.Equal(250, barracks.SpawnRemainingTicks);
        SimHarness.StepTicks(sim, 300);
        Assert.Equal(16, sim.Player.UnitsSpawned);
        Assert.Equal(16, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        Assert.Equal(250, barracks.SpawnRemainingTicks);
    }

    [Fact]
    public void MaxAliveUnits_BlocksImmediateCompletionAndSimultaneousBuildingOverflow()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            SpawnImmediatelyOnCompletion = true,
            ProductionRules = data.Slice.ProductionRules! with { MaxAliveUnits = 2 },
        });
        var sim = new BattleSimulation(data, seed: 7, enableAi: false);
        for (var index = 0; index < 3; index++)
        {
            Assert.True(sim.TryPlayerAction("h000", out _));
            SimHarness.StepTicks(sim, 25);
        }

        Assert.Equal(2, sim.Player.UnitsSpawned);
        Assert.Equal(2, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        var third = sim.Player.Slots[2]!;
        Assert.Equal(250, third.SpawnRemainingTicks);
        SimHarness.StepTicks(sim, 300);
        Assert.Equal(2, sim.Player.UnitsSpawned);
        Assert.Equal(2, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        Assert.Equal(250, third.SpawnRemainingTicks);

        // Three regular barracks becoming ready on the same tick also stop at
        // the cap and freeze their timers instead of banking a spawn.
        var regularData = Rich();
        regularData = regularData.WithSlice(regularData.Slice with
        {
            ProductionRules = regularData.Slice.ProductionRules! with { MaxAliveUnits = 2 },
        });
        var regular = new BattleSimulation(regularData, seed: 7, enableAi: false);
        for (var index = 0; index < 3; index++)
        {
            Assert.True(regular.TryPlayerAction("h000", out _));
        }

        SimHarness.StepTicks(regular, 25 + 250);
        Assert.Equal(2, regular.Player.UnitsSpawned);
        Assert.Equal(2, regular.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        SimHarness.StepTicks(regular, 600);
        Assert.Equal(2, regular.Player.UnitsSpawned);
        Assert.Equal(2, regular.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
    }

    [Fact]
    public void MaxAliveUnits_BlocksPaladinResurrectionAtCapAndKeepsFallenUnit()
    {
        var capData = Profile.WithSlice(Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = Profile.Slice.Castle with { MaxHp = 1_000_000 },
            ProductionRules = Profile.Slice.ProductionRules! with { MaxAliveUnits = 4 },
        });
        var sim = new BattleSimulation(capData, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h037", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h038", 0, out _));
        SimHarness.StepTicks(sim, 775);
        for (var index = 0; index < 3; index++)
        {
            Assert.True(sim.TryPlayerAction("h000", out _));
        }

        SimHarness.StepTicks(sim, 275 + 45);
        foreach (var unit in sim.Units)
        {
            unit.X = 700;
            unit.Y = 492;
        }

        var caster = sim.Units.First(unit => unit.Definition.Id == "h03C");
        var footmen = sim.Units.Where(unit => unit.Definition.Id == "hfoo").ToArray();
        Assert.Equal(4, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));

        // Insert past the cap through the test-only path, then kill one footman
        // so the field is exactly at the cap while a corpse is available.
        var extra = AddUnit(sim, Profile.GetUnit("hfoo"), FactionId.Player, 700, 100_001);
        sim.ApplySpellDamage(caster, footmen[1], 10000);
        footmen[0].Hp -= 100;
        caster.Mana = 200;
        sim.Step();

        Assert.Equal(4, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        Assert.True(extra.IsAlive);
        Assert.Equal(0, sim.Player.UnitsRevived);
        Assert.Equal(0, caster.ResurrectionReadyAt);
        Assert.Equal(200 + 0.1 - 33, caster.Mana, 6);

        // Dropping below the cap keeps the fallen unit eligible and allows the
        // paladin to revive as before.
        sim.ApplySpellDamage(caster, extra, 10000);
        var rule = caster.Definition.ProductionAbilities.Resurrect!;
        var manaBefore = caster.Mana;
        CallPrivate(sim, "TryResurrect", caster, rule);
        Assert.Equal(1, sim.Player.UnitsRevived);
        Assert.Equal(4, sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player));
        Assert.Equal(manaBefore - 70, caster.Mana, 6);
        Assert.Equal(sim.Tick + 1000, caster.ResurrectionReadyAt);
    }

    [Fact]
    public void UnitWeaponDamageMultiplier_ScalesUnitAttacksButNotCastleOrSpells()
    {
        var officialRules = Profile.Slice.ProductionRules!;
        Assert.Equal(0.6, officialRules.UnitWeaponDamageMultiplier);

        var scaledSlice = Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = Profile.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        };
        var baselineSlice = scaledSlice with
        {
            ProductionRules = officialRules with { UnitWeaponDamageMultiplier = 1.0 },
        };
        var scaled = new BattleSimulation(Profile.WithSlice(scaledSlice), seed: 21, enableAi: false);
        var baseline = new BattleSimulation(Profile.WithSlice(baselineSlice), seed: 21, enableAi: false);

        var plain = Profile.GetUnit("hfoo") with { Abilities = UnitAbilityRules.Empty, Armor = 0 };
        var scaledAttacker = AddUnit(scaled, plain, FactionId.Player, 700, 1);
        var scaledTarget = AddUnit(scaled, plain, FactionId.Enemy, 760, 2);
        var baselineAttacker = AddUnit(baseline, plain, FactionId.Player, 700, 1);
        var baselineTarget = AddUnit(baseline, plain, FactionId.Enemy, 760, 2);

        CallPrivate(scaled, "ApplyAttackToUnit", scaledAttacker, scaledTarget, plain.PrimaryAttack);
        CallPrivate(baseline, "ApplyAttackToUnit", baselineAttacker, baselineTarget, plain.PrimaryAttack);
        var scaledWeapon = scaledTarget.MaxHp - scaledTarget.Hp;
        var baselineWeapon = baselineTarget.MaxHp - baselineTarget.Hp;
        Assert.True(baselineWeapon > 0);
        Assert.Equal(baselineWeapon * 0.6, scaledWeapon, 6);

        CallPrivate(scaled, "ApplyAttackToCastle", scaledAttacker, scaled.Enemy, plain.PrimaryAttack);
        CallPrivate(baseline, "ApplyAttackToCastle", baselineAttacker, baseline.Enemy, plain.PrimaryAttack);
        Assert.Equal(baseline.Enemy.CastleHp, scaled.Enemy.CastleHp, 6);
        Assert.True(scaled.Enemy.CastleHp < scaled.Enemy.CastleMaxHp);

        scaledTarget.Hp = scaledTarget.MaxHp;
        baselineTarget.Hp = baselineTarget.MaxHp;
        scaled.ApplySpellDamage(scaledAttacker, scaledTarget, 100);
        baseline.ApplySpellDamage(baselineAttacker, baselineTarget, 100);
        Assert.Equal(
            baselineTarget.MaxHp - baselineTarget.Hp,
            scaledTarget.MaxHp - scaledTarget.Hp,
            6);
        Assert.True(scaledTarget.Hp < scaledTarget.MaxHp);
    }

    [Fact]
    public void ProductionLoader_RejectsInvalidPacingRuleValues()
    {
        static void AssertRejected(Action<JsonObject> edit)
        {
            using var workspace = new TempDataCopy();
            workspace.EditProduction("human_production.json", edit);
            Assert.Throws<InvalidDataException>(() =>
                GameDataLoader.LoadProductionFromDirectory(workspace.Path));
        }

        AssertRejected(node => node["production_rules"]!["max_alive_units"] = -1);
        AssertRejected(node => node["production_rules"]!["spawn_protection_seconds"] = -0.5);
        AssertRejected(node => node["production_rules"]!["unit_weapon_damage_multiplier"] = 0);
        AssertRejected(node => node["production_rules"]!["spawn_interval_seconds_by_building_id"]!["h000"] = 0);
        AssertRejected(node => node["production_rules"]!["spawn_interval_seconds_by_building_id"]![""] = 10);
    }

    [Fact]
    public void SpawnProtectedUnit_HoldsPositionAndWaitsForShieldBeforeAttacking()
    {
        var data = Rich();
        var plain = Profile.GetUnit("hfoo") with { Abilities = UnitAbilityRules.Empty };

        // Alone on the lane, a materializing unit does not march until its
        // protection reaches zero, then resumes normal movement on that tick.
        var walkerSim = NewSim(data);
        var walker = AddUnit(walkerSim, plain, FactionId.Player, 700, 1);
        walker.SpawnProtectionTicksRemaining = 4;
        var walkerStart = walker.X;
        SimHarness.StepTicks(walkerSim, 3);
        Assert.True(walker.IsSpawnProtected);
        Assert.Equal(walkerStart, walker.X, 6);
        walkerSim.Step();
        Assert.False(walker.IsSpawnProtected);
        Assert.True(walker.X > walkerStart, "Materialized unit should start marching once protection expires.");

        // In range of an enemy it also holds fire: the first three ticks leave
        // the target untouched and the fourth tick lands a normal strike.
        var combat = NewSim(data);
        var target = AddUnit(combat, plain, FactionId.Enemy, 770, 2);
        var holder = AddUnit(combat, plain, FactionId.Player, 700, 1);
        target.StunTicksRemaining = 50;
        holder.SpawnProtectionTicksRemaining = 4;
        var targetHp = target.Hp;
        var holderX = holder.X;
        SimHarness.StepTicks(combat, 3);
        Assert.True(holder.IsSpawnProtected);
        Assert.Equal(targetHp, target.Hp, 6);
        Assert.Equal(holderX, holder.X, 6);
        Assert.Equal(holder.MaxHp, holder.Hp, 6);
        combat.Step();
        Assert.False(holder.IsSpawnProtected);
        Assert.Equal(holderX, holder.X, 6);
        Assert.True(target.Hp < targetHp, "Adjacent enemy should be struck as soon as protection expires.");
    }

    [Fact]
    public void SpawnProtectedPaladin_DoesNotCastHealOrBlessingUntilShieldExpires()
    {
        var sim = NewSim(Rich());
        var paladin = AddUnit(sim, Profile.GetUnit("h03C"), FactionId.Player, 700, 10);
        var footman = AddUnit(sim, Profile.GetUnit("hfoo"), FactionId.Player, 730, 11);
        paladin.Mana = paladin.MaxMana;
        paladin.SpawnProtectionTicksRemaining = 4;
        footman.StunTicksRemaining = 50;
        footman.Hp -= 100;
        var footmanMaxBefore = footman.MaxHp;

        SimHarness.StepTicks(sim, 3);
        Assert.True(paladin.IsSpawnProtected);
        Assert.Equal(0, paladin.AbilityCooldownTicksRemaining);
        Assert.Equal(paladin.MaxMana, paladin.Mana, 6);
        Assert.Equal(0, footman.BlessingHpBonus);
        Assert.Equal(footmanMaxBefore, footman.MaxHp, 6);

        sim.Step();
        Assert.False(paladin.IsSpawnProtected);
        Assert.True(paladin.AbilityCooldownTicksRemaining > 0, "Paladin should heal once protection expires.");
        Assert.True(footman.BlessingHpBonus > 0, "Paladin blessing should apply once protection expires.");
        Assert.True(footman.MaxHp > footmanMaxBefore);
        Assert.True(paladin.Mana < paladin.MaxMana);
    }

    [Fact]
    public void CastleBombardier_ReacquiresEnemyUnitWhenSpawnProtectionExpires()
    {
        var data = Rich();
        var sim = NewSim(data);
        var footman = Profile.GetUnit("hfoo") with { Abilities = UnitAbilityRules.Empty };
        var rifleDef = Profile.GetUnit("hrif") with { Abilities = UnitAbilityRules.Empty };
        var defender = AddUnit(sim, footman, FactionId.Enemy, BattleGeometry.EnemyCastleFrontX - 540.0, 1);
        defender.SpawnProtectionTicksRemaining = 4;
        var ranger = AddUnit(sim, rifleDef, FactionId.Player, BattleGeometry.EnemyCastleFrontX - 500, 2);
        var castleBefore = sim.Enemy.CastleHp;
        var defenderHp = defender.Hp;

        // While the fresh defender is materializing it cannot be selected, so
        // the rifleman keeps shelling the castle even though the enemy is 40px away.
        SimHarness.StepTicks(sim, 3);
        Assert.True(defender.IsSpawnProtected);
        Assert.Equal(defenderHp, defender.Hp, 6);
        Assert.True(ranger.IsBombardingCastle);
        Assert.True(sim.Enemy.CastleHp < castleBefore);

        // On the tick protection reaches zero the per-tick unit-target pass
        // sees the defender again and the rifleman drops the castle for it.
        sim.Step();
        Assert.False(defender.IsSpawnProtected);
        Assert.False(ranger.IsBombardingCastle,
            "Bombarding unit must reacquire a unit target instead of staying locked on the castle.");
        var hpBeforeFight = defender.Hp;
        SimHarness.StepTicks(sim, 60);
        Assert.True(defender.Hp < hpBeforeFight, "Rifleman should damage the reacquired defender.");
    }

    [Fact]
    public void PopulationQueries_ReportAliveUnitsCapAndFullState()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            SpawnImmediatelyOnCompletion = true,
            ProductionRules = data.Slice.ProductionRules! with { MaxAliveUnits = 2 },
        });
        var sim = new BattleSimulation(data, seed: 7, enableAi: false);
        Assert.Equal(0, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Equal(0, sim.GetAliveUnitCount(FactionId.Enemy));
        Assert.Equal(2, sim.GetMaxAliveUnits(FactionId.Player));
        Assert.Equal(2, sim.GetMaxAliveUnits(FactionId.Enemy));
        Assert.False(sim.IsUnitPopulationFull(FactionId.Player));
        Assert.False(sim.IsUnitPopulationFull(FactionId.Enemy));

        for (var index = 0; index < 2; index++)
        {
            Assert.True(sim.TryPlayerAction("h000", out _));
            SimHarness.StepTicks(sim, 25);
        }

        Assert.Equal(2, sim.GetAliveUnitCount(FactionId.Player));
        Assert.True(sim.IsUnitPopulationFull(FactionId.Player));
        Assert.False(sim.IsUnitPopulationFull(FactionId.Enemy));

        // Let spawn protection expire, then kill one unit: the query used by
        // the HUD must drop below the cap so the full warning clears at once.
        SimHarness.StepTicks(sim, 40);
        var units = sim.Units.Where(unit => unit.Owner == FactionId.Player).ToArray();
        Assert.Equal(2, units.Length);
        sim.ApplySpellDamage(units[0], units[1], 100_000);
        Assert.Equal(1, sim.GetAliveUnitCount(FactionId.Player));
        Assert.False(sim.IsUnitPopulationFull(FactionId.Player));

        // Zero disables the cap entirely (legacy slices).
        var uncapped = new BattleSimulation(
            Profile.WithSlice(Profile.Slice with
            {
                ProductionRules = Profile.Slice.ProductionRules! with { MaxAliveUnits = 0 },
            }),
            seed: 7,
            enableAi: false);
        Assert.Equal(0, uncapped.GetMaxAliveUnits(FactionId.Player));
        Assert.False(uncapped.IsUnitPopulationFull(FactionId.Player));
    }
}
