using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

public sealed class UnitAnimationTimingTests
{
    [Fact]
    public void WalkFrameIndex_ZeroAccumStaysOnContactFrame()
    {
        Assert.Equal(0, UnitAnimationTiming.WalkFrameIndex(0, 4));
        Assert.Equal(0, UnitAnimationTiming.WalkFrameIndex(-3, 4));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    [InlineData(12, 3)]
    [InlineData(16, 0)]
    public void WalkFrameIndex_AdvancesEveryFourTicksAndUsesActualFrameCount(int accum, int expected)
    {
        Assert.Equal(expected, UnitAnimationTiming.WalkFrameIndex(accum, 4));
    }

    [Fact]
    public void WalkFrameIndex_SupportsNonFourFrameWalkCycles()
    {
        Assert.Equal(0, UnitAnimationTiming.WalkFrameIndex(0, 6));
        Assert.Equal(5, UnitAnimationTiming.WalkFrameIndex(23, 6));
        Assert.Equal(0, UnitAnimationTiming.WalkFrameIndex(24, 6));
    }

    [Fact]
    public void SelectActionFrame_NoEventsOrOutOfWindowReturnsNone()
    {
        Assert.Equal(UnitActionFrameKind.None, UnitAnimationTiming.SelectActionFrame(
            100, true, false, 0, true, false, 0, out _));
        // Attack expires at elapsed == 13, cast at elapsed == 15.
        Assert.Equal(UnitActionFrameKind.None, UnitAnimationTiming.SelectActionFrame(
            13, false, false, 0, true, true, 0, out _));
        Assert.Equal(UnitActionFrameKind.None, UnitAnimationTiming.SelectActionFrame(
            15, true, true, 0, false, false, 0, out _));
    }

    [Theory]
    [InlineData(0L, 1)]
    [InlineData(2L, 1)]
    [InlineData(3L, 2)]
    [InlineData(5L, 2)]
    [InlineData(6L, 3)]
    [InlineData(9L, 3)]
    [InlineData(10L, 0)]
    [InlineData(12L, 0)]
    public void SelectActionFrame_AttackStartsOnStrikeFrameAndEndsOnWindup(long elapsed, int expectedFrame)
    {
        // Includes lastAttackTick = 0 so tick-0 attacks are never dropped.
        Assert.Equal(UnitActionFrameKind.Attack, UnitAnimationTiming.SelectActionFrame(
            100 + elapsed, false, false, 0, true, true, 100, out var frame));
        Assert.Equal(expectedFrame, frame);
    }

    [Theory]
    [InlineData(0L, 0)]
    [InlineData(3L, 0)]
    [InlineData(4L, 1)]
    [InlineData(7L, 1)]
    [InlineData(8L, 2)]
    [InlineData(11L, 2)]
    [InlineData(12L, 3)]
    [InlineData(14L, 3)]
    public void SelectActionFrame_CastPlaysZeroThroughThree(long elapsed, int expectedFrame)
    {
        Assert.Equal(UnitActionFrameKind.Cast, UnitAnimationTiming.SelectActionFrame(
            50 + elapsed, true, true, 50, false, false, 0, out var frame));
        Assert.Equal(expectedFrame, frame);
    }

    [Fact]
    public void SelectActionFrame_NewerTickWinsAndCastWinsTies()
    {
        // Simultaneous cast + attack on the same tick -> cast.
        Assert.Equal(UnitActionFrameKind.Cast, UnitAnimationTiming.SelectActionFrame(
            100, true, true, 100, true, true, 100, out _));

        // Attack fired 2 ticks after cast -> attack overrides older cast while both in window.
        Assert.Equal(UnitActionFrameKind.Attack, UnitAnimationTiming.SelectActionFrame(
            104, true, true, 100, true, true, 102, out _));

        // Newer cast (elapsed 1) overrides older attack (elapsed 4, still in its 13-tick window).
        Assert.Equal(UnitActionFrameKind.Cast, UnitAnimationTiming.SelectActionFrame(
            105, true, true, 104, true, true, 101, out _));

        // Once the newer cast window ends (elapsed 15), an older still-active attack may resume
        // only while its own window is active (101 + 13 = 114 -> expired here, so None).
        Assert.Equal(UnitActionFrameKind.None, UnitAnimationTiming.SelectActionFrame(
            119, true, true, 104, true, true, 101, out _));
    }

    [Fact]
    public void SelectActionFrame_MissingCastFramesFallsBackToAttack()
    {
        Assert.Equal(UnitActionFrameKind.Attack, UnitAnimationTiming.SelectActionFrame(
            100, false, true, 100, true, true, 99, out var frame));
        Assert.Equal(1, frame);
    }

    [Theory]
    [InlineData(0L, 0, 1f)]
    [InlineData(3L, 0, 1f)]
    [InlineData(4L, 1, 1f)]
    [InlineData(8L, 2, 1f)]
    [InlineData(12L, 3, 1f)]
    [InlineData(15L, 3, 1f)]
    [InlineData(16L, 3, 1f)]
    [InlineData(65L, 3, 1f)]
    [InlineData(66L, 3, 1f)]
    [InlineData(76L, 3, 0.5f)]
    public void TrySelectDeathFrame_PlaysThenHoldsThenFades(long elapsed, int expectedFrame, float expectedAlpha)
    {
        Assert.True(UnitAnimationTiming.TrySelectDeathFrame(elapsed, out var frame, out var alpha));
        Assert.Equal(expectedFrame, frame);
        Assert.Equal(expectedAlpha, alpha, precision: 4);
    }

    [Fact]
    public void TrySelectDeathFrame_ExpiresAtLifetimeBoundaryAndRejectsNegativeAge()
    {
        Assert.False(UnitAnimationTiming.TrySelectDeathFrame(-1, out _, out _));
        Assert.False(UnitAnimationTiming.TrySelectDeathFrame(UnitAnimationTiming.DeathLifetimeTicks, out _, out _));
        Assert.Equal(86, UnitAnimationTiming.DeathLifetimeTicks);
    }

    [Fact]
    public void ComputeSpawnDrop_FallsFromAboveAndFadesInFullyBeforeLanding()
    {
        UnitAnimationTiming.ComputeSpawnDrop(0, out var yOff, out var scaleY, out var alpha, out var ring, out _, out _);
        Assert.Equal(-80f, yOff, precision: 3);
        Assert.Equal(1f, scaleY, precision: 3);
        Assert.Equal(0f, alpha, precision: 3);
        Assert.False(ring);

        UnitAnimationTiming.ComputeSpawnDrop(12, out yOff, out _, out alpha, out _, out _, out _);
        Assert.Equal(0f, yOff, precision: 3);
        Assert.Equal(1f, alpha, precision: 3);
    }

    [Theory]
    [InlineData(8L, 1f)]
    [InlineData(9L, 0.92f)]
    [InlineData(10L, 0.92f)]
    [InlineData(11L, 1.03f)]
    [InlineData(12L, 1.03f)]
    [InlineData(13L, 1f)]
    public void ComputeSpawnDrop_SquashAndReboundLandOnExpectedTicks(long age, float expectedScaleY)
    {
        UnitAnimationTiming.ComputeSpawnDrop(age, out _, out var scaleY, out _, out _, out _, out _);
        Assert.Equal(expectedScaleY, scaleY, precision: 3);
    }

    [Fact]
    public void ComputeSpawnDrop_LandingRingExpandsAndFadesWithinTicks10To23()
    {
        UnitAnimationTiming.ComputeSpawnDrop(10, out _, out _, out _, out var show10, out var r10, out var a10);
        Assert.True(show10);
        Assert.Equal(12f, r10, precision: 3);
        Assert.Equal(0.55f, a10, precision: 3);

        UnitAnimationTiming.ComputeSpawnDrop(23, out _, out _, out _, out var show23, out var r23, out var a23);
        Assert.True(show23);
        Assert.True(r23 > 43f && r23 < 44f);
        Assert.True(a23 > 0f && a23 < 0.05f);

        UnitAnimationTiming.ComputeSpawnDrop(24, out _, out _, out _, out var show24, out _, out _);
        Assert.False(show24);
    }
}
