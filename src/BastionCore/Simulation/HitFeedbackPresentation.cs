namespace BastionDuel.Core.Simulation;

/// <summary>
/// Presentation-only category of a unit damage or avoidance event (iteration 82 A1).
/// Never participates in damage, armor, cooldown or AI decisions.
/// </summary>
public enum UnitHitCategory
{
    Weapon,
    Spell,
    Dot,
    Splash,
    Reflect,
    Shield,
}

/// <summary>
/// Element tint used by weak DoT glows and impact accents so poison/burn ticks do
/// not flash flesh-white like weapon hits.
/// </summary>
public enum HitElementKind
{
    Physical,
    Fire,
    Poison,
    Frost,
    Arcane,
}

public static class HitFxCatalog
{
    public const int MaxEventAgeTicks = 45;
}

/// <summary>
/// Read-only real hit event emitted alongside core damage resolution (iteration 82 A1).
/// Retained for HitFxCatalog.MaxEventAgeTicks with a monotonically increasing EventId
/// so presentation layers never miss multi-step hits at 1.5x/2x speed.
/// ImpactDelayTicks delays only visual/audio consumption to projectile impact time;
/// core damage still settles on its scheduled tick and RNG is never consumed here.
/// </summary>
public sealed record UnitHitFxEvent(
    long EventId,
    long Tick,
    long? SourceInstanceId,
    double SourceX,
    double SourceY,
    long TargetInstanceId,
    double TargetX,
    double TargetY,
    double Amount,
    double DamageFraction,
    UnitHitCategory Category,
    bool IsCrit,
    bool IsBash,
    bool IsBackstab,
    bool WasEvaded,
    bool FullyAbsorbedByShield,
    int ImpactDelayTicks,
    long AttackFxEventId = 0,
    HitElementKind Element = HitElementKind.Physical)
{
    public long ImpactTick => Tick + ImpactDelayTicks;
}

/// <summary>
/// Read-only building (and castle) damage event snapshot. Position/radius are captured
/// at emission time so destruction bursts never depend on a slot that just became null.
/// </summary>
public sealed record BuildingHitFxEvent(
    long EventId,
    long Tick,
    FactionId Owner,
    double TargetX,
    double TargetY,
    double Radius,
    double Amount,
    bool IsDestroyed,
    bool IsCastle = false,
    int ImpactDelayTicks = 0,
    int SlotIndex = -1)
{
    public long ImpactTick => Tick + ImpactDelayTicks;
}

/// <summary>
/// Internal presentation metadata threaded through DamageUnit/ApplySpellDamage so the
/// choke point can emit precise categories, crit/bash flags and impact delays.
/// Pure data; never read by damage or RNG code paths.
/// </summary>
public sealed record HitFeedbackContext(UnitHitCategory Category)
{
    public bool IsCrit { get; init; }
    public bool IsBash { get; init; }
    public bool IsBackstab { get; init; }
    public bool WasEvaded { get; init; }
    public bool FullyAbsorbedByShield { get; init; }
    public int ImpactDelayTicks { get; init; }
    public long AttackFxEventId { get; init; }
    public HitElementKind Element { get; init; } = HitElementKind.Physical;
    public long? SourceInstanceId { get; init; }
    public double? SourceX { get; init; }
    public double? SourceY { get; init; }
}

/// <summary>Presentation-only technology completion event (never consumed by rules or RNG).</summary>
public readonly record struct TechCompletedEvent(
    long EventId,
    long Tick,
    FactionId Owner,
    int TechLevel,
    string BuildingId);

/// <summary>
/// Presentation-only building completion event using snapshot coordinates (never holds BuildingState
/// references after demolition). IsNewConstruction excludes upgrades and the nuclear launcher item.
/// </summary>
public readonly record struct BuildingCompletedEvent(
    long EventId,
    long Tick,
    FactionId Owner,
    double CenterX,
    double CenterY,
    bool IsUpgrade,
    bool IsNewConstruction,
    string BuildingId);
