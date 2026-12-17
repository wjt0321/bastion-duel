using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Shared deterministic simulation fixtures for core tests: preset overrides,
/// fixed-step advancement, bounded condition waits, and scripted player plans.
/// </summary>
internal static class SimHarness
{
    public static GameData LoadWith(
        int gold = 750,
        int lumber = 125,
        double baseRate = 1.5,
        int castleHp = 14000)
    {
        var data = TestData.Load();
        return data.WithSlice(data.Slice with
        {
            StartingGold = gold,
            StartingLumber = lumber,
            BaseIncomeRate = baseRate,
            Castle = data.Slice.Castle with { MaxHp = castleHp },
        });
    }

    public static void StepTicks(BattleSimulation sim, int count)
    {
        for (var i = 0; i < count; i++)
        {
            sim.Step();
        }
    }

    public static void StepUntil(BattleSimulation sim, Func<bool> condition, int maxTicks)
    {
        var guard = 0;
        while (!condition() && sim.Outcome == BattleOutcome.Ongoing && guard++ < maxTicks)
        {
            sim.Step();
        }

        Assert.True(guard <= maxTicks, $"Condition was not reached within {maxTicks} ticks.");
    }

    /// <summary>
    /// Applies damage through the production building destruction path used
    /// by non-unit effects (nuclear strikes). Normal units no longer target
    /// buildings, so building-destruction tests stage damage through this
    /// same core entry instead of relying on a unit stopping at a structure.
    /// </summary>
    public static void DamageProductionBuilding(
        BattleSimulation sim,
        BuildingState building,
        double damage,
        FactionId attacker)
    {
        var method = typeof(BattleSimulation).GetMethod(
            "DamageProductionBuilding",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(sim, new object[] { building, damage, attacker });
    }

    public static BattleSimulation RunWithPlayerPlan(
        GameData data,
        ulong seed,
        string[] plan,
        int ticks)
    {
        var sim = new BattleSimulation(data, seed, enableAi: true);
        var planIndex = 0;
        while (sim.Tick < ticks && sim.Outcome == BattleOutcome.Ongoing)
        {
            sim.Step();
            if (planIndex < plan.Length && sim.TryPlayerAction(plan[planIndex], out _))
            {
                planIndex++;
            }
        }

        return sim;
    }
}
