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
/// A09D starcraft grenade (機械 z003): launched as a travelling point blast
/// once the shared weapon ability cooldown is ready. Numbers come from the
/// hand-written mechanical preset because the canonical ANpa row only points
/// at the dummy unit nfbr.
/// </summary>
public sealed record GrenadeRule(
    string AbilityId,
    double CooldownSeconds,
    double Range,
    double Radius,
    double ProjectileSpeed,
    double Damage,
    double SlowFactor,
    double DurationSeconds,
    double HeroDurationSeconds,
    double ManaBurnCap,
    IReadOnlyList<string> TargetTypes,
    bool ExcludeHeroes);

/// <summary>
/// Power plant (h09T) and nuclear plant (h069) support rules. Fields set to
/// zero are disabled for that tier: the power plant has no reactor and no
/// repair technician, the nuclear plant has both and no tower damage bonus.
/// </summary>
public sealed record PowerAuraRule(
    string BuildingId,
    double AuraRadius,
    double BuildingArmorBonus,
    double BuildingManaRegenBonus,
    double TowerDamageBonus,
    double SpawnHpBonus,
    double SpawnArmorBonus,
    double SpawnDamageBonus,
    double SpawnAttackSpeedBonus,
    double CleanseIntervalSeconds,
    double CleanseRadius,
    double CleanseChancePercent,
    double ReactorRadius,
    double ReactorRegenPerSecond,
    double TechnicianIntervalSeconds,
    double TechnicianDurationSeconds,
    double TechnicianRadius,
    double TechnicianRegenPerSecond);

/// <summary>Blue shield generator (h06J) and red shield generator (h05R).</summary>
public sealed record ShieldGeneratorRule(
    string BuildingId,
    double CooldownSeconds,
    double ArmorBonus,
    int Hits,
    double FirstHitHeal,
    double FirstHitMana,
    double FirstHitMaxHpBonus);

public sealed record MechanicalRules(
    GrenadeRule Grenade,
    PowerAuraRule PowerPlant,
    PowerAuraRule NuclearPlant,
    ShieldGeneratorRule BlueShield,
    ShieldGeneratorRule RedShield);

/// <summary>
/// Orc Gul'dan ward cast (A095, script handler kh 9683–9700). One cast spawns
/// two temporary invulnerable wards offset by random angles around the caster:
/// a hex ward (o00F: S00A slow aura 700 + A0F7 periodic 25 spell damage every
/// second in 650, 8 seconds by HP 8 regenHP -1) and a heal ward (o00G: A0F0
/// 2% max HP/s to non-mechanical friendly organic units in 700, 10 seconds by
/// HP 10 regenHP -1). Cooldown, mana and range come from canonical A095; the
/// ward numbers live here because o00F/o00G are not in the canonical units
/// projection.
/// </summary>
public sealed record OrcWardCastRule(
    string AbilityId,
    double HexWardDurationSeconds,
    double HexWardDamagePerSecond,
    double HexWardDamageRadius,
    double HexWardSlowRadius,
    double HexWardSlowFactor,
    double HealWardDurationSeconds,
    double HealWardRadius,
    double HealWardPercentPerSecond);

public sealed record OrcRules(OrcWardCastRule WardCast);

/// <summary>
/// Race-exclusive shop card defined by a production preset. These two
/// mechanical cards are new adopted designs stored as data rather than
/// hardcoded simulation constants.
/// </summary>
public sealed record ExclusiveShopItemRule(
    string Id,
    string Name,
    string Description,
    int GoldCost,
    int LumberCost,
    int StockCapacity,
    double FirstAvailableSeconds,
    double RefillSeconds,
    string Effect,
    double DurationSeconds,
    double Value);

/// <summary>
/// Race-wide cross-race combat tuning stored in the hand-written production
/// preset. Percent values scale every unit spawned by that race; 100/100 is
/// the canonical, untuned value. MaxHpPercent scales base max HP; the weapon
/// damage percent multiplies unit-vs-unit weapon damage (the same scope as
/// UnitWeaponDamageMultiplier: spells and castle damage are unaffected).
/// </summary>
public sealed record CombatTuningRule(double MaxHpPercent, double WeaponDamagePercent)
{
    public static readonly CombatTuningRule Identity = new(100, 100);
}

/// <summary>
/// Bounded gate-wave rule: while living enemies are within <see cref="Radius"/>
/// of this faction's castle front, completed producing buildings hold their
/// ready unit until the hold window closes, then release every held unit on
/// the same tick. Individual production intervals, spawn protection and the
/// living-unit cap are unchanged; disabling it keeps immediate single spawns.
/// </summary>
public sealed record GateWaveRule(bool Enabled, double Radius, double HoldSeconds)
{
    public static readonly GateWaveRule Disabled = new(false, 0, 0);
}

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
    /// and spell damage are unaffected. 1.0 keeps the baseline pacing.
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

    /// <summary>
    /// Race-wide combat tuning (life percent, weapon damage percent). Shared
    /// by every unit spawned from this preset; identity when absent.
    /// </summary>
    public CombatTuningRule CombatTuning { get; init; } = CombatTuningRule.Identity;

    /// <summary>
    /// Bounded gate-wave behavior applied while the faction's castle front is
    /// under enemy pressure. Disabled when null.
    /// </summary>
    public GateWaveRule GateWave { get; init; } = GateWaveRule.Disabled;

    /// <summary>
    /// Mechanical race mechanics (grenade, power/nuclear plant auras, shield
    /// generators). Null for races that do not have them.
    /// </summary>
    public MechanicalRules? MechanicalRules { get; init; }

    /// <summary>
    /// Orc race mechanics (Gul'dan hex/heal wards). Null for races that do not
    /// have them.
    /// </summary>
    public OrcRules? OrcRules { get; init; }

    /// <summary>
    /// Race-exclusive shop cards. Empty when the soldier shop keeps only the
    /// shared human item table.
    /// </summary>
    public IReadOnlyList<ExclusiveShopItemRule> ExclusiveShopItems { get; init; } =
        Array.Empty<ExclusiveShopItemRule>();
}
