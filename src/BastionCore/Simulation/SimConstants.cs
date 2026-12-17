namespace BastionDuel.Core.Simulation;

/// <summary>
/// Constants for the fixed-step battle clock. Pure data, independent of Godot.
/// </summary>
public static class SimConstants
{
    /// <summary>25 Hz fixed tick (0.04s per tick).</summary>
    public const int TicksPerSecond = 25;

    /// <summary>Seconds elapsed per simulation tick (0.04s).</summary>
    public const double SecondsPerTick = 1.0 / TicksPerSecond;

    /// <summary>Default gold payout interval (10 seconds).</summary>
    public const double BaseIncomeIntervalSeconds = 10.0;
}
