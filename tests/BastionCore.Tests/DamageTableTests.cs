using BastionDuel.Core.Rules;
using Xunit;

namespace BastionDuel.Core.Tests;

public class DamageTableTests
{
    // Expected values pinned independently from the game damage table.
    public static TheoryData<AttackType, ArmorType, double> ExpectedMatrix => new()
    {
        // Normal
        { AttackType.Normal, ArmorType.Small, 0.70 },
        { AttackType.Normal, ArmorType.Medium, 1.75 },
        { AttackType.Normal, ArmorType.Large, 1.00 },
        { AttackType.Normal, ArmorType.Fort, 0.50 },
        { AttackType.Normal, ArmorType.Normal, 1.00 },
        { AttackType.Normal, ArmorType.Hero, 0.60 },
        { AttackType.Normal, ArmorType.Divine, 0.25 },
        { AttackType.Normal, ArmorType.None, 1.05 },

        // Pierce
        { AttackType.Pierce, ArmorType.Small, 1.75 },
        { AttackType.Pierce, ArmorType.Medium, 1.00 },
        { AttackType.Pierce, ArmorType.Large, 0.70 },
        { AttackType.Pierce, ArmorType.Fort, 0.45 },
        { AttackType.Pierce, ArmorType.Normal, 1.00 },
        { AttackType.Pierce, ArmorType.Hero, 0.60 },
        { AttackType.Pierce, ArmorType.Divine, 0.25 },
        { AttackType.Pierce, ArmorType.None, 1.05 },

        // Magic
        { AttackType.Magic, ArmorType.Small, 1.00 },
        { AttackType.Magic, ArmorType.Medium, 0.70 },
        { AttackType.Magic, ArmorType.Large, 1.75 },
        { AttackType.Magic, ArmorType.Fort, 0.40 },
        { AttackType.Magic, ArmorType.Normal, 1.00 },
        { AttackType.Magic, ArmorType.Hero, 0.60 },
        { AttackType.Magic, ArmorType.Divine, 0.25 },
        { AttackType.Magic, ArmorType.None, 1.05 },

        // Siege
        { AttackType.Siege, ArmorType.Small, 0.70 },
        { AttackType.Siege, ArmorType.Medium, 0.70 },
        { AttackType.Siege, ArmorType.Large, 0.70 },
        { AttackType.Siege, ArmorType.Fort, 1.60 },
        { AttackType.Siege, ArmorType.Normal, 0.80 },
        { AttackType.Siege, ArmorType.Hero, 0.40 },
        { AttackType.Siege, ArmorType.Divine, 0.20 },
        { AttackType.Siege, ArmorType.None, 1.00 },

        // Spells
        { AttackType.Spells, ArmorType.Small, 1.00 },
        { AttackType.Spells, ArmorType.Medium, 1.00 },
        { AttackType.Spells, ArmorType.Large, 1.00 },
        { AttackType.Spells, ArmorType.Fort, 1.00 },
        { AttackType.Spells, ArmorType.Normal, 1.00 },
        { AttackType.Spells, ArmorType.Hero, 0.70 },
        { AttackType.Spells, ArmorType.Divine, 0.25 },
        { AttackType.Spells, ArmorType.None, 1.00 },

        // Hero
        { AttackType.Hero, ArmorType.Small, 1.10 },
        { AttackType.Hero, ArmorType.Medium, 1.10 },
        { AttackType.Hero, ArmorType.Large, 1.10 },
        { AttackType.Hero, ArmorType.Fort, 0.60 },
        { AttackType.Hero, ArmorType.Normal, 1.10 },
        { AttackType.Hero, ArmorType.Hero, 0.60 },
        { AttackType.Hero, ArmorType.Divine, 0.40 },
        { AttackType.Hero, ArmorType.None, 1.10 },

        // Chaos
        { AttackType.Chaos, ArmorType.Small, 1.00 },
        { AttackType.Chaos, ArmorType.Medium, 1.00 },
        { AttackType.Chaos, ArmorType.Large, 1.00 },
        { AttackType.Chaos, ArmorType.Fort, 1.00 },
        { AttackType.Chaos, ArmorType.Normal, 1.00 },
        { AttackType.Chaos, ArmorType.Hero, 1.00 },
        { AttackType.Chaos, ArmorType.Divine, 1.00 },
        { AttackType.Chaos, ArmorType.None, 1.00 },
    };

    [Theory]
    [MemberData(nameof(ExpectedMatrix))]
    public void GetMultiplier_MatchesDamageMatrix(AttackType attack, ArmorType armor, double expected)
    {
        Assert.Equal(expected, DamageTable.GetMultiplier(attack, armor), precision: 6);
    }

    [Fact]
    public void Chaos_IsUnmodifiedAgainstEveryArmorType()
    {
        foreach (var armor in Enum.GetValues<ArmorType>())
        {
            Assert.Equal(1.0, DamageTable.GetMultiplier(AttackType.Chaos, armor));
        }
    }

    [Fact]
    public void TableDimensions_MatchTheMatrix()
    {
        Assert.Equal(7, DamageTable.AttackTypeCount);
        Assert.Equal(8, DamageTable.ArmorTypeCount);
        Assert.Equal(DamageTable.AttackTypeCount, Enum.GetValues<AttackType>().Length);
        Assert.Equal(DamageTable.ArmorTypeCount, Enum.GetValues<ArmorType>().Length);
    }

    [Fact]
    public void UnknownAttackType_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DamageTable.GetMultiplier((AttackType)999, ArmorType.Small));
    }
}
