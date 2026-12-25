using System.Collections;
using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Core.Rules;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Fallen tenth-race coverage: 16-building slice topology and FallenRules
/// contract, hand-registered n01C tentacle and crit passive, A0AE MagicBurst
/// truncation, cripple strikes (Acri), incinerate stacks/expiry/death rings,
/// orb of annihilation splashes and mana gating, spell steal approximation,
/// haste aura, A05G enemy armor aura, 4-spoke impale, well of pain, forgotten
/// one tentacle prison (initial CD, ring, timed life, cap), eye of corruption
/// (initial CD, 20s non-stacking windows, A070/protection skip) and AI smoke.
/// </summary>
public class FallenTests
{
    private static readonly GameData Production =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] FallenBuildings =
    {
        "h04V", "h04W", "h09Y",
        "h04Q", "h04P", "h01W",
        "h04O", "h04M",
        "h04L", "h04N",
        "h04S", "h04U",
        "n01J",
        "h04K", "h04R", "h04T",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var data = Production;
        foreach (var race in new[] { "墮落", "人類", "納迦" })
        {
            var slice = data.GetRaceSlice(race);
            data = data.WithSlice(slice with
            {
                StartingGold = 50000,
                StartingLumber = 50000,
                Castle = slice.Castle with { MaxHp = 1000000 },
            });
        }

        return data;
    }

    private static BattleSimulation NewSim(
        string playerRace = "墮落",
        string enemyRace = "人類",
        ulong seed = 17,
        bool enableAi = false) =>
        new(Rich, seed, enableAi, enableTechMode: false, enableNuclearMode: false,
            playerRace: playerRace, enemyRace: enemyRace);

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

    private static double LaneY => BattleGeometry.LaneCenterY(BattleLane.Single);

    private static UnitState AddUnit(
        BattleSimulation sim,
        string unitId,
        FactionId owner,
        double x,
        long instanceId,
        double? mana = null,
        double? y = null) =>
        AddUnit(sim, Production.GetUnit(unitId), owner, x, instanceId, mana, y);

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        long instanceId,
        double? mana = null,
        double? y = null)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition,
            BattleLane.Single,
            x,
            y ?? LaneY)
        {
            SpawnProtectionTicksRemaining = 0,
            Mana = mana ?? definition.ManaStart,
        };
        MutableUnits(sim).Add(unit);
        return unit;
    }

    private static BuildingState AddBuilding(
        BattleSimulation sim,
        FactionId owner,
        string buildingId,
        int slotIndex = 0,
        double? centerX = null)
    {
        var building = new BuildingState(
            owner,
            slotIndex,
            Production.GetBuilding(buildingId),
            centerX ?? 800.0,
            LaneY)
        {
            IsUnderConstruction = false,
            AttackCooldownTicksRemaining = 0,
        };
        sim.GetFaction(owner).SlotsMutable[slotIndex] = building;
        return building;
    }

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static void AdvanceTick(BattleSimulation sim, long ticks) =>
        typeof(BattleSimulation)
            .GetField("<Tick>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(sim, sim.Tick + ticks);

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

    private static long ToTicksConst(double seconds) =>
        Math.Max(1L, (long)Math.Round(seconds * 25.0, MidpointRounding.AwayFromZero));

    [Fact]
    public void SliceContract_BuildingTopologyChainsAndIndependentRoots()
    {
        Assert.True(Production.TryGetRaceSlice("墮落", out var slice));
        Assert.Equal("墮落", slice.PlayerRace);
        Assert.Equal(16, slice.Buildings.Count);
        Assert.Equal(FallenBuildings.OrderBy(id => id, StringComparer.Ordinal),
            slice.Buildings.OrderBy(id => id, StringComparer.Ordinal));

        Assert.Null(Production.GetBuilding("h04V").PreviousBuildingId);
        Assert.Equal("h04V", Production.GetBuilding("h04W").PreviousBuildingId);
        Assert.Equal("h04W", Production.GetBuilding("h09Y").PreviousBuildingId);

        Assert.Null(Production.GetBuilding("h04Q").PreviousBuildingId);
        Assert.Equal("h04Q", Production.GetBuilding("h04P").PreviousBuildingId);
        Assert.Equal("h04P", Production.GetBuilding("h01W").PreviousBuildingId);

        Assert.Null(Production.GetBuilding("h04S").PreviousBuildingId);
        Assert.Null(Production.GetBuilding("n01J").PreviousBuildingId);
        Assert.Equal("n02C", Production.GetBuilding("n01J").SpawnUnitId);
        Assert.Equal("rC", Production.GetBuilding("h04K").Kind);
        Assert.Equal("rC", Production.GetBuilding("h04R").Kind);
        Assert.Equal("rC", Production.GetBuilding("h04T").Kind);

        foreach (var id in FallenBuildings)
        {
            Assert.Equal("墮落", Production.GetBuilding(id).Race);
        }

        Assert.Equal(16, slice.ProductionRules!.MaxAliveUnits);
        Assert.Equal(0.6, slice.ProductionRules.UnitWeaponDamageMultiplier, 6);
    }

    [Fact]
    public void SliceContract_FallenRulesMatchAllTenAuditedBlocks()
    {
        var rules = Production.GetRaceSlice("墮落").ProductionRules!.FallenRules!;
        Assert.Null(Production.GetRaceSlice("人類").ProductionRules!.FallenRules);

        Assert.Equal(3, rules.CrippleStrikes.Count);
        var cripple1 = rules.CrippleStrikes.Single(r => r.UnitId == "n01I");
        Assert.Equal("A04P", cripple1.AbilityId);
        Assert.Equal("A04Q", cripple1.TriggeredAbilityId);
        Assert.Equal(0.27, cripple1.DamageReduction, 6);
        Assert.Equal(5.0, cripple1.DurationSeconds, 6);
        Assert.Equal(2.0, cripple1.HeroDurationSeconds, 6);
        Assert.Equal(100.0, cripple1.ChancePercent, 6);
        Assert.Equal(0.55, rules.CrippleStrikes.Single(r => r.UnitId == "n01H").DamageReduction, 6);
        Assert.Equal(1.0, rules.CrippleStrikes.Single(r => r.UnitId == "n027").DamageReduction, 6);

        var inc = rules.Incinerate!;
        Assert.NotNull(inc);
        Assert.Equal("n02C", inc.UnitId);
        Assert.Equal("ANic", inc.AbilityId);
        Assert.Equal(7.0, inc.StackDamage, 6);
        Assert.Equal(40.0, inc.InnerDamage, 6);
        Assert.Equal(90.0, inc.InnerRadius, 6);
        Assert.Equal(20.0, inc.OuterDamage, 6);
        Assert.Equal(180.0, inc.OuterRadius, 6);
        Assert.Equal(2.0, inc.StackDurationSeconds, 6);
        Assert.Equal(0.2, inc.DataF, 6);
        Assert.Equal("BNic", inc.BuffId);

        Assert.Equal(2, rules.OrbSplashes.Count);
        var orbA = rules.OrbSplashes.Single(r => r.UnitId == "n01D");
        Assert.Equal("A04Z", orbA.AbilityId);
        Assert.Equal(20.0, orbA.BonusDamage, 6);
        Assert.Equal(0.5, orbA.HalfFactor, 6);
        Assert.Equal(0.25, orbA.QuarterFactor, 6);
        var orbB = rules.OrbSplashes.Single(r => r.UnitId == "n01B");
        Assert.Equal("A069", orbB.AbilityId);
        Assert.Equal(25.0, orbB.BonusDamage, 6);
        Assert.Equal(0.66, orbB.HalfFactor, 6);
        Assert.Equal(0.33, orbB.QuarterFactor, 6);
        Assert.All(rules.OrbSplashes, orb =>
        {
            Assert.Equal(75.0, orb.FullRadius, 6);
            Assert.Equal(175.0, orb.HalfRadius, 6);
            Assert.Equal(250.0, orb.OuterRadius, 6);
            Assert.Equal(20.0, orb.ManaCost, 6);
        });

        Assert.Equal(2, rules.SpellSteals.Count);
        var stealA = rules.SpellSteals.Single(r => r.UnitId == "n019");
        Assert.Equal("A0AO", stealA.AbilityId);
        Assert.Equal(4.0, stealA.CooldownSeconds, 6);
        Assert.Equal(600.0, stealA.Range, 6);
        Assert.Equal(600.0, stealA.Radius, 6);
        var stealB = rules.SpellSteals.Single(r => r.UnitId == "n01A");
        Assert.Equal("A0AQ", stealB.AbilityId);
        Assert.Equal(3.0, stealB.CooldownSeconds, 6);
        Assert.Equal(800.0, stealB.Range, 6);
        Assert.All(rules.SpellSteals, steal =>
        {
            Assert.Equal(40.0, steal.ManaCost, 6);
            Assert.Equal(1, steal.MaxEffects);
        });

        var haste = rules.HasteAura!;
        Assert.NotNull(haste);
        Assert.Equal("n01G", haste.UnitId);
        Assert.Equal("A04T", haste.AbilityId);
        Assert.Equal(900.0, haste.Radius, 6);
        Assert.Equal(0.18, haste.AttackSpeedBonus, 6);
        Assert.Equal(0.0, haste.MoveSpeedBonus, 6);

        var armorAura = Assert.Single(rules.EnemyArmorAuras);
        Assert.Equal("n02C", armorAura.UnitId);
        Assert.Equal("A05G", armorAura.AbilityId);
        Assert.Equal(650.0, armorAura.Radius, 6);
        Assert.Equal(4.0, armorAura.ArmorReduction, 6);

        var impale = rules.Impale!;
        Assert.NotNull(impale);
        Assert.Equal("n027", impale.UnitId);
        Assert.Equal("A0AE", impale.AbilityId);
        Assert.Equal("A0AF", impale.TriggeredAbilityId);
        Assert.Equal(12.0, impale.CooldownSeconds, 6);
        Assert.Equal(40.0, impale.ManaCost, 6);
        Assert.Equal(400.0, impale.Range, 6);
        Assert.Equal(250.0, impale.Damage, 6);
        Assert.Equal(4.0, impale.StunSeconds, 6);
        Assert.Equal(1.75, impale.HeroStunSeconds, 6);
        Assert.Equal(800.0, impale.LineTravelLength, 6);
        Assert.Equal(200.0, impale.LineRadius, 6);
        Assert.Equal(100.0, impale.SpokeDistance, 6);
        Assert.Equal(new[] { 10.0, 0.0, -10.0, -20.0 }, impale.AngleOffsetsDegrees);

        var well = rules.WellOfPain;
        Assert.Equal("h04K", well.BuildingId);
        Assert.Equal("A057", well.AbilityId);
        Assert.Equal(4.0, well.CooldownSeconds, 6);
        Assert.Equal(0.0, well.InitialCooldownSeconds, 6);
        Assert.Equal(200.0, well.Damage, 6);
        Assert.True(well.HonorImmunityMarker);

        var forgotten = rules.ForgottenOne;
        Assert.Equal("h04R", forgotten.BuildingId);
        Assert.Equal("A04U", forgotten.AbilityId);
        Assert.Equal(12.0, forgotten.CooldownSeconds, 6);
        Assert.Equal(12.0, forgotten.InitialCooldownSeconds, 6);
        Assert.Equal("n01C", forgotten.TentacleUnitId);
        Assert.Equal(6, forgotten.TentacleCount);
        Assert.Equal(64.0, forgotten.RingRadius, 6);
        Assert.Equal(6.0, forgotten.LifetimeSeconds, 6);
        Assert.True(forgotten.GroundTargetOnly);
        Assert.False(forgotten.HonorImmunityMarkerForCenter);

        var eye = rules.EyeOfCorruption;
        Assert.Equal("h04T", eye.BuildingId);
        Assert.Equal("A04R", eye.AbilityId);
        Assert.Equal("A04S", eye.AuraAbilityId);
        Assert.Equal(50.0, eye.CooldownSeconds, 6);
        Assert.Equal(50.0, eye.InitialCooldownSeconds, 6);
        Assert.Equal(12.0, eye.ArmorReduction, 6);
        Assert.Equal(20.0, eye.DurationSeconds, 6);
        Assert.Equal(99999.0, eye.Radius, 6);
        Assert.True(eye.NonStacking);

        // Custom rules must not be in ability_rules where unsupported cases throw.
        foreach (var forbiddenKey in new[] { "A04P", "A054", "A0AC", "ANic", "A04Z", "A069", "A0AO", "A0AQ", "A04T", "A05G", "A0AE" })
        {
            Assert.False(Production.GetRaceSlice("墮落").AbilityRules.ContainsKey(forbiddenKey));
        }
    }

    [Fact]
    public void TentacleDefinition_MatchesHandRegisteredStatsAndCritPassive()
    {
        var tentacle = Production.GetUnit("n01C");
        Assert.Equal("墮落", tentacle.Race);
        Assert.Equal(225, tentacle.MaxHp);
        Assert.Equal(0.0, tentacle.MoveSpeed, 6);
        Assert.False(tentacle.IsSapper);
        Assert.False(tentacle.IsFlying);
        Assert.Equal("ground", tentacle.TargetType);
        Assert.Equal(120.0, tentacle.PrimaryAttack.Range, 6);

        var crit = Assert.Single(tentacle.Passives, p => p.Code == "AOcr");
        Assert.Equal("A050", crit.AbilityId);
        Assert.Equal(20.0, crit.ChancePercent, 6);
        Assert.Equal(2.0, crit.Multiplier, 6);
        Assert.True(crit.AppliesTo("ground"));
        Assert.True(crit.AppliesTo("air"));
        Assert.Contains(tentacle.Abilities.Passives, p => p.AbilityId == "A050" && p.Code == "AOcr");
    }

    [Fact]
    public void ImpaleAbility_IsNeverTruncatedIntoGenericMagicBurst()
    {
        var annihilator = Production.GetUnit("n027");
        Assert.Null(annihilator.ProductionAbilities.MagicBurst);
        Assert.Contains("A0AE", annihilator.AbilityIds);
        Assert.Contains("A070", annihilator.AbilityIds);
        Assert.Equal(0.3, annihilator.Abilities.SpellResistance!.SpellDamageFactor, 6);
    }

    [Fact]
    public void CrippleStrikes_ReduceOutgoingDamageStrongestWinsAndHookFiresOnAttack()
    {
        var sim = NewSim();
        var n01i = AddUnit(sim, "n01I", FactionId.Player, 500, 1001);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 600, 1002);

        CallVoid(sim, "ApplyFallenOnHit", n01i, target, n01i.Definition.PrimaryAttack, 0.0);
        Assert.True(target.NorthWeakenTicksRemaining > 0);
        Assert.Equal(ToTicksConst(5.0), target.NorthWeakenTicksRemaining);
        Assert.Equal(0.73, target.NorthWeakenDamageFactor, 6);

        // Non-carrier applies nothing.
        var bystander = AddUnit(sim, TestUnit(), FactionId.Enemy, 650, 1003);
        var nonCarrier = AddUnit(sim, TestUnit(), FactionId.Player, 500, 1004);
        CallVoid(sim, "ApplyFallenOnHit", nonCarrier, bystander, nonCarrier.Definition.PrimaryAttack, 0.0);
        Assert.Equal(0, bystander.NorthWeakenTicksRemaining);
        Assert.Equal(1.0, bystander.NorthWeakenDamageFactor, 6);

        // Stronger n01H overwrites factor without additive/multiplicative stacking.
        var n01h = AddUnit(sim, "n01H", FactionId.Player, 520, 1005);
        CallVoid(sim, "ApplyFallenOnHit", n01h, target, n01h.Definition.PrimaryAttack, 0.0);
        Assert.Equal(0.45, target.NorthWeakenDamageFactor, 6);
        Assert.Equal(ToTicksConst(10.0), target.NorthWeakenTicksRemaining);

        // Reapplying the weaker -27% keeps the stronger -55% and longer duration.
        CallVoid(sim, "ApplyFallenOnHit", n01i, target, n01i.Definition.PrimaryAttack, 0.0);
        Assert.Equal(0.45, target.NorthWeakenDamageFactor, 6);
        Assert.Equal(ToTicksConst(10.0), target.NorthWeakenTicksRemaining);

        // n027 DataC=1.0 clamps to the shared PC 5% outgoing floor, hero uses HeroDur.
        var n027 = AddUnit(sim, "n027", FactionId.Player, 540, 1006, mana: 100);
        var heroTarget = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 610, 1007);
        CallVoid(sim, "ApplyFallenOnHit", n027, heroTarget, n027.Definition.PrimaryAttack, 0.0);
        Assert.Equal(0.05, heroTarget.NorthWeakenDamageFactor, 6);
        Assert.Equal(ToTicksConst(5.0), heroTarget.NorthWeakenTicksRemaining);

        var heroCrippled = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 620, 1008);
        CallVoid(sim, "ApplyFallenOnHit", n01i, heroCrippled, n01i.Definition.PrimaryAttack, 0.0);
        Assert.Equal(ToTicksConst(2.0), heroCrippled.NorthWeakenTicksRemaining);

        // End-to-end weapon hit path calls ApplyFallenOnHit.
        var sim2 = NewSim();
        var attacker = AddUnit(sim2, "n01I", FactionId.Player, 500, 2001);
        var victim = AddUnit(sim2, TestUnit(), FactionId.Enemy, 560, 2002);
        CallPrivate(sim2, "ApplyAttackToUnit", attacker, victim, attacker.Definition.PrimaryAttack);
        Assert.True(victim.NorthWeakenTicksRemaining > 0);
        Assert.Equal(0.73, victim.NorthWeakenDamageFactor, 6);
    }

    [Fact]
    public void Incinerate_StacksScaleAndTwoSecondWindowExpiresAndStopsExploding()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n02C", FactionId.Player, 500, 3001);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 600, 3002);
        var bystander = AddUnit(sim, TestUnit(), FactionId.Enemy, 640, 3003);

        double expectedLoss = 0.0;
        for (var stacks = 1; stacks <= 3; stacks++)
        {
            var bonus = ExpectedSpellDamage(sim, target, 7.0 * stacks);
            expectedLoss += bonus;
            CallVoid(sim, "ApplyFallenOnHit", caster, target, caster.Definition.PrimaryAttack, 0.0);
            Assert.Equal(expectedLoss, target.MaxHp - target.Hp, 6);
        }

        // First window expires at Tick=50; at Tick=49 a 4th stack still lands.
        AdvanceTick(sim, ToTicksConst(2.0) - 1);
        expectedLoss += ExpectedSpellDamage(sim, target, 7.0 * 4);
        CallVoid(sim, "ApplyFallenOnHit", caster, target, caster.Definition.PrimaryAttack, 0.0);
        Assert.Equal(expectedLoss, target.MaxHp - target.Hp, 6);

        // New expiry is 49 + 50 = 99. At Tick=99 the window is expired: cleanup
        // in UpdateFallenAbilities runs, and the next hit starts back at +7.
        AdvanceTick(sim, 50);
        Assert.Equal(99, sim.Tick);
        CallVoid(sim, "UpdateFallenAbilities");
        expectedLoss += ExpectedSpellDamage(sim, target, 7.0);
        CallVoid(sim, "ApplyFallenOnHit", caster, target, caster.Definition.PrimaryAttack, 0.0);
        Assert.Equal(expectedLoss, target.MaxHp - target.Hp, 6);

        // Let this fresh window expire (current Tick 99 + 50 = 149): an expired
        // stack must neither explode on death nor hurt bystanders.
        AdvanceTick(sim, 50);
        var bystanderHp = bystander.Hp;
        DamageDirect(sim, target, 10000000, FactionId.Player);
        Assert.False(target.IsAlive);
        Assert.Equal(bystanderHp, bystander.Hp, 6);
    }

    [Fact]
    public void IncinerateDeathExplosion_HitsInnerAndOuterEnemyRingsWithoutHurtingAllies()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n02C", FactionId.Player, 500, 4001);
        var doomed = AddUnit(sim, TestUnit(), FactionId.Enemy, 1000, 4002);
        var inner = AddUnit(sim, TestUnit(), FactionId.Enemy, 1055, 4003);      // d=55 <= 90
        var innerEdge = AddUnit(sim, TestUnit(), FactionId.Enemy, 910, 4004);    // d=90 boundary
        var outer = AddUnit(sim, TestUnit(), FactionId.Enemy, 1120, 4005);       // d=120 in (90, 180]
        var far = AddUnit(sim, TestUnit(), FactionId.Enemy, 1220, 4006);         // d=220 > 180
        var casterAlly = AddUnit(sim, TestUnit(), FactionId.Player, 1040, 4007); // friendly to caster at d=40

        CallVoid(sim, "ApplyFallenOnHit", caster, doomed, caster.Definition.PrimaryAttack, 0.0);

        var innerLoss = ExpectedSpellDamage(sim, inner, 40.0);
        var innerEdgeLoss = ExpectedSpellDamage(sim, innerEdge, 40.0);
        var outerLoss = ExpectedSpellDamage(sim, outer, 20.0);
        Assert.True(innerLoss > outerLoss && outerLoss > 0);

        DamageDirect(sim, doomed, 10000000, FactionId.Player);

        Assert.False(doomed.IsAlive);
        Assert.Equal(innerLoss, inner.MaxHp - inner.Hp, 6);
        Assert.Equal(innerEdgeLoss, innerEdge.MaxHp - innerEdge.Hp, 6);
        Assert.Equal(outerLoss, outer.MaxHp - outer.Hp, 6);
        Assert.Equal(far.MaxHp, far.Hp, 6);
        Assert.Equal(casterAlly.MaxHp, casterAlly.Hp, 6);
        Assert.Contains(sim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.FallenIncinerate);
    }

    [Fact]
    public void OrbSplashes_SpendsManaAddsPrimaryBonusAndSplashesThreeRingsOnce()
    {
        foreach (var unitId in new[] { "n01D", "n01B" })
        {
            var sim = NewSim();
            var attacker = AddUnit(sim, unitId, FactionId.Player, 800, 5001, mana: 100);
            var attack = attacker.Definition.PrimaryAttack;
            Assert.Equal("msplash", attack.WeaponKind);
            // Native msplash areas are zero, so ApplySplashDamage cannot double up.
            Assert.Equal(0.0, attack.FullDamageArea, 6);
            Assert.Equal(0.0, attack.HalfDamageArea, 6);
            Assert.Equal(0.0, attack.QuarterDamageArea, 6);

            var orbRule = sim.SliceOf(FactionId.Player).ProductionRules!.FallenRules!.OrbSplashes
                .Single(r => r.UnitId == unitId);

            var primary = AddUnit(sim, TestUnit(), FactionId.Enemy, 1000, 5002);
            var fullRing = AddUnit(sim, TestUnit(), FactionId.Enemy, 1035, 5003);     // d=35 <= 75
            var halfRing = AddUnit(sim, TestUnit(), FactionId.Enemy, 1100, 5004);     // d=100 in (75, 175]
            var outerRing = AddUnit(sim, TestUnit(), FactionId.Enemy, 1220, 5005);    // d=220 in (175, 250]
            var outside = AddUnit(sim, TestUnit(), FactionId.Enemy, 1300, 5006);      // d=300 > 250
            var allyNear = AddUnit(sim, TestUnit(), FactionId.Player, 1010, 5007);

            var scale = CallResult<double>(sim, "UnitWeaponDamageScale", attacker) *
                        CallResult<double>(sim, "ProductionOutgoingDamageMultiplier", attacker);
            var averageRoll = attack.Plus + attack.Dice * (attack.Sides + 1) * 0.5;

            double ExpectedWeapon(UnitState victim, double rawPostScale)
            {
                var multiplier = Production.GetDamageMultiplier(attack.Type, victim.Definition.ArmorType);
                var armorFactor = CallResult<double>(sim, "ArmorFactorFor", victim);
                return rawPostScale * multiplier * armorFactor;
            }

            var expectedPrimary = ExpectedWeapon(primary, orbRule.BonusDamage * scale);
            var splashBase = (averageRoll + orbRule.BonusDamage) * scale;
            var expectedFull = ExpectedWeapon(fullRing, splashBase);
            var expectedHalf = ExpectedWeapon(halfRing, splashBase * orbRule.HalfFactor);
            var expectedOuter = ExpectedWeapon(outerRing, splashBase * orbRule.QuarterFactor);

            CallVoid(sim, "ApplyFallenOnHit", attacker, primary, attack, 0.0);

            Assert.Equal(80.0, attacker.Mana, 6);
            Assert.True(Math.Abs(expectedPrimary - (primary.MaxHp - primary.Hp)) < 1e-6);
            Assert.True(Math.Abs(expectedFull - (fullRing.MaxHp - fullRing.Hp)) < 1e-6);
            Assert.True(Math.Abs(expectedHalf - (halfRing.MaxHp - halfRing.Hp)) < 1e-6);
            Assert.True(Math.Abs(expectedOuter - (outerRing.MaxHp - outerRing.Hp)) < 1e-6);
            Assert.Equal(outside.MaxHp, outside.Hp, 6);
            Assert.Equal(allyNear.MaxHp, allyNear.Hp, 6);

            // Proportional sanity checks independent of weapon matrix values.
            Assert.Equal(1.0 / orbRule.HalfFactor,
                (fullRing.MaxHp - fullRing.Hp) / (halfRing.MaxHp - halfRing.Hp), 5);
            Assert.Equal(1.0 / orbRule.QuarterFactor,
                (fullRing.MaxHp - fullRing.Hp) / (outerRing.MaxHp - outerRing.Hp), 5);

            // Second trigger when mana reaches cost again also works.
            attacker.Mana = 20.0;
            CallVoid(sim, "ApplyFallenOnHit", attacker, primary, attack, 0.0);
            Assert.Equal(0.0, attacker.Mana, 6);
        }
    }

    [Fact]
    public void OrbSplashes_InsufficientManaDoesNotTriggerOrSpend()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "n01D", FactionId.Player, 800, 5101, mana: 19.5);
        var primary = AddUnit(sim, TestUnit(), FactionId.Enemy, 1000, 5102);
        var splashVictim = AddUnit(sim, TestUnit(), FactionId.Enemy, 1030, 5103);

        CallVoid(sim, "ApplyFallenOnHit", attacker, primary, attacker.Definition.PrimaryAttack, 0.0);

        Assert.Equal(19.5, attacker.Mana, 6);
        Assert.Equal(primary.MaxHp, primary.Hp, 6);
        Assert.Equal(splashVictim.MaxHp, splashVictim.Hp, 6);
    }

    private static void SeedInnerFire(BattleSimulation sim, UnitState unit, int armorBonus)
    {
        var field = typeof(BattleSimulation).GetField("_innerFireBuffs", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var dictionary = (IDictionary)field.GetValue(sim)!;
        var stateType = field.FieldType.GetGenericArguments()[1];
        var state = Activator.CreateInstance(stateType, nonPublic: true)!;
        stateType.GetProperty("ArmorBonus")!.SetValue(state, armorBonus);
        stateType.GetProperty("BonusDamageFactor")!.SetValue(state, 0.25);
        stateType.GetProperty("HpRegenPerSecond")!.SetValue(state, 5.0);
        stateType.GetProperty("ExpiresAtTick")!.SetValue(state, sim.Tick + 1000L);
        dictionary[unit.InstanceId] = state;
    }

    [Fact]
    public void SpellSteal_StealsInnerFireIntoCasterWithManaAndCooldownAndRange()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n019", FactionId.Player, 500, 6001, mana: 100);
        var unbuffedCloser = AddUnit(sim, TestUnit(), FactionId.Enemy, 550, 6002);
        var victimA = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 6003);
        var outOfRangeVictim = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 6004); // d=700 > 600
        SeedInnerFire(sim, victimA, 10);
        SeedInnerFire(sim, outOfRangeVictim, 11);

        Assert.True(sim.HasInnerFireBlessing(victimA.InstanceId));
        CallVoid(sim, "UpdateFallenAbilities");

        Assert.False(sim.HasInnerFireBlessing(victimA.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(caster.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(outOfRangeVictim.InstanceId));
        Assert.Equal(60.0, caster.Mana, 6);
        Assert.Equal(10.0, CallResult<double>(sim, "ProductionArmorBonus", caster), 6);
        Assert.False(sim.HasInnerFireBlessing(unbuffedCloser.InstanceId));

        // Cooldown blocks stealing from a second buffed target in range.
        var victimB = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 6005);
        SeedInnerFire(sim, victimB, 12);
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.True(sim.HasInnerFireBlessing(victimB.InstanceId));
        Assert.Equal(60.0, caster.Mana, 6);

        // After 4 s cooldown elapses, next buffed target in range is stolen.
        AdvanceTick(sim, ToTicksConst(4.0));
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.False(sim.HasInnerFireBlessing(victimB.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(caster.InstanceId));
        Assert.Equal(20.0, caster.Mana, 6);

        // Only out-of-range buffs remain: cooldown after 4 s does not trigger a
        // cast and mana stays untouched.
        AdvanceTick(sim, ToTicksConst(4.0));
        var farBuffed = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 6006);
        SeedInnerFire(sim, farBuffed, 15);
        // Remove caster's current buff so the next assertion can verify it
        // stays un-buffed while only out-of-range targets carry buffs.
        var innerMap = (IDictionary)typeof(BattleSimulation)
            .GetField("_innerFireBuffs", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        innerMap.Remove(caster.InstanceId);
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.Equal(20.0, caster.Mana, 6);
        Assert.False(sim.HasInnerFireBlessing(caster.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(outOfRangeVictim.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(farBuffed.InstanceId));
    }

    [Fact]
    public void SpellSteal_TakesOnlyOneEffectPerCastAndTransfersShieldArmor()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n01A", FactionId.Player, 500, 6101, mana: 200);
        var victim = AddUnit(sim, TestUnit(), FactionId.Enemy, 800, 6102); // d=300 < 800
        SeedInnerFire(sim, victim, 9);
        victim.ShieldLevel = 2;
        victim.ShieldArmorBonus = 8;

        CallVoid(sim, "UpdateFallenAbilities");

        // max_effects=1: InnerFire stolen, Shield left behind on this cast.
        Assert.False(sim.HasInnerFireBlessing(victim.InstanceId));
        Assert.True(sim.HasInnerFireBlessing(caster.InstanceId));
        Assert.Equal(2, victim.ShieldLevel);
        Assert.Equal(8.0, victim.ShieldArmorBonus, 6);
        Assert.Equal(160.0, caster.Mana, 6);

        // n01A cooldown is 3 s (not n019's 4 s): after 3 s the shield is stolen.
        AdvanceTick(sim, ToTicksConst(3.0));
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.Equal(0, victim.ShieldLevel);
        Assert.Equal(0.0, victim.ShieldArmorBonus, 6);
        Assert.Equal(2, caster.ShieldLevel);
        Assert.Equal(8.0, caster.ShieldArmorBonus, 6);
        Assert.Equal(120.0, caster.Mana, 6);
    }

    [Fact]
    public void HasteAura_SpeedsUpAlliesWithin900IncludingSourceAndQueriesArePure()
    {
        var sim = NewSim();
        var source = AddUnit(sim, "n01G", FactionId.Player, 800, 7001);
        var nearAlly = AddUnit(sim, TestUnit(), FactionId.Player, 1200, 7002);  // d=400 <= 900
        var edgeAlly = AddUnit(sim, TestUnit(), FactionId.Player, 1700, 7003);  // d=900 boundary
        var farAlly = AddUnit(sim, TestUnit(), FactionId.Player, 1701, 7004);   // d=901 > 900
        var enemyUnit = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 7005);

        CallVoid(sim, "UpdateFallenAbilities");
        var rngBefore = sim.RngState;
        var nearBonus = CallResult<double>(sim, "FallenAttackSpeedBonus", nearAlly);
        Assert.Equal(0.18, nearBonus, 6);
        Assert.Equal(0.18, CallResult<double>(sim, "FallenAttackSpeedBonus", edgeAlly), 6);
        Assert.Equal(0.18, CallResult<double>(sim, "FallenAttackSpeedBonus", source), 6);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenAttackSpeedBonus", farAlly), 6);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenAttackSpeedBonus", enemyUnit), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "FallenMoveSpeedFactor", nearAlly), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "FallenAttackSpeedSlowFactor", nearAlly), 6);
        Assert.Equal(1.0, CallResult<double>(sim, "FallenWeaponDamageFactor", source), 6);
        Assert.Equal(rngBefore, sim.RngState);

        var baseTicks = 2.0 * 25.0;
        Assert.Equal(baseTicks / 1.18, CallResult<double>(sim, "WeaponCooldownTicks", nearAlly, 2.0), 5);
        Assert.Equal(baseTicks / 1.18, CallResult<double>(sim, "WeaponCooldownTicks", source, 2.0), 5);
        Assert.Equal(baseTicks, CallResult<double>(sim, "WeaponCooldownTicks", farAlly, 2.0), 6);
        Assert.Equal(baseTicks, CallResult<double>(sim, "WeaponCooldownTicks", enemyUnit, 2.0), 6);
    }

    [Fact]
    public void EnemyArmorAura_ReducesOnlyEnemiesWithin650WithoutSelfStacking()
    {
        var sim = NewSim();
        var enemyNear = AddUnit(sim, TestUnit() with { Armor = 10 }, FactionId.Enemy, 1000, 8001);
        var baselineFactor = CallResult<double>(sim, "ArmorFactorFor", enemyNear);

        var source = AddUnit(sim, "n02C", FactionId.Player, 800, 8002); // d=200 <= 650
        var secondSource = AddUnit(sim, "n02C", FactionId.Player, 850, 8003);
        var allyNear = AddUnit(sim, TestUnit(), FactionId.Player, 900, 8005);

        // Two n02C auras overlapping still shred 4 (not 8).
        Assert.Equal(4.0, CallResult<double>(sim, "FallenEnemyArmorShred", enemyNear), 6);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", allyNear), 6);
        Assert.True(CallResult<double>(sim, "ArmorFactorFor", enemyNear) > baselineFactor);

        // Distance boundary from a single source at x=800: 650 in, 651 out.
        secondSource.IsAlive = false;
        var boundaryEnemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1450, 8004);
        Assert.Equal(4.0, CallResult<double>(sim, "FallenEnemyArmorShred", boundaryEnemy), 6);
        boundaryEnemy.X = 1451.0;
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", boundaryEnemy), 6);

        // Removing source restores armor factor.
        source.IsAlive = false;
        Assert.Equal(baselineFactor, CallResult<double>(sim, "ArmorFactorFor", enemyNear), 6);
    }

    private static int CountExpectedImpaleHits(UnitState caster, UnitState victim, FallenImpaleRule rule, UnitState primaryTarget)
    {
        var baseAngle = Math.Atan2(primaryTarget.Y - caster.Y, primaryTarget.X - caster.X);
        var halfWidth = rule.LineRadius * 0.5;
        var hits = 0;
        foreach (var offsetDeg in rule.AngleOffsetsDegrees)
        {
            var angle = baseAngle + offsetDeg * Math.PI / 180.0;
            var endX = caster.X + Math.Cos(angle) * rule.LineTravelLength;
            var endY = caster.Y + Math.Sin(angle) * rule.LineTravelLength;
            var dx = endX - caster.X;
            var dy = endY - caster.Y;
            var lengthSquared = dx * dx + dy * dy;
            var t = Math.Clamp(((victim.X - caster.X) * dx + (victim.Y - caster.Y) * dy) / lengthSquared, 0.0, 1.0);
            var closestX = caster.X + t * dx;
            var closestY = caster.Y + t * dy;
            var ddx = victim.X - closestX;
            var ddy = victim.Y - closestY;
            if (ddx * ddx + ddy * ddy <= halfWidth * halfWidth + 1e-9)
            {
                hits++;
            }
        }

        return hits;
    }

    [Fact]
    public void Impale_CastsFourIndependentSpokesWithManaDamageStunAndCooldown()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n027", FactionId.Player, 800, 9001, mana: 100);
        // Close target at d=100 along the spoke fan sits inside all 4 corridors.
        var closeTarget = AddUnit(sim, TestUnit(maxHp: 1000000), FactionId.Enemy, 900, 9002);
        var offAxisTarget = AddUnit(sim, TestUnit(maxHp: 1000000), FactionId.Enemy, 1100, 9003, y: LaneY + 120);
        var heroEnemy = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 830, 9004); // closer, but nonhero required
        var airEnemy = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 900, 9005, y: LaneY + 30);
        var farEnemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1800, 9006); // beyond spoke reach

        var rule = sim.SliceOf(FactionId.Player).ProductionRules!.FallenRules!.Impale!;
        var closeHits = CountExpectedImpaleHits(caster, closeTarget, rule, closeTarget);
        var offAxisHits = CountExpectedImpaleHits(caster, offAxisTarget, rule, closeTarget);
        Assert.Equal(4, closeHits);
        Assert.InRange(offAxisHits, 0, 4);

        var perClose = ExpectedSpellDamage(sim, closeTarget, rule.Damage);
        var perOffAxis = ExpectedSpellDamage(sim, offAxisTarget, rule.Damage);

        CallVoid(sim, "UpdateFallenAbilities");

        Assert.Equal(60.0, caster.Mana, 6);
        Assert.Equal(closeHits * perClose, closeTarget.MaxHp - closeTarget.Hp, 5);
        Assert.Equal(offAxisHits * perOffAxis, offAxisTarget.MaxHp - offAxisTarget.Hp, 5);
        Assert.Equal((int)ToTicksConst(rule.StunSeconds), closeTarget.StunTicksRemaining);
        Assert.Equal(heroEnemy.MaxHp, heroEnemy.Hp, 6);
        Assert.Equal(0, heroEnemy.StunTicksRemaining);
        Assert.Equal(airEnemy.MaxHp, airEnemy.Hp, 6);
        Assert.Equal(0, airEnemy.StunTicksRemaining);
        Assert.Equal(farEnemy.MaxHp, farEnemy.Hp, 6);
        Assert.Equal(4, sim.RecentAbilityFx.Count(fx => fx.Kind == AbilityFxKind.FallenImpale));

        // Immediate repeat while on cooldown does nothing.
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.Equal(60.0, caster.Mana, 6);
        Assert.Equal(closeHits * perClose, closeTarget.MaxHp - closeTarget.Hp, 5);

        // After 12 s cooldown elapses it casts a second time (mana 60 -> 20).
        AdvanceTick(sim, ToTicksConst(rule.CooldownSeconds));
        CallVoid(sim, "UpdateFallenAbilities");
        Assert.Equal(20.0, caster.Mana, 6);
        Assert.Equal(2 * closeHits * perClose, closeTarget.MaxHp - closeTarget.Hp, 5);
    }

    [Fact]
    public void Impale_DoesNotCastWithoutGroundNonHeroTargetInsideCastRange()
    {
        // Case 1: target beyond range 400 (at d=500, even though line length is 800).
        var rangeSim = NewSim();
        var rangeCaster = AddUnit(rangeSim, "n027", FactionId.Player, 800, 9101, mana: 100);
        var outsideCastRange = AddUnit(rangeSim, TestUnit(), FactionId.Enemy, 1300, 9102);
        CallVoid(rangeSim, "UpdateFallenAbilities");
        Assert.Equal(100.0, rangeCaster.Mana, 6);
        Assert.Equal(outsideCastRange.MaxHp, outsideCastRange.Hp, 6);

        // Case 2: only hero and air enemies in range.
        var filterSim = NewSim();
        var filterCaster = AddUnit(filterSim, "n027", FactionId.Player, 800, 9111, mana: 100);
        var heroOnly = AddUnit(filterSim, TestUnit(hero: true), FactionId.Enemy, 900, 9112);
        var airOnly = AddUnit(filterSim, TestUnit(flying: true), FactionId.Enemy, 920, 9113);
        CallVoid(filterSim, "UpdateFallenAbilities");
        Assert.Equal(100.0, filterCaster.Mana, 6);
        Assert.Equal(heroOnly.MaxHp, heroOnly.Hp, 6);
        Assert.Equal(airOnly.MaxHp, airOnly.Hp, 6);

        // Case 3: caster stunned cannot cast.
        var stunSim = NewSim();
        var stunnedCaster = AddUnit(stunSim, "n027", FactionId.Player, 800, 9121, mana: 100);
        stunnedCaster.StunTicksRemaining = 10;
        var stunnedTarget = AddUnit(stunSim, TestUnit(), FactionId.Enemy, 900, 9122);
        CallVoid(stunSim, "UpdateFallenAbilities");
        Assert.Equal(100.0, stunnedCaster.Mana, 6);
        Assert.Equal(stunnedTarget.MaxHp, stunnedTarget.Hp, 6);
    }

    [Fact]
    public void WellOfPain_NoTargetStaysReadyImmunityConsumesCooldownAndNormalHits()
    {
        var sim = NewSim();
        var well = AddBuilding(sim, FactionId.Player, "h04K", slotIndex: 0, centerX: 800);

        Assert.True(CallResult<bool>(sim, "UpdateFallenFunctionalBuilding", well));
        Assert.Equal(0, well.AttackCooldownTicksRemaining);

        var immune = AddUnit(sim, TestUnit() with { AbilityIds = new[] { "A070" } }, FactionId.Enemy, 1000, 10001);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", well);
        Assert.Equal((int)ToTicksConst(4.0), well.AttackCooldownTicksRemaining);
        Assert.Equal(immune.MaxHp, immune.Hp, 6);
        Assert.Contains(sim.RecentAbilityFx, fx => fx.Kind == AbilityFxKind.FallenCorruption);

        // Cooldown active blocks another trigger even with a normal target.
        var normal = AddUnit(sim, TestUnit(), FactionId.Enemy, 1100, 10002);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", well);
        Assert.Equal(normal.MaxHp, normal.Hp, 6);

        // Once ready with only a normal target, deals ResolveSpellDamage(200).
        well.AttackCooldownTicksRemaining = 0;
        immune.IsAlive = false;
        CallVoid(sim, "UpdateFallenFunctionalBuilding", well);
        var expected = ExpectedSpellDamage(sim, normal, 200.0);
        Assert.Equal(expected, normal.MaxHp - normal.Hp, 5);
        Assert.Equal((int)ToTicksConst(4.0), well.AttackCooldownTicksRemaining);

        // Non-Fallen building ids return false (fall through to shared logic).
        var other = AddBuilding(sim, FactionId.Player, "h001", slotIndex: 1);
        Assert.False(CallResult<bool>(sim, "UpdateFallenFunctionalBuilding", other));
        var enemyBuilding = AddBuilding(sim, FactionId.Enemy, "h04K", slotIndex: 2);
        Assert.False(CallResult<bool>(sim, "UpdateFallenFunctionalBuilding", enemyBuilding));
    }

    [Fact]
    public void ForgottenOne_InitialCooldownGroundPoolAndRingGeometry()
    {
        var sim = NewSim();
        var forgotten = AddBuilding(sim, FactionId.Player, "h04R", slotIndex: 0, centerX: 800);

        // First sight sets initial 12 s cooldown and does not summon.
        Assert.True(CallResult<bool>(sim, "UpdateFallenFunctionalBuilding", forgotten));
        Assert.Equal((int)ToTicksConst(12.0), forgotten.AttackCooldownTicksRemaining);
        Assert.DoesNotContain(sim.Units, u => u.Definition.Id == "n01C");

        // Ground-target-only pool: flying enemy alone yields no summon and no CD.
        forgotten.AttackCooldownTicksRemaining = 0;
        AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1400, 11001);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);
        Assert.Equal(0, forgotten.AttackCooldownTicksRemaining);
        Assert.DoesNotContain(sim.Units, u => u.Definition.Id == "n01C");

        // Add a ground target: 6 tentacles form a ring of radius 64 around it.
        var centerTarget = AddUnit(sim, TestUnit(maxHp: 1000000), FactionId.Enemy, 1000, 11002, y: LaneY + 20);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);

        Assert.Equal((int)ToTicksConst(12.0), forgotten.AttackCooldownTicksRemaining);
        var tentacles = sim.Units.Where(u => u.IsAlive && u.Definition.Id == "n01C").ToArray();
        Assert.Equal(6, tentacles.Length);
        foreach (var tentacle in tentacles)
        {
            Assert.Equal(FactionId.Player, tentacle.Owner);
            Assert.Equal(0, tentacle.SpawnProtectionTicksRemaining);
            Assert.Equal(sim.Tick + ToTicksConst(6.0), tentacle.ExpiresAtTick);
            var distance = Math.Sqrt(
                (tentacle.X - centerTarget.X) * (tentacle.X - centerTarget.X) +
                (tentacle.Y - centerTarget.Y) * (tentacle.Y - centerTarget.Y));
            Assert.Equal(64.0, distance, 6);
        }

        for (var i = 0; i < 6; i++)
        {
            var angle = i * Math.PI / 3.0;
            var expectedX = centerTarget.X + Math.Cos(angle) * 64.0;
            var expectedY = centerTarget.Y + Math.Sin(angle) * 64.0;
            Assert.Contains(tentacles, t =>
                Math.Abs(t.X - expectedX) < 1e-5 && Math.Abs(t.Y - expectedY) < 1e-5);
        }
    }

    [Fact]
    public void ForgottenOne_RespectsMaxAliveUnitsCap()
    {
        var sim = NewSim();
        var forgotten = AddBuilding(sim, FactionId.Player, "h04R", slotIndex: 0, centerX: 800);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten); // initial 12 s
        forgotten.AttackCooldownTicksRemaining = 0;

        AddUnit(sim, TestUnit(), FactionId.Enemy, 1000, 11101);
        var cap = Rich.GetRaceSlice("墮落").ProductionRules!.MaxAliveUnits;
        var seq = 11200L;
        var dummies = new List<UnitState>();
        while (sim.GetAliveUnitCount(FactionId.Player) < cap)
        {
            dummies.Add(AddUnit(sim, TestUnit(), FactionId.Player, 300, seq++));
        }

        // Full cap: no tentacles and still ready (not wasted into CD).
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Equal(0, forgotten.AttackCooldownTicksRemaining);
        Assert.DoesNotContain(sim.Units, u => u.Definition.Id == "n01C");

        // Two free slots -> spawns at most the remaining room (2), capped at 16.
        dummies[0].IsAlive = false;
        dummies[1].IsAlive = false;
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);
        Assert.Equal(2, sim.Units.Count(u => u.IsAlive && u.Definition.Id == "n01C"));
        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));
        Assert.Equal((int)ToTicksConst(12.0), forgotten.AttackCooldownTicksRemaining);
    }

    [Fact]
    public void ForgottenOne_TimedLifeExpiresAtSixSecondsWithoutBountyOrKillCredit()
    {
        var sim = NewSim();
        var forgotten = AddBuilding(sim, FactionId.Player, "h04R", slotIndex: 0, centerX: 800);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);
        forgotten.AttackCooldownTicksRemaining = 0;
        AddUnit(sim, TestUnit(maxHp: 1000000), FactionId.Enemy, 1000, 11301);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", forgotten);
        Assert.Equal(6, sim.Units.Count(u => u.Definition.Id == "n01C"));

        // Remove building so nothing recasts during the 6 s lifetime window.
        sim.GetFaction(FactionId.Player).SlotsMutable[0] = null;

        SimHarness.StepTicks(sim, (int)ToTicksConst(6.0) - 1);
        Assert.Equal(6, sim.Units.Count(u => u.Definition.Id == "n01C" && u.IsAlive));

        SimHarness.StepTicks(sim, 2);
        Assert.DoesNotContain(sim.Units, u => u.Definition.Id == "n01C");
        Assert.Equal(0, sim.Enemy.BountyGoldEarned);
        Assert.Equal(0, sim.Enemy.Kills);
        Assert.Equal(0, sim.Player.UnitsLost);
    }

    [Fact]
    public void EyeOfCorruption_Initial50sDuration20sNonStackingAndImmunitySkips()
    {
        var sim = NewSim();
        var target = AddUnit(sim, TestUnit() with { Armor = 10 }, FactionId.Enemy, 1000, 12001);
        var immuneTarget = AddUnit(sim, TestUnit() with { AbilityIds = new[] { "A070" } }, FactionId.Enemy, 1100, 12002);
        var baselineFactor = CallResult<double>(sim, "ArmorFactorFor", target);

        var eye1 = AddBuilding(sim, FactionId.Player, "h04T", slotIndex: 0, centerX: 700);
        Assert.True(CallResult<bool>(sim, "UpdateFallenFunctionalBuilding", eye1));
        Assert.Equal((int)ToTicksConst(50.0), eye1.AttackCooldownTicksRemaining);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);

        eye1.AttackCooldownTicksRemaining = 0;
        CallVoid(sim, "UpdateFallenFunctionalBuilding", eye1);
        Assert.Equal((int)ToTicksConst(50.0), eye1.AttackCooldownTicksRemaining);
        Assert.Equal(12.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);
        Assert.True(CallResult<double>(sim, "ArmorFactorFor", target) > baselineFactor);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", immuneTarget), 6);

        // Spawn protection on target temporarily skips eye shred.
        target.SpawnProtectionTicksRemaining = 5;
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);
        target.SpawnProtectionTicksRemaining = 0;

        // Second eye initializes at first sight, then overlaps 10 ticks later.
        var eye2 = AddBuilding(sim, FactionId.Player, "h04T", slotIndex: 1, centerX: 720);
        CallVoid(sim, "UpdateFallenFunctionalBuilding", eye2);
        AdvanceTick(sim, 10);
        eye2.AttackCooldownTicksRemaining = 0;
        CallVoid(sim, "UpdateFallenFunctionalBuilding", eye2);

        // Overlapping windows still give 12 (never 24).
        Assert.Equal(12.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);

        // First window expires at Tick=500, second at Tick=510: at Tick=505 the
        // second window keeps -12 active.
        AdvanceTick(sim, 495); // Tick = 10 + 495 = 505
        Assert.Equal(505, sim.Tick);
        Assert.Equal(12.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);

        // At Tick=511 all windows expired: armor factor returns to baseline.
        AdvanceTick(sim, 6);
        Assert.Equal(511, sim.Tick);
        Assert.Equal(0.0, CallResult<double>(sim, "FallenEnemyArmorShred", target), 6);
        Assert.Equal(baselineFactor, CallResult<double>(sim, "ArmorFactorFor", target), 6);
    }

    [Fact]
    public void FallenVersusNagaAiMatch_IsDeterministicOver600Ticks()
    {
        BattleSimulation Make() => new(
            Rich,
            seed: 23,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: "墮落",
            enemyRace: "納迦");

        var first = Make();
        var second = Make();
        SimHarness.StepTicks(first, 600);
        SimHarness.StepTicks(second, 600);

        Assert.Equal(600, first.Tick);
        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.RngState, second.RngState);
        Assert.Equal(first.Player.Gold, second.Player.Gold);
        Assert.Equal(first.Enemy.Gold, second.Enemy.Gold);
        Assert.Equal(first.Player.Kills, second.Player.Kills);
        Assert.Equal(first.Enemy.Kills, second.Enemy.Kills);
        Assert.Equal(first.Player.UnitsSpawned, second.Player.UnitsSpawned);
        Assert.Equal(first.Enemy.UnitsSpawned, second.Enemy.UnitsSpawned);
        Assert.Equal(first.Units.Count, second.Units.Count);
        Assert.Equal(first.Player.CastleHp, second.Player.CastleHp, 6);
        Assert.Equal(first.Enemy.CastleHp, second.Enemy.CastleHp, 6);
    }
}
