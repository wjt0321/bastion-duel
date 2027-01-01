using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.8 tests (86.8.1–86.8.4): legacy 4-frame cast restoration without inCastTail
/// interception, paladin_cast basic-attack &amp; windup melee mapping, windup time-phase vs move-damped weight
/// separation, post-recover strike tail coverage, mortar/railgun follow-through + real pre-roll cycle,
/// hitstop-frozen attack phase, stride/IsMoving/run-speed/turn-flip calibration, ContentTopRatio over
/// actionSet and fixed air-death render layer + h06Q crash wreck hold through tick 52.
/// </summary>
public sealed class Iteration86ActionStateTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
    private static string RepoRoot => Directory.GetParent(TestData.DirectoryPath)!.FullName;

    private static string ReadSource(string relativePath) =>
        File.ReadAllText(Path.Combine(RepoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static JsonElement ManifestUnits()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "pixel", "manifest.json")));
        return doc.RootElement.GetProperty("units").Clone();
    }

    private static UnitActionSetSpec LoadManifestSpec(string uid) =>
        UnitActionSetSpec.FromJson(ManifestUnits().GetProperty(uid).GetProperty("actionSet"))!;

    private static ActionClipSpec Clip(int count, int contact, int recover, bool loop = false) =>
        new(Enumerable.Range(0, count).Select(i => $"units/test/action/f{i}.png").ToArray(),
            Enumerable.Repeat(1f, count).ToArray(),
            loop, contact, recover, null, null);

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
    public void CastTailSuppression_DoesNotBlockLegacyCastWindow_ButKeepsStrikeTailInvariant()
    {
        var spec = LoadManifestSpec("h07B"); // has legacy castFrames, actionSet has no `cast` clip
        Assert.False(spec.Clips.ContainsKey(ActionClipKeys.Cast));

        for (var t = 0f; t < 15f; t += 0.5f)
        {
            Assert.False(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, false, float.MaxValue, 13f, true, t, 15f));
            Assert.False(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, 200f, 13f, true, t, 15f));
        }

        // 85 invariant preserved: custom strike recovery tail still suppresses legacy attack_2 inside window.
        Assert.True(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, 10f, 13f, true, 2f, 15f));
        Assert.False(UnitActionSetPose.ShouldSuppressLegacyActionTail(null, true, 2f, 13f, false, 0f, 15f));
    }

    [Fact]
    public void LegacyCastFrames_All33Casters_PlayAllFourCastFramesEvenWhileMoving()
    {
        var units = ManifestUnits();
        var legacyCastOnlyIds = new List<string>();
        foreach (var prop in units.EnumerateObject())
        {
            var hasLegacyCast = prop.Value.TryGetProperty("castFrames", out var cf) &&
                                cf.ValueKind == JsonValueKind.Array &&
                                cf.GetArrayLength() > 0;
            var hasActionCast = prop.Value.TryGetProperty("actionSet", out var asEl) &&
                                asEl.TryGetProperty("clips", out var clipsEl) &&
                                clipsEl.TryGetProperty("cast", out _);
            if (hasLegacyCast && !hasActionCast)
            {
                legacyCastOnlyIds.Add(prop.Name);
            }
        }

        Assert.Equal(33, legacyCastOnlyIds.Count);

        var expectedFrames = new HashSet<int> { 0, 1, 2, 3 };
        foreach (var uid in legacyCastOnlyIds)
        {
            var spec = LoadManifestSpec(uid);
            var seen = new HashSet<int>();
            for (var t = 0f; t < 15f; t += 0.25f)
            {
                // IsMoving = true deliberately: cast must beat locomotion so moving casters don't just walk.
                var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
                {
                    HasCastEvent = true,
                    ElapsedSinceCastTicks = t,
                    HasLegacyCastFrames = true,
                    IsMoving = true,
                    MoveSpeed = 180f,
                    WindupT = 0.5f,
                    WindupProgress01 = 0.5f,
                });
                Assert.Equal(ActionClipKeys.Cast, d.ClipKey);
                Assert.Equal("Cast", d.ActionKindLabel);
                Assert.InRange(d.FrameIndex, 0, 3);
                seen.Add(d.FrameIndex);
            }

            Assert.True(seen.SetEquals(expectedFrames), $"{uid} cast frames = {string.Join(",", seen)}");
        }

        // Causal priority: newer attack strike beats older lingering cast window.
        var h07B = LoadManifestSpec("h07B");
        var newerAttack = UnitActionSetPose.EvaluatePose(InputOf(h07B) with
        {
            HasCastEvent = true,
            ElapsedSinceCastTicks = 8f,
            HasLegacyCastFrames = true,
            HasAttackEvent = true,
            ElapsedSinceAttackTicks = 1f,
        });
        Assert.NotEqual(ActionClipKeys.Cast, newerAttack.ClipKey);
    }

    [Fact]
    public void NonPaladinActionSetCast_PlaysFullOwnCastClipRatherThanLegacySubset()
    {
        var spec = new UnitActionSetSpec(
            1,
            "hd8_caster",
            false,
            false,
            new Dictionary<string, ActionClipSpec>(StringComparer.Ordinal)
            {
                [ActionClipKeys.Cast] = Clip(6, 3, 5),
                [ActionClipKeys.Move] = Clip(6, 0, 5, loop: true),
            });
        var seen = new HashSet<int>();
        for (var t = 0f; t < 15f; t += 0.2f)
        {
            var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                HasCastEvent = true,
                ElapsedSinceCastTicks = t,
                HasLegacyCastFrames = true,
                IsMoving = true,
            });
            Assert.Equal(ActionClipKeys.Cast, d.ClipKey);
            seen.Add(d.FrameIndex);
        }

        Assert.Equal(6, seen.Count);
    }

    [Fact]
    public void Paladin_BasicAttackAndWindupMapToMeleeFrames_SkillReleaseCoversFullWindow()
    {
        var spec = LoadManifestSpec("h03C");
        Assert.True(spec.Clips.TryGetValue(ActionClipKeys.Attack, out var palAtk));

        // Windup uses dedicated attack clip frames before contactIndex (ActionKindLabel stays None).
        var wind = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            WindupT = 0.4f,
            WindupProgress01 = 0.4f,
            HasLegacyAttackFrames = true,
        });
        Assert.Equal(ActionClipKeys.Attack, wind.ClipKey);
        Assert.True(wind.FrameIndex >= 0 && wind.FrameIndex < Math.Max(1, palAtk.ContactIndex), $"wind frame {wind.FrameIndex}, ci {palAtk.ContactIndex}");
        Assert.Equal("None", wind.ActionKindLabel);

        // Basic attack uses the dedicated 7-frame swing window: hold at contactIndex for 2.6 ticks, then weighted follow-through.
        // With 19-tick window recoverSpan = max(4, 19*0.8) = 15.2 so active swing span ends at 17.8 ticks.
        var seenStrike = new HashSet<int>();
        for (var t = 0f; t < 17.5f; t += 0.25f)
        {
            var s = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                AttackWindowTicks = 19,
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = t,
                HasLegacyAttackFrames = true,
                IsMoving = true,
                MoveSpeed = 220f,
            });
            Assert.Equal(ActionClipKeys.Attack, s.ClipKey);
            Assert.Equal("Attack", s.ActionKindLabel);
            Assert.True(s.SuppressStrikeBodyMotion);
            Assert.True(s.FrameIndex >= 0 && s.FrameIndex < palAtk.FrameCount);
            if (t < 2.6f)
            {
                Assert.Equal(palAtk.ContactIndex, s.FrameIndex);
            }
            seenStrike.Add(s.FrameIndex);
        }

        Assert.Contains(palAtk.ContactIndex, seenStrike);
        Assert.True(seenStrike.Count >= 2, $"paladin attack frames = {string.Join(",", seenStrike)}");
        Assert.All(seenStrike, idx => Assert.InRange(idx, palAtk.ContactIndex, palAtk.FrameCount - 1));

        // Tail beyond recoverSpan falls through to locomotion instead of holding a frozen strike pose.
        var tail = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            AttackWindowTicks = 19,
            HasAttackEvent = true,
            ElapsedSinceAttackTicks = 18.5f,
            HasLegacyAttackFrames = true,
            IsMoving = true,
            MoveSpeed = 220f,
        });
        Assert.Equal(ActionClipKeys.Move, tail.ClipKey);

        // Skill release never replays glow (0..ci-1) and covers all 15 cast ticks without the old 10.8..15 null gap.
        for (var t = 0f; t < 15f; t += 0.25f)
        {
            var c = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                HasCastEvent = true,
                ElapsedSinceCastTicks = t,
                HasLegacyCastFrames = true,
                HasLegacyAttackFrames = true,
            });
            Assert.Equal(ActionClipKeys.Cast, c.ClipKey);
            Assert.True(c.FrameIndex >= spec.Clips[ActionClipKeys.Cast].ContactIndex);
        }

        // Newer basic attack beats lingering skill afterglow; newer skill beats older attack.
        var newerAtk = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            HasAttackEvent = true,
            ElapsedSinceAttackTicks = 1f,
            HasLegacyAttackFrames = true,
            HasCastEvent = true,
            ElapsedSinceCastTicks = 8f,
        });
        Assert.Equal(ActionClipKeys.Attack, newerAtk.ClipKey);
        var newerCast = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            HasAttackEvent = true,
            ElapsedSinceAttackTicks = 5f,
            HasLegacyAttackFrames = true,
            HasCastEvent = true,
            ElapsedSinceCastTicks = 2f,
        });
        Assert.Equal(ActionClipKeys.Cast, newerCast.ClipKey);
    }

    [Fact]
    public void WindupProgress_UsesPureTimePhaseWhileMoveOnlyDampsBodyBlend()
    {
        var dampedStill = UnitAnimationTiming.ComputeWindupBlend(1, 0.5f, 0, false, false, 0f, true, out var progressStill);
        var dampedMove = UnitAnimationTiming.ComputeWindupBlend(1, 0.5f, 0, false, false, 0.7f, true, out var progressMove);
        Assert.True(dampedMove < dampedStill && dampedMove > 0f);
        Assert.Equal(progressStill, progressMove, 5);
        Assert.Equal(0.875f, progressMove, 4); // remaining = 1 - 0.5 = 0.5 -> 1 - 0.5/4 = 0.875

        var spec = new UnitActionSetSpec(
            1,
            "test_wind",
            false,
            false,
            new Dictionary<string, ActionClipSpec>(StringComparer.Ordinal)
            {
                [ActionClipKeys.AttackWindup] = Clip(4, 3, 3),
                [ActionClipKeys.Move] = Clip(6, 0, 5, loop: true),
            });

        // Heavy movement damps WindupT below the old 0.06 gate, yet pure progress 0.9 must select the last windup frame.
        var movingW = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            WindupT = 0.02f,
            WindupProgress01 = 0.9f,
            IsMoving = true,
        });
        Assert.Equal(ActionClipKeys.AttackWindup, movingW.ClipKey);
        Assert.Equal(3, movingW.FrameIndex);

        // Selected ratio follows WindupProgress01 (0.8 -> last frame), never the damped WindupT (0.15 -> frame 0).
        var ratioDriven = UnitActionSetPose.EvaluatePose(InputOf(spec) with
        {
            WindupT = 0.15f,
            WindupProgress01 = 0.8f,
        });
        Assert.Equal(UnitActionSetLogic.SelectProgressFrame(spec.Clips[ActionClipKeys.AttackWindup], 0.8f), ratioDriven.FrameIndex);

        // Callers that only pass WindupT keep exact 85 behavior.
        var legacyCaller = UnitActionSetPose.EvaluatePose(InputOf(spec) with { WindupT = 0.1f });
        Assert.Equal(UnitActionSetLogic.SelectProgressFrame(spec.Clips[ActionClipKeys.AttackWindup], 0.1f), legacyCaller.FrameIndex);
    }

    [Fact]
    public void StrikeTail_PostRecoverFinalFramesAreReachableForPoseDrivenTemplates()
    {
        var expectedCases = new (string Uid, string ClipKey)[]
        {
            ("hfoo", ActionClipKeys.Attack),
            ("hrif", ActionClipKeys.AttackGround),
            ("hrif", ActionClipKeys.AttackAir),
            ("h06Q", ActionClipKeys.AttackGround),
            ("h06Q", ActionClipKeys.AttackAir),
        };
        foreach (var (uid, clipKey) in expectedCases)
        {
            var spec = LoadManifestSpec(uid);
            var clip = spec.Clips[clipKey];
            Assert.True(clip.RecoverIndex < clip.FrameCount - 1, $"{uid}.{clipKey} must have post-recover tail frames to test");
            var targetIsAir = clipKey == ActionClipKeys.AttackAir;
            var seen = new HashSet<int>();
            for (var t = 0f; t < 19f; t += 0.1f)
            {
                var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
                {
                    AttackWindowTicks = 19,
                    HasAttackEvent = true,
                    ElapsedSinceAttackTicks = t,
                    TargetIsAir = targetIsAir,
                });
                if (d.ClipKey == clipKey)
                {
                    seen.Add(d.FrameIndex);
                }
            }

            Assert.Contains(clip.ContactIndex, seen);
            Assert.True(seen.Contains(clip.FrameCount - 1), $"{uid}.{clipKey} missing last tail frame {clip.FrameCount - 1}, saw {string.Join("/", seen.OrderBy(x => x))}");
        }
    }

    [Fact]
    public void MortarAndRailgun_FullCooldownCycleRunsPreRollAndLongerFollowThrough_WithoutStealingMarch()
    {
        foreach (var uid in new[] { "hmtm", "h01H" })
        {
            var spec = LoadManifestSpec(uid);
            var attack = spec.Clips[ActionClipKeys.Attack];
            var windowTicks = UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(35.0 / 25.0, 0.55);

            // Simulate one full 35-tick cooldown cycle after the first shot (HasAttackEvent stays true forever).
            var preRollSeen = new HashSet<int>();
            for (var elapsed = 0f; elapsed < 35f; elapsed += 0.25f)
            {
                var remaining = 35f - elapsed;
                var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
                {
                    AttackWindowTicks = windowTicks,
                    HasAttackEvent = true,
                    ElapsedSinceAttackTicks = elapsed,
                    RemainingCooldownTicks = remaining,
                    IsMoving = false,
                });
                if (d.ClipKey == ActionClipKeys.Attack && d.ActionKindLabel == "None")
                {
                    Assert.InRange(d.FrameIndex, 0, attack.ContactIndex - 1);
                    Assert.Null(d.Muzzle);
                    preRollSeen.Add(d.FrameIndex);
                }
            }

            Assert.True(preRollSeen.Count > 0, $"{uid} pre-roll never triggered in continuous engagement");
            Assert.Contains(0, preRollSeen);

            // Follow-through extends past the old hard-coded 10.4-tick cutoff (2.4 hold + >8 recover).
            var lateFollow = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                AttackWindowTicks = windowTicks,
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = 11.5f,
                RemainingCooldownTicks = 35f - 11.5f,
                IsMoving = false,
            });
            Assert.Equal(ActionClipKeys.Attack, lateFollow.ClipKey);
            Assert.Equal("Attack", lateFollow.ActionKindLabel);

            // Post-recover tail frames (e.g. hmtm attack_7 with ri=6, N=8) are reachable inside follow-through.
            if (attack.RecoverIndex < attack.FrameCount - 1)
            {
                var cycleFrames = new HashSet<int>();
                for (var t = 0f; t < 18f; t += 0.2f)
                {
                    var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
                    {
                        AttackWindowTicks = windowTicks,
                        HasAttackEvent = true,
                        ElapsedSinceAttackTicks = t,
                        RemainingCooldownTicks = 35f - t,
                    });
                    if (d.ClipKey == ActionClipKeys.Attack && d.ActionKindLabel == "Attack")
                    {
                        cycleFrames.Add(d.FrameIndex);
                    }
                }

                Assert.Contains(attack.FrameCount - 1, cycleFrames);
            }

            // 85 contract preserved: marching with ready weapon -> move; marching past follow-through during reload -> move.
            var readyMarch = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                AttackWindowTicks = windowTicks,
                IsMoving = true,
                MoveSpeed = 220f,
                HasAttackEvent = false,
                RemainingCooldownTicks = 0f,
            });
            Assert.Equal(ActionClipKeys.Move, readyMarch.ClipKey);

            var reloadMarch = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                AttackWindowTicks = windowTicks,
                IsMoving = true,
                MoveSpeed = 220f,
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = 20f,
                RemainingCooldownTicks = 10f,
            });
            Assert.Equal(ActionClipKeys.Move, reloadMarch.ClipKey);
        }
    }

    [Fact]
    public void HitstopFreeze_FreezesCustomAttackPoseThenResumesWithoutPhaseJump()
    {
        var spec = LoadManifestSpec("h03B");
        const float window = 13f;
        const float freeze = 2.0f;
        var freezeStart = window * UnitAnimationTiming.AttackContactFreezeRatio;

        var frozenPoses = new HashSet<(string? Clip, int Frame)>();
        (string? Clip, int Frame)? lastFrozen = null;
        (string? Clip, int Frame)? afterFreezeEarly = null;
        (string? Clip, int Frame)? afterFreezeLate = null;
        for (var raw = 0f; raw < window + freeze + 1f; raw += 0.1f)
        {
            var effectiveElapsed = UnitAnimationTiming.ApplyHitstopFreeze(raw, freeze, freezeStart);
            var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
            {
                AttackWindowTicks = 13,
                HasAttackEvent = true,
                ElapsedSinceAttackTicks = effectiveElapsed,
            });
            var cur = (d.ClipKey, d.FrameIndex);
            if (raw >= freezeStart && raw < freezeStart + freeze)
            {
                frozenPoses.Add(cur);
                lastFrozen = cur;
            }
            else if (raw >= freezeStart + freeze + 3f && afterFreezeEarly is null)
            {
                afterFreezeEarly = cur;
            }
            else if (raw >= freezeStart + freeze + 9f && afterFreezeLate is null)
            {
                afterFreezeLate = cur;
            }
        }

        Assert.Single(frozenPoses);
        Assert.NotNull(lastFrozen);
        Assert.NotEqual(lastFrozen, afterFreezeLate);
        _ = afterFreezeEarly;

        var src = ReadSource("src/CastleGame/BattleView.cs");
        var start = src.IndexOf("private ActionSamplePoseDecision EvaluateSamplePoseForUnit(", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = src.IndexOf("\n    private ", start + 10, StringComparison.Ordinal);
        var body = src[start..end];
        Assert.Contains("ApplyHitstopFreeze(", body);
        Assert.Contains("_attackFreezeTicksByAttackFxId.GetValueOrDefault(poseAtkEv.EventId)", body);
    }

    [Fact]
    public void StrideMoveThresholdTurnFlipAndContentTop_ConstantsAndSourceContracts()
    {
        Assert.InRange(UnitAnimationTiming.GroundStrideSpeedFactor, 0.12f, 0.16f);
        Assert.Equal(42f, UnitAnimationTiming.ComputeGroundStride(300f), 3);
        Assert.Equal(34f, UnitAnimationTiming.ComputeGroundStride(100f), 3);
        Assert.Equal(68f, UnitAnimationTiming.ComputeGroundStride(600f), 3);

        // Shared move threshold: ground walk frame holds a stride pose above threshold and returns stance 0 below it.
        const float threshold = UnitAnimationTiming.MoveBlendActiveThreshold;
        Assert.Equal(1, UnitAnimationTiming.ComputeGroundWalkFrame(25f, 40f, 4, threshold + 0.01f));
        Assert.Equal(0, UnitAnimationTiming.ComputeGroundWalkFrame(25f, 40f, 4, threshold - 0.01f));

        Assert.True(UnitAnimationTiming.TurnFlipInitialScale >= 0.75f && UnitAnimationTiming.TurnFlipInitialScale < 1f);
        Assert.True(UnitAnimationTiming.TurnFlipRecoveryPerSecond > 9.5f);

        var view = ReadSource("src/CastleGame/BattleView.cs");
        Assert.DoesNotContain("MoveSpeed * 0.22f", view);
        Assert.DoesNotContain("_unitTurnFlipScale[id] = 0.36f", view);
        Assert.Contains("UnitAnimationTiming.ComputeGroundStride(", view);
        Assert.Contains("MoveSpeed: (float)sim.GetCurrentMoveSpeedPerSecond(unit)", view);
        Assert.Contains("smoothMoveBlend > UnitAnimationTiming.MoveBlendActiveThreshold", view);
        Assert.DoesNotContain("continuousTick - ghost.StartTick < 14f", view);
        Assert.DoesNotContain("elapsedTicks >= 24f", view);
        Assert.DoesNotContain("!ghost.IsFlying || elapsedTicks >= 12f", view);

        var lib = ReadSource("src/CastleGame/PixelArtLibrary.cs");
        Assert.Contains("LoadFramePaths(rootDir, kv.Value.FramePaths, out var clipTopRatio)", lib);
        Assert.Contains("Math.Min(castTop, actionMinTopRatio)", lib);
    }

    [Fact]
    public void CoreCurrentMoveSpeed_MatchesActualDisplacementAndIncludesVenomSlow()
    {
        var slice = Production.GetRaceSlice("人類");
        var sim = new BattleSimulation(Production.WithSlice(slice), seed: 8618, enableAi: false,
            enableTechMode: false, enableNuclearMode: false, playerRace: "人類", enemyRace: "人類");
        var def = Production.GetUnit("hfoo");
        var unit = new UnitState(990001, FactionId.Player, def, BattleLane.Single, 800, BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            SpawnProtectionTicksRemaining = 0,
        };
        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);

        var x0 = unit.X;
        for (var i = 0; i < 10; i++)
        {
            sim.Step();
        }

        var avgSpeedPerSec = (unit.X - x0) * 25.0 / 10.0;
        Assert.Equal(avgSpeedPerSec, sim.GetCurrentMoveSpeedPerSecond(unit), 1);

        unit.VenomTicksRemaining = 30;
        unit.VenomMoveSpeedFactor = 0.5;
        Assert.Equal(sim.GetCurrentMoveSpeedPerSecond(unit) * 2.0, unit.EffectiveMoveSpeed, 1);
    }

    [Fact]
    public void BansheeCast_RunsInUndeadRaceMatchAndDrivesLegacyCast_AndIsSilentWithoutUndeadSlice()
    {
        (int DrivesCastEvents, HashSet<int> CastFrames) RunScenario(string race)
        {
            var slice = Production.GetRaceSlice(race);
            var sim = new BattleSimulation(Production.WithSlice(slice), seed: 8619, enableAi: false,
                enableTechMode: false, enableNuclearMode: false, playerRace: race, enemyRace: race);
            var spec = LoadManifestSpec("u001");
            UnitState AddUnit(FactionId owner, string id, long iid, double x)
            {
                var u = new UnitState(iid, owner, Production.GetUnit(id), BattleLane.Single, x,
                    BattleGeometry.LaneCenterY(BattleLane.Single)) { SpawnProtectionTicksRemaining = 0 };
                ((List<UnitState>)typeof(BattleSimulation)
                    .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(sim)!).Add(u);
                return u;
            }

            var caster = AddUnit(FactionId.Player, "u001", 880001, 1200);
            for (var k = 0; k < 3; k++)
            {
                var dummy = AddUnit(FactionId.Enemy, "hfoo", 880100 + k, 1380 + k * 45);
                dummy.StunTicksRemaining = 100000; // stationary slow targets so caster can land A01M
            }

            var lastCastTick = -100000L;
            var drivesEvents = 0;
            var seenFrames = new HashSet<int>();
            for (var t = 0; t < 320; t++)
            {
                sim.Step();
                foreach (var fx in sim.RecentAbilityFx)
                {
                    if (fx.SourceInstanceId == caster.InstanceId && fx.DrivesCastAnimation && fx.Tick > lastCastTick)
                    {
                        lastCastTick = fx.Tick;
                        drivesEvents++;
                    }
                }

                var hasCast = lastCastTick > -1000;
                var elapsed = hasCast ? sim.Tick - lastCastTick : float.MaxValue;
                var d = UnitActionSetPose.EvaluatePose(InputOf(spec) with
                {
                    HasCastEvent = hasCast,
                    ElapsedSinceCastTicks = elapsed,
                    HasLegacyCastFrames = true,
                    IsMoving = true,
                    MoveSpeed = 215f,
                });
                if (d.ClipKey == ActionClipKeys.Cast)
                {
                    seenFrames.Add(d.FrameIndex);
                }
            }

            return (drivesEvents, seenFrames);
        }

        // True undead match: Core slow_cast rule emits DrivesCastAnimation events and pose state machine plays all 4 frames.
        var undead = RunScenario("不死");
        Assert.True(undead.DrivesCastEvents > 0, "banshee A01M should fire in a real undead-race match");
        Assert.True(undead.CastFrames.SetEquals(new HashSet<int> { 0, 1, 2, 3 }),
            $"banshee cast frames = {string.Join(",", undead.CastFrames)}");

        // Non-undead race slices (like showcase's fixed Human vs Machine): UndeadActiveRules() is null by Core design,
        // so no DrivesCastAnimation event is emitted — proving the showcase's missing u001.cast is race-slice scoping, not view suppression.
        var human = RunScenario("人類");
        Assert.Equal(0, human.DrivesCastEvents);
        Assert.Empty(human.CastFrames);
    }
}
