using System.Collections.ObjectModel;
using AbilitiesDocument = BastionDuel.Core.Data.GameDataLoader.AbilitiesDocument;
using AbilityDto = BastionDuel.Core.Data.GameDataLoader.AbilityDto;

namespace BastionDuel.Core.Data;

/// <summary>
/// Hand-authored preset entry from the slice's required ability_rules object.
/// Parameters that the configured ability data does not provide (such as
/// Adef move-speed reduction or Arsk duration factor) must be declared here;
/// AbilityRulesLoader never substitutes hidden defaults for missing values.
/// </summary>
public sealed record AbilityRuleConfig(
    double? MoveSpeedFactor,
    double? SpellDamageFactor,
    double? DurationFactor,
    string? TargetMode,
    bool? VisualOnly,
    double? MissileSpeed)
{
    public static AbilityRuleConfig Empty { get; } = new(null, null, null, null, null, null);

    public bool HasAnyValue =>
        MoveSpeedFactor is not null ||
        SpellDamageFactor is not null ||
        DurationFactor is not null ||
        TargetMode is not null ||
        VisualOnly is not null ||
        MissileSpeed is not null;
}

public sealed record EvasionRule(
    string AbilityId,
    string Code,
    double EvasionChance,
    IReadOnlyList<string> Targets)
{
    public bool AppliesTo(string targetType) =>
        Targets.Count == 0 || Targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);
}

public sealed record DefenseRule(
    string AbilityId,
    string Code,
    double PierceDamageFactor,
    double MagicSpellDamageFactor,
    double RangedPierceReflectChancePercent,
    double MoveSpeedFactor,
    IReadOnlyList<string> Targets);

public sealed record SpellResistanceRule(
    string AbilityId,
    string Code,
    double SpellDamageFactor,
    IReadOnlyList<string> Targets);

public sealed record NegativeStatusResistanceRule(
    string AbilityId,
    string Code,
    double DurationFactor,
    IReadOnlyList<string> Targets);

public sealed record FlatDamageRule(
    string AbilityId,
    string Code,
    double FlatReduction,
    double MinimumDamage,
    IReadOnlyList<string> Targets)
{
    /// <summary>Assk DataA: chance (percent) for this reduction to apply. Defaults to 100 (always).</summary>
    public double ChancePercent { get; init; } = 100.0;
}

/// <summary>Awar pulverize: chance-based extra normal damage around the primary target.</summary>
public sealed record AreaProcRule(
    string AbilityId,
    string Code,
    double ChancePercent,
    double Damage,
    double FullRadius,
    double HalfRadius,
    IReadOnlyList<string> Targets);

/// <summary>Aroc multi-shot: basic attack also strikes nearby additional targets.</summary>
public sealed record MultiTargetAttackRule(
    string AbilityId,
    string Code,
    double Radius,
    int TargetCount,
    IReadOnlyList<string> Targets);

/// <summary>Abfk feedback: burns mana on hit and deals damage proportional to the mana burned.</summary>
public sealed record ManaBurnRule(
    string AbilityId,
    string Code,
    double ManaBurn,
    double DamageMultiplier,
    IReadOnlyList<string> Targets);

/// <summary>Aven poison: on-hit slow (move/attack) plus a 1-second damage-over-time pulse.</summary>
public sealed record PoisonAttackRule(
    string AbilityId,
    string Code,
    double DamagePerSecond,
    double MoveSpeedSlow,
    double AttackSpeedSlow,
    double DurationSeconds,
    double HeroDurationSeconds,
    string? BuffId,
    IReadOnlyList<string> Targets);

/// <summary>Adda death blast: one area spell-damage burst when the owner dies.</summary>
public sealed record DeathAreaDamageRule(
    string AbilityId,
    string Code,
    double Radius,
    double Damage,
    IReadOnlyList<string> Targets);

/// <summary>AOwk wind walk: automatic self stealth with a move-speed bonus and a backstab hit.</summary>
public sealed record WindWalkRule(
    string AbilityId,
    string Code,
    double ManaCost,
    double DurationSeconds,
    double HeroDurationSeconds,
    double MoveSpeedBonus,
    double BackstabDamage,
    string? BuffId);

public sealed record ArmorAuraRule(
    string AbilityId,
    string Code,
    double Radius,
    double ArmorBonus,
    string? BuffId,
    IReadOnlyList<string> Targets);

public sealed record PeriodicAbilityRule(
    string AbilityId,
    string Code,
    double CooldownSeconds,
    double Radius,
    double InstantDamage,
    double DamageOverTimePerSecond,
    double DurationSeconds,
    double MissileSpeed,
    string? BuffId,
    IReadOnlyList<string> Targets);

public sealed record OnAttackSpellRule(
    string AbilityId,
    string Code,
    double ChancePercent,
    string TriggeredAbilityId,
    string TriggeredCode,
    string? TargetMode,
    double Damage,
    int? MaxTargets,
    double? DamageReductionPerJump,
    double? Area,
    double? Range,
    double? DurationSeconds,
    string? BuffId,
    IReadOnlyList<string> Targets)
{
    public double ConeLength { get; init; }
    public double ConeEndRadius { get; init; }
    public double CooldownSeconds { get; init; }
    public double HeroDurationSeconds { get; init; }
}

/// <summary>
/// Executable MVP ability rules aggregated for a single unit. Script-only
/// markers (ANcl/Asph/Amgl) and visual-only placeholders (Aoar) are preserved
/// by ID without inventing combat behavior.
/// </summary>
public sealed record UnitAbilityRules(
    IReadOnlyList<string> AbilityIds,
    IReadOnlyList<UnitPassiveDefinition> Passives,
    IReadOnlyList<EvasionRule> Evasions,
    DefenseRule? Defense,
    SpellResistanceRule? SpellResistance,
    NegativeStatusResistanceRule? NegativeStatusResistance,
    FlatDamageRule? FlatDamage,
    ArmorAuraRule? ArmorAura,
    IReadOnlyList<PeriodicAbilityRule> Periodics,
    IReadOnlyList<OnAttackSpellRule> OnAttackSpells,
    IReadOnlyList<string> ScriptMarkerAbilityIds,
    IReadOnlyList<string> VisualOnlyAbilityIds)
{
    public IReadOnlyList<AreaProcRule> AreaProcs { get; init; } = Array.Empty<AreaProcRule>();
    public MultiTargetAttackRule? MultiTargetAttack { get; init; }
    public ManaBurnRule? ManaBurn { get; init; }
    public PoisonAttackRule? PoisonAttack { get; init; }
    public DeathAreaDamageRule? DeathAreaDamage { get; init; }
    public WindWalkRule? WindWalk { get; init; }

    public static UnitAbilityRules Empty { get; } = new(
        Array.Empty<string>(),
        Array.Empty<UnitPassiveDefinition>(),
        Array.Empty<EvasionRule>(),
        null,
        null,
        null,
        null,
        null,
        Array.Empty<PeriodicAbilityRule>(),
        Array.Empty<OnAttackSpellRule>(),
        Array.Empty<string>(),
        Array.Empty<string>());
}

/// <summary>
/// Loads canonical abilities.json (bastionduel.canonical.abilities.v2) and the
/// hand-authored preset ability_rules into per-unit executable rules.
/// </summary>
public static class AbilityRulesLoader
{
    public static IReadOnlyDictionary<string, UnitAbilityRules> Load(
        string path,
        IReadOnlyDictionary<string, AbilityRuleConfig> presets)
    {
        ArgumentNullException.ThrowIfNull(presets);
        if (presets.Count == 0)
        {
            throw new InvalidDataException("Slice preset ability_rules must not be empty.");
        }

        var document = GameDataLoader.ReadDocument<AbilitiesDocument>(path);
        if (document.Schema != "bastionduel.canonical.abilities.v2")
        {
            throw new InvalidDataException($"Unsupported abilities schema '{document.Schema}' in {path}.");
        }

        var byId = new Dictionary<string, AbilityDto>(StringComparer.Ordinal);
        foreach (var dto in document.Records)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || !byId.TryAdd(dto.Id, dto))
            {
                throw new InvalidDataException($"Duplicate or missing ability id '{dto.Id}' in {path}.");
            }
        }

        var resolved = new Dictionary<string, ResolvedAbility>(StringComparer.Ordinal);
        foreach (var (abilityId, preset) in presets)
        {
            if (string.IsNullOrWhiteSpace(abilityId) || preset is null)
            {
                throw new InvalidDataException("ability_rules contains an empty ability id or null entry.");
            }

            if (!byId.TryGetValue(abilityId, out var dto))
            {
                throw new InvalidDataException(
                    $"Preset ability_rules references unknown ability '{abilityId}' in {path}.");
            }

            resolved[abilityId] = ResolveRule(dto, preset, byId);
        }

        var builders = new Dictionary<string, UnitRulesBuilder>(StringComparer.Ordinal);
        foreach (var dto in document.Records)
        {
            var units = dto.ReferencedByUnits;
            if (units is null || units.Count == 0)
            {
                continue;
            }

            resolved.TryGetValue(dto.Id, out var rule);
            UnitPassiveDefinition? passive = null;
            if (dto.Code is "AOcr" or "AHbh")
            {
                passive = LoadOnAttackPassive(dto);
            }

            if (rule is null && passive is null)
            {
                continue;
            }

            foreach (var unitId in units)
            {
                if (!builders.TryGetValue(unitId, out var builder))
                {
                    builder = new UnitRulesBuilder();
                    builders.Add(unitId, builder);
                }

                if (rule is not null)
                {
                    builder.Add(rule);
                }

                if (passive is not null)
                {
                    builder.AddPassive(passive);
                }
            }
        }

        return new ReadOnlyDictionary<string, UnitAbilityRules>(
            builders.ToDictionary(pair => pair.Key, pair => pair.Value.Build(), StringComparer.Ordinal));
    }

    private static ResolvedAbility ResolveRule(
        AbilityDto dto,
        AbilityRuleConfig preset,
        IReadOnlyDictionary<string, AbilityDto> catalog)
    {
        var code = GameDataLoader.Blank(dto.Code)
            ?? throw new InvalidDataException($"Ability '{dto.Id}' has no code.");
        var level = dto.Levels?.FirstOrDefault()
            ?? throw new InvalidDataException($"Ability '{dto.Id}' has no level data.");
        var targets = NormalizeTargets(level.Targets);

        switch (code)
        {
            case "AEev":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var chance = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                RequireRange(chance, 0.0, 1.0, dto.Id, "DataA evasion chance");
                return ResolvedAbility.ForEvasion(new EvasionRule(dto.Id, code, chance, targets));
            }
            case "Adef":
            {
                var pierceFactor = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var magicFactor = GameDataLoader.RequiredNumericData(level, "E", dto.Id);
                var reflectChance = GameDataLoader.RequiredNumericData(level, "F", dto.Id);
                RequireRange(pierceFactor, 0.0, 1.0, dto.Id, "DataA pierce damage factor", exclusiveMin: true);
                RequireRange(magicFactor, 0.0, 1.0, dto.Id, "DataE magic/spell damage factor", exclusiveMin: true);
                RequireRange(reflectChance, 0.0, 100.0, dto.Id, "DataF reflect chance");
                var moveSpeed = RequirePresetFactor(
                    preset.MoveSpeedFactor, "move_speed_factor", dto.Id, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "move_speed_factor");
                return ResolvedAbility.ForDefense(new DefenseRule(
                    dto.Id, code, pierceFactor, magicFactor, reflectChance, moveSpeed, targets));
            }
            case "AIsr":
            {
                var spellFactor = RequirePresetFactor(
                    preset.SpellDamageFactor, "spell_damage_factor", dto.Id, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "spell_damage_factor");
                return ResolvedAbility.ForSpellResistance(new SpellResistanceRule(
                    dto.Id, code, spellFactor, targets));
            }
            case "Arsk":
            {
                var durationFactor = RequirePresetFactor(
                    preset.DurationFactor, "duration_factor", dto.Id, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "duration_factor");
                return ResolvedAbility.ForStatusResistance(new NegativeStatusResistanceRule(
                    dto.Id, code, durationFactor, targets));
            }
            case "Assk":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var reduction = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                var minimum = GameDataLoader.OptionalNumericData(level, "B") ?? 0.0;
                var chance = GameDataLoader.OptionalNumericData(level, "A") ?? 100.0;
                RequireRange(reduction, 0.0, double.MaxValue, dto.Id, "DataC flat reduction");
                RequireRange(minimum, 0.0, double.MaxValue, dto.Id, "DataB minimum damage");
                RequireRange(chance, 0.0, 100.0, dto.Id, "DataA block chance");
                return ResolvedAbility.ForFlatDamage(new FlatDamageRule(
                    dto.Id, code, reduction, minimum, targets) { ChancePercent = chance });
            }
            case "Awar":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var chance = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var areaDamage = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var fullRadius = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                var halfRadius = GameDataLoader.RequiredNumericData(level, "D", dto.Id);
                RequireRange(chance, 0.0, 100.0, dto.Id, "DataA proc chance");
                RequireRange(areaDamage, 0.0, double.MaxValue, dto.Id, "DataB area damage");
                RequireRange(fullRadius, 0.0, double.MaxValue, dto.Id, "DataC full radius", exclusiveMin: true);
                RequireRange(halfRadius, fullRadius, double.MaxValue, dto.Id, "DataD half radius");
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForAreaProc(new AreaProcRule(
                    dto.Id, code, chance, areaDamage, fullRadius, halfRadius, targets));
            }
            case "Aroc":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var extraTargets = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                RequireRange(extraTargets, 1.0, 99.0, dto.Id, "DataC extra target count");
                if (extraTargets % 1 != 0)
                {
                    throw new InvalidDataException($"Ability '{dto.Id}' has non-integer DataC target count.");
                }
                RequireTargetTypes(targets, dto.Id);
                // A03N DataC=1 -> 3 targets, A03O DataC=5 -> 7 targets (matches the card text).
                return ResolvedAbility.ForMultiTargetAttack(new MultiTargetAttackRule(
                    dto.Id, code, radius, (int)extraTargets + 2, targets));
            }
            case "Afbk":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var manaBurn = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var multiplier = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                RequireRange(manaBurn, 0.0, double.MaxValue, dto.Id, "DataA mana burn", exclusiveMin: true);
                RequireRange(multiplier, 0.0, double.MaxValue, dto.Id, "DataB damage multiplier", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForManaBurn(new ManaBurnRule(
                    dto.Id, code, manaBurn, multiplier, targets));
            }
            case "Aven":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var dps = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var moveSlow = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var attackSlow = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                RequireRange(dps, 0.0, double.MaxValue, dto.Id, "DataA poison damage", exclusiveMin: true);
                RequireRange(moveSlow, 0.0, 1.0, dto.Id, "DataB movement slow", exclusiveMin: true);
                RequireRange(attackSlow, 0.0, 1.0, dto.Id, "DataC attack slow", exclusiveMin: true);
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForPoisonAttack(new PoisonAttackRule(
                    dto.Id, code, dps, moveSlow, attackSlow, duration, heroDuration,
                    GameDataLoader.Blank(level.BuffId), targets));
            }
            case "Adda":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var deathDamage = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                RequireRange(radius, 0.0, double.MaxValue, dto.Id, "DataA death radius", exclusiveMin: true);
                RequireRange(deathDamage, 0.0, double.MaxValue, dto.Id, "DataB death damage", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForDeathAreaDamage(new DeathAreaDamageRule(
                    dto.Id, code, radius, deathDamage, targets));
            }
            case "AOwk":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var manaCost = RequirePositive(level.ManaCost, "ManaCost", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                var moveBonus = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var backstab = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                RequireRange(moveBonus, 0.0, 10.0, dto.Id, "DataB movement bonus");
                RequireRange(backstab, 0.0, double.MaxValue, dto.Id, "DataC backstab damage");
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                return ResolvedAbility.ForWindWalk(new WindWalkRule(
                    dto.Id, code, manaCost, duration, heroDuration, moveBonus, backstab,
                    GameDataLoader.Blank(level.BuffId)));
            }
            case "AHad":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var armorBonus = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                if (armorBonus == 0)
                {
                    throw new InvalidDataException($"Ability '{dto.Id}' has zero DataA armor bonus.");
                }

                return ResolvedAbility.ForArmorAura(new ArmorAuraRule(
                    dto.Id, code, radius, armorBonus, GameDataLoader.Blank(level.BuffId), targets));
            }
            case "Apxf":
            {
                var cooldown = RequirePositive(level.Cooldown, "Cooldown", dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var instantDamage = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var dotPerSecond = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                RequireRange(instantDamage, 0.0, double.MaxValue, dto.Id, "DataA instant damage");
                RequireRange(dotPerSecond, 0.0, double.MaxValue, dto.Id, "DataB damage over time", exclusiveMin: true);
                var missileSpeed = preset.MissileSpeed is { } speed && double.IsFinite(speed) && speed > 0
                    ? speed
                    : throw new InvalidDataException(
                        $"Preset ability_rules['{dto.Id}'] is missing required positive 'missile_speed'.");
                RequireOnlyPreset(preset, dto.Id, "missile_speed");
                return ResolvedAbility.ForPeriodic(new PeriodicAbilityRule(
                    dto.Id,
                    code,
                    cooldown,
                    radius,
                    instantDamage,
                    dotPerSecond,
                    duration,
                    missileSpeed,
                    GameDataLoader.Blank(level.BuffId),
                    targets));
            }
            case "AIsb":
            {
                var chancePercent = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                RequireRange(chancePercent, 0.0, 100.0, dto.Id, "DataB trigger chance", exclusiveMin: true);
                var triggeredId = GameDataLoader.Blank(level.UnitId)
                    ?? throw new InvalidDataException($"Ability '{dto.Id}' has no UnitID trigger target.");
                if (!catalog.TryGetValue(triggeredId, out var triggered))
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' references missing triggered ability '{triggeredId}'.");
                }

                var triggeredCode = GameDataLoader.Blank(triggered.Code)
                    ?? throw new InvalidDataException($"Triggered ability '{triggeredId}' has no code.");
                if (triggeredCode is not ("AOcl" or "ANfl" or "ANbf" or "AEer"))
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' triggers unsupported ability code '{triggeredCode}'.");
                }

                var triggeredLevel = triggered.Levels?.FirstOrDefault()
                    ?? throw new InvalidDataException($"Triggered ability '{triggeredId}' has no level data.");
                var damage = GameDataLoader.RequiredNumericData(triggeredLevel, "A", triggeredId);
                RequireRange(damage, 0.0, double.MaxValue, triggeredId, "DataA spell damage");

                int? maxTargets = null;
                double? damageReduction = null;
                if (triggeredCode is "AOcl" or "ANfl")
                {
                    if (GameDataLoader.OptionalNumericData(triggeredLevel, "B") is { } rawMaxTargets)
                    {
                        if (rawMaxTargets < 1 || rawMaxTargets > 100 || rawMaxTargets % 1 != 0)
                        {
                            throw new InvalidDataException(
                                $"Triggered ability '{triggeredId}' has invalid DataB target count '{rawMaxTargets}'.");
                        }

                        maxTargets = (int)rawMaxTargets;
                    }

                    if (triggeredCode == "AOcl" &&
                        GameDataLoader.OptionalNumericData(triggeredLevel, "C") is { } rawReduction)
                    {
                        RequireRange(
                            rawReduction, 0.0, 1.0, triggeredId, "DataC damage reduction", exclusiveMax: true);
                        damageReduction = rawReduction;
                    }
                }

                var targetMode = GameDataLoader.Blank(preset.TargetMode);
                if (targetMode is not null && targetMode != "attack_target")
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' has unsupported target_mode '{targetMode}'.");
                }

                if (triggeredCode == "ANbf" && targetMode != "attack_target")
                {
                    throw new InvalidDataException(
                        $"Breath ability '{dto.Id}' requires preset target_mode 'attack_target'.");
                }

                RequireOnlyPreset(preset, dto.Id, "target_mode");
                return ResolvedAbility.ForOnAttackSpell(new OnAttackSpellRule(
                    dto.Id,
                    code,
                    chancePercent,
                    triggeredId,
                    triggeredCode,
                    targetMode,
                    damage,
                    maxTargets,
                    damageReduction,
                    triggeredLevel.Area,
                    triggeredLevel.Range,
                    triggeredLevel.Duration,
                    GameDataLoader.Blank(triggeredLevel.BuffId),
                    triggeredCode is "ANbf" or "ANfl" or "AEer"
                        ? NormalizeTargets(triggeredLevel.Targets)
                        : targets)
                {
                    ConeLength = GameDataLoader.OptionalNumericData(triggeredLevel, "C") ?? 0,
                    ConeEndRadius = GameDataLoader.OptionalNumericData(triggeredLevel, "D") ?? 0,
                    CooldownSeconds = triggeredLevel.Cooldown ?? 0,
                    HeroDurationSeconds = triggeredLevel.HeroDuration ?? triggeredLevel.Duration ?? 0,
                });
            }
            case "ANcl" or "Asph" or "Amgl":
                RequireNoPresetOverrides(preset, dto.Id);
                return ResolvedAbility.ForScriptMarker(dto.Id);
            case "Aoar":
                if (preset.VisualOnly != true)
                {
                    throw new InvalidDataException(
                        $"Healing aura '{dto.Id}' requires preset visual_only=true in the MVP.");
                }

                RequireOnlyPreset(preset, dto.Id, "visual_only");
                return ResolvedAbility.ForVisualOnly(dto.Id);
            default:
                throw new InvalidDataException(
                    $"Ability '{dto.Id}' has unsupported MVP ability code '{code}'.");
        }
    }

    private static UnitPassiveDefinition LoadOnAttackPassive(AbilityDto dto)
    {
        var level = dto.Levels?.FirstOrDefault()
            ?? throw new InvalidDataException($"Ability '{dto.Id}' has no level data.");
        var targets = NormalizeTargets(level.Targets);
        if (targets.Count == 0)
        {
            throw new InvalidDataException($"Passive ability '{dto.Id}' has no target types.");
        }

        var chance = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
        switch (dto.Code)
        {
            case "AOcr":
                var multiplier = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                if (chance <= 0 || chance > 100 || multiplier <= 0)
                {
                    throw new InvalidDataException(
                        $"Critical strike ability '{dto.Id}' has invalid chance or multiplier.");
                }

                return new UnitPassiveDefinition(
                    AbilityId: dto.Id,
                    Code: dto.Code,
                    Targets: targets,
                    ChancePercent: chance,
                    Multiplier: multiplier,
                    BonusDamage: 0,
                    DurationSeconds: 0);
            case "AHbh":
                var bonusDamage = GameDataLoader.OptionalNumericData(level, "C") ?? 0;
                var duration = level.Duration ?? 0;
                if (chance <= 0 || chance > 100 || bonusDamage < 0 || duration <= 0)
                {
                    throw new InvalidDataException(
                        $"Bash ability '{dto.Id}' has invalid chance, bonus damage or duration.");
                }

                return new UnitPassiveDefinition(
                    AbilityId: dto.Id,
                    Code: dto.Code,
                    Targets: targets,
                    ChancePercent: chance,
                    Multiplier: 1,
                    BonusDamage: bonusDamage,
                    DurationSeconds: duration);
            default:
                throw new InvalidDataException($"Unsupported passive ability '{dto.Id}'.");
        }
    }

    private static IReadOnlyList<string> NormalizeTargets(IEnumerable<string>? targets) =>
        Array.AsReadOnly((targets ?? Array.Empty<string>())
            .Select(target => target.Trim().ToLowerInvariant())
            .Where(target => target.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray());

    private static void RequireTargetTypes(IReadOnlyList<string> targets, string abilityId)
    {
        if (targets.Count == 0)
        {
            throw new InvalidDataException($"Ability '{abilityId}' has no target types.");
        }
    }

    private static double RequirePositive(double? value, string field, string abilityId)
    {
        if (value is null || !double.IsFinite(value.Value) || value.Value <= 0)
        {
            throw new InvalidDataException($"Ability '{abilityId}' has invalid or missing {field}.");
        }

        return value.Value;
    }

    private static double RequirePresetFactor(
        double? value,
        string field,
        string abilityId,
        bool exclusiveMin = false)
    {
        if (value is null || !double.IsFinite(value.Value))
        {
            throw new InvalidDataException(
                $"Preset ability_rules['{abilityId}'] is missing required '{field}'.");
        }

        RequireRange(value.Value, 0.0, 1.0, abilityId, field, exclusiveMin);
        return value.Value;
    }

    private static void RequireRange(
        double value,
        double min,
        double max,
        string abilityId,
        string field,
        bool exclusiveMin = false,
        bool exclusiveMax = false)
    {
        if (!double.IsFinite(value) ||
            (exclusiveMin ? value <= min : value < min) ||
            (exclusiveMax ? value >= max : value > max))
        {
            throw new InvalidDataException(
                $"Ability '{abilityId}' has invalid {field} '{value}'.");
        }
    }

    private static void RequireNoPresetOverrides(AbilityRuleConfig preset, string abilityId)
    {
        if (preset.HasAnyValue)
        {
            throw new InvalidDataException(
                $"Preset ability_rules['{abilityId}'] does not accept overrides for this code.");
        }
    }

    private static void RequireOnlyPreset(
        AbilityRuleConfig preset,
        string abilityId,
        string allowedProperty)
    {
        if ((allowedProperty != "move_speed_factor" && preset.MoveSpeedFactor is not null) ||
            (allowedProperty != "spell_damage_factor" && preset.SpellDamageFactor is not null) ||
            (allowedProperty != "duration_factor" && preset.DurationFactor is not null) ||
            (allowedProperty != "target_mode" && preset.TargetMode is not null) ||
            (allowedProperty != "visual_only" && preset.VisualOnly is not null) ||
            (allowedProperty != "missile_speed" && preset.MissileSpeed is not null))
        {
            throw new InvalidDataException(
                $"Preset ability_rules['{abilityId}'] contains unexpected parameters.");
        }
    }

    private sealed class UnitRulesBuilder
    {
        private readonly List<string> _abilityIds = new();
        private readonly List<UnitPassiveDefinition> _passives = new();
        private readonly List<EvasionRule> _evasions = new();
        private readonly List<PeriodicAbilityRule> _periodics = new();
        private readonly List<OnAttackSpellRule> _onAttackSpells = new();
        private readonly List<string> _scriptMarkers = new();
        private readonly List<string> _visualOnly = new();
        private readonly List<AreaProcRule> _areaProcs = new();
        private DefenseRule? _defense;
        private SpellResistanceRule? _spellResistance;
        private NegativeStatusResistanceRule? _statusResistance;
        private FlatDamageRule? _flatDamage;
        private ArmorAuraRule? _armorAura;
        private MultiTargetAttackRule? _multiTargetAttack;
        private ManaBurnRule? _manaBurn;
        private PoisonAttackRule? _poisonAttack;
        private DeathAreaDamageRule? _deathAreaDamage;
        private WindWalkRule? _windWalk;

        public void Add(ResolvedAbility rule)
        {
            _abilityIds.Add(rule.AbilityId);
            switch (rule.Kind)
            {
                case ResolvedKind.Evasion:
                    _evasions.Add(rule.Evasion!);
                    break;
                case ResolvedKind.Defense:
                    if (_defense is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Adef rule.");
                    }

                    _defense = rule.Defense;
                    break;
                case ResolvedKind.SpellResistance:
                    if (_spellResistance is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AIsr rule.");
                    }

                    _spellResistance = rule.SpellResistance;
                    break;
                case ResolvedKind.StatusResistance:
                    if (_statusResistance is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Arsk rule.");
                    }

                    _statusResistance = rule.StatusResistance;
                    break;
                case ResolvedKind.FlatDamage:
                    if (_flatDamage is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Assk rule.");
                    }

                    _flatDamage = rule.FlatDamage;
                    break;
                case ResolvedKind.ArmorAura:
                    if (_armorAura is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AHad rule.");
                    }

                    _armorAura = rule.ArmorAura;
                    break;
                case ResolvedKind.AreaProc:
                    _areaProcs.Add(rule.AreaProc!);
                    break;
                case ResolvedKind.MultiTargetAttack:
                    if (_multiTargetAttack is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Aroc rule.");
                    }

                    _multiTargetAttack = rule.MultiTargetAttack;
                    break;
                case ResolvedKind.ManaBurn:
                    if (_manaBurn is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Afbk rule.");
                    }

                    _manaBurn = rule.ManaBurn;
                    break;
                case ResolvedKind.PoisonAttack:
                    if (_poisonAttack is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Aven rule.");
                    }

                    _poisonAttack = rule.PoisonAttack;
                    break;
                case ResolvedKind.DeathAreaDamage:
                    if (_deathAreaDamage is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Adda rule.");
                    }

                    _deathAreaDamage = rule.DeathAreaDamage;
                    break;
                case ResolvedKind.WindWalk:
                    if (_windWalk is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AOwk rule.");
                    }

                    _windWalk = rule.WindWalk;
                    break;
                case ResolvedKind.Periodic:
                    _periodics.Add(rule.Periodic!);
                    break;
                case ResolvedKind.OnAttackSpell:
                    _onAttackSpells.Add(rule.OnAttackSpell!);
                    break;
                case ResolvedKind.ScriptMarker:
                    _scriptMarkers.Add(rule.AbilityId);
                    break;
                case ResolvedKind.VisualOnly:
                    _visualOnly.Add(rule.AbilityId);
                    break;
            }
        }

        public void AddPassive(UnitPassiveDefinition passive) => _passives.Add(passive);

        public UnitAbilityRules Build() => new(
            Array.AsReadOnly(_abilityIds.ToArray()),
            Array.AsReadOnly(_passives.ToArray()),
            Array.AsReadOnly(_evasions.ToArray()),
            _defense,
            _spellResistance,
            _statusResistance,
            _flatDamage,
            _armorAura,
            Array.AsReadOnly(_periodics.ToArray()),
            Array.AsReadOnly(_onAttackSpells.ToArray()),
            Array.AsReadOnly(_scriptMarkers.ToArray()),
            Array.AsReadOnly(_visualOnly.ToArray()))
        {
            AreaProcs = Array.AsReadOnly(_areaProcs.ToArray()),
            MultiTargetAttack = _multiTargetAttack,
            ManaBurn = _manaBurn,
            PoisonAttack = _poisonAttack,
            DeathAreaDamage = _deathAreaDamage,
            WindWalk = _windWalk,
        };
    }

    private enum ResolvedKind
    {
        Evasion,
        Defense,
        SpellResistance,
        StatusResistance,
        FlatDamage,
        ArmorAura,
        AreaProc,
        MultiTargetAttack,
        ManaBurn,
        PoisonAttack,
        DeathAreaDamage,
        WindWalk,
        Periodic,
        OnAttackSpell,
        ScriptMarker,
        VisualOnly,
    }

    private sealed record ResolvedAbility(
        string AbilityId,
        ResolvedKind Kind,
        EvasionRule? Evasion = null,
        DefenseRule? Defense = null,
        SpellResistanceRule? SpellResistance = null,
        NegativeStatusResistanceRule? StatusResistance = null,
        FlatDamageRule? FlatDamage = null,
        ArmorAuraRule? ArmorAura = null,
        AreaProcRule? AreaProc = null,
        MultiTargetAttackRule? MultiTargetAttack = null,
        ManaBurnRule? ManaBurn = null,
        PoisonAttackRule? PoisonAttack = null,
        DeathAreaDamageRule? DeathAreaDamage = null,
        WindWalkRule? WindWalk = null,
        PeriodicAbilityRule? Periodic = null,
        OnAttackSpellRule? OnAttackSpell = null)
    {
        public static ResolvedAbility ForEvasion(EvasionRule rule) =>
            new(rule.AbilityId, ResolvedKind.Evasion, Evasion: rule);

        public static ResolvedAbility ForDefense(DefenseRule rule) =>
            new(rule.AbilityId, ResolvedKind.Defense, Defense: rule);

        public static ResolvedAbility ForSpellResistance(SpellResistanceRule rule) =>
            new(rule.AbilityId, ResolvedKind.SpellResistance, SpellResistance: rule);

        public static ResolvedAbility ForStatusResistance(NegativeStatusResistanceRule rule) =>
            new(rule.AbilityId, ResolvedKind.StatusResistance, StatusResistance: rule);

        public static ResolvedAbility ForFlatDamage(FlatDamageRule rule) =>
            new(rule.AbilityId, ResolvedKind.FlatDamage, FlatDamage: rule);

        public static ResolvedAbility ForArmorAura(ArmorAuraRule rule) =>
            new(rule.AbilityId, ResolvedKind.ArmorAura, ArmorAura: rule);

        public static ResolvedAbility ForAreaProc(AreaProcRule rule) =>
            new(rule.AbilityId, ResolvedKind.AreaProc, AreaProc: rule);

        public static ResolvedAbility ForMultiTargetAttack(MultiTargetAttackRule rule) =>
            new(rule.AbilityId, ResolvedKind.MultiTargetAttack, MultiTargetAttack: rule);

        public static ResolvedAbility ForManaBurn(ManaBurnRule rule) =>
            new(rule.AbilityId, ResolvedKind.ManaBurn, ManaBurn: rule);

        public static ResolvedAbility ForPoisonAttack(PoisonAttackRule rule) =>
            new(rule.AbilityId, ResolvedKind.PoisonAttack, PoisonAttack: rule);

        public static ResolvedAbility ForDeathAreaDamage(DeathAreaDamageRule rule) =>
            new(rule.AbilityId, ResolvedKind.DeathAreaDamage, DeathAreaDamage: rule);

        public static ResolvedAbility ForWindWalk(WindWalkRule rule) =>
            new(rule.AbilityId, ResolvedKind.WindWalk, WindWalk: rule);

        public static ResolvedAbility ForPeriodic(PeriodicAbilityRule rule) =>
            new(rule.AbilityId, ResolvedKind.Periodic, Periodic: rule);

        public static ResolvedAbility ForOnAttackSpell(OnAttackSpellRule rule) =>
            new(rule.AbilityId, ResolvedKind.OnAttackSpell, OnAttackSpell: rule);

        public static ResolvedAbility ForScriptMarker(string abilityId) =>
            new(abilityId, ResolvedKind.ScriptMarker);

        public static ResolvedAbility ForVisualOnly(string abilityId) =>
            new(abilityId, ResolvedKind.VisualOnly);
    }
}
