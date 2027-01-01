using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Data;

public sealed record AttackProfile(
    AttackType Type,
    int Dice,
    int Sides,
    int Plus,
    double CooldownSeconds,
    double Range,
    IReadOnlyList<string> Targets,
    string WeaponKind,
    double MinRange,
    IReadOnlyList<string> SplashTargets,
    double FullDamageArea,
    double HalfDamageArea,
    double QuarterDamageArea,
    double HalfDamageFactor,
    double QuarterDamageFactor,
    int TargetCount,
    double DamageLoss,
    double SpillDistance,
    double SpillRadius);

/// <summary>
/// A supported on-attack passive loaded from canonical abilities.json. Only the
/// handlers implemented by BattleSimulation are materialized here; raw data
/// fields are mapped to named parameters at load time.
/// </summary>
public sealed record UnitPassiveDefinition(
    string AbilityId,
    string Code,
    IReadOnlyList<string> Targets,
    double ChancePercent,
    double Multiplier,
    double BonusDamage,
    double DurationSeconds)
{
    public bool AppliesTo(string targetType) =>
        Targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);
}

public sealed record UnitDefinition(
    string Id,
    string Name,
    string Race,
    int MaxHp,
    int Armor,
    ArmorType ArmorType,
    IReadOnlyList<AttackProfile> Attacks,
    double MoveSpeed,
    double SpawnIntervalSeconds,
    int BountyGold,
    double HpRegen,
    bool IsFlying,
    string TargetType,
    string MoveType,
    IReadOnlyList<string> AbilityIds,
    IReadOnlyList<UnitPassiveDefinition> Passives,
    UnitAbilityRules Abilities)
{
    public AttackProfile PrimaryAttack => Attacks[0];
    public bool IsSapper { get; init; }
    public bool IsMechanical { get; init; }
    public bool IsHero { get; init; }
    public bool IsUndead { get; init; }
    /// <summary>
    /// True when the unit is produced by a legendary (p-flagged) building. The
    /// legendary table P is keyed by building and unit ids; the
    /// production loader derives the unit side from the building flag.
    /// </summary>
    public bool IsLegendary { get; init; }
    public int ManaMax { get; init; }
    public int ManaStart { get; init; }
    public double ManaRegenPerSecond { get; init; }
    public int Level { get; init; } = 1;
    public ProductionUnitAbilities ProductionAbilities { get; init; } = ProductionUnitAbilities.None;
}

public sealed record BuildingDefinition(
    string Id,
    string Name,
    string Race,
    string Kind,
    int GoldCost,
    int LumberCost,
    double BuildTimeSeconds,
    string? PreviousBuildingId,
    string? SpawnUnitId,
    int Armor,
    ArmorType ArmorType)
{
    public int MaxHp { get; init; }
    public string Hotkey { get; init; } = string.Empty;
    public int RequiredTechLevel { get; init; }
    public bool IsLegendary { get; init; }
    public string Description { get; init; } = string.Empty;
}

public sealed record CastleDefinition(
    string Id,
    string Name,
    int MaxHp,
    int Armor,
    ArmorType ArmorType,
    double HpRegenPerSecond,
    double InvulnerableSeconds);

/// <summary>
/// Deterministic economy policy for the slice AI. The opening pool is the set
/// of production buildings the planner may choose from (the choice is scored
/// against the opponent's current army); the upgrade lists describe the later
/// economic stages and also act as candidate pools for scoring.
/// </summary>
public sealed record AiEconomyConfig(
    IReadOnlyList<string> OpeningBuildPool,
    IReadOnlyList<string> GrowthUpgradeIds,
    IReadOnlyList<string> LateUpgradeIds);

/// <summary>
/// Optional production-AI 15-slot plan. Presets without one keep the legacy
/// human plan table; presets with one supply their own root sequence and
/// fallback root so the production AI is not hard-coded to human building ids.
/// </summary>
public sealed record AiPlanConfig(string FallbackRootId, IReadOnlyList<string> RootPlan);

/// <summary>
/// The slice's lane-ownership rule. Ground units inside the single central
/// claim band can claim the lane; dominating it multiplies the final income
/// payout. The center and width are layout values for this arena, while the
/// 0.05 dominance bonus is the configured lane-dominance income bonus.
/// </summary>
public sealed record LaneEconomyConfig(
    double ClaimCenterX,
    double ClaimHalfWidth,
    double DominanceIncomeBonus);

/// <summary>
/// A rectangular construction area in logical arena coordinates. A building
/// may be placed anywhere its full footprint fits inside the zone; all spawns
/// still use the single central lane.
/// </summary>
public sealed record PlacementZoneConfig(
    double X,
    double Y,
    double Width,
    double Height);

public sealed record BuildingPlacementConfig(
    double Width,
    double Height,
    PlacementZoneConfig PlayerTop,
    PlacementZoneConfig PlayerBottom,
    PlacementZoneConfig EnemyTop,
    PlacementZoneConfig EnemyBottom);

/// <summary>
/// Optional per-attack override stored in a hand-written race preset. Every
/// null field keeps the canonical units.json value; `attacks[index]` maps to
/// the same index of UnitDefinition.Attacks (enabled weapon slots in order).
/// </summary>
public sealed record UnitAttackOverride
{
    public AttackType? Type { get; init; }
    public int? DamageDice { get; init; }
    public int? DamageSides { get; init; }
    public int? DamagePlus { get; init; }
    public double? CooldownSeconds { get; init; }
    public double? Range { get; init; }
    public double? MinRange { get; init; }
    public double? FullDamageArea { get; init; }
    public double? HalfDamageArea { get; init; }
    public double? QuarterDamageArea { get; init; }
    public double? HalfDamageFactor { get; init; }
    public double? QuarterDamageFactor { get; init; }
    public int? TargetCount { get; init; }
    public double? DamageLoss { get; init; }
    public double? SpillDistance { get; init; }
    public double? SpillRadius { get; init; }
}

/// <summary>
/// Optional unit stat override stored in a hand-written race preset. Applied on
/// top of the generated canonical units.json when the production data loads, so
/// balance experiments never edit generated data.
/// </summary>
public sealed record UnitOverride
{
    public int? MaxHp { get; init; }
    public int? Armor { get; init; }
    public string? ArmorType { get; init; }
    public double? MoveSpeed { get; init; }
    public double? SpawnIntervalSeconds { get; init; }
    public int? BountyGold { get; init; }
    public double? HpRegen { get; init; }
    public int? ManaMax { get; init; }
    public int? ManaStart { get; init; }
    public double? ManaRegenPerSecond { get; init; }
    public IReadOnlyList<UnitAttackOverride?>? Attacks { get; init; }
}

/// <summary>Optional building stat override stored in a hand-written race preset.</summary>
public sealed record BuildingOverride
{
    public int? GoldCost { get; init; }
    public int? LumberCost { get; init; }
    public double? BuildTimeSeconds { get; init; }
    public int? MaxHp { get; init; }
    public int? Armor { get; init; }
    public string? ArmorType { get; init; }
}

public sealed record SliceConfig(
    string Schema,
    string Title,
    string PlayerRace,
    IReadOnlyList<string> Buildings,
    AiEconomyConfig AiEconomy,
    LaneEconomyConfig LaneEconomy,
    BuildingPlacementConfig BuildingPlacement,
    int BuildingSlots,
    int StartingGold,
    int StartingLumber,
    double IncomeIntervalSeconds,
    double BaseIncomeRate,
    IReadOnlyDictionary<string, double> IncomeFactorByKind,
    IReadOnlyDictionary<string, double> LumberRefundFactorByKind,
    IReadOnlySet<string> LumberRefundExemptBuildingIds,
    bool SpawnImmediatelyOnCompletion,
    CastleDefinition Castle,
    double FirstAiActionDelaySeconds,
    double AiDecisionIntervalSeconds,
    IReadOnlyList<string> Notes,
    IReadOnlyDictionary<string, AbilityRuleConfig> AbilityRules)
{
    public ProductionRules? ProductionRules { get; init; }
    public AiPlanConfig? AiPlan { get; init; }
    public IReadOnlyDictionary<string, UnitOverride> UnitOverrides { get; init; } =
        new Dictionary<string, UnitOverride>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, BuildingOverride> BuildingOverrides { get; init; } =
        new Dictionary<string, BuildingOverride>(StringComparer.Ordinal);

    /// <summary>
    /// Optional tech-mode-only building stat overrides, applied on top of
    /// BuildingOverrides only when a match enables the technology restriction.
    /// Keeps tech-limited pacing changes out of the default (tech-off) mode.
    /// </summary>
    public IReadOnlyDictionary<string, BuildingOverride> TechModeBuildingOverrides { get; init; } =
        new Dictionary<string, BuildingOverride>(StringComparer.Ordinal);

    /// <summary>
    /// Optional tech-mode-only production cadence overrides, merged on top of
    /// ProductionRules.SpawnIntervalSecondsByBuildingId while tech mode is on.
    /// </summary>
    public IReadOnlyDictionary<string, double> TechModeSpawnIntervalSecondsByBuildingId { get; init; } =
        new Dictionary<string, double>(StringComparer.Ordinal);

    public bool IsProduction => ProductionRules is not null;
}

public sealed class DamageMatrix
{
    public const int AttackTypeCount = 7;
    public const int ArmorTypeCount = 8;

    private readonly double[,] _multipliers;

    internal DamageMatrix(double[,] multipliers)
    {
        if (multipliers.GetLength(0) != AttackTypeCount ||
            multipliers.GetLength(1) != ArmorTypeCount)
        {
            throw new ArgumentException("Damage matrix must be 7 attack types by 8 armor types.");
        }

        _multipliers = multipliers;
    }

    public double GetMultiplier(AttackType attack, ArmorType armor)
    {
        var attackIndex = (int)attack;
        var armorIndex = (int)armor;
        if ((uint)attackIndex >= AttackTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(attack), attack, "Unknown attack type.");
        }

        if ((uint)armorIndex >= ArmorTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(armor), armor, "Unknown armor type.");
        }

        return _multipliers[attackIndex, armorIndex];
    }
}

public sealed class GameData
{
    private readonly Dictionary<string, BuildingDefinition> _buildings;
    private readonly Dictionary<string, UnitDefinition> _units;
    private readonly Dictionary<string, SliceConfig> _raceSlices;

    internal GameData(
        Dictionary<string, BuildingDefinition> buildings,
        Dictionary<string, UnitDefinition> units,
        DamageMatrix damage,
        SliceConfig slice,
        IReadOnlyDictionary<string, SliceConfig>? raceSlices = null)
    {
        _buildings = buildings;
        _units = units;
        Damage = damage;
        Slice = slice;
        _raceSlices = new Dictionary<string, SliceConfig>(StringComparer.Ordinal);
        if (raceSlices is not null)
        {
            foreach (var pair in raceSlices)
            {
                _raceSlices[pair.Key] = pair.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(slice.PlayerRace))
        {
            _raceSlices[slice.PlayerRace] = slice;
        }

        Buildings = new ReadOnlyDictionary<string, BuildingDefinition>(buildings);
        Units = new ReadOnlyDictionary<string, UnitDefinition>(units);
        RaceSlices = new ReadOnlyDictionary<string, SliceConfig>(_raceSlices);
    }

    public IReadOnlyDictionary<string, BuildingDefinition> Buildings { get; }
    public IReadOnlyDictionary<string, UnitDefinition> Units { get; }
    public DamageMatrix Damage { get; }
    public SliceConfig Slice { get; }
    public IReadOnlyDictionary<string, SliceConfig> RaceSlices { get; }

    public SliceConfig GetRaceSlice(string race)
    {
        if (string.IsNullOrWhiteSpace(race))
        {
            throw new ArgumentException("Race name is required.", nameof(race));
        }

        return _raceSlices.TryGetValue(race, out var value)
            ? value
            : throw new KeyNotFoundException($"Unknown race slice '{race}'.");
    }

    public bool TryGetRaceSlice(string race, out SliceConfig slice)
    {
        if (!string.IsNullOrWhiteSpace(race) && _raceSlices.TryGetValue(race, out var found))
        {
            slice = found;
            return true;
        }

        slice = null!;
        return false;
    }

    public BuildingDefinition GetBuilding(string id) =>
        _buildings.TryGetValue(id, out var value)
            ? value
            : throw new KeyNotFoundException($"Unknown building id '{id}'.");

    public UnitDefinition GetUnit(string id) =>
        _units.TryGetValue(id, out var value)
            ? value
            : throw new KeyNotFoundException($"Unknown unit id '{id}'.");

    public double GetDamageMultiplier(AttackType attack, ArmorType armor) =>
        Damage.GetMultiplier(attack, armor);

    /// <summary>
    /// Returns a view of the same content with a different slice preset.
    /// Useful for tests and future slices; the canonical records are shared read-only.
    /// </summary>
    public GameData WithSlice(SliceConfig slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        GameDataLoader.ValidateSlice(slice, _buildings, _units);
        var rulesBaseline = !string.IsNullOrWhiteSpace(slice.PlayerRace) &&
                            _raceSlices.TryGetValue(slice.PlayerRace, out var existingSlice)
            ? existingSlice
            : Slice;
        if (!HaveSameAbilityRules(slice.AbilityRules, rulesBaseline.AbilityRules))
        {
            throw new InvalidDataException(
                "WithSlice cannot change AbilityRules because unit ability rules are resolved at load time. " +
                "Load an updated preset through GameDataLoader.LoadFromDirectory instead.");
        }

        var raceSlices = new Dictionary<string, SliceConfig>(_raceSlices, StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(slice.PlayerRace))
        {
            raceSlices[slice.PlayerRace] = slice;
        }

        return new GameData(
            new Dictionary<string, BuildingDefinition>(_buildings),
            new Dictionary<string, UnitDefinition>(_units),
            Damage,
            slice,
            raceSlices);
    }

    /// <summary>
    /// Returns a view with each race's tech_mode_overrides applied to its
    /// building definitions and spawn-interval map. Used only by matches with
    /// the technology restriction enabled; tech-off matches keep this data.
    /// </summary>
    public GameData WithTechMode()
    {
        var hasOverrides = _raceSlices.Values.Any(slice =>
            slice.TechModeBuildingOverrides.Count > 0 ||
            slice.TechModeSpawnIntervalSecondsByBuildingId.Count > 0);
        if (!hasOverrides)
        {
            return this;
        }

        var buildings = new Dictionary<string, BuildingDefinition>(_buildings, StringComparer.Ordinal);
        var raceSlices = new Dictionary<string, SliceConfig>(StringComparer.Ordinal);
        foreach (var pair in _raceSlices)
        {
            var slice = pair.Value;
            var allowed = new HashSet<string>(slice.Buildings, StringComparer.Ordinal);
            foreach (var (buildingId, over) in slice.TechModeBuildingOverrides)
            {
                if (!allowed.Contains(buildingId))
                {
                    throw new InvalidDataException(
                        $"Tech mode building override '{buildingId}' is outside the '{slice.PlayerRace}' slice.");
                }

                var definition = buildings[buildingId];
                if (over.GoldCost is { } gold) definition = definition with { GoldCost = gold };
                if (over.LumberCost is { } lumber) definition = definition with { LumberCost = lumber };
                if (over.BuildTimeSeconds is { } buildTime) definition = definition with { BuildTimeSeconds = buildTime };
                if (over.MaxHp is { } maxHp) definition = definition with { MaxHp = maxHp };
                if (over.Armor is { } armor) definition = definition with { Armor = armor };
                if (over.ArmorType is not null)
                {
                    if (!Enum.TryParse<ArmorType>(over.ArmorType, ignoreCase: true, out var armorType) ||
                        !Enum.IsDefined(armorType))
                    {
                        throw new InvalidDataException(
                            $"Unknown armor type '{over.ArmorType}' in tech mode override for '{buildingId}'.");
                    }

                    definition = definition with { ArmorType = armorType };
                }

                if (definition.MaxHp <= 0 || definition.GoldCost < 0 || definition.LumberCost < 0 ||
                    definition.BuildTimeSeconds < 0 || definition.Armor < 0)
                {
                    throw new InvalidDataException(
                        $"Tech mode building override '{buildingId}' leaves invalid building stats.");
                }

                buildings[buildingId] = definition;
            }

            var next = slice;
            if (slice.TechModeSpawnIntervalSecondsByBuildingId.Count > 0 && slice.ProductionRules is { } rules)
            {
                var intervals = new Dictionary<string, double>(
                    rules.SpawnIntervalSecondsByBuildingId,
                    StringComparer.Ordinal);
                foreach (var (buildingId, seconds) in slice.TechModeSpawnIntervalSecondsByBuildingId)
                {
                    if (!allowed.Contains(buildingId))
                    {
                        throw new InvalidDataException(
                            $"Tech mode spawn interval '{buildingId}' is outside the '{slice.PlayerRace}' slice.");
                    }

                    intervals[buildingId] = seconds;
                }

                next = slice with
                {
                    ProductionRules = rules with
                    {
                        SpawnIntervalSecondsByBuildingId = new ReadOnlyDictionary<string, double>(intervals),
                    },
                };
            }

            raceSlices[pair.Key] = next;
        }

        var defaultSlice = !string.IsNullOrWhiteSpace(Slice.PlayerRace) &&
                           raceSlices.TryGetValue(Slice.PlayerRace, out var updatedDefault)
            ? updatedDefault
            : Slice;
        return new GameData(
            buildings,
            new Dictionary<string, UnitDefinition>(_units),
            Damage,
            defaultSlice,
            raceSlices);
    }

    private static bool HaveSameAbilityRules(
        IReadOnlyDictionary<string, AbilityRuleConfig> left,
        IReadOnlyDictionary<string, AbilityRuleConfig> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach (var (id, rule) in left)
        {
            if (!right.TryGetValue(id, out var other) || !Equals(rule, other))
            {
                return false;
            }
        }

        return true;
    }
}

public static partial class GameDataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Load canonical data plus the hand-authored M1 slice preset from the data directory.
    /// The caller chooses the path; this keeps the core independent from Godot.
    /// </summary>
    public static GameData LoadFromDirectory(string dataDirectory)
    {
        return LoadFromDirectory(dataDirectory, Path.Combine("m1", "human_mirror.json"));
    }

    /// <summary>
    /// Loads the formal production profiles: the complete human roster plus
    /// the Night Elf production slice when its preset is present. The legacy
    /// nine-item preset remains available through LoadFromDirectory for
    /// historical regression tests only. GameData.Slice remains the human
    /// preset for historical callers; matches choose a race slice through
    /// GameData.GetRaceSlice.
    /// </summary>
    public static GameData LoadProductionFromDirectory(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("Data directory is required.", nameof(dataDirectory));
        }

        var presetFiles = new List<string> { "human_production.json" };
        if (File.Exists(Path.Combine(dataDirectory, "nightelf_production.json")))
        {
            presetFiles.Add("nightelf_production.json");
        }

        if (File.Exists(Path.Combine(dataDirectory, "mech_production.json")))
        {
            presetFiles.Add("mech_production.json");
        }

        if (File.Exists(Path.Combine(dataDirectory, "orc_production.json")))
        {
            presetFiles.Add("orc_production.json");
        }

        if (File.Exists(Path.Combine(dataDirectory, "north_production.json")))
        {
            presetFiles.Add("north_production.json");
        }

        if (File.Exists(Path.Combine(dataDirectory, "elf_production.json")))
        {
            presetFiles.Add("elf_production.json");
        }

        if (File.Exists(Path.Combine(dataDirectory, "naga_production.json")))
        {
            presetFiles.Add("naga_production.json");
        }

        foreach (var extraPreset in new[] { "chaos_production.json", "undead_production.json", "fallen_production.json" })
        {
            if (File.Exists(Path.Combine(dataDirectory, extraPreset)))
            {
                presetFiles.Add(extraPreset);
            }
        }

        var buildings = LoadBuildings(Path.Combine(dataDirectory, "buildings.json"));
        var slices = presetFiles
            .Select(file => LoadSlice(Path.Combine(dataDirectory, file)))
            .ToList();
        if (slices.Any(slice => !slice.IsProduction))
        {
            throw new InvalidDataException("Production presets must use a production schema.");
        }

        EnsureProductionStructureDefinitions(buildings);
        for (var index = 0; index < slices.Count; index++)
        {
            slices[index] = ApplyProductionStructureTables(slices[index]);
        }

        ValidateCompatibleSlices(slices);
        var mergedAbilityRules = MergeAbilityRules(slices);
        var unitAbilities = AbilityRulesLoader.Load(
            Path.Combine(dataDirectory, "abilities.json"),
            mergedAbilityRules);
        var units = LoadUnits(Path.Combine(dataDirectory, "units.json"), unitAbilities, production: true);
        EnsureProductionUnitDefinitions(units);
        EnsureThreeRaceUnitDefinitions(units);
        MarkLegendaryUnits(buildings, units);

        var assignedUnits = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slice in slices)
        {
            var allowedUnits = slice.Buildings
                .Select(id => buildings[id].SpawnUnitId)
                .OfType<string>()
                .ToHashSet(StringComparer.Ordinal);
            foreach (var unitId in allowedUnits)
            {
                if (!assignedUnits.Add(unitId))
                {
                    throw new InvalidDataException(
                        $"Unit '{unitId}' appears in more than one production race slice.");
                }
            }

            ApplySliceOverrides(slice, buildings, units, allowedUnits);
            var productionAbilities = ProductionAbilityLoader.Load(
                Path.Combine(dataDirectory, "abilities.json"),
                slice.ProductionRules!,
                allowedUnits);
            foreach (var pair in productionAbilities)
            {
                units[pair.Key] = units[pair.Key] with { ProductionAbilities = pair.Value };
            }

            ApplyNagaUnitPoisonBindings(slice, Path.Combine(dataDirectory, "abilities.json"), units);
            ApplyThreeRaceUnitBindings(slice, Path.Combine(dataDirectory, "abilities.json"), units);
        }

        var damage = LoadDamage(Path.Combine(dataDirectory, "damage_matrix.json"));
        foreach (var slice in slices)
        {
            ValidateSlice(slice, buildings, units);
        }

        var raceSlices = slices.ToDictionary(
            slice => slice.PlayerRace,
            slice => slice,
            StringComparer.Ordinal);
        return new GameData(buildings, units, damage, slices[0], raceSlices);
    }

    private static void EnsureProductionStructureDefinitions(
        Dictionary<string, BuildingDefinition> buildings)
    {
        if (!buildings.ContainsKey("h012"))
        {
            // h012 is a production-only treasury building absent from the
            // canonical AC building projection. Keep the canonical file
            // untouched and register its definition here with audited values.
            buildings.Add("h012", new BuildingDefinition(
                Id: "h012",
                Name: "财宝箱",
                Race: "Human",
                Kind: "treasure",
                GoldCost: 350,
                LumberCost: 500,
                BuildTimeSeconds: 1.0,
                PreviousBuildingId: null,
                SpawnUnitId: null,
                Armor: 5,
                ArmorType: ArmorType.Fort)
            {
                MaxHp = 650,
                Hotkey = "V",
                RequiredTechLevel = 3,
                Description = "财宝箱：350金500木、1秒建成、650生命、每秒回血0.5、护甲5/fort、赏金100（99+1d1）、需要 tec3。没有技能或武器；完工后按RM计数提高团队收入倍率。",
            });
        }

        if (!buildings.ContainsKey("h06K"))
        {
            // h06K is the nuclear launcher structure used by the nuclear
            // mode flow. Like h012 it is absent from the canonical AC building
            // projection, so register the production-only definition here
            // without touching data/*.json.
            // The nuclear-mode gate, item stock and launch logic live in the
            // simulation; this structure is not added to slice.Buildings.
            buildings.Add("h06K", new BuildingDefinition(
                Id: "h06K",
                Name: "核子发射器",
                Race: "Human",
                Kind: "nuclear",
                GoldCost: 1200,
                LumberCost: 0,
                BuildTimeSeconds: 20.0,
                PreviousBuildingId: null,
                SpawnUnitId: null,
                Armor: 5,
                ArmorType: ArmorType.Fort)
            {
                MaxHp = 1000,
                Hotkey = string.Empty,
                RequiredTechLevel = 0,
                Description = "核弹发射器：物品价1200金、库存上限10、每120秒恢复1（仅核战模式）。20秒建成；1000生命、护甲5/fort、每秒回血4、赏金250（249+1d1）、无普攻；完工后每5秒发射一枚核弹。",
            });
        }
    }

    private static void ApplyNagaUnitPoisonBindings(
        SliceConfig slice,
        string abilitiesPath,
        Dictionary<string, UnitDefinition> units)
    {
        if (slice.ProductionRules?.NagaRules is not { } nagaRules)
        {
            return;
        }

        foreach (var (unitId, levelNumber) in nagaRules.PoisonLevelByUnitId)
        {
            if (!units.TryGetValue(unitId, out var unit))
            {
                throw new InvalidDataException($"Naga poison unit '{unitId}' is not registered.");
            }

            var poison = AbilityRulesLoader.LoadPoisonAttackRule(
                abilitiesPath, nagaRules.PoisonAbilityId, levelNumber);
            units[unitId] = unit with
            {
                Abilities = unit.Abilities with { PoisonAttack = poison },
            };
        }
    }

    private static void EnsureProductionUnitDefinitions(Dictionary<string, UnitDefinition> units)
    {
        if (!units.ContainsKey("n028"))
        {
            // n028 (鳳凰) is only summoned by the elf phoenix mark (ANba A0EA) and has
            // no producing building, so the canonical units projection (which requires
            // a spawner) does not contain it. Register the hand-authored
            // production-only definition here with audited raw values, the same way
            // h012/h06K are registered for structures.
            // Raw StatTable: HP 850, def 6 / defType none, spd 320, regenHP 5,
            // bounty 3 + 1d1, type sapper,ward. UnitTable: movetp fly, targType air.
            // WeaponTable: chaos 1d1+64, cool 1.25, range 400, msplash with full 25 /
            // half 66 (x0.5) / quarter 125 (x0.25) areas. UnitUI name is the default
            // "sludgeminion"; the elf card calls the summon 鳳凰.
            // UnitAbilities lists A0AI, ACrk, Apxf; none is modelled here.
            units.Add("n028", new UnitDefinition(
                Id: "n028",
                Name: "鳳凰",
                Race: "精靈",
                MaxHp: 850,
                Armor: 6,
                ArmorType: ArmorType.None,
                Attacks: new[]
                {
                    new AttackProfile(
                        Type: AttackType.Chaos,
                        Dice: 1,
                        Sides: 1,
                        Plus: 64,
                        CooldownSeconds: 1.25,
                        Range: 400,
                        Targets: new[] { "ground", "structure", "debris", "air", "item", "ward" },
                        WeaponKind: "msplash",
                        MinRange: 0,
                        SplashTargets: new[] { "ground", "structure", "debris", "air", "enemy" },
                        FullDamageArea: 25,
                        HalfDamageArea: 66,
                        QuarterDamageArea: 125,
                        HalfDamageFactor: 0.5,
                        QuarterDamageFactor: 0.25,
                        TargetCount: 1,
                        DamageLoss: 0,
                        SpillDistance: 0,
                        SpillRadius: 0),
                },
                MoveSpeed: 320,
                SpawnIntervalSeconds: 1.0,
                BountyGold: 4,
                HpRegen: 5,
                IsFlying: true,
                TargetType: "air",
                MoveType: "fly",
                AbilityIds: new[] { "A0AI", "ACrk", "Apxf" },
                Passives: Array.Empty<UnitPassiveDefinition>(),
                Abilities: UnitAbilityRules.Empty)
            {
                IsSapper = true,
            });
        }

        // Naga summon and hydra split children are absent from units.json (no
        // producing building). Values audited from raw StatTable/UnitTable/
        // WeaponTable/UnitAbilities Table and recorded in data catalog.
        if (!units.ContainsKey("n00W"))
        {
            // n00W 召喚龍蝦 (queen AOsf summon, 45 s timed life set on spawn):
            // HP 360, def 6 large, regenHP 0.5, spd 300, collision 16, foot;
            // pierce normal melee 1d16+34 cool 1.35 range 90; bounty 1d1+2 (=3).
            // UnitAbilities: A07G (ANcl marker), A02R (AOcr 10% x3), A02Q (Assk:
            // 50% chance flat -35, min 5). A02Q/A02R are absent from abilities.json.
            var lobsterCritTargets = new[] { "air", "ground", "enemy", "neutral" };
            var lobsterPassives = new[]
            {
                new UnitPassiveDefinition("A02R", "AOcr", lobsterCritTargets, 10, 3, 0, 0),
            };
            var lobsterAbilities = UnitAbilityRules.Empty with
            {
                FlatDamage = new FlatDamageRule("A02Q", "Assk", 35, 5, lobsterCritTargets)
                {
                    ChancePercent = 50,
                },
            };
            units.Add("n00W", new UnitDefinition(
                Id: "n00W",
                Name: "召喚龍蝦",
                Race: "納迦",
                MaxHp: 360,
                Armor: 6,
                ArmorType: ArmorType.Large,
                Attacks: new[]
                {
                    new AttackProfile(
                        Type: AttackType.Pierce,
                        Dice: 1,
                        Sides: 16,
                        Plus: 34,
                        CooldownSeconds: 1.35,
                        Range: 90,
                        Targets: new[] { "debris", "ground", "item", "structure", "ward" },
                        WeaponKind: "normal",
                        MinRange: 0,
                        SplashTargets: Array.Empty<string>(),
                        FullDamageArea: 0,
                        HalfDamageArea: 0,
                        QuarterDamageArea: 0,
                        HalfDamageFactor: 0,
                        QuarterDamageFactor: 0,
                        TargetCount: 1,
                        DamageLoss: 0,
                        SpillDistance: 0,
                        SpillRadius: 0),
                },
                MoveSpeed: 300,
                SpawnIntervalSeconds: 1.35,
                BountyGold: 3,
                HpRegen: 0.5,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: new[] { "A07G", "A02R", "A02Q" },
                Passives: lobsterPassives,
                Abilities: lobsterAbilities)
            {
                // Naga summoned lobster is not a human sapper (h010 horn / human
                // death-revive tag) and has no mana-costing ability.
                IsSapper = false,
            });
        }

        if (!units.ContainsKey("n01Q"))
        {
            // n01Q 九頭蛇 (first-generation hydra split from A06J):
            // HP 750, def 6 medium, regenHP 10, spd 350, collision 24, amph;
            // chaos msplash 1d51+74 cool 1.5 range 500, areas 10 / 75(x0.4) / 150(x0.2);
            // bounty 1d1+4 (=5). Poison is bound at L2 via naga_rules.
            units.Add("n01Q", CreateNagaHydraSplitDefinition(
                "n01Q", "九頭蛇", 750, 6, 10.0, 5, 51, 74,
                new[] { "A07H", "A07G", "A00C", "A06K" }));
        }

        if (!units.ContainsKey("n01R"))
        {
            // n01R 小九頭蛇 (second-generation split from A06K on n01Q):
            // HP 350, def 3 medium, regenHP 5, spd 350, collision 16, amph;
            // chaos msplash 1d21+39 cool 1.5 range 500, same splash areas;
            // bounty 1d1+1 (=2). Poison is bound at L1 via naga_rules.
            units.Add("n01R", CreateNagaHydraSplitDefinition(
                "n01R", "小九頭蛇", 350, 3, 5.0, 2, 21, 39,
                new[] { "A00C" }));
        }
    }

    private static UnitDefinition CreateNagaHydraSplitDefinition(
        string id,
        string name,
        int hp,
        int armor,
        double regen,
        int bountyGold,
        int sides,
        int plus,
        IReadOnlyList<string> abilityIds) =>
        new(
            Id: id,
            Name: name,
            Race: "納迦",
            MaxHp: hp,
            Armor: armor,
            ArmorType: ArmorType.Medium,
            Attacks: new[]
            {
                new AttackProfile(
                    Type: AttackType.Chaos,
                    Dice: 1,
                    Sides: sides,
                    Plus: plus,
                    CooldownSeconds: 1.5,
                    Range: 500,
                    Targets: new[] { "ground", "air", "structure", "debris", "item", "ward" },
                    WeaponKind: "msplash",
                    MinRange: 0,
                    SplashTargets: new[] { "ground", "structure", "debris", "air", "enemy" },
                    FullDamageArea: 10,
                    HalfDamageArea: 75,
                    QuarterDamageArea: 150,
                    HalfDamageFactor: 0.4,
                    QuarterDamageFactor: 0.2,
                    TargetCount: 1,
                    DamageLoss: 0,
                    SpillDistance: 0,
                    SpillRadius: 0),
            },
            MoveSpeed: 350,
            SpawnIntervalSeconds: 1.5,
            BountyGold: bountyGold,
            HpRegen: regen,
            IsFlying: false,
            TargetType: "ground",
            MoveType: "amph",
            AbilityIds: abilityIds,
            Passives: Array.Empty<UnitPassiveDefinition>(),
            Abilities: UnitAbilityRules.Empty)
        {
            IsSapper = true,
        };

    private static void MarkLegendaryUnits(
        IReadOnlyDictionary<string, BuildingDefinition> buildings,
        Dictionary<string, UnitDefinition> units)
    {
        foreach (var building in buildings.Values)
        {
            if (!building.IsLegendary || building.SpawnUnitId is null ||
                !units.TryGetValue(building.SpawnUnitId, out var unit) || unit.IsLegendary)
            {
                continue;
            }

            units[unit.Id] = unit with { IsLegendary = true };
        }
    }

    private static SliceConfig ApplyProductionStructureTables(SliceConfig slice)
    {
        var rules = slice.ProductionRules!;
        var income = rules.IncomeFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var refunds = rules.LumberRefundFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var combat = rules.BuildingCombat.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        if (!income.ContainsKey("h06K"))
        {
            income.Add("h06K", 0.0);
            refunds.Add("h06K", 0.0);
            combat.Add("h06K", new BuildingCombatRule(4.0, 249));
        }

        // h012 is human-only: the canonical row is human and
        // the "no chest" toggle is global. Other production races
        // still get the shared nuclear launcher h06K above.
        if (slice.PlayerRace == "人類" && !income.ContainsKey("h012"))
        {
            income.Add("h012", 0.0);       // only the final RM multiplier applies
            refunds.Add("h012", 0.0);      // the refund table has no h012
            combat.Add("h012", new BuildingCombatRule(0.5, 99));
        }

        return slice with
        {
            ProductionRules = rules with
            {
                IncomeFactorByBuildingId = new ReadOnlyDictionary<string, double>(income),
                LumberRefundFactorByBuildingId = new ReadOnlyDictionary<string, double>(refunds),
                BuildingCombat = new ReadOnlyDictionary<string, BuildingCombatRule>(combat),
            },
        };
    }

    private static void ValidateCompatibleSlices(IReadOnlyList<SliceConfig> slices)
    {
        if (slices.Count <= 1)
        {
            return;
        }

        var baseline = slices[0];
        for (var index = 1; index < slices.Count; index++)
        {
            var slice = slices[index];
            if (slice.BuildingSlots != baseline.BuildingSlots ||
                slice.StartingGold != baseline.StartingGold ||
                slice.StartingLumber != baseline.StartingLumber ||
                slice.IncomeIntervalSeconds != baseline.IncomeIntervalSeconds ||
                slice.BaseIncomeRate != baseline.BaseIncomeRate ||
                slice.SpawnImmediatelyOnCompletion != baseline.SpawnImmediatelyOnCompletion ||
                slice.FirstAiActionDelaySeconds != baseline.FirstAiActionDelaySeconds ||
                slice.AiDecisionIntervalSeconds != baseline.AiDecisionIntervalSeconds ||
                !Equals(slice.Castle, baseline.Castle) ||
                !Equals(slice.LaneEconomy, baseline.LaneEconomy) ||
                !Equals(slice.BuildingPlacement, baseline.BuildingPlacement))
            {
                throw new InvalidDataException(
                    $"Production presets '{baseline.PlayerRace}' and '{slice.PlayerRace}' must share layout and opening economy.");
            }

            var left = baseline.ProductionRules!;
            var right = slice.ProductionRules!;
            if (left.StartingFoodCap != right.StartingFoodCap ||
                left.LegendaryFoodCost != right.LegendaryFoodCost ||
                left.StartingTechLevel != right.StartingTechLevel ||
                left.EnforceTechRequirements != right.EnforceTechRequirements ||
                left.HeroTempleDuplicateChancePercent != right.HeroTempleDuplicateChancePercent ||
                left.HornMoveSpeedBonus != right.HornMoveSpeedBonus ||
                left.HornAttackSpeedBonus != right.HornAttackSpeedBonus ||
                left.RemoteCannonCooldownSeconds != right.RemoteCannonCooldownSeconds ||
                left.RemoteCannonRadius != right.RemoteCannonRadius ||
                left.GuardTowerRange != right.GuardTowerRange ||
                left.GuardTowerTargets != right.GuardTowerTargets ||
                left.MagicBurstRadius != right.MagicBurstRadius ||
                left.MagicBurstDamage != right.MagicBurstDamage ||
                !Equals(left.GateWave, right.GateWave) ||
                left.Technology.StartingLevelWhenEnabled != right.Technology.StartingLevelWhenEnabled ||
                !left.Technology.Chain.SequenceEqual(right.Technology.Chain) ||
                left.TierUnderdogDamageFactor != right.TierUnderdogDamageFactor ||
                !TierMultipliersEqual(left.TierWeaponDamageMultipliers, right.TierWeaponDamageMultipliers) ||
                !TierMultipliersEqual(left.TierCastleDamageMultipliers, right.TierCastleDamageMultipliers) ||
                !AiShopRulesEqual(left.AiShop, right.AiShop) ||
                left.EndgameAcceleration != right.EndgameAcceleration)
            {
                throw new InvalidDataException(
                    $"Production presets '{baseline.PlayerRace}' and '{slice.PlayerRace}' must share production scalars and technology chain.");
            }
        }
    }

    private static IReadOnlyDictionary<string, AbilityRuleConfig> MergeAbilityRules(
        IReadOnlyList<SliceConfig> slices)
    {
        var merged = new Dictionary<string, AbilityRuleConfig>(StringComparer.Ordinal);
        foreach (var slice in slices)
        {
            foreach (var (id, rule) in slice.AbilityRules)
            {
                if (merged.TryGetValue(id, out var existing) && !Equals(existing, rule))
                {
                    throw new InvalidDataException(
                        $"Production presets disagree on ability_rules['{id}'].");
                }

                merged[id] = rule;
            }
        }

        return merged;
    }

    private static GameData LoadFromDirectory(string dataDirectory, string presetRelativePath)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("Data directory is required.", nameof(dataDirectory));
        }

        var buildings = LoadBuildings(Path.Combine(dataDirectory, "buildings.json"));
        var slice = LoadSlice(Path.Combine(dataDirectory, presetRelativePath));
        if (slice.IsProduction && !buildings.ContainsKey("h012"))
        {
            // h012 is a production-only treasury building absent from the
            // canonical AC building projection. Keep the canonical file
            // untouched and register its definition here with audited values.
            buildings.Add("h012", new BuildingDefinition(
                Id: "h012",
                Name: "财宝箱",
                Race: "Human",
                Kind: "treasure",
                GoldCost: 350,
                LumberCost: 500,
                BuildTimeSeconds: 1.0,
                PreviousBuildingId: null,
                SpawnUnitId: null,
                Armor: 5,
                ArmorType: ArmorType.Fort)
            {
                MaxHp = 650,
                Hotkey = "V",
                RequiredTechLevel = 3,
                Description = "财宝箱：350金500木、1秒建成、650生命、每秒回血0.5、护甲5/fort、赏金100（99+1d1）、需要 tec3。没有技能或武器；完工后按RM计数提高团队收入倍率。",
            });
            var rules = slice.ProductionRules!;
            var income = rules.IncomeFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            var refunds = rules.LumberRefundFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            var combat = rules.BuildingCombat.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            income.Add("h012", 0.0);       // only the final RM multiplier applies
            refunds.Add("h012", 0.0);      // no lumber refund for h012
            combat.Add("h012", new BuildingCombatRule(0.5, 99));
            slice = slice with
            {
                ProductionRules = rules with
                {
                    IncomeFactorByBuildingId = new ReadOnlyDictionary<string, double>(income),
                    LumberRefundFactorByBuildingId = new ReadOnlyDictionary<string, double>(refunds),
                    BuildingCombat = new ReadOnlyDictionary<string, BuildingCombatRule>(combat),
                },
            };
        }

        if (slice.IsProduction && !buildings.ContainsKey("h06K"))
        {
            // h06K is the nuclear launcher structure used by the nuclear
            // mode flow. Like h012 it is absent from the canonical AC building
            // projection, so register the production-only definition here
            // without touching data/*.json.
            // The nuclear-mode gate, item stock and launch logic live in the
            // simulation; this structure is not added to slice.Buildings.
            buildings.Add("h06K", new BuildingDefinition(
                Id: "h06K",
                Name: "核子发射器",
                Race: "Human",
                Kind: "nuclear",
                GoldCost: 1200,
                LumberCost: 0,
                BuildTimeSeconds: 20.0,
                PreviousBuildingId: null,
                SpawnUnitId: null,
                Armor: 5,
                ArmorType: ArmorType.Fort)
            {
                MaxHp = 1000,
                Hotkey = string.Empty,
                RequiredTechLevel = 0,
                Description = "核弹发射器：物品价1200金、库存上限10、每120秒恢复1（仅核战模式）。20秒建成；1000生命、护甲5/fort、每秒回血4、赏金250（249+1d1）、无普攻；完工后每5秒发射一枚核弹。",
            });
            var rules = slice.ProductionRules!;
            var income = rules.IncomeFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            var refunds = rules.LumberRefundFactorByBuildingId.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            var combat = rules.BuildingCombat.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            income.Add("h06K", 0.0);
            refunds.Add("h06K", 0.0);
            combat.Add("h06K", new BuildingCombatRule(4.0, 249));
            slice = slice with
            {
                ProductionRules = rules with
                {
                    IncomeFactorByBuildingId = new ReadOnlyDictionary<string, double>(income),
                    LumberRefundFactorByBuildingId = new ReadOnlyDictionary<string, double>(refunds),
                    BuildingCombat = new ReadOnlyDictionary<string, BuildingCombatRule>(combat),
                },
            };
        }

        var unitAbilities = AbilityRulesLoader.Load(
            Path.Combine(dataDirectory, "abilities.json"),
            slice.AbilityRules);
        var units = LoadUnits(Path.Combine(dataDirectory, "units.json"), unitAbilities, slice.IsProduction);
        if (slice.UnitOverrides.Count > 0 || slice.BuildingOverrides.Count > 0)
        {
            ApplySliceOverrides(
                slice,
                buildings,
                units,
                slice.Buildings
                    .Select(id => buildings[id].SpawnUnitId)
                    .OfType<string>()
                    .ToHashSet(StringComparer.Ordinal));
        }

        if (slice.ProductionRules is { } productionRules)
        {
            var productionAbilities = ProductionAbilityLoader.Load(
                Path.Combine(dataDirectory, "abilities.json"),
                productionRules,
                slice.Buildings
                    .Select(id => buildings[id].SpawnUnitId)
                    .OfType<string>()
                    .ToHashSet(StringComparer.Ordinal));
            foreach (var pair in units.ToArray())
            {
                if (productionAbilities.TryGetValue(pair.Key, out var extra))
                {
                    units[pair.Key] = pair.Value with { ProductionAbilities = extra };
                }
            }
        }

        var damage = LoadDamage(Path.Combine(dataDirectory, "damage_matrix.json"));

        ValidateSlice(slice, buildings, units);
        return new GameData(buildings, units, damage, slice);
    }

    private static Dictionary<string, BuildingDefinition> LoadBuildings(string path)
    {
        var document = ReadDocument<BuildingsDocument>(path);
        if (document.Records.Count == 0)
        {
            throw new InvalidDataException($"No buildings found in {path}.");
        }

        var result = new Dictionary<string, BuildingDefinition>(StringComparer.Ordinal);
        foreach (var dto in document.Records)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"Building with missing id/name in {path}.");
            }

            var definition = new BuildingDefinition(
                Id: dto.Id,
                Name: dto.Name,
                Race: dto.Race ?? string.Empty,
                Kind: dto.Kind ?? string.Empty,
                GoldCost: dto.Cost?.Gold ?? 0,
                LumberCost: dto.Cost?.Lumber ?? 0,
                BuildTimeSeconds: dto.BuildTimeSeconds ?? 0,
                PreviousBuildingId: Blank(dto.PreviousBuildingId),
                SpawnUnitId: Blank(dto.SpawnUnitId),
                Armor: dto.Armor ?? 0,
                ArmorType: ParseArmorType(dto.ArmorType, dto.Id))
            {
                MaxHp = dto.Hp ?? 0,
                Hotkey = dto.Hotkey ?? string.Empty,
                RequiredTechLevel = RequiredTechLevel(dto.Requirements, dto.Id),
                IsLegendary = dto.IsPFlagged ?? false,
                Description = dto.Ubertip ?? string.Empty,
            };

            if (!result.TryAdd(dto.Id, definition))
            {
                throw new InvalidDataException($"Duplicate building id '{dto.Id}' in {path}.");
            }
        }

        return result;
    }

    internal static double RequiredNumericData(AbilityLevelDto level, string key, string abilityId)
    {
        return OptionalNumericData(level, key)
            ?? throw new InvalidDataException($"Ability '{abilityId}' is missing numeric data '{key}'.");
    }

    internal static double? OptionalNumericData(AbilityLevelDto level, string key)
    {
        if (level.Data is not null &&
            level.Data.TryGetValue(key, out var value) &&
            value.ValueKind == JsonValueKind.Number &&
            value.TryGetDouble(out var number))
        {
            return number;
        }

        return null;
    }

    private static Dictionary<string, UnitDefinition> LoadUnits(
        string path,
        IReadOnlyDictionary<string, UnitAbilityRules> unitAbilities,
        bool production)
    {
        var document = ReadDocument<UnitsDocument>(path);
        if (document.Records.Count == 0)
        {
            throw new InvalidDataException($"No units found in {path}.");
        }

        var result = new Dictionary<string, UnitDefinition>(StringComparer.Ordinal);
        foreach (var dto in document.Records)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"Unit with missing id/name in {path}.");
            }

            if (dto.Attacks is null || dto.Attacks.Count == 0)
            {
                throw new InvalidDataException($"Unit '{dto.Id}' has no attacks.");
            }

            // A few non-slice units carry an incomplete secondary weapon row
            // (for example a tree-targeting slot with all damage cells blank).
            // Keep only complete attack profiles; M1 never consumes those extras.
            var attacks = dto.Attacks.Select(ToAttack).OfType<AttackProfile>().ToArray();
            if (attacks.Length == 0)
            {
                throw new InvalidDataException($"Unit '{dto.Id}' has no complete attack profile.");
            }

            var abilities = unitAbilities.TryGetValue(dto.Id, out var resolvedAbilities)
                ? resolvedAbilities
                : UnitAbilityRules.Empty;
            var definition = new UnitDefinition(
                Id: dto.Id,
                Name: dto.Name,
                Race: dto.Race ?? string.Empty,
                MaxHp: dto.Hp ?? 0,
                Armor: dto.Armor ?? 0,
                ArmorType: ParseArmorType(dto.ArmorType, dto.Id),
                Attacks: attacks,
                MoveSpeed: dto.MoveSpeed ?? 0,
                SpawnIntervalSeconds: dto.SpawnIntervalSeconds ?? 0,
                BountyGold: (dto.Bounty?.Plus ?? 0) + (production && dto.Bounty?.Sides == 1 ? dto.Bounty.Dice ?? 0 : 0),
                HpRegen: dto.HpRegen ?? 0,
                IsFlying: dto.IsFlying ?? false,
                TargetType: (dto.TargetType ?? string.Empty).Trim().ToLowerInvariant(),
                MoveType: (dto.MoveType ?? string.Empty).Trim().ToLowerInvariant(),
                AbilityIds: Array.AsReadOnly((dto.Abilities ?? new List<string>()).ToArray()),
                Passives: abilities.Passives,
                Abilities: abilities)
            {
                IsSapper = dto.TypeTags?.Contains("sapper", StringComparer.OrdinalIgnoreCase) == true,
                IsMechanical = dto.TypeTags?.Contains("mechanical", StringComparer.OrdinalIgnoreCase) == true,
                IsHero = dto.TypeTags?.Contains("hero", StringComparer.OrdinalIgnoreCase) == true ||
                         dto.Abilities?.Contains("A070") == true ||
                         dto.Abilities?.Contains("A07H") == true,
                IsUndead = dto.TypeTags?.Contains("undead", StringComparer.OrdinalIgnoreCase) == true,
                ManaMax = dto.Mana?.Max ?? 0,
                ManaStart = dto.Mana?.Start ?? dto.Mana?.Max ?? 0,
                ManaRegenPerSecond = dto.Mana?.Regen ?? 0,
                Level = dto.Level ?? 1,
            };

            if (definition.MaxHp <= 0 || definition.MoveSpeed <= 0 ||
                definition.SpawnIntervalSeconds <= 0)
            {
                throw new InvalidDataException($"Unit '{dto.Id}' has non-positive combat stats.");
            }

            if (string.IsNullOrWhiteSpace(definition.TargetType))
            {
                throw new InvalidDataException($"Unit '{dto.Id}' has no target type.");
            }

            if (definition.IsFlying != (definition.TargetType == "air"))
            {
                throw new InvalidDataException(
                    $"Unit '{dto.Id}' has inconsistent flying flags (is_flying/target_type).");
            }

            if (!result.TryAdd(dto.Id, definition))
            {
                throw new InvalidDataException($"Duplicate unit id '{dto.Id}' in {path}.");
            }
        }

        return result;
    }

    private static int RequiredTechLevel(IEnumerable<RequirementDto>? requirements, string buildingId)
    {
        var level = 0;
        foreach (var requirement in requirements ?? Array.Empty<RequirementDto>())
        {
            var id = requirement.UpgradeId ?? string.Empty;
            if (id.Length != 4 || !id.StartsWith("tec", StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(id.AsSpan(3), out var parsed) || parsed < 1)
            {
                continue;
            }

            if (requirement.Count is not null && requirement.Count != 1)
            {
                throw new InvalidDataException(
                    $"Building '{buildingId}' has unsupported technology count for '{id}'.");
            }

            level = Math.Max(level, parsed);
        }

        return level;
    }

    private static AttackProfile? ToAttack(AttackDto dto)
    {
        if (dto.Damage is null ||
            dto.Damage.Sides is null || dto.Damage.Sides <= 0 ||
            dto.Damage.Dice is null || dto.Damage.Dice <= 0 ||
            dto.CooldownSeconds is null || dto.CooldownSeconds <= 0 ||
            dto.Range is null || dto.Range <= 0)
        {
            return null;
        }

        var type = ParseAttackType(dto.Type, "attack");
        if (dto.Targets is null || dto.Targets.Count == 0)
        {
            return null;
        }

        return new AttackProfile(
            Type: type,
            Dice: dto.Damage.Dice.Value,
            Sides: dto.Damage.Sides.Value,
            Plus: dto.Damage.Plus ?? 0,
            CooldownSeconds: dto.CooldownSeconds.Value,
            Range: dto.Range.Value,
            Targets: Array.AsReadOnly(dto.Targets
                .Select(target => target.Trim().ToLowerInvariant())
                .Where(target => target.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToArray()),
            WeaponKind: (dto.WeaponKind ?? string.Empty).Trim().ToLowerInvariant(),
            MinRange: dto.MinRange ?? 0,
            SplashTargets: Array.AsReadOnly((dto.SplashTargets ?? new List<string>())
                .Select(target => target.Trim().ToLowerInvariant())
                .Where(target => target.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToArray()),
            FullDamageArea: dto.FullDamageArea ?? 0,
            HalfDamageArea: dto.HalfDamageArea ?? 0,
            QuarterDamageArea: dto.QuarterDamageArea ?? 0,
            // Canonical msplash rows with an area but a blank factor (h002)
            // use the standard defaults of 1/2 and 1/4.
            HalfDamageFactor: dto.HalfDamageFactor ?? (dto.HalfDamageArea is > 0 ? 0.5 : 0),
            QuarterDamageFactor: dto.QuarterDamageFactor ?? (dto.QuarterDamageArea is > 0 ? 0.25 : 0),
            TargetCount: dto.TargetCount ?? 1,
            DamageLoss: dto.DamageLoss ?? 0,
            SpillDistance: dto.SpillDistance ?? 0,
            SpillRadius: dto.SpillRadius ?? 0);
    }

    private static DamageMatrix LoadDamage(string path)
    {
        var document = ReadDocument<DamageDocument>(path);
        if (document.Attacks is null || document.Armors is null || document.Multipliers is null)
        {
            throw new InvalidDataException($"Damage matrix is missing sections in {path}.");
        }

        var expectedAttacks = Enum.GetNames<AttackType>();
        var expectedArmors = Enum.GetNames<ArmorType>();
        if (!document.Attacks.SequenceEqual(expectedAttacks, StringComparer.Ordinal) ||
            !document.Armors.SequenceEqual(expectedArmors, StringComparer.Ordinal))
        {
            throw new InvalidDataException(
                "damage_matrix.json must use the same attack/armor order as BastionCore enums.");
        }

        if (document.Multipliers.Count != DamageMatrix.AttackTypeCount ||
            document.Multipliers.Any(row => row.Count != DamageMatrix.ArmorTypeCount))
        {
            throw new InvalidDataException("damage_matrix.json must have 7 rows by 8 columns.");
        }

        var values = new double[DamageMatrix.AttackTypeCount, DamageMatrix.ArmorTypeCount];
        for (var row = 0; row < values.GetLength(0); row++)
        {
            for (var column = 0; column < values.GetLength(1); column++)
            {
                var value = document.Multipliers[row][column];
                if (value < 0 || double.IsNaN(value) || double.IsInfinity(value))
                {
                    throw new InvalidDataException("damage_matrix.json contains an invalid multiplier.");
                }

                values[row, column] = value;
            }
        }

        return new DamageMatrix(values);
    }

    private static SliceConfig LoadSlice(string path)
    {
        var document = ReadDocument<SliceDocument>(path);
        var isLegacy = document.Schema == "bastionduel.mvp.human.v2";
        var isProduction = document.Schema is "bastionduel.production.human.v1" or "bastionduel.production.race.v1";
        if ((!isLegacy && !isProduction) || document.Castle is null)
        {
            throw new InvalidDataException($"Unsupported slice preset in {path}.");
        }

        var production = isProduction
            ? ReadProductionRules(document.ProductionRules, path)
            : null;

        if (document.Buildings is null || document.AiEconomy is null ||
            document.AiEconomy.OpeningBuildPool is null ||
            document.AiEconomy.GrowthUpgradeIds is null ||
            document.AiEconomy.LateUpgradeIds is null ||
            document.IncomeFactorByKind is null || document.LumberRefundFactorByKind is null ||
            document.AbilityRules is null || document.AbilityRules.Count == 0 ||
            document.Castle.MaxHp is null || document.Castle.Armor is null ||
            document.Castle.InvulnerableSeconds is null || document.Castle.HpRegenPerSecond is null ||
            document.LaneEconomy is null || document.LaneEconomy.ClaimCenterX is null ||
            document.LaneEconomy.ClaimHalfWidth is null ||
            document.LaneEconomy.DominanceIncomeBonus is null ||
            document.BuildingPlacement is null ||
            document.BuildingPlacement.Width is null ||
            document.BuildingPlacement.Height is null ||
            document.BuildingPlacement.PlayerTop is null ||
            document.BuildingPlacement.PlayerBottom is null ||
            document.BuildingPlacement.EnemyTop is null ||
            document.BuildingPlacement.EnemyBottom is null)
        {
            throw new InvalidDataException($"Slice preset has missing required fields in {path}.");
        }

        if (document.BuildingSlots is null || document.StartingGold is null ||
            document.StartingLumber is null || document.IncomeIntervalSeconds is null ||
            document.BaseIncomeRate is null || document.FirstAiActionDelaySeconds is null ||
            document.AiDecisionIntervalSeconds is null || document.SpawnImmediatelyOnCompletion is null)
        {
            throw new InvalidDataException($"Slice economics are incomplete in {path}.");
        }

        var castle = new CastleDefinition(
            Id: document.Castle.Id ?? "hcas",
            Name: document.Castle.Name ?? "主堡",
            MaxHp: document.Castle.MaxHp.Value,
            Armor: document.Castle.Armor.Value,
            ArmorType: ParseArmorType(document.Castle.ArmorType, "castle"),
            HpRegenPerSecond: document.Castle.HpRegenPerSecond.Value,
            InvulnerableSeconds: document.Castle.InvulnerableSeconds.Value);
        var aiEconomy = new AiEconomyConfig(
            OpeningBuildPool: document.AiEconomy.OpeningBuildPool.AsReadOnly(),
            GrowthUpgradeIds: document.AiEconomy.GrowthUpgradeIds.AsReadOnly(),
            LateUpgradeIds: document.AiEconomy.LateUpgradeIds.AsReadOnly());
        var laneEconomy = new LaneEconomyConfig(
            ClaimCenterX: document.LaneEconomy.ClaimCenterX.Value,
            ClaimHalfWidth: document.LaneEconomy.ClaimHalfWidth.Value,
            DominanceIncomeBonus: document.LaneEconomy.DominanceIncomeBonus.Value);
        var buildingPlacement = new BuildingPlacementConfig(
            Width: document.BuildingPlacement.Width.Value,
            Height: document.BuildingPlacement.Height.Value,
            PlayerTop: ReadPlacementZone(document.BuildingPlacement.PlayerTop, "player_top", path),
            PlayerBottom: ReadPlacementZone(document.BuildingPlacement.PlayerBottom, "player_bottom", path),
            EnemyTop: ReadPlacementZone(document.BuildingPlacement.EnemyTop, "enemy_top", path),
            EnemyBottom: ReadPlacementZone(document.BuildingPlacement.EnemyBottom, "enemy_bottom", path));
        var abilityRules = new ReadOnlyDictionary<string, AbilityRuleConfig>(
            document.AbilityRules.ToDictionary(
                pair => pair.Key,
                pair => pair.Value is null
                    ? throw new InvalidDataException(
                        $"Preset ability_rules['{pair.Key}'] must be an object.")
                    : new AbilityRuleConfig(
                        pair.Value.MoveSpeedFactor,
                        pair.Value.SpellDamageFactor,
                        pair.Value.DurationFactor,
                        Blank(pair.Value.TargetMode),
                        pair.Value.VisualOnly,
                        pair.Value.MissileSpeed,
                        pair.Value.SlowFactor,
                        pair.Value.CapFactor,
                        pair.Value.ChancePercent),
                StringComparer.Ordinal));

        var aiPlan = ReadAiPlan(document.AiPlan, path);
        var unitOverrides = ReadUnitOverrides(document.UnitOverrides, path);
        var buildingOverrides = ReadBuildingOverrides(document.BuildingOverrides, path);
        var techModeBuildingOverrides = ReadBuildingOverrides(
            document.TechModeOverrides?.BuildingOverrides,
            path,
            "tech_mode_overrides.building_overrides");
        var techModeSpawnIntervals = ReadTechModeSpawnIntervals(
            document.TechModeOverrides?.SpawnIntervalSecondsByBuildingId,
            path);
        var listedBuildings = new HashSet<string>(document.Buildings, StringComparer.Ordinal);
        foreach (var id in techModeBuildingOverrides.Keys.Concat(techModeSpawnIntervals.Keys))
        {
            if (!listedBuildings.Contains(id))
            {
                throw new InvalidDataException(
                    $"Tech mode override '{id}' is outside the preset building list in {path}.");
            }
        }

        var slice = new SliceConfig(
            Schema: document.Schema!,
            Title: document.Title ?? "BastionDuel",
            PlayerRace: document.PlayerRace ?? string.Empty,
            Buildings: document.Buildings!.AsReadOnly(),
            AiEconomy: aiEconomy,
            LaneEconomy: laneEconomy,
            BuildingPlacement: buildingPlacement,
            BuildingSlots: document.BuildingSlots.Value,
            StartingGold: document.StartingGold.Value,
            StartingLumber: document.StartingLumber.Value,
            IncomeIntervalSeconds: document.IncomeIntervalSeconds.Value,
            BaseIncomeRate: document.BaseIncomeRate.Value,
            IncomeFactorByKind: new ReadOnlyDictionary<string, double>(
                new Dictionary<string, double>(document.IncomeFactorByKind)),
            LumberRefundFactorByKind: new ReadOnlyDictionary<string, double>(
                new Dictionary<string, double>(document.LumberRefundFactorByKind)),
            LumberRefundExemptBuildingIds: new HashSet<string>(
                document.LumberRefundExemptBuildingIds ?? new List<string>()),
            SpawnImmediatelyOnCompletion: document.SpawnImmediatelyOnCompletion.Value,
            Castle: castle,
            FirstAiActionDelaySeconds: document.FirstAiActionDelaySeconds.Value,
            AiDecisionIntervalSeconds: document.AiDecisionIntervalSeconds.Value,
            Notes: (document.Notes ?? new List<string>()).AsReadOnly(),
            AbilityRules: abilityRules)
        {
            ProductionRules = production,
            AiPlan = aiPlan,
            UnitOverrides = unitOverrides,
            BuildingOverrides = buildingOverrides,
            TechModeBuildingOverrides = techModeBuildingOverrides,
            TechModeSpawnIntervalSecondsByBuildingId = techModeSpawnIntervals,
        };
        return slice;
    }

    private static AiPlanConfig? ReadAiPlan(AiPlanDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.FallbackRootId is null || dto.RootPlan is null || dto.RootPlan.Count == 0)
        {
            throw new InvalidDataException($"Slice preset ai_plan is incomplete in {path}.");
        }

        return new AiPlanConfig(dto.FallbackRootId, dto.RootPlan.AsReadOnly());
    }

    private static IReadOnlyDictionary<string, UnitOverride> ReadUnitOverrides(
        Dictionary<string, UnitOverrideDto?>? dto,
        string path)
    {
        var result = new Dictionary<string, UnitOverride>(StringComparer.Ordinal);
        if (dto is null)
        {
            return result;
        }

        foreach (var (unitId, overrideDto) in dto)
        {
            if (string.IsNullOrWhiteSpace(unitId) || overrideDto is null)
            {
                throw new InvalidDataException($"Slice preset unit_overrides has an empty entry in {path}.");
            }

            if (overrideDto.MaxHp is <= 0 ||
                overrideDto.Armor is < 0 or > 1000 ||
                overrideDto.MoveSpeed is { } moveSpeed && (!double.IsFinite(moveSpeed) || moveSpeed <= 0) ||
                overrideDto.SpawnIntervalSeconds is { } interval && (!double.IsFinite(interval) || interval <= 0) ||
                overrideDto.BountyGold is < 0 ||
                overrideDto.HpRegen is { } regen && (!double.IsFinite(regen) || regen < 0) ||
                overrideDto.ManaMax is < 0 ||
                overrideDto.ManaStart is < 0 ||
                overrideDto.ManaRegenPerSecond is { } manaRegen && (!double.IsFinite(manaRegen) || manaRegen < 0))
            {
                throw new InvalidDataException(
                    $"Slice preset unit_overrides['{unitId}'] has invalid numeric values in {path}.");
            }

            var attacks = overrideDto.Attacks;
            if (attacks is not null)
            {
                if (attacks.Count == 0)
                {
                    throw new InvalidDataException(
                        $"Slice preset unit_overrides['{unitId}'].attacks must not be empty in {path}.");
                }

                foreach (var attack in attacks)
                {
                    if (attack is null)
                    {
                        continue;
                    }

                    if (attack.DamageDice is < 0 ||
                        attack.DamageSides is < 0 ||
                        attack.DamagePlus is < 0 ||
                        attack.CooldownSeconds is { } cooldown && (!double.IsFinite(cooldown) || cooldown <= 0) ||
                        !IsOptionalNonNegativeFinite(attack.Range) ||
                        !IsOptionalNonNegativeFinite(attack.MinRange) ||
                        !IsOptionalNonNegativeFinite(attack.FullDamageArea) ||
                        !IsOptionalNonNegativeFinite(attack.HalfDamageArea) ||
                        !IsOptionalNonNegativeFinite(attack.QuarterDamageArea) ||
                        attack.HalfDamageFactor is { } halfFactor && (!double.IsFinite(halfFactor) || halfFactor < 0 || halfFactor > 1) ||
                        attack.QuarterDamageFactor is { } quarterFactor && (!double.IsFinite(quarterFactor) || quarterFactor < 0 || quarterFactor > 1) ||
                        attack.TargetCount is { } targetCount && targetCount < 1 ||
                        attack.DamageLoss is { } loss && (!double.IsFinite(loss) || loss < 0 || loss > 1) ||
                        !IsOptionalNonNegativeFinite(attack.SpillDistance) ||
                        !IsOptionalNonNegativeFinite(attack.SpillRadius))
                    {
                        throw new InvalidDataException(
                            $"Slice preset unit_overrides['{unitId}'] has an invalid attack override in {path}.");
                    }
                }
            }

            result[unitId] = new UnitOverride
            {
                MaxHp = overrideDto.MaxHp,
                Armor = overrideDto.Armor,
                ArmorType = Blank(overrideDto.ArmorType),
                MoveSpeed = overrideDto.MoveSpeed,
                SpawnIntervalSeconds = overrideDto.SpawnIntervalSeconds,
                BountyGold = overrideDto.BountyGold,
                HpRegen = overrideDto.HpRegen,
                ManaMax = overrideDto.ManaMax,
                ManaStart = overrideDto.ManaStart,
                ManaRegenPerSecond = overrideDto.ManaRegenPerSecond,
                Attacks = attacks?.Select(ReadUnitAttackOverride).ToArray(),
            };
        }

        return new ReadOnlyDictionary<string, UnitOverride>(result);
    }

    private static UnitAttackOverride? ReadUnitAttackOverride(UnitAttackOverrideDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        return new UnitAttackOverride
        {
            Type = dto.Type is null ? null : ParseAttackType(dto.Type, "unit_override.attacks"),
            DamageDice = dto.DamageDice,
            DamageSides = dto.DamageSides,
            DamagePlus = dto.DamagePlus,
            CooldownSeconds = dto.CooldownSeconds,
            Range = dto.Range,
            MinRange = dto.MinRange,
            FullDamageArea = dto.FullDamageArea,
            HalfDamageArea = dto.HalfDamageArea,
            QuarterDamageArea = dto.QuarterDamageArea,
            HalfDamageFactor = dto.HalfDamageFactor,
            QuarterDamageFactor = dto.QuarterDamageFactor,
            TargetCount = dto.TargetCount,
            DamageLoss = dto.DamageLoss,
            SpillDistance = dto.SpillDistance,
            SpillRadius = dto.SpillRadius,
        };
    }

    private static IReadOnlyDictionary<string, BuildingOverride> ReadBuildingOverrides(
        Dictionary<string, BuildingOverrideDto?>? dto,
        string path,
        string label = "building_overrides")
    {
        var result = new Dictionary<string, BuildingOverride>(StringComparer.Ordinal);
        if (dto is null)
        {
            return result;
        }

        foreach (var (buildingId, overrideDto) in dto)
        {
            if (string.IsNullOrWhiteSpace(buildingId) || overrideDto is null)
            {
                throw new InvalidDataException($"Slice preset {label} has an empty entry in {path}.");
            }

            if (overrideDto.GoldCost is < 0 ||
                overrideDto.LumberCost is < 0 ||
                overrideDto.BuildTimeSeconds is { } buildTime && (!double.IsFinite(buildTime) || buildTime < 0) ||
                overrideDto.MaxHp is <= 0 ||
                overrideDto.Armor is < 0 or > 1000)
            {
                throw new InvalidDataException(
                    $"Slice preset {label}['{buildingId}'] has invalid numeric values in {path}.");
            }

            result[buildingId] = new BuildingOverride
            {
                GoldCost = overrideDto.GoldCost,
                LumberCost = overrideDto.LumberCost,
                BuildTimeSeconds = overrideDto.BuildTimeSeconds,
                MaxHp = overrideDto.MaxHp,
                Armor = overrideDto.Armor,
                ArmorType = Blank(overrideDto.ArmorType),
            };
        }

        return new ReadOnlyDictionary<string, BuildingOverride>(result);
    }

    private static IReadOnlyDictionary<string, double> ReadTechModeSpawnIntervals(
        Dictionary<string, double>? dto,
        string path)
    {
        var result = new Dictionary<string, double>(StringComparer.Ordinal);
        if (dto is null)
        {
            return new ReadOnlyDictionary<string, double>(result);
        }

        foreach (var (buildingId, seconds) in dto)
        {
            if (string.IsNullOrWhiteSpace(buildingId) || !double.IsFinite(seconds) || seconds <= 0)
            {
                throw new InvalidDataException(
                    $"Preset tech_mode_overrides.spawn_interval_seconds_by_building_id has an invalid entry in {path}.");
            }

            result[buildingId] = seconds;
        }

        return new ReadOnlyDictionary<string, double>(result);
    }

    private static bool IsOptionalNonNegativeFinite(double? value) =>
        value is null || (double.IsFinite(value.Value) && value.Value >= 0);

    private static void ApplySliceOverrides(
        SliceConfig slice,
        Dictionary<string, BuildingDefinition> buildings,
        Dictionary<string, UnitDefinition> units,
        IReadOnlySet<string> allowedUnits)
    {
        foreach (var (buildingId, over) in slice.BuildingOverrides)
        {
            if (!slice.Buildings.Contains(buildingId, StringComparer.Ordinal))
            {
                throw new InvalidDataException(
                    $"Building override '{buildingId}' is outside the '{slice.PlayerRace}' slice.");
            }

            var definition = buildings[buildingId];
            if (over.GoldCost is { } gold) definition = definition with { GoldCost = gold };
            if (over.LumberCost is { } lumber) definition = definition with { LumberCost = lumber };
            if (over.BuildTimeSeconds is { } buildTime) definition = definition with { BuildTimeSeconds = buildTime };
            if (over.MaxHp is { } maxHp) definition = definition with { MaxHp = maxHp };
            if (over.Armor is { } armor) definition = definition with { Armor = armor };
            if (over.ArmorType is not null)
            {
                definition = definition with { ArmorType = ParseArmorType(over.ArmorType, buildingId) };
            }

            if (definition.MaxHp <= 0 || definition.GoldCost < 0 || definition.LumberCost < 0 ||
                definition.BuildTimeSeconds < 0 || definition.Armor < 0)
            {
                throw new InvalidDataException(
                    $"Building override '{buildingId}' leaves invalid building stats.");
            }

            buildings[buildingId] = definition;
        }

        foreach (var (unitId, over) in slice.UnitOverrides)
        {
            if (!allowedUnits.Contains(unitId))
            {
                throw new InvalidDataException(
                    $"Unit override '{unitId}' is not produced by the '{slice.PlayerRace}' slice.");
            }

            var definition = units[unitId];
            if (over.MaxHp is { } maxHp) definition = definition with { MaxHp = maxHp };
            if (over.Armor is { } armor) definition = definition with { Armor = armor };
            if (over.ArmorType is not null)
            {
                definition = definition with { ArmorType = ParseArmorType(over.ArmorType, unitId) };
            }

            if (over.MoveSpeed is { } moveSpeed) definition = definition with { MoveSpeed = moveSpeed };
            if (over.SpawnIntervalSeconds is { } interval) definition = definition with { SpawnIntervalSeconds = interval };
            if (over.BountyGold is { } bounty) definition = definition with { BountyGold = bounty };
            if (over.HpRegen is { } regen) definition = definition with { HpRegen = regen };
            if (over.ManaMax is { } manaMax) definition = definition with { ManaMax = manaMax };
            if (over.ManaStart is { } manaStart) definition = definition with { ManaStart = manaStart };
            if (over.ManaRegenPerSecond is { } manaRegen) definition = definition with { ManaRegenPerSecond = manaRegen };

            if (over.Attacks is not null)
            {
                if (over.Attacks.Count != definition.Attacks.Count)
                {
                    throw new InvalidDataException(
                        $"Unit override '{unitId}' attacks has {over.Attacks.Count} entries but the canonical unit has {definition.Attacks.Count}.");
                }

                var attacks = new AttackProfile[definition.Attacks.Count];
                for (var index = 0; index < attacks.Length; index++)
                {
                    attacks[index] = ApplyAttackOverride(definition.Attacks[index], over.Attacks[index], unitId, index);
                }

                definition = definition with { Attacks = attacks };
            }

            if (definition.MaxHp <= 0 || definition.Armor < 0 || definition.MoveSpeed <= 0 ||
                definition.SpawnIntervalSeconds <= 0 || definition.BountyGold < 0 ||
                definition.ManaMax < 0 || definition.ManaStart < 0 || definition.HpRegen < 0)
            {
                throw new InvalidDataException(
                    $"Unit override '{unitId}' leaves invalid combat stats.");
            }

            units[unitId] = definition;
        }
    }

    private static AttackProfile ApplyAttackOverride(
        AttackProfile attack,
        UnitAttackOverride? over,
        string unitId,
        int index)
    {
        if (over is null)
        {
            return attack;
        }

        if (over.Type is { } type) attack = attack with { Type = type };
        if (over.DamageDice is { } dice) attack = attack with { Dice = dice };
        if (over.DamageSides is { } sides) attack = attack with { Sides = sides };
        if (over.DamagePlus is { } plus) attack = attack with { Plus = plus };
        if (over.CooldownSeconds is { } cooldown) attack = attack with { CooldownSeconds = cooldown };
        if (over.Range is { } range) attack = attack with { Range = range };
        if (over.MinRange is { } minRange) attack = attack with { MinRange = minRange };
        if (over.FullDamageArea is { } full) attack = attack with { FullDamageArea = full };
        if (over.HalfDamageArea is { } half) attack = attack with { HalfDamageArea = half };
        if (over.QuarterDamageArea is { } quarter) attack = attack with { QuarterDamageArea = quarter };
        if (over.HalfDamageFactor is { } halfFactor) attack = attack with { HalfDamageFactor = halfFactor };
        if (over.QuarterDamageFactor is { } quarterFactor) attack = attack with { QuarterDamageFactor = quarterFactor };
        if (over.TargetCount is { } targets) attack = attack with { TargetCount = targets };
        if (over.DamageLoss is { } loss) attack = attack with { DamageLoss = loss };
        if (over.SpillDistance is { } spillDistance) attack = attack with { SpillDistance = spillDistance };
        if (over.SpillRadius is { } spillRadius) attack = attack with { SpillRadius = spillRadius };

        if (attack.Dice < 0 || attack.Sides < 0 || attack.Plus < 0 || attack.CooldownSeconds <= 0 ||
            attack.Range < 0 || attack.MinRange < 0 || attack.TargetCount < 1 ||
            attack.HalfDamageFactor < 0 || attack.HalfDamageFactor > 1 ||
            attack.QuarterDamageFactor < 0 || attack.QuarterDamageFactor > 1 ||
            attack.DamageLoss < 0 || attack.DamageLoss > 1)
        {
            throw new InvalidDataException(
                $"Unit override '{unitId}' leaves attack slot {index} invalid.");
        }

        return attack;
    }

    private static ProductionRules ReadProductionRules(ProductionRulesDto? dto, string path)
    {
        if (dto is null || dto.StartingFoodCap is null || dto.LegendaryFoodCost is null ||
            dto.StartingTechLevel is null || dto.EnforceTechRequirements is null ||
            dto.IncomeFactorByBuildingId is null || dto.LumberRefundFactorByBuildingId is null ||
            dto.HeroTempleDuplicateChancePercent is null || dto.HornMoveSpeedBonus is null ||
            dto.HornAttackSpeedBonus is null || dto.RemoteCannonCooldownSeconds is null ||
            dto.RemoteCannonRadius is null || dto.GuardTowerRange is null || dto.GuardTowerTargets is null ||
            dto.MagicBurstRadius is null || dto.MagicBurstDamage is null ||
            dto.BuildingCombat is null ||
            dto.Technology is null)
        {
            throw new InvalidDataException(
                $"Production preset has missing production_rules fields in {path}.");
        }

        var scriptedCasts = new Dictionary<string, ScriptedCastRule>(StringComparer.Ordinal);
        if (dto.ScriptedCasts is not null)
        {
            foreach (var (abilityId, cast) in dto.ScriptedCasts)
            {
                if (string.IsNullOrWhiteSpace(abilityId) || cast is null ||
                    cast.CooldownSeconds is null || cast.ManaCost is null || cast.Range is null ||
                    cast.Radius is null || cast.MaxTargets is null ||
                    cast.TriggeredAbilityId is null || cast.TriggeredCode is null ||
                    cast.DamagePerSecond is null || cast.DurationSeconds is null ||
                    cast.HeroDurationSeconds is null || cast.TargetTypes is null ||
                    cast.ExcludeHeroes is null)
                {
                    throw new InvalidDataException(
                        $"Production scripted cast '{abilityId}' is incomplete in {path}.");
                }

                if (cast.CooldownSeconds <= 0 || cast.ManaCost < 0 || cast.Range <= 0 ||
                    cast.Radius < 0 || cast.MaxTargets < 1 || cast.DamagePerSecond < 0 ||
                    cast.DurationSeconds <= 0 || cast.HeroDurationSeconds <= 0 ||
                    cast.TargetTypes.Count == 0 ||
                    (cast.MaxTargets > 1 && cast.Radius <= 0))
                {
                    throw new InvalidDataException(
                        $"Production scripted cast '{abilityId}' has invalid numeric values in {path}.");
                }

                var instantDamage = cast.InstantDamage ?? 0.0;
                var armorReduction = cast.ArmorReduction ?? 0.0;
                var damageReductionFactor = cast.DamageReductionFactor ?? 0.0;
                if (!double.IsFinite(instantDamage) || instantDamage < 0 ||
                    !double.IsFinite(armorReduction) || armorReduction < 0 ||
                    !double.IsFinite(damageReductionFactor) || damageReductionFactor < 0 ||
                    damageReductionFactor >= 1)
                {
                    throw new InvalidDataException(
                        $"Production scripted cast '{abilityId}' has invalid instant_damage, armor_reduction or damage_reduction_factor in {path}.");
                }

                scriptedCasts[abilityId] = new ScriptedCastRule(
                    abilityId,
                    cast.CooldownSeconds.Value,
                    cast.ManaCost.Value,
                    cast.Range.Value,
                    cast.Radius.Value,
                    cast.MaxTargets.Value,
                    cast.TriggeredAbilityId,
                    cast.TriggeredCode,
                    cast.DamagePerSecond.Value,
                    cast.DurationSeconds.Value,
                    cast.HeroDurationSeconds.Value,
                    Blank(cast.BuffId),
                    cast.TargetTypes.AsReadOnly(),
                    cast.ExcludeHeroes.Value)
                {
                    InstantDamage = instantDamage,
                    ArmorReduction = armorReduction,
                    DamageReductionFactor = damageReductionFactor,
                };
            }
        }

        var spawnProtectionSeconds = dto.SpawnProtectionSeconds ?? 0.0;
        var unitWeaponDamageMultiplier = dto.UnitWeaponDamageMultiplier ?? 1.0;
        var tierUnderdogDamageFactor = dto.TierUnderdogDamageFactor ?? 1.0;
        var maxAliveUnits = dto.MaxAliveUnits ?? 0;
        if (maxAliveUnits < 0 ||
            !double.IsFinite(spawnProtectionSeconds) || spawnProtectionSeconds < 0 ||
            !double.IsFinite(unitWeaponDamageMultiplier) || unitWeaponDamageMultiplier <= 0 ||
            !double.IsFinite(tierUnderdogDamageFactor) || tierUnderdogDamageFactor <= 0 || tierUnderdogDamageFactor > 1.0)
        {
            throw new InvalidDataException(
                $"Production preset has invalid spawn_protection_seconds, unit_weapon_damage_multiplier or max_alive_units values in {path}.");
        }

        var spawnIntervalByBuilding = new Dictionary<string, double>(StringComparer.Ordinal);
        if (dto.SpawnIntervalSecondsByBuildingId is not null)
        {
            foreach (var (buildingId, seconds) in dto.SpawnIntervalSecondsByBuildingId)
            {
                if (string.IsNullOrWhiteSpace(buildingId) ||
                    !double.IsFinite(seconds) || seconds <= 0)
                {
                    throw new InvalidDataException(
                        $"Production preset has an invalid spawn_interval_seconds_by_building_id entry in {path}.");
                }

                spawnIntervalByBuilding[buildingId] = seconds;
            }
        }

        var mechanicalRules = ReadMechanicalRules(dto.MechanicalRules, path);
        var orcRules = ReadOrcRules(dto.OrcRules, path);
        var northRules = ReadNorthRules(dto.NorthRules, path);
        var elfRules = ReadElfRules(dto.ElfRules, path);
        var nagaRules = ReadNagaRules(dto.NagaRules, path);
        var chaosRules = ReadChaosRules(dto.ChaosRules, path);
        var undeadRules = ReadUndeadRules(dto.UndeadRules, path);
        var fallenRules = ReadFallenRules(dto.FallenRules, path);
        var exclusiveShopItems = ReadExclusiveShopItems(dto.ExclusiveShopItems, path);
        var gateWave = ReadGateWave(dto.GateWave, path);
        var combatTuning = ReadCombatTuning(dto.CombatTuning, path);

        return new ProductionRules(
            dto.StartingFoodCap.Value,
            dto.LegendaryFoodCost.Value,
            dto.StartingTechLevel.Value,
            dto.EnforceTechRequirements.Value,
            new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(dto.IncomeFactorByBuildingId)),
            new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(dto.LumberRefundFactorByBuildingId)),
            dto.HeroTempleDuplicateChancePercent.Value,
            dto.HornMoveSpeedBonus.Value,
            dto.HornAttackSpeedBonus.Value,
            dto.RemoteCannonCooldownSeconds.Value,
            dto.RemoteCannonRadius.Value,
            dto.GuardTowerRange.Value,
            dto.GuardTowerTargets.Value,
            dto.MagicBurstRadius.Value,
            dto.MagicBurstDamage.Value,
            new ReadOnlyDictionary<string, BuildingCombatRule>(
            dto.BuildingCombat.ToDictionary(
                    pair => pair.Key,
                    pair => new BuildingCombatRule(pair.Value.HpRegenPerSecond, pair.Value.BountyGold),
                    StringComparer.Ordinal)),
            ReadTechnology(dto.Technology, path))
        {
            ScriptedCasts = new ReadOnlyDictionary<string, ScriptedCastRule>(scriptedCasts),
            SpawnProtectionSeconds = spawnProtectionSeconds,
            UnitWeaponDamageMultiplier = unitWeaponDamageMultiplier,
            TierUnderdogDamageFactor = tierUnderdogDamageFactor,
            MaxAliveUnits = maxAliveUnits,
            SpawnIntervalSecondsByBuildingId = new ReadOnlyDictionary<string, double>(spawnIntervalByBuilding),
            MechanicalRules = mechanicalRules,
            OrcRules = orcRules,
            NorthRules = northRules,
            ElfRules = elfRules,
            NagaRules = nagaRules,
            ChaosRules = chaosRules,
            UndeadRules = undeadRules,
            FallenRules = fallenRules,
            ExclusiveShopItems = exclusiveShopItems,
            GateWave = gateWave,
            CombatTuning = combatTuning,
            TierWeaponDamageMultipliers = ReadTierMultipliers(
                dto.TierWeaponDamageMultipliers, "tier_weapon_damage_multipliers", path),
            TierCastleDamageMultipliers = ReadTierMultipliers(
                dto.TierCastleDamageMultipliers, "tier_castle_damage_multipliers", path),
            AiShop = ReadAiShop(dto.AiShop, path),
            EndgameAcceleration = ReadEndgameAcceleration(dto.EndgameAcceleration, path),
        };
    }

    private static IReadOnlyDictionary<int, double> ReadTierMultipliers(
        Dictionary<string, double>? dto,
        string fieldName,
        string path)
    {
        var result = new Dictionary<int, double>();
        if (dto is null)
        {
            return result;
        }

        foreach (var (key, value) in dto)
        {
            if (!int.TryParse(key, out var tier) || tier < 0 || tier > 3 ||
                !double.IsFinite(value) || value <= 0.0 || value > 5.0)
            {
                throw new InvalidDataException(
                    $"Production {fieldName} has invalid tier key '{key}' or multiplier '{value}' in {path}; " +
                    "keys must be 0..3 and multipliers in (0, 5].");
            }

            result[tier] = value;
        }

        return new ReadOnlyDictionary<int, double>(result);
    }

    private static AiShopRule ReadAiShop(AiShopDto? dto, string path)
    {
        if (dto is null)
        {
            return AiShopRule.Disabled;
        }

        if (dto.Enabled is null || dto.MinElapsedSeconds is null ||
            dto.DecisionIntervalSeconds is null || dto.PreTechExtraReserveGold is null ||
            dto.PostTechGoldReserve is null || dto.HealCooldownSeconds is null ||
            dto.HealMinTargets is null || dto.HealHpFractionThreshold is null ||
            dto.BurstMinUnits is null || dto.PassivePriority is null)
        {
            throw new InvalidDataException($"Production ai_shop is incomplete in {path}.");
        }

        if (!double.IsFinite(dto.MinElapsedSeconds.Value) || dto.MinElapsedSeconds.Value < 0 ||
            !double.IsFinite(dto.DecisionIntervalSeconds.Value) || dto.DecisionIntervalSeconds.Value <= 0 ||
            dto.PreTechExtraReserveGold.Value < 0 || dto.PostTechGoldReserve.Value < 0 ||
            !double.IsFinite(dto.HealCooldownSeconds.Value) || dto.HealCooldownSeconds.Value < 0 ||
            dto.HealMinTargets.Value < 1 || dto.HealMinTargets.Value > 64 ||
            !double.IsFinite(dto.HealHpFractionThreshold.Value) ||
            dto.HealHpFractionThreshold.Value <= 0 || dto.HealHpFractionThreshold.Value > 1 ||
            dto.BurstMinUnits.Value < 1 || dto.BurstMinUnits.Value > 64 ||
            dto.PassivePriority.Count == 0 || dto.PassivePriority.Any(string.IsNullOrWhiteSpace) ||
            dto.OptionalProductionGoldFloor is < 0 ||
            dto.MaxPassivePurchases is < 1)
        {
            throw new InvalidDataException($"Production ai_shop has invalid values in {path}.");
        }

        return new AiShopRule(
            dto.Enabled.Value,
            dto.MinElapsedSeconds.Value,
            dto.DecisionIntervalSeconds.Value,
            dto.PreTechExtraReserveGold.Value,
            dto.PostTechGoldReserve.Value,
            dto.HealCooldownSeconds.Value,
            dto.HealMinTargets.Value,
            dto.HealHpFractionThreshold.Value,
            dto.BurstMinUnits.Value,
            dto.PassivePriority.ToArray())
        {
            OptionalProductionGoldFloor = dto.OptionalProductionGoldFloor ?? 0,
            MaxPassivePurchases = dto.MaxPassivePurchases ?? 3,
        };
    }

    private static EndgameAccelerationRule ReadEndgameAcceleration(
        EndgameAccelerationDto? dto, string path)
    {
        if (dto is null)
        {
            return EndgameAccelerationRule.Disabled;
        }

        if (dto.Enabled is null || dto.StartSeconds is null ||
            dto.DamageBonusPerMinute is null || dto.MoveSpeedBonusPerMinute is null ||
            dto.MaxDamageBonus is null || dto.MaxMoveSpeedBonus is null)
        {
            throw new InvalidDataException($"Production endgame_acceleration is incomplete in {path}.");
        }

        if (!double.IsFinite(dto.StartSeconds.Value) || dto.StartSeconds.Value < 0 ||
            !double.IsFinite(dto.DamageBonusPerMinute.Value) || dto.DamageBonusPerMinute.Value < 0 ||
            !double.IsFinite(dto.MoveSpeedBonusPerMinute.Value) || dto.MoveSpeedBonusPerMinute.Value < 0 ||
            !double.IsFinite(dto.MaxDamageBonus.Value) || dto.MaxDamageBonus.Value < 0 ||
            !double.IsFinite(dto.MaxMoveSpeedBonus.Value) || dto.MaxMoveSpeedBonus.Value < 0)
        {
            throw new InvalidDataException($"Production endgame_acceleration has invalid values in {path}.");
        }

        return new EndgameAccelerationRule(
            dto.Enabled.Value,
            dto.StartSeconds.Value,
            dto.DamageBonusPerMinute.Value,
            dto.MoveSpeedBonusPerMinute.Value,
            dto.MaxDamageBonus.Value,
            dto.MaxMoveSpeedBonus.Value);
    }

    private static bool TierMultipliersEqual(
        IReadOnlyDictionary<int, double> left, IReadOnlyDictionary<int, double> right) =>
        left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out var value) && value == pair.Value);

    private static bool AiShopRulesEqual(AiShopRule left, AiShopRule right) =>
        left.Enabled == right.Enabled &&
        left.MinElapsedSeconds == right.MinElapsedSeconds &&
        left.DecisionIntervalSeconds == right.DecisionIntervalSeconds &&
        left.PreTechExtraReserveGold == right.PreTechExtraReserveGold &&
        left.PostTechGoldReserve == right.PostTechGoldReserve &&
        left.HealCooldownSeconds == right.HealCooldownSeconds &&
        left.HealMinTargets == right.HealMinTargets &&
        left.HealHpFractionThreshold == right.HealHpFractionThreshold &&
        left.BurstMinUnits == right.BurstMinUnits &&
        left.OptionalProductionGoldFloor == right.OptionalProductionGoldFloor &&
        left.MaxPassivePurchases == right.MaxPassivePurchases &&
        left.PassivePriority.SequenceEqual(right.PassivePriority);

    private static CombatTuningRule ReadCombatTuning(CombatTuningDto? dto, string path)
    {
        if (dto is null)
        {
            return CombatTuningRule.Identity;
        }

        if (dto.MaxHpPercent is null || dto.WeaponDamagePercent is null)
        {
            throw new InvalidDataException($"Production combat_tuning is incomplete in {path}.");
        }

        var hp = dto.MaxHpPercent.Value;
        var damage = dto.WeaponDamagePercent.Value;
        if (!double.IsFinite(hp) || !double.IsFinite(damage) ||
            hp < 25 || hp > 400 || damage < 25 || damage > 400)
        {
            throw new InvalidDataException($"Production combat_tuning has invalid numeric values in {path}.");
        }

        return new CombatTuningRule(hp, damage);
    }

    private static GateWaveRule ReadGateWave(GateWaveDto? dto, string path)
    {
        if (dto is null)
        {
            return GateWaveRule.Disabled;
        }

        if (dto.Enabled is null || dto.Radius is null || dto.HoldSeconds is null)
        {
            throw new InvalidDataException($"Production gate_wave is incomplete in {path}.");
        }

        var radius = dto.Radius.Value;
        var holdSeconds = dto.HoldSeconds.Value;
        if (!double.IsFinite(radius) || !double.IsFinite(holdSeconds) ||
            (dto.Enabled.Value && (radius <= 0 || holdSeconds <= 0 || holdSeconds > 30)) ||
            radius < 0 || holdSeconds < 0)
        {
            throw new InvalidDataException($"Production gate_wave has invalid numeric values in {path}.");
        }

        return dto.Enabled.Value
            ? new GateWaveRule(true, radius, holdSeconds)
            : GateWaveRule.Disabled;
    }

    private static readonly HashSet<string> BuiltInShopItemIds = new(StringComparer.Ordinal)
    {
        "I006", "I00J", "I008", "I007", "I003", "I00A", "I00G", "I00E",
        "I009", "I001", "I002", "I00C", "I00F", "I005", "I00B", "h012",
    };

    private static MechanicalRules? ReadMechanicalRules(MechanicalRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.Grenade is null || dto.PowerPlant is null || dto.NuclearPlant is null ||
            dto.BlueShield is null || dto.RedShield is null)
        {
            throw new InvalidDataException($"Production mechanical_rules is incomplete in {path}.");
        }

        var grenade = dto.Grenade;
        if (string.IsNullOrWhiteSpace(grenade.AbilityId) || grenade.CooldownSeconds is null ||
            grenade.Range is null || grenade.Radius is null || grenade.ProjectileSpeed is null ||
            grenade.Damage is null || grenade.SlowFactor is null || grenade.DurationSeconds is null ||
            grenade.HeroDurationSeconds is null || grenade.ManaBurnCap is null ||
            grenade.TargetTypes is null || grenade.TargetTypes.Count == 0 || grenade.ExcludeHeroes is null)
        {
            throw new InvalidDataException($"Production mechanical_rules.grenade is incomplete in {path}.");
        }

        var grenadeRule = new GrenadeRule(
            grenade.AbilityId,
            RequiredNumber(grenade.CooldownSeconds, "grenade.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.Range, "grenade.range", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.Radius, "grenade.radius", path, 0),
            RequiredNumber(grenade.ProjectileSpeed, "grenade.projectile_speed", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.Damage, "grenade.damage", path, 0),
            RequiredNumber(grenade.SlowFactor, "grenade.slow_factor", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.DurationSeconds, "grenade.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.HeroDurationSeconds, "grenade.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(grenade.ManaBurnCap, "grenade.mana_burn_cap", path, 0),
            grenade.TargetTypes.AsReadOnly(),
            grenade.ExcludeHeroes.Value);
        if (grenadeRule.SlowFactor > 1.0)
        {
            throw new InvalidDataException($"Production mechanical_rules.grenade.slow_factor is invalid in {path}.");
        }

        return new MechanicalRules(
            grenadeRule,
            ReadPowerAuraRule(dto.PowerPlant, "mechanical_rules.power_plant", path),
            ReadPowerAuraRule(dto.NuclearPlant, "mechanical_rules.nuclear_plant", path),
            ReadShieldGeneratorRule(dto.BlueShield, "mechanical_rules.blue_shield", path),
            ReadShieldGeneratorRule(dto.RedShield, "mechanical_rules.red_shield", path));
    }

    private static OrcRules? ReadOrcRules(OrcRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        var ward = dto.WardCast;
        if (ward is null || string.IsNullOrWhiteSpace(ward.AbilityId) ||
            ward.HexWardDurationSeconds is null || ward.HexWardDamagePerSecond is null ||
            ward.HexWardDamageRadius is null || ward.HexWardSlowRadius is null ||
            ward.HexWardSlowFactor is null || ward.HealWardDurationSeconds is null ||
            ward.HealWardRadius is null || ward.HealWardPercentPerSecond is null)
        {
            throw new InvalidDataException($"Production orc_rules.ward_cast is incomplete in {path}.");
        }

        var slowFactor = ward.HexWardSlowFactor.Value;
        if (!double.IsFinite(slowFactor) || slowFactor <= 0 || slowFactor >= 1)
        {
            throw new InvalidDataException(
                $"Production orc_rules.ward_cast.hex_ward_slow_factor is invalid in {path}.");
        }

        var healPercent = RequiredNumber(
            ward.HealWardPercentPerSecond, "orc_rules.ward_cast.heal_ward_percent_per_second", path, 0, exclusiveMin: true);
        if (healPercent > 100)
        {
            throw new InvalidDataException(
                $"Production orc_rules.ward_cast.heal_ward_percent_per_second is invalid in {path}.");
        }

        return new OrcRules(new OrcWardCastRule(
            ward.AbilityId,
            RequiredNumber(
                ward.HexWardDurationSeconds, "orc_rules.ward_cast.hex_ward_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(
                ward.HexWardDamagePerSecond, "orc_rules.ward_cast.hex_ward_damage_per_second", path, 0, exclusiveMin: true),
            RequiredNumber(
                ward.HexWardDamageRadius, "orc_rules.ward_cast.hex_ward_damage_radius", path, 0, exclusiveMin: true),
            RequiredNumber(
                ward.HexWardSlowRadius, "orc_rules.ward_cast.hex_ward_slow_radius", path, 0, exclusiveMin: true),
            slowFactor,
            RequiredNumber(
                ward.HealWardDurationSeconds, "orc_rules.ward_cast.heal_ward_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(
                ward.HealWardRadius, "orc_rules.ward_cast.heal_ward_radius", path, 0, exclusiveMin: true),
            healPercent));
    }

    private static NorthRules? ReadNorthRules(NorthRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.FrozenMushroom is null || dto.FrostLauncher is null ||
            dto.GreaterFrostLauncher is null || dto.WinterOrb is null)
        {
            throw new InvalidDataException($"Production north_rules is incomplete in {path}.");
        }

        return new NorthRules(
            ReadNorthFrozenMushroom(dto.FrozenMushroom, path),
            ReadNorthFrostArrow(dto.FrostLauncher, "north_rules.frost_launcher", path),
            ReadNorthFrostArrow(dto.GreaterFrostLauncher, "north_rules.greater_frost_launcher", path),
            ReadNorthWinterOrb(dto.WinterOrb, path));
    }

    private static NagaRules? ReadNagaRules(NagaRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.PurgeCast is null || dto.PoisonAbilityId is null ||
            dto.PoisonLevelByUnitId is null || dto.PoisonLevelByUnitId.Count == 0 ||
            dto.DeathSplits is null || dto.FishDoubleSpawnUnitIds is null ||
            dto.CoralStatue is null || dto.Pyramid is null ||
            dto.TidalGuard is null || dto.SirenOracle is null)
        {
            throw new InvalidDataException($"Production naga_rules is incomplete in {path}.");
        }

        var purge = dto.PurgeCast;
        if (string.IsNullOrWhiteSpace(purge.AbilityId))
        {
            throw new InvalidDataException($"Production naga_rules.purge_cast is incomplete in {path}.");
        }

        var purgeConfig = new NagaPurgeCastConfig(
            purge.AbilityId,
            RequiredNumber(purge.DurationSeconds, "naga_rules.purge_cast.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(purge.HeroDurationSeconds, "naga_rules.purge_cast.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequireUnitFactor(purge.MoveSpeedFactor, "naga_rules.purge_cast.move_speed_factor", path),
            RequireUnitFactor(purge.AttackSpeedFactor, "naga_rules.purge_cast.attack_speed_factor", path));

        foreach (var (unitId, level) in dto.PoisonLevelByUnitId)
        {
            if (string.IsNullOrWhiteSpace(unitId) || level < 1 || level > 10)
            {
                throw new InvalidDataException($"Production naga_rules.poison_level_by_unit_id is invalid in {path}.");
            }
        }

        var splits = new Dictionary<string, NagaDeathSplitRule>(StringComparer.Ordinal);
        foreach (var (unitId, split) in dto.DeathSplits)
        {
            if (string.IsNullOrWhiteSpace(unitId) || split is null ||
                string.IsNullOrWhiteSpace(split.ChildUnitId) || split.Count is null ||
                split.Count.Value < 1 || split.Count.Value > 10)
            {
                throw new InvalidDataException($"Production naga_rules.death_splits has invalid entry '{unitId}' in {path}.");
            }

            splits[unitId] = new NagaDeathSplitRule(unitId, split.ChildUnitId, split.Count.Value);
        }

        if (dto.FishDoubleSpawnUnitIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException($"Production naga_rules.fish_double_spawn_unit_ids is invalid in {path}.");
        }

        var coral = dto.CoralStatue;
        if (string.IsNullOrWhiteSpace(coral.BuildingId))
        {
            throw new InvalidDataException($"Production naga_rules.coral_statue is incomplete in {path}.");
        }

        var coralRule = new NagaCoralStatueRule(
            coral.BuildingId,
            RequiredNumber(coral.UnitHpRegenPerSecond, "naga_rules.coral_statue.unit_hp_regen_per_second", path, 0, exclusiveMin: true),
            RequiredNumber(coral.BuildingHpRegenPerSecond, "naga_rules.coral_statue.building_hp_regen_per_second", path, 0, exclusiveMin: true));

        var pyramid = dto.Pyramid;
        if (string.IsNullOrWhiteSpace(pyramid.BuildingId))
        {
            throw new InvalidDataException($"Production naga_rules.pyramid is incomplete in {path}.");
        }

        var pyramidRule = new NagaPyramidRule(
            pyramid.BuildingId,
            RequiredNumber(pyramid.CooldownSeconds, "naga_rules.pyramid.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(pyramid.Radius, "naga_rules.pyramid.radius", path, 0, exclusiveMin: true),
            RequiredNumber(pyramid.Damage, "naga_rules.pyramid.damage", path, 0),
            RequireUnitFactor(pyramid.MoveSpeedFactor, "naga_rules.pyramid.move_speed_factor", path),
            RequireUnitFactor(pyramid.AttackSpeedFactor, "naga_rules.pyramid.attack_speed_factor", path),
            RequiredNumber(pyramid.DurationSeconds, "naga_rules.pyramid.duration_seconds", path, 0, exclusiveMin: true));

        var tidal = dto.TidalGuard;
        if (string.IsNullOrWhiteSpace(tidal.BuildingId))
        {
            throw new InvalidDataException($"Production naga_rules.tidal_guard is incomplete in {path}.");
        }

        var tidalRule = new NagaTidalGuardRule(
            tidal.BuildingId,
            RequiredNumber(tidal.CooldownSeconds, "naga_rules.tidal_guard.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(tidal.Damage, "naga_rules.tidal_guard.damage", path, 0, exclusiveMin: true),
            RequiredNumber(tidal.SplashRadius, "naga_rules.tidal_guard.splash_radius", path, 0, exclusiveMin: true));

        var siren = dto.SirenOracle;
        if (string.IsNullOrWhiteSpace(siren.BuildingId) || siren.MaxUnitLevel is null ||
            siren.ResistUnitIds is null || siren.ImmuneAbilityIds is null || siren.ResistUnitIds.Count == 0 ||
            siren.ImmuneAbilityIds.Count == 0)
        {
            throw new InvalidDataException($"Production naga_rules.siren_oracle is incomplete in {path}.");
        }

        var resistChance = RequiredNumber(
            siren.ResistChancePercent, "naga_rules.siren_oracle.resist_chance_percent", path, 0);
        if (resistChance > 100 || siren.MaxUnitLevel.Value < 1)
        {
            throw new InvalidDataException($"Production naga_rules.siren_oracle has invalid numbers in {path}.");
        }

        var sirenRule = new NagaSirenOracleRule(
            siren.BuildingId,
            RequiredNumber(siren.CooldownSeconds, "naga_rules.siren_oracle.cooldown_seconds", path, 0, exclusiveMin: true),
            siren.MaxUnitLevel.Value,
            resistChance,
            siren.ResistUnitIds.AsReadOnly(),
            siren.ImmuneAbilityIds.AsReadOnly());

        return new NagaRules(
            purgeConfig,
            dto.PoisonAbilityId,
            new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(dto.PoisonLevelByUnitId, StringComparer.Ordinal)),
            new ReadOnlyDictionary<string, NagaDeathSplitRule>(splits),
            dto.FishDoubleSpawnUnitIds.AsReadOnly(),
            coralRule,
            pyramidRule,
            tidalRule,
            sirenRule);
    }

    private static double RequireUnitFactor(double? value, string field, string path)
    {
        var number = RequiredNumber(value, field, path, 0, exclusiveMin: true);
        if (number > 1.0)
        {
            throw new InvalidDataException($"Production {field} must be within (0, 1] in {path}.");
        }

        return number;
    }

    private static ElfRules? ReadElfRules(ElfRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.HealingWaves is null || dto.HealingWaves.Count == 0 || dto.SunStrike is null ||
            dto.GraceAura is null || dto.Sheep is null || dto.Beam is null)
        {
            throw new InvalidDataException($"Production elf_rules is incomplete in {path}.");
        }

        var waves = new List<ElfHealingWaveRule>();
        var seenWaves = new HashSet<string>(StringComparer.Ordinal);
        foreach (var wave in dto.HealingWaves)
        {
            if (string.IsNullOrWhiteSpace(wave.AbilityId) || !seenWaves.Add(wave.AbilityId) ||
                wave.HealAmount is null || wave.MaxTargets is null ||
                wave.ReductionPerBounce is null || wave.BounceRadius is null)
            {
                throw new InvalidDataException(
                    $"Production elf_rules.healing_waves has an incomplete or duplicate entry in {path}.");
            }

            if (wave.MaxTargets.Value < 1 || wave.MaxTargets.Value > 50)
            {
                throw new InvalidDataException(
                    $"Production elf_rules.healing_waves has invalid max_targets in {path}.");
            }

            var reduction = RequiredNumber(
                wave.ReductionPerBounce, "elf_rules.healing_waves.reduction_per_bounce", path, 0);
            if (reduction >= 1)
            {
                throw new InvalidDataException(
                    $"Production elf_rules.healing_waves has invalid reduction_per_bounce in {path}.");
            }

            waves.Add(new ElfHealingWaveRule(
                wave.AbilityId,
                RequiredNumber(wave.HealAmount, "elf_rules.healing_waves.heal_amount", path, 0, exclusiveMin: true),
                wave.MaxTargets.Value,
                reduction,
                RequiredNumber(wave.BounceRadius, "elf_rules.healing_waves.bounce_radius", path, 0, exclusiveMin: true)));
        }

        var strike = dto.SunStrike;
        if (string.IsNullOrWhiteSpace(strike.AbilityId) || strike.Radius is null || strike.MaxTargets is null ||
            strike.Damage is null || strike.StunSeconds is null || strike.HeroStunSeconds is null)
        {
            throw new InvalidDataException($"Production elf_rules.sun_strike is incomplete in {path}.");
        }

        if (strike.MaxTargets.Value < 1 || strike.MaxTargets.Value > 50)
        {
            throw new InvalidDataException($"Production elf_rules.sun_strike has invalid max_targets in {path}.");
        }

        var strikeStun = RequiredNumber(strike.StunSeconds, "elf_rules.sun_strike.stun_seconds", path, 0, exclusiveMin: true);
        var strikeHeroStun = RequiredNumber(
            strike.HeroStunSeconds, "elf_rules.sun_strike.hero_stun_seconds", path, 0, exclusiveMin: true);
        if (strikeHeroStun > strikeStun)
        {
            throw new InvalidDataException(
                $"Production elf_rules.sun_strike has hero_stun_seconds above stun_seconds in {path}.");
        }

        var sunStrike = new ElfSunStrikeRule(
            strike.AbilityId,
            RequiredNumber(strike.Radius, "elf_rules.sun_strike.radius", path, 0, exclusiveMin: true),
            strike.MaxTargets.Value,
            RequiredNumber(strike.Damage, "elf_rules.sun_strike.damage", path, 0),
            strikeStun,
            strikeHeroStun);

        var grace = dto.GraceAura;
        if (string.IsNullOrWhiteSpace(grace.BuildingId) || grace.ChancePercent is null ||
            grace.DelaySeconds is null || grace.MaxRolls is null || grace.ExcludedAbilityIds is null)
        {
            throw new InvalidDataException($"Production elf_rules.grace_aura is incomplete in {path}.");
        }

        if (grace.MaxRolls.Value < 1 || grace.MaxRolls.Value > 10)
        {
            throw new InvalidDataException($"Production elf_rules.grace_aura has invalid max_rolls in {path}.");
        }

        var graceChance = RequiredNumber(
            grace.ChancePercent, "elf_rules.grace_aura.chance_percent", path, 0, exclusiveMin: true);
        if (graceChance > 100)
        {
            throw new InvalidDataException($"Production elf_rules.grace_aura has invalid chance_percent in {path}.");
        }

        var graceAura = new ElfGraceAuraRule(
            grace.BuildingId,
            graceChance,
            RequiredNumber(grace.DelaySeconds, "elf_rules.grace_aura.delay_seconds", path, 0, exclusiveMin: true),
            grace.MaxRolls.Value,
            grace.ExcludedAbilityIds.AsReadOnly());

        var sheep = dto.Sheep;
        if (string.IsNullOrWhiteSpace(sheep.BuildingId) || string.IsNullOrWhiteSpace(sheep.AbilityId) ||
            sheep.CooldownSeconds is null || sheep.DurationSeconds is null || sheep.ResistChancePercent is null ||
            sheep.ResistUnitIds is null || sheep.ImmuneAbilityIds is null)
        {
            throw new InvalidDataException($"Production elf_rules.sheep is incomplete in {path}.");
        }

        var resistChance = RequiredNumber(
            sheep.ResistChancePercent, "elf_rules.sheep.resist_chance_percent", path, 0);
        if (resistChance > 100)
        {
            throw new InvalidDataException($"Production elf_rules.sheep has invalid resist_chance_percent in {path}.");
        }

        var sheepRule = new ElfSheepRule(
            sheep.BuildingId,
            sheep.AbilityId,
            RequiredNumber(sheep.CooldownSeconds, "elf_rules.sheep.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(sheep.DurationSeconds, "elf_rules.sheep.duration_seconds", path, 0, exclusiveMin: true),
            resistChance,
            sheep.ResistUnitIds.AsReadOnly(),
            sheep.ImmuneAbilityIds.AsReadOnly());

        var beam = dto.Beam;
        if (string.IsNullOrWhiteSpace(beam.BuildingId) || string.IsNullOrWhiteSpace(beam.AbilityId) ||
            beam.CooldownSeconds is null || beam.Damage is null)
        {
            throw new InvalidDataException($"Production elf_rules.beam is incomplete in {path}.");
        }

        var beamRule = new ElfBeamRule(
            beam.BuildingId,
            beam.AbilityId,
            RequiredNumber(beam.CooldownSeconds, "elf_rules.beam.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(beam.Damage, "elf_rules.beam.damage", path, 0));

        return new ElfRules(waves.AsReadOnly(), sunStrike, graceAura, sheepRule, beamRule);
    }

    private static NorthFrozenMushroomRule ReadNorthFrozenMushroom(NorthFrozenMushroomDto dto, string path)
    {
        if (string.IsNullOrWhiteSpace(dto.BuildingId) || string.IsNullOrWhiteSpace(dto.AbilityId) ||
            dto.CooldownSeconds is null || dto.Damage is null || dto.StunSeconds is null ||
            dto.HeroStunSeconds is null)
        {
            throw new InvalidDataException($"Production north_rules.frozen_mushroom is incomplete in {path}.");
        }

        var stun = RequiredNumber(dto.StunSeconds, "north_rules.frozen_mushroom.stun_seconds", path, 0, exclusiveMin: true);
        var heroStun = RequiredNumber(dto.HeroStunSeconds, "north_rules.frozen_mushroom.hero_stun_seconds", path, 0, exclusiveMin: true);
        if (heroStun > stun)
        {
            throw new InvalidDataException(
                $"Production north_rules.frozen_mushroom has hero_stun_seconds above stun_seconds in {path}.");
        }

        return new NorthFrozenMushroomRule(
            dto.BuildingId,
            dto.AbilityId,
            RequiredNumber(dto.CooldownSeconds, "north_rules.frozen_mushroom.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Damage, "north_rules.frozen_mushroom.damage", path, 0),
            stun,
            heroStun);
    }

    private static NorthFrostArrowRule ReadNorthFrostArrow(NorthFrostArrowDto dto, string ruleName, string path)
    {
        if (string.IsNullOrWhiteSpace(dto.BuildingId) || string.IsNullOrWhiteSpace(dto.AbilityId) ||
            dto.CooldownSeconds is null || dto.Damage is null || dto.FreezeSeconds is null ||
            dto.SplashRadius is null || dto.SplashDamage is null ||
            dto.SplashFreezeSeconds is null || dto.SplashFreezeHeroSeconds is null)
        {
            throw new InvalidDataException($"Production {ruleName} is incomplete in {path}.");
        }

        var splashFreeze = RequiredNumber(dto.SplashFreezeSeconds, ruleName + ".splash_freeze_seconds", path, 0);
        var splashHero = RequiredNumber(dto.SplashFreezeHeroSeconds, ruleName + ".splash_freeze_hero_seconds", path, 0);
        if (splashHero > splashFreeze)
        {
            throw new InvalidDataException(
                $"Production {ruleName} has splash_freeze_hero_seconds above splash_freeze_seconds in {path}.");
        }

        return new NorthFrostArrowRule(
            dto.BuildingId,
            dto.AbilityId,
            RequiredNumber(dto.CooldownSeconds, ruleName + ".cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Damage, ruleName + ".damage", path, 0),
            RequiredNumber(dto.FreezeSeconds, ruleName + ".freeze_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.SplashRadius, ruleName + ".splash_radius", path, 0),
            RequiredNumber(dto.SplashDamage, ruleName + ".splash_damage", path, 0),
            splashFreeze,
            splashHero);
    }

    private static NorthWinterOrbRule ReadNorthWinterOrb(NorthWinterOrbDto dto, string path)
    {
        if (string.IsNullOrWhiteSpace(dto.BuildingId) || string.IsNullOrWhiteSpace(dto.AbilityId) ||
            dto.CooldownSeconds is null || dto.OrbCount is null || dto.OrbSpeed is null ||
            dto.OrbSpreadDegrees is null || dto.OrbDamagePerPulse is null ||
            dto.OrbDamageIntervalSeconds is null || dto.OrbDamageRadius is null ||
            dto.OrbSlowRadius is null || dto.OrbSlowFactor is null ||
            dto.OrbPulseIntervalSeconds is null || dto.OrbAirDamage is null ||
            dto.OrbAirStunSeconds is null || dto.OrbAirHeroStunSeconds is null ||
            dto.OrbGroundStunSeconds is null || dto.OrbGroundRootSeconds is null ||
            dto.OrbGroundRootHeroSeconds is null || dto.OrbGroundDamagePerSecond is null)
        {
            throw new InvalidDataException($"Production north_rules.winter_orb is incomplete in {path}.");
        }

        if (dto.OrbCount.Value < 1 || dto.OrbCount.Value > 10)
        {
            throw new InvalidDataException($"Production north_rules.winter_orb.has invalid orb_count in {path}.");
        }

        var slowFactor = RequiredNumber(dto.OrbSlowFactor, "north_rules.winter_orb.orb_slow_factor", path, 0, exclusiveMin: true);
        if (slowFactor >= 1)
        {
            throw new InvalidDataException($"Production north_rules.winter_orb.orb_slow_factor is invalid in {path}.");
        }

        var spread = RequiredNumber(dto.OrbSpreadDegrees, "north_rules.winter_orb.orb_spread_degrees", path, 0);
        if (spread > 180)
        {
            throw new InvalidDataException($"Production north_rules.winter_orb.orb_spread_degrees is invalid in {path}.");
        }

        var airStun = RequiredNumber(dto.OrbAirStunSeconds, "north_rules.winter_orb.orb_air_stun_seconds", path, 0, exclusiveMin: true);
        var airHeroStun = RequiredNumber(dto.OrbAirHeroStunSeconds, "north_rules.winter_orb.orb_air_hero_stun_seconds", path, 0, exclusiveMin: true);
        if (airHeroStun > airStun)
        {
            throw new InvalidDataException(
                $"Production north_rules.winter_orb has orb_air_hero_stun_seconds above orb_air_stun_seconds in {path}.");
        }

        var groundRoot = RequiredNumber(dto.OrbGroundRootSeconds, "north_rules.winter_orb.orb_ground_root_seconds", path, 0, exclusiveMin: true);
        var groundHeroRoot = RequiredNumber(dto.OrbGroundRootHeroSeconds, "north_rules.winter_orb.orb_ground_root_hero_seconds", path, 0, exclusiveMin: true);
        if (groundHeroRoot > groundRoot)
        {
            throw new InvalidDataException(
                $"Production north_rules.winter_orb has orb_ground_root_hero_seconds above orb_ground_root_seconds in {path}.");
        }

        return new NorthWinterOrbRule(
            dto.BuildingId,
            dto.AbilityId,
            RequiredNumber(dto.CooldownSeconds, "north_rules.winter_orb.cooldown_seconds", path, 0, exclusiveMin: true),
            dto.OrbCount.Value,
            RequiredNumber(dto.OrbSpeed, "north_rules.winter_orb.orb_speed", path, 0, exclusiveMin: true),
            spread,
            RequiredNumber(dto.OrbDamagePerPulse, "north_rules.winter_orb.orb_damage_per_pulse", path, 0),
            RequiredNumber(dto.OrbDamageIntervalSeconds, "north_rules.winter_orb.orb_damage_interval_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.OrbDamageRadius, "north_rules.winter_orb.orb_damage_radius", path, 0, exclusiveMin: true),
            RequiredNumber(dto.OrbSlowRadius, "north_rules.winter_orb.orb_slow_radius", path, 0, exclusiveMin: true),
            slowFactor,
            RequiredNumber(dto.OrbPulseIntervalSeconds, "north_rules.winter_orb.orb_pulse_interval_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.OrbAirDamage, "north_rules.winter_orb.orb_air_damage", path, 0),
            airStun,
            airHeroStun,
            RequiredNumber(dto.OrbGroundStunSeconds, "north_rules.winter_orb.orb_ground_stun_seconds", path, 0),
            groundRoot,
            groundHeroRoot,
            RequiredNumber(dto.OrbGroundDamagePerSecond, "north_rules.winter_orb.orb_ground_damage_per_second", path, 0));
    }

    private static PowerAuraRule ReadPowerAuraRule(PowerAuraDto? dto, string context, string path)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.BuildingId))
        {
            throw new InvalidDataException($"Production {context} is incomplete in {path}.");
        }

        var cleanseChance = RequiredNumber(
            dto.CleanseChancePercent, context + ".cleanse_chance_percent", path, 0);
        if (cleanseChance > 100)
        {
            throw new InvalidDataException($"Production {context}.cleanse_chance_percent is invalid in {path}.");
        }

        return new PowerAuraRule(
            dto.BuildingId,
            RequiredNumber(dto.AuraRadius, context + ".aura_radius", path, 0, exclusiveMin: true),
            RequiredNumber(dto.BuildingArmorBonus, context + ".building_armor_bonus", path, 0),
            RequiredNumber(dto.BuildingManaRegenBonus, context + ".building_mana_regen_bonus", path, 0),
            RequiredNumber(dto.TowerDamageBonus, context + ".tower_damage_bonus", path, 0),
            RequiredNumber(dto.SpawnHpBonus, context + ".spawn_hp_bonus", path, 0),
            RequiredNumber(dto.SpawnArmorBonus, context + ".spawn_armor_bonus", path, 0),
            RequiredNumber(dto.SpawnDamageBonus, context + ".spawn_damage_bonus", path, 0),
            RequiredNumber(dto.SpawnAttackSpeedBonus, context + ".spawn_attack_speed_bonus", path, 0),
            RequiredNumber(dto.CleanseIntervalSeconds, context + ".cleanse_interval_seconds", path, 0),
            RequiredNumber(dto.CleanseRadius, context + ".cleanse_radius", path, 0),
            cleanseChance,
            RequiredNumber(dto.ReactorRadius, context + ".reactor_radius", path, 0),
            RequiredNumber(dto.ReactorRegenPerSecond, context + ".reactor_regen_per_second", path, 0),
            RequiredNumber(dto.TechnicianIntervalSeconds, context + ".technician_interval_seconds", path, 0),
            RequiredNumber(dto.TechnicianDurationSeconds, context + ".technician_duration_seconds", path, 0),
            RequiredNumber(dto.TechnicianRadius, context + ".technician_radius", path, 0),
            RequiredNumber(dto.TechnicianRegenPerSecond, context + ".technician_regen_per_second", path, 0));
    }

    private static ShieldGeneratorRule ReadShieldGeneratorRule(ShieldGeneratorDto? dto, string context, string path)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.BuildingId) || dto.Hits is null)
        {
            throw new InvalidDataException($"Production {context} is incomplete in {path}.");
        }

        if (dto.Hits < 1)
        {
            throw new InvalidDataException($"Production {context}.hits is invalid in {path}.");
        }

        return new ShieldGeneratorRule(
            dto.BuildingId,
            RequiredNumber(dto.CooldownSeconds, context + ".cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.ArmorBonus, context + ".armor_bonus", path, 0),
            dto.Hits.Value,
            RequiredNumber(dto.FirstHitHeal, context + ".first_hit_heal", path, 0),
            RequiredNumber(dto.FirstHitMana, context + ".first_hit_mana", path, 0),
            RequiredNumber(dto.FirstHitMaxHpBonus, context + ".first_hit_max_hp_bonus", path, 0));
    }

    private static IReadOnlyList<ExclusiveShopItemRule> ReadExclusiveShopItems(
        List<ExclusiveShopItemDto>? dtos,
        string path)
    {
        if (dtos is null || dtos.Count == 0)
        {
            return Array.Empty<ExclusiveShopItemRule>();
        }

        var result = new List<ExclusiveShopItemRule>(dtos.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dto in dtos)
        {
            if (dto is null || string.IsNullOrWhiteSpace(dto.Id) ||
                string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Description) ||
                dto.GoldCost is null || dto.LumberCost is null || dto.StockCapacity is null ||
                dto.FirstAvailableSeconds is null || dto.RefillSeconds is null ||
                string.IsNullOrWhiteSpace(dto.Effect) || dto.DurationSeconds is null || dto.Value is null)
            {
                throw new InvalidDataException($"Production exclusive_shop_items entry is incomplete in {path}.");
            }

            if (!seen.Add(dto.Id) || BuiltInShopItemIds.Contains(dto.Id))
            {
                throw new InvalidDataException(
                    $"Production exclusive shop item '{dto.Id}' duplicates another shop or building id in {path}.");
            }

            if (dto.GoldCost < 0 || dto.LumberCost < 0 || dto.StockCapacity < 1 ||
                dto.FirstAvailableSeconds < 0 || dto.RefillSeconds <= 0 || dto.Value <= 0 ||
                dto.Effect is not ("attack_speed" or "shield"))
            {
                throw new InvalidDataException(
                    $"Production exclusive shop item '{dto.Id}' has invalid values in {path}.");
            }

            if (dto.Effect == "attack_speed" && dto.DurationSeconds <= 0)
            {
                throw new InvalidDataException(
                    $"Production exclusive shop item '{dto.Id}' needs positive duration_seconds in {path}.");
            }

            if (dto.DurationSeconds < 0)
            {
                throw new InvalidDataException(
                    $"Production exclusive shop item '{dto.Id}' has invalid duration_seconds in {path}.");
            }

            result.Add(new ExclusiveShopItemRule(
                dto.Id,
                dto.Name,
                dto.Description,
                dto.GoldCost.Value,
                dto.LumberCost.Value,
                dto.StockCapacity.Value,
                dto.FirstAvailableSeconds.Value,
                dto.RefillSeconds.Value,
                dto.Effect,
                dto.DurationSeconds.Value,
                dto.Value.Value));
        }

        return result.AsReadOnly();
    }

    private static double RequiredNumber(
        double? value,
        string field,
        string path,
        double minimum,
        bool exclusiveMin = false)
    {
        if (value is null || !double.IsFinite(value.Value) ||
            (exclusiveMin ? value.Value <= minimum : value.Value < minimum))
        {
            throw new InvalidDataException($"Production {field} is missing or invalid in {path}.");
        }

        return value.Value;
    }

    private static TechRules ReadTechnology(TechnologyDto dto, string path)
    {
        if (dto.StartingLevelWhenEnabled is null || dto.Chain is null || dto.Chain.Count == 0)
        {
            throw new InvalidDataException($"Production technology rules are incomplete in {path}.");
        }

        var steps = new List<TechChainStep>();
        foreach (var item in dto.Chain)
        {
            if (item is null || item.BuildingId is null || item.Name is null ||
                item.GoldCost is null || item.LumberCost is null || item.BuildTimeSeconds is null ||
                item.MaxHp is null || item.GrantsTechLevel is null)
            {
                throw new InvalidDataException($"Production technology chain entry is incomplete in {path}.");
            }

            if (item.GoldCost < 0 || item.LumberCost < 0 || item.BuildTimeSeconds <= 0 ||
                item.MaxHp <= 0 || item.GrantsTechLevel < 0 || item.GrantsTechLevel > 3)
            {
                throw new InvalidDataException(
                    $"Production technology chain entry '{item.BuildingId}' has invalid numeric values.");
            }

            steps.Add(new TechChainStep(
                item.BuildingId,
                item.Name,
                item.PreviousBuildingId,
                item.GoldCost.Value,
                item.LumberCost.Value,
                item.BuildTimeSeconds.Value,
                item.MaxHp.Value,
                item.GrantsTechLevel.Value));
        }

        if (steps.Select(step => step.BuildingId).Distinct(StringComparer.Ordinal).Count() != steps.Count)
        {
            throw new InvalidDataException("Production technology chain has duplicate building ids.");
        }

        for (var index = 0; index < steps.Count; index++)
        {
            if (steps[index].PreviousBuildingId != (index == 0 ? null : steps[index - 1].BuildingId))
            {
                throw new InvalidDataException("Production technology chain must be one continuous path.");
            }
        }

        return new TechRules(dto.StartingLevelWhenEnabled.Value, steps.AsReadOnly());
    }

    private static PlacementZoneConfig ReadPlacementZone(
        PlacementZoneDto zone,
        string name,
        string path)
    {
        if (zone.X is null || zone.Y is null || zone.Width is null || zone.Height is null)
        {
            throw new InvalidDataException(
                $"Slice preset building_placement.{name} is incomplete in {path}.");
        }

        return new PlacementZoneConfig(
            zone.X.Value,
            zone.Y.Value,
            zone.Width.Value,
            zone.Height.Value);
    }

    internal static void ValidateSlice(
        SliceConfig slice,
        IReadOnlyDictionary<string, BuildingDefinition> buildings,
        IReadOnlyDictionary<string, UnitDefinition> units)
    {
        var placement = slice.BuildingPlacement;
        if (placement is null ||
            !IsFinitePositive(placement.Width) ||
            !IsFinitePositive(placement.Height) ||
            !IsUsablePlacementZone(placement.PlayerTop, placement) ||
            !IsUsablePlacementZone(placement.PlayerBottom, placement) ||
            !IsUsablePlacementZone(placement.EnemyTop, placement) ||
            !IsUsablePlacementZone(placement.EnemyBottom, placement))
        {
            throw new InvalidDataException(
                "Slice preset building_placement must contain finite positive footprint and zone dimensions " +
                "large enough for the footprint.");
        }

        if (slice.BuildingSlots <= 0 ||
            slice.IncomeIntervalSeconds <= 0 ||
            slice.BaseIncomeRate < 0 ||
            slice.FirstAiActionDelaySeconds < 0 ||
            slice.AiDecisionIntervalSeconds <= 0 ||
            slice.Castle.MaxHp <= 0 ||
            slice.Castle.HpRegenPerSecond < 0 ||
            slice.Castle.InvulnerableSeconds < 0 ||
            !double.IsFinite(slice.LaneEconomy.ClaimCenterX) ||
            !double.IsFinite(slice.LaneEconomy.ClaimHalfWidth) ||
            slice.LaneEconomy.ClaimHalfWidth <= 0 ||
            !double.IsFinite(slice.LaneEconomy.DominanceIncomeBonus) ||
            slice.LaneEconomy.DominanceIncomeBonus < 0)
        {
            throw new InvalidDataException("Slice preset contains invalid numeric settings.");
        }

        if (slice.AbilityRules is null || slice.AbilityRules.Count == 0 ||
            slice.AbilityRules.Values.Any(rule => rule is null || !IsValidPresetRule(rule)))
        {
            throw new InvalidDataException("Slice preset contains invalid ability_rules.");
        }

        if (slice.Buildings.Count == 0 ||
            slice.Buildings.Distinct(StringComparer.Ordinal).Count() != slice.Buildings.Count)
        {
            throw new InvalidDataException("Slice preset building list is empty or has duplicates.");
        }

        var allowed = new HashSet<string>(slice.Buildings, StringComparer.Ordinal);
        foreach (var (id, seconds) in slice.TechModeSpawnIntervalSecondsByBuildingId)
        {
            if (!allowed.Contains(id))
            {
                throw new InvalidDataException($"Tech mode spawn interval '{id}' is outside the slice.");
            }

            if (!double.IsFinite(seconds) || seconds <= 0)
            {
                throw new InvalidDataException($"Tech mode spawn interval '{id}' must be positive.");
            }
        }

        foreach (var id in slice.TechModeBuildingOverrides.Keys)
        {
            if (!allowed.Contains(id))
            {
                throw new InvalidDataException($"Tech mode building override '{id}' is outside the slice.");
            }
        }

        foreach (var id in slice.Buildings)
        {
            if (!buildings.TryGetValue(id, out var building))
            {
                throw new InvalidDataException($"Slice building '{id}' does not exist.");
            }

            if (!string.Equals(building.Race, slice.PlayerRace, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Slice building '{id}' is not of race '{slice.PlayerRace}'.");
            }

            if (!slice.IsProduction &&
                (building.SpawnUnitId is null || !units.ContainsKey(building.SpawnUnitId)))
            {
                throw new InvalidDataException($"Slice building '{id}' has no valid spawn unit.");
            }

            if (building.SpawnUnitId is not null && !units.ContainsKey(building.SpawnUnitId))
            {
                throw new InvalidDataException($"Building '{id}' references a missing spawn unit.");
            }

            if (building.PreviousBuildingId is not null &&
                !allowed.Contains(building.PreviousBuildingId))
            {
                throw new InvalidDataException(
                    $"Slice building '{id}' upgrades from a building outside the slice.");
            }

            if (slice.ProductionRules is { } productionRules)
            {
                if (!productionRules.IncomeFactorByBuildingId.ContainsKey(id) ||
                    !productionRules.LumberRefundFactorByBuildingId.ContainsKey(id) ||
                    !productionRules.BuildingCombat.ContainsKey(id))
                {
                    throw new InvalidDataException(
                        $"Production config lacks explicit income/lumber factors for '{id}'.");
                }
            }
            else if (!slice.IncomeFactorByKind.ContainsKey(building.Kind) ||
                     !slice.LumberRefundFactorByKind.ContainsKey(building.Kind))
            {
                throw new InvalidDataException(
                    $"Slice config lacks income/lumber factors for kind '{building.Kind}'.");
            }

            if (building.SpawnUnitId is not null &&
                !units[building.SpawnUnitId].Race.Equals(slice.PlayerRace, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Slice unit '{building.SpawnUnitId}' is not of the player race.");
            }
        }

        var ai = slice.AiEconomy;
        if (ai.OpeningBuildPool.Count == 0 ||
            ai.GrowthUpgradeIds.Count == 0 ||
            ai.LateUpgradeIds.Count == 0)
        {
            throw new InvalidDataException("AI economy config has an empty build pool or upgrade list.");
        }

        if (ai.OpeningBuildPool.Distinct(StringComparer.Ordinal).Count() != ai.OpeningBuildPool.Count ||
            ai.GrowthUpgradeIds.Distinct(StringComparer.Ordinal).Count() != ai.GrowthUpgradeIds.Count ||
            ai.LateUpgradeIds.Distinct(StringComparer.Ordinal).Count() != ai.LateUpgradeIds.Count)
        {
            throw new InvalidDataException("AI economy config contains duplicate building ids.");
        }

        foreach (var id in ai.OpeningBuildPool)
        {
            if (!allowed.Contains(id))
            {
                throw new InvalidDataException($"AI opening pool contains building '{id}' outside the slice.");
            }

            if (buildings[id].PreviousBuildingId is not null)
            {
                throw new InvalidDataException(
                    $"AI opening pool building '{id}' must be a non-upgrade building.");
            }
        }

        var growthIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ai.GrowthUpgradeIds)
        {
            if (!allowed.Contains(id) || buildings[id].PreviousBuildingId is null)
            {
                throw new InvalidDataException(
                    $"AI growth upgrade '{id}' must be an upgrade inside the slice.");
            }

            if (!ai.OpeningBuildPool.Contains(buildings[id].PreviousBuildingId!, StringComparer.Ordinal))
            {
                throw new InvalidDataException(
                    $"AI growth upgrade '{id}' must come from an opening-pool building.");
            }

            growthIds.Add(id);
        }

        foreach (var id in ai.LateUpgradeIds)
        {
            if (!allowed.Contains(id) || buildings[id].PreviousBuildingId is null)
            {
                throw new InvalidDataException(
                    $"AI late upgrade '{id}' must be an upgrade inside the slice.");
            }

            if (!growthIds.Contains(buildings[id].PreviousBuildingId!))
            {
                throw new InvalidDataException(
                    $"AI late upgrade '{id}' must come from a growth upgrade.");
            }

            if (growthIds.Contains(id) || ai.OpeningBuildPool.Contains(id, StringComparer.Ordinal))
            {
                throw new InvalidDataException($"AI upgrade '{id}' is listed in more than one stage.");
            }
        }

        foreach (var id in ai.GrowthUpgradeIds.Concat(ai.LateUpgradeIds))
        {
            if (buildings[id].GoldCost < 0)
            {
                throw new InvalidDataException("AI economy upgrade costs must not be negative.");
            }
        }

        foreach (var id in slice.LumberRefundExemptBuildingIds)
        {
            if (!allowed.Contains(id))
            {
                throw new InvalidDataException($"Lumber refund exemption '{id}' is outside the slice.");
            }
        }

        if (slice.AiPlan is { } aiPlan)
        {
            if (!allowed.Contains(aiPlan.FallbackRootId) ||
                buildings[aiPlan.FallbackRootId].PreviousBuildingId is not null)
            {
                throw new InvalidDataException(
                    $"AI fallback root '{aiPlan.FallbackRootId}' must be a root building inside the slice.");
            }

            foreach (var id in aiPlan.RootPlan)
            {
                if (!allowed.Contains(id) || buildings[id].PreviousBuildingId is not null)
                {
                    throw new InvalidDataException(
                        $"AI root plan entry '{id}' must be a root building inside the slice.");
                }
            }
        }

        if (slice.ProductionRules is { MechanicalRules: { } mechanicalRules } mechanicalProduction)
        {
            foreach (var buildingId in new[]
                     {
                         mechanicalRules.PowerPlant.BuildingId,
                         mechanicalRules.NuclearPlant.BuildingId,
                         mechanicalRules.BlueShield.BuildingId,
                         mechanicalRules.RedShield.BuildingId,
                     })
            {
                if (!allowed.Contains(buildingId))
                {
                    throw new InvalidDataException(
                        $"Mechanical rules reference building '{buildingId}' outside the slice.");
                }
            }

            foreach (var item in mechanicalProduction.ExclusiveShopItems)
            {
                if (allowed.Contains(item.Id))
                {
                    throw new InvalidDataException(
                        $"Exclusive shop item '{item.Id}' conflicts with a building id in the slice.");
                }
            }
        }

if (slice.ProductionRules is { NorthRules: { } northRules })
        {
            foreach (var buildingId in new[]
                     {
                         northRules.FrozenMushroom.BuildingId,
                         northRules.FrostLauncher.BuildingId,
                         northRules.GreaterFrostLauncher.BuildingId,
                         northRules.WinterOrb.BuildingId,
                     })
            {
                if (!allowed.Contains(buildingId))
                {
                    throw new InvalidDataException(
                        $"North rules reference building '{buildingId}' outside the slice.");
                }
            }
        }

        // Building upgrades must form acyclic chains inside the selected set.
        foreach (var start in slice.Buildings)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var current = start;
            while (current is not null)
            {
                if (!seen.Add(current))
                {
                    throw new InvalidDataException($"Slice building upgrade chain cycles at '{current}'.");
                }

                current = buildings[current].PreviousBuildingId;
            }
        }
    }

    private static bool IsFinitePositive(double value) =>
        double.IsFinite(value) && value > 0;

    private static bool IsUsablePlacementZone(
        PlacementZoneConfig? zone,
        BuildingPlacementConfig placement) =>
        zone is not null &&
        double.IsFinite(zone.X) &&
        double.IsFinite(zone.Y) &&
        IsFinitePositive(zone.Width) &&
        IsFinitePositive(zone.Height) &&
        zone.Width >= placement.Width &&
        zone.Height >= placement.Height;

    private static bool IsValidPresetRule(AbilityRuleConfig rule) =>
        IsOptionalUnitFactor(rule.MoveSpeedFactor) &&
        IsOptionalUnitFactor(rule.SpellDamageFactor) &&
        IsOptionalUnitFactor(rule.DurationFactor) &&
        IsOptionalUnitFactor(rule.SlowFactor) &&
        IsOptionalPresetFactor(rule.CapFactor, 10.0) &&
        IsOptionalPresetFactor(rule.ChancePercent, 100.0) &&
        (rule.TargetMode is null || rule.TargetMode == "attack_target") &&
        (rule.MissileSpeed is null || (double.IsFinite(rule.MissileSpeed.Value) && rule.MissileSpeed.Value > 0));

    private static bool IsOptionalUnitFactor(double? value) =>
        value is null || (double.IsFinite(value.Value) && value.Value > 0 && value.Value <= 1);

    private static bool IsOptionalPresetFactor(double? value, double maximum) =>
        value is null || (double.IsFinite(value.Value) && value.Value > 0 && value.Value <= maximum);

    internal static T ReadDocument<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Required data file not found: {path}", path);
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, JsonOptions)
                ?? throw new InvalidDataException($"Data file is empty: {path}");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid JSON in {path}: {exception.Message}", exception);
        }
    }

    private static AttackType ParseAttackType(string? value, string context) =>
        ParseEnum<AttackType>(value, context);

    private static ArmorType ParseArmorType(string? value, string context) =>
        ParseEnum<ArmorType>(value, context);

    private static TEnum ParseEnum<TEnum>(string? value, string context)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) ||
            !Enum.IsDefined(parsed))
        {
            throw new InvalidDataException($"Unknown {typeof(TEnum).Name} '{value}' ({context}).");
        }

        return parsed;
    }

    internal static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class BuildingsDocument
    {
        public List<BuildingDto> Records { get; set; } = new();
    }

    private sealed class BuildingDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Race { get; set; }
        public string? Kind { get; set; }
        public CostDto? Cost { get; set; }
        public double? BuildTimeSeconds { get; set; }
        public int? Hp { get; set; }
        public int? Armor { get; set; }
        public string? ArmorType { get; set; }
        public string? Hotkey { get; set; }
        public List<RequirementDto>? Requirements { get; set; }
        public bool? IsPFlagged { get; set; }
        public string? Ubertip { get; set; }
        public string? PreviousBuildingId { get; set; }
        public string? SpawnUnitId { get; set; }
    }

    private sealed class RequirementDto
    {
        public string? UpgradeId { get; set; }
        public int? Count { get; set; }
    }

    private sealed class CostDto
    {
        public int? Gold { get; set; }
        public int? Lumber { get; set; }
    }

    private sealed class UnitsDocument
    {
        public List<UnitDto> Records { get; set; } = new();
    }

    private sealed class UnitDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Race { get; set; }
        public int? Hp { get; set; }
        public int? Armor { get; set; }
        public string? ArmorType { get; set; }
        public List<AttackDto>? Attacks { get; set; }
        public List<string>? TypeTags { get; set; }
        public string? MoveType { get; set; }
        public string? TargetType { get; set; }
        public bool? IsFlying { get; set; }
        public int? WeaponsEnabled { get; set; }
        public List<string>? Abilities { get; set; }
        public ManaDto? Mana { get; set; }
        public double? MoveSpeed { get; set; }
        public double? SpawnIntervalSeconds { get; set; }
        public int? Level { get; set; }
        public BountyDto? Bounty { get; set; }
        public double? HpRegen { get; set; }
    }

    private sealed class ManaDto
    {
        public int? Max { get; set; }
        public int? Start { get; set; }
        public double? Regen { get; set; }
    }

    private sealed class AttackDto
    {
        public string? Type { get; set; }
        public DamageDto? Damage { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Range { get; set; }
        public double? MinRange { get; set; }
        public List<string>? Targets { get; set; }
        public string? WeaponKind { get; set; }
        public List<string>? SplashTargets { get; set; }
        public double? FullDamageArea { get; set; }
        public double? HalfDamageArea { get; set; }
        public double? QuarterDamageArea { get; set; }
        public double? HalfDamageFactor { get; set; }
        public double? QuarterDamageFactor { get; set; }
        public int? TargetCount { get; set; }
        public double? DamageLoss { get; set; }
        public double? SpillDistance { get; set; }
        public double? SpillRadius { get; set; }
    }

    internal sealed class AbilitiesDocument
    {
        public string? Schema { get; set; }
        public List<AbilityDto> Records { get; set; } = new();
    }

    internal sealed class AbilityDto
    {
        public string Id { get; set; } = string.Empty;
        public string? Code { get; set; }
        public List<string>? ReferencedByUnits { get; set; }
        public List<string>? ReferencedByAbilities { get; set; }
        public List<AbilityLevelDto>? Levels { get; set; }
    }

    internal sealed class AbilityLevelDto
    {
        public List<string>? Targets { get; set; }
        public double? Duration { get; set; }
        public double? HeroDuration { get; set; }
        public double? Cooldown { get; set; }
        public double? ManaCost { get; set; }
        public double? Area { get; set; }
        public double? Range { get; set; }
        public string? UnitId { get; set; }
        public string? BuffId { get; set; }
        public string? EffectId { get; set; }
        public Dictionary<string, JsonElement>? Data { get; set; }
    }

    private sealed class DamageDto
    {
        public int? Dice { get; set; }
        public int? Sides { get; set; }
        public int? Plus { get; set; }
    }

    private sealed class BountyDto
    {
        public int? Dice { get; set; }
        public int? Sides { get; set; }
        public int? Plus { get; set; }
    }

    private sealed class DamageDocument
    {
        public List<string>? Attacks { get; set; }
        public List<string>? Armors { get; set; }
        public List<List<double>>? Multipliers { get; set; }
    }

    private sealed class SliceDocument
    {
        public string? Schema { get; set; }
        public string? Title { get; set; }
        public string? PlayerRace { get; set; }
        public List<string>? Buildings { get; set; }
        public AiEconomyDto? AiEconomy { get; set; }
        public LaneEconomyDto? LaneEconomy { get; set; }
        public BuildingPlacementDto? BuildingPlacement { get; set; }
        public Dictionary<string, AbilityRuleDto>? AbilityRules { get; set; }
        public int? BuildingSlots { get; set; }
        public int? StartingGold { get; set; }
        public int? StartingLumber { get; set; }
        public double? IncomeIntervalSeconds { get; set; }
        public double? BaseIncomeRate { get; set; }
        public Dictionary<string, double>? IncomeFactorByKind { get; set; }
        public Dictionary<string, double>? LumberRefundFactorByKind { get; set; }
        public List<string>? LumberRefundExemptBuildingIds { get; set; }
        public bool? SpawnImmediatelyOnCompletion { get; set; }
        public CastleDto? Castle { get; set; }
        public double? FirstAiActionDelaySeconds { get; set; }
        public double? AiDecisionIntervalSeconds { get; set; }
        public List<string>? Notes { get; set; }
        public ProductionRulesDto? ProductionRules { get; set; }
        public AiPlanDto? AiPlan { get; set; }
        public Dictionary<string, UnitOverrideDto?>? UnitOverrides { get; set; }
        public Dictionary<string, BuildingOverrideDto?>? BuildingOverrides { get; set; }
        public TechModeOverridesDto? TechModeOverrides { get; set; }
    }

    private sealed class TechModeOverridesDto
    {
        public Dictionary<string, BuildingOverrideDto?>? BuildingOverrides { get; set; }
        public Dictionary<string, double>? SpawnIntervalSecondsByBuildingId { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class UnitOverrideDto
    {
        public int? MaxHp { get; set; }
        public int? Armor { get; set; }
        public string? ArmorType { get; set; }
        public double? MoveSpeed { get; set; }
        public double? SpawnIntervalSeconds { get; set; }
        public int? BountyGold { get; set; }
        public double? HpRegen { get; set; }
        public int? ManaMax { get; set; }
        public int? ManaStart { get; set; }
        public double? ManaRegenPerSecond { get; set; }
        public List<UnitAttackOverrideDto?>? Attacks { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class UnitAttackOverrideDto
    {
        public string? Type { get; set; }
        public int? DamageDice { get; set; }
        public int? DamageSides { get; set; }
        public int? DamagePlus { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Range { get; set; }
        public double? MinRange { get; set; }
        public double? FullDamageArea { get; set; }
        public double? HalfDamageArea { get; set; }
        public double? QuarterDamageArea { get; set; }
        public double? HalfDamageFactor { get; set; }
        public double? QuarterDamageFactor { get; set; }
        public int? TargetCount { get; set; }
        public double? DamageLoss { get; set; }
        public double? SpillDistance { get; set; }
        public double? SpillRadius { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class BuildingOverrideDto
    {
        public int? GoldCost { get; set; }
        public int? LumberCost { get; set; }
        public double? BuildTimeSeconds { get; set; }
        public int? MaxHp { get; set; }
        public int? Armor { get; set; }
        public string? ArmorType { get; set; }
    }

    private sealed class AiPlanDto
    {
        public string? FallbackRootId { get; set; }
        public List<string>? RootPlan { get; set; }
    }

    private sealed class ProductionRulesDto
    {
        public int? StartingFoodCap { get; set; }
        public int? LegendaryFoodCost { get; set; }
        public int? StartingTechLevel { get; set; }
        public bool? EnforceTechRequirements { get; set; }
        public Dictionary<string, double>? IncomeFactorByBuildingId { get; set; }
        public Dictionary<string, double>? LumberRefundFactorByBuildingId { get; set; }
        public double? HeroTempleDuplicateChancePercent { get; set; }
        public double? HornMoveSpeedBonus { get; set; }
        public double? HornAttackSpeedBonus { get; set; }
        public double? RemoteCannonCooldownSeconds { get; set; }
        public double? RemoteCannonRadius { get; set; }
        public double? GuardTowerRange { get; set; }
        public int? GuardTowerTargets { get; set; }
        public double? MagicBurstRadius { get; set; }
        public double? MagicBurstDamage { get; set; }
        public double? SpawnProtectionSeconds { get; set; }
        public double? UnitWeaponDamageMultiplier { get; set; }
        public int? MaxAliveUnits { get; set; }
        public Dictionary<string, double>? SpawnIntervalSecondsByBuildingId { get; set; }
        public Dictionary<string, BuildingCombatDto>? BuildingCombat { get; set; }
        public TechnologyDto? Technology { get; set; }
        public Dictionary<string, ScriptedCastDto>? ScriptedCasts { get; set; }
        public MechanicalRulesDto? MechanicalRules { get; set; }
        public OrcRulesDto? OrcRules { get; set; }
        public NorthRulesDto? NorthRules { get; set; }
        public ElfRulesDto? ElfRules { get; set; }
        public NagaRulesDto? NagaRules { get; set; }
        public ChaosRulesDto? ChaosRules { get; set; }
        public UndeadRulesDto? UndeadRules { get; set; }
        public FallenRulesDto? FallenRules { get; set; }
        public List<ExclusiveShopItemDto>? ExclusiveShopItems { get; set; }
        public GateWaveDto? GateWave { get; set; }
        public CombatTuningDto? CombatTuning { get; set; }
        public double? TierUnderdogDamageFactor { get; set; }
        public Dictionary<string, double>? TierWeaponDamageMultipliers { get; set; }
        public Dictionary<string, double>? TierCastleDamageMultipliers { get; set; }
        public AiShopDto? AiShop { get; set; }
        public EndgameAccelerationDto? EndgameAcceleration { get; set; }
    }

    private sealed class AiShopDto
    {
        public bool? Enabled { get; set; }
        public double? MinElapsedSeconds { get; set; }
        public double? DecisionIntervalSeconds { get; set; }
        public int? PreTechExtraReserveGold { get; set; }
        public int? PostTechGoldReserve { get; set; }
        public double? HealCooldownSeconds { get; set; }
        public int? HealMinTargets { get; set; }
        public double? HealHpFractionThreshold { get; set; }
        public int? BurstMinUnits { get; set; }
        public List<string>? PassivePriority { get; set; }
        public int? OptionalProductionGoldFloor { get; set; }
        public int? MaxPassivePurchases { get; set; }
    }

    private sealed class EndgameAccelerationDto
    {
        public bool? Enabled { get; set; }
        public double? StartSeconds { get; set; }
        public double? DamageBonusPerMinute { get; set; }
        public double? MoveSpeedBonusPerMinute { get; set; }
        public double? MaxDamageBonus { get; set; }
        public double? MaxMoveSpeedBonus { get; set; }
    }

    private sealed class CombatTuningDto
    {
        public double? MaxHpPercent { get; set; }
        public double? WeaponDamagePercent { get; set; }
    }

    private sealed class GateWaveDto
    {
        public bool? Enabled { get; set; }
        public double? Radius { get; set; }
        public double? HoldSeconds { get; set; }
    }

    private sealed class OrcRulesDto
    {
        public OrcWardCastDto? WardCast { get; set; }
    }

    private sealed class OrcWardCastDto
    {
        public string? AbilityId { get; set; }
        public double? HexWardDurationSeconds { get; set; }
        public double? HexWardDamagePerSecond { get; set; }
        public double? HexWardDamageRadius { get; set; }
        public double? HexWardSlowRadius { get; set; }
        public double? HexWardSlowFactor { get; set; }
        public double? HealWardDurationSeconds { get; set; }
        public double? HealWardRadius { get; set; }
        public double? HealWardPercentPerSecond { get; set; }
    }

    private sealed class NorthRulesDto
    {
        public NorthFrozenMushroomDto? FrozenMushroom { get; set; }
        public NorthFrostArrowDto? FrostLauncher { get; set; }
        public NorthFrostArrowDto? GreaterFrostLauncher { get; set; }
        public NorthWinterOrbDto? WinterOrb { get; set; }
    }

    private sealed class NorthFrozenMushroomDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Damage { get; set; }
        public double? StunSeconds { get; set; }
        public double? HeroStunSeconds { get; set; }
    }

    private sealed class NorthFrostArrowDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Damage { get; set; }
        public double? FreezeSeconds { get; set; }
        public double? SplashRadius { get; set; }
        public double? SplashDamage { get; set; }
        public double? SplashFreezeSeconds { get; set; }
        public double? SplashFreezeHeroSeconds { get; set; }
    }

    private sealed class NorthWinterOrbDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public int? OrbCount { get; set; }
        public double? OrbSpeed { get; set; }
        public double? OrbSpreadDegrees { get; set; }
        public double? OrbDamagePerPulse { get; set; }
        public double? OrbDamageIntervalSeconds { get; set; }
        public double? OrbDamageRadius { get; set; }
        public double? OrbSlowRadius { get; set; }
        public double? OrbSlowFactor { get; set; }
        public double? OrbPulseIntervalSeconds { get; set; }
        public double? OrbAirDamage { get; set; }
        public double? OrbAirStunSeconds { get; set; }
        public double? OrbAirHeroStunSeconds { get; set; }
        public double? OrbGroundStunSeconds { get; set; }
        public double? OrbGroundRootSeconds { get; set; }
        public double? OrbGroundRootHeroSeconds { get; set; }
        public double? OrbGroundDamagePerSecond { get; set; }
    }

    private sealed class NagaRulesDto
    {
        public NagaPurgeCastDto? PurgeCast { get; set; }
        public string? PoisonAbilityId { get; set; }
        public Dictionary<string, int>? PoisonLevelByUnitId { get; set; }
        public Dictionary<string, NagaDeathSplitDto>? DeathSplits { get; set; }
        public List<string>? FishDoubleSpawnUnitIds { get; set; }
        public NagaCoralStatueDto? CoralStatue { get; set; }
        public NagaPyramidDto? Pyramid { get; set; }
        public NagaTidalGuardDto? TidalGuard { get; set; }
        public NagaSirenOracleDto? SirenOracle { get; set; }
    }

    private sealed class NagaPurgeCastDto
    {
        public string? AbilityId { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
    }

    private sealed class NagaDeathSplitDto
    {
        public string? ChildUnitId { get; set; }
        public int? Count { get; set; }
    }

    private sealed class NagaCoralStatueDto
    {
        public string? BuildingId { get; set; }
        public double? UnitHpRegenPerSecond { get; set; }
        public double? BuildingHpRegenPerSecond { get; set; }
    }

    private sealed class NagaPyramidDto
    {
        public string? BuildingId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Radius { get; set; }
        public double? Damage { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
        public double? DurationSeconds { get; set; }
    }

    private sealed class NagaTidalGuardDto
    {
        public string? BuildingId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Damage { get; set; }
        public double? SplashRadius { get; set; }
    }

    private sealed class NagaSirenOracleDto
    {
        public string? BuildingId { get; set; }
        public double? CooldownSeconds { get; set; }
        public int? MaxUnitLevel { get; set; }
        public double? ResistChancePercent { get; set; }
        public List<string>? ResistUnitIds { get; set; }
        public List<string>? ImmuneAbilityIds { get; set; }
    }

    private sealed class ElfRulesDto
    {
        public List<ElfHealingWaveDto>? HealingWaves { get; set; }
        public ElfSunStrikeDto? SunStrike { get; set; }
        public ElfGraceAuraDto? GraceAura { get; set; }
        public ElfSheepDto? Sheep { get; set; }
        public ElfBeamDto? Beam { get; set; }
    }

    private sealed class ElfHealingWaveDto
    {
        public string? AbilityId { get; set; }
        public double? HealAmount { get; set; }
        public int? MaxTargets { get; set; }
        public double? ReductionPerBounce { get; set; }
        public double? BounceRadius { get; set; }
    }

    private sealed class ElfSunStrikeDto
    {
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public int? MaxTargets { get; set; }
        public double? Damage { get; set; }
        public double? StunSeconds { get; set; }
        public double? HeroStunSeconds { get; set; }
    }

    private sealed class ElfGraceAuraDto
    {
        public string? BuildingId { get; set; }
        public double? ChancePercent { get; set; }
        public double? DelaySeconds { get; set; }
        public int? MaxRolls { get; set; }
        public List<string>? ExcludedAbilityIds { get; set; }
    }

    private sealed class ElfSheepDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? DurationSeconds { get; set; }
        public double? ResistChancePercent { get; set; }
        public List<string>? ResistUnitIds { get; set; }
        public List<string>? ImmuneAbilityIds { get; set; }
    }

    private sealed class ElfBeamDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Damage { get; set; }
    }

    private sealed class MechanicalRulesDto
    {
        public GrenadeDto? Grenade { get; set; }
        public PowerAuraDto? PowerPlant { get; set; }
        public PowerAuraDto? NuclearPlant { get; set; }
        public ShieldGeneratorDto? BlueShield { get; set; }
        public ShieldGeneratorDto? RedShield { get; set; }
    }

    private sealed class GrenadeDto
    {
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Range { get; set; }
        public double? Radius { get; set; }
        public double? ProjectileSpeed { get; set; }
        public double? Damage { get; set; }
        public double? SlowFactor { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? ManaBurnCap { get; set; }
        public List<string>? TargetTypes { get; set; }
        public bool? ExcludeHeroes { get; set; }
    }

    private sealed class PowerAuraDto
    {
        public string? BuildingId { get; set; }
        public double? AuraRadius { get; set; }
        public double? BuildingArmorBonus { get; set; }
        public double? BuildingManaRegenBonus { get; set; }
        public double? TowerDamageBonus { get; set; }
        public double? SpawnHpBonus { get; set; }
        public double? SpawnArmorBonus { get; set; }
        public double? SpawnDamageBonus { get; set; }
        public double? SpawnAttackSpeedBonus { get; set; }
        public double? CleanseIntervalSeconds { get; set; }
        public double? CleanseRadius { get; set; }
        public double? CleanseChancePercent { get; set; }
        public double? ReactorRadius { get; set; }
        public double? ReactorRegenPerSecond { get; set; }
        public double? TechnicianIntervalSeconds { get; set; }
        public double? TechnicianDurationSeconds { get; set; }
        public double? TechnicianRadius { get; set; }
        public double? TechnicianRegenPerSecond { get; set; }
    }

    private sealed class ShieldGeneratorDto
    {
        public string? BuildingId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ArmorBonus { get; set; }
        public int? Hits { get; set; }
        public double? FirstHitHeal { get; set; }
        public double? FirstHitMana { get; set; }
        public double? FirstHitMaxHpBonus { get; set; }
    }

    private sealed class ExclusiveShopItemDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int? GoldCost { get; set; }
        public int? LumberCost { get; set; }
        public int? StockCapacity { get; set; }
        public double? FirstAvailableSeconds { get; set; }
        public double? RefillSeconds { get; set; }
        public string? Effect { get; set; }
        public double? DurationSeconds { get; set; }
        public double? Value { get; set; }
    }

    private sealed class ScriptedCastDto
    {
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? Radius { get; set; }
        public int? MaxTargets { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public string? TriggeredCode { get; set; }
        public double? DamagePerSecond { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public string? BuffId { get; set; }
        public List<string>? TargetTypes { get; set; }
        public bool? ExcludeHeroes { get; set; }
        public double? InstantDamage { get; set; }
        public double? ArmorReduction { get; set; }
        public double? DamageReductionFactor { get; set; }
    }

    private sealed class BuildingCombatDto
    {
        public double HpRegenPerSecond { get; set; }
        public int BountyGold { get; set; }
    }

    private sealed class TechnologyDto
    {
        public int? StartingLevelWhenEnabled { get; set; }
        public List<TechChainDto>? Chain { get; set; }
    }

    private sealed class TechChainDto
    {
        public string? BuildingId { get; set; }
        public string? Name { get; set; }
        public string? PreviousBuildingId { get; set; }
        public int? GoldCost { get; set; }
        public int? LumberCost { get; set; }
        public double? BuildTimeSeconds { get; set; }
        public double? MaxHp { get; set; }
        public int? GrantsTechLevel { get; set; }
    }

    private sealed class AiEconomyDto
    {
        public List<string>? OpeningBuildPool { get; set; }
        public List<string>? GrowthUpgradeIds { get; set; }
        public List<string>? LateUpgradeIds { get; set; }
    }

    private sealed class LaneEconomyDto
    {
        public double? ClaimCenterX { get; set; }
        public double? ClaimHalfWidth { get; set; }
        public double? DominanceIncomeBonus { get; set; }
    }

    private sealed class BuildingPlacementDto
    {
        public double? Width { get; set; }
        public double? Height { get; set; }
        public PlacementZoneDto? PlayerTop { get; set; }
        public PlacementZoneDto? PlayerBottom { get; set; }
        public PlacementZoneDto? EnemyTop { get; set; }
        public PlacementZoneDto? EnemyBottom { get; set; }
    }

    private sealed class PlacementZoneDto
    {
        public double? X { get; set; }
        public double? Y { get; set; }
        public double? Width { get; set; }
        public double? Height { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class AbilityRuleDto
    {
        public double? MoveSpeedFactor { get; set; }
        public double? SpellDamageFactor { get; set; }
        public double? DurationFactor { get; set; }
        public string? TargetMode { get; set; }
        public bool? VisualOnly { get; set; }
        public double? MissileSpeed { get; set; }
        public double? SlowFactor { get; set; }
        public double? CapFactor { get; set; }
        public double? ChancePercent { get; set; }
    }

    private sealed class CastleDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public int? MaxHp { get; set; }
        public int? Armor { get; set; }
        public string? ArmorType { get; set; }
        public double? HpRegenPerSecond { get; set; }
        public double? InvulnerableSeconds { get; set; }
    }
}
