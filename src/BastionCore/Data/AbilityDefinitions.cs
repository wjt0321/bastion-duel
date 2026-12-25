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
    double? MissileSpeed,
    double? SlowFactor = null,
    double? CapFactor = null,
    double? ChancePercent = null)
{
    public static AbilityRuleConfig Empty { get; } = new(null, null, null, null, null, null);

    public bool HasAnyValue =>
        MoveSpeedFactor is not null ||
        SpellDamageFactor is not null ||
        DurationFactor is not null ||
        TargetMode is not null ||
        VisualOnly is not null ||
        MissileSpeed is not null ||
        SlowFactor is not null ||
        CapFactor is not null ||
        ChancePercent is not null;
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

/// <summary>
/// Adda death blast: one area spell-damage burst when the owner dies. The
/// mechanical variants additionally carry an outer ring (DataC radius, DataD
/// damage): victims inside the inner DataA radius take DataB, victims in
/// (DataA, DataC] take DataD. Legacy rows leave both at zero.
/// </summary>
public sealed record DeathAreaDamageRule(
    string AbilityId,
    string Code,
    double Radius,
    double Damage,
    IReadOnlyList<string> Targets)
{
    public double OuterRadius { get; init; }
    public double OuterDamage { get; init; }
}

/// <summary>Asds self destruct (n01V): inner ring DataC damage, outer ring DataD damage.</summary>
public sealed record SelfDestructRule(
    string AbilityId,
    string Code,
    double InnerRadius,
    double InnerDamage,
    double OuterRadius,
    double OuterDamage,
    double StructureFactor,
    IReadOnlyList<string> Targets);

/// <summary>Afrb concussive shell: on-hit move and attack slow on the primary target.</summary>
public sealed record SlowAttackRule(
    string AbilityId,
    string Code,
    double SlowFactor,
    double DurationSeconds,
    double HeroDurationSeconds,
    string? BuffId,
    IReadOnlyList<string> Targets);

/// <summary>ANde pulverize (n02B A08R): basic attacks deal DataB times damage to structures.</summary>
public sealed record StructureDamageRule(
    string AbilityId,
    string Code,
    double StructureFactor,
    IReadOnlyList<string> Targets);

/// <summary>AOac command aura (n02B A0CM): enemies inside Area deal reduced damage (1 + DataA).</summary>
public sealed record EnemyDamageAuraRule(
    string AbilityId,
    string Code,
    double Radius,
    double DamageFactor,
    IReadOnlyList<string> Targets);

/// <summary>Apxf instant anti-air rocket (DataB empty, Duration 0.01).</summary>
public sealed record AntiAirRocketRule(
    string AbilityId,
    string Code,
    double Radius,
    double Damage,
    double CooldownSeconds,
    IReadOnlyList<string> Targets);

/// <summary>AIas stim pack: stacking attack speed and building-ability block chance.</summary>
public sealed record StimPackRule(
    string AbilityId,
    string Code,
    double PerStackBonus,
    double MaxBonus,
    double BlockChancePercent);

/// <summary>AOae electromagnetic aura: enemy move/attack slow inside Area.</summary>
public sealed record EnemySlowAuraRule(
    string AbilityId,
    string Code,
    double Radius,
    double MoveSpeedFactor,
    double AttackSpeedFactor,
    IReadOnlyList<string> Targets);

/// <summary>Abof burning cannon: on-hit area burn around the primary target.</summary>
public sealed record BurningAttackRule(
    string AbilityId,
    string Code,
    double Radius,
    double DamagePerSecond,
    double DurationSeconds,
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

/// <summary>
/// Absk berserk (n00V/n01O A02I): a kill refreshes a timed self buff that adds
/// attack speed (DataB 2 = +200%), movement speed (DataA 0.25 = +25%) and
/// increases damage taken (DataC 0.1 = +10%).
/// </summary>
public sealed record BerserkRule(
    string AbilityId,
    string Code,
    double MoveSpeedBonus,
    double AttackSpeedBonus,
    double DamageTakenBonus,
    double DurationSeconds,
    double HeroDurationSeconds);

/// <summary>
/// Aweb/Aens grounding (n01O A0F8, n00V A06H): auto-cast on an airborne enemy
/// in range; the victim is rooted on the ground and counts as a ground unit
/// for targeting and splash so melee units can attack it.
/// </summary>
public sealed record GroundingRule(
    string AbilityId,
    string Code,
    double CooldownSeconds,
    double Range,
    double DurationSeconds,
    double HeroDurationSeconds,
    IReadOnlyList<string> Targets);

/// <summary>Adts detection (Gul'dan A0EH): reveals stealthed enemies within Range.</summary>
public sealed record DetectionRule(string AbilityId, string Code, double Radius);

/// <summary>Aoar self-healing aura with a non-zero DataA (n01O A0BO: +8 HP/s).</summary>
public sealed record HealingAuraRule(
    string AbilityId,
    string Code,
    double HpPerSecond,
    double Radius,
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
    /// <summary>Aprg purge slow factor (0..1); zero for every other triggered code.</summary>
    public double SlowFactor { get; init; }
    /// <summary>ANab voodoo (A0EX): DataA movement slowdown fraction (0.15 = −15%).</summary>
    public double MoveSpeedSlow { get; init; }
    /// <summary>ANab voodoo (A0EX): DataB attack slowdown fraction (0.15 = −15%).</summary>
    public double AttackSpeedSlow { get; init; }
    /// <summary>ANab voodoo (A0EX): DataC temporary armor reduction.</summary>
    public double ArmorReduction { get; init; }
    /// <summary>ANab voodoo (A0EX): DataD damage per second burn.</summary>
    public double DamagePerSecond { get; init; }
    /// <summary>Triggered ability ManaCost (AUsl sleep: 40); zero for every other triggered code.</summary>
    public double ManaCost { get; init; }
}

/// <summary>
/// AIva lifesteal (S003): weapon damage dealt to a valid target heals the
/// attacker by Fraction of the damage dealt.
/// </summary>
public sealed record LifestealRule(
    string AbilityId,
    string Code,
    double Fraction,
    IReadOnlyList<string> Targets);

/// <summary>
/// Afae faerie fire (A00W): auto-cast on an enemy in range, reducing its armor
/// for DurationSeconds (HeroDurationSeconds against heroes).
/// </summary>
public sealed record FaerieFireRule(
    string AbilityId,
    string Code,
    double ArmorReduction,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    double DurationSeconds,
    double HeroDurationSeconds,
    string? BuffId,
    IReadOnlyList<string> Targets);

/// <summary>
/// Apsh phase shift (n02U): when the unit takes damage it becomes invulnerable
/// for DurationSeconds and cannot attack while phased.
/// </summary>
public sealed record PhaseShiftRule(
    string AbilityId,
    string Code,
    double DurationSeconds,
    double HeroDurationSeconds,
    double CooldownSeconds,
    double ManaCost);

/// <summary>
/// ANba phoenix mark (A0EA): attacks against a valid target deal BonusDamage
/// and mark it; a marked unit that dies summons SummonCount copies of
/// SummonUnitId for the marker's owner.
/// </summary>
public sealed record PhoenixMarkRule(
    string AbilityId,
    string Code,
    double BonusDamage,
    int SummonCount,
    double DurationSeconds,
    double CooldownSeconds,
    double ManaCost,
    double Range,
    string SummonUnitId,
    IReadOnlyList<string> Targets);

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
    public SelfDestructRule? SelfDestruct { get; init; }
    public SlowAttackRule? SlowAttack { get; init; }
    public IReadOnlyList<AntiAirRocketRule> AntiAirRockets { get; init; } = Array.Empty<AntiAirRocketRule>();
    public StimPackRule? StimPack { get; init; }
    public EnemySlowAuraRule? EnemySlowAura { get; init; }
    public BurningAttackRule? BurningAttack { get; init; }
    public BerserkRule? Berserk { get; init; }
    public GroundingRule? Grounding { get; init; }
    public DetectionRule? Detection { get; init; }
    public HealingAuraRule? HealingAura { get; init; }
    public StructureDamageRule? StructureDamage { get; init; }
    public EnemyDamageAuraRule? EnemyDamageAura { get; init; }
    public LifestealRule? Lifesteal { get; init; }
    public FaerieFireRule? FaerieFire { get; init; }
    public PhaseShiftRule? PhaseShift { get; init; }
    public PhoenixMarkRule? PhoenixMark { get; init; }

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

            resolved[abilityId] = ResolveRule(dto, preset, byId, presets);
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

    /// <summary>
    /// Loads a poison row at an explicit 1-based level from canonical abilities.json.
    /// Used for Naga Aspo (A00C), where units spawn at script-forced different levels
    /// (L1 for lizards/hatchlings, L2 for hydra/mid-hydra). DataB (move slow) is
    /// optional on Aspo and defaults to 0 (no movement slow).
    /// </summary>
    public static PoisonAttackRule LoadPoisonAttackRule(string path, string abilityId, int levelNumber)
    {
        var document = GameDataLoader.ReadDocument<GameDataLoader.AbilitiesDocument>(path);
        var dto = document.Records.FirstOrDefault(record =>
            string.Equals(record.Id, abilityId, StringComparison.Ordinal))
            ?? throw new InvalidDataException($"Poison ability '{abilityId}' not found in {path}.");
        if (dto.Levels is null || levelNumber < 1 || levelNumber > dto.Levels.Count)
        {
            throw new InvalidDataException(
                $"Poison ability '{abilityId}' has no level {levelNumber} in {path}.");
        }

        var level = dto.Levels[levelNumber - 1];
        var code = GameDataLoader.Blank(dto.Code)
            ?? throw new InvalidDataException($"Poison ability '{abilityId}' has no code.");
        var targets = NormalizeTargets(level.Targets);
        var dps = GameDataLoader.RequiredNumericData(level, "A", abilityId);
        var moveSlow = GameDataLoader.OptionalNumericData(level, "B") ?? 0.0;
        var attackSlow = GameDataLoader.OptionalNumericData(level, "C") ?? 0.0;
        var duration = RequirePositive(level.Duration, "Duration", abilityId);
        var heroDuration = level.HeroDuration ?? duration;
        RequireRange(dps, 0.0, double.MaxValue, abilityId, "DataA poison damage", exclusiveMin: true);
        RequireRange(moveSlow, 0.0, 1.0, abilityId, "DataB movement slow");
        RequireRange(attackSlow, 0.0, 1.0, abilityId, "DataC attack slow");
        RequireRange(heroDuration, 0.0, double.MaxValue, abilityId, "HeroDuration", exclusiveMin: true);
        RequireTargetTypes(targets, abilityId);
        return new PoisonAttackRule(
            abilityId, code, dps, moveSlow, attackSlow, duration, heroDuration,
            GameDataLoader.Blank(level.BuffId), targets);
    }

    private static ResolvedAbility ResolveRule(
        AbilityDto dto,
        AbilityRuleConfig preset,
        IReadOnlyDictionary<string, AbilityDto> catalog,
        IReadOnlyDictionary<string, AbilityRuleConfig> presets)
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
                var reflectChance = GameDataLoader.OptionalNumericData(level, "F") ?? 0.0;
                RequireRange(pierceFactor, 0.0, 1.0, dto.Id, "DataA pierce damage factor", exclusiveMin: true);
                RequireRange(magicFactor, 0.0, 1.0, dto.Id, "DataE magic/spell damage factor", exclusiveMin: true);
                RequireRange(reflectChance, 0.0, 100.0, dto.Id, "DataF reflect chance");
                var moveSpeed = RequirePresetFactor(
                    preset.MoveSpeedFactor, "move_speed_factor", dto.Id, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "move_speed_factor");
                return ResolvedAbility.ForDefense(new DefenseRule(
                    dto.Id, code, pierceFactor, magicFactor, reflectChance, moveSpeed, targets));
            }
            case "ANde":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var percent = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var structureFactor = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                RequireRange(percent, 0.0, 100.0, dto.Id, "DataA structure damage percent");
                RequireRange(structureFactor, 1.0, 10.0, dto.Id, "DataB structure damage factor");
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForStructureDamage(new StructureDamageRule(
                    dto.Id, code, structureFactor, targets));
            }
            case "AOac":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var damageDelta = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                RequireRange(damageDelta, -1.0, 0.0, dto.Id, "DataA enemy damage delta", exclusiveMin: true, exclusiveMax: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForEnemyDamageAura(new EnemyDamageAuraRule(
                    dto.Id, code, radius, 1.0 + damageDelta, targets));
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
                var outerRadius = GameDataLoader.OptionalNumericData(level, "C") ?? 0.0;
                var outerDamage = GameDataLoader.OptionalNumericData(level, "D") ?? 0.0;
                RequireRange(radius, 0.0, double.MaxValue, dto.Id, "DataA death radius", exclusiveMin: true);
                RequireRange(deathDamage, 0.0, double.MaxValue, dto.Id, "DataB death damage", exclusiveMin: true);
                RequireRange(outerRadius, 0.0, double.MaxValue, dto.Id, "DataC death outer radius");
                RequireRange(outerDamage, 0.0, double.MaxValue, dto.Id, "DataD death outer damage");
                if (outerRadius > 0 && outerRadius + 1e-9 < radius)
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' has outer death radius {outerRadius} smaller than inner radius {radius}.");
                }
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForDeathAreaDamage(new DeathAreaDamageRule(
                    dto.Id, code, radius, deathDamage, targets)
                {
                    OuterRadius = outerRadius,
                    OuterDamage = outerDamage,
                });
            }
            case "Asds":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var innerRadius = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var outerRadius = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var innerDamage = GameDataLoader.RequiredNumericData(level, "C", dto.Id);
                var outerDamage = GameDataLoader.RequiredNumericData(level, "D", dto.Id);
                var structureFactor = GameDataLoader.RequiredNumericData(level, "E", dto.Id);
                RequireRange(innerRadius, 0.0, double.MaxValue, dto.Id, "DataA inner radius", exclusiveMin: true);
                RequireRange(outerRadius, innerRadius, double.MaxValue, dto.Id, "DataB outer radius");
                RequireRange(innerDamage, 0.0, double.MaxValue, dto.Id, "DataC inner damage");
                RequireRange(outerDamage, 0.0, double.MaxValue, dto.Id, "DataD outer damage");
                RequireRange(structureFactor, 0.0, 1.0, dto.Id, "DataE structure factor", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForSelfDestruct(new SelfDestructRule(
                    dto.Id, code, innerRadius, innerDamage, outerRadius, outerDamage, structureFactor, targets));
            }
            case "Afrb" or "Afra":
            {
                var slowFactor = RequirePresetRange(
                    preset.SlowFactor, "slow_factor", dto.Id, 0.0, 1.0, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "slow_factor");
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForSlowAttack(new SlowAttackRule(
                    dto.Id, code, slowFactor, duration, heroDuration,
                    GameDataLoader.Blank(level.BuffId), targets));
            }
            case "AIas":
            {
                RequireOnlyPreset(preset, dto.Id, "cap_factor", "chance_percent");
                var perStack = 0.0;
                foreach (var item in dto.Levels ?? new())
                {
                    var step = GameDataLoader.OptionalNumericData(item, "A");
                    if (step is > 0)
                    {
                        perStack = step.Value;
                        break;
                    }
                }

                if (!(perStack > 0))
                {
                    throw new InvalidDataException($"Ability '{dto.Id}' has no positive DataA attack-speed step.");
                }

                var maxBonus = RequirePresetRange(
                    preset.CapFactor, "cap_factor", dto.Id, 0.0, 10.0, exclusiveMin: true);
                var chance = RequirePresetRange(
                    preset.ChancePercent, "chance_percent", dto.Id, 0.0, 100.0, exclusiveMin: true);
                return ResolvedAbility.ForStimPack(new StimPackRule(dto.Id, code, perStack, maxBonus, chance));
            }
            case "AOae":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var moveDelta = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var attackDelta = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                RequireRange(moveDelta, -1.0, 0.0, dto.Id, "DataA move slow", exclusiveMin: true, exclusiveMax: true);
                RequireRange(attackDelta, -1.0, 0.0, dto.Id, "DataB attack slow", exclusiveMin: true, exclusiveMax: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForEnemySlowAura(new EnemySlowAuraRule(
                    dto.Id, code, radius, 1.0 + moveDelta, 1.0 + attackDelta, targets));
            }
            case "Abof":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Area, "Area", dto.Id);
                var pulseDamage = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                var pulseInterval = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                RequireRange(pulseDamage, 0.0, double.MaxValue, dto.Id, "DataA burning damage", exclusiveMin: true);
                RequireRange(pulseInterval, 0.0, double.MaxValue, dto.Id, "DataB burning interval", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForBurningAttack(new BurningAttackRule(
                    dto.Id, code, radius, pulseDamage / pulseInterval, duration, targets));
            }
            case "Aprg":
            {
                RequirePresetRange(preset.SlowFactor, "slow_factor", dto.Id, 0.0, 1.0, exclusiveMin: true);
                RequireOnlyPreset(preset, dto.Id, "slow_factor");
                return ResolvedAbility.ForScriptMarker(dto.Id);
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
                if (GameDataLoader.OptionalNumericData(level, "B") is null &&
                    (level.Duration ?? 0.0) <= 0.05)
                {
                    // Instant Apxf strikes (A09F / A0C4..A0C6, A0EE) carry only
                    // DataA damage and a 0.01s duration: instant damage to one
                    // random enemy of the row's own target types in range, no
                    // projectile or burn.
                    RequireNoPresetOverrides(preset, dto.Id);
                    RequireRange(instantDamage, 0.0, double.MaxValue, dto.Id, "DataA rocket damage");
                    RequireTargetTypes(targets, dto.Id);
                    return ResolvedAbility.ForAntiAirRocket(new AntiAirRocketRule(
                        dto.Id, code, radius, instantDamage, cooldown, targets));
                }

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
                if (triggeredCode is not ("AOcl" or "ANfl" or "ANbf" or "AEer" or "Aprg" or "ANab" or "AUsl" or "ACtb" or "AUcs"))
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' triggers unsupported ability code '{triggeredCode}'.");
                }

                var triggeredLevel = triggered.Levels?.FirstOrDefault()
                    ?? throw new InvalidDataException($"Triggered ability '{triggeredId}' has no level data.");
                double damage;
                int? maxTargets = null;
                double? damageReduction = null;
                double slowFactor = 0.0;
                double voodooMoveSlow = 0.0;
                double voodooAttackSlow = 0.0;
                double voodooArmorReduction = 0.0;
                double voodooDamagePerSecond = 0.0;
                if (triggeredCode == "Aprg")
                {
                    if (!presets.TryGetValue(triggeredId, out var purgePreset))
                    {
                        throw new InvalidDataException(
                            $"Ability '{dto.Id}' triggers Aprg '{triggeredId}' without a preset entry.");
                    }

                    slowFactor = RequirePresetRange(
                        purgePreset.SlowFactor, "slow_factor", triggeredId, 0.0, 1.0, exclusiveMin: true);
                    damage = 0.0;
                }
                else if (triggeredCode == "ANab")
                {
                    // A0EX voodoo: DataA/DataB are negative slow deltas, DataC is
                    // armor reduction, DataD is burn DPS. Area/Duration/Cooldown
                    // are read from the canonical triggered row below.
                    var moveDelta = GameDataLoader.RequiredNumericData(triggeredLevel, "A", triggeredId);
                    var attackDelta = GameDataLoader.RequiredNumericData(triggeredLevel, "B", triggeredId);
                    var armorReduction = GameDataLoader.RequiredNumericData(triggeredLevel, "C", triggeredId);
                    var voodooDps = GameDataLoader.RequiredNumericData(triggeredLevel, "D", triggeredId);
                    RequireRange(moveDelta, -1.0, 0.0, triggeredId, "DataA move slow", exclusiveMin: true, exclusiveMax: true);
                    RequireRange(attackDelta, -1.0, 0.0, triggeredId, "DataB attack slow", exclusiveMin: true, exclusiveMax: true);
                    RequireRange(armorReduction, 0.0, double.MaxValue, triggeredId, "DataC armor reduction", exclusiveMin: true);
                    RequireRange(voodooDps, 0.0, double.MaxValue, triggeredId, "DataD damage per second", exclusiveMin: true);
                    voodooMoveSlow = -moveDelta;
                    voodooAttackSlow = -attackDelta;
                    voodooArmorReduction = armorReduction;
                    voodooDamagePerSecond = voodooDps;
                    damage = 0.0;
                }
                else if (triggeredCode == "AUsl")
                {
                    // ACsl sleep: DataA is a dummy level value; the spell only
                    // applies the sleep status (duration / hero duration below).
                    damage = 0.0;
                }
                else
                {
                    if (triggeredCode == "AEer")
                    {
                        // AEer rows may leave DataA blank (A0BM: freeze only, no
                        // damage over time); frost rows carry the per-second burn
                        // (A03W 15, A047 20) and root-row burn rows carry a pulse.
                        damage = GameDataLoader.OptionalNumericData(triggeredLevel, "A") ?? 0.0;
                    }
                    else
                    {
                        damage = GameDataLoader.RequiredNumericData(triggeredLevel, "A", triggeredId);
                    }

                    RequireRange(damage, 0.0, double.MaxValue, triggeredId, "DataA spell damage");
                }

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
                if (triggeredCode == "ANab")
                {
                    RequireRange(
                        triggeredLevel.Area ?? 0.0, 0.0, double.MaxValue, triggeredId, "Area", exclusiveMin: true);
                    RequireRange(
                        triggeredLevel.Cooldown ?? 0.0, 0.0, double.MaxValue, triggeredId, "Cooldown", exclusiveMin: true);
                    RequireRange(
                        triggeredLevel.Duration ?? 0.0, 0.0, double.MaxValue, triggeredId, "Duration", exclusiveMin: true);
                    RequireTargetTypes(targets, dto.Id);
                }

                if (triggeredCode == "AUsl")
                {
                    RequireRange(
                        triggeredLevel.Duration ?? 0.0, 0.0, double.MaxValue, triggeredId, "Duration", exclusiveMin: true);
                    RequireRange(
                        triggeredLevel.HeroDuration ?? triggeredLevel.Duration ?? 0.0,
                        0.0, double.MaxValue, triggeredId, "HeroDuration", exclusiveMin: true);
                    RequireRange(triggeredLevel.Cooldown ?? 0.0, 0.0, double.MaxValue, triggeredId, "Cooldown");
                    RequireRange(triggeredLevel.ManaCost ?? 0.0, 0.0, double.MaxValue, triggeredId, "ManaCost");
                    RequireTargetTypes(targets, dto.Id);
                }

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
                    triggeredCode is "ANbf" or "ANfl" or "AEer" or "Aprg" or "ANab" or "AUsl" or "AUcs"
                        ? NormalizeTargets(triggeredLevel.Targets)
                        : targets)
                {
                    ConeLength = GameDataLoader.OptionalNumericData(triggeredLevel, "C") ?? 0,
                    ConeEndRadius = GameDataLoader.OptionalNumericData(triggeredLevel, "D") ?? 0,
                    CooldownSeconds = triggeredLevel.Cooldown ?? 0,
                    HeroDurationSeconds = triggeredLevel.HeroDuration ?? triggeredLevel.Duration ?? 0,
                    SlowFactor = slowFactor,
                    MoveSpeedSlow = voodooMoveSlow,
                    AttackSpeedSlow = voodooAttackSlow,
                    ArmorReduction = voodooArmorReduction,
                    DamagePerSecond = voodooDamagePerSecond,
                    ManaCost = triggeredCode == "AUsl" ? triggeredLevel.ManaCost ?? 0 : 0,
                });
            }
            case "Absk":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                var moveBonus = GameDataLoader.OptionalNumericData(level, "A") ?? 0.0;
                var attackBonus = GameDataLoader.OptionalNumericData(level, "B") ?? 0.0;
                var damageTaken = GameDataLoader.OptionalNumericData(level, "C") ?? 0.0;
                RequireRange(moveBonus, 0.0, 10.0, dto.Id, "DataA movement bonus");
                RequireRange(attackBonus, 0.0, 10.0, dto.Id, "DataB attack speed bonus");
                RequireRange(damageTaken, 0.0, 10.0, dto.Id, "DataC damage taken bonus");
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                return ResolvedAbility.ForBerserk(new BerserkRule(
                    dto.Id, code, moveBonus, attackBonus, damageTaken, duration, heroDuration));
            }
            case "Aweb":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var cooldown = RequirePositive(level.Cooldown, "Cooldown", dto.Id);
                var range = RequirePositive(level.Range, "Range", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForGrounding(new GroundingRule(
                    dto.Id, code, cooldown, range, duration, heroDuration, targets));
            }
            case "Adts":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var radius = RequirePositive(level.Range, "Range", dto.Id);
                return ResolvedAbility.ForDetection(new DetectionRule(dto.Id, code, radius));
            }
            case "Aasl":
            {
                if (preset.VisualOnly != true)
                {
                    throw new InvalidDataException(
                        $"Slow aura '{dto.Id}' has no numeric data in the canonical pack; preset must declare visual_only=true.");
                }

                RequireOnlyPreset(preset, dto.Id, "visual_only");
                return ResolvedAbility.ForVisualOnly(dto.Id);
            }
            case "ANcl" or "Asph" or "Amgl":
                RequireNoPresetOverrides(preset, dto.Id);
                return ResolvedAbility.ForScriptMarker(dto.Id);
            case "Aoar":
                if (preset.VisualOnly == true)
                {
                    RequireOnlyPreset(preset, dto.Id, "visual_only");
                    return ResolvedAbility.ForVisualOnly(dto.Id);
                }

                RequireOnlyPreset(preset, dto.Id);
                if (targets.Count == 1 && targets[0] == "self" &&
                    GameDataLoader.OptionalNumericData(level, "A") is { } hpPerSecond && hpPerSecond > 0 &&
                    double.IsFinite(hpPerSecond))
                {
                    return ResolvedAbility.ForHealingAura(new HealingAuraRule(
                        dto.Id, code, hpPerSecond, level.Area ?? 0.0, targets));
                }

                throw new InvalidDataException(
                    $"Healing aura '{dto.Id}' requires preset visual_only=true or a self-target DataA heal value.");
            case "AIva":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var fraction = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                RequireRange(
                    fraction, 0.0, 1.0, dto.Id, "DataA lifesteal fraction", exclusiveMin: true, exclusiveMax: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForLifesteal(new LifestealRule(dto.Id, code, fraction, targets));
            }
            case "Afae":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var armorReduction = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                RequireRange(armorReduction, 0.0, 1000.0, dto.Id, "DataA armor reduction", exclusiveMin: true);
                var cooldown = RequirePositive(level.Cooldown, "Cooldown", dto.Id);
                var manaCost = level.ManaCost ?? 0.0;
                RequireRange(manaCost, 0.0, double.MaxValue, dto.Id, "ManaCost");
                var range = RequirePositive(level.Range, "Range", dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForFaerieFire(new FaerieFireRule(
                    dto.Id,
                    code,
                    armorReduction,
                    cooldown,
                    manaCost,
                    range,
                    duration,
                    heroDuration,
                    GameDataLoader.Blank(level.BuffId),
                    targets));
            }
            case "Apsh":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var heroDuration = level.HeroDuration ?? duration;
                RequireRange(heroDuration, 0.0, double.MaxValue, dto.Id, "HeroDuration", exclusiveMin: true);
                var cooldown = RequirePositive(level.Cooldown, "Cooldown", dto.Id);
                var manaCost = level.ManaCost ?? 0.0;
                RequireRange(manaCost, 0.0, double.MaxValue, dto.Id, "ManaCost");
                return ResolvedAbility.ForPhaseShift(
                    new PhaseShiftRule(dto.Id, code, duration, heroDuration, cooldown, manaCost));
            }
            case "ANba":
            {
                RequireNoPresetOverrides(preset, dto.Id);
                var bonusDamage = GameDataLoader.RequiredNumericData(level, "A", dto.Id);
                RequireRange(bonusDamage, 0.0, double.MaxValue, dto.Id, "DataA bonus damage", exclusiveMin: true);
                var rawSummonCount = GameDataLoader.RequiredNumericData(level, "B", dto.Id);
                if (rawSummonCount < 1 || rawSummonCount > 100 || rawSummonCount % 1 != 0)
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' has invalid DataB summon count '{rawSummonCount}'.");
                }

                var duration = RequirePositive(level.Duration, "Duration", dto.Id);
                var cooldown = RequirePositive(level.Cooldown, "Cooldown", dto.Id);
                var manaCost = level.ManaCost ?? 0.0;
                RequireRange(manaCost, 0.0, double.MaxValue, dto.Id, "ManaCost");
                var range = RequirePositive(level.Range, "Range", dto.Id);
                var summonUnitId = GameDataLoader.Blank(level.UnitId)
                    ?? throw new InvalidDataException($"Ability '{dto.Id}' has no UnitID summon target.");
                RequireTargetTypes(targets, dto.Id);
                return ResolvedAbility.ForPhoenixMark(new PhoenixMarkRule(
                    dto.Id,
                    code,
                    bonusDamage,
                    (int)rawSummonCount,
                    duration,
                    cooldown,
                    manaCost,
                    range,
                    summonUnitId,
                    targets));
            }
            case "AIde":
            {
                if (preset.VisualOnly != true)
                {
                    throw new InvalidDataException(
                        $"Ability '{dto.Id}' has no numeric data in the canonical pack; preset must declare visual_only=true.");
                }

                RequireOnlyPreset(preset, dto.Id, "visual_only");
                return ResolvedAbility.ForVisualOnly(dto.Id);
            }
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

    private static double RequirePresetRange(
        double? value,
        string field,
        string abilityId,
        double min,
        double max,
        bool exclusiveMin = false,
        bool exclusiveMax = false)
    {
        if (value is null || !double.IsFinite(value.Value))
        {
            throw new InvalidDataException(
                $"Preset ability_rules['{abilityId}'] is missing required '{field}'.");
        }

        RequireRange(value.Value, min, max, abilityId, field, exclusiveMin, exclusiveMax);
        return value.Value;
    }

    private static void RequireOnlyPreset(
        AbilityRuleConfig preset,
        string abilityId,
        params string[] allowedProperties)
    {
        bool Allowed(string name) => allowedProperties.Contains(name, StringComparer.Ordinal);
        if ((!Allowed("move_speed_factor") && preset.MoveSpeedFactor is not null) ||
            (!Allowed("spell_damage_factor") && preset.SpellDamageFactor is not null) ||
            (!Allowed("duration_factor") && preset.DurationFactor is not null) ||
            (!Allowed("target_mode") && preset.TargetMode is not null) ||
            (!Allowed("visual_only") && preset.VisualOnly is not null) ||
            (!Allowed("missile_speed") && preset.MissileSpeed is not null) ||
            (!Allowed("slow_factor") && preset.SlowFactor is not null) ||
            (!Allowed("cap_factor") && preset.CapFactor is not null) ||
            (!Allowed("chance_percent") && preset.ChancePercent is not null))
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
        private SelfDestructRule? _selfDestruct;
        private SlowAttackRule? _slowAttack;
        private readonly List<AntiAirRocketRule> _antiAirRockets = new();
        private StimPackRule? _stimPack;
        private EnemySlowAuraRule? _enemySlowAura;
        private BurningAttackRule? _burningAttack;
        private BerserkRule? _berserk;
        private GroundingRule? _grounding;
        private DetectionRule? _detection;
        private HealingAuraRule? _healingAura;
        private StructureDamageRule? _structureDamage;
        private EnemyDamageAuraRule? _enemyDamageAura;
        private LifestealRule? _lifesteal;
        private FaerieFireRule? _faerieFire;
        private PhaseShiftRule? _phaseShift;
        private PhoenixMarkRule? _phoenixMark;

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
                case ResolvedKind.SelfDestruct:
                    if (_selfDestruct is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Asds rule.");
                    }

                    _selfDestruct = rule.SelfDestruct;
                    break;
                case ResolvedKind.SlowAttack:
                    if (_slowAttack is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Afrb/Afra rule.");
                    }

                    _slowAttack = rule.SlowAttack;
                    break;
                case ResolvedKind.AntiAirRocket:
                    _antiAirRockets.Add(rule.AntiAirRocket!);
                    break;
                case ResolvedKind.StimPack:
                    if (_stimPack is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AIas rule.");
                    }

                    _stimPack = rule.StimPack;
                    break;
                case ResolvedKind.EnemySlowAura:
                    if (_enemySlowAura is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AOae rule.");
                    }

                    _enemySlowAura = rule.EnemySlowAura;
                    break;
                case ResolvedKind.BurningAttack:
                    if (_burningAttack is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Abof rule.");
                    }

                    _burningAttack = rule.BurningAttack;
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
                case ResolvedKind.Berserk:
                    if (_berserk is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Absk rule.");
                    }

                    _berserk = rule.Berserk;
                    break;
                case ResolvedKind.Grounding:
                    if (_grounding is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Aweb rule.");
                    }

                    _grounding = rule.Grounding;
                    break;
                case ResolvedKind.Detection:
                    if (_detection is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Adts rule.");
                    }

                    _detection = rule.Detection;
                    break;
                case ResolvedKind.HealingAura:
                    if (_healingAura is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one healing Aoar rule.");
                    }

                    _healingAura = rule.HealingAura;
                    break;
                case ResolvedKind.StructureDamage:
                    if (_structureDamage is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one ANde rule.");
                    }

                    _structureDamage = rule.StructureDamage;
                    break;
                case ResolvedKind.EnemyDamageAura:
                    if (_enemyDamageAura is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AOac rule.");
                    }

                    _enemyDamageAura = rule.EnemyDamageAura;
                    break;
                case ResolvedKind.Lifesteal:
                    if (_lifesteal is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one AIva rule.");
                    }

                    _lifesteal = rule.Lifesteal;
                    break;
                case ResolvedKind.FaerieFire:
                    if (_faerieFire is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Afae rule.");
                    }

                    _faerieFire = rule.FaerieFire;
                    break;
                case ResolvedKind.PhaseShift:
                    if (_phaseShift is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one Apsh rule.");
                    }

                    _phaseShift = rule.PhaseShift;
                    break;
                case ResolvedKind.PhoenixMark:
                    if (_phoenixMark is not null)
                    {
                        throw new InvalidDataException("A unit cannot have more than one ANba rule.");
                    }

                    _phoenixMark = rule.PhoenixMark;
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
            SelfDestruct = _selfDestruct,
            SlowAttack = _slowAttack,
            AntiAirRockets = Array.AsReadOnly(_antiAirRockets.ToArray()),
            StimPack = _stimPack,
            EnemySlowAura = _enemySlowAura,
            BurningAttack = _burningAttack,
            Berserk = _berserk,
            Grounding = _grounding,
            Detection = _detection,
            HealingAura = _healingAura,
            StructureDamage = _structureDamage,
            EnemyDamageAura = _enemyDamageAura,
            Lifesteal = _lifesteal,
            FaerieFire = _faerieFire,
            PhaseShift = _phaseShift,
            PhoenixMark = _phoenixMark,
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
        SelfDestruct,
        SlowAttack,
        AntiAirRocket,
        StimPack,
        EnemySlowAura,
        BurningAttack,
        Periodic,
        OnAttackSpell,
        ScriptMarker,
        VisualOnly,
        Berserk,
        Grounding,
        Detection,
        HealingAura,
        StructureDamage,
        EnemyDamageAura,
        Lifesteal,
        FaerieFire,
        PhaseShift,
        PhoenixMark,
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
        SelfDestructRule? SelfDestruct = null,
        SlowAttackRule? SlowAttack = null,
        AntiAirRocketRule? AntiAirRocket = null,
        StimPackRule? StimPack = null,
        EnemySlowAuraRule? EnemySlowAura = null,
        BurningAttackRule? BurningAttack = null,
        PeriodicAbilityRule? Periodic = null,
        OnAttackSpellRule? OnAttackSpell = null,
        BerserkRule? Berserk = null,
        GroundingRule? Grounding = null,
        DetectionRule? Detection = null,
        HealingAuraRule? HealingAura = null,
        StructureDamageRule? StructureDamage = null,
        EnemyDamageAuraRule? EnemyDamageAura = null,
        LifestealRule? Lifesteal = null,
        FaerieFireRule? FaerieFire = null,
        PhaseShiftRule? PhaseShift = null,
        PhoenixMarkRule? PhoenixMark = null)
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

        public static ResolvedAbility ForSelfDestruct(SelfDestructRule rule) =>
            new(rule.AbilityId, ResolvedKind.SelfDestruct, SelfDestruct: rule);

        public static ResolvedAbility ForSlowAttack(SlowAttackRule rule) =>
            new(rule.AbilityId, ResolvedKind.SlowAttack, SlowAttack: rule);

        public static ResolvedAbility ForAntiAirRocket(AntiAirRocketRule rule) =>
            new(rule.AbilityId, ResolvedKind.AntiAirRocket, AntiAirRocket: rule);

        public static ResolvedAbility ForStimPack(StimPackRule rule) =>
            new(rule.AbilityId, ResolvedKind.StimPack, StimPack: rule);

        public static ResolvedAbility ForEnemySlowAura(EnemySlowAuraRule rule) =>
            new(rule.AbilityId, ResolvedKind.EnemySlowAura, EnemySlowAura: rule);

        public static ResolvedAbility ForBurningAttack(BurningAttackRule rule) =>
            new(rule.AbilityId, ResolvedKind.BurningAttack, BurningAttack: rule);

        public static ResolvedAbility ForPeriodic(PeriodicAbilityRule rule) =>
            new(rule.AbilityId, ResolvedKind.Periodic, Periodic: rule);

        public static ResolvedAbility ForOnAttackSpell(OnAttackSpellRule rule) =>
            new(rule.AbilityId, ResolvedKind.OnAttackSpell, OnAttackSpell: rule);

        public static ResolvedAbility ForScriptMarker(string abilityId) =>
            new(abilityId, ResolvedKind.ScriptMarker);

        public static ResolvedAbility ForVisualOnly(string abilityId) =>
            new(abilityId, ResolvedKind.VisualOnly);

        public static ResolvedAbility ForBerserk(BerserkRule rule) =>
            new(rule.AbilityId, ResolvedKind.Berserk, Berserk: rule);

        public static ResolvedAbility ForGrounding(GroundingRule rule) =>
            new(rule.AbilityId, ResolvedKind.Grounding, Grounding: rule);

        public static ResolvedAbility ForDetection(DetectionRule rule) =>
            new(rule.AbilityId, ResolvedKind.Detection, Detection: rule);

        public static ResolvedAbility ForHealingAura(HealingAuraRule rule) =>
            new(rule.AbilityId, ResolvedKind.HealingAura, HealingAura: rule);

        public static ResolvedAbility ForStructureDamage(StructureDamageRule rule) =>
            new(rule.AbilityId, ResolvedKind.StructureDamage, StructureDamage: rule);

        public static ResolvedAbility ForEnemyDamageAura(EnemyDamageAuraRule rule) =>
            new(rule.AbilityId, ResolvedKind.EnemyDamageAura, EnemyDamageAura: rule);

        public static ResolvedAbility ForLifesteal(LifestealRule rule) =>
            new(rule.AbilityId, ResolvedKind.Lifesteal, Lifesteal: rule);

        public static ResolvedAbility ForFaerieFire(FaerieFireRule rule) =>
            new(rule.AbilityId, ResolvedKind.FaerieFire, FaerieFire: rule);

        public static ResolvedAbility ForPhaseShift(PhaseShiftRule rule) =>
            new(rule.AbilityId, ResolvedKind.PhaseShift, PhaseShift: rule);

        public static ResolvedAbility ForPhoenixMark(PhoenixMarkRule rule) =>
            new(rule.AbilityId, ResolvedKind.PhoenixMark, PhoenixMark: rule);
    }
}
