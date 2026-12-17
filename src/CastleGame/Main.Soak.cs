using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

internal sealed class SoakMemorySummary
{
    public int Samples { get; set; }
    public double StartWorkingSetMb { get; set; }
    public double EndWorkingSetMb { get; set; }
    public double MinWorkingSetMb { get; set; }
    public double MaxWorkingSetMb { get; set; }
    public double StartPrivateMb { get; set; }
    public double EndPrivateMb { get; set; }
    public double MinPrivateMb { get; set; }
    public double MaxPrivateMb { get; set; }
    public double StartManagedHeapMb { get; set; }
    public double EndManagedHeapMb { get; set; }
    public double MinManagedHeapMb { get; set; }
    public double MaxManagedHeapMb { get; set; }
    public double StartGodotStaticBytes { get; set; }
    public double EndGodotStaticBytes { get; set; }
    public double StartObjectCount { get; set; }
    public double EndObjectCount { get; set; }
    public double StartNodeCount { get; set; }
    public double EndNodeCount { get; set; }
}

internal sealed class SoakCycleRecord
{
    public int Cycle { get; set; }
    public ulong Seed { get; set; }
    public long PreviousTick { get; set; }
    public string PreviousOutcome { get; set; } = "";
    public int PreviousUnits { get; set; }
    public int PreviousProjectiles { get; set; }
    public int PreviousStatuses { get; set; }
    public int PreviousSlots { get; set; }
    public bool RestartViaRKey { get; set; }
    public bool NewSimulation { get; set; }
    public bool FreshCountsAtReset { get; set; }
    public string ResetAudit { get; set; } = "";
    public bool OldSimulationFrozen { get; set; }
    public double RuntimeWallSeconds { get; set; }
    public double ActiveBattleSeconds { get; set; }
    public long TickAtCheckpoint { get; set; }
    public string OutcomeAtCheckpoint { get; set; } = "";
    public int UnitsAtCheckpoint { get; set; }
    public int ProjectilesAtCheckpoint { get; set; }
    public int StatusesAtCheckpoint { get; set; }
    public bool PauseKeyFrozeSimulation { get; set; }
    public bool ResumeMouseAdvanced { get; set; }
    public bool InputProbeOk { get; set; }
    public double WorkingSetStartMb { get; set; }
    public double WorkingSetEndMb { get; set; }
    public string CheckpointAtUtc { get; set; } = "";
}

internal sealed class SoakSummary
{
    public string Schema { get; set; } = "bastionduel.mvp-soak.v1";
    public string Status { get; set; } = "running";
    public bool Pass { get; set; }
    public string? Failure { get; set; }
    public string StartedAtUtc { get; set; } = "";
    public string StartedAtLocal { get; set; } = "";
    public string UpdatedAtUtc { get; set; } = "";
    public string EndedAtUtc { get; set; } = "";
    public string EndedAtLocal { get; set; } = "";
    public string Phase { get; set; } = "starting";
    public double WallSeconds { get; set; }
    public double RequiredWallSeconds { get; set; }
    public double MinimumRestartRuntimeSeconds { get; set; }
    public int RequiredRestarts { get; set; }
    public double RestartTargetSeconds { get; set; }
    public int CurrentCycle { get; set; }
    public int RestartsCompleted { get; set; }
    public string InitialBattleOutcome { get; set; } = "";
    public int InitialBattleSeed { get; set; }
    public string[] InitialBattlePlan { get; set; } = Array.Empty<string>();
    public bool InitialBattleCompleted { get; set; }
    public long InitialBattleTicks { get; set; }
    public double InitialBattleWallSeconds { get; set; }
    public string ExecutablePath { get; set; } = "";
    public string Os { get; set; } = "";
    public string OsVersion { get; set; } = "";
    public string EngineVersion { get; set; } = "";
    public string VideoAdapter { get; set; } = "";
    public string VideoVendor { get; set; } = "";
    public int ProcessorCount { get; set; }
    public int ProcessId { get; set; }
    public List<SoakCycleRecord> Cycles { get; set; } = new();
    public SoakMemorySummary Memory { get; set; } = new();
    public bool WallAtLeastThirtyMinutes { get; set; }
    public bool InitialBattleSettled { get; set; }
    public bool TwentyRestartsCompleted { get; set; }
    public bool EveryRestartRanAtLeastSixtySeconds { get; set; }
    public bool EveryRestartFreshState { get; set; }
    public bool EveryInputProbePassed { get; set; }
}

public partial class Main
{
    private const double SoakRequiredWallSeconds = 1800.0;
    private const double SoakMinimumRestartRuntimeSeconds = 60.0;
    private const double SoakRestartTargetSeconds = 80.0;
    private const int SoakRequiredRestarts = 20;
    // Keep a deliberate margin over the 30 minute contract; normal completion
    // lands around 30.5-31 minutes because each restart runs at least 80s.
    private const double SoakFinalWallTargetSeconds = 1815.0;

    private static double CurrentWorkingSetMb()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        process.Refresh();
        return process.WorkingSet64 / 1048576.0;
    }

    private static void WriteSoakSummary(string summaryPath, string directory, SoakSummary summary)
    {
        File.WriteAllText(
            summaryPath,
            JsonSerializer.Serialize(summary, DevJsonOptions) + "\n",
            new UTF8Encoding(false));

        var invariant = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.AppendLine("BastionDuel MVP SOAK — exported package real-time long run");
        text.AppendLine($"status={summary.Status} pass={summary.Pass}");
        text.AppendLine($"started_at_utc={summary.StartedAtUtc}");
        text.AppendLine($"ended_at_utc={summary.EndedAtUtc}");
        text.AppendLine($"wall_seconds={summary.WallSeconds.ToString("0.000", invariant)} required={summary.RequiredWallSeconds.ToString("0", invariant)}");
        text.AppendLine($"initial_battle: seed={summary.InitialBattleSeed} completed={summary.InitialBattleCompleted} outcome={summary.InitialBattleOutcome} ticks={summary.InitialBattleTicks} wall_seconds={summary.InitialBattleWallSeconds.ToString("0.000", invariant)}");
        text.AppendLine($"restarts_completed={summary.RestartsCompleted} required={summary.RequiredRestarts} minimum_restart_runtime_seconds={summary.MinimumRestartRuntimeSeconds.ToString("0", invariant)} restart_target_seconds={summary.RestartTargetSeconds.ToString("0", invariant)}");
        text.AppendLine("conditions: " +
            $"wall>=1800:{summary.WallAtLeastThirtyMinutes} initial_settled:{summary.InitialBattleSettled} " +
            $"restarts==20:{summary.TwentyRestartsCompleted} every_runtime>=60:{summary.EveryRestartRanAtLeastSixtySeconds} " +
            $"every_fresh_state:{summary.EveryRestartFreshState} every_input_probe:{summary.EveryInputProbePassed}");
        text.AppendLine($"executable={summary.ExecutablePath}");
        text.AppendLine($"os={summary.Os} {summary.OsVersion} engine={summary.EngineVersion} video={summary.VideoAdapter} ({summary.VideoVendor}) logical_processors={summary.ProcessorCount} pid={summary.ProcessId}");
        if (summary.Failure is not null)
        {
            text.AppendLine("failure=" + summary.Failure.Replace("\r", " ").Replace("\n", " | "));
        }

        text.AppendLine();
        text.AppendLine("[restart cycles]");
        text.AppendLine("cycle\tseed\truntime_wall_s\tactive_battle_s\ttick\toutcome\tunits\tprojectiles\tstatuses\tinput_ok\tfresh_at_reset\told_sim_frozen\tpre_tick\tpre_units\tpre_projectiles\tpre_statuses\tpre_slots");
        foreach (var cycle in summary.Cycles)
        {
            text.AppendLine(string.Join('\t',
                cycle.Cycle,
                cycle.Seed,
                cycle.RuntimeWallSeconds.ToString("0.00", invariant),
                cycle.ActiveBattleSeconds.ToString("0.00", invariant),
                cycle.TickAtCheckpoint,
                cycle.OutcomeAtCheckpoint,
                cycle.UnitsAtCheckpoint,
                cycle.ProjectilesAtCheckpoint,
                cycle.StatusesAtCheckpoint,
                cycle.InputProbeOk,
                cycle.FreshCountsAtReset,
                cycle.OldSimulationFrozen,
                cycle.PreviousTick,
                cycle.PreviousUnits,
                cycle.PreviousProjectiles,
                cycle.PreviousStatuses,
                cycle.PreviousSlots));
        }

        var memory = summary.Memory;
        text.AppendLine();
        text.AppendLine("[memory note only — no unverified threshold]");
        text.AppendLine(
            $"samples={memory.Samples} working_set_mb start={memory.StartWorkingSetMb:0.0} min={memory.MinWorkingSetMb:0.0} max={memory.MaxWorkingSetMb:0.0} end={memory.EndWorkingSetMb:0.0}; " +
            $"private_mb start={memory.StartPrivateMb:0.0} end={memory.EndPrivateMb:0.0} max={memory.MaxPrivateMb:0.0}; " +
            $"managed_heap_mb start={memory.StartManagedHeapMb:0.0} end={memory.EndManagedHeapMb:0.0} max={memory.MaxManagedHeapMb:0.0}; " +
            $"godot_static_bytes start={memory.StartGodotStaticBytes:0} end={memory.EndGodotStaticBytes:0}; " +
            $"godot_objects start={memory.StartObjectCount:0} end={memory.EndObjectCount:0}; godot_nodes start={memory.StartNodeCount:0} end={memory.EndNodeCount:0}");
        text.AppendLine("raw 1 Hz heartbeat: soak-heartbeat.csv; events: soak-events.log; live state snapshots: soak-state.json");
        File.WriteAllText(Path.Combine(directory, "soak-summary.txt"), text.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// Real-time exported-package soak: one full battle followed by 20
    /// consecutive R-key restarts, each actually running >= 60s (target 80s),
    /// with a total process wall clock of at least 30 minutes. Progress is
    /// flushed to heartbeat/event/state files throughout; exit 0 only when all
    /// contract conditions pass.
    /// </summary>
    private async Task RunSoakAsync()
    {
        var directory = _soakDirectory!;
        Directory.CreateDirectory(directory);
        var summaryPath = Path.Combine(directory, "soak-summary.json");
        var statePath = Path.Combine(directory, "soak-state.json");
        var heartbeatPath = Path.Combine(directory, "soak-heartbeat.csv");
        var eventsPath = Path.Combine(directory, "soak-events.log");
        var soakStart = Stopwatch.GetTimestamp();
        var startedAt = DateTimeOffset.Now;
        var summary = new SoakSummary
        {
            Status = "running",
            Phase = "starting",
            StartedAtUtc = startedAt.UtcDateTime.ToString("o", CultureInfo.InvariantCulture),
            StartedAtLocal = startedAt.ToString("o", CultureInfo.InvariantCulture),
            RequiredWallSeconds = SoakRequiredWallSeconds,
            MinimumRestartRuntimeSeconds = SoakMinimumRestartRuntimeSeconds,
            RequiredRestarts = SoakRequiredRestarts,
            RestartTargetSeconds = SoakRestartTargetSeconds,
            InitialBattleSeed = (int)_scriptedSeed,
            InitialBattlePlan = _scriptedPlan?.ToArray() ?? Array.Empty<string>(),
            ExecutablePath = OS.GetExecutablePath(),
            Os = OS.GetName(),
            OsVersion = OS.GetVersion(),
            VideoAdapter = RenderingServer.GetVideoAdapterName(),
            VideoVendor = RenderingServer.GetVideoAdapterVendor(),
            ProcessorCount = OS.GetProcessorCount(),
            ProcessId = System.Environment.ProcessId,
        };
        var versionInfo = Engine.GetVersionInfo();
        summary.EngineVersion = versionInfo.TryGetValue("string", out var engineVersion)
            ? engineVersion.AsString()
            : "unknown";

        StreamWriter? events = null;
        StreamWriter? heartbeatWriter = null;
        var nextHeartbeatSecond = 0.0;
        var nextStateWriteSecond = 0.0;
        double cycleElapsedForHeartbeat = 0;
        double activeForHeartbeat = 0;
        var invariant = CultureInfo.InvariantCulture;

        double Elapsed() => Stopwatch.GetElapsedTime(soakStart).TotalSeconds;

        void Event(string message)
        {
            var line = $"{DateTimeOffset.UtcNow.ToString("o", invariant)} {message}";
            events?.WriteLine(line);
            GD.Print($"[BastionDuel] soak {message}");
        }

        void WriteState(string status, string phase)
        {
            summary.Status = status;
            summary.Phase = phase;
            summary.UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("o", invariant);
            summary.WallSeconds = Elapsed();
            try
            {
                var temporary = statePath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(summary, DevJsonOptions) + "\n", new UTF8Encoding(false));
                File.Move(temporary, statePath, true);
            }
            catch (Exception exception)
            {
                GD.PrintErr($"[BastionDuel] soak state write failed: {exception.Message}");
            }
        }

        void Heartbeat(bool force)
        {
            var elapsed = Elapsed();
            if (!force && elapsed < nextHeartbeatSecond)
            {
                return;
            }

            nextHeartbeatSecond = Math.Floor(elapsed) + 1.0;
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            process.Refresh();
            var workingSetMb = process.WorkingSet64 / 1048576.0;
            var privateMb = process.PrivateMemorySize64 / 1048576.0;
            var managedMb = GC.GetTotalMemory(false) / 1048576.0;
            var godotStaticBytes = Performance.GetMonitor(Performance.Monitor.MemoryStatic);
            var objectCount = Performance.GetMonitor(Performance.Monitor.ObjectCount);
            var nodeCount = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
            var fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
            var processMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
            var memory = summary.Memory;
            if (memory.Samples == 0)
            {
                memory.StartWorkingSetMb = workingSetMb;
                memory.MinWorkingSetMb = workingSetMb;
                memory.MaxWorkingSetMb = workingSetMb;
                memory.StartPrivateMb = privateMb;
                memory.MinPrivateMb = privateMb;
                memory.MaxPrivateMb = privateMb;
                memory.StartManagedHeapMb = managedMb;
                memory.MinManagedHeapMb = managedMb;
                memory.MaxManagedHeapMb = managedMb;
                memory.StartGodotStaticBytes = godotStaticBytes;
                memory.StartObjectCount = objectCount;
                memory.StartNodeCount = nodeCount;
            }

            memory.Samples++;
            memory.EndWorkingSetMb = workingSetMb;
            memory.MinWorkingSetMb = Math.Min(memory.MinWorkingSetMb, workingSetMb);
            memory.MaxWorkingSetMb = Math.Max(memory.MaxWorkingSetMb, workingSetMb);
            memory.EndPrivateMb = privateMb;
            memory.MinPrivateMb = Math.Min(memory.MinPrivateMb, privateMb);
            memory.MaxPrivateMb = Math.Max(memory.MaxPrivateMb, privateMb);
            memory.EndManagedHeapMb = managedMb;
            memory.MinManagedHeapMb = Math.Min(memory.MinManagedHeapMb, managedMb);
            memory.MaxManagedHeapMb = Math.Max(memory.MaxManagedHeapMb, managedMb);
            memory.EndGodotStaticBytes = godotStaticBytes;
            memory.EndObjectCount = objectCount;
            memory.EndNodeCount = nodeCount;

            heartbeatWriter?.WriteLine(string.Join(',',
                DateTimeOffset.UtcNow.ToString("o", invariant),
                summary.Phase,
                summary.CurrentCycle.ToString(invariant),
                elapsed.ToString("0.000", invariant),
                cycleElapsedForHeartbeat.ToString("0.000", invariant),
                activeForHeartbeat.ToString("0.000", invariant),
                _sim.Tick.ToString(invariant),
                _sim.Outcome.ToString(),
                _sim.Units.Count.ToString(invariant),
                _sim.Projectiles.Count.ToString(invariant),
                CountStatuses().ToString(invariant),
                _sim.Player.Gold.ToString(invariant),
                _sim.Enemy.Gold.ToString(invariant),
                _sim.Player.CastleHp.ToString("0.0", invariant),
                _sim.Enemy.CastleHp.ToString("0.0", invariant),
                fps.ToString("0.000", invariant),
                processMs.ToString("0.000", invariant),
                workingSetMb.ToString("0.000", invariant),
                privateMb.ToString("0.000", invariant),
                managedMb.ToString("0.000", invariant),
                godotStaticBytes.ToString("0", invariant),
                objectCount.ToString("0", invariant),
                nodeCount.ToString("0", invariant),
                _battleGeneration.ToString(invariant)));

            if (elapsed >= nextStateWriteSecond)
            {
                nextStateWriteSecond = Math.Floor(elapsed) + 5.0;
                WriteState(summary.Status, summary.Phase);
            }
        }

        try
        {
            events = new StreamWriter(eventsPath, false, new UTF8Encoding(false)) { AutoFlush = true };
            heartbeatWriter = new StreamWriter(heartbeatPath, false, new UTF8Encoding(false)) { AutoFlush = true };
            heartbeatWriter.WriteLine(
                "timestamp_utc,phase,cycle,elapsed_s,cycle_elapsed_s,active_s,tick,outcome,units,projectiles,statuses," +
                "player_gold,enemy_gold,player_hp,enemy_hp,fps,process_ms,working_set_mb,private_mb,gc_heap_mb," +
                "godot_static_bytes,godot_objects,godot_nodes,generation");
            summary.Phase = "initial-battle";
            WriteState("running", summary.Phase);
            Event(
                $"begin pid={summary.ProcessId} executable={summary.ExecutablePath} window={GetWindow().Size} " +
                $"seed={_scriptedSeed} plan={string.Join(",", _scriptedPlan!)} required_wall_s={SoakRequiredWallSeconds} " +
                $"restarts={SoakRequiredRestarts} minimum_restart_runtime_s={SoakMinimumRestartRuntimeSeconds} restart_target_s={SoakRestartTargetSeconds}");
            Heartbeat(true);

            // Phase 1: let the first battle finish in real time through the same
            // production fixed-timestep AdvanceBattle/ShowResult path.
            while (_sim.Outcome == BattleOutcome.Ongoing)
            {
                if (_sim.Tick >= DevTickLimit)
                {
                    throw new InvalidOperationException(
                        $"initial soak battle exceeded {DevTickLimit} ticks without settling (tick={_sim.Tick}).");
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Heartbeat(false);
            }

            if (!_resultShown)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Heartbeat(false);
            }

            Require(
                _screen == AppScreen.Battle && _resultShown && _resultPanel.IsVisibleInTree(),
                $"initial soak battle result panel is not visible (screen={_screen}, result_shown={_resultShown}, outcome={_sim.Outcome}).");
            summary.InitialBattleCompleted = _sim.Outcome is BattleOutcome.PlayerWin or BattleOutcome.EnemyWin;
            summary.InitialBattleTicks = _sim.Tick;
            summary.InitialBattleOutcome = _sim.Outcome.ToString();
            summary.InitialBattleWallSeconds = Elapsed();
            Require(summary.InitialBattleCompleted, $"initial soak battle ended with {_sim.Outcome}.");
            Event(
                $"initial-battle-settled outcome={summary.InitialBattleOutcome} ticks={summary.InitialBattleTicks} " +
                $"wall_s={summary.InitialBattleWallSeconds:0.00} result_panel=True generation={_battleGeneration}");
            WriteState("running", summary.Phase);

            // Phase 2: 20 consecutive restarts, triggered through the real R
            // hotkey path in _UnhandledInput -> Restart -> StartMatch -> ResetBattle.
            for (var cycle = 1; cycle <= SoakRequiredRestarts; cycle++)
            {
                summary.CurrentCycle = cycle;
                summary.Phase = $"restart-cycle-{cycle:00}";
                cycleElapsedForHeartbeat = 0;
                activeForHeartbeat = 0;
                var previousSim = _sim;
                var previousGeneration = _battleGeneration;
                var previousTick = _sim.Tick;
                var previousOutcome = _sim.Outcome.ToString();
                var previousUnits = _sim.Units.Count;
                var previousProjectiles = _sim.Projectiles.Count;
                var previousStatuses = CountStatuses();
                var previousSlots =
                    _sim.Player.Slots.Count(slot => slot is not null) +
                    _sim.Enemy.Slots.Count(slot => slot is not null);
                Event(
                    $"restart-request cycle={cycle}/{SoakRequiredRestarts} via=R-key prev_tick={previousTick} " +
                    $"prev_outcome={previousOutcome} prev_units={previousUnits} prev_projectiles={previousProjectiles} " +
                    $"prev_statuses={previousStatuses} prev_slots={previousSlots} prev_generation={previousGeneration}");
                await PushKeyAsync(Key.R);
                var audit = _lastResetAudit;
                Require(!ReferenceEquals(_sim, previousSim), $"cycle {cycle}: R key did not create a new BattleSimulation.");
                Require(
                    audit is not null && ReferenceEquals(audit.Simulation, _sim) &&
                    audit.Generation == previousGeneration + 1 && audit.Generation == _battleGeneration,
                    $"cycle {cycle}: reset audit is missing or belongs to another reset " +
                    $"(audit_gen={audit?.Generation.ToString() ?? "null"}, generation={_battleGeneration}).");
                Require(audit!.Ok, $"cycle {cycle}: fresh-state audit failed at reset: {audit.Detail}");
                Require(
                    _screen == AppScreen.Battle && !_paused && _sim.Outcome == BattleOutcome.Ongoing,
                    $"cycle {cycle}: battle did not enter a fresh Ongoing battle " +
                    $"(screen={_screen}, paused={_paused}, outcome={_sim.Outcome}).");
                var record = new SoakCycleRecord
                {
                    Cycle = cycle,
                    Seed = _nextSeed - 1,
                    PreviousTick = previousTick,
                    PreviousOutcome = previousOutcome,
                    PreviousUnits = previousUnits,
                    PreviousProjectiles = previousProjectiles,
                    PreviousStatuses = previousStatuses,
                    PreviousSlots = previousSlots,
                    RestartViaRKey = true,
                    NewSimulation = true,
                    FreshCountsAtReset = audit.Ok,
                    ResetAudit = audit.Detail,
                    WorkingSetStartMb = CurrentWorkingSetMb(),
                };
                var cycleWallStart = Stopwatch.GetTimestamp();
                var activeSeconds = 0.0;
                var lastLoopTimestamp = cycleWallStart;
                var oldSimTickAfterRestart = previousSim.Tick;
                var oldSimFrozenChecked = false;
                var inputProbeDone = false;
                var pauseKeyFroze = false;
                var resumeMouseAdvanced = false;
                Event(
                    $"cycle-reset cycle={cycle} fresh=True new_sim=True generation={_battleGeneration} seed={record.Seed} " +
                    $"tick={_sim.Tick} outcome={_sim.Outcome} units={_sim.Units.Count} projectiles={_sim.Projectiles.Count} " +
                    $"statuses={CountStatuses()} slots_empty=True audit_ok=True");
                WriteState("running", summary.Phase);
                Heartbeat(true);

                while (true)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    var loopNow = Stopwatch.GetTimestamp();
                    var dt = Stopwatch.GetElapsedTime(lastLoopTimestamp, loopNow).TotalSeconds;
                    lastLoopTimestamp = loopNow;
                    if (_screen == AppScreen.Battle && !_paused)
                    {
                        activeSeconds += dt;
                    }

                    var wall = Stopwatch.GetElapsedTime(cycleWallStart, loopNow).TotalSeconds;
                    cycleElapsedForHeartbeat = wall;
                    activeForHeartbeat = activeSeconds;
                    if (!oldSimFrozenChecked)
                    {
                        oldSimFrozenChecked = true;
                        Require(
                            previousSim.Tick == oldSimTickAfterRestart,
                            $"cycle {cycle}: the previous simulation kept advancing after restart " +
                            $"({oldSimTickAfterRestart}->{previousSim.Tick}).");
                        record.OldSimulationFrozen = true;
                    }

                    if (_sim.Outcome == BattleOutcome.Ongoing && _sim.Tick >= DevTickLimit)
                    {
                        throw new InvalidOperationException(
                            $"cycle {cycle}: battle reached {DevTickLimit} ticks while still Ongoing.");
                    }

                    Heartbeat(false);

                    if (!inputProbeDone && wall >= 3.0 && !_paused && _sim.Outcome == BattleOutcome.Ongoing)
                    {
                        inputProbeDone = true;
                        await PushKeyAsync(Key.Space);
                        Require(
                            _paused && _view.Paused && _pausePanel.IsVisibleInTree() && _screen == AppScreen.Battle,
                            $"cycle {cycle}: Space did not pause the running battle.");
                        // Capture the frozen values after the key has taken
                        // effect; frames awaited before the key arrives may have
                        // legitimately advanced the still-running battle.
                        var tickAtPause = _sim.Tick;
                        var accumulatorAtPause = _accumulator;
                        var pausedHoldStart = Stopwatch.GetTimestamp();
                        while (Stopwatch.GetElapsedTime(pausedHoldStart).TotalSeconds < 0.5)
                        {
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            Heartbeat(false);
                        }

                        pauseKeyFroze =
                            _paused && _view.Paused && _sim.Tick == tickAtPause &&
                            _accumulator == accumulatorAtPause;
                        Require(
                            pauseKeyFroze,
                            $"cycle {cycle}: paused battle advanced or accumulated time " +
                            $"(tick {tickAtPause}->{_sim.Tick}, accumulator {accumulatorAtPause}->{_accumulator}).");
                        await ClickControlAsync(_pausePanel.ResumeButton);
                        Require(
                            !_paused && !_view.Paused && !_pausePanel.IsVisibleInTree(),
                            $"cycle {cycle}: pause-panel resume button did not resume the battle.");
                        var resumeWaitStart = Stopwatch.GetTimestamp();
                        while (Stopwatch.GetElapsedTime(resumeWaitStart).TotalSeconds < 2.0)
                        {
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            Heartbeat(false);
                            if (_sim.Outcome != BattleOutcome.Ongoing || _sim.Tick > tickAtPause)
                            {
                                resumeMouseAdvanced = true;
                                break;
                            }
                        }

                        Require(
                            resumeMouseAdvanced,
                            $"cycle {cycle}: simulation did not advance after mouse resume (tick={_sim.Tick}).");
                        record.PauseKeyFrozeSimulation = pauseKeyFroze;
                        record.ResumeMouseAdvanced = resumeMouseAdvanced;
                        record.InputProbeOk = pauseKeyFroze && resumeMouseAdvanced;
                        lastLoopTimestamp = Stopwatch.GetTimestamp();
                        Event(
                            $"input-probe cycle={cycle} pause_key=True paused_tick_stable=True " +
                            $"paused_accumulator_stable=True resume_mouse=True resumed_advanced=True tick_after_resume={_sim.Tick}");
                        WriteState("running", summary.Phase);
                    }

                    if (wall >= SoakRestartTargetSeconds && activeSeconds >= SoakRestartTargetSeconds)
                    {
                        break;
                    }
                }

                record.RuntimeWallSeconds = Stopwatch.GetElapsedTime(cycleWallStart).TotalSeconds;
                record.ActiveBattleSeconds = activeSeconds;
                record.TickAtCheckpoint = _sim.Tick;
                record.OutcomeAtCheckpoint = _sim.Outcome.ToString();
                record.UnitsAtCheckpoint = _sim.Units.Count;
                record.ProjectilesAtCheckpoint = _sim.Projectiles.Count;
                record.StatusesAtCheckpoint = CountStatuses();
                record.WorkingSetEndMb = CurrentWorkingSetMb();
                record.CheckpointAtUtc = DateTimeOffset.UtcNow.ToString("o", invariant);
                record.InputProbeOk = inputProbeDone && pauseKeyFroze && resumeMouseAdvanced;
                Require(record.InputProbeOk, $"cycle {cycle}: keyboard pause / mouse resume input probe did not complete.");
                Require(
                    record.RuntimeWallSeconds >= SoakMinimumRestartRuntimeSeconds &&
                    record.ActiveBattleSeconds >= SoakMinimumRestartRuntimeSeconds,
                    $"cycle {cycle}: runtime below 60s " +
                    $"(wall={record.RuntimeWallSeconds:0.00}, active={record.ActiveBattleSeconds:0.00}).");
                Require(record.OldSimulationFrozen, $"cycle {cycle}: old simulation frozen check is missing.");
                summary.Cycles.Add(record);
                summary.RestartsCompleted = cycle;
                cycleElapsedForHeartbeat = record.RuntimeWallSeconds;
                activeForHeartbeat = record.ActiveBattleSeconds;
                Event(
                    $"cycle-checkpoint cycle={cycle} runtime_wall_s={record.RuntimeWallSeconds:0.00} " +
                    $"active_battle_s={record.ActiveBattleSeconds:0.00} tick={record.TickAtCheckpoint} " +
                    $"outcome={record.OutcomeAtCheckpoint} units={record.UnitsAtCheckpoint} " +
                    $"projectiles={record.ProjectilesAtCheckpoint} statuses={record.StatusesAtCheckpoint} " +
                    $"input_ok={record.InputProbeOk} old_sim_frozen=True fresh_at_reset=True");
                WriteState("running", summary.Phase);
                Heartbeat(true);
            }

            // Phase 3: all 20 restarts are done; keep the process running until
            // the total wall clock has a margin over thirty minutes.
            summary.Phase = "final-hold";
            WriteState("running", summary.Phase);
            Event(
                $"all-restarts-complete restarts={summary.RestartsCompleted} wall_s={Elapsed():0.00} " +
                $"target_wall_s={SoakFinalWallTargetSeconds}");
            while (Elapsed() < SoakFinalWallTargetSeconds)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Heartbeat(false);
            }

            summary.WallSeconds = Elapsed();
            summary.EndedAtUtc = DateTimeOffset.UtcNow.ToString("o", invariant);
            summary.EndedAtLocal = DateTimeOffset.Now.ToString("o", invariant);
            summary.WallAtLeastThirtyMinutes = summary.WallSeconds >= SoakRequiredWallSeconds;
            summary.InitialBattleSettled = summary.InitialBattleCompleted;
            summary.TwentyRestartsCompleted =
                summary.Cycles.Count == SoakRequiredRestarts && summary.RestartsCompleted == SoakRequiredRestarts;
            summary.EveryRestartRanAtLeastSixtySeconds =
                summary.Cycles.Count == SoakRequiredRestarts &&
                summary.Cycles.All(cycle =>
                    cycle.RuntimeWallSeconds >= SoakMinimumRestartRuntimeSeconds &&
                    cycle.ActiveBattleSeconds >= SoakMinimumRestartRuntimeSeconds);
            summary.EveryRestartFreshState =
                summary.Cycles.Count == SoakRequiredRestarts &&
                summary.Cycles.All(cycle =>
                    cycle.NewSimulation && cycle.FreshCountsAtReset && cycle.OldSimulationFrozen && cycle.RestartViaRKey);
            summary.EveryInputProbePassed =
                summary.Cycles.Count == SoakRequiredRestarts && summary.Cycles.All(cycle => cycle.InputProbeOk);
            summary.Pass =
                summary.WallAtLeastThirtyMinutes &&
                summary.InitialBattleSettled &&
                summary.TwentyRestartsCompleted &&
                summary.EveryRestartRanAtLeastSixtySeconds &&
                summary.EveryRestartFreshState &&
                summary.EveryInputProbePassed;
            summary.Status = summary.Pass ? "passed" : "failed";
            summary.Phase = "complete";
            cycleElapsedForHeartbeat = 0;
            activeForHeartbeat = 0;
            Heartbeat(true);
            WriteState(summary.Status, summary.Phase);
            WriteSoakSummary(summaryPath, directory, summary);
            Event(
                $"complete pass={summary.Pass} status={summary.Status} wall_s={summary.WallSeconds:0.00} " +
                $"required_s={SoakRequiredWallSeconds:0} initial_settled={summary.InitialBattleSettled} " +
                $"initial_ticks={summary.InitialBattleTicks} restarts={summary.RestartsCompleted} " +
                $"every_runtime_ok={summary.EveryRestartRanAtLeastSixtySeconds} fresh_ok={summary.EveryRestartFreshState} " +
                $"input_ok={summary.EveryInputProbePassed} memory_samples={summary.Memory.Samples}");
            GD.Print(
                $"[BastionDuel] soak complete | pass={summary.Pass} wall_seconds={summary.WallSeconds:0.00} " +
                $"restarts={summary.RestartsCompleted} status={summary.Status}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(summary.Pass ? 0 : 1);
        }
        catch (Exception exception)
        {
            summary.WallSeconds = Elapsed();
            summary.Status = "failed";
            summary.Phase = "failed";
            summary.Failure = exception.ToString();
            summary.Pass = false;
            summary.EndedAtUtc = DateTimeOffset.UtcNow.ToString("o", invariant);
            summary.EndedAtLocal = DateTimeOffset.Now.ToString("o", invariant);
            try
            {
                Event($"failed after wall_s={summary.WallSeconds:0.00} completed_cycles={summary.Cycles.Count}: {exception.Message}");
                WriteState("failed", "failed");
                WriteSoakSummary(summaryPath, directory, summary);
            }
            catch
            {
                // Best-effort failure evidence; stderr and nonzero exit still report.
            }

            GD.PrintErr($"[BastionDuel] soak failed: {exception}");
            GetTree().Quit(1);
        }
        finally
        {
            heartbeatWriter?.Dispose();
            events?.Dispose();
        }
    }
}
