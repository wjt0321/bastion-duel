using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

public partial class Main
{
    private const long DevTickLimit = 15000;
    private const int DevWindowWidth = 1280;
    private const int DevWindowHeight = 720;
    private const int PerfWarmupFrameCount = 4;

    private static readonly JsonSerializerOptions DevJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private bool _perfMode;
    private bool _soakMode;
    private string? _perfDirectory;
    private string? _soakDirectory;
    private ulong _scriptedSeed;
    private string[]? _scriptedPlan;
    private string? _scriptedScriptName;
    private int _scriptedPlanIndex;
    private int _lastAdvanceSteps;
    private bool _lastAdvanceCapHit;

    private int _perfWarmupRemaining;
    private bool _perfRecording;
    private bool _perfFinished;
    private long _perfStartUs;
    private long _perfLastUs;
    private int _perfFrameIndex;
    private long _perfMeasureStartTick;
    private long _perfFromTick;
    private long _perfWindowTicks;
    private long _perfEndTick;
    private DateTimeOffset _perfStartedAt;
    private string _perfDirectoryPath = "";
    private readonly List<PerfFrame> _perfFrames = new();

    private ResetAudit? _lastResetAudit;

    private sealed class ResetAudit
    {
        public BattleSimulation Simulation { get; init; } = null!;
        public int Generation { get; init; }
        public bool Ok { get; init; }
        public string Detail { get; init; } = "";
    }

    private static string? ParseModeDirectory(
        string[] args,
        string prefix,
        out bool present,
        out string? error)
    {
        present = false;
        error = null;
        foreach (var arg in args)
        {
            if (!arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            present = true;
            var value = arg[prefix.Length..];
            if (string.IsNullOrWhiteSpace(value))
            {
                error = $"{prefix} requires a directory.";
                return null;
            }

            return Path.GetFullPath(value);
        }

        return null;
    }

    private static bool TryParseSeedArg(string[] args, out ulong seed)
    {
        seed = 0;
        const string prefix = "--seed=";
        foreach (var arg in args)
        {
            if (!arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            return ulong.TryParse(
                arg[prefix.Length..],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out seed) && seed > 0;
        }

        return false;
    }

    private static string[]? ParsePlanArg(string[] args)
    {
        const string prefix = "--plan=";
        foreach (var arg in args)
        {
            if (!arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            return arg[prefix.Length..].Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return null;
    }

    private static string? ParseTextArg(string[] args, string prefix)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                var value = arg[prefix.Length..];
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        return null;
    }

    private bool TryConfigureDeveloperModes(string[] args)
    {
        if (_perfMode)
        {
            if (!TryParseSeedArg(args, out _scriptedSeed))
            {
                GD.PrintErr(
                    "[BastionDuel] perf requires --seed=<positive integer> from the matrix peak target.");
                return false;
            }

            _scriptedPlan = ParsePlanArg(args);
            if (_scriptedPlan is null || _scriptedPlan.Length == 0)
            {
                GD.PrintErr(
                    "[BastionDuel] perf requires --plan=<comma-separated building ids> from the matrix peak target.");
                return false;
            }

            _scriptedScriptName = ParseTextArg(args, "--script=");

            // Optional fixed-window perf probes for frame-time before/after comparisons.
            var fromTickText = ParseTextArg(args, "--perf-from-tick=");
            if (fromTickText is not null)
            {
                if (!long.TryParse(fromTickText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fromTick) || fromTick < 0)
                {
                    GD.PrintErr("[BastionDuel] --perf-from-tick requires a non-negative integer tick.");
                    return false;
                }

                _perfFromTick = fromTick;
            }

            var secondsText = ParseTextArg(args, "--perf-seconds=");
            if (secondsText is not null)
            {
                if (!double.TryParse(secondsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
                    !double.IsFinite(seconds) || seconds <= 0 || seconds > 600)
                {
                    GD.PrintErr("[BastionDuel] --perf-seconds requires seconds in (0, 600].");
                    return false;
                }

                _perfWindowTicks = (long)Math.Round(seconds * SimConstants.TicksPerSecond);
            }
        }
        else if (_soakMode)
        {
            _scriptedPlan = ProbeCombatPlan.ToArray();
            _scriptedSeed = FirstSeed;
        }
        else
        {
            return true;
        }

        var unknown = _scriptedPlan
            .Where(id => !_slice.Buildings.Contains(id, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (unknown.Length > 0)
        {
            GD.PrintErr(
                $"[BastionDuel] developer probe plan references ids outside the current slice: {string.Join(",", unknown)}");
            return false;
        }

        return true;
    }

    private void ConfigureDevWindow()
    {
        var window = GetWindow();
        if (window.Mode != Window.ModeEnum.Windowed)
        {
            window.Mode = Window.ModeEnum.Windowed;
        }

        window.Size = new Vector2I(DevWindowWidth, DevWindowHeight);
    }

    /// <summary>
    /// Developer perf/soak probes replay the matrix script through the same
    /// TryPlayerAction entry point the player hotkeys use, once per simulated
    /// tick (after Step) so the deterministic script timing matches the probe.
    /// Ordinary launch/capture never sets a scripted plan.
    /// </summary>
    private void TryAdvanceScriptedPlan()
    {
        if (_scriptedPlan is null || _sim is null || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        if (_scriptedPlanIndex >= _scriptedPlan.Length)
        {
            return;
        }

        if (_sim.TryPlayerAction(_scriptedPlan[_scriptedPlanIndex], out var message))
        {
            _scriptedPlanIndex++;
            SetStatus(message, isError: false);
        }
    }

    private int CountAliveUnits()
    {
        var alive = 0;
        foreach (var unit in _sim.Units)
        {
            if (unit.IsAlive)
            {
                alive++;
            }
        }

        return alive;
    }

    private int CountStatuses()
    {
        var count = 0;
        foreach (var unit in _sim.Units)
        {
            count += _sim.GetStatuses(unit.InstanceId).Count;
        }

        return count;
    }

    private void RecordSoakResetAudit()
    {
        if (!_soakMode)
        {
            return;
        }

        var sim = _sim;
        var player = sim.Player;
        var enemy = sim.Enemy;
        var statuses = CountStatuses();
        var slotsEmpty = player.Slots.All(slot => slot is null) && enemy.Slots.All(slot => slot is null);
        var actions = sim.GetPlayerActions();
        var actionInputReset =
            _actionButtons.Length == actions.Count &&
            _actionButtons.Select((button, index) => button.Disabled == !actions[index].Enabled).All(ok => ok) &&
            !_restartButton.Disabled;
        var ok =
            ReferenceEquals(_view.Simulation, sim) &&
            sim.Tick == 0 &&
            sim.Outcome == BattleOutcome.Ongoing &&
            sim.Units.Count == 0 &&
            sim.Projectiles.Count == 0 &&
            statuses == 0 &&
            sim.RngState == _freshRngState &&
            player.Gold == _slice.StartingGold &&
            player.Lumber == _slice.StartingLumber &&
            player.CastleHp == _slice.Castle.MaxHp &&
            player.Kills == 0 &&
            player.UnitsLost == 0 &&
            player.UnitsSpawned == 0 &&
            player.BountyGoldEarned == 0 &&
            slotsEmpty &&
            enemy.Gold == _slice.StartingGold &&
            enemy.Lumber == _slice.StartingLumber &&
            enemy.CastleHp == _slice.Castle.MaxHp &&
            enemy.Kills == 0 &&
            enemy.UnitsLost == 0 &&
            enemy.UnitsSpawned == 0 &&
            enemy.BountyGoldEarned == 0 &&
            sim.GetLaneOwner() is null &&
            !_paused &&
            !_view.Paused &&
            _accumulator == 0 &&
            !_resultShown &&
            !_pausePanel.Visible &&
            !_resultPanel.Visible &&
            actionInputReset;
        _lastResetAudit = new ResetAudit
        {
            Simulation = sim,
            Generation = _battleGeneration,
            Ok = ok,
            Detail =
                $"new_sim=True generation={_battleGeneration} tick={sim.Tick} outcome={sim.Outcome} units={sim.Units.Count} " +
                $"projectiles={sim.Projectiles.Count} statuses={statuses} rng_initial={sim.RngState == _freshRngState} " +
                $"player_gold={player.Gold} player_lumber={player.Lumber} player_hp={player.CastleHp:0} " +
                $"player_stats={player.Kills}/{player.UnitsLost}/{player.UnitsSpawned}/{player.BountyGoldEarned} " +
                $"enemy_gold={enemy.Gold} enemy_lumber={enemy.Lumber} enemy_hp={enemy.CastleHp:0} " +
                $"enemy_stats={enemy.Kills}/{enemy.UnitsLost}/{enemy.UnitsSpawned}/{enemy.BountyGoldEarned} " +
                $"slots_empty={slotsEmpty} lane_owner_initial={sim.GetLaneOwner() is null} " +
                $"paused={_paused} view_paused={_view.Paused} accumulator={_accumulator} result_shown={_resultShown} " +
                $"panels_hidden={!_pausePanel.Visible && !_resultPanel.Visible} view_simulation_matches={ReferenceEquals(_view.Simulation, sim)} " +
                $"action_input_reset={actionInputReset}",
        };
    }

    private void BeginPerfMode()
    {
        _perfDirectoryPath = _perfDirectory!;
        Directory.CreateDirectory(_perfDirectoryPath);
        _perfStartedAt = DateTimeOffset.UtcNow;
        _perfEndTick = 0;
        if (_perfFromTick > 0)
        {
            while (_sim.Tick < _perfFromTick && _sim.Outcome == BattleOutcome.Ongoing)
            {
                _sim.Step();
                TryAdvanceScriptedPlan();
            }
        }

        UiLayout.CameraAutoFollowFrontline = true;
        UiLayout.SetCameraState(UiLayout.DefaultTacticalZoom, ComputeFrontlineWorldX(), immediate: true);
        if (_perfWindowTicks > 0)
        {
            _perfEndTick = _sim.Tick + _perfWindowTicks;
        }

        _perfWarmupRemaining = PerfWarmupFrameCount;
        _perfRecording = false;
        _perfFinished = false;
        _perfFrames.Clear();
        _perfFrameIndex = 0;
        _perfStartUs = 0;
        _perfLastUs = 0;
        _perfMeasureStartTick = 0;
        var window = GetWindow();
        var config = new
        {
            schema = "bastionduel.mvp-perf.config.v1",
            startedAtUtc = _perfStartedAt.ToString("o", CultureInfo.InvariantCulture),
            seed = _scriptedSeed,
            script = _scriptedScriptName,
            plan = _scriptedPlan,
            tickLimit = DevTickLimit,
            perfFromTick = _perfFromTick,
            perfWindowTicks = _perfWindowTicks,
            requestedWindow = new { width = DevWindowWidth, height = DevWindowHeight },
            actualWindow = new
            {
                width = window.Size.X,
                height = window.Size.Y,
                mode = window.Mode.ToString(),
                viewportVisibleRect = $"{GetViewport().GetVisibleRect().Size.X}x{GetViewport().GetVisibleRect().Size.Y}",
            },
            warmupFrames = PerfWarmupFrameCount,
            thresholds = new
            {
                minimumAverageFps = PerfAnalyzer.RequiredAverageFps,
                minimumOnePercentLowFps = PerfAnalyzer.RequiredOnePercentLowFps,
                maximumCappedSecondRatio = PerfAnalyzer.MaximumCappedSecondRatio,
                fiveConsecutiveCappedSecondsLimit = PerfAnalyzer.FiveConsecutiveCappedSecondsLimit,
            },
        };
        File.WriteAllText(
            Path.Combine(_perfDirectoryPath, "perf-config.json"),
            JsonSerializer.Serialize(config, DevJsonOptions) + "\n",
            new UTF8Encoding(false));
        GD.Print(
            $"[BastionDuel] perf begin | dir={_perfDirectoryPath} seed={_scriptedSeed} script={_scriptedScriptName ?? "custom"} " +
            $"plan={string.Join(",", _scriptedPlan!)} window={window.Size} mode={window.Mode} warmup_frames={PerfWarmupFrameCount}");
    }

    private void AfterPerfProcessFrame(long nowUs, double delta)
    {
        if (!_perfMode || _perfFinished)
        {
            return;
        }

        try
        {
            if (!_perfRecording)
            {
                if (_perfWarmupRemaining <= 0)
                {
                    return;
                }

                _perfWarmupRemaining--;
                if (_perfWarmupRemaining > 0)
                {
                    return;
                }

                var windowSize = GetWindow().Size;
                if (windowSize != new Vector2I(DevWindowWidth, DevWindowHeight))
                {
                    throw new InvalidOperationException(
                        $"perf requires a {DevWindowWidth}x{DevWindowHeight} window but it is {windowSize}.");
                }

                _perfStartUs = nowUs;
                _perfLastUs = nowUs;
                _perfMeasureStartTick = _sim.Tick;
                _perfRecording = true;
                GD.Print(
                    $"[BastionDuel] perf recording | tick={_sim.Tick} window={windowSize} " +
                    $"visible_rect={GetViewport().GetVisibleRect().Size} frames={_perfFrames.Count}");
                return;
            }

            var frameUs = nowUs - _perfLastUs;
            if (frameUs <= 0)
            {
                frameUs = 1;
            }

            _perfLastUs = nowUs;
            var frame = new PerfFrame(
                _perfFrameIndex,
                nowUs - _perfStartUs,
                frameUs,
                Performance.GetMonitor(Performance.Monitor.TimeFps),
                Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0,
                Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0,
                _lastAdvanceSteps,
                _lastAdvanceCapHit,
                _sim.Tick,
                CountAliveUnits(),
                delta * 1000.0);
            _perfFrames.Add(frame);
            _perfFrameIndex++;
            if (_perfEndTick > 0)
            {
                if (_sim.Tick >= _perfEndTick || _sim.Outcome != BattleOutcome.Ongoing)
                {
                    FinalizePerf();
                    return;
                }

                return;
            }

            if (_sim.Outcome == BattleOutcome.Ongoing)
            {
                if (_sim.Tick >= DevTickLimit)
                {
                    FailPerf($"battle did not settle within {DevTickLimit} ticks (outcome=Ongoing).");
                }

                return;
            }

            if (_resultShown)
            {
                FinalizePerf();
            }
        }
        catch (Exception exception)
        {
            FailPerf($"perf probe exception: {exception}");
        }
    }

    private void FinalizePerf()
    {
        if (_perfFinished)
        {
            return;
        }

        var analysis = PerfAnalyzer.Analyze(_perfFrames);
        var window = GetWindow();
        var windowOk = window.Size == new Vector2I(DevWindowWidth, DevWindowHeight);
        var settled = _sim.Outcome is BattleOutcome.PlayerWin or BattleOutcome.EnemyWin;
        var pass = _perfEndTick > 0
            ? analysis.Pass && windowOk
            : analysis.Pass && windowOk && settled;
        var directory = _perfDirectoryPath;
        var invariant = CultureInfo.InvariantCulture;

        var framesCsv = new StringBuilder();
        framesCsv.AppendLine(
            "frame,elapsed_s,frame_time_ms,engine_delta_ms,godot_fps,godot_process_ms,godot_physics_process_ms,advance_steps,cap_hit,tick,alive_units");
        foreach (var frame in _perfFrames)
        {
            framesCsv.Append(frame.Index.ToString(invariant)).Append(',')
                .Append((frame.EndMicroseconds / 1_000_000.0).ToString("0.000000", invariant)).Append(',')
                .Append((frame.FrameMicroseconds / 1000.0).ToString("0.0000", invariant)).Append(',')
                .Append(frame.EngineDeltaMs.ToString("0.0000", invariant)).Append(',')
                .Append(frame.GodotFps.ToString("0.000", invariant)).Append(',')
                .Append(frame.GodotProcessMs.ToString("0.000", invariant)).Append(',')
                .Append(frame.GodotPhysicsProcessMs.ToString("0.000", invariant)).Append(',')
                .Append(frame.AdvanceSteps.ToString(invariant)).Append(',')
                .Append(frame.CapHit ? "1" : "0").Append(',')
                .Append(frame.Tick.ToString(invariant)).Append(',')
                .Append(frame.AliveUnits.ToString(invariant)).AppendLine();
        }

        File.WriteAllText(Path.Combine(directory, "perf-frames.csv"), framesCsv.ToString(), new UTF8Encoding(false));

        var secondsCsv = new StringBuilder();
        secondsCsv.AppendLine(
            "second,frames,duration_s,avg_fps,avg_frame_ms,max_frame_ms,godot_fps_avg,godot_process_ms_avg,godot_process_ms_max,advance_steps,cap_frames,cap_hit,tick_end,alive_units_end");
        foreach (var second in analysis.PerSecond)
        {
            secondsCsv.Append(second.Second.ToString(invariant)).Append(',')
                .Append(second.Frames.ToString(invariant)).Append(',')
                .Append(second.DurationSeconds.ToString("0.000000", invariant)).Append(',')
                .Append(second.AverageFps.ToString("0.000", invariant)).Append(',')
                .Append(second.AverageFrameMs.ToString("0.0000", invariant)).Append(',')
                .Append(second.MaxFrameMs.ToString("0.0000", invariant)).Append(',')
                .Append(second.GodotFpsAverage.ToString("0.000", invariant)).Append(',')
                .Append(second.GodotProcessMsAverage.ToString("0.000", invariant)).Append(',')
                .Append(second.GodotProcessMsMax.ToString("0.000", invariant)).Append(',')
                .Append(second.AdvanceSteps.ToString(invariant)).Append(',')
                .Append(second.CapFrames.ToString(invariant)).Append(',')
                .Append(second.CapHit ? "1" : "0").Append(',')
                .Append(second.TickEnd.ToString(invariant)).Append(',')
                .Append(second.AliveUnitsEnd.ToString(invariant)).AppendLine();
        }

        File.WriteAllText(Path.Combine(directory, "perf-seconds.csv"), secondsCsv.ToString(), new UTF8Encoding(false));

        var endedAt = DateTimeOffset.UtcNow;
        var versionInfo = Engine.GetVersionInfo();
        var engineVersion = versionInfo.TryGetValue("string", out var version) ? version.AsString() : "unknown";
        var visibleRect = GetViewport().GetVisibleRect().Size;
        var summary = new
        {
            schema = "bastionduel.mvp-perf.v1",
            pass,
            outcome = _sim.Outcome.ToString(),
            totalTicks = _sim.Tick,
            measuredStartTick = _perfMeasureStartTick,
            seed = _scriptedSeed,
            script = _scriptedScriptName,
            plan = _scriptedPlan,
            planCompleted = _scriptedPlanIndex,
            planLength = _scriptedPlan?.Length,
            executablePath = OS.GetExecutablePath(),
            startedAtUtc = _perfStartedAt.ToString("o", invariant),
            endedAtUtc = endedAt.ToString("o", invariant),
            window = new
            {
                width = window.Size.X,
                height = window.Size.Y,
                mode = window.Mode.ToString(),
                visibleRectWidth = visibleRect.X,
                visibleRectHeight = visibleRect.Y,
                requiredWidth = DevWindowWidth,
                requiredHeight = DevWindowHeight,
                windowOk,
            },
            thresholds = new
            {
                minimumAverageFps = PerfAnalyzer.RequiredAverageFps,
                minimumOnePercentLowFps = PerfAnalyzer.RequiredOnePercentLowFps,
                maximumCappedSecondRatio = PerfAnalyzer.MaximumCappedSecondRatio,
                fiveConsecutiveCappedSecondsLimit = PerfAnalyzer.FiveConsecutiveCappedSecondsLimit,
            },
            gates = new
            {
                averageFps = analysis.AverageFpsPass,
                onePercentLow = analysis.OnePercentLowPass,
                cappedSecondsShare = analysis.CappedSecondsPass,
                noFiveConsecutiveCappedSeconds = analysis.NoFiveConsecutiveCappedSecondsPass,
                window1280x720 = windowOk,
                settled = settled,
            },
            frames = analysis.Frames,
            durationSeconds = analysis.DurationSeconds,
            averageFps = analysis.AverageFps,
            onePercentLowFps = analysis.OnePercentLowFps,
            onePercentSampleCount = analysis.OnePercentSampleCount,
            worstOnePercentAverageFrameMs = analysis.WorstOnePercentAverageFrameMs,
            meanFrameMs = analysis.MeanFrameMs,
            maxFrameMs = analysis.MaxFrameMs,
            meanGodotFpsMonitor = analysis.MeanGodotFpsMonitor,
            meanGodotProcessMs = analysis.MeanGodotProcessMs,
            maxGodotProcessMs = analysis.MaxGodotProcessMs,
            totalAdvanceSteps = analysis.TotalAdvanceSteps,
            totalCapFrames = analysis.TotalCapFrames,
            seconds = analysis.Seconds,
            cappedSeconds = analysis.CappedSeconds,
            cappedSecondRatio = analysis.CappedSecondRatio,
            longestConsecutiveCappedSeconds = analysis.LongestConsecutiveCappedSeconds,
            hardware = new
            {
                os = OS.GetName(),
                osVersion = OS.GetVersion(),
                processorCount = OS.GetProcessorCount(),
                videoAdapter = RenderingServer.GetVideoAdapterName(),
                videoVendor = RenderingServer.GetVideoAdapterVendor(),
                engineVersion,
            },
        };
        File.WriteAllText(
            Path.Combine(directory, "perf-summary.json"),
            JsonSerializer.Serialize(summary, DevJsonOptions) + "\n",
            new UTF8Encoding(false));

        var text = new StringBuilder();
        text.AppendLine("BastionDuel MVP PERF — exported package real-time performance run");
        text.AppendLine($"pass={pass}");
        text.AppendLine($"seed={_scriptedSeed} script={_scriptedScriptName ?? "custom"} plan={string.Join(",", _scriptedPlan!)}");
        text.AppendLine($"window={window.Size.X}x{window.Size.Y} mode={window.Mode} window_ok={windowOk}");
        text.AppendLine($"outcome={_sim.Outcome} total_ticks={_sim.Tick} measured_start_tick={_perfMeasureStartTick}");
        text.AppendLine($"started_at_utc={_perfStartedAt:o} ended_at_utc={endedAt:o}");
        text.AppendLine($"duration_s={analysis.DurationSeconds:F6} frames={analysis.Frames}");
        text.AppendLine($"average_fps={analysis.AverageFps:F4} gate>=55 pass={analysis.AverageFpsPass}");
        text.AppendLine(
            $"one_percent_low_fps={analysis.OnePercentLowFps:F4} gate>=30 pass={analysis.OnePercentLowPass} " +
            $"sample_count={analysis.OnePercentSampleCount} worst_one_percent_avg_frame_ms={analysis.WorstOnePercentAverageFrameMs:F4}");
        text.AppendLine($"mean_frame_ms={analysis.MeanFrameMs:F4} max_frame_ms={analysis.MaxFrameMs:F4}");
        text.AppendLine(
            $"godot_performance_time_fps_mean={analysis.MeanGodotFpsMonitor:F4} " +
            $"godot_performance_time_process_mean_ms={analysis.MeanGodotProcessMs:F4} " +
            $"max_ms={analysis.MaxGodotProcessMs:F4}");
        text.AppendLine(
            $"seconds={analysis.Seconds} capped_seconds={analysis.CappedSeconds} " +
            $"capped_second_ratio={analysis.CappedSecondRatio:F6} gate<=0.01 pass={analysis.CappedSecondsPass}");
        text.AppendLine(
            $"longest_consecutive_capped_seconds={analysis.LongestConsecutiveCappedSeconds} " +
            $"gate<5 pass={analysis.NoFiveConsecutiveCappedSecondsPass} total_cap_frames={analysis.TotalCapFrames}");
        text.AppendLine(
            $"hardware: {OS.GetName()} {OS.GetVersion()}, logical_processors={OS.GetProcessorCount()}, " +
            $"video_adapter={RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}), engine={engineVersion}");
        File.WriteAllText(Path.Combine(directory, "perf-summary.txt"), text.ToString(), new UTF8Encoding(false));

        _perfFinished = true;
        GD.Print(
            $"[BastionDuel] perf complete | pass={pass} outcome={_sim.Outcome} ticks={_sim.Tick} frames={analysis.Frames} " +
            $"avg_fps={analysis.AverageFps:0.000} one_pct_low={analysis.OnePercentLowFps:0.000} " +
            $"capped_seconds={analysis.CappedSeconds}/{analysis.Seconds} ratio={analysis.CappedSecondRatio:0.000000} " +
            $"longest_capped={analysis.LongestConsecutiveCappedSeconds} window_ok={windowOk}");
        GetTree().Quit(pass ? 0 : 1);
    }

    private void FailPerf(string message)
    {
        if (_perfFinished)
        {
            return;
        }

        _perfFinished = true;
        var directory = string.IsNullOrEmpty(_perfDirectoryPath)
            ? (_perfDirectory ?? Path.Combine(Path.GetTempPath(), "bastionduel-perf-failed"))
            : _perfDirectoryPath;
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "perf-error.txt"),
                DateTimeOffset.UtcNow.ToString("o") + " " + message + "\n",
                new UTF8Encoding(false));
        }
        catch
        {
            // The failure marker is best effort; the nonzero exit and stderr still report it.
        }

        GD.PrintErr($"[BastionDuel] perf failed: {message}");
        GetTree().Quit(1);
    }
}
