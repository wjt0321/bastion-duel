using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class LocomotionHysteresisTests
{
    [Fact]
    public void MoveLatch_StaysActiveThroughThreeTickCrowdPause_AndReleasesAfterFullStop()
    {
        Assert.False(UnitAnimationTiming.ResolveLatchedMoving(false, 0, UnitAnimationTiming.MoveBlendActiveThreshold));
        Assert.True(UnitAnimationTiming.ResolveLatchedMoving(false, 0, 0.21f));
        // Latched moving stays latched during 3 non-moving ticks (blend drops 0.90 -> 0.62 -> 0.34 -> 0.06, and even 0.0).
        Assert.True(UnitAnimationTiming.ResolveLatchedMoving(true, 3, 0.16f));
        Assert.True(UnitAnimationTiming.ResolveLatchedMoving(true, UnitAnimationTiming.MovePoseMinHoldTicks - 1, 0f));
        Assert.False(UnitAnimationTiming.ResolveLatchedMoving(true, UnitAnimationTiming.MovePoseMinHoldTicks, 0f));
        Assert.False(UnitAnimationTiming.ResolveLatchedMoving(true, UnitAnimationTiming.MovePoseMinHoldTicks + 5, UnitAnimationTiming.MoveBlendExitThreshold - 0.001f));
        Assert.True(UnitAnimationTiming.ResolveLatchedMoving(true, UnitAnimationTiming.MovePoseMinHoldTicks + 5, UnitAnimationTiming.MoveBlendExitThreshold));
    }

    [Fact]
    public void RunLatch_EntersAt285_ExitsBelow265_SurvivesSlowDebuffOn300SpeedUnit()
    {
        Assert.True(UnitAnimationTiming.ResolveRunClipLatched(false, 285f, true));
        Assert.False(UnitAnimationTiming.ResolveRunClipLatched(false, 284f, true));
        Assert.True(UnitAnimationTiming.ResolveRunClipLatched(true, 270f, true));
        Assert.True(UnitAnimationTiming.ResolveRunClipLatched(true, 265f, true));
        Assert.False(UnitAnimationTiming.ResolveRunClipLatched(true, 264.9f, true));
        Assert.False(UnitAnimationTiming.ResolveRunClipLatched(true, 330f, false));
    }

    [Fact]
    public void EvaluatePose_RunClipOverride_KeepsRunPoseDuringSlowWithoutMutatingSpeed()
    {
        var spec = BuildGroundLocomotionSpec();
        var baseInput = new ActionSamplePoseInput(
            spec, true, false, false, false, false, float.MaxValue, 12, 0f, 0f, false,
            false, float.MaxValue, 20f, 0f, float.MaxValue, false, false, false, 0f,
            true, 0.0, 10.0, MoveSpeed: 270f, StrideDistancePhase: 12.0, RunClipOverride: true);

        Assert.Equal(ActionClipKeys.Run, UnitActionSetPose.EvaluatePose(baseInput).ClipKey);
        Assert.Equal(ActionClipKeys.Move, UnitActionSetPose.EvaluatePose(baseInput with { RunClipOverride = false }).ClipKey);
        Assert.Equal(ActionClipKeys.Move, UnitActionSetPose.EvaluatePose(baseInput with { RunClipOverride = null }).ClipKey);
        Assert.Equal(ActionClipKeys.Run, UnitActionSetPose.EvaluatePose(baseInput with { MoveSpeed = 290f, RunClipOverride = null }).ClipKey);
    }

    private static UnitActionSetSpec BuildGroundLocomotionSpec()
    {
        static ActionClipSpec MakeClip(string name, int count) => new(
            Enumerable.Range(0, count).Select(i => $"units/x/actions/{name}_{i}.png").ToArray(),
            Enumerable.Repeat(1f, count).ToArray(), true, 1, count - 1, null, null);

        var clips = new Dictionary<string, ActionClipSpec>
        {
            [ActionClipKeys.Move] = MakeClip("move", 6),
            [ActionClipKeys.Run] = MakeClip("run", 6),
        };
        return new UnitActionSetSpec(1, "infantry", false, false, clips);
    }
}
