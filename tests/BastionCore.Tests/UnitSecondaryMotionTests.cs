using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>Secondary-motion curves (walk bob/lean, attack travel, knockback, death slide).</summary>
public sealed class UnitSecondaryMotionTests
{
    [Fact]
    public void WalkBobPhase_ZeroOrInvalidInputStaysOnGround()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobPhase(0f, 32f), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobPhase(-5f, 32f), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobPhase(10f, 0f), 4);
    }

    [Fact]
    public void WalkBobPhase_PeaksMidPassingFrameAndBottomsOutMidContactFrame()
    {
        const float stride = 32f;
        // Walk frame k = (floor(p) + 1) % 4 with p = distance / stride:
        // frames 1/3 are passing poses, frames 2/0 are contact poses.
        Assert.Equal(1f, UnitAnimationTiming.ComputeWalkBobPhase(0.5f * stride, stride), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobPhase(1.5f * stride, stride), 4);
        Assert.Equal(1f, UnitAnimationTiming.ComputeWalkBobPhase(2.5f * stride, stride), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobPhase(3.5f * stride, stride), 4);
    }

    [Fact]
    public void WalkBobPhase_RepeatsEveryTwoStridesAndIsMidHeightAtFrameSwitches()
    {
        const float stride = 40f;
        // Whole strides are frame switches (distance 0 itself is the resting guard).
        for (var i = 1; i < 8; i++)
        {
            var a = UnitAnimationTiming.ComputeWalkBobPhase(i * stride, stride);
            var b = UnitAnimationTiming.ComputeWalkBobPhase((i + 2) * stride, stride);
            Assert.Equal(a, b, 4);
            Assert.Equal(0.5f, a, 3);
        }
    }

    [Fact]
    public void WalkBobY_ScalesWithMoveBlendAndNeverGoesBelowGround()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobY(16f, 32f, 0f), 4);
        Assert.Equal(-UnitAnimationTiming.WalkBobAmplitudePx, UnitAnimationTiming.ComputeWalkBobY(16f, 32f, 1f), 4);
        Assert.Equal(-UnitAnimationTiming.WalkBobAmplitudePx, UnitAnimationTiming.ComputeWalkBobY(16f, 32f, 5f), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkBobY(48f, 32f, 1f), 4);
        Assert.True(UnitAnimationTiming.ComputeWalkBobY(20f, 32f, 1f) <= 0f);
    }

    [Fact]
    public void WalkLeanShear_ClampsBlendToZeroOne()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkLeanShear(0f), 5);
        Assert.Equal(UnitAnimationTiming.WalkLeanShear, UnitAnimationTiming.ComputeWalkLeanShear(1f), 5);
        Assert.Equal(UnitAnimationTiming.WalkLeanShear, UnitAnimationTiming.ComputeWalkLeanShear(3f), 5);
        Assert.Equal(0f, UnitAnimationTiming.ComputeWalkLeanShear(-1f), 5);
    }

    [Theory]
    [InlineData(0L, 2.8f, 1.024f)]
    [InlineData(23L, 8f, 1.06f)]
    [InlineData(46L, 8f, 1.036f)]
    [InlineData(77L, 3.6f, 1f)]
    [InlineData(100L, 0f, 1f)]
    [InlineData(150L, 0f, 1f)]
    public void AttackMotion_MeleeKeysToFrameThresholds(long elapsed, float expectedPx, float expectedScaleX)
    {
        UnitAnimationTiming.ComputeAttackMotion(elapsed, 100, UnitAnimationTiming.AttackMotionStyle.Melee, out var px, out var sx);
        Assert.Equal(expectedPx, px, 3);
        Assert.Equal(expectedScaleX, sx, 3);
    }

    [Fact]
    public void AttackMotion_RangedAndSiegeRecoilWhileMagicNudgesForward()
    {
        UnitAnimationTiming.ComputeAttackMotion(23, 100, UnitAnimationTiming.AttackMotionStyle.Ranged, out var ranged, out var rangedSx);
        UnitAnimationTiming.ComputeAttackMotion(23, 100, UnitAnimationTiming.AttackMotionStyle.Siege, out var siege, out var siegeSx);
        UnitAnimationTiming.ComputeAttackMotion(23, 100, UnitAnimationTiming.AttackMotionStyle.Magic, out var magic, out var magicSx);
        Assert.Equal(-3f, ranged, 3);
        Assert.Equal(-6f, siege, 3);
        Assert.Equal(2f, magic, 3);
        Assert.True(siege < ranged && ranged < 0f && magic > 0f);
        Assert.True(rangedSx < 1f && siegeSx < rangedSx && magicSx > 1f);
    }

    [Fact]
    public void AttackMotion_ZeroWindowOrNegativeElapsedStayAtTheStrikePose()
    {
        UnitAnimationTiming.ComputeAttackMotion(0, 0, UnitAnimationTiming.AttackMotionStyle.Melee, out var px, out var sx);
        Assert.Equal(2.8f, px, 3);
        Assert.Equal(1.024f, sx, 3);

        UnitAnimationTiming.ComputeAttackMotion(-5, 100, UnitAnimationTiming.AttackMotionStyle.Melee, out var neg, out _);
        Assert.Equal(2.8f, neg, 3);
    }

    [Fact]
    public void CastMotion_RisesDuringFramesOneAndTwoAndSettlesBack()
    {
        UnitAnimationTiming.ComputeCastMotion(0, out var lift0, out var sy0);
        Assert.Equal(0f, lift0, 4);
        Assert.Equal(1f, sy0, 4);

        UnitAnimationTiming.ComputeCastMotion(8, out var liftPeak, out var syPeak);
        Assert.InRange(liftPeak, -2.5f, -2.4f);
        Assert.InRange(syPeak, 1.035f, 1.04f);

        UnitAnimationTiming.ComputeCastMotion(UnitAnimationTiming.CastWindowTicks, out var liftEnd, out var syEnd);
        Assert.Equal(0f, liftEnd, 4);
        Assert.Equal(1f, syEnd, 4);

        UnitAnimationTiming.ComputeCastMotion(999, out var liftBeyond, out _);
        Assert.Equal(0f, liftBeyond, 4);
    }

    [Fact]
    public void Knockback_DecaysLinearlyAndExpires()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeKnockbackPx(10, -1, 0.5f), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeKnockbackPx(9, 10, 0.5f), 4);

        // 6.25% of max HP -> strength 0.5.
        Assert.Equal(1.5f, UnitAnimationTiming.ComputeKnockbackPx(10, 10, 0.0625f), 4);
        Assert.Equal(1.125f, UnitAnimationTiming.ComputeKnockbackPx(11, 10, 0.0625f), 4);
        Assert.Equal(0f, UnitAnimationTiming.ComputeKnockbackPx(10 + UnitAnimationTiming.KnockbackTicks, 10, 0.0625f), 4);

        // Heavy hits cap at twice the base distance; chip damage floors at half.
        Assert.Equal(6f, UnitAnimationTiming.ComputeKnockbackPx(10, 10, 0.9f), 4);
        Assert.Equal(1.5f, UnitAnimationTiming.ComputeKnockbackPx(10, 10, 0.001f), 4);
    }

    [Fact]
    public void Flinch_OnlyTriggersOnHeavySingleHits()
    {
        Assert.False(UnitAnimationTiming.ShouldFlinch(0f));
        Assert.False(UnitAnimationTiming.ShouldFlinch(UnitAnimationTiming.FlinchDamageFraction - 0.001f));
        Assert.True(UnitAnimationTiming.ShouldFlinch(UnitAnimationTiming.FlinchDamageFraction));
        Assert.True(UnitAnimationTiming.ShouldFlinch(0.5f));
    }

    [Fact]
    public void DeathSlide_EasesOutOverTheDeathFramesAndThenHolds()
    {
        Assert.Equal(0f, UnitAnimationTiming.ComputeDeathSlidePx(0), 4);
        Assert.Equal(UnitAnimationTiming.DeathSlidePx, UnitAnimationTiming.ComputeDeathSlidePx(UnitAnimationTiming.DeathAnimTicks), 4);
        Assert.Equal(UnitAnimationTiming.DeathSlidePx, UnitAnimationTiming.ComputeDeathSlidePx(UnitAnimationTiming.DeathLifetimeTicks), 4);

        var half = UnitAnimationTiming.ComputeDeathSlidePx(UnitAnimationTiming.DeathAnimTicks / 2);
        Assert.True(half > UnitAnimationTiming.DeathSlidePx * 0.5f && half < UnitAnimationTiming.DeathSlidePx);

        var prev = 0f;
        for (var t = 0; t <= UnitAnimationTiming.DeathAnimTicks; t++)
        {
            var v = UnitAnimationTiming.ComputeDeathSlidePx(t);
            Assert.True(v >= prev);
            prev = v;
        }
    }
}
