using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Pure target-selection and splash-falloff rules. BattleSimulation uses these
/// helpers; tests can exercise them without constructing a battle.
/// </summary>
public static class CombatTargeting
{
    public static bool CanTarget(AttackProfile attack, string targetType) =>
        attack.Targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Unit-aware targeting gate: enforces weapon target masks and prevents
    /// ground melee units (non-flying, range &lt;= 150, normal weapon) from
    /// punching airborne targets.
    /// </summary>
    public static bool CanUnitTarget(UnitDefinition attacker, AttackProfile attack, string targetType)
    {
        if (!CanTarget(attack, targetType))
        {
            return false;
        }

        if (!attacker.IsFlying &&
            string.Equals(targetType, "air", StringComparison.OrdinalIgnoreCase) &&
            attack.Range <= 150.0 + 1e-9 &&
            string.Equals(attack.WeaponKind, "normal", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns the first enabled attack (canonical slot order) whose target set
    /// admits the target type and whose range/minimum range brackets the
    /// distance. Null means the attacker cannot use any weapon on this target.
    /// </summary>
    public static AttackProfile? SelectAttack(UnitDefinition attacker, string targetType, double distance)
    {
        foreach (var attack in attacker.Attacks)
        {
            if (!CanUnitTarget(attacker, attack, targetType) ||
                distance > attack.Range + 1e-9 ||
                distance + 1e-9 < attack.MinRange)
            {
                continue;
            }

            return attack;
        }

        return null;
    }

    public static AttackProfile? FirstAttackAgainstType(UnitDefinition attacker, string targetType)
    {
        foreach (var attack in attacker.Attacks)
        {
            if (CanUnitTarget(attacker, attack, targetType))
            {
                return attack;
            }
        }

        return null;
    }

    /// <summary>Splash multiplier at a distance from the primary target.</summary>
    public static double SplashFactor(AttackProfile attack, double distance)
    {
        if (attack.FullDamageArea > 0 && distance <= attack.FullDamageArea + 1e-9)
        {
            return 1.0;
        }

        if (attack.HalfDamageArea > 0 && distance <= attack.HalfDamageArea + 1e-9)
        {
            return attack.HalfDamageFactor;
        }

        if (attack.QuarterDamageArea > 0 && distance <= attack.QuarterDamageArea + 1e-9)
        {
            return attack.QuarterDamageFactor;
        }

        return 0;
    }
}
