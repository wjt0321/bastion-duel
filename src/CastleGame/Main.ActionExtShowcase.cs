using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only 83.4 extended-unit action showcase (--action-ext-showcase=&lt;dir&gt;).
/// Spawns the 16 newly extended units in real StartMatch battles via Core's SpawnSummonedUnitAt,
/// records live ActionTelemetryByInstance poses and captures 3x NEAREST close-ups on contact frames.
/// </summary>
public partial class Main
{
    private string? _actionExtShowcaseDirectory;

    private static readonly string[] ExtShowcaseUnitIds =
    [
        "n022", "n006", "e001", "e00B",
        "o002", "o003", "h01U", "n00E",
        "n003", "n002", "n009", "n029",
        "n01G", "n01I", "n017", "n012",
    ];

    private async Task RunActionExtShowcaseAsync()
    {
        var directory = _actionExtShowcaseDirectory!;
        try
        {
            Directory.CreateDirectory(directory);
            await SetWindowSizeAsync(1920, 1080);
            _menuPanel.SetTechModeEnabled(true);
            _menuPanel.SelectRaces("人類", "機械");
            _nextSeed = 8349;
            StartMatch();
            _paused = false;
            _captureMode = true;
            _view.Paused = false;
            _view.RenderAlpha = 1f;
            _view.ActionTelemetryEnabled = true;
            Input.WarpMouse(new Vector2(4f, 4f));

            var spawnMethod = typeof(BattleSimulation).GetMethod(
                "SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(spawnMethod is not null, "SpawnSummonedUnitAt not found");
            var bridgeX = _sim.LaneClaimCenter;

            // Four lanes in Y, four columns in X (spaced so each unit fights its own hfoo target).
            var slotOffsets = new (double Dx, double Y)[]
            {
                (-120, 468), (20, 536), (160, 604), (300, 668),
            };

            var clipsSeen = ExtShowcaseUnitIds.ToDictionary(u => u, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
            var poseFramesSeen = ExtShowcaseUnitIds.ToDictionary(u => u, _ => 0, StringComparer.Ordinal);
            var contactCaptured = new HashSet<string>(StringComparer.Ordinal);
            var moveSeen = new HashSet<string>(StringComparer.Ordinal);
            var unitIdsByInstance = new Dictionary<long, string>();

            for (var tick = 0; tick < 1600; tick++)
            {
                // Maintain squads (refill dead units every 40 ticks so fights keep producing real events).
                if (tick % 40 == 0)
                {
                    for (var group = 0; group < 4; group++)
                    {
                        for (var slot = 0; slot < 4; slot++)
                        {
                            var uid = ExtShowcaseUnitIds[group * 4 + slot];
                            var aliveP = 0;
                            foreach (var u in _sim.Units)
                            {
                                if (u.IsAlive && u.Owner == FactionId.Player && u.Definition.Id == uid)
                                {
                                    aliveP++;
                                }
                            }

                            var (dx, y) = slotOffsets[slot];
                            var baseWorldX = bridgeX + dx;
                            if (aliveP == 0)
                            {
                                var spawned = spawnMethod!.Invoke(_sim, new object?[] { FactionId.Player, _gameData.GetUnit(uid), baseWorldX, y, null, false, null });
                            }

                            // Keep at least one enemy melee opponent nearby for each extension unit.
                            var aliveE = 0;
                            foreach (var e in _sim.Units)
                            {
                                if (e.IsAlive && e.Owner == FactionId.Enemy && e.Definition.Id == "hfoo" && Math.Abs(e.Y - y) < 42.0 && Math.Abs(e.X - baseWorldX) < 260.0)
                                {
                                    aliveE++;
                                }
                            }

                            if (aliveE == 0)
                            {
                                // Spawn hfoo slightly ahead so ranged units walk a short approach first, then shoot.
                                spawnMethod!.Invoke(_sim, new object?[] { FactionId.Enemy, _gameData.GetUnit("hfoo"), baseWorldX + 190.0, y + 6.0, null, false, null });
                            }
                        }
                    }
                }

                StepSim(1);
                if (tick % 6 == 0)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    foreach (var kv in _view.ActionTelemetryByInstance.ToArray())
                    {
                        var instId = kv.Key;
                        // Find unit by InstanceId to map to DefinitionId.
                        foreach (var u in _sim.Units)
                        {
                            if (!u.IsAlive || u.InstanceId != instId || u.Owner != FactionId.Player || !clipsSeen.ContainsKey(u.Definition.Id))
                            {
                                continue;
                            }

                            var uid = u.Definition.Id;
                            var tele = kv.Value;
                            if (tele.ClipKey is not null)
                            {
                                clipsSeen[uid].Add(tele.ClipKey);
                            }

                            if (tele.UsedActionTexture)
                            {
                                poseFramesSeen[uid]++;
                            }

                            if (tele.ClipKey == ActionClipKeys.Move)
                            {
                                moveSeen.Add(uid);
                            }

                            var spec = UnitActionSetLogicSpecOf(uid);
                            if (spec is not null &&
                                tele.UsedActionTexture &&
                                tele.ClipKey == ActionClipKeys.Attack &&
                                spec.TryGetClip(ActionClipKeys.Attack, out var atkClip) &&
                                tele.FrameIndex == atkClip.ContactIndex &&
                                !contactCaptured.Contains(uid))
                            {
                                contactCaptured.Add(uid);
                                SetCloseUpCameraForWorldX(u.X, UiLayout.MaxCameraZoom);
                                _view.SetPresentationClockFrozen(true);
                                Input.WarpMouse(new Vector2(4f, 4f));
                                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                                await SaveExtUnitCloseUpAsync(Path.Combine(directory, $"ext-{uid}-contact.png"), u.X, u.Y);
                                _view.SetPresentationClockFrozen(false);
                            }
                            break;
                        }
                    }
                }

                if (contactCaptured.Count >= ExtShowcaseUnitIds.Length)
                {
                    // Run a few extra ticks to gather move/hit telemetry before finishing.
                    if (tick > 400)
                    {
                        break;
                    }
                }
            }

            // Also capture one overview of the extended-unit brawl.
            SetCloseUpCameraForWorldX(bridgeX + 60.0, UiLayout.MaxCameraZoom);
            _view.SetPresentationClockFrozen(true);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await SaveExtUnitCloseUpAsync(Path.Combine(directory, "ext-brawl-overview.png"), bridgeX + 60.0, 560.0);
            _view.SetPresentationClockFrozen(false);

            var summary = new Dictionary<string, object>(StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var uid in ExtShowcaseUnitIds)
            {
                summary[uid] = new
                {
                    clips = clipsSeen[uid].OrderBy(x => x).ToArray(),
                    actionTextureFrames = poseFramesSeen[uid],
                    sawMove = moveSeen.Contains(uid),
                    contactCloseUp = contactCaptured.Contains(uid),
                };
                if (poseFramesSeen[uid] == 0 || !clipsSeen[uid].Contains(ActionClipKeys.Attack) || !contactCaptured.Contains(uid))
                {
                    missing.Add(uid);
                }
            }

            File.WriteAllText(
                Path.Combine(directory, "action_ext_showcase_report.json"),
                JsonSerializer.Serialize(new { ok = missing.Count == 0, missing, summary }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
                System.Text.Encoding.UTF8);

            Require(missing.Count == 0, $"Extended units missing action render/contact capture: {string.Join(",", missing)}");
            GD.Print($"[BastionDuel] ACTION_EXT_SHOWCASE_OK captured={contactCaptured.Count}/{ExtShowcaseUnitIds.Length} dir={directory}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ACTION_EXT_SHOWCASE_FAIL: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private static UnitActionSetSpec? UnitActionSetLogicSpecOf(string uid) =>
        PixelArtLibrary.GetUnitActionSetSpec(uid);

    private async Task SaveExtUnitCloseUpAsync(string path, double worldX, double worldY)
    {
        _view.QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException("Viewport image empty for extended close-up.");
        }

        var logicalCenter = UiLayout.WorldPoint(worldX, worldY);
        var sx = image.GetWidth() / (float)UiLayout.Width;
        var sy = image.GetHeight() / (float)UiLayout.Height;
        var cw = Math.Min((int)MathF.Round(420f * sx), image.GetWidth());
        var ch = Math.Min((int)MathF.Round(300f * sy), image.GetHeight());
        var cx = Math.Clamp((int)MathF.Round(logicalCenter.X * sx - cw * 0.5f), 0, image.GetWidth() - cw);
        var cy = Math.Clamp((int)MathF.Round(logicalCenter.Y * sy - ch * 0.5f), 0, image.GetHeight() - ch);
        var crop = image.GetRegion(new Rect2I(cx, cy, cw, ch));
        crop.Resize(cw * 2, ch * 2, Image.Interpolation.Nearest);
        crop.SavePng(path);
        crop.Dispose();
        image.Dispose();
    }
}
