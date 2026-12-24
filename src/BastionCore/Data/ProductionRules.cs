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
    bool ExcludeHeroes)
{
    /// <summary>AUfn (A044 frost nova): one-shot spell damage to enemies in Radius around the primary target.</summary>
    public double InstantDamage { get; init; }
    /// <summary>ANht (A05C howl): armor reduction applied to enemies in Radius around the caster.</summary>
    public double ArmorReduction { get; init; }
    /// <summary>ANht (A05C howl): outgoing damage fraction removed (0.3 = -30%) for enemies in Radius around the caster.</summary>
    public double DamageReductionFactor { get; init; }
}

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
/// North cold mushroom (h047, canonical ANpa A06P). The triggered FrozenMushroom spell
/// picks a random enemy air unit and casts the dummy A0AK storm bolt (AHtb):
/// 300 damage and a 5-second stun (heroes 2.5 s). Cooldown follows the
/// building's mana pool (8 mana, 1/s regen) and the ubertip's 8 seconds.
/// </summary>
public sealed record NorthFrozenMushroomRule(
    string BuildingId,
    string AbilityId,
    double CooldownSeconds,
    double Damage,
    double StunSeconds,
    double HeroStunSeconds);

/// <summary>
/// h048 frost launcher (A04J) and h03L greater frost launcher (A04L). The triggered
/// handlers pick a random enemy building, spawn the hidden dummy h04G/h04H and
/// let its one chaos shot freeze the structure (A04F 10 s / A04K 12 s). The
/// h03L shot adds 100 chaos splash over 250 radius; ground enemies in that
/// radius are frozen (rooted) for 12 s (heroes 3 s). The extra fields stay
/// zero for h048.
/// </summary>
public sealed record NorthFrostArrowRule(
    string BuildingId,
    string AbilityId,
    double CooldownSeconds,
    double Damage,
    double FreezeSeconds,
    double SplashRadius,
    double SplashDamage,
    double SplashFreezeSeconds,
    double SplashFreezeHeroSeconds);

/// <summary>
/// h03O absolute zero launcher (A04I, winter comes). The triggered
/// handler spawns three
/// h08U frost orbs travelling at 10 units per 0.04 s in directions spread
/// around the owner's facing, bouncing vertically and dying at the map side
/// edge. Each orb carries Apxf A080 (20 spell damage every 0.33 s inside 700
/// = 60 dps), AOae A081 (-40% move/attack speed inside 750) and every 2 s
/// casts A082/A083 + A04H on a random enemy in 700: air targets take 125
/// damage and an 8 s stun (heroes 4 s); ground targets take a 0.5 s stun and
/// are rooted for 15 s (heroes 3.75 s) with 15 spell damage per second.
/// </summary>
public sealed record NorthWinterOrbRule(
    string BuildingId,
    string AbilityId,
    double CooldownSeconds,
    int OrbCount,
    double OrbSpeed,
    double OrbSpreadDegrees,
    double OrbDamagePerPulse,
    double OrbDamageIntervalSeconds,
    double OrbDamageRadius,
    double OrbSlowRadius,
    double OrbSlowFactor,
    double OrbPulseIntervalSeconds,
    double OrbAirDamage,
    double OrbAirStunSeconds,
    double OrbAirHeroStunSeconds,
    double OrbGroundStunSeconds,
    double OrbGroundRootSeconds,
    double OrbGroundRootHeroSeconds,
    double OrbGroundDamagePerSecond);

public sealed record NorthRules(
    NorthFrozenMushroomRule FrozenMushroom,
    NorthFrostArrowRule FrostLauncher,
    NorthFrostArrowRule GreaterFrostLauncher,
    NorthWinterOrbRule WinterOrb);

/// <summary>
/// Elf healing wave (女巫/夢境女巫 A0A7, 巫師 A00X). The canonical Ahea rows only
/// carry a DataA=1 placeholder: The triggered handler re-casts the engine wave A0A8/A00Y (AOhw)
/// with the real heal amount, target count, per-bounce reduction and bounce
/// search radius, so every number is explicit in the preset. Cooldown, mana and
/// range still come from the canonical Ahea row.
/// </summary>
public sealed record ElfHealingWaveRule(
    string AbilityId,
    double HealAmount,
    int MaxTargets,
    double ReductionPerBounce,
    double BounceRadius);

/// <summary>
/// Dragonhawk sun strike (龍鷹騎士 A08V). The triggered SPELL_Dragonhawk handler enumerates enemy
/// flying non-mechanical units within Radius of the spell target (at most
/// MaxTargets) and casts the A08U storm bolt at level 3 on each. The canonical
/// ANpa row only points at the dummy unit nfbr, so radius, target count, damage
/// and stun are explicit here; cooldown, mana and range come from the row.
/// </summary>
public sealed record ElfSunStrikeRule(
    string AbilityId,
    double Radius,
    int MaxTargets,
    double Damage,
    double StunSeconds,
    double HeroStunSeconds);

/// <summary>
/// Golden temple grace aura (正義的金色神殿 h059). The triggered zD handler waits DelaySeconds
/// after a friendly unit dies, then rolls ChancePercent once per completed
/// temple up to MaxRolls and revives the unit in place on the first success.
/// Units carrying an excluded ability are never revived.
/// </summary>
public sealed record ElfGraceAuraRule(
    string BuildingId,
    double ChancePercent,
    double DelaySeconds,
    int MaxRolls,
    IReadOnlyList<string> ExcludedAbilityIds);

/// <summary>
/// City of magic sheep (魔法之城 h00Z, canonical ANpa A017). The triggered
/// SPELL_CityOfMagic hexes the picked enemy unit for 1 + 44.5 seconds. Units
/// carrying an immune ability can never be picked; the listed unit ids resist
/// with ResistChancePercent.
/// </summary>
public sealed record ElfSheepRule(
    string BuildingId,
    string AbilityId,
    double CooldownSeconds,
    double DurationSeconds,
    double ResistChancePercent,
    IReadOnlyList<string> ResistUnitIds,
    IReadOnlyList<string> ImmuneAbilityIds);

/// <summary>
/// Light tower beam (光之塔 h005, canonical Apxf A000): every CooldownSeconds a
/// random enemy unit anywhere on the field takes Damage spell damage.
/// </summary>
public sealed record ElfBeamRule(
    string BuildingId,
    string AbilityId,
    double CooldownSeconds,
    double Damage);

public sealed record ElfRules(
    IReadOnlyList<ElfHealingWaveRule> HealingWaves,
    ElfSunStrikeRule SunStrike,
    ElfGraceAuraRule GraceAura,
    ElfSheepRule Sheep,
    ElfBeamRule Beam);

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
    /// North functional buildings (cold mushroom, frost launchers, absolute
    /// zero launcher). Null for races that do not have them.
    /// </summary>
    public NorthRules? NorthRules { get; init; }

    /// <summary>
    /// Elf mechanics (healing waves, dragonhawk sun strike, grace aura, sheep,
    /// light beam). Null for races that do not have them.
    /// </summary>
    public ElfRules? ElfRules { get; init; }

    /// <summary>
    /// Race-exclusive shop cards. Empty when the soldier shop keeps only the
    /// shared human item table.
    /// </summary>
    public IReadOnlyList<ExclusiveShopItemRule> ExclusiveShopItems { get; init; } =
        Array.Empty<ExclusiveShopItemRule>();
}
