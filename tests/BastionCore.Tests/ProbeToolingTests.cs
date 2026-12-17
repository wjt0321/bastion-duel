using BastionDuel.Game;
using BastionDuel.Probe;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Pure logic used by the matrix probe and the exported-package performance
/// probe. The probes still have to run for real; these tests lock the
/// deterministic selection and metric formulas they rely on.
/// </summary>
public sealed class ProbeToolingTests
{
    [Fact]
    public void MatrixCatalog_KeepsTwentyNamedScriptsInStableOrder()
    {
        Assert.Equal(20, MatrixCatalog.Scripts.Count);
        Assert.Equal(20, MatrixCatalog.Scripts.Select(script => script.Name).Distinct().Count());
        Assert.Equal("passive", MatrixCatalog.Scripts[0].Name);
        Assert.Empty(MatrixCatalog.Scripts[0].Plan);
        Assert.Equal("fire+rifle+gryph+mortar", MatrixCatalog.Scripts[^1].Name);
        Assert.Equal(1, MatrixCatalog.SeedFirst);
        Assert.Equal(20, MatrixCatalog.SeedLast);
        Assert.Equal(15000, MatrixCatalog.TickLimit);
        Assert.All(MatrixCatalog.Scripts.Skip(1), script => Assert.NotEmpty(script.Plan));
    }

    [Fact]
    public void MatrixPeakSelector_HighestPeakWins_ThenLowestScriptIndex_ThenLowestSeed()
    {
        var scripts = MatrixCatalog.Scripts;
        MatrixGameRecord Game(int scriptIndex, int seed, int peak, string outcome = "PlayerWin") =>
            new(scripts[scriptIndex].Name, scriptIndex, seed, outcome, 100, 4.0, peak, 50, 1, 1);

        var highest = MatrixPeakSelector.Select(new[]
        {
            Game(2, 1, 40),
            Game(1, 7, 41),
            Game(0, 3, 40),
        }, scripts);
        Assert.Equal(1, highest.ScriptIndex);
        Assert.Equal(7, highest.Seed);
        Assert.Equal(41, highest.PeakAliveUnits);
        Assert.Equal(string.Join(",", scripts[1].Plan), highest.PlanCsv);
        Assert.Equal(scripts[1].Plan, highest.Plan);

        var scriptTie = MatrixPeakSelector.Select(new[]
        {
            Game(5, 1, 30),
            Game(3, 19, 30),
        }, scripts);
        Assert.Equal(3, scriptTie.ScriptIndex);
        Assert.Equal(19, scriptTie.Seed);

        var seedTie = MatrixPeakSelector.Select(new[]
        {
            Game(4, 18, 30),
            Game(4, 2, 30),
            Game(4, 9, 30),
        }, scripts);
        Assert.Equal(4, seedTie.ScriptIndex);
        Assert.Equal(2, seedTie.Seed);
    }

    [Fact]
    public void MatrixPeakSelector_IgnoresUnsettledGames_AndRejectsNoSettledGame()
    {
        var scripts = MatrixCatalog.Scripts;
        var peak = MatrixPeakSelector.Select(new[]
        {
            new MatrixGameRecord(scripts[0].Name, 0, 1, "Timeout", 15000, 600, 999, 100, 0, 0),
            new MatrixGameRecord(scripts[0].Name, 0, 2, "EnemyWin", 100, 4, 8, 50, 0, 0),
        }, scripts);
        Assert.Equal(2, peak.Seed);
        Assert.Equal(8, peak.PeakAliveUnits);

        Assert.Throws<InvalidOperationException>(() => MatrixPeakSelector.Select(new[]
        {
            new MatrixGameRecord(scripts[0].Name, 0, 1, "Exception", 0, 0, 0, 0, 0, 0, "boom"),
        }, scripts));
    }

    [Fact]
    public void PerfAnalyzer_SteadySixtyFps_PassesAllGates()
    {
        var frames = BuildFrames(Enumerable.Repeat((16667L, false), 600).ToArray());
        var analysis = PerfAnalyzer.Analyze(frames);

        Assert.Equal(600, analysis.Frames);
        Assert.Equal(10.0002, analysis.DurationSeconds, 4);
        Assert.Equal(59.9988, analysis.AverageFps, 3);
        Assert.Equal(59.9988, analysis.OnePercentLowFps, 3);
        Assert.Equal(6, analysis.OnePercentSampleCount);
        Assert.Equal(10, analysis.Seconds);
        Assert.Equal(0, analysis.CappedSeconds);
        Assert.Equal(0.0, analysis.CappedSecondRatio);
        Assert.Equal(0, analysis.LongestConsecutiveCappedSeconds);
        Assert.True(analysis.AverageFpsPass);
        Assert.True(analysis.OnePercentLowPass);
        Assert.True(analysis.CappedSecondsPass);
        Assert.True(analysis.NoFiveConsecutiveCappedSecondsPass);
        Assert.True(analysis.Pass);
    }

    [Fact]
    public void PerfAnalyzer_OnePercentLow_IsReciprocalOfMeanSlowestOnePercentFrames()
    {
        var specs = new List<(long, bool)>();
        specs.AddRange(Enumerable.Repeat((10000L, false), 990));
        specs.AddRange(Enumerable.Repeat((100000L, false), 10));
        var analysis = PerfAnalyzer.Analyze(BuildFrames(specs.ToArray()));

        Assert.Equal(10, analysis.OnePercentSampleCount);
        Assert.Equal(100.0, analysis.WorstOnePercentAverageFrameMs, 6);
        Assert.Equal(10.0, analysis.OnePercentLowFps, 6);
        Assert.Equal(1000.0 / 10.9, analysis.AverageFps, 6);
        Assert.True(analysis.AverageFpsPass);
        Assert.False(analysis.OnePercentLowPass);
        Assert.False(analysis.Pass);
        Assert.Equal(100.0, analysis.MaxFrameMs, 6);
    }

    [Fact]
    public void PerfAnalyzer_OnePercentSampleCount_RoundsUp_AndShortRunsStillUseOneSample()
    {
        var specs = new List<(long, bool)>();
        specs.AddRange(Enumerable.Repeat((10000L, false), 99));
        specs.Add((100000L, false));
        specs.Add((100000L, false));
        var analysis = PerfAnalyzer.Analyze(BuildFrames(specs.ToArray()));
        Assert.Equal(2, analysis.OnePercentSampleCount);
        Assert.Equal(100.0, analysis.WorstOnePercentAverageFrameMs, 6);
        Assert.Equal(10.0, analysis.OnePercentLowFps, 6);

        var tiny = PerfAnalyzer.Analyze(BuildFrames(new[] { (20000L, false), (40000L, false) }));
        Assert.Equal(1, tiny.OnePercentSampleCount);
        Assert.Equal(25.0, tiny.OnePercentLowFps, 6);
        Assert.Equal(33.333333, tiny.AverageFps, 5);
    }

    [Fact]
    public void PerfAnalyzer_BucketsFramesByIntervalStart_AndAggregatesPerSecondMonitors()
    {
        var frames = new[]
        {
            new PerfFrame(0, 600_000, 600_000, 60.0, 2.0, 0.5, 3, false, 15, 4),
            new PerfFrame(1, 1_200_000, 600_000, 50.0, 4.0, 0.5, 4, false, 30, 6),
            new PerfFrame(2, 1_800_000, 600_000, 40.0, 6.0, 0.5, 5, false, 45, 8),
        };
        var analysis = PerfAnalyzer.Analyze(frames);

        Assert.Equal(2, analysis.Seconds);
        Assert.Equal(2, analysis.PerSecond.Count);
        var first = analysis.PerSecond[0];
        Assert.Equal(0, first.Second);
        Assert.Equal(2, first.Frames);
        Assert.Equal(1.2, first.DurationSeconds, 6);
        Assert.Equal(2.0 / 1.2, first.AverageFps, 6);
        Assert.Equal(55.0, first.GodotFpsAverage, 6);
        Assert.Equal(3.0, first.GodotProcessMsAverage, 6);
        Assert.Equal(4.0, first.GodotProcessMsMax, 6);
        Assert.Equal(7, first.AdvanceSteps);
        Assert.Equal(30, first.TickEnd);
        Assert.Equal(6, first.AliveUnitsEnd);
        Assert.False(first.CapHit);

        var second = analysis.PerSecond[1];
        Assert.Equal(1, second.Second);
        Assert.Equal(1, second.Frames);
        Assert.Equal(40.0, second.GodotFpsAverage, 6);
        Assert.Equal(45, second.TickEnd);
    }

    [Fact]
    public void PerfAnalyzer_CappedSecondsShare_UsesOneSecondBuckets()
    {
        var specs = Enumerable.Range(0, 200).Select(index => (500_000L, index is 10 or 11 or 20)).ToArray();
        var analysis = PerfAnalyzer.Analyze(BuildFrames(specs));

        Assert.Equal(100, analysis.Seconds);
        Assert.Equal(2, analysis.CappedSeconds);
        Assert.Equal(0.02, analysis.CappedSecondRatio, 6);
        Assert.Equal(1, analysis.LongestConsecutiveCappedSeconds);
        Assert.False(analysis.CappedSecondsPass);
        Assert.True(analysis.NoFiveConsecutiveCappedSecondsPass);
        Assert.False(analysis.Pass);
        Assert.True(analysis.PerSecond[5].CapHit);
        Assert.Equal(2, analysis.PerSecond[5].CapFrames);
        Assert.True(analysis.PerSecond[10].CapHit);
        Assert.False(analysis.PerSecond[11].CapHit);
    }

    [Fact]
    public void PerfAnalyzer_FiveConsecutiveCappedSeconds_FailEvenWhenShareIsUnderOnePercent()
    {
        var specs = Enumerable.Range(0, 1000)
            .Select(index => (1_000_000L, index is >= 100 and <= 104))
            .ToArray();
        var analysis = PerfAnalyzer.Analyze(BuildFrames(specs));

        Assert.Equal(1000, analysis.Seconds);
        Assert.Equal(5, analysis.CappedSeconds);
        Assert.Equal(0.005, analysis.CappedSecondRatio, 6);
        Assert.Equal(5, analysis.LongestConsecutiveCappedSeconds);
        Assert.True(analysis.CappedSecondsPass);
        Assert.False(analysis.NoFiveConsecutiveCappedSecondsPass);
        Assert.False(analysis.Pass);

        var fourInARow = PerfAnalyzer.Analyze(BuildFrames(
            Enumerable.Range(0, 1000)
                .Select(index => (1_000_000L, index is >= 100 and <= 103))
                .ToArray()));
        Assert.Equal(4, fourInARow.LongestConsecutiveCappedSeconds);
        Assert.True(fourInARow.NoFiveConsecutiveCappedSecondsPass);

        var exactlyOnePercent = PerfAnalyzer.Analyze(BuildFrames(
            Enumerable.Range(0, 1000)
                .Select(index => (1_000_000L, index is >= 100 and <= 103 or >= 110 and <= 113 or >= 120 and <= 121))
                .ToArray()));
        // 10 capped seconds in 1000 buckets is exactly the 1% boundary; the
        // longest run is 4 so the separate no-5-consecutive gate still passes.
        Assert.Equal(10, exactlyOnePercent.CappedSeconds);
        Assert.Equal(0.01, exactlyOnePercent.CappedSecondRatio, 6);
        Assert.True(exactlyOnePercent.CappedSecondsPass);
        Assert.Equal(4, exactlyOnePercent.LongestConsecutiveCappedSeconds);
        Assert.True(exactlyOnePercent.NoFiveConsecutiveCappedSecondsPass);
    }

    [Fact]
    public void PerfAnalyzer_UsesContractThresholds_AndRejectsEmptyInput()
    {
        Assert.Equal(55.0, PerfAnalyzer.RequiredAverageFps);
        Assert.Equal(30.0, PerfAnalyzer.RequiredOnePercentLowFps);
        Assert.Equal(0.01, PerfAnalyzer.MaximumCappedSecondRatio);
        Assert.Equal(5, PerfAnalyzer.FiveConsecutiveCappedSecondsLimit);
        Assert.Throws<ArgumentException>(() => PerfAnalyzer.Analyze(Array.Empty<PerfFrame>()));
        Assert.Throws<ArgumentException>(() => PerfAnalyzer.Analyze(new[]
        {
            new PerfFrame(0, 1000, 0, 60, 1, 0, 1, false, 1, 1),
        }));
    }

    private static IReadOnlyList<PerfFrame> BuildFrames(IReadOnlyList<(long FrameMicroseconds, bool CapHit)> specs)
    {
        var frames = new List<PerfFrame>(specs.Count);
        long end = 0;
        for (var index = 0; index < specs.Count; index++)
        {
            var (frameMicroseconds, capHit) = specs[index];
            end += frameMicroseconds;
            frames.Add(new PerfFrame(
                index,
                end,
                frameMicroseconds,
                60.0,
                1.0,
                0.0,
                capHit ? 8 : 1,
                capHit,
                index + 1,
                5));
        }

        return frames;
    }
}
