using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// North fifth-race coverage: slice contract (15 production lines, 15 units,
/// 7 roots), new ability parsing (ANde, AOac, AUfu, Afra, Afrz), extended
/// AIsb/Adef/AHab/scripted_casts handling and the adopted mechanics.
/// </summary>
public class NorthTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] NorthProductionBuildings =
    {
        "h049", "h04F", "h03W",
        "h03T", "h043",
        "h03S",
        "h03K", "h03J", "h021",
        "h02E", "h03U", "h02F",
        "h03I", "h02G",
        "h03Q",
    };

    private static readonly string[] NorthFunctionalBuildings =
    {
        "h047", "h048", "h03L", "h03O",
    };

    private static readonly string[] NorthBuildings =
        NorthProductionBuildings.Concat(NorthFunctionalBuildings).ToArray();

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var human = Production.GetRaceSlice("人類");
        var north = Production.GetRaceSlice("北方");
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        var northRich = north with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = north.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(northRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "北方",
        string enemyRace = "北方",
        ulong seed = 17,
        bool enableAi = false,
        bool enableTechMode = false,
        bool enableNuclearMode = false) =>
        new(Rich, seed, enableAi, enableTechMode, enableNuclearMode, playerRace, enemyRace);

    private static UnitState AddUnit(
        BattleSimulation sim,
        GameData data,
        string unitId,
        FactionId owner,
        double x,
        BattleLane lane = BattleLane.Single,
        long instanceId = 9000,
        double? mana = null,
        UnitDefinition? definition = null)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition ?? data.GetUnit(unitId),
            lane,
            x,
            BattleGeometry.LaneCenterY(lane));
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

    private static void SetTick(BattleSimulation sim, long tick)
    {
        typeof(BattleSimulation)
            .GetProperty("Tick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(sim, tick);
    }

    [Fact]
    public void Slice_NorthHasNineteenBuildingsAndSharedRules()
    {
        var slice = Production.GetRaceSlice("北方");
        Assert.Equal("bastionduel.production.race.v1", slice.Schema);
        Assert.Equal("北方", slice.PlayerRace);
        Assert.Equal(NorthBuildings, slice.Buildings);
        Assert.Equal(19, slice.Buildings.Count);
        Assert.Contains("北方", Production.RaceSlices.Keys);
        Assert.Equal(10, Production.RaceSlices.Count);
        Assert.Equal(15, slice.BuildingSlots);
        Assert.Equal(500, slice.StartingGold);
        Assert.Equal(125, slice.StartingLumber);
        Assert.Equal(5, slice.IncomeIntervalSeconds);
        Assert.Equal(1.0, slice.BaseIncomeRate);
        Assert.Equal(10000, slice.Castle.MaxHp);
        Assert.False(slice.SpawnImmediatelyOnCompletion);
        Assert.Equal(10, slice.FirstAiActionDelaySeconds);
        Assert.Equal(0.5, slice.AiDecisionIntervalSeconds);
        Assert.NotNull(slice.AiPlan);
        Assert.Equal("h049", slice.AiPlan!.FallbackRootId);
        Assert.Equal(15, slice.AiPlan.RootPlan.Count);
        Assert.Equal(7, slice.AiEconomy.OpeningBuildPool.Count);
        Assert.Equal(6, slice.AiEconomy.GrowthUpgradeIds.Count);
        Assert.Equal(2, slice.AiEconomy.LateUpgradeIds.Count);

        var rules = slice.ProductionRules!;
        Assert.Equal(15, rules.SpawnIntervalSecondsByBuildingId.Count);
        Assert.All(NorthProductionBuildings, id => Assert.True(rules.SpawnIntervalSecondsByBuildingId.ContainsKey(id), id));
        Assert.All(NorthFunctionalBuildings, id => Assert.False(rules.SpawnIntervalSecondsByBuildingId.ContainsKey(id), id));
        Assert.Equal(10, rules.SpawnIntervalSecondsByBuildingId["h049"]);
        Assert.Equal(11, rules.SpawnIntervalSecondsByBuildingId["h04F"]);
        Assert.Equal(22, rules.SpawnIntervalSecondsByBuildingId["h021"]);
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h049"]);
        Assert.Equal(0.36, rules.IncomeFactorByBuildingId["h03Q"]);
        Assert.Equal(1.0, rules.LumberRefundFactorByBuildingId["h049"]);
        Assert.Equal(0.75, rules.LumberRefundFactorByBuildingId["h03Q"]);
        Assert.Equal(1.0, rules.BuildingCombat["h021"].HpRegenPerSecond);
        Assert.Equal(149, rules.BuildingCombat["h021"].BountyGold);
        Assert.Equal(0.5, rules.BuildingCombat["h03Q"].HpRegenPerSecond);
        Assert.Equal(63, rules.BuildingCombat["h03Q"].BountyGold);
        Assert.Equal(16, rules.MaxAliveUnits);
        Assert.Equal(3, rules.ScriptedCasts.Count);
        Assert.Null(rules.MechanicalRules);
        Assert.Null(rules.OrcRules);
        Assert.NotNull(rules.NorthRules);
        Assert.Equal(4, rules.Technology.Chain.Count);
        Assert.Equal("h0AW", rules.Technology.Chain[0].BuildingId);

        foreach (var id in NorthProductionBuildings)
        {
            var building = Production.GetBuilding(id);
            Assert.Equal("北方", building.Race);
            Assert.NotNull(building.SpawnUnitId);
            Assert.Equal("北方", Production.GetUnit(building.SpawnUnitId!).Race);
        }

        foreach (var id in NorthFunctionalBuildings)
        {
            var building = Production.GetBuilding(id);
            Assert.Equal("北方", building.Race);
            Assert.Null(building.SpawnUnitId);
            Assert.Equal(0.24, rules.IncomeFactorByBuildingId[id], 6);
            Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId[id], 6);
            Assert.True(rules.BuildingCombat.ContainsKey(id), id);
        }

        Assert.False(Production.GetBuilding("h047").IsLegendary);
        Assert.False(Production.GetBuilding("h048").IsLegendary);
        Assert.False(Production.GetBuilding("h03L").IsLegendary);
        Assert.True(Production.GetBuilding("h03O").IsLegendary);
        Assert.Equal("h048", Production.GetBuilding("h03L").PreviousBuildingId);
        Assert.Equal(0.5, rules.BuildingCombat["h047"].HpRegenPerSecond);
        Assert.Equal(37, rules.BuildingCombat["h047"].BountyGold);
        Assert.Equal(41, rules.BuildingCombat["h048"].BountyGold);
        Assert.Equal(99, rules.BuildingCombat["h03L"].BountyGold);
        Assert.Equal(4.0, rules.BuildingCombat["h03O"].HpRegenPerSecond);
        Assert.Equal(119, rules.BuildingCombat["h03O"].BountyGold);
    }

    [Fact]
    public void Units_NorthAbilitiesResolveFromCanonicalRows()
    {
        var apprentice = Production.GetUnit("n015");
        var apprenticeArmor = Assert.IsType<FrostArmorRule>(apprentice.ProductionAbilities.FrostArmor);
        Assert.Equal("A03Z", apprenticeArmor.AbilityId);
        Assert.Equal(8, apprenticeArmor.CooldownSeconds);
        Assert.Equal(35, apprenticeArmor.ManaCost);
        Assert.Equal(800, apprenticeArmor.Range);
        Assert.Equal(3.5, apprenticeArmor.ArmorBonus);
        Assert.Equal(30, apprenticeArmor.ArmorDurationSeconds);
        Assert.Equal(4, apprenticeArmor.FreezeDurationSeconds);
        Assert.Equal(1, apprenticeArmor.FreezeHeroDurationSeconds);

        var mage = Production.GetUnit("o00A");
        var mageArmor = Assert.IsType<FrostArmorRule>(mage.ProductionAbilities.FrostArmor);
        Assert.Equal("A040", mageArmor.AbilityId);
        Assert.Equal(6, mageArmor.ArmorBonus);
        Assert.Equal(45, mageArmor.ArmorDurationSeconds);
        Assert.Equal(6, mageArmor.FreezeDurationSeconds);
        Assert.Equal(1.5, mageArmor.FreezeHeroDurationSeconds);

        var mageSlow = Assert.IsType<SlowAttackRule>(mage.Abilities.SlowAttack);
        Assert.Equal("A03C", mageSlow.AbilityId);
        Assert.Equal(0.3, mageSlow.SlowFactor);
        Assert.Equal(5, mageSlow.DurationSeconds);
        Assert.Equal(1.25, mageSlow.HeroDurationSeconds);

        var blueDragon = Production.GetUnit("n010");
        var dragonSlow = Assert.IsType<SlowAttackRule>(blueDragon.Abilities.SlowAttack);
        Assert.Equal("A03Y", dragonSlow.AbilityId);
        Assert.Equal(0.3, dragonSlow.SlowFactor);

        var lichDragon = Production.GetUnit("n02M");
        var freeze = Assert.IsType<FreezeAttackRule>(lichDragon.ProductionAbilities.FreezeAttack);
        Assert.Equal("A0EP", freeze.AbilityId);
        Assert.Equal(1, freeze.CooldownSeconds);
        Assert.Equal(200, freeze.Radius);
        Assert.Equal(1.5, freeze.DurationSeconds);
        Assert.Equal(0.5, freeze.HeroDurationSeconds);

        var defense = Assert.IsType<DefenseRule>(lichDragon.Abilities.Defense);
        Assert.Equal("A0EU", defense.AbilityId);
        Assert.Equal(1.0, defense.PierceDamageFactor);
        Assert.Equal(0.75, defense.MagicSpellDamageFactor);
        Assert.Equal(0.0, defense.RangedPierceReflectChancePercent);
        Assert.Equal(1.0, defense.MoveSpeedFactor);
        Assert.Equal(0.3, lichDragon.Abilities.SpellResistance!.SpellDamageFactor, 6);
        Assert.Equal(0.5, lichDragon.Abilities.NegativeStatusResistance!.DurationFactor, 6);

        var breath = Assert.Single(lichDragon.Abilities.OnAttackSpells, s => s.TriggeredCode == "ANbf");
        Assert.Equal("A0ES", breath.TriggeredAbilityId);
        Assert.Equal("attack_target", breath.TargetMode);
        Assert.Equal(200, breath.Damage);
        Assert.Equal(400, breath.ConeLength);
        Assert.Equal(400, breath.ConeEndRadius);
        Assert.Equal(280, breath.Area);
        Assert.Equal(6, breath.CooldownSeconds);

        var aura = Assert.IsType<EnemySlowAuraRule>(lichDragon.Abilities.EnemySlowAura);
        Assert.Equal("S009", aura.AbilityId);
        Assert.Equal(480, aura.Radius);
        Assert.Equal(0.85, aura.MoveSpeedFactor, 6);
        Assert.Equal(0.85, aura.AttackSpeedFactor, 6);

        var mammoth = Production.GetUnit("n02B");
        var structure = Assert.IsType<StructureDamageRule>(mammoth.Abilities.StructureDamage);
        Assert.Equal("A08R", structure.AbilityId);
        Assert.Equal(1.5, structure.StructureFactor);
        var commandAura = Assert.IsType<EnemyDamageAuraRule>(mammoth.Abilities.EnemyDamageAura);
        Assert.Equal("A0CM", commandAura.AbilityId);
        Assert.Equal(300, commandAura.Radius);
        Assert.Equal(0.8, commandAura.DamageFactor, 6);
        Assert.Equal(0.7, mammoth.Abilities.SpellResistance!.SpellDamageFactor, 6);
        var hardSkin = Assert.IsType<FlatDamageRule>(mammoth.Abilities.FlatDamage);
        Assert.Equal("A0CL", hardSkin.AbilityId);
        Assert.Equal(20, hardSkin.FlatReduction);
        Assert.Equal(5, hardSkin.MinimumDamage);

        var queen = Production.GetUnit("o00D");
        var manaAura = Assert.IsType<ManaRegenAuraRule>(queen.ProductionAbilities.ManaRegenAura);
        Assert.Equal("A042", manaAura.AbilityId);
        Assert.Equal(800, manaAura.Radius);
        Assert.Equal(0.3, manaAura.RegenBonusFraction, 6);
        Assert.Equal(0, manaAura.ManaPerSecond, 6);
        var nova = Assert.IsType<ScriptedCastRule>(queen.ProductionAbilities.ScriptedCast);
        Assert.Equal("AUfn", nova.TriggeredCode);
        Assert.Equal("A043", nova.TriggeredAbilityId);
        Assert.Equal(10, nova.CooldownSeconds);
        Assert.Equal(125, nova.ManaCost);
        Assert.Equal(750, nova.Range);
        Assert.Equal(350, nova.Radius);
        Assert.Equal(240, nova.InstantDamage);
        Assert.Equal(6, nova.DurationSeconds);
        Assert.Equal(2, nova.HeroDurationSeconds);
        var queenFreeze = Assert.Single(queen.Abilities.OnAttackSpells, s => s.TriggeredAbilityId == "A0BM");
        Assert.Equal("AEer", queenFreeze.TriggeredCode);
        Assert.Equal(60, queenFreeze.ChancePercent);
        Assert.Equal(0, queenFreeze.Damage, 6);
        Assert.Equal(4, queenFreeze.DurationSeconds);
        Assert.Equal(2, queenFreeze.HeroDurationSeconds);

        var apprenticeFreeze = Assert.Single(apprentice.Abilities.OnAttackSpells, s => s.TriggeredAbilityId == "A03W");
        Assert.Equal(10, apprenticeFreeze.ChancePercent);
        Assert.Equal(15, apprenticeFreeze.Damage, 6);
        Assert.Equal(7, apprenticeFreeze.DurationSeconds);
        Assert.Equal(2.5, apprenticeFreeze.HeroDurationSeconds);
        var mageFreeze = Assert.Single(mage.Abilities.OnAttackSpells, s => s.TriggeredAbilityId == "A047");
        Assert.Equal(20, mageFreeze.Damage, 6);
        Assert.Equal(10, mageFreeze.DurationSeconds);
        Assert.Equal(2.5, mageFreeze.HeroDurationSeconds);

        var ancient = Production.GetUnit("n013");
        var howl = Assert.IsType<ScriptedCastRule>(ancient.ProductionAbilities.ScriptedCast);
        Assert.Equal("ANht", howl.TriggeredCode);
        Assert.Equal("A05B", howl.TriggeredAbilityId);
        Assert.Equal(15, howl.CooldownSeconds);
        Assert.Equal(20, howl.ManaCost);
        Assert.Equal(150, howl.Range);
        Assert.Equal(850, howl.Radius);
        Assert.Equal(4, howl.ArmorReduction);
        Assert.Equal(0.3, howl.DamageReductionFactor);
        Assert.Equal(10, howl.DurationSeconds);
        Assert.Equal(2.5, howl.HeroDurationSeconds);

        var knight = Production.GetUnit("n016");
        var stomp = Assert.IsType<ScriptedCastRule>(knight.ProductionAbilities.ScriptedCast);
        Assert.Equal("AOws", stomp.TriggeredCode);
        Assert.Equal("A05D", stomp.TriggeredAbilityId);
        Assert.Equal(12, stomp.CooldownSeconds);
        Assert.Equal(25, stomp.ManaCost);
        Assert.Equal(100, stomp.Range);
        Assert.Equal(350, stomp.Radius);
        Assert.Equal(75, stomp.InstantDamage);
        Assert.Equal(3.5, stomp.DurationSeconds);
        Assert.Equal(1.75, stomp.HeroDurationSeconds);
        Assert.Equal(0.4, knight.ProductionAbilities.Cleave!.Fraction, 6);
        Assert.Equal(250, knight.ProductionAbilities.Cleave!.Radius);
        Assert.Contains(knight.Passives, p => p.Code == "AOcr" && p.ChancePercent == 15 && p.Multiplier == 3);

        var bear = Production.GetUnit("n018");
        Assert.Equal(0.27, bear.ProductionAbilities.Cleave!.Fraction, 6);
        Assert.Equal(200, bear.ProductionAbilities.Cleave!.Radius);
        Assert.Contains(bear.Passives, p => p.Code == "AOcr" && p.ChancePercent == 10 && p.Multiplier == 2);

        var frostYeti = Production.GetUnit("n012");
        var pulverize = Assert.Single(frostYeti.Abilities.AreaProcs);
        Assert.Equal(25, pulverize.ChancePercent);
        Assert.Equal(80, pulverize.Damage);
        Assert.Equal(150, pulverize.FullRadius);
        Assert.Equal(250, pulverize.HalfRadius);

        var winterKnight = Production.GetUnit("n014");
        Assert.Contains(winterKnight.Passives, p => p.Code == "AHbh" && p.ChancePercent == 10 && p.BonusDamage == 120 && p.DurationSeconds == 2);
        var winterPulverize = Assert.Single(winterKnight.Abilities.AreaProcs);
        Assert.Equal(40, winterPulverize.ChancePercent);
        Assert.Equal(80, winterPulverize.Damage);
        var winterAura = Assert.IsType<EnemySlowAuraRule>(winterKnight.Abilities.EnemySlowAura);
        Assert.Equal("S002", winterAura.AbilityId);
        Assert.Equal(450, winterAura.Radius);
        Assert.Equal(0.84, winterAura.MoveSpeedFactor, 6);
        Assert.Equal(0.84, winterAura.AttackSpeedFactor, 6);

        var ivyGiant = Production.GetUnit("n02L");
        var barrage = Assert.IsType<MultiTargetAttackRule>(ivyGiant.Abilities.MultiTargetAttack);
        Assert.Equal("A0EQ", barrage.AbilityId);
        Assert.Equal(600, barrage.Radius);
        Assert.Equal(3, barrage.TargetCount);
        var iceGiant = Production.GetUnit("n02J");
        var giantFreeze = Assert.Single(iceGiant.Abilities.OnAttackSpells, s => s.TriggeredAbilityId == "A03W");
        Assert.Equal(5, giantFreeze.ChancePercent);

        var skySlayer = Production.GetUnit("o00C");
        var chain = Assert.Single(skySlayer.Abilities.OnAttackSpells);
        Assert.Equal("AOcl", chain.TriggeredCode);
        Assert.Equal("A0B6", chain.TriggeredAbilityId);
        Assert.Equal(30, chain.ChancePercent);
        Assert.Equal(50, chain.Damage);
        Assert.Equal(3, chain.MaxTargets);
        Assert.Equal(500, chain.Area);

        var wolf = Production.GetUnit("n017");
        Assert.Contains(wolf.Passives, p => p.Code == "AOcr" && p.ChancePercent == 10 && p.Multiplier == 1.5);
    }

    [Fact]
    public void FrostArmor_CastsOnLowestHealthAllyAndExpiresAfterArmorDuration()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, Rich, "n015", FactionId.Player, 500, instanceId: 9001, mana: 150);
        var healthy = AddUnit(sim, Rich, "n017", FactionId.Player, 560, instanceId: 9002);
        var hurt = AddUnit(sim, Rich, "n018", FactionId.Player, 620, instanceId: 9003);
        hurt.Hp = 40;
        var rule = Production.GetUnit("n015").ProductionAbilities.FrostArmor!;

        CallVoid(sim, "TryFrostArmorCast", caster, rule);

        Assert.Equal(115, caster.Mana, 6);
        Assert.Equal(200, caster.AbilityCooldownTicksRemaining);
        Assert.Equal(3.5, sim.GetProductionArmorBonus(hurt.InstanceId), 6);
        Assert.Equal(0.0, sim.GetProductionArmorBonus(healthy.InstanceId), 6);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.FrostArmor);
        Assert.Equal(caster.InstanceId, fx.SourceInstanceId);
        Assert.Equal(hurt.InstanceId, fx.TargetInstanceId);

        // The buff is active for 30s (750 ticks); pruning at the expiry tick removes it.
        SetTick(sim, 749);
        CallVoid(sim, "PruneFrostArmorBuffs");
        Assert.Equal(3.5, sim.GetProductionArmorBonus(hurt.InstanceId), 6);
        SetTick(sim, 750);
        CallVoid(sim, "PruneFrostArmorBuffs");
        Assert.Equal(0.0, sim.GetProductionArmorBonus(hurt.InstanceId), 6);
    }

    [Fact]
    public void FrostArmor_MeleeRetaliationRootsAttackerAndUsesHeroDuration()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, Rich, "o00A", FactionId.Player, 500, instanceId: 9001, mana: 200);
        var ally = AddUnit(sim, Rich, "n018", FactionId.Player, 560, instanceId: 9002);
        ally.Hp = 250;
        var melee = AddUnit(sim, Rich, "n017", FactionId.Enemy, 650, instanceId: 9003);
        var ranged = AddUnit(sim, Rich, "n02J", FactionId.Enemy, 700, instanceId: 9004);
        var hero = AddUnit(
            sim,
            Rich,
            "n017",
            FactionId.Enemy,
            680,
            instanceId: 9005,
            definition: Production.GetUnit("n017") with { IsHero = true });
        var rule = Production.GetUnit("o00A").ProductionAbilities.FrostArmor!;

        CallVoid(sim, "TryFrostArmorCast", caster, rule);
        Assert.Equal(6.0, sim.GetProductionArmorBonus(ally.InstanceId), 6);

        CallVoid(sim, "ApplyAttackToUnit", melee, ally, melee.Definition.PrimaryAttack);
        Assert.Equal(150, melee.RootTicksRemaining);

        CallVoid(sim, "ApplyAttackToUnit", ranged, ally, ranged.Definition.PrimaryAttack);
        Assert.Equal(0, ranged.RootTicksRemaining);

        CallVoid(sim, "ApplyAttackToUnit", hero, ally, hero.Definition.PrimaryAttack);
        Assert.Equal(38, hero.RootTicksRemaining);
        Assert.True(sim.RecentAbilityFx.Count(e => e.Kind == AbilityFxKind.FrostFreeze) >= 2);
    }

    [Fact]
    public void FrostBreath_AfrzFreezesPrimaryAndNearbyEnemiesOnCooldown()
    {
        var sim = NewSim();
        var dragon = AddUnit(sim, Rich, "n02M", FactionId.Player, 500, instanceId: 9001);
        var primary = AddUnit(sim, Rich, "n013", FactionId.Enemy, 900, instanceId: 9002);
        var near = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1050, instanceId: 9003);
        var far = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1400, instanceId: 9004);

        CallVoid(sim, "ApplyAttackToUnit", dragon, primary, dragon.Definition.PrimaryAttack);

        Assert.Equal(38, primary.RootTicksRemaining);
        Assert.Equal(38, near.RootTicksRemaining);
        Assert.Equal(0, far.RootTicksRemaining);
        Assert.Equal(25, dragon.FreezeAttackReadyAtTick);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.FrostFreeze);
        Assert.Equal(200, fx.Radius);

        var late = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1100, instanceId: 9005);
        CallVoid(sim, "ApplyAttackToUnit", dragon, late, dragon.Definition.PrimaryAttack);
        Assert.Equal(0, late.RootTicksRemaining);

        SetTick(sim, 25);
        var late2 = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1200, instanceId: 9006);
        CallVoid(sim, "ApplyAttackToUnit", dragon, late2, dragon.Definition.PrimaryAttack);
        Assert.Equal(38, late2.RootTicksRemaining);
    }

    [Fact]
    public void FrostNova_A044DamagesEnemiesInsideRadiusAroundPrimary()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, Rich, "o00D", FactionId.Player, 500, instanceId: 9001, mana: 180);
        var primary = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1100, instanceId: 9002);
        var near = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1350, instanceId: 9003);
        var far = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1700, instanceId: 9004);
        var rule = Production.GetUnit("o00D").ProductionAbilities.ScriptedCast!;

        CallVoid(sim, "TryScriptedCast", queen, rule);

        Assert.Equal(55, queen.Mana, 6);
        Assert.Equal(250, queen.AbilityCooldownTicksRemaining);
        Assert.Equal(1500 - 240, primary.Hp, 6);
        Assert.Equal(1500 - 240, near.Hp, 6);
        Assert.Equal(1500, far.Hp, 6);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.FrostNova);
        Assert.Equal(350, fx.Radius);
        Assert.Equal(primary.InstanceId, fx.TargetInstanceId);
    }

    [Fact]
    public void Howl_A05CShredsArmorAndWeakensDamageInsideRadiusAroundCaster()
    {
        var sim = NewSim();
        var shaman = AddUnit(sim, Rich, "n013", FactionId.Player, 500, instanceId: 9001, mana: 75);
        var near = AddUnit(sim, Rich, "n017", FactionId.Enemy, 600, instanceId: 9002);
        var near2 = AddUnit(sim, Rich, "n017", FactionId.Enemy, 1000, instanceId: 9003);
        var far = AddUnit(sim, Rich, "n017", FactionId.Enemy, 1500, instanceId: 9004);
        var rule = Production.GetUnit("n013").ProductionAbilities.ScriptedCast!;
        var beforeArmor = CallResult<double>(sim, "ArmorFactorFor", near);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(near.InstanceId), 6);

        CallVoid(sim, "TryScriptedCast", shaman, rule);

        Assert.Equal(55, shaman.Mana, 6);
        Assert.Equal(375, shaman.AbilityCooldownTicksRemaining);
        Assert.Equal(250, near.VoodooArmorShredTicksRemaining);
        Assert.Equal(4, near.VoodooArmorShredAmount, 6);
        Assert.Equal(250, near.NorthWeakenTicksRemaining);
        Assert.Equal(0.7, sim.GetProductionOutgoingDamageMultiplier(near.InstanceId), 6);
        var afterArmor = CallResult<double>(sim, "ArmorFactorFor", near);
        Assert.True(afterArmor > beforeArmor);
        Assert.Equal(250, near2.VoodooArmorShredTicksRemaining);
        Assert.Equal(0.7, sim.GetProductionOutgoingDamageMultiplier(near2.InstanceId), 6);
        Assert.Equal(0, far.VoodooArmorShredTicksRemaining);
        Assert.Equal(0, far.NorthWeakenTicksRemaining);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(far.InstanceId), 6);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.Howl);
    }

    [Fact]
    public void Stomp_A05EStunsAndDamagesGroundEnemiesOnly()
    {
        var sim = NewSim();
        var knight = AddUnit(sim, Rich, "n016", FactionId.Player, 500, instanceId: 9001, mana: 100);
        var ground = AddUnit(sim, Rich, "n013", FactionId.Enemy, 580, instanceId: 9002);
        var ground2 = AddUnit(sim, Rich, "n013", FactionId.Enemy, 800, instanceId: 9003);
        var air = AddUnit(sim, Rich, "n010", FactionId.Enemy, 560, instanceId: 9004);
        var far = AddUnit(sim, Rich, "n013", FactionId.Enemy, 1000, instanceId: 9005);
        var rule = Production.GetUnit("n016").ProductionAbilities.ScriptedCast!;

        CallVoid(sim, "TryScriptedCast", knight, rule);

        Assert.Equal(75, knight.Mana, 6);
        Assert.Equal(300, knight.AbilityCooldownTicksRemaining);
        Assert.Equal(88, ground.StunTicksRemaining);
        Assert.Equal(88, ground2.StunTicksRemaining);
        Assert.Equal(1500 - 75, ground.Hp, 6);
        Assert.Equal(1500 - 75, ground2.Hp, 6);
        Assert.Equal(0, air.StunTicksRemaining);
        Assert.Equal(650, air.Hp, 6);
        Assert.Equal(0, far.StunTicksRemaining);
        Assert.Equal(1500, far.Hp, 6);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.Stomp);
    }

    [Fact]
    public void CommandAura_AOacReducesOnlyNearbyEnemyOutgoingDamage()
    {
        var sim = NewSim();
        AddUnit(sim, Rich, "n02B", FactionId.Player, 500, instanceId: 9001);
        var near = AddUnit(sim, Rich, "n017", FactionId.Enemy, 780, instanceId: 9002);
        var edge = AddUnit(sim, Rich, "n017", FactionId.Enemy, 801, instanceId: 9003);
        var ally = AddUnit(sim, Rich, "n017", FactionId.Player, 700, instanceId: 9004);

        Assert.Equal(0.8, sim.GetProductionOutgoingDamageMultiplier(near.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(edge.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(ally.InstanceId), 6);

        near.NorthWeakenTicksRemaining = 250;
        near.NorthWeakenDamageFactor = 0.7;
        Assert.Equal(0.56, sim.GetProductionOutgoingDamageMultiplier(near.InstanceId), 6);
    }

    [Fact]
    public void Pulverize_ANdeMultipliesWeaponDamageAgainstCastle()
    {
        var sim = NewSim();
        var mammoth = AddUnit(sim, Rich, "n02B", FactionId.Player, 1200, instanceId: 9001);
        var plain = AddUnit(sim, Rich, "n017", FactionId.Player, 1300, instanceId: 9002);
        var fixedAttack = mammoth.Definition.PrimaryAttack with { Dice = 0, Plus = 100 };

        var before = sim.Enemy.CastleHp;
        CallVoid(sim, "ApplyAttackToCastle", mammoth, sim.Enemy, fixedAttack);
        var expectedMammoth = 100 * 1.5 *
                              CallResult<double>(sim, "TierCastleDamageScale", mammoth) *
                              Production.Damage.GetMultiplier(AttackType.Siege, ArmorType.Fort) *
                              ArmorFormula.DamageFactor(5);
        Assert.Equal(before - expectedMammoth, sim.Enemy.CastleHp, 6);

        var beforePlain = sim.Enemy.CastleHp;
        var plainAttack = fixedAttack with { Type = AttackType.Normal };
        CallVoid(sim, "ApplyAttackToCastle", plain, sim.Enemy, plainAttack);
        var expectedPlain = 100 *
                            CallResult<double>(sim, "TierCastleDamageScale", plain) *
                            Production.Damage.GetMultiplier(AttackType.Normal, ArmorType.Fort) *
                            ArmorFormula.DamageFactor(5);
        Assert.Equal(beforePlain - expectedPlain, sim.Enemy.CastleHp, 6);
    }

    [Fact]
    public void ManaAura_A042BoostsFriendlyManaRegenInsideRadius()
    {
        var sim = NewSim();
        var queen = AddUnit(sim, Rich, "o00D", FactionId.Player, 500, instanceId: 9001);
        var nearMage = AddUnit(sim, Rich, "o00A", FactionId.Player, 1200, instanceId: 9002);
        var farMage = AddUnit(sim, Rich, "o00A", FactionId.Player, 1400, instanceId: 9003);

        Assert.Equal(1.5, sim.GetProductionManaRegenBonus(queen.InstanceId), 6);
        Assert.Equal(0.6, sim.GetProductionManaRegenBonus(nearMage.InstanceId), 6);
        Assert.Equal(0.0, sim.GetProductionManaRegenBonus(farMage.InstanceId), 6);
        Assert.Equal(6.5, sim.GetProductionManaRegenRate(queen.InstanceId), 6);
        Assert.Equal(2.6, sim.GetProductionManaRegenRate(nearMage.InstanceId), 6);
        Assert.Equal(2.0, sim.GetProductionManaRegenRate(farMage.InstanceId), 6);
    }

    [Fact]
    public void SlowAttacks_AfraAndA03YApplyMoveAndAttackSlow()
    {
        var sim = NewSim();
        var mage = AddUnit(sim, Rich, "o00A", FactionId.Player, 500, instanceId: 9001);
        var target = AddUnit(sim, Rich, "n013", FactionId.Enemy, 650, instanceId: 9002);
        CallVoid(sim, "ApplyAttackToUnit", mage, target, mage.Definition.PrimaryAttack);
        Assert.Equal(125, target.SlowTicksRemaining);
        Assert.Equal(0.7, target.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.7, target.SlowAttackSpeedFactor, 6);

        var dragonSim = NewSim();
        var dragon = AddUnit(dragonSim, Rich, "n010", FactionId.Player, 500, instanceId: 9101);
        var dragonTarget = AddUnit(dragonSim, Rich, "n013", FactionId.Enemy, 650, instanceId: 9102);
        CallVoid(dragonSim, "ApplyAttackToUnit", dragon, dragonTarget, dragon.Definition.PrimaryAttack);
        Assert.Equal(125, dragonTarget.SlowTicksRemaining);
        Assert.Equal(0.7, dragonTarget.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.7, dragonTarget.SlowAttackSpeedFactor, 6);
    }

    [Fact]
    public void MagicResistance_AppliesAdefAIsrAndA07BToSpellDamageAndStatusDurations()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, Rich, "o00A", FactionId.Player, 500, instanceId: 9001);
        // Pin IsHero=false here so this test isolates spell/status resistance scaling from hero duration rules.
        var dragon = AddUnit(
            sim,
            Rich,
            "n02M",
            FactionId.Enemy,
            800,
            instanceId: 9002,
            definition: Production.GetUnit("n02M") with { IsHero = false });
        var mammoth = AddUnit(sim, Rich, "n02B", FactionId.Enemy, 900, instanceId: 9003);

        sim.ApplySpellDamage(caster, dragon, 100);
        sim.ApplySpellDamage(caster, mammoth, 100);

        Assert.Equal(1200 - 22.5, dragon.Hp, 6);
        Assert.Equal(1000 - 70, mammoth.Hp, 6);

        CallVoid(sim, "ApplyEntanglingRoot", caster, dragon, "A0BM", null, 0.0, 4.0, 2.0);
        Assert.Equal(50, dragon.RootTicksRemaining);
        Assert.Empty(sim.GetStatuses(dragon.InstanceId));
    }

    [Fact]
    public void AiSmoke_NorthMirrorIsDeterministicAndSpawnsUnits()
    {
        BattleSimulation Create() => new(
            Production,
            seed: 99,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: "北方",
            enemyRace: "北方");
        var first = Create();
        var second = Create();
        for (var tick = 0; tick < 1500 && first.Outcome == BattleOutcome.Ongoing; tick++)
        {
            first.Step();
        }

        for (var tick = 0; tick < 1500 && second.Outcome == BattleOutcome.Ongoing; tick++)
        {
            second.Step();
        }

        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.Player.CastleHp, second.Player.CastleHp, 6);
        Assert.Equal(first.Enemy.CastleHp, second.Enemy.CastleHp, 6);
        // The AI drives the enemy side; the player side stays idle.
        Assert.Equal(0, first.Player.UnitsSpawned);
        Assert.All(first.Player.Slots, slot => Assert.Null(slot));
        Assert.True(first.Enemy.UnitsSpawned > 0);
        Assert.Equal(first.Player.UnitsSpawned, second.Player.UnitsSpawned);
        Assert.Equal(first.Enemy.UnitsSpawned, second.Enemy.UnitsSpawned);
        var builtIds = first.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.NotEmpty(builtIds);
        Assert.All(builtIds, id => Assert.Contains(id, NorthBuildings));
    }

    [Fact]
    public void TechMode_NorthMirrorRunsWithTechOverrides()
    {
        var sim = new BattleSimulation(
            Production,
            seed: 23,
            enableAi: true,
            enableTechMode: true,
            enableNuclearMode: false,
            playerRace: "北方",
            enemyRace: "北方");
        for (var tick = 0; tick < 800 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Tick > 0);
        Assert.Equal(800, sim.Tick);
        Assert.True(double.IsFinite(sim.Player.CastleHp));
        Assert.True(double.IsFinite(sim.Enemy.CastleHp));
    }

    private static UnitDefinition TestUnit(bool flying = false, bool hero = false, int maxHp = 5000) =>
        Production.GetUnit("hfoo") with
        {
            MaxHp = maxHp,
            Armor = 0,
            Abilities = UnitAbilityRules.Empty,
            Passives = Array.Empty<UnitPassiveDefinition>(),
            MoveSpeed = 0,
            IsFlying = flying,
            TargetType = flying ? "air" : "ground",
            IsHero = hero,
        };

    private static double SpellDamageAgainst(double raw, UnitDefinition target) =>
        raw * Production.Damage.GetMultiplier(AttackType.Spells, target.ArmorType);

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

    private static BuildingState PlaceEnemyCompleted(
        BattleSimulation sim,
        string buildingId,
        double x,
        double y)
    {
        var definition = Production.GetBuilding(buildingId);
        var method = typeof(BattleSimulation).GetMethod(
            "TryStartBuilding",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var args = new object?[] { sim.Enemy, definition, null, null, false, x, y };
        var ok = (bool)method.Invoke(sim, args)!;
        Assert.True(ok, args[2] as string ?? "enemy building placement failed");
        var building = sim.Enemy.Slots
            .OfType<BuildingState>()
            .Single(candidate => candidate.Definition.Id == buildingId && candidate.IsUnderConstruction);
        var guard = 0;
        while (building.IsUnderConstruction && guard++ < 1000)
        {
            sim.Step();
        }

        Assert.False(building.IsUnderConstruction, "enemy building must complete construction.");
        return building;
    }

    private static void SetBuildingCooldown(BuildingState building, int ticks)
    {
        typeof(BuildingState)
            .GetProperty("AttackCooldownTicksRemaining", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(building, ticks);
    }

    [Fact]
    public void FunctionalBuildings_NorthRulesResolveFromPreset()
    {
        var rules = Production.GetRaceSlice("北方").ProductionRules!.NorthRules;
        Assert.NotNull(rules);

        Assert.Equal("h047", rules!.FrozenMushroom.BuildingId);
        Assert.Equal("A06P", rules.FrozenMushroom.AbilityId);
        Assert.Equal(8, rules.FrozenMushroom.CooldownSeconds);
        Assert.Equal(300, rules.FrozenMushroom.Damage);
        Assert.Equal(5, rules.FrozenMushroom.StunSeconds);
        Assert.Equal(2.5, rules.FrozenMushroom.HeroStunSeconds);

        Assert.Equal("h048", rules.FrostLauncher.BuildingId);
        Assert.Equal("A04J", rules.FrostLauncher.AbilityId);
        Assert.Equal(16, rules.FrostLauncher.CooldownSeconds);
        Assert.Equal(50, rules.FrostLauncher.Damage);
        Assert.Equal(6.5, rules.FrostLauncher.FreezeSeconds);
        Assert.Equal(0, rules.FrostLauncher.SplashRadius);

        Assert.Equal("h03L", rules.GreaterFrostLauncher.BuildingId);
        Assert.Equal("A04L", rules.GreaterFrostLauncher.AbilityId);
        Assert.Equal(24, rules.GreaterFrostLauncher.CooldownSeconds);
        Assert.Equal(100, rules.GreaterFrostLauncher.Damage);
        Assert.Equal(8, rules.GreaterFrostLauncher.FreezeSeconds);
        Assert.Equal(250, rules.GreaterFrostLauncher.SplashRadius);
        Assert.Equal(100, rules.GreaterFrostLauncher.SplashDamage);
        Assert.Equal(7, rules.GreaterFrostLauncher.SplashFreezeSeconds);
        Assert.Equal(2.5, rules.GreaterFrostLauncher.SplashFreezeHeroSeconds);

        var orb = rules.WinterOrb;
        Assert.Equal("h03O", orb.BuildingId);
        Assert.Equal("A04I", orb.AbilityId);
        Assert.Equal(40, orb.CooldownSeconds);
        Assert.Equal(3, orb.OrbCount);
        Assert.Equal(250, orb.OrbSpeed);
        Assert.Equal(55, orb.OrbSpreadDegrees);
        Assert.Equal(20, orb.OrbDamagePerPulse);
        Assert.Equal(0.33, orb.OrbDamageIntervalSeconds);
        Assert.Equal(700, orb.OrbDamageRadius);
        Assert.Equal(750, orb.OrbSlowRadius);
        Assert.Equal(0.4, orb.OrbSlowFactor);
        Assert.Equal(2.0, orb.OrbPulseIntervalSeconds);
        Assert.Equal(125, orb.OrbAirDamage);
        Assert.Equal(5, orb.OrbAirStunSeconds);
        Assert.Equal(2.5, orb.OrbAirHeroStunSeconds);
        Assert.Equal(0.5, orb.OrbGroundStunSeconds);
        Assert.Equal(8, orb.OrbGroundRootSeconds);
        Assert.Equal(2.5, orb.OrbGroundRootHeroSeconds);
        Assert.Equal(15, orb.OrbGroundDamagePerSecond);
    }

    [Fact]
    public void FrozenMushroom_StunsAndDamagesRandomEnemyAirUnit()
    {
        var sim = NewSim();
        var mushroom = PlaceCompleted(sim, "h047", 520, 210);
        SimHarness.StepTicks(sim, 5);
        Assert.Equal(0, mushroom.AttackCooldownTicksRemaining);

        var ground = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 1200, instanceId: 9101, definition: TestUnit());
        var air = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 1200, instanceId: 9102, definition: TestUnit(flying: true));
        sim.Step();

        Assert.Equal(200, mushroom.AttackCooldownTicksRemaining);
        Assert.Equal(5000 - SpellDamageAgainst(300, air.Definition), air.Hp, 6);
        Assert.Equal(125, air.StunTicksRemaining);
        Assert.Equal(5000.0, ground.Hp, 6);
        Assert.Equal(0, ground.StunTicksRemaining);

        var heroSim = NewSim();
        PlaceCompleted(heroSim, "h047", 520, 210);
        var heroAir = AddUnit(
            heroSim, Rich, "hfoo", FactionId.Enemy, 1200, instanceId: 9111, definition: TestUnit(flying: true, hero: true));
        heroSim.Step();
        Assert.Equal(5000 - SpellDamageAgainst(300, heroAir.Definition), heroAir.Hp, 6);
        Assert.Equal(63, heroAir.StunTicksRemaining);
    }

    [Fact]
    public void FrozenMushroom_HalvesTheStunOnceForResistantAirUnits()
    {
        var sim = NewSim();
        PlaceCompleted(sim, "h047", 520, 210);
        var dragon = AddUnit(
            sim,
            Rich,
            "n02M",
            FactionId.Enemy,
            1200,
            instanceId: 9121,
            definition: Production.GetUnit("n02M") with { MaxHp = 5000, MoveSpeed = 0, IsHero = false });
        Assert.Equal(0.5, dragon.Definition.Abilities.NegativeStatusResistance!.DurationFactor, 6);

        sim.Step();

        // 5s = 125 ticks, halved once by A07B. Feeding an already scaled
        // duration into ApplyStun used to halve it a second time (32 ticks).
        Assert.Equal(63, dragon.StunTicksRemaining);
    }

    [Fact]
    public void FrostLauncher_FreezesEnemyBuildingAndPausesProduction()
    {
        var sim = NewSim();
        var launcher = PlaceCompleted(sim, "h048", 520, 210);
        Assert.Equal(0, launcher.AttackCooldownTicksRemaining);

        var producer = PlaceEnemyCompleted(sim, "h049", 5050, 210);
        var spawnTicks = producer.SpawnIntervalTicks;
        Assert.True(producer.IsNorthFrozen);
        Assert.Equal(163, producer.FrozenTicksRemaining);
        Assert.Equal(400, launcher.AttackCooldownTicksRemaining);
        Assert.Equal(producer.MaxHp - 50, producer.Hp, 1);
        Assert.Equal(spawnTicks, producer.SpawnRemainingTicks);

        SimHarness.StepTicks(sim, 100);
        Assert.True(producer.IsNorthFrozen);
        Assert.Equal(63, producer.FrozenTicksRemaining);
        Assert.Equal(spawnTicks, producer.SpawnRemainingTicks);
        Assert.Equal(0, sim.Enemy.UnitsSpawned);
        Assert.Equal(300, launcher.AttackCooldownTicksRemaining);

        SimHarness.StepTicks(sim, 63);
        Assert.False(producer.IsNorthFrozen);
        Assert.Equal(0, producer.FrozenTicksRemaining);
        Assert.Equal(spawnTicks, producer.SpawnRemainingTicks);

        sim.Step();
        Assert.Equal(spawnTicks - 1, producer.SpawnRemainingTicks);
    }

    [Fact]
    public void GreaterFrostLauncher_SplashesEnemyBuildingsAndGroundUnits()
    {
        var sim = NewSim();
        PlaceCompleted(sim, "h048", 520, 210);
        var slot = SlotOf(sim, "h048");
        UpgradeCompleted(sim, "h03L", slot);
        var launcher = sim.Player.Slots[slot]!;
        Assert.Equal("h03L", launcher.Definition.Id);
        SetBuildingCooldown(launcher, 1000);

        var first = PlaceEnemyCompleted(sim, "h049", 5000, 740);
        var second = PlaceEnemyCompleted(sim, "h049", 5220, 740);
        var ground = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 5110, instanceId: 9201, definition: TestUnit());
        var hero = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 5110, instanceId: 9202, definition: TestUnit(hero: true));
        var air = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 5110, instanceId: 9203, definition: TestUnit(flying: true));
        var farAway = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 1000, instanceId: 9204, definition: TestUnit());

        var firstHp = first.Hp;
        var secondHp = second.Hp;
        SetBuildingCooldown(launcher, 0);
        sim.Step();

        Assert.Equal(600, launcher.AttackCooldownTicksRemaining);
        Assert.Equal(firstHp - 100, first.Hp, 1);
        Assert.Equal(secondHp - 100, second.Hp, 1);
        Assert.True(first.IsNorthFrozen);
        Assert.True(second.IsNorthFrozen);
        Assert.Equal(
            new[] { 175, 200 },
            new[] { first.FrozenTicksRemaining, second.FrozenTicksRemaining }.OrderBy(x => x).ToArray());

        var groundDamage = SpellDamageAgainst(100, ground.Definition);
        Assert.Equal(5000 - groundDamage, ground.Hp, 6);
        Assert.Equal(5000 - groundDamage, hero.Hp, 6);
        Assert.Equal(5000 - groundDamage, air.Hp, 6);
        Assert.Equal(175, ground.RootTicksRemaining);
        Assert.Equal(63, hero.RootTicksRemaining);
        Assert.Equal(0, air.RootTicksRemaining);
        Assert.Equal(5000.0, farAway.Hp, 6);
        Assert.Equal(0, farAway.RootTicksRemaining);
    }

    [Fact]
    public void AbsoluteZeroLauncher_OrbsPulseSlowStunAndRoot()
    {
        var sim = NewSim();
        var air = AddUnit(sim, Rich, "hfoo", FactionId.Enemy, 550, instanceId: 9301, definition: TestUnit(flying: true));
        var ally = AddUnit(sim, Rich, "hfoo", FactionId.Player, 900, instanceId: 9302, definition: TestUnit());
        var winter = PlaceCompleted(sim, "h03O", 520, 210);
        Assert.True(winter.Definition.IsLegendary);
        Assert.Equal(1, sim.Player.FoodUsed);
        Assert.Equal(3, sim.NorthFrostOrbs.Count);
        Assert.All(sim.NorthFrostOrbs, orb => Assert.Equal(FactionId.Player, orb.Owner));
        Assert.Equal(1000, winter.AttackCooldownTicksRemaining);
        Assert.Equal(0.6, CallResult<double>(sim, "MechanicalMovementFactor", air), 6);
        Assert.Equal(0.6, CallResult<double>(sim, "MechanicalAttackSlowFactor", air), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "MechanicalMovementFactor", ally), 6);

        var mult = Production.Damage.GetMultiplier(AttackType.Spells, air.Definition.ArmorType);
        SimHarness.StepTicks(sim, 7);
        // All three orbs pulse 20 spell damage at tick 8 after launch.
        Assert.Equal(5000 - 3 * 20 * mult, air.Hp, 6);
        Assert.Equal(5000.0, ally.Hp, 6);

        SimHarness.StepUntil(sim, () => air.StunTicksRemaining > 0, 130);
        Assert.Equal(125, air.StunTicksRemaining);
        Assert.Equal(0, air.RootTicksRemaining);
        // The 2s air pulse (125 damage) landed after the first volley and
        // before the 2s stun was observed; each orb keeps pulsing 20 damage
        // every 0.33s while it remains within 700 of the target.
        var airLost = 5000 - air.Hp;
        Assert.True(airLost >= (60 + 125) * mult - 1e-6, $"air lost {airLost}");
        Assert.True(airLost <= (60 + 12 * 60 + 125) * mult + 1e-6, $"air lost {airLost}");
        Assert.True(sim.NorthFrostOrbs.Count is >= 1 and <= 3);

        var groundSim = NewSim();
        var ground = AddUnit(groundSim, Rich, "hfoo", FactionId.Enemy, 550, instanceId: 9311, definition: TestUnit());
        PlaceCompleted(groundSim, "h03O", 520, 210);
        SimHarness.StepUntil(groundSim, () => ground.StunTicksRemaining > 0, 130);
        Assert.Equal(13, ground.StunTicksRemaining);
        Assert.Equal(200, ground.RootTicksRemaining);

        var burnSim = NewSim();
        var victim = AddUnit(burnSim, Rich, "hfoo", FactionId.Enemy, 1000, instanceId: 9321, definition: TestUnit());
        var hero = AddUnit(burnSim, Rich, "hfoo", FactionId.Enemy, 1000, instanceId: 9322, definition: TestUnit(hero: true));
        CallVoid(burnSim, "ApplyNorthEntangle", victim, FactionId.Player, 15.0, 8.0, 2.5);
        CallVoid(burnSim, "ApplyNorthEntangle", hero, FactionId.Player, 15.0, 8.0, 2.5);
        Assert.Equal(200, victim.RootTicksRemaining);
        Assert.Equal(63, hero.RootTicksRemaining);
        var victimDamage = SpellDamageAgainst(15, victim.Definition);
        SimHarness.StepTicks(burnSim, 25);
        Assert.Equal(5000 - victimDamage, victim.Hp, 6);

        var lifeSim = NewSim();
        var lifeLauncher = PlaceCompleted(lifeSim, "h03O", 520, 210);
        Assert.Equal(3, lifeSim.NorthFrostOrbs.Count);
        SetBuildingCooldown(lifeLauncher, 5000);
        SimHarness.StepTicks(lifeSim, 1100);
        Assert.Empty(lifeSim.NorthFrostOrbs);
    }

    [Fact]
    public void AbsoluteZeroLauncher_HalvesStunOnceForResistantUnits()
    {
        // Air: 5s = 125 ticks, halved once by A07B (pin IsHero=false to test pure resistance halving).
        var airSim = NewSim();
        var dragon = AddUnit(
            airSim,
            Rich,
            "n02M",
            FactionId.Enemy,
            550,
            instanceId: 9331,
            definition: Production.GetUnit("n02M") with { MaxHp = 5000, MoveSpeed = 0, IsHero = false });
        PlaceCompleted(airSim, "h03O", 520, 210);
        SimHarness.StepUntil(airSim, () => dragon.StunTicksRemaining > 0, 130);
        Assert.Equal(63, dragon.StunTicksRemaining);

        // Ground: 0.5s rounds up to 13 ticks, halved once to 7; root 8s=200 halved to 100.
        var groundSim = NewSim();
        var walker = AddUnit(
            groundSim,
            Rich,
            "n02M",
            FactionId.Enemy,
            550,
            instanceId: 9332,
            definition: Production.GetUnit("n02M") with
            {
                MaxHp = 5000,
                MoveSpeed = 0,
                IsFlying = false,
                TargetType = "ground",
                IsHero = false,
            });
        PlaceCompleted(groundSim, "h03O", 520, 210);
        SimHarness.StepUntil(groundSim, () => walker.StunTicksRemaining > 0, 130);
        Assert.Equal(7, walker.StunTicksRemaining);
        Assert.Equal(100, walker.RootTicksRemaining);
    }
}
