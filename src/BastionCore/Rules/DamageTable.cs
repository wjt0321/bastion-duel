namespace BastionDuel.Core.Rules;

/// <summary>
/// Attack-type x armor-type damage multipliers used by the combat rules.
///
/// Rows: AttackType (Normal, Pierce, Magic, Siege, Spells, Hero, Chaos).
/// Columns: ArmorType (Small, Medium, Large, Fort, Normal, Hero, Divine, None).
/// </summary>
public static class DamageTable
{
    public const int AttackTypeCount = 7;
    public const int ArmorTypeCount = 8;

    private static readonly double[,] Multipliers =
    {
        // Small  Medium  Large   Fort   Normal  Hero   Divine  None
        { 0.70,  1.75,   1.00,   0.50,  1.00,   0.60,  0.25,   1.05 }, // Normal
        { 1.75,  1.00,   0.70,   0.45,  1.00,   0.60,  0.25,   1.05 }, // Pierce
        { 1.00,  0.70,   1.75,   0.40,  1.00,   0.60,  0.25,   1.05 }, // Magic
        { 0.70,  0.70,   0.70,   1.60,  0.80,   0.40,  0.20,   1.00 }, // Siege
        { 1.00,  1.00,   1.00,   1.00,  1.00,   0.70,  0.25,   1.00 }, // Spells
        { 1.10,  1.10,   1.10,   0.60,  1.10,   0.60,  0.40,   1.10 }, // Hero
        { 1.00,  1.00,   1.00,   1.00,  1.00,   1.00,  1.00,   1.00 }, // Chaos
    };

    public static double GetMultiplier(AttackType attack, ArmorType armor)
    {
        var attackIndex = (int)attack;
        var armorIndex = (int)armor;

        if ((uint)attackIndex >= AttackTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(attack), attack, "Unknown attack type.");
        }

        if ((uint)armorIndex >= ArmorTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(armor), armor, "Unknown armor type.");
        }

        return Multipliers[attackIndex, armorIndex];
    }
}
