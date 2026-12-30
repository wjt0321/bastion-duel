using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 82 batch-5 listening-fix regressions: voice slots must be released when a clip finishes
/// naturally (zombie slots used to lock maxVoices after the first few hits), BGM default curve must not
/// amplify the slider above unity, and pool stealing must never kill an old voice and drop the new one.
/// Simulation uses string cue ids so BastionCore.Tests stays free of the Godot-dependent AudioEngine type.
/// </summary>
public sealed class Iteration82VoiceLifecycleTests
{
    private const string MeleeHitCue = "MeleeHit";
    private const string RangedShotCue = "RangedShot";
    private const string BuildCue = "Build";

    private sealed class SimSlot
    {
        public bool InUse;
        public bool IsRetiring;
        public bool Playing;
        public string Cue = string.Empty;
        public int Priority;
        public float RetireRemaining;
        public ulong StartedMs;
        public float ClipRemaining;
    }

    private sealed class SimPending
    {
        public string Cue = string.Empty;
        public int Priority;
        public int MaxVoices;
        public bool IsRoutineCombat;
        public float RemainingSeconds;
        public int RetryCount;
    }

    [Fact]
    public void VoicePredicates_ExhaustiveTruthTableAndMutualExclusion()
    {
        foreach (var inUse in new[] { false, true })
        foreach (var isRetiring in new[] { false, true })
        foreach (var playing in new[] { false, true })
        {
            var release = AudioMixingMath.ShouldReleaseVoice(inUse, isRetiring, playing);
            var active = AudioMixingMath.CountsAsActiveVoice(inUse, isRetiring, playing);
            Assert.Equal(inUse && !isRetiring && !playing, release);
            Assert.Equal(inUse && !isRetiring && playing, active);
            Assert.False(release && active, "release and active predicates must be mutually exclusive");
        }

        // The exact regression shape: natural playback ended, InUse flag still true (pre-fix zombie).
        Assert.True(AudioMixingMath.ShouldReleaseVoice(inUse: true, isRetiring: false, playerPlaying: false));
        Assert.False(AudioMixingMath.CountsAsActiveVoice(inUse: true, isRetiring: false, playerPlaying: false));
        // Retiring slots must never be swept or reused mid-fade.
        Assert.False(AudioMixingMath.ShouldReleaseVoice(inUse: false, isRetiring: true, playerPlaying: true));
        Assert.False(AudioMixingMath.CountsAsActiveVoice(inUse: false, isRetiring: true, playerPlaying: true));
    }

    [Fact]
    public void BgmGainCurve_NeverAmplifiesAboveUnityAndLowersDefaultLevel()
    {
        Assert.Equal(0f, AudioMixingMath.ComputeBgmGainFromVolume(0f));
        Assert.Equal(0f, AudioMixingMath.ComputeBgmGainFromVolume(-0.25f));
        Assert.Equal(0f, AudioMixingMath.ComputeBgmGainFromVolume(0.0005f));

        var softDefault = AudioMixingMath.ComputeBgmGainFromVolume(0.35f);
        Assert.InRange(softDefault, 0.55f, 0.57f);
        Assert.True(20f * MathF.Log10(softDefault) < -4.8f, "default BGM bus gain should sit near -5 dB, not -1.5 dB");

        Assert.InRange(AudioMixingMath.ComputeBgmGainFromVolume(0.65f), 0.78f, 0.80f);
        Assert.InRange(AudioMixingMath.ComputeBgmGainFromVolume(0.80f), 0.88f, 0.89f);
        Assert.Equal(1f, AudioMixingMath.ComputeBgmGainFromVolume(1f), 5);

        var prev = 0f;
        for (var i = 1; i <= 100; i++)
        {
            var v = i / 100f;
            var g = AudioMixingMath.ComputeBgmGainFromVolume(v);
            Assert.InRange(g, 0.01f, 1.0f);
            Assert.True(g >= prev - 1e-6f, $"BGM gain curve must be monotonic at {v}");
            prev = g;
        }
    }

    [Fact]
    public void PoolSimulation_SixtySecondsHeavyBattleNeverStarvesMeleeOrLeaksSlots()
    {
        const int poolSize = 20;
        const int reservedSlots = 2;
        const int reservedMinPriority = 4;
        const float dt = 0.016f;
        var slots = Enumerable.Range(0, poolSize).Select(_ => new SimSlot()).ToList();
        var pending = new List<SimPending>();

        // Production batch-5 manifest parameters for these cues.
        const int meleeMaxVoices = 8;
        const int meleePriority = 3;
        const int rangedMaxVoices = 8;
        const int rangedPriority = 3;

        ulong nowMs = 0;
        var meleeStartedPerSecond = new int[60];

        void Release(SimSlot s)
        {
            if (s.IsRetiring)
            {
                return;
            }

            s.InUse = false;
            s.Playing = false;
        }

        void Retire(SimSlot s)
        {
            s.InUse = false;
            s.IsRetiring = true;
            s.RetireRemaining = AudioMixingMath.RetireFadeSeconds;
        }

        SimSlot? FindFreeSlot() => slots.FirstOrDefault(s => !s.InUse && !s.IsRetiring);

        bool RequestOnce(string cue, int priority, int maxVoices, bool isRoutineCombat, out bool retryLater)
        {
            retryLater = false;
            foreach (var s in slots)
            {
                if (AudioMixingMath.ShouldReleaseVoice(s.InUse, s.IsRetiring, s.Playing))
                {
                    Release(s);
                }
            }

            var active = slots.Where(s => AudioMixingMath.CountsAsActiveVoice(s.InUse, s.IsRetiring, s.Playing)).ToList();
            var sameCue = active.Count(v => v.Cue == cue);
            if (sameCue >= maxVoices && isRoutineCombat)
            {
                return false;
            }

            var candidates = active.Select(v => new AudioMixingMath.VoiceCandidate(v.Priority, v.StartedMs)).ToList();
            var decision = AudioMixingMath.DecideVoiceAllocation(candidates, poolSize, reservedSlots, priority, reservedMinPriority);
            if (!decision.CanPlay)
            {
                return false;
            }

            var free = FindFreeSlot();
            if (free is not null)
            {
                if (sameCue >= maxVoices)
                {
                    var oldestSame = active.Where(v => v.Cue == cue).OrderBy(v => v.StartedMs).First();
                    Retire(oldestSame);
                }

                free.InUse = true;
                free.IsRetiring = false;
                free.Playing = true;
                free.Cue = cue;
                free.Priority = priority;
                free.StartedMs = nowMs;
                free.ClipRemaining = cue == MeleeHitCue ? 0.24f : 0.32f;
                if (cue == MeleeHitCue)
                {
                    meleeStartedPerSecond[Math.Min(59, (int)(nowMs / 1000))]++;
                }
                return true;
            }

            if (decision.VictimIndex >= 0 && decision.VictimIndex < active.Count)
            {
                Retire(active[decision.VictimIndex]);
            }

            retryLater = true;
            return false;
        }

        void EnqueueRetry(string cue, int priority, int maxVoices, bool isRoutineCombat)
        {
            if (pending.Count >= 64)
            {
                return;
            }

            pending.Add(new SimPending
            {
                Cue = cue,
                Priority = priority,
                MaxVoices = maxVoices,
                IsRoutineCombat = isRoutineCombat,
                RemainingSeconds = AudioMixingMath.RetireFadeSeconds + 0.015f,
                RetryCount = 1,
            });
        }

        var ticks = (int)(62f / dt);
        for (var tick = 0; tick < ticks; tick++)
        {
            nowMs = (ulong)(tick * dt * 1000f);

            // Advance natural playback and retiring fades.
            foreach (var s in slots)
            {
                if (s.IsRetiring)
                {
                    s.RetireRemaining -= dt;
                    if (s.RetireRemaining <= 0f)
                    {
                        s.Playing = false;
                        s.IsRetiring = false;
                        s.RetireRemaining = 0f;
                        s.InUse = false;
                    }

                    continue;
                }

                if (s.InUse && s.Playing)
                {
                    s.ClipRemaining -= dt;
                    if (s.ClipRemaining <= 0f)
                    {
                        s.Playing = false;
                        // InUse intentionally left true here — release MUST come from Finished callback or frame sweep.
                        if (AudioMixingMath.ShouldReleaseVoice(s.InUse, s.IsRetiring, s.Playing))
                        {
                            Release(s);
                        }
                    }
                }
            }

            // Advance pending retry queue.
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                p.RemainingSeconds -= dt;
                if (p.RemainingSeconds > 0f)
                {
                    continue;
                }

                RequestOnce(p.Cue, p.Priority, p.MaxVoices, p.IsRoutineCombat, out var retryLater);
                if (retryLater && p.RetryCount < 4)
                {
                    p.RetryCount++;
                    p.RemainingSeconds = AudioMixingMath.RetireFadeSeconds + 0.015f;
                    continue;
                }

                pending.RemoveAt(i);
            }

            if (nowMs < 60000)
            {
                // Heavy battle: ~20 melee req/s in bursts, ~12 ranged req/s, plus low-priority (priority 1) noise.
                if (tick % 50 == 0)
                {
                    for (var k = 0; k < 16; k++)
                    {
                        RequestOnce(MeleeHitCue, meleePriority, meleeMaxVoices, isRoutineCombat: false, out var rl);
                        if (rl)
                        {
                            EnqueueRetry(MeleeHitCue, meleePriority, meleeMaxVoices, false);
                        }
                    }
                }

                if (tick % 83 == 0)
                {
                    for (var k = 0; k < 12; k++)
                    {
                        RequestOnce(RangedShotCue, rangedPriority, rangedMaxVoices, isRoutineCombat: false, out var rl);
                        if (rl)
                        {
                            EnqueueRetry(RangedShotCue, rangedPriority, rangedMaxVoices, false);
                        }
                    }
                }

                if (tick % 40 == 0)
                {
                    RequestOnce(BuildCue, 1, 4, isRoutineCombat: false, out var rl);
                    if (rl)
                    {
                        EnqueueRetry(BuildCue, 1, 4, false);
                    }
                }
            }

            // Per-frame invariants:
            foreach (var s in slots)
            {
                Assert.False(s.IsRetiring && s.InUse, "retiring slot must not hold InUse=true");
                Assert.False(s.InUse && !s.Playing, "after frame sweep no zombie InUse slot may survive a frame");
                Assert.False(!s.InUse && s.Playing && !s.IsRetiring, "no orphan playback outside pool bookkeeping");
            }

            foreach (var group in slots.Where(s => AudioMixingMath.CountsAsActiveVoice(s.InUse, s.IsRetiring, s.Playing)).GroupBy(s => s.Cue))
            {
                var cap = group.Key switch
                {
                    MeleeHitCue => meleeMaxVoices,
                    RangedShotCue => rangedMaxVoices,
                    BuildCue => 4,
                    _ => poolSize,
                };
                Assert.True(group.Count() <= cap, $"{group.Key} active {group.Count()} exceeds maxVoices {cap}");
            }
        }

        // During all 60 seconds of heavy pressure, melee impacts must keep sounding every second (pre-fix dropped to 0).
        for (var sec = 0; sec < 60; sec++)
        {
            Assert.True(meleeStartedPerSecond[sec] >= 3, $"melee starved at second {sec}: started={meleeStartedPerSecond[sec]}");
        }

        Assert.True(meleeStartedPerSecond.Sum() > 300, "expected sustained melee playback across the whole minute");
        Assert.All(slots, s => Assert.False(s.InUse || s.IsRetiring || s.Playing));
        Assert.Empty(pending);
    }

    [Fact]
    public void DecideVoiceAllocation_PreservesStrictPriorityRulesForRetryPath()
    {
        // Full pool of equal priority 3: equal priority must never steal from each other.
        var fullActive = Enumerable.Range(0, 20)
            .Select(i => new AudioMixingMath.VoiceCandidate(3, (ulong)(1000 + i)))
            .ToList();
        var equalDecision = AudioMixingMath.DecideVoiceAllocation(fullActive, poolSize: 20, reservedSlots: 2, newPriority: 3, reservedMinPriority: 4);
        Assert.False(equalDecision.CanPlay);
        Assert.Equal(-1, equalDecision.VictimIndex);

        // Priority 3 stealing a lone priority 1 voice in a full pool picks that exact victim index
        // (AudioEngine candidates list is strictly index-aligned with activeVoices now).
        var mixed = new List<AudioMixingMath.VoiceCandidate>();
        for (var i = 0; i < 19; i++)
        {
            mixed.Add(new AudioMixingMath.VoiceCandidate(3, (ulong)(2000 + i)));
        }
        mixed.Add(new AudioMixingMath.VoiceCandidate(1, 500));
        var steal = AudioMixingMath.DecideVoiceAllocation(mixed, poolSize: 20, reservedSlots: 2, newPriority: 3, reservedMinPriority: 4);
        Assert.True(steal.CanPlay);
        Assert.Equal(19, steal.VictimIndex);
    }

    [Fact]
    public void SmoothstepFade_ZeroSlopeAtEntryAndExitForColdStartBgm()
    {
        Assert.Equal(0f, AudioMixingMath.ComputeSmoothstep01(-0.5));
        Assert.Equal(0f, AudioMixingMath.ComputeSmoothstep01(0.0));
        Assert.Equal(0.5f, AudioMixingMath.ComputeSmoothstep01(0.5), 5);
        Assert.Equal(1f, AudioMixingMath.ComputeSmoothstep01(1.0), 5);
        Assert.Equal(1f, AudioMixingMath.ComputeSmoothstep01(2.0));

        // Zero entry slope (quadratic start) unlike linear/sine ramp: at u=0.0625 (0.1s into 1.6s fade)
        // gain is < 1.5% (-36 dB), so a musical phrase swells in gently instead of surging immediately.
        var early = AudioMixingMath.ComputeSmoothstep01(0.1 / 1.6);
        Assert.InRange(early, 0.005f, 0.015f);

        var prev = 0f;
        for (var i = 1; i <= 100; i++)
        {
            var g = AudioMixingMath.ComputeSmoothstep01(i / 100.0);
            Assert.InRange(g, 0f, 1f);
            Assert.True(g >= prev - 1e-6f);
            prev = g;
        }

        // Symmetric ease-out to target (zero slope near u=1 too).
        Assert.Equal(1f - AudioMixingMath.ComputeSmoothstep01(0.25), AudioMixingMath.ComputeSmoothstep01(0.75), 5);
    }
}
