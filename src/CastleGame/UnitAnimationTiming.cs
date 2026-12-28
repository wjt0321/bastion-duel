using System;

namespace BastionDuel.Game;

public enum UnitActionFrameKind
{
    None = 0,
    Attack = 1,
    Cast = 2,
}

/// <summary>
/// Pure, Godot-free timing rules for plan 2 unit action frames (action frame spec 8.1).
/// Kept free of Godot types so BastionCore.Tests can link and test them directly.
/// </summary>
public static class UnitAnimationTiming
{
    public const int AttackWindowTicks = 13;
    public const int CastWindowTicks = 15;
    public const int DeathAnimTicks = 16;
    public const int DeathHoldTicks = 50;
    public const int DeathFadeTicks = 20;
    public const int DeathLifetimeTicks = DeathAnimTicks + DeathHoldTicks + DeathFadeTicks;
    public const int SpawnDropTicks = 12;
    public const int SpawnLandingRingEndTick = 24;

    /// <summary>
    /// Walk index from accumulated movement ticks: non-moving units pass
    /// walkAccum=0 and get contact stance frame 0; moving units advance every
    /// 4 ticks modulo the actual walk frame count.
    /// </summary>
    public static int WalkFrameIndex(int walkAccum, int walkCount)
    {
        if (walkCount <= 0) walkCount = 1;
        if (walkAccum <= 0) return 0;
        return (walkAccum / 4) % walkCount;
    }

    /// <summary>
    /// Select between active cast and attack windows. Whichever event has the
    /// newer Tick wins; on a tie cast wins. Frame sequences:
    /// attack (13 ticks): 1 -&gt; 2 -&gt; 3 -&gt; 0 (3/3/4/3), so the strike frame lands on the firing tick.
    /// cast (15 ticks): 0 -&gt; 1 -&gt; 2 -&gt; 3 (4/4/4/3).
    /// </summary>
    public static UnitActionFrameKind SelectActionFrame(
        long simTick,
        bool hasCastFrames,
        bool hasCastEvent,
        long lastCastTick,
        bool hasAttackFrames,
        bool hasAttackEvent,
        long lastAttackTick,
        out int frameIndex)
    {
        var castElapsed = simTick - lastCastTick;
        var castActive = hasCastFrames && hasCastEvent && castElapsed >= 0 && castElapsed < CastWindowTicks;
        var atkElapsed = simTick - lastAttackTick;
        var atkActive = hasAttackFrames && hasAttackEvent && atkElapsed >= 0 && atkElapsed < AttackWindowTicks;

        frameIndex = 0;
        if (!castActive && !atkActive)
        {
            return UnitActionFrameKind.None;
        }

        var chooseCast = castActive && (!atkActive || lastCastTick >= lastAttackTick);
        if (chooseCast)
        {
            frameIndex = castElapsed < 4 ? 0 : castElapsed < 8 ? 1 : castElapsed < 12 ? 2 : 3;
            return UnitActionFrameKind.Cast;
        }

        frameIndex = atkElapsed < 3 ? 1 : atkElapsed < 6 ? 2 : atkElapsed < 10 ? 3 : 0;
        return UnitActionFrameKind.Attack;
    }

    /// <summary>
    /// Death ghost playback: frames 0..3 over 16 ticks, hold frame 3 for 50 ticks,
    /// then linear fade to 0 over 20 ticks. Returns false once expired (or before start).
    /// </summary>
    public static bool TrySelectDeathFrame(long elapsedTicks, out int frameIndex, out float alpha)
    {
        frameIndex = 3;
        alpha = 0f;
        if (elapsedTicks < 0 || elapsedTicks >= DeathLifetimeTicks)
        {
            return false;
        }

        if (elapsedTicks < DeathAnimTicks)
        {
            frameIndex = (int)(elapsedTicks / 4);
            alpha = 1f;
            return true;
        }

        if (elapsedTicks < DeathAnimTicks + DeathHoldTicks)
        {
            frameIndex = 3;
            alpha = 1f;
            return true;
        }

        frameIndex = 3;
        alpha = Math.Clamp(1f - (elapsedTicks - DeathAnimTicks - DeathHoldTicks) / (float)DeathFadeTicks, 0f, 1f);
        return true;
    }

    /// <summary>
    /// Zero-new-art spawn drop (12-tick fall + fade-in, ticks 9-10 squash, 11-12 rebound)
    /// plus ground ring expansion during ticks 10..23.
    /// </summary>
    public static void ComputeSpawnDrop(
        long age,
        out float yOffset,
        out float scaleY,
        out float alpha,
        out bool showRing,
        out float ringRadius,
        out float ringAlpha)
    {
        var p = Math.Clamp(age / (float)SpawnDropTicks, 0f, 1f);
        yOffset = -80f * (1f - p) * (1f - p);
        alpha = Math.Clamp(p * 1.6f, 0f, 1f);
        scaleY = age is >= 9 and <= 10 ? 0.92f : age is >= 11 and <= 12 ? 1.03f : 1f;

        showRing = age >= 10 && age < SpawnLandingRingEndTick;
        if (showRing)
        {
            var t = (age - 10) / 14f;
            ringRadius = 12f + (46f - 12f) * t;
            ringAlpha = 0.55f * (1f - t);
        }
        else
        {
            ringRadius = 12f;
            ringAlpha = 0f;
        }
    }

    /// <summary>
    /// Walk frame selected from accumulated world distance so slow artillery
    /// and fast cavalry animate at natural stride frequencies without sliding.
    /// </summary>
    public static int WalkFrameIndexByDistance(float distanceAccum, float strideWorldUnits, int walkCount)
    {
        if (walkCount <= 0) walkCount = 1;
        if (distanceAccum <= 0f || strideWorldUnits <= 0.001f) return 0;
        var step = (int)(distanceAccum / strideWorldUnits);
        return (step + 1) % walkCount;
    }

    /// <summary>
    /// Adaptive attack animation duration derived from the unit's weapon cooldown,
    /// clamped to [8, 22] ticks so fast attackers do not stutter and slow siege
    /// units retain a steady recoil rhythm.
    /// </summary>
    public static int ComputeAdaptiveAttackWindowTicks(double cooldownSeconds)
    {
        if (cooldownSeconds <= 0.0 || double.IsNaN(cooldownSeconds) || double.IsInfinity(cooldownSeconds))
        {
            return AttackWindowTicks;
        }

        var ticks = (int)Math.Round(cooldownSeconds * 25.0 * 0.65);
        return Math.Clamp(ticks, 8, 22);
    }

    /// <summary>
    /// Select between active cast and attack windows using an adaptive attack
    /// duration. Attack still runs 1 -&gt; 2 -&gt; 3 -&gt; 0 so the strike frame lands
    /// immediately on the firing tick.
    /// </summary>
    public static UnitActionFrameKind SelectActionFrameAdaptive(
        long simTick,
        bool hasCastFrames,
        bool hasCastEvent,
        long lastCastTick,
        bool hasAttackFrames,
        bool hasAttackEvent,
        long lastAttackTick,
        int attackWindowTicks,
        out int frameIndex)
    {
        var castElapsed = simTick - lastCastTick;
        var castActive = hasCastFrames && hasCastEvent && castElapsed >= 0 && castElapsed < CastWindowTicks;
        var effectiveAtkWindow = Math.Clamp(attackWindowTicks, 8, 22);
        var atkElapsed = simTick - lastAttackTick;
        var atkActive = hasAttackFrames && hasAttackEvent && atkElapsed >= 0 && atkElapsed < effectiveAtkWindow;

        frameIndex = 0;
        if (!castActive && !atkActive)
        {
            return UnitActionFrameKind.None;
        }

        var chooseCast = castActive && (!atkActive || lastCastTick >= lastAttackTick);
        if (chooseCast)
        {
            frameIndex = castElapsed < 4 ? 0 : castElapsed < 8 ? 1 : castElapsed < 12 ? 2 : 3;
            return UnitActionFrameKind.Cast;
        }

        var ratio = atkElapsed / (float)effectiveAtkWindow;
        frameIndex = ratio < 0.23f ? 1 : ratio < 0.46f ? 2 : ratio < 0.77f ? 3 : 0;
        return UnitActionFrameKind.Attack;
    }

    /// <summary>Subtle phase-offset vertical breathing scale for stationary units.</summary>
    public static float ComputeIdleBreathScaleY(double timeSeconds, long instanceId)
    {
        var phase = (instanceId % 17) * 0.7f;
        return 1.0f + 0.025f * MathF.Sin((float)timeSeconds * 3.4f + phase);
    }

    /// <summary>Gentle sinusoidal hover offset in screen pixels for flying units.</summary>
    public static float ComputeFlyingHoverOffset(double timeSeconds, long instanceId)
    {
        var phase = (instanceId % 13) * 0.9f;
        return MathF.Sin((float)timeSeconds * 4.2f + phase) * 4.0f;
    }

    /// <summary>Linearly decaying hit-flash intensity in [0, 1] after taking damage.</summary>
    public static float ComputeHitFlashStrength(long simTick, long lastHitTick, int durationTicks = 3)
    {
        if (durationTicks <= 0 || lastHitTick < 0)
        {
            return 0f;
        }

        var elapsed = simTick - lastHitTick;
        if (elapsed < 0 || elapsed >= durationTicks)
        {
            return 0f;
        }

        return Math.Clamp(1f - elapsed / (float)durationTicks, 0f, 1f);
    }
}
