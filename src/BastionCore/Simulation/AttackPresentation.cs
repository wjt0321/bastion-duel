using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Presentation-only silhouettes for a basic weapon attack. The kind and
/// timing parameters are defined in this catalog; this table never
/// participates in hit, damage, cooldown or AI decisions.
/// </summary>
public sealed record AttackFxProfile(
    AttackFxKind Kind,
    double ProjectileSpeed,
    double ArcFactor,
    bool IsMelee)
{
    public double TravelSeconds(double distance)
    {
        if (IsMelee)
        {
            return 0.20;
        }

        var finiteDistance = double.IsFinite(distance) ? Math.Max(0.0, distance) : 0.0;
        return Math.Clamp(finiteDistance / ProjectileSpeed, 0.16, 0.72);
    }

    public int DurationTicks(double distance) =>
        Math.Max(1, (int)Math.Ceiling(TravelSeconds(distance) * SimConstants.TicksPerSecond - 1e-9));
}

public enum AttackFxKind
{
    MeleeSlash,
    Arrow,
    Fireball,
    GryphonBolt,
    MortarShell,
    Rocket,
    RifleShot,
    FrostBolt,
    ShadowOrb,
    EnergyBeam,
}

/// <summary>
/// Authored procedural attack silhouettes. All non-melee timings below are
/// the projectile speed values of the presentation model; ArcFactor is its
/// arc value. The view paints distinct geometric bullets instead of
/// shipping external art assets.
/// </summary>
public static class AttackFxCatalog
{
    public const int MaxEventAgeTicks = 60;

    private static readonly AttackFxProfile Slash = new(AttackFxKind.MeleeSlash, 0.0, 0.0, true);
    private static readonly AttackFxProfile Arrow = new(AttackFxKind.Arrow, 1000.0, 0.20, false);
    private static readonly AttackFxProfile Fireball = new(AttackFxKind.Fireball, 1300.0, 0.15, false);
    private static readonly AttackFxProfile GryphonBolt = new(AttackFxKind.GryphonBolt, 1100.0, 0.15, false);
    private static readonly AttackFxProfile MortarShell = new(AttackFxKind.MortarShell, 900.0, 0.35, false);
    private static readonly AttackFxProfile Rocket = new(AttackFxKind.Rocket, 1800.0, 0.0, false);
    private static readonly AttackFxProfile RifleShot = new(AttackFxKind.RifleShot, 1900.0, 0.20, false);
    private static readonly AttackFxProfile FrostBolt = new(AttackFxKind.FrostBolt, 1150.0, 0.14, false);
    private static readonly AttackFxProfile ShadowOrb = new(AttackFxKind.ShadowOrb, 1100.0, 0.16, false);
    private static readonly AttackFxProfile EnergyBeam = new(AttackFxKind.EnergyBeam, 1750.0, 0.04, false);

    /// <summary>
    /// Named starter units keep their explicit profiles. All other units are
    /// routed by range, attack type, race and mechanical flag so artillery,
    /// tanks, frost mages and shadow casters no longer fall back to arrows.
    /// </summary>
    public static AttackFxProfile Resolve(UnitDefinition unit) => unit.Id switch
    {
        "hfoo" or "h03A" or "h027" => Slash,
        "hrif" => Arrow,
        "h013" or "n001" or "n028" or "n02H" => Fireball,
        "u000" or "n010" or "n02M" => FrostBolt,
        "n01B" or "n01D" => ShadowOrb,
        "h016" or "h00Y" or "n00H" => GryphonBolt,
        "e000" => EnergyBeam,
        "hmtm" => MortarShell,
        "h0A2" => Rocket,
        "h05C" => RifleShot,
        _ => ResolveByTrait(unit),
    };

    private static AttackFxProfile ResolveByTrait(UnitDefinition unit)
    {
        var atk = unit.PrimaryAttack;
        if (atk.Range <= 150.0)
        {
            return Slash;
        }

        if (atk.Type == AttackType.Siege)
        {
            return MortarShell;
        }

        if (unit.IsMechanical)
        {
            if (atk.Type == AttackType.Magic)
            {
                return EnergyBeam;
            }

            return string.Equals(atk.WeaponKind, "instant", StringComparison.OrdinalIgnoreCase)
                ? RifleShot
                : Rocket;
        }

        if (atk.Type == AttackType.Magic)
        {
            return unit.Race switch
            {
                "北方" => FrostBolt,
                "不死" or "混亂" or "墮落" => ShadowOrb,
                "精靈" => EnergyBeam,
                "納迦" => GryphonBolt,
                _ => Fireball,
            };
        }

        return Arrow;
    }
}

/// <summary>
/// Snapshot of one basic-weapon launch. Damage and hit resolution stay in the
/// frozen tick-based combat core; the view uses these immutable facts only to
/// draw the firing flash, flight trace and impact spark.
/// </summary>
public sealed record AttackFxEvent(
    long EventId,
    long Tick,
    FactionId Owner,
    long AttackerInstanceId,
    string UnitId,
    AttackFxProfile Profile,
    long? TargetInstanceId,
    double FromX,
    double FromY,
    double ToX,
    double ToY);
