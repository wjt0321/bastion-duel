using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only 85.1 eight-state showcase probe (--action-8state-showcase=&lt;dir&gt;).
/// Runs three real StartMatch simulations with choreographed spawns via Core's SpawnSummonedUnitAt
/// (real weapons, cooldowns, hit events, damage and death ghosts run unmodified). Only units spawned
/// by this probe (tracked by InstanceId) are counted, so AI-produced twins never pollute telemetry.
/// Capture-mode isolated: never writes player settings or profiles.
/// </summary>
public partial class Main
{
    private string? _action8StateShowcaseDirectory;
    private readonly HashSet<long> _sample8InstanceIds = new();
    private readonly Dictionary<long, string> _trackedUidByInstance = new();

    private sealed class UnitClipStats
    {
        public HashSet<string> Clips { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, HashSet<int>> Frames { get; } = new(StringComparer.Ordinal);
        public float MaxAirMoveScaleDeviation { get; set; }
    }

    private async Task RunAction8StateShowcaseAsync()
    {
        var directory = _action8StateShowcaseDirectory!;
        var savedShots = new List<string>();
        try
        {
            Directory.CreateDirectory(directory);
            await SetWindowSizeAsync(1920, 1080);

            var spawnMethod = typeof(BattleSimulation).GetMethod(
                "SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(spawnMethod is not null, "SpawnSummonedUnitAt reflection method not found for 8-state showcase.");

            // ---- Match 1: S1 spawn entrance + locomotion (S3 run for >=285 cavalry, S2 move for ground & air) ----
            StartAction8StateMatch(8501, out var stats1);
            SpawnTracked(spawnMethod!, "hfoo", FactionId.Player, 960, 520);
            SpawnTracked(spawnMethod!, "h03B", FactionId.Player, 1180, 520);
            SpawnTracked(spawnMethod!, "h05C", FactionId.Player, 1400, 520);
            SpawnTracked(spawnMethod!, "h016", FactionId.Player, 1620, 520);
            SpawnUntracked(spawnMethod!, "h002", FactionId.Enemy, 2700, 520);

            var match1ClipShot = new HashSet<string>(StringComparer.Ordinal);
            for (var t = 0; t < 100; t++)
            {
                await StepAndCollectAsync(1, stats1, async (u, clip) =>
                {
                    var key = $"{u.Definition.Id}.{clip}";
                    if (match1ClipShot.Contains(key)) return;
                    if (clip != ActionClipKeys.Spawn && clip != ActionClipKeys.Run && clip != ActionClipKeys.Move) return;
                    var tel = _view.ActionTelemetryByInstance[u.InstanceId];
                    if (clip == ActionClipKeys.Spawn && tel.FrameIndex < 2) return;

                    match1ClipShot.Add(key);
                    await CaptureUnitCloseUpAsync(directory, $"{u.Definition.Id}-{clip}", u);
                    savedShots.Add($"{u.Definition.Id}-{clip}.png");
                });

                if (FramesOf(stats1, "hfoo", ActionClipKeys.Spawn) >= 3 &&
                    FramesOf(stats1, "h03B", ActionClipKeys.Spawn) >= 3 &&
                    FramesOf(stats1, "h05C", ActionClipKeys.Spawn) >= 3 &&
                    FramesOf(stats1, "h016", ActionClipKeys.Spawn) >= 3 &&
                    FramesOf(stats1, "h03B", ActionClipKeys.Run) >= 5 &&
                    FramesOf(stats1, "h05C", ActionClipKeys.Move) >= 4 &&
                    FramesOf(stats1, "h016", ActionClipKeys.Move) >= 4 && t >= 50)
                {
                    break;
                }
            }

            // ---- Match 2: ground combat split attack + graded hit + S8 ground death (tracked instances only) ----
            StartAction8StateMatch(8502, out var stats2);
            // Two tanky giants side-by-side form a melee wall at melee range so 340-speed cavalry cannot charge past them.
            SpawnUntracked(spawnMethod!, "e00A", FactionId.Enemy, 1195, 518, maxHpOverride: 80000);
            SpawnUntracked(spawnMethod!, "e00A", FactionId.Enemy, 1195, 555, maxHpOverride: 80000);
            SpawnUntracked(spawnMethod!, "u000", FactionId.Enemy, 2010, 650, maxHpOverride: 80000);
            SpawnTracked(spawnMethod!, "h03B", FactionId.Player, 1120, 535, maxHpOverride: 260);
            SpawnTracked(spawnMethod!, "h05C", FactionId.Player, 1680, 650, maxHpOverride: 360);

            var match2Shots = new HashSet<string>(StringComparer.Ordinal);
            var deathMidTaken = new HashSet<string>(StringComparer.Ordinal);
            var deathHoldTaken = new HashSet<string>(StringComparer.Ordinal);
            for (var t = 0; t < 820; t++)
            {
                if (t > 0 && t % 35 == 0)
                {
                    // Only replace dead heroes while live combat clips are still missing; never crowd a corpse shot.
                    if (NeedsLiveCombatClips(stats2, "h03B") &&
                        !_sim.Units.Any(u => u.IsAlive && _sample8InstanceIds.Contains(u.InstanceId) && u.Definition.Id == "h03B"))
                    {
                        SpawnTracked(spawnMethod!, "h03B", FactionId.Player, 1120, 535, maxHpOverride: 260);
                    }
                    if (NeedsLiveCombatClips(stats2, "h05C") &&
                        !_sim.Units.Any(u => u.IsAlive && _sample8InstanceIds.Contains(u.InstanceId) && u.Definition.Id == "h05C"))
                    {
                        SpawnTracked(spawnMethod!, "h05C", FactionId.Player, 1680, 650, maxHpOverride: 360);
                    }
                }

                await StepAndCollectAsync(1, stats2, async (u, clip) =>
                {
                    if (!_sample8InstanceIds.Contains(u.InstanceId)) return;
                    if (clip is not (ActionClipKeys.AttackWindup or ActionClipKeys.AttackStrike or ActionClipKeys.AttackRecover or ActionClipKeys.Hit))
                    {
                        return;
                    }

                    var key = $"{u.Definition.Id}.{clip}";
                    if (match2Shots.Contains(key)) return;
                    var tel = _view.ActionTelemetryByInstance[u.InstanceId];
                    var spec = PixelArtLibrary.GetUnitActionSetSpec(u.Definition.Id);
                    if (clip == ActionClipKeys.AttackStrike && spec is not null &&
                        spec.TryGetClip(ActionClipKeys.AttackStrike, out var sc) && tel.FrameIndex != sc.ContactIndex)
                    {
                        return;
                    }

                    match2Shots.Add(key);
                    await CaptureUnitCloseUpAsync(directory, $"{u.Definition.Id}-{clip}", u);
                    savedShots.Add($"{u.Definition.Id}-{clip}.png");
                });

                await CaptureTrackedGroundDeathMomentsAsync(directory, savedShots, deathMidTaken, deathHoldTaken);

                // Universal bracket: after tick 480 trap any surviving sample hero between two melee blockers ahead and behind.
                if (t > 480 && t % 25 == 0)
                {
                    foreach (var u in _sim.Units.ToArray())
                    {
                        if (!u.IsAlive || !_sample8InstanceIds.Contains(u.InstanceId)) continue;
                        if (u.Definition.Id is "h03B" or "h05C")
                        {
                            SpawnUntracked(spawnMethod!, "n000", FactionId.Enemy, u.X - 35, u.Y, maxHpOverride: 9000);
                            SpawnUntracked(spawnMethod!, "n000", FactionId.Enemy, u.X + 35, u.Y, maxHpOverride: 9000);
                        }
                    }
                }

                if (GroundSamplesSatisfied(stats2) && deathHoldTaken.Count >= 2)
                {
                    break;
                }
            }

            // ---- Match 3: flying h016 windup/strike/recover -> hit -> crash tumble -> resting death pose ----
            StartAction8StateMatch(8503, out var stats3);
            SpawnTracked(spawnMethod!, "h016", FactionId.Player, 1230, 545, maxHpOverride: 520);
            SpawnUntracked(spawnMethod!, "u000", FactionId.Enemy, 1620, 510, maxHpOverride: 80000);
            SpawnUntracked(spawnMethod!, "u000", FactionId.Enemy, 1640, 590, maxHpOverride: 80000);

            var match3Shots = new HashSet<string>(StringComparer.Ordinal);
            var crashMidTaken = false;
            var crashRestTaken = false;
            for (var t = 0; t < 700; t++)
            {
                if (t > 0 && t % 40 == 0 && NeedsLiveCombatClips(stats3, "h016") &&
                    !_sim.Units.Any(u => u.IsAlive && _sample8InstanceIds.Contains(u.InstanceId) && u.Definition.Id == "h016"))
                {
                    SpawnTracked(spawnMethod!, "h016", FactionId.Player, 1230, 545, maxHpOverride: 520);
                }

                await StepAndCollectAsync(1, stats3, async (u, clip) =>
                {
                    if (!_sample8InstanceIds.Contains(u.InstanceId)) return;
                    if (clip is not (ActionClipKeys.AttackWindup or ActionClipKeys.AttackStrike or ActionClipKeys.AttackRecover or ActionClipKeys.Hit))
                    {
                        return;
                    }

                    var key = $"{u.Definition.Id}.{clip}";
                    if (match3Shots.Contains(key)) return;
                    match3Shots.Add(key);
                    await CaptureUnitCloseUpAsync(directory, $"h016-{clip}", u);
                    savedShots.Add($"h016-{clip}.png");
                });

                if (!crashMidTaken)
                {
                    foreach (var kv in _view.ActionGhostLastPoseByInstance)
                    {
                        if (!_sample8InstanceIds.Contains(kv.Key) || kv.Value.ClipKey != ActionClipKeys.Crash) continue;
                        if (kv.Value.FrameIndex < 2 || kv.Value.FrameIndex > 6) continue;
                        crashMidTaken = true;
                        await CaptureGhostCloseUpAsync(directory, "h016-crash-mid", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                        savedShots.Add("h016-crash-mid.png");
                        break;
                    }
                }

                if (!crashRestTaken)
                {
                    foreach (var kv in _view.ActionGhostLastPoseByInstance)
                    {
                        if (!_sample8InstanceIds.Contains(kv.Key) || kv.Value.ClipKey != ActionClipKeys.Death) continue;
                        crashRestTaken = true;
                        await CaptureGhostCloseUpAsync(directory, "h016-crash-death-rest", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                        savedShots.Add("h016-crash-death-rest.png");
                        break;
                    }
                }

                if (HasFrames(stats3, "h016", ActionClipKeys.Crash, 4) &&
                    HasFrames(stats3, "h016", ActionClipKeys.Death, 1) &&
                    FramesOf(stats3, "h016", ActionClipKeys.AttackWindup) >= 2 &&
                    FramesOf(stats3, "h016", ActionClipKeys.AttackStrike) >= 2 &&
                    FramesOf(stats3, "h016", ActionClipKeys.AttackRecover) >= 2 &&
                    FramesOf(stats3, "h016", ActionClipKeys.Hit) >= 1 &&
                    crashMidTaken && crashRestTaken && t > 180)
                {
                    break;
                }
            }

            // ---- Clean 1v1 death tableaux: isolated arena corner, exactly one attacker vs one sample, zero replacements ----
            var cleanShots = await CaptureIsolatedDeathTableausAsync(directory, spawnMethod!);
            foreach (var cs in cleanShots) savedShots.Add(cs);

            // ---- Unified assertion pass over tracked-only telemetry ----
            var missing = new List<string>();
            foreach (var uid in new[] { "hfoo", "h03B", "h05C", "h016" })
            {
                RequireFrames(missing, stats1, uid, ActionClipKeys.Spawn, 3);
            }
            RequireFrames(missing, stats1, "h03B", ActionClipKeys.Run, 5);
            RequireFrames(missing, stats1, "h05C", ActionClipKeys.Move, 4);
            RequireFrames(missing, stats1, "h016", ActionClipKeys.Move, 4);
            if (stats1.TryGetValue("h016", out var grySt) && grySt.MaxAirMoveScaleDeviation > 0.08f)
            {
                missing.Add($"h016.air-move-body-scale-deviation:{grySt.MaxAirMoveScaleDeviation:F3}");
            }

            foreach (var uid in new[] { "h03B", "h05C" })
            {
                RequireFrames(missing, stats2, uid, ActionClipKeys.AttackWindup, 2);
                RequireFrames(missing, stats2, uid, ActionClipKeys.AttackStrike, 2);
                RequireFrames(missing, stats2, uid, ActionClipKeys.AttackRecover, 2);
                RequireFrames(missing, stats2, uid, ActionClipKeys.Hit, 1);
                RequireFrames(missing, stats2, uid, ActionClipKeys.Death, 4);
            }

            RequireFrames(missing, stats3, "h016", ActionClipKeys.AttackWindup, 2);
            RequireFrames(missing, stats3, "h016", ActionClipKeys.AttackStrike, 2);
            RequireFrames(missing, stats3, "h016", ActionClipKeys.AttackRecover, 2);
            RequireFrames(missing, stats3, "h016", ActionClipKeys.Hit, 1);
            RequireFrames(missing, stats3, "h016", ActionClipKeys.Crash, 4);
            RequireFrames(missing, stats3, "h016", ActionClipKeys.Death, 1);

            var report = new
            {
                ok = missing.Count == 0,
                matches = new object[] { SummarizeStats("m1_locomotion", stats1), SummarizeStats("m2_ground_combat", stats2), SummarizeStats("m3_air_combat_crash", stats3) },
                screenshots = savedShots,
                missing,
            };
            File.WriteAllText(
                Path.Combine(directory, "action_8state_showcase_report.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
                new System.Text.UTF8Encoding(false));

            if (missing.Count > 0)
            {
                GD.PrintErr($"[BastionDuel] ACTION_8STATE_SHOWCASE_FAIL: {string.Join(",", missing)}");
                GetTree().Quit(2);
                return;
            }

            GD.Print($"[BastionDuel] ACTION_8STATE_SHOWCASE_OK shots={savedShots.Count}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ACTION_8STATE_SHOWCASE_EXCEPTION: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private async Task<List<string>> CaptureIsolatedDeathTableausAsync(string directory, MethodInfo spawnMethod)
    {
        var paths = new List<string>();
        // (unitId, attackerId, attackerDx, attackerY, maxHp, isAirTarget)
        var tableaus = new[]
        {
            ("hfoo", "n000", 78.0, 560.0, 120.0, false),
            ("h03B", "n000", 80.0, 560.0, 140.0, false),
            ("h05C", "n000", 82.0, 560.0, 140.0, false),
            ("h016", "u000", 70.0, 555.0, 160.0, true),
        };

        foreach (var (uid, atkId, dx, baseY, hp, isAir) in tableaus)
        {
            StartAction8StateMatch(8600 + uid.GetHashCode() % 1000, out var tstats);
            SpawnUntracked(spawnMethod, atkId, FactionId.Enemy, 980 + dx, baseY + (uid == "h05C" ? -10 : 0), maxHpOverride: 30000);
            SpawnTracked(spawnMethod, uid, FactionId.Player, 980, 560, maxHpOverride: hp);

            var tookMid = false;
            var tookEnd = false;
            var midName = isAir ? "clean-h016-crash-mid" : $"clean-{uid}-death-mid";
            var endName = isAir ? "clean-h016-crash-rest" : $"clean-{uid}-death-hold";
            for (var t = 0; t < 260 && (!tookMid || !tookEnd); t++)
            {
                await StepAndCollectAsync(1, tstats, null);
                foreach (var kv in _view.ActionGhostLastPoseByInstance)
                {
                    if (!_sample8InstanceIds.Contains(kv.Key)) continue;
                    var ck = kv.Value.ClipKey;
                    if (!tookMid)
                    {
                        var isMid = isAir ? ck == ActionClipKeys.Crash && kv.Value.FrameIndex >= 3 : ck == ActionClipKeys.Death && kv.Value.FrameIndex >= 3;
                        if (isMid)
                        {
                            tookMid = true;
                            await CaptureGhostCloseUpAsync(directory, midName, kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                            paths.Add(midName + ".png");
                        }
                    }

                    if (tookMid && !tookEnd)
                    {
                        var isEnd = isAir ? ck == ActionClipKeys.Death : ck == ActionClipKeys.Death && kv.Value.FrameIndex >= 7;
                        if (isEnd)
                        {
                            // For air, let corpse alpha stay full and camera catch the resting frame cleanly.
                            tookEnd = true;
                            await CaptureGhostCloseUpAsync(directory, endName, kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                            paths.Add(endName + ".png");
                        }
                    }
                }
            }
        }

        return paths;
    }

    private void StartAction8StateMatch(int seed, out Dictionary<string, UnitClipStats> stats)
    {
        _menuPanel.SetTechModeEnabled(true);
        _menuPanel.SelectRaces("人類", "機械");
        _nextSeed = (ulong)seed;
        StartMatch();
        _paused = false;
        _captureMode = true;
        _view.Paused = false;
        _view.RenderAlpha = 1f;
        _view.ActionTelemetryEnabled = true;
        _view.ActionTelemetryByInstance.Clear();
        _view.ActionGhostClipDrawCounts.Clear();
        _view.ActionGhostClipFramesSeen.Clear();
        _view.ActionGhostLastPoseByInstance.Clear();
        _sample8InstanceIds.Clear();
        _trackedUidByInstance.Clear();
        UiLayout.CameraAutoFollowFrontline = false;
        Input.WarpMouse(new Vector2(4f, 4f));
        stats = new Dictionary<string, UnitClipStats>(StringComparer.Ordinal);
    }

    private static object SummarizeStats(string name, Dictionary<string, UnitClipStats> stats) => new
    {
        name,
        units = stats.ToDictionary(
            kv => kv.Key,
            kv => (object)new
            {
                clips = kv.Value.Clips.OrderBy(c => c, StringComparer.Ordinal).ToArray(),
                distinctFrames = kv.Value.Frames.ToDictionary(f => f.Key, f => f.Value.Count, StringComparer.Ordinal),
                frameIndices = kv.Value.Frames.ToDictionary(f => f.Key, f => f.Value.OrderBy(x => x).ToArray(), StringComparer.Ordinal),
                maxAirMoveScaleDeviation = kv.Value.MaxAirMoveScaleDeviation,
            },
            StringComparer.Ordinal),
    };

    private void SpawnUntracked(MethodInfo spawnMethod, string uid, FactionId owner, double x, double y, double? maxHpOverride = null) =>
        _ = SpawnCore(spawnMethod, uid, owner, x, y, maxHpOverride, track: false);

    private void SpawnTracked(MethodInfo spawnMethod, string uid, FactionId owner, double x, double y, double? maxHpOverride = null) =>
        _ = SpawnCore(spawnMethod, uid, owner, x, y, maxHpOverride, track: true);

    private object? SpawnCore(MethodInfo spawnMethod, string uid, FactionId owner, double x, double y, double? maxHpOverride, bool track)
    {
        var def = _gameData.GetUnit(uid);
        if (maxHpOverride is { } hp)
        {
            def = def with { MaxHp = (int)hp, HpRegen = 0 };
        }
        var inst = spawnMethod.Invoke(_sim, new object?[] { owner, def, x, y, null, false, null });
        if (track && inst is UnitState u)
        {
            _sample8InstanceIds.Add(u.InstanceId);
            _trackedUidByInstance[u.InstanceId] = uid;
        }
        return inst;
    }

    private async Task StepAndCollectAsync(int ticks, Dictionary<string, UnitClipStats> stats, Func<UnitState, string, Task>? onPose)
    {
        for (var i = 0; i < ticks; i++)
        {
            StepSim(1);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            foreach (var u in _sim.Units.ToArray())
            {
                if (!u.IsAlive || !_sample8InstanceIds.Contains(u.InstanceId) ||
                    !_view.ActionTelemetryByInstance.TryGetValue(u.InstanceId, out var tel) ||
                    !tel.UsedActionTexture || tel.ClipKey is null)
                {
                    continue;
                }

                var st = EnsureStats(stats, u.Definition.Id);
                AddFrame(st, tel.ClipKey, tel.FrameIndex);
                if (u.Definition.IsFlying && tel.ClipKey == ActionClipKeys.Move)
                {
                    var dev = MathF.Max(MathF.Abs(tel.ScaleX - 1f), MathF.Abs(tel.ScaleY - 1f));
                    st.MaxAirMoveScaleDeviation = MathF.Max(st.MaxAirMoveScaleDeviation, dev);
                }

                if (onPose is not null)
                {
                    await onPose(u, tel.ClipKey);
                }
            }

            foreach (var kv in _view.ActionGhostLastPoseByInstance)
            {
                if (!_sample8InstanceIds.Contains(kv.Key) || !_trackedUidByInstance.TryGetValue(kv.Key, out var uid)) continue;
                var st = EnsureStats(stats, uid);
                AddFrame(st, kv.Value.ClipKey, kv.Value.FrameIndex);
            }
        }
    }

    private static void AddFrame(UnitClipStats st, string clip, int frameIndex)
    {
        st.Clips.Add(clip);
        if (!st.Frames.TryGetValue(clip, out var set))
        {
            set = new HashSet<int>();
            st.Frames[clip] = set;
        }
        set.Add(frameIndex);
    }

    private static UnitClipStats EnsureStats(Dictionary<string, UnitClipStats> stats, string uid)
    {
        if (!stats.TryGetValue(uid, out var st))
        {
            st = new UnitClipStats();
            stats[uid] = st;
        }
        return st;
    }

    private static int FramesOf(Dictionary<string, UnitClipStats> stats, string uid, string clip) =>
        stats.TryGetValue(uid, out var st) && st.Frames.TryGetValue(clip, out var set) ? set.Count : 0;

    private static bool HasFrames(Dictionary<string, UnitClipStats> stats, string uid, string clip, int minFrames) =>
        FramesOf(stats, uid, clip) >= minFrames;

    private static bool NeedsLiveCombatClips(Dictionary<string, UnitClipStats> stats, string uid) =>
        !HasFrames(stats, uid, ActionClipKeys.AttackWindup, 2) ||
        !HasFrames(stats, uid, ActionClipKeys.AttackStrike, 2) ||
        !HasFrames(stats, uid, ActionClipKeys.AttackRecover, 2) ||
        !HasFrames(stats, uid, ActionClipKeys.Hit, 1);

    private static bool GroundSamplesSatisfied(Dictionary<string, UnitClipStats> stats)
    {
        foreach (var uid in new[] { "h03B", "h05C" })
        {
            if (!HasFrames(stats, uid, ActionClipKeys.AttackWindup, 2) ||
                !HasFrames(stats, uid, ActionClipKeys.AttackStrike, 2) ||
                !HasFrames(stats, uid, ActionClipKeys.AttackRecover, 2) ||
                !HasFrames(stats, uid, ActionClipKeys.Hit, 1) ||
                !HasFrames(stats, uid, ActionClipKeys.Death, 4))
            {
                return false;
            }
        }
        return true;
    }

    private static void RequireFrames(List<string> missing, Dictionary<string, UnitClipStats> stats, string uid, string clip, int minFrames)
    {
        var n = FramesOf(stats, uid, clip);
        if (n < minFrames)
        {
            missing.Add($"clip-frames-insufficient:{uid}.{clip}(got={n},need={minFrames})");
        }
    }

    private async Task CaptureTrackedGroundDeathMomentsAsync(string directory, List<string> savedShots, HashSet<string> midTaken, HashSet<string> holdTaken)
    {
        foreach (var kv in _view.ActionGhostLastPoseByInstance)
        {
            if (!_sample8InstanceIds.Contains(kv.Key) || !_trackedUidByInstance.TryGetValue(kv.Key, out var uid)) continue;
            if (kv.Value.ClipKey != ActionClipKeys.Death) continue;

            if (!midTaken.Contains(uid) && kv.Value.FrameIndex is >= 3 and <= 5)
            {
                midTaken.Add(uid);
                await CaptureGhostCloseUpAsync(directory, $"{uid}-death-mid", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                savedShots.Add($"{uid}-death-mid.png");
            }

            if (!holdTaken.Contains(uid) && kv.Value.FrameIndex >= 7)
            {
                holdTaken.Add(uid);
                await CaptureGhostCloseUpAsync(directory, $"{uid}-death-hold", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                savedShots.Add($"{uid}-death-hold.png");
            }
        }
    }

    private async Task CaptureGhostCloseUpAsync(string directory, string name, long ghostInstanceId, double wx, double wy)
    {
        _view.SetPresentationClockFrozen(true);
        UiLayout.CameraAutoFollowFrontline = false;
        SetCloseUpCameraForWorldX(wx, UiLayout.MaxCameraZoom);
        _view.QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var focus = UiLayout.WorldPoint(wx, wy);
        if (_view.ActionGhostLastPoseByInstance.TryGetValue(ghostInstanceId, out var gp))
        {
            focus += new Vector2(gp.OffsetX, gp.OffsetY);
        }
        SaveFocusCropImmediate(directory, name, focus);
        _view.SetPresentationClockFrozen(false);
    }

    private async Task CaptureUnitCloseUpAsync(string directory, string name, UnitState u)
    {
        _view.SetPresentationClockFrozen(true);
        UiLayout.CameraAutoFollowFrontline = false;
        SetCloseUpCameraForWorldX(u.X, UiLayout.MaxCameraZoom);
        _view.QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var focus = _view.GetRenderedUnitScreenCenter(_sim, u);
        SaveFocusCropImmediate(directory, name, focus);
        _view.SetPresentationClockFrozen(false);
    }

    private void SaveFocusCropImmediate(string directory, string name, Vector2 focusLogical)
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException($"Viewport image '{name}' is empty.");
        }

        var sx = image.GetWidth() / (float)UiLayout.Width;
        var sy = image.GetHeight() / (float)UiLayout.Height;
        var cw = Math.Min((int)MathF.Round(250f * sx), image.GetWidth());
        var ch = Math.Min((int)MathF.Round(150f * sy), image.GetHeight());
        var cx = Math.Clamp((int)MathF.Round(focusLogical.X * sx - cw * 0.5f), 0, Math.Max(0, image.GetWidth() - cw));
        var cy = Math.Clamp((int)MathF.Round(focusLogical.Y * sy - ch * 0.5f), 0, Math.Max(0, image.GetHeight() - ch));
        using var crop = image.GetRegion(new Rect2I(cx, cy, cw, ch));
        crop.Resize(cw * 2, ch * 2, Image.Interpolation.Nearest);
        crop.SavePng(Path.Combine(directory, name + ".png"));
        image.Dispose();
    }
}
