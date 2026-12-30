using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 82 (M8.3) black-box pure math coverage for AudioEngine rules:
/// equal-power crossfade, game-clock delayed SFX timers, pause gating, retire fade
/// (no same-frame reuse / hard cut), reserve slots &amp; priority stealing, zone cooldown buckets,
/// smooth multi-tier duck envelopes, 7-step pan buckets and M7 spatial/crowd curves.
/// </summary>
public sealed class Iteration82AudioMixingTests
{
    [Fact]
    public void EqualPowerCrossfade_MidpointPowerConservationAndEndpoints()
    {
        AudioMixingMath.ComputeEqualPowerGains(0.0, out var gA0, out var gB0);
        Assert.Equal(1f, gA0, 5);
        Assert.Equal(0f, gB0, 5);

        AudioMixingMath.ComputeEqualPowerGains(1.0, out var gA1, out var gB1);
        Assert.Equal(0f, gA1, 5);
        Assert.Equal(1f, gB1, 5);

        AudioMixingMath.ComputeEqualPowerGains(0.5, out var midA, out var midB);
        Assert.Equal(MathF.Sqrt(0.5f), midA, 5);
        Assert.Equal(MathF.Sqrt(0.5f), midB, 5);

        foreach (var t in new[] { 0.1, 0.25, 0.5, 0.75, 0.9 })
        {
            AudioMixingMath.ComputeEqualPowerGains(t, out var a, out var b);
            Assert.InRange(a * a + b * b, 0.9999f, 1.0001f);
            // Never dips into linear crossfade's 0.5 amplitude (-6 dB) trough at midpoint.
            Assert.True(MathF.Min(a, b) >= 0f);
        }
    }

    [Fact]
    public void PendingGameClock_SpeedsUpRealWaitAt15And20Times()
    {
        const float delayGameSeconds = 0.6f;
        var at1x = AudioMixingMath.AdvancePendingGameSeconds(delayGameSeconds, 0.4, 1.0f, paused: false);
        Assert.Equal(0.2f, at1x, 4);

        var at15x = AudioMixingMath.AdvancePendingGameSeconds(delayGameSeconds, 0.4, 1.5f, paused: false);
        Assert.Equal(0f, at15x, 4);
        Assert.True(at15x <= 0f, "at 1.5x, 0.4 real seconds consume the full 0.6 game-second delay");

        var at2xPartial = AudioMixingMath.AdvancePendingGameSeconds(delayGameSeconds, 0.2, 2.0f, paused: false);
        Assert.Equal(0.2f, at2xPartial, 4);
        var at2xDue = AudioMixingMath.AdvancePendingGameSeconds(at2xPartial, 0.1, 2.0f, paused: false);
        Assert.Equal(0f, at2xDue, 4);
    }

    [Fact]
    public void PendingGameClock_PauseFreezesTimerAndResumeContinuesWithoutBurst()
    {
        var remaining = 0.5f;
        for (var i = 0; i < 20; i++)
        {
            remaining = AudioMixingMath.AdvancePendingGameSeconds(remaining, 0.1, 2.0f, paused: true);
        }

        Assert.Equal(0.5f, remaining, 5);

        remaining = AudioMixingMath.AdvancePendingGameSeconds(remaining, 0.2, 1.0f, paused: false);
        Assert.Equal(0.3f, remaining, 4);
        remaining = AudioMixingMath.AdvancePendingGameSeconds(remaining, 0.3, 1.0f, paused: false);
        Assert.Equal(0f, remaining, 4);
    }

    [Fact]
    public void ResetBattleFade_ReachesSilenceWithin40Ms()
    {
        Assert.Equal(0.04f, AudioMixingMath.ResetFadeSeconds, 5);
        var start = 1f;
        var prev = start;
        for (var elapsedMs = 0; elapsedMs <= 40; elapsedMs += 2)
        {
            var rem = MathF.Max(0f, AudioMixingMath.ResetFadeSeconds - elapsedMs / 1000f);
            var amp = AudioMixingMath.ComputeRetireAmplitude(rem, AudioMixingMath.ResetFadeSeconds) * start;
            Assert.True(amp <= prev + 1e-6f, $"amplitude must be monotonic at {elapsedMs}ms");
            prev = amp;
        }

        Assert.Equal(0f, prev, 6);
        Assert.Equal(0f, AudioMixingMath.ComputeRetireAmplitude(0f, AudioMixingMath.ResetFadeSeconds), 6);
    }

    [Fact]
    public void RetireVoice_NotReusableDuring25MsWindowAndAmplitudeMonotonic()
    {
        var fade = AudioMixingMath.RetireFadeSeconds;
        Assert.InRange(fade, 0.025f, 0.035f);

        // At 25 ms the retire fade is still running (amplitude > 0, slot still occupied in _retiring).
        var remAt25Ms = MathF.Max(0f, fade - 0.025f);
        Assert.True(AudioMixingMath.ComputeRetireAmplitude(remAt25Ms, fade) > 0f);

        // Physical free slots exclude retiring slots: 18 active + 2 retiring in a 20 pool leaves ZERO free slots.
        Assert.Equal(0, AudioMixingMath.CountImmediatelyAvailableSlots(20, 18, 2));
        Assert.Equal(1, AudioMixingMath.CountImmediatelyAvailableSlots(20, 17, 2));
        Assert.Equal(20, AudioMixingMath.CountImmediatelyAvailableSlots(20, 0, 0));

        // Monotonic linear fade from current volume down to exact 0.
        var prev = 1.2f;
        for (var step = 1; step <= 30; step++)
        {
            var tSec = step / 1000f;
            var rem = fade - tSec;
            var amp = AudioMixingMath.ComputeRetireAmplitude(rem, fade) * 1.2f;
            Assert.True(amp <= prev + 1e-6f);
            prev = amp;
        }

        Assert.Equal(0f, prev, 6);
    }

    [Fact]
    public void VoiceAllocation_ReserveSlotsProtectedAndStealOnlyLowerPriority()
    {
        // 18 low-priority combat voices (priority 1) fill the soft cap; 2 reserve slots stay untouched by priority 1.
        var eighteenLow = Enumerable.Range(0, 18)
            .Select(i => new AudioMixingMath.VoiceCandidate(1, (ulong)i))
            .ToList();
        var lowNew = AudioMixingMath.DecideVoiceAllocation(eighteenLow, poolSize: 20, reservedSlots: 2, newPriority: 1);
        Assert.False(lowNew.CanPlay);

        // Equal priority never steals (priority 2 cannot steal priority 2).
        var allPri2 = Enumerable.Range(0, 20)
            .Select(i => new AudioMixingMath.VoiceCandidate(2, (ulong)i))
            .ToList();
        var eqNew = AudioMixingMath.DecideVoiceAllocation(allPri2, poolSize: 20, reservedSlots: 2, newPriority: 2);
        Assert.False(eqNew.CanPlay);

        // High priority (>=4) can use reserve slots and steals lowest/oldest strictly-lower priority when full.
        var mix = Enumerable.Range(0, 17)
            .Select(i => new AudioMixingMath.VoiceCandidate(1, (ulong)i))
            .Concat(Enumerable.Range(0, 3).Select(i => new AudioMixingMath.VoiceCandidate(4, (ulong)(100 + i))))
            .ToList();
        var highNew = AudioMixingMath.DecideVoiceAllocation(mix, poolSize: 20, reservedSlots: 2, newPriority: 4);
        Assert.True(highNew.CanPlay);
        // One reserve slot remains free (active 20 -> not free, so victim path if active==20).
        var fullMix = mix.Concat(new[] { new AudioMixingMath.VoiceCandidate(4, 200) }).ToList();
        var stealDecision = AudioMixingMath.DecideVoiceAllocation(fullMix, poolSize: 20, reservedSlots: 2, newPriority: 4);
        Assert.True(stealDecision.CanPlay);
        Assert.InRange(stealDecision.VictimIndex, 0, 16);
        Assert.Equal(1, fullMix[stealDecision.VictimIndex].Priority);

        // Low priority (1) can never steal a priority-4 alert even when pool is full.
        var alertsOnly = Enumerable.Range(0, 20)
            .Select(i => new AudioMixingMath.VoiceCandidate(4, (ulong)i))
            .ToList();
        var lowSteal = AudioMixingMath.DecideVoiceAllocation(alertsOnly, poolSize: 20, reservedSlots: 2, newPriority: 1);
        Assert.False(lowSteal.CanPlay);
    }

    [Fact]
    public void ZoneCooldownBuckets_LeftSkirmishDoesNotEatRightBlastCooldown()
    {
        var leftZone = AudioMixingMath.ComputeCooldownZoneBucket(-150.0, 600.0);
        var rightZone = AudioMixingMath.ComputeCooldownZoneBucket(1350.0, 600.0);
        Assert.NotEqual(leftZone, rightZone);

        // Same zone neighbors share bucket (within 600-unit band).
        Assert.Equal(leftZone, AudioMixingMath.ComputeCooldownZoneBucket(-500.0, 600.0));
        Assert.Equal(rightZone, AudioMixingMath.ComputeCooldownZoneBucket(1750.0, 600.0));
        Assert.Equal(0, AudioMixingMath.ComputeCooldownZoneBucket(null, 600.0));

        // Simulate AudioEngine's (cue, group, zoneBucket) cooldown dictionary keys.
        var lastPlay = new Dictionary<(string Cue, string Group, int Zone), ulong>();
        var nowMs = 10_000ul;
        var leftKey = ("Explosion", "mortar", leftZone);
        var rightKey = ("Explosion", "mortar", rightZone);
        lastPlay[leftKey] = nowMs;
        Assert.True(lastPlay.ContainsKey(leftKey));
        Assert.False(lastPlay.ContainsKey(rightKey), "right-side impact has its own zone key and is not blocked by left");
        Assert.NotEqual(("Explosion", "castle_hp_alert", leftZone), ("Explosion", "enemy_strike_warning", leftZone));
    }

    [Fact]
    public void DuckEnvelope_Smooth35MsAttackAndTierDepthsWithoutJumps()
    {
        // Alert tier: -7 dB, attack 35 ms, hold 0.5 s, release 0.7 s.
        const float alertDb = -7f;
        var prev = AudioMixingMath.ComputeDuckEnvelopeDb(0.0, 0f, alertDb, 0.035, 0.5, 0.7);
        Assert.Equal(0f, prev, 5);
        for (var ms = 1; ms <= 1235; ms++)
        {
            var cur = AudioMixingMath.ComputeDuckEnvelopeDb(ms / 1000.0, 0f, alertDb, 0.035, 0.5, 0.7);
            Assert.True(Math.Abs(cur - prev) < 0.8f, $"duck envelope jumped at {ms}ms: {prev} -> {cur}");
            prev = cur;
        }

        Assert.Equal(alertDb, AudioMixingMath.ComputeDuckEnvelopeDb(0.035, 0f, alertDb, 0.035, 0.5, 0.7), 4);
        Assert.Equal(alertDb, AudioMixingMath.ComputeDuckEnvelopeDb(0.2, 0f, alertDb, 0.035, 0.5, 0.7), 4);
        Assert.Equal(0f, AudioMixingMath.ComputeDuckEnvelopeDb(1.235, 0f, alertDb, 0.035, 0.5, 0.7), 4);

        // Outcome tier: -10 dB, attack 80 ms, release 1.2 s.
        const float outcomeDb = -10f;
        Assert.Equal(outcomeDb, AudioMixingMath.ComputeDuckEnvelopeDb(0.08, 0f, outcomeDb, 0.08, 1.0, 1.2), 4);
        Assert.Equal(outcomeDb, AudioMixingMath.ComputeDuckEnvelopeDb(0.6, 0f, outcomeDb, 0.08, 1.0, 1.2), 4);

        // Re-triggering from an already ducked level (-4.2 dB) starts smoothly from that exact value.
        var restartFirstMs = AudioMixingMath.ComputeDuckEnvelopeDb(0.001, -4.2f, alertDb, 0.035, 0.5, 0.7);
        Assert.True(restartFirstMs < -4.2f && restartFirstMs > -5.2f, $"restart must start from current dB, got {restartFirstMs}");
    }

    [Fact]
    public void PanBuckets_SevenStepsAtAdjacentMidpoints()
    {
        Assert.Equal(7, AudioMixingMath.PanBusCount);
        Assert.Equal(7, AudioMixingMath.PanBusValues.Length);

        Assert.Equal(0, AudioMixingMath.ResolvePanBucket(-1f, out var p0));
        Assert.Equal(-0.6f, p0, 4);
        Assert.Equal(3, AudioMixingMath.ResolvePanBucket(0f, out var p3));
        Assert.Equal(0f, p3, 4);
        Assert.Equal(6, AudioMixingMath.ResolvePanBucket(1f, out var p6));
        Assert.Equal(0.6f, p6, 4);

        // Boundary midpoints: 0.1 sits between bus 3 (0) and bus 4 (+0.2).
        Assert.Equal(3, AudioMixingMath.ResolvePanBucket(0.099f, out _));
        Assert.Equal(4, AudioMixingMath.ResolvePanBucket(0.1001f, out _));
        Assert.Equal(2, AudioMixingMath.ResolvePanBucket(-0.11f, out _));
        Assert.Equal(3, AudioMixingMath.ResolvePanBucket(-0.09f, out _));
    }

    [Fact]
    public void SpatialM7_DepthCurveAndMarginsContinuousWithoutCliff()
    {
        // Viewport half width at zoom 0.58 = 1920 / (2*0.58) = 1655.17; r<=0.6 -> gain unchanged by depth.
        UnitAnimationTiming.ComputeSpatialSfxMix(3200, 3200, 0.58f, 1920f, 0.3f, 0.85f, false, out var centerGain, out _);
        UnitAnimationTiming.ComputeSpatialSfxMix(3200 + 0.8 * 1655.17, 3200, 0.58f, 1920f, 0.3f, 0.85f, false, out var midEdgeGain, out _);
        Assert.True(midEdgeGain < centerGain - 0.05f && midEdgeGain > 0.55f, $"midEdgeGain={midEdgeGain}");

        // Far routine (> halfVisible + 360) is culled; high importance survives out to +800 with floor >= 0.06.
        Assert.False(UnitAnimationTiming.ComputeSpatialSfxMix(3200 + 1655.17 + 370, 3200, 0.58f, 1920f, 0.3f, 0.85f, false, out _, out _));
        Assert.True(UnitAnimationTiming.ComputeSpatialSfxMix(3200 + 1655.17 + 790, 3200, 0.58f, 1920f, 0.3f, 0.85f, true, out var farSpellGain, out _));
        Assert.InRange(farSpellGain, 0.06f, 0.2f);
    }
}
