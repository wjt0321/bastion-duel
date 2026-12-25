using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Night Elf second-race coverage: slug/slice loading, every adopted combat
/// primitive (Assk/Awar/Aroc/Afbk/Aven/Adda/AOwk/AEer/Ahea/msplash/mbounce),
/// shared tech/nuclear/shop gates, AI plan ownership and the M0–M3 matrix.
/// </summary>
public class NightElfTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] NightElfBuildings =
    {
        "h00S", "h03D", "h03E",
        "h07M", "h07L", "h028",
        "h088", "h07D",
        "h07O", "h07N",
        "h00B", "h073", "h011",
    };

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var human = Production.GetRaceSlice("人類");
        var nightElf = Production.GetRaceSlice("夜精靈");
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        var nightElfRich = nightElf with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = nightElf.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(nightElfRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "夜精靈",
        string enemyRace = "夜精靈",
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

    private static UnitState Human(FactionId owner, double x, BattleLane lane = BattleLane.Single, long id = 9000) =>
        new(id, owner, Production.GetUnit("hfoo"), lane, x, BattleGeometry.LaneCenterY(lane));

    private static void AddExisting(BattleSimulation sim, UnitState unit)
    {
        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
    }

    [Fact]
    public void ProductionLoader_LoadsHumanAndNightElfSlicesWithExpectedRoster()
    {
        Assert.Contains("人類", Production.RaceSlices.Keys);
        Assert.Contains("夜精靈", Production.RaceSlices.Keys);

        var human = Production.GetRaceSlice("人類");
        var nightElf = Production.GetRaceSlice("夜精靈");
        Assert.Equal(17, human.Buildings.Count);
        Assert.Equal(13, nightElf.Buildings.Count);
        Assert.Equal(500, human.StartingGold);
        Assert.Equal(500, nightElf.StartingGold);
        Assert.Equal(125, human.StartingLumber);
        Assert.Equal(125, nightElf.StartingLumber);
        Assert.Equal(5.0, human.IncomeIntervalSeconds);
        Assert.Equal(5.0, nightElf.IncomeIntervalSeconds);
        Assert.Equal(1.0, human.BaseIncomeRate);
        Assert.Equal(1.0, nightElf.BaseIncomeRate);
        Assert.Equal("bastionduel.production.race.v1", nightElf.Schema);
        Assert.Equal("夜精靈", nightElf.PlayerRace);
        Assert.Equal(NightElfBuildings, nightElf.Buildings.ToArray());
        Assert.DoesNotContain("h07H", nightElf.Buildings);
        Assert.DoesNotContain("h08P", nightElf.Buildings);
        Assert.DoesNotContain("h07I", nightElf.Buildings);

        var spawnedUnits = nightElf.Buildings
            .Select(id => Production.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(13, spawnedUnits.Length);
        Assert.All(spawnedUnits, id => Assert.Equal("夜精靈", Production.GetUnit(id!).Race));

        Assert.True(Production.GetBuilding("h03E").IsLegendary);
        Assert.True(Production.GetBuilding("h028").IsLegendary);
        Assert.False(Production.GetBuilding("h00S").IsLegendary);
        Assert.True(Production.GetBuilding("h036").IsLegendary);
        Assert.True(Production.GetBuilding("h09J").IsLegendary);
        Assert.True(Production.GetBuilding("h05G").IsLegendary);

        Assert.Equal(1, nightElf.ProductionRules!.StartingFoodCap);
        Assert.Equal(1, nightElf.ProductionRules.LegendaryFoodCost);
        Assert.Equal(0.36, nightElf.ProductionRules.IncomeFactorByBuildingId["h011"], 6);
        Assert.Equal(0.4, nightElf.ProductionRules.IncomeFactorByBuildingId["h00S"], 6);
        Assert.Equal(0.75, nightElf.ProductionRules.LumberRefundFactorByBuildingId["h011"], 6);
        Assert.Equal(1.0, nightElf.ProductionRules.LumberRefundFactorByBuildingId["h03E"], 6);
        Assert.True(nightElf.ProductionRules.BuildingCombat.ContainsKey("h06K"));
        Assert.False(nightElf.ProductionRules.BuildingCombat.ContainsKey("h012"));
        Assert.True(human.ProductionRules!.BuildingCombat.ContainsKey("h06K"));
        Assert.True(human.ProductionRules.BuildingCombat.ContainsKey("h012"));

        Assert.Equal(
            new[] { "h00S", "h088", "h07O", "h07M", "h00B", "h073", "h011" },
            nightElf.AiEconomy.OpeningBuildPool.ToArray());
        Assert.Equal(new[] { "h03D", "h07D", "h07L", "h07N" }, nightElf.AiEconomy.GrowthUpgradeIds.ToArray());
        Assert.Equal(new[] { "h03E", "h028" }, nightElf.AiEconomy.LateUpgradeIds.ToArray());
        Assert.NotNull(nightElf.AiPlan);
        Assert.Equal("h00S", nightElf.AiPlan!.FallbackRootId);
        Assert.Equal(15, nightElf.AiPlan.RootPlan.Count);
        Assert.All(nightElf.AiPlan.RootPlan, id => Assert.Contains(id, nightElf.Buildings));
        Assert.Equal(nightElf.ProductionRules.Technology.Chain, human.ProductionRules.Technology.Chain);
    }

    [Fact]
    public void NightElfUnits_ParseExpectedAbilityRules()
    {
        var giant = Production.GetUnit("e00A");
        var war = Assert.Single(giant.Abilities.AreaProcs);
        Assert.Equal("A0B4", war.AbilityId);
        Assert.Equal(25, war.ChancePercent, 6);
        Assert.Equal(100, war.Damage, 6);
        Assert.Equal(150, war.FullRadius, 6);
        Assert.Equal(250, war.HalfRadius, 6);
        Assert.NotNull(giant.Abilities.FlatDamage);
        Assert.Equal(75, giant.Abilities.FlatDamage!.ChancePercent, 6);
        Assert.Equal(50, giant.Abilities.FlatDamage.FlatReduction, 6);

        var stone = Production.GetUnit("e00B");
        Assert.NotNull(stone.Abilities.FlatDamage);
        Assert.Equal(50, stone.Abilities.FlatDamage!.ChancePercent, 6);
        Assert.Equal(35, stone.Abilities.FlatDamage.FlatReduction, 6);

        var ranger = Production.GetUnit("e003");
        Assert.NotNull(ranger.Abilities.MultiTargetAttack);
        Assert.Equal(600, ranger.Abilities.MultiTargetAttack!.Radius, 6);
        Assert.Equal(3, ranger.Abilities.MultiTargetAttack.TargetCount);

        var amazon = Production.GetUnit("e004");
        Assert.NotNull(amazon.Abilities.MultiTargetAttack);
        Assert.Equal(720, amazon.Abilities.MultiTargetAttack!.Radius, 6);
        Assert.Equal(7, amazon.Abilities.MultiTargetAttack.TargetCount);
        Assert.Contains(amazon.Abilities.Evasions, rule => rule.EvasionChance == 0.25);
        Assert.NotNull(amazon.Abilities.SpellResistance);
        Assert.Equal(0.3, amazon.Abilities.SpellResistance!.SpellDamageFactor, 6);

        var assassin = Production.GetUnit("n020");
        Assert.Equal(60, assassin.Abilities.ManaBurn!.ManaBurn, 6);
        Assert.Equal(2.2, assassin.Abilities.ManaBurn.DamageMultiplier, 6);
        Assert.Equal(50, assassin.Abilities.WindWalk!.ManaCost, 6);
        Assert.Equal(200, assassin.Abilities.WindWalk.DurationSeconds, 6);
        Assert.Equal(0.45, assassin.Abilities.WindWalk.MoveSpeedBonus, 6);
        Assert.Equal(200, assassin.Abilities.WindWalk.BackstabDamage, 6);

        var alpha = Production.GetUnit("n02G");
        Assert.Equal(100, alpha.Abilities.ManaBurn!.ManaBurn, 6);
        Assert.Equal(2.5, alpha.Abilities.ManaBurn.DamageMultiplier, 6);
        Assert.Equal(20, alpha.Abilities.WindWalk!.ManaCost, 6);
        Assert.Equal(0.5, alpha.Abilities.WindWalk.MoveSpeedBonus, 6);
        Assert.Equal(575, alpha.Abilities.WindWalk.BackstabDamage, 6);
        Assert.Equal(500, alpha.Abilities.DeathAreaDamage!.Radius, 6);
        Assert.Equal(650, alpha.Abilities.DeathAreaDamage.Damage, 6);
        Assert.Contains(alpha.Passives, passive => passive.Code == "AOcr" && passive.ChancePercent == 20 && passive.Multiplier == 2);
        Assert.Contains(alpha.Abilities.Evasions, rule => rule.EvasionChance == 0.4);

        var lurking = Production.GetUnit("n01Z");
        Assert.Equal(40, lurking.Abilities.ManaBurn!.ManaBurn, 6);
        Assert.Equal(1.7, lurking.Abilities.ManaBurn.DamageMultiplier, 6);
        Assert.Equal(100, lurking.Abilities.WindWalk!.BackstabDamage, 6);
        Assert.Equal(0.3, lurking.Abilities.WindWalk.MoveSpeedBonus, 6);

        var dryad = Production.GetUnit("e00I");
        Assert.Equal(12, dryad.Abilities.PoisonAttack!.DamagePerSecond, 6);
        Assert.Equal(0.2, dryad.Abilities.PoisonAttack.MoveSpeedSlow, 6);
        Assert.Equal(0.2, dryad.Abilities.PoisonAttack.AttackSpeedSlow, 6);
        Assert.Equal(3, dryad.Abilities.PoisonAttack.DurationSeconds, 6);
        Assert.Equal(0.75, dryad.Abilities.PoisonAttack.HeroDurationSeconds, 6);
        var vineRoot = Assert.Single(dryad.Abilities.OnAttackSpells);
        Assert.Equal("AEer", vineRoot.TriggeredCode);
        Assert.Equal("A0CF", vineRoot.TriggeredAbilityId);
        Assert.Equal(25, vineRoot.ChancePercent, 6);
        Assert.Equal(20, vineRoot.Damage, 6);
        Assert.Equal(3.0, vineRoot.DurationSeconds!.Value, 6);
        Assert.Equal(1.25, vineRoot.HeroDurationSeconds, 6);

        var druid = Production.GetUnit("e007");
        var singleRoot = druid.ProductionAbilities.ScriptedCast!;
        Assert.Equal("A07P", singleRoot.AbilityId);
        Assert.Equal(14, singleRoot.CooldownSeconds, 6);
        Assert.Equal(70, singleRoot.ManaCost, 6);
        Assert.Equal(800, singleRoot.Range, 6);
        Assert.Equal(1, singleRoot.MaxTargets);
        Assert.Equal("AEer", singleRoot.TriggeredCode);
        Assert.Equal("A07A", singleRoot.TriggeredAbilityId);
        Assert.Equal(15, singleRoot.DamagePerSecond, 6);
        Assert.Equal(5, singleRoot.DurationSeconds, 6);
        Assert.Equal(1.25, singleRoot.HeroDurationSeconds, 6);
        Assert.Equal("BEer", singleRoot.BuffId);
        Assert.True(singleRoot.ExcludeHeroes);

        var archdruid = Production.GetUnit("e00J");
        var multiRoot = archdruid.ProductionAbilities.ScriptedCast!;
        Assert.Equal("A07R", multiRoot.AbilityId);
        Assert.Equal(10, multiRoot.CooldownSeconds, 6);
        Assert.Equal(70, multiRoot.ManaCost, 6);
        Assert.Equal(350, multiRoot.Radius, 6);
        Assert.Equal(3, multiRoot.MaxTargets);
        Assert.Equal("A07Q", multiRoot.TriggeredAbilityId);
        Assert.Equal(35, multiRoot.DamagePerSecond, 6);
        Assert.Equal(8, multiRoot.DurationSeconds, 6);
        Assert.Equal(2, multiRoot.HeroDurationSeconds, 6);

        var faerie = Production.GetUnit("e000");
        Assert.Equal(175, faerie.ProductionAbilities.AutoHeal!.HealAmount, 6);
        Assert.Equal(6, faerie.ProductionAbilities.AutoHeal.CooldownSeconds, 6);
        Assert.Equal(20, faerie.ProductionAbilities.AutoHeal.ManaCost, 6);
        Assert.Equal(350, faerie.ProductionAbilities.AutoHeal.Range, 6);
        Assert.Contains("organic", faerie.ProductionAbilities.AutoHeal.Targets);
        Assert.Equal(25, faerie.Abilities.ManaBurn!.ManaBurn, 6);

        var glaive = Production.GetUnit("e002");
        Assert.True(glaive.IsMechanical);
        Assert.Equal("mbounce", glaive.PrimaryAttack.WeaponKind);
        Assert.Equal(4, glaive.PrimaryAttack.TargetCount);
        Assert.Equal(0.3, glaive.PrimaryAttack.DamageLoss, 6);
        Assert.Equal(400, glaive.PrimaryAttack.FullDamageArea, 6);
    }

    [Fact]
    public void WithSlice_AllowsRaceScopedOverridesWithoutChangingOtherRace()
    {
        var human = Production.GetRaceSlice("人類");
        var nightElf = Production.GetRaceSlice("夜精靈");
        var nightElfRich = nightElf with { StartingGold = 12345 };
        var updated = Production.WithSlice(nightElfRich);
        Assert.Equal(12345, updated.GetRaceSlice("夜精靈").StartingGold);
        Assert.Equal(human.StartingGold, updated.GetRaceSlice("人類").StartingGold);
        Assert.Equal("夜精靈", updated.Slice.PlayerRace);

        var both = updated.WithSlice(human with { StartingGold = 54321 });
        Assert.Equal(54321, both.GetRaceSlice("人類").StartingGold);
        Assert.Equal(12345, both.GetRaceSlice("夜精靈").StartingGold);
    }

    [Fact]
    public void Assk_ChanceRoll_UsesDataAndAlwaysRuleKeepsRngStream()
    {
        var sim = NewSim();
        var stone = Production.GetUnit("e00B");
        var victim = new UnitState(9100, FactionId.Enemy, stone, BattleLane.Single, 700, 548);
        var results = new Dictionary<double, int>();
        for (var i = 0; i < 200; i++)
        {
            var value = CallResult<double>(sim, "ApplyWeaponFlatDamageRule", victim, 100.0);
            results[value] = results.GetValueOrDefault(value) + 1;
        }

        Assert.Contains(100.0, results.Keys);
        Assert.Contains(65.0, results.Keys);
        Assert.Equal(2, results.Count);
        Assert.InRange(results[65.0], 40, 160);

        var human = NewSim("人類", "人類");
        var alwaysDefinition = Production.GetUnit("hfoo") with
        {
            Abilities = UnitAbilityRules.Empty with
            {
                FlatDamage = new FlatDamageRule("A0DY", "Assk", 35, 15, Array.Empty<string>()),
            },
        };
        var alwaysVictim = new UnitState(9101, FactionId.Enemy, alwaysDefinition, BattleLane.Single, 700, 548);
        var rngBefore = human.RngState;
        Assert.Equal(65.0, CallResult<double>(human, "ApplyWeaponFlatDamageRule", alwaysVictim, 100.0), 6);
        Assert.Equal(rngBefore, human.RngState);
    }

    [Fact]
    public void Awar_ProcsFullAndHalfDamageAroundPrimaryTargetOnly()
    {
        var sim = NewSim();
        var giant = AddUnit(sim, Rich, "e00A", FactionId.Player, 700, instanceId: 9001);
        var primary = Human(FactionId.Enemy, 800, id: 9002);
        var full = Human(FactionId.Enemy, 890, id: 9003);
        var half = Human(FactionId.Enemy, 1030, id: 9004);
        var outside = Human(FactionId.Enemy, 1100, id: 9005);
        // A flying enemy sits inside the splash radius; Awar is ground-only.
        var flyer = AddUnit(sim, Rich, "h016", FactionId.Enemy, 890, instanceId: 9006);
        AddExisting(sim, primary);
        AddExisting(sim, full);
        AddExisting(sim, half);
        AddExisting(sim, outside);

        var fullHp = full.Hp;
        var halfHp = half.Hp;
        var outsideHp = outside.Hp;
        var flyerHp = flyer.Hp;
        var primaryHp = primary.Hp;
        var procced = false;
        for (var attempt = 0; attempt < 100 && !procced; attempt++)
        {
            CallVoid(sim, "ApplyAreaProcs", giant, primary);
            procced = full.Hp < fullHp;
        }

        Assert.True(procced, "Awar 25% proc did not trigger in 100 deterministic rolls.");
        var fullDamage = fullHp - full.Hp;
        var halfDamage = halfHp - half.Hp;
        Assert.True(fullDamage > 0);
        Assert.Equal(fullDamage * 0.5, halfDamage, 6);
        Assert.Equal(primaryHp, primary.Hp, 6);
        Assert.Equal(outsideHp, outside.Hp, 6);
        Assert.Equal(flyerHp, flyer.Hp, 6);
    }

    [Fact]
    public void Aroc_HitsNearestExtraTargetsUpToTargetCount()
    {
        var sim = NewSim();
        var ranger = AddUnit(sim, Rich, "e003", FactionId.Player, 500, instanceId: 9001);
        var primary = Human(FactionId.Enemy, 700, id: 9002);
        AddExisting(sim, primary);
        var extras = new List<UnitState>();
        for (var index = 0; index < 5; index++)
        {
            var extra = Human(FactionId.Enemy, 710 + index * 10, id: 9010 + index);
            extras.Add(extra);
            AddExisting(sim, extra);
        }

        var outside = Human(FactionId.Enemy, 1500, id: 9020);
        AddExisting(sim, outside);
        var hpBefore = extras.Select(unit => unit.Hp).ToArray();
        var outsideHp = outside.Hp;
        CallVoid(sim, "ApplyMultiTargetAttack", ranger, primary, ranger.Definition.PrimaryAttack);
        var damaged = extras.Where((unit, index) => unit.Hp < hpBefore[index]).ToArray();
        Assert.Equal(2, damaged.Length);
        Assert.True(extras[0].Hp < hpBefore[0]);
        Assert.True(extras[1].Hp < hpBefore[1]);
        Assert.Equal(hpBefore[2], extras[2].Hp, 6);
        Assert.Equal(hpBefore[3], extras[3].Hp, 6);
        Assert.Equal(hpBefore[4], extras[4].Hp, 6);
        Assert.Equal(outsideHp, outside.Hp, 6);
    }

    [Fact]
    public void Afbk_BurnsManaAndDealsMultipliedSpellDamage()
    {
        var sim = NewSim();
        var assassin = AddUnit(sim, Rich, "n020", FactionId.Player, 600, instanceId: 9001);
        var caster = AddUnit(sim, Rich, "e000", FactionId.Enemy, 900, instanceId: 9002, mana: 100);
        CallVoid(sim, "ApplyManaBurnOnHit", assassin, caster);
        Assert.Equal(40, caster.Mana, 6);
        var burnedDamage = caster.MaxHp - caster.Hp;
        Assert.True(burnedDamage > 0);

        var reference = AddUnit(sim, Rich, "e000", FactionId.Enemy, 900, instanceId: 9003);
        sim.ApplySpellDamage(assassin, reference, 60 * 2.2);
        Assert.Equal(reference.MaxHp - reference.Hp, burnedDamage, 6);

        var emptyMana = AddUnit(sim, Rich, "e000", FactionId.Enemy, 900, instanceId: 9004, mana: 0);
        CallVoid(sim, "ApplyManaBurnOnHit", assassin, emptyMana);
        Assert.Equal(emptyMana.MaxHp, emptyMana.Hp, 6);
        Assert.Equal(0, emptyMana.Mana, 6);
    }

    [Fact]
    public void Aven_AppliesSlowAndDot_ExcludesMechanicalAndScalesHero()
    {
        var sim = NewSim();
        var dryad = AddUnit(sim, Rich, "e00I", FactionId.Player, 600, instanceId: 9001);
        var organic = Human(FactionId.Enemy, 800, id: 9002);
        AddExisting(sim, organic);
        CallVoid(sim, "ApplyPoisonOnHit", dryad, organic);
        Assert.Equal(75, organic.VenomTicksRemaining);
        Assert.Equal(0.8, organic.VenomMoveSpeedFactor, 6);
        Assert.Equal(0.8, organic.VenomAttackSpeedFactor, 6);
        var status = Assert.Single(sim.GetStatuses(organic.InstanceId));
        Assert.Equal("venom:A0DH", status.StatusId);
        Assert.Equal(12, status.DamagePerTick, 6);
        Assert.Equal(75, status.TotalTicks);

        var mechanicalDefinition = Production.GetUnit("e002");
        var mechanical = AddUnit(sim, Rich, "e002", FactionId.Enemy, 800, instanceId: 9003);
        CallVoid(sim, "ApplyPoisonOnHit", dryad, mechanical);
        Assert.Equal(0, mechanical.VenomTicksRemaining);
        Assert.Equal(1.0, mechanical.VenomMoveSpeedFactor, 6);
        Assert.Empty(sim.GetStatuses(mechanical.InstanceId));

        var heroDefinition = Production.GetUnit("e001") with { IsHero = true };
        var hero = AddUnit(sim, Rich, "e001", FactionId.Enemy, 800, instanceId: 9004, definition: heroDefinition);
        CallVoid(sim, "ApplyPoisonOnHit", dryad, hero);
        Assert.Equal(19, hero.VenomTicksRemaining);

        Assert.True(mechanicalDefinition.IsMechanical);
    }

    [Fact]
    public void Adda_DeathBlastHitsNearbyGroundEnemiesOnly()
    {
        var sim = NewSim();
        var alpha = AddUnit(sim, Rich, "n02G", FactionId.Player, 700, instanceId: 9001);
        var near = Human(FactionId.Enemy, 1100, id: 9002);
        var far = Human(FactionId.Enemy, 1300, id: 9003);
        // A flying enemy inside the blast radius must be skipped.
        var flyer = AddUnit(sim, Rich, "h016", FactionId.Enemy, 1100, instanceId: 9004);
        AddExisting(sim, near);
        AddExisting(sim, far);
        var nearHp = near.Hp;
        var farHp = far.Hp;
        var flyerHp = flyer.Hp;

        sim.ApplySpellDamage(alpha, alpha, 100000);
        Assert.False(alpha.IsAlive);
        var damage = nearHp - near.Hp;
        Assert.True(damage > 0);
        var reference = Human(FactionId.Enemy, 1100, id: 9010);
        sim.ApplySpellDamage(alpha, reference, 650);
        Assert.Equal(reference.MaxHp - reference.Hp, damage, 6);
        Assert.Equal(farHp, far.Hp, 6);
        Assert.Equal(flyerHp, flyer.Hp, 6);
    }

    [Fact]
    public void WindWalk_RequiresFiftyMana_StealthsAndBackstabsOnFirstAttack()
    {
        var sim = NewSim();
        var definition = Production.GetUnit("n01Z");
        var rule = definition.Abilities.WindWalk!;
        var assassin = AddUnit(sim, Rich, "n01Z", FactionId.Player, 700, instanceId: 9001, mana: 40);
        CallVoid(sim, "TryWindWalk", assassin, rule);
        Assert.False(assassin.IsStealthed);
        Assert.Equal(40, assassin.Mana, 6);

        assassin.Mana = 70;
        CallVoid(sim, "TryWindWalk", assassin, rule);
        Assert.True(assassin.IsStealthed);
        Assert.Equal(20, assassin.Mana, 6);
        Assert.Equal(sim.Tick + 5000, assassin.StealthExpiresAtTick);

        // Move speed bonus applies while stealthed.
        var targetDefinition = Production.GetUnit("hfoo") with
        {
            Armor = 0,
            Abilities = UnitAbilityRules.Empty,
        };
        var plain = new UnitState(9002, FactionId.Player, definition, BattleLane.Single, 700, 548);
        var stealthed = new UnitState(9003, FactionId.Player, definition, BattleLane.Single, 700, 548);
        stealthed.Mana = 70;
        CallVoid(sim, "TryWindWalk", stealthed, rule);
        Assert.True(stealthed.IsStealthed);
        var stealthedTarget = new UnitState(9004, FactionId.Enemy, targetDefinition, BattleLane.Single, 750, 548);
        var plainTarget = new UnitState(9005, FactionId.Enemy, targetDefinition, BattleLane.Single, 750, 548);
        var simA = NewSim(seed: 55);
        var simB = NewSim(seed: 55);
        CallVoid(simA, "ApplyAttackToUnit", stealthed, stealthedTarget, definition.PrimaryAttack);
        CallVoid(simB, "ApplyAttackToUnit", plain, plainTarget, definition.PrimaryAttack);
        Assert.False(stealthed.IsStealthed);
        var stealthedDamage = stealthedTarget.MaxHp - stealthedTarget.Hp;
        var plainDamage = plainTarget.MaxHp - plainTarget.Hp;
        var expectedBackstab = 100 *
            CallResult<double>(simA, "UnitWeaponDamageScale", stealthed, stealthedTarget) *
            AbilityRules.DefenseWeaponFactor(targetDefinition.Abilities.Defense, definition.PrimaryAttack.Type) *
            Production.GetDamageMultiplier(definition.PrimaryAttack.Type, targetDefinition.ArmorType) *
            ArmorFormula.DamageFactor(targetDefinition.Armor);
        Assert.Equal(expectedBackstab, stealthedDamage - plainDamage, 6);
    }

    [Fact]
    public void ScriptedCast_A07P_RootsSingleTargetAndRespectsManaAndStealth()
    {
        var sim = NewSim();
        var druid = AddUnit(sim, Rich, "e007", FactionId.Player, 700, instanceId: 9001, mana: 125);
        var rule = Production.GetUnit("e007").ProductionAbilities.ScriptedCast!;
        var near = Human(FactionId.Enemy, 1000, id: 9002);
        var second = Human(FactionId.Enemy, 1010, id: 9003);
        var stealthed = Human(FactionId.Enemy, 900, id: 9004);
        stealthed.IsStealthed = true;
        var stealthedExpiry = 100000;
        stealthed.StealthExpiresAtTick = stealthedExpiry;
        AddExisting(sim, near);
        AddExisting(sim, second);
        AddExisting(sim, stealthed);

        druid.Mana = 69;
        CallVoid(sim, "TryScriptedCast", druid, rule);
        Assert.Equal(69, druid.Mana, 6);
        Assert.Equal(0, near.RootTicksRemaining);

        druid.Mana = 125;
        CallVoid(sim, "TryScriptedCast", druid, rule);
        Assert.Equal(55, druid.Mana, 6);
        Assert.Equal(350, druid.AbilityCooldownTicksRemaining);
        Assert.Equal(125, near.RootTicksRemaining);
        Assert.Equal(0, second.RootTicksRemaining);
        Assert.Equal(0, stealthed.RootTicksRemaining);
        var root = Assert.Single(sim.GetStatuses(near.InstanceId));
        Assert.Equal("root:BEer", root.StatusId);
        Assert.Equal(15, root.DamagePerTick, 6);
        Assert.Equal(125, root.TotalTicks);

        // Hero targets use the 1.25s hero duration (31 ticks, rounded away from zero).
        var heroSim = NewSim();
        var heroDruid = AddUnit(heroSim, Rich, "e007", FactionId.Player, 700, instanceId: 9001, mana: 125);
        var heroTarget = AddUnit(
            heroSim,
            Rich,
            "e001",
            FactionId.Enemy,
            1000,
            instanceId: 9002,
            definition: Production.GetUnit("e001") with { IsHero = true });
        // A07P lists nonhero in its targets: a hero-only field is not cast at,
        // and the failed cast consumes no mana or cooldown.
        CallVoid(heroSim, "TryScriptedCast", heroDruid, rule);
        Assert.Equal(0, heroTarget.RootTicksRemaining);
        Assert.Equal(125, heroDruid.Mana, 6);
        Assert.Equal(0, heroDruid.AbilityCooldownTicksRemaining);
        // Hero duration scaling itself (1.25s -> 31 ticks) is shared with AEer A0CF.
        CallVoid(heroSim, "ApplyEntanglingRoot", heroDruid, heroTarget, "A07A", "BEer", 15.0, 5.0, 1.25);
        Assert.Equal(31, heroTarget.RootTicksRemaining);
    }

    [Fact]
    public void ScriptedCast_A07R_RootsUpToThreeTargetsAroundPrimary()
    {
        var sim = NewSim();
        var elder = AddUnit(sim, Rich, "e00J", FactionId.Player, 700, instanceId: 9001, mana: 175);
        var rule = Production.GetUnit("e00J").ProductionAbilities.ScriptedCast!;
        var victims = new List<UnitState>();
        for (var index = 0; index < 5; index++)
        {
            var victim = Human(FactionId.Enemy, 1000 + index * 10, id: 9010 + index);
            victims.Add(victim);
            AddExisting(sim, victim);
        }

        var far = Human(FactionId.Enemy, 1400, id: 9020);
        AddExisting(sim, far);
        CallVoid(sim, "TryScriptedCast", elder, rule);
        Assert.Equal(105, elder.Mana, 6);
        Assert.Equal(250, elder.AbilityCooldownTicksRemaining);
        Assert.Equal(200, victims[0].RootTicksRemaining);
        Assert.Equal(200, victims[1].RootTicksRemaining);
        Assert.Equal(200, victims[2].RootTicksRemaining);
        Assert.Equal(0, victims[3].RootTicksRemaining);
        Assert.Equal(0, victims[4].RootTicksRemaining);
        Assert.Equal(0, far.RootTicksRemaining);
        var root = Assert.Single(sim.GetStatuses(victims[0].InstanceId));
        Assert.Equal("root:BEer", root.StatusId);
        Assert.Equal(35, root.DamagePerTick, 6);
    }

    [Fact]
    public void AutoHealTargeting_RespectsOrganicAndTargetTypes()
    {
        var rule = Production.GetUnit("e000").ProductionAbilities.AutoHeal!;
        var organic = Human(FactionId.Player, 700, id: 9001);
        Assert.True(BattleSimulation.AutoHealTargetAllowed(rule, organic));
        var mechanical = new UnitState(
            9002,
            FactionId.Player,
            Production.GetUnit("e002"),
            BattleLane.Single,
            700,
            548);
        Assert.False(BattleSimulation.AutoHealTargetAllowed(rule, mechanical));
        var flyingOrganic = new UnitState(
            9003,
            FactionId.Player,
            Production.GetUnit("e000"),
            BattleLane.Single,
            700,
            548);
        Assert.True(BattleSimulation.AutoHealTargetAllowed(rule, flyingOrganic));
    }

    [Fact]
    public void Msplash_DealsFullAndHalfSegmentDamage()
    {
        var sim = NewSim();
        var druid = AddUnit(sim, Rich, "e007", FactionId.Player, 700, instanceId: 9001);
        var primary = Human(FactionId.Enemy, 800, id: 9002);
        var full = Human(FactionId.Enemy, 820, id: 9003);
        var half = Human(FactionId.Enemy, 890, id: 9004);
        var outside = Human(FactionId.Enemy, 1000, id: 9005);
        AddExisting(sim, primary);
        AddExisting(sim, full);
        AddExisting(sim, half);
        AddExisting(sim, outside);
        var primaryHp = primary.Hp;
        var fullHp = full.Hp;
        var halfHp = half.Hp;
        var outsideHp = outside.Hp;
        CallVoid(sim, "ApplyAttackToUnit", druid, primary, druid.Definition.PrimaryAttack);
        var primaryDamage = primaryHp - primary.Hp;
        var fullDamage = fullHp - full.Hp;
        var halfDamage = halfHp - half.Hp;
        Assert.True(primaryDamage > 0);
        Assert.Equal(primaryDamage, fullDamage, 6);
        Assert.Equal(primaryDamage * 0.3, halfDamage, 6);
        Assert.Equal(outsideHp, outside.Hp, 6);
    }

    [Fact]
    public void BounceAttack_ChainsFourTargetsWithDecay()
    {
        var sim = NewSim();
        var thrower = AddUnit(sim, Rich, "e002", FactionId.Player, 200, instanceId: 9001);
        var primary = Human(FactionId.Enemy, 700, id: 9002);
        var bounce1 = Human(FactionId.Enemy, 800, id: 9003);
        var bounce2 = Human(FactionId.Enemy, 900, id: 9004);
        var bounce3 = Human(FactionId.Enemy, 1000, id: 9005);
        var untouched = Human(FactionId.Enemy, 1100, id: 9006);
        foreach (var unit in new[] { primary, bounce1, bounce2, bounce3, untouched })
        {
            AddExisting(sim, unit);
        }

        var hp = new[] { primary, bounce1, bounce2, bounce3, untouched }.Select(unit => unit.Hp).ToArray();
        CallVoid(sim, "ApplyAttackToUnit", thrower, primary, thrower.Definition.PrimaryAttack);
        var damage = new[] { primary, bounce1, bounce2, bounce3, untouched }
            .Select((unit, index) => hp[index] - unit.Hp)
            .ToArray();
        Assert.True(damage[0] > 0);
        Assert.Equal(damage[0] * 0.7, damage[1], 6);
        Assert.Equal(damage[0] * 0.49, damage[2], 6);
        Assert.Equal(damage[0] * 0.343, damage[3], 6);
        Assert.Equal(0, damage[4], 6);
    }

    [Fact]
    public void NightElfFoodCap_BlocksSecondLegendaryUntilFoodPurchase()
    {
        var sim = NewSim();
        var topZone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        var bottomZone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);
        Assert.True(sim.TryPlayerPlace(
            "h00S",
            topZone.X + topZone.Width * 0.3,
            topZone.Y + topZone.Height * 0.5,
            out var message), message);
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h03D", 0, out message), message);
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h03E", 0, out message), message);
        SimHarness.StepTicks(sim, 25);
        Assert.Equal("h03E", sim.Player.Slots[0]!.Definition.Id);
        Assert.Equal(1, sim.Player.FoodUsed);

        var shadowSlot = sim.Player.Slots.ToList().FindIndex(slot => slot is null);
        Assert.True(sim.TryPlayerPlace(
            "h07M",
            bottomZone.X + bottomZone.Width * 0.35,
            bottomZone.Y + bottomZone.Height * 0.5,
            out message), message);
        shadowSlot = sim.Player.Slots.ToList().FindIndex(slot => slot?.Definition.Id == "h07M");
        Assert.True(shadowSlot >= 0);
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h07L", shadowSlot, out message), message);
        SimHarness.StepTicks(sim, 25);
        Assert.False(sim.TryPlayerUpgrade("h028", shadowSlot, out message));
        Assert.Contains("食物", message);
        Assert.True(sim.TryPlayerBuyFoodIncrease(out var foodMessage), foodMessage);
        Assert.Equal(2, sim.Player.FoodCap);
        Assert.True(sim.TryPlayerUpgrade("h028", shadowSlot, out message), message);
        SimHarness.StepTicks(sim, 25);
        Assert.Equal("h028", sim.Player.Slots[shadowSlot]!.Definition.Id);
        Assert.Equal(2, sim.Player.FoodUsed);
    }

    [Fact]
    public void NightElfTechMode_ResearchesSharedChain()
    {
        var sim = NewSim(enableTechMode: true);
        Assert.True(sim.IsTechModeEnabled);
        Assert.Equal(0, sim.Player.TechLevel);
        Assert.Equal(0, sim.Enemy.TechLevel);
        var chain = sim.PlayerSlice.ProductionRules!.Technology.Chain;
        foreach (var step in chain)
        {
            var next = sim.GetNextTechUpgrade(sim.Player);
            Assert.NotNull(next);
            Assert.Equal(step.BuildingId, next!.BuildingId);
            Assert.True(sim.TryPlayerAdvanceTechnology(out var message), message);
            var guard = 0;
            while (sim.Player.TechStructure is { IsBusy: true } && guard++ < 2500)
            {
                sim.Step();
            }

            Assert.False(sim.Player.TechStructure!.IsBusy);
            Assert.True(sim.Player.TechLevel >= step.GrantsTechLevel);
        }

        Assert.Equal(3, sim.Player.TechLevel);
        Assert.Null(sim.GetNextTechUpgrade(sim.Player));
    }

    [Fact]
    public void NightElfNuclearAndVaultGating_MatchesRaceAvailability()
    {
        var nightElf = NewSim(enableNuclearMode: true);
        var topZone = nightElf.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        Assert.True(nightElf.TryPlayerPlace(
            "h06K",
            topZone.X + topZone.Width * 0.4,
            topZone.Y + topZone.Height * 0.5,
            out var nuclearMessage), nuclearMessage);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock - 1, nightElf.Player.NuclearLauncherStock);
        Assert.False(nightElf.TryPlayerPlace(
            "h012",
            topZone.X + topZone.Width * 0.7,
            topZone.Y + topZone.Height * 0.5,
            out var vaultMessage));
        Assert.False(string.IsNullOrWhiteSpace(vaultMessage));
        Assert.True(nightElf.IsNuclearModeEnabled);
        Assert.NotNull(nightElf.GetShopStock("I006"));

        var human = NewSim("人類", "夜精靈", enableNuclearMode: true);
        var humanTopZone = human.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        Assert.True(human.TryPlayerPlace(
            "h012",
            humanTopZone.X + humanTopZone.Width * 0.4,
            humanTopZone.Y + humanTopZone.Height * 0.5,
            out var humanVaultMessage), humanVaultMessage);
        Assert.True(human.TryPlayerPlace(
            "h06K",
            humanTopZone.X + humanTopZone.Width * 0.7,
            humanTopZone.Y + humanTopZone.Height * 0.5,
            out var humanNuclearMessage), humanNuclearMessage);

        var humanMirror = NewSim("人類", "人類");
        Assert.Equal(400, humanMirror.GetLumberRefund(Production.GetBuilding("h03E")));
        var nightElfMirror = NewSim();
        Assert.Equal(400, nightElfMirror.GetLumberRefund(Production.GetBuilding("h03E")));
        Assert.Equal(213, nightElfMirror.GetLumberRefund(Production.GetBuilding("h011")));
    }

    [Fact]
    public void CrossRaceBuildingsAreRejected_AndAiUsesNightElfPlan()
    {
        var nightElf = NewSim();
        Assert.Throws<ArgumentException>(() => nightElf.TryPlayerAction("h000", out _));
        Assert.Throws<ArgumentException>(() => nightElf.TryIssueAction(FactionId.Enemy, "h003", out _));

        var human = NewSim("人類", "人類");
        Assert.Throws<ArgumentException>(() => human.TryPlayerAction("h00S", out _));

        var aiSim = NewSim(enableAi: true);
        for (var tick = 0; tick < 2500 && aiSim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            aiSim.Step();
        }

        var enemyBuildings = aiSim.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.NotEmpty(enemyBuildings);
        Assert.All(enemyBuildings, id => Assert.Contains(id, NightElfBuildings));
        Assert.True(aiSim.Enemy.UnitsSpawned > 0, "Night Elf AI must spawn units from its own plan.");
        Assert.All(
            aiSim.Units.Where(unit => unit.Owner == FactionId.Enemy),
            unit => Assert.Equal("夜精靈", unit.Definition.Race));
    }

    [Theory]
    [InlineData("人類", "人類", "h000", "hfoo")]
    [InlineData("夜精靈", "夜精靈", "h00S", "e001")]
    [InlineData("夜精靈", "人類", "h00S", "hfoo")]
    [InlineData("人類", "夜精靈", "h000", "e001")]
    public void MatchupMatrix_M0ToM3_SpawnsBothRacesAndKeepsSlices(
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
