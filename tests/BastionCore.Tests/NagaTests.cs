using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Naga seventh-race coverage: 16-building slice contract, hand-registered
/// summon/split units, per-level poison, murloc double spawn, carapace and mana
/// shield damage rules, ACtb/AUcs on-attack spells, queen purge (never MagicBurst),
/// timed-life summon, three-generation hydra splits, four functional buildings
/// (including permanent Owner change on siren charm) and AI/determinism smoke.
/// </summary>
public class NagaTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] NagaProductionBuildings =
    {
        "h00H", "h020", "h022",
        "h00J", "h02X", "h05F",
        "h01B", "h02W",
        "h00F", "h032",
        "h01Z", "h01Y",
    };

    private static readonly string[] NagaFunctionalBuildings =
    {
        "h00G", "h00I", "h00N", "h00M",
    };

    private static readonly string[] NagaBuildings =
        NagaProductionBuildings.Concat(NagaFunctionalBuildings).ToArray();

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var naga = Production.GetRaceSlice("納迦");
        var human = Production.GetRaceSlice("人類");
        var nagaRich = naga with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = naga.Castle with { MaxHp = 1000000 },
        };
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(nagaRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "納迦",
        string enemyRace = "人類",
        ulong seed = 17,
        bool enableAi = false) =>
        new(Rich, seed, enableAi, enableTechMode: false, enableNuclearMode: false, playerRace, enemyRace);

    private static UnitDefinition TestUnit(bool flying = false, bool hero = false, int maxHp = 100000) =>
        Production.GetUnit("hfoo") with
        {
            MaxHp = maxHp,
            Armor = 0,
            ArmorType = ArmorType.None,
            HpRegen = 0,
            Abilities = UnitAbilityRules.Empty,
            ProductionAbilities = ProductionUnitAbilities.None,
            Passives = Array.Empty<UnitPassiveDefinition>(),
            MoveSpeed = 0,
            IsFlying = flying,
            TargetType = flying ? "air" : "ground",
            IsHero = hero,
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

    private static void DamageDirect(BattleSimulation sim, UnitState target, double damage, FactionId attackerOwner)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(UnitState), typeof(double), typeof(FactionId), typeof(UnitState) },
            modifiers: null) ?? throw new MissingMethodException(nameof(BattleSimulation), "DamageUnit");
        target.SpawnProtectionTicksRemaining = 0;
        method.Invoke(sim, new object?[] { target, damage, attackerOwner, null });
    }

    private static double ExpectedSpellDamage(BattleSimulation sim, UnitState target, double raw) =>
        CallResult<double>(sim, "ResolveSpellDamage", target, raw);

    [Fact]
    public void SliceContract_Has16Buildings12Units6RootsAndSharedEconomy()
    {
        Assert.Equal(10, Production.RaceSlices.Count);
        Assert.True(Production.TryGetRaceSlice("納迦", out var slice));
        Assert.Equal("納迦", slice.PlayerRace);
        Assert.Equal(NagaBuildings, slice.Buildings);
        Assert.Equal(500, slice.StartingGold);
        Assert.Equal(125, slice.StartingLumber);
        Assert.Equal(10000, slice.Castle.MaxHp);
        Assert.Equal(15, slice.AiPlan!.RootPlan.Count);
        Assert.Equal("h01B", slice.AiPlan.FallbackRootId);
        Assert.Equal(new[] { "h022" }, slice.AiEconomy.LateUpgradeIds);
        Assert.Equal(5, slice.AiEconomy.GrowthUpgradeIds.Count);

        Assert.Null(Production.GetBuilding("h00H").PreviousBuildingId);
        Assert.Equal("h00H", Production.GetBuilding("h020").PreviousBuildingId);
        Assert.Equal("h020", Production.GetBuilding("h022").PreviousBuildingId);
        Assert.Equal("h00J", Production.GetBuilding("h02X").PreviousBuildingId);
        Assert.Equal("h00J", Production.GetBuilding("h05F").PreviousBuildingId);
        Assert.Equal("h01B", Production.GetBuilding("h02W").PreviousBuildingId);
        Assert.Equal("h00F", Production.GetBuilding("h032").PreviousBuildingId);

        Assert.Equal(525, Production.GetBuilding("h05F").GoldCost);
        Assert.Equal(550, Production.GetBuilding("h05F").LumberCost);
        Assert.True(Production.GetBuilding("h05F").IsLegendary);
        Assert.True(Production.GetBuilding("h022").IsLegendary);
        Assert.True(Production.GetBuilding("h00N").IsLegendary);
        Assert.False(Production.GetBuilding("h00M").IsLegendary);

        var rules = slice.ProductionRules!;
        Assert.NotNull(rules.NagaRules);
        Assert.Null(rules.ElfRules);
        Assert.Equal(12, rules.SpawnIntervalSecondsByBuildingId.Count);
        Assert.Equal(10, rules.SpawnIntervalSecondsByBuildingId["h00J"]);
        Assert.Equal(24, rules.SpawnIntervalSecondsByBuildingId["h05F"]);
        Assert.Equal(22, rules.SpawnIntervalSecondsByBuildingId["h022"]);
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h00H"]);
        Assert.Equal(0.36, rules.IncomeFactorByBuildingId["h01B"]);
        Assert.Equal(0.24, rules.IncomeFactorByBuildingId["h00M"]);
        Assert.Equal(0.18, rules.IncomeFactorByBuildingId["h00N"], 6);
        Assert.Equal(0.75, rules.LumberRefundFactorByBuildingId["h01B"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h00N"]);
        Assert.Equal(4.0, rules.BuildingCombat["h05F"].HpRegenPerSecond);
        Assert.Equal(116, rules.CombatTuning.MaxHpPercent);
        Assert.Equal(120, rules.CombatTuning.WeaponDamagePercent);

        foreach (var id in NagaProductionBuildings)
        {
            Assert.Equal("納迦", Production.GetBuilding(id).Race);
            Assert.Equal("納迦", Production.GetUnit(Production.GetBuilding(id).SpawnUnitId!).Race);
        }

        Assert.Equal(6, Production.GetUnit("n01P").Level);
        Assert.True(Production.GetUnit("n00H").IsFlying);
    }

    [Fact]
    public void HandRegisteredUnits_MatchAuditedSlkValuesAndPassives()
    {
        var lobster = Production.GetUnit("n00W");
        Assert.Equal("召喚龍蝦", lobster.Name);
        Assert.Equal(360, lobster.MaxHp);
        Assert.Equal(6, lobster.Armor);
        Assert.Equal(ArmorType.Large, lobster.ArmorType);
        Assert.Equal(1, lobster.PrimaryAttack.Dice);
        Assert.Equal(16, lobster.PrimaryAttack.Sides);
        Assert.Equal(34, lobster.PrimaryAttack.Plus);
        Assert.Equal(1.35, lobster.PrimaryAttack.CooldownSeconds);
        Assert.Equal(90, lobster.PrimaryAttack.Range);
        Assert.Equal(3, lobster.BountyGold);
        Assert.NotNull(lobster.Abilities.FlatDamage);
        Assert.Equal(35, lobster.Abilities.FlatDamage!.FlatReduction);
        Assert.Equal(5, lobster.Abilities.FlatDamage.MinimumDamage);
        Assert.Equal(50, lobster.Abilities.FlatDamage.ChancePercent);
        Assert.False(lobster.IsSapper);
        Assert.Equal(0, lobster.ManaMax);
        var crit = Assert.Single(lobster.Passives, p => p.Code == "AOcr");
        Assert.Equal(10, crit.ChancePercent);
        Assert.Equal(3, crit.Multiplier);

        var mid = Production.GetUnit("n01Q");
        Assert.Equal("九頭蛇", mid.Name);
        Assert.Equal(750, mid.MaxHp);
        Assert.Equal(10.0, mid.HpRegen);
        Assert.Equal(5, mid.BountyGold);
        Assert.Equal("msplash", mid.PrimaryAttack.WeaponKind);
        Assert.Equal(500, mid.PrimaryAttack.Range);
        Assert.Contains("A06K", mid.AbilityIds);
        Assert.False(mid.IsLegendary);

        var baby = Production.GetUnit("n01R");
        Assert.Equal("小九頭蛇", baby.Name);
        Assert.Equal(350, baby.MaxHp);
        Assert.Equal(3, baby.Armor);
        Assert.Equal(2, baby.BountyGold);
        Assert.False(baby.AbilityIds.Contains("A06J") || baby.AbilityIds.Contains("A06K"));
    }

    [Fact]
    public void ProductionAbilities_LoadNagaRulesAndAvoidMagicBurstFallback()
    {
        var queen = Production.GetUnit("n00S").ProductionAbilities;
        Assert.NotNull(queen.PurgeCast);
        Assert.Equal(6, queen.PurgeCast!.CooldownSeconds);
        Assert.Equal(20, queen.PurgeCast.ManaCost);
        Assert.Equal(800, queen.PurgeCast.Range);
        Assert.Equal(8, queen.PurgeCast.DurationSeconds);
        Assert.Null(queen.MagicBurst);
        Assert.NotNull(queen.Summon);
        Assert.Equal("n00W", queen.Summon!.SummonUnitId);
        Assert.Equal(2, queen.Summon.Count);
        Assert.Equal(45, queen.Summon.DurationSeconds);
        Assert.Equal(60, queen.Summon.CooldownSeconds);
        Assert.Equal(70, queen.Summon.ManaCost);

        var snake = Production.GetUnit("n02Y").ProductionAbilities;
        Assert.NotNull(snake.ManaShield);
        Assert.Equal(2, snake.ManaShield!.DamageAbsorbPerMana);
        Assert.Equal(25, snake.ManaShield.ManaCost);
        Assert.Equal(10, snake.ManaShield.CooldownSeconds);

        Assert.Equal(0.8, Production.GetUnit("n007").ProductionAbilities.Carapace!.DamageTakenFactor);
        Assert.Equal(0.7, Production.GetUnit("n02X").ProductionAbilities.Carapace!.DamageTakenFactor);
        Assert.Equal(2, Production.GetUnit("n02X").ProductionAbilities.Carapace!.ArmorBonus);
    }

    [Fact]
    public void PoisonBindings_AssignL1AndL2FromCanonicalLevels()
    {
        var l1 = Production.GetUnit("n004").Abilities.PoisonAttack!;
        Assert.Equal(12, l1.DamagePerSecond);
        Assert.Equal(0.36, l1.AttackSpeedSlow, 6);
        Assert.Equal(0.0, l1.MoveSpeedSlow);
        Assert.Equal(4, l1.DurationSeconds);

        Assert.Equal(24, Production.GetUnit("n01P").Abilities.PoisonAttack!.DamagePerSecond);
        Assert.Equal(0.72, Production.GetUnit("n01P").Abilities.PoisonAttack!.AttackSpeedSlow, 6);
        Assert.Equal(24, Production.GetUnit("n01Q").Abilities.PoisonAttack!.DamagePerSecond);
        Assert.Equal(12, Production.GetUnit("n01R").Abilities.PoisonAttack!.DamagePerSecond);
    }

    [Fact]
    public void PoisonOnHit_AppliesAttackSlowButNotMoveSlow()
    {
        var sim = NewSim();
        var lizard = AddUnit(sim, "n004", FactionId.Player, 500, 9001);
        var victim = AddUnit(sim, TestUnit(), FactionId.Enemy, 800, 9002);

        CallVoid(sim, "ApplyPoisonOnHit", lizard, victim);

        Assert.True(victim.IsPoisoned);
        Assert.Equal(1.0, victim.VenomMoveSpeedFactor, 6);
        Assert.Equal(0.64, victim.VenomAttackSpeedFactor, 6);
    }

    [Fact]
    public void MurlocDoubleSpawn_ProducesTwoForMurlocsAndRespectsCap()
    {
        var sim = NewSim();
        var murlocHouse = AddBuilding(sim, FactionId.Player, "h00H", 0);
        var lizardHouse = AddBuilding(sim, FactionId.Player, "h00J", 1);

        CallVoid(sim, "SpawnUnitFromBuilding", murlocHouse, sim.Player);
        Assert.Equal(2, sim.GetAliveUnitCount(FactionId.Player));

        CallVoid(sim, "SpawnUnitFromBuilding", lizardHouse, sim.Player);
        Assert.Equal(3, sim.GetAliveUnitCount(FactionId.Player));

        // Fill up to cap - 1: the extra murloc must not push past MaxAliveUnits.
        var cap = Rich.GetRaceSlice("納迦").ProductionRules!.MaxAliveUnits;
        var idSeq = 9500L;
        while (sim.GetAliveUnitCount(FactionId.Player) < cap - 1)
        {
            AddUnit(sim, TestUnit(), FactionId.Player, 300, idSeq++);
        }

        CallVoid(sim, "SpawnUnitFromBuilding", murlocHouse, sim.Player);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
    }

    [Fact]
    public void Carapace_MultipliesDamageOnceAtDamageUnitAndAddsArmor()
    {
        var sim = NewSim();
        var turtle = AddUnit(sim, "n007", FactionId.Player, 500, 9001);
        var deep = AddUnit(sim, "n02X", FactionId.Player, 520, 9002);
        var plain = AddUnit(sim, TestUnit(), FactionId.Player, 540, 9003);

        DamageDirect(sim, turtle, 300, FactionId.Enemy);
        Assert.Equal(turtle.MaxHp - 240, turtle.Hp, 6);

        DamageDirect(sim, deep, 300, FactionId.Enemy);
        Assert.Equal(deep.MaxHp - 210, deep.Hp, 6);

        DamageDirect(sim, plain, 300, FactionId.Enemy);
        Assert.Equal(plain.MaxHp - 300, plain.Hp, 6);

        var baseTurtleArmorFactor = ArmorFormula.DamageFactor(turtle.Definition.Armor);
        Assert.True(CallResult<double>(sim, "ArmorFactorFor", deep) <
                    ArmorFormula.DamageFactor(deep.Definition.Armor));
        Assert.Equal(baseTurtleArmorFactor,
            CallResult<double>(sim, "ArmorFactorFor", turtle), 6);
    }

    [Fact]
    public void ManaShield_AbsorbsTwoDamagePerManaThenLetsOverflowThrough()
    {
        var sim = NewSim();
        var snake = AddUnit(sim, "n02Y", FactionId.Player, 500, 9001, mana: 100);
        snake.ManaShieldActive = true;

        DamageDirect(sim, snake, 50, FactionId.Enemy);
        Assert.Equal(snake.MaxHp, snake.Hp, 6);
        Assert.Equal(75, snake.Mana, 6);
        Assert.True(sim.IsManaShieldActive(snake));

        // Remaining 75 mana absorbs 150 damage; the remaining 50 hits HP and ends shield.
        DamageDirect(sim, snake, 200, FactionId.Enemy);
        Assert.Equal(0, snake.Mana, 6);
        Assert.False(snake.ManaShieldActive);
        Assert.Equal(snake.MaxHp - 50, snake.Hp, 6);
    }

    [Fact]
    public void ManaShield_AutoActivatesNearEnemySpends25ManaAndWaitsCooldown()
    {
        var sim = NewSim();
        var snake = AddUnit(sim, "n02Y", FactionId.Player, 500, 9001, mana: 100);
        var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        enemy.Mana = 0;

        CallVoid(sim, "UpdateNagaAbilities");
        Assert.True(sim.IsManaShieldActive(snake));
        Assert.Equal(75, snake.Mana, 6);
        Assert.Equal(ToTicksConst(10), snake.ManaShieldReadyAtTick - sim.Tick);

        // While active it never re-spends mana to re-open itself.
        CallVoid(sim, "UpdateNagaAbilities");
        Assert.Equal(75, snake.Mana, 6);
    }

    [Fact]
    public void AuCsWaveOrb_TriggersDirectionalSpellDamageOnGroundAndAir()
    {
        var sim = NewSim();
        var snake = AddUnit(sim, "n02Y", FactionId.Player, 500, 9001, mana: 0);
        var primary = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var neighbor = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 880, 9003);
        var farAway = AddUnit(sim, TestUnit(), FactionId.Enemy, 1400, 9004);

        CallVoid(sim, "ApplyOnAttackSpells", snake, primary);

        Assert.True(primary.Hp < primary.MaxHp, "Red snake AUcs wave should damage its primary target.");
        Assert.True(neighbor.Hp < neighbor.MaxHp, "AUcs wave targets air as well as ground in its cone.");
        Assert.Equal(farAway.MaxHp, farAway.Hp, 6);
        Assert.Equal(snake.MaxHp, snake.Hp, 6);
    }

    [Fact]
    public void AcTbOrb_DealsSpellDamageStunsAndUsesIndependent8sCooldown()
    {
        var sim = NewSim();
        var turtle = AddUnit(sim, "n02X", FactionId.Player, 500, 9001, mana: 150);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);

        CallVoid(sim, "ApplyOnAttackSpells", turtle, target);

        Assert.True(target.Hp < target.MaxHp);
        Assert.True(target.StunTicksRemaining > 0);
        var hpAfterFirst = target.Hp;
        Assert.Equal(ToTicksConst(8), turtle.CarapaceOrbReadyAtTick - sim.Tick);

        CallVoid(sim, "ApplyOnAttackSpells", turtle, target);
        Assert.Equal(hpAfterFirst, target.Hp, 6);
        Assert.Equal(150, turtle.Mana, 6);
    }

    [Fact]
    public void QueenPurge_DispelsSlowsAndNeverFallsBackToMagicBurst()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, "n00S", FactionId.Player, 500, 9001, mana: 150);
        var farther = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var nearest = AddUnit(sim, TestUnit(), FactionId.Enemy, 560, 9003);
        nearest.ShieldLevel = 3;
        nearest.ShieldArmorBonus = 6;

        CallVoid(sim, "UpdateNagaAbilities");

        // Purge picks the nearest legal enemy (560) and strips shield + slows;
        // if it had fallen into MagicBurst (370 self-centered 270 dmg), nearest
        // would have lost HP and never had its shield stripped.
        Assert.Equal(0, nearest.ShieldLevel);
        Assert.Equal(0.5, nearest.SlowMoveSpeedFactor, 6);
        Assert.True(nearest.SlowTicksRemaining > 0);
        Assert.Equal(nearest.MaxHp, nearest.Hp, 6);
        Assert.Equal(farther.MaxHp, farther.Hp, 6);
        Assert.Equal(150 - 20 - 70, queen.Mana, 6); // purge 20 mana and summon 70 mana (independent cooldowns)
    }

    [Fact]
    public void QueenPurge_UsesSlkSixSecondCooldownAndEightSecondSlow()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, "n00S", FactionId.Player, 500, 9001, mana: 150);
        var victim = AddUnit(sim, TestUnit(), FactionId.Enemy, 800, 9002);

        CallVoid(sim, "TryNagaPurge", queen, queen.Definition.ProductionAbilities.PurgeCast!);

        Assert.Equal(130, queen.Mana, 6);
        Assert.Equal(ToTicksConst(6), queen.PurgeCastReadyAtTick - sim.Tick);
        Assert.Equal(ToTicksConst(8), victim.SlowTicksRemaining);
        Assert.Equal(0.5, victim.SlowAttackSpeedFactor, 6);
    }

    [Fact]
    public void Summon_SpawnsTwoLobstersWith45sLifetimeOnIndependentCooldowns()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, "n00S", FactionId.Player, 500, 9001, mana: 150);
        // Enemy at distance 900 is outside purge range (800) but triggers summon.
        AddUnit(sim, TestUnit(), FactionId.Enemy, 1400, 9002);

        CallVoid(sim, "UpdateNagaAbilities");

        var lobsters = sim.Units.Where(u => u.IsAlive && u.Definition.Id == "n00W").ToArray();
        Assert.Equal(2, lobsters.Length);
        Assert.All(lobsters, lobster =>
        {
            Assert.Equal(FactionId.Player, lobster.Owner);
            Assert.Equal(sim.Tick + ToTicksConst(45), lobster.ExpiresAtTick);
        });
        Assert.Equal(80, queen.Mana, 6);
        Assert.Equal(ToTicksConst(60), queen.SummonReadyAtTick - sim.Tick);
        Assert.Equal(0, queen.PurgeCastReadyAtTick);
    }

    [Fact]
    public void Summon_RespectsMaxAliveUnitsCapWithoutSpendingManaWhenFull()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, "n00S", FactionId.Player, 500, 9001, mana: 150);
        var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1400, 9002);
        var cap = Rich.GetRaceSlice("納迦").ProductionRules!.MaxAliveUnits;
        var idSeq = 9500L;
        while (sim.GetAliveUnitCount(FactionId.Player) < cap - 1)
        {
            AddUnit(sim, TestUnit(), FactionId.Player, 300, idSeq++);
        }

        CallVoid(sim, "UpdateNagaAbilities");
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Single(sim.Units, u => u.IsAlive && u.Definition.Id == "n00W");

        // Now full: summon never fires even after cooldown would elapse.
        queen.SummonReadyAtTick = 0;
        var manaBefore = queen.Mana;
        CallVoid(sim, "UpdateNagaAbilities");
        Assert.Equal(manaBefore, queen.Mana, 6);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
    }

    [Fact]
    public void SummonTimedLife_DespawnsAt45sWithoutBountyKillsOrLossCounters()
    {
        var sim = NewSim();
        var goldBefore = sim.Enemy.Gold;
        var lobster = AddUnit(sim, "n00W", FactionId.Player, 600, 9001);
        lobster.ExpiresAtTick = 50;

        SimHarness.StepTicks(sim, 49);
        Assert.True(lobster.IsAlive);
        Assert.Contains(lobster, sim.Units);

        SimHarness.StepTicks(sim, 2);
        Assert.DoesNotContain(lobster, sim.Units);
        Assert.Equal(0, sim.Player.UnitsLost);
        Assert.Equal(0, sim.Enemy.Kills);
        Assert.Equal(goldBefore, sim.Enemy.Gold);
    }

    [Fact]
    public void DeathSplit_ThreeGenerationsThenStops()
    {
        var sim = NewSim();
        var parent = AddUnit(sim, "n01P", FactionId.Player, 800, 9001);

        DamageDirect(sim, parent, 50000, FactionId.Enemy);
        Assert.False(parent.IsAlive);
        Assert.DoesNotContain(sim.Units, u => u.IsAlive && u.Definition.Id == "n01Q");

        CallVoid(sim, "ResolveNagaPendingSplits");
        var mid = sim.Units.Where(u => u.IsAlive && u.Definition.Id == "n01Q").ToArray();
        Assert.Equal(2, mid.Length);

        foreach (var unit in mid)
        {
            DamageDirect(sim, unit, 50000, FactionId.Enemy);
        }

        CallVoid(sim, "ResolveNagaPendingSplits");
        var babies = sim.Units.Where(u => u.IsAlive && u.Definition.Id == "n01R").ToArray();
        Assert.Equal(4, babies.Length);

        // n01R never splits again.
        foreach (var unit in babies)
        {
            DamageDirect(sim, unit, 50000, FactionId.Enemy);
        }

        CallVoid(sim, "ResolveNagaPendingSplits");
        Assert.DoesNotContain(sim.Units, u => u.IsAlive && (u.Definition.Id == "n01Q" || u.Definition.Id == "n01R"));
    }

    [Fact]
    public void DeathSplit_RespectsCapAndWorksInsideRealStepLoop()
    {
        var sim = NewSim();
        var parent = AddUnit(sim, "n01P", FactionId.Player, 600, 9001);
        parent.Hp = 1;
        parent.SpawnProtectionTicksRemaining = 0;
        var cap = Rich.GetRaceSlice("納迦").ProductionRules!.MaxAliveUnits;
        var idSeq = 9500L;
        // Parent (1) + 14 dummies = 15 alive; after parent dies 14 alive (cap 16).
        while (sim.GetAliveUnitCount(FactionId.Player) < cap - 1)
        {
            AddUnit(sim, TestUnit(), FactionId.Player, 300, idSeq++);
        }

        DamageDirect(sim, parent, 10, FactionId.Enemy);
        // Also exercise full Step() cleanup path without collection-modified crashes.
        SimHarness.StepTicks(sim, 1);

        Assert.True(sim.GetAliveUnitCount(FactionId.Player) <= cap);
        Assert.Contains(sim.Units, u => u.IsAlive && u.Definition.Id == "n01Q");
        Assert.Equal(600, parent.X, 6);
    }

    [Fact]
    public void ReusedAbilities_WebsEvasionsBashCritManaBurnAndBounceAreLoaded()
    {
        var warrior = Production.GetUnit("n00I");
        Assert.NotNull(warrior.Abilities.Grounding);
        Assert.NotNull(warrior.Abilities.Evasions.FirstOrDefault(e => Math.Abs(e.EvasionChance - 0.1) < 1e-6));
        Assert.Contains(warrior.Passives, p => p.Code == "AHbh");

        var titan = Production.GetUnit("n00K");
        Assert.Equal(12, titan.Abilities.Grounding!.DurationSeconds);
        Assert.NotNull(titan.Abilities.ManaBurn);
        Assert.Equal(80, titan.Abilities.ManaBurn!.ManaBurn);
        Assert.Contains("A0DN", titan.Abilities.VisualOnlyAbilityIds);

        Assert.True(titan.IsLegendary);
        Assert.True(Production.GetUnit("n01P").IsLegendary);
        Assert.True(Production.GetUnit("n01P").Abilities.SpellResistance is { } sr && sr.SpellDamageFactor == 0.3);

        var flyer = Production.GetUnit("n00H");
        Assert.Equal("mbounce", flyer.PrimaryAttack.WeaponKind);
        Assert.Equal(3, flyer.PrimaryAttack.TargetCount);
        Assert.Equal(0.3, flyer.PrimaryAttack.DamageLoss, 6);
    }

    [Fact]
    public void CoralStatue_StacksUnitAndCompletedBuildingRegenAcrossMultipleStatues()
    {
        var sim = NewSim();
        AddBuilding(sim, FactionId.Player, "h00G", 0);
        AddBuilding(sim, FactionId.Player, "h00G", 1);
        var unit = AddUnit(sim, TestUnit(), FactionId.Player, 600, 9001);
        unit.Hp = 5000;
        var damagedBuilding = AddBuilding(sim, FactionId.Player, "h00J", 2);
        damagedBuilding.Hp = damagedBuilding.MaxHp - 500;

        SimHarness.StepTicks(sim, 25); // 1 second at 25 Hz

        // Two statues grant 2 * 7.5 = 15 HP/s (base HpRegen is 0 on TestUnit).
        Assert.Equal(15.0, unit.Hp - 5000, 1);

        var hpBefore = damagedBuilding.Hp;
        CallVoid(sim, "UpdateProductionStructures");
        // Building base regen 0.5/s + 2 statues * 3.5/s = 7.5/s => 0.3 HP per tick.
        Assert.Equal(7.5 / 25.0, damagedBuilding.Hp - hpBefore, 5);
    }

    [Fact]
    public void Pyramid_HitsGroundIn375OnceAndSlows50PercentWithoutHurtingAir()
    {
        var sim = NewSim();
        var pyramid = AddBuilding(sim, FactionId.Player, "h00I");
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 9001);
        var nearby = AddUnit(sim, TestUnit(), FactionId.Enemy, 1250, 9002);
        var flyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1200, 9003);
        var expected = ExpectedSpellDamage(sim, target, 40);

        CallVoid(sim, "UpdateNagaFunctionalBuilding", pyramid);

        Assert.Equal(ToTicksConst(7), pyramid.AttackCooldownTicksRemaining);
        Assert.Equal(target.MaxHp - expected, target.Hp, 5);
        Assert.Equal(target.MaxHp - expected, nearby.Hp, 5);
        Assert.Equal(0.5, target.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.5, target.SlowAttackSpeedFactor, 6);
        Assert.Equal(ToTicksConst(10), target.SlowTicksRemaining);
        Assert.Equal(flyer.MaxHp, flyer.Hp, 6);

        // The 40 damage is one-shot, not a 10-second DoT: stepping 10 ticks deals no extra damage.
        var hpAfter = target.Hp;
        SimHarness.StepTicks(sim, 10);
        Assert.Equal(hpAfter, target.Hp, 6);
    }

    [Fact]
    public void TidalGuard_HitsGroundAroundRandomTargetEvery15sAndSkipsAir()
    {
        var sim = NewSim();
        var tidal = AddBuilding(sim, FactionId.Player, "h00N");
        var a = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 9001);
        var b = AddUnit(sim, TestUnit(), FactionId.Enemy, 1250, 9002);
        var flyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1200, 9003);
        var expected = ExpectedSpellDamage(sim, a, 270);

        CallVoid(sim, "UpdateNagaFunctionalBuilding", tidal);

        Assert.Equal(ToTicksConst(15), tidal.AttackCooldownTicksRemaining);
        Assert.Equal(a.MaxHp - expected, a.Hp, 5);
        Assert.Equal(b.MaxHp - expected, b.Hp, 5);
        Assert.Equal(flyer.MaxHp, flyer.Hp, 6);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.NagaTidalWave);
    }

    [Fact]
    public void SirenOracle_PermanentlyChangesOwnerFlipsMovementAndCountsTowardNewOwner()
    {
        var sim = NewSim();
        var siren = AddBuilding(sim, FactionId.Player, "h00M");
        // Use a moving definition with clean targeting so we observe direction flip.
        var chaser = AddUnit(sim, TestUnit() with { MoveSpeed = 200 }, FactionId.Enemy, 1200, 9002);
        Assert.Equal(FactionId.Enemy, chaser.Owner);
        var enemyCountBefore = sim.GetAliveUnitCount(FactionId.Enemy);

        CallVoid(sim, "UpdateNagaFunctionalBuilding", siren);

        Assert.Equal(FactionId.Player, chaser.Owner);
        Assert.Equal(ToTicksConst(18), siren.AttackCooldownTicksRemaining);
        Assert.Equal(1, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Equal(enemyCountBefore - 1, sim.GetAliveUnitCount(FactionId.Enemy));

        var xAtCharm = chaser.X;
        CallPrivate(sim, "MoveUnit", chaser, null);
        Assert.True(chaser.X > xAtCharm, "After permanent charm to Player the unit must march in Player (+X) direction.");
    }

    [Fact]
    public void SirenOracle_RespectsImmuneA070AndLevelCapAndResistButSpendsCooldown()
    {
        // A070 carrier (n00K 鱼人泰坦) is immune.
        var immuneSim = NewSim();
        var immuneSiren = AddBuilding(immuneSim, FactionId.Player, "h00M");
        var titan = AddUnit(immuneSim, "n00K", FactionId.Enemy, 1200, 9001);
        CallVoid(immuneSim, "UpdateNagaFunctionalBuilding", immuneSiren);
        Assert.Equal(FactionId.Enemy, titan.Owner);
        Assert.Equal(ToTicksConst(18), immuneSiren.AttackCooldownTicksRemaining);

        // Level 6 unit (like n01P level 6) exceeds MaxUnitLevel 5.
        var levelSim = NewSim();
        var levelSiren = AddBuilding(levelSim, FactionId.Player, "h00M");
        var highLevelDef = TestUnit() with { Level = 6 };
        var highLevel = AddUnit(levelSim, highLevelDef, FactionId.Enemy, 1200, 9001);
        CallVoid(levelSim, "UpdateNagaFunctionalBuilding", levelSiren);
        Assert.Equal(FactionId.Enemy, highLevel.Owner);
        Assert.Equal(ToTicksConst(18), levelSiren.AttackCooldownTicksRemaining);

        // Level 5 non-immune passes the level gate and is charmed.
        var lvl5Sim = NewSim();
        var lvl5Siren = AddBuilding(lvl5Sim, FactionId.Player, "h00M");
        var lvl5 = AddUnit(lvl5Sim, TestUnit() with { Level = 5 }, FactionId.Enemy, 1200, 9001);
        CallVoid(lvl5Sim, "UpdateNagaFunctionalBuilding", lvl5Siren);
        Assert.Equal(FactionId.Player, lvl5.Owner);

        // Cap full for new owner: never pushes owner above MaxAliveUnits.
        var capSim = NewSim();
        var capSiren = AddBuilding(capSim, FactionId.Player, "h00M");
        var cap = Rich.GetRaceSlice("納迦").ProductionRules!.MaxAliveUnits;
        for (var i = 0; i < cap; i++)
        {
            AddUnit(capSim, TestUnit(), FactionId.Player, 300 + i, 9500 + i);
        }

        var extra = AddUnit(capSim, TestUnit(), FactionId.Enemy, 1200, 9001);
        CallVoid(capSim, "UpdateNagaFunctionalBuilding", capSiren);
        Assert.Equal(FactionId.Enemy, extra.Owner);
        Assert.Equal(cap, capSim.GetAliveUnitCount(FactionId.Player));
    }

    [Fact]
    public void SirenOracle_CandidatesPoolIncludesAirUnits()
    {
        var sim = NewSim();
        var siren = AddBuilding(sim, FactionId.Player, "h00M");
        var flyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1200, 9001);

        CallVoid(sim, "UpdateNagaFunctionalBuilding", siren);

        Assert.Equal(FactionId.Player, flyer.Owner);
        Assert.Equal("air", flyer.EffectiveTargetType);
    }

    [Fact]
    public void SirenOracle_n01TResists60PercentDeterministicallyBySeed()
    {
        var (resistSeed, charmSeed) = FindSeedsForSingleCandidateTarget();

        var resistSim = NewSim(seed: resistSeed);
        var resistSiren = AddBuilding(resistSim, FactionId.Player, "h00M");
        var resistTarget = AddUnit(resistSim, "n01T", FactionId.Enemy, 1200, 9001);
        CallVoid(resistSim, "UpdateNagaFunctionalBuilding", resistSiren);
        Assert.Equal(FactionId.Enemy, resistTarget.Owner);
        Assert.Equal(ToTicksConst(18), resistSiren.AttackCooldownTicksRemaining);

        var charmSim = NewSim(seed: charmSeed);
        var charmSiren = AddBuilding(charmSim, FactionId.Player, "h00M");
        var charmTarget = AddUnit(charmSim, "n01T", FactionId.Enemy, 1200, 9001);
        CallVoid(charmSim, "UpdateNagaFunctionalBuilding", charmSiren);
        Assert.Equal(FactionId.Player, charmTarget.Owner);
    }

    [Fact]
    public void NagaAi_BuildsOnlyNagaSliceAndProducesNagaUnits()
    {
        var sim = new BattleSimulation(
            Rich, seed: 5, enableAi: true, enableTechMode: false, enableNuclearMode: false,
            playerRace: "人類", enemyRace: "納迦");
        SimHarness.StepTicks(sim, 6000);

        Assert.True(sim.Enemy.UnitsSpawned > 0);
        Assert.Contains(sim.Units, unit => unit.Definition.Race == "納迦");
        var builtIds = sim.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.All(builtIds, id => Assert.Contains(id, NagaBuildings));
        // Iteration 81 allows mid/late coral statue (h00G) and pyramid (h00I) while still avoiding h00M charm shrine.
        Assert.DoesNotContain("h00M", builtIds);
    }

    [Fact]
    public void NagaSimulation_IsDeterministicForSameSeed()
    {
        BattleSimulation Make() => new(
            Rich, seed: 23, enableAi: true, enableTechMode: false, enableNuclearMode: false,
            playerRace: "納迦", enemyRace: "人類");

        var first = Make();
        var second = Make();
        SimHarness.StepTicks(first, 3000);
        SimHarness.StepTicks(second, 3000);

        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.Player.CastleHp, second.Player.CastleHp, 6);
        Assert.Equal(first.Enemy.CastleHp, second.Enemy.CastleHp, 6);
        Assert.Equal(first.RngState, second.RngState);
        Assert.Equal(first.Units.Count, second.Units.Count);
    }

    private static long ToTicksConst(double seconds) => (long)Math.Ceiling(seconds * 25.0 - 1e-9);

    private static (ulong ResistSeed, ulong CharmSeed) FindSeedsForSingleCandidateTarget()
    {
        ulong? resist = null;
        ulong? charm = null;
        for (ulong seed = 1; seed <= 20000 && (resist is null || charm is null); seed++)
        {
            var rng = new DeterministicRng(seed);
            rng.NextInt(0, 0); // candidate selection draw among 1 candidate
            var passes = rng.NextInt(1, 100) <= 60; // resist chance 60
            if (passes && resist is null)
            {
                resist = seed;
            }
            else if (!passes && charm is null)
            {
                charm = seed;
            }
        }

        return (resist ?? 1, charm ?? 2);
    }
}
