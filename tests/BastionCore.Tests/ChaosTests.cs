using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Chaos eighth-race coverage: 16-building slice contract and economy, hand-registered
/// units and h05I 666 variants, ANpa non-MagicBurst guard, ensnare/parasite/shadow-strike,
/// curses, capture orb, immolations and friendly/enemy auras, bloodlust, supreme roar,
/// ACsw slow, and the three rC functional buildings (obelisk, volcano, destruction
/// tower), plus AI determinism.
/// </summary>
public class ChaosTests
{
    private static readonly GameData Production =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] ChaosBuildings =
    {
        "h01I", "h026", "h02T",
        "h01D", "h03G", "h01X",
        "h01C", "h01P",
        "h009", "h02V",
        "h025", "h05I",
        "h007",
        "h01M", "h01F", "h01E",
    };

    private static readonly string[] Variant666Ids =
    {
        "n00M", "n00R", "n00Q", "n00N", "n00O", "n00P",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static long _nextInstanceId = 100000;

    private static GameData CreateRichFixture()
    {
        var chaos = Production.GetRaceSlice("混亂");
        var human = Production.GetRaceSlice("人類");
        var chaosRich = chaos with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = chaos.Castle with { MaxHp = 1000000 },
        };
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(chaosRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "混亂",
        string enemyRace = "人類",
        ulong seed = 17,
        bool enableAi = false) =>
        new(Rich, seed, enableAi, enableTechMode: false, enableNuclearMode: false, playerRace, enemyRace);

    private static int ToTicks(double seconds) =>
        Math.Max(1, (int)Math.Round(
            seconds * SimConstants.TicksPerSecond,
            MidpointRounding.AwayFromZero));

    private static UnitDefinition TestUnit(
        bool flying = false,
        bool hero = false,
        bool mechanical = false,
        int maxHp = 1000000,
        int armor = 0,
        string[]? abilityIds = null) =>
        Production.GetUnit("hfoo") with
        {
            MaxHp = maxHp,
            Armor = armor,
            ArmorType = ArmorType.None,
            HpRegen = 0,
            Abilities = UnitAbilityRules.Empty,
            ProductionAbilities = ProductionUnitAbilities.None,
            Passives = Array.Empty<UnitPassiveDefinition>(),
            AbilityIds = abilityIds ?? Array.Empty<string>(),
            MoveSpeed = 0,
            IsFlying = flying,
            TargetType = flying ? "air" : "ground",
            IsHero = hero,
            IsMechanical = mechanical,
            IsSapper = false,
            Level = 1,
        };

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        double? mana = null,
        double? y = null)
    {
        var unit = new UnitState(
            System.Threading.Interlocked.Increment(ref _nextInstanceId),
            owner,
            definition,
            BattleLane.Single,
            x,
            y ?? BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            Mana = mana ?? definition.ManaStart,
            SpawnProtectionTicksRemaining = 0,
        };
        MutableUnits(sim).Add(unit);
        return unit;
    }

    private static UnitState AddUnit(
        BattleSimulation sim,
        string unitId,
        FactionId owner,
        double x,
        double? mana = null,
        double? y = null) =>
        AddUnit(sim, Production.GetUnit(unitId), owner, x, mana, y);

    private static BuildingState AddBuilding(
        BattleSimulation sim,
        FactionId owner,
        string buildingId,
        int slotIndex = 0,
        double centerX = 400.0)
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

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static void SetTick(BattleSimulation sim, long tick) =>
        typeof(BattleSimulation).GetProperty(nameof(BattleSimulation.Tick))!
            .GetSetMethod(nonPublic: true)!.Invoke(sim, new object[] { tick });

    private static void AdvanceChaosTicks(BattleSimulation sim, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            SetTick(sim, sim.Tick + 1);
            CallVoid(sim, "UpdateChaosAbilities");
        }
    }

    // Advances both Tick and standard building cooldowns for chaos tower tests
    // that drive UpdateChaosFunctionalBuilding manually (iteration 86 standard CD).
    private static void AdvanceTowerCooldown(BattleSimulation sim, int ticks)
    {
        foreach (var building in sim.GetFaction(FactionId.Player).SlotsMutable)
        {
            if (building is { AttackCooldownTicksRemaining: > 0 })
            {
                building.AttackCooldownTicksRemaining = Math.Max(0, building.AttackCooldownTicksRemaining - ticks);
            }
        }

        SetTick(sim, sim.Tick + ticks);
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

    private static void DamageDirect(BattleSimulation sim, UnitState target, double damage, FactionId attackerOwner)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(UnitState), typeof(double), typeof(FactionId) },
            modifiers: null) ?? throw new MissingMethodException(nameof(BattleSimulation), "DamageUnit");
        target.SpawnProtectionTicksRemaining = 0;
        method.Invoke(sim, new object[] { target, damage, attackerOwner });
    }

    private static double ExpectedSpellDamage(BattleSimulation sim, UnitState target, double raw) =>
        CallResult<double>(sim, "ResolveSpellDamage", target, raw);

    [Fact]
    public void SliceContract_Has16BuildingsChainsAndEconomyAndChaosRules()
    {
        Assert.True(Production.TryGetRaceSlice("混亂", out var slice));
        Assert.Equal("混亂", slice.PlayerRace);
        Assert.Equal(ChaosBuildings, slice.Buildings);
        Assert.Equal(500, slice.StartingGold);
        Assert.Equal(125, slice.StartingLumber);
        Assert.Equal(7, slice.AiEconomy.OpeningBuildPool.Count);
        Assert.Equal(5, slice.AiEconomy.GrowthUpgradeIds.Count);
        Assert.Equal(new[] { "h01X" }, slice.AiEconomy.LateUpgradeIds);
        Assert.Equal(15, slice.AiPlan!.RootPlan.Count);
        Assert.Equal("h01D", slice.AiPlan.FallbackRootId);

        Assert.Equal("h01I", Production.GetBuilding("h026").PreviousBuildingId);
        Assert.Equal("h01I", Production.GetBuilding("h02T").PreviousBuildingId);
        Assert.Equal("h01D", Production.GetBuilding("h03G").PreviousBuildingId);
        Assert.Equal("h03G", Production.GetBuilding("h01X").PreviousBuildingId);
        Assert.Equal("h01D", Production.GetBuilding("h03G").PreviousBuildingId);
        Assert.Equal("h01C", Production.GetBuilding("h01P").PreviousBuildingId);
        Assert.Equal("h009", Production.GetBuilding("h02V").PreviousBuildingId);
        Assert.Null(Production.GetBuilding("h05I").PreviousBuildingId);

        Assert.True(Production.GetBuilding("h01P").IsLegendary);
        Assert.True(Production.GetBuilding("h01X").IsLegendary);
        Assert.True(Production.GetBuilding("h01E").IsLegendary);
        Assert.False(Production.GetBuilding("h025").IsLegendary);

        var rules = slice.ProductionRules!;
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h01I"]);
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h01X"]);
        Assert.Equal(0.18, rules.IncomeFactorByBuildingId["h01M"], 6);
        Assert.Equal(0.18, rules.IncomeFactorByBuildingId["h01F"], 6);
        Assert.Equal(0.24, rules.IncomeFactorByBuildingId["h01E"], 6);
        Assert.Equal(1.0, rules.LumberRefundFactorByBuildingId["h01I"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h01P"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h01X"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h01E"]);
        Assert.Contains("h01P", slice.LumberRefundExemptBuildingIds);
        Assert.Contains("h01X", slice.LumberRefundExemptBuildingIds);
        Assert.DoesNotContain("h025", slice.LumberRefundExemptBuildingIds);

        Assert.NotNull(rules.ChaosRules);
        Assert.Null(rules.NagaRules);
        var chaos = rules.ChaosRules!;
        Assert.Equal(3, chaos.Immolations.Count);
        Assert.Equal(2, chaos.Curses.Count);
        Assert.Equal(0.33, chaos.Curses[0].MissChance, 6);
        Assert.Equal(0.7, chaos.Curses[1].MissChance, 6);
        Assert.Equal(15.0, chaos.CaptureOrb.ChancePercent, 6);
        Assert.Equal(0.1, chaos.ShadowStrike.MoveSpeedFactor, 6);
        Assert.Equal(0.85, chaos.EnemySlowAuras[0].MoveSpeedFactor, 6);
        Assert.Equal(6, chaos.Volcano.MaxUnitTargets);
        Assert.Equal(0.4, chaos.Volcano.BuildingDamageFactor, 6);
        Assert.Equal(10, chaos.DestructionTower.MaxRandomDraws);
        Assert.False(chaos.DestructionTower.GrantBounty);
        Assert.Equal(6, chaos.SpawnReplacements["h05I"].Count);
        Assert.Equal(100.0, chaos.SpawnReplacements["h05I"].Sum(o => o.ProbabilityPercent), 6);

        var sim = NewSim();
        Assert.Equal(0, sim.GetLumberRefund(Production.GetBuilding("h01P")));
        Assert.True(sim.GetLumberRefund(Production.GetBuilding("h025")) > 0);
    }

    [Fact]
    public void HandRegisteredHiddenUnits_And666Variants_MatchSpec()
    {
        var expectedArmor = new (string Id, ArmorType Type)[]
        {
            ("n00M", ArmorType.Divine), ("n00R", ArmorType.Hero),
            ("n00Q", ArmorType.None), ("n00N", ArmorType.Small),
            ("n00O", ArmorType.Medium), ("n00P", ArmorType.Large),
        };
        foreach (var (id, armorType) in expectedArmor)
        {
            var unit = Production.GetUnit(id);
            Assert.Equal(armorType, unit.ArmorType);
            Assert.Equal(666, unit.MaxHp);
            Assert.Equal(6, unit.Armor);
            Assert.False(unit.IsHero);
            Assert.DoesNotContain("A07J", unit.AbilityIds);
        }

        var mutant = Production.GetUnit("n02V");
        Assert.Equal(350, mutant.MaxHp);
        Assert.Equal(150, mutant.ManaMax);
        Assert.Equal(150, mutant.ManaStart);
        Assert.False(mutant.IsSapper);

        var nightmare = Production.GetUnit("n01S");
        Assert.Equal(400, nightmare.MaxHp);
        Assert.Equal(ArmorType.Divine, nightmare.ArmorType);
        Assert.False(nightmare.IsSapper);
    }

    [Fact]
    public void AnpaAbilities_AreClaimedByChaosAndNeverMagicBurst()
    {
        Assert.Contains("A06I", Production.GetUnit("z000").AbilityIds);
        Assert.Contains("A0FT", Production.GetUnit("z001").AbilityIds);
        Assert.Contains("A03S", Production.GetUnit("n011").AbilityIds);

        Assert.Null(Production.GetUnit("z000").ProductionAbilities.MagicBurst);
        Assert.Null(Production.GetUnit("z001").ProductionAbilities.MagicBurst);
        Assert.Null(Production.GetUnit("n011").ProductionAbilities.MagicBurst);
    }

    [Fact]
    public void SpawnReplacement_ProducesWeighted666Variants_WithoutDoubleSpawning()
    {
        var sim = NewSim(seed: 123);
        var building = AddBuilding(sim, FactionId.Player, "h05I", slotIndex: 0);
        var prototype = Production.GetUnit("n02F");
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        const int rolls = 20000;
        for (var i = 0; i < rolls; i++)
        {
            var picked = CallResult<UnitDefinition>(
                sim, "ChaosSpawnDefinitionOverride", building, prototype);
            Assert.Contains(picked.Id, Variant666Ids);
            Assert.NotEqual("n02F", picked.Id);
            counts[picked.Id] = counts.GetValueOrDefault(picked.Id) + 1;
        }

        Assert.Equal(6, counts.Count);
        double Share(string id) => counts.GetValueOrDefault(id) / (double)rolls;
        Assert.InRange(Share("n00M"), 0.035, 0.065);
        Assert.InRange(Share("n00R"), 0.075, 0.105);
        foreach (var id in new[] { "n00Q", "n00N", "n00O", "n00P" })
        {
            Assert.InRange(Share(id), 0.195, 0.235);
        }

        // Non-configured building returns the classic definition untouched.
        var normalBuilding = AddBuilding(sim, FactionId.Player, "h01I", slotIndex: 1);
        Assert.Same(prototype, CallResult<UnitDefinition>(
            sim, "ChaosSpawnDefinitionOverride", normalBuilding, prototype));

        // Real spawn path: each spawn replaces n02F with exactly ONE variant (no Ic double-spawn).
        var before = MutableUnits(sim).Count;
        for (var i = 0; i < 8; i++)
        {
            var countBefore = MutableUnits(sim).Count;
            CallVoid(sim, "SpawnUnitFromBuilding", building, sim.GetFaction(FactionId.Player));
            Assert.Equal(countBefore + 1, MutableUnits(sim).Count);
        }

        var spawned = MutableUnits(sim).Skip(before).ToArray();
        Assert.Equal(8, spawned.Length);
        Assert.All(spawned, unit => Assert.Contains(unit.Definition.Id, Variant666Ids));
    }

    [Fact]
    public void Ensnare_GroundsAirEnemiesOnly_AndRespectsCooldownAndRange()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "z000", FactionId.Player, 1000);
        var nearAir = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1150);
        var groundEnemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1050);
        var farAir = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1700);

        CallVoid(sim, "UpdateChaosAbilities");

        Assert.True(nearAir.RootTicksRemaining > 0);
        Assert.True(nearAir.GroundedTicksRemaining > 0);
        Assert.Equal("ground", nearAir.EffectiveTargetType);
        Assert.Equal(0, groundEnemy.RootTicksRemaining);
        Assert.Equal(0, groundEnemy.GroundedTicksRemaining);
        Assert.Equal(0, farAir.RootTicksRemaining);

        // Cooldown is 6s: a second airborne target cannot be ensnared immediately.
        var secondAir = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1180);
        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(0, secondAir.RootTicksRemaining);

        AdvanceChaosTicks(sim, ToTicks(6));
        Assert.True(secondAir.RootTicksRemaining > 0);
        Assert.NotNull(caster);
    }

    [Fact]
    public void Curse_A01GAndA0BJ_ApplyMissChanceSpendManaAndExpire()
    {
        var sim33 = NewSim(seed: 31);
        var succubus = AddUnit(sim33, "n008", FactionId.Player, 1000, mana: 150);
        var target33 = AddUnit(sim33, TestUnit(), FactionId.Enemy, 1300);
        CallVoid(sim33, "UpdateChaosAbilities");
        Assert.Equal(100.0, succubus.Mana, 6);

        var misses33 = 0;
        for (var i = 0; i < 20000; i++)
        {
            if (CallResult<bool>(sim33, "ChaosAttackMisses", target33, succubus))
            {
                misses33++;
            }
        }

        Assert.InRange(misses33 / 20000.0, 0.28, 0.38);

        // Uncursed attacker never misses through this channel.
        var cleanAttacker = AddUnit(sim33, TestUnit(), FactionId.Enemy, 1300);
        for (var i = 0; i < 2000; i++)
        {
            Assert.False(CallResult<bool>(sim33, "ChaosAttackMisses", cleanAttacker, succubus));
        }

        var sim70 = NewSim(seed: 77);
        var queen = AddUnit(sim70, "n02D", FactionId.Player, 1000, mana: 250);
        var target70 = AddUnit(sim70, TestUnit(), FactionId.Enemy, 1300);
        CallVoid(sim70, "UpdateChaosAbilities");
        Assert.Equal(180.0, queen.Mana, 6);

        var misses70 = 0;
        for (var i = 0; i < 20000; i++)
        {
            if (CallResult<bool>(sim70, "ChaosAttackMisses", target70, queen))
            {
                misses70++;
            }
        }

        Assert.InRange(misses70 / 20000.0, 0.65, 0.75);

        // Expiry is pure query (Tick >= expiry): zero misses even before cleanup tick runs.
        queen.Mana = 0;
        SetTick(sim70, ToTicks(20) + 1);
        for (var i = 0; i < 1000; i++)
        {
            Assert.False(CallResult<bool>(sim70, "ChaosAttackMisses", target70, queen));
        }
    }

    [Fact]
    public void ShadowStrike_InstantDamageDotSlowAndCooldown()
    {
        var sim = NewSim();
        var carrierDef = TestUnit() with { AbilityIds = new[] { "A0FX" } };
        var carrier = AddUnit(sim, carrierDef, FactionId.Player, 1000);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 1150);
        var attack = carrier.Definition.PrimaryAttack;

        CallVoid(sim, "ApplyChaosOnHit", carrier, target, attack, 0.0);
        var expectedInstant = ExpectedSpellDamage(sim, target, 50.0);
        Assert.Equal(expectedInstant, target.MaxHp - target.Hp, 4);
        Assert.Equal(0.1, CallResult<double>(sim, "ChaosMoveSpeedFactor", target), 6);
        Assert.Equal(0.1, CallResult<double>(sim, "ChaosAttackSpeedSlowFactor", target), 6);

        // Independent 10s cooldown blocks an immediate second shadow strike.
        CallVoid(sim, "ApplyChaosOnHit", carrier, target, attack, 0.0);
        Assert.Equal(expectedInstant, target.MaxHp - target.Hp, 4);

        // First DoT tick lands after 2.0s (50 ticks).
        AdvanceChaosTicks(sim, 51);
        var expectedOneTick = expectedInstant + ExpectedSpellDamage(sim, target, 10.0);
        Assert.Equal(expectedOneTick, target.MaxHp - target.Hp, 4);

        // Slow expires after slow_duration_seconds (10.01s -> 250 ticks) via pure query.
        SetTick(sim, ToTicks(10.01) + 1);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosMoveSpeedFactor", target), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosAttackSpeedSlowFactor", target), 6);
    }

    [Fact]
    public void Immolation_A0D4AndA0CI_DamageEnemiesOnlyInRadius()
    {
        // n01S has empty AbilityIds in PC; A0CI matches through unit_ids binding.
        var simA = NewSim();
        var nightmare = AddUnit(simA, "n01S", FactionId.Player, 1000);
        var enemyNear = AddUnit(simA, TestUnit(), FactionId.Enemy, 1100);
        var enemyAir = AddUnit(simA, TestUnit(flying: true), FactionId.Enemy, 1300);
        var enemyFar = AddUnit(simA, TestUnit(), FactionId.Enemy, 2000);
        var allyNear = AddUnit(simA, TestUnit(), FactionId.Player, 1050);

        AdvanceChaosTicks(simA, 25); // 1s -> two 0.5s pulses of dps * 0.5
        var expectedA = 2 * ExpectedSpellDamage(simA, enemyNear, 15.0);
        Assert.Equal(expectedA, enemyNear.MaxHp - enemyNear.Hp, 3);
        Assert.Equal(expectedA, enemyAir.MaxHp - enemyAir.Hp, 3);
        Assert.Equal(0.0, enemyFar.MaxHp - enemyFar.Hp, 6);
        Assert.Equal(0.0, allyNear.MaxHp - allyNear.Hp, 6);
        Assert.True(nightmare.IsAlive);

        // A0D4 on real n02D (200 dps, radius 280) matched by AbilityIds.
        var simB = NewSim();
        AddUnit(simB, "n02D", FactionId.Player, 1000);
        var queenVictim = AddUnit(simB, TestUnit(), FactionId.Enemy, 1100);
        var queenFar = AddUnit(simB, TestUnit(), FactionId.Enemy, 1500);

        AdvanceChaosTicks(simB, 25);
        Assert.Equal(2 * ExpectedSpellDamage(simB, queenVictim, 100.0), queenVictim.MaxHp - queenVictim.Hp, 3);
        Assert.Equal(0.0, queenFar.MaxHp - queenFar.Hp, 6);
    }

    [Fact]
    public void EnemySlowAura_S008_SlowsEnemiesNotAllies()
    {
        var sim = NewSim();
        AddUnit(sim, TestUnit(abilityIds: new[] { "S008" }), FactionId.Player, 1000);
        var enemyNear = AddUnit(sim, TestUnit(), FactionId.Enemy, 1100);
        var enemyFar = AddUnit(sim, TestUnit(), FactionId.Enemy, 1400);
        var allyNear = AddUnit(sim, TestUnit(), FactionId.Player, 1050);

        CallVoid(sim, "UpdateChaosAbilities");

        Assert.Equal(0.85, CallResult<double>(sim, "ChaosMoveSpeedFactor", enemyNear), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosAttackSpeedSlowFactor", enemyNear), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosMoveSpeedFactor", enemyFar), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosMoveSpeedFactor", allyNear), 6);
        // End-to-end wiring through ProductionMoveSpeedFactor.
        Assert.Equal(0.85, sim.GetProductionMoveSpeedFactor(enemyNear.InstanceId), 6);
    }

    [Fact]
    public void EnemyArmorAuras_ShredEnemiesNotAllies_TakeStrongestWithoutStacking()
    {
        var sim = NewSim();
        AddUnit(sim, TestUnit(abilityIds: new[] { "A0D0" }), FactionId.Player, 1000);
        AddUnit(sim, TestUnit(abilityIds: new[] { "A0FU" }), FactionId.Player, 1005);
        AddUnit(sim, TestUnit(abilityIds: new[] { "A0FU" }), FactionId.Player, 1010);
        var enemy = AddUnit(sim, TestUnit(armor: 10), FactionId.Enemy, 1100);
        var ally = AddUnit(sim, TestUnit(armor: 10), FactionId.Player, 1100);

        CallVoid(sim, "UpdateChaosAbilities");

        // -3 and -4 overlap -> max reduction is 4 (not sum 7, not stacked -4 twice).
        Assert.Equal(4.0, CallResult<double>(sim, "ChaosEnemyArmorShred", enemy), 6);
        Assert.Equal(0.0, CallResult<double>(sim, "ChaosEnemyArmorShred", ally), 6);
        Assert.Equal(ArmorFormula.DamageFactor(6.0), CallResult<double>(sim, "ArmorFactorFor", enemy), 6);
        Assert.Equal(ArmorFormula.DamageFactor(10.0), CallResult<double>(sim, "ArmorFactorFor", ally), 6);
    }

    [Fact]
    public void UnholyAuras_RegenAndSpeed_TakeMaxRespectFlyingFlag()
    {
        // A0AP (660r, +10% spd, +3 regen, flying allowed) overlaps A0BE (600r, +6% spd, +2.4 regen, no flying).
        var sim = NewSim();
        AddUnit(sim, TestUnit(abilityIds: new[] { "A0AP" }), FactionId.Player, 1000);
        AddUnit(sim, TestUnit(abilityIds: new[] { "A0BE" }), FactionId.Player, 1010);
        var groundAlly = AddUnit(sim, TestUnit(), FactionId.Player, 1100);
        var flyingAlly = AddUnit(sim, TestUnit(flying: true), FactionId.Player, 1120);
        groundAlly.Hp -= 500;
        flyingAlly.Hp -= 500;

        AdvanceChaosTicks(sim, 25); // 1 second

        Assert.Equal(1.10, CallResult<double>(sim, "ChaosMoveSpeedFactor", groundAlly), 6);
        Assert.Equal(1.10, CallResult<double>(sim, "ChaosMoveSpeedFactor", flyingAlly), 6);
        Assert.Equal(3.0, groundAlly.Hp - (groundAlly.MaxHp - 500), 4);
        Assert.Equal(3.0, flyingAlly.Hp - (flyingAlly.MaxHp - 500), 4);

        // A0BE alone does not affect flying allies.
        var simB = NewSim();
        AddUnit(simB, TestUnit(abilityIds: new[] { "A0BE" }), FactionId.Player, 1000);
        var groundOnly = AddUnit(simB, TestUnit(), FactionId.Player, 1100);
        var flyOnly = AddUnit(simB, TestUnit(flying: true), FactionId.Player, 1120);
        groundOnly.Hp -= 500;
        flyOnly.Hp -= 500;
        AdvanceChaosTicks(simB, 25);
        Assert.Equal(1.06, CallResult<double>(simB, "ChaosMoveSpeedFactor", groundOnly), 6);
        Assert.Equal(1.0, CallResult<double>(simB, "ChaosMoveSpeedFactor", flyOnly), 6);
        Assert.Equal(2.4, groundOnly.Hp - (groundOnly.MaxHp - 500), 4);
        Assert.Equal(0.0, flyOnly.Hp - (flyOnly.MaxHp - 500), 4);
    }

    [Fact]
    public void Bloodlust_BoostsAttackSpeedAndWeaponCooldown_SpendsManaAndCooldown()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n02W", FactionId.Player, 1000, mana: 150);
        var ally = AddUnit(sim, TestUnit(), FactionId.Player, 1100);

        CallVoid(sim, "UpdateChaosAbilities");

        // Nearest unbuffed target is self (distance 0); next unbuffed is ally after 6s CD.
        Assert.Equal(110.0, caster.Mana, 6);
        Assert.Equal(0.3, CallResult<double>(sim, "ChaosAttackSpeedBonus", caster), 6);

        AdvanceChaosTicks(sim, ToTicks(6));
        Assert.Equal(70.0, caster.Mana, 6);
        Assert.Equal(0.3, CallResult<double>(sim, "ChaosAttackSpeedBonus", ally), 6);

        // WeaponCooldownTicks = base * 25 / (1 + haste) -> 25 / 1.3 for +30% bloodlust haste.
        var cooldownTicks = CallResult<double>(sim, "WeaponCooldownTicks", ally, 1.0);
        Assert.Equal(25.0 / 1.3, cooldownTicks, 4);

        // Cooldown blocks a third immediate cast.
        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(70.0, caster.Mana, 6);
    }

    [Fact]
    public void SupremeRoar_TriggerRadiusAndBuffAndCooldownAndExpiry()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n011", FactionId.Player, 1000);
        var allyNear = AddUnit(sim, TestUnit(armor: 10), FactionId.Player, 1100);
        var allyFar = AddUnit(sim, TestUnit(armor: 10), FactionId.Player, 1800);

        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosWeaponDamageFactor", allyNear), 6);

        // Airborne enemies alone do not trigger the ground/nonhero outer shell.
        var airEnemy = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1100);
        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosWeaponDamageFactor", allyNear), 6);

        var groundEnemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1300);
        CallVoid(sim, "UpdateChaosAbilities");

        Assert.Equal(1.6, CallResult<double>(sim, "ChaosWeaponDamageFactor", allyNear), 6);
        Assert.Equal(1.6, CallResult<double>(sim, "ChaosWeaponDamageFactor", caster), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosWeaponDamageFactor", allyFar), 6);
        Assert.Equal(ArmorFormula.DamageFactor(15.0), CallResult<double>(sim, "ArmorFactorFor", allyNear), 6);

        // Cooldown 25s prevents immediate re-cast on newly arrived allies.
        var lateAlly = AddUnit(sim, TestUnit(armor: 10), FactionId.Player, 1120);
        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosWeaponDamageFactor", lateAlly), 6);

        AdvanceChaosTicks(sim, ToTicks(25));
        Assert.Equal(1.6, CallResult<double>(sim, "ChaosWeaponDamageFactor", lateAlly), 6);

        // Duration 15s expiry: remove enemies from trigger range so it cannot re-cast.
        airEnemy.X = 5000;
        groundEnemy.X = 5000;
        AdvanceChaosTicks(sim, ToTicks(15) + 1);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosWeaponDamageFactor", allyNear), 6);
        Assert.Equal(ArmorFormula.DamageFactor(10.0), CallResult<double>(sim, "ArmorFactorFor", allyNear), 6);
    }

    [Fact]
    public void SlowAutocast_ACsw_ByOwnerUnitId_SlowsEnemyAndConsumesMana()
    {
        var sim = NewSim();
        var mutant = AddUnit(sim, "n02V", FactionId.Player, 1000, mana: 150);
        var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200);
        var ally = AddUnit(sim, TestUnit(), FactionId.Player, 1050);

        CallVoid(sim, "UpdateChaosAbilities");

        Assert.Equal(100.0, mutant.Mana, 6);
        Assert.Equal(0.4, CallResult<double>(sim, "ChaosMoveSpeedFactor", enemy), 6);
        Assert.Equal(0.75, CallResult<double>(sim, "ChaosAttackSpeedSlowFactor", enemy), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosMoveSpeedFactor", ally), 6);

        // CD 8s prevents immediate recast.
        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(100.0, mutant.Mana, 6);

        // Duration 20s expiry (with no mana to recast).
        mutant.Mana = 0;
        AdvanceChaosTicks(sim, ToTicks(20) + 1);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosMoveSpeedFactor", enemy), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "ChaosAttackSpeedSlowFactor", enemy), 6);
    }

    [Fact]
    public void CaptureOrb_ChangesOwnerResetsFlagsAndRespectsCooldownHeroCap()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, "n02D", FactionId.Player, 1000);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 1080);
        target.IsBombardingCastle = true;
        var attack = queen.Definition.PrimaryAttack;

        for (var i = 0; i < 5000 && target.Owner == FactionId.Enemy; i++)
        {
            CallVoid(sim, "ApplyChaosOnHit", queen, target, attack, 10.0);
        }

        Assert.Equal(FactionId.Player, target.Owner);
        Assert.False(target.IsBombardingCastle);
        Assert.True(target.Hp <= target.MaxHp);

        // 5s cooldown armed: a second enemy cannot be captured while it runs.
        var second = AddUnit(sim, TestUnit(), FactionId.Enemy, 1080);
        for (var i = 0; i < 2000; i++)
        {
            CallVoid(sim, "ApplyChaosOnHit", queen, second, attack, 10.0);
        }

        Assert.Equal(FactionId.Enemy, second.Owner);

        // Exclude hero flag.
        var heroSim = NewSim();
        var heroQueen = AddUnit(heroSim, "n02D", FactionId.Player, 1000);
        var heroTarget = AddUnit(heroSim, TestUnit(hero: true), FactionId.Enemy, 1080);
        for (var i = 0; i < 500; i++)
        {
            CallVoid(heroSim, "ApplyChaosOnHit", heroQueen, heroTarget, heroQueen.Definition.PrimaryAttack, 0.0);
        }

        Assert.Equal(FactionId.Enemy, heroTarget.Owner);

        // Respect unit cap: cap full -> no capture even on non-cooldown rolls.
        var capSim = NewSim();
        var capQueen = AddUnit(capSim, "n02D", FactionId.Player, 1000);
        var cap = capSim.GetMaxAliveUnits(FactionId.Player);
        Assert.True(cap > 0);
        while (capSim.GetAliveUnitCount(FactionId.Player) < cap)
        {
            AddUnit(capSim, TestUnit(), FactionId.Player, 500);
        }

        var capTarget = AddUnit(capSim, TestUnit(), FactionId.Enemy, 1080);
        for (var i = 0; i < 500; i++)
        {
            CallVoid(capSim, "ApplyChaosOnHit", capQueen, capTarget, capQueen.Definition.PrimaryAttack, 0.0);
        }

        Assert.Equal(FactionId.Enemy, capTarget.Owner);
        Assert.Equal(cap, capSim.GetAliveUnitCount(FactionId.Player));
    }

    [Fact]
    public void Parasite_FriendlyHostDeathQueuesSummon_AndExpiryDoesNotSummonAndRespectsCap()
    {
        // Scenario 1: active parasite summons n02V for caster owner on host death,
        // but never mutates _units inside the death callback.
        var sim = NewSim();
        var caster = AddUnit(sim, "z001", FactionId.Player, 1000, mana: 200);
        var host = AddUnit(sim, TestUnit(), FactionId.Player, 1150);
        AddUnit(sim, TestUnit(), FactionId.Enemy, 2500);

        CallVoid(sim, "UpdateChaosAbilities");
        Assert.Equal(150.0, caster.Mana, 6);

        var countBeforeDeath = MutableUnits(sim).Count;
        DamageDirect(sim, host, host.MaxHp + 1000, FactionId.Enemy);
        Assert.Equal(countBeforeDeath, MutableUnits(sim).Count);
        Assert.DoesNotContain(MutableUnits(sim), u => u.Definition.Id == "n02V");

        CallVoid(sim, "UpdateChaosAbilities");
        var spawned = MutableUnits(sim).Where(u => u.Definition.Id == "n02V" && u.IsAlive).ToArray();
        Assert.Single(spawned);
        Assert.Equal(FactionId.Player, spawned[0].Owner);
        Assert.Equal(host.X, spawned[0].X, 4);
        Assert.Equal(host.Y, spawned[0].Y, 4);

        // Scenario 2: natural 30s expiry -> no summon when host later dies.
        var simExpiry = NewSim();
        var casterExpiry = AddUnit(simExpiry, "z001", FactionId.Player, 1000, mana: 200);
        var hostExpiry = AddUnit(simExpiry, TestUnit(), FactionId.Player, 1150);
        CallVoid(simExpiry, "UpdateChaosAbilities");
        casterExpiry.X = 5000.0; // out of 300 parasite range so 12s cooldown cannot recast within 30s
        AdvanceChaosTicks(simExpiry, ToTicks(30) + 1);
        DamageDirect(simExpiry, hostExpiry, hostExpiry.MaxHp + 1000, FactionId.Enemy);
        CallVoid(simExpiry, "UpdateChaosAbilities");
        Assert.DoesNotContain(MutableUnits(simExpiry), u => u.Definition.Id == "n02V");

        // Scenario 3: population cap respected on death summon (host death frees a slot,
        // so refill to full cap with living units before draining the summon queue).
        var simCap = NewSim();
        AddUnit(simCap, "z001", FactionId.Player, 1000, mana: 200);
        var hostCap = AddUnit(simCap, TestUnit(), FactionId.Player, 1150);
        CallVoid(simCap, "UpdateChaosAbilities");
        var cap = simCap.GetMaxAliveUnits(FactionId.Player);

        DamageDirect(simCap, hostCap, hostCap.MaxHp + 1000, FactionId.Enemy);
        while (simCap.GetAliveUnitCount(FactionId.Player) < cap)
        {
            AddUnit(simCap, TestUnit(), FactionId.Player, 600);
        }

        CallVoid(simCap, "UpdateChaosAbilities");
        Assert.Equal(cap, simCap.GetAliveUnitCount(FactionId.Player));
        Assert.DoesNotContain(MutableUnits(simCap), u => u.Definition.Id == "n02V" && u.IsAlive);
    }

    [Fact]
    public void NightmareObelisk_DotDamagesOrganicGroundEnemyAndSummonsN01SOnDeath()
    {
        var sim = NewSim();
        var obelisk = AddBuilding(sim, FactionId.Player, "h01M", slotIndex: 0, centerX: 400);
        var organic = AddUnit(sim, TestUnit(), FactionId.Enemy, 1000);
        var mech = AddUnit(sim, TestUnit(mechanical: true), FactionId.Enemy, 1100);
        var hero = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 1200);

        // Initial cooldown 20s from completion before first cast.
        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", obelisk));
        AdvanceTowerCooldown(sim, ToTicks(20) - 1);
        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", obelisk));
        Assert.Equal(organic.MaxHp, organic.Hp, 6);

        AdvanceTowerCooldown(sim, 1);
        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", obelisk));
        AdvanceChaosTicks(sim, 25); // 1s -> 2 pulses of 150 * 0.5 raw spell damage

        var expectedLoss = 2 * ExpectedSpellDamage(sim, organic, 75.0);
        Assert.Equal(expectedLoss, organic.MaxHp - organic.Hp, 3);
        Assert.Equal(mech.MaxHp, mech.Hp, 6);
        Assert.Equal(hero.MaxHp, hero.Hp, 6);

        // Kill organic before 15s expiry -> summon n01S on next UpdateChaosAbilities, never in callback.
        var countBeforeDeath = MutableUnits(sim).Count;
        DamageDirect(sim, organic, organic.MaxHp + 1000, FactionId.Player);
        Assert.Equal(countBeforeDeath, MutableUnits(sim).Count);
        Assert.DoesNotContain(MutableUnits(sim), u => u.Definition.Id == "n01S");

        CallVoid(sim, "UpdateChaosAbilities");
        var nightmares = MutableUnits(sim).Where(u => u.Definition.Id == "n01S" && u.IsAlive).ToArray();
        Assert.Single(nightmares);
        Assert.Equal(FactionId.Player, nightmares[0].Owner);
        Assert.Equal(organic.X, nightmares[0].X, 4);
    }

    [Fact]
    public void Volcano_AreaGroundDamageMaxTargets40PercentBuildingDamageAndExpiry()
    {
        var sim = NewSim();
        var volcano = AddBuilding(sim, FactionId.Player, "h01F", slotIndex: 0, centerX: 400);
        var groundUnits = new List<UnitState>();
        for (var i = 0; i < 8; i++)
        {
            groundUnits.Add(AddUnit(sim, TestUnit(), FactionId.Enemy, 1200 + i * 10));
        }

        var flyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1205, y: BattleGeometry.LaneCenterY(BattleLane.Single) + 1);

        var humanNormal = Production.GetRaceSlice("人類").Buildings
            .Select(id => Production.GetBuilding(id))
            .First(b => !b.IsLegendary);
        var enemyBuilding = AddBuilding(sim, FactionId.Enemy, humanNormal.Id, slotIndex: 1, centerX: 1230);
        var buildingBefore = enemyBuilding.Hp;

        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", volcano));
        AdvanceTowerCooldown(sim, ToTicks(12)); // full 12s initial cooldown
        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", volcano));

        // Duration 2.75s -> ToTicks = 69 ticks, 11 pulses of 0.25s (25 raw spell damage each).
        AdvanceChaosTicks(sim, ToTicks(2.75));

        var damaged = groundUnits.Where(u => u.Hp < u.MaxHp - 1e-6).ToArray();
        var untouched = groundUnits.Where(u => u.Hp >= u.MaxHp - 1e-6).ToArray();
        Assert.Equal(6, damaged.Length); // max_unit_targets = 6 nearest per pulse
        Assert.Equal(2, untouched.Length);
        foreach (var unit in damaged)
        {
            Assert.Equal(11 * ExpectedSpellDamage(sim, unit, 25.0), unit.MaxHp - unit.Hp, 3);
        }

        // Ground-only flames: flying unit untouched.
        Assert.Equal(flyer.MaxHp, flyer.Hp, 6);
        // Building takes dps * 0.4 = 40 dps -> 40 * 2.75 = 110 raw damage.
        Assert.Equal(110.0, buildingBefore - enemyBuilding.Hp, 3);

        // Expired zone deals no further damage.
        var hpAfterExpiry = groundUnits.Sum(u => u.Hp);
        AdvanceChaosTicks(sim, 20);
        Assert.Equal(hpAfterExpiry, groundUnits.Sum(u => u.Hp), 6);
    }

    [Fact]
    public void Volcano_SkipsUnderConstructionBuildings()
    {
        var sim = NewSim();
        var volcano = AddBuilding(sim, FactionId.Player, "h01F", slotIndex: 0, centerX: 400);
        AddUnit(sim, TestUnit(), FactionId.Enemy, 1200);

        var humanNormal = Production.GetRaceSlice("人類").Buildings
            .Select(id => Production.GetBuilding(id))
            .First(b => !b.IsLegendary);
        var site = AddBuilding(sim, FactionId.Enemy, humanNormal.Id, slotIndex: 1, centerX: 1205);
        site.IsUnderConstruction = true;

        CallVoid(sim, "UpdateChaosFunctionalBuilding", volcano);
        AdvanceTowerCooldown(sim, ToTicks(12));
        CallVoid(sim, "UpdateChaosFunctionalBuilding", volcano);
        AdvanceChaosTicks(sim, ToTicks(2.75) + 2);

        Assert.Equal(site.MaxHp, site.Hp, 6);
    }

    [Fact]
    public void DestructionTower_KillsNonLegendaryWithoutBounty_AndNeverCastle()
    {
        var sim = NewSim(seed: 9);
        var tower = AddBuilding(sim, FactionId.Player, "h01E", slotIndex: 0, centerX: 400);
        var humanNormal = Production.GetRaceSlice("人類").Buildings
            .Select(id => Production.GetBuilding(id))
            .First(b => !b.IsLegendary);
        var victim = AddBuilding(sim, FactionId.Enemy, humanNormal.Id, slotIndex: 1, centerX: 1500);
        var site = AddBuilding(sim, FactionId.Enemy, humanNormal.Id, slotIndex: 2, centerX: 1500);
        site.IsUnderConstruction = true;

        var goldBefore = sim.Player.Gold;
        var bountyBefore = sim.Player.BountyGoldEarned;
        var castleHpBefore = sim.Enemy.CastleHp;

        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", tower));
        Assert.False(victim.IsDestroyed); // 50s initial cooldown

        AdvanceTowerCooldown(sim, ToTicks(50));
        Assert.True(CallResult<bool>(sim, "UpdateChaosFunctionalBuilding", tower));

        Assert.True(victim.IsDestroyed);
        Assert.Equal(0.0, victim.Hp, 6);
        Assert.Null(sim.GetFaction(FactionId.Enemy).SlotsMutable[1]);
        Assert.False(site.IsDestroyed);
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal(bountyBefore, sim.Player.BountyGoldEarned);
        Assert.Equal(castleHpBefore, sim.Enemy.CastleHp);
    }

    [Fact]
    public void DestructionTower_AllLegendaryTenDrawsTerminateAndNeverDestroyThem()
    {
        var sim = NewSim(seed: 13);
        var tower = AddBuilding(sim, FactionId.Player, "h01E", slotIndex: 0, centerX: 400);
        var humanSlice = Production.GetRaceSlice("人類");
        var legendaryIds = humanSlice.Buildings
            .Select(id => Production.GetBuilding(id))
            .Where(b => b.IsLegendary)
            .Select(b => b.Id)
            .ToArray();
        Assert.NotEmpty(legendaryIds);
        var normalId = humanSlice.Buildings
            .Select(id => Production.GetBuilding(id))
            .First(b => !b.IsLegendary).Id;

        var legendaries = new List<BuildingState>();
        for (var i = 0; i < 4; i++)
        {
            legendaries.Add(AddBuilding(sim, FactionId.Enemy, legendaryIds[i % legendaryIds.Length], i + 1, 1500));
        }

        // All-legendary pool: repeated 50s cycles must finish quickly (bounded 10-draw loop) and kill nothing.
        CallVoid(sim, "UpdateChaosFunctionalBuilding", tower);
        var watch = Stopwatch.StartNew();
        for (var round = 0; round < 20; round++)
        {
            AdvanceTowerCooldown(sim, ToTicks(50));
            CallVoid(sim, "UpdateChaosFunctionalBuilding", tower);
        }

        watch.Stop();
        Assert.True(watch.Elapsed.TotalSeconds < 5.0);
        Assert.All(legendaries, b => Assert.False(b.IsDestroyed));

        // Mixed pool: legendaries still never die, non-legendary gets drawn and killed.
        var mixedVictim = AddBuilding(sim, FactionId.Enemy, normalId, slotIndex: 8, centerX: 1500);
        for (var round = 0; round < 25 && !mixedVictim.IsDestroyed; round++)
        {
            AdvanceTowerCooldown(sim, ToTicks(50));
            CallVoid(sim, "UpdateChaosFunctionalBuilding", tower);
        }

        Assert.True(mixedVictim.IsDestroyed);
        Assert.All(legendaries, b => Assert.False(b.IsDestroyed));
        Assert.True(sim.Enemy.CastleHp > 900000);
    }

    [Fact]
    public void ChaosSimulation_600TickAiMatchesAreDeterministic()
    {
        foreach (var (playerRace, enemyRace, seed) in new[]
                 {
                     ("混亂", "人類", (ulong)42),
                     ("混亂", "混亂", (ulong)7),
                 })
        {
            BattleSimulation Make() => new(
                Rich, seed, enableAi: true, enableTechMode: false, enableNuclearMode: false,
                playerRace, enemyRace);

            var first = Make();
            var second = Make();
            SimHarness.StepTicks(first, 600);
            SimHarness.StepTicks(second, 600);

            Assert.Equal(first.Tick, second.Tick);
            Assert.Equal(600, first.Tick);
            Assert.Equal(first.Outcome, second.Outcome);
            Assert.Equal(first.Player.CastleHp, second.Player.CastleHp, 6);
            Assert.Equal(first.Enemy.CastleHp, second.Enemy.CastleHp, 6);
            Assert.Equal(first.RngState, second.RngState);

            var firstSnapshot = first.Units
                .Select(u => (u.Owner, u.Definition.Id, X: Math.Round(u.X, 4), Hp: Math.Round(u.Hp, 4), Mana: Math.Round(u.Mana, 4)))
                .ToArray();
            var secondSnapshot = second.Units
                .Select(u => (u.Owner, u.Definition.Id, X: Math.Round(u.X, 4), Hp: Math.Round(u.Hp, 4), Mana: Math.Round(u.Mana, 4)))
                .ToArray();
            Assert.Equal(firstSnapshot, secondSnapshot);
        }
    }
}
