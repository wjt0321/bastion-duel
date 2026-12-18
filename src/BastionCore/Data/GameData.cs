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
    double DamageLoss);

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
    public int ManaMax { get; init; }
    public int ManaStart { get; init; }
    public double ManaRegenPerSecond { get; init; }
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

public static class GameDataLoader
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

            var productionAbilities = ProductionAbilityLoader.Load(
                Path.Combine(dataDirectory, "abilities.json"),
                slice.ProductionRules!,
                allowedUnits);
            foreach (var pair in productionAbilities)
            {
                units[pair.Key] = units[pair.Key] with { ProductionAbilities = pair.Value };
            }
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
                left.Technology.StartingLevelWhenEnabled != right.Technology.StartingLevelWhenEnabled ||
                !left.Technology.Chain.SequenceEqual(right.Technology.Chain))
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
                IsHero = dto.TypeTags?.Contains("hero", StringComparer.OrdinalIgnoreCase) == true,
                ManaMax = dto.Mana?.Max ?? 0,
                ManaStart = dto.Mana?.Start ?? dto.Mana?.Max ?? 0,
                ManaRegenPerSecond = dto.Mana?.Regen ?? 0,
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
            HalfDamageFactor: dto.HalfDamageFactor ?? 0,
            QuarterDamageFactor: dto.QuarterDamageFactor ?? 0,
            TargetCount: dto.TargetCount ?? 1,
            DamageLoss: dto.DamageLoss ?? 0);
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
                        pair.Value.MissileSpeed),
                StringComparer.Ordinal));

        var aiPlan = ReadAiPlan(document.AiPlan, path);
        var slice = new SliceConfig(
            Schema: document.Schema!,
            Title: document.Title ?? "BastionDuel",
            PlayerRace: document.PlayerRace ?? string.Empty,
            Buildings: document.Buildings.AsReadOnly(),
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
                    cast.ExcludeHeroes.Value);
            }
        }

        var spawnProtectionSeconds = dto.SpawnProtectionSeconds ?? 0.0;
        var unitWeaponDamageMultiplier = dto.UnitWeaponDamageMultiplier ?? 1.0;
        var maxAliveUnits = dto.MaxAliveUnits ?? 0;
        if (maxAliveUnits < 0 ||
            !double.IsFinite(spawnProtectionSeconds) || spawnProtectionSeconds < 0 ||
            !double.IsFinite(unitWeaponDamageMultiplier) || unitWeaponDamageMultiplier <= 0)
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
            MaxAliveUnits = maxAliveUnits,
            SpawnIntervalSecondsByBuildingId = new ReadOnlyDictionary<string, double>(spawnIntervalByBuilding),
        };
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
        (rule.TargetMode is null || rule.TargetMode == "attack_target") &&
        (rule.MissileSpeed is null || (double.IsFinite(rule.MissileSpeed.Value) && rule.MissileSpeed.Value > 0));

    private static bool IsOptionalUnitFactor(double? value) =>
        value is null || (double.IsFinite(value.Value) && value.Value > 0 && value.Value <= 1);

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
