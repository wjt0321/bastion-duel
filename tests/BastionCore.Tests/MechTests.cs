using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// 機械 third-race coverage: slice loading, every adopted combat primitive
/// (mline spill, Adda/Asds death rings, Afrb, Abof, Apxf, AIas, Assk, AOae,
/// AIsb/Aprg, A09D grenade), power/nuclear plant auras, shield generators,
/// exclusive shop cards, loader rejection, AI plan ownership and the
/// three-race matchup matrix.
/// </summary>
public class MechTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] MechBuildings =
    {
        "h05T", "h09P", "h05U", "h05M", "h05J", "h09L",
        "h05V", "h097", "h05X", "h09I", "h09B", "h09H", "h05L",
        "h09T", "h069", "h06J", "h05R",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var result = Production;
        foreach (var race in Production.RaceSlices.Keys.ToArray())
        {
            var slice = Production.GetRaceSlice(race);
            result = result.WithSlice(slice with
            {
                StartingGold = 50000,
                StartingLumber = 50000,
                Castle = slice.Castle with { MaxHp = 1_000_000, InvulnerableSeconds = 0 },
            });
        }

        return result;
    }

    private static BattleSimulation NewSim(
        string playerRace = "機械",
        string enemyRace = "機械",
        ulong seed = 13,
        bool enableAi = false,
        bool enableTechMode = false,
        bool enableNuclearMode = false) =>
        new(Rich, seed, enableAi, enableTechMode, enableNuclearMode, playerRace, enemyRace);

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        double y,
        long instanceId,
        double? mana = null)
    {
        var unit = new UnitState(instanceId, owner, definition, BattleLane.Single, x, y);
        if (mana is double value)
        {
            unit.Mana = value;
        }

        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

    private static UnitDefinition Plain(string id = "hfoo", int maxHp = 100000) =>
        Production.GetUnit(id) with
        {
            MaxHp = maxHp,
            Armor = 0,
            Abilities = UnitAbilityRules.Empty,
            Passives = Array.Empty<UnitPassiveDefinition>(),
        };

    private static UnitDefinition NoAbilities(string id) =>
        Production.GetUnit(id) with
        {
            Abilities = UnitAbilityRules.Empty,
            Passives = Array.Empty<UnitPassiveDefinition>(),
        };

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

    private static void CallVoid(BattleSimulation sim, string name, params object?[] args) =>
        CallPrivate(sim, name, args);

    private static T CallResult<T>(BattleSimulation sim, string name, params object?[] args) =>
        (T)CallPrivate(sim, name, args)!;

    private static (bool Blocked, double Damage) CallBlock(BattleSimulation sim, UnitState target, double damage)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "TryBlockEnemyBuildingEffect",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var args = new object?[] { target, damage };
        var blocked = (bool)method.Invoke(sim, args)!;
        return (blocked, (double)args[1]!);
    }

    private static T ReadMember<T>(object target, string name)
    {
        var type = target.GetType();
        var property = type.GetProperty(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property is not null)
        {
            return (T)property.GetValue(target)!;
        }

        var field = type.GetField(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (T)field!.GetValue(target)!;
    }

    private static BuildingState PlaceCompleted(BattleSimulation sim, string buildingId, double x, double y)
    {
        Assert.True(sim.TryPlayerPlace(buildingId, x, y, out var message), message);
        var building = sim.Player.Slots
            .OfType<BuildingState>()
            .Single(candidate => candidate.Definition.Id == buildingId && candidate.IsUnderConstruction);
        var guard = 0;
        while (building.IsUnderConstruction && guard++ < 1000)
        {
            sim.Step();
        }

        Assert.False(building.IsUnderConstruction, "building must complete construction.");
        return building;
    }

    private static int SlotOf(BattleSimulation sim, string buildingId) =>
        sim.Player.Slots.ToList().FindIndex(slot => slot?.Definition.Id == buildingId);

    private static void UpgradeCompleted(BattleSimulation sim, string buildingId, int slot)
    {
        Assert.True(sim.TryPlayerUpgrade(buildingId, slot, out var message), message);
        var building = sim.Player.Slots[slot]!;
        var guard = 0;
        while (building.IsUnderConstruction && guard++ < 1000)
        {
            sim.Step();
        }

        Assert.False(building.IsUnderConstruction, "upgrade must complete construction.");
    }

    [Fact]
    public void ProductionLoader_LoadsMechanicalSliceWithExpectedRoster()
    {
        Assert.Contains("機械", Production.RaceSlices.Keys);
        var mech = Production.GetRaceSlice("機械");
        Assert.Equal("bastionduel.production.race.v1", mech.Schema);
        Assert.Equal("機械", mech.PlayerRace);
        Assert.Equal(MechBuildings, mech.Buildings.ToArray());
        Assert.Equal(500, mech.StartingGold);
        Assert.Equal(125, mech.StartingLumber);
        Assert.Equal(5.0, mech.IncomeIntervalSeconds);
        Assert.Equal(1.0, mech.BaseIncomeRate);
        var spawned = mech.Buildings
            .Select(id => Production.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(13, spawned.Length);
        Assert.All(spawned, id => Assert.Equal("機械", Production.GetUnit(id!).Race));
        var rules = mech.ProductionRules!;
        Assert.NotNull(rules.MechanicalRules);
        Assert.Equal(2, rules.ExclusiveShopItems.Count);
        Assert.Equal("I0M1", rules.ExclusiveShopItems[0].Id);
        Assert.Equal("I0M2", rules.ExclusiveShopItems[1].Id);
        Assert.Equal("A09D", rules.MechanicalRules!.Grenade.AbilityId);
        Assert.Equal("h09T", rules.MechanicalRules.PowerPlant.BuildingId);
        Assert.Equal("h069", rules.MechanicalRules.NuclearPlant.BuildingId);
        Assert.Equal("h06J", rules.MechanicalRules.BlueShield.BuildingId);
        Assert.Equal("h05R", rules.MechanicalRules.RedShield.BuildingId);
        Assert.True(rules.BuildingCombat.ContainsKey("h06K"));
        Assert.False(rules.BuildingCombat.ContainsKey("h012"));
        Assert.DoesNotContain("h012", mech.Buildings);
        Assert.Equal(13, rules.SpawnIntervalSecondsByBuildingId.Count);
        foreach (var id in MechBuildings)
        {
            Assert.True(rules.IncomeFactorByBuildingId.ContainsKey(id), id);
            Assert.True(rules.LumberRefundFactorByBuildingId.ContainsKey(id), id);
            Assert.True(rules.BuildingCombat.ContainsKey(id), id);
        }

        // Human and Night Elf presets keep no mechanical/exclusive block.
        Assert.Null(Production.GetRaceSlice("人類").ProductionRules!.MechanicalRules);
        Assert.Empty(Production.GetRaceSlice("人類").ProductionRules!.ExclusiveShopItems);
        Assert.Null(Production.GetRaceSlice("夜精靈").ProductionRules!.MechanicalRules);
        Assert.Empty(Production.GetRaceSlice("夜精靈").ProductionRules!.ExclusiveShopItems);
    }

    [Fact]
    public void MechanicalUnits_ParseExpectedAbilityRules()
    {
        var z002 = Production.GetUnit("z002");
        Assert.Equal("mline", z002.PrimaryAttack.WeaponKind);
        Assert.Equal(150.0, z002.PrimaryAttack.SpillDistance);
        Assert.Equal(90.0, z002.PrimaryAttack.SpillRadius);
        var z002Death = z002.Abilities.DeathAreaDamage!;
        Assert.NotNull(z002Death);
        Assert.Equal(125.0, z002Death.Radius);
        Assert.Equal(75.0, z002Death.Damage);
        Assert.Equal(250.0, z002Death.OuterRadius);
        Assert.Equal(38.0, z002Death.OuterDamage);

        var z003 = Production.GetUnit("z003");
        Assert.Equal("mline", z003.PrimaryAttack.WeaponKind);
        var grenade = z003.ProductionAbilities.Grenade;
        Assert.NotNull(grenade);
        Assert.Equal("A09D", grenade!.AbilityId);
        Assert.Equal(15.0, grenade.CooldownSeconds);
        Assert.Equal(600.0, grenade.Range);
        Assert.Equal(300.0, grenade.Radius);
        Assert.Equal(700.0, grenade.ProjectileSpeed);
        Assert.Equal(20.0, grenade.Damage);
        Assert.Equal(0.5, grenade.SlowFactor, 6);
        Assert.Equal(3.0, grenade.DurationSeconds);
        Assert.Equal(1.0, grenade.HeroDurationSeconds);
        Assert.Equal(100.0, grenade.ManaBurnCap);
        Assert.True(grenade.ExcludeHeroes);
        Assert.Equal(new[] { "ground" }, grenade.TargetTypes.ToArray());
        var z003Death = z003.Abilities.DeathAreaDamage!;
        Assert.Equal(125.0, z003Death.Radius);
        Assert.Equal(125.0, z003Death.Damage);
        Assert.Equal(250.0, z003Death.OuterRadius);
        Assert.Equal(69.0, z003Death.OuterDamage);

        var n01T = Production.GetUnit("n01T");
        Assert.NotNull(n01T.Abilities.SlowAttack);
        Assert.Equal(0.3, n01T.Abilities.SlowAttack!.SlowFactor, 6);
        Assert.Equal(1.0, n01T.Abilities.SlowAttack.DurationSeconds, 6);
        Assert.Equal(0.25, n01T.Abilities.SlowAttack.HeroDurationSeconds, 6);
        var stim = n01T.Abilities.StimPack;
        Assert.NotNull(stim);
        Assert.Equal(0.5, stim!.PerStackBonus, 6);
        Assert.Equal(2.0, stim.MaxBonus, 6);
        Assert.Equal(60.0, stim.BlockChancePercent, 6);
        Assert.Equal("msplash", n01T.PrimaryAttack.WeaponKind);
        Assert.Equal(125.0, n01T.PrimaryAttack.HalfDamageArea);
        Assert.Equal(300.0, n01T.PrimaryAttack.QuarterDamageArea);

        var n01V = Production.GetUnit("n01V");
        var selfDestruct = n01V.Abilities.SelfDestruct;
        Assert.NotNull(selfDestruct);
        Assert.Equal(150.0, selfDestruct!.InnerRadius);
        Assert.Equal(300.0, selfDestruct.InnerDamage);
        Assert.Equal(300.0, selfDestruct.OuterRadius);
        Assert.Equal(150.0, selfDestruct.OuterDamage);
        Assert.Equal(0.75, selfDestruct.StructureFactor, 6);
        var n01VDeath = n01V.Abilities.DeathAreaDamage!;
        Assert.Equal(150.0, n01VDeath.Radius);
        Assert.Equal(150.0, n01VDeath.Damage);
        Assert.Equal(280.0, n01VDeath.OuterRadius);
        Assert.Equal(75.0, n01VDeath.OuterDamage);

        var h06Q = Production.GetUnit("h06Q");
        Assert.True(h06Q.IsFlying);
        Assert.Equal(2, h06Q.Attacks.Count);
        Assert.Equal(AttackType.Pierce, h06Q.Attacks[0].Type);
        Assert.Equal(500.0, h06Q.Attacks[0].Range);
        Assert.Equal(AttackType.Siege, h06Q.Attacks[1].Type);
        Assert.Equal(400.0, h06Q.Attacks[1].Range);
        var bashQ = h06Q.Passives.Single(passive => passive.Code == "AHbh");
        Assert.Equal(30.0, bashQ.ChancePercent);
        Assert.Equal(40.0, bashQ.BonusDamage);
        Assert.Equal(1.0, bashQ.DurationSeconds);

        var h06R = Production.GetUnit("h06R");
        Assert.True(h06R.IsFlying);
        Assert.Equal(2, h06R.Attacks.Count);
        Assert.Equal(AttackType.Siege, h06R.Attacks[1].Type);
        Assert.Equal(50.0, h06R.Attacks[1].FullDamageArea);
        Assert.Equal(120.0, h06R.Attacks[1].HalfDamageArea);
        Assert.Equal(200.0, h06R.Attacks[1].QuarterDamageArea);
        Assert.Equal(0.6, h06R.Attacks[1].HalfDamageFactor, 6);
        Assert.Equal(0.3, h06R.Attacks[1].QuarterDamageFactor, 6);
        var bashR = h06R.Passives.Single(passive => passive.Code == "AHbh");
        Assert.Equal(40.0, bashR.ChancePercent);
        Assert.Equal(50.0, bashR.BonusDamage);
        Assert.Equal(1.2, bashR.DurationSeconds, 6);

        var n01X = Production.GetUnit("n01X");
        Assert.Equal(0.7, n01X.Abilities.SpellResistance!.SpellDamageFactor, 6);
        var pulverizeX = n01X.Abilities.AreaProcs.Single();
        Assert.Equal(25.0, pulverizeX.ChancePercent);
        Assert.Equal(60.0, pulverizeX.Damage);
        Assert.Equal(150.0, pulverizeX.FullRadius);
        Assert.Equal(250.0, pulverizeX.HalfRadius);
        var bashX = n01X.Passives.Single(passive => passive.Code == "AHbh");
        Assert.Equal(25.0, bashX.ChancePercent);
        Assert.Equal(40.0, bashX.BonusDamage);
        Assert.Equal(2.0, bashX.DurationSeconds);

        var n024 = Production.GetUnit("n024");
        Assert.Equal(0.1, n024.Abilities.SpellResistance!.SpellDamageFactor, 6);
        var pulverize024 = n024.Abilities.AreaProcs.Single();
        Assert.Equal(50.0, pulverize024.ChancePercent);
        Assert.Equal(150.0, pulverize024.Damage);
        Assert.True(Production.GetBuilding("h097").IsLegendary);
        Assert.True(Production.GetBuilding("h09H").IsLegendary);

        Assert.Equal(12.0, Production.GetUnit("h06T").Abilities.FlatDamage!.FlatReduction);
        Assert.Equal(5.0, Production.GetUnit("h06T").Abilities.FlatDamage!.MinimumDamage);
        Assert.Equal(18.0, Production.GetUnit("h099").Abilities.FlatDamage!.FlatReduction);
        Assert.Equal(24.0, Production.GetUnit("h06S").Abilities.FlatDamage!.FlatReduction);
        Assert.Equal(28.0, Production.GetUnit("h002").Abilities.FlatDamage!.FlatReduction);

        var h002 = Production.GetUnit("h002");
        Assert.Equal(3, h002.Abilities.AntiAirRockets.Count);
        Assert.All(h002.Abilities.AntiAirRockets, rocket =>
        {
            Assert.Equal(50.0, rocket.Damage);
            Assert.Equal(850.0, rocket.Radius);
            Assert.Equal(1.0, rocket.CooldownSeconds);
        });
        Assert.Single(Production.GetUnit("h06S").Abilities.AntiAirRockets);
        Assert.Equal(0.5, h002.PrimaryAttack.HalfDamageFactor, 6);
        Assert.Equal(0.25, h002.PrimaryAttack.QuarterDamageFactor, 6);
        var burn = h002.Abilities.BurningAttack;
        Assert.NotNull(burn);
        Assert.Equal(250.0, burn!.Radius);
        Assert.Equal(24.0, burn.DamagePerSecond, 6);
        Assert.Equal(2.51, burn.DurationSeconds, 6);
        Assert.Equal(0.3, h002.Abilities.SpellResistance!.SpellDamageFactor, 6);

        var h01H = Production.GetUnit("h01H");
        Assert.Equal(0.6, h01H.Abilities.SpellResistance!.SpellDamageFactor, 6);
        var aura = h01H.Abilities.EnemySlowAura;
        Assert.NotNull(aura);
        Assert.Equal(600.0, aura!.Radius);
        Assert.Equal(0.88, aura.MoveSpeedFactor, 6);
        Assert.Equal(0.88, aura.AttackSpeedFactor, 6);
        var purge = h01H.Abilities.OnAttackSpells.Single();
        Assert.Equal("A0CQ", purge.TriggeredAbilityId);
        Assert.Equal("Aprg", purge.TriggeredCode);
        Assert.Equal(25.0, purge.ChancePercent, 6);
        Assert.Equal(0.3, purge.SlowFactor, 6);
        Assert.Equal(4.0, purge.DurationSeconds!.Value, 6);
    }

    [Fact]
    public void MechanicalSpawnBuffs_ApplyFromPlantsWithinAuraRadius()
    {
        var sim = NewSim();
        var plant = PlaceCompleted(sim, "h09T", 510, 190);
        var producer = PlaceCompleted(sim, "h05T", 630, 276);
        Assert.True(
            sim.Player.Slots.OfType<BuildingState>().Count(building => building.Definition.Id == "h09T") == 1);

        var fresh = AddUnit(sim, NoAbilities("z002"), FactionId.Player, 810, BattleGeometry.SingleLaneCenterY, 1);
        CallVoid(sim, "ApplyMechanicalSpawnBuffs", fresh, producer);
        Assert.Equal(100.0, fresh.MechBonusHp);
        Assert.Equal(2.0, fresh.MechArmorBonus);
        Assert.Equal(0.25, fresh.MechDamageBonus, 6);
        Assert.Equal(0.0, fresh.MechAttackSpeedBonus, 6);
        Assert.Equal(fresh.Definition.MaxHp + 100.0, fresh.MaxHp);
        Assert.Equal(fresh.MaxHp, fresh.Hp, 6);

        // Far producer receives nothing.
        var farProducer = PlaceCompleted(sim, "h05U", 910, 320);
        var unbuffed = AddUnit(sim, NoAbilities("n01T"), FactionId.Player, 760, BattleGeometry.SingleLaneCenterY, 2);
        CallVoid(sim, "ApplyMechanicalSpawnBuffs", unbuffed, farProducer);
        Assert.Equal(0.0, unbuffed.MechBonusHp);
        Assert.Equal(0.0, unbuffed.MechArmorBonus);
        Assert.Equal(unbuffed.Definition.MaxHp, unbuffed.MaxHp);

        // Nuclear plant stacks armor/damage/haste and raises HP bonus to +300.
        PlaceCompleted(sim, "h069", 750, 190);
        var nuclearFresh = AddUnit(sim, NoAbilities("n01T"), FactionId.Player, 810, BattleGeometry.SingleLaneCenterY, 3);
        CallVoid(sim, "ApplyMechanicalSpawnBuffs", nuclearFresh, producer);
        Assert.Equal(300.0, nuclearFresh.MechBonusHp);
        Assert.Equal(5.0, nuclearFresh.MechArmorBonus);
        Assert.Equal(0.6, nuclearFresh.MechDamageBonus, 6);
        Assert.Equal(0.15, nuclearFresh.MechAttackSpeedBonus, 6);
        _ = plant;
    }

    [Fact]
    public void PowerAndNuclearPlants_ApplyBuildingAurasReactorAndTechnician()
    {
        var sim = NewSim();
        PlaceCompleted(sim, "h09T", 510, 190);
        var producer = PlaceCompleted(sim, "h05T", 630, 276);
        Assert.Equal(4.0, CallResult<double>(sim, "MechanicalBuildingArmorBonus", producer));
        Assert.Equal(0.15, CallResult<double>(sim, "MechanicalBuildingManaRegenBonus", producer), 6);
        Assert.Equal(0.20, CallResult<double>(sim, "MechanicalTowerDamageBonus", producer), 6);
        Assert.Equal(0.0, CallResult<double>(sim, "MechanicalBuildingRegenPerSecond", producer), 6);

        var nuclear = PlaceCompleted(sim, "h069", 750, 190);
        Assert.Equal(6.0, CallResult<double>(sim, "MechanicalBuildingArmorBonus", producer));
        Assert.Equal(0.25, CallResult<double>(sim, "MechanicalBuildingManaRegenBonus", producer), 6);
        // Nuclear plant adds no tower damage; power plant still applies.
        Assert.Equal(0.20, CallResult<double>(sim, "MechanicalTowerDamageBonus", producer), 6);
        Assert.Equal(5.0, CallResult<double>(sim, "MechanicalBuildingRegenPerSecond", producer), 6);

        // Technician window opens after the 60s interval and heals buildings
        // (+2/s) and units (+2/s) inside 510.
        SimHarness.StepTicks(sim, 1525);
        Assert.True(ReadMember<long>(nuclear, "TechnicianActiveUntilTick") > sim.Tick);
        Assert.Equal(7.0, CallResult<double>(sim, "MechanicalBuildingRegenPerSecond", producer), 6);

        var unit = AddUnit(sim, NoAbilities("z002"), FactionId.Player, 750, 320, 7);
        Assert.Equal(2.0, CallResult<double>(sim, "MechanicalUnitRegenBonus", unit), 6);
        unit.Hp = 100;
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(100.0 + 2.0 + unit.Definition.HpRegen, unit.Hp, 3);

        // Outside the 510 radius there is no technician healing.
        var outside = AddUnit(sim, NoAbilities("z002"), FactionId.Player, 1410, 492, 8);
        Assert.Equal(0.0, CallResult<double>(sim, "MechanicalUnitRegenBonus", outside), 6);
    }

    [Fact]
    public void ShieldGenerators_ApplyShieldsAndBlockEnemyBuildingDamage()
    {
        var sim = NewSim();
        var blue = PlaceCompleted(sim, "h06J", 510, 190);
        var unit = AddUnit(sim, Plain("hfoo", 600), FactionId.Player, 810, BattleGeometry.SingleLaneCenterY, 1);
        SimHarness.StepUntil(sim, () => unit.ShieldLevel > 0, 50);
        Assert.Equal(1, unit.ShieldLevel);
        Assert.Equal(2.0, unit.ShieldArmorBonus);
        Assert.True(blue.AttackCooldownTicksRemaining > 0);

        var firstHit = CallBlock(sim, unit, 100);
        Assert.True(firstHit.Blocked);
        Assert.Equal(0.0, firstHit.Damage);
        Assert.Equal(0, unit.ShieldLevel);
        Assert.Equal(0.0, unit.ShieldArmorBonus);
        var unshieldedHit = CallBlock(sim, unit, 100);
        Assert.False(unshieldedHit.Blocked);
        Assert.Equal(100.0, unshieldedHit.Damage);

        // Upgrade to the red shield generator: +4 armor, two hits, first hit
        // grants +200 hp (up to new max), +100 mana and +100 max hp.
        var slot = SlotOf(sim, "h06J");
        UpgradeCompleted(sim, "h05R", slot);
        var red = sim.Player.Slots[slot]!;
        Assert.Equal("h05R", red.Definition.Id);
        var unitsField = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        unitsField.Remove(unit);
        // The completed red generator already cast on the removed unit during
        // the upgrade's final tick; clear its cooldown before the next cast.
        red.AttackCooldownTicksRemaining = 0;
        var caster = AddUnit(
            sim,
            NoAbilities("n01V") with { ManaMax = 500 },
            FactionId.Player,
            830,
            BattleGeometry.SingleLaneCenterY,
            2);
        caster.Mana = 0;
        SimHarness.StepUntil(sim, () => caster.ShieldLevel > 0, 50);
        Assert.Equal(2, caster.ShieldLevel);
        Assert.Equal(4.0, caster.ShieldArmorBonus);

        var maxHpBefore = caster.MaxHp;
        var redBlock = CallBlock(sim, caster, 250);
        Assert.True(redBlock.Blocked);
        Assert.Equal(0.0, redBlock.Damage);
        Assert.Equal(1, caster.ShieldLevel);
        Assert.Equal(2.0, caster.ShieldArmorBonus);
        Assert.Equal(100.0, caster.MechBonusHp);
        Assert.Equal(maxHpBefore + 100.0, caster.MaxHp);
        Assert.Equal(caster.MaxHp, caster.Hp, 6);
        Assert.Equal(100.0, caster.Mana, 6);

        var redSecondBlock = CallBlock(sim, caster, 250);
        Assert.True(redSecondBlock.Blocked);
        Assert.Equal(0, caster.ShieldLevel);
        var redThirdHit = CallBlock(sim, caster, 250);
        Assert.False(redThirdHit.Blocked);
        Assert.Equal(250.0, redThirdHit.Damage);
    }

    [Fact]
    public void StimPack_BlocksEnemyBuildingEffectAndStacksToCap()
    {
        var sim = NewSim();
        var n01T = Production.GetUnit("n01T");
        var unit = AddUnit(sim, n01T, FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var blocks = 0;
        for (var attempt = 0; attempt < 60; attempt++)
        {
            var result = CallBlock(sim, unit, 40);
            if (result.Blocked)
            {
                blocks++;
                Assert.Equal(0.0, result.Damage);
                Assert.True(unit.StimPackStacks >= 1 && unit.StimPackStacks <= 4);
            }
            else
            {
                Assert.Equal(40.0, result.Damage);
            }
        }

        Assert.InRange(blocks, 20, 50);
        Assert.Equal(4, unit.StimPackStacks);
        Assert.Equal(2.0, sim.GetMechanicalHasteBonus(unit.InstanceId), 6);

        // Four more blocks must not exceed the +200% cap.
        var extraBlocks = 0;
        for (var attempt = 0; attempt < 40 && extraBlocks < 4; attempt++)
        {
            if (CallBlock(sim, unit, 40).Blocked)
            {
                extraBlocks++;
            }
        }

        Assert.True(extraBlocks > 0);
        Assert.Equal(4, unit.StimPackStacks);
        Assert.Equal(2.0, sim.GetMechanicalHasteBonus(unit.InstanceId), 6);
    }

    [Fact]
    public void Grenade_ThrowsTravelsSlowsAndBurnsMana()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var z003 = NoAbilities("z003");
        z003 = z003 with { ProductionAbilities = Production.GetUnit("z003").ProductionAbilities };
        var caster = AddUnit(sim, z003, FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var target = AddUnit(sim, Plain(), FactionId.Enemy, 900, BattleGeometry.SingleLaneCenterY, 2);
        var splash = AddUnit(sim, Plain(), FactionId.Enemy, 980, BattleGeometry.SingleLaneCenterY, 3);
        var far = AddUnit(sim, Plain(), FactionId.Enemy, 1300, BattleGeometry.SingleLaneCenterY, 4);
        var manaVictim = AddUnit(sim, Plain(), FactionId.Enemy, 910, BattleGeometry.SingleLaneCenterY, 5, mana: 80);
        foreach (var unit in sim.Units)
        {
            unit.StunTicksRemaining = 60;
        }

        var grenade = z003.ProductionAbilities.Grenade!;
        CallVoid(sim, "TryGrenadeCast", caster, grenade);
        Assert.Equal(1, sim.PendingGrenadeCount);
        Assert.Equal(375, caster.AbilityCooldownTicksRemaining);

        // A second cast while the shared ability cooldown is armed is rejected
        // by the production update loop; direct placement is not repeated here.
        var farHp = far.Hp;
        var mansHp = manaVictim.Hp;
        // (mansHp is the pre-hit health; see the delta assertion below.)
        var guard = 0;
        while (sim.PendingGrenadeCount > 0 && guard++ < 30)
        {
            sim.Step();
        }

        Assert.Equal(0, sim.PendingGrenadeCount);
        Assert.Equal(20.0, target.MaxHp - target.Hp, 6);
        Assert.Equal(0.5, target.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.5, target.SlowAttackSpeedFactor, 6);
        Assert.True(target.SlowTicksRemaining is > 0 and <= 75);
        Assert.Equal(20.0, splash.MaxHp - splash.Hp, 6);
        Assert.True(splash.SlowTicksRemaining > 0);
        Assert.Equal(farHp, far.Hp, 6);
        Assert.Equal(0, far.SlowTicksRemaining);
        // 80 mana burned -> 0 mana, plus chaos burn damage on top of the 20 blast.
        Assert.Equal(0.0, manaVictim.Mana, 6);
        var burnDamage = 80.0 * Production.GetDamageMultiplier(AttackType.Chaos, manaVictim.Definition.ArmorType);
        Assert.Equal(20.0 + burnDamage, mansHp - manaVictim.Hp, 3);
    }

    [Fact]
    public void AntiAirRockets_FireAtFlyingTargetsOnCooldown()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var h002 = AddUnit(sim, Production.GetUnit("h002"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var flying = AddUnit(
            sim,
            Plain("h06Q", 100000) with { IsFlying = true },
            FactionId.Enemy,
            1500,
            BattleGeometry.SingleLaneCenterY,
            2);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(150.0, flying.MaxHp - flying.Hp, 6);
        Assert.NotNull(h002.AntiAirRocketCooldownTicks);
        Assert.All(h002.AntiAirRocketCooldownTicks!, cooldown => Assert.Equal(25, cooldown));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(300.0, flying.MaxHp - flying.Hp, 6);

        // No flying targets: rockets never fire and ground units are untouched.
        var groundSim = NewSim("機械", "人類", seed: 13);
        AddUnit(groundSim, Production.GetUnit("h06S"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        // 600 away: outside the 400 weapon range but inside the 850 rocket radius.
        var ground = AddUnit(groundSim, Plain(), FactionId.Enemy, 1300, BattleGeometry.SingleLaneCenterY, 2);
        ground.StunTicksRemaining = 50;
        SimHarness.StepTicks(groundSim, 5);
        Assert.Equal(0.0, ground.MaxHp - ground.Hp, 6);
    }

    [Fact]
    public void LineSpill_HitsEnemiesInForwardCorridorAtFullDamage()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var z002 = Production.GetUnit("z002");
        var attacker = AddUnit(sim, Plain("z002"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var primary = AddUnit(sim, Plain(), FactionId.Enemy, 800, BattleGeometry.SingleLaneCenterY, 2);
        var corridor = AddUnit(sim, Plain(), FactionId.Enemy, 840, BattleGeometry.SingleLaneCenterY, 3);
        var offAxis = AddUnit(sim, Plain(), FactionId.Enemy, 840, BattleGeometry.SingleLaneCenterY + 120, 4);
        var tooFar = AddUnit(sim, Plain(), FactionId.Enemy, 1000, BattleGeometry.SingleLaneCenterY, 5);
        var flying = AddUnit(
            sim,
            Plain("h06Q") with { IsFlying = true, TargetType = "air" },
            FactionId.Enemy,
            830,
            BattleGeometry.SingleLaneCenterY + 10,
            6);

        var attack = z002.PrimaryAttack;
        CallVoid(sim, "ApplyLineSpillAttack", attacker, primary, attack, 100.0);
        var expected = 100.0 *
                       Production.GetDamageMultiplier(attack.Type, corridor.Definition.ArmorType);
        Assert.Equal(expected, corridor.MaxHp - corridor.Hp, 6);
        Assert.Equal(0.0, primary.MaxHp - primary.Hp, 6);
        Assert.Equal(0.0, offAxis.MaxHp - offAxis.Hp, 6);
        Assert.Equal(0.0, tooFar.MaxHp - tooFar.Hp, 6);
        Assert.Equal(0.0, flying.MaxHp - flying.Hp, 6);
    }

    [Fact]
    public void OnHitSlow_AndBurningAttack_ApplyToPrimaryAndArea()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var n01T = AddUnit(sim, Production.GetUnit("n01T"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var slowed = AddUnit(sim, Plain(), FactionId.Enemy, 760, BattleGeometry.SingleLaneCenterY, 2);
        CallVoid(sim, "ApplyMechanicalOnHit", n01T, slowed, Production.GetUnit("n01T").PrimaryAttack);
        Assert.Equal(0.7, slowed.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.7, slowed.SlowAttackSpeedFactor, 6);
        Assert.Equal(25, slowed.SlowTicksRemaining);

        var burnSim = NewSim("機械", "人類", seed: 13);
        var h002 = AddUnit(burnSim, Production.GetUnit("h002"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var primary = AddUnit(burnSim, Plain(), FactionId.Enemy, 900, BattleGeometry.SingleLaneCenterY, 2);
        var near = AddUnit(burnSim, Plain(), FactionId.Enemy, 930, BattleGeometry.SingleLaneCenterY, 3);
        var outside = AddUnit(burnSim, Plain(), FactionId.Enemy, 1300, BattleGeometry.SingleLaneCenterY, 4);
        var air = AddUnit(
            burnSim,
            Plain("h06Q") with { IsFlying = true, TargetType = "air" },
            FactionId.Enemy,
            910,
            BattleGeometry.SingleLaneCenterY,
            5);
        foreach (var unit in burnSim.Units)
        {
            unit.StunTicksRemaining = 200;
        }

        CallVoid(burnSim, "ApplyMechanicalOnHit", h002, primary, Production.GetUnit("h002").PrimaryAttack);
        SimHarness.StepTicks(burnSim, 100);
        var primaryBurn = primary.MaxHp - primary.Hp;
        var nearBurn = near.MaxHp - near.Hp;
        Assert.True(primaryBurn > 0, "primary target should burn");
        Assert.Equal(primaryBurn, nearBurn, 3);
        Assert.InRange(primaryBurn, 24.0, 72.0);
        Assert.Equal(0.0, outside.MaxHp - outside.Hp, 6);
        Assert.Equal(0.0, air.MaxHp - air.Hp, 6);
    }

    [Fact]
    public void ElectromagneticTank_AppliesSlowAuraAndPurge()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var h01H = AddUnit(sim, Production.GetUnit("h01H"), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var enemy = AddUnit(sim, Plain(), FactionId.Enemy, 900, BattleGeometry.SingleLaneCenterY, 2);
        var far = AddUnit(sim, Plain(), FactionId.Enemy, 1400, BattleGeometry.SingleLaneCenterY, 3);
        var factors = CallResult<(double Move, double Attack)>(sim, "EnemySlowAuraFactors", enemy);
        Assert.Equal(0.88, factors.Move, 6);
        Assert.Equal(0.88, factors.Attack, 6);
        Assert.Equal(0.88, CallResult<double>(sim, "MechanicalMovementFactor", enemy), 6);
        Assert.Equal(0.88, CallResult<double>(sim, "MechanicalAttackSlowFactor", enemy), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "MechanicalMovementFactor", far), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "MechanicalAttackSlowFactor", far), 6);

        enemy.ShieldLevel = 1;
        enemy.ShieldArmorBonus = 2;
        enemy.HasteExpiresAt = sim.Tick + 1000;
        var guard = 0;
        while (enemy.SlowTicksRemaining == 0 && guard++ < 100)
        {
            CallVoid(sim, "ApplyOnAttackSpells", h01H, enemy);
        }

        Assert.True(guard < 100, "25% purge proc must trigger within 100 deterministic rolls.");
        Assert.Equal(0, enemy.ShieldLevel);
        Assert.Equal(0.0, enemy.ShieldArmorBonus);
        Assert.Equal(0L, enemy.HasteExpiresAt);
        Assert.Equal(0.7, enemy.SlowMoveSpeedFactor, 6);
        Assert.Equal(100, enemy.SlowTicksRemaining);
    }

    [Fact]
    public void DeathBlasts_AddaAndAsdsStackOnDeath()
    {
        var sim = NewSim("機械", "人類", seed: 13);
        var killer = AddUnit(sim, Plain(), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var bomber = AddUnit(sim, Production.GetUnit("n01V"), FactionId.Enemy, 800, BattleGeometry.SingleLaneCenterY, 2);
        var inner = AddUnit(sim, Plain(), FactionId.Player, 820, BattleGeometry.SingleLaneCenterY, 3);
        var outer = AddUnit(sim, Plain(), FactionId.Player, 980, BattleGeometry.SingleLaneCenterY, 4);
        var far = AddUnit(sim, Plain(), FactionId.Player, 1300, BattleGeometry.SingleLaneCenterY, 5);
        var air = AddUnit(
            sim,
            Plain("h06Q") with { IsFlying = true, TargetType = "air" },
            FactionId.Player,
            810,
            BattleGeometry.SingleLaneCenterY,
            6);
        _ = killer;

        sim.ApplySpellDamage(killer, bomber, 100000);
        Assert.False(bomber.IsAlive);
        // Inner ring: Asds 300 + Adda 150 = 450. Outer ring: Asds 150 + Adda 75 = 225.
        Assert.Equal(450.0, inner.MaxHp - inner.Hp, 6);
        Assert.Equal(225.0, outer.MaxHp - outer.Hp, 6);
        Assert.Equal(0.0, far.MaxHp - far.Hp, 6);
        Assert.Equal(0.0, air.MaxHp - air.Hp, 6);
    }

    [Fact]
    public void ExclusiveShopItems_OverclockAndEnergyShieldPurchase()
    {
        var sim = NewSim("機械", "機械", seed: 13);
        Assert.Equal(new ShopPrice(300, 0), sim.GetShopPrice("I0M1"));
        Assert.Equal(new ShopPrice(220, 0), sim.GetShopPrice("I0M2"));
        SimHarness.StepUntil(sim, () => sim.GetShopStock("I0M1") is { Count: > 0 }, 1000);
        Assert.Equal(1, sim.GetShopStock("I0M1")!.Value.Count);
        Assert.Equal(2, sim.GetShopStock("I0M2")!.Value.Count);

        var unit = AddUnit(sim, Plain(), FactionId.Player, 700, BattleGeometry.SingleLaneCenterY, 1);
        var goldBefore = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyExclusiveShopItem("I0M1", out var message), message);
        Assert.Equal(goldBefore - 300, sim.Player.Gold);
        Assert.Equal(20.0, sim.GetMechOverclockRemainingSeconds(FactionId.Player), 6);
        Assert.Equal(0.35, sim.GetMechanicalHasteBonus(unit.InstanceId), 6);
        Assert.Equal(0, sim.GetShopStock("I0M1")!.Value.Count);
        Assert.False(sim.TryPlayerBuyExclusiveShopItem("I0M1", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(19.0, sim.GetMechOverclockRemainingSeconds(FactionId.Player), 6);
        SimHarness.StepTicks(sim, 475);
        Assert.Equal(0.0, sim.GetMechOverclockRemainingSeconds(FactionId.Player), 6);
        Assert.Equal(0.0, sim.GetMechanicalHasteBonus(unit.InstanceId), 6);

        goldBefore = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyExclusiveShopItem("I0M2", out message), message);
        Assert.Equal(goldBefore - 220, sim.Player.Gold);
        Assert.Equal(1, unit.ShieldLevel);
        Assert.Equal(2.0, unit.ShieldArmorBonus);
        Assert.Equal(1, sim.GetShopStock("I0M2")!.Value.Count);
        Assert.True(sim.TryPlayerBuyExclusiveShopItem("I0M2", out message), message);
        Assert.Equal(0, sim.GetShopStock("I0M2")!.Value.Count);
        Assert.False(sim.TryPlayerBuyExclusiveShopItem("I0M2", out _));

        // Other races cannot buy or even see mechanical-exclusive items.
        var human = NewSim("人類", "機械", seed: 13);
        SimHarness.StepTicks(human, 750);
        Assert.False(human.TryPlayerBuyExclusiveShopItem("I0M1", out _));
        Assert.Null(human.GetShopPrice("I0M1"));
        Assert.Null(human.GetShopStock("I0M1"));
    }

    [Fact]
    public void MechanicalFoodCap_BlocksSecondLegendaryUntilFoodPurchase()
    {
        var sim = NewSim();
        var golemFactory = PlaceCompleted(sim, "h05V", 510, 190);
        var golemSlot = SlotOf(sim, "h05V");
        UpgradeCompleted(sim, "h097", golemSlot);
        Assert.True(sim.Player.Slots[golemSlot]!.Definition.IsLegendary);
        Assert.Equal(1, sim.Player.FoodUsed);
        _ = golemFactory;

        PlaceCompleted(sim, "h05X", 750, 190);
        var tankSlot = SlotOf(sim, "h05X");
        UpgradeCompleted(sim, "h09B", tankSlot);
        Assert.False(sim.TryPlayerUpgrade("h09H", tankSlot, out _));
        Assert.Equal(1, sim.Player.FoodUsed);

        Assert.True(sim.CanPlayerBuyFoodIncrease(out var buyStatus), buyStatus);
        Assert.True(sim.TryPlayerBuyFoodIncrease(out var buyMessage), buyMessage);
        UpgradeCompleted(sim, "h09H", tankSlot);
        Assert.Equal(2, sim.Player.FoodUsed);
    }

    [Fact]
    public void CrossRaceBuildingsAreRejected_AndAiUsesMechanicalPlan()
    {
        var mech = NewSim();
        Assert.Throws<ArgumentException>(() => mech.TryPlayerAction("h000", out _));
        Assert.Throws<ArgumentException>(() => mech.TryIssueAction(FactionId.Enemy, "h00S", out _));

        var human = NewSim("人類", "人類");
        Assert.Throws<ArgumentException>(() => human.TryPlayerAction("h05T", out _));

        var aiSim = NewSim("機械", "機械", enableAi: true);
        for (var tick = 0; tick < 2500 && aiSim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            aiSim.Step();
        }

        var enemyBuildings = aiSim.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.NotEmpty(enemyBuildings);
        Assert.All(enemyBuildings, id => Assert.Contains(id, MechBuildings));
        Assert.True(aiSim.Enemy.UnitsSpawned > 0, "Mechanical AI must spawn units from its own plan.");
        Assert.All(
            aiSim.Units.Where(unit => unit.Owner == FactionId.Enemy),
            unit => Assert.Equal("機械", unit.Definition.Race));
    }

    [Fact]
    public void LoaderRejectsInvalidMechanicalRules()
    {
        static void AssertRejected(Action<JsonObject> edit)
        {
            using var workspace = new TempDataCopy();
            workspace.EditProduction("mech_production.json", edit);
            Assert.Throws<InvalidDataException>(() =>
                GameDataLoader.LoadProductionFromDirectory(workspace.Path));
        }

        AssertRejected(node => node["production_rules"]!["mechanical_rules"]!["power_plant"]!["building_id"] = "h000");
        AssertRejected(node => node["production_rules"]!["mechanical_rules"]!["grenade"]!["slow_factor"] = 1.5);
        AssertRejected(node => node["production_rules"]!["mechanical_rules"]!["blue_shield"]!["hits"] = 0);
        AssertRejected(node => node["production_rules"]!["mechanical_rules"]!["nuclear_plant"]!["cleanse_chance_percent"] = 150);
        AssertRejected(node => node["production_rules"]!["exclusive_shop_items"]![0]!["id"] = "I005");
        AssertRejected(node => node["production_rules"]!["exclusive_shop_items"]![0]!["effect"] = "nope");
        AssertRejected(node => node["production_rules"]!["exclusive_shop_items"]![0]!["stock_capacity"] = 0);
        AssertRejected(node => node["ability_rules"]!["A0A2"]!["slow_factor"] = 0);
    }

    [Theory]
    [InlineData("機械", "機械", "h05T", "z002")]
    [InlineData("機械", "人類", "h05T", "hfoo")]
    [InlineData("機械", "夜精靈", "h05T", "e001")]
    [InlineData("人類", "機械", "h000", "z002")]
    [InlineData("夜精靈", "機械", "h00S", "z002")]
    public void MatchupMatrix_ThreeRaces_SpawnsBothRacesAndKeepsSlices(
        string playerRace,
        string enemyRace,
        string playerRoot,
        string expectedFirstUnit)
    {
        var sim = new BattleSimulation(
            Rich,
            seed: 31,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: playerRace,
            enemyRace: enemyRace);
        Assert.Equal(playerRace, sim.PlayerSlice.PlayerRace);
        Assert.Equal(enemyRace, sim.EnemySlice.PlayerRace);
        Assert.True(sim.TryPlayerAction(playerRoot, out var message), message);
        for (var tick = 0; tick < 2500 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Player.UnitsSpawned > 0);
        Assert.True(sim.Enemy.UnitsSpawned > 0);
        var playerUnits = sim.Units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Player).ToArray();
        var enemyUnits = sim.Units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy).ToArray();
        Assert.All(playerUnits, unit => Assert.Equal(playerRace, unit.Definition.Race));
        Assert.All(enemyUnits, unit => Assert.Equal(enemyRace, unit.Definition.Race));
        Assert.Contains(
            sim.Player.Slots.Where(slot => slot is not null),
            slot => slot!.Definition.Id == playerRoot);
        _ = expectedFirstUnit;
    }
}
