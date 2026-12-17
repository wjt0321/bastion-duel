using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class DeterministicRngTests
{
    [Fact]
    public void SameSeed_ProducesTheSameSequence()
    {
        var first = new DeterministicRng(123456789);
        var second = new DeterministicRng(123456789);

        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(first.NextUInt64(), second.NextUInt64());
        }
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentValues()
    {
        var first = new DeterministicRng(1);
        var second = new DeterministicRng(2);
        var differs = false;
        for (var i = 0; i < 4; i++)
        {
            differs |= first.NextUInt64() != second.NextUInt64();
        }

        Assert.True(differs);
    }

    [Fact]
    public void NextInt_IsInclusiveAndStaysInRange()
    {
        var rng = new DeterministicRng(42);
        var seen = new HashSet<int>();
        for (var i = 0; i < 500; i++)
        {
            var value = rng.NextInt(1, 5);
            Assert.InRange(value, 1, 5);
            seen.Add(value);
        }

        Assert.Equal(5, seen.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(5, 1));
    }
}
