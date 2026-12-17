using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class SimConstantsTests
{
    [Fact]
    public void BattleClock_IsFixedAt25Hz()
    {
        Assert.Equal(25, SimConstants.TicksPerSecond);
        Assert.Equal(0.04, SimConstants.SecondsPerTick, precision: 12);
    }

    [Fact]
    public void BaseIncomeInterval_IsTenSeconds()
    {
        Assert.Equal(10.0, SimConstants.BaseIncomeIntervalSeconds);
    }
}
