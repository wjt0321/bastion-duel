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
    double DurationSeconds);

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
    double BonusFraction);

public sealed record ManaRegenAuraRule(string AbilityId, double ManaPerSecond);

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
        foreach (var dto in document.Records)
        {
            if (dto.Code is not ("ANca" or "Ahea" or "Ainf" or "AHre" or "ANpa" or "AEar" or "AHab") ||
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
                        builder.InnerFire = new InnerFireRule(
                            dto.Id,
                            (int)RequiredRange(level, "B", 0.0, 10000.0, dto.Id),
                            RequiredRange(level, "D", 0.0, 10000.0, dto.Id),
                            RequiredPositive(level.Cooldown, "Cooldown", dto.Id),
                            RequiredPositive(level.Range, "Range", dto.Id),
                            RequiredPositive(level.Duration, "Duration", dto.Id));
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
                        if (production.MechanicalRules?.Grenade is { } grenade &&
                            string.Equals(grenade.AbilityId, dto.Id, StringComparison.Ordinal))
                        {
                            builder.Grenade = grenade;
                            usedGrenades.Add(dto.Id);
                            break;
                        }

                        if (production.ScriptedCasts.TryGetValue(dto.Id, out var scripted))
                        {
                            if (scripted.TriggeredCode != "AEer")
                            {
                                throw new InvalidDataException(
                                    $"Production scripted cast '{dto.Id}' has unsupported triggered code '{scripted.TriggeredCode}'.");
                            }

                            builder.ScriptedCast = scripted;
                            usedScriptedCasts.Add(dto.Id);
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
                        builder.RangedDamageAura = new RangedDamageAuraRule(
                            dto.Id,
                            RequiredPositive(level.Area, "Area", dto.Id),
                            RequiredRange(level, "A", 0.0, 10.0, dto.Id));
                        break;
                    case "AHab":
                        if (level.Targets?.Contains("self", StringComparer.OrdinalIgnoreCase) != true)
                        {
                            throw new InvalidDataException($"Expected a self-only mana bonus for '{dto.Id}'.");
                        }
                        builder.ManaRegenAura = new ManaRegenAuraRule(
                            dto.Id,
                            RequiredRange(level, "A", 0.0, double.MaxValue, dto.Id));
                        break;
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

        public ProductionUnitAbilities Build() =>
            new(Cleave, AutoHeal, InnerFire, Resurrect, MagicBurst, RangedDamageAura, ManaRegenAura)
            {
                ScriptedCast = ScriptedCast,
                Grenade = Grenade,
            };
    }
}
