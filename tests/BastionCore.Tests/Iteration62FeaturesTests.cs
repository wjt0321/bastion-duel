using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration62FeaturesTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void DailyChallengeSpec_ForDate_IsDeterministicAndNeverMirrorsSameRace()
    {
        var mutatorTags = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < 30; i++)
        {
            var date = new DateOnly(2026, 12, 1).AddDays(i);
            var a = DailyChallengeSpec.ForDate(date);
            var b = DailyChallengeSpec.ForDate(date);
            Assert.Equal(a, b);
            Assert.Equal($"{date.Year:0000}-{date.Month:00}-{date.Day:00}", a.DateKey);
            Assert.NotEqual(a.PlayerRace, a.EnemyRace);
            Assert.Contains(a.PlayerRace, DailyChallengeSpec.TenRaces);
            Assert.Contains(a.EnemyRace, DailyChallengeSpec.TenRaces);
            Assert.Equal(AiDifficulty.Hard, a.Difficulty);
            Assert.Equal(1, a.Mutators.ActiveCount);
            mutatorTags.Add(a.Mutators.FormatShortTags());
        }

        Assert.Equal(4, mutatorTags.Count);
    }

    [Fact]
    public void MatchMutators_DoubleEconomy_DoublesOpeningGoldAndBoostsIncomeSymmetrically()
    {
        var baseline = new BattleSimulation(Data, 42, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var boosted = new BattleSimulation(
            Data,
            42,
            enableAi: false,
            enableTechMode: true,
            playerRace: "人類",
            enemyRace: "獸人",
            matchMutators: new MatchMutators(DoubleEconomy: true));

        Assert.False(baseline.ActiveMutators.HasAny);
        Assert.Equal("标准", baseline.ActiveMutators.FormatShortTags());
        Assert.Equal(baseline.Player.Gold * 2, boosted.Player.Gold);
        Assert.Equal(baseline.Enemy.Gold * 2, boosted.Enemy.Gold);
        Assert.Equal(baseline.Player.Lumber + 200, boosted.Player.Lumber);
        Assert.Equal(baseline.Enemy.Lumber + 200, boosted.Enemy.Lumber);
        Assert.True(boosted.GetNextIncomeGold(boosted.Player) > baseline.GetNextIncomeGold(baseline.Player));
        Assert.True(boosted.GetNextIncomeGold(boosted.Enemy) > baseline.GetNextIncomeGold(baseline.Enemy));
        Assert.Equal(
            boosted.GetNextIncomeGold(boosted.Player),
            boosted.GetNextIncomeGold(boosted.Enemy));
    }

    [Fact]
    public void MatchMutators_HighPopulation_RaisesCapTo24Symmetrically()
    {
        var baseline = new BattleSimulation(Data, 42, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var boosted = new BattleSimulation(
            Data,
            42,
            enableAi: false,
            enableTechMode: true,
            playerRace: "人類",
            enemyRace: "獸人",
            matchMutators: new MatchMutators(HighPopulation: true));

        Assert.Equal(16, baseline.GetMaxAliveUnits(FactionId.Player));
        Assert.Equal(16, baseline.GetMaxAliveUnits(FactionId.Enemy));
        Assert.Equal(24, boosted.GetMaxAliveUnits(FactionId.Player));
        Assert.Equal(24, boosted.GetMaxAliveUnits(FactionId.Enemy));
    }

    [Fact]
    public void MatchMutators_BlitzEndgame_TriggersAt180SecondsWithHigherBoost()
    {
        var baseline = new BattleSimulation(Data, 42, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var blitz = new BattleSimulation(
            Data,
            42,
            enableAi: false,
            enableTechMode: true,
            playerRace: "人類",
            enemyRace: "獸人",
            matchMutators: new MatchMutators(BlitzEndgame: true));

        SimHarness.StepTicks(baseline, 200 * SimConstants.TicksPerSecond);
        SimHarness.StepTicks(blitz, 200 * SimConstants.TicksPerSecond);

        Assert.False(baseline.IsEndgameAccelerationActive);
        Assert.True(blitz.IsEndgameAccelerationActive);
        Assert.True(blitz.EndgameDamageFactor > 1.0);
        Assert.True(blitz.EndgameMoveSpeedFactor > 1.0);
    }

    [Fact]
    public void MatchMutators_TacticalBarrage_GrantsThreeChargesAndUnlocksAt45Seconds()
    {
        var baseline = new BattleSimulation(Data, 42, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var barrage = new BattleSimulation(
            Data,
            42,
            enableAi: false,
            enableTechMode: true,
            playerRace: "人類",
            enemyRace: "獸人",
            matchMutators: new MatchMutators(TacticalBarrage: true));

        Assert.Equal(1, baseline.Player.TacticalStrikeCharges);
        Assert.Equal(1, baseline.Enemy.TacticalStrikeCharges);
        Assert.Equal(3, barrage.Player.TacticalStrikeCharges);
        Assert.Equal(3, barrage.Enemy.TacticalStrikeCharges);
        Assert.Equal(45.0, barrage.GetTacticalStrikeUnlockRemainingSeconds(), 3);

        SimHarness.StepTicks(barrage, 46 * SimConstants.TicksPerSecond);
        Assert.True(barrage.CanPlayerUseTacticalStrike(out _));
        Assert.True(barrage.TryPlayerTacticalStrike(2400.0, out _));
        Assert.Equal(2, barrage.Player.TacticalStrikeCharges);
    }
}
