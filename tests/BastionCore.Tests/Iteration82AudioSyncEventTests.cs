using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 82 M6 completion event streams: read-only, 45-tick retention, snapshot coords,
/// and strictly zero RNG / simulation side-effects.
/// </summary>
public sealed class Iteration82AudioSyncEventTests
{
    [Fact]
    public void TechCompletedEvent_RecordsRealTechLevelGainWithoutRngSideEffects_AndExpiresAfter45Ticks()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        var a = new BattleSimulation(data, seed: 77, enableAi: false, enableTechMode: true);
        var b = new BattleSimulation(data, seed: 77, enableAi: false, enableTechMode: true);

        // Advance step 0 (camp tent, GrantsTechLevel=0) then step 1 (Tech 1, GrantsTechLevel=1).
        for (var step = 0; step < 2; step++)
        {
            Assert.True(a.TryPlayerAdvanceTechnology(out var msgA), msgA);
            Assert.True(b.TryPlayerAdvanceTechnology(out var msgB), msgB);
            var chain = a.Data.Slice.ProductionRules!.Technology.Chain;
            var ticks = (int)Math.Ceiling(chain[step].BuildTimeSeconds * SimConstants.TicksPerSecond) + 2;
            SimHarness.StepTicks(a, ticks);
            SimHarness.StepTicks(b, ticks);
        }

        // Event stream must not alter RNG or core outcomes.
        Assert.Equal(b.RngState, a.RngState);
        Assert.Equal(b.Player.TechLevel, a.Player.TechLevel);
        Assert.Equal(1, a.Player.TechLevel);

        var ev = Assert.Single(a.RecentTechCompletedEvents);
        Assert.Equal(FactionId.Player, ev.Owner);
        Assert.Equal(1, ev.TechLevel);
        Assert.True(ev.EventId > 0);
        Assert.InRange(a.Tick - ev.Tick, 0, HitFxCatalog.MaxEventAgeTicks);

        // Retention window expires after >45 ticks with no new completions.
        SimHarness.StepTicks(a, HitFxCatalog.MaxEventAgeTicks + 2);
        SimHarness.StepTicks(b, HitFxCatalog.MaxEventAgeTicks + 2);
        Assert.Empty(a.RecentTechCompletedEvents);
        Assert.Equal(b.RngState, a.RngState);
    }

    [Fact]
    public void BuildingCompletedEvent_RecordsPlayerNewBuildWithSnapshotCoords_AndExpires()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var zone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);
        var x = zone.X + zone.Width * 0.5;
        var y = zone.Y + zone.Height * 0.5;
        Assert.True(sim.TryPlayerPlace("h000", x, y, out var msg), msg);
        Assert.Empty(sim.RecentBuildingCompletedEvents);

        // Run until completed event appears (build time well under 120s cap).
        var seen = default(BuildingCompletedEvent);
        var found = false;
        for (var i = 0; i < 25 * 120 && !found; i++)
        {
            sim.Step();
            foreach (var e in sim.RecentBuildingCompletedEvents)
            {
                if (e.Owner == FactionId.Player && e.BuildingId == "h000")
                {
                    seen = e;
                    found = true;
                }
            }
        }

        Assert.True(found, "building completion event must be emitted when construction finishes");
        Assert.True(seen.IsNewConstruction);
        Assert.False(seen.IsUpgrade);
        Assert.Equal(x, seen.CenterX, 3);
        Assert.Equal(y, seen.CenterY, 3);

        SimHarness.StepTicks(sim, HitFxCatalog.MaxEventAgeTicks + 2);
        Assert.DoesNotContain(sim.RecentBuildingCompletedEvents, e => e.EventId == seen.EventId);
    }
}
