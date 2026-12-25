using System.Collections;
using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Core.Rules;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Ninth race (undead) coverage: 16-building slice contract, poison bindings,
/// AHbh pure-stun bash, 9 hand-registered units, independent corpse pool and
/// filters, three Arai raise-dead tiers (+20/+5 A085 clone and permanence),
/// population-cap guard, skull temple, death pit, decay city, 6 lifesteal
/// variants, 3 corruption auras, slow cast, vampire conversion chain + kill
/// heal, lich king soul/decay branches, 3-shot blood curses, disease cloud
/// refresh, bleed aura and AI determinism smoke.
/// </summary>
public class UndeadTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] UndeadBuildings =
    {
        "h01K", "h04B", "h055",
        "h01N", "h054", "h02C",
        "h01R", "h04Z", "h03M",
        "h01T", "h01L", "h01S", "h01O",
        "h056", "h00A", "h01Q",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var undead = Production.GetRaceSlice("不死");
        var human = Production.GetRaceSlice("人類");
        var undeadRich = undead with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = undead.Castle with { MaxHp = 1000000 },
        };
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(undeadRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "不死",
        string enemyRace = "人類",
        ulong seed = 17,
        bool enableAi = false) =>
        new(Rich, seed, enableAi, enableTechMode: false, enableNuclearMode: false, playerRace, enemyRace);

    private static AttackProfile TestAttack => new(
        AttackType.Normal,
        1,
        1,
        20,
        1.0,
        100,
        new[] { "ground" },
        "normal",
        0,
        Array.Empty<string>(),
        0,
        0,
        0,
        0,
        0,
        1,
        0,
        0,
        0);

    private static UnitDefinition TestUnit(
        bool flying = false,
        bool mechanical = false,
        bool sapper = true,
        bool undead = false,
        int maxHp = 100000) =>
        Production.GetUnit("hfoo") with
        {
            MaxHp = maxHp,
            Armor = 0,
            ArmorType = ArmorType.None,
            Attacks = new[] { TestAttack },
            AbilityIds = Array.Empty<string>(),
            HpRegen = 0,
            Abilities = UnitAbilityRules.Empty,
            ProductionAbilities = ProductionUnitAbilities.None,
            Passives = Array.Empty<UnitPassiveDefinition>(),
            MoveSpeed = 0,
            IsFlying = flying,
            TargetType = flying ? "air" : "ground",
            IsHero = false,
            IsSapper = sapper,
            IsMechanical = mechanical,
            IsUndead = undead,
            Level = 1,
        };

    private static UnitState AddUnit(
        BattleSimulation sim,
        string unitId,
        FactionId owner,
        double x,
        long instanceId,
        double? mana = null) =>
        AddUnit(sim, Production.GetUnit(unitId), owner, x, instanceId, mana);

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        long instanceId,
        double? mana = null)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition,
            BattleLane.Single,
            x,
            BattleGeometry.LaneCenterY(BattleLane.Single));
        unit.SpawnProtectionTicksRemaining = 0;
        if (mana is double value)
        {
            unit.Mana = value;
        }

        MutableUnits(sim).Add(unit);
        return unit;
    }

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static BuildingState AddBuilding(
        BattleSimulation sim,
        FactionId owner,
        string buildingId,
        int slotIndex = 0)
    {
        var building = new BuildingState(
            owner,
            slotIndex,
            Production.GetBuilding(buildingId),
            400.0,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            IsUnderConstruction = false,
        };
        sim.GetFaction(owner).SlotsMutable[slotIndex] = building;
        return building;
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

    private static void CallVoid(BattleSimulation sim, string name, params object?[] args) =>
        CallPrivate(sim, name, args);

    private static T CallResult<T>(BattleSimulation sim, string name, params object?[] args) =>
        (T)CallPrivate(sim, name, args)!;

    private static void InvokeDamage(BattleSimulation sim, UnitState target, double damage, FactionId attackerOwner, UnitState? killer)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(UnitState), typeof(double), typeof(FactionId), typeof(UnitState) },
            modifiers: null) ?? throw new MissingMethodException(nameof(BattleSimulation), "DamageUnit");
        target.SpawnProtectionTicksRemaining = 0;
        try
        {
            method.Invoke(sim, new object?[] { target, damage, attackerOwner, killer });
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    private static void DamageDirect(BattleSimulation sim, UnitState target, double damage, FactionId attackerOwner) =>
        InvokeDamage(sim, target, damage, attackerOwner, null);

    private static void DamageBy(BattleSimulation sim, UnitState target, double damage, UnitState killer) =>
        InvokeDamage(sim, target, damage, killer.Owner, killer);

    private static double ExpectedSpellDamage(BattleSimulation sim, UnitState target, double raw) =>
        CallResult<double>(sim, "ResolveSpellDamage", target, raw);

    private static void SetTick(BattleSimulation sim, long tick) =>
        typeof(BattleSimulation).GetProperty(nameof(BattleSimulation.Tick))!
            .SetValue(sim, tick);

    private static void AdvanceUndead(BattleSimulation sim, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            SetTick(sim, sim.Tick + 1);
            CallVoid(sim, "UpdateUndeadAbilities");
            foreach (var faction in new[] { sim.Player, sim.Enemy })
            {
                foreach (var building in faction.Slots)
                {
                    if (building is null || building.IsUnderConstruction || building.IsDestroyed)
                    {
                        continue;
                    }

                    if (building.AttackCooldownTicksRemaining > 0)
                    {
                        building.AttackCooldownTicksRemaining--;
                    }

                    CallResult<bool>(sim, "UpdateUndeadFunctionalBuilding", building);
                }
            }
        }
    }

    private static IList Corpses(BattleSimulation sim) =>
        (IList)typeof(BattleSimulation).GetField("_undeadCorpses", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static IList PendingSpawns(BattleSimulation sim) =>
        (IList)typeof(BattleSimulation).GetField("_pendingUndeadSpawns", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static int InfectionCount(BattleSimulation sim) =>
        ((IDictionary)typeof(BattleSimulation).GetField("_undeadInfections", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!).Count;

    private static IEnumerable<UnitState> LivingUnitsOf(BattleSimulation sim, FactionId owner) =>
        MutableUnits(sim).Where(u => u.IsAlive && u.Owner == owner);

    [Fact]
    public void SliceContract_Has16BuildingsLegendaryFlagsAndUndeadRules()
    {
        Assert.Equal(10, Production.RaceSlices.Count);
        Assert.True(Production.TryGetRaceSlice("不死", out var slice));
        Assert.Equal("不死", slice.PlayerRace);
        Assert.Equal(UndeadBuildings, slice.Buildings);
        Assert.Equal(10, slice.Buildings.Count(id => Production.GetBuilding(id).PreviousBuildingId is null));
        Assert.Equal(6, slice.Buildings.Count(id => Production.GetBuilding(id).PreviousBuildingId is not null));

        Assert.Equal("h01K", Production.GetBuilding("h04B").PreviousBuildingId);
        Assert.Equal("h04B", Production.GetBuilding("h055").PreviousBuildingId);
        Assert.Equal("h01N", Production.GetBuilding("h054").PreviousBuildingId);
        Assert.Equal("h054", Production.GetBuilding("h02C").PreviousBuildingId);
        Assert.Equal("h01R", Production.GetBuilding("h04Z").PreviousBuildingId);
        Assert.Equal("h04Z", Production.GetBuilding("h03M").PreviousBuildingId);

        Assert.True(Production.GetBuilding("h055").IsLegendary);
        Assert.True(Production.GetBuilding("h02C").IsLegendary);
        Assert.True(Production.GetBuilding("h01Q").IsLegendary);
        Assert.True(Production.GetUnit("h02A").IsLegendary);
        Assert.False(Production.GetBuilding("h03M").IsLegendary);
        Assert.False(Production.GetBuilding("h056").IsLegendary);

        Assert.Equal(2, Production.GetBuilding("h04B").RequiredTechLevel);
        Assert.Equal(3, Production.GetBuilding("h055").RequiredTechLevel);
        Assert.Equal(1, Production.GetBuilding("h054").RequiredTechLevel);
        Assert.Equal(3, Production.GetBuilding("h01Q").RequiredTechLevel);

        var rules = slice.ProductionRules!;
        Assert.NotNull(rules.UndeadRules);
        Assert.Null(rules.ElfRules);
        Assert.Null(rules.NagaRules);
        var u = rules.UndeadRules!;
        Assert.Equal(3600, u.CorpseRetentionTicks);
        Assert.True(u.CorpseRequireSapper);
        Assert.True(u.CorpseExcludeMechanical);
        Assert.True(u.CorpseExcludeFlying);
        Assert.Empty(u.CorpseExcludedAbilityIds);
        Assert.Equal("any", u.CorpseOwnerFilter);
        Assert.Equal(3, u.RaiseDead.Tiers.Count);
        Assert.Equal(4, u.RaiseDead.Tiers[2].SkeletonCount);
        Assert.Equal(20, u.RaiseDead.Tiers[2].BonusAttackDamage);
        Assert.Equal(5, u.RaiseDead.Tiers[2].BonusArmor);
        Assert.Equal(7.0, u.CorruptionAura.Auras.Single(a => a.AbilityId == "A05T").DamagePerSecond);
        Assert.Equal(3, u.BloodCurses.Count);
        Assert.Equal(3, u.BloodCurses.Single(b => b.UnitId == "h02A").ShotCount);
        Assert.Equal(1, u.BloodCurses.Single(b => b.UnitId == "h02A").DotStacks);
        Assert.False(u.OrderBloodlust!.Enabled);
        Assert.False(u.DiseaseCloud!.SpawnPlagueWardEntity);
        Assert.Equal(-3.0, u.BleedAura!.HpRegenDeltaPerSecond);
        Assert.Equal(16, rules.MaxAliveUnits);
    }

    [Fact]
    public void PoisonBindings_AndPureStunBashFix_Work()
    {
        var z1 = Production.GetUnit("n01K").Abilities.PoisonAttack!;
        Assert.Equal(8.0, z1.DamagePerSecond, 6);
        Assert.Equal(0.15, z1.MoveSpeedSlow, 6);
        Assert.Equal(0.0, z1.AttackSpeedSlow, 6);
        Assert.Equal(10.0, z1.DurationSeconds, 6);

        var z2 = Production.GetUnit("u007").Abilities.PoisonAttack!;
        Assert.Equal(15.0, z2.DamagePerSecond, 6);
        Assert.Equal(0.30, z2.MoveSpeedSlow, 6);
        Assert.Equal(0.0, z2.AttackSpeedSlow, 6);

        var z3 = Production.GetUnit("u00H").Abilities.PoisonAttack!;
        Assert.Equal(30.0, z3.DamagePerSecond, 6);
        Assert.Equal(0.10, z3.MoveSpeedSlow, 6);
        Assert.Equal(0.10, z3.AttackSpeedSlow, 6);
        Assert.Equal(5.0, z3.DurationSeconds, 6);

        // Pure stun bash (BonusDamage = 0, Duration = 1.0, 100% chance).
        var bashDef = TestUnit() with
        {
            Passives = new[] { new UnitPassiveDefinition("A0D6", "AHbh", new[] { "ground" }, 100, 1, 0, 1.0) },
            AbilityIds = new[] { "A0D6" },
        };
        var simA = NewSim();
        var attackerA = AddUnit(simA, bashDef, FactionId.Player, 500, 1001);
        var victimA = AddUnit(simA, TestUnit(), FactionId.Enemy, 560, 1002);
        CallVoid(simA, "ApplyAttackToUnit", attackerA, victimA, attackerA.Definition.PrimaryAttack);
        Assert.True(victimA.StunTicksRemaining > 0);

        var plainDef = TestUnit();
        var simB = NewSim();
        var attackerB = AddUnit(simB, plainDef, FactionId.Player, 500, 1001);
        var victimB = AddUnit(simB, TestUnit(), FactionId.Enemy, 560, 1002);
        CallVoid(simB, "ApplyAttackToUnit", attackerB, victimB, attackerB.Definition.PrimaryAttack);

        Assert.True(victimA.Hp < victimA.MaxHp);
        Assert.Equal(victimB.Hp, victimA.Hp, 6);
    }

    [Fact]
    public void ManualUnits_HaveExpectedPanelsPassivesAndAuras()
    {
        foreach (var id in new[] { "u002", "n00D", "u00A", "n00C", "u00B", "n01L", "u003", "n01M", "h01V" })
        {
            var def = Production.GetUnit(id);
            Assert.True(def.IsUndead, id);
            Assert.False(def.IsHero, id);
            Assert.False(def.IsMechanical, id);
        }

        var u003 = Production.GetUnit("u003");
        Assert.Equal("mbounce", u003.PrimaryAttack.WeaponKind);
        Assert.Equal(3, u003.PrimaryAttack.TargetCount);
        Assert.Equal(0.25, u003.PrimaryAttack.DamageLoss, 6);
        Assert.Equal(450, u003.PrimaryAttack.FullDamageArea, 6);

        var n01l = Production.GetUnit("n01L");
        var evasion = Assert.Single(n01l.Abilities.Evasions);
        Assert.Equal("AEev", evasion.Code);
        Assert.Equal(0.25, evasion.EvasionChance, 6);
        Assert.Empty(evasion.Targets);
        Assert.True(evasion.AppliesTo("air"));
        Assert.True(evasion.AppliesTo("ground"));
        var critN01l = Assert.Single(n01l.Passives, p => p.Code == "AOcr");
        Assert.Equal(10, critN01l.ChancePercent);
        Assert.Equal(2, critN01l.Multiplier);

        var n01m = Production.GetUnit("n01M");
        Assert.NotNull(n01m.ProductionAbilities.RangedDamageAura);
        Assert.Equal(0.2, n01m.ProductionAbilities.RangedDamageAura!.BonusFraction, 6);
        Assert.Equal(900, n01m.ProductionAbilities.RangedDamageAura.Radius);
        Assert.True(n01m.ProductionAbilities.RangedDamageAura.AffectsMelee);
        Assert.Equal(AttackType.Hero, n01m.PrimaryAttack.Type);
        Assert.Single(n01m.Passives, p => p.Code == "AOcr" && p.ChancePercent == 20);

        var u00b = Production.GetUnit("u00B");
        Assert.NotNull(u00b.ProductionAbilities.Cleave);
        Assert.Equal(175, u00b.ProductionAbilities.Cleave!.Radius, 6);
        Assert.Equal(0.25, u00b.ProductionAbilities.Cleave.Fraction, 6);
        Assert.Single(u00b.Passives, p => p.Code == "AHbh" && p.BonusDamage == 25);

        var h01v = Production.GetUnit("h01V");
        Assert.Equal(200, h01v.MaxHp);
        Assert.Empty(h01v.AbilityIds);
    }

    [Fact]
    public void CorpsePool_IndependentFiltersRetainA07HAndExpireAfterRetention()
    {
        var sim = NewSim();
        var mech = AddUnit(sim, TestUnit(mechanical: true), FactionId.Enemy, 800, 2001);
        var air = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 810, 2002);
        var nonSapper = AddUnit(sim, TestUnit(sapper: false), FactionId.Enemy, 820, 2003);
        var lichKing = AddUnit(sim, "u00D", FactionId.Player, 830, 2004);
        var dracula = AddUnit(sim, "h02A", FactionId.Player, 840, 2005);
        var enemyFodder = AddUnit(sim, TestUnit(), FactionId.Enemy, 850, 2006);

        DamageDirect(sim, mech, 999999, FactionId.Player);
        DamageDirect(sim, air, 999999, FactionId.Player);
        DamageDirect(sim, nonSapper, 999999, FactionId.Player);
        DamageDirect(sim, lichKing, 999999, FactionId.Enemy);
        DamageDirect(sim, dracula, 999999, FactionId.Enemy);
        DamageDirect(sim, enemyFodder, 999999, FactionId.Player);

        // Not converted because killer was null: enemy and A07H units enter independent pool.
        Assert.Equal(3, Corpses(sim).Count);
        var owners = Corpses(sim).Cast<object>()
            .Select(c => (FactionId)c.GetType().GetProperty("Owner")!.GetValue(c)!)
            .ToList();
        Assert.Equal(2, owners.Count(o => o == FactionId.Player));
        Assert.Contains(FactionId.Enemy, owners);

        SetTick(sim, 3601);
        CallVoid(sim, "UpdateUndeadAbilities");
        Assert.Empty(Corpses(sim).Cast<object>());

        // Also independent from human _fallenUnits path: verify fresh corpse position and tick fields.
        var sim2 = NewSim();
        SetTick(sim2, 77);
        var corpseSource = AddUnit(sim2, TestUnit(), FactionId.Enemy, 1234, 2010);
        DamageDirect(sim2, corpseSource, 999999, FactionId.Player);
        Assert.Single(Corpses(sim2).Cast<object>());
        var entry = Corpses(sim2).Cast<object>().First();
        Assert.Equal(1234.0, (double)entry.GetType().GetProperty("X")!.GetValue(entry)!, 6);
        Assert.Equal(77L, (long)entry.GetType().GetProperty("FallenAtTick")!.GetValue(entry)!);
    }

    [Fact]
    public void RaiseDead_LowAndMidTiersConsumeCorpsesManaCooldownAndPermanentSkeletons()
    {
        var sim = NewSim();
        var necromancer = AddUnit(sim, "u005", FactionId.Player, 1000, 3001, mana: 150);
        var corpse = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 3002);
        DamageDirect(sim, corpse, 999999, FactionId.Player);
        Assert.Single(Corpses(sim).Cast<object>());

        AdvanceUndead(sim, 1);
        var skeletons = LivingUnitsOf(sim, FactionId.Player).Where(u => u.InstanceId != necromancer.InstanceId).ToList();
        var raised = Assert.Single(skeletons);
        Assert.Contains(raised.Definition.Id, new[] { "u002", "n00D", "u00A" });
        Assert.Equal(0L, raised.ExpiresAtTick);
        Assert.Equal(75.0, necromancer.Mana, 6);
        Assert.Empty(Corpses(sim).Cast<object>());

        // Arm 2 more corpses and check 45s independent cooldown (not shared AbilityCooldownTicksRemaining).
        for (long id = 3010; id < 3012; id++)
        {
            var extra = AddUnit(sim, TestUnit(), FactionId.Enemy, 1220, id);
            DamageDirect(sim, extra, 999999, FactionId.Player);
        }

        necromancer.Mana = 200;
        Assert.Equal(0, necromancer.AbilityCooldownTicksRemaining);
        AdvanceUndead(sim, 1124);
        Assert.Single(LivingUnitsOf(sim, FactionId.Player), u => u.Definition.IsUndead && u.Definition.Id != "u005");
        AdvanceUndead(sim, 1);
        Assert.Equal(2, LivingUnitsOf(sim, FactionId.Player).Count(u => u.Definition.Id != "u005"));
        Assert.Equal(125.0, necromancer.Mana, 6);

        // Tier 2 (u009 / A05L): pool of 7, 1 skeleton, 75 mana, 30s cooldown.
        var sim2 = NewSim();
        var warlock = AddUnit(sim2, "u009", FactionId.Player, 1000, 3101, mana: 175);
        var c2 = AddUnit(sim2, TestUnit(), FactionId.Enemy, 1150, 3102);
        DamageDirect(sim2, c2, 999999, FactionId.Player);
        AdvanceUndead(sim2, 1);
        var raised2 = Assert.Single(LivingUnitsOf(sim2, FactionId.Player), u => u.InstanceId != warlock.InstanceId);
        Assert.Contains(raised2.Definition.Id, new[] { "u002", "n00D", "u00A", "n00C", "u00B", "n01L", "u003" });
        Assert.Equal(0L, raised2.ExpiresAtTick);
        Assert.Equal(100.0, warlock.Mana, 6);
    }

    [Fact]
    public void RaiseDead_HighTierSummonsFourBuffedPermanentSkeletonsWithoutPollutingBase()
    {
        var sim = NewSim();
        var lich = AddUnit(sim, "u00D", FactionId.Player, 1000, 3201, mana: 400);
        for (long i = 0; i < 6; i++)
        {
            var corpse = AddUnit(sim, TestUnit(), FactionId.Enemy, 1150 + i * 20, 3210 + i);
            DamageDirect(sim, corpse, 999999, FactionId.Player);
        }

        Assert.Equal(6, Corpses(sim).Count);
        AdvanceUndead(sim, 1);

        var highPool = new[] { "n01M", "n00C", "u00B", "n01L", "u003" };
        var buffed = LivingUnitsOf(sim, FactionId.Player)
            .Where(u => u.InstanceId != lich.InstanceId)
            .ToList();
        Assert.Equal(4, buffed.Count);
        foreach (var skeleton in buffed)
        {
            Assert.Contains(skeleton.Definition.Id, highPool);
            var baseDef = Production.GetUnit(skeleton.Definition.Id);
            Assert.Equal(baseDef.Armor + 5, skeleton.Definition.Armor);
            Assert.Equal(baseDef.PrimaryAttack.Plus + 20, skeleton.Definition.PrimaryAttack.Plus);
            Assert.Equal(0L, skeleton.ExpiresAtTick);
        }

        Assert.Equal(260.0, lich.Mana, 6);
        Assert.Equal(2, Corpses(sim).Count);
        Assert.Equal(7, Production.GetUnit("n00C").Armor);
        Assert.Equal(30, Production.GetUnit("n00C").PrimaryAttack.Plus);

        // Permanent summons: ExpiresAtTick stays 0 and units survive long advancement.
        lich.Mana = 0;
        AdvanceUndead(sim, 2000);
        Assert.Equal(4, LivingUnitsOf(sim, FactionId.Player).Count(u => u.InstanceId != lich.InstanceId));
        Assert.All(buffed, s => Assert.Equal(0L, s.ExpiresAtTick));
    }

    [Fact]
    public void RaiseDead_PopulationFullSkipsWithoutManaCorpseOrCooldownSpend()
    {
        var sim = NewSim();
        var necromancer = AddUnit(sim, "u005", FactionId.Player, 1000, 3301, mana: 200);
        var cap = Rich.GetRaceSlice("不死").ProductionRules!.MaxAliveUnits;
        for (long i = 0; i < cap - 1; i++)
        {
            AddUnit(sim, TestUnit(), FactionId.Player, 600 + i * 10, 3310 + i);
        }

        var corpse = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 3399);
        DamageDirect(sim, corpse, 999999, FactionId.Player);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
        Assert.True(sim.IsUnitPopulationFull(FactionId.Player));

        AdvanceUndead(sim, 10);
        Assert.Single(Corpses(sim));
        Assert.Equal(200.0, necromancer.Mana, 6);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));

        // Free one slot; since blocked attempts never armed CD, cast fires immediately next tick.
        var filler = MutableUnits(sim).First(u => u.Owner == FactionId.Player && u.InstanceId != necromancer.InstanceId);
        filler.IsAlive = false;
        MutableUnits(sim).Remove(filler);

        AdvanceUndead(sim, 1);
        Assert.Empty(Corpses(sim));
        Assert.Equal(125.0, necromancer.Mana, 6);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Contains(LivingUnitsOf(sim, FactionId.Player), u => new[] { "u002", "n00D", "u00A" }.Contains(u.Definition.Id));
    }

    [Fact]
    public void SkullTemple_InitialDelayGlobalCorpseDrawAndNoCorpseCooldownPolicy()
    {
        var sim = NewSim();
        AddBuilding(sim, FactionId.Player, "h056", 0);
        var enemyCorpse = AddUnit(sim, TestUnit(), FactionId.Enemy, 1500, 3401);
        DamageDirect(sim, enemyCorpse, 999999, FactionId.Enemy);

        AdvanceUndead(sim, 275);
        Assert.Equal(0, sim.GetAliveUnitCount(FactionId.Player));

        AdvanceUndead(sim, 30);
        var raised = Assert.Single(LivingUnitsOf(sim, FactionId.Player));
        Assert.True(raised.Definition.Id == "n01M" ||
                    Rich.GetRaceSlice("不死").ProductionRules!.UndeadRules!.SkullTemple.StandardPoolUnitIds.Contains(raised.Definition.Id));
        Assert.NotEqual("u002", raised.Definition.Id);
        Assert.Equal(FactionId.Player, raised.Owner);
        Assert.Equal(0L, raised.ExpiresAtTick);
        Assert.Equal(1500.0, raised.X, 6);
        Assert.Empty(Corpses(sim).Cast<object>());

        // consume_cooldown_when_no_corpse = false: with no corpse no CD is armed, so adding corpse later casts at once.
        var sim2 = NewSim();
        AddBuilding(sim2, FactionId.Player, "h056", 0);
        AdvanceUndead(sim2, 400);
        Assert.Equal(0, sim2.GetAliveUnitCount(FactionId.Player));
        var c = AddUnit(sim2, TestUnit(), FactionId.Enemy, 1400, 3402);
        DamageDirect(sim2, c, 999999, FactionId.Enemy);
        AdvanceUndead(sim2, 1);
        Assert.Equal(1, sim2.GetAliveUnitCount(FactionId.Player));
    }

    [Fact]
    public void DeathPit_Raw50000DamageBountyAndA070A09LImmunityAndResist()
    {
        var sim = NewSim();
        AddBuilding(sim, FactionId.Player, "h00A", 1);
        var tank = TestUnit(maxHp: 100000) with { Armor = 800, ArmorType = ArmorType.Large };
        var victim = AddUnit(sim, tank, FactionId.Enemy, 1600, 3501);
        AdvanceUndead(sim, 275);
        Assert.Equal(100000.0, victim.Hp, 6);
        AdvanceUndead(sim, 30);
        Assert.Equal(50000.0, victim.Hp, 6);

        // Kill and bounty belongs to building.Owner even for enemy unit victims.
        var simKill = NewSim();
        AddBuilding(simKill, FactionId.Player, "h00A", 1);
        var low = TestUnit(maxHp: 800) with { BountyGold = 25 };
        var fodder = AddUnit(simKill, low, FactionId.Enemy, 1600, 3502);
        var goldBefore = simKill.Player.Gold;
        AdvanceUndead(simKill, 305);
        Assert.False(fodder.IsAlive);
        Assert.Equal(25, simKill.Player.BountyGoldEarned);
        Assert.Equal(goldBefore + 25, simKill.Player.Gold);

        // A070 (u00D, h02A, legendary) and A09L targets are immune over many cycles; CD still consumed on immune.
        var simImm = NewSim();
        var pit = AddBuilding(simImm, FactionId.Player, "h00A", 1);
        var lk = AddUnit(simImm, "u00D", FactionId.Enemy, 1000, 3510);
        var drac = AddUnit(simImm, "h02A", FactionId.Enemy, 1100, 3511);
        var shielded = AddUnit(simImm, TestUnit() with { AbilityIds = new[] { "A09L" } }, FactionId.Enemy, 1200, 3512);
        AdvanceUndead(simImm, 700);
        Assert.Equal(lk.MaxHp, lk.Hp, 6);
        Assert.Equal(drac.MaxHp, drac.Hp, 6);
        Assert.Equal(shielded.MaxHp, shielded.Hp, 6);
        Assert.True(pit.AttackCooldownTicksRemaining > 0);

        // n01T resists with 60% chance: across independent seeded sims some die/suffer and some fully resist.
        var resistedCount = 0;
        var hitCount = 0;
        for (ulong seed = 100; seed < 160; seed++)
        {
            var s = NewSim(seed: seed);
            AddBuilding(s, FactionId.Player, "h00A", 1);
            var n01t = AddUnit(s, Production.GetUnit("n01T") with { MaxHp = 100000 }, FactionId.Enemy, 1400, 3520);
            AdvanceUndead(s, 305);
            if (n01t.Hp < n01t.MaxHp)
            {
                hitCount++;
            }
            else
            {
                resistedCount++;
            }
        }

        Assert.True(hitCount > 0, $"Expected some n01T hits, got {hitCount}");
        Assert.True(resistedCount > 0, $"Expected some n01T resists, got {resistedCount}");
    }

    [Fact]
    public void DecayCity_GlobalSpellPulseAndSlowOnlyEnemyOrganicNonStacking()
    {
        var sim = NewSim();
        AddBuilding(sim, FactionId.Player, "h01Q", 2);
        var ground = AddUnit(sim, TestUnit(), FactionId.Enemy, 500, 3601);
        var air = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 900, 3602);
        var mech = AddUnit(sim, TestUnit(mechanical: true), FactionId.Enemy, 1200, 3603);
        var friend = AddUnit(sim, TestUnit(), FactionId.Player, 600, 3604);

        AdvanceUndead(sim, 1);
        Assert.Equal(0.9, CallResult<double>(sim, "UndeadMoveSpeedFactor", ground), 6);
        Assert.Equal(0.9, CallResult<double>(sim, "UndeadMoveSpeedFactor", air), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "UndeadMoveSpeedFactor", mech), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "UndeadMoveSpeedFactor", friend), 6);

        AdvanceUndead(sim, 24);
        Assert.Equal(ground.MaxHp, ground.Hp, 6);
        AdvanceUndead(sim, 1);
        var singlePulse = ExpectedSpellDamage(sim, ground, 10.0);
        Assert.Equal(ground.MaxHp - singlePulse, ground.Hp, 6);
        Assert.Equal(air.MaxHp - ExpectedSpellDamage(sim, air, 10.0), air.Hp, 6);
        Assert.Equal(mech.MaxHp, mech.Hp, 6);
        Assert.Equal(friend.MaxHp, friend.Hp, 6);

        // Second decay city of same owner must not stack damage or slow.
        AddBuilding(sim, FactionId.Player, "h01Q", 3);
        AdvanceUndead(sim, 25);
        Assert.Equal(ground.MaxHp - 2 * singlePulse, ground.Hp, 6);
        Assert.Equal(0.9, CallResult<double>(sim, "UndeadMoveSpeedFactor", ground), 6);
    }

    [Fact]
    public void VampiricAura_AllSixVariantsOrganicFilterAndMaxStackMode()
    {
        void CheckLifesteal(string? sourceAuraId, string? selfAuraId, double hpLost, double expectedHeal, bool mechanicalTarget = false)
        {
            var sim = NewSim();
            var attackerDef = TestUnit() with
            {
                AbilityIds = selfAuraId is null ? Array.Empty<string>() : new[] { selfAuraId },
            };
            var attacker = AddUnit(sim, attackerDef, FactionId.Player, 1000, 3701);
            attacker.Hp = 1000;
            var target = AddUnit(sim, TestUnit(mechanical: mechanicalTarget), FactionId.Enemy, 1060, 3702);
            if (sourceAuraId is not null)
            {
                var sourceDef = Production.GetUnit("h01U") with { AbilityIds = new[] { sourceAuraId } };
                AddUnit(sim, sourceDef, FactionId.Player, 1100, 3703);
            }

            CallVoid(sim, "ApplyUndeadOnHit", attacker, target, attacker.Definition.PrimaryAttack, hpLost);
            Assert.Equal(1000 + expectedHeal, attacker.Hp, 6);
        }

        CheckLifesteal("A01O", null, 100, 15);
        CheckLifesteal("A0BK", null, 100, 25);
        CheckLifesteal("A0E3", null, 100, 50);
        CheckLifesteal(null, "A01P", 100, 50);
        CheckLifesteal(null, "A06N", 100, 100);
        CheckLifesteal(null, "A0E2", 100, 150);
        CheckLifesteal("A01O", "A0E2", 100, 150); // max(self 1.5, aura 0.15) not sum
        CheckLifesteal("A0E3", "A06N", 100, 100); // max(self 1.0, aura 0.5) not sum
        CheckLifesteal("A01O", null, 100, 0, mechanicalTarget: true); // organic_only

        // Out-of-radius aura source does not contribute; self lifesteal still does.
        var simFar = NewSim();
        var loneAttacker = AddUnit(simFar, TestUnit() with { AbilityIds = new[] { "A01P" } }, FactionId.Player, 500, 3710);
        loneAttacker.Hp = 500;
        var farSourceDef = Production.GetUnit("h05H") with { AbilityIds = new[] { "A0BK" } };
        AddUnit(simFar, farSourceDef, FactionId.Player, 2000, 3711); // 1500 > 900 radius
        var farTarget = AddUnit(simFar, TestUnit(), FactionId.Enemy, 530, 3712);
        CallVoid(simFar, "ApplyUndeadOnHit", loneAttacker, farTarget, loneAttacker.Definition.PrimaryAttack, 100.0);
        Assert.Equal(550.0, loneAttacker.Hp, 6);

        // Real h02A combines A0E3 (ally 0.5) and A0E2 (self 1.5) -> max = 1.5.
        var simH02 = NewSim();
        var dracula = AddUnit(simH02, "h02A", FactionId.Player, 1000, 3720);
        dracula.Hp = 1000;
        var victim = AddUnit(simH02, TestUnit(), FactionId.Enemy, 1050, 3721);
        CallVoid(simH02, "ApplyUndeadOnHit", dracula, victim, dracula.Definition.PrimaryAttack, 100.0);
        Assert.Equal(1150.0, dracula.Hp, 6);
    }

    [Fact]
    public void CorruptionAura_ThreeTiersDpsRadiiAndSameAbilityNoStack()
    {
        var sim = NewSim();
        AddUnit(sim, "n00B", FactionId.Player, 300, 3801);
        AddUnit(sim, "n00B", FactionId.Player, 320, 3802); // duplicate A01L should not stack on same victim
        AddUnit(sim, "n01K", FactionId.Player, 1200, 3803);
        AddUnit(sim, "u007", FactionId.Player, 2200, 3804);

        var t1 = AddUnit(sim, TestUnit(), FactionId.Enemy, 450, 3810);
        var t2 = AddUnit(sim, TestUnit(), FactionId.Enemy, 1420, 3811);
        var t3 = AddUnit(sim, TestUnit(), FactionId.Enemy, 2520, 3812);
        var outside = AddUnit(sim, TestUnit(), FactionId.Enemy, 720, 3813);
        var mech = AddUnit(sim, TestUnit(mechanical: true), FactionId.Enemy, 400, 3814);

        AdvanceUndead(sim, 26);
        Assert.Equal(t1.MaxHp - ExpectedSpellDamage(sim, t1, 8.0), t1.Hp, 6);
        Assert.Equal(t2.MaxHp - ExpectedSpellDamage(sim, t2, 12.0), t2.Hp, 6);
        // A05T is 7 dps, not 25 (and 5s disease infect has not happened yet).
        Assert.Equal(t3.MaxHp - ExpectedSpellDamage(sim, t3, 7.0), t3.Hp, 6);
        Assert.Equal(outside.MaxHp, outside.Hp, 6);
        Assert.Equal(mech.MaxHp, mech.Hp, 6);
    }

    [Fact]
    public void SlowCast_SpendsManaUsesOwnCooldownAndSlowsMoveAndAttackUntilExpiry()
    {
        var sim = NewSim();
        var banshee = AddUnit(sim, "u001", FactionId.Player, 500, 3901, mana: 100);
        var target1 = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 3902);

        AdvanceUndead(sim, 1);
        Assert.Equal(75.0, banshee.Mana, 6);
        Assert.Equal(0, banshee.AbilityCooldownTicksRemaining);
        Assert.Equal(0.7, CallResult<double>(sim, "UndeadMoveSpeedFactor", target1), 6);
        Assert.Equal(0.7, CallResult<double>(sim, "UndeadAttackSpeedSlowFactor", target1), 6);

        var target2 = AddUnit(sim, TestUnit(), FactionId.Enemy, 600, 3903);
        AdvanceUndead(sim, 149); // tick 150, cooldown 10s (250 ticks) not ready
        Assert.Equal(75.0, banshee.Mana, 6);
        Assert.Equal(1.0, CallResult<double>(sim, "UndeadMoveSpeedFactor", target2), 6);

        AdvanceUndead(sim, 101); // tick 251 -> second cast on unslowed target2
        Assert.Equal(50.0, banshee.Mana, 6);
        Assert.Equal(0.7, CallResult<double>(sim, "UndeadMoveSpeedFactor", target2), 6);

        // Pure query uses Tick < ExpireTick without side effects: target1 expires at tick 876 (35s).
        SetTick(sim, 875);
        Assert.Equal(0.7, CallResult<double>(sim, "UndeadMoveSpeedFactor", target1), 6);
        SetTick(sim, 876);
        Assert.Equal(1.0, CallResult<double>(sim, "UndeadMoveSpeedFactor", target1), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "UndeadAttackSpeedSlowFactor", target1), 6);
    }

    [Fact]
    public void VampireConversion_ConvertsChainProductsAtCorpsePositionWithoutVictimCorpse()
    {
        void CheckConversion(string killerId, string expectedProductId)
        {
            var sim = NewSim();
            var killer = AddUnit(sim, killerId, FactionId.Player, 1000, 4001);
            var victim = AddUnit(sim, TestUnit(), FactionId.Enemy, 1300, 4002);
            DamageBy(sim, victim, 999999, killer);

            // Spawn is queued (never added to _units inside OnUndeadUnitDeath) and corpse suppressed.
            Assert.Single(PendingSpawns(sim));
            Assert.Empty(Corpses(sim).Cast<object>());
            Assert.Equal(1, sim.GetAliveUnitCount(FactionId.Player));

            CallVoid(sim, "UpdateUndeadAbilities");
            Assert.Empty(PendingSpawns(sim));
            var product = Assert.Single(LivingUnitsOf(sim, FactionId.Player), u => u.InstanceId != killer.InstanceId);
            Assert.Equal(expectedProductId, product.Definition.Id);
            Assert.True(product.Definition.IsUndead);
            Assert.Equal(FactionId.Player, product.Owner);
            Assert.Equal(1300.0, product.X, 6);
            Assert.Equal(0L, product.ExpiresAtTick);
            Assert.Empty(Corpses(sim).Cast<object>());
        }

        CheckConversion("h01U", "h01V");
        CheckConversion("h05H", "h01U");
        CheckConversion("h02A", "h05H");

        var simUndead = NewSim();
        var k1 = AddUnit(simUndead, "h01U", FactionId.Player, 1000, 4101);
        var undeadVictim = AddUnit(simUndead, TestUnit(undead: true), FactionId.Enemy, 1200, 4102);
        DamageBy(simUndead, undeadVictim, 999999, k1);
        Assert.Empty(PendingSpawns(simUndead));
        Assert.Single(Corpses(simUndead).Cast<object>()); // unconverted corpse still goes into pool

        var simMech = NewSim();
        var k2 = AddUnit(simMech, "h01U", FactionId.Player, 1000, 4111);
        var mechVictim = AddUnit(simMech, TestUnit(mechanical: true), FactionId.Enemy, 1200, 4112);
        DamageBy(simMech, mechVictim, 999999, k2);
        Assert.Empty(PendingSpawns(simMech));
        Assert.Empty(Corpses(simMech).Cast<object>()); // corpse pool excludes mechanical too

        var simA07G = NewSim();
        var k3 = AddUnit(simA07G, "h01U", FactionId.Player, 1000, 4121);
        var a07gVictim = AddUnit(simA07G, TestUnit() with { AbilityIds = new[] { "A07G" } }, FactionId.Enemy, 1200, 4122);
        DamageBy(simA07G, a07gVictim, 999999, k3);
        Assert.Empty(PendingSpawns(simA07G));
        Assert.Single(Corpses(simA07G).Cast<object>());

        // u00H kill heal: +15% of MaxHp (not MaxHp fraction of current HP, and never converts).
        var simHeal = NewSim();
        var u00h = AddUnit(simHeal, "u00H", FactionId.Player, 1000, 4131);
        u00h.Hp = 200;
        var prey = AddUnit(simHeal, TestUnit(), FactionId.Enemy, 1200, 4132);
        DamageBy(simHeal, prey, 999999, u00h);
        Assert.Equal(200 + u00h.MaxHp * 0.15, u00h.Hp, 6);
        Assert.Empty(PendingSpawns(simHeal));
        Assert.Single(Corpses(simHeal).Cast<object>());
    }

    [Fact]
    public void LichKingProc_SoulConsumeOneSecondDelayPreDamageHalfHealAndDeathCase()
    {
        var sim = NewSim();
        var lichDef = Production.GetUnit("u00D") with { MaxHp = 100000 };
        var lich = AddUnit(sim, lichDef, FactionId.Player, 1000, 4201, mana: 0);
        lich.Hp = 1000;
        var target = AddUnit(sim, TestUnit(maxHp: 50000), FactionId.Enemy, 1200, 4202);
        target.Hp = 20000;

        // roll 3 < 15 -> soul branch on non-immune non-mechanical target.
        CallVoid(sim, "UndeadScheduleLichKingBranch", lich, target, 3);
        AdvanceUndead(sim, 24);
        Assert.Equal(20000.0, target.Hp, 6);
        Assert.Equal(1000.0, lich.Hp, 6);

        AdvanceUndead(sim, 1); // tick 25 executes after 1s delay
        Assert.True(target.IsAlive);
        Assert.Equal(10000.0, target.Hp, 6); // 20000 - 10000 soul damage
        Assert.Equal(11000.0, lich.Hp, 6); // healed TD = 0.5 * 20000 pre-damage HP

        // Dying target still heals caster by pre-damage HP half.
        var sim2 = NewSim();
        var lich2 = AddUnit(sim2, lichDef, FactionId.Player, 1000, 4211, mana: 0);
        lich2.Hp = 1000;
        var doomed = AddUnit(sim2, TestUnit(maxHp: 50000), FactionId.Enemy, 1200, 4212);
        doomed.Hp = 500;
        CallVoid(sim2, "UndeadScheduleLichKingBranch", lich2, doomed, 7);
        AdvanceUndead(sim2, 25);
        Assert.False(doomed.IsAlive);
        Assert.Equal(1250.0, lich2.Hp, 6);
    }

    [Fact]
    public void LichKingProc_ExclusiveImmuneFallThroughAndDecayZoneFiltering()
    {
        // script short-circuit: roll in [0,15) on A070 target fails soul branch but satisfies else-if (i<25) -> decay!
        var sim = NewSim();
        var lichDef = Production.GetUnit("u00D") with { MaxHp = 100000 };
        var lich = AddUnit(sim, lichDef, FactionId.Player, 1000, 4301, mana: 0);
        lich.Hp = 1000;
        var immuneTarget = AddUnit(sim, TestUnit(maxHp: 10000) with { AbilityIds = new[] { "A070" } }, FactionId.Enemy, 1200, 4302);
        CallVoid(sim, "UndeadScheduleLichKingBranch", lich, immuneTarget, 3);
        AdvanceUndead(sim, 50); // execute at 25, first zone pulse at 50
        Assert.Equal(1000.0, lich.Hp, 6);
        Assert.True(immuneTarget.Hp < immuneTarget.MaxHp);

        // Mechanical target with roll 3 also falls into decay; roll 50 -> neither branch.
        var sim2 = NewSim();
        var lich2 = AddUnit(sim2, lichDef, FactionId.Player, 1000, 4311, mana: 0);
        var mechTarget = AddUnit(sim2, TestUnit(mechanical: true, maxHp: 20000), FactionId.Enemy, 1200, 4312);
        CallVoid(sim2, "UndeadScheduleLichKingBranch", lich2, mechTarget, 4);
        CallVoid(sim2, "UndeadScheduleLichKingBranch", lich2, mechTarget, 50);
        AdvanceUndead(sim2, 26); // zone created at 25, no pulse until 50
        Assert.Equal(mechTarget.MaxHp, mechTarget.Hp, 6);
        AdvanceUndead(sim2, 25); // tick 50 -> one pulse only (roll 50 produced nothing)
        Assert.Equal(mechTarget.MaxHp, mechTarget.Hp, 6); // mechanical units are excluded from decay zones

        // Zone radius 300, enemy-only, mechanical exclusion and 5 total pulses of 12% MaxHp.
        var sim3 = NewSim();
        AddUnit(sim3, lichDef, FactionId.Player, 1000, 4321, mana: 0);
        var center = AddUnit(sim3, TestUnit(maxHp: 50000), FactionId.Enemy, 1500, 4322);
        var near = AddUnit(sim3, TestUnit(maxHp: 50000), FactionId.Enemy, 1700, 4323);
        var far = AddUnit(sim3, TestUnit(maxHp: 50000), FactionId.Enemy, 1950, 4324);
        var mechNear = AddUnit(sim3, TestUnit(mechanical: true, maxHp: 50000), FactionId.Enemy, 1550, 4325);
        var allyNear = AddUnit(sim3, TestUnit(maxHp: 50000), FactionId.Player, 1520, 4326);

        CallVoid(sim3, "UndeadScheduleLichKingBranch", MutableUnits(sim3)[0], center, 20);
        AdvanceUndead(sim3, 50); // zone created tick 25, pulse #1 tick 50
        Assert.Equal(center.MaxHp - ExpectedSpellDamage(sim3, center, center.MaxHp * 0.12), center.Hp, 6);
        Assert.Equal(near.MaxHp - ExpectedSpellDamage(sim3, near, near.MaxHp * 0.12), near.Hp, 6);
        Assert.Equal(far.MaxHp, far.Hp, 6);
        Assert.Equal(mechNear.MaxHp, mechNear.Hp, 6);
        Assert.Equal(allyNear.MaxHp, allyNear.Hp, 6);

        AdvanceUndead(sim3, 100); // ticks 75, 100, 125, 150 -> 4 more pulses (5 total)
        Assert.Equal(center.MaxHp - 5 * ExpectedSpellDamage(sim3, center, center.MaxHp * 0.12), center.Hp, 6);
        Assert.Equal(near.MaxHp - 5 * ExpectedSpellDamage(sim3, near, near.MaxHp * 0.12), near.Hp, 6);

        AdvanceUndead(sim3, 30); // zone ended after 5s: no 6th pulse
        Assert.Equal(center.MaxHp - 5 * ExpectedSpellDamage(sim3, center, center.MaxHp * 0.12), center.Hp, 6);
    }

    [Fact]
    public void BloodCurses_DraculaThreeShots105Initial18DotNotTripleAndOtherTiers()
    {
        var sim = NewSim();
        AddUnit(sim, "h02A", FactionId.Player, 1000, 4401);
        // dist 750: within 800 blood-curse search radius but outside 700 bleed aura radius.
        var victim = AddUnit(sim, TestUnit(maxHp: 100000), FactionId.Enemy, 1750, 4402);
        var initOne = ExpectedSpellDamage(sim, victim, 35.0);
        var dotOne = ExpectedSpellDamage(sim, victim, 18.0);

        AdvanceUndead(sim, 1); // cast at tick 1: 3 shots on single target = 3 * 35
        Assert.Equal(100000 - 3 * initOne, victim.Hp, 6);
        var h02 = MutableUnits(sim).First(u => u.Definition.Id == "h02A");
        Assert.Equal(0, h02.AbilityCooldownTicksRemaining);

        AdvanceUndead(sim, 25); // tick 26 -> one DoT pulse of 18/s (dot_stacks=1, not 3*18)
        Assert.Equal(100000 - 3 * initOne - dotOne, victim.Hp, 6);

        AdvanceUndead(sim, 10); // tick 36 -> still before 1.5s (38 tick) cooldown expiry at 39
        Assert.Equal(100000 - 3 * initOne - dotOne, victim.Hp, 6);

        AdvanceUndead(sim, 6); // tick 42 -> second 3-shot burst fired once (next DoT not until tick 52)
        Assert.Equal(100000 - 6 * initOne - dotOne, victim.Hp, 6);

        var simWar = NewSim();
        AddUnit(simWar, "h05H", FactionId.Player, 1000, 4411);
        var vWar = AddUnit(simWar, TestUnit(maxHp: 50000), FactionId.Enemy, 1200, 4412);
        AdvanceUndead(simWar, 1);
        Assert.Equal(50000 - ExpectedSpellDamage(simWar, vWar, 35.0), vWar.Hp, 6);

        var simVamp = NewSim();
        AddUnit(simVamp, "h01U", FactionId.Player, 1000, 4421);
        var vVamp = AddUnit(simVamp, TestUnit(maxHp: 50000), FactionId.Enemy, 1200, 4422);
        AdvanceUndead(simVamp, 1);
        Assert.Equal(50000 - ExpectedSpellDamage(simVamp, vVamp, 10.0), vVamp.Hp, 6);
    }

    [Fact]
    public void DiseaseCloud_FiveSecondInfection18DpsRefreshAndSevenPlusEighteen()
    {
        var sim = NewSim();
        AddUnit(sim, "u007", FactionId.Player, 1000, 4501);
        var ground = AddUnit(sim, TestUnit(maxHp: 100000), FactionId.Enemy, 1200, 4502);
        var air = AddUnit(sim, TestUnit(flying: true, maxHp: 100000), FactionId.Enemy, 1220, 4503);
        var mech = AddUnit(sim, TestUnit(mechanical: true, maxHp: 100000), FactionId.Enemy, 1240, 4504);
        var far = AddUnit(sim, TestUnit(maxHp: 100000), FactionId.Enemy, 1700, 4505);

        var c7Ground = ExpectedSpellDamage(sim, ground, 7.0);
        var d18Ground = ExpectedSpellDamage(sim, ground, 18.0);
        var c7Air = ExpectedSpellDamage(sim, air, 7.0);
        var d18Air = ExpectedSpellDamage(sim, air, 18.0);

        AdvanceUndead(sim, 25);
        Assert.Equal(ground.MaxHp, ground.Hp, 6); // corruption first pulse at tick 26

        AdvanceUndead(sim, 101); // tick 126: corruption pulses at 26,51,76,101,126 (5x7), infection applied at 126 (no DoT yet)
        Assert.Equal(ground.MaxHp - 5 * c7Ground, ground.Hp, 6);
        Assert.Equal(2, InfectionCount(sim)); // ground + air infected, mechanical and far excluded
        Assert.Equal(mech.MaxHp, mech.Hp, 6);
        Assert.Equal(far.MaxHp, far.Hp, 6);

        AdvanceUndead(sim, 25); // tick 151: corruption 7 + first disease 18 -> 25/s combined on infected targets
        Assert.Equal(ground.MaxHp - 6 * c7Ground - d18Ground, ground.Hp, 6);
        Assert.Equal(air.MaxHp - 6 * c7Air - d18Air, air.Hp, 6);

        AdvanceUndead(sim, 100); // tick 251: second infection refresh at 251 must NOT stack another 18 dps
        var expected4sWindow = 4 * (c7Ground + d18Ground);
        Assert.Equal(ground.MaxHp - 6 * c7Ground - d18Ground - expected4sWindow, ground.Hp, 6);
        Assert.Equal(2, InfectionCount(sim));
    }

    [Fact]
    public void BleedAura_FixedMinusThreeHpOnlyEnemyOrganicAndNonStacking()
    {
        var sim = NewSim();
        var dracDef = Production.GetUnit("h02A") with { AbilityIds = new[] { "A0E5" } };
        AddUnit(sim, dracDef, FactionId.Player, 1000, 4601);
        AddUnit(sim, dracDef, FactionId.Player, 1020, 4602); // second dracula must not double bleed

        var groundEnemy = AddUnit(sim, TestUnit(maxHp: 100000), FactionId.Enemy, 1300, 4603);
        var airEnemy = AddUnit(sim, TestUnit(flying: true, maxHp: 100000), FactionId.Enemy, 1450, 4604);
        var mechEnemy = AddUnit(sim, TestUnit(mechanical: true, maxHp: 100000), FactionId.Enemy, 1250, 4605);
        var friend = AddUnit(sim, TestUnit(maxHp: 100000), FactionId.Player, 1200, 4606);

        AdvanceUndead(sim, 1);
        AdvanceUndead(sim, 25); // first bleed pulse at tick 26

        Assert.Equal(99997.0, groundEnemy.Hp, 6);
        Assert.Equal(99997.0, airEnemy.Hp, 6);
        Assert.Equal(mechEnemy.MaxHp, mechEnemy.Hp, 6);
        Assert.Equal(friend.MaxHp, friend.Hp, 6);

        AdvanceUndead(sim, 25); // second pulse -> cumulative -6 fixed HP (not % MaxHp, not doubled)
        Assert.Equal(99994.0, groundEnemy.Hp, 6);
        Assert.Equal(99994.0, airEnemy.Hp, 6);
        Assert.Equal(mechEnemy.MaxHp, mechEnemy.Hp, 6);
        Assert.Equal(friend.MaxHp, friend.Hp, 6);
    }

    [Fact]
    public void UndeadVsHumanAndChaos600TickAiSmokeIsDeterministicAndExceptionFree()
    {
        void RunPair(string playerRace, string enemyRace, ulong seed)
        {
            var a = NewSim(playerRace, enemyRace, seed, enableAi: true);
            var b = NewSim(playerRace, enemyRace, seed, enableAi: true);
            for (var i = 0; i < 600; i++)
            {
                a.Step();
                b.Step();
                Assert.Equal(BattleOutcome.Ongoing, a.Outcome);
            }

            Assert.Equal(600, a.Tick);
            Assert.Equal(a.RngState, b.RngState);
            Assert.Equal(a.Player.CastleHp, b.Player.CastleHp, 6);
            Assert.Equal(a.Enemy.CastleHp, b.Enemy.CastleHp, 6);
            Assert.Equal(a.Player.Gold, b.Player.Gold);
            Assert.Equal(a.Player.Kills, b.Player.Kills);
            Assert.Equal(a.GetAliveUnitCount(FactionId.Player), b.GetAliveUnitCount(FactionId.Player));
            Assert.Equal(a.GetAliveUnitCount(FactionId.Enemy), b.GetAliveUnitCount(FactionId.Enemy));
        }

        RunPair("不死", "人類", 2026);
        RunPair("人類", "不死", 2027);
        RunPair("不死", "混亂", 2028);
    }
}
