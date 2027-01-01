using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only full-roster 85 eight-state probe (--action-8state-full-showcase=&lt;dir&gt;).
/// Optional --action-8state-full-uids=uid1,uid2 overrides the representative default set.
/// Reuses 85.1 showcase's tracked-instance simulation harness so AI twins never pollute telemetry.
/// Gate (`missing`) checks real engine playback of configured actionSet clips (spawn, locomotion,
/// contact-hit strike frame presence, ground death / air crash+rest) on tracked instances only.
/// </summary>
public partial class Main
{
    private string? _action8StateFullShowcaseDirectory;
    private string? _action8StateFullUidsArg;

    // 32 units covering all 16 pose builders, all 11 race groups, all three pipeline groups (pure4, ext834, special832)
    private static readonly string[] DefaultFullShowcaseUids =
    {
        "h00Y", "n001", "z002", "n022", "o002", "e00B", "h013", "n000",
        "n02B", "n00W", "n017", "n01P", "n02Y", "n01C", "u001", "n00S",
        "h002", "e005", "h06R", "n014", "h03C", "hrif", "hmtm", "h01H",
        "h06Q", "o008", "e003", "n028", "n00X", "n007", "o009", "u000",
    };

    private async Task RunAction8StateFullShowcaseAsync()
    {
        var directory = _action8StateFullShowcaseDirectory!;
        var savedShots = new List<string>();
        var missing = new List<string>();
        var unitSummaries = new List<object>();
        try
        {
            Directory.CreateDirectory(directory);
            await SetWindowSizeAsync(1920, 1080);

            var spawnMethod = typeof(BattleSimulation).GetMethod(
                "SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(spawnMethod is not null, "SpawnSummonedUnitAt reflection method not found for full 8-state showcase.");

            var uids = string.IsNullOrWhiteSpace(_action8StateFullUidsArg)
                ? DefaultFullShowcaseUids
                : _action8StateFullUidsArg.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            // Deduplicate preserving order
            var seenUid = new HashSet<string>(StringComparer.Ordinal);
            var orderedUids = new List<string>();
            foreach (var uid in uids)
            {
                if (seenUid.Add(uid)) orderedUids.Add(uid);
            }

            // Pre-load specs and filter out any uid without actionSet (counted into missing)
            var validUids = new List<string>();
            var specByUid = new Dictionary<string, UnitActionSetSpec>(StringComparer.Ordinal);
            foreach (var uid in orderedUids)
            {
                var spec = PixelArtLibrary.GetUnitActionSetSpec(uid);
                if (spec is null || spec.Clips.Count == 0)
                {
                    missing.Add($"missing-actionSet:{uid}");
                    continue;
                }
                validUids.Add(uid);
                specByUid[uid] = spec;
            }

            // Batch into groups of up to 4 units (same group shares one locomotion match and one combat match)
            const int groupSize = 4;
            var groupIndex = 0;
            for (var gi = 0; gi < validUids.Count; gi += groupSize)
            {
                var group = validUids.Skip(gi).Take(groupSize).ToList();
                var statsMove = new Dictionary<string, UnitClipStats>(StringComparer.Ordinal);
                var statsCombat = new Dictionary<string, UnitClipStats>(StringComparer.Ordinal);

                // ---- Stage 1: spawn entrance + locomotion ----
                StartAction8StateMatch(9100 + groupIndex, out statsMove);
                var shotsLocoTaken = new HashSet<string>(StringComparer.Ordinal);
                // Spawn all 4 units at tick 0 so every tracked unit receives full SpawnProtectionTicksRemaining.
                for (var i = 0; i < group.Count; i++)
                {
                    SpawnTracked(spawnMethod!, group[i], FactionId.Player, 780 + i * 115, 440 + i * 68, maxHpOverride: 60000);
                }
                for (var t = 0; t < 240; t++)
                {
                    // Delay distant enemy blockers until tick 14 so casters with starting mana (e.g. n00S)
                    // finish their initial spawn entrance clip before casting an ability.
                    if (t == 14)
                    {
                        SpawnUntracked(spawnMethod!, "e00A", FactionId.Enemy, 3550, 480, maxHpOverride: 200000);
                        SpawnUntracked(spawnMethod!, "e00A", FactionId.Enemy, 3580, 600, maxHpOverride: 200000);
                    }
                    await StepAndCollectAsync(1, statsMove, async (u, clip) =>
                    {
                        if (!_sample8InstanceIds.Contains(u.InstanceId)) return;
                        var key = $"{u.Definition.Id}.{clip}";
                        if (shotsLocoTaken.Contains(key)) return;
                        if (clip == ActionClipKeys.Spawn || clip == ActionClipKeys.Move || clip == ActionClipKeys.Run)
                        {
                            var tel = _view.ActionTelemetryByInstance[u.InstanceId];
                            if (clip == ActionClipKeys.Spawn && tel.FrameIndex < 2) return;
                            shotsLocoTaken.Add(key);
                            await CaptureUnitCloseUpAsync(directory, $"{u.Definition.Id}-full-{clip}", u);
                            savedShots.Add($"{u.Definition.Id}-full-{clip}.png");
                        }
                    });
                    if (t > 90 && group.All(uid => MoveLocoSatisfied(uid, specByUid[uid], statsMove)))
                    {
                        break;
                    }
                }

                // ---- Stage 2: combat (windup/strike/recover or 83.4/special attack) + hit + death/crash ----
                StartAction8StateMatch(9200 + groupIndex, out statsCombat);
                var deathsShot = new HashSet<string>(StringComparer.Ordinal);
                var combatShotsTaken = new HashSet<string>(StringComparer.Ordinal);

                SpawnGroupCombatants(spawnMethod!, group);
                for (var t = 0; t < 760; t++)
                {
                    // Once a tracked unit has rendered its attack frames (or after tick 200), surround it with
                    // high-DPS omni-target enemy squads (n000 hits both ground & air; u000 adds anti-air burst)
                    // so every tracked unit genuinely takes lethal combat damage and plays death / crash.
                    if (t > 20 && t % 25 == 0)
                    {
                        foreach (var u in _sim.Units.ToArray())
                        {
                            if (!u.IsAlive || !_sample8InstanceIds.Contains(u.InstanceId)) continue;
                            var uid = u.Definition.Id;
                            if (!CombatAttackSatisfied(uid, specByUid[uid], statsCombat) && t < 200) continue;
                            SpawnUntracked(spawnMethod!, "n000", FactionId.Enemy, u.X + 36, u.Y - 10, maxHpOverride: 80000);
                            SpawnUntracked(spawnMethod!, "n000", FactionId.Enemy, u.X - 36, u.Y + 10, maxHpOverride: 80000);
                            if (u.Definition.IsFlying)
                            {
                                SpawnUntracked(spawnMethod!, "u000", FactionId.Enemy, u.X + 85, u.Y, maxHpOverride: 80000);
                            }
                        }
                    }

                    await StepAndCollectAsync(1, statsCombat, async (u, clip) =>
                    {
                        if (!_sample8InstanceIds.Contains(u.InstanceId)) return;
                        var uid = u.Definition.Id;
                        if (clip is ActionClipKeys.AttackStrike or ActionClipKeys.Attack or ActionClipKeys.AttackGround or ActionClipKeys.AttackAir or ActionClipKeys.Cast)
                        {
                            var key = $"{uid}.{clip}.shot";
                            if (combatShotsTaken.Contains(key)) return;
                            var tel = _view.ActionTelemetryByInstance[u.InstanceId];
                            if (specByUid.TryGetValue(uid, out var sp) && sp.TryGetClip(clip, out var cc) && clip != ActionClipKeys.Attack)
                            {
                                if (tel.FrameIndex != cc.ContactIndex && tel.FrameIndex < cc.ContactIndex) return;
                            }
                            combatShotsTaken.Add(key);
                            await CaptureUnitCloseUpAsync(directory, $"{uid}-full-{clip}", u);
                            savedShots.Add($"{uid}-full-{clip}.png");
                        }
                    });

                    // Capture ghost death / crash moments cleanly
                    foreach (var kv in _view.ActionGhostLastPoseByInstance)
                    {
                        if (!_sample8InstanceIds.Contains(kv.Key) || !_trackedUidByInstance.TryGetValue(kv.Key, out var uid)) continue;
                        var skey = $"{uid}.{kv.Value.ClipKey}";
                        if (deathsShot.Contains(skey)) continue;
                        if (kv.Value.ClipKey == ActionClipKeys.Death)
                        {
                            deathsShot.Add(skey);
                            await CaptureGhostCloseUpAsync(directory, $"{uid}-full-death", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                            savedShots.Add($"{uid}-full-death.png");
                        }
                        else if (kv.Value.ClipKey == ActionClipKeys.Crash && kv.Value.FrameIndex >= 2)
                        {
                            deathsShot.Add(skey);
                            await CaptureGhostCloseUpAsync(directory, $"{uid}-full-crash", kv.Key, kv.Value.WorldX, kv.Value.WorldY);
                            savedShots.Add($"{uid}-full-crash.png");
                        }
                    }

                    if (t > 200 && group.All(uid => DeathSatisfied(uid, specByUid[uid], statsCombat)) && group.All(uid => CombatAttackSatisfied(uid, specByUid[uid], statsCombat)))
                    {
                        break;
                    }
                }

                // Merge per-unit summaries and evaluate strict missing list for this group
                foreach (var uid in group)
                {
                    var spec = specByUid[uid];
                    CheckUnitLocoGates(missing, uid, spec, statsMove);
                    CheckUnitCombatGates(missing, uid, spec, statsCombat);
                    var combinedClips = new SortedSet<string>(StringComparer.Ordinal);
                    var distinct = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var st in new[] { statsMove, statsCombat })
                    {
                        if (!st.TryGetValue(uid, out var u)) continue;
                        foreach (var c in u.Clips) combinedClips.Add(c);
                        foreach (var kv in u.Frames)
                        {
                            distinct.TryGetValue(kv.Key, out var prev);
                            // distinct frames union approximation via max is not enough; recompute exact union below
                            distinct[kv.Key] = Math.Max(prev, kv.Value.Count);
                        }
                    }
                    var exactFrames = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
                    foreach (var st in new[] { statsMove, statsCombat })
                    {
                        if (!st.TryGetValue(uid, out var u)) continue;
                        foreach (var kv in u.Frames)
                        {
                            if (!exactFrames.TryGetValue(kv.Key, out var set))
                            {
                                set = new SortedSet<int>();
                                exactFrames[kv.Key] = set;
                            }
                            foreach (var f in kv.Value) set.Add(f);
                        }
                    }
                    unitSummaries.Add(new
                    {
                        uid,
                        template = spec.Template,
                        configuredClips = spec.Clips.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                        observedClips = combinedClips.ToArray(),
                        distinctFrames = exactFrames.ToDictionary(kv => kv.Key, kv => kv.Value.Count, StringComparer.Ordinal),
                        frameIndices = exactFrames.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.Ordinal),
                    });
                }

                groupIndex++;
            }

            // Keep dedicated `_sample8InstanceIds` isolated; done with simulation.
            var report = new
            {
                ok = missing.Count == 0,
                unitsRequested = orderedUids.Count,
                unitsPassed = unitSummaries.Count,
                screenshots = savedShots,
                missing,
                units = unitSummaries,
            };
            File.WriteAllText(
                Path.Combine(directory, "action_8state_full_report.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
                new System.Text.UTF8Encoding(false));

            if (missing.Count > 0)
            {
                GD.PrintErr($"[BastionDuel] ACTION_8STATE_FULL_FAIL missingCount={missing.Count} first={string.Join(",", missing.Take(20))}");
                GetTree().Quit(2);
                return;
            }

            GD.Print($"[BastionDuel] ACTION_8STATE_FULL_OK units={unitSummaries.Count} shots={savedShots.Count}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ACTION_8STATE_FULL_EXCEPTION: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private void SpawnGroupCombatants(MethodInfo spawnMethod, List<string> group)
    {
        for (var i = 0; i < group.Count; i++)
        {
            var uid = group[i];
            var def = _gameData.GetUnit(uid);
            var y = 420 + i * 76;
            var isAir = def.IsFlying;
            var hp = isAir ? 260 : 220;
            // Place target inside the unit's comfortable attack band (above minimum range for siege/ranged, close for melee)
            var range = def.Attacks.Count > 0 ? (float)def.PrimaryAttack.Range : 80f;
            var minRange = def.Attacks.Count > 0 ? (float)def.PrimaryAttack.MinRange : 0f;
            var dist = range >= 300f
                ? Math.Clamp(MathF.Max(minRange + 90f, range * 0.65f), 220f, MathF.Max(220f, MathF.Min(range - 40f, 520f)))
                : 75f;
            SpawnTracked(spawnMethod, uid, FactionId.Player, 960, y, maxHpOverride: hp);
            if (isAir)
            {
                SpawnUntracked(spawnMethod, "u000", FactionId.Enemy, 960 + dist, y - 12, maxHpOverride: 200000);
                SpawnUntracked(spawnMethod, "e00A", FactionId.Enemy, 960 + MathF.Min(dist, 260f), y + 14, maxHpOverride: 200000);
            }
            else
            {
                SpawnUntracked(spawnMethod, "e00A", FactionId.Enemy, 960 + dist, y, maxHpOverride: 200000);
                SpawnUntracked(spawnMethod, "u000", FactionId.Enemy, 960 + MathF.Min(dist + 40f, 360f), y + 16, maxHpOverride: 200000);
            }
        }
    }

    private bool IsAirUnit(string uid) => _gameData.GetUnit(uid).IsFlying;

    private bool MoveLocoSatisfied(string uid, UnitActionSetSpec spec, Dictionary<string, UnitClipStats> stats)
    {
        var def = _gameData.GetUnit(uid);
        var hasMoveSlot = spec.TryGetClip(ActionClipKeys.Move, out _) || spec.TryGetClip(ActionClipKeys.Run, out _);
        if (hasMoveSlot && def.MoveSpeed >= 20)
        {
            if (FramesOf(stats, uid, ActionClipKeys.Move) < 3 && FramesOf(stats, uid, ActionClipKeys.Run) < 3)
                return false;
        }
        if (spec.TryGetClip(ActionClipKeys.Spawn, out _) && FramesOf(stats, uid, ActionClipKeys.Spawn) < 2)
            return false;
        return true;
    }

    private void CheckUnitLocoGates(List<string> missing, string uid, UnitActionSetSpec spec, Dictionary<string, UnitClipStats> stats)
    {
        if (spec.TryGetClip(ActionClipKeys.Spawn, out _))
        {
            RequireFrames(missing, stats, uid, ActionClipKeys.Spawn, 2);
        }
        var def = _gameData.GetUnit(uid);
        var hasMoveSlot = spec.TryGetClip(ActionClipKeys.Move, out _) || spec.TryGetClip(ActionClipKeys.Run, out _);
        if (hasMoveSlot && def.MoveSpeed >= 20 &&
            FramesOf(stats, uid, ActionClipKeys.Move) < 3 && FramesOf(stats, uid, ActionClipKeys.Run) < 3)
        {
            missing.Add($"locomotion-move-missing:{uid} (move={FramesOf(stats, uid, ActionClipKeys.Move)}, run={FramesOf(stats, uid, ActionClipKeys.Run)})");
        }
    }

    private static bool CombatAttackSatisfied(string uid, UnitActionSetSpec spec, Dictionary<string, UnitClipStats> stats)
    {
        // Non-blocking helper used only for early-break loop condition
        if (spec.TryGetClip(ActionClipKeys.AttackStrike, out var sc))
            return FramesOf(stats, uid, ActionClipKeys.AttackStrike) >= 2 && HasFrameIndex(stats, uid, ActionClipKeys.AttackStrike, sc.ContactIndex);
        if (spec.TryGetClip(ActionClipKeys.Attack, out var ac))
            return FramesOf(stats, uid, ActionClipKeys.Attack) >= 2 && HasFrameIndex(stats, uid, ActionClipKeys.Attack, ac.ContactIndex);
        if (spec.Template == "rifleman_shoot")
            return FramesOf(stats, uid, ActionClipKeys.AttackGround) >= 2 || FramesOf(stats, uid, ActionClipKeys.AttackAir) >= 2;
        return true;
    }

    private static bool HasFrameIndex(Dictionary<string, UnitClipStats> stats, string uid, string clip, int idx)
    {
        return stats.TryGetValue(uid, out var st) && st.Frames.TryGetValue(clip, out var set) && set.Contains(idx);
    }

    private static bool DeathSatisfied(string uid, UnitActionSetSpec spec, Dictionary<string, UnitClipStats> stats)
    {
        if (spec.TryGetClip(ActionClipKeys.Crash, out _))
        {
            if (FramesOf(stats, uid, ActionClipKeys.Crash) < 3) return false;
            if (spec.TryGetClip(ActionClipKeys.Death, out _) && FramesOf(stats, uid, ActionClipKeys.Death) < 1) return false;
            return true;
        }
        if (spec.TryGetClip(ActionClipKeys.Death, out _))
            return FramesOf(stats, uid, ActionClipKeys.Death) >= 4;
        return true;
    }

    private void CheckUnitCombatGates(List<string> missing, string uid, UnitActionSetSpec spec, Dictionary<string, UnitClipStats> stats)
    {
        // Attack core gate: impact/contactIndex frame must really be rendered on the tracked unit
        if (spec.TryGetClip(ActionClipKeys.AttackStrike, out var sc))
        {
            if (!HasFrameIndex(stats, uid, ActionClipKeys.AttackStrike, sc.ContactIndex))
                missing.Add($"strike-contact-frame-missing:{uid} (want frame {sc.ContactIndex}, saw {string.Join("/", ObservedIndices(stats, uid, ActionClipKeys.AttackStrike))})");
        }
        else if (spec.Template is "melee_strike" or "ranged_shot" && spec.TryGetClip(ActionClipKeys.Attack, out var ac))
        {
            if (!HasFrameIndex(stats, uid, ActionClipKeys.Attack, ac.ContactIndex))
                missing.Add($"attack-contact-frame-missing:{uid}");
        }
        else if (spec.Template == "rifleman_shoot")
        {
            if (FramesOf(stats, uid, ActionClipKeys.AttackGround) < 2 && FramesOf(stats, uid, ActionClipKeys.AttackAir) < 2)
                missing.Add($"rifleman-attack-missing:{uid}");
        }
        else if (spec.Template == "paladin_cast")
        {
            if (FramesOf(stats, uid, ActionClipKeys.Cast) < 2)
                missing.Add($"paladin-cast-missing:{uid}");
            // 86.8.2 (S1): paladin must also show real basic-attack swing frames, not jump straight back to walk.
            if (FramesOf(stats, uid, ActionClipKeys.Attack) < 2)
                missing.Add($"paladin-attack-missing:{uid} (want >=2 attack frames, saw {string.Join("/", ObservedIndices(stats, uid, ActionClipKeys.Attack))})");
        }
        else if (spec.Template is "mortar_reload" or "railgun_tank" && spec.TryGetClip(ActionClipKeys.Attack, out _))
        {
            if (FramesOf(stats, uid, ActionClipKeys.Attack) < 2)
                missing.Add($"cycle-attack-missing:{uid}.{spec.Template}");
        }
        else if (spec.Template == "blackhawk_flight")
        {
            if (FramesOf(stats, uid, ActionClipKeys.AttackAir) < 1 && FramesOf(stats, uid, ActionClipKeys.AttackGround) < 1)
                missing.Add($"blackhawk-attack-missing:{uid}");
        }

        // Death / crash gate
        if (spec.TryGetClip(ActionClipKeys.Crash, out _))
        {
            RequireFrames(missing, stats, uid, ActionClipKeys.Crash, 3);
            if (spec.TryGetClip(ActionClipKeys.Death, out _))
            {
                RequireFrames(missing, stats, uid, ActionClipKeys.Death, 1);
            }
        }
        else if (spec.TryGetClip(ActionClipKeys.Death, out _))
        {
            RequireFrames(missing, stats, uid, ActionClipKeys.Death, 4);
        }
    }

    private static IEnumerable<int> ObservedIndices(Dictionary<string, UnitClipStats> stats, string uid, string clip) =>
        stats.TryGetValue(uid, out var st) && st.Frames.TryGetValue(clip, out var set) ? set.OrderBy(x => x) : Enumerable.Empty<int>();
}
