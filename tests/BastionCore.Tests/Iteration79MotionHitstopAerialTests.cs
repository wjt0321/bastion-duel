using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 79 regression suite covering predictive anticipation windup,
/// per-unit micro-hitstop, snappy asymmetric attack/hit curves, and airborne
/// S-curve cruising + hover orbiting offsets.
/// </summary>
public sealed class Iteration79MotionHitstopAerialTests
{
    [Fact]
    public void AttackWindup_RampsSmoothlyThroughLastFourTicksAndCoilsBackward()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeAttackWindupProgress(8, 0.5f));
        Assert.Equal(0f, UnitAnimationTiming.ComputeAttackWindupProgress(0, 0.5f));

        var early = UnitAnimationTiming.ComputeAttackWindupProgress(4, 0.0f);
        var mid = UnitAnimationTiming.ComputeAttackWindupProgress(2, 0.5f);
        var peak = UnitAnimationTiming.ComputeAttackWindupProgress(1, 0.9f);
        Assert.True(early < mid && mid < peak && peak > 0.9f, $"expected ramp, got {early}, {mid}, {peak}");

        UnitAnimationTiming.ComputeAttackWindupMotion(
            peak,
            UnitAnimationTiming.AttackMotionStyle.Melee,
            UnitAnimationTiming.UnitMotionArchetype.HeavyBrute,
            out var fwd,
            out _,
            out var sx,
            out var sy,
            out var rot);

        Assert.True(fwd < -6f, $"expected negative anticipation pull-back, got {fwd}");
        Assert.True(rot < -0.10f, $"expected backward lean, got {rot}");
        Assert.True(sx > 1.04f && sy < 0.94f, $"expected coiled squash, got sx={sx}, sy={sy}");

        UnitAnimationTiming.ComputeAttackWindupMotion(
            peak,
            UnitAnimationTiming.AttackMotionStyle.Ranged,
            UnitAnimationTiming.UnitMotionArchetype.Flying,
            out var flyFwd,
            out var flyLift,
            out _,
            out _,
            out var flyRot);
        Assert.True(flyFwd < -3f && flyLift < -6f && flyRot < -0.08f, "flyer should rear up before diving");
    }

    [Fact]
    public void HitstopAndFluidActionFrames_FreezeOnImpactAndReserveFrameZeroForWindup()
    {
        var lightFreeze = UnitAnimationTiming.ComputeUnitHitstopFreezeTicks(0.02f, false);
        var heavyFreeze = UnitAnimationTiming.ComputeUnitHitstopFreezeTicks(0.10f, false);
        var critFreeze = UnitAnimationTiming.ComputeUnitHitstopFreezeTicks(0.08f, true);
        var bashFreeze = UnitAnimationTiming.ComputeHitstopFreezeTicks(HitReactionTier.Heavy, 0.08f, isBash: true);
        Assert.Equal(0f, lightFreeze);
        Assert.InRange(heavyFreeze, 1.1f, 1.4f);
        Assert.InRange(critFreeze, 1.1f, 1.4f);
        Assert.InRange(bashFreeze, 1.6f, 2.0f);

        // With 1.5 tick freeze, frame stays locked on strike frame 1 through the freeze,
        // then advances strictly 1 -> 2 -> 3 without cycling back to attack_0.
        var frames = new List<int>();
        for (var i = 0; i < 12; i++)
        {
            var kind = UnitAnimationTiming.SelectActionFrameFluid(
                continuousTick: 100f + i,
                hasCastFrames: false, hasCastEvent: false, lastCastTick: -100,
                hasAttackFrames: true, hasAttackEvent: true, lastAttackTick: 100,
                attackWindowTicks: 12,
                hitstopFreezeTicks: 1.5f,
                out var frame);
            Assert.Equal(UnitActionFrameKind.Attack, kind);
            frames.Add(frame);
        }

        Assert.Equal(1, frames[0]);
        Assert.Equal(1, frames[1]);
        Assert.DoesNotContain(0, frames);
        Assert.Contains(2, frames);
        Assert.Equal(3, frames[^1]);
    }

    [Fact]
    public void AttackMotionSnappy_ExplodesForwardQuicklyAndFlyersDiveSharply()
    {
        UnitAnimationTiming.ComputeAttackMotionSnappy(
            2.0f, 12, 0f,
            UnitAnimationTiming.AttackMotionStyle.Melee,
            UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
            out var strikeFwd, out _, out var strikeSx, out _, out _);
        UnitAnimationTiming.ComputeAttackMotionSnappy(
            10.5f, 12, 0f,
            UnitAnimationTiming.AttackMotionStyle.Melee,
            UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
            out var settleFwd, out _, out _, out _, out _);

        Assert.True(strikeFwd > 11f && strikeSx > 1.08f, $"expected punchy melee snap: fwd={strikeFwd}, sx={strikeSx}");
        Assert.True(settleFwd < 3f, $"expected cushioned settle: fwd={settleFwd}");

        UnitAnimationTiming.ComputeAttackMotionSnappy(
            2.0f, 12, 0f,
            UnitAnimationTiming.AttackMotionStyle.Ranged,
            UnitAnimationTiming.UnitMotionArchetype.Flying,
            out var flyFwd, out var flyDive, out _, out _, out var flyRot);
        Assert.True(flyFwd > 8f && flyDive > 18f && flyRot > 0.14f,
            $"expected distinct aerial dive swoop: fwd={flyFwd}, dive={flyDive}, rot={flyRot}");
    }

    [Fact]
    public void HitImpactSnappy_AddsFreezeTremorAndBackwardRecoilTilt()
    {
        UnitAnimationTiming.ComputeHitImpactSnappy(
            continuousTick: 50.4f,
            lastHitTick: 50,
            damageFraction: 0.12f,
            hitstopFreezeTicks: 1.4f,
            out var knock,
            out var jitter,
            out var flash,
            out _,
            out _,
            out var recoilRot);

        Assert.True(knock > 3f);
        Assert.True(MathF.Abs(jitter) > 0.5f, $"expected freeze tremor jitter, got {jitter}");
        Assert.True(flash >= 0.9f);
        Assert.True(recoilRot < -0.04f, $"expected backward recoil tilt, got {recoilRot}");
    }

    [Fact]
    public void AirborneFlightOffset_WeavesWhileCruisingOrbitsWhileHoveringAndZeroesWhenGrounded()
    {
        var cruiseYs = new List<float>();
        var hoverXs = new List<float>();
        for (var i = 0; i < 20; i++)
        {
            var t = i * 0.35;
            UnitAnimationTiming.ComputeAirborneFlightOffset(t, 11, moveBlend: 1f, groundedBlend: 0f, out _, out var cy, out _);
            UnitAnimationTiming.ComputeAirborneFlightOffset(t, 11, moveBlend: 0f, groundedBlend: 0f, out var hx, out _, out _);
            cruiseYs.Add(cy);
            hoverXs.Add(hx);
        }

        Assert.True(cruiseYs.Max() - cruiseYs.Min() > 35f, "cruising flyer should weave smoothly across vertical airspace");
        Assert.True(hoverXs.Max() - hoverXs.Min() > 22f, "hovering flyer should orbit instead of freezing at a single point");

        UnitAnimationTiming.ComputeAirborneFlightOffset(2.0, 11, moveBlend: 1f, groundedBlend: 1f, out var gx, out var gy, out var gb);
        Assert.Equal(0f, gx, 4);
        Assert.Equal(0f, gy, 4);
        Assert.Equal(0f, gb, 4);
    }
}
