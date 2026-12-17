using BastionDuel.Core.Rules;
using Xunit;

namespace BastionDuel.Core.Tests;

public class ArmorFormulaTests
{
    [Fact]
    public void ZeroArmor_LeavesDamageUnchanged()
    {
        Assert.Equal(1.0, ArmorFormula.DamageFactor(0), precision: 12);
    }

    [Theory]
    [InlineData(1, 1.0 / 1.06)]
    [InlineData(4, 1.0 / 1.24)]
    [InlineData(5, 1.0 / 1.30)]
    [InlineData(7, 1.0 / 1.42)]
    [InlineData(8, 1.0 / 1.48)]
    public void PositiveArmor_UsesDiminishingArmorFactor(int armor, double expectedFactor)
    {
        Assert.Equal(expectedFactor, ArmorFormula.DamageFactor(armor), precision: 12);
    }

    [Fact]
    public void PositiveArmor_IsNotSimplySixPercentPerPoint()
    {
        // 5 armor is about 23.08% reduction, not a flat 30%.
        Assert.Equal(0.23076923076923078, 1.0 - ArmorFormula.DamageFactor(5), precision: 12);
        Assert.NotEqual(0.70, ArmorFormula.DamageFactor(5), precision: 4);
    }

    [Fact]
    public void NegativeArmor_UsesTheStandardDamageIncreaseCurve()
    {
        Assert.Equal(2.0 - Math.Pow(0.94, 5), ArmorFormula.DamageFactor(-5), precision: 12);
        Assert.Equal(2.0 - Math.Pow(0.94, 10), ArmorFormula.DamageFactor(-10), precision: 12);
        Assert.True(ArmorFormula.DamageFactor(-10) > 1.0);
    }
}
