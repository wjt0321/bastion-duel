namespace BastionDuel.Game;

/// <summary>One real _Process interval recorded by the exported-package perf probe.</summary>
public readonly record struct PerfFrame(
    int Index,
    long EndMicroseconds,
    long FrameMicroseconds,
    double GodotFps,
    double GodotProcessMs,
    double GodotPhysicsProcessMs,
    int AdvanceSteps,
    bool CapHit,
    long Tick,
    int AliveUnits,
    double EngineDeltaMs = 0);

public sealed record PerfSecond(
    int Second,
    int Frames,
    double DurationSeconds,
    double AverageFps,
    double AverageFrameMs,
    double MaxFrameMs,
    double GodotFpsAverage,
    double GodotProcessMsAverage,
    double GodotProcessMsMax,
    long AdvanceSteps,
    int CapFrames,
    bool CapHit,
    long TickEnd,
    int AliveUnitsEnd);

/// <summary>
/// Pure performance statistics for the MVP-PERF-01 gate. Kept free of Godot so
/// the exact formulas used by the exported build are unit-tested.
/// Average FPS = measured frames / measured wall duration.
/// 1% low FPS = 1000 / (mean of the slowest ceil(1% of frames) frame times in ms).
/// Capped seconds = number of 1-second buckets (by frame interval start) that
/// contain at least one frame hitting AdvanceBattle's 8-tick catch-up cap.
/// </summary>
public static class PerfAnalyzer
{
    public const double RequiredAverageFps = 55.0;
    public const double RequiredOnePercentLowFps = 30.0;
    public const double MaximumCappedSecondRatio = 0.01;
    public const int FiveConsecutiveCappedSecondsLimit = 5;

    public static PerfAnalysis Analyze(IReadOnlyList<PerfFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0)
        {
            throw new ArgumentException("At least one frame is required.", nameof(frames));
        }

        foreach (var frame in frames)
        {
            if (frame.FrameMicroseconds <= 0 || frame.EndMicroseconds < frame.FrameMicroseconds)
            {
                throw new ArgumentException(
                    $"Frame {frame.Index} has an invalid interval ({frame.FrameMicroseconds} us, end {frame.EndMicroseconds} us).",
                    nameof(frames));
            }
        }

        var firstStartMicroseconds = frames[0].EndMicroseconds - frames[0].FrameMicroseconds;
        var durationSeconds = (frames[^1].EndMicroseconds - firstStartMicroseconds) / 1_000_000.0;
        if (!(durationSeconds > 0))
        {
            throw new ArgumentException("Measured duration must be positive.", nameof(frames));
        }

        var frameMicroseconds = frames.Select(frame => (double)frame.FrameMicroseconds).ToArray();
        var totalMicroseconds = frameMicroseconds.Sum();
        var averageFps = frames.Count / durationSeconds;
        var meanFrameMs = totalMicroseconds / frames.Count / 1000.0;
        var maxFrameMs = frameMicroseconds.Max() / 1000.0;

        var onePercentSampleCount = Math.Clamp(
            (int)Math.Ceiling(frames.Count * 0.01),
            1,
            frames.Count);
        var slowest = frameMicroseconds
            .OrderByDescending(microseconds => microseconds)
            .Take(onePercentSampleCount)
            .ToArray();
        var worstAverageFrameMs = slowest.Average() / 1000.0;
        var onePercentLowFps = 1000.0 / worstAverageFrameMs;

        var buckets = new List<SecondBucket>();
        foreach (var frame in frames)
        {
            var startMicroseconds = frame.EndMicroseconds - frame.FrameMicroseconds - firstStartMicroseconds;
            var bucketIndex = (int)Math.Floor(Math.Max(0, startMicroseconds) / 1_000_000.0);
            while (buckets.Count <= bucketIndex)
            {
                buckets.Add(new SecondBucket(buckets.Count));
            }

            buckets[bucketIndex].Add(frame);
        }

        var perSecond = buckets.Select(bucket => bucket.Build()).ToArray();
        var cappedSeconds = perSecond.Count(second => second.CapHit);
        var cappedSecondRatio = perSecond.Length == 0 ? 0 : cappedSeconds / (double)perSecond.Length;
        var longestRun = 0;
        var currentRun = 0;
        foreach (var second in perSecond)
        {
            if (second.CapHit)
            {
                currentRun++;
                longestRun = Math.Max(longestRun, currentRun);
            }
            else
            {
                currentRun = 0;
            }
        }

        var averageFpsPass = averageFps >= RequiredAverageFps - 1e-9;
        var onePercentLowPass = onePercentLowFps >= RequiredOnePercentLowFps - 1e-9;
        var cappedSecondsPass = cappedSecondRatio <= MaximumCappedSecondRatio + 1e-12;
        var noFiveConsecutivePass = longestRun < FiveConsecutiveCappedSecondsLimit;
        return new PerfAnalysis
        {
            Frames = frames.Count,
            DurationSeconds = durationSeconds,
            AverageFps = averageFps,
            OnePercentLowFps = onePercentLowFps,
            OnePercentSampleCount = onePercentSampleCount,
            WorstOnePercentAverageFrameMs = worstAverageFrameMs,
            MeanFrameMs = meanFrameMs,
            MaxFrameMs = maxFrameMs,
            MeanGodotFpsMonitor = frames.Average(frame => frame.GodotFps),
            MeanGodotProcessMs = frames.Average(frame => frame.GodotProcessMs),
            MaxGodotProcessMs = frames.Max(frame => frame.GodotProcessMs),
            TotalAdvanceSteps = frames.Sum(frame => (long)frame.AdvanceSteps),
            TotalCapFrames = frames.Count(frame => frame.CapHit),
            Seconds = perSecond.Length,
            CappedSeconds = cappedSeconds,
            CappedSecondRatio = cappedSecondRatio,
            LongestConsecutiveCappedSeconds = longestRun,
            AverageFpsPass = averageFpsPass,
            OnePercentLowPass = onePercentLowPass,
            CappedSecondsPass = cappedSecondsPass,
            NoFiveConsecutiveCappedSecondsPass = noFiveConsecutivePass,
            Pass = averageFpsPass && onePercentLowPass && cappedSecondsPass && noFiveConsecutivePass,
            PerSecond = perSecond,
        };
    }

    private sealed class SecondBucket
    {
        private readonly int _second;
        private int _frames;
        private long _sumFrameMicroseconds;
        private long _maxFrameMicroseconds;
        private double _sumGodotFps;
        private double _sumGodotProcessMs;
        private double _maxGodotProcessMs;
        private long _advanceSteps;
        private int _capFrames;
        private long _tickEnd;
        private int _aliveUnitsEnd;

        public SecondBucket(int second) => _second = second;

        public void Add(PerfFrame frame)
        {
            _frames++;
            _sumFrameMicroseconds += frame.FrameMicroseconds;
            _maxFrameMicroseconds = Math.Max(_maxFrameMicroseconds, frame.FrameMicroseconds);
            _sumGodotFps += frame.GodotFps;
            _sumGodotProcessMs += frame.GodotProcessMs;
            _maxGodotProcessMs = Math.Max(_maxGodotProcessMs, frame.GodotProcessMs);
            _advanceSteps += frame.AdvanceSteps;
            if (frame.CapHit)
            {
                _capFrames++;
            }

            _tickEnd = frame.Tick;
            _aliveUnitsEnd = frame.AliveUnits;
        }

        public PerfSecond Build()
        {
            var durationSeconds = _sumFrameMicroseconds / 1_000_000.0;
            return new PerfSecond(
                _second,
                _frames,
                durationSeconds,
                durationSeconds > 0 ? _frames / durationSeconds : 0,
                _frames > 0 ? _sumFrameMicroseconds / _frames / 1000.0 : 0,
                _maxFrameMicroseconds / 1000.0,
                _frames > 0 ? _sumGodotFps / _frames : 0,
                _frames > 0 ? _sumGodotProcessMs / _frames : 0,
                _maxGodotProcessMs,
                _advanceSteps,
                _capFrames,
                _capFrames > 0,
                _tickEnd,
                _aliveUnitsEnd);
        }
    }
}

public sealed class PerfAnalysis
{
    public int Frames { get; init; }
    public double DurationSeconds { get; init; }
    public double AverageFps { get; init; }
    public double OnePercentLowFps { get; init; }
    public int OnePercentSampleCount { get; init; }
    public double WorstOnePercentAverageFrameMs { get; init; }
    public double MeanFrameMs { get; init; }
    public double MaxFrameMs { get; init; }
    public double MeanGodotFpsMonitor { get; init; }
    public double MeanGodotProcessMs { get; init; }
    public double MaxGodotProcessMs { get; init; }
    public long TotalAdvanceSteps { get; init; }
    public int TotalCapFrames { get; init; }
    public int Seconds { get; init; }
    public int CappedSeconds { get; init; }
    public double CappedSecondRatio { get; init; }
    public int LongestConsecutiveCappedSeconds { get; init; }
    public bool AverageFpsPass { get; init; }
    public bool OnePercentLowPass { get; init; }
    public bool CappedSecondsPass { get; init; }
    public bool NoFiveConsecutiveCappedSecondsPass { get; init; }
    public bool Pass { get; init; }
    public IReadOnlyList<PerfSecond> PerSecond { get; init; } = Array.Empty<PerfSecond>();
}
