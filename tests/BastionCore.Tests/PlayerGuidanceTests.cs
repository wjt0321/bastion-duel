using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class PlayerGuidanceTests
{
    [Fact]
    public void EmptyBattle_RecommendsAffordableBarracks_WithoutMutatingState()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 9, enableAi: false);
        var before = (sim.Tick, sim.RngState, sim.Player.Gold, sim.Player.Lumber);

        var advice = PlayerAdvisor.Recommend(sim);

        Assert.Equal("h000", advice.BuildingId);
        Assert.Equal(PlayerAdviceAvailability.Ready, advice.Availability);
        Assert.True(advice.IsReady);
        Assert.False(advice.IsComplete);
        Assert.False(advice.IsUpgrade);
        Assert.Equal(100, advice.GoldCost);
        Assert.Equal(0, advice.GoldShortfall);
        Assert.Contains("軍營", advice.Title);
        Assert.NotEmpty(advice.Reason);
        Assert.Equal(before, (sim.Tick, sim.RngState, sim.Player.Gold, sim.Player.Lumber));
    }

    [Fact]
    public void FirstBarracks_PointsAtItsUpgrade_ThenBecomesReadyWhenCompleted()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 9, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));

        var waiting = PlayerAdvisor.Recommend(sim);
        Assert.Equal("h039", waiting.BuildingId);
        Assert.True(waiting.IsUpgrade);
        Assert.Equal(PlayerAdviceAvailability.WaitingForConstruction, waiting.Availability);
        Assert.False(waiting.IsReady);
        Assert.Equal(25, waiting.WaitTicks);
        Assert.Equal(175, waiting.GoldCost);
        Assert.Equal(0, waiting.GoldShortfall);

        SimHarness.StepTicks(sim, 24);
        Assert.Equal(1, PlayerAdvisor.Recommend(sim).WaitTicks);
        sim.Step();
        var ready = PlayerAdvisor.Recommend(sim);
        Assert.Equal("h039", ready.BuildingId);
        Assert.True(ready.IsReady);
        Assert.Equal(0, ready.WaitTicks);
    }

    [Fact]
    public void FollowingTheCoach_ProducesTheBalancedWinningOpeningInOrder()
    {
        var data = TestData.Load();
        // Extend only the dummy castle so combat cannot settle before the
        // six-step purchase order has been observed. Advice never reads HP.
        var longBattle = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000 },
        });
        var sim = new BattleSimulation(longBattle, seed: 7, enableAi: false);
        var ordered = new List<string>();

        for (var step = 0; step < 6; step++)
        {
            var advice = WaitUntilReady(sim);
            ordered.Add(advice.BuildingId!);
            Assert.True(sim.TryPlayerAction(advice.BuildingId!, out var message), message);
        }

        Assert.Equal(new[] { "h000", "h039", "h000", "h003", "h000", "h0A1" }, ordered);
        Assert.NotNull(sim.Player.Slots[0]);
        Assert.Equal("h039", sim.Player.Slots[0]!.Definition.Id);
        Assert.Contains(sim.Player.Slots, slot => slot?.Definition.Id == "h0A1");
        var next = PlayerAdvisor.Recommend(sim);
        Assert.Equal("h039", next.BuildingId);
        Assert.True(next.IsUpgrade);
        Assert.Contains("另一座", next.Title);
    }

    [Fact]
    public void Coach_KeepsGuidingUntilAllRecommendedUpgradesReachTheTopTier()
    {
        // Give the dummy enemy an enormous castle only for this long route test,
        // so the player's units cannot end the battle before late-game advice is observed.
        var data = TestData.Load();
        var longBattle = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000 },
        });
        var sim = new BattleSimulation(longBattle, seed: 7, enableAi: false);
        var ordered = new List<string>();

        for (var guard = 0; guard < 20; guard++)
        {
            var advice = PlayerAdvisor.Recommend(sim);
            if (advice.IsComplete)
            {
                break;
            }

            advice = WaitUntilReady(sim);
            if (advice.IsComplete)
            {
                break;
            }

            ordered.Add(advice.BuildingId!);
            Assert.True(sim.TryPlayerAction(advice.BuildingId!, out var message), message);
        }

        Assert.Equal(
            new[] { "h000", "h039", "h000", "h003", "h000", "h0A1", "h039", "h039", "h036", "h036", "h036" },
            ordered);
        var terminal = PlayerAdvisor.Recommend(sim);
        Assert.True(terminal.IsComplete);
        Assert.Equal(PlayerAdviceAvailability.RosterComplete, terminal.Availability);
        Assert.Null(terminal.BuildingId);
        Assert.Equal(3, sim.Player.Slots.Count(slot => slot?.Definition.Id == "h036"));
        Assert.Single(sim.Player.Slots, slot => slot?.Definition.Id == "h0A1");
    }

    [Fact]
    public void DeviationToMagic_StillPointsAtMissingMeleeCore()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 7, enableAi: false);
        Assert.True(sim.TryPlayerAction("h006", out _));
        Assert.Equal(210, sim.Player.Gold);

        var advice = PlayerAdvisor.Recommend(sim);

        Assert.Equal("h000", advice.BuildingId);
        Assert.True(advice.IsReady);
        Assert.Contains("步兵", advice.Reason);
    }

    [Fact]
    public void FullRifleBoard_ChoosesTheChosenAvailableBranchInsteadOfAskingForSpace()
    {
        var data = TestData.Load();
        var rich = data.WithSlice(data.Slice with { StartingGold = 5000 });
        var sim = new BattleSimulation(rich, seed: 7, enableAi: false);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(sim.TryPlayerAction("h003", out var message), message);
        }

        SimHarness.StepTicks(sim, 25);
        var advice = PlayerAdvisor.Recommend(sim);
        Assert.Equal("h0A1", advice.BuildingId);
        Assert.True(advice.IsReady);

        var fusilier = new BattleSimulation(rich, seed: 7, enableAi: false);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(fusilier.TryPlayerAction("h003", out _));
        }

        SimHarness.StepTicks(fusilier, 25);
        Assert.True(fusilier.TryPlayerAction("h05D", out var changed));
        Assert.True(changed is not null);
        var branchAdvice = PlayerAdvisor.Recommend(fusilier);
        Assert.Equal("h05D", branchAdvice.BuildingId);
        Assert.Contains("女砲手", branchAdvice.Title);
    }

    [Fact]
    public void InsufficientGold_ReportsShortfallAndExactRemainingIncomeTicks()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 7, enableAi: false);
        // Spend on a 290-gold fire mage tower, leaving 210: still enough for
        // the barracks. Add a second unrelated purchase in a custom fixture to
        // exercise a blocked recommendation without any hidden borrowing.
        Assert.True(sim.TryPlayerAction("h006", out _));
        Assert.True(sim.TryPlayerAction("h003", out _));
        Assert.Equal(70, sim.Player.Gold);

        var advice = PlayerAdvisor.Recommend(sim);

        Assert.Equal("h000", advice.BuildingId);
        Assert.Equal(PlayerAdviceAvailability.NeedGold, advice.Availability);
        Assert.False(advice.IsReady);
        Assert.Equal(100, advice.GoldCost);
        Assert.Equal(30, advice.GoldShortfall);
        Assert.Equal(12, sim.GetNextIncomeGold(sim.Player));
        var payments = (int)Math.Ceiling(advice.GoldShortfall / (double)sim.GetNextIncomeGold(sim.Player));
        Assert.True(payments > 1);
    }

    [Fact]
    public void FullBoardWithoutArmyOrUpgradeableRifle_IsAnHonestTerminalAdvice()
    {
        var data = TestData.Load();
        var rich = data.WithSlice(data.Slice with { StartingGold = 3000 });
        var sim = new BattleSimulation(rich, seed: 7, enableAi: false);
        foreach (var id in new[] { "h006", "h015", "h004", "h006" })
        {
            Assert.True(sim.TryPlayerAction(id, out var message), message);
        }

        var advice = PlayerAdvisor.Recommend(sim);

        Assert.True(advice.IsComplete);
        Assert.Null(advice.BuildingId);
        Assert.Equal(PlayerAdviceAvailability.RosterComplete, advice.Availability);
        Assert.Contains("没有可升级", advice.Title);
    }

    private static PlayerAdvice WaitUntilReady(BattleSimulation sim, int maxTicks = 30_000)
    {
        for (var elapsed = 0; elapsed <= maxTicks; elapsed++)
        {
            var advice = PlayerAdvisor.Recommend(sim);
            if (advice.IsComplete || advice.IsReady)
            {
                return advice;
            }

            Assert.Equal(BattleOutcome.Ongoing, sim.Outcome);
            sim.Step();
        }

        throw new Xunit.Sdk.XunitException($"Advisor did not become ready within {maxTicks} ticks.");
    }
}
