namespace BastionDuel.Core.Simulation;

/// <summary>
/// Presentation-only lane ownership flip (45 tick retention, never feeds rules or RNG).
/// Fires only when exclusive ground presence changes the public lane owner.
/// </summary>
public readonly record struct LaneOwnerChangedEvent(
    long EventId,
    long Tick,
    FactionId? PreviousOwner,
    FactionId NewOwner);

/// <summary>
/// Presentation-only income settlement record (45 tick retention, never feeds rules or RNG).
/// OwnerAtSettlement is the owner used for this payout; LaneBonusGold is the exact
/// difference between the real payout and the same settlement pipeline with lane
/// multiplier 1.0 (so tax, vault, mutator and expedition rounding are all respected).
/// </summary>
public readonly record struct LaneIncomeSettledEvent(
    long EventId,
    long Tick,
    FactionId Faction,
    FactionId? OwnerAtSettlement,
    int PaidGold,
    int LaneBonusGold);

/// <summary>Why a placed production building is or is not advancing its spawn timer.</summary>
public enum ProducerTrainingState
{
    Training,
    UnderConstruction,
    PausedByPlayer,
    PopulationFull,
    GateWaveHolding,
    Frozen,
    NotProducer,
    Destroyed,
}
