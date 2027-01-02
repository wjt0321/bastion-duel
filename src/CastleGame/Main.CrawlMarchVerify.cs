using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Engine-side check for crawling squad march: facing hysteresis + move/run latches
/// keep bear/wolf/lobster/lizard/mammoth units facing their march direction and keep
/// their locomotion clips latched across crowd micro-pauses and speed dips.
/// </summary>
public partial class Main
{
    private sealed class MarchStat
    {
        public string UnitId = "";
        public double StartX;
        public double EndX;
        public int ObsTicks;
        public int LeftFacingTicks;
        public int FacingFlips;
        public int MoveLatchOffs;
        public int RunClipToggles;
        public bool? LastFacing;
        public bool PrevMoveLatched;
        public bool PrevRunLatched;
    }

    private async Task RunCrawlMarchVerifyAsync(string directory)
    {
        var marchSim = new BattleSimulation(
            _gameData.WithSlice(_slice with { StartingGold = 9000, StartingLumber = 3600 }),
            FirstSeed + 7,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: "精靈",
            enemyRace: "人類");
        _sim = marchSim;
        _view.Simulation = marchSim;
        _view.Paused = false;
        _paused = false;
        _captureMode = true;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        if (_onboardingHud is not null)
        {
            _onboardingHud.Visible = false;
        }
        ResetMapInteraction();

        var spawnMethod = typeof(BattleSimulation).GetMethod(
            "SpawnSummonedUnitAt",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Require(spawnMethod is not null, "SpawnSummonedUnitAt not found for crawl march probe.");

        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var fFacing = typeof(BattleView).GetField("_unitFacingLeft", flags);
        var fMove = typeof(BattleView).GetField("_unitMoveLatched", flags);
        var fRun = typeof(BattleView).GetField("_unitRunClipLatched", flags);
        var mUpdate = typeof(BattleView).GetMethod("UpdateUnitAnimationState", flags);
        Require(fFacing is not null && fMove is not null && fRun is not null && mUpdate is not null,
            "BattleView locomotion fields/method missing for crawl march probe.");

        var ids = new[] { "n017", "n018", "n00W", "n016", "n004", "n02B" };
        var tracked = new Dictionary<long, MarchStat>();
        var idx = 0;
        foreach (var id in ids)
        {
            var def = _gameData.GetUnit(id);
            for (var copy = 0; copy < 2; copy++)
            {
                var x = 900.0 + (idx % 4) * 75.0;
                var y = 515.0 + (idx % 6) * 30.0;
                var obj = spawnMethod!.Invoke(marchSim, new object?[] { FactionId.Player, def, x, y, null, false, null });
                Require(obj is UnitState, $"spawn failed for {id}");
                var u = (UnitState)obj!;
                tracked[u.InstanceId] = new MarchStat { UnitId = id, StartX = u.X };
                idx++;
            }
        }

        // Step synchronously 1 tick at a time without awaiting so animation state advances per tick.
        for (var t = 0; t < 220; t++)
        {
            if (marchSim.Outcome != BattleOutcome.Ongoing)
            {
                break;
            }
            marchSim.Step();
            mUpdate!.Invoke(_view, new object?[] { marchSim });

            if (t < 20)
            {
                continue;
            }

            var facingMap = (Dictionary<long, bool>)fFacing!.GetValue(_view)!;
            var moveMap = (Dictionary<long, bool>)fMove!.GetValue(_view)!;
            var runMap = (Dictionary<long, bool>)fRun!.GetValue(_view)!;
            foreach (var pair in tracked)
            {
                var u = marchSim.Units.FirstOrDefault(x => x.InstanceId == pair.Key);
                if (u is null || !u.IsAlive)
                {
                    continue;
                }
                pair.Value.EndX = u.X;
                var engaged = u.CurrentAttackTargetX.HasValue;
                if (engaged)
                {
                    continue;
                }
                var st = pair.Value;
                st.ObsTicks++;
                var fl = facingMap.TryGetValue(pair.Key, out var fv) && fv;
                if (fl) st.LeftFacingTicks++;
                if (st.LastFacing.HasValue && st.LastFacing.Value != fl) st.FacingFlips++;
                st.LastFacing = fl;

                var ml = moveMap.TryGetValue(pair.Key, out var mv) && mv;
                if (st.PrevMoveLatched && !ml) st.MoveLatchOffs++;
                st.PrevMoveLatched = ml;

                var rl = runMap.TryGetValue(pair.Key, out var rv) && rv;
                if (ml && rl != st.PrevRunLatched) st.RunClipToggles++;
                st.PrevRunLatched = rl;
            }
        }

        var aliveTracked = tracked.Values.Where(s => s.ObsTicks > 0).ToList();
        var totalObs = aliveTracked.Sum(s => s.ObsTicks);
        var totalLeft = aliveTracked.Sum(s => s.LeftFacingTicks);
        var leftRatio = totalObs > 0 ? (double)totalLeft / totalObs : 1.0;
        var maxFlips = aliveTracked.Count > 0 ? aliveTracked.Max(s => s.FacingFlips) : 999;
        var totalMoveOffs = aliveTracked.Sum(s => s.MoveLatchOffs);
        var totalRunToggles = aliveTracked.Sum(s => s.RunClipToggles);
        var movedUnits = aliveTracked.Count(s => s.EndX - s.StartX > 250.0);

        var statsList = aliveTracked.Select(s => new Dictionary<string, object?>
        {
            ["unitId"] = s.UnitId,
            ["startX"] = s.StartX,
            ["endX"] = s.EndX,
            ["deltaX"] = s.EndX - s.StartX,
            ["obsTicks"] = s.ObsTicks,
            ["leftFacingTicks"] = s.LeftFacingTicks,
            ["facingFlips"] = s.FacingFlips,
            ["moveLatchOffs"] = s.MoveLatchOffs,
            ["runClipToggles"] = s.RunClipToggles,
        }).ToList();
        await File.WriteAllTextAsync(
            Path.Combine(directory, "crawl_march_report.json"),
            JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["tick"] = marchSim.Tick,
                ["trackedUnits"] = aliveTracked.Count,
                ["movedUnits"] = movedUnits,
                ["totalObsTicks"] = totalObs,
                ["leftFacingRatio"] = leftRatio,
                ["maxFacingFlipsPerUnit"] = maxFlips,
                ["totalMoveLatchOffs"] = totalMoveOffs,
                ["totalRunClipToggles"] = totalRunToggles,
                ["units"] = statsList,
            }, new JsonSerializerOptions { WriteIndented = true }));

        var groupCx = marchSim.Units.Where(u => u.IsAlive && tracked.ContainsKey(u.InstanceId)).Average(u => u.X);
        foreach (var (label, zoom) in new (string Label, float Zoom)[]
        {
            ("crawl-march-overview", UiLayout.MinOverviewZoom),
            ("crawl-march-mid", 0.42f),
            ("crawl-march-tactical", UiLayout.DefaultTacticalZoom),
            ("crawl-march-close", UiLayout.MaxCameraZoom),
        })
        {
            SetCloseUpCameraForWorldX(label == "crawl-march-overview" ? BattleGeometry.ArenaWidth * 0.5 : groupCx, zoom);
            Input.WarpMouse(new Vector2(4f, 4f));
            UpdateButtons();
            _view.QueueRedraw();
            await CaptureFrameAsync(directory, label);
        }

        Require(movedUnits >= 10, $"Expected at least 10 marching crawling units, got {movedUnits}.");
        Require(leftRatio < 0.03, $"Crawling march left-facing ratio too high: {leftRatio:F4} ({totalLeft}/{totalObs}).");
        Require(maxFlips <= 2, $"Crawling march facing flips per unit too high: max {maxFlips}.");
        Require(totalMoveOffs <= 8, $"Crawling move latch released mid-march too often: {totalMoveOffs}.");

        GD.Print($"[BastionDuel] CRAWL_MARCH_OK tracked={aliveTracked.Count} moved={movedUnits} leftRatio={leftRatio:F4} maxFlips={maxFlips} moveLatchOffs={totalMoveOffs} runToggles={totalRunToggles}");
    }
}
