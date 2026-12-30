using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 78 regression suite covering spatial/crowd SFX mixing math and
/// airborne continuous wingbeat + elevated flight altitude.
/// </summary>
public sealed class Iteration78AudioAndAirTakeoffTests
{
    [Fact]
    public void SpatialSfxMix_CullsOffscreenRoutineHitsAndPansInViewport()
    {
        // Viewport centered at 3200 with zoom 0.58 => halfVisible ~ 1655 world units.
        var inView = UnitAnimationTiming.ComputeSpatialSfxMix(
            worldX: 3800,
            cameraCenterX: 3200,
            worldScaleX: 0.58f,
            viewportWidth: 1920f,
            minZoom: 0.30f,
            maxZoom: 0.85f,
            highImportance: false,
            out var gainIn,
            out var panRight);

        Assert.True(inView);
        Assert.InRange(gainIn, 0.70f, 1.0f);
        Assert.True(panRight > 0.1f && panRight <= 0.55f, $"expected positive pan, got {panRight}");

        // Far outside viewport (> halfVisible + 420) => routine combat culled.
        var farRoutine = UnitAnimationTiming.ComputeSpatialSfxMix(
            worldX: 5600,
            cameraCenterX: 3200,
            worldScaleX: 0.58f,
            viewportWidth: 1920f,
            minZoom: 0.30f,
            maxZoom: 0.85f,
            highImportance: false,
            out var gainFar,
            out _);

        Assert.False(farRoutine);
        Assert.Equal(0f, gainFar);

        // High-importance spell/explosion survives slightly further outside viewport.
        var edgeSpell = UnitAnimationTiming.ComputeSpatialSfxMix(
            worldX: 5400,
            cameraCenterX: 3200,
            worldScaleX: 0.58f,
            viewportWidth: 1920f,
            minZoom: 0.30f,
            maxZoom: 0.85f,
            highImportance: true,
            out var gainSpell,
            out _);

        Assert.True(edgeSpell);
        Assert.InRange(gainSpell, 0.12f, 0.65f);
    }

    [Fact]
    public void SpatialSfxMix_OverviewZoomSoftensRoutineHitsComparedToCloseZoom()
    {
        UnitAnimationTiming.ComputeSpatialSfxMix(
            3200, 3200, 0.30f, 1920f, 0.30f, 0.85f, false, out var overviewGain, out _);
        UnitAnimationTiming.ComputeSpatialSfxMix(
            3200, 3200, 0.80f, 1920f, 0.30f, 0.85f, false, out var closeGain, out _);

        // Iteration 82 M7 raised overview zoom floor to 0.78 (was 0.62), so overview vs close gap is ~0.20.
        Assert.True(overviewGain < closeGain - 0.12f,
            $"overviewGain={overviewGain} should be softer than closeGain={closeGain}");
        Assert.InRange(overviewGain, 0.70f, 0.85f);
    }

    [Fact]
    public void CrowdSfxScaling_AttenuatesGainAndWidensCooldownUnderLoad()
    {
        Assert.Equal(1f, UnitAnimationTiming.ComputeCrowdSfxGain(0), 4);
        Assert.Equal(1f, UnitAnimationTiming.ComputeCrowdSfxGain(2), 4);
        var crowdedGain = UnitAnimationTiming.ComputeCrowdSfxGain(6);
        // Iteration 82 M7 raised crowd floor from 0.42 to 0.60.
        Assert.InRange(crowdedGain, 0.60f, 0.68f);
        Assert.Equal(0.60f, UnitAnimationTiming.ComputeCrowdSfxGain(40), 4);

        Assert.Equal(200ul, UnitAnimationTiming.ComputeCrowdCooldownMs(200, 2));
        var crowdedCd = UnitAnimationTiming.ComputeCrowdCooldownMs(200, 7);
        Assert.True(crowdedCd > 260ul && crowdedCd <= 330ul, $"expected widened cooldown, got {crowdedCd}");
    }

    [Fact]
    public void FlyingWingFrameIndex_ContinuouslyFlapsEvenWhenStationary()
    {
        var seenFrames = new HashSet<int>();
        for (var i = 0; i < 16; i++)
        {
            var frame = UnitAnimationTiming.ComputeFlyingWingFrameIndex(i * 0.08, instanceId: 7, moveBlend: 0f, frameCount: 4);
            Assert.InRange(frame, 0, 3);
            seenFrames.Add(frame);
        }

        Assert.Equal(4, seenFrames.Count);
    }

    [Fact]
    public void FlyingAltitude_ClearlyClearsGroundLaneAndScalesBySize()
    {
        var smallFlyer = UnitAnimationTiming.ComputeFlyingAltitudePx(0.85f, 0.0, 1, 0f, 1f, out _, out _, out _);
        var dragon = UnitAnimationTiming.ComputeFlyingAltitudePx(1.55f, 0.0, 1, 0f, 1f, out _, out _, out _);
        Assert.True(smallFlyer >= 103f, $"smallFlyer alt={smallFlyer} should clear ground troops");
        Assert.True(dragon > smallFlyer + 20f, $"dragon alt={dragon} should fly noticeably higher than smallFlyer={smallFlyer}");
    }
}
