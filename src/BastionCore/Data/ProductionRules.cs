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
/// Scripted cast materialized from the production preset. The source ANpa
/// entries (A07P/A07R) point at a dummy UnitID and the real triggered spell
/// (A07A/A07Q, code AEer) is issued directly by the simulation, so those
/// numbers are not present in the canonical abilities.json. Every field is
/// explicit in the preset and validated at load time.
/// </summary>
public sealed record ScriptedCastRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double Radius,
    int MaxTargets,
    string TriggeredAbilityId,
    string TriggeredCode,
    double DamagePerSecond,
    double DurationSeconds,
    double HeroDurationSeconds,
    string? BuffId,
    IReadOnlyList<string> TargetTypes,
    bool ExcludeHeroes);

/// <summary>
/// Rules that are only active for the full production profiles. Keeping
/// these explicit (instead of inferring them from the legacy slice schema)
/// lets the race rules grow without silently changing historical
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
    IReadOnlyDictionary<string, BuildingCombatRule> BuildingCombat,
    TechRules Technology)
{
    public IReadOnlyDictionary<string, ScriptedCastRule> ScriptedCasts { get; init; } =
        new Dictionary<string, ScriptedCastRule>(StringComparer.Ordinal);

    /// <summary>
    /// Seconds after spawning during which a new unit cannot be targeted or
    /// damaged. Zero disables spawn protection.
    /// </summary>
    public double SpawnProtectionSeconds { get; init; }

    /// <summary>
    /// Multiplier applied to weapon damage dealt between units. Castle damage
    /// and spell damage are unaffected. 1.0 keeps the original pacing.
    /// </summary>
    public double UnitWeaponDamageMultiplier { get; init; } = 1.0;

    /// <summary>
    /// Maximum living units this faction may field at once. Production
    /// timers hold while the cap is reached. Zero disables the cap.
    /// </summary>
    public int MaxAliveUnits { get; init; }

    /// <summary>
    /// Optional per-building spawn interval overrides in seconds, held in the
    /// hand-written production preset. When present, the effective production
    /// cadence replaces the canonical unit spawn_interval_seconds.
    /// </summary>
    public IReadOnlyDictionary<string, double> SpawnIntervalSecondsByBuildingId { get; init; } =
        new Dictionary<string, double>(StringComparer.Ordinal);
}
