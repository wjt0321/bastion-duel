using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Orc fourth-race coverage: slice contract (13 production lines + 13 units),
/// Absk berserk, Aweb/Aens grounding, Adts detection, AInf inner fire, Aoar
/// self heal, AEar melee aura, AIsb/ANab voodoo, A095 twin wards and the
/// shared economy/tech/AI plan invariants.
/// </summary>
public class OrcTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] OrcBuildings =
    {
        "h029", "h02U", "h031",
        "h02K", "h092", "h035",
        "h02B", "h02J",
        "h02H", "h05E",
        "h02P", "h02I", "o000",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var human = Production.GetRaceSlice("人類");
        var orc = Production.GetRaceSlice("獸人");
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        var orcRich = orc with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = orc.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(orcRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "獸人",
        string enemyRace = "獸人",
        ulong seed = 13,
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

    private static List<object> GetWards(BattleSimulation sim)
    {
        var field = typeof(BattleSimulation).GetField("_orcWards", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var enumerable = (System.Collections.IEnumerable)field.GetValue(sim)!;
        var result = new List<object>();
        foreach (var item in enumerable)
        {
            result.Add(item);
        }

        return result;
    }

    private static T WardProperty<T>(object ward, string name) =>
        (T)ward.GetType().GetProperty(name)!.GetValue(ward)!;

    private static UnitState? FindTarget(BattleSimulation sim, UnitState attacker)
    {
        var method = typeof(BattleSimulation).GetMethod("FindTargetUnit", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var args = new object?[] { attacker, null };
        return (UnitState?)method.Invoke(sim, args);
    }

    private static void ApplyDamage(
        BattleSimulation sim,
        UnitState target,
        double damage,
        FactionId attackerOwner,
        UnitState? killer)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            new[] { typeof(UnitState), typeof(double), typeof(FactionId), typeof(UnitState) },
            null)!;
        method.Invoke(sim, new object?[] { target, damage, attackerOwner, killer });
    }

    [Fact]
    public void ProductionLoader_LoadsOrcSliceWithExpectedRosterAndSharedRules()
    {
        Assert.Contains("獸人", Production.RaceSlices.Keys);
        var orc = Production.GetRaceSlice("獸人");
        var human = Production.GetRaceSlice("人類");
        var nightElf = Production.GetRaceSlice("夜精靈");

        Assert.Equal("bastionduel.production.race.v1", orc.Schema);
        Assert.Equal("獸人", orc.PlayerRace);
        Assert.Equal(OrcBuildings, orc.Buildings.ToArray());
        Assert.Equal(13, orc.Buildings.Count);
        Assert.DoesNotContain("h02R", orc.Buildings);
        Assert.DoesNotContain("h02O", orc.Buildings);
        Assert.DoesNotContain("h02N", orc.Buildings);

        var spawnedUnits = orc.Buildings
            .Select(id => Production.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(13, spawnedUnits.Length);
        Assert.All(spawnedUnits, id => Assert.Equal("獸人", Production.GetUnit(id!).Race));

        Assert.True(Production.GetBuilding("h02J").IsLegendary);
        Assert.False(Production.GetBuilding("h05E").IsLegendary);
        Assert.False(Production.GetBuilding("h029").IsLegendary);
        Assert.False(Production.GetBuilding("h02K").IsLegendary);

        Assert.Equal(500, orc.StartingGold);
        Assert.Equal(125, orc.StartingLumber);
        Assert.Equal(5.0, orc.IncomeIntervalSeconds);
        Assert.Equal(1.0, orc.BaseIncomeRate);
        Assert.Equal(15, orc.BuildingSlots);
        Assert.Equal("獸人", orc.PlayerRace);

        var rules = orc.ProductionRules!;
        Assert.Equal(1, rules.StartingFoodCap);
        Assert.Equal(1, rules.LegendaryFoodCost);
        Assert.Equal(120, rules.CombatTuning.MaxHpPercent, 6);
        Assert.Equal(120, rules.CombatTuning.WeaponDamagePercent, 6);
        Assert.Equal(human.ProductionRules!.SpawnProtectionSeconds, rules.SpawnProtectionSeconds);
        Assert.Equal(human.ProductionRules.UnitWeaponDamageMultiplier, rules.UnitWeaponDamageMultiplier);
        Assert.Equal(human.ProductionRules.MaxAliveUnits, rules.MaxAliveUnits);
        Assert.Equal(human.ProductionRules.Technology.Chain, rules.Technology.Chain);
        Assert.Equal(nightElf.ProductionRules!.GateWave.Enabled, rules.GateWave.Enabled);
        Assert.Equal(nightElf.ProductionRules.GateWave.Radius, rules.GateWave.Radius, 6);
        Assert.Equal(nightElf.ProductionRules.GateWave.HoldSeconds, rules.GateWave.HoldSeconds, 6);

        Assert.Equal(0.36, rules.IncomeFactorByBuildingId["h02I"], 6);
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h029"], 6);
        Assert.Equal(0.75, rules.LumberRefundFactorByBuildingId["h02I"], 6);
        Assert.Equal(1.0, rules.LumberRefundFactorByBuildingId["h029"], 6);
        // 13 roster buildings plus the shared auto-registered h06K launcher.
        Assert.Equal(14, rules.IncomeFactorByBuildingId.Count);
        Assert.Equal(14, rules.LumberRefundFactorByBuildingId.Count);
        Assert.Equal(0.0, rules.IncomeFactorByBuildingId["h06K"], 6);
        Assert.False(rules.IncomeFactorByBuildingId.ContainsKey("h012"));
        Assert.Equal(10, rules.SpawnIntervalSecondsByBuildingId["h029"], 6);
        Assert.Equal(14, rules.SpawnIntervalSecondsByBuildingId["h02U"], 6);
        Assert.Equal(18, rules.SpawnIntervalSecondsByBuildingId["h031"], 6);
        Assert.Equal(16, rules.SpawnIntervalSecondsByBuildingId["h092"], 6);
        Assert.Equal(18, rules.SpawnIntervalSecondsByBuildingId["h035"], 6);
        Assert.Equal(28, rules.SpawnIntervalSecondsByBuildingId["h02J"], 6);
        Assert.Equal(28, rules.SpawnIntervalSecondsByBuildingId["h05E"], 6);
        Assert.Equal(13, rules.SpawnIntervalSecondsByBuildingId.Count);

        Assert.Equal(21, rules.BuildingCombat["h029"].BountyGold);
        Assert.Equal(149, rules.BuildingCombat["h02J"].BountyGold);
        Assert.Equal(55, rules.BuildingCombat["h05E"].BountyGold);
        Assert.Equal(1.0, rules.BuildingCombat["h02J"].HpRegenPerSecond, 6);
        Assert.Equal(1.0, rules.BuildingCombat["h05E"].HpRegenPerSecond, 6);
        Assert.Equal(0.5, rules.BuildingCombat["h029"].HpRegenPerSecond, 6);
        Assert.True(rules.BuildingCombat.ContainsKey("h06K"));
        Assert.False(rules.BuildingCombat.ContainsKey("h012"));

        Assert.Equal(
            new[] { "h029", "h02B", "h02K", "h02H", "h02P", "h02I", "o000" },
            orc.AiEconomy.OpeningBuildPool.ToArray());
        Assert.Equal(new[] { "h02U", "h092", "h035", "h02J", "h05E" }, orc.AiEconomy.GrowthUpgradeIds.ToArray());
        Assert.Equal(new[] { "h031" }, orc.AiEconomy.LateUpgradeIds.ToArray());
        Assert.NotNull(orc.AiPlan);
        Assert.Equal("h029", orc.AiPlan!.FallbackRootId);
        Assert.Equal(15, orc.AiPlan.RootPlan.Count);
        Assert.All(orc.AiPlan.RootPlan, id => Assert.Contains(id, orc.Buildings));
        Assert.All(orc.AiEconomy.OpeningBuildPool, id =>
            Assert.Null(Production.GetBuilding(id).PreviousBuildingId));
        Assert.All(orc.AiEconomy.GrowthUpgradeIds, id =>
            Assert.Contains(Production.GetBuilding(id).PreviousBuildingId!, orc.AiEconomy.OpeningBuildPool));
        Assert.All(orc.AiEconomy.LateUpgradeIds, id =>
            Assert.Contains(Production.GetBuilding(id).PreviousBuildingId!, orc.AiEconomy.GrowthUpgradeIds));
    }

    [Fact]
    public void OrcUnits_ParseExpectedAbilityRules()
    {
        var warrior = Production.GetUnit("o002");
        Assert.Equal(10, Assert.Single(warrior.Passives, p => p.AbilityId == "A0B8").ChancePercent, 6);
        var veteran = Production.GetUnit("o004");
        Assert.Contains(veteran.Passives, p => p.AbilityId == "A02V" && p.ChancePercent == 25 && p.Multiplier == 2);

        var blademaster = Production.GetUnit("o005");
        Assert.Contains(blademaster.Passives, p => p.AbilityId == "A02W" && p.ChancePercent == 30 && p.Multiplier == 3);
        var pulverize = Assert.Single(blademaster.Abilities.AreaProcs);
        Assert.Equal("A02P", pulverize.AbilityId);
        Assert.Equal(35, pulverize.ChancePercent, 6);
        Assert.Equal(130, pulverize.Damage, 6);
        Assert.Equal(200, pulverize.FullRadius, 6);
        Assert.Equal(200, pulverize.HalfRadius, 6);
        Assert.Contains("A00U", blademaster.AbilityIds);
        var evasion = Assert.Single(blademaster.Abilities.Evasions);
        Assert.Equal("A00U", evasion.AbilityId);
        Assert.Equal(0.15, evasion.EvasionChance, 6);
        Assert.Equal(575.0, veteran.MaxHp, 6);

        var shaman = Production.GetUnit("o003");
        var innerFire = shaman.ProductionAbilities.InnerFire!;
        Assert.Equal("A02M", innerFire.AbilityId);
        Assert.Equal(4, innerFire.ArmorBonus);
        Assert.Equal(3, innerFire.HpRegenPerSecond, 6);
        Assert.Equal(0.33, innerFire.BonusDamageFactor, 6);
        Assert.Equal(35, innerFire.ManaCost, 6);
        Assert.Equal(6, innerFire.CooldownSeconds, 6);
        Assert.Equal(600, innerFire.Range, 6);
        Assert.Equal(60, innerFire.DurationSeconds, 6);
        Assert.Contains("friend", innerFire.Targets);

        var windrider = Production.GetUnit("o00B");
        Assert.Contains("A08P", riderVisualOnly(windrider));
        Assert.Equal(0.2, windrider.Abilities.SpellResistance!.SpellDamageFactor, 6);

        var kodo = Production.GetUnit("o008");
        var aura = kodo.ProductionAbilities.RangedDamageAura!;
        Assert.Equal("A035", aura.AbilityId);
        Assert.Equal(900, aura.Radius, 6);
        Assert.Equal(0.2, aura.BonusFraction, 6);
        Assert.True(aura.AffectsMelee);
        Assert.False(aura.AffectsRanged);
        Assert.Equal(3, kodo.Abilities.ArmorAura!.ArmorBonus, 6);
        Assert.Equal(900, kodo.Abilities.ArmorAura.Radius, 6);

        var hunter = Production.GetUnit("n00V");
        var berserk = hunter.Abilities.Berserk!;
        Assert.Equal("A02I", berserk.AbilityId);
        Assert.Equal(0.25, berserk.MoveSpeedBonus, 6);
        Assert.Equal(2.0, berserk.AttackSpeedBonus, 6);
        Assert.Equal(0.1, berserk.DamageTakenBonus, 6);
        Assert.Equal(6, berserk.DurationSeconds, 6);
        Assert.Equal(6, berserk.HeroDurationSeconds, 6);
        var ensnare = hunter.ProductionAbilities.ScriptedCast!;
        Assert.Equal("A06I", ensnare.AbilityId);
        Assert.Equal(6, ensnare.CooldownSeconds, 6);
        Assert.Equal(0, ensnare.ManaCost, 6);
        Assert.Equal(600, ensnare.Range, 6);
        Assert.Equal(0, ensnare.Radius, 6);
        Assert.Equal(1, ensnare.MaxTargets);
        Assert.Equal("A06H", ensnare.TriggeredAbilityId);
        Assert.Equal("Aens", ensnare.TriggeredCode);
        Assert.Equal(0, ensnare.DamagePerSecond, 6);
        Assert.Equal(12, ensnare.DurationSeconds, 6);
        Assert.Equal(3, ensnare.HeroDurationSeconds, 6);
        Assert.Equal("Bena,Beng", ensnare.BuffId);
        Assert.Equal(new[] { "air" }, ensnare.TargetTypes.ToArray());
        Assert.False(ensnare.ExcludeHeroes);

        var lord = Production.GetUnit("n01O");
        var web = lord.Abilities.Grounding!;
        Assert.Equal("A0F8", web.AbilityId);
        Assert.Equal("Aweb", web.Code);
        Assert.Equal(6, web.CooldownSeconds, 6);
        Assert.Equal(800, web.Range, 6);
        Assert.Equal(12, web.DurationSeconds, 6);
        Assert.Equal(12, web.HeroDurationSeconds, 6);
        Assert.Contains("air", web.Targets);
        Assert.Equal(8, lord.Abilities.HealingAura!.HpPerSecond, 6);
        Assert.Equal("A0BO", lord.Abilities.HealingAura.AbilityId);
        var lordBerserk = lord.Abilities.Berserk!;
        Assert.Equal("A02I", lordBerserk.AbilityId);
        Assert.Contains(lord.Passives, p => p.AbilityId == "A06L" && p.Code == "AOcr" && p.ChancePercent == 20 && p.Multiplier == 2);
        Assert.Contains(lord.Passives, p => p.AbilityId == "A0F3" && p.Code == "AHbh" && p.ChancePercent == 15 && p.DurationSeconds == 1);
        Assert.Equal(0.3, lord.Abilities.SpellResistance!.SpellDamageFactor, 6);

        var guldan = Production.GetUnit("h06U");
        Assert.Contains("A0F5", riderVisualOnly(guldan));
        Assert.Contains("A07J", guldan.Abilities.ScriptMarkerAbilityIds);
        Assert.NotNull(guldan.Abilities.FlatDamage);
        Assert.Equal(0.3, guldan.Abilities.SpellResistance!.SpellDamageFactor, 6);
        Assert.Equal("A0EH", guldan.Abilities.Detection!.AbilityId);
        Assert.Equal(700, guldan.Abilities.Detection!.Radius, 6);
        var voodoo = Assert.Single(guldan.Abilities.OnAttackSpells, s => s.TriggeredCode == "ANab");
        Assert.Equal("A0EV", voodoo.AbilityId);
        Assert.Equal("A0EX", voodoo.TriggeredAbilityId);
        Assert.Equal(100, voodoo.ChancePercent, 6);
        Assert.Equal(400, voodoo.Area!.Value, 6);
        Assert.Equal(5, voodoo.DurationSeconds!.Value, 6);
        Assert.Equal(2, voodoo.HeroDurationSeconds, 6);
        Assert.Equal(15, voodoo.CooldownSeconds, 6);
        Assert.Equal(0.15, voodoo.MoveSpeedSlow, 6);
        Assert.Equal(0.15, voodoo.AttackSpeedSlow, 6);
        Assert.Equal(2, voodoo.ArmorReduction, 6);
        Assert.Equal(40, voodoo.DamagePerSecond, 6);
        Assert.Contains("organic", voodoo.Targets);
        var wards = guldan.ProductionAbilities.WardCast!;
        Assert.Equal("A095", wards.AbilityId);
        Assert.Equal(15, wards.CooldownSeconds, 6);
        Assert.Equal(50, wards.ManaCost, 6);
        Assert.Equal(480, wards.Range, 6);
        Assert.Equal(8, wards.HexWardDurationSeconds, 6);
        Assert.Equal(25, wards.HexWardDamagePerSecond, 6);
        Assert.Equal(650, wards.HexWardDamageRadius, 6);
        Assert.Equal(700, wards.HexWardSlowRadius, 6);
        Assert.Equal(0.25, wards.HexWardSlowFactor, 6);
        Assert.Equal(10, wards.HealWardDurationSeconds, 6);
        Assert.Equal(700, wards.HealWardRadius, 6);
        Assert.Equal(2, wards.HealWardPercentPerSecond, 6);

        var siege = Production.GetUnit("o001");
        Assert.True(siege.IsMechanical);
        var burning = siege.Abilities.BurningAttack!;
        Assert.Equal("A02J", burning.AbilityId);
        Assert.Equal(225, burning.Radius, 6);
        Assert.Equal(48, burning.DamagePerSecond, 6); // DataA 12 / DataB 0.25s pulse interval

        var spiritWalker = Production.GetUnit("o00E");
        Assert.Equal(50, spiritWalker.Abilities.ManaBurn!.ManaBurn, 6);
        Assert.Equal(1, spiritWalker.Abilities.ManaBurn.DamageMultiplier, 6);
        Assert.Contains(spiritWalker.Passives, p => p.AbilityId == "A01U");

        var falcon = Production.GetUnit("o009");
        Assert.Equal("air", falcon.TargetType);
        Assert.Equal(4, falcon.Abilities.PoisonAttack!.DamagePerSecond, 6);
        Assert.Equal(0.2, falcon.Abilities.PoisonAttack.MoveSpeedSlow, 6);
        Assert.Equal(0.2, falcon.Abilities.PoisonAttack.AttackSpeedSlow, 6);
        Assert.Equal(3, falcon.Abilities.PoisonAttack.DurationSeconds, 6);
        Assert.Equal(0.75, falcon.Abilities.PoisonAttack.HeroDurationSeconds, 6);

        static IReadOnlyList<string> riderVisualOnly(UnitDefinition definition) =>
            definition.Abilities.VisualOnlyAbilityIds;
    }

    [Fact]
    public void Berserk_KillRefreshBoostsSpeedAndRaisesDamageTaken()
    {
        var sim = NewSim();
        var hunter = AddUnit(sim, Rich, "n00V", FactionId.Player, 700, instanceId: 9001);
        var enemy = AddUnit(sim, Rich, "o002", FactionId.Enemy, 800, instanceId: 9002);
        var baseStep = CallResult<double>(sim, "UnitStepPerTick", hunter);
        var baseCooldown = CallResult<double>(sim, "WeaponCooldownTicks", hunter, 1.5);
        Assert.Equal(0, CallResult<double>(sim, "BerserkHaste", hunter), 6);
        Assert.Equal(0, hunter.BerserkExpiresAtTick);

        enemy.IsAlive = false;
        CallVoid(sim, "OnUnitKilled", hunter, enemy);
        Assert.Equal(150, hunter.BerserkExpiresAtTick);
        var berserkFx = Assert.Single(sim.RecentAbilityFx);
        Assert.Equal(AbilityFxKind.Berserk, berserkFx.Kind);
        Assert.Equal(hunter.InstanceId, berserkFx.SourceInstanceId);
        Assert.Equal(hunter.InstanceId, berserkFx.TargetInstanceId);
        Assert.True(sim.IsBerserkActive(hunter));
        Assert.Equal(2.0, CallResult<double>(sim, "BerserkHaste", hunter), 6);
        Assert.Equal(baseStep * 1.25, CallResult<double>(sim, "UnitStepPerTick", hunter), 6);
        Assert.Equal(baseCooldown / 3.0, CallResult<double>(sim, "WeaponCooldownTicks", hunter, 1.5), 6);

        var hpBefore = hunter.Hp;
        ApplyDamage(sim, hunter, 100.0, FactionId.Enemy, killer: null);
        Assert.Equal(hpBefore - 110.0, hunter.Hp, 6);

        // A kill by a dead or friendly unit never refreshes the buff.
        var expired = BuildBerserkExpiryCheck();

        // The buff lasts 150 ticks: active at Tick 149 (Tick < expiry), gone at 150.
        SetTick(sim, 149);
        Assert.Equal(2.0, CallResult<double>(sim, "BerserkHaste", hunter), 6);
        SetTick(sim, 150);
        Assert.False(sim.IsBerserkActive(hunter));
        Assert.Equal(0, CallResult<double>(sim, "BerserkHaste", hunter), 6);
        Assert.Equal(baseStep, CallResult<double>(sim, "UnitStepPerTick", hunter), 6);
        Assert.Equal(baseCooldown, CallResult<double>(sim, "WeaponCooldownTicks", hunter, 1.5), 6);
        Assert.True(expired);
    }

    private static bool BuildBerserkExpiryCheck()
    {
        var sim = NewSim();
        var hunter = AddUnit(sim, Rich, "n00V", FactionId.Player, 700, instanceId: 9001);
        var ally = AddUnit(sim, Rich, "o002", FactionId.Player, 720, instanceId: 9002);
        var deadKiller = AddUnit(sim, Rich, "n00V", FactionId.Player, 740, instanceId: 9003);
        deadKiller.IsAlive = false;
        var enemy = AddUnit(sim, Rich, "o002", FactionId.Enemy, 800, instanceId: 9004);
        CallVoid(sim, "OnUnitKilled", ally, enemy);
        CallVoid(sim, "OnUnitKilled", deadKiller, enemy);
        Assert.Equal(0, hunter.BerserkExpiresAtTick);
        Assert.Equal(0, ally.BerserkExpiresAtTick);
        Assert.Equal(0, deadKiller.BerserkExpiresAtTick);
        return true;
    }

    [Fact]
    public void Grounding_A0F8_RootsAirTargetAndLetsMeleeAttackIt()
    {
        var sim = NewSim();
        var lord = AddUnit(sim, Rich, "n01O", FactionId.Player, 500, instanceId: 9001);
        var flyer = AddUnit(sim, Rich, "o009", FactionId.Enemy, 1000, instanceId: 9002);
        var melee = AddUnit(sim, Rich, "o002", FactionId.Player, 950, instanceId: 9003);
        var rule = Production.GetUnit("n01O").Abilities.Grounding!;

        Assert.Equal("air", flyer.EffectiveTargetType);
        Assert.Null(FindTarget(sim, melee));

        CallVoid(sim, "TryGroundingCast", lord, rule);
        Assert.Equal(150, lord.AbilityCooldownTicksRemaining);
        Assert.Equal(300, flyer.RootTicksRemaining);
        Assert.Equal(300, flyer.GroundedTicksRemaining);
        Assert.Equal("ground", flyer.EffectiveTargetType);
        Assert.Same(flyer, FindTarget(sim, melee));
        var groundingFx = Assert.Single(sim.RecentAbilityFx);
        Assert.Equal(AbilityFxKind.Grounding, groundingFx.Kind);
        Assert.Equal(lord.InstanceId, groundingFx.SourceInstanceId);
        Assert.Equal(flyer.InstanceId, groundingFx.TargetInstanceId);
        Assert.True(sim.IsGrounded(flyer));

        // Nothing changes when no airborne enemy is in range.
        flyer.RootTicksRemaining = 0;
        flyer.GroundedTicksRemaining = 0;
        flyer.X = 1400; // 900 away > 800 range, still same lane
        lord.AbilityCooldownTicksRemaining = 0;
        CallVoid(sim, "TryGroundingCast", lord, rule);
        Assert.Equal(0, lord.AbilityCooldownTicksRemaining);
        Assert.Equal(0, flyer.GroundedTicksRemaining);
        Assert.Single(sim.RecentAbilityFx);

        // Expiry: after the full duration the unit reads as air again.
        var expirySim = NewSim();
        var expirer = AddUnit(expirySim, Rich, "o009", FactionId.Player, 1000, instanceId: 9001);
        var source = AddUnit(expirySim, Rich, "n01O", FactionId.Player, 500, instanceId: 9002);
        CallVoid(expirySim, "ApplyGrounded", source, expirer, "A0F8", null, 12.0, 12.0);
        Assert.Equal(300, expirer.GroundedTicksRemaining);
        Assert.Single(expirySim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.Grounding);
        Assert.True(expirySim.IsGrounded(expirer));
        SimHarness.StepTicks(expirySim, 300);
        Assert.Equal(0, expirer.GroundedTicksRemaining);
        Assert.Equal("air", expirer.EffectiveTargetType);
        Assert.False(expirySim.IsGrounded(expirer));
    }

    [Fact]
    public void ScriptedCast_A06I_EnsnareGroundsAirTarget()
    {
        var sim = NewSim();
        var hunter = AddUnit(sim, Rich, "n00V", FactionId.Player, 500, instanceId: 9001);
        var flyer = AddUnit(sim, Rich, "o009", FactionId.Enemy, 900, instanceId: 9002);
        var groundEnemy = AddUnit(sim, Rich, "o002", FactionId.Enemy, 900, instanceId: 9003);
        var rule = Production.GetUnit("n00V").ProductionAbilities.ScriptedCast!;

        CallVoid(sim, "TryScriptedCast", hunter, rule);
        Assert.Equal(0, hunter.Mana, 6);
        Assert.Equal(150, hunter.AbilityCooldownTicksRemaining);
        Assert.Equal(300, flyer.RootTicksRemaining);
        Assert.Equal(300, flyer.GroundedTicksRemaining);
        Assert.Equal("ground", flyer.EffectiveTargetType);
        Assert.Equal(0, groundEnemy.RootTicksRemaining);
        Assert.Empty(sim.GetStatuses(flyer.InstanceId));
        var ensnareFx = Assert.Single(sim.RecentAbilityFx);
        Assert.Equal(AbilityFxKind.Grounding, ensnareFx.Kind);
        Assert.Equal(hunter.InstanceId, ensnareFx.SourceInstanceId);
        Assert.Equal(flyer.InstanceId, ensnareFx.TargetInstanceId);

        // Hero duration 3s -> 75 ticks (rounded).
        var heroFlyer = AddUnit(
            sim,
            Rich,
            "o009",
            FactionId.Enemy,
            950,
            instanceId: 9004,
            definition: Production.GetUnit("o009") with { IsHero = true });
        CallVoid(sim, "ApplyGrounded", hunter, heroFlyer, "A06H", "Bena,Beng", 12.0, 3.0);
        Assert.Equal(75, heroFlyer.RootTicksRemaining);
        Assert.Equal(75, heroFlyer.GroundedTicksRemaining);
        Assert.Equal(2, sim.RecentAbilityFx.Count(fx => fx.Kind == AbilityFxKind.Grounding));
    }

    [Fact]
    public void Detection_Adts_RevealsStealthedEnemyWithinRadius()
    {
        var sim = NewSim();
        var guldan = AddUnit(sim, Rich, "h06U", FactionId.Player, 500, instanceId: 9001);
        var melee = AddUnit(sim, Rich, "o002", FactionId.Player, 890, instanceId: 9002);
        var stealth = AddUnit(sim, Rich, "o002", FactionId.Enemy, 900, instanceId: 9003);
        stealth.IsStealthed = true;
        stealth.StealthExpiresAtTick = 100000;

        Assert.True(CallResult<bool>(sim, "IsHiddenFrom", melee, stealth));
        Assert.Null(FindTarget(sim, melee));

        // Gul'dan detects (within 700) and can target; melee still cannot.
        Assert.False(CallResult<bool>(sim, "IsHiddenFrom", guldan, stealth));
        Assert.Same(stealth, FindTarget(sim, guldan));
        Assert.Null(FindTarget(sim, melee));

        // Beyond the 700 detection radius the stealth holds again.
        stealth.X = 1300;
        Assert.True(CallResult<bool>(sim, "IsHiddenFrom", guldan, stealth));
        Assert.Null(FindTarget(sim, guldan));

        // A non-stealthed unit is never hidden.
        stealth.IsStealthed = false;
        Assert.False(CallResult<bool>(sim, "IsHiddenFrom", melee, stealth));
    }

    [Fact]
    public void VoodooHex_AppliesAreaSlowArmorShredAndBurnToOrganicEnemiesOnly()
    {
        var sim = NewSim();
        var guldan = AddUnit(sim, Rich, "h06U", FactionId.Player, 500, instanceId: 9001);
        var primary = AddUnit(sim, Rich, "o002", FactionId.Enemy, 800, instanceId: 9002);
        var nearby = AddUnit(sim, Rich, "o007", FactionId.Enemy, 1000, instanceId: 9003);
        var far = AddUnit(sim, Rich, "o007", FactionId.Enemy, 1300, instanceId: 9004);
        var mech = AddUnit(sim, Rich, "o001", FactionId.Enemy, 810, instanceId: 9005);
        var spell = Assert.Single(Production.GetUnit("h06U").Abilities.OnAttackSpells, s => s.TriggeredCode == "ANab");

        CallVoid(sim, "ApplyOnAttackSpells", guldan, primary);

        Assert.Equal(375, guldan.VoodooReadyAtTick);
        Assert.Equal(0, guldan.AbilityCooldownTicksRemaining);
        Assert.Equal(125, primary.SlowTicksRemaining);
        Assert.Equal(0.85, primary.SlowMoveSpeedFactor, 6);
        Assert.Equal(0.85, primary.SlowAttackSpeedFactor, 6);
        Assert.Equal(2, primary.VoodooArmorShredAmount, 6);
        Assert.Equal(125, primary.VoodooArmorShredTicksRemaining);
        Assert.Equal(125, nearby.SlowTicksRemaining);
        Assert.Equal(2, nearby.VoodooArmorShredAmount, 6);
        Assert.Equal(0, far.SlowTicksRemaining);
        Assert.Equal(0, far.VoodooArmorShredTicksRemaining);
        Assert.Equal(0, mech.SlowTicksRemaining);
        Assert.Equal(0, mech.VoodooArmorShredTicksRemaining);
        Assert.Equal(0, mech.VoodooArmorShredAmount, 6);
        Assert.Empty(sim.GetStatuses(mech.InstanceId));
        Assert.Empty(sim.GetStatuses(far.InstanceId));
        var burn = Assert.Single(sim.GetStatuses(primary.InstanceId));
        Assert.Equal("voodoo:A0EX", burn.StatusId);
        Assert.Equal("A0EX", burn.AbilityId);
        Assert.Equal(40, burn.DamagePerTick, 6);
        Assert.Equal(125, burn.TotalTicks);
        Assert.Equal(40, Assert.Single(sim.GetStatuses(nearby.InstanceId)).DamagePerTick, 6);
        var voodooFx = Assert.Single(sim.RecentAbilityFx);
        Assert.Equal(AbilityFxKind.VoodooHex, voodooFx.Kind);
        Assert.Equal(primary.InstanceId, voodooFx.TargetInstanceId);
        Assert.Equal(400, voodooFx.Radius, 6);
        Assert.True(sim.IsVoodooHexed(primary.InstanceId));
        Assert.True(sim.IsVoodooHexed(nearby.InstanceId));
        Assert.False(sim.IsVoodooHexed(far.InstanceId));
        Assert.False(sim.IsVoodooHexed(mech.InstanceId));

        // Independent 15s voodoo cooldown: a second attack inside 15s does nothing.
        primary.SlowTicksRemaining = 0;
        primary.SlowMoveSpeedFactor = 1.0;
        primary.SlowAttackSpeedFactor = 1.0;
        primary.VoodooArmorShredTicksRemaining = 0;
        primary.VoodooArmorShredAmount = 0;
        CallVoid(sim, "ApplyOnAttackSpells", guldan, primary);
        Assert.Equal(0, primary.SlowTicksRemaining);
        Assert.Equal(0, primary.VoodooArmorShredTicksRemaining);
        Assert.Equal(375, guldan.VoodooReadyAtTick);
        Assert.Single(sim.RecentAbilityFx);

        // Hero target uses the 2s hero duration (50 ticks).
        var heroSim = NewSim();
        var heroGuldan = AddUnit(heroSim, Rich, "h06U", FactionId.Player, 500, instanceId: 9001);
        var heroVictim = AddUnit(
            heroSim,
            Rich,
            "o002",
            FactionId.Enemy,
            800,
            instanceId: 9002,
            definition: Production.GetUnit("o002") with { IsHero = true });
        CallVoid(heroSim, "ApplyVoodooHex", heroGuldan, heroVictim, spell);
        Assert.Equal(50, heroVictim.SlowTicksRemaining);
        Assert.Equal(50, heroVictim.VoodooArmorShredTicksRemaining);
        Assert.Equal(50, Assert.Single(heroSim.GetStatuses(heroVictim.InstanceId)).TotalTicks);
        Assert.Single(heroSim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.VoodooHex);
    }

    [Fact]
    public void WardCast_A095_CreatesTwoWardsAndAppliesHealHexAndSlow()
    {
        var sim = NewSim(seed: 77);
        var guldan = AddUnit(sim, Rich, "h06U", FactionId.Player, 700, instanceId: 9001, mana: 100);
        var nearEnemy = AddUnit(sim, Rich, "o002", FactionId.Enemy, 1000, instanceId: 9002);
        var farEnemy = AddUnit(sim, Rich, "o002", FactionId.Enemy, 2000, instanceId: 9003);
        var ally = AddUnit(sim, Rich, "o002", FactionId.Player, 750, instanceId: 9004);
        var mech = AddUnit(sim, Rich, "o001", FactionId.Player, 760, instanceId: 9005);
        var rule = Production.GetUnit("h06U").ProductionAbilities.WardCast!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);

        CallVoid(sim, "UpdateProductionAbilities");
        Assert.Equal(50, guldan.Mana, 6);
        Assert.Equal(375, guldan.AbilityCooldownTicksRemaining);
        var wards = GetWards(sim);
        Assert.Equal(2, wards.Count);
        var healWard = Assert.Single(wards, w => !WardProperty<bool>(w, "IsHex"));
        var hexWard = Assert.Single(wards, w => WardProperty<bool>(w, "IsHex"));

        var healX = WardProperty<double>(healWard, "X");
        var healY = WardProperty<double>(healWard, "Y");
        var hexX = WardProperty<double>(hexWard, "X");
        var hexY = WardProperty<double>(hexWard, "Y");
        Assert.Equal(100, Math.Sqrt((healX - 700) * (healX - 700) + (healY - laneY) * (healY - laneY)), 3);
        Assert.Equal(200, Math.Sqrt((hexX - 700) * (hexX - 700) + (hexY - laneY) * (hexY - laneY)), 3);
        Assert.Equal(250, WardProperty<long>(healWard, "ExpiresAtTick"));
        Assert.Equal(200, WardProperty<long>(hexWard, "ExpiresAtTick"));
        Assert.Equal(700, WardProperty<double>(healWard, "HealRadius"), 6);
        Assert.Equal(2, WardProperty<double>(healWard, "HealPercentPerSecond"), 6);
        Assert.Equal(650, WardProperty<double>(hexWard, "DamageRadius"), 6);
        Assert.Equal(700, WardProperty<double>(hexWard, "SlowRadius"), 6);
        Assert.Equal(0.75, WardProperty<double>(hexWard, "SlowFactor"), 6);
        Assert.Equal(25, WardProperty<double>(hexWard, "DamagePerSecond"), 6);
        Assert.Equal(25, WardProperty<long>(hexWard, "NextDamageTick"));
        var wardFx = sim.RecentAbilityFx;
        Assert.Equal(2, wardFx.Count);
        var healFx = Assert.Single(wardFx, fx => fx.Kind == AbilityFxKind.HealWard);
        var hexFx = Assert.Single(wardFx, fx => fx.Kind == AbilityFxKind.HexWard);
        Assert.Equal(healX, healFx.ToX, 6);
        Assert.Equal(healY, healFx.ToY, 6);
        Assert.Equal(700, healFx.Radius, 6);
        Assert.Equal(hexX, hexFx.ToX, 6);
        Assert.Equal(hexY, hexFx.ToY, 6);
        Assert.Equal(700, hexFx.Radius, 6);
        var wardSnapshots = sim.ActiveOrcWards;
        Assert.Equal(2, wardSnapshots.Count);
        var healSnapshot = Assert.Single(wardSnapshots, ward => !ward.IsHex);
        var hexSnapshot = Assert.Single(wardSnapshots, ward => ward.IsHex);
        Assert.Equal(healX, healSnapshot.X, 6);
        Assert.Equal(700, healSnapshot.Radius, 6);
        Assert.Equal(250, healSnapshot.ExpiresAtTick);
        Assert.Equal(0, healSnapshot.CreatedAtTick);
        Assert.Equal(hexY, hexSnapshot.Y, 6);
        Assert.Equal(650, hexSnapshot.Radius, 6);
        Assert.Equal(700, hexSnapshot.OuterRadius, 6);

        // No enemy in range: the cast does not happen and costs nothing.
        var quiet = NewSim(seed: 77);
        var lonely = AddUnit(quiet, Rich, "h06U", FactionId.Player, 700, instanceId: 9001, mana: 100);
        CallVoid(quiet, "UpdateProductionAbilities");
        Assert.Equal(100, lonely.Mana, 6);
        Assert.Equal(0, lonely.AbilityCooldownTicksRemaining);
        Assert.Empty(GetWards(quiet));
        Assert.Empty(quiet.RecentAbilityFx);
        Assert.Empty(quiet.ActiveOrcWards);

        // Same seed reproduces the exact same random angles.
        var replay = NewSim(seed: 77);
        var replayGuldan = AddUnit(replay, Rich, "h06U", FactionId.Player, 700, instanceId: 9001, mana: 100);
        AddUnit(replay, Rich, "o002", FactionId.Enemy, 1000, instanceId: 9002);
        CallVoid(replay, "UpdateProductionAbilities");
        var replayWards = GetWards(replay);
        Assert.Equal(2, replayWards.Count);
        var rHeal = Assert.Single(replayWards, w => !WardProperty<bool>(w, "IsHex"));
        var rHex = Assert.Single(replayWards, w => WardProperty<bool>(w, "IsHex"));
        Assert.Equal(healX, WardProperty<double>(rHeal, "X"), 9);
        Assert.Equal(healY, WardProperty<double>(rHeal, "Y"), 9);
        Assert.Equal(hexX, WardProperty<double>(rHex, "X"), 9);
        Assert.Equal(hexY, WardProperty<double>(rHex, "Y"), 9);

        // Tick 1..25: one heal tick per tick, one hex damage pulse at Tick 25.
        ally.Hp = 50;
        mech.Hp = 50;
        var enemyHp = nearEnemy.Hp;
        var farHp = farEnemy.Hp;
        for (var tick = 1; tick <= 25; tick++)
        {
            SetTick(sim, tick);
            CallVoid(sim, "UpdateOrcWards");
        }

        var spellMultiplier = Production.GetDamageMultiplier(AttackType.Spells, nearEnemy.Definition.ArmorType);
        Assert.Equal(50 + ally.MaxHp * 0.02, ally.Hp, 6);
        Assert.Equal(50, mech.Hp, 6);
        Assert.Equal(enemyHp - 25 * spellMultiplier, nearEnemy.Hp, 6);
        Assert.Equal(farHp, farEnemy.Hp, 6);

        // S00A hex slow aura: 25% move/attack slow on enemies inside 700 only.
        Assert.Equal(0.75, sim.GetProductionMoveSpeedFactor(nearEnemy.InstanceId), 6);
        Assert.Equal(0.75, CallResult<double>(sim, "MechanicalAttackSlowFactor", nearEnemy), 6);
        Assert.Equal(1.0, sim.GetProductionMoveSpeedFactor(farEnemy.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionMoveSpeedFactor(ally.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionMoveSpeedFactor(mech.InstanceId), 6);

        // Hex ward expires at Tick 200 (removed at 201); heal ward at 250 (251).
        SetTick(sim, 201);
        CallVoid(sim, "UpdateOrcWards");
        Assert.Single(GetWards(sim));
        Assert.Single(sim.ActiveOrcWards);
        Assert.Equal(1.0, sim.GetProductionMoveSpeedFactor(nearEnemy.InstanceId), 6);
        SetTick(sim, 251);
        CallVoid(sim, "UpdateOrcWards");
        Assert.Empty(GetWards(sim));
        Assert.Empty(sim.ActiveOrcWards);
    }

    [Fact]
    public void InnerFire_A02M_BlessesLowestHealthAllyWithoutStacking()
    {
        var sim = NewSim();
        var shaman = AddUnit(sim, Rich, "o003", FactionId.Player, 700, instanceId: 9001, mana: 100);
        var hurt = AddUnit(sim, Rich, "o002", FactionId.Player, 800, instanceId: 9002);
        hurt.Hp = 100;
        var healthy = AddUnit(sim, Rich, "o002", FactionId.Player, 810, instanceId: 9003);
        var far = AddUnit(sim, Rich, "o002", FactionId.Player, 1400, instanceId: 9004);
        far.Hp = 50;
        var rule = Production.GetUnit("o003").ProductionAbilities.InnerFire!;

        CallVoid(sim, "TryInnerFireBlessing", shaman, rule);
        Assert.Equal(65, shaman.Mana, 6);
        Assert.Equal(150, shaman.AbilityCooldownTicksRemaining);
        Assert.Equal(4, sim.GetProductionArmorBonus(hurt.InstanceId), 6);
        Assert.Equal(3, sim.GetProductionHpRegenBonus(hurt.InstanceId), 6);
        Assert.Equal(1.33, sim.GetProductionOutgoingDamageMultiplier(hurt.InstanceId), 6);
        Assert.Equal(0, sim.GetProductionHpRegenBonus(healthy.InstanceId), 6);
        Assert.Equal(0, sim.GetProductionHpRegenBonus(far.InstanceId), 6);
        Assert.True(sim.HasInnerFireBlessing(hurt.InstanceId));
        Assert.False(sim.HasInnerFireBlessing(healthy.InstanceId));
        var innerFireFx = Assert.Single(sim.RecentAbilityFx);
        Assert.Equal(AbilityFxKind.InnerFire, innerFireFx.Kind);
        Assert.Equal(shaman.InstanceId, innerFireFx.SourceInstanceId);
        Assert.Equal(hurt.InstanceId, innerFireFx.TargetInstanceId);

        // Already-blessed allies are skipped; the next unblessed target is chosen.
        shaman.AbilityCooldownTicksRemaining = 0;
        shaman.Mana = 100;
        healthy.Hp = 200;
        CallVoid(sim, "TryInnerFireBlessing", shaman, rule);
        Assert.Equal(65, shaman.Mana, 6);
        Assert.Equal(3, sim.GetProductionHpRegenBonus(healthy.InstanceId), 6);
        Assert.Equal(4, sim.GetProductionArmorBonus(hurt.InstanceId), 6);
        Assert.Equal(1.33, sim.GetProductionOutgoingDamageMultiplier(hurt.InstanceId), 6);
        Assert.Equal(2, sim.RecentAbilityFx.Count(fx => fx.Kind == AbilityFxKind.InnerFire));
        Assert.Equal(healthy.InstanceId, sim.RecentAbilityFx[^1].TargetInstanceId);

        // The caster itself is a legal target (self in the canonical target list).
        shaman.AbilityCooldownTicksRemaining = 0;
        shaman.Mana = 100;
        CallVoid(sim, "TryInnerFireBlessing", shaman, rule);
        Assert.Equal(65, shaman.Mana, 6);
        Assert.Equal(1.33, sim.GetProductionOutgoingDamageMultiplier(shaman.InstanceId), 6);
        Assert.Equal(3, sim.RecentAbilityFx.Count(fx => fx.Kind == AbilityFxKind.InnerFire));

        // Every in-range ally already has the buff: no mana or cooldown spent.
        shaman.AbilityCooldownTicksRemaining = 0;
        shaman.Mana = 100;
        CallVoid(sim, "TryInnerFireBlessing", shaman, rule);
        Assert.Equal(100, shaman.Mana, 6);
        Assert.Equal(0, shaman.AbilityCooldownTicksRemaining);
        Assert.Equal(3, sim.RecentAbilityFx.Count(fx => fx.Kind == AbilityFxKind.InnerFire));

        // Not enough mana: nothing happens.
        var brokenSim = NewSim();
        var poorShaman = AddUnit(brokenSim, Rich, "o003", FactionId.Player, 700, instanceId: 9001, mana: 34);
        AddUnit(brokenSim, Rich, "o002", FactionId.Player, 760, instanceId: 9002);
        CallVoid(brokenSim, "TryInnerFireBlessing", poorShaman, rule);
        Assert.Equal(34, poorShaman.Mana, 6);
        Assert.Equal(0, poorShaman.AbilityCooldownTicksRemaining);
        Assert.Empty(brokenSim.RecentAbilityFx);
    }

    [Fact]
    public void HealingAura_A0BO_RestoresEightHpPerSecond()
    {
        var lord = Production.GetUnit("n01O");
        Assert.Equal(8, lord.Abilities.HealingAura!.HpPerSecond, 6);
        var sim = NewSim();
        var unit = AddUnit(sim, Rich, "n01O", FactionId.Player, 700, instanceId: 9001);
        unit.Hp = 100;
        SimHarness.StepTicks(sim, 25);
        var expected = 100 + (unit.Definition.HpRegen + 8) * 1.0;
        Assert.Equal(expected, unit.Hp, 6);
    }

    [Fact]
    public void MeleeOnlyAura_A035_BoostsMeleeAlliesButNotRangedOrSelf()
    {
        var sim = NewSim();
        var kodo = AddUnit(sim, Rich, "o008", FactionId.Player, 500, instanceId: 9001);
        var warrior = AddUnit(sim, Rich, "o002", FactionId.Player, 600, instanceId: 9002);
        var kodoBase = AddUnit(sim, Rich, "o007", FactionId.Player, 650, instanceId: 9003);
        var falcon = AddUnit(sim, Rich, "o009", FactionId.Player, 700, instanceId: 9004);

        SimHarness.StepTicks(sim, 1);
        Assert.Equal(1.2, sim.GetProductionOutgoingDamageMultiplier(warrior.InstanceId), 6);
        Assert.Equal(1.2, sim.GetProductionOutgoingDamageMultiplier(kodoBase.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(kodo.InstanceId), 6);
        Assert.Equal(1.0, sim.GetProductionOutgoingDamageMultiplier(falcon.InstanceId), 6);
    }

    [Fact]
    public void OrcAiMatch_SpawningAndProductionCycleRunDeterministically()
    {
        var first = RunOrcMirror(20261219UL);
        var second = RunOrcMirror(20261219UL);
        // The AI drives the enemy side; the player side stays idle.
        Assert.Equal(0, first.Player.UnitsSpawned);
        Assert.All(first.Player.Slots, slot => Assert.Null(slot));
        Assert.True(first.Enemy.UnitsSpawned > 0);
        Assert.Equal(first.Player.UnitsSpawned, second.Player.UnitsSpawned);
        Assert.Equal(first.Enemy.UnitsSpawned, second.Enemy.UnitsSpawned);
        Assert.Equal(first.Player.Gold, second.Player.Gold);
        Assert.Equal(first.Enemy.Gold, second.Enemy.Gold);
        var builtIds = first.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.NotEmpty(builtIds);
        Assert.All(builtIds, id => Assert.Contains(id, OrcBuildings));
    }

    [Theory]
    [InlineData("獸人")]
    [InlineData("人類")]
    [InlineData("夜精靈")]
    [InlineData("機械")]
    public void TechModeAi_BuildsTwoProducersThenResearchesAndDiversifies(string race)
    {
        var production = Production;
        var slice = production.GetRaceSlice(race);
        var data = production.WithSlice(slice with
        {
            Castle = slice.Castle with { MaxHp = 1_000_000_000 },
        });
        var sim = new BattleSimulation(
            data,
            seed: 7,
            enableAi: true,
            enableTechMode: true,
            playerRace: race,
            enemyRace: race);
        var techAt = new long[4];
        var lastTech = 0;
        long? firstTwoProducersTick = null;
        var builtAt = new Dictionary<int, int>();
        var checkpoints = new[] { 120, 240, 480 };
        for (var tick = 0; tick < 25 * 900 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
            var producers = sim.Enemy.Slots
                .Where(slot => slot?.Definition.SpawnUnitId is not null)
                .Select(slot => slot!.Definition.SpawnUnitId!)
                .Distinct(StringComparer.Ordinal)
                .Count();
            if (firstTwoProducersTick is null && producers >= 2)
            {
                firstTwoProducersTick = sim.Tick;
            }

            foreach (var checkpoint in checkpoints)
            {
                if (!builtAt.ContainsKey(checkpoint) && sim.Tick >= 25 * checkpoint)
                {
                    builtAt[checkpoint] = sim.Enemy.Slots.Count(slot => slot is { IsUnderConstruction: false });
                }
            }

            while (lastTech < sim.Enemy.TechLevel && lastTech < 3)
            {
                lastTech++;
                techAt[lastTech] = sim.Tick;
            }
        }

        var state = $"race={race} tick={sim.Tick} techAt={string.Join(",", techAt)} " +
                    $"twoProducersTick={firstTwoProducersTick} built=" +
                    string.Join(",", builtAt.Select(pair => $"{pair.Key}:{pair.Value}")) +
                    $" outcome={sim.Outcome} slots=" +
                    string.Join(",", sim.Enemy.Slots.Select(s => s?.Definition.Id ?? "-"));
        Assert.True(firstTwoProducersTick is not null and <= 25 * 30, state);
        // Tech mode banks toward the age-2 research and upgrades an owned
        // producer to the current age before opening more roots, so early
        // construction is slower than the no-tech opening but must keep moving.
        Assert.True(builtAt.GetValueOrDefault(120) >= 2, state);
        Assert.True(builtAt.GetValueOrDefault(240) >= 3, state);
        Assert.True(builtAt.GetValueOrDefault(480) >= 4, state);
        // Research is opportunistic (preferred only when affordable), so the
        // deadlines are looser than a hoarding planner's but still finish all tiers.
        Assert.True(techAt[1] > 0 && techAt[1] <= 25 * 330, state);
        Assert.True(techAt[2] > 0 && techAt[2] <= 25 * 600, state);
        Assert.True(techAt[3] > 0 && techAt[3] <= 25 * 800, state);
        var distinctSpawns = sim.Enemy.Slots
            .Where(slot => slot?.Definition.SpawnUnitId is not null)
            .Select(slot => slot!.Definition.SpawnUnitId!)
            .Distinct(StringComparer.Ordinal)
            .Count();
        // Orc's tech roster consolidates on four unit lines (h031/h02J/h05E/h092).
        Assert.True(distinctSpawns >= 4, state);
    }

    private static BattleSimulation RunOrcMirror(ulong seed)
    {
        var sim = NewSim(seed: seed, enableAi: true);
        var guard = 0;
        while (sim.Tick < 900 && sim.Outcome == BattleOutcome.Ongoing && guard++ < 900)
        {
            sim.Step();
        }

        return sim;
    }
}
