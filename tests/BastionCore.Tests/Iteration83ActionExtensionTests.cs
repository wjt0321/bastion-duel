using System.Text.Json;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

public sealed class Iteration83ActionExtensionTests
{
    private static readonly string[] ExtendedIds =
    [
        "n022", "n006", "e001", "e00B",
        "o002", "o003", "h01U", "n00E",
        "n003", "n002", "n009", "n029",
        "n01G", "n01I", "n017", "n012",
    ];

    private static ActionClipSpec Clip(string name, int count, int contact, int recover, bool loop = false, ActionOffset? muzzle = null)
    {
        var paths = Enumerable.Range(0, count).Select(i => $"units/x/action/{name}_{i}.png").ToArray();
        return new ActionClipSpec(paths, Enumerable.Repeat(1f, count).ToArray(), loop, contact, recover, muzzle, null);
    }

    private static UnitActionSetSpec Spec(string template, params (string Key, ActionClipSpec Clip)[] clips) =>
        new(1, template, false, false, clips.ToDictionary(c => c.Key, c => c.Clip, StringComparer.Ordinal));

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
    public void MeleeStrikeTemplate_LocksContactFrameThenRecoversAndSuppressesLegacyTail()
    {
        var spec = Spec("melee_strike",
            ("move", Clip("move", 6, 0, 5, loop: true)),
            ("attack", Clip("attack", 7, 3, 6)),
            ("hit", Clip("hit", 2, 0, 1)));
        var strikeInput = InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 1.2f };
        var p1 = UnitActionSetPose.EvaluatePose(strikeInput);
        Assert.Equal(ActionClipKeys.Attack, p1.ClipKey);
        Assert.Equal(3, p1.FrameIndex);
        Assert.True(p1.SuppressStrikeBodyMotion);
        Assert.True(p1.SuppressWalkBob);

        var follow = UnitActionSetPose.EvaluatePose(strikeInput with { ElapsedSinceAttackTicks = 5f });
        Assert.True(follow.FrameIndex >= 4);

        // After window: pose returns null so walk/idle resumes, and legacy tail is suppressed.
        var after = UnitActionSetPose.EvaluatePose(strikeInput with { ElapsedSinceAttackTicks = 16f });
        Assert.Null(after.ClipKey);
        Assert.True(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, 10f, 13f, false, float.MaxValue, 15f));

        // Windup and move paths use attack windup frames and loop move respectively.
        var wind = UnitActionSetPose.EvaluatePose(InputOf(spec) with { WindupT = 0.5f });
        Assert.Equal(ActionClipKeys.Attack, wind.ClipKey);
        Assert.Equal("None", wind.ActionKindLabel);
        var move = UnitActionSetPose.EvaluatePose(InputOf(spec) with { IsMoving = true, WalkPhase01 = 0.4 });
        Assert.Equal(ActionClipKeys.Move, move.ClipKey);
    }

    [Fact]
    public void RangedShotTemplate_UsesSingleAttackClipWithMuzzleAndSuppressesBodySquash()
    {
        var mz = new ActionOffset(68, 44);
        var spec = Spec("ranged_shot",
            ("attack", Clip("attack", 7, 3, 6, muzzle: mz)));
        var airShot = UnitActionSetPose.EvaluatePose(InputOf(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 0.8f, TargetIsAir = true });
        Assert.Equal(ActionClipKeys.Attack, airShot.ClipKey);
        Assert.Equal(3, airShot.FrameIndex);
        Assert.Equal("Attack", airShot.ActionKindLabel);
        Assert.NotNull(airShot.Muzzle);
        Assert.Equal(68, airShot.Muzzle!.Value.X);

        var wind = UnitActionSetPose.EvaluatePose(InputOf(spec) with { WindupT = 0.4f, TargetIsAir = true });
        Assert.Equal(ActionClipKeys.Attack, wind.ClipKey);
    }

    [Fact]
    public void Manifest_SixteenExtendedUnitsHaveValidActionSetsAndOriginalFrameArraysUnchanged()
    {
        var rootDir = FindRepoRootExt();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(rootDir, "assets", "pixel", "manifest.json")));
        var units = doc.RootElement.GetProperty("units");
        Assert.Equal(34, units.EnumerateObject().Count(kv => kv.Value.TryGetProperty("castFrames", out var cf) && cf.ValueKind == JsonValueKind.Array && cf.GetArrayLength() > 0));
        foreach (var uid in ExtendedIds)
        {
            var el = units.GetProperty(uid);
            Assert.Equal(4, el.GetProperty("frames").GetArrayLength());
            Assert.Equal(4, el.GetProperty("attackFrames").GetArrayLength());
            var spec = UnitActionSetSpec.FromJson(el.GetProperty("actionSet"));
            Assert.NotNull(spec);
            Assert.True(spec!.Template is "melee_strike" or "ranged_shot");
            Assert.True(spec.TryGetClip("attack", out var atk) && atk.FrameCount == 7);
            Assert.True(spec.TryGetClip("move", out var mv) && mv.Loop);
            Assert.True(spec.TryGetClip("hit", out _));
            if (spec.Template == "ranged_shot")
            {
                Assert.NotNull(atk.Muzzle);
            }
            foreach (var clip in spec.Clips.Values)
            {
                foreach (var rel in clip.FramePaths)
                {
                    Assert.True(File.Exists(Path.Combine(rootDir, "assets", "pixel", rel.Replace('/', Path.DirectorySeparatorChar))), $"missing {rel}");
                }
            }
        }
    }

    private static string FindRepoRootExt()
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
}
