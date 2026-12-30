namespace BastionDuel.Core.Simulation;

/// <summary>
/// Presentation-only ability cast/trigger cues. These events never feed
/// combat, cooldowns or AI; the painted view reads them to show when an
/// active skill fired. GetStatuses remains the negative-status channel.
/// </summary>
public enum AbilityFxKind
{
    InnerFire,
    AutoHeal,
    HealWard,
    HexWard,
    VoodooHex,
    Berserk,
    Grounding,
    FrostArmor,
    FrostNova,
    Howl,
    Stomp,
    FrostFreeze,
    HealingWave,
    SunStrike,
    FaerieFire,
    Sleep,
    PhoenixMark,
    PhaseShift,
    Sheep,
    Beam,
    GraceRevive,
    NagaPurge,
    NagaSummon,
    NagaManaShield,
    NagaCarapaceOrb,
    NagaPyramid,
    NagaTidalWave,
    NagaCharm,
    ChaosSpell,
    ChaosSummon,
    ChaosRoar,
    UndeadRaise,
    UndeadSpell,
    UndeadRot,
    FallenImpale,
    FallenIncinerate,
    FallenCorruption,
    ChainLightning,
    BreathCone,
    CleaveArc,
    DeathExplosion,
    Resurrect,
    MagicBurst,
    GuardTowerBolt,
    MechGrenadeBlast,
    AntiAirRocket,
    LineSpillBeam,
    MechShieldApply,
    MechShieldBreak,
    NorthFrostArrow,
    NorthMushroomZap,
    ManaBurn,
    PulverizeWave,
}

public static class AbilityFxCatalog
{
    public const int MaxEventAgeTicks = 75;
}

/// <summary>Immutable snapshot of one successful ability cast or trigger.</summary>
public sealed record AbilityFxEvent(
    long EventId,
    long Tick,
    AbilityFxKind Kind,
    FactionId Owner,
    long SourceInstanceId,
    string SourceUnitId,
    long? TargetInstanceId,
    double FromX,
    double FromY,
    double ToX,
    double ToY,
    double Radius,
    bool DrivesCastAnimation = false);

/// <summary>Read-only snapshot of one in-flight mechanical grenade.</summary>
public sealed record MechGrenadeSnapshot(
    FactionId Owner,
    double FromX,
    double FromY,
    double ToX,
    double ToY,
    long FiredTick,
    long ImpactTick,
    double Radius);

/// <summary>Read-only snapshot of one living A095 ward on the field.</summary>
public sealed record OrcWardSnapshot(
    FactionId Owner,
    long SourceInstanceId,
    BattleLane Lane,
    double X,
    double Y,
    bool IsHex,
    double Radius,
    double OuterRadius,
    long CreatedAtTick,
    long ExpiresAtTick);

public sealed partial class BattleSimulation
{
    private readonly List<AbilityFxEvent> _abilityFx = new();
    private long _nextAbilityFxId;

    /// <summary>
    /// Recent ability cast/trigger cues for the painted view. Presentation
    /// history only: none of its values feed combat or AI.
    /// </summary>
    public IReadOnlyList<AbilityFxEvent> RecentAbilityFx => _abilityFx;

    private void RecordAbilityFx(
        AbilityFxKind kind,
        UnitState source,
        UnitState? target,
        double fromX,
        double fromY,
        double toX,
        double toY,
        double radius = 0.0,
        bool drivesCastAnimation = false)
    {
        _nextAbilityFxId++;
        _abilityFx.Add(new AbilityFxEvent(
            EventId: _nextAbilityFxId,
            Tick: Tick,
            Kind: kind,
            Owner: source.Owner,
            SourceInstanceId: source.InstanceId,
            SourceUnitId: source.Definition.Id,
            TargetInstanceId: target?.InstanceId,
            FromX: fromX,
            FromY: fromY,
            ToX: toX,
            ToY: toY,
            Radius: radius,
            DrivesCastAnimation: drivesCastAnimation));
    }

    private void RecordFactionAbilityFx(
        AbilityFxKind kind,
        FactionId owner,
        double fromX,
        double fromY,
        double toX,
        double toY,
        double radius = 0.0)
    {
        _nextAbilityFxId++;
        _abilityFx.Add(new AbilityFxEvent(
            EventId: _nextAbilityFxId,
            Tick: Tick,
            Kind: kind,
            Owner: owner,
            SourceInstanceId: 0,
            SourceUnitId: string.Empty,
            TargetInstanceId: null,
            FromX: fromX,
            FromY: fromY,
            ToX: toX,
            ToY: toY,
            Radius: radius));
    }

    /// <summary>True while an applied Ainf/A03K family blessing is active on the unit.</summary>
    public bool HasInnerFireBlessing(long unitInstanceId) =>
        _innerFireBuffs.TryGetValue(unitInstanceId, out var buff) && Tick < buff.ExpiresAtTick;

    /// <summary>True while Absk kill-triggered berserk is active on the unit.</summary>
    public bool IsBerserkActive(UnitState unit) => Tick < unit.BerserkExpiresAtTick;

    /// <summary>True while A0EV/A0EX voodoo hex has an active timer on the living unit.</summary>
    public bool IsVoodooHexed(long unitInstanceId)
    {
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.InstanceId == unitInstanceId)
            {
                return unit.VoodooArmorShredTicksRemaining > 0;
            }
        }

        return false;
    }

    /// <summary>True while Aweb/Aens grounding keeps the unit on the ground.</summary>
    public bool IsGrounded(UnitState unit) => unit.GroundedTicksRemaining > 0;
}
