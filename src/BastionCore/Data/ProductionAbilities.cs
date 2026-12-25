using System.Collections.ObjectModel;
using AbilitiesDocument = BastionDuel.Core.Data.GameDataLoader.AbilitiesDocument;
using AbilityDto = BastionDuel.Core.Data.GameDataLoader.AbilityDto;
using AbilityLevelDto = BastionDuel.Core.Data.GameDataLoader.AbilityLevelDto;

namespace BastionDuel.Core.Data;

public sealed record CleaveRule(string AbilityId, double Radius, double Fraction);

public sealed record AutoHealRule(
    string AbilityId,
    double HealAmount,
    double CooldownSeconds,
    double ManaCost,
    double Range)
{
    /// <summary>Canonical target tokens from abilities.json (for Ahea: organic etc.).</summary>
    public IReadOnlyList<string> Targets { get; init; } = Array.Empty<string>();
}

public sealed record InnerFireRule(
    string AbilityId,
    int ArmorBonus,
    double HpRegenPerSecond,
    double CooldownSeconds,
    double Range,
    double DurationSeconds)
{
    /// <summary>
    /// Ainf DataA outgoing damage bonus (orc A02M = 0.33 → +33%). Human
    /// A03I/A03M leave DataA blank, so their bonus stays zero.
    /// </summary>
    public double BonusDamageFactor { get; init; }
    /// <summary>Ainf ManaCost (orc A02M = 35; human A03I/A03M blank → 0).</summary>
    public double ManaCost { get; init; }
    /// <summary>Ainf Targets (canonical list; empty = every target type).</summary>
    public IReadOnlyList<string> Targets { get; init; } = Array.Empty<string>();
}

public sealed record ResurrectRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Area,
    double Range);

public sealed record MagicBurstRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double TriggerRange,
    double Radius,
    double Damage);

public sealed record RangedDamageAuraRule(
    string AbilityId,
    double Radius,
    double BonusFraction)
{
    /// <summary>AEar DataB=1: the aura also boosts friendly melee units (orc A035).</summary>
    public bool AffectsMelee { get; init; }
    /// <summary>AEar DataC=1: the aura boosts friendly ranged units (human A0BR).</summary>
    public bool AffectsRanged { get; init; } = true;
}

/// <summary>
/// Gul'dan A095 ward cast materialized from canonical ANpa cooldown/mana/range
/// plus the explicit orc_rules.ward_cast numbers (o00F/o00G are not in the
/// canonical units projection).
/// </summary>
public sealed record WardCastRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double HexWardDurationSeconds,
    double HexWardDamagePerSecond,
    double HexWardDamageRadius,
    double HexWardSlowRadius,
    double HexWardSlowFactor,
    double HealWardDurationSeconds,
    double HealWardRadius,
    double HealWardPercentPerSecond);

public sealed record ManaRegenAuraRule(string AbilityId, double ManaPerSecond)
{
    /// <summary>AHab friendly-area aura radius (A042: 800); zero for a self-only flat bonus.</summary>
    public double Radius { get; init; }
    /// <summary>AHab fractional bonus applied to each recipient's own regen (A042: 0.3 = +30%).</summary>
    public double RegenBonusFraction { get; init; }
}

/// <summary>
/// AUfu active frost armor (n015 A03Z, o00A A040): auto-cast on a friendly unit
/// in Range, granting ArmorBonus for ArmorDurationSeconds; melee attackers that
/// hit the armored unit are frozen for FreezeDurationSeconds (heroes shorter).
/// </summary>
public sealed record FrostArmorRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double ArmorBonus,
    double ArmorDurationSeconds,
    double FreezeDurationSeconds,
    double FreezeHeroDurationSeconds)
{
    public IReadOnlyList<string> Targets { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Afrz frost breath (n02M A0EP): every CooldownSeconds the unit's attack also
/// freezes the primary target and enemies within Radius of it for DurationSeconds.
/// </summary>
public sealed record FreezeAttackRule(
    string AbilityId,
    string Code,
    double CooldownSeconds,
    double Radius,
    double DurationSeconds,
    double HeroDurationSeconds,
    IReadOnlyList<string> Targets);

/// <summary>
/// Elf healing wave (Ahea A0A7 / A00X, re-cast as A0A8 / A00Y by the map
/// script): heals the most wounded friendly unit in range, then bounces to the
/// nearest not-yet-hit ally within BounceRadius of the previous target, up to
/// MaxTargets, each bounce healing (1 - ReductionPerBounce) of the previous.
/// </summary>
public sealed record HealingWaveRule(
    string AbilityId,
    double HealAmount,
    int MaxTargets,
    double ReductionPerBounce,
    double BounceRadius,
    double CooldownSeconds,
    double ManaCost,
    double Range)
{
    public IReadOnlyList<string> Targets { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Elf sun strike (ANpa A08V): auto-cast when an enemy flying non-mechanical
/// unit is in range; up to MaxTargets enemy flying non-mechanical units within
/// Radius of the cast target each take Damage spell damage and are stunned for
/// StunSeconds (HeroStunSeconds against heroes).
/// </summary>
public sealed record SunStrikeRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double Radius,
    int MaxTargets,
    double Damage,
    double StunSeconds,
    double HeroStunSeconds);

/// <summary>Naga queen purge (A02U): strips supported buffs and applies a slow.</summary>
public sealed record PurgeCastRule(
    string AbilityId,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double DurationSeconds,
    double HeroDurationSeconds,
    double MoveSpeedFactor,
    double AttackSpeedFactor,
    IReadOnlyList<string> Targets);

/// <summary>Naga queen AOsf summon (A02S): summons Count copies of SummonUnitId with limited lifetime.</summary>
public sealed record SummonRule(
    string AbilityId,
    string SummonUnitId,
    int Count,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double DurationSeconds,
    IReadOnlyList<string> Targets);

/// <summary>Naga ANms mana shield (A0GA): active shield absorbs DamageAbsorbPerMana damage per point of mana.</summary>
public sealed record ManaShieldRule(
    string AbilityId,
    double DamageAbsorbPerMana,
    double ManaCost,
    double CooldownSeconds);

/// <summary>Naga AUts carapace (A01C/A0G7): multiplies incoming damage by DamageTakenFactor and adds ArmorBonus.</summary>
public sealed record CarapaceRule(
    string AbilityId,
    double DamageTakenFactor,
    double ArmorBonus);

/// <summary>
/// Additional full-human mechanics that are not part of the historical
/// nine-unit MVP primitives. Rules are materialized only for the production
/// profile; every number comes from canonical ability data or the explicit
/// production preset where the data card supplies an otherwise scripted value.
/// </summary>
public sealed record ProductionUnitAbilities(
    CleaveRule? Cleave,
    AutoHealRule? AutoHeal,
    InnerFireRule? InnerFire,
    ResurrectRule? Resurrect,
    MagicBurstRule? MagicBurst,
    RangedDamageAuraRule? RangedDamageAura,
    ManaRegenAuraRule? ManaRegenAura)
{
    public ScriptedCastRule? ScriptedCast { get; init; }
    public GrenadeRule? Grenade { get; init; }
    public WardCastRule? WardCast { get; init; }
    public FrostArmorRule? FrostArmor { get; init; }
    public FreezeAttackRule? FreezeAttack { get; init; }
    public HealingWaveRule? HealingWave { get; init; }
    public SunStrikeRule? SunStrike { get; init; }
    public PurgeCastRule? PurgeCast { get; init; }
    public SummonRule? Summon { get; init; }
    public ManaShieldRule? ManaShield { get; init; }
    public CarapaceRule? Carapace { get; init; }

    public static ProductionUnitAbilities None { get; } = new(null, null, null, null, null, null, null);
}

public static class ProductionAbilityLoader
{
    public static IReadOnlyDictionary<string, ProductionUnitAbilities> Load(
        string abilitiesPath,
        ProductionRules production,
        IReadOnlySet<string> allowedUnitIds)
    {
        var document = GameDataLoader.ReadDocument<AbilitiesDocument>(abilitiesPath);
        var builders = new Dictionary<string, Builder>(StringComparer.Ordinal);
        var usedScriptedCasts = new HashSet<string>(StringComparer.Ordinal);
        var usedGrenades = new HashSet<string>(StringComparer.Ordinal);
        var usedWardCasts = new HashSet<string>(StringComparer.Ordinal);
        var usedHealingWaves = new HashSet<string>(StringComparer.Ordinal);
        var usedSunStrikes = new HashSet<string>(StringComparer.Ordinal);
        var usedNagaPurges = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dto in document.Records)
        {
            if (dto.Code is not ("ANca" or "Ahea" or "Ainf" or "AHre" or "ANpa" or "AEar" or "AHab" or "AUfu" or "Afrz" or "AOsf" or "ANms" or "AUts") ||
                dto.ReferencedByUnits is null || dto.ReferencedByUnits.Count == 0)
            {
                continue;
            }

            var level = dto.Levels?.FirstOrDefault()
                ?? throw new InvalidDataException($"Production ability '{dto.Id}' has no level data.");
            foreach (var unitId in dto.ReferencedByUnits)
            {
                if (!allowedUnitIds.Contains(unitId))
                {
                    continue;
                }

                if (!builders.TryGetValue(unitId, out var builder))
                {
                    builder = new Builder();
                    builders[unitId] = builder;
                }

                switch (dto.Code)
                {
                    case "ANca":
                        builder.Cleave = new CleaveRule(
                            dto.Id,
                            RequiredPositive(level.Area, "Area", dto.Id),
                            RequiredRange(level, "A", 0.0, 1.0, dto.Id));
                        break;
                    case "Ahea":
                        if (production.ElfRules?.HealingWaves.FirstOrDefault(
                                wave => string.Equals(wave.AbilityId, dto.Id, StringComparison.Ordinal))
                            is { } healingWave)
                        {
                            // The elf Ahea rows carry a placeholder DataA; the map
                            // script swaps them for a bouncing heal (A0A8 / A00Y).
                            builder.HealingWave = new HealingWaveRule(
                                dto.Id,
                                healingWave.HealAmount,
                                healingWave.MaxTargets,
                                healingWave.ReductionPerBounce,
                                healingWave.BounceRadius,
                                RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                                RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                                RequiredPositive(level.Range, "Range", dto.Id))
                            {
                                Targets = NormalizeTargets(level.Targets),
                            };
                            usedHealingWaves.Add(dto.Id);
                            break;
                        }

                        builder.AutoHeal = new AutoHealRule(
                            dto.Id,
                            RequiredRange(level, "A", 0.0, double.MaxValue, dto.Id),
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id))
                        {
                            Targets = NormalizeTargets(level.Targets),
                        };
                        break;
                    case "Ainf":
                        var bonusDamageFactor = GameDataLoader.OptionalNumericData(level, "A") ?? 0.0;
                        if (!double.IsFinite(bonusDamageFactor) || bonusDamageFactor < 0 || bonusDamageFactor > 10)
                        {
                            throw new InvalidDataException(
                                $"Production ability '{dto.Id}' has invalid DataA damage bonus {bonusDamageFactor}.");
                        }

                        var innerFireManaCost = level.ManaCost ?? 0.0;
                        if (!double.IsFinite(innerFireManaCost) || innerFireManaCost < 0)
                        {
                            throw new InvalidDataException(
                                $"Production ability '{dto.Id}' has invalid ManaCost {innerFireManaCost}.");
                        }

                        builder.InnerFire = new InnerFireRule(
                            dto.Id,
                            (int)RequiredRange(level, "B", 0.0, 10000.0, dto.Id),
                            RequiredRange(level, "D", 0.0, 10000.0, dto.Id),
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id),
                            RequiredPositive(level.Duration, "Duration", dto.Id))
                        {
                            BonusDamageFactor = bonusDamageFactor,
                            ManaCost = innerFireManaCost,
                            Targets = NormalizeTargets(level.Targets),
                        };
                        break;
                    case "AHre":
                        builder.Resurrect = new ResurrectRule(
                            dto.Id,
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                            RequiredPositive(level.Area, "Area", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id));
                        break;
                    case "ANpa":
                        if (production.ChaosRules is { } chaosCasts &&
                            (string.Equals(chaosCasts.Ensnare.AbilityId, dto.Id, StringComparison.Ordinal) ||
                             string.Equals(chaosCasts.Parasite.AbilityId, dto.Id, StringComparison.Ordinal) ||
                             string.Equals(chaosCasts.SupremeRoar.AbilityId, dto.Id, StringComparison.Ordinal)))
                        {
                            // Chaos ensnare / parasite / supreme roar are driven by
                            // ChaosRules in ChaosMechanics, never MagicBurst.
                            break;
                        }

                        if (production.FallenRules?.Impale is { } fallenImpale &&
                            string.Equals(fallenImpale.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            // Fallen impale is a custom multi-line spell driven by FallenRules.
                            break;
                        }

                        if (production.NagaRules?.PurgeCast is { } nagaPurge &&
                            string.Equals(nagaPurge.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            // Explicit Naga purge: must be claimed before the generic
                            // ANpa fallback below turns A02U into MagicBurst.
                            builder.PurgeCast = new PurgeCastRule(
                                dto.Id,
                                RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                                level.ManaCost ?? 0.0,
                                RequiredPositive(level.Range, "Range", dto.Id),
                                nagaPurge.DurationSeconds,
                                nagaPurge.HeroDurationSeconds,
                                nagaPurge.MoveSpeedFactor,
                                nagaPurge.AttackSpeedFactor,
                                NormalizeTargets(level.Targets));
                            usedNagaPurges.Add(dto.Id);
                            break;
                        }

                        if (production.MechanicalRules?.Grenade is { } grenade &&
                            string.Equals(grenade.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            builder.Grenade = grenade;
                            usedGrenades.Add(dto.Id);
                            break;
                        }

                        if (production.OrcRules?.WardCast is { } wardCast &&
                            string.Equals(wardCast.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            var wardManaCost = level.ManaCost ?? 0.0;
                            if (!double.IsFinite(wardManaCost) || wardManaCost < 0)
                            {
                                throw new InvalidDataException(
                                    $"Production ability '{dto.Id}' has invalid ManaCost {wardManaCost}.");
                            }

                            builder.WardCast = new WardCastRule(
                                dto.Id,
                                RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                                wardManaCost,
                                RequiredPositive(level.Range, "Range", dto.Id),
                                wardCast.HexWardDurationSeconds,
                                wardCast.HexWardDamagePerSecond,
                                wardCast.HexWardDamageRadius,
                                wardCast.HexWardSlowRadius,
                                wardCast.HexWardSlowFactor,
                                wardCast.HealWardDurationSeconds,
                                wardCast.HealWardRadius,
                                wardCast.HealWardPercentPerSecond);
                            usedWardCasts.Add(dto.Id);
                            break;
                        }

                        if (production.ScriptedCasts.TryGetValue(dto.Id, out var scripted))
                        {
                            if (scripted.TriggeredCode is not ("AEer" or "Aens" or "AUfn" or "ANht" or "AOws"))
                            {
                                throw new InvalidDataException(
                                    $"Production scripted cast '{dto.Id}' has unsupported triggered code '{scripted.TriggeredCode}'.");
                            }

                            builder.ScriptedCast = scripted;
                            usedScriptedCasts.Add(dto.Id);
                            break;
                        }

                        if (production.ElfRules?.SunStrike is { } sunStrike &&
                            string.Equals(sunStrike.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            builder.SunStrike = new SunStrikeRule(
                                dto.Id,
                                RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                                RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                                RequiredPositive(level.Range, "Range", dto.Id),
                                sunStrike.Radius,
                                sunStrike.MaxTargets,
                                sunStrike.Damage,
                                sunStrike.StunSeconds,
                                sunStrike.HeroStunSeconds);
                            usedSunStrikes.Add(dto.Id);
                            break;
                        }

                        if (level.ManaCost is not > 0)
                        {
                            // Never fall through to MagicBurst for custom shells that
                            // omit Table mana cost (their cooldown is tracked in race rules).
                            break;
                        }

                        builder.MagicBurst = new MagicBurstRule(
                            dto.Id,
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id),
                            RequiredPositive(production.MagicBurstRadius, "magic_burst_radius", dto.Id),
                            RequiredPositive(production.MagicBurstDamage, "magic_burst_damage", dto.Id));
                        break;
                    case "AEar":
                        var dataB = GameDataLoader.OptionalNumericData(level, "B");
                        var dataC = GameDataLoader.OptionalNumericData(level, "C");
                        var affectsMelee = dataB is > 0;
                        var affectsRanged = dataC.HasValue ? dataC.Value > 0 : dataB is null or <= 0;
                        if (!affectsMelee && !affectsRanged)
                        {
                            throw new InvalidDataException(
                                $"Production ability '{dto.Id}' has neither melee nor ranged aura flag.");
                        }

                        builder.RangedDamageAura = new RangedDamageAuraRule(
                            dto.Id,
                            RequiredPositive(level.Area, "Area", dto.Id),
                            RequiredRange(level, "A", 0.0, 10.0, dto.Id))
                        {
                            AffectsMelee = affectsMelee,
                            AffectsRanged = affectsRanged,
                        };
                        break;
                    case "AHab":
                    {
                        var dataA = RequiredRange(level, "A", 0.0, double.MaxValue, dto.Id);
                        var area = level.Area ?? 0.0;
                        var auraTargets = NormalizeTargets(level.Targets);
                        if (auraTargets.Count == 1 && auraTargets[0] == "self")
                        {
                            builder.ManaRegenAura = new ManaRegenAuraRule(dto.Id, dataA);
                            break;
                        }

                        if (!(area > 0) || !auraTargets.Contains("friend", StringComparer.Ordinal))
                        {
                            throw new InvalidDataException(
                                $"Expected a self-only or friendly-area mana bonus for '{dto.Id}'.");
                        }

                        builder.ManaRegenAura = new ManaRegenAuraRule(dto.Id, 0.0)
                        {
                            Radius = area,
                            RegenBonusFraction = dataA,
                        };
                        break;
                    }
                    case "AUfu":
                    {
                        var armorBonus = RequiredRange(level, "B", 0.0, 1000.0, dto.Id);
                        if (armorBonus <= 0)
                        {
                            throw new InvalidDataException($"Production ability '{dto.Id}' needs positive DataB armor bonus.");
                        }

                        builder.FrostArmor = new FrostArmorRule(
                            dto.Id,
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id),
                            armorBonus,
                            RequiredPositive(
                                GameDataLoader.RequiredNumericData(level, "A", dto.Id),
                                "DataA armor duration",
                                dto.Id),
                            RequiredPositive(level.Duration, "Duration", dto.Id),
                            RequiredPositive(level.HeroDuration ?? level.Duration, "HeroDuration", dto.Id))
                        {
                            Targets = NormalizeTargets(level.Targets),
                        };
                        break;
                    }
                    case "Afrz":
                        builder.FreezeAttack = new FreezeAttackRule(
                            dto.Id,
                            dto.Code,
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.Area, "Area", dto.Id),
                            RequiredPositive(level.Duration, "Duration", dto.Id),
                            RequiredPositive(level.HeroDuration ?? level.Duration, "HeroDuration", dto.Id),
                            NormalizeTargets(level.Targets));
                        break;
                    case "AOsf":
                        var summonUnitId = GameDataLoader.Blank(level.UnitId)
                            ?? throw new InvalidDataException($"Summon ability '{dto.Id}' has no UnitID.");
                        var summonCount = GameDataLoader.OptionalNumericData(level, "B") ?? 1.0;
                        if (summonCount < 1 || summonCount > 20 || summonCount % 1 != 0)
                        {
                            throw new InvalidDataException(
                                $"Summon ability '{dto.Id}' has invalid count {summonCount}.");
                        }

                        builder.Summon = new SummonRule(
                            dto.Id,
                            summonUnitId,
                            (int)summonCount,
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            level.ManaCost ?? 0.0,
                            RequiredPositive(level.Range, "Range", dto.Id),
                            RequiredPositive(level.Duration, "Duration", dto.Id),
                            NormalizeTargets(level.Targets));
                        break;
                    case "ANms":
                        builder.ManaShield = new ManaShieldRule(
                            dto.Id,
                            RequiredPositive(
                                GameDataLoader.RequiredNumericData(level, "A", dto.Id),
                                "DataA absorb per mana",
                                dto.Id),
                            RequiredPositive(level.ManaCost, "ManaCost", dto.Id),
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id));
                        break;
                    case "AUts":
                    {
                        // AUts: DataA = thorns reflect (0 on Naga rows), DataB =
                        // damage taken multiplier (0.8 / 0.7), DataC = armor bonus.
                        var damageTaken = GameDataLoader.OptionalNumericData(level, "B") ?? 1.0;
                        if (!double.IsFinite(damageTaken) || damageTaken <= 0 || damageTaken > 1.0)
                        {
                            throw new InvalidDataException(
                                $"Carapace ability '{dto.Id}' has invalid DataB damage factor {damageTaken}.");
                        }

                        var armorBonus = GameDataLoader.OptionalNumericData(level, "C") ?? 0.0;
                        if (!double.IsFinite(armorBonus) || armorBonus < 0)
                        {
                            throw new InvalidDataException(
                                $"Carapace ability '{dto.Id}' has invalid DataC armor bonus {armorBonus}.");
                        }

                        builder.Carapace = new CarapaceRule(dto.Id, damageTaken, armorBonus);
                        break;
                    }
                }
            }
        }

        foreach (var castId in production.ScriptedCasts.Keys)
        {
            if (!usedScriptedCasts.Contains(castId))
            {
                throw new InvalidDataException(
                    $"Production scripted cast '{castId}' does not match any ANpa ability on this slice's units.");
            }
        }

        if (production.MechanicalRules?.Grenade is { } grenadeRule &&
            !usedGrenades.Contains(grenadeRule.AbilityId))
        {
            throw new InvalidDataException(
                $"Production mechanical grenade '{grenadeRule.AbilityId}' does not match any ANpa ability on this slice's units.");
        }

        if (production.OrcRules?.WardCast is { } wardRule &&
            !usedWardCasts.Contains(wardRule.AbilityId))
        {
            throw new InvalidDataException(
                $"Production orc ward cast '{wardRule.AbilityId}' does not match any ANpa ability on this slice's units.");
        }

        if (production.ElfRules is { } elfRules)
        {
            foreach (var wave in elfRules.HealingWaves)
            {
                if (!usedHealingWaves.Contains(wave.AbilityId))
                {
                    throw new InvalidDataException(
                        $"Production elf healing wave '{wave.AbilityId}' does not match any Ahea ability on this slice's units.");
                }
            }

            if (!usedSunStrikes.Contains(elfRules.SunStrike.AbilityId))
            {
                throw new InvalidDataException(
                    $"Production elf sun strike '{elfRules.SunStrike.AbilityId}' does not match any ANpa ability on this slice's units.");
            }
        }

        if (production.NagaRules is { } nagaRules &&
            !usedNagaPurges.Contains(nagaRules.PurgeCast.AbilityId))
        {
            throw new InvalidDataException(
                $"Production naga purge '{nagaRules.PurgeCast.AbilityId}' does not match any ANpa ability on this slice's units.");
        }

        return new ReadOnlyDictionary<string, ProductionUnitAbilities>(
            builders.ToDictionary(pair => pair.Key, pair => pair.Value.Build(), StringComparer.Ordinal));
    }

    private static IReadOnlyList<string> NormalizeTargets(IEnumerable<string>? targets) =>
        Array.AsReadOnly((targets ?? Array.Empty<string>())
            .Select(target => target.Trim().ToLowerInvariant())
            .Where(target => target.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray());

    private static double RequiredPositive(double? value, string field, string abilityId) =>
        value is > 0 && double.IsFinite(value.Value)
            ? value.Value
            : throw new InvalidDataException($"Production ability '{abilityId}' needs positive {field}.");

    private static double RequiredRange(
        AbilityLevelDto level,
        string key,
        double minimum,
        double maximum,
        string abilityId)
    {
        var value = GameDataLoader.RequiredNumericData(level, key, abilityId);
        if (!double.IsFinite(value) || value < minimum || value > maximum)
        {
            throw new InvalidDataException(
                $"Production ability '{abilityId}' has invalid Data{key}={value}.");
        }

        return value;
    }

    private sealed class Builder
    {
        public CleaveRule? Cleave { get; set; }
        public AutoHealRule? AutoHeal { get; set; }
        public InnerFireRule? InnerFire { get; set; }
        public ResurrectRule? Resurrect { get; set; }
        public MagicBurstRule? MagicBurst { get; set; }
        public RangedDamageAuraRule? RangedDamageAura { get; set; }
        public ManaRegenAuraRule? ManaRegenAura { get; set; }
        public ScriptedCastRule? ScriptedCast { get; set; }
        public GrenadeRule? Grenade { get; set; }
        public WardCastRule? WardCast { get; set; }
        public FrostArmorRule? FrostArmor { get; set; }
        public FreezeAttackRule? FreezeAttack { get; set; }
        public HealingWaveRule? HealingWave { get; set; }
        public SunStrikeRule? SunStrike { get; set; }
        public PurgeCastRule? PurgeCast { get; set; }
        public SummonRule? Summon { get; set; }
        public ManaShieldRule? ManaShield { get; set; }
        public CarapaceRule? Carapace { get; set; }

        public ProductionUnitAbilities Build() =>
            new(Cleave, AutoHeal, InnerFire, Resurrect, MagicBurst, RangedDamageAura, ManaRegenAura)
            {
                ScriptedCast = ScriptedCast,
                Grenade = Grenade,
                WardCast = WardCast,
                FrostArmor = FrostArmor,
                FreezeAttack = FreezeAttack,
                HealingWave = HealingWave,
                SunStrike = SunStrike,
                PurgeCast = PurgeCast,
                Summon = Summon,
                ManaShield = ManaShield,
                Carapace = Carapace,
            };
    }
}
