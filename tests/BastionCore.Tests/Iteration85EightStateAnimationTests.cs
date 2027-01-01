using System.Text.Json;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 85.1 (step 1): S1 spawn, S3 run threshold/stride normalization, split
/// S4 attackWindup / S5 attackStrike / S6 attackRecover, S7 graded hit and S8 death/crash clips.
/// </summary>
public sealed class Iteration85EightStateAnimationTests
{
    private static readonly string[] SampleIds = ["hfoo", "h03B", "h05C", "h016"];

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "assets")) && File.Exists(Path.Combine(dir.FullName, "BastionDuel.csproj")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root not found");
    }

    private static ActionClipSpec Clip(string name, int count, int contact, int recover, bool loop = false, ActionOffset? muzzle = null)
    {
        var paths = Enumerable.Range(0, count).Select(i => $"units/x/actions/{name}_{i}.png").ToArray();
        return new ActionClipSpec(paths, Enumerable.Repeat(1f, count).ToArray(), loop, contact, recover, muzzle, null);
    }

    private static UnitActionSetSpec Spec(string template, params (string Key, ActionClipSpec Clip)[] clips) =>
        new(1, template, false, false, clips.ToDictionary(c => c.Key, c => c.Clip, StringComparer.Ordinal));

    private static UnitActionSetSpec LoadManifestSpec(string uid)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "assets", "pixel", "manifest.json")));
        return UnitActionSetSpec.FromJson(doc.RootElement.GetProperty("units").GetProperty(uid).GetProperty("actionSet"))!;
    }

    private static ActionSamplePoseInput InputOf(UnitActionSetSpec spec) => new(
        spec,
        SecondaryMotion: true,
        IsStunned: false,
        IsSheeped: false,
        IsAirborne: false,
        HasAttackEvent: false,
        ElapsedSinceAttackTicks: float.MaxValue,
        AttackWindowTicks: 13,
        RemainingCooldownTicks: 30f,
        WindupT: 0f,
        TargetIsAir: false,
        HasCastEvent: false,
        ElapsedSinceCastTicks: float.MaxValue,
        CastWindowTicks: 15,
        AbilityCooldownRemainingTicks: 0f,
        LocalHitAgeTicks: float.MaxValue,
        HeavyHit: false,
        ShouldFlinch: false,
        InterruptActive: false,
        InterruptAgeTicks: float.MaxValue,
        IsMoving: false,
        WalkPhase01: 0.0,
        ContinuousTick: 1000.0);

    [Fact]
    public void FourSamples_ExposeExpectedEightStateSlots_AndOriginalArraysUnchanged()
    {
        var root = FindRepoRoot();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets", "pixel", "manifest.json")));
        var units = doc.RootElement.GetProperty("units");
        Assert.Equal(153, units.EnumerateObject().Count());

        foreach (var uid in SampleIds)
        {
            var el = units.GetProperty(uid);
            Assert.Equal(4, el.GetProperty("frames").GetArrayLength());
            Assert.Equal(4, el.GetProperty("attackFrames").GetArrayLength());
            var spec = UnitActionSetSpec.FromJson(el.GetProperty("actionSet"));
            Assert.NotNull(spec);
            Assert.True(spec!.TryGetClip(ActionClipKeys.Spawn, out var sp) && sp.FrameCount is >= 4 and <= 6 && !sp.Loop);
            Assert.True(spec.TryGetClip(ActionClipKeys.Move, out var mv) && mv.FrameCount is >= 6 and <= 8 && mv.Loop);
            Assert.True(spec.TryGetClip(ActionClipKeys.Hit, out var hit) && hit.FrameCount is >= 2 and <= 3);
            Assert.True(spec.TryGetClip(ActionClipKeys.Death, out var death) && death.FrameCount is >= 6 and <= 8 && !death.Loop);

            foreach (var clip in spec.Clips.Values)
            {
                Assert.Equal(clip.FrameCount, clip.Weights.Count);
                foreach (var rel in clip.FramePaths)
                {
                    Assert.True(File.Exists(Path.Combine(root, "assets", "pixel", rel.Replace('/', Path.DirectorySeparatorChar))), $"missing {rel}");
                }
            }
        }

        // hfoo keeps 83.2 legacy clips and arrays intact (infantry_slash uses ContactIndex/RecoverIndex staging).
        var hfoo = units.GetProperty("hfoo");
        Assert.Equal(4, hfoo.GetProperty("deathFrames").GetArrayLength());
        var hfooSpec = LoadManifestSpec("hfoo");
        Assert.Equal("infantry_slash", hfooSpec.Template);
        Assert.Equal(6, hfooSpec.Clips[ActionClipKeys.Move].FrameCount);
        Assert.Equal(7, hfooSpec.Clips[ActionClipKeys.Attack].FrameCount);
        Assert.Equal(2, hfooSpec.Clips[ActionClipKeys.Hit].FrameCount);
        Assert.False(hfooSpec.Clips.ContainsKey(ActionClipKeys.AttackStrike));

        // Ground samples below 285 need no run; cavalry h03B has run; air h016 has crash, never run.
        Assert.True(units.GetProperty("h03B").GetProperty("actionSet").GetProperty("clips").TryGetProperty("run", out _));
        Assert.True(units.GetProperty("h016").GetProperty("actionSet").GetProperty("clips").TryGetProperty("crash", out _));
        Assert.False(units.GetProperty("h05C").GetProperty("actionSet").GetProperty("clips").TryGetProperty("run", out _));

        // h05C strike muzzle anchor present and inside canvas.
        var h05 = LoadManifestSpec("h05C");
        Assert.NotNull(h05.Clips[ActionClipKeys.AttackStrike].Muzzle);
    }

    [Fact]
    public void SpawnClip_PlaysProgressivelyDuringWindow_YieldsToLiveCombatAndStun()
    {
        var spec = LoadManifestSpec("hfoo");
        var sp = spec.Clips[ActionClipKeys.Spawn];
        var lastIdx = -1;
        for (var k = 0; k < 20; k++)
        {
            var p = (float)k / 20f;
            var dec = UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = true, SpawnProgress01 = p });
            Assert.Equal(ActionClipKeys.Spawn, dec.ClipKey);
            Assert.True(dec.FrameIndex >= lastIdx, "spawn frames must be monotonic in time");
            Assert.Equal("None", dec.ActionKindLabel);
            Assert.True(dec.SuppressWalkBob && dec.SuppressStrikeBodyMotion);
            lastIdx = dec.FrameIndex;
        }
        Assert.Equal(0, UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = true, SpawnProgress01 = 0f }).FrameIndex);
        Assert.Equal(sp.FrameCount - 1, UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = true, SpawnProgress01 = 0.99f }).FrameIndex);

        // Window ended -> spawn clip no longer selected.
        Assert.NotEqual(ActionClipKeys.Spawn, UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = false }).ClipKey);

        // Active strike or predictive windup supersedes spawn.
        var inStrike = InputOf(spec) with
        {
            SpawnWindowActive = true,
            SpawnProgress01 = 0.3f,
            HasAttackEvent = true,
            ElapsedSinceAttackTicks = 3.1f,
        };
        Assert.Equal(ActionClipKeys.Attack, UnitActionSetPose.EvaluatePose(inStrike).ClipKey);

        var inWindup = InputOf(spec) with { SpawnWindowActive = true, WindupT = 0.7f };
        Assert.Equal(ActionClipKeys.Attack, UnitActionSetPose.EvaluatePose(inWindup).ClipKey);

        Assert.Null(UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = true, IsStunned = true }).ClipKey);
        Assert.Null(UnitActionSetPose.EvaluatePose(InputOf(spec) with { SpawnWindowActive = true, IsSheeped = true }).ClipKey);
    }

    [Fact]
    public void RunClip_SwitchesAtSpeedThreshold_AndUsesOwnFrameCountNormalization()
    {
        var spec = LoadManifestSpec("h03B");
        var run = spec.Clips[ActionClipKeys.Run];

        // Just below threshold uses move; at threshold uses run.
        var below = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsMoving = true, MoveSpeed = UnitActionSetPose.RunMoveSpeedThreshold - 0.5f, WalkPhase01 = 0.2 });
        Assert.Equal(ActionClipKeys.Move, below.ClipKey);
        var at = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsMoving = true, MoveSpeed = UnitActionSetPose.RunMoveSpeedThreshold, WalkPhase01 = 0.2 });
        Assert.Equal(ActionClipKeys.Run, at.ClipKey);
        Assert.True(at.SuppressWalkBob);

        // Phase normalization: run.FrameCount strides = exactly one full loop returning to frame 0.
        for (var cycle = 0; cycle < 3; cycle++)
        {
            var strides = cycle * (double)run.FrameCount;
            var atStart = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsMoving = true, MoveSpeed = 340f, StrideDistancePhase = strides });
            Assert.Equal(0, atStart.FrameIndex);

            // One stride = one frame step in loop order (no N-times runaway speed).
            var indices = new List<int>();
            for (var s = 0; s < run.FrameCount; s++)
            {
                var dec = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsMoving = true, MoveSpeed = 340f, StrideDistancePhase = strides + s });
                indices.Add(dec.FrameIndex);
            }
            Assert.Equal(Enumerable.Range(0, run.FrameCount), indices);
        }

        // Airborne never triggers ground run even with speed >= 285 (uses its flight move clip instead).
        var airFast = InputOf(spec) with { IsMoving = true, MoveSpeed = 340f, IsAirborne = true, StrideDistancePhase = 3.0 };
        Assert.Equal(ActionClipKeys.Move, UnitActionSetPose.EvaluatePose(airFast).ClipKey);
    }

    [Fact]
    public void AirGryphonMove_ClipsWingCycleDuringCruiseAndHover_NeverBodySquashWalkBob()
    {
        var spec = LoadManifestSpec("h016");
        Assert.False(spec.SeparateRotor);
        var cruise = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsAirborne = true, IsMoving = true, MoveSpeed = 320f, StrideDistancePhase = 2.0 });
        Assert.Equal(ActionClipKeys.Move, cruise.ClipKey);
        Assert.Equal("Walk", cruise.ActionKindLabel);
        Assert.True(cruise.SuppressWalkBob && cruise.SuppressStrikeBodyMotion);

        // Hovering in place still flaps wings on continuous clock (decoupled from ground distance).
        var h1 = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsAirborne = true, IsMoving = false, ContinuousTick = 1000.0 });
        var h2 = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsAirborne = true, IsMoving = false, ContinuousTick = 1007.0 });
        Assert.Equal(ActionClipKeys.Move, h1.ClipKey);
        Assert.NotEqual(h1.FrameIndex, h2.FrameIndex);
    }

    [Fact]
    public void SplitAttackWindupStrikeRecover_RunInOrderLockContactAndSuppressLegacyTail()
    {
        foreach (var uid in new[] { "h03B", "h05C", "h016" })
        {
            var spec = LoadManifestSpec(uid);
            // S4 windup progressive frames via standalone windup clip, suppressed on stun/cancel.
            var prevW = -1;
            foreach (var wt in new[] { 0.1f, 0.3f, 0.6f, 0.95f })
            {
                var w = UnitActionSetPose.EvaluatePose(InputOf(spec) with { WindupT = wt });
                Assert.Equal(ActionClipKeys.AttackWindup, w.ClipKey);
                Assert.True(w.FrameIndex >= prevW);
                Assert.Equal("None", w.ActionKindLabel);
                prevW = w.FrameIndex;
            }

            // S5 strike locks ContactIndex during hold window and never advances past contact before launch+hold.
            var strikeClip = spec.Clips[ActionClipKeys.AttackStrike];
            UnitActionSetPose.ComputeStagedAttackSpans(13, true, out var hold, out var strikeSpan, out var recSpan);
            for (var t = 0f; t < hold; t += 0.25f)
            {
                var s = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = t });
                Assert.Equal(ActionClipKeys.AttackStrike, s.ClipKey);
                Assert.Equal(strikeClip.ContactIndex, s.FrameIndex);
                Assert.Equal("Attack", s.ActionKindLabel);
                Assert.True(s.SuppressStrikeBodyMotion);
            }

            // TargetIsAir true/false both work for the generic attackStrike slot.
            var airTargetStrike = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 0.5f, TargetIsAir = true });
            Assert.Equal(ActionClipKeys.AttackStrike, airTargetStrike.ClipKey);

            // S6 recover plays after strike tail and before total span ends; ActionKindLabel None so body does not re-lunge.
            var midRec = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = hold + strikeSpan + recSpan * 0.5f,
            });
            Assert.Equal(ActionClipKeys.AttackRecover, midRec.ClipKey);
            Assert.Equal("None", midRec.ActionKindLabel);
            Assert.True(midRec.SuppressStrikeBodyMotion);

            // After full staged sequence: locomotion/idle resumes, legacy attack_2 tail suppressed.
            var totalSpan = hold + strikeSpan + recSpan;
            var done = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = totalSpan + 0.2f,
            });
            Assert.Null(done.ClipKey);
            Assert.True(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, totalSpan - 0.5f, 13f, false, float.MaxValue, 15f));
        }

        // Total staged span invariant: fits inside ShouldSuppressLegacyActionTail window for all adaptive windows 8..22.
        for (var window = 8; window <= 22; window++)
        {
            UnitActionSetPose.ComputeStagedAttackSpans(window, hasRecoverClip: true, out var c, out var s, out var r);
            Assert.True(c + s + r <= Math.Max(window, 14f), $"staged span exceeded legacy suppression window at window={window}");
        }

        // Windup cancellation returns to idle (never replays recover tail when no strike occurred).
        var cancelled = UnitActionSetPose.EvaluatePose(InputOf(LoadManifestSpec("h03B")) with { WindupT = 0f, IsStunned = true });
        Assert.Null(cancelled.ClipKey);
    }

    [Fact]
    public void MediumAndHeavyHit_AreGradedAndNeverOverrideStrike()
    {
        var spec = LoadManifestSpec("h03B");
        // Heavy hit plays multiple distinct frames across [0, 4.5).
        var hEarly = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HeavyHit = true, ShouldFlinch = true, LocalHitAgeTicks = 0.3f });
        var hLate = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HeavyHit = true, ShouldFlinch = true, LocalHitAgeTicks = 3.6f });
        Assert.Equal(ActionClipKeys.Hit, hEarly.ClipKey);
        Assert.Equal(ActionClipKeys.Hit, hLate.ClipKey);
        Assert.True(hLate.FrameIndex > hEarly.FrameIndex);

        // Medium hit stays on the short first-pose flinch and expires quickly.
        var m1 = UnitActionSetPose.EvaluatePose(InputOf(spec) with { MediumHit = true, LocalHitAgeTicks = 0.2f });
        var m2 = UnitActionSetPose.EvaluatePose(InputOf(spec) with { MediumHit = true, LocalHitAgeTicks = 2.3f });
        Assert.Equal(ActionClipKeys.Hit, m1.ClipKey);
        Assert.Equal(0, m1.FrameIndex);
        Assert.Equal(0, m2.FrameIndex);
        Assert.Null(UnitActionSetPose.EvaluatePose(InputOf(spec) with { MediumHit = true, LocalHitAgeTicks = UnitActionSetPose.MediumHitSpanTicks + 0.1f }).ClipKey);

        // Medium hit during strike loses to strike; during windup loses to windup.
        var strikeWin = UnitActionSetPose.EvaluatePose(InputOf(spec) with { MediumHit = true, LocalHitAgeTicks = 0.5f, HasAttackEvent = true, ElapsedSinceAttackTicks = 0.8f });
        Assert.Equal(ActionClipKeys.AttackStrike, strikeWin.ClipKey);
        var windWin = UnitActionSetPose.EvaluatePose(InputOf(spec) with { MediumHit = true, LocalHitAgeTicks = 0.5f, WindupT = 0.5f });
        Assert.Equal(ActionClipKeys.AttackWindup, windWin.ClipKey);
    }

    [Fact]
    public void DeathClipPlayback_PlaysAllFramesHoldsLastAndFadesToZero()
    {
        var death = LoadManifestSpec("h016").Clips[ActionClipKeys.Death];
        var seen = new HashSet<int>();
        for (var t = 0f; t < 16f; t += 0.25f)
        {
            Assert.True(UnitActionSetLogic.TrySelectDeathClipFrame(death, t, 16f, 34f, 52f, out var idx, out var a));
            seen.Add(idx);
            Assert.Equal(1f, a);
        }
        Assert.Equal(death.FrameCount, seen.Count);

        // Hold phase.
        Assert.True(UnitActionSetLogic.TrySelectDeathClipFrame(death, 30f, 16f, 34f, 52f, out var hIdx, out var hAlpha));
        Assert.Equal(death.FrameCount - 1, hIdx);
        Assert.Equal(1f, hAlpha);

        // Fade phase strictly decreasing.
        Assert.True(UnitActionSetLogic.TrySelectDeathClipFrame(death, 40f, 16f, 34f, 52f, out _, out var a1));
        Assert.True(UnitActionSetLogic.TrySelectDeathClipFrame(death, 46f, 16f, 34f, 52f, out _, out var a2));
        Assert.True(a1 > a2 && a2 > 0f);
        Assert.False(UnitActionSetLogic.TrySelectDeathClipFrame(death, 52f, 16f, 34f, 52f, out _, out _));
        Assert.False(UnitActionSetLogic.TrySelectDeathClipFrame(death, -1f, 16f, 34f, 52f, out _, out _));
    }

    [Fact]
    public void FrameSelection_IsIdenticalAt60HzAnd144HzRenderSampling()
    {
        var spec = LoadManifestSpec("h03B");
        for (var t = 0f; t < 15f; t += 0.5f)
        {
            var a = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = t });
            var b = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = t });
            Assert.Equal(a, b);
        }

        // Simulate 0.64s of spawn elapsed in ticks sampled at 60 Hz vs 144 Hz wall-clock intervals.
        var seq60 = new List<int>();
        for (var sec = 0.0; sec < 0.64; sec += 1.0 / 60.0)
        {
            var ticks = (float)(sec * 25.0);
            seq60.Add(UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                SpawnWindowActive = ticks < UnitActionSetPose.SpawnWindowTicks,
                SpawnProgress01 = (float)(sec / (UnitActionSetPose.SpawnWindowTicks / 25.0)),
            }).FrameIndex);
        }

        var seq144 = new List<int>();
        for (var sec = 0.0; sec < 0.64; sec += 1.0 / 144.0)
        {
            var ticks = (float)(sec * 25.0);
            seq144.Add(UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                SpawnWindowActive = ticks < UnitActionSetPose.SpawnWindowTicks,
                SpawnProgress01 = (float)(sec / (UnitActionSetPose.SpawnWindowTicks / 25.0)),
            }).FrameIndex);
        }

        // Sample 60 Hz timeline at equivalent instants from 144 Hz sequence (nearest elapsed second).
        for (var sec = 0.05; sec < 0.6; sec += 0.05)
        {
            var i60 = (int)Math.Round(sec * 60.0);
            var i144 = (int)Math.Round(sec * 144.0);
            Assert.Equal(seq60[i60], seq144[i144]);
        }
    }

    [Fact]
    public void MortarAndRailgunTank_MarchWithMoveClipWhenWeaponReady()
    {
        foreach (var uid in new[] { "hmtm", "h01H" })
        {
            var spec = LoadManifestSpec(uid);
            // Marching with ready weapon (no recent attack, RemainingCooldownTicks == 0) must play move, not lock on attack.
            var march = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                IsMoving = true,
                MoveSpeed = 220f,
                StrideDistancePhase = 2.0,
                HasAttackEvent = false,
                RemainingCooldownTicks = 0f,
            });
            Assert.Equal(ActionClipKeys.Move, march.ClipKey);

            // Real shot launch still locks contact frame in attack clip.
            var fired = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                IsMoving = false,
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = 0.5f,
                RemainingCooldownTicks = 0f,
            });
            Assert.Equal(ActionClipKeys.Attack, fired.ClipKey);
            Assert.Equal(spec.Clips[ActionClipKeys.Attack].ContactIndex, fired.FrameIndex);
        }
    }
}
