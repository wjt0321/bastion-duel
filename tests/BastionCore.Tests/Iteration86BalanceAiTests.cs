using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.11 regression tests: hero flag mapping for A070/A07H legendary
/// units, winter orb anti-perma-root immunity window, death pit spawn-protection
/// and phase-shift filtering without wasted cooldown, casual AI aura-save
/// stall fix, tech-mode AI functional building path, nuclear mode AI launcher
/// construction, and unified GetMaxAliveUnits cap under HighPopulation mutator.
/// </summary>
public sealed class Iteration86BalanceAiTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static void CallVoid(BattleSimulation sim, string methodName, params object?[] args)
    {
        var method = typeof(BattleSimulation).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(sim, args);
    }

    private static BuildingState PlaceCompleted(BattleSimulation sim, string buildingId, double x, double y, int slot = 0)
    {
        sim.Player.Gold = 50000;
        sim.Player.Lumber = 50000;
        Assert.True(sim.TryPlayerPlace(buildingId, x, y, out var msg), msg);
        var b = Assert.IsType<BuildingState>(sim.Player.Slots[slot]);
        b.ConstructionRemainingTicks = 0;
        b.Hp = b.MaxHp;
        return b;
    }

    private static UnitState AddUnit(
        BattleSimulation sim,
        string unitId,
        FactionId owner,
        double x,
        long instanceId,
        UnitDefinition? definition = null)
    {
        var def = definition ?? Production.GetUnit(unitId);
        var unit = new UnitState(instanceId, owner, def, BattleLane.Single, x, 210)
        {
            SpawnProtectionTicksRemaining = 0,
            Mana = def.ManaStart,
        };
        MutableUnits(sim).Add(unit);
        return unit;
    }

    [Fact]
    public void IsHero_MapsAllTwentyLegendaryUnitsAndAppliesHeroControlDurations()
    {
        var expectedHeroIds = new[]
        {
            "h002", "e004", "o00D", "h06U", "n027", "n02M", "u00D", "h00W", "n02D", "h02A",
            "n01O", "h027", "n011", "n02E", "n01P", "n024", "n02G", "h00Y", "n00K", "n02H",
        };
        foreach (var id in expectedHeroIds)
        {
            Assert.True(Production.GetUnit(id).IsHero, $"Expected {id} to have IsHero=true.");
        }

        Assert.False(Production.GetUnit("hfoo").IsHero);
        Assert.False(Production.GetUnit("u002").IsHero);
        Assert.False(Production.GetUnit("n02B").IsHero);

        // Production n02M (IsHero=true + 0.5 status resistance) uses hero durations:
        // Frozen mushroom hero stun 2.5s = 63 ticks -> halved to 32 ticks.
        var mushSim = new BattleSimulation(Production, seed: 861101, enableAi: false, enableTechMode: false, playerRace: "北方", enemyRace: "北方");
        PlaceCompleted(mushSim, "h047", 520, 210);
        var mushDragon = AddUnit(mushSim, "n02M", FactionId.Enemy, 1200, 9601, Production.GetUnit("n02M") with { MaxHp = 5000, MoveSpeed = 0 });
        mushSim.Step();
        Assert.Equal(32, mushDragon.StunTicksRemaining);

        // Winter orb air hero stun 2.5s = 63 ticks -> halved to 32 ticks.
        var airSim = new BattleSimulation(Production, seed: 861102, enableAi: false, enableTechMode: false, playerRace: "北方", enemyRace: "北方");
        var airDragon = AddUnit(airSim, "n02M", FactionId.Enemy, 550, 9602, Production.GetUnit("n02M") with { MaxHp = 5000, MoveSpeed = 0 });
        PlaceCompleted(airSim, "h03O", 520, 210);
        SimHarness.StepUntil(airSim, () => airDragon.StunTicksRemaining > 0, 130);
        Assert.Equal(32, airDragon.StunTicksRemaining);

        // Winter orb ground root hero 2.5s = 63 ticks -> halved to 32 ticks.
        var groundSim = new BattleSimulation(Production, seed: 861103, enableAi: false, enableTechMode: false, playerRace: "北方", enemyRace: "北方");
        var groundDragon = AddUnit(groundSim, "n02M", FactionId.Enemy, 550, 9603, Production.GetUnit("n02M") with
        {
            MaxHp = 5000,
            MoveSpeed = 0,
            IsFlying = false,
            TargetType = "ground",
        });
        PlaceCompleted(groundSim, "h03O", 520, 210);
        SimHarness.StepUntil(groundSim, () => groundDragon.RootTicksRemaining > 0, 130);
        Assert.Equal(32, groundDragon.RootTicksRemaining);
    }

    [Fact]
    public void WinterOrb_EntangleRespectsRootImmunityWindowAndPreventsPermaRoot()
    {
        var sim = new BattleSimulation(Production, seed: 861104, enableAi: false, enableTechMode: false, playerRace: "北方", enemyRace: "人類");
        var dummy = AddUnit(sim, "hfoo", FactionId.Enemy, 560, 9610, Production.GetUnit("hfoo") with
        {
            MaxHp = 50000,
            MoveSpeed = 0,
            Armor = 0,
            HpRegen = 0,
            Abilities = UnitAbilityRules.Empty,
        });
        PlaceCompleted(sim, "h03O", 520, 210);

        // Wait for first root application, then observe 600 ticks (24s = 12 orb pulses).
        SimHarness.StepUntil(sim, () => dummy.RootTicksRemaining > 0, 130);
        Assert.True(dummy.RootTicksRemaining > 0);
        Assert.True(dummy.NorthRootImmuneUntilTick > sim.Tick);

        // Calling ApplyNorthEntangle again during immunity window must not extend root or entangle DoT.
        var rootBefore = dummy.RootTicksRemaining;
        var dotBefore = dummy.NorthEntangleTicksRemaining;
        CallVoid(sim, "ApplyNorthEntangle", dummy, FactionId.Player, 15.0, 8.0, 2.5);
        Assert.Equal(rootBefore, dummy.RootTicksRemaining);
        Assert.Equal(dotBefore, dummy.NorthEntangleTicksRemaining);

        var rootedTicks = 0;
        var maxFreeStreak = 0;
        var curFreeStreak = 0;
        for (var i = 0; i < 600; i++)
        {
            sim.Step();
            if (dummy.RootTicksRemaining > 0)
            {
                rootedTicks++;
                curFreeStreak = 0;
            }
            else
            {
                curFreeStreak++;
                if (curFreeStreak > maxFreeStreak)
                {
                    maxFreeStreak = curFreeStreak;
                }
            }
        }

        Assert.True(rootedTicks < 540, $"Target was perma-rooted: {rootedTicks}/600 ticks");
        Assert.True(maxFreeStreak >= 40, $"Expected root immunity break >= 40 ticks, got {maxFreeStreak}");
    }

    [Fact]
    public void DeathPit_SkipsSpawnProtectedAndPhaseShiftedUnitsWithoutConsumingCooldown()
    {
        var sim = new BattleSimulation(Production, seed: 861105, enableAi: false, enableTechMode: false, playerRace: "不死", enemyRace: "人類");
        var pit = PlaceCompleted(sim, "h00A", 520, 210);
        // Step once so initial delay is registered, then clear cooldown to test the live ready state.
        sim.Step();
        pit.AttackCooldownTicksRemaining = 0;

        var protectedTarget = AddUnit(sim, "hfoo", FactionId.Enemy, 800, 9620, Production.GetUnit("hfoo") with { MaxHp = 2000, MoveSpeed = 0 });
        protectedTarget.SpawnProtectionTicksRemaining = 500;

        SimHarness.StepTicks(sim, 10);
        Assert.Equal(2000, protectedTarget.Hp, 6);
        Assert.Equal(0, pit.AttackCooldownTicksRemaining);

        // Phase-shifted target is also skipped without consuming pit cooldown.
        protectedTarget.SpawnProtectionTicksRemaining = 0;
        protectedTarget.PhaseShiftExpiresAtTick = sim.Tick + 500;
        SimHarness.StepTicks(sim, 10);
        Assert.Equal(2000, protectedTarget.Hp, 6);
        Assert.Equal(0, pit.AttackCooldownTicksRemaining);

        // Once phase shift ends, pit immediately fires and consumes cooldown.
        protectedTarget.PhaseShiftExpiresAtTick = 0;
        sim.Step();
        Assert.True(protectedTarget.Hp < 2000 || !protectedTarget.IsAlive, "Death pit should hit once protection/phase ends.");
        Assert.True(pit.AttackCooldownTicksRemaining > 0);
    }

    [Fact]
    public void CasualAi_NeverStallsInAuraSaveLoop()
    {
        var sim = new BattleSimulation(
            Production,
            seed: 861106,
            enableAi: true,
            enableTechMode: true,
            aiDifficulty: AiDifficulty.Casual,
            playerRace: "人類",
            enemyRace: "人類");
        sim.Enemy.TechLevel = 2;
        sim.Enemy.Gold = 5000;
        sim.Enemy.Lumber = 5000;
        for (var i = 0; i < 3; i++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out var msg), msg);
            sim.Enemy.Slots[i]!.ConstructionRemainingTicks = 0;
        }
        sim.Enemy.Gold = 600;
        SimHarness.StepTicks(sim, 1200);

        var method = typeof(BattleSimulation).GetMethod("ShouldSaveGoldForAiAura", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var shouldSave = (bool)method.Invoke(sim, null)!;
        Assert.False(shouldSave);
    }

    [Fact]
    public void TechModeAi_BuildsPlannedFunctionalBuildingDespiteShopFloor()
    {
        var slice = Production.GetRaceSlice("機械");
        var data = Production.WithSlice(slice with
        {
            Castle = slice.Castle with { MaxHp = 1_000_000_000 },
        });
        var sim = new BattleSimulation(
            data,
            seed: 861107,
            enableAi: true,
            enableTechMode: true,
            aiDifficulty: AiDifficulty.Standard,
            playerRace: "機械",
            enemyRace: "機械");

        var builtFunctional = false;
        for (var tick = 0; tick < 15000 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
            if (sim.Enemy.Slots.Any(slot => slot is not null && slot.Definition.SpawnUnitId is null))
            {
                builtFunctional = true;
                break;
            }
        }

        var slots = string.Join(",", sim.Enemy.Slots.Select(s => s?.Definition.Id ?? "-"));
        Assert.True(
            builtFunctional,
            $"Standard tech-mode Mechanical AI should build at least one planned functional building. tick={sim.Tick} tech={sim.Enemy.TechLevel} gold={sim.Enemy.Gold} lumber={sim.Enemy.Lumber} slots={slots}");
    }

    [Fact]
    public void NuclearModeAi_BuildsLauncherAndConsumesStock()
    {
        var sim = new BattleSimulation(
            Production,
            seed: 861108,
            enableAi: true,
            enableTechMode: false,
            aiDifficulty: AiDifficulty.Standard,
            playerRace: "人類",
            enemyRace: "人類",
            enableNuclearMode: true);
        sim.Player.CastleHp = 500000;
        sim.Enemy.CastleHp = 500000;
        sim.Enemy.Gold = 5000;
        sim.Enemy.Lumber = 5000;

        SimHarness.StepUntil(sim, () => sim.Enemy.NuclearLauncherPurchases > 0, 2500);
        Assert.True(sim.Enemy.NuclearLauncherPurchases >= 1, "AI should construct nuclear launcher in nuclear mode.");
        Assert.True(sim.GetNuclearLauncherCount(FactionId.Enemy) >= 1);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock - sim.Enemy.NuclearLauncherPurchases, sim.Enemy.NuclearLauncherStock);
    }

    [Fact]
    public void HighPopulationMutator_AllowsNagaSummonBeyondSixteenUpToTwentyFour()
    {
        var sim = new BattleSimulation(
            Production,
            seed: 861109,
            enableAi: false,
            enableTechMode: false,
            playerRace: "納迦",
            enemyRace: "人類",
            matchMutators: new MatchMutators(HighPopulation: true));

        Assert.Equal(24, sim.GetMaxAliveUnits(FactionId.Player));
        // Add 16 friendly units (would hit base cap 16 if GetMaxAliveUnits were ignored) plus 1 enemy nearby.
        var casterDef = Production.GetUnit("n00S") with { MaxHp = 5000, MoveSpeed = 0 };
        var caster = AddUnit(sim, "n00S", FactionId.Player, 1000, 9700, casterDef);
        for (var i = 1; i < 16; i++)
        {
            AddUnit(sim, "hfoo", FactionId.Player, 800 + i * 5, 9700 + i, Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0 });
        }
        AddUnit(sim, "hfoo", FactionId.Enemy, 1200, 9800, Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0 });

        var summonRule = casterDef.ProductionAbilities.Summon;
        Assert.NotNull(summonRule);
        caster.Mana = Math.Max(caster.Mana, summonRule!.ManaCost + 50);
        caster.SummonReadyAtTick = 0;

        CallVoid(sim, "TryNagaSummon", caster, summonRule);
        Assert.True(sim.GetAliveUnitCount(FactionId.Player) > 16, "HighPopulation mutator should allow summon past 16 up to 24.");
        Assert.True(sim.GetAliveUnitCount(FactionId.Player) <= 24);
    }
}
