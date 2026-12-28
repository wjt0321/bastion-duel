using System.Reflection;
using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

public sealed class Iteration59PolishTests
{
    private static BattleSimulation CreateSim(string playerRace, string enemyRace, bool enableTechMode = false, ulong seed = 42)
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        if (enableTechMode)
        {
            data = data.WithTechMode();
        }

        return new BattleSimulation(
            data,
            seed,
            enableAi: false,
            enableTechMode: enableTechMode,
            playerRace: playerRace,
            enemyRace: enemyRace);
    }

    private static UnitState SpawnTestUnit(BattleSimulation sim, FactionId owner, string unitId, int? inheritedTechTier = null)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "SpawnSummonedUnitAt",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (UnitState)method.Invoke(
            sim,
            new object?[] { owner, sim.Data.GetUnit(unitId), 2000.0, BattleGeometry.SingleLaneCenterY, null, false, inheritedTechTier })!;
    }

    [Fact]
    public void TechTierOverride_InheritedTierOverridesFallbackZero()
    {
        var sim = CreateSim("納迦", "人類");
        var rawChild = SpawnTestUnit(sim, FactionId.Player, "n01Q");
        Assert.Equal(0, sim.GetEffectiveTechTier(rawChild));

        var inheritedChild = SpawnTestUnit(sim, FactionId.Player, "n01Q", inheritedTechTier: 3);
        Assert.Equal(3, sim.GetEffectiveTechTier(inheritedChild));

        var inheritedLobster = SpawnTestUnit(sim, FactionId.Player, "n00W", inheritedTechTier: 2);
        Assert.Equal(2, sim.GetEffectiveTechTier(inheritedLobster));
    }

    [Fact]
    public void TryPlayerDemolish_RefundsHalfGoldFreesSlotAndAvoidsRawIds()
    {
        var sim = CreateSim("人類", "人類");
        sim.Player.Gold = 1000;
        sim.Player.Lumber = 500;
        var rootId = sim.PlayerSlice.Buildings.First(id =>
        {
            var b = sim.Data.GetBuilding(id);
            return b.PreviousBuildingId is null && b.SpawnUnitId is not null;
        });
        var def = sim.Data.GetBuilding(rootId);
        Assert.True(sim.TryPlayerAction(def.Id, out var buildMsg), buildMsg);
        var placedSlot = Enumerable.Range(0, sim.Player.Slots.Count).First(i => sim.Player.Slots[i] is not null);
        var goldAfterBuild = sim.Player.Gold;

        // Demolish while under construction.
        Assert.True(sim.TryPlayerDemolish(placedSlot, out var underConstructionMsg), underConstructionMsg);
        Assert.Null(sim.Player.Slots[placedSlot]);
        Assert.Equal(goldAfterBuild + (int)Math.Floor(def.GoldCost * 0.5), sim.Player.Gold);
        Assert.DoesNotMatch(new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b"), underConstructionMsg);

        // Build again, let finish, then demolish and confirm income drops back.
        var incomeBefore = sim.GetNextIncomeGold(sim.Player);
        Assert.True(sim.TryPlayerAction(def.Id, out buildMsg), buildMsg);
        placedSlot = Enumerable.Range(0, sim.Player.Slots.Count).First(i => sim.Player.Slots[i] is not null);
        SimHarness.StepTicks(sim, 60);
        Assert.NotNull(sim.Player.Slots[placedSlot]);
        Assert.False(sim.Player.Slots[placedSlot]!.IsUnderConstruction);
        var incomeWithBuilding = sim.GetNextIncomeGold(sim.Player);
        Assert.True(incomeWithBuilding >= incomeBefore);

        var goldBeforeDemolish = sim.Player.Gold;
        Assert.True(sim.TryPlayerDemolish(placedSlot, out var msg), msg);
        Assert.Null(sim.Player.Slots[placedSlot]);
        Assert.Equal(goldBeforeDemolish + (int)Math.Floor(def.GoldCost * 0.5), sim.Player.Gold);
        Assert.Equal(incomeBefore, sim.GetNextIncomeGold(sim.Player));
        Assert.DoesNotMatch(new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b"), msg);

        // Invalid and empty slots rejected.
        Assert.False(sim.TryPlayerDemolish(-1, out _));
        Assert.False(sim.TryPlayerDemolish(placedSlot, out _));
    }

    [Fact]
    public void DamageTotals_AccumulateUnitTierAndCastleDamage()
    {
        var sim = CreateSim("人類", "人類");
        var pUnit = SpawnTestUnit(sim, FactionId.Player, "hfoo", inheritedTechTier: 2);
        var eUnit = SpawnTestUnit(sim, FactionId.Enemy, "hfoo", inheritedTechTier: 0);

        var dmgMethod = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            BindingFlags.Instance | BindingFlags.NonPublic,
            new[] { typeof(UnitState), typeof(double), typeof(UnitState) })!;
        dmgMethod.Invoke(sim, new object?[] { eUnit, 25.0, pUnit });

        Assert.Equal(25.0, sim.GetTotalUnitDamageDealt(FactionId.Player), 5);
        Assert.Equal(25.0, sim.GetTierUnitDamageDealt(FactionId.Player, 2), 5);
        Assert.Equal(0.0, sim.GetTierUnitDamageDealt(FactionId.Player, 0), 5);
    }

    [Fact]
    public void AiTechTierUpgrade_AllowsLumberCostUpgradeAtMaxTechTier()
    {
        var sim = CreateSim("人類", "精靈", enableTechMode: true);
        sim.Enemy.TechLevel = 3;
        sim.Enemy.Gold = 5000;
        sim.Enemy.Lumber = 2000;

        // Place completed root building h09X (upgrades directly to lumber-costing T3 h00X).
        var rootDef = sim.Data.GetBuilding("h09X");
        var slot = new BuildingState(FactionId.Enemy, 0, rootDef, 3500, 300)
        {
            IsUnderConstruction = false,
            SpawnIntervalTicks = 300,
            SpawnRemainingTicks = 300,
        };
        sim.Enemy.SlotsMutable[0] = slot;

        var choose = typeof(BattleSimulation).GetMethod(
            "ChooseTechTierUpgrade",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var decision = choose.Invoke(sim, new object?[] { true });
        Assert.NotNull(decision);
        var defProp = decision!.GetType().GetProperty("Definition")!;
        var chosenDef = (BuildingDefinition)defProp.GetValue(decision)!;
        Assert.Equal(3, chosenDef.RequiredTechLevel);
        Assert.True(chosenDef.LumberCost > 0);
    }

    [Fact]
    public void AnimationTiming_NewHelpersBehaveWithinExpectedBounds()
    {
        Assert.Equal(0, UnitAnimationTiming.WalkFrameIndexByDistance(0f, 32f, 4));
        Assert.Equal(1, UnitAnimationTiming.WalkFrameIndexByDistance(10f, 32f, 4));
        Assert.Equal(2, UnitAnimationTiming.WalkFrameIndexByDistance(35f, 32f, 4));

        Assert.Equal(8, UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(0.3));
        Assert.Equal(22, UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(4.0));
        Assert.Equal(UnitAnimationTiming.AttackWindowTicks, UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(0.0));

        Assert.Equal(
            UnitActionFrameKind.Attack,
            UnitAnimationTiming.SelectActionFrameAdaptive(
                simTick: 118,
                hasCastFrames: false, hasCastEvent: false, lastCastTick: 0,
                hasAttackFrames: true, hasAttackEvent: true, lastAttackTick: 100,
                attackWindowTicks: 20,
                out var frameIdx));
        Assert.InRange(frameIdx, 0, 3);

        var breath = UnitAnimationTiming.ComputeIdleBreathScaleY(1.25, 7);
        Assert.InRange(breath, 0.97f, 1.03f);
        var hover = UnitAnimationTiming.ComputeFlyingHoverOffset(0.7, 3);
        Assert.InRange(hover, -4.1f, 4.1f);

        Assert.Equal(1f, UnitAnimationTiming.ComputeHitFlashStrength(10, 10, 3), 5);
        Assert.True(UnitAnimationTiming.ComputeHitFlashStrength(12, 10, 3) > 0f);
        Assert.Equal(0f, UnitAnimationTiming.ComputeHitFlashStrength(13, 10, 3), 5);
    }
}
