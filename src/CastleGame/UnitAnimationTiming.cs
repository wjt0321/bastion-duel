using System;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

public enum HitReactionTier
{
    None = 0,
    Light = 1,
    Medium = 2,
    Heavy = 3,
    Dot = 4,
    Evaded = 5,
    Shielded = 6,
}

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
    public const int DeathAnimTicks = 10;
    public const int DeathHoldTicks = 24;
    public const int DeathFadeTicks = 18;
    /// <summary>Shared freeze start for attack frame, attack body and hit curves during hitstop (iteration 82).</summary>
    public const float AttackFreezeStartTicks = 0.35f;
    /// <summary>
    /// Contact strike ratio (inside the attack_2 extension band 0.20..0.58) where attack
    /// frame and attack body curves freeze during hitstop so attackers hold attack_2.
    /// </summary>
    public const float AttackContactFreezeRatio = 0.24f;
    public const int ImpactPoseHoldTicks = 2;
    public const float MaxCameraShakePx = 6f;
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
    /// Death ghost playback: frames 0..3 over <see cref="DeathAnimTicks"/> ticks, hold frame 3 for
    /// <see cref="DeathHoldTicks"/> ticks, then linear fade to 0 over <see cref="DeathFadeTicks"/> ticks.
    /// Returns false once expired (or before start).
    /// </summary>
    public static bool TrySelectDeathFrame(long elapsedTicks, out int frameIndex, out float alpha) =>
        TrySelectDeathFrame((float)elapsedTicks, out frameIndex, out alpha);

    /// <summary>Continuous-time death ghost playback overload (iteration 82).</summary>
    public static bool TrySelectDeathFrame(float elapsedTicks, out int frameIndex, out float alpha)
    {
        frameIndex = 3;
        alpha = 0f;
        if (elapsedTicks < 0f || elapsedTicks >= DeathLifetimeTicks)
        {
            return false;
        }

        if (elapsedTicks < DeathAnimTicks)
        {
            var ratio = Math.Clamp(elapsedTicks / (float)DeathAnimTicks, 0f, 0.9999f);
            frameIndex = Math.Clamp((int)(ratio * 4f), 0, 3);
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

    /// <summary>Continuous-time integer-tick compatible overload for spawn drop.</summary>
    public static void ComputeSpawnDrop(
        long age,
        out float yOffset,
        out float scaleY,
        out float alpha,
        out bool showRing,
        out float ringRadius,
        out float ringAlpha) =>
        ComputeSpawnDrop((float)age, out yOffset, out scaleY, out alpha, out showRing, out ringRadius, out ringAlpha);

    /// <summary>
    /// Zero-new-art spawn drop (12-tick fall + fade-in, smooth sinusoidal squash &amp; rebound)
    /// plus ground ring expansion. Continuous overload keeps the landing bounce free of tick steps.
    /// </summary>
    public static void ComputeSpawnDrop(
        float age,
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
        const float squashStart = 8.4f;
        scaleY = age is > squashStart and < SpawnDropTicks
            ? 1f - 0.06f * MathF.Sin((age - squashStart) / (SpawnDropTicks - squashStart) * MathF.Tau)
            : 1f;

        const float ringStart = 9.5f;
        showRing = age >= ringStart && age < SpawnLandingRingEndTick;
        if (showRing)
        {
            var t = (age - ringStart) / (SpawnLandingRingEndTick - ringStart);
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
    public static int ComputeAdaptiveAttackWindowTicks(double cooldownSeconds) =>
        ComputeAdaptiveAttackWindowTicks(cooldownSeconds, 0.65);

    /// <summary>
    /// Adaptive attack window with configurable share of the weapon cooldown.
    /// Air units use a smaller fraction (0.45) so wingbeat frames keep screen time.
    /// </summary>
    public static int ComputeAdaptiveAttackWindowTicks(double cooldownSeconds, double windowFraction)
    {
        if (cooldownSeconds <= 0.0 || double.IsNaN(cooldownSeconds) || double.IsInfinity(cooldownSeconds))
        {
            return AttackWindowTicks;
        }

        var safeFraction = Math.Clamp(windowFraction, 0.15, 0.85);
        var ticks = (int)Math.Round(cooldownSeconds * 25.0 * safeFraction);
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

    // ---------------------------------------------------------------------
    // Secondary motion . Pure presentation curves; no sim state.
    // ---------------------------------------------------------------------

    /// <summary>How a unit's body travels during its attack window.</summary>
    public enum AttackMotionStyle
    {
        Melee = 0,
        Ranged = 1,
        Siege = 2,
        Magic = 3,
    }

    /// <summary>Peak vertical bob in pixels for a walking ground unit.</summary>
    public const float WalkBobAmplitudePx = 2.0f;

    /// <summary>Forward shear while walking (tan of the lean angle).</summary>
    public const float WalkLeanShear = 0.05f;

    /// <summary>Ticks a directional knockback stays visible.</summary>
    public const int KnockbackTicks = 4;

    /// <summary>Base knockback distance in pixels for a minor hit.</summary>
    public const float KnockbackDistancePx = 3f;

    /// <summary>Single-hit damage fraction (of max HP) that triggers the flinch frame.</summary>
    public const float FlinchDamageFraction = 0.10f;

    /// <summary>Ticks the flinch frame stays visible.</summary>
    public const int FlinchTicks = 2;

    /// <summary>Distance a corpse slides along the knock direction before settling.</summary>
    public const float DeathSlidePx = 6f;

    /// <summary>
    /// Walk bob phase in [0, 1] (0 = contact pose on the ground, 1 = passing pose
    /// at the apex). phase = distance / stride, and the walk frame index is
    /// (floor(phase) + 1) % count, so odd frames are passing poses and even frames
    /// are contact poses. The curve peaks mid-dwell of a passing frame and bottoms
    /// out mid-dwell of a contact frame, with a period of two strides.
    /// </summary>
    public static float ComputeWalkBobPhase(float distanceAccum, float strideWorldUnits)
    {
        if (distanceAccum <= 0f || strideWorldUnits <= 0.001f)
        {
            return 0f;
        }

        var c = MathF.Cos(MathF.PI * (distanceAccum / strideWorldUnits - 0.5f) * 0.5f);
        return c * c;
    }

    /// <summary>Vertical walk bob in pixels (negative = up), scaled by the move blend.</summary>
    public static float ComputeWalkBobY(float distanceAccum, float strideWorldUnits, float moveBlend) =>
        -WalkBobAmplitudePx * Math.Clamp(moveBlend, 0f, 1f) * ComputeWalkBobPhase(distanceAccum, strideWorldUnits);

    /// <summary>Forward shear for a walking unit, scaled by the move blend.</summary>
    public static float ComputeWalkLeanShear(float moveBlend) =>
        WalkLeanShear * Math.Clamp(moveBlend, 0f, 1f);

    /// <summary>
    /// Body travel (pixels, positive = toward the facing direction) and horizontal
    /// smear for an attack window. Keyed to the same ratio thresholds as
    /// <see cref="SelectActionFrameAdaptive"/> (0.23 / 0.46 / 0.77): the strike
    /// frame appears on the firing tick already partly extended, full extension
    /// lands at the end of the strike frame, the follow-through holds it and the
    /// recovery eases back to rest.
    /// </summary>
    public static void ComputeAttackMotion(
        long atkElapsed,
        int windowTicks,
        AttackMotionStyle style,
        out float forwardPx,
        out float scaleX)
    {
        var window = Math.Max(1, windowTicks);
        var ratio = Math.Clamp(atkElapsed / (float)window, 0f, 1f);
        var peakPx = style switch
        {
            AttackMotionStyle.Melee => 8f,
            AttackMotionStyle.Ranged => -3f,
            AttackMotionStyle.Siege => -6f,
            _ => 2f,
        };
        var smear = style switch
        {
            AttackMotionStyle.Melee => 0.06f,
            AttackMotionStyle.Ranged => -0.03f,
            AttackMotionStyle.Siege => -0.06f,
            _ => 0.03f,
        };

        var travel = PiecewiseLinear(ratio, 0f, 0.35f, 0.23f, 1f, 0.46f, 1f, 0.77f, 0.45f, 1f, 0f);
        var smearEnvelope = PiecewiseLinear(ratio, 0f, 0.4f, 0.23f, 1f, 0.46f, 0.6f, 0.77f, 0f, 1f, 0f);
        forwardPx = peakPx * travel;
        scaleX = 1f + smear * smearEnvelope;
    }

    /// <summary>
    /// Lift (pixels, negative = up) and vertical stretch for a cast window.
    /// Peaks while cast frames 1-2 are on screen and settles back to rest.
    /// </summary>
    public static void ComputeCastMotion(long castElapsed, out float liftPx, out float scaleY)
    {
        var ratio = Math.Clamp(castElapsed / (float)CastWindowTicks, 0f, 1f);
        liftPx = PiecewiseLinear(ratio, 0f, 0f, 0.27f, -2f, 0.53f, -2.5f, 0.80f, -1f, 1f, 0f);
        scaleY = 1f + PiecewiseLinear(ratio, 0f, 0f, 0.27f, 0.03f, 0.53f, 0.04f, 0.80f, 0.015f, 1f, 0f);
    }

    /// <summary>
    /// Unsigned knockback distance in pixels; the caller applies the direction.
    /// Linear decay over <see cref="KnockbackTicks"/>. Heavier hits push further,
    /// capped at twice the base distance.
    /// </summary>
    public static float ComputeKnockbackPx(long simTick, long lastHitTick, float damageFraction)
    {
        if (lastHitTick < 0)
        {
            return 0f;
        }

        var elapsed = simTick - lastHitTick;
        if (elapsed < 0 || elapsed >= KnockbackTicks)
        {
            return 0f;
        }

        var strength = Math.Clamp(damageFraction * 8f, 0.5f, 2f);
        return KnockbackDistancePx * strength * (1f - elapsed / (float)KnockbackTicks);
    }

    /// <summary>True when a single hit is heavy enough to flash the flinch frame.</summary>
    public static bool ShouldFlinch(float damageFraction) => damageFraction >= FlinchDamageFraction;

    /// <summary>Corpse slide in pixels along the knock direction, eased out over the death frames.</summary>
    public static float ComputeDeathSlidePx(long elapsedTicks)
    {
        var t = Math.Clamp(elapsedTicks / (float)DeathAnimTicks, 0f, 1f);
        var inv = 1f - t;
        return DeathSlidePx * (1f - inv * inv * inv);
    }

    /// <summary>Piecewise-linear curve through (x0, y0), (x1, y1), ... clamped at both ends.</summary>
    private static float PiecewiseLinear(float x, params float[] knots)
    {
        var count = knots.Length / 2;
        if (count == 0)
        {
            return 0f;
        }

        if (x <= knots[0])
        {
            return knots[1];
        }

        for (var i = 1; i < count; i++)
        {
            var x0 = knots[(i - 1) * 2];
            var x1 = knots[i * 2];
            if (x <= x1)
            {
                var y0 = knots[(i - 1) * 2 + 1];
                var y1 = knots[i * 2 + 1];
                var span = x1 - x0;
                return span <= 1e-6f ? y1 : y0 + (y1 - y0) * (x - x0) / span;
            }
        }

        return knots[(count - 1) * 2 + 1];
    }

    // ---------------------------------------------------------------------
    // Iteration 74: Fluid continuous-time secondary motion, archetype
    // animation language, true high-altitude flight, and 5-tier unit scale.
    // Pure presentation math; zero Godot/simulation dependencies.
    // ---------------------------------------------------------------------

    public enum UnitMotionArchetype
    {
        LightInfantry = 0,
        CavalryFast = 1,
        HeavyBrute = 2,
        RangedCaster = 3,
        SiegeMachine = 4,
        Flying = 5,
    }

    /// <summary>Classifies a unit into a movement &amp; impact animation archetype.</summary>
    public static UnitMotionArchetype ResolveMotionArchetype(
        string unitId,
        bool isFlying,
        bool isMechanical,
        bool isLegendary,
        int maxHp,
        double moveSpeed,
        double primaryRange)
    {
        if (isFlying)
        {
            return UnitMotionArchetype.Flying;
        }

        if (unitId is "h002" or "h099" or "hmtm" or "o001" or "e005" or "e002" or "h0A2" ||
            (isMechanical && (primaryRange >= 320.0 || maxHp >= 700)))
        {
            return UnitMotionArchetype.SiegeMachine;
        }

        if (primaryRange >= 220.0)
        {
            return UnitMotionArchetype.RangedCaster;
        }

        if (moveSpeed >= 340.0)
        {
            return UnitMotionArchetype.CavalryFast;
        }

        if (isLegendary || maxHp >= 650 || unitId is "n02B" or "e00A" or "n000" or "n01P" or "h027")
        {
            return UnitMotionArchetype.HeavyBrute;
        }

        return UnitMotionArchetype.LightInfantry;
    }

    /// <summary>
    /// Five-tier unit visual scale (S / M / L / XL / XXL) with bounded
    /// visible-height normalization for squat heavy silhouettes (tanks,
    /// mammoths, dragons, hydras). Returns a scale multiplier in [0.72, 1.62].
    /// </summary>
    public static float ComputeVisualScale(
        string unitId,
        bool isFlying,
        bool isMechanical,
        bool isLegendary,
        int maxHp,
        double primaryRange,
        float visibleHeightRatio = 0.72f,
        float visibleWidthRatio = 0.62f)
    {
        // Explicit lineage & small/boss overrides first so multi-generation
        // splits and iconic silhouettes always read unambiguously.
        var explicitScale = unitId switch
        {
            // Hydra three-generation splits.
            "n01P" => 1.44f, // Ancient Hydra (legendary boss)
            "n01Q" => 1.04f, // Medium Hydra
            "n01R" => 0.74f, // Small Hydra
            // Undead reused skeleton progression.
            "u002" => 0.80f,
            "n00D" => 0.84f,
            "u00A" => 0.86f,
            "u00B" => 0.98f,
            "n01L" => 1.08f,
            "u003" => 1.10f,
            "n00C" => 1.14f,
            "n01M" => 1.18f,
            // Iconic small critters / agile sprites.
            "e000" => 0.84f, // Faerie Dragon
            "n00H" => 0.94f, // Wind Serpent
            "n01V" => 0.82f, // Sapper
            // Iconic giant beasts, heavy tanks, dragons & apex bosses.
            "n000" => 1.48f, // Demon Lord
            "h027" => 1.48f, // Eternal Guardian
            "h002" => 1.44f, // M1A2 Tank
            "n02M" => 1.44f, // Ice Spell Dragon
            "u000" => 1.38f, // Frost Wyrm
            "n001" => 1.36f, // Red Dragon
            "n010" => 1.30f, // Blue Dragon
            "n01B" => 1.28f, // Shadow Dragon
            "n01D" => 1.36f, // Void Shadow Dragon
            "n02B" => 1.34f, // Mammoth
            "e00A" => 1.36f, // Mountain Giant
            "h099" => 1.30f, // Assault Tank
            "o001" => 1.26f, // Orc Siege Engine
            "h06R" => 1.24f, // Apache Helicopter
            "h06Q" => 1.14f, // Black Hawk Helicopter
            _ => -1f,
        };

        float scale;
        if (explicitScale > 0f)
        {
            scale = explicitScale;
        }
        else if (isLegendary && (maxHp >= 1100 || isFlying))
        {
            scale = 1.46f; // XXL
        }
        else if (isLegendary || maxHp >= 900)
        {
            scale = 1.32f; // XL
        }
        else if (maxHp >= 520 || (isMechanical && maxHp >= 450) || (isFlying && maxHp >= 500))
        {
            scale = 1.15f; // L
        }
        else if (maxHp >= 230)
        {
            // M: gentle sub-tier variation by HP so elite T2s still edge out T1s.
            var t = Math.Clamp((maxHp - 230f) / 290f, 0f, 1f);
            scale = 0.92f + 0.10f * t;
        }
        else
        {
            scale = 0.80f; // S
        }

        // Squat heavy silhouettes (tanks, mammoths, hydras, wide dragons) occupy
        // fewer vertical pixels inside the 96x96 canvas; compensate smoothly so
        // XL/XXL units visibly tower over standard infantry.
        if (scale >= 1.12f && visibleHeightRatio > 0.15f && visibleHeightRatio < 0.64f)
        {
            var rawBoost = Math.Clamp(0.64f / visibleHeightRatio, 1.0f, 1.28f);
            // Slightly dampen compensation if the sprite is already very wide.
            var widthDamp = visibleWidthRatio > 0.78f ? 0.55f : 0.72f;
            scale *= MathF.Pow(rawBoost, widthDamp);
        }

        return Math.Clamp(scale, 0.72f, 1.62f);
    }

    /// <summary>
    /// Continuous-time fluid walk animation for ground units: vertical hop,
    /// forward shear, rhythmic rotational step sway, and weighty foot-plant
    /// squash for heavy brutes / subtle chassis rumble for siege machines.
    /// </summary>
    public static void ComputeWalkMotionFluid(
        float distanceAccum,
        float strideWorldUnits,
        float moveBlend,
        UnitMotionArchetype archetype,
        out float bobY,
        out float leanShear,
        out float rotationRad,
        out float scaleX,
        out float scaleY)
    {
        var blend = Math.Clamp(moveBlend, 0f, 1f);
        if (blend <= 0.001f || strideWorldUnits <= 0.001f || archetype == UnitMotionArchetype.Flying)
        {
            bobY = 0f;
            leanShear = 0f;
            rotationRad = 0f;
            scaleX = 1f;
            scaleY = 1f;
            return;
        }

        var phase = ComputeWalkBobPhase(distanceAccum, strideWorldUnits);
        var strideAngle = MathF.PI * (distanceAccum / strideWorldUnits);
        var sway = MathF.Sin(strideAngle);

        if (archetype == UnitMotionArchetype.SiegeMachine)
        {
            var rumble = MathF.Sin(strideAngle * 2.5f);
            bobY = -1.2f * blend * MathF.Abs(rumble);
            leanShear = 0.025f * blend;
            rotationRad = 0.015f * blend * rumble;
            scaleX = 1f + 0.012f * blend * rumble;
            scaleY = 1f - 0.012f * blend * rumble;
            return;
        }

        var (ampPx, shearMax, rotMax, plantSquash) = archetype switch
        {
            UnitMotionArchetype.CavalryFast => (3.2f, 0.060f, 0.026f, 0.020f),
            UnitMotionArchetype.HeavyBrute => (2.2f, 0.042f, 0.020f, 0.045f),
            UnitMotionArchetype.RangedCaster => (1.6f, 0.032f, 0.014f, 0.012f),
            _ => (2.4f, 0.048f, 0.022f, 0.018f),
        };

        bobY = -ampPx * blend * phase;
        leanShear = shearMax * blend;
        rotationRad = rotMax * blend * sway;

        // Subtle squash right on foot contact (phase near 0) and slight vertical
        // stretch near the hop apex (phase near 1).
        var contact = (1f - phase) * blend;
        var apex = phase * blend;
        scaleY = 1f - plantSquash * contact + plantSquash * 0.45f * apex;
        scaleX = 1f + plantSquash * 0.80f * contact - plantSquash * 0.35f * apex;
    }

    /// <summary>
    /// Continuous-time fluid idle breathing and gentle weapon/body sway so
    /// stationary troops stay visibly alive at 60/144 FPS.
    /// </summary>
    public static void ComputeIdleMotionFluid(
        double timeSeconds,
        long instanceId,
        UnitMotionArchetype archetype,
        out float scaleX,
        out float scaleY,
        out float rotationRad)
    {
        var phase = (instanceId % 19) * 0.67f;
        var freq = archetype switch
        {
            UnitMotionArchetype.HeavyBrute => 2.5f,
            UnitMotionArchetype.SiegeMachine => 5.5f,
            UnitMotionArchetype.CavalryFast => 3.8f,
            _ => 3.2f,
        };
        var wave = MathF.Sin((float)timeSeconds * freq + phase);
        var amp = archetype == UnitMotionArchetype.SiegeMachine ? 0.014f : 0.036f;
        scaleY = 1f + amp * wave;
        scaleX = 1f - amp * 0.55f * wave;
        rotationRad = archetype == UnitMotionArchetype.SiegeMachine
            ? 0f
            : 0.018f * MathF.Sin((float)timeSeconds * (freq * 0.5f) + phase * 1.3f);
    }

    /// <summary>
    /// Continuous-time archetype-aware attack motion with punchy lunge/recoil,
    /// squash-and-stretch, slash/recoil rotation, and aerial attack swoop.
    /// </summary>
    public static void ComputeAttackMotionFluid(
        float atkElapsedFloat,
        int windowTicks,
        AttackMotionStyle style,
        UnitMotionArchetype archetype,
        out float forwardPx,
        out float liftPx,
        out float scaleX,
        out float scaleY,
        out float rotationRad)
    {
        var window = Math.Max(1, windowTicks);
        var ratio = Math.Clamp(atkElapsedFloat / window, 0f, 1f);

        // Smooth anticipation/strike/follow-through/settle envelopes.
        var travel = PiecewiseLinear(ratio, 0f, 0.32f, 0.20f, 1f, 0.44f, 0.94f, 0.74f, 0.28f, 1f, 0f);
        var smear = PiecewiseLinear(ratio, 0f, 0.45f, 0.20f, 1f, 0.44f, 0.52f, 0.72f, -0.18f, 1f, 0f);

        if (archetype == UnitMotionArchetype.Flying)
        {
            // Flyers swoop forward & downward as they strike, then climb back.
            forwardPx = (style == AttackMotionStyle.Ranged ? 8f : 12.5f) * travel;
            liftPx = 11f * travel; // positive Y = downward swoop
            scaleX = 1f + 0.09f * smear;
            scaleY = 1f - 0.07f * smear;
            rotationRad = 0.13f * travel;
            return;
        }

        if (style == AttackMotionStyle.Siege || archetype == UnitMotionArchetype.SiegeMachine)
        {
            forwardPx = -11f * travel;
            liftPx = -2.0f * smear;
            scaleX = 1f - 0.10f * smear;
            scaleY = 1f + 0.08f * smear;
            rotationRad = -0.085f * travel;
            return;
        }

        if (style == AttackMotionStyle.Ranged)
        {
            forwardPx = -6.0f * travel;
            liftPx = -1.2f * MathF.Max(0f, smear);
            scaleX = 1f - 0.06f * smear;
            scaleY = 1f + 0.055f * smear;
            rotationRad = -0.072f * travel;
            return;
        }

        if (style == AttackMotionStyle.Magic)
        {
            forwardPx = 5.0f * travel;
            liftPx = -4.5f * travel;
            scaleX = 1f + 0.055f * smear;
            scaleY = 1f + 0.075f * travel;
            rotationRad = 0.045f * travel;
            return;
        }

        // Melee variants differentiated by archetype.
        var (peakFwd, peakStretchX, peakSquashY, peakRot, peakHop) = archetype switch
        {
            UnitMotionArchetype.CavalryFast => (16.5f, 0.13f, -0.10f, 0.125f, -4.5f),
            UnitMotionArchetype.HeavyBrute => (14.5f, 0.12f, -0.11f, 0.155f, -3.0f),
            _ => (13.0f, 0.115f, -0.09f, 0.115f, -2.5f),
        };

        forwardPx = peakFwd * travel;
        liftPx = peakHop * MathF.Max(0f, smear);
        scaleX = 1f + peakStretchX * smear;
        scaleY = 1f + peakSquashY * smear;
        rotationRad = peakRot * travel;
    }

    /// <summary>Continuous-time cast lift &amp; stretch.</summary>
    public static void ComputeCastMotionFluid(float castElapsedFloat, out float liftPx, out float scaleY, out float scaleX)
    {
        var ratio = Math.Clamp(castElapsedFloat / CastWindowTicks, 0f, 1f);
        liftPx = PiecewiseLinear(ratio, 0f, 0f, 0.25f, -4.2f, 0.52f, -5.8f, 0.80f, -2.2f, 1f, 0f);
        var stretch = PiecewiseLinear(ratio, 0f, 0f, 0.25f, 0.06f, 0.52f, 0.085f, 0.80f, 0.03f, 1f, 0f);
        scaleY = 1f + stretch;
        scaleX = 1f - stretch * 0.45f;
    }

    /// <summary>
    /// High-altitude flight geometry for airborne units.
    /// Returns positive altitude above ground (px), synced wingbeat vertical
    /// scale, and horizontal/pitch banking angle. Scales smoothly to 0 when
    /// groundedBlend approaches 1 (ensnared/webbed).
    /// </summary>
    public static float ComputeFlyingAltitudePx(
        float visualScale,
        double timeSeconds,
        long instanceId,
        float groundedBlend,
        float moveBlend,
        out float wingScaleY,
        out float hoverWavePx,
        out float flightPitchRad)
    {
        var airFactor = Math.Clamp(1f - groundedBlend, 0f, 1f);
        if (airFactor <= 0.001f)
        {
            wingScaleY = 1f;
            hoverWavePx = 0f;
            flightPitchRad = 0f;
            return 0f;
        }

        var baseAlt = Math.Clamp(122f + (visualScale - 1.0f) * 44f, 112f, 154f);
        var freq = 2.0f + (instanceId % 5) * 0.14f;
        var phase = (instanceId % 13) * 0.91f;
        var sinVal = MathF.Sin((float)timeSeconds * freq + phase);
        var cosVal = MathF.Cos((float)timeSeconds * freq + phase);
        hoverWavePx = sinVal * 4.0f * airFactor;
        wingScaleY = 1f + 0.012f * cosVal * airFactor;
        flightPitchRad = (0.075f * Math.Clamp(moveBlend, 0f, 1f) + 0.012f * cosVal) * airFactor;
        return MathF.Max(0f, baseAlt * airFactor + hoverWavePx);
    }

    /// <summary>
    /// Continuous-time wingbeat frame selector for airborne units (iteration 78).
    /// Decouples wing flapping from ground horizontal distance so hovering or
    /// attacking flyers keep flapping smoothly instead of freezing on walk_0.
    /// </summary>
    public static int ComputeFlyingWingFrameIndex(
        double timeSeconds,
        long instanceId,
        float moveBlend,
        int frameCount)
    {
        if (frameCount <= 1)
        {
            return 0;
        }

        var blend = Math.Clamp(moveBlend, 0f, 1f);
        var rateHz = 3.8 + 1.1 * blend + (instanceId % 5) * 0.10;
        var phaseOffset = (instanceId % 17) * 0.37;
        var step = (long)Math.Floor(Math.Max(0.0, timeSeconds) * rateHz + phaseOffset);
        return (int)((step % frameCount + frameCount) % frameCount);
    }

    /// <summary>
    /// Continuous-time hit impact: directional knockback, flash intensity, and
    /// elastic hit-squash so blows feel crisp and weighty at 60/144 FPS.
    /// </summary>
    public static void ComputeHitImpactFluid(
        float continuousTick,
        long lastHitTick,
        float damageFraction,
        out float knockbackPx,
        out float flashStrength,
        out float squashScaleX,
        out float squashScaleY)
    {
        if (lastHitTick < 0)
        {
            knockbackPx = 0f;
            flashStrength = 0f;
            squashScaleX = 1f;
            squashScaleY = 1f;
            return;
        }

        var elapsed = continuousTick - lastHitTick;
        if (elapsed < 0f || elapsed >= 5.5f)
        {
            knockbackPx = 0f;
            flashStrength = 0f;
            squashScaleX = 1f;
            squashScaleY = 1f;
            return;
        }

        var strength = Math.Clamp(damageFraction * 9f, 0.55f, 2.2f);
        if (elapsed < 5.0f)
        {
            var kt = 1f - elapsed / 5.0f;
            knockbackPx = 4.6f * strength * kt * kt;
        }
        else
        {
            knockbackPx = 0f;
        }

        flashStrength = elapsed < 3.5f ? Math.Clamp(1f - elapsed / 3.5f, 0f, 1f) : 0f;

        if (elapsed < 3.8f)
        {
            var st = MathF.Sin(MathF.PI * (elapsed / 3.8f));
            var amp = Math.Clamp(0.06f + damageFraction * 0.55f, 0.06f, 0.14f);
            squashScaleX = 1f - amp * st;
            squashScaleY = 1f + amp * 0.85f * st;
        }
        else
        {
            squashScaleX = 1f;
            squashScaleY = 1f;
        }
    }

    /// <summary>
    /// Continuous-time death physics: ground units pop and tumble-slide into a
    /// fallen pose; airborne units plummet from their flight altitude under
    /// gravity and bounce slightly on ground impact.
    /// </summary>
    public static void ComputeDeathPhysicsFluid(
        float elapsedFloat,
        bool wasAirborne,
        float startAltitudePx,
        out float slidePx,
        out float yOffsetPx,
        out float rotationRad)
    {
        var t = Math.Clamp(elapsedFloat / DeathAnimTicks, 0f, 1f);
        var inv = 1f - t;
        var easeOut = 1f - inv * inv * inv;

        if (wasAirborne && startAltitudePx > 4f)
        {
            var landTicks = (float)DeathAnimTicks;
            var fallT = Math.Clamp(elapsedFloat / landTicks, 0f, 1f);
            var gravityDrop = fallT * fallT; // accelerates downward
            var impactBounce = elapsedFloat > landTicks && elapsedFloat < landTicks + 5f
                ? -6.5f * MathF.Sin(MathF.PI * (elapsedFloat - landTicks) / 5f)
                : 0f;
            yOffsetPx = -startAltitudePx * (1f - gravityDrop) + impactBounce;
            slidePx = 22f * easeOut;
            rotationRad = (1f - fallT) * 0.36f + fallT * 0.12f;
            return;
        }

        slidePx = 12.5f * easeOut;
        var hopT = Math.Clamp(elapsedFloat / 9f, 0f, 1f);
        yOffsetPx = -6.5f * MathF.Sin(MathF.PI * hopT);
        rotationRad = 0.14f * MathF.Sin(MathF.PI * 0.5f * Math.Clamp(elapsedFloat / 12f, 0f, 1f));
    }

    // ---------------------------------------------------------------------
    // Iteration 77: Pure Godot-free RTS battlefield camera & minimap math.
    // ---------------------------------------------------------------------

    public static float ComputeOverviewZoom(float viewportWidth, double arenaWidth) =>
        arenaWidth > 1.0 ? viewportWidth / (float)arenaWidth : 1f;

    public static double ClampCameraCenterX(double centerWorldX, float zoom, float viewportWidth, double arenaWidth)
    {
        var safeZoom = MathF.Max(0.05f, zoom);
        var halfVisible = viewportWidth / (2.0 * safeZoom);
        if (halfVisible >= arenaWidth * 0.5 - 1e-2)
        {
            return arenaWidth * 0.5;
        }

        return Math.Clamp(centerWorldX, halfVisible, arenaWidth - halfVisible);
    }

    public static double WorldXFromMinimapFraction(float fraction, double arenaWidth) =>
        Math.Clamp(fraction, 0f, 1f) * arenaWidth;

    // ---------------------------------------------------------------------
    // Uniform-aspect battlefield camera: relative to the calibrated tactical
    // reference frame (referenceZoom = DefaultTacticalZoom, where screen Y == y
    // and sprite pixel sizes are authored), zooming applies the SAME linear
    // factor k = worldScaleX / referenceZoom to screen X offsets, screen Y
    // offsets and sprite pixel sizes. --pixel-camera stays at k = 1.
    // ---------------------------------------------------------------------

    public static float ComputeUniformWorldScaleY(float worldScaleX, float referenceZoom, bool uniformCameraEnabled)
    {
        if (uniformCameraEnabled)
        {
            return 1f;
        }

        return MathF.Max(0.05f, worldScaleX / MathF.Max(0.05f, referenceZoom));
    }

    public static float MapWorldYToScreen(double worldY, float worldScaleY, double anchorWorldY, float anchorScreenY) =>
        (float)((worldY - anchorWorldY) * worldScaleY + anchorScreenY);

    public static double MapScreenYToWorld(double screenY, float worldScaleY, double anchorWorldY, float anchorScreenY) =>
        (screenY - anchorScreenY) / Math.Max(0.01f, worldScaleY) + anchorWorldY;

    // ---------------------------------------------------------------------
    // Facing hysteresis: marching units keep their travel direction through
    // 1-2 tick knockback/crowd nudges and never moonwalk toward a stale attack
    // target once they have disengaged. Engaged units face their live target.
    // ---------------------------------------------------------------------

    public const float FacingVelocityDeadzone = 0.75f;
    public const float FacingEmaAlpha = 0.35f;
    public const int FacingOppositeConfirmTicks = 3;
    public const int FacingMinHoldTicks = 8;
    public const int FacingTargetMinHoldTicks = 5;
    public const double FacingTargetMinOffset = 8.0;

    public static bool ResolveUnitFacingLeft(
        bool defaultFacingLeft,
        bool hasPreviousFacing,
        bool previousFacingLeft,
        int ticksSinceFacingFlip,
        bool hasCurrentTarget,
        double currentTargetX,
        double unitX,
        int cooldownTicksRemaining,
        bool isMoving,
        double deltaX,
        float previousSmoothedDeltaX,
        bool hasSmoothedDelta,
        int previousOppositeMoveTicks,
        out float nextSmoothedDeltaX,
        out int nextOppositeMoveTicks)
    {
        nextSmoothedDeltaX = hasSmoothedDelta
            ? previousSmoothedDeltaX * (1f - FacingEmaAlpha) + (float)deltaX * FacingEmaAlpha
            : (float)deltaX;

        if (hasCurrentTarget && Math.Abs(currentTargetX - unitX) > FacingTargetMinOffset)
        {
            nextOppositeMoveTicks = 0;
            var targetLeft = currentTargetX < unitX;
            if (!hasPreviousFacing || targetLeft == previousFacingLeft)
            {
                return targetLeft;
            }

            var isWindup = cooldownTicksRemaining > 0 && cooldownTicksRemaining <= AttackWindupTicks;
            return isWindup || ticksSinceFacingFlip >= FacingTargetMinHoldTicks
                ? targetLeft
                : previousFacingLeft;
        }

        if (isMoving && MathF.Abs(nextSmoothedDeltaX) >= FacingVelocityDeadzone)
        {
            var moveLeft = nextSmoothedDeltaX < 0f;
            if (!hasPreviousFacing)
            {
                nextOppositeMoveTicks = 0;
                return defaultFacingLeft;
            }

            if (moveLeft == previousFacingLeft)
            {
                nextOppositeMoveTicks = 0;
                return previousFacingLeft;
            }

            nextOppositeMoveTicks = previousOppositeMoveTicks + 1;
            if (nextOppositeMoveTicks >= FacingOppositeConfirmTicks && ticksSinceFacingFlip >= FacingMinHoldTicks)
            {
                nextOppositeMoveTicks = 0;
                return moveLeft;
            }

            return previousFacingLeft;
        }

        nextOppositeMoveTicks = 0;
        return hasPreviousFacing ? previousFacingLeft : defaultFacingLeft;
    }

    public static void ComputeZoomAroundScreenX(
        double currentCenterX,
        float currentZoom,
        float targetZoom,
        float cursorScreenX,
        float viewportWidth,
        double arenaWidth,
        out float clampedZoom,
        out double newCenterX)
    {
        var minZoom = ComputeOverviewZoom(viewportWidth, arenaWidth);
        clampedZoom = Math.Clamp(targetZoom, minZoom, 0.85f);
        var worldUnderCursor = (cursorScreenX - viewportWidth * 0.5f) / MathF.Max(0.05f, currentZoom) + currentCenterX;
        var rawCenter = worldUnderCursor - (cursorScreenX - viewportWidth * 0.5f) / clampedZoom;
        newCenterX = ClampCameraCenterX(rawCenter, clampedZoom, viewportWidth, arenaWidth);
    }

    // ---------------------------------------------------------------------
    // Iteration 78: Pure Godot-free spatial & crowd SFX mixing math.
    // ---------------------------------------------------------------------

    /// <summary>
    /// Computes viewport-based culling, zoom attenuation, and gentle stereo pan
    /// for battlefield SFX so off-screen skirmishes do not clutter the mix.
    /// Returns false when the sound is too far outside the active viewport.
    /// </summary>
    public static bool ComputeSpatialSfxMix(
        double worldX,
        double cameraCenterX,
        float worldScaleX,
        float viewportWidth,
        float minZoom,
        float maxZoom,
        bool highImportance,
        out float gainMultiplier,
        out float pan)
    {
        var safeZoom = MathF.Max(0.05f, worldScaleX);
        var halfVisible = Math.Max(120.0, viewportWidth / (2.0 * safeZoom));
        var deltaX = worldX - cameraCenterX;
        var absDelta = Math.Abs(deltaX);
        var outside = Math.Max(0.0, absDelta - halfVisible);
        var cullMargin = highImportance ? 800.0 : 360.0;

        if (outside > cullMargin)
        {
            gainMultiplier = 0f;
            pan = 0f;
            return false;
        }

        // Viewport depth curve (iteration 82 M7): full gain inside r<=0.6, smooth descent to 0.78 at frame edge
        // (r=1), then continuous decay to 0.08 floor at cullMargin — no step at the viewport border.
        var r = absDelta / halfVisible;
        float depthGain;
        if (r <= 0.6)
        {
            depthGain = 1f;
        }
        else if (outside <= 0.0)
        {
            var edgeT = (float)Math.Clamp((r - 0.6) / 0.4, 0.0, 1.0);
            var smooth = edgeT * edgeT * (3f - 2f * edgeT);
            depthGain = 1f - 0.22f * smooth;
        }
        else
        {
            depthGain = (float)(0.78 - (0.78 - 0.08) * (outside / cullMargin));
        }

        // Zoomed-out overview gently softens routine combat hits (floor raised from 0.62 to 0.78 with M2 levels).
        var zoomRange = MathF.Max(0.05f, maxZoom - minZoom);
        var zoomT = Math.Clamp((safeZoom - minZoom) / zoomRange, 0f, 1f);
        var zoomAtten = highImportance
            ? 0.84f + 0.16f * zoomT
            : 0.78f + 0.22f * zoomT;

        gainMultiplier = Math.Clamp(depthGain * zoomAtten, 0.06f, 1f);
        pan = Math.Clamp((float)(deltaX / (halfVisible * 1.15)), -0.6f, 0.6f);
        return true;
    }

    /// <summary>
    /// Scales down routine combat SFX gain as concurrent combat voices pile up,
    /// keeping dense clashes cohesive instead of harsh.
    /// </summary>
    public static float ComputeCrowdSfxGain(int activeCombatVoices)
    {
        if (activeCombatVoices <= 2)
        {
            return 1f;
        }

        var extra = activeCombatVoices - 2;
        return Math.Clamp(MathF.Pow(0.88f, extra), 0.60f, 1f);
    }

    /// <summary>
    /// Dynamically widens per-cue combat cooldown under heavy voice load.
    /// </summary>
    public static ulong ComputeCrowdCooldownMs(ulong baseCooldownMs, int activeCombatVoices)
    {
        if (baseCooldownMs == 0 || activeCombatVoices <= 3)
        {
            return baseCooldownMs;
        }

        var factor = Math.Clamp(1.0 + (activeCombatVoices - 3) * 0.14, 1.0, 1.65);
        return (ulong)Math.Round(baseCooldownMs * factor);
    }

    // ---------------------------------------------------------------------
    // Iteration 79: Predictive anticipation windup, per-unit micro-hitstop,
    // snappy asymmetric attack/hit curves, and airborne strafing/orbiting.
    // ---------------------------------------------------------------------

    /// <summary>Default anticipation lead window in sim ticks (4 ticks = 0.16s).</summary>
    public const int AttackWindupTicks = 4;

    /// <summary>
    /// Computes continuous anticipation progress in [0, 1] as an engaged unit's
    /// weapon cooldown counts down through its final windup ticks before impact.
    /// Returns 0 when not winding up.
    /// </summary>
    public static float ComputeAttackWindupProgress(
        int cooldownTicksRemaining,
        float renderAlpha,
        int windupTicks = AttackWindupTicks)
    {
        if (windupTicks <= 0 || cooldownTicksRemaining <= 0 || cooldownTicksRemaining > windupTicks)
        {
            return 0f;
        }

        var remaining = MathF.Max(0f, cooldownTicksRemaining - Math.Clamp(renderAlpha, 0f, 1f));
        return Math.Clamp(1f - remaining / windupTicks, 0f, 1f);
    }

    /// <summary>
    /// Predictive windup blend for the current engaged state (iteration 82 F2):
    /// does not require any historical attack event, so the very first clash gets
    /// its coil pose. Weighted down by movement blend so walking units do not flicker.
    /// </summary>
    public static float ComputeWindupBlend(
        int cooldownTicksRemaining,
        float renderAlpha,
        int stunTicksRemaining,
        bool isSheeped,
        bool isSpawnProtected,
        float smoothMoveBlend,
        bool hasLockedTarget,
        int windupTicks = AttackWindupTicks) =>
        ComputeWindupBlend(
            cooldownTicksRemaining,
            renderAlpha,
            stunTicksRemaining,
            isSheeped,
            isSpawnProtected,
            smoothMoveBlend,
            hasLockedTarget,
            out _,
            windupTicks);

    /// <summary>
    /// Iteration 86.8.3 (R4): separates pure time-based windup frame progress (windupProgress01) from the
    /// movement-damped body blend weight (return value = progress * (1 - move)). Frame selection must advance
    /// on windupProgress01 so moving units never stall on windup frames 0/1 or skip the anticipation clip.
    /// </summary>
    public static float ComputeWindupBlend(
        int cooldownTicksRemaining,
        float renderAlpha,
        int stunTicksRemaining,
        bool isSheeped,
        bool isSpawnProtected,
        float smoothMoveBlend,
        bool hasLockedTarget,
        out float windupProgress01,
        int windupTicks = AttackWindupTicks)
    {
        windupProgress01 = 0f;
        if (windupTicks <= 0 || cooldownTicksRemaining <= 0 || cooldownTicksRemaining > windupTicks ||
            stunTicksRemaining > 0 || isSheeped || isSpawnProtected)
        {
            return 0f;
        }

        var move = Math.Clamp(smoothMoveBlend, 0f, 1f);
        if (!hasLockedTarget && move >= 0.25f)
        {
            return 0f;
        }

        windupProgress01 = ComputeAttackWindupProgress(cooldownTicksRemaining, renderAlpha, windupTicks);
        return Math.Clamp(windupProgress01 * (1f - move), 0f, 1f);
    }

    /// <summary>
    /// Pull-back anticipation pose (negative forward travel, slight backward
    /// tilt and coiled squash; flyers rear upward before diving) shown on
    /// attack_0 right before the damage tick fires.
    /// </summary>
    public static void ComputeAttackWindupMotion(
        float windupT,
        AttackMotionStyle style,
        UnitMotionArchetype archetype,
        out float forwardPx,
        out float liftPx,
        out float scaleX,
        out float scaleY,
        out float rotationRad)
    {
        var t = Math.Clamp(windupT, 0f, 1f);
        // Smooth ease-in-out coil so the pull-back gathers tension toward t=1.
        var coil = t * t * (3f - 2f * t);

        if (archetype == UnitMotionArchetype.Flying)
        {
            // Flyers rear back & lift their wings slightly before diving forward.
            forwardPx = -5.5f * coil;
            liftPx = -10.5f * coil;
            scaleX = 1f - 0.045f * coil;
            scaleY = 1f + 0.075f * coil;
            rotationRad = -0.14f * coil;
            return;
        }

        if (style == AttackMotionStyle.Siege || archetype == UnitMotionArchetype.SiegeMachine)
        {
            forwardPx = -3.0f * coil;
            liftPx = 1.0f * coil;
            scaleX = 1f + 0.035f * coil;
            scaleY = 1f - 0.035f * coil;
            rotationRad = -0.03f * coil;
            return;
        }

        if (style == AttackMotionStyle.Ranged)
        {
            // Draw bow / brace rifle slightly back and steady.
            forwardPx = -4.5f * coil;
            liftPx = 0.8f * coil;
            scaleX = 1f + 0.04f * coil;
            scaleY = 1f - 0.04f * coil;
            rotationRad = -0.065f * coil;
            return;
        }

        if (style == AttackMotionStyle.Magic)
        {
            forwardPx = -3.2f * coil;
            liftPx = -3.5f * coil;
            scaleX = 1f - 0.04f * coil;
            scaleY = 1f + 0.065f * coil;
            rotationRad = -0.06f * coil;
            return;
        }

        // Melee anticipation coil: visibly pull weapon arm back before snapping forward.
        var (pullPx, leanBack, squashY, stretchX) = archetype switch
        {
            UnitMotionArchetype.HeavyBrute => (-8.5f, -0.155f, -0.095f, 0.085f),
            UnitMotionArchetype.CavalryFast => (-7.5f, -0.135f, -0.075f, 0.075f),
            _ => (-6.5f, -0.125f, -0.075f, 0.070f),
        };
        forwardPx = pullPx * coil;
        liftPx = 1.6f * coil;
        scaleX = 1f + stretchX * coil;
        scaleY = 1f + squashY * coil;
        rotationRad = leanBack * coil;
    }

    /// <summary>
    /// Per-unit micro-hitstop duration in ticks (44-72ms) for heavy blows or crits.
    /// Keeps mass battles 60/144 FPS smooth while giving individual hits crisp weight.
    /// </summary>
    public static float ComputeUnitHitstopFreezeTicks(float damageFraction, bool isHeavyOrCrit)
    {
        if (!isHeavyOrCrit && damageFraction < 0.05f)
        {
            return 0f;
        }

        if (damageFraction >= 0.12f)
        {
            return ComputeHitstopFreezeTicks(HitReactionTier.Heavy, damageFraction, isBash: true);
        }

        return ComputeHitstopFreezeTicks(HitReactionTier.Heavy, damageFraction);
    }

    /// <summary>
    /// Three-tier local hitstop duration in ticks (iteration 82 A3, 25Hz ticks):
    /// light/medium ordinary &lt;5% non-crit hits and DoT/evade/shield = 0;
    /// medium heavy tier (crit / backstab / heavy hit &gt;=5%) = 1.1-1.4 ticks (44-56ms);
    /// heavy tier (Bash / ultimate finisher / castle heavy smash) = 1.6-2.0 ticks (64-80ms).
    /// Applied simultaneously to attacker and victim on the attack's ImpactTick.
    /// </summary>
    public static float ComputeHitstopFreezeTicks(
        HitReactionTier tier,
        float damageFraction,
        bool isBash = false,
        bool isUltimateOrKill = false)
    {
        if (tier != HitReactionTier.Heavy)
        {
            return 0f;
        }

        if (isBash || isUltimateOrKill)
        {
            return Math.Clamp(1.65f + damageFraction * 1.5f, 1.6f, 2.0f);
        }

        return Math.Clamp(1.15f + (damageFraction - 0.05f) * 2.0f, 1.1f, 1.4f);
    }

    /// <summary>
    /// Shared hitstop time remapping using AttackFreezeStartTicks (hit / default curves).
    /// </summary>
    public static float ApplyHitstopFreeze(float elapsedTicks, float freezeTicks) =>
        ApplyHitstopFreeze(elapsedTicks, freezeTicks, AttackFreezeStartTicks);

    /// <summary>
    /// Shared hitstop time remapping with explicit freeze origin: frame index, attack
    /// body curve and hit reaction curve all use this single function (iteration 82 A3).
    /// </summary>
    public static float ApplyHitstopFreeze(float elapsedTicks, float freezeTicks, float freezeStartTicks)
    {
        var freeze = Math.Clamp(freezeTicks, 0f, 2.5f);
        if (freeze <= 0f)
        {
            return elapsedTicks;
        }

        var start = MathF.Max(0f, freezeStartTicks);
        if (elapsedTicks <= start)
        {
            return elapsedTicks;
        }

        if (elapsedTicks < start + freeze)
        {
            return start;
        }

        return elapsedTicks - freeze;
    }

    /// <summary>
    /// Continuous-time action frame selection with hitstop freeze and proper
    /// 1 -&gt; 2 -&gt; 3 strike/follow-through cadence (attack_0 is now reserved for
    /// predictive anticipation windup instead of awkwardly reappearing at the end).
    /// </summary>
    public static UnitActionFrameKind SelectActionFrameFluid(
        float continuousTick,
        bool hasCastFrames,
        bool hasCastEvent,
        long lastCastTick,
        bool hasAttackFrames,
        bool hasAttackEvent,
        long lastAttackTick,
        int attackWindowTicks,
        float hitstopFreezeTicks,
        out int frameIndex,
        float? preAppliedEffectiveElapsed = null)
    {
        var castElapsed = continuousTick - lastCastTick;
        var castActive = hasCastFrames && hasCastEvent && castElapsed >= 0f && castElapsed < CastWindowTicks;
        var effectiveAtkWindow = (float)Math.Clamp(attackWindowTicks, 8, 22);
        var atkElapsed = continuousTick - lastAttackTick;
        var freeze = Math.Clamp(hitstopFreezeTicks, 0f, 2.0f);
        var freezeStart = effectiveAtkWindow * AttackContactFreezeRatio;
        var effectiveElapsed = preAppliedEffectiveElapsed ?? ApplyHitstopFreeze(atkElapsed, freeze, freezeStart);
        // Right edge covers the extended window (window + freeze) so attack_3 never gets cut off by hitstop.
        var atkActive = hasAttackFrames && hasAttackEvent && atkElapsed >= 0f &&
                        effectiveElapsed < effectiveAtkWindow &&
                        (preAppliedEffectiveElapsed.HasValue || atkElapsed < effectiveAtkWindow + freeze);

        frameIndex = 0;
        if (!castActive && !atkActive)
        {
            return UnitActionFrameKind.None;
        }

        var chooseCast = castActive && (!atkActive || lastCastTick >= lastAttackTick);
        if (chooseCast)
        {
            var castRatio = Math.Clamp(castElapsed / CastWindowTicks, 0f, 0.999f);
            frameIndex = Math.Clamp((int)(castRatio * 4f), 0, 3);
            return UnitActionFrameKind.Cast;
        }

        // Denominator stays the full attack window (never window - freeze) so follow-through cadence is intact.
        var ratio = Math.Clamp(effectiveElapsed / MathF.Max(1f, effectiveAtkWindow), 0f, 0.9999f);
        // 1 (impact strike, brisk 20%) -> 2 (full extension) -> 3 (follow-through recovery)
        frameIndex = ratio < 0.20f ? 1 : ratio < 0.58f ? 2 : 3;
        return UnitActionFrameKind.Attack;
    }

    /// <summary>
    /// Snappy asymmetric attack motion: fast EaseOutExpo snap from anticipation
    /// into peak extension, brief hitstop hold on contact, then deliberate
    /// cushioned recovery with subtle settle overshoot.
    /// </summary>
    public static void ComputeAttackMotionSnappy(
        float atkElapsedFloat,
        int windowTicks,
        float hitstopFreezeTicks,
        AttackMotionStyle style,
        UnitMotionArchetype archetype,
        out float forwardPx,
        out float liftPx,
        out float scaleX,
        out float scaleY,
        out float rotationRad,
        float? preAppliedEffectiveElapsed = null)
    {
        var window = MathF.Max(4f, windowTicks);
        var freeze = Math.Clamp(hitstopFreezeTicks, 0f, 2.0f);
        var effectiveElapsed = preAppliedEffectiveElapsed ?? ApplyHitstopFreeze(atkElapsedFloat, freeze, window * AttackContactFreezeRatio);
        var ratio = Math.Clamp(effectiveElapsed / MathF.Max(1f, window), 0f, 1f);

        // Asymmetric strike curve: explosive snap (0..0.16) starting from travel(0)=0
        // (anticipation coil already handled the pull-back), brief peak hold (0.16..0.34),
        // damped return with slight negative rebound (0.34..1.0).
        float travel;
        float smear;
        if (ratio < 0.16f)
        {
            var u = ratio / 0.16f;
            var rawSnap = 1f - MathF.Pow(2f, -8f * u);
            var snap = rawSnap / (1f - 1f / 256f);
            travel = snap;
            smear = snap;
        }
        else if (ratio < 0.34f)
        {
            var u = (ratio - 0.16f) / 0.18f;
            travel = 1.0f - 0.06f * u;
            smear = 1.0f - 0.45f * u;
        }
        else
        {
            var u = (ratio - 0.34f) / 0.66f;
            var easeBack = 1f - (1f - u) * (1f - u);
            travel = 0.94f * (1f - easeBack) - 0.06f * MathF.Sin(MathF.PI * u) * (1f - u);
            smear = 0.55f * (1f - easeBack) - 0.18f * MathF.Sin(MathF.PI * u);
        }

        if (archetype == UnitMotionArchetype.Flying)
        {
            // Flyers dive sharply downward/forward on strike, then climb back smoothly.
            forwardPx = (style == AttackMotionStyle.Ranged ? 10.5f : 15.5f) * travel;
            liftPx = 24f * MathF.Max(-0.25f, travel); // positive Y = downward swoop dive
            scaleX = 1f + 0.11f * smear;
            scaleY = 1f - 0.08f * smear;
            rotationRad = 0.18f * travel;
            return;
        }

        if (style == AttackMotionStyle.Siege || archetype == UnitMotionArchetype.SiegeMachine)
        {
            forwardPx = -13.0f * travel;
            liftPx = -2.4f * smear;
            scaleX = 1f - 0.11f * smear;
            scaleY = 1f + 0.09f * smear;
            rotationRad = -0.095f * travel;
            return;
        }

        if (style == AttackMotionStyle.Ranged)
        {
            forwardPx = -7.0f * travel;
            liftPx = -1.4f * MathF.Max(0f, smear);
            scaleX = 1f - 0.065f * smear;
            scaleY = 1f + 0.06f * smear;
            rotationRad = -0.08f * travel;
            return;
        }

        if (style == AttackMotionStyle.Magic)
        {
            forwardPx = 6.5f * travel;
            liftPx = -5.5f * travel;
            scaleX = 1f + 0.065f * smear;
            scaleY = 1f + 0.085f * travel;
            rotationRad = 0.06f * travel;
            return;
        }

        var (peakFwd, peakStretchX, peakSquashY, peakRot, peakHop) = archetype switch
        {
            UnitMotionArchetype.CavalryFast => (18.5f, 0.145f, -0.11f, 0.145f, -5.0f),
            UnitMotionArchetype.HeavyBrute => (16.5f, 0.135f, -0.12f, 0.175f, -3.5f),
            _ => (14.5f, 0.125f, -0.10f, 0.130f, -3.0f),
        };

        forwardPx = peakFwd * travel;
        liftPx = peakHop * MathF.Max(0f, smear);
        scaleX = 1f + peakStretchX * smear;
        scaleY = 1f + peakSquashY * smear;
        rotationRad = peakRot * travel;
    }

    /// <summary>
    /// Enhanced hit reaction with micro-hitstop horizontal tremor and backward
    /// recoil tilt on top of flash, knockback, and squash.
    /// </summary>
    public static void ComputeHitImpactSnappy(
        float continuousTick,
        long lastHitTick,
        float damageFraction,
        float hitstopFreezeTicks,
        out float knockbackPx,
        out float jitterPx,
        out float flashStrength,
        out float squashScaleX,
        out float squashScaleY,
        out float recoilRotRad)
    {
        ComputeHitImpactFluid(
            continuousTick,
            lastHitTick,
            damageFraction,
            out knockbackPx,
            out flashStrength,
            out squashScaleX,
            out squashScaleY);
        jitterPx = 0f;
        recoilRotRad = 0f;

        if (lastHitTick < 0)
        {
            return;
        }

        var elapsed = continuousTick - lastHitTick;
        if (elapsed < 0f || elapsed >= 5.5f)
        {
            return;
        }

        var freeze = Math.Clamp(hitstopFreezeTicks, 0f, 2.0f);
        if (freeze > 0.1f && elapsed < freeze)
        {
            // High-frequency horizontal impact rattle during the freeze frames.
            jitterPx = MathF.Sin(elapsed * 26f) * (1.8f + MathF.Min(1.4f, damageFraction * 10f));
            flashStrength = MathF.Max(flashStrength, 0.95f);
        }

        if (elapsed < 4.5f)
        {
            var rt = MathF.Sin(MathF.PI * (elapsed / 4.5f));
            var rotAmp = Math.Clamp(0.08f + damageFraction * 0.75f, 0.08f, 0.20f);
            recoilRotRad = -rotAmp * rt; // negative = lean backward away from attacker
        }
    }

    /// <summary>
    /// Presentation-only aerial flight offset (zero sim impact):
    /// - While cruising (high moveBlend): sweeping S-curve vertical lane weave
    ///   (up to +/-34px Y) that visually breaks free of the narrow infantry strip.
    /// - While hovering in combat (low moveBlend): gentle figure-8 / elliptical
    ///   airborne orbit (+/-16px X, +/-11px Y) so flyers feel suspended in air.
    /// </summary>
    public static void ComputeAirborneFlightOffset(
        double timeSeconds,
        long instanceId,
        float moveBlend,
        float groundedBlend,
        out float offsetX,
        out float offsetY,
        out float bankRad)
    {
        var airFactor = Math.Clamp(1f - groundedBlend, 0f, 1f);
        if (airFactor <= 0.001f)
        {
            offsetX = 0f;
            offsetY = 0f;
            bankRad = 0f;
            return;
        }

        var move = Math.Clamp(moveBlend, 0f, 1f);
        var hover = 1f - move;
        var phase = (instanceId % 23) * 0.618f * MathF.Tau;
        var freq = 0.62f + (instanceId % 7) * 0.05f;
        var t = (float)timeSeconds * freq + phase;

        // Wide cruising lane weave (breaks out of ground troop queue).
        var laneBias = (((instanceId % 5) - 2) * 8.0f);
        var cruiseY = laneBias + MathF.Sin(t * 0.95f) * 20f;
        var cruiseX = MathF.Cos(t * 0.65f) * 4f;

        // Gentle hover orbit while holding position in combat.
        var orbitX = MathF.Sin(t * 1.25f) * 12.5f;
        var orbitY = laneBias * 0.55f + MathF.Sin(t * 2.5f) * 6.5f;

        offsetX = (cruiseX * move + orbitX * hover) * airFactor;
        offsetY = (cruiseY * move + orbitY * hover) * airFactor;
        bankRad = (MathF.Cos(t * 0.95f) * 0.025f * move + MathF.Cos(t * 1.25f) * 0.018f * hover) * airFactor;
    }

    // ---------------------------------------------------------------------
    // Iteration 82: Continuous frame stepping, popup scale, FX windows and
    // ground walk leg index from the shared smooth distance.
    // ---------------------------------------------------------------------

    /// <summary>
    /// Continuous popup scale: p=0 -&gt; 0.7, eases out to a smooth 1.12 peak at p=0.18,
    /// then returns smoothly to 1.0 by p=0.32 with zero-derivative joins (no 1.12-&gt;1 snap).
    /// </summary>
    public static float ComputePopupScale(float progress)
    {
        var p = Math.Clamp(progress, 0f, 1f);
        if (p < 0.18f)
        {
            var t = p / 0.18f;
            var inv = 1f - t;
            return 0.7f + 0.42f * (1f - inv * inv * inv);
        }

        if (p < 0.32f)
        {
            var u = (p - 0.18f) / 0.14f;
            var s = u * u * (3f - 2f * u);
            return 1.12f - 0.12f * s;
        }

        return 1f;
    }

    /// <summary>
    /// One-shot pixel FX frame from continuous elapsed ticks (never quantised to integer sim ticks).
    /// The final frame holds until elapsedTicks reaches animWindowTicks.
    /// </summary>
    public static int ComputeOneShotFxFrame(long elapsedTicks, int animWindowTicks, int frameCount) =>
        ComputeOneShotFxFrame((float)elapsedTicks, (float)animWindowTicks, frameCount);

    public static int ComputeOneShotFxFrame(float elapsedTicks, float animWindowTicks, int frameCount)
    {
        if (frameCount <= 1)
        {
            return 0;
        }

        var ratio = Math.Clamp(MathF.Max(0f, elapsedTicks) / MathF.Max(0.001f, animWindowTicks), 0f, 0.9999f);
        return Math.Clamp((int)(ratio * frameCount), 0, frameCount - 1);
    }

    /// <summary>Looping pixel FX frame (e.g. projectile spin) from continuous time.</summary>
    public static int ComputeLoopFxFrame(long tick, int ticksPerFrame, int frameCount) =>
        ComputeLoopFxFrame((float)tick, (float)ticksPerFrame, frameCount);

    public static int ComputeLoopFxFrame(float continuousTick, float ticksPerFrame, int frameCount)
    {
        if (frameCount <= 1)
        {
            return 0;
        }

        var step = MathF.Floor(MathF.Max(0f, continuousTick) / MathF.Max(0.05f, ticksPerFrame));
        return (int)(((long)step % frameCount + frameCount) % frameCount);
    }

    /// <summary>
    /// Recommended playback &amp; clean alpha-fade windows for the 61 pixel FX sets
    /// so bursts play near native cadence instead of 1s-per-frame slow paging.
    /// </summary>
    public static void ComputeSkillFxWindow(int frameCount, bool isAoe, out float animTicks, out float fadeTicks)
    {
        if (frameCount <= 4)
        {
            animTicks = 8f;
            fadeTicks = 4f;
        }
        else if (isAoe || frameCount >= 8)
        {
            animTicks = 16f;
            fadeTicks = 8f;
        }
        else
        {
            animTicks = 13f;
            fadeTicks = 6f;
        }
    }

    /// <summary>Iteration 86.8.4 (R3): single shared threshold for IsMoving and legacy walk-to-stance return.</summary>
    public const float MoveBlendActiveThreshold = 0.2f;

    /// <summary>Iteration 87: actionSet locomotion latch exit threshold & minimum hold so 1-3 tick crowd pauses never flip back to legacy walk frames.</summary>
    public const float MoveBlendExitThreshold = 0.04f;
    public const int MovePoseMinHoldTicks = 8;
    /// <summary>Run speed hysteresis exit threshold: enter run at >=285, leave run only below 265 (small slow debuffs on 285-300 speed units no longer toggle clips).</summary>
    public const float RunSpeedExitThreshold = 265f;

    /// <summary>Pure hysteresis latch for actionSet IsMoving (enter above MoveBlendActiveThreshold, exit below MoveBlendExitThreshold after min hold).</summary>
    public static bool ResolveLatchedMoving(bool previousLatchedMoving, int ticksSinceMoveLatched, float moveBlend)
    {
        if (!previousLatchedMoving)
        {
            return moveBlend > MoveBlendActiveThreshold;
        }

        return moveBlend >= MoveBlendExitThreshold || ticksSinceMoveLatched < MovePoseMinHoldTicks;
    }

    /// <summary>Pure hysteresis latch for run clip selection (only meaningful while IsMoving latch is active).</summary>
    public static bool ResolveRunClipLatched(bool previousRunLatched, float currentMoveSpeed, bool isMovingLatched)
    {
        if (!isMovingLatched)
        {
            return false;
        }

        return previousRunLatched ? currentMoveSpeed >= RunSpeedExitThreshold : currentMoveSpeed >= 285f;
    }

    /// <summary>Iteration 86.8.4 (R1): pixels of ground travel per walk frame (pre-85 cadence was 0.14s per frame).</summary>
    public const float GroundStrideSpeedFactor = 0.14f;

    /// <summary>Iteration 86.8.4 (R5): gentle turn squash initial scale and faster recovery rate (was 0.36 @ 9.5/s).</summary>
    public const float TurnFlipInitialScale = 0.88f;
    public const float TurnFlipRecoveryPerSecond = 14f;

    public static float ComputeGroundStride(float moveSpeed) =>
        Math.Clamp(moveSpeed * GroundStrideSpeedFactor, 34f, 68f);

    /// <summary>
    /// Ground walk leg frame derived from the exact same smoothDist as the body bob curve,
    /// so legs and body never drift apart. Returns to stance frame 0 below MoveBlendActiveThreshold
    /// (same threshold that gates IsMoving for custom actionSet locomotion, so legs never freeze mid-glide).
    /// </summary>
    public static int ComputeGroundWalkFrame(float smoothDist, float stride, int walkCount, float moveBlend)
    {
        if (walkCount <= 1 || moveBlend < MoveBlendActiveThreshold)
        {
            return 0;
        }

        return WalkFrameIndexByDistance(smoothDist, stride, walkCount);
    }

    // ---------------------------------------------------------------------
    // Iteration 82 A1/A3/A4: real hit classification, tier curves, camera trauma.
    // Pure & Godot-free (and UnitHitCategory is a plain C# enum in BastionCore).
    // ---------------------------------------------------------------------

    public static HitReactionTier ClassifyHitReaction(UnitHitFxEvent ev) =>
        ClassifyHitReaction(
            ev.Category,
            (float)ev.DamageFraction,
            ev.IsCrit,
            ev.IsBash,
            ev.IsBackstab,
            ev.WasEvaded,
            ev.FullyAbsorbedByShield);

    public static HitReactionTier ClassifyHitReaction(
        UnitHitCategory category,
        float damageFraction,
        bool isCrit = false,
        bool isBash = false,
        bool isBackstab = false,
        bool wasEvaded = false,
        bool fullyAbsorbedByShield = false)
    {
        if (wasEvaded)
        {
            return HitReactionTier.Evaded;
        }

        if (fullyAbsorbedByShield || category == UnitHitCategory.Shield)
        {
            return HitReactionTier.Shielded;
        }

        if (category == UnitHitCategory.Dot)
        {
            return HitReactionTier.Dot;
        }

        var frac = MathF.Max(0f, damageFraction);
        if (isCrit || isBash || isBackstab || frac >= 0.05f)
        {
            return HitReactionTier.Heavy;
        }

        if (frac >= 0.03f)
        {
            return HitReactionTier.Medium;
        }

        return frac > 0.0001f ? HitReactionTier.Light : HitReactionTier.None;
    }

    /// <summary>
    /// Hit reaction pose from effective (already hitstop-remapped) elapsed ticks.
    /// KnockbackPx is signed screen-space offset pointing away from the source
    /// (directionSign = Sign(targetX - sourceX)); RecoilRotRad is screen-space radian
    /// leaning the head back by inertia (opposite to push direction).
    /// Dot/Evaded have zero knockback/squash/recoil/jitter; Light curves map from 0 with
    /// no 0.55/0.08 floor so 1-point grazes do not snap a 4.6-degree tilt.
    /// </summary>
    public static HitImpactPose ComputeHitImpactReaction(
        float effectiveElapsedTicks,
        float damageFraction,
        HitReactionTier tier,
        float directionSign)
    {
        var dir = directionSign >= 0f ? 1f : -1f;
        if (directionSign == 0f)
        {
            dir = 1f;
        }

        var e = MathF.Max(0f, effectiveElapsedTicks);
        var frac = MathF.Max(0f, damageFraction);

        if (tier is HitReactionTier.None or HitReactionTier.Evaded)
        {
            return new HitImpactPose(0f, 0f, 0f, 1f, 1f, 0f, false);
        }

        if (tier == HitReactionTier.Dot)
        {
            // 2-tick faint elemental glow; zero displacement/tilt/squash, never white flash.
            var glow = e < 2.2f ? 0.45f * (1f - e / 2.2f) : 0f;
            return new HitImpactPose(0f, 0f, glow, 1f, 1f, 0f, false);
        }

        if (tier == HitReactionTier.Shielded)
        {
            var ripple = e < 5.5f ? Math.Clamp(1f - e / 5.5f, 0f, 1f) : 0f;
            return new HitImpactPose(0f, 0f, ripple, 1f, 1f, 0f, true);
        }

        if (tier == HitReactionTier.Light)
        {
            var strength = Math.Clamp(frac * 9f, 0f, 1.5f);
            var knock = e < 5f ? dir * (9f * strength * (1f - e / 5f) * (1f - e / 5f)) : 0f;
            var flash = e < 1.5f ? 0.48f * (1f - e / 1.5f) : 0f;
            var st = e < 3.8f ? MathF.Sin(MathF.PI * (e / 3.8f)) : 0f;
            var amp = Math.Clamp(frac * 1.2f, 0f, 0.08f) * st;
            var rotAmp = Math.Clamp(frac * 0.7f, 0f, 0.08f);
            var recoil = e < 4.5f ? -dir * rotAmp * MathF.Sin(MathF.PI * (e / 4.5f)) : 0f;
            return new HitImpactPose(knock, 0f, flash, 1f - amp, 1f + amp * 0.85f, recoil, false);
        }

        if (tier == HitReactionTier.Medium)
        {
            var strength = Math.Clamp(frac * 9f, 0f, 2.2f);
            var knock = e < 5f ? dir * (9.5f * strength * (1f - e / 5f) * (1f - e / 5f)) : 0f;
            var flash = e < 3f ? 0.80f * (1f - e / 3f) : 0f;
            var st = e < 3.8f ? MathF.Sin(MathF.PI * (e / 3.8f)) : 0f;
            var amp = Math.Clamp(frac * 1.2f, 0f, 0.11f) * st;
            var rotAmp = Math.Clamp(frac * 0.7f, 0f, 0.14f);
            var recoil = e < 4.5f ? -dir * rotAmp * MathF.Sin(MathF.PI * (e / 4.5f)) : 0f;
            return new HitImpactPose(knock, 0f, flash, 1f - amp, 1f + amp * 0.85f, recoil, false);
        }

        // Heavy: crit / backstab / bash / heavy blow >=5% -> bright flash + strong recoil.
        var heavyStrength = Math.Clamp(frac * 10f, 0.9f, 2.6f);
        var heavyKnock = e < 5f ? dir * (10f * heavyStrength * (1f - e / 5f) * (1f - e / 5f)) : 0f;
        var heavyFlash = e < 3.5f ? Math.Clamp(1f - e / 3.5f, 0f, 1f) : 0f;
        var heavySt = e < 3.8f ? MathF.Sin(MathF.PI * (e / 3.8f)) : 0f;
        var heavyAmp = Math.Clamp(0.08f + frac * 0.6f, 0.08f, 0.16f) * heavySt;
        var heavyRotAmp = Math.Clamp(0.10f + frac * 0.5f, 0.10f, 0.20f);
        var heavyRecoil = e < 4.5f ? -dir * heavyRotAmp * MathF.Sin(MathF.PI * (e / 4.5f)) : 0f;
        return new HitImpactPose(heavyKnock, 0f, heavyFlash, 1f - heavyAmp, 1f + heavyAmp * 0.85f, heavyRecoil, false);
    }

    public static HitImpactPose ComputeHitImpactReaction(
        float rawElapsedTicks,
        float freezeTicks,
        float damageFraction,
        HitReactionTier tier,
        float directionSign)
    {
        var effective = ApplyHitstopFreeze(rawElapsedTicks, freezeTicks);
        return ComputeHitImpactReaction(effective, damageFraction, tier, directionSign);
    }

    /// <summary>
    /// Trauma-driven camera shake offset in screen pixels (iteration 82 A4):
    /// amplitude = 6 * trauma^2 (max 6px), driven by continuous visualSeconds with
    /// dual-frequency incommensurate sines. Never touches Engine.TimeScale.
    /// </summary>
    public static void ComputeCameraShakeOffset(
        double visualSeconds,
        float trauma,
        out float offsetX,
        out float offsetY)
    {
        var t = Math.Clamp(trauma, 0f, 1f);
        if (t <= 0f)
        {
            offsetX = 0f;
            offsetY = 0f;
            return;
        }

        var amp = MaxCameraShakePx * t * t;
        var s = (float)visualSeconds;
        offsetX = amp * (0.68f * MathF.Sin(s * 47.3f) + 0.32f * MathF.Sin(s * 83.1f + 1.7f));
        offsetY = amp * (0.68f * MathF.Sin(s * 53.9f + 2.3f) + 0.32f * MathF.Sin(s * 91.7f + 0.4f));
    }

    public static float ComputeCameraShakeDecay(float trauma, double dtSeconds) =>
        Math.Clamp(trauma, 0f, 1f) * (float)Math.Exp(-Math.Max(0.0, dtSeconds) * 12.0);

    /// <summary>
    /// Advances camera trauma by exp(-dt*12) decay and adds clamped per-frame impulse
    /// (single-frame sum capped at 1.0). When enabled=false (capture/smoke/probe) trauma
    /// is always exactly 0.
    /// </summary>
    public static float StepCameraTrauma(
        float currentTrauma,
        double dtSeconds,
        float frameImpulse,
        bool enabled)
    {
        if (!enabled)
        {
            return 0f;
        }

        var decayed = ComputeCameraShakeDecay(currentTrauma, dtSeconds);
        return Math.Clamp(decayed + Math.Clamp(frameImpulse, 0f, 1f), 0f, 1f);
    }

    /// <summary>
    /// Viewport gating for camera shake impulses: full base amount at screen center,
    /// linearly fading to 0 at 1.0x half visible world width; sources outside the
    /// viewport contribute exactly 0 (off-screen brawls never shake the player's view).
    /// </summary>
    public static float ComputeViewportShakeContribution(
        double sourceWorldX,
        double cameraCenterWorldX,
        float halfVisibleWorldWidth,
        float baseAmount)
    {
        if (halfVisibleWorldWidth <= 0f || baseAmount <= 0f)
        {
            return 0f;
        }

        var dist = Math.Abs(sourceWorldX - cameraCenterWorldX);
        if (dist >= halfVisibleWorldWidth)
        {
            return 0f;
        }

        var falloff = 1f - (float)(dist / halfVisibleWorldWidth);
        return Math.Clamp(baseAmount * falloff, 0f, 1f);
    }
}

public readonly record struct HitImpactPose(
    float KnockbackPx,
    float JitterPx,
    float FlashStrength,
    float SquashScaleX,
    float SquashScaleY,
    float RecoilRotRad,
    bool ShieldRipple);
