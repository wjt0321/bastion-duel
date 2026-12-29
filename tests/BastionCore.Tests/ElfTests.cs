using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Elf sixth-race coverage: slice contract (13 production lines, 3 functional
/// buildings), new ability parsing (AIva, Afae, Apsh, ANba, AIde, AIsb/AUsl,
/// Ahea healing wave, ANpa sun strike), the adopted unit mechanics and the
/// three functional buildings.
/// </summary>
public class ElfTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] ElfProductionBuildings =
    {
        "h09X", "h02S", "h00X",
        "h08X", "h08Y", "h02D",
        "h00T", "h03F",
        "h014", "h02Q",
        "h00V",
        "h070",
        "h06Y",
    };

    private static readonly string[] ElfFunctionalBuildings =
    {
        "h059", "h00Z", "h005",
    };

    private static readonly string[] ElfBuildings =
        ElfProductionBuildings.Concat(ElfFunctionalBuildings).ToArray();

    private static readonly Lazy<GameData> RichFixture = new(CreateRichFixture);

    private static GameData Rich => RichFixture.Value;

    private static GameData CreateRichFixture()
    {
        var human = Production.GetRaceSlice("人類");
        var elf = Production.GetRaceSlice("精靈");
        var humanRich = human with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = human.Castle with { MaxHp = 1000000 },
        };
        var elfRich = elf with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = elf.Castle with { MaxHp = 1000000 },
        };
        return Production.WithSlice(humanRich).WithSlice(elfRich);
    }

    private static BattleSimulation NewSim(
        string playerRace = "精靈",
        string enemyRace = "精靈",
        ulong seed = 17,
        bool enableAi = false) =>
        new(Rich, seed, enableAi, enableTechMode: false, enableNuclearMode: false, playerRace, enemyRace);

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

        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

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

    private static void SetTick(BattleSimulation sim, long tick)
    {
        typeof(BattleSimulation)
            .GetProperty("Tick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(sim, tick);
    }

    /// <summary>
    /// Neutral target: no armor, no abilities, no passives, high health and no
    /// movement, so only the mechanic under test changes its state.
    /// </summary>
    private static UnitDefinition TestUnit(bool flying = false, bool hero = false, int maxHp = 100000) =>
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

    /// <summary>
    /// Finds one seed whose first draws satisfy the predicate and one that
    /// does not, so chance-based tests stay deterministic and explicit.
    /// </summary>
    private static (ulong Success, ulong Failure) FindSeeds(Func<DeterministicRng, bool> succeeds)
    {
        ulong success = 0;
        ulong failure = 0;
        for (ulong seed = 1; seed <= 20000 && (success == 0 || failure == 0); seed++)
        {
            var rng = new DeterministicRng(seed);
            if (succeeds(rng))
            {
                if (success == 0)
                {
                    success = seed;
                }
            }
            else if (failure == 0)
            {
                failure = seed;
            }
        }

        Assert.True(success != 0 && failure != 0, "Could not find seeds for both outcomes.");
        return (success, failure);
    }

    [Fact]
    public void Slice_ElfHasSixteenBuildingsAndSharedRules()
    {
        var slice = Production.GetRaceSlice("精靈");
        Assert.Equal("bastionduel.production.race.v1", slice.Schema);
        Assert.Equal("精靈", slice.PlayerRace);
        Assert.Equal(ElfBuildings, slice.Buildings);
        Assert.Equal(16, slice.Buildings.Count);
        Assert.Contains("精靈", Production.RaceSlices.Keys);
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
        Assert.Equal("h08X", slice.AiPlan!.FallbackRootId);
        Assert.Equal(15, slice.AiPlan.RootPlan.Count);
        Assert.All(slice.AiPlan.RootPlan, id => Assert.True(
            slice.AiEconomy.OpeningBuildPool.Contains(id) || ElfFunctionalBuildings.Contains(id),
            $"Unexpected elf root plan entry: {id}"));
        Assert.Equal(7, slice.AiEconomy.OpeningBuildPool.Count);
        Assert.Equal(5, slice.AiEconomy.GrowthUpgradeIds.Count);
        Assert.Equal("h02D", Assert.Single(slice.AiEconomy.LateUpgradeIds));

        var rules = slice.ProductionRules!;
        Assert.Equal(13, rules.SpawnIntervalSecondsByBuildingId.Count);
        Assert.All(ElfProductionBuildings, id => Assert.True(rules.SpawnIntervalSecondsByBuildingId.ContainsKey(id), id));
        Assert.All(ElfFunctionalBuildings, id => Assert.False(rules.SpawnIntervalSecondsByBuildingId.ContainsKey(id), id));
        Assert.Equal(10, rules.SpawnIntervalSecondsByBuildingId["h08X"]);
        Assert.Equal(14, rules.SpawnIntervalSecondsByBuildingId["h02S"]);
        Assert.Equal(23, rules.SpawnIntervalSecondsByBuildingId["h00X"]);
        Assert.Equal(13, rules.SpawnIntervalSecondsByBuildingId["h08Y"]);
        Assert.Equal(23, rules.SpawnIntervalSecondsByBuildingId["h02D"]);
        Assert.Equal(0.4, rules.IncomeFactorByBuildingId["h08X"]);
        Assert.Equal(0.36, rules.IncomeFactorByBuildingId["h070"]);
        Assert.Equal(1.0, rules.LumberRefundFactorByBuildingId["h08X"]);
        Assert.Equal(0.75, rules.LumberRefundFactorByBuildingId["h070"]);
        Assert.Equal(1.0, rules.BuildingCombat["h00X"].HpRegenPerSecond);
        Assert.Equal(159, rules.BuildingCombat["h00X"].BountyGold);
        Assert.Equal(0.5, rules.BuildingCombat["h005"].HpRegenPerSecond);
        Assert.Equal(46, rules.BuildingCombat["h005"].BountyGold);
        Assert.Equal(16, rules.MaxAliveUnits);
        Assert.Empty(rules.ScriptedCasts);
        Assert.Null(rules.MechanicalRules);
        Assert.Null(rules.OrcRules);
        Assert.Null(rules.NorthRules);
        Assert.NotNull(rules.ElfRules);

        var elf = rules.ElfRules!;
        Assert.Equal(2, elf.HealingWaves.Count);
        Assert.Equal("A0A7", elf.HealingWaves[0].AbilityId);
        Assert.Equal(200, elf.HealingWaves[0].HealAmount);
        Assert.Equal(2, elf.HealingWaves[0].MaxTargets);
        Assert.Equal(0.4, elf.HealingWaves[0].ReductionPerBounce, 6);
        Assert.Equal(500, elf.HealingWaves[0].BounceRadius);
        Assert.Equal("A00X", elf.HealingWaves[1].AbilityId);
        Assert.Equal(900, elf.HealingWaves[1].HealAmount);
        Assert.Equal(6, elf.HealingWaves[1].MaxTargets);
        Assert.Equal(0.2, elf.HealingWaves[1].ReductionPerBounce, 6);
        Assert.Equal("A08V", elf.SunStrike.AbilityId);
        Assert.Equal(400, elf.SunStrike.Radius);
        Assert.Equal(4, elf.SunStrike.MaxTargets);
        Assert.Equal(350, elf.SunStrike.Damage);
        Assert.Equal(3, elf.SunStrike.StunSeconds);
        Assert.Equal(3, elf.SunStrike.HeroStunSeconds);
        Assert.Equal("h059", elf.GraceAura.BuildingId);
        Assert.Equal(15, elf.GraceAura.ChancePercent);
        Assert.Equal(2, elf.GraceAura.DelaySeconds);
        Assert.Equal(2, elf.GraceAura.MaxRolls);
        Assert.Equal("A07G", Assert.Single(elf.GraceAura.ExcludedAbilityIds));
        Assert.Equal("h00Z", elf.Sheep.BuildingId);
        Assert.Equal(12, elf.Sheep.CooldownSeconds);
        Assert.Equal(45, elf.Sheep.DurationSeconds);
        Assert.Equal(60, elf.Sheep.ResistChancePercent);
        Assert.Equal("n01T", Assert.Single(elf.Sheep.ResistUnitIds));
        Assert.Equal("A070", Assert.Single(elf.Sheep.ImmuneAbilityIds));
        Assert.Equal("h005", elf.Beam.BuildingId);
        Assert.Equal(3.5, elf.Beam.CooldownSeconds);
        Assert.Equal(160, elf.Beam.Damage);

        foreach (var id in ElfProductionBuildings)
        {
            var building = Production.GetBuilding(id);
            Assert.Equal("精靈", building.Race);
            Assert.NotNull(building.SpawnUnitId);
            Assert.Equal("精靈", Production.GetUnit(building.SpawnUnitId!).Race);
        }

        foreach (var id in ElfFunctionalBuildings)
        {
            var building = Production.GetBuilding(id);
            Assert.Equal("精靈", building.Race);
            Assert.Null(building.SpawnUnitId);
            Assert.Equal(0.24, rules.IncomeFactorByBuildingId[id], 6);
            Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId[id], 6);
            Assert.True(rules.BuildingCombat.ContainsKey(id), id);
        }

        Assert.True(Production.GetBuilding("h00X").IsLegendary);
        Assert.True(Production.GetBuilding("h02D").IsLegendary);
        Assert.True(Production.GetBuilding("h059").IsLegendary);
        Assert.False(Production.GetBuilding("h00Z").IsLegendary);
        Assert.Equal("h09X", Production.GetBuilding("h02S").PreviousBuildingId);
        Assert.Equal("h09X", Production.GetBuilding("h00X").PreviousBuildingId);
        Assert.Equal("h08X", Production.GetBuilding("h08Y").PreviousBuildingId);
        Assert.Equal("h08Y", Production.GetBuilding("h02D").PreviousBuildingId);
        Assert.Equal("h00T", Production.GetBuilding("h03F").PreviousBuildingId);
        Assert.Equal("h014", Production.GetBuilding("h02Q").PreviousBuildingId);
    }

    [Fact]
    public void Units_ElfAbilitiesResolveFromCanonicalRows()
    {
        var witch = Production.GetUnit("h07B");
        var witchWave = Assert.IsType<HealingWaveRule>(witch.ProductionAbilities.HealingWave);
        Assert.Null(witch.ProductionAbilities.AutoHeal);
        Assert.Equal("A0A7", witchWave.AbilityId);
        Assert.Equal(200, witchWave.HealAmount);
        Assert.Equal(2, witchWave.MaxTargets);
        Assert.Equal(0.4, witchWave.ReductionPerBounce, 6);
        Assert.Equal(500, witchWave.BounceRadius);
        Assert.Equal(12, witchWave.CooldownSeconds);
        Assert.Equal(50, witchWave.ManaCost);
        Assert.Equal(500, witchWave.Range);
        var witchChain = Assert.Single(witch.Abilities.OnAttackSpells);
        Assert.Equal("AOcl", witchChain.TriggeredCode);
        Assert.Equal("A0AA", witchChain.TriggeredAbilityId);
        Assert.Equal(25, witchChain.ChancePercent);
        Assert.Equal(150, witchChain.Damage);
        Assert.Equal(2, witchChain.MaxTargets);
        Assert.Equal(0.3, witchChain.DamageReductionPerJump!.Value, 6);

        var dreamWitch = Production.GetUnit("h02M");
        Assert.Equal("A0A7", dreamWitch.ProductionAbilities.HealingWave!.AbilityId);
        var sleep = Assert.Single(dreamWitch.Abilities.OnAttackSpells);
        Assert.Equal("AUsl", sleep.TriggeredCode);
        Assert.Equal("ACsl", sleep.TriggeredAbilityId);
        Assert.Equal(100, sleep.ChancePercent);
        Assert.Equal(0, sleep.Damage, 6);
        Assert.Equal(10, sleep.DurationSeconds);
        Assert.Equal(5, sleep.HeroDurationSeconds);
        Assert.Equal(6, sleep.CooldownSeconds);
        Assert.Equal(40, sleep.ManaCost);

        var wizard = Production.GetUnit("h00W");
        var wizardWave = Assert.IsType<HealingWaveRule>(wizard.ProductionAbilities.HealingWave);
        Assert.Equal("A00X", wizardWave.AbilityId);
        Assert.Equal(900, wizardWave.HealAmount);
        Assert.Equal(6, wizardWave.MaxTargets);
        Assert.Equal(0.2, wizardWave.ReductionPerBounce, 6);
        Assert.Equal(8, wizardWave.CooldownSeconds);
        Assert.Equal(70, wizardWave.ManaCost);
        var wizardChain = Assert.Single(wizard.Abilities.OnAttackSpells);
        Assert.Equal("A00L", wizardChain.TriggeredAbilityId);
        Assert.Equal(40, wizardChain.ChancePercent);
        Assert.Equal(230, wizardChain.Damage);
        Assert.Equal(7, wizardChain.MaxTargets);
        var fireball = Assert.Single(wizard.Abilities.Periodics);
        Assert.Equal("A010", fireball.AbilityId);
        Assert.Equal(700, fireball.MissileSpeed);
        Assert.Equal(0.3, wizard.Abilities.SpellResistance!.SpellDamageFactor, 6);
        Assert.Contains("A070", wizard.Abilities.ScriptMarkerAbilityIds);
        Assert.Contains("A013", wizard.Abilities.VisualOnlyAbilityIds);

        var bloodElf = Production.GetUnit("h00U");
        var lifesteal = Assert.IsType<LifestealRule>(bloodElf.Abilities.Lifesteal);
        Assert.Equal("S003", lifesteal.AbilityId);
        Assert.Equal(0.1, lifesteal.Fraction, 6);
        var faerieFire = Assert.IsType<FaerieFireRule>(bloodElf.Abilities.FaerieFire);
        Assert.Equal("A00W", faerieFire.AbilityId);
        Assert.Equal(6, faerieFire.ArmorReduction);
        Assert.Equal(6, faerieFire.CooldownSeconds);
        Assert.Equal(20, faerieFire.ManaCost);
        Assert.Equal(900, faerieFire.Range);
        Assert.Equal(30, faerieFire.DurationSeconds);
        Assert.Equal(7.5, faerieFire.HeroDurationSeconds);

        var phoenixCaller = Production.GetUnit("n02H");
        var mark = Assert.IsType<PhoenixMarkRule>(phoenixCaller.Abilities.PhoenixMark);
        Assert.Equal("A0EA", mark.AbilityId);
        Assert.Equal(30, mark.BonusDamage);
        Assert.Equal(1, mark.SummonCount);
        Assert.Equal(30, mark.DurationSeconds);
        Assert.Equal(8, mark.CooldownSeconds);
        Assert.Equal(40, mark.ManaCost);
        Assert.Equal(600, mark.Range);
        Assert.Equal("n028", mark.SummonUnitId);
        Assert.Contains("A0EC", phoenixCaller.Abilities.VisualOnlyAbilityIds);
        Assert.Contains("A070", phoenixCaller.Abilities.ScriptMarkerAbilityIds);
        var aura = Assert.IsType<ManaRegenAuraRule>(phoenixCaller.ProductionAbilities.ManaRegenAura);
        Assert.Equal(800, aura.Radius);
        Assert.Equal(0.25, aura.RegenBonusFraction, 6);

        var phaseElf = Production.GetUnit("n02U");
        var phaseShift = Assert.IsType<PhaseShiftRule>(phaseElf.Abilities.PhaseShift);
        Assert.Equal("Apsh", phaseShift.AbilityId);
        Assert.Equal(2, phaseShift.DurationSeconds);
        Assert.Equal(2, phaseShift.HeroDurationSeconds);
        Assert.Equal(6, phaseShift.CooldownSeconds);
        Assert.Equal(20, phaseShift.ManaCost);

        var dragonhawk = Production.GetUnit("n01Y");
        var sunStrike = Assert.IsType<SunStrikeRule>(dragonhawk.ProductionAbilities.SunStrike);
        Assert.Null(dragonhawk.ProductionAbilities.MagicBurst);
        Assert.Equal("A08V", sunStrike.AbilityId);
        Assert.Equal(20, sunStrike.CooldownSeconds);
        Assert.Equal(60, sunStrike.ManaCost);
        Assert.Equal(800, sunStrike.Range);
        Assert.Equal(400, sunStrike.Radius);
        Assert.Equal(4, sunStrike.MaxTargets);
        Assert.Equal(350, sunStrike.Damage);
        Assert.Equal(3, sunStrike.StunSeconds);
        Assert.Equal(3, sunStrike.HeroStunSeconds);
    }

    [Fact]
    public void Units_PhoenixSummonIsRegisteredFromRawPackValues()
    {
        var phoenix = Production.GetUnit("n028");
        Assert.Equal("鳳凰", phoenix.Name);
        Assert.Equal("精靈", phoenix.Race);
        Assert.Equal(850, phoenix.MaxHp);
        Assert.Equal(6, phoenix.Armor);
        Assert.Equal(ArmorType.None, phoenix.ArmorType);
        Assert.True(phoenix.IsFlying);
        Assert.True(phoenix.IsSapper);
        Assert.False(phoenix.IsMechanical);
        Assert.False(phoenix.IsLegendary);
        Assert.Equal(320, phoenix.MoveSpeed);
        Assert.Equal(5, phoenix.HpRegen);
        Assert.Equal(4, phoenix.BountyGold);
        var attack = phoenix.PrimaryAttack;
        Assert.Equal(AttackType.Chaos, attack.Type);
        Assert.Equal(1, attack.Dice);
        Assert.Equal(1, attack.Sides);
        Assert.Equal(64, attack.Plus);
        Assert.Equal(1.25, attack.CooldownSeconds);
        Assert.Equal(400, attack.Range);
        Assert.Equal("msplash", attack.WeaponKind);
        Assert.Equal(25, attack.FullDamageArea);
        Assert.Equal(66, attack.HalfDamageArea);
        Assert.Equal(125, attack.QuarterDamageArea);

        // Legendary units are the spawn units of p-flagged buildings.
        Assert.True(Production.GetUnit("h00W").IsLegendary);
        Assert.True(Production.GetUnit("n02H").IsLegendary);
        Assert.False(Production.GetUnit("h07B").IsLegendary);
        Assert.False(Production.GetUnit("n01Y").IsLegendary);
    }

    [Fact]
    public void HealingWave_HealsMostWoundedAllyThenBouncesToNearestUnhitAlly()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "h07B", FactionId.Player, 500, 9001, mana: 140);
        var hurt = AddUnit(sim, TestUnit(), FactionId.Player, 600, 9002);
        var bounce = AddUnit(sim, TestUnit(), FactionId.Player, 650, 9003);
        var other = AddUnit(sim, TestUnit(), FactionId.Player, 800, 9004);
        var far = AddUnit(sim, TestUnit(), FactionId.Player, 1200, 9005);
        hurt.Hp = 90000;
        bounce.Hp = 95000;
        other.Hp = 98000;
        far.Hp = 10000;
        var rule = Production.GetUnit("h07B").ProductionAbilities.HealingWave!;

        CallVoid(sim, "TryHealingWave", caster, rule);

        Assert.Equal(90, caster.Mana, 6);
        Assert.Equal(300, caster.HealingWaveReadyAtTick);
        Assert.Equal(90200, hurt.Hp, 6);
        Assert.Equal(95120, bounce.Hp, 6);
        Assert.Equal(98000, other.Hp, 6);
        Assert.Equal(10000, far.Hp, 6);
        Assert.Equal(2, sim.RecentAbilityFx.Count(e => e.Kind == AbilityFxKind.HealingWave));
    }

    [Fact]
    public void HealingWave_WizardBouncesSixTimesWithTwentyPercentFalloff()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "h00W", FactionId.Player, 300, 9001, mana: 150);
        var allies = new List<UnitState>();
        for (var index = 0; index < 7; index++)
        {
            var ally = AddUnit(sim, TestUnit(), FactionId.Player, 600 + index * 100, 9002 + index);
            ally.Hp = 10000;
            allies.Add(ally);
        }

        var rule = Production.GetUnit("h00W").ProductionAbilities.HealingWave!;
        CallVoid(sim, "TryHealingWave", caster, rule);

        var expected = new[] { 900, 720, 576, 460.8, 368.64, 294.912 };
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(10000 + expected[index], allies[index].Hp, 6);
        }

        Assert.Equal(10000, allies[6].Hp, 6);
        Assert.Equal(80, caster.Mana, 6);
        Assert.Equal(200, caster.HealingWaveReadyAtTick);
        Assert.Equal(6, sim.RecentAbilityFx.Count(e => e.Kind == AbilityFxKind.HealingWave));
    }

    [Fact]
    public void HealingWave_StaysReadyWithoutWoundedOrganicAllyOrMana()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "h07B", FactionId.Player, 500, 9001, mana: 140);
        var healthy = AddUnit(sim, TestUnit(), FactionId.Player, 600, 9002);
        var rule = Production.GetUnit("h07B").ProductionAbilities.HealingWave!;

        CallVoid(sim, "TryHealingWave", caster, rule);
        Assert.Equal(140, caster.Mana, 6);
        Assert.Equal(0, caster.HealingWaveReadyAtTick);
        Assert.Empty(sim.RecentAbilityFx);

        // The only wounded ally is mechanical: Ahea targets organic units only.
        var ballista = AddUnit(sim, "e005", FactionId.Player, 650, 9003);
        ballista.Hp = 100;
        CallVoid(sim, "TryHealingWave", caster, rule);
        Assert.Equal(140, caster.Mana, 6);
        Assert.Equal(0, caster.HealingWaveReadyAtTick);
        Assert.Equal(100, ballista.Hp, 6);

        healthy.Hp = 50000;
        caster.Mana = 49;
        CallVoid(sim, "TryHealingWave", caster, rule);
        Assert.Equal(49, caster.Mana, 6);
        Assert.Equal(50000, healthy.Hp, 6);

        caster.Mana = 50;
        CallVoid(sim, "TryHealingWave", caster, rule);
        Assert.Equal(0, caster.Mana, 6);
        Assert.Equal(50200, healthy.Hp, 6);
        // The bounce skips the mechanical ally and lands on the (full-health) caster.
        Assert.Equal(100, ballista.Hp, 6);
    }

    [Fact]
    public void SunStrike_HitsFourFlyingNonMechanicalEnemiesAroundTheCastTarget()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n01Y", FactionId.Player, 500, 9001, mana: 80);
        var flyers = new List<UnitState>();
        for (var index = 0; index < 6; index++)
        {
            flyers.Add(AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 600 + index * 100, 9002 + index));
        }

        var ground = AddUnit(sim, TestUnit(), FactionId.Enemy, 650, 9010);
        var mechanicalFlyer = AddUnit(
            sim,
            TestUnit(flying: true) with { IsMechanical = true },
            FactionId.Enemy,
            620,
            9011);
        var rule = Production.GetUnit("n01Y").ProductionAbilities.SunStrike!;

        CallVoid(sim, "TrySunStrike", caster, rule);

        var expected = SpellDamageAgainst(rule.Damage, flyers[0].Definition);
        for (var index = 0; index < 4; index++)
        {
            Assert.Equal(100000 - expected, flyers[index].Hp, 6);
            Assert.Equal(75, flyers[index].StunTicksRemaining);
        }

        Assert.Equal(100000, flyers[4].Hp, 6);
        Assert.Equal(0, flyers[4].StunTicksRemaining);
        Assert.Equal(100000, flyers[5].Hp, 6);
        Assert.Equal(100000, ground.Hp, 6);
        Assert.Equal(100000, mechanicalFlyer.Hp, 6);
        Assert.Equal(20, caster.Mana, 6);
        Assert.Equal(500, caster.SunStrikeReadyAtTick);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.SunStrike);
        Assert.Equal(flyers[0].InstanceId, fx.TargetInstanceId);
        Assert.Equal(400, fx.Radius);
    }

    [Fact]
    public void SunStrike_StaysReadyWithoutFlyingEnemyInRange()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "n01Y", FactionId.Player, 500, 9001, mana: 80);
        var ground = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        var farFlyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 1400, 9003);
        var rule = Production.GetUnit("n01Y").ProductionAbilities.SunStrike!;

        CallVoid(sim, "TrySunStrike", caster, rule);

        Assert.Equal(80, caster.Mana, 6);
        Assert.Equal(0, caster.SunStrikeReadyAtTick);
        Assert.Equal(100000, ground.Hp, 6);
        Assert.Equal(100000, farFlyer.Hp, 6);
        Assert.Empty(sim.RecentAbilityFx);
    }

    [Fact]
    public void FaerieFire_ReducesArmorOfNearestUnmarkedEnemyAndDoesNotStack()
    {
        var sim = NewSim();
        var caster = AddUnit(sim, "h00U", FactionId.Player, 500, 9001, mana: 120);
        var near = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        var far = AddUnit(sim, TestUnit(), FactionId.Enemy, 800, 9003);
        var hero = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 900, 9004);
        var rule = Production.GetUnit("h00U").Abilities.FaerieFire!;
        var before = CallResult<double>(sim, "ArmorFactorFor", near);

        CallVoid(sim, "TryFaerieFire", caster, rule);

        Assert.Equal(100, caster.Mana, 6);
        Assert.Equal(150, caster.FaerieFireReadyAtTick);
        Assert.True(sim.HasFaerieFire(near));
        Assert.False(sim.HasFaerieFire(far));
        Assert.Equal(750, near.FaerieFireTicksRemaining);
        Assert.Equal(6, near.FaerieFireArmorReduction, 6);
        var after = CallResult<double>(sim, "ArmorFactorFor", near);
        Assert.Equal(ArmorFormula.DamageFactor(-6), after, 6);
        Assert.True(after > before);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.FaerieFire);

        // Ready again: the marked unit is skipped, so the next unmarked enemy
        // takes the debuff. A hero keeps it for 7.5 s instead of 30 s.
        SetTick(sim, 150);
        CallVoid(sim, "TryFaerieFire", caster, rule);
        Assert.Equal(80, caster.Mana, 6);
        Assert.Equal(750, near.FaerieFireTicksRemaining);
        Assert.Equal(750, far.FaerieFireTicksRemaining);

        SetTick(sim, 300);
        CallVoid(sim, "TryFaerieFire", caster, rule);
        Assert.Equal(60, caster.Mana, 6);
        Assert.Equal(188, hero.FaerieFireTicksRemaining);
    }

    [Fact]
    public void Sleep_AppliesOnAttackWithCooldownAndWakesOnDamage()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "h02M", FactionId.Player, 500, 9001, mana: 180);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var hero = AddUnit(sim, TestUnit(hero: true), FactionId.Enemy, 950, 9003);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };

        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);
        Assert.True(sim.IsAsleep(target));
        Assert.Equal(250, target.SleepTicksRemaining);
        Assert.Equal(140, attacker.Mana, 6);
        Assert.Equal(150, attacker.SleepReadyAtTick);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.Sleep);

        // A second attack in the same tick is inside the 6 s sleep cooldown.
        CallVoid(sim, "ApplyAttackToUnit", attacker, hero, attack);
        Assert.False(sim.IsAsleep(hero));
        Assert.Equal(140, attacker.Mana, 6);

        SetTick(sim, 150);
        CallVoid(sim, "ApplyAttackToUnit", attacker, hero, attack);
        Assert.True(sim.IsAsleep(hero));
        Assert.Equal(125, hero.SleepTicksRemaining);
        Assert.Equal(100, attacker.Mana, 6);

        // Any damage instance wakes the sleeper.
        sim.ApplySpellDamage(attacker, target, 10);
        Assert.False(sim.IsAsleep(target));
    }

    [Fact]
    public void Sleep_StopsMovementUntilItExpires()
    {
        var sim = NewSim();
        var sleeper = AddUnit(sim, "n006", FactionId.Enemy, 1200, 9001);
        sleeper.SleepTicksRemaining = 250;
        var startX = sleeper.X;

        SimHarness.StepTicks(sim, 50);
        Assert.Equal(startX, sleeper.X, 6);
        Assert.True(sim.IsAsleep(sleeper));

        SimHarness.StepTicks(sim, 210);
        Assert.False(sim.IsAsleep(sleeper));
        Assert.True(sleeper.X < startX);
    }

    [Fact]
    public void Lifesteal_HealsTenPercentOfThePrimaryWeaponHit()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "h00U", FactionId.Player, 500, 9001);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        attacker.Hp = attacker.MaxHp - 100;
        var hpBefore = attacker.Hp;
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 100, WeaponKind = "normal" };
        var expected = 100 * CallResult<double>(sim, "UnitWeaponDamageScale", attacker, target) * Production.Damage.GetMultiplier(attack.Type, target.Definition.ArmorType);

        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);

        Assert.Equal(100000 - expected, target.Hp, 6);
        Assert.Equal(hpBefore + expected * 0.1, attacker.Hp, 6);

        // Spell damage never feeds lifesteal.
        var hpAfterHit = attacker.Hp;
        sim.ApplySpellDamage(attacker, target, 100);
        Assert.Equal(hpAfterHit, attacker.Hp, 6);
    }

    [Fact]
    public void PhoenixMark_AddsWeaponDamageAndMarksTheTarget()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "n02H", FactionId.Player, 500, 9001, mana: 160);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };
        var expected = 30 * CallResult<double>(sim, "UnitWeaponDamageScale", attacker, target) * Production.Damage.GetMultiplier(attack.Type, target.Definition.ArmorType);

        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);

        Assert.Equal(100000 - expected, target.Hp, 6);
        Assert.Equal(120, attacker.Mana, 6);
        Assert.Equal(200, attacker.PhoenixMarkReadyAtTick);
        Assert.True(sim.HasPhoenixMark(target));
        Assert.Equal(750, target.PhoenixMarkTicksRemaining);
        Assert.Equal(FactionId.Player, target.PhoenixMarkOwner);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.PhoenixMark);
    }

    [Fact]
    public void PhoenixMark_IgnoresAirLegendaryAndMechanicalTargets()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "n02H", FactionId.Player, 500, 9001, mana: 160);
        var air = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 900, 9002);
        var legendary = AddUnit(sim, "h00W", FactionId.Enemy, 900, 9003);
        var mechanical = AddUnit(
            sim,
            TestUnit() with { IsMechanical = true },
            FactionId.Enemy,
            900,
            9004);
        Assert.True(legendary.Definition.IsLegendary);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };

        foreach (var target in new[] { air, legendary, mechanical })
        {
            CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);
            Assert.False(sim.HasPhoenixMark(target));
        }

        Assert.Equal(160, attacker.Mana, 6);
        Assert.Equal(0, attacker.PhoenixMarkReadyAtTick);
    }

    [Fact]
    public void PhoenixMark_AppliesAtFullWeaponRangeBeyondTheAbilityRange()
    {
        // The ability row says range 600 while the weapon reaches 650. A landed
        // attack marks its target: gating on the ability range would make every
        // shot from maximum range silently skip the mark.
        var sim = NewSim();
        var attacker = AddUnit(sim, "n02H", FactionId.Player, 500, 9001, mana: 160);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 500 + 640, 9002);
        Assert.True(attacker.Definition.PrimaryAttack.Range > 600);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };

        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);

        Assert.True(sim.HasPhoenixMark(target));
        Assert.Equal(120, attacker.Mana, 6);
    }

    [Fact]
    public void PhoenixMark_SummonsPhoenixAtTheDeadTargetsPosition()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "n02H", FactionId.Player, 500, 9001, mana: 160);
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };
        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);
        Assert.True(sim.HasPhoenixMark(target));

        sim.ApplySpellDamage(attacker, target, 1000000);
        Assert.False(target.IsAlive);
        // The summon is queued during the death and resolved by the next elf update.
        Assert.DoesNotContain(sim.Units, unit => unit.Definition.Id == "n028");

        CallVoid(sim, "UpdateElfAbilities");

        var phoenix = Assert.Single(sim.Units, unit => unit.Definition.Id == "n028");
        Assert.Equal(FactionId.Player, phoenix.Owner);
        Assert.Equal(target.X, phoenix.X, 6);
        Assert.Equal(target.Y, phoenix.Y, 6);
        Assert.Equal(850, phoenix.Definition.MaxHp);
        Assert.True(phoenix.IsSpawnProtected);
    }

    [Fact]
    public void PhoenixMark_ObeysTheFieldCap()
    {
        var sim = NewSim();
        var attacker = AddUnit(sim, "n02H", FactionId.Player, 500, 9001, mana: 160);
        // The marker plus 15 archers fill the 16-unit field cap.
        for (var index = 0; index < 15; index++)
        {
            AddUnit(sim, "n022", FactionId.Player, 300 + index, 9100 + index);
        }

        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var attack = attacker.Definition.PrimaryAttack with { Dice = 0, Plus = 0 };
        CallVoid(sim, "ApplyAttackToUnit", attacker, target, attack);
        sim.ApplySpellDamage(attacker, target, 1000000);

        CallVoid(sim, "UpdateElfAbilities");

        Assert.Equal(16, sim.GetAliveUnitCount(FactionId.Player));
        Assert.DoesNotContain(sim.Units, unit => unit.Definition.Id == "n028");
    }

    [Fact]
    public void PhaseShift_NegatesTheTriggeringDamageAndExpires()
    {
        var sim = NewSim();
        var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        var unit = AddUnit(sim, "n02U", FactionId.Player, 500, 9001, mana: 80);
        var full = unit.Hp;

        sim.ApplySpellDamage(enemy, unit, 100);
        Assert.Equal(full, unit.Hp, 6);
        Assert.True(sim.IsPhaseShifted(unit));
        Assert.Equal(60, unit.Mana, 6);
        Assert.Equal(50, unit.PhaseShiftExpiresAtTick);
        Assert.Equal(150, unit.PhaseShiftReadyAtTick);
        Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.PhaseShift);

        sim.ApplySpellDamage(enemy, unit, 100);
        Assert.Equal(full, unit.Hp, 6);

        // Out of phase at tick 50, still inside the 6 s cooldown: damage lands.
        SetTick(sim, 50);
        Assert.False(sim.IsPhaseShifted(unit));
        sim.ApplySpellDamage(enemy, unit, 100);
        Assert.True(unit.Hp < full);
        Assert.False(sim.IsPhaseShifted(unit));

        SetTick(sim, 150);
        sim.ApplySpellDamage(enemy, unit, 100);
        Assert.True(sim.IsPhaseShifted(unit));
        Assert.Equal(40, unit.Mana, 6);
    }

    [Fact]
    public void PhaseShift_DoesNotTriggerWithoutMana()
    {
        var sim = NewSim();
        var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 700, 9002);
        var unit = AddUnit(sim, "n02U", FactionId.Player, 500, 9001, mana: 10);
        var full = unit.Hp;

        sim.ApplySpellDamage(enemy, unit, 100);

        Assert.False(sim.IsPhaseShifted(unit));
        Assert.True(unit.Hp < full);
        Assert.Equal(10, unit.Mana, 6);
    }

    [Fact]
    public void PhaseShift_PhasedUnitNeitherAttacksNorCanBeTargeted()
    {
        var sim = NewSim();
        var unit = AddUnit(sim, "n02U", FactionId.Player, 500, 9001, mana: 80);
        var foe = AddUnit(sim, TestUnit(), FactionId.Enemy, 560, 9002);
        unit.PhaseShiftExpiresAtTick = 50;
        var startX = unit.X;
        var foeHp = foe.Hp;

        CallVoid(sim, "UpdateUnits");

        Assert.True(sim.IsPhaseShifted(unit));
        Assert.Equal(startX, unit.X, 6);
        Assert.Equal(foeHp, foe.Hp, 6);
        Assert.Empty(sim.StepDamageEvents);
    }

    [Fact]
    public void ElfAutoCasts_SkipIncapacitatedCasters()
    {
        foreach (var state in new[] { "sleep", "sheep", "stun" })
        {
            var sim = NewSim();
            var caster = AddUnit(sim, "h07B", FactionId.Player, 500, 9001, mana: 140);
            var ally = AddUnit(sim, TestUnit(), FactionId.Player, 600, 9002);
            ally.Hp = 50000;
            switch (state)
            {
                case "sleep":
                    caster.SleepTicksRemaining = 100;
                    break;
                case "sheep":
                    caster.SheepTicksRemaining = 100;
                    break;
                default:
                    caster.StunTicksRemaining = 100;
                    break;
            }

            CallVoid(sim, "UpdateElfAbilities");
            Assert.Equal(50000, ally.Hp, 6);
            Assert.Equal(140, caster.Mana, 6);
        }

        var free = NewSim();
        var freeCaster = AddUnit(free, "h07B", FactionId.Player, 500, 9001, mana: 140);
        var freeAlly = AddUnit(free, TestUnit(), FactionId.Player, 600, 9002);
        freeAlly.Hp = 50000;
        CallVoid(free, "UpdateElfAbilities");
        Assert.Equal(50200, freeAlly.Hp, 6);
        Assert.Equal(90, freeCaster.Mana, 6);
    }

    [Fact]
    public void GraceAura_RevivesInPlaceAfterDelayWhenTheRollSucceeds()
    {
        var (successSeed, failureSeed) = FindSeeds(rng => rng.NextInt(1, 100) <= 15);

        foreach (var (seed, expectRevive) in new[] { (successSeed, true), (failureSeed, false) })
        {
            var sim = NewSim(seed: seed);
            AddBuilding(sim, FactionId.Player, "h059");
            var enemy = AddUnit(sim, TestUnit(), FactionId.Enemy, 1500, 9001);
            var victim = AddUnit(sim, "n022", FactionId.Player, 800, 9002);
            sim.ApplySpellDamage(enemy, victim, 1000000);
            Assert.False(victim.IsAlive);

            SetTick(sim, 49);
            CallVoid(sim, "UpdateElfAbilities");
            Assert.DoesNotContain(sim.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);

            SetTick(sim, 50);
            CallVoid(sim, "UpdateElfAbilities");
            var survivors = sim.Units.Where(unit => unit.Owner == FactionId.Player && unit.IsAlive).ToArray();
            if (!expectRevive)
            {
                Assert.Empty(survivors);
                Assert.Equal(0, sim.Player.UnitsRevived);
                continue;
            }

            var revived = Assert.Single(survivors);
            Assert.Equal("n022", revived.Definition.Id);
            Assert.Equal(800, revived.X, 6);
            Assert.Equal(revived.MaxHp, revived.Hp, 6);
            Assert.Equal(1, sim.Player.UnitsRevived);
            Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.GraceRevive);
        }
    }

    [Fact]
    public void GraceAura_NeedsACompletedTempleAndSkipsExcludedUnits()
    {
        var (successSeed, _) = FindSeeds(rng => rng.NextInt(1, 100) <= 15);

        // No temple: nothing is queued.
        var noTemple = NewSim(seed: successSeed);
        var noTempleEnemy = AddUnit(noTemple, TestUnit(), FactionId.Enemy, 1500, 9001);
        var noTempleVictim = AddUnit(noTemple, "n022", FactionId.Player, 800, 9002);
        noTemple.ApplySpellDamage(noTempleEnemy, noTempleVictim, 1000000);
        SetTick(noTemple, 50);
        CallVoid(noTemple, "UpdateElfAbilities");
        Assert.DoesNotContain(noTemple.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);

        // A temple under construction does not count.
        var constructing = NewSim(seed: successSeed);
        AddBuilding(constructing, FactionId.Player, "h059").IsUnderConstruction = true;
        var constructingEnemy = AddUnit(constructing, TestUnit(), FactionId.Enemy, 1500, 9001);
        var constructingVictim = AddUnit(constructing, "n022", FactionId.Player, 800, 9002);
        constructing.ApplySpellDamage(constructingEnemy, constructingVictim, 1000000);
        SetTick(constructing, 50);
        CallVoid(constructing, "UpdateElfAbilities");
        Assert.DoesNotContain(constructing.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);

        // A07G carriers are never revivable.
        var excluded = NewSim(seed: successSeed);
        AddBuilding(excluded, FactionId.Player, "h059");
        var excludedEnemy = AddUnit(excluded, TestUnit(), FactionId.Enemy, 1500, 9001);
        var hydra = AddUnit(excluded, "n01P", FactionId.Player, 800, 9002);
        Assert.Contains("A07G", hydra.Definition.AbilityIds);
        excluded.ApplySpellDamage(excludedEnemy, hydra, 1000000);
        SetTick(excluded, 50);
        CallVoid(excluded, "UpdateElfAbilities");
        Assert.DoesNotContain(excluded.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);
    }

    [Fact]
    public void GraceAura_SecondTempleAddsASecondRoll()
    {
        // Succeeds only on the second roll.
        var (secondRollSeed, _) = FindSeeds(rng =>
        {
            var first = rng.NextInt(1, 100);
            var second = rng.NextInt(1, 100);
            return first > 15 && second <= 15;
        });

        var oneTemple = NewSim(seed: secondRollSeed);
        AddBuilding(oneTemple, FactionId.Player, "h059");
        var oneTempleEnemy = AddUnit(oneTemple, TestUnit(), FactionId.Enemy, 1500, 9001);
        var oneTempleVictim = AddUnit(oneTemple, "n022", FactionId.Player, 800, 9002);
        oneTemple.ApplySpellDamage(oneTempleEnemy, oneTempleVictim, 1000000);
        SetTick(oneTemple, 50);
        CallVoid(oneTemple, "UpdateElfAbilities");
        Assert.DoesNotContain(oneTemple.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);

        var twoTemples = NewSim(seed: secondRollSeed);
        AddBuilding(twoTemples, FactionId.Player, "h059", slotIndex: 0);
        AddBuilding(twoTemples, FactionId.Player, "h059", slotIndex: 1);
        var twoTemplesEnemy = AddUnit(twoTemples, TestUnit(), FactionId.Enemy, 1500, 9001);
        var twoTemplesVictim = AddUnit(twoTemples, "n022", FactionId.Player, 800, 9002);
        twoTemples.ApplySpellDamage(twoTemplesEnemy, twoTemplesVictim, 1000000);
        SetTick(twoTemples, 50);
        CallVoid(twoTemples, "UpdateElfAbilities");
        Assert.Single(twoTemples.Units, unit => unit.Owner == FactionId.Player && unit.IsAlive);
        Assert.Equal(1, twoTemples.Player.UnitsRevived);
    }

    [Fact]
    public void Sheep_TurnsOneRandomEnemyIntoASheepAndRespectsImmunity()
    {
        var sim = NewSim();
        var house = AddBuilding(sim, FactionId.Player, "h00Z");
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 1200, 9001);

        CallVoid(sim, "UpdateElfFunctionalBuilding", house);

        Assert.True(sim.IsSheeped(target));
        Assert.Equal(1125, target.SheepTicksRemaining);
        Assert.Equal(300, house.AttackCooldownTicksRemaining);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.Sheep);
        Assert.Equal("h00Z", fx.SourceUnitId);
        Assert.Equal(target.InstanceId, fx.TargetInstanceId);

        // On cooldown: a second enemy is untouched.
        var second = AddUnit(sim, TestUnit(), FactionId.Enemy, 1300, 9002);
        CallVoid(sim, "UpdateElfFunctionalBuilding", house);
        Assert.False(sim.IsSheeped(second));

        // A070 carriers are immune; the cooldown is still spent.
        var immuneSim = NewSim();
        var immuneHouse = AddBuilding(immuneSim, FactionId.Player, "h00Z");
        var immune = AddUnit(immuneSim, "h00W", FactionId.Enemy, 1200, 9001);
        Assert.Contains("A070", immune.Definition.AbilityIds);
        CallVoid(immuneSim, "UpdateElfFunctionalBuilding", immuneHouse);
        Assert.False(immuneSim.IsSheeped(immune));
        Assert.Equal(300, immuneHouse.AttackCooldownTicksRemaining);

        // No enemy at all: the building stays ready.
        var idleSim = NewSim();
        var idleHouse = AddBuilding(idleSim, FactionId.Player, "h00Z");
        CallVoid(idleSim, "UpdateElfFunctionalBuilding", idleHouse);
        Assert.Equal(0, idleHouse.AttackCooldownTicksRemaining);
    }

    [Fact]
    public void Sheep_ResistsSixtyPercentOnTheResistUnit()
    {
        // One candidate: the selection draw (index 0 of 1) precedes the resist roll.
        var (sheepSeed, resistSeed) = FindSeeds(rng =>
        {
            rng.NextInt(0, 0);
            return rng.NextInt(1, 100) > 60;
        });

        foreach (var (seed, expectSheep) in new[] { (sheepSeed, true), (resistSeed, false) })
        {
            var sim = NewSim(seed: seed);
            var house = AddBuilding(sim, FactionId.Player, "h00Z");
            var target = AddUnit(sim, "n01T", FactionId.Enemy, 1200, 9001);

            CallVoid(sim, "UpdateElfFunctionalBuilding", house);

            Assert.Equal(expectSheep, sim.IsSheeped(target));
            Assert.Equal(300, house.AttackCooldownTicksRemaining);
        }
    }

    [Fact]
    public void Sheep_StopsMovementUntilItExpires()
    {
        var sim = NewSim();
        var sheep = AddUnit(sim, "n006", FactionId.Enemy, 1200, 9001);
        sheep.SheepTicksRemaining = 100;
        var startX = sheep.X;

        SimHarness.StepTicks(sim, 50);
        Assert.Equal(startX, sheep.X, 6);
        Assert.True(sim.IsSheeped(sheep));

        // A sheep can still be damaged.
        var enemy = AddUnit(sim, TestUnit(), FactionId.Player, 1000, 9002);
        sim.ApplySpellDamage(enemy, sheep, 10);
        Assert.True(sheep.Hp < sheep.MaxHp);
        Assert.True(sim.IsSheeped(sheep));

        SimHarness.StepTicks(sim, 60);
        Assert.False(sim.IsSheeped(sheep));
        Assert.True(sheep.X < startX);
    }

    [Fact]
    public void Beam_HitsOneRandomEnemyEveryCooldown()
    {
        var sim = NewSim();
        var tower = AddBuilding(sim, FactionId.Player, "h005");
        var target = AddUnit(sim, TestUnit(), FactionId.Enemy, 1500, 9001);
        var expected = SpellDamageAgainst(160, target.Definition);

        CallVoid(sim, "UpdateElfFunctionalBuilding", tower);

        Assert.Equal(100000 - expected, target.Hp, 6);
        Assert.Equal(88, tower.AttackCooldownTicksRemaining);
        var fx = Assert.Single(sim.RecentAbilityFx, e => e.Kind == AbilityFxKind.Beam);
        Assert.Equal("h005", fx.SourceUnitId);

        // On cooldown: no second hit.
        CallVoid(sim, "UpdateElfFunctionalBuilding", tower);
        Assert.Equal(100000 - expected, target.Hp, 6);

        // No enemy at all: the tower stays ready.
        var idleSim = NewSim();
        var idleTower = AddBuilding(idleSim, FactionId.Player, "h005");
        CallVoid(idleSim, "UpdateElfFunctionalBuilding", idleTower);
        Assert.Equal(0, idleTower.AttackCooldownTicksRemaining);
    }

    [Fact]
    public void PhoenixStrike_A0EEHitsAGroundEnemyInRangeOnCooldown()
    {
        var sim = NewSim();
        var caller = AddUnit(sim, "n02H", FactionId.Player, 500, 9001);
        var ground = AddUnit(sim, TestUnit(), FactionId.Enemy, 900, 9002);
        var flyer = AddUnit(sim, TestUnit(flying: true), FactionId.Enemy, 950, 9003);
        var rocket = Assert.Single(caller.Definition.Abilities.AntiAirRockets);
        Assert.Equal("A0EE", rocket.AbilityId);
        var expected = SpellDamageAgainst(rocket.Damage, ground.Definition);

        CallVoid(sim, "UpdateAntiAirRockets", caller);

        Assert.Equal(100000 - expected, ground.Hp, 6);
        Assert.Equal(100000, flyer.Hp, 6);
        Assert.Equal(150, caller.AntiAirRocketCooldownTicks![0]);

        // On cooldown: no second hit.
        CallVoid(sim, "UpdateAntiAirRockets", caller);
        Assert.Equal(100000 - expected, ground.Hp, 6);
    }

    [Fact]
    public void AiSmoke_ElfMirrorIsDeterministicAndSpawnsUnits()
    {
        BattleSimulation Create() => new(
            Production,
            seed: 99,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: "精靈",
            enemyRace: "精靈");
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
        Assert.Equal(first.RngState, second.RngState);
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
        Assert.All(builtIds, id => Assert.Contains(id, ElfBuildings));
        Assert.Contains(first.Units, unit => unit.Owner == FactionId.Enemy && unit.Definition.Race == "精靈");
    }

    [Fact]
    public void AiSmoke_ElfAiReachesGrowthAndLateUpgrades()
    {
        var sim = new BattleSimulation(
            Rich,
            seed: 5,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: "人類",
            enemyRace: "精靈");
        var reached = false;
        for (var tick = 0; tick < 12000 && sim.Outcome == BattleOutcome.Ongoing && !reached; tick++)
        {
            sim.Step();
            reached = sim.Enemy.Slots.Any(
                slot => slot is { IsUnderConstruction: false } && slot.Definition.Id == "h02D");
        }

        Assert.True(reached, "The elf AI never completed the late upgrade h02D.");
        var builtIds = sim.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        Assert.All(builtIds, id => Assert.Contains(id, ElfBuildings));
        // The AI avoids ultra-expensive late functional traps (h059/h00Z) while allowing h005 light tower (iteration 81).
        Assert.DoesNotContain("h059", builtIds);
        Assert.DoesNotContain("h00Z", builtIds);
        Assert.Contains(sim.Units, unit => unit.Owner == FactionId.Enemy && unit.Definition.Race == "精靈");
    }
}
