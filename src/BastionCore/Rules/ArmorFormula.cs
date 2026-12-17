namespace BastionDuel.Core.Rules;

/// <summary>
/// Standard armor-point damage factor used by the combat rules.
///
/// Positive armor: damage is reduced to 1 / (1 + 0.06 * armor), equivalent
/// to a reduction of armor*0.06 / (1 + armor*0.06).
/// Negative armor: damage is multiplied by 2 - 0.94^(-armor).
///
/// This is the second factor after the attack-type x armor-type multiplier
/// from data/damage_matrix.json; the two are multiplied, not added.
/// </summary>
public static class ArmorFormula
{
    public const double ArmorDamageReductionPerPoint = 0.06;

    public static double DamageFactor(int armor) => DamageFactor((double)armor);

    /// <summary>
    /// Same armor curve for an effective armor value that includes a
    /// temporary bonus (for example A0DW's +5 aura armor). The formula takes
    /// the total armor, so callers must add the aura bonus to the base armor
    /// before evaluating the factor.
    /// </summary>
    public static double DamageFactor(double armor)
    {
        if (!double.IsFinite(armor))
        {
            throw new ArgumentOutOfRangeException(nameof(armor));
        }

        if (armor >= 0)
        {
            return 1.0 / (1.0 + armor * ArmorDamageReductionPerPoint);
        }

        return 2.0 - Math.Pow(0.94, -armor);
    }
}
