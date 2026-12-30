using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only 83.2 action/material showcase probe (--action-showcase=&lt;dir&gt;).
/// Runs StartMatch's real BattleSimulation and spawns controlled squads of the six sample units via Core's
/// own SpawnSummonedUnitAt so real weapons/casts/damage/events run unmodified, records per-frame BattleView
/// pose telemetry and saves 2x NEAREST close-up PNGs. Capture-mode isolated: never writes player settings.
/// </summary>
public partial class Main
{
    private string? _actionShowcaseDirectory;

    private static readonly string[] ShowcaseSampleUnitIds =
    {
        "hfoo", "hrif", "h03C", "hmtm", "h06Q", "h01H",
    };

    private async Task RunActionShowcaseAsync()
    {
        var directory = _actionShowcaseDirectory!;
        try
        {
            Directory.CreateDirectory(directory);
            if (_captureWindowSize is { } captureSize)
            {
                await SetWindowSizeAsync(captureSize.X, captureSize.Y);
            }

            _menuPanel.SetTechModeEnabled(true);
            _menuPanel.SelectRaces("人類", "機械");
            _nextSeed = 83;
            StartMatch();
            _paused = false;
            _captureMode = true;
            _view.Paused = false;
            _view.RenderAlpha = 1f;
            _view.ActionTelemetryEnabled = true;
            _view.ClearMaterialShardStats();

            var spawnMethod = typeof(BattleSimulation).GetMethod(
                "SpawnSummonedUnitAt",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Require(spawnMethod is not null, "SpawnSummonedUnitAt reflection method not found for showcase probe.");

            var squadTemplate = new (FactionId Owner, string UnitId, double RelX, double Y)[]
            {
                (FactionId.Player, "hfoo", -180, 520),
                (FactionId.Player, "hfoo", -150, 585),
                (FactionId.Player, "hrif", -320, 500),
                (FactionId.Player, "hrif", -310, 615),
                (FactionId.Player, "hmtm", -430, 548),
                (FactionId.Player, "h03C", -260, 558),
                (FactionId.Player, "h016", -210, 470),
                (FactionId.Enemy, "h06Q", 170, 480),
                (FactionId.Enemy, "h06Q", 230, 565),
                (FactionId.Enemy, "h01H", 140, 535),
                (FactionId.Enemy, "h01H", 250, 610),
            };

            var seenClips = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var usedPoseFrames = new Dictionary<string, int>(StringComparer.Ordinal);
            var scaleDeviation = new Dictionary<string, float>(StringComparer.Ordinal);
            var contactHoldMaxStreak = new Dictionary<string, int>(StringComparer.Ordinal);
            var contactStreakCur = new Dictionary<long, (string Clip, int Frame, int Streak)>();
            var savedShotPaths = new List<string>();
            var savedShots = new HashSet<string>(StringComparer.Ordinal);
            var materialShotsDone = new HashSet<HitMaterialKind>();
            var heliDeathPositions = new List<double>();
            var prevHeliAlive = new HashSet<long>();

            bool rotorPauseStable = false;
            bool rotorAdvancedWhileRunning = false;
            var rotorFramesSeen = new HashSet<int>();

            var maxTicks = 25 * 120;
            var ticksElapsed = 0;
            while (ticksElapsed < maxTicks && _sim.Outcome == BattleOutcome.Ongoing)
            {
                if (ticksElapsed % 50 == 0)
                {
                    var anchorX = Math.Clamp(_sim.LaneClaimCenter, 2700.0, 3700.0);
                    var targetCounts = new Dictionary<string, int>(StringComparer.Ordinal)
                    {
                        ["hfoo"] = 3, ["hrif"] = 3, ["hmtm"] = 1, ["h03C"] = 2, ["h016"] = 2,
                        ["h06Q"] = 2, ["h01H"] = 2,
                    };
                    var aliveByType = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var u in _sim.Units)
                    {
                        if (u.IsAlive && targetCounts.ContainsKey(u.Definition.Id))
                        {
                            aliveByType[u.Definition.Id] = aliveByType.GetValueOrDefault(u.Definition.Id) + 1;
                        }
                    }

                    foreach (var (owner, unitId, relX, wy) in squadTemplate)
                    {
                        if (aliveByType.GetValueOrDefault(unitId) >= targetCounts[unitId]) continue;
                        var def = _gameData.GetUnit(unitId);
                        spawnMethod!.Invoke(_sim, new object?[] { owner, def, anchorX + relX, wy, null, false, null });
                        aliveByType[unitId] = aliveByType.GetValueOrDefault(unitId) + 1;
                    }
                }

                StepSim(2);
                ticksElapsed += 2;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var sampleAlive = new Dictionary<long, UnitState>();
                var heliNow = new HashSet<long>();
                foreach (var u in _sim.Units)
                {
                    if (!u.IsAlive) continue;
                    if (u.Definition.Id == "h06Q") heliNow.Add(u.InstanceId);
                    if (Array.IndexOf(ShowcaseSampleUnitIds, u.Definition.Id) >= 0)
                    {
                        sampleAlive[u.InstanceId] = u;
                    }
                }

                foreach (var deadHeliId in prevHeliAlive.Where(id => !heliNow.Contains(id)))
                {
                    heliDeathPositions.Add(_sim.LaneClaimCenter);
                }

                prevHeliAlive.Clear();
                foreach (var id in heliNow) prevHeliAlive.Add(id);

                foreach (var kv in _view.ActionTelemetryByInstance)
                {
                    if (!sampleAlive.TryGetValue(kv.Key, out var unit)) continue;
                    var uid = unit.Definition.Id;
                    var tel = kv.Value;
                    if (!seenClips.TryGetValue(uid, out var clipSet))
                    {
                        clipSet = new HashSet<string>(StringComparer.Ordinal);
                        seenClips[uid] = clipSet;
                    }

                    if (tel.UsedActionTexture && tel.ClipKey is not null)
                    {
                        clipSet.Add(tel.ClipKey);
                        usedPoseFrames[uid] = usedPoseFrames.GetValueOrDefault(uid) + 1;
                    }

                    var dev = MathF.Max(MathF.Abs(tel.ScaleX - 1f), MathF.Abs(tel.ScaleY - 1f));
                    scaleDeviation[uid] = MathF.Max(scaleDeviation.GetValueOrDefault(uid), dev);
                    if (tel.HasRotorOverlay)
                    {
                        rotorFramesSeen.Add(tel.RotorFrame);
                        if (rotorFramesSeen.Count >= 3) rotorAdvancedWhileRunning = true;
                    }

                    var clipSpec = PixelArtLibrary.GetUnitActionSetSpec(uid) is { } us &&
                        tel.ClipKey is { } ck && us.TryGetClip(ck, out var cs) ? cs : null;
                    if (tel.ActionKindLabel == "Attack" && clipSpec is not null && tel.FrameIndex == clipSpec.ContactIndex)
                    {
                        if (contactStreakCur.TryGetValue(unit.InstanceId, out var prev) &&
                            prev.Clip == tel.ClipKey && prev.Frame == tel.FrameIndex)
                        {
                            var nextStreak = prev.Streak + 1;
                            contactStreakCur[unit.InstanceId] = (prev.Clip, prev.Frame, nextStreak);
                            contactHoldMaxStreak[uid] = Math.Max(contactHoldMaxStreak.GetValueOrDefault(uid), nextStreak);
                        }
                        else
                        {
                            contactStreakCur[unit.InstanceId] = (tel.ClipKey!, tel.FrameIndex, 1);
                        }
                    }
                    else
                    {
                        contactStreakCur.Remove(unit.InstanceId);
                    }
                }

                foreach (var u in sampleAlive.Values)
                {
                    if (!_view.ActionTelemetryByInstance.TryGetValue(u.InstanceId, out var tel)) continue;
                    if (!tel.UsedActionTexture) continue;
                    var shotName = MomentShotName(u.Definition.Id, tel);
                    if (shotName is null || savedShots.Contains(shotName)) continue;
                    _view.SetPresentationClockFrozen(true);
                    SetCloseUpCameraForWorldX(u.X, UiLayout.MaxCameraZoom);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var focusScreen = _view.GetRenderedUnitScreenCenter(_sim, u);
                    await SaveShowcasePngAsync(directory, shotName, focusScreen);
                    _view.SetPresentationClockFrozen(false);
                    savedShots.Add(shotName);
                    savedShotPaths.Add(shotName + ".png");
                }

                foreach (var mat in new[] { HitMaterialKind.MetalArmor, HitMaterialKind.SoftFlesh, HitMaterialKind.MechChassis, HitMaterialKind.StoneGround })
                {
                    if (materialShotsDone.Contains(mat)) continue;
                    if (_view.MaterialShardDrawCounts.GetValueOrDefault(mat) < 6) continue;
                    if (!_view.MaterialShardPositionsThisFrame.TryGetValue(mat, out var shardScreen)) continue;
                    var shardWorld = UiLayout.ScreenToWorld(shardScreen);
                    _view.SetPresentationClockFrozen(true);
                    SetCloseUpCameraForWorldX(shardWorld.X, UiLayout.MaxCameraZoom);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var mName = $"material-{mat.ToString().ToLowerInvariant()}";
                    await SaveShowcasePngAsync(directory, mName, new Vector2(UiLayout.WorldX(shardWorld.X), shardScreen.Y));
                    _view.SetPresentationClockFrozen(false);
                    materialShotsDone.Add(mat);
                    savedShots.Add(mName);
                    savedShotPaths.Add(mName + ".png");
                }

                if (!rotorPauseStable && rotorAdvancedWhileRunning && ticksElapsed > 200)
                {
                    _paused = true;
                    _view.Paused = true;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var frameBefore = FirstRotorFrameOfType("h06Q");
                    for (var f = 0; f < 8; f++)
                    {
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    }

                    var frameAfter = FirstRotorFrameOfType("h06Q");
                    rotorPauseStable = frameBefore >= 0 && frameBefore == frameAfter;
                    if (rotorPauseStable)
                    {
                        await SaveShowcasePngAsync(directory, "sample-h06q-paused");
                        savedShots.Add("sample-h06q-paused");
                        savedShotPaths.Add("sample-h06q-paused.png");
                    }

                    _paused = false;
                    _view.Paused = false;
                }

                if (heliDeathPositions.Count > 0 && !savedShots.Contains("sample-h06q-crash"))
                {
                    var dX = heliDeathPositions[0];
                    SetCloseUpCameraForWorldX(dX, UiLayout.MaxCameraZoom);
                    await SaveShowcasePngAsync(directory, "sample-h06q-crash", new Vector2(UiLayout.WorldX(dX), 500f));
                    savedShots.Add("sample-h06q-crash");
                    savedShotPaths.Add("sample-h06q-crash.png");
                }

                if (ShowcaseReady(seenClips, materialShotsDone, rotorPauseStable, rotorAdvancedWhileRunning))
                {
                    break;
                }
            }

            await CaptureIsolatedMaterialCloseUpsAsync(directory, spawnMethod!, materialShotsDone);
            foreach (var m in new[] { "metalarmor", "softflesh", "mechchassis", "stoneground" })
            {
                var mFile = $"material-{m}.png";
                if (!savedShotPaths.Contains(mFile)) savedShotPaths.Add(mFile);
            }

            SetCloseUpCameraForWorldX(_sim.LaneClaimCenter, UiLayout.MaxCameraZoom);
            await SaveShowcasePngAsync(directory, "sample-frontline-overview");
            savedShotPaths.Add("sample-frontline-overview.png");
            var prevBgKey = PixelArtLibrary.SetBackground(BackgroundThemeLogic.MeadowKey);
            await SaveShowcasePngAsync(directory, "sample-frontline-meadow-compare");
            savedShotPaths.Add("sample-frontline-meadow-compare.png");
            PixelArtLibrary.SetBackground(prevBgKey == BackgroundThemeLogic.MeadowKey ? BackgroundThemeLogic.SnowGorgeKey : prevBgKey);

            var missing = new List<string>();
            foreach (var uid in ShowcaseSampleUnitIds)
            {
                if (usedPoseFrames.GetValueOrDefault(uid) == 0)
                {
                    missing.Add($"unit-never-rendered-action-texture:{uid}");
                }
            }

            if (scaleDeviation.GetValueOrDefault("h01H") > 0.001f || scaleDeviation.GetValueOrDefault("h06Q") > 0.001f)
            {
                missing.Add("tank-or-helicopter-body-squash-nonzero");
            }

            if (!rotorPauseStable) missing.Add("rotor-pause-stability-not-verified");
            if (!rotorAdvancedWhileRunning) missing.Add("rotor-did-not-advance-while-running");
            foreach (var mat in new[] { HitMaterialKind.MetalArmor, HitMaterialKind.SoftFlesh, HitMaterialKind.MechChassis, HitMaterialKind.StoneGround })
            {
                if (_view.MaterialShardDrawCounts.GetValueOrDefault(mat) == 0)
                {
                    missing.Add($"material-shards-missing:{mat}");
                }
            }

            RequireSeenClip(missing, seenClips, "hfoo", ActionClipKeys.Attack);
            RequireSeenClip(missing, seenClips, "hrif", ActionClipKeys.AttackAir);
            RequireSeenClip(missing, seenClips, "hrif", ActionClipKeys.AttackGround);
            RequireSeenClip(missing, seenClips, "h03C", ActionClipKeys.Cast);
            RequireSeenClip(missing, seenClips, "hmtm", ActionClipKeys.Attack);
            RequireSeenClip(missing, seenClips, "h06Q", ActionClipKeys.AttackGround);
            RequireSeenClip(missing, seenClips, "h06Q", ActionClipKeys.AttackAir);
            RequireSeenClip(missing, seenClips, "h01H", ActionClipKeys.Attack);

            var report = new
            {
                ok = missing.Count == 0,
                ticksSimulated = ticksElapsed,
                seenClipsByUnit = seenClips.ToDictionary(kv => kv.Key, kv => kv.Value.OrderBy(x => x).ToArray()),
                usedPoseFrames,
                contactHoldMaxStreak,
                scaleDeviationMax = scaleDeviation,
                materialShardDrawCounts = _view.MaterialShardDrawCounts.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
                rotorPauseStable,
                rotorAdvancedWhileRunning,
                rotorFrameVarietyCount = rotorFramesSeen.Count,
                screenshots = savedShotPaths,
                missing,
            };
            File.WriteAllText(
                Path.Combine(directory, "action_showcase_report.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }),
                new System.Text.UTF8Encoding(false));

            if (missing.Count > 0)
            {
                GD.PrintErr($"[BastionDuel] ACTION_SHOWCASE_FAIL: {string.Join(",", missing)}");
                GetTree().Quit(2);
                return;
            }

            GD.Print($"[BastionDuel] ACTION_SHOWCASE_OK ticks={ticksElapsed} shots={savedShotPaths.Count} " +
                     $"rotorPause={rotorPauseStable} rotorAdv={rotorAdvancedWhileRunning} " +
                     $"materials={string.Join(",", _view.MaterialShardDrawCounts.Select(kv => $"{kv.Key}:{kv.Value}"))}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ACTION_SHOWCASE_EXCEPTION: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private async Task CaptureIsolatedMaterialCloseUpsAsync(string directory, MethodInfo spawnMethod, HashSet<HitMaterialKind> alreadyDone)
    {
        // Four far-apart 1v1 clean spots on the lane without paladins (no shield rings covering the shards).
        var setups = new (HitMaterialKind Mat, string File, string Attacker, FactionId AtkOwner, string? Target, double BaseX)[]
        {
            (HitMaterialKind.MetalArmor, "material-metalarmor", "hrif", FactionId.Player, "hfoo", 1650.0), // melee metal? use melee attacker below
            (HitMaterialKind.SoftFlesh, "material-softflesh", "hfoo", FactionId.Player, "hrif", 2250.0),
            (HitMaterialKind.MechChassis, "material-mechchassis", "hrif", FactionId.Enemy, "h01H", 4350.0), // shooting chassis -> chips? bullet on chassis uses BulletChassis visual MechChips
            (HitMaterialKind.StoneGround, "material-stoneground", "hmtm", FactionId.Player, "h01H", 4750.0),
        };
        // For MetalArmor use melee hfoo vs hfoo to produce melee armor sparks cleanly.
        setups[0] = (HitMaterialKind.MetalArmor, "material-metalarmor", "hfoo", FactionId.Player, "hfoo", 1650.0);

        var prevCounts = new Dictionary<HitMaterialKind, int>();
        foreach (var m in new[] { HitMaterialKind.MetalArmor, HitMaterialKind.SoftFlesh, HitMaterialKind.MechChassis, HitMaterialKind.StoneGround })
        {
            prevCounts[m] = _view.MaterialShardDrawCounts.GetValueOrDefault(m);
        }

        var captured = new HashSet<HitMaterialKind>();
        for (var step = 0; step < 600 && captured.Count < setups.Length; step++)
        {
            if (step % 40 == 0)
            {
                foreach (var s in setups)
                {
                    if (captured.Contains(s.Mat)) continue;
                    var defA = _gameData.GetUnit(s.Attacker);
                    // Spawn attacker slightly facing toward target; for enemy attacker mirror X side
                    var atkX = s.AtkOwner == FactionId.Player ? s.BaseX - 40.0 : s.BaseX + 60.0;
                    spawnMethod.Invoke(_sim, new object?[] { s.AtkOwner, defA, atkX, 548.0, null, false, null });
                    if (s.Target is { } tid)
                    {
                        var tgtX = s.AtkOwner == FactionId.Player ? s.BaseX + 20.0 : s.BaseX;
                        spawnMethod.Invoke(_sim, new object?[] { FactionId.Enemy, _gameData.GetUnit(tid), tgtX, 552.0, null, false, null });
                    }
                    else
                    {
                        spawnMethod.Invoke(_sim, new object?[] { FactionId.Enemy, _gameData.GetUnit("h01H"), s.BaseX + 260.0, 552.0, null, false, null });
                    }
                }
            }

            StepSim(1);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            foreach (var s in setups)
            {
                if (captured.Contains(s.Mat)) continue;
                var nowCount = _view.MaterialShardDrawCounts.GetValueOrDefault(s.Mat);
                if (nowCount - prevCounts[s.Mat] >= 2 &&
                    _view.MaterialShardPositionsThisFrame.TryGetValue(s.Mat, out var localShardScreen))
                {
                    var localShardWorld = UiLayout.ScreenToWorld(localShardScreen);
                    if (Math.Abs(localShardWorld.X - s.BaseX) < 360.0)
                    {
                        _view.SetPresentationClockFrozen(true);
                        SetCloseUpCameraForWorldX(localShardWorld.X, UiLayout.MaxCameraZoom);
                        await SaveShowcasePngAsync(directory, s.File, new Vector2(UiLayout.WorldX(localShardWorld.X), localShardWorld.Y));
                        _view.SetPresentationClockFrozen(false);
                        captured.Add(s.Mat);
                    }
                }

                prevCounts[s.Mat] = nowCount;
            }
        }

        GD.Print($"[BastionDuel] isolated material closeups captured={captured.Count}/4 ({string.Join(",", captured)})" + $" alreadyDoneBefore={alreadyDone.Count}");
    }

    private static void RequireSeenClip(List<string> missing, Dictionary<string, HashSet<string>> seen, string uid, string clip)
    {
        if (!seen.TryGetValue(uid, out var set) || !set.Contains(clip))
        {
            missing.Add($"clip-not-observed:{uid}.{clip}");
        }
    }

    private static string? MomentShotName(string uid, BattleView.ActionSampleTelemetry tel) => (uid, tel.ClipKey, tel.ActionKindLabel) switch
    {
        ("hfoo", ActionClipKeys.Attack, "Attack") => "sample-hfoo-attack",
        ("hrif", ActionClipKeys.AttackAir, _) => "sample-hrif-air",
        ("hrif", ActionClipKeys.AttackGround, _) => "sample-hrif-ground",
        ("h03C", ActionClipKeys.Cast, "Cast") => "sample-h03c-release",
        ("h03C", ActionClipKeys.CastInterrupt, _) => "sample-h03c-interrupt",
        ("hmtm", ActionClipKeys.Attack, "None") => "sample-hmtm-reload",
        ("hmtm", ActionClipKeys.Attack, "Attack") => "sample-hmtm-fire",
        ("h06Q", ActionClipKeys.AttackAir, _) => "sample-h06q-attack-air",
        ("h06Q", ActionClipKeys.AttackGround, _) => "sample-h06q-attack-ground",
        ("h01H", ActionClipKeys.Attack, "Attack") => "sample-h01h-fire",
        ("h01H", ActionClipKeys.Move, _) => "sample-h01h-move",
        _ => null,
    };

    private static bool ShowcaseReady(
        Dictionary<string, HashSet<string>> seenClips,
        HashSet<HitMaterialKind> materialShots,
        bool rotorPauseStable,
        bool rotorAdvanced) =>
        seenClips.TryGetValue("hfoo", out var f) && f.Contains(ActionClipKeys.Attack) &&
        seenClips.TryGetValue("hrif", out var r) && r.Contains(ActionClipKeys.AttackAir) && r.Contains(ActionClipKeys.AttackGround) &&
        seenClips.TryGetValue("h03C", out var p) && p.Contains(ActionClipKeys.Cast) &&
        seenClips.TryGetValue("hmtm", out var m) && m.Contains(ActionClipKeys.Attack) &&
        seenClips.TryGetValue("h06Q", out var bh) && bh.Contains(ActionClipKeys.AttackAir) && bh.Contains(ActionClipKeys.AttackGround) &&
        seenClips.TryGetValue("h01H", out var t) && t.Contains(ActionClipKeys.Attack) &&
        materialShots.Count >= 4 &&
        rotorPauseStable &&
        rotorAdvanced;

    private int FirstRotorFrameOfType(string unitId)
    {
        foreach (var u in _sim.Units)
        {
            if (u.IsAlive && u.Definition.Id == unitId &&
                _view.ActionTelemetryByInstance.TryGetValue(u.InstanceId, out var tel) && tel.HasRotorOverlay)
            {
                return tel.RotorFrame;
            }
        }

        return -1;
    }

    private void SetCloseUpCameraForWorldX(double worldX, float zoom)
    {
        var clampedWorld = Math.Clamp(worldX, 0.0, BattleGeometry.ArenaWidth);
        var clampedZoom = Math.Clamp(zoom, UiLayout.MinOverviewZoom, UiLayout.MaxCameraZoom);
        UiLayout.SetCameraState(clampedZoom, clampedWorld, immediate: true);
        UiLayout.TargetCameraCenterWorldX = clampedWorld;
        UiLayout.TargetCameraZoom = clampedZoom;
    }

    private async Task SaveShowcasePngAsync(string directory, string name, Vector2? focusScreenLogical = null)
    {
        _view.QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException($"Showcase viewport image '{name}' is empty.");
        }

        if (focusScreenLogical is not { } fl)
        {
            image.SavePng(Path.Combine(directory, name + ".png"));
            image.Dispose();
            return;
        }

        var sx = image.GetWidth() / (float)UiLayout.Width;
        var sy = image.GetHeight() / (float)UiLayout.Height;
        var cw = Math.Min((int)MathF.Round(820f * sx), image.GetWidth());
        var ch = Math.Min((int)MathF.Round(480f * sy), image.GetHeight());
        var cx = Math.Clamp((int)MathF.Round(fl.X * sx - cw * 0.5f), 0, image.GetWidth() - cw);
        var cy = Math.Clamp((int)MathF.Round(fl.Y * sy - ch * 0.55f), 0, image.GetHeight() - ch);
        var crop = image.GetRegion(new Rect2I(cx, cy, cw, ch));
        crop.Resize(cw * 2, ch * 2, Image.Interpolation.Nearest);
        crop.SavePng(Path.Combine(directory, name + ".png"));
        crop.Dispose();
        image.Dispose();
    }
}
