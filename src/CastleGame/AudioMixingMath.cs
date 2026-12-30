using System;
using System.Collections.Generic;

namespace BastionDuel.Game;

/// <summary>
/// Pure, Godot-free mixing math for iteration 82 (M1/M3/M4/M5/M7):
/// equal-power crossfade, dB gain mapping &amp; smooth volume ramps, game-clock delayed
/// SFX timers, smooth duck envelopes, 7-step pan buckets, zone cooldown buckets and
/// voice pool stealing rules with protected UI/alert reserve slots.
/// Linked into BastionCore.Tests for black-box unit coverage of AudioEngine rules.
/// </summary>
public static class AudioMixingMath
{
    public const int PanBusCount = 7;
    /// <summary>Retire fade used on voice stealing (within the 25–35 ms window; never reused mid-fade).</summary>
    public const float RetireFadeSeconds = 0.03f;
    /// <summary>Retire fade used by ResetBattleAudio (all active SFX reach silence within 40 ms).</summary>
    public const float ResetFadeSeconds = 0.04f;
    public static readonly float[] PanBusValues = { -0.6f, -0.4f, -0.2f, 0f, 0.2f, 0.4f, 0.6f };

    /// <summary>Equal-power crossfade gains: gainA = sqrt(1-t), gainB = sqrt(t); gainA² + gainB² == 1.</summary>
    public static void ComputeEqualPowerGains(double progress, out float gainA, out float gainB)
    {
        var t = Math.Clamp(progress, 0.0, 1.0);
        gainA = MathF.Sqrt((float)(1.0 - t));
        gainB = MathF.Sqrt((float)t);
    }

    /// <summary>
    /// Maps user BGM slider to linear bus gain (before track gain &amp; duck). Pure power curve, never boosts above 1.0:
    /// Soft default 0.35 -&gt; ~0.56 (-5.0 dB, keeps BGM around -23 LUFS so impacts cut through);
    /// Legacy 0.65 -&gt; ~0.79 (-2.0 dB); Standard 0.80 -&gt; ~0.89 (-1.1 dB); Max 1.0 -&gt; 1.0 (0 dB).
    /// </summary>
    public static float ComputeBgmGainFromVolume(float volume)
    {
        if (volume <= 0.001f)
        {
            return 0f;
        }

        return Math.Clamp(MathF.Pow(Math.Clamp(volume, 0f, 1f), 0.55f), 0.01f, 1f);
    }

    /// <summary>
    /// Maps user SFX slider to linear bus gain: default 0.70 -&gt; 1.0 (0 dB, assets are mastered to target).
    /// </summary>
    public static float ComputeSfxGainFromVolume(float volume)
    {
        if (volume <= 0.001f)
        {
            return 0f;
        }

        return Math.Clamp(volume / 0.70f, 0.01f, 1.6f);
    }

    public static float LinearToDb(float linear) =>
        linear <= 0.0001f ? -80f : Math.Clamp(20f * MathF.Log10(linear), -80f, 6f);

    /// <summary>
    /// Smooth exponential approach toward target dB over ~rampSeconds (150 ms default reaches 95%).
    /// </summary>
    public static float StepVolumeDb(float currentDb, float targetDb, double deltaSeconds, double rampSeconds = 0.15)
    {
        if (deltaSeconds <= 0.0)
        {
            return currentDb;
        }

        if (rampSeconds <= 0.001)
        {
            return targetDb;
        }

        var tau = rampSeconds / 3.0;
        var alpha = 1.0 - Math.Exp(-deltaSeconds / tau);
        var next = currentDb + (float)((targetDb - currentDb) * alpha);
        return Math.Abs(next - targetDb) < 0.03f ? targetDb : next;
    }

    /// <summary>
    /// Advances a delayed-SFX timer in game seconds: paused freezes it; 1.5x/2x speed shortens real wait.
    /// Returns remaining game seconds (0 means due now).
    /// </summary>
    public static float AdvancePendingGameSeconds(
        float remainingGameSeconds,
        double frameDeltaSeconds,
        float timeScale,
        bool paused)
    {
        if (remainingGameSeconds <= 0f || paused || frameDeltaSeconds <= 0.0)
        {
            return Math.Max(0f, remainingGameSeconds);
        }

        var consumed = (float)(frameDeltaSeconds * Math.Clamp(timeScale, 0.0f, 8.0));
        return Math.Max(0f, remainingGameSeconds - consumed);
    }

    /// <summary>Smoothstep 3t² - 2t³ on [0, 1] (zero slope at both ends).</summary>
    public static float SmoothStep01(double t)
    {
        var x = Math.Clamp(t, 0.0, 1.0);
        return (float)(x * x * (3.0 - 2.0 * x));
    }

    /// <summary>
    /// Smooth duck envelope: attacks from startDb to targetDb over attackSeconds, holds, then
    /// releases to 0 over releaseSeconds. Never jumps in a single frame.
    /// </summary>
    public static float ComputeDuckEnvelopeDb(
        double elapsedSeconds,
        float startDb,
        float targetDb,
        double attackSeconds,
        double holdSeconds,
        double releaseSeconds)
    {
        if (elapsedSeconds < 0.0 || targetDb >= 0f)
        {
            return 0f;
        }

        if (attackSeconds > 1e-6 && elapsedSeconds < attackSeconds)
        {
            return startDb + (targetDb - startDb) * SmoothStep01(elapsedSeconds / attackSeconds);
        }

        if (elapsedSeconds < attackSeconds + holdSeconds)
        {
            return targetDb;
        }

        var releaseElapsed = elapsedSeconds - attackSeconds - holdSeconds;
        if (releaseSeconds <= 1e-6 || releaseElapsed >= releaseSeconds)
        {
            return 0f;
        }

        return targetDb * (1f - SmoothStep01(releaseElapsed / releaseSeconds));
    }

    /// <summary>
    /// Maps continuous pan (-1..1) to one of 7 pan sub-buses using adjacent midpoints as thresholds.
    /// Returns bucket index 0..6 and the bus pan value.
    /// </summary>
    public static int ResolvePanBucket(float pan, out float busPan)
    {
        var p = Math.Clamp(pan, -1f, 1f);
        var index = 0;
        for (var i = 0; i < PanBusValues.Length - 1; i++)
        {
            var midpoint = 0.5f * (PanBusValues[i] + PanBusValues[i + 1]);
            if (p >= midpoint)
            {
                index = i + 1;
            }
        }

        busPan = PanBusValues[index];
        return index;
    }

    /// <summary>Spatial cooldown bucket: left-edge skirmish never eats the cooldown of a right-edge blast.</summary>
    public static int ComputeCooldownZoneBucket(double? worldX, double zoneWidth = 600.0)
    {
        if (worldX is not double wx || double.IsNaN(wx) || double.IsInfinity(wx) || zoneWidth <= 0)
        {
            return 0;
        }

        return (int)Math.Floor(wx / zoneWidth);
    }

    public readonly record struct VoiceCandidate(int Priority, ulong StartedMs);

    public readonly record struct VoiceStealDecision(bool CanPlay, int VictimIndex)
    {
        public static VoiceStealDecision UseFreeSlot() => new(true, -1);
        public static VoiceStealDecision DropNewSound() => new(false, -1);
    }

    /// <summary>
    /// Decides whether a new sound can use a free slot or steal an existing voice.
    /// candidates contains currently active voices only (retiring voices are never in it).
    /// Pool capacity is poolSize; the top reservedSlots are reserved for priority &gt;= reservedMinPriority.
    /// Stealing requires strictly victim.Priority &lt; newPriority (equal priority drops the new sound).
    /// </summary>
    public static VoiceStealDecision DecideVoiceAllocation(
        IReadOnlyList<VoiceCandidate> candidates,
        int poolSize,
        int reservedSlots,
        int newPriority,
        int reservedMinPriority = 4)
    {
        var activeCount = candidates?.Count ?? 0;
        var canUseReserve = newPriority >= reservedMinPriority;
        var softCap = poolSize - Math.Max(0, reservedSlots);
        var hardCap = poolSize;

        if (activeCount < softCap || (canUseReserve && activeCount < hardCap))
        {
            return VoiceStealDecision.UseFreeSlot();
        }

        if (candidates is null || candidates.Count == 0)
        {
            return VoiceStealDecision.DropNewSound();
        }

        var bestIndex = -1;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (c.Priority >= newPriority)
            {
                continue;
            }

            if (bestIndex < 0 ||
                c.Priority < candidates[bestIndex].Priority ||
                (c.Priority == candidates[bestIndex].Priority && c.StartedMs < candidates[bestIndex].StartedMs))
            {
                bestIndex = i;
            }
        }

        return bestIndex >= 0
            ? new VoiceStealDecision(true, bestIndex)
            : VoiceStealDecision.DropNewSound();
    }

    /// <summary>
    /// Physical slots immediately available to a new voice: total minus active minus retiring (in-flight fade-out).
    /// Retiring players are never counted as free even when their slot's InUse flag is already false.
    /// </summary>
    public static int CountImmediatelyAvailableSlots(int totalSlots, int activeCount, int retiringCount) =>
        Math.Max(0, totalSlots - Math.Max(0, activeCount) - Math.Max(0, retiringCount));

    /// <summary>Linear retire amplitude in [0, 1] monotonically reaching 0 at fade completion (no hard cut).</summary>
    public static float ComputeRetireAmplitude(float fadeOutRemainingSeconds, float fadeOutDurationSeconds)
    {
        if (fadeOutDurationSeconds <= 0.0001f || fadeOutRemainingSeconds <= 0f)
        {
            return 0f;
        }

        return Math.Clamp(fadeOutRemainingSeconds / fadeOutDurationSeconds, 0f, 1f);
    }

    /// <summary>
    /// Smoothstep curve [0,1] (u²(3-2u)) with zero slope at both ends. Used for cold-start BGM fade-in
    /// (no other track currently sounding) so music swells in gently instead of linear-slope sin ramp.
    /// </summary>
    public static float ComputeSmoothstep01(double t)
    {
        if (t <= 0.0)
        {
            return 0f;
        }

        if (t >= 1.0)
        {
            return 1f;
        }

        var u = (float)t;
        return u * u * (3f - 2f * u);
    }

    /// <summary>
    /// A pool voice whose clip finished naturally (not mid-retire) must be released back to the free pool.
    /// Used by AudioEngine.Finished callback and its per-frame safety sweep so slots never become zombies.
    /// </summary>
    public static bool ShouldReleaseVoice(bool inUse, bool isRetiring, bool playerPlaying) =>
        inUse && !isRetiring && !playerPlaying;

    /// <summary>
    /// Only voices actively playing count toward maxVoices and pool candidates; never finished or retiring slots.
    /// </summary>
    public static bool CountsAsActiveVoice(bool inUse, bool isRetiring, bool playerPlaying) =>
        inUse && !isRetiring && playerPlaying;
}
