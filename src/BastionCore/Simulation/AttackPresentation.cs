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

    /// <summary>
    /// Presentation impact delay in ticks (iteration 82 A2): melee contacts at tick 0,
    /// projectiles land at round(max(0.24, TravelSeconds) * 25). Uses world distance so
    /// BastionCore and BattleView compute the exact same duration.
    /// </summary>
    public int ImpactDelayTicks(double worldDistance)
    {
        if (IsMelee)
        {
            return 0;
        }

        var durationSeconds = Math.Max(0.24, TravelSeconds(worldDistance));
        return Math.Max(1, (int)Math.Round(durationSeconds * SimConstants.TicksPerSecond, MidpointRounding.AwayFromZero));
    }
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

    /// <summary>
    /// Resolves the visual profile for the weapon actually used this swing (iteration 82 A2).
    /// Leaves <see cref="Resolve"/> untouched for locked starter mappings; when the unit
    /// fires a different attack (e.g. anti-air secondary weapon) it routes by that weapon.
    /// </summary>
    public static AttackFxProfile ResolveForAttack(UnitDefinition unit, AttackProfile? attack)
    {
        if (attack is null)
        {
            return Resolve(unit);
        }

        if (attack.Range <= 150.0)
        {
            return Slash;
        }

        var primary = unit.PrimaryAttack;
        var sameTrait = Math.Abs(attack.Range - primary.Range) < 1e-6 &&
                        attack.Type == primary.Type &&
                        string.Equals(attack.WeaponKind, primary.WeaponKind, StringComparison.OrdinalIgnoreCase);
        return sameTrait ? Resolve(unit) : ResolveByAttack(unit, attack);
    }

    private static AttackFxProfile ResolveByTrait(UnitDefinition unit) =>
        ResolveByAttack(unit, unit.PrimaryAttack);

    private static AttackFxProfile ResolveByAttack(UnitDefinition unit, AttackProfile atk)
    {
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
    double ToY,
    AttackProfile? Weapon = null,
    double EffectiveCooldownSeconds = 0,
    int ImpactDelayTicks = 0)
{
    /// <summary>True when the weapon's primary target evaded; impact sparks/bursts must be suppressed.</summary>
    public bool Evaded { get; internal set; }
}
