using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Engine-side verification for batch 88 fixes (--fix87-verify=&lt;dir&gt;):
/// 1) Uniform (isotropic) camera: screen displacement of fixed world anchors scales by the same
///    factor in X and Y across overview/mid/tactical/close zooms, ScreenToWorld round-trips, and
///    building labels stay non-overlapping and inside HUD bounds.
/// 2) Real elf sheep polymorph (h00Z): sheeped units on the field render the API-generated sheep
///    icon (no glyph) with sheep FX at overview / tactical / close-up zooms.
/// Capture-mode isolated: never writes player profile or settings.
/// </summary>
public partial class Main
{
    private string? _fix87VerifyDirectory;

    private async Task RunFix87VerifyAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            Require(!UiLayout.UniformCameraEnabled, "fix87 verify expects uniform camera mode (no --pixel-camera).");
            if (_captureWindowSize is { } winSize)
            {
                await SetWindowSizeAsync(winSize.X, winSize.Y);
            }

            _menuPanel.SetTechModeEnabled(true);
            _menuPanel.SelectRaces("精靈", "人類");
            _nextSeed = FirstSeed;
            StartMatch();
            var fixSlice = _slice with { StartingGold = 9000, StartingLumber = 3600 };
            _sim = new BattleSimulation(
                _gameData.WithSlice(fixSlice),
                FirstSeed,
                enableAi: false,
                enableTechMode: false,
                enableNuclearMode: false,
                playerRace: _playerRace,
                enemyRace: "人類");
            _view.Simulation = _sim;
            _view.Paused = false;
            _paused = false;
            _captureMode = true;
            _accumulator = 0;
            _resultShown = false;
            _pausePanel.Visible = false;
            _resultPanel.Visible = false;
            _itemShopOpen = false;
            _itemShopPanel.Visible = false;
            _adviceCacheValid = false;
            ResetMapInteraction();

            void PlacePlayer(string buildingId, PlacementPlot plot, int row, int column)
            {
                var point = NagaPlotPoint(plot, row, column);
                Require(_sim.TryPlayerPlace(buildingId, point.X, point.Y, out var msg), $"place {buildingId}: {msg}");
            }

            // Non-legendary, non-lethal polymorph towers: 0 legendary food cost, no lethal volley.
            PlacePlayer("h00Z", PlacementPlot.Upper, 1, 0);
            PlacePlayer("h00Z", PlacementPlot.Upper, 1, 1);
            PlacePlayer("h00Z", PlacementPlot.Upper, 1, 2);
            PlacePlayer("h00Z", PlacementPlot.Lower, 0, 0);
            PlacePlayer("h00Z", PlacementPlot.Lower, 0, 1);

            Require(_sim.TryIssueAction(FactionId.Enemy, "h000", out var em1), $"enemy h000: {em1}");
            Require(_sim.TryIssueAction(FactionId.Enemy, "h015", out var em2), $"enemy h015: {em2}");
            _sim.TryIssueAction(FactionId.Enemy, "h000", out _);
            _sim.TryIssueAction(FactionId.Enemy, "h000", out _);
            UpdateButtons();

            var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
            var lastSheepFxTick = -9999;
            List<BattleUnitSnapshot> SheepSnapshots() => _sim.Units
                .Where(u => u.IsAlive && sim_IsSheeped(u))
                .Select(u => new BattleUnitSnapshot(u.InstanceId, u.X, u.Y, u.Definition.Id))
                .ToList();

            bool sim_IsSheeped(UnitState u) => _sim.IsSheeped(u);

            var spawnMethod = typeof(BattleSimulation).GetMethod("SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic);
            var footmanDef = _gameData.GetUnit("hfoo");
            for (var k = 0; k < 8; k++)
            {
                spawnMethod?.Invoke(_sim, new object?[] { FactionId.Enemy, footmanDef, 1900.0 + (k % 4) * 70.0, 500.0 + (k / 4) * 85.0, null, false, null });
            }

            for (var tick = 0; tick < 25 * 160; tick++)
            {
                _sim.Step();
                if (tick % 100 == 0 && _sim.Units.Count(u => u.IsAlive && u.Owner == FactionId.Enemy) < 8)
                {
                    for (var k = 0; k < 4; k++)
                    {
                        spawnMethod?.Invoke(_sim, new object?[] { FactionId.Enemy, footmanDef, 2000.0 + k * 60.0, 515.0 + (k % 2) * 70.0, null, false, null });
                    }
                }
                foreach (var fx in _sim.RecentAbilityFx)
                {
                    if (fx.EventId > seenFxId)
                    {
                        seenFxId = fx.EventId;
                        if (fx.Kind == AbilityFxKind.Sheep)
                        {
                            lastSheepFxTick = tick;
                        }
                    }
                }

                var sheepNow = SheepSnapshots();
                if (sheepNow.Count >= 5 && tick - lastSheepFxTick <= 3)
                {
                    break;
                }
            }

            var sheeped = SheepSnapshots();
            Require(sheeped.Count >= 3, $"Expected at least 3 sheeped units after stepping, got {sheeped.Count} (tick={_sim.Tick}).");
            var sheepIcon = PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("skill_sheep"), 64);
            Require(sheepIcon is not null, "skill_sheep icon thumbnail is null.");

            if (_onboardingHud is not null)
            {
                _onboardingHud.Visible = false;
            }
            Input.WarpMouse(new Vector2(4f, 4f));

            var anchorWorld = new[]
            {
                new Vector2(520f, 179f),
                new Vector2(1312.7f, 363f),
                new Vector2(3200f, 420f),
                new Vector2(4400f, 676f),
                new Vector2(5100f, 810f),
            };

            var cameraZooms = new (string Label, float Zoom, double Center)[]
            {
                ("camera-overview-030", UiLayout.MinOverviewZoom, BattleGeometry.ArenaWidth * 0.5),
                ("camera-mid-042", 0.42f, 1500.0),
                ("camera-tactical-058", UiLayout.DefaultTacticalZoom, 1500.0),
                ("camera-close-085", UiLayout.MaxCameraZoom, sheeped.Average(s => s.X)),
            };

            var cameraReport = new List<Dictionary<string, object?>>();
            var baselineScreen = new Vector2[anchorWorld.Length];
            var savedBaseline = false;
            foreach (var (label, zoom, center) in cameraZooms)
            {
                SetCloseUpCameraForWorldX(center, zoom);
                Input.WarpMouse(new Vector2(4f, 4f));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var kExpected = zoom / UiLayout.DefaultTacticalZoom;
                Require(MathF.Abs(UiLayout.WorldScaleY - kExpected) < 1e-4f, $"{label} WorldScaleY={UiLayout.WorldScaleY} expected {kExpected}");
                Require(MathF.Abs(UiLayout.WorldScaleX - zoom) < 1e-4f, $"{label} WorldScaleX={UiLayout.WorldScaleX} expected {zoom}");

                var pts = anchorWorld.Select(w => UiLayout.WorldToScreen(w)).ToArray();
                var roundTripMax = 0.0;
                for (var i = 0; i < anchorWorld.Length; i++)
                {
                    var back = UiLayout.ScreenToWorld(pts[i]);
                    var err = (back - anchorWorld[i]).Length();
                    roundTripMax = Math.Max(roundTripMax, err);
                }
                Require(roundTripMax < 0.05, $"{label} ScreenToWorld round-trip error {roundTripMax}");

                double maxSimErr = 0.0;
                if (!savedBaseline)
                {
                    for (var i = 0; i < pts.Length; i++) baselineScreen[i] = pts[i];
                    savedBaseline = true;
                }
                else
                {
                    var refZoom = UiLayout.MinOverviewZoom;
                    var expectedRatio = zoom / refZoom;
                    for (var i = 1; i < pts.Length; i++)
                    {
                        var baseDx = baselineScreen[i].X - baselineScreen[0].X;
                        var baseDy = baselineScreen[i].Y - baselineScreen[0].Y;
                        var curDx = pts[i].X - pts[0].X;
                        var curDy = pts[i].Y - pts[0].Y;
                        maxSimErr = Math.Max(maxSimErr, Math.Abs(curDx / Math.Max(1e-6, baseDx * expectedRatio) - 1.0));
                        maxSimErr = Math.Max(maxSimErr, Math.Abs(curDy / Math.Max(1e-6, baseDy * expectedRatio) - 1.0));
                    }
                }
                Require(maxSimErr < 1e-3, $"{label} anisotropic screen displacement error {maxSimErr}");

                UpdateButtons();
                _view.QueueRedraw();
                var labelError = _view.VerifyBuildingLabelsForProbe(_sim);
                await CaptureFrameAsync(directory, label);
                cameraReport.Add(new Dictionary<string, object?>
                {
                    ["label"] = label,
                    ["zoom"] = zoom,
                    ["worldScaleX"] = UiLayout.WorldScaleX,
                    ["worldScaleY"] = UiLayout.WorldScaleY,
                    ["worldY420"] = UiLayout.WorldY(420.0),
                    ["worldY676"] = UiLayout.WorldY(676.0),
                    ["roundTripMaxErr"] = roundTripMax,
                    ["anisotropyRelErr"] = maxSimErr,
                    ["buildingLabelError"] = labelError ?? "none",
                });
            }

            var sheepCx = sheeped.Average(s => s.X);
            foreach (var (label, zoom) in new (string Label, float Zoom)[]
            {
                ("sheep-overview-030", UiLayout.MinOverviewZoom),
                ("sheep-tactical-058", UiLayout.DefaultTacticalZoom),
                ("sheep-close-085", UiLayout.MaxCameraZoom),
            })
            {
                SetCloseUpCameraForWorldX(sheepCx, zoom);
                Input.WarpMouse(new Vector2(4f, 4f));
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, label);
            }

            var report = new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["uniformCameraEnabled"] = UiLayout.UniformCameraEnabled,
                ["tick"] = _sim.Tick,
                ["sheepCount"] = sheeped.Count,
                ["sheepUnits"] = sheeped.Select(s => new Dictionary<string, object> { ["id"] = s.UnitId, ["x"] = s.X, ["y"] = s.Y }).ToList(),
                ["sheepScreenPositionsOverview"] = sheeped.Select(s =>
                {
                    SetCloseUpCameraForWorldX(sheepCx, UiLayout.MinOverviewZoom);
                    var p = UiLayout.WorldToScreen(new Vector2((float)s.X, (float)s.Y));
                    return new[] { p.X, p.Y };
                }).ToList(),
                ["cameraChecks"] = cameraReport,
            };
            SetCloseUpCameraForWorldX(sheepCx, UiLayout.MinOverviewZoom);
            var opt = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            await File.WriteAllTextAsync(Path.Combine(directory, "fix87_verify_report.json"), JsonSerializer.Serialize(report, opt));
            await RunCrawlMarchVerifyAsync(directory);
            var labelIssues = cameraReport.Count(c => !Equals(c["buildingLabelError"], "none"));
            Require(labelIssues == 0, "buildingLabelError present in camera checks (see fix87_verify_report.json).");
            GD.Print($"[BastionDuel] FIX87_VERIFY_OK sheep={sheeped.Count} tick={_sim.Tick} labelIssues={labelIssues} dir={directory}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] FIX87_VERIFY_FAIL: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private sealed record BattleUnitSnapshot(long InstanceId, double X, double Y, string UnitId);
}
