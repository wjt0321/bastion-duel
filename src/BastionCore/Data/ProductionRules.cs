namespace BastionDuel.Core.Data;

/// <summary>Building-only combat values that are not part of the canonical building projection yet.</summary>
public sealed record BuildingCombatRule(double HpRegenPerSecond, int BountyGold);

public sealed record TechChainStep(
    string BuildingId,
    string Name,
    string? PreviousBuildingId,
    int GoldCost,
    int LumberCost,
    double BuildTimeSeconds,
    double MaxHp,
    int GrantsTechLevel);

public sealed record TechRules(
    int StartingLevelWhenEnabled,
    IReadOnlyList<TechChainStep> Chain)
{
    public TechChainStep First => Chain.Count > 0
        ? Chain[0]
        : throw new InvalidDataException("Technology chain is empty.");

    public TechChainStep? StepFor(string? buildingId) =>
        Chain.FirstOrDefault(step => step.BuildingId == buildingId);
}

/// <summary>
/// Rules that are only active for the full-human production profile. Keeping
/// these explicit (instead of inferring them from the legacy slice schema)
/// lets the human rules grow without silently changing historical
/// regression fixtures or pretending that the nine-item MVP was the full game.
/// </summary>
public sealed record ProductionRules(
    int StartingFoodCap,
    int LegendaryFoodCost,
    int StartingTechLevel,
    bool EnforceTechRequirements,
    IReadOnlyDictionary<string, double> IncomeFactorByBuildingId,
    IReadOnlyDictionary<string, double> LumberRefundFactorByBuildingId,
    double HeroTempleDuplicateChancePercent,
    double HornMoveSpeedBonus,
    double HornAttackSpeedBonus,
    double RemoteCannonCooldownSeconds,
    double RemoteCannonRadius,
    double GuardTowerRange,
    int GuardTowerTargets,
    double MagicBurstRadius,
    double MagicBurstDamage,
    double ManaAuraRadius,
    double ManaAuraManaPerSecond,
    IReadOnlyDictionary<string, BuildingCombatRule> BuildingCombat,
    TechRules Technology);
