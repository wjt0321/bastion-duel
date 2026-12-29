using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit.Abstractions;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 77 regression suite: 6400 epic arena symmetry, RTS camera
/// zoom/clamping math, minimap click mapping, and proportional AI strike zones.
/// </summary>
public sealed class Iteration77CameraMinimapArenaTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
    private readonly ITestOutputHelper _output;

    public Iteration77CameraMinimapArenaTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void AllTenRaces_HaveSymmetric6400PlacementAndMidline()
    {
        Assert.Equal(6400, BattleGeometry.ArenaWidth);
        foreach (var race in new[] { "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落" })
        {
            var slice = Production.GetRaceSlice(race);
            Assert.Equal(3200, slice.LaneEconomy.ClaimCenterX);
            Assert.Equal(1000, slice.LaneEconomy.ClaimHalfWidth);
            Assert.Equal(360, slice.BuildingPlacement.PlayerTop.X);
            Assert.Equal(4860, slice.BuildingPlacement.EnemyTop.X);
            Assert.Equal(4860, slice.BuildingPlacement.EnemyBottom.X);
            // Symmetric margins: 360 from left edge == 6400 - (4860 + 1180) from right edge.
            Assert.Equal(
                slice.BuildingPlacement.PlayerTop.X,
                BattleGeometry.ArenaWidth - (slice.BuildingPlacement.EnemyTop.X + slice.BuildingPlacement.EnemyTop.Width),
                6);
        }
    }

    [Fact]
    public void CameraMath_ClampsToArenaAndPreservesWorldUnderCursorOnZoom()
    {
        const float vw = 1920f;
        const double aw = 6400.0;

        var overviewZoom = UnitAnimationTiming.ComputeOverviewZoom(vw, aw);
        Assert.Equal(0.30f, overviewZoom, 4);

        // At overview zoom, center always locks to arena midpoint.
        Assert.Equal(3200.0, UnitAnimationTiming.ClampCameraCenterX(0.0, overviewZoom, vw, aw), 4);
        Assert.Equal(3200.0, UnitAnimationTiming.ClampCameraCenterX(9999.0, overviewZoom, vw, aw), 4);

        // At tactical zoom 0.60 (visible width = 3200), center clamps to [1600, 4800].
        Assert.Equal(1600.0, UnitAnimationTiming.ClampCameraCenterX(100.0, 0.60f, vw, aw), 2);
        Assert.Equal(4800.0, UnitAnimationTiming.ClampCameraCenterX(6300.0, 0.60f, vw, aw), 2);

        // Zooming around screen center keeps center fixed; zooming around right edge pans right.
        UnitAnimationTiming.ComputeZoomAroundScreenX(3200.0, 0.40f, 0.60f, 960f, vw, aw, out var zMid, out var cMid);
        Assert.Equal(0.60f, zMid, 4);
        Assert.Equal(3200.0, cMid, 4);

        UnitAnimationTiming.ComputeZoomAroundScreenX(3200.0, 0.40f, 0.60f, 1600f, vw, aw, out var zRight, out var cRight);
        Assert.Equal(0.60f, zRight, 4);
        Assert.True(cRight > 3200.0, $"Expected zoom around right cursor to pan right, got {cRight}");
    }

    [Fact]
    public void MinimapMapping_ClampsToArenaBounds()
    {
        Assert.Equal(0.0, UnitAnimationTiming.WorldXFromMinimapFraction(-0.2f, 6400.0), 4);
        Assert.Equal(3200.0, UnitAnimationTiming.WorldXFromMinimapFraction(0.5f, 6400.0), 4);
        Assert.Equal(6400.0, UnitAnimationTiming.WorldXFromMinimapFraction(1.4f, 6400.0), 4);
    }

    [Fact]
    public void EpicArena6400_FiveCrossRaceMatchups_MarchClashAndFinishCleanly()
    {
        var pairs = new[]
        {
            ("人類", "獸人"),
            ("精靈", "不死"),
            ("北方", "機械"),
            ("夜精靈", "混亂"),
            ("納迦", "墮落"),
        };

        foreach (var (playerRace, enemyRace) in pairs)
        {
            var sim = new BattleSimulation(
                Production,
                seed: 77,
                enableAi: true,
                enableTechMode: true,
                playerRace: playerRace,
                enemyRace: enemyRace);

            var playerSlice = sim.Data.GetRaceSlice(playerRace);
            var opener = playerSlice.Buildings
                .Select(id => sim.Data.GetBuilding(id))
                .First(b => b.PreviousBuildingId is null && b.RequiredTechLevel == 0 && b.SpawnUnitId is not null)
                .Id;

            double? firstClashSec = null;
            double? firstCastleHitSec = null;
            for (var tick = 0; tick < 25 * 720 && sim.Outcome == BattleOutcome.Ongoing; tick++)
            {
                if (tick % 50 == 0)
                {
                    sim.TryPlayerAction(opener, out _);
                    sim.TryPlayerAdvanceTechnology(out _);
                }

                sim.Step();
                if (firstClashSec is null && sim.StepDamageEvents.Any(e => !e.TargetIsCastle && e.Amount > 0))
                {
                    firstClashSec = sim.ElapsedSeconds;
                }

                if (firstCastleHitSec is null &&
                    (sim.Player.CastleHp < sim.Player.CastleMaxHp || sim.Enemy.CastleHp < sim.Enemy.CastleMaxHp))
                {
                    firstCastleHitSec = sim.ElapsedSeconds;
                }
            }

            _output.WriteLine(
                $"[6400-Check] {playerRace} vs {enemyRace}: clash={firstClashSec:0.0}s, siege={firstCastleHitSec:0.0}s, end={sim.ElapsedSeconds:0.0}s, outcome={sim.Outcome}");
            Assert.NotNull(firstClashSec);
            Assert.InRange(firstClashSec!.Value, 8.0, 45.0);
            Assert.NotNull(firstCastleHitSec);
            Assert.True(firstCastleHitSec!.Value > firstClashSec!.Value, "Castle siege must happen after midfield clash.");
            Assert.NotEqual(BattleOutcome.Ongoing, sim.Outcome);
        }
    }
}
