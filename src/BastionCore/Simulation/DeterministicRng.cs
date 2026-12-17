namespace BastionDuel.Core.Simulation;

/// <summary>
/// Small explicit-seed RNG for repeatable combat rolls. No OS entropy or
/// system clock is involved.
/// </summary>
public struct DeterministicRng
{
    private ulong _state;

    public DeterministicRng(ulong seed)
    {
        _state = seed;
    }

    /// <summary>Read-only snapshot of the internal stream state for replay fingerprints.</summary>
    public ulong State => _state;

    public ulong NextUInt64()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Inclusive on both ends; used for damage dice.</summary>
    public int NextInt(int minInclusive, int maxInclusive)
    {
        if (maxInclusive < minInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxInclusive));
        }

        var span = (ulong)((long)maxInclusive - minInclusive + 1);
        return minInclusive + (int)(NextUInt64() % span);
    }
}
