using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class UniformCameraAndFacingTests
{
    private const float RefZoom = 0.58f;
    private const double AnchorWorldY = 468.0;
    private const float AnchorScreenY = 468f;

    [Theory]
    [InlineData(0.30f)]
    [InlineData(0.45f)]
    [InlineData(0.58f)]
    [InlineData(0.72f)]
    [InlineData(0.85f)]
    public void UniformCamera_AppliesIdenticalFactorToXOffsetsYOffsetsAndSprites(float zoom)
    {
        const float viewW = 1920f;
        const double centerX = 2000.0;
        var k = UnitAnimationTiming.ComputeUniformWorldScaleY(zoom, RefZoom, uniformCameraEnabled: false);
        Assert.Equal(zoom / RefZoom, k, 5);

        foreach (var worldX in new[] { 0.0, 210.0, 1540.0, 3200.0, 4860.0, 6400.0 })
        {
            var refScreenX = (worldX - centerX) * RefZoom + viewW * 0.5;
            var actualScreenX = (worldX - centerX) * zoom + viewW * 0.5;
            var expectedUniformX = (refScreenX - viewW * 0.5) * k + viewW * 0.5;
            Assert.Equal(expectedUniformX, actualScreenX, 3);
        }

        foreach (var worldY in new[] { 100.0, 128.0, 414.0, 420.0, 548.0, 676.0, 852.0 })
        {
            var screenY = UnitAnimationTiming.MapWorldYToScreen(worldY, k, AnchorWorldY, AnchorScreenY);
            var expectedUniformY = (worldY - AnchorScreenY) * k + AnchorScreenY;
            Assert.Equal(expectedUniformY, screenY, 3);
            var roundTrip = UnitAnimationTiming.MapScreenYToWorld(screenY, k, AnchorWorldY, AnchorScreenY);
            Assert.Equal(worldY, roundTrip, 3);
        }
    }

    [Fact]
    public void UniformCamera_AtTacticalReferenceZoom_IsPixelIdenticalToLegacyWorldY()
    {
        var k = UnitAnimationTiming.ComputeUniformWorldScaleY(RefZoom, RefZoom, uniformCameraEnabled: false);
        Assert.Equal(1f, k, 6);
        foreach (var worldY in new[] { 100.0, 128.0, 271.0, 420.0, 548.0, 676.0, 764.0, 852.0 })
        {
            Assert.Equal(worldY, UnitAnimationTiming.MapWorldYToScreen(worldY, k, AnchorWorldY, AnchorScreenY), 4);
        }
    }

    [Fact]
    public void UniformCamera_AtOverview_KeepsZonesAndLaneClearOfHudAndProportional()
    {
        var k = UnitAnimationTiming.ComputeUniformWorldScaleY(0.30f, RefZoom, uniformCameraEnabled: false);
        float Sy(double y) => UnitAnimationTiming.MapWorldYToScreen(y, k, AnchorWorldY, AnchorScreenY);

        Assert.True(Sy(128.0) > 110f);
        Assert.True(Sy(852.0) < 812f);
        Assert.True(Sy(414.0) < Sy(420.0));
        Assert.Equal(256.0 * k, Sy(676.0) - Sy(420.0), 2);
        Assert.Equal((764.0 - 271.0) * k, Sy(764.0) - Sy(271.0), 2);
    }

    [Fact]
    public void PixelCamera_ForcesUnitScaleYIdentityRegardlessOfZoom()
    {
        Assert.Equal(1f, UnitAnimationTiming.ComputeUniformWorldScaleY(1f, RefZoom, uniformCameraEnabled: true), 6);
        var y = UnitAnimationTiming.MapWorldYToScreen(676.0, 1f, AnchorWorldY, AnchorScreenY);
        Assert.Equal(676.0, y, 5);
    }

    private sealed class FacingHarness
    {
        public bool FacingLeft;
        public bool HasFacing;
        public float EmaDx;
        public bool HasEma;
        public int OppositeTicks;
        public long LastFlipTick = -1000;
        public int FlipCount;
        public readonly List<bool> History = new();

        public bool Step(long tick, bool defaultLeft, bool isMoving, double dx, bool hasTarget = false, double targetX = 0, double unitX = 0, int cooldown = 20)
        {
            var ticksSinceFlip = tick - LastFlipTick;
            var next = UnitAnimationTiming.ResolveUnitFacingLeft(
                defaultLeft, HasFacing, FacingLeft, (int)Math.Clamp(ticksSinceFlip, 0, int.MaxValue),
                hasTarget, targetX, unitX, cooldown,
                isMoving, dx, EmaDx, HasEma, OppositeTicks,
                out var nextEma, out var nextOpp);
            EmaDx = nextEma;
            HasEma = true;
            OppositeTicks = nextOpp;
            if (!HasFacing)
            {
                LastFlipTick = tick;
            }
            else if (next != FacingLeft)
            {
                FlipCount++;
                LastFlipTick = tick;
            }

            FacingLeft = next;
            HasFacing = true;
            History.Add(next);
            return next;
        }
    }

    [Fact]
    public void MarchingForward_WithIntermittentKnockback_NeverTurnsAround()
    {
        var h = new FacingHarness();
        var rng = new Random(12345);
        for (long t = 0; t < 40; t++) h.Step(t, false, true, 10.0);
        Assert.False(h.FacingLeft);
        for (long t = 40; t < 340; t++)
        {
            var knock = t % 7 == 0 ? -5.5 : (t % 11 == 0 ? -3.0 : 10.0);
            h.Step(t, false, true, knock + rng.NextDouble() * 0.2);
            Assert.False(h.FacingLeft, $"unit must not turn back on knockback tick {t}");
        }
        Assert.Equal(0, h.FlipCount);
    }

    [Fact]
    public void DisengagedMarchAwayFromOldTarget_CommitsOnceWithinConfirmTicks_ThenNeverLooksBack()
    {
        var h = new FacingHarness { FacingLeft = true, HasFacing = true, LastFlipTick = -1000 };
        for (long t = 1; t <= 25; t++)
        {
            h.Step(t, false, true, 9.0, hasTarget: false);
        }
        Assert.False(h.FacingLeft);
        Assert.Equal(1, h.FlipCount);
        Assert.Equal(UnitAnimationTiming.FacingOppositeConfirmTicks - 1, h.History.Count(x => x));
    }

    [Fact]
    public void SustainedReverseMovement_CommitsAfterConfirmTicks_AndRespectsHoldWindow()
    {
        var h = new FacingHarness();
        for (long t = 0; t < 30; t++) h.Step(t, false, true, 10.0);
        Assert.False(h.FacingLeft);

        Assert.False(h.Step(30, false, true, -10.0));
        var flipTick = -1L;
        for (long t = 31; t <= 36; t++)
        {
            if (h.Step(t, false, true, -10.0) && flipTick < 0)
            {
                flipTick = t;
            }
        }
        Assert.True(flipTick >= 32, $"sustained reversal should commit promptly, got {flipTick}");
        Assert.True(h.FacingLeft);
        Assert.Equal(1, h.FlipCount);

        for (long t = flipTick + 1; t <= flipTick + UnitAnimationTiming.FacingMinHoldTicks - 2; t++)
        {
            h.Step(t, false, true, 10.0);
            Assert.True(h.FacingLeft, $"hold window must prevent immediate flip-back at {t}");
        }
    }

    [Fact]
    public void EngagedTarget_FacesTarget_WindupBeatsHold_AndCloseTargetKeepsFacing()
    {
        var h = new FacingHarness();
        Assert.True(h.Step(1, false, false, 0.0, hasTarget: true, targetX: 100, unitX: 200));
        Assert.True(h.Step(2, false, false, 0.0, hasTarget: true, targetX: 300, unitX: 200, cooldown: 20));
        Assert.False(h.Step(3, false, false, 0.0, hasTarget: true, targetX: 300, unitX: 200, cooldown: 3));
        Assert.False(h.Step(4, false, false, 0.0, hasTarget: true, targetX: 204, unitX: 200, cooldown: 20));
    }

    [Fact]
    public void AlternatingEquidistantTargets_DoNotCausePerTickSpin()
    {
        var h = new FacingHarness();
        for (long t = 1; t <= 40; t++)
        {
            var targetX = t % 2 == 0 ? 120.0 : 280.0;
            h.Step(t, false, false, 0.0, hasTarget: true, targetX: targetX, unitX: 200, cooldown: 20);
        }
        Assert.True(h.FlipCount <= 40 / UnitAnimationTiming.FacingTargetMinHoldTicks, $"too many flips: {h.FlipCount}");
    }

    [Fact]
    public void TurnFlipSquash_StaysGentleAndWithinGateBounds()
    {
        Assert.InRange(UnitAnimationTiming.TurnFlipInitialScale, 0.75f, 1.0f);
        Assert.True(UnitAnimationTiming.TurnFlipInitialScale >= 0.85f);
    }
}
