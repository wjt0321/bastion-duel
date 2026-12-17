using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

public class LaneEconomyTests
{
    [Fact]
    public void NewBattle_StartsWithNoLaneOwnerAndNoIncomeBonus()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);

        Assert.Null(sim.GetLaneOwner(BattleLane.Top));
        Assert.Null(sim.GetLaneOwner(BattleLane.Bottom));
        Assert.False(sim.IsLaneDominatedBy(FactionId.Player));
        Assert.False(sim.IsLaneDominatedBy(FactionId.Enemy));
        Assert.Equal(1.0, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        Assert.Equal(12, sim.GetNextIncomeGold(sim.Player));
    }

    [Fact]
    public void GroundUnit_ClaimsOnlyItsLane_KeepsOwnershipWhenEmpty_AndBothLanesPayFivePercent()
    {
        // A higher base rate makes the truncated +5% bonus visible in small
        // test payouts: 3.0 -> 3.2 -> 3.4 income rate, i.e. 30 -> 32 -> 34 gold.
        var data = LoadWith(baseRate: 3.0);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        var bounds = ClaimBounds(data);

        Assert.True(sim.TryPlayerAction("h000", out _));
        StepUntil(sim, () => sim.GetLaneOwner(BattleLane.Top) == FactionId.Player, 500);

        Assert.Equal(FactionId.Player, sim.GetLaneOwner(BattleLane.Top));
        Assert.Null(sim.GetLaneOwner(BattleLane.Bottom));
        Assert.False(sim.IsLaneDominatedBy(FactionId.Player));
        Assert.Equal(1.0, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        Assert.Equal(32, sim.GetNextIncomeGold(sim.Player));

        // The unit leaves the claim band toward the enemy castle. Nothing
        // enters afterward: the previous owner is retained, not reset to none.
        StepUntil(sim, () => sim.Units.All(unit =>
            unit.Lane != BattleLane.Top || unit.X < bounds.Left || unit.X > bounds.Right), 500);
        Assert.NotEmpty(sim.Units);
        Assert.DoesNotContain(sim.Units, unit =>
            unit.Lane == BattleLane.Top && unit.X >= bounds.Left && unit.X <= bounds.Right);
        Assert.Equal(FactionId.Player, sim.GetLaneOwner(BattleLane.Top));
        Assert.Null(sim.GetLaneOwner(BattleLane.Bottom));

        Assert.True(sim.TryPlayerAction("h000", out _));
        StepUntil(sim, () => sim.GetLaneOwner(BattleLane.Bottom) == FactionId.Player, 500);

        Assert.True(sim.IsLaneDominatedBy(FactionId.Player));
        Assert.Equal(1.05, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        Assert.Equal(35, sim.GetNextIncomeGold(sim.Player)); // floor(34 * 1.05) = 35
        Assert.Equal(1.0, sim.GetIncomeMultiplier(FactionId.Enemy), precision: 12);
    }

    [Fact]
    public void FlyingUnits_NeverClaimALaneEvenWhileInsideTheBand()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        var bounds = ClaimBounds(data);

        Assert.True(sim.TryPlayerAction("h015", out _)); // top-row 狮鹫岩 -> h016 flying
        StepUntil(
            sim,
            () => sim.Units.Any(unit =>
                unit.Definition.Id == "h016" &&
                unit.X >= bounds.Left &&
                unit.X <= bounds.Right),
            500);

        var flyer = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        Assert.True(flyer.Definition.IsFlying);
        Assert.InRange(flyer.X, bounds.Left, bounds.Right);
        Assert.Null(sim.GetLaneOwner(BattleLane.Top));

        // h016 stops at its castle-attack range inside the band; it still does
        // not count. No ground unit was ever built in this simulation.
        StepTicks(sim, 80);
        Assert.Contains(sim.Units, unit => unit.Definition.Id == "h016");
        Assert.Null(sim.GetLaneOwner(BattleLane.Top));
        Assert.Null(sim.GetLaneOwner(BattleLane.Bottom));
    }

    [Fact]
    public void ContestedLane_StaysUnownedUntilOneSideIsCleared_ThenTheSurvivorClaimsIt()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        var bounds = ClaimBounds(data);

        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));

        StepUntil(sim, () =>
            sim.Units.Count == 2 &&
            sim.Units.All(unit =>
                unit.Lane == BattleLane.Top &&
                unit.X >= bounds.Left &&
                unit.X <= bounds.Right), 500);

        Assert.Equal(2, sim.Units.Count);
        Assert.Contains(sim.Units, unit => unit.Owner == FactionId.Player);
        Assert.Contains(sim.Units, unit => unit.Owner == FactionId.Enemy);
        Assert.Null(sim.GetLaneOwner(BattleLane.Top));

        // Both are still alive and fighting inside the band: presence remains
        // contested, so ownership does not move to either side.
        StepTicks(sim, 20);
        Assert.Equal(2, sim.Units.Count);
        Assert.Null(sim.GetLaneOwner(BattleLane.Top));

        StepUntil(sim, () => sim.Units.Count == 1, 2000);
        var survivor = Assert.Single(sim.Units);
        Assert.Equal(BattleLane.Top, survivor.Lane);
        Assert.False(survivor.Definition.IsFlying);
        Assert.InRange(survivor.X, bounds.Left, bounds.Right);
        Assert.Equal(survivor.Owner, sim.GetLaneOwner(BattleLane.Top));
        Assert.Null(sim.GetLaneOwner(BattleLane.Bottom));
        Assert.False(sim.IsLaneDominatedBy(survivor.Owner));
    }

    [Fact]
    public void DominanceBonus_IsPaidOnlyAtTheNextIncomeTick_AndUsesFinalIntegerTruncation()
    {
        var data = LoadWith(baseRate: 3.0);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);

        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        StepUntil(sim, () => sim.IsLaneDominatedBy(FactionId.Player), 500);

        Assert.Equal(1.05, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        Assert.Equal(35, sim.GetNextIncomeGold(sim.Player));
        StepUntil(sim, () => sim.Tick == 249, 300);
        var goldBeforePayout = sim.Player.Gold;
        Assert.Equal(35, sim.GetNextIncomeGold(sim.Player));

        sim.Step();
        Assert.Equal(250, sim.Tick);
        Assert.Equal(goldBeforePayout + 35, sim.Player.Gold);
        Assert.Equal(1.05, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);

        // The dominance bonus multiplies the already-integral payout and
        // truncates toward zero. At the default base rate, two 軍營 give 9
        // base gold; 9 * 1.05 = 9.45 truncates to 9, so no extra coin is
        // minted at this low payout even though the 1.05 status is active.
        var lowPayout = new BattleSimulation(LoadWith(gold: 250, baseRate: 0.5), seed: 1, enableAi: false);
        Assert.True(lowPayout.TryPlayerAction("h000", out _));
        Assert.True(lowPayout.TryPlayerAction("h000", out _));
        StepUntil(lowPayout, () => lowPayout.IsLaneDominatedBy(FactionId.Player), 500);
        Assert.Equal(1.05, lowPayout.GetIncomeMultiplier(FactionId.Player), precision: 12);
        Assert.Equal(9, lowPayout.GetNextIncomeGold(lowPayout.Player));
    }

    private static (double Left, double Right) ClaimBounds(GameData data)
    {
        var config = data.Slice.LaneEconomy;
        return (
            config.ClaimCenterX - config.ClaimHalfWidth,
            config.ClaimCenterX + config.ClaimHalfWidth);
    }

}
