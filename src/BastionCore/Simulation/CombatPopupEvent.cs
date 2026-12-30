namespace BastionDuel.Core.Simulation;

public enum CombatPopupKind
{
    Crit = 0,
    Evade = 1,
    Reflect = 2,
    Bounty = 3,
    Bash = 4,
    Backstab = 5,
    ManaBurn = 6,
    ShieldBreak = 7,
    Resurrect = 8,
    Heal = 9,
}

/// <summary>
/// Read-only floating combat feedback event emitted during simulation ticks.
/// Never consumes RNG or influences gameplay state.
/// </summary>
public sealed record CombatPopupEvent(
    long EventId,
    long Tick,
    FactionId Owner,
    CombatPopupKind Kind,
    double X,
    double Y,
    int Value,
    int ImpactDelayTicks = 0);
