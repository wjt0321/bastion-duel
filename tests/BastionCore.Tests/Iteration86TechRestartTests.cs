using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Batch 86.1 regression tests: technology hover card no longer queries the normal
/// building table for chain steps (tent step is absent from buildings.json), and
/// daily/expedition restart routing plus activity credit guards never cross modes.
/// </summary>
public class Iteration86TechRestartTests
{
    private static readonly string[] Races =
        { "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落" };

    private static GameData ProductionData => GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void TechSummary_AllTenRaces_TechOnAndOff_BuildsWithoutThrowingOrRawIds()
    {
        var data = ProductionData;
        foreach (var race in Races)
        {
            foreach (var techEnabled in new[] { true, false })
            {
                var sim = new BattleSimulation(
                    data, seed: 11, enableAi: false, enableTechMode: techEnabled, playerRace: race, enemyRace: race);
                var summary = TechHudLogic.BuildSummary(sim, lockedStatusText: null);

                Assert.False(string.IsNullOrWhiteSpace(summary.Subtitle));
                Assert.True(summary.Rows.Count >= 4);
                var allText = summary.Subtitle + summary.ChainHeading + summary.ChainBody +
                    string.Concat(summary.Rows.Select(r => r.Label + r.Value));

                // No raw step building ids may leak into player-facing text.
                foreach (var step in sim.PlayerSlice.ProductionRules!.Technology.Chain)
                {
                    Assert.DoesNotContain(step.BuildingId, allText);
                }

                Assert.DoesNotContain("科技0级", allText);
                if (techEnabled)
                {
                    Assert.Contains("前置营地", summary.ChainBody);
                    Assert.NotEqual("条件未满足", summary.Rows.Last(r => r.Label == "状态").Value);
                }
                else
                {
                    Assert.Equal("当前模式说明", summary.ChainHeading);
                    Assert.Equal("无需研究（科技限制未开启）", summary.Rows.Last(r => r.Label == "状态").Value);
                }
            }
        }
    }

    [Fact]
    public void TechSummary_TentStepExplainsZeroLevelAndNextStepTargetsTechOne()
    {
        var data = ProductionData;
        var sim = new BattleSimulation(
            data, seed: 5, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "人類");

        var before = TechHudLogic.BuildSummary(sim, null);
        var nextBefore = before.Rows.Single(r => r.Label == "下一步").Value;
        Assert.Contains("前置营地", nextBefore);
        Assert.Contains("当前科技等级不变", nextBefore);

        // Player starts with 500 gold / 125 lumber: tent costs 50 gold / 0 lumber, 6s.
        Assert.True(sim.TryPlayerAdvanceTechnology(out var message), message);
        var during = TechHudLogic.BuildSummary(sim, null);
        Assert.Contains("科技等级暂不变", during.Rows.Single(r => r.Label == "研究中").Value);

        for (var i = 0; i < 200; i++)
        {
            sim.Step();
        }

        Assert.False(sim.Player.TechStructure!.IsBusy);
        Assert.Equal(0, sim.Player.TechLevel);
        var after = TechHudLogic.BuildSummary(sim, null);
        Assert.Contains("目标：科技 1 级", after.Rows.Single(r => r.Label == "下一步").Value);
    }

    [Theory]
    [InlineData(true, false, MatchRestartLogic.Kind.DailyChallenge)]
    [InlineData(false, true, MatchRestartLogic.Kind.ExpeditionCurrentStage)]
    [InlineData(false, false, MatchRestartLogic.Kind.NormalMatch)]
    [InlineData(true, true, MatchRestartLogic.Kind.DailyChallenge)]
    public void RestartRouting_PreservesCurrentModeContext(
        bool hasDaily, bool hasExpedition, MatchRestartLogic.Kind expected)
    {
        Assert.Equal(expected, MatchRestartLogic.ResolveRestart(hasDaily, hasExpedition));
    }

    [Theory]
    [InlineData("精靈", "墮落", "精靈", "墮落", true)]
    [InlineData("精靈", "墮落", "人類", "人類", false)]
    [InlineData("精靈", "墮落", "精靈", "人類", false)]
    [InlineData(null, "墮落", "人類", "人類", false)]
    public void ActivityCredit_RequiresExactRaceMatchup(
        string? expectedPlayer, string? expectedEnemy, string actualPlayer, string actualEnemy, bool expected)
    {
        Assert.Equal(
            expected,
            MatchRestartLogic.MatchesActivityRaces(expectedPlayer, expectedEnemy, actualPlayer, actualEnemy));
    }
}
