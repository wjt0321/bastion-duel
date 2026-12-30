using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

/// <summary>Godot-free audio decision kinds for material impact sounds (iteration 83.2). Main maps to SoundCue.</summary>
public enum ImpactAudioKind
{
    None,
    LegacyFallback,
    LegacyReflect,
    LegacySpellHit,
    MeleeArmor,
    MeleeSoft,
    ArrowSoft,
    BulletChassis,
    ShellStone,
    ShieldAbsorb,
    LegacyMagicImpact,
}

public readonly record struct ImpactAudioDecision(
    ImpactAudioKind Kind,
    float PitchScale,
    string CooldownGroup,
    double CooldownMs,
    float GainMultiplier,
    bool HighImportance);

public enum MaterialVisualKind
{
    MetalSparks,
    FleshPuff,
    MechChips,
    StoneDebris,
}

/// <summary>Godot-free visual style for impact sparks/shards so material reads without sound.</summary>
public readonly record struct MaterialVisualStyle(
    MaterialVisualKind Kind,
    byte R,
    byte G,
    byte B,
    int ShardCount,
    float RingScale,
    float ShardSpeedPxPerTick,
    float LifeTicks);

/// <summary>
/// Single presentation clock + material routing for 83.2.
/// Pure C# (no Godot): linked into BastionCore.Tests for deterministic verification.
/// </summary>
public static class ImpactMaterialLogic
{
    public const double SecondsPerTick = 1.0 / 25.0;

    /// <summary>Continuous game-clock tick shared by visuals, hit reactions and impact audio.</summary>
    /// <summary>Shell/rocket ground bursts always shower stone debris on impact; bullets/arrows use target surface material.</summary>
    public static HitMaterialKind? ResolveProjectileShardMaterial(AttackFxKind kind, HitMaterialKind? linkedTargetMaterial)
    {
        if (kind is AttackFxKind.MortarShell or AttackFxKind.Rocket)
        {
            return HitMaterialKind.StoneGround;
        }

        return linkedTargetMaterial;
    }

    public static double ContinuousTick(long simTick, double renderAlpha, bool paused) =>
        simTick + (paused ? 0.0 : Math.Clamp(renderAlpha, 0.0, 0.999));

    public static bool IsImpactDue(long impactTick, double continuousTick) => continuousTick >= impactTick;

    /// <summary>
    /// Single-source due-event drain: both hit visual reactions and impact audio consume from the
    /// exact same due list for the render frame, so visual hit and impact sound cannot drift by tick gates.
    /// Order of `source` is preserved in `results`.
    /// </summary>
    public static void DrainDueEvents<T>(
        List<T> pending,
        List<T> results,
        Func<T, long> impactTickSelector,
        double continuousTick)
    {
        results.Clear();
        for (var i = 0; i < pending.Count; i++)
        {
            var item = pending[i];
            if (impactTickSelector(item) <= continuousTick)
            {
                results.Add(item);
                pending.RemoveAt(i);
                i--;
            }
        }
    }

    public static float ImpactAgeTicks(long eventTick, int impactDelayTicks, double continuousTick) =>
        (float)(continuousTick - (eventTick + Math.Max(0, impactDelayTicks)));

    /// <summary>Projectile flight duration in seconds locked to integer ImpactDelayTicks (eliminates up to 0.5 tick float mismatch).</summary>
    public static float LockedFlightSeconds(int impactDelayTicks) =>
        (float)(Math.Max(1, impactDelayTicks) * SecondsPerTick);

    public static ImpactAudioDecision ResolveImpactAudio(
        UnitHitFxEvent ev,
        AttackFxProfile? linkedAttackProfile,
        bool linkedAttackIsMelee,
        bool isBulletLikeProjectile)
    {
        if (ev.WasEvaded || ev.Category == UnitHitCategory.Dot)
        {
            return new ImpactAudioDecision(ImpactAudioKind.None, 1f, string.Empty, 0, 0f, false);
        }

        if (ev.FullyAbsorbedByShield || ev.Category == UnitHitCategory.Shield)
        {
            return new ImpactAudioDecision(ImpactAudioKind.ShieldAbsorb, 1.0f, "shield_absorb", 180.0, 0.95f, false);
        }

        if (ev.Category == UnitHitCategory.Reflect)
        {
            return new ImpactAudioDecision(ImpactAudioKind.LegacyReflect, 1.32f, "reflect_hit", 180.0, 0.75f, false);
        }

        if (ev.AttackFxEventId > 0 && linkedAttackProfile is null)
        {
            return new ImpactAudioDecision(ImpactAudioKind.LegacyFallback, 1.2f, "melee_fallback", 180.0, 0.5f, false);
        }

        if (ev.AttackFxEventId > 0 && linkedAttackProfile is { } profile)
        {
            if (linkedAttackIsMelee)
            {
                // Single base body per hit: replace generic melee thud with surface-specific strike sound.
                return ev.TargetMaterial switch
                {
                    HitMaterialKind.MetalArmor => new ImpactAudioDecision(ImpactAudioKind.MeleeArmor, 1.0f, "melee_base", 65.0, 1.0f, true),
                    HitMaterialKind.MechChassis => new ImpactAudioDecision(ImpactAudioKind.MeleeArmor, 0.86f, "melee_base", 65.0, 1.0f, true),
                    _ => new ImpactAudioDecision(ImpactAudioKind.MeleeSoft, 1.0f, "melee_base", 65.0, 1.0f, true),
                };
            }

            if (profile.Kind is AttackFxKind.MortarShell or AttackFxKind.Rocket)
            {
                // Cannon/mortar ground & masonry burst with embedded rock debris (one body, ImpactTick aligned).
                return new ImpactAudioDecision(ImpactAudioKind.ShellStone, 1.0f, "siege_explosion", 200.0, 1.0f, true);
            }

            if (profile.Kind is AttackFxKind.Fireball or AttackFxKind.FrostBolt or AttackFxKind.ShadowOrb or AttackFxKind.EnergyBeam)
            {
                // Arcane projectile impact burst (keeps 82 elemental pitch map, locked to the same shared clock).
                var magicPitch = profile.Kind switch
                {
                    AttackFxKind.Fireball => 0.9f,
                    AttackFxKind.FrostBolt => 1.25f,
                    AttackFxKind.ShadowOrb => 0.85f,
                    _ => 1.4f,
                };
                return new ImpactAudioDecision(ImpactAudioKind.LegacyMagicImpact, magicPitch, "magic_impact", 200.0, 0.55f, false);
            }

            return ev.TargetMaterial switch
            {
                HitMaterialKind.MechChassis => new ImpactAudioDecision(ImpactAudioKind.BulletChassis, 1.0f, "bullet_chassis", 90.0, 0.85f, false),
                HitMaterialKind.MetalArmor => new ImpactAudioDecision(ImpactAudioKind.BulletChassis, 1.08f, "bullet_chassis", 90.0, 0.85f, false),
                _ => new ImpactAudioDecision(ImpactAudioKind.ArrowSoft, isBulletLikeProjectile ? 1.14f : 1.0f, "arrow_soft", 90.0, 0.8f, false),
            };
        }

        if (ev.Category == UnitHitCategory.Spell && ev.DamageFraction >= 0.05)
        {
            return new ImpactAudioDecision(ImpactAudioKind.LegacySpellHit, 1.1f, "spell_hit", 240.0, 0.4f, false);
        }

        return new ImpactAudioDecision(ImpactAudioKind.None, 1f, string.Empty, 0, 0f, false);
    }

    public static MaterialVisualStyle ResolveMaterialVisual(HitMaterialKind material, bool isHeavyOrSiege) => material switch
    {
        HitMaterialKind.MetalArmor => new MaterialVisualStyle(
            MaterialVisualKind.MetalSparks, 255, 226, 132, isHeavyOrSiege ? 8 : 6, 1.05f, 7.5f, 6.0f),
        HitMaterialKind.MechChassis => new MaterialVisualStyle(
            MaterialVisualKind.MechChips, 126, 232, 255, isHeavyOrSiege ? 7 : 5, 0.95f, 6.5f, 6.5f),
        HitMaterialKind.StoneGround => new MaterialVisualStyle(
            MaterialVisualKind.StoneDebris, 230, 214, 178, isHeavyOrSiege ? 8 : 5, 1.2f, 5.5f, 8.0f),
        _ => new MaterialVisualStyle(
            MaterialVisualKind.FleshPuff, 214, 84, 70, isHeavyOrSiege ? 6 : 4, 0.8f, 4.5f, 5.5f),
    };

    /// <summary>Deterministic shard direction fan anchored on event id (never System.HashCode / RNG).</summary>
    public static Vector2Like[] ShardDirections(long eventId, int count)
    {
        if (count <= 0)
        {
            return Array.Empty<Vector2Like>();
        }

        var hash = unchecked((ulong)eventId * 2654435761UL + 0x9E3779B97F4A7C15UL);
        var jitter = ((hash >> 16) & 0xFF) / 255.0 * (Math.PI * 2.0);
        var result = new Vector2Like[count];
        for (var i = 0; i < count; i++)
        {
            var angle = jitter + i * Math.PI * 2.0 / count;
            result[i] = new Vector2Like((float)Math.Cos(angle), (float)Math.Sin(angle));
        }

        return result;
    }
}

public readonly record struct Vector2Like(float X, float Y);
