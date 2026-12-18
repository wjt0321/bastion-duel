using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

public enum FactionId
{
    Player = 0,
    Enemy = 1,
}

public enum BattleOutcome
{
    Ongoing,
    PlayerWin,
    EnemyWin,
}

public enum BattleLane
{
    Top = 0,
    Bottom = 1,
}

/// <summary>
/// Shared 2D arena coordinates for the slice simulation and its view.
/// Coordinates are in the 1920x1080 logical viewport.
/// </summary>
public static class BattleGeometry
{
    public const double ArenaWidth = 1920;
    public const double ArenaHeight = 1080;
    /// <summary>Painted playfield top/bottom (below top HUD, above bottom panel).</summary>
    public const double ArenaPlayfieldTop = 100;
    public const double ArenaPlayfieldBottom = 858;
    public const int LaneCount = 2;
    public const double TopLaneCenterY = 492;
    public const double BottomLaneCenterY = 604;
    public const double LaneSplitY = (TopLaneCenterY + BottomLaneCenterY) * 0.5;
    public const double LaneRowSpacing = 26;
    public const double PlayerSpawnX = 270;
    public const double EnemySpawnX = 1650;
    public const double PlayerCastleFrontX = 200;
    public const double EnemyCastleFrontX = 1720;
    public static double LaneCenterY(BattleLane lane) =>
        lane == BattleLane.Top ? TopLaneCenterY : BottomLaneCenterY;

    /// <summary>
    /// Default anchors used by the non-positional automation API and the AI:
    /// even slot numbers use the top zone and odd slots the bottom zone.
    /// Player-visible placement is free-form and derives the lane from Y.
    /// </summary>
    public static BattleLane LaneForSlot(int slotIndex) =>
        slotIndex % 2 == 0 ? BattleLane.Top : BattleLane.Bottom;

    public static BattleLane LaneForY(double centerY) =>
        centerY < LaneSplitY ? BattleLane.Top : BattleLane.Bottom;

    public static double SpawnY(BattleLane lane, long laneSequence)
    {
        // Per-faction, per-lane sequence: center first, then below, then above.
        // Lane never changes; the three rows just keep units legible.
        var row = (int)(laneSequence % 3) switch
        {
            0 => 0,
            1 => 1,
            _ => -1,
        };
        return LaneCenterY(lane) + row * LaneRowSpacing;
    }
}

public sealed class FactionState
{
    private readonly BuildingState?[] _slots;
    private readonly HashSet<string> _passiveItemIds = new(StringComparer.Ordinal);

    internal FactionState(
        FactionId id,
        string label,
        int gold,
        int lumber,
        int castleMaxHp,
        int buildingSlots,
        string race = "")
    {
        Id = id;
        Label = label;
        Race = race;
        Gold = gold;
        Lumber = lumber;
        CastleMaxHp = castleMaxHp;
        CastleHp = castleMaxHp;
        _slots = new BuildingState?[buildingSlots];
    }

    public FactionId Id { get; }
    public string Label { get; }
    public string Race { get; }
    public int Gold { get; internal set; }
    public int Lumber { get; internal set; }
    public double CastleHp { get; internal set; }
    public int CastleMaxHp { get; }
    public int Kills { get; internal set; }
    public int BuildingsDestroyed { get; internal set; }
    public int BuildingsLost { get; internal set; }
    public int UnitsLost { get; internal set; }
    public int UnitsSpawned { get; internal set; }
    public int UnitsRevived { get; internal set; }
    public int FirstConstructionReward { get; internal set; }
    public int FoodPurchases { get; internal set; }
    public TechStructureState? TechStructure { get; internal set; }
    public int LightningCooldownTicksRemaining { get; internal set; }
    public int LightningJadeCooldownTicksRemaining { get; internal set; }
    public int LightningBallUses { get; internal set; }
    public int LightningJadeUses { get; internal set; }
    public bool HasLightningBallItem { get; internal set; }
    public bool HasLightningJadeItem { get; internal set; }
    public int LightningBallPurchases { get; internal set; }
    public int LightningJadePurchases { get; internal set; }
    public long DoubleAttackExpiresAtTick { get; internal set; }
    public long QuadAttackExpiresAtTick { get; internal set; }
    public int DoubleAttackItemUses { get; internal set; }
    public int QuadAttackItemUses { get; internal set; }
    internal List<PlacedItem> PlacedItemsMutable { get; } = new();
    public IReadOnlyList<PlacedItem> PlacedItems => PlacedItemsMutable;
    public int RepairSongStacks => PlacedItems.Count(item => item.Id == "I009");
    public int HealingScrollUses { get; internal set; }
    /// <summary>
    /// I00C is a one-time item whose weapon effect is +9 attack damage.
    /// The compact game applies the +9 to this faction's units as an
    /// explicit adopted global-carrier rule.
    /// </summary>
    public bool HasMineItem { get; internal set; }
    /// <summary>
    /// Item stock for I00B: ten launchers are available when the battle
    /// starts in nuclear mode, one restores every 120 seconds, and placing a
    /// launcher consumes one. Only the simulation mutates these values.
    /// </summary>
    public int NuclearLauncherStock { get; internal set; }
    public int NuclearLauncherStockRegenTicksRemaining { get; internal set; }
    public int NuclearLauncherPurchases { get; internal set; }
    public int SpellbookUses { get; internal set; }
    public int SpellbookPurchases { get; internal set; }
    public int ExplosiveStaffI001Count => PlacedItems.Count(item => item.Id == "I001");
    public int ExplosiveStaffI002Count => PlacedItems.Count(item => item.Id == "I002");
    public int ExplosiveStaffI00HCount => PlacedItems.Count(item => item.Id == "I00H");
    public IReadOnlyCollection<string> PassiveItemIds => _passiveItemIds;
    public bool HasPassiveItem(string itemId) => _passiveItemIds.Contains(itemId);
    public bool HasItemAura(string itemId) =>
        itemId is "I003" or "I00A" or "I00E" or "I00G" &&
        (HasPassiveItem(itemId) || HasPassiveItem("I00I"));
    internal bool GrantPassiveItem(string itemId) => _passiveItemIds.Add(itemId);
    internal void RevokePassiveItem(string itemId) => _passiveItemIds.Remove(itemId);
    public int BountyGoldEarned { get; internal set; }
    public int FoodCap { get; internal set; }
    public int TechLevel { get; internal set; }
    public int FoodUsed => Slots.Count(slot => slot?.Definition.IsLegendary == true);
    public IReadOnlyList<BuildingState?> Slots => _slots;
    internal BuildingState?[] SlotsMutable => _slots;
}

public sealed class BuildingState
{
    internal BuildingState(
        FactionId owner,
        int slotIndex,
        BuildingDefinition definition,
        double centerX,
        double centerY)
    {
        Owner = owner;
        SlotIndex = slotIndex;
        Definition = definition;
        CenterX = centerX;
        CenterY = centerY;
        Hp = definition.MaxHp;
    }

    public FactionId Owner { get; }
    public int SlotIndex { get; }
    public BuildingDefinition Definition { get; internal set; }
    public double CenterX { get; internal set; }
    public double CenterY { get; internal set; }
    public double Hp { get; internal set; }
    public double MaxHp => Definition.MaxHp;
    public double HealthFraction => MaxHp <= 0 ? 0.0 : Math.Clamp(Hp / MaxHp, 0.0, 1.0);
    public bool IsDestroyed { get; internal set; }
    public bool IsUnderConstruction { get; internal set; }
    public int ConstructionRemainingTicks { get; internal set; }
    public int ConstructionTotalTicks { get; internal set; }
    public int SpawnRemainingTicks { get; internal set; }
    public int SpawnIntervalTicks { get; internal set; }
    public int AttackCooldownTicksRemaining { get; internal set; }
    public double Mana { get; internal set; }
    public (double X, double Y)? ArtilleryTarget { get; internal set; }
    public double ProductionIncomeRateContribution { get; internal set; }
    public bool IsAutoSpawnEnabled { get; internal set; } = true;
    public BattleLane Lane => BattleGeometry.LaneForY(CenterY);

    public double ConstructionFraction
    {
        get
        {
            if (!IsUnderConstruction)
            {
                return 1.0;
            }

            if (ConstructionTotalTicks <= 0)
            {
                return 0.0;
            }

            return Math.Clamp(
                1.0 - (double)ConstructionRemainingTicks / ConstructionTotalTicks,
                0.0,
                1.0);
        }
    }

    public double SpawnFraction
    {
        get
        {
            if (IsUnderConstruction || SpawnIntervalTicks <= 0)
            {
                return 0.0;
            }

            return Math.Clamp(
                1.0 - (double)SpawnRemainingTicks / SpawnIntervalTicks,
                0.0,
                1.0);
        }
    }
}

public sealed class UnitState
{
    internal UnitState(
        long instanceId,
        FactionId owner,
        UnitDefinition definition,
        BattleLane lane,
        double x,
        double y)
    {
        InstanceId = instanceId;
        Owner = owner;
        Definition = definition;
        Lane = lane;
        X = x;
        Y = y;
        Hp = definition.MaxHp;
    }

    public long InstanceId { get; }
    public FactionId Owner { get; }
    public UnitDefinition Definition { get; }
    public BattleLane Lane { get; }
    public double X { get; internal set; }
    public double Y { get; internal set; }
    public double Hp { get; internal set; }
    public double Mana { get; internal set; }
    public int BlessingHpBonus { get; internal set; }
    public double MaxHp => Definition.MaxHp + BlessingHpBonus;
    internal long InnerFireReadyAt { get; set; }
    internal long ResurrectionReadyAt { get; set; }
    internal long ManaBonusRestoredAt { get; set; }
    internal long ConeReadyAt { get; set; }
    internal long HasteExpiresAt { get; set; }
    internal double AttackTickRemainder { get; set; }
    internal int RootTicksRemaining { get; set; }
    internal int VenomTicksRemaining { get; set; }
    internal double VenomMoveSpeedFactor { get; set; } = 1.0;
    internal double VenomAttackSpeedFactor { get; set; } = 1.0;
    public bool IsStealthed { get; internal set; }
    internal long StealthExpiresAtTick { get; set; }
    public double MaxMana => Definition.ManaMax;
    public int AttackCooldownTicksRemaining { get; internal set; }
    public int AbilityCooldownTicksRemaining { get; internal set; }
    public int StunTicksRemaining { get; internal set; }
    public bool IsAlive { get; internal set; } = true;
    /// <summary>
    /// True while a living, unstunned unit has no unit/structure target in
    /// range and instead holds position to attack the enemy castle. The HUD
    /// uses this read-only state to distinguish a siege volley from a stall.
    /// </summary>
    public bool IsBombardingCastle { get; internal set; }
    public double EffectiveMoveSpeed =>
        Definition.MoveSpeed * (Definition.Abilities.Defense?.MoveSpeedFactor ?? 1.0);
    public bool IsRooted => RootTicksRemaining > 0;
    public bool IsPoisoned => VenomTicksRemaining > 0;
    public double HealthFraction => Math.Clamp(Hp / MaxHp, 0.0, 1.0);
}

public sealed record PlayerActionStatus(
    string BuildingId,
    string Name,
    int GoldCost,
    int LumberCost,
    bool IsUpgrade,
    string? UpgradesFromName,
    bool Enabled,
    string Reason);

/// <summary>Read-only result of checking a free building placement.</summary>
public sealed record PlacementStatus(
    bool Valid,
    BattleLane Lane,
    string Reason);

public enum AiEconomyPhase
{
    Opening,
    Growth,
    Late,
    Complete,
}

/// <summary>
/// Read-only snapshot of the AI's current economic phase and next action.
/// TargetLane is the lane of the slot the next opening/upgrade will actually
/// use (null when no target is available).
/// </summary>
public sealed record AiActionStatus(
    AiEconomyPhase Phase,
    string? NextBuildingId,
    bool WaitingForResources,
    BattleLane? TargetLane = null);

/// <summary>
/// Deterministic fixed-tick simulation for the small human-mirror slice.
/// All rules live here; the Godot layer only reads state and forwards intent.
/// </summary>
public sealed partial class BattleSimulation
{
    private readonly GameData _data;
    private readonly SliceConfig _slice;
    private readonly SliceConfig _playerSlice;
    private readonly SliceConfig _enemySlice;
    private readonly bool _aiEnabled;
    private readonly List<UnitState> _units = new();
    private readonly long[,] _laneSpawnSequence = new long[2, 2];
    private readonly FactionId?[] _laneOwners = new FactionId?[BattleGeometry.LaneCount];
    private readonly int _incomeIntervalTicks;
    private readonly int _invulnerabilityTicks;
    private readonly int _aiDelayTicks;
    private readonly int _aiIntervalTicks;
    private const double AiLaneSignalWeight = 0.25;
    private DeterministicRng _rng;
    private readonly UnitStatusBoard _statuses = new();
    private readonly ProjectileBoard _projectiles = new();
    private readonly UnitArmorAuraBoard _armorAuras = new();
    private readonly List<AttackFxEvent> _attackFx = new();
    private AiEconomyPhase _aiPhase = AiEconomyPhase.Opening;
    private long _nextAttackFxId;
    private long _nextUnitInstanceId;
    private int _firstBuilders;

    public BattleSimulation(
        GameData data,
        ulong seed,
        bool enableAi = true,
        bool enableTechMode = false,
        bool enableNuclearMode = false,
        string? playerRace = null,
        string? enemyRace = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
        _playerSlice = ResolveRaceSlice(data, playerRace, nameof(playerRace));
        _enemySlice = ResolveRaceSlice(data, enemyRace, nameof(enemyRace));
        if (_playerSlice.IsProduction != _enemySlice.IsProduction)
        {
            throw new ArgumentException("A match cannot mix a production slice with a legacy slice.");
        }

        _slice = _playerSlice;
        _aiEnabled = enableAi;
        _incomeIntervalTicks = Math.Max(1, ToTicks(_slice.IncomeIntervalSeconds));
        _aiIntervalTicks = Math.Max(1, ToTicks(_slice.AiDecisionIntervalSeconds));
        _aiDelayTicks = Math.Max(
            0,
            (int)Math.Ceiling(
                _slice.FirstAiActionDelaySeconds * SimConstants.TicksPerSecond - 1e-9));
        _invulnerabilityTicks = Math.Max(
            0,
            (int)Math.Ceiling(
                _slice.Castle.InvulnerableSeconds * SimConstants.TicksPerSecond - 1e-9));
        _rng = new DeterministicRng(seed);
        Player = new FactionState(
            FactionId.Player,
            "你",
            _playerSlice.StartingGold,
            _playerSlice.StartingLumber,
            _playerSlice.Castle.MaxHp,
            _playerSlice.BuildingSlots,
            _playerSlice.PlayerRace);
        Enemy = new FactionState(
            FactionId.Enemy,
            "AI",
            _enemySlice.StartingGold,
            _enemySlice.StartingLumber,
            _enemySlice.Castle.MaxHp,
            _enemySlice.BuildingSlots,
            _enemySlice.PlayerRace);
        _productionAiRemainingRoots = new List<string>(
            _enemySlice.AiPlan?.RootPlan ?? ProductionAiRootPlan);
        if (_playerSlice.ProductionRules is { } playerProduction)
        {
            Player.FoodCap = playerProduction.StartingFoodCap;
            Player.TechLevel = playerProduction.StartingTechLevel;
        }

        if (_enemySlice.ProductionRules is { } enemyProduction)
        {
            Enemy.FoodCap = enemyProduction.StartingFoodCap;
            Enemy.TechLevel = enemyProduction.StartingTechLevel;
        }

        if (enableTechMode)
        {
            IsTechModeEnabled = true;
            if (_playerSlice.ProductionRules is { } playerTech)
            {
                Player.TechLevel = playerTech.Technology.StartingLevelWhenEnabled;
            }

            if (_enemySlice.ProductionRules is { } enemyTech)
            {
                Enemy.TechLevel = enemyTech.Technology.StartingLevelWhenEnabled;
            }
        }

        if (_playerSlice.IsProduction || _enemySlice.IsProduction)
        {
            Player.NuclearLauncherStock = NuclearLauncherMaxStock;
            Enemy.NuclearLauncherStock = NuclearLauncherMaxStock;
            Player.NuclearLauncherStockRegenTicksRemaining = NuclearStockRegenTicks;
            Enemy.NuclearLauncherStockRegenTicksRemaining = NuclearStockRegenTicks;
        }

        IsNuclearModeEnabled = enableNuclearMode && _playerSlice.IsProduction && _enemySlice.IsProduction;
    }

    private static SliceConfig ResolveRaceSlice(GameData data, string? race, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(race))
        {
            return data.Slice;
        }

        return data.TryGetRaceSlice(race, out var slice)
            ? slice
            : throw new ArgumentException($"Unknown playable race '{race}'.", parameterName);
    }

    public GameData Data => _data;
    public SliceConfig PlayerSlice => _playerSlice;
    public SliceConfig EnemySlice => _enemySlice;
    public bool IsProduction => _slice.IsProduction;
    public bool IsTechModeEnabled { get; }
    public bool IsNuclearModeEnabled { get; }
    public long Tick { get; private set; }
    public double ElapsedSeconds => Tick * SimConstants.SecondsPerTick;
    public BattleOutcome Outcome { get; private set; } = BattleOutcome.Ongoing;
    public FactionState Player { get; }
    public FactionState Enemy { get; }
    public IReadOnlyList<UnitState> Units => _units;
    public IReadOnlyList<ProjectileSnapshot> Projectiles => _projectiles.Snapshots;
    /// <summary>
    /// Recent basic-weapon launch cues for the painted view. This is a
    /// presentation history only: none of its values feed combat or AI.
    /// </summary>
    public IReadOnlyList<AttackFxEvent> RecentAttackFx => _attackFx;
    public ulong RngState => _rng.State;
    public int TicksUntilNextIncome =>
        _incomeIntervalTicks - (int)(Tick % _incomeIntervalTicks);
    public double TimeUntilNextIncomeSeconds =>
        TicksUntilNextIncome * SimConstants.SecondsPerTick;

    public FactionState GetFaction(FactionId id) =>
        id == FactionId.Player ? Player : Enemy;

    /// <summary>
    /// Last uncontested side to put a living non-flying ground unit in this
    /// lane's central claim band. Null means neither side has claimed it yet.
    /// Contested or empty bands keep the previous owner, mirroring Qb's
    /// "only flip on exclusive presence" rule.
    /// </summary>
    public FactionId? GetLaneOwner(BattleLane lane) => _laneOwners[(int)lane];

    public bool IsLaneDominatedBy(FactionId faction) =>
        _laneOwners.All(owner => owner == faction);

    public double GetIncomeMultiplier(FactionId faction) =>
        IsLaneDominatedBy(faction)
            ? 1.0 + SliceOf(faction).LaneEconomy.DominanceIncomeBonus
            : 1.0;

    // Treasury income lookup. Values 0..9 are the audited table; every
    // subsequent completed vault adds the flat 0.0625 step. Do not replace
    // this with repeated percentage compounding from the card text.
    private static readonly double[] TreasuryVaultIncomeFactors =
    {
        1.0, 1.25, 1.4625, 1.6425, 1.795, 1.925, 2.035, 2.13, 2.21, 2.2775,
    };

    /// <summary>Completed, still standing h012 vaults counted for treasury income.</summary>
    public int GetTreasuryVaultCount(FactionId faction) =>
        !_slice.IsProduction
            ? 0
            : GetFaction(faction).Slots.Count(building =>
                building is { IsDestroyed: false, IsUnderConstruction: false } &&
                building.Definition.Id == "h012");

    /// <summary>The final team-income factor from the audited fI(RM) table.</summary>
    public double GetTreasuryVaultIncomeMultiplier(FactionId faction)
    {
        if (!_slice.IsProduction)
        {
            return 1.0;
        }

        var count = GetTreasuryVaultCount(faction);
        return count < TreasuryVaultIncomeFactors.Length
            ? TreasuryVaultIncomeFactors[count]
            : TreasuryVaultIncomeFactors[^1] + (count - 9) * 0.0625;
    }

    public bool IsCastleInvulnerable(FactionId faction) =>
        Tick < _invulnerabilityTicks;

    public IReadOnlyList<StatusSnapshot> GetStatuses(long unitInstanceId) =>
        _statuses.GetStatuses(unitInstanceId);

    /// <summary>
    /// Read-only snapshot of the temporary armor bonus granted by living
    /// same-lane ground armor auras (A0DW). Rebuilt at the start of every tick
    /// before UpdateUnits; multiple sources never stack. Dead or unknown units
    /// report zero. This value is part of the replay fingerprint.
    /// </summary>
    public double GetBonusArmor(long unitInstanceId) => _armorAuras.GetBonusArmor(unitInstanceId);

    /// <summary>
    /// True when this living unit owns at least one periodic ability, is not
    /// stunned, and its periodic cooldown is ready. Units without periodics are
    /// never cast-ready. Target availability is checked when the cast is tried.
    /// </summary>
    public bool IsCastReady(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is
            {
                IsAlive: true,
                StunTicksRemaining: <= 0,
                AbilityCooldownTicksRemaining: <= 0,
            } &&
            unit.Definition.Abilities.Periodics.Count > 0;
    }

    /// <summary>
    /// Triggered spell damage (A0CA/A0C8/A01B and burn ticks). Spells never roll
    /// AEev evasion, the armor factor, A0DW aura armor or A0DY flat reduction.
    /// take Adef's magic/spell factor and A0AH's spell-resistance factor
    /// multiplicatively. Production also applies the Spells / armor-type matrix.
    /// </summary>
    public void ApplySpellDamage(UnitState source, UnitState target, double rawDamage)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsAlive || !double.IsFinite(rawDamage) || rawDamage <= 0)
        {
            return;
        }

        DamageUnit(target, ResolveSpellDamage(target, rawDamage), source);
    }

    private double ResolveSpellDamage(UnitState target, double rawDamage)
    {
        var rules = target.Definition.Abilities;
        var multiplier = _slice.IsProduction
            ? _data.GetDamageMultiplier(AttackType.Spells, target.Definition.ArmorType)
            : 1.0;
        var factor = rules.Defense?.MagicSpellDamageFactor ?? 1.0;
        return AbilityRules.ApplySpellResistance(rawDamage * multiplier * factor, rules);
    }

    /// <summary>Gold that would be paid if the next income tick happened now.</summary>
    public int GetNextIncomeGold(FactionState faction)
    {
        var slice = SliceOf(faction.Id);
        var incomeRate = slice.BaseIncomeRate;
        foreach (var building in faction.Slots)
        {
            if (building is null || building.IsDestroyed)
            {
                continue;
            }

            if (slice.IsProduction)
            {
                // Production income accumulates each building's registered
                // contribution at every build and every upgrade completion.
                // An upgrade keeps its predecessor's contribution and adds its own.
                incomeRate += building.ProductionIncomeRateContribution;
            }
            else if (!building.IsUnderConstruction &&
                     slice.IncomeFactorByKind.TryGetValue(building.Definition.Kind, out var factor))
            {
                incomeRate += factor * building.Definition.GoldCost / 100.0;
            }
        }

        var baseGold = (int)Math.Floor(incomeRate * slice.IncomeIntervalSeconds + 1e-9);
        var control = GetIncomeMultiplier(faction.Id);
        if (!slice.IsProduction)
        {
            return (int)Math.Floor(baseGold * control + 1e-9);
        }

        // The chest bonus is truncated before marginal tax.
        // Keep fractional tax bands until after the final lane multiplier.
        var taxable = (int)(baseGold * (decimal)GetTreasuryVaultIncomeMultiplier(faction.Id));
        return (int)(IncomeAfterTax(taxable) * (decimal)control);
    }

    internal static decimal IncomeAfterTax(int gold)
    {
        const int bandSize = 25;
        decimal payable = 0;
        for (var rate = 1m; rate > 0.2m && gold > 0; rate -= 0.1m)
        {
            var band = Math.Min(gold, bandSize);
            payable += band * rate;
            gold -= band;
        }
        return payable + gold * 0.2m;
    }

    public IReadOnlyList<PlayerActionStatus> GetPlayerActions()
    {
        var result = new List<PlayerActionStatus>(_playerSlice.Buildings.Count);
        foreach (var buildingId in _playerSlice.Buildings)
        {
            var definition = _data.GetBuilding(buildingId);
            var canStart = CheckCanStart(
                Player, definition, out var reason, out _, out var isUpgrade);
            var previousName = isUpgrade
                ? _data.GetBuilding(definition.PreviousBuildingId!).Name
                : null;
            result.Add(
                new PlayerActionStatus(
                    BuildingId: definition.Id,
                    Name: definition.Name,
                    GoldCost: definition.GoldCost,
                    LumberCost: definition.LumberCost,
                    IsUpgrade: isUpgrade,
                    UpgradesFromName: previousName,
                    Enabled: canStart,
                    Reason: reason));
        }

        return result;
    }

    /// <summary>
    /// Read-only view of the AI economy's current phase and intended purchase.
    /// The view uses this for its status line; it never advances the planner.
    /// </summary>
    public AiActionStatus GetAiStatus()
    {
        if (!_aiEnabled)
        {
            return new AiActionStatus(AiEconomyPhase.Complete, null, false);
        }

        if (_slice.IsProduction)
        {
            return GetProductionAiStatus();
        }

        if (_aiPhase == AiEconomyPhase.Complete)
        {
            return new AiActionStatus(AiEconomyPhase.Complete, null, false);
        }

        var target = ResolveAiTarget();
        if (target is null)
        {
            return new AiActionStatus(AiEconomyPhase.Complete, null, false);
        }

        return new AiActionStatus(
            _aiPhase,
            target.Value.Definition.Id,
            target.Value.Waiting,
            target.Value.Lane);
    }

    public bool TryPlayerAction(string buildingId, out string message)
    {
        if (!_playerSlice.Buildings.Contains(buildingId, StringComparer.Ordinal))
        {
            throw new ArgumentException(
                $"Building '{buildingId}' is not part of the player's slice.", nameof(buildingId));
        }

        return TryStartBuilding(Player, _data.GetBuilding(buildingId), out message);
    }

    /// <summary>Used by tests to control either side; UI uses TryPlayerAction.</summary>
    public bool TryIssueAction(FactionId factionId, string buildingId, out string message)
    {
        if (!SliceOf(factionId).Buildings.Contains(buildingId, StringComparer.Ordinal))
        {
            throw new ArgumentException(
                $"Building '{buildingId}' is not part of faction '{factionId}' slice.", nameof(buildingId));
        }

        return TryStartBuilding(GetFaction(factionId), _data.GetBuilding(buildingId), out message);
    }

    /// <summary>
    /// The construction zone that controls the selected lane for this faction.
    /// The view uses the same rectangles for background hints and pointer
    /// previews, so there is only one placement geometry definition.
    /// </summary>
    public PlacementZoneConfig GetPlacementZone(FactionId faction, BattleLane lane) =>
        (faction, lane) switch
        {
            (FactionId.Player, BattleLane.Top) => _slice.BuildingPlacement.PlayerTop,
            (FactionId.Player, BattleLane.Bottom) => _slice.BuildingPlacement.PlayerBottom,
            (FactionId.Enemy, BattleLane.Top) => _slice.BuildingPlacement.EnemyTop,
            (FactionId.Enemy, BattleLane.Bottom) => _slice.BuildingPlacement.EnemyBottom,
            _ => throw new ArgumentOutOfRangeException(nameof(faction)),
        };

    /// <summary>
    /// Checks whether a building footprint may sit here. Y selects the lane;
    /// the entire footprint must stay in that lane's own-faction zone, must not
    /// overlap another building, and a new building also needs an empty slot.
    /// A relocation ignores the moving building's old footprint.
    /// </summary>
    public PlacementStatus CheckPlacement(
        FactionId faction,
        double centerX,
        double centerY,
        int? movingSlot = null)
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            return new PlacementStatus(false, BattleLane.Top, "对局已经结束。");
        }

        if (!double.IsFinite(centerX) ||
            !double.IsFinite(centerY) ||
            centerX < 0 ||
            centerX > BattleGeometry.ArenaWidth)
        {
            return new PlacementStatus(false, BattleLane.Top, "无效的建造位置。");
        }

        var lane = BattleGeometry.LaneForY(centerY);
        var state = GetFaction(faction);
        if (movingSlot is int ignored)
        {
            if (ignored < 0 ||
                ignored >= state.Slots.Count ||
                state.Slots[ignored] is null ||
                state.Slots[ignored]!.Owner != faction)
            {
                return new PlacementStatus(false, lane, "找不到要移动的建筑。");
            }
        }
        else if (!state.Slots.Any(slot => slot is null))
        {
            return new PlacementStatus(false, lane, "没有空闲的建筑位。");
        }

        var zone = GetPlacementZone(faction, lane);
        var halfWidth = _slice.BuildingPlacement.Width * 0.5;
        var halfHeight = _slice.BuildingPlacement.Height * 0.5;
        const double epsilon = 1e-9;
        if (centerX - halfWidth < zone.X - epsilon ||
            centerX + halfWidth > zone.X + zone.Width + epsilon ||
            centerY - halfHeight < zone.Y - epsilon ||
            centerY + halfHeight > zone.Y + zone.Height + epsilon)
        {
            return new PlacementStatus(
                false,
                lane,
                $"请把建筑完整放在己方的{LaneName(lane)}建造区内。");
        }

        foreach (var pair in state.Slots.Select((building, index) => (building, index)))
        {
            var other = pair.building;
            if (other is null || pair.index == movingSlot)
            {
                continue;
            }

            if (Math.Abs(centerX - other.CenterX) < _slice.BuildingPlacement.Width - epsilon &&
                Math.Abs(centerY - other.CenterY) < _slice.BuildingPlacement.Height - epsilon)
            {
                return new PlacementStatus(
                    false,
                    lane,
                    "这里和已有建筑重叠，请换个位置。");
            }
        }

        return new PlacementStatus(true, lane, string.Empty);
    }

    /// <summary>Starts a root building at an explicit free-form position.</summary>
    public bool TryPlayerPlace(
        string buildingId,
        double centerX,
        double centerY,
        out string message)
    {
        // h012 and h06K are production-only raw structures rather than
        // members of the canonical 17-action slice. The player may place them
        // freely through the same lane-zone pipeline as any other root.
        var playerProduction = _playerSlice.ProductionRules;
        var isNuclearLauncher = buildingId == NuclearLauncherBuildingId &&
            playerProduction?.BuildingCombat.ContainsKey(NuclearLauncherBuildingId) == true;
        BuildingDefinition definition;
        if (isNuclearLauncher)
        {
            if (!IsNuclearModeEnabled)
            {
                message = "核弹发射器 I00B 仅在主菜单开启“核战模式”后可用。";
                return false;
            }

            if (Player.NuclearLauncherStock <= 0)
            {
                var waitSeconds = Player.NuclearLauncherStockRegenTicksRemaining * SimConstants.SecondsPerTick;
                message = $"核弹发射器库存不足（0/{NuclearLauncherMaxStock}），约 {waitSeconds:0} 秒后恢复 1 枚。";
                return false;
            }

            definition = _data.GetBuilding(buildingId);
        }
        else if (buildingId == "h012" &&
                 playerProduction?.BuildingCombat.ContainsKey("h012") == true)
        {
            definition = _data.GetBuilding(buildingId);
        }
        else if (buildingId is "h012" or NuclearLauncherBuildingId)
        {
            message = "当前种族的商店/核战系统不提供该生产建筑。";
            return false;
        }
        else
        {
            definition = GetSliceBuildingDefinition(buildingId, FactionId.Player);
        }

        if (definition.PreviousBuildingId is not null)
        {
            message = "升级需要选择已有的前置建筑。";
            return false;
        }

        if (!TryStartBuilding(
                Player,
                definition,
                out message,
                centerX: centerX,
                centerY: centerY))
        {
            return false;
        }

        if (isNuclearLauncher)
        {
            Player.NuclearLauncherStock--;
            Player.NuclearLauncherPurchases++;
            message += $" 核弹库存 {Player.NuclearLauncherStock}/{NuclearLauncherMaxStock}。";
        }

        return true;
    }

    /// <summary>Upgrades one explicitly chosen source building.</summary>
    public bool TryPlayerUpgrade(string buildingId, int sourceSlot, out string message)
    {
        var definition = GetSliceBuildingDefinition(buildingId, FactionId.Player);
        if (definition.PreviousBuildingId is null)
        {
            message = "该建筑不是升级项目。";
            return false;
        }

        if (!TryStartBuilding(
                Player,
                definition,
                out message,
                preferredSlot: sourceSlot,
                strictSlot: true))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Turns automatic spawning off/on for one completed producing building.
    /// Since round30 this is an optional pacing toggle: upgrades can be
    /// purchased while auto-spawn is on, cancel the old spawn timer, and start
    /// producing the upgraded unit on completion while keeping units in field.
    /// </summary>
    public bool TrySetPlayerAutoSpawn(int slotIndex, bool enabled, out string message)
    {
        if (!_slice.IsProduction)
        {
            message = "当前规则不支持停止自动出兵。";
            return false;
        }

        return SetAutoSpawn(Player, slotIndex, enabled, out message);
    }

    private bool SetAutoSpawn(FactionState faction, int slotIndex, bool enabled, out string message)
    {
        if (slotIndex < 0 || slotIndex >= faction.Slots.Count ||
            faction.Slots[slotIndex] is not { } building)
        {
            message = "找不到要切换出兵的建筑。";
            return false;
        }

        if (building.IsUnderConstruction || building.SpawnIntervalTicks <= 0 ||
            building.Definition.SpawnUnitId is null)
        {
            message = "该建筑没有可关闭的自动出兵。";
            return false;
        }

        if (building.IsAutoSpawnEnabled == enabled)
        {
            message = enabled ? $"{building.Definition.Name}已经在自动出兵。" : $"{building.Definition.Name}的自动出兵已经关闭。";
            return true;
        }

        building.IsAutoSpawnEnabled = enabled;
        message = enabled
            ? $"已恢复 {building.Definition.Name} 的自动出兵。"
            : $"已停止 {building.Definition.Name} 的自动出兵。";
        return true;
    }

    /// <summary>
    /// Moves one of the player's buildings to a new free-form position. The
    /// footprint and future spawn lane change immediately; units already in a
    /// lane stay in that lane.
    /// </summary>
    public bool TryPlayerMove(
        int slotIndex,
        double centerX,
        double centerY,
        out string message)
    {
        if (slotIndex < 0 ||
            slotIndex >= Player.Slots.Count ||
            Player.Slots[slotIndex] is not { } building)
        {
            message = "找不到要移动的建筑。";
            return false;
        }

        var placement = CheckPlacement(Player.Id, centerX, centerY, movingSlot: slotIndex);
        if (!placement.Valid)
        {
            message = placement.Reason;
            return false;
        }

        building.CenterX = centerX;
        building.CenterY = centerY;
        message = $"已将 {building.Definition.Name} 移到{LaneName(placement.Lane)}，之后的新单位从{LaneName(placement.Lane)}出兵。";
        return true;
    }

    private BuildingDefinition GetSliceBuildingDefinition(string buildingId, FactionId factionId)
    {
        if (!SliceOf(factionId).Buildings.Contains(buildingId, StringComparer.Ordinal))
        {
            throw new ArgumentException(
                $"Building '{buildingId}' is not part of faction '{factionId}' slice.", nameof(buildingId));
        }

        return _data.GetBuilding(buildingId);
    }

    private static string LaneName(BattleLane lane) =>
        lane == BattleLane.Top ? "上路" : "下路";

    public void Step()
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        Tick++;
        _attackFx.RemoveAll(attack => Tick - attack.Tick > AttackFxCatalog.MaxEventAgeTicks);
        RegenerateCastles();

        if (Tick % _incomeIntervalTicks == 0)
        {
            PayIncome(Player);
            PayIncome(Enemy);
        }

        UpdateBuildings(Player);
        UpdateBuildings(Enemy);
        UpdateTechnologyStructures();
        UpdateItemCooldowns();
        UpdateNuclearLauncherStock();
        // A0DW aura armor is recomputed from scratch once per tick, after new
        // spawns exist and before any unit moves or attacks this tick.
        RecomputeAuras();
        UpdateUnits();

        // Nuclear strikes resolve after this tick's movement and unit combat,
        // and may end the battle by destroying the enemy castle.
        if (Outcome == BattleOutcome.Ongoing)
        {
            UpdateNuclearStrikes();
        }

        // UpdateUnits or a resolved nuclear blast may destroy the enemy
        // castle and set Outcome mid-tick. Once that happens the rest of this
        // tick is frozen too: no burn/stun advance, no new periodic cast, no
        // projectile movement/hit, cleanup or lane recount. Later Step() calls
        // return at the top for the same reason.
        if (Outcome == BattleOutcome.Ongoing)
        {
            _statuses.Advance(_units, ApplySpellDamage);
            FireExplosiveStaves();
            UpdatePeriodicAbilities();
            _projectiles.Step(SimConstants.SecondsPerTick, OnPeriodicProjectileHit, ApplyItemSpellDamage);
            UpdateProductionStructures();
            if (Outcome != BattleOutcome.Ongoing)
            {
                return;
            }
            _units.RemoveAll(static unit => !unit.IsAlive);
            UpdateLaneOwners();

            if (_aiEnabled)
            {
                AdvanceAiPhase();
                RunAi();
            }
        }
    }

    private void RegenerateCastles()
    {
        var regen = _slice.Castle.HpRegenPerSecond * SimConstants.SecondsPerTick;
        if (regen > 0)
        {
            Player.CastleHp = Math.Min(Player.CastleMaxHp, Player.CastleHp + regen);
            Enemy.CastleHp = Math.Min(Enemy.CastleMaxHp, Enemy.CastleHp + regen);
        }
    }

    private void PayIncome(FactionState faction)
    {
        faction.Gold += GetNextIncomeGold(faction);
    }

    private void UpdateLaneOwners()
    {
        var left = _slice.LaneEconomy.ClaimCenterX - _slice.LaneEconomy.ClaimHalfWidth;
        var right = _slice.LaneEconomy.ClaimCenterX + _slice.LaneEconomy.ClaimHalfWidth;
        for (var laneIndex = 0; laneIndex < BattleGeometry.LaneCount; laneIndex++)
        {
            var lane = (BattleLane)laneIndex;
            var playerInBand = false;
            var enemyInBand = false;
            foreach (var unit in _units)
            {
                // Qb's filter counts living non-flying units. In this slice
                // every combatant is a player-owned unit; neutral markers and
                // point-value-129 workers do not exist.
                if (!unit.IsAlive || unit.Lane != lane || unit.Definition.IsFlying)
                {
                    continue;
                }

                if (unit.X < left || unit.X > right)
                {
                    continue;
                }

                if (unit.Owner == FactionId.Player)
                {
                    playerInBand = true;
                }
                else
                {
                    enemyInBand = true;
                }
            }

            FactionId? claimant = playerInBand != enemyInBand
                ? (playerInBand ? FactionId.Player : FactionId.Enemy)
                : null;
            if (claimant is not null && _laneOwners[laneIndex] != claimant)
            {
                _laneOwners[laneIndex] = claimant;
            }
        }
    }

    private void UpdateBuildings(FactionState faction)
    {
        for (var index = 0; index < faction.SlotsMutable.Length; index++)
        {
            var building = faction.SlotsMutable[index];
            if (building is null)
            {
                continue;
            }

            if (building.IsUnderConstruction)
            {
                building.ConstructionRemainingTicks--;
                if (building.ConstructionRemainingTicks <= 0)
                {
                    CompleteConstruction(building, faction);
                }

                continue;
            }

            if (!building.IsAutoSpawnEnabled || building.SpawnIntervalTicks <= 0 ||
                building.Definition.SpawnUnitId is null)
            {
                continue;
            }

            if (building.SpawnRemainingTicks > 0)
            {
                building.SpawnRemainingTicks--;
            }

            if (building.SpawnRemainingTicks <= 0)
            {
                SpawnUnitFromBuilding(building, faction);
                building.SpawnRemainingTicks = building.SpawnIntervalTicks;
            }
        }
    }

    public int GetLumberRefund(BuildingDefinition definition)
    {
        var slice = _data.TryGetRaceSlice(definition.Race, out var raceSlice) ? raceSlice : _slice;
        if (slice.LumberRefundExemptBuildingIds.Contains(definition.Id))
        {
            return 0;
        }

        if (slice.ProductionRules is { } production)
        {
            // The workshop's 210 * 3 / 4 uses integer division.
            return (int)(definition.GoldCost * production.LumberRefundFactorByBuildingId.GetValueOrDefault(definition.Id));
        }

        var factor = slice.LumberRefundFactorByKind.GetValueOrDefault(definition.Kind);
        return (int)Math.Round(definition.GoldCost * factor, MidpointRounding.AwayFromZero);
    }

    private void CompleteConstruction(BuildingState building, FactionState faction)
    {
        building.ConstructionRemainingTicks = 0;
        building.IsUnderConstruction = false;
        var definition = building.Definition;
        var slice = SliceOf(faction.Id);
        faction.Lumber += GetLumberRefund(definition);

        // CONSTRUCT_FINISH, once per owner. The I00B item and upgrades are not new construction.
        if (slice.IsProduction && definition.PreviousBuildingId is null &&
            definition.Id != NuclearLauncherBuildingId && faction.FirstConstructionReward == 0)
        {
            faction.FirstConstructionReward = _firstBuilders++ == 0 ? 20 : 15;
            faction.Gold += faction.FirstConstructionReward;
        }

        if (slice.ProductionRules is { } productionRules &&
            productionRules.IncomeFactorByBuildingId.TryGetValue(definition.Id, out var incomeFactor))
        {
            building.ProductionIncomeRateContribution += incomeFactor * definition.GoldCost / 100.0;
        }

        building.SpawnIntervalTicks = IntervalTicksFor(definition);
        building.SpawnRemainingTicks = building.SpawnIntervalTicks;
        building.IsAutoSpawnEnabled = true;
        if (building.SpawnIntervalTicks > 0 && slice.SpawnImmediatelyOnCompletion)
        {
            SpawnUnitFromBuilding(building, faction);
        }
    }

    private int IntervalTicksFor(BuildingDefinition definition)
    {
        if (_slice.IsProduction && definition.SpawnUnitId is null)
        {
            return 0;
        }

        var unit = _data.GetUnit(
            definition.SpawnUnitId
            ?? throw new InvalidOperationException($"Building '{definition.Id}' has no spawn unit."));
        return ToTicks(unit.SpawnIntervalSeconds);
    }

    private void SpawnUnitFromBuilding(BuildingState building, FactionState faction)
    {
        var definition = _data.GetUnit(
            building.Definition.SpawnUnitId
            ?? throw new InvalidOperationException(
                $"Building '{building.Definition.Id}' has no spawn unit."));

        var lane = building.Lane;
        var original = SpawnUnitInstance(faction, definition, lane);
        if (SliceOf(faction.Id).ProductionRules is { } production && !definition.AbilityIds.Contains("A07H"))
        {
            var completedTemples = faction.Slots.Count(
                slot => slot is { IsUnderConstruction: false } &&
                        slot.Definition.Id == "h05G");
            for (var temple = 0; temple < completedTemples; temple++)
            {
                if (RollChance(production.HeroTempleDuplicateChancePercent))
                {
                    SpawnUnitInstance(faction, definition, lane, original);
                }
            }
        }
    }

    private UnitState SpawnUnitInstance(
        FactionState faction,
        UnitDefinition definition,
        BattleLane lane,
        UnitState? original = null)
    {
        _nextUnitInstanceId++;
        var x = original?.X ?? (faction.Id == FactionId.Player
            ? BattleGeometry.PlayerSpawnX
            : BattleGeometry.EnemySpawnX);
        var y = original?.Y ?? BattleGeometry.SpawnY(lane, _laneSpawnSequence[(int)faction.Id, (int)lane]++);
        var unit = new UnitState(_nextUnitInstanceId, faction.Id, definition, lane, x, y);
        if (definition.ManaStart > 0)
        {
            unit.Mana = Math.Min(definition.ManaMax, definition.ManaStart);
        }

        _units.Add(unit);
        faction.UnitsSpawned++;
        return unit;
    }

    private void RecomputeAuras()
    {
        _armorAuras.Recompute(_units);
        RecomputeProductionAuras();
    }

    /// <summary>
    /// Armor factor for a unit, using base armor plus the current A0DW
    /// aura snapshot. Aura armor is added before the armor curve is evaluated.
    /// </summary>
    private double ArmorFactorFor(UnitState target)
    {
        var opponent = target.Owner == FactionId.Player ? Enemy : Player;
        var bloodMoon = opponent.HasItemAura("I00G") ? BloodMoonEnemyArmor : 0.0;
        return ArmorFormula.DamageFactor(
            target.Definition.Armor + _armorAuras.GetBonusArmor(target.InstanceId) +
            ProductionArmorBonus(target) - bloodMoon);
    }

    /// <summary>
    /// A0DY hardened skin applies to each positive weapon-damage instance after
    /// Adef and armor: main hit, bash bonus and splash hits. Zero-damage hits
    /// stay zero. Spells and Adef reflected damage never pass through here.
    /// </summary>
    private double ApplyWeaponFlatDamageRule(UnitState target, double damage)
    {
        if (damage <= 0 || target.Definition.Abilities.FlatDamage is not { } flat)
        {
            return damage;
        }

        if (flat.ChancePercent < 100.0 && !RollChance(flat.ChancePercent))
        {
            return damage;
        }

        return AbilityRules.ApplyFlatDamageRule(damage, flat);
    }

    private void UpdateUnits()
    {
        var dt = SimConstants.SecondsPerTick;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            unit.IsBombardingCastle = false;
            if (Outcome != BattleOutcome.Ongoing)
            {
                break;
            }

            if (unit.Hp < unit.MaxHp)
            {
                var regen = unit.Definition.HpRegen + ProductionHpRegenBonus(unit);
                unit.Hp = Math.Min(unit.MaxHp, unit.Hp + regen * dt);
            }

            if (unit.Definition.ManaMax > 0 && unit.Mana < unit.MaxMana)
            {
                unit.Mana = Math.Min(
                    unit.MaxMana,
                    unit.Mana + ProductionManaRegenPerSecond(unit) * dt);
            }

            if (unit.AttackCooldownTicksRemaining > 0)
            {
                unit.AttackCooldownTicksRemaining--;
            }

            if (unit.RootTicksRemaining > 0)
            {
                unit.RootTicksRemaining--;
            }

            if (unit.VenomTicksRemaining > 0)
            {
                unit.VenomTicksRemaining--;
            }

            if (unit.IsStealthed && Tick >= unit.StealthExpiresAtTick)
            {
                unit.IsStealthed = false;
            }

            if (unit.StunTicksRemaining > 0)
            {
                unit.StunTicksRemaining--;
                continue;
            }

            var target = FindTargetUnit(unit, out var unitAttack);
            if (target is not null && unitAttack is not null)
            {
                if (unit.AttackCooldownTicksRemaining == 0)
                {
                    RecordAttackFx(unit, target, defender: null);
                    ApplyAttackToUnit(unit, target, unitAttack);
                    StartWeaponCooldown(unit, unitAttack.CooldownSeconds);
                }

                continue;
            }

            var enemy = GetFaction(OpponentOf(unit.Owner));
            var distanceToCastle = DistanceToCastleFront(unit, enemy);
            var castleAttack = _slice.IsProduction
                ? CombatTargeting.FirstAttackAgainstType(unit.Definition, "structure")
                : CombatTargeting.SelectAttack(unit.Definition, "structure", distanceToCastle);
            if (castleAttack is not null)
            {
                var holdDistance = CastleHoldDistance(castleAttack);
                if (_slice.IsProduction && distanceToCastle > holdDistance + 1e-9)
                {
                    // Advance only until the enemy castle enters the weapon's
                    // outer range. Ranged units stop and fire from their own
                    // range instead of walking up to the wall like melee.
                    MoveUnit(unit, holdDistance);
                    continue;
                }

                if (_slice.IsProduction && distanceToCastle + 1e-9 < castleAttack.MinRange)
                {
                    // A minimum-range siege unit may finish a duel inside
                    // its dead zone. Back out only to the nearest legal firing
                    // edge instead of walking into the castle wall.
                    RetreatFromCastle(unit, enemy, castleAttack.MinRange);
                    continue;
                }

                // Production units only fight enemy units and the enemy
                // castle. They deliberately ignore enemy buildings even when
                // a bottom-lane structure sits inside weapon range while
                // firing on the castle: targeting buildings there made
                // lower-lane units turn around and shell a building behind
                // them instead of attacking the castle.

                // The unit has actually reached a legal castle firing
                // position inside [MinRange, Range]. Publish that state so
                // the HUD can distinguish this real siege from an idle unit.
                unit.IsBombardingCastle = true;
                if (unit.AttackCooldownTicksRemaining == 0 && !IsCastleInvulnerable(enemy.Id))
                {
                    RecordAttackFx(unit, target: null, defender: enemy);
                    ApplyAttackToCastle(unit, enemy, castleAttack);
                    StartWeaponCooldown(unit, castleAttack.CooldownSeconds);
                }

                continue;
            }

            MoveUnit(unit);
        }
    }

    /// <summary>
    /// Number of a faction's living units currently in castle-attack range.
    /// Counts only units whose last fixed-tick update selected the castle and
    /// did not select an enemy unit first.
    /// </summary>
    public int GetProductionCastleAttackers(FactionId owner) =>
        !_slice.IsProduction || Outcome != BattleOutcome.Ongoing
            ? 0
            : _units.Count(unit => unit.IsAlive && unit.Owner == owner && unit.IsBombardingCastle);

    private void RecordAttackFx(
        UnitState attacker,
        UnitState? target,
        FactionState? defender)
    {
        double toX;
        double toY;
        long? targetInstanceId = null;
        if (target is not null)
        {
            toX = target.X;
            toY = target.Y;
            targetInstanceId = target.InstanceId;
        }
        else if (defender is not null)
        {
            // The painted castle occupies x=50..200 for the player and
            // x=1720..1870 for the enemy. Aim just inside its front wall.
            toX = defender.Id == FactionId.Player ? 116.0 : 1804.0;
            toY = BattleGeometry.LaneCenterY(attacker.Lane);
        }
        else
        {
            return;
        }

        _nextAttackFxId++;
        _attackFx.Add(new AttackFxEvent(
            EventId: _nextAttackFxId,
            Tick: Tick,
            Owner: attacker.Owner,
            AttackerInstanceId: attacker.InstanceId,
            UnitId: attacker.Definition.Id,
            Profile: AttackFxCatalog.Resolve(attacker.Definition),
            TargetInstanceId: targetInstanceId,
            FromX: attacker.X,
            FromY: attacker.Y,
            ToX: toX,
            ToY: toY));
    }

    private void UpdatePeriodicAbilities()
    {
        foreach (var unit in _units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (Outcome != BattleOutcome.Ongoing)
            {
                break;
            }

            if (unit.AbilityCooldownTicksRemaining > 0)
            {
                unit.AbilityCooldownTicksRemaining--;
            }

            // Stun only suppresses target selection and launch. HP regen is in
            // UpdateUnits and the cooldown above keeps ticking down while
            // stunned, reaching zero and waiting there instead of being reset.
            if (unit.StunTicksRemaining > 0)
            {
                continue;
            }

            if (unit.AbilityCooldownTicksRemaining > 0)
            {
                continue;
            }

            foreach (var periodic in unit.Definition.Abilities.Periodics)
            {
                var target = FindPeriodicTarget(unit, periodic);
                if (target is null)
                {
                    continue;
                }

                // The 75-tick cooldown is armed only when a projectile was
                // actually launched. With no legal target the caster stays
                // ready at zero cooldown and fires on the tick a target enters
                // range (or its stun ends).
                if (_projectiles.Launch(unit, target, periodic) == 0)
                {
                    continue;
                }

                unit.AbilityCooldownTicksRemaining = ToTicks(periodic.CooldownSeconds);
                break;
            }
        }

        UpdateProductionAbilities();
    }

    private UnitState? FindPeriodicTarget(UnitState caster, PeriodicAbilityRule periodic)
    {
        UnitState? best = null;
        var bestDistanceSquared = double.PositiveInfinity;
        var radiusSquared = periodic.Radius * periodic.Radius;

        foreach (var other in _units)
        {
            // Mandatory same-lane hostile filter; spells never cross lanes.
            if (other.Owner == caster.Owner ||
                other.Lane != caster.Lane ||
                !other.IsAlive ||
                other.IsStealthed ||
                !periodic.Targets.Contains(other.Definition.TargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared > radiusSquared + 1e-9 ||
                distanceSquared >= bestDistanceSquared)
            {
                continue;
            }

            best = other;
            bestDistanceSquared = distanceSquared;
        }

        return best;
    }

    private void OnPeriodicProjectileHit(UnitState caster, UnitState target, PeriodicAbilityRule periodic)
    {
        if (!target.IsAlive)
        {
            return;
        }

        ApplySpellDamage(caster, target, periodic.InstantDamage);
        if (target.IsAlive)
        {
            // DataB is a per-second rate. The frozen DoT cadence applies one
            // pulse per second (25 ticks), so convert explicitly into the
            // damage owed on each damage tick:
            // perSecond × (intervalTicks / TicksPerSecond) = 6/s × 25/25 = 6.
            var burnIntervalTicks = SimConstants.TicksPerSecond;
            var damagePerDamageTick = ToPerTickDamage(
                periodic.DamageOverTimePerSecond,
                burnIntervalTicks);
            _statuses.ApplyBurn(
                target,
                caster,
                periodic.BuffId ?? periodic.AbilityId,
                periodic.AbilityId,
                damagePerDamageTick,
                ToTicks(periodic.DurationSeconds),
                burnIntervalTicks);
        }
    }

    /// <summary>
    /// Converts a per-second damage-over-time rate into the damage applied on a
    /// single damage tick, given the fixed tick spacing between those pulses.
    /// </summary>
    private static double ToPerTickDamage(double damagePerSecond, int intervalTicks) =>
        damagePerSecond * intervalTicks / SimConstants.TicksPerSecond;

    private UnitState? FindTargetUnit(UnitState attacker, out AttackProfile? selectedAttack)
    {
        selectedAttack = null;
        UnitState? best = null;
        var bestDistanceSquared = double.PositiveInfinity;

        foreach (var other in _units)
        {
            if (ReferenceEquals(other, attacker) ||
                other.Owner == attacker.Owner ||
                other.Lane != attacker.Lane ||
                !other.IsAlive ||
                other.IsStealthed)
            {
                continue;
            }

            var dx = other.X - attacker.X;
            var dy = other.Y - attacker.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared >= bestDistanceSquared)
            {
                continue;
            }

            var attack = CombatTargeting.SelectAttack(
                attacker.Definition,
                other.Definition.TargetType,
                Math.Sqrt(distanceSquared));
            if (attack is not null)
            {
                best = other;
                bestDistanceSquared = distanceSquared;
                selectedAttack = attack;
            }
        }

        return best;
    }

    private static double DistanceToCastleFront(UnitState unit, FactionState enemy)
    {
        var castleFrontX = enemy.Id == FactionId.Player
            ? BattleGeometry.PlayerCastleFrontX
            : BattleGeometry.EnemyCastleFrontX;
        var dx = unit.X - castleFrontX;
        var dy = unit.Y - BattleGeometry.LaneCenterY(unit.Lane);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // Stop as soon as the castle enters the weapon's outer range. Ranged
    // units therefore hold at their own attack range; minimum-range artillery
    // also holds there on approach and only backs out to MinRange if a duel
    // leaves it inside its dead zone.
    private static double CastleHoldDistance(AttackProfile attack) =>
        Math.Max(attack.MinRange, attack.Range);

    private double UnitStepPerTick(UnitState unit)
    {
        var itemHorn = GetFaction(unit.Owner).HasItemAura("I00A") ? 1.0 + ItemSpeedHornMoveBonus : 1.0;
        var venom = unit.VenomTicksRemaining > 0 ? unit.VenomMoveSpeedFactor : 1.0;
        var stealth = unit.IsStealthed && unit.Definition.Abilities.WindWalk is { } walk
            ? 1.0 + walk.MoveSpeedBonus
            : 1.0;
        return unit.EffectiveMoveSpeed * itemHorn * ProductionMoveSpeedFactor(unit) * venom * stealth *
               SimConstants.SecondsPerTick;
    }

    private void MoveUnit(UnitState unit, double? stopAtCastleDistance = null)
    {
        if (unit.RootTicksRemaining > 0)
        {
            return;
        }

        var direction = unit.Owner == FactionId.Player ? 1.0 : -1.0;
        unit.X += direction * UnitStepPerTick(unit);
        if (stopAtCastleDistance is double hold)
        {
            var enemyFront = unit.Owner == FactionId.Player
                ? BattleGeometry.EnemyCastleFrontX
                : BattleGeometry.PlayerCastleFrontX;
            var horizontalHold = CastleHorizontalHold(unit, hold);
            unit.X = unit.Owner == FactionId.Player
                ? Math.Min(unit.X, enemyFront - horizontalHold)
                : Math.Max(unit.X, enemyFront + horizontalHold);
        }

        unit.X = Math.Clamp(
            unit.X,
            BattleGeometry.PlayerCastleFrontX + 1.0,
            BattleGeometry.EnemyCastleFrontX - 1.0);
    }

    private void RetreatFromCastle(UnitState unit, FactionState enemy, double holdDistance)
    {
        if (unit.RootTicksRemaining > 0)
        {
            return;
        }

        // Move away from the opponent's front wall and stop exactly on the
        // siege unit's firing anchor, never past it.
        var step = UnitStepPerTick(unit);
        var enemyFront = enemy.Id == FactionId.Player
            ? BattleGeometry.PlayerCastleFrontX
            : BattleGeometry.EnemyCastleFrontX;
        var horizontalHold = CastleHorizontalHold(unit, holdDistance);
        unit.X = unit.Owner == FactionId.Player
            ? Math.Max(enemyFront - horizontalHold, unit.X - step)
            : Math.Min(enemyFront + horizontalHold, unit.X + step);
    }

    private static double CastleHorizontalHold(UnitState unit, double holdDistance)
    {
        // Weapon range is Euclidean; lane rows sit above/below the dashed
        // lane center. Solve for the horizontal offset so that a unit on an
        // outer row actually reaches the same hold distance and can fire.
        var dy = unit.Y - BattleGeometry.LaneCenterY(unit.Lane);
        var horizontalSquared = holdDistance * holdDistance - dy * dy;
        return Math.Sqrt(Math.Max(0.0, horizontalSquared));
    }

    private void ApplyAttackToUnit(UnitState attacker, UnitState target, AttackProfile attack)
    {
        // Wind walk breaks on the first launched weapon attack; the backstab
        // bonus is an additional weapon instance resolved after the main hit.
        var backstabDamage = 0.0;
        if (attacker.IsStealthed)
        {
            attacker.IsStealthed = false;
            if (attacker.Definition.Abilities.WindWalk is { } windWalk)
            {
                backstabDamage = windWalk.BackstabDamage;
            }
        }

        var targetAbilities = target.Definition.Abilities;

        // 1. Evasion (AEev) only avoids weapon attacks; a miss consumes no damage dice.
        foreach (var evasion in targetAbilities.Evasions)
        {
            if (evasion.AppliesTo(target.Definition.TargetType) &&
                AbilityRules.Evades(evasion.EvasionChance * 100.0, ref _rng))
            {
                return;
            }
        }

        var rawDamage = RollOutgoingWeaponDamage(attacker, attack);
        var defense = targetAbilities.Defense;

        // 2. Adef reflects ranged pierce back as the base attack hit. Reflected
        // damage never re-rolls crit/bash/evasion/reflect and ignores armor.
        if (defense is not null &&
            AbilityRules.IsRangedPierce(attack) &&
            AbilityRules.Reflects(defense.RangedPierceReflectChancePercent, ref _rng))
        {
            DamageUnit(attacker, rawDamage, target);
            return;
        }

        var bashBonus = 0.0;
        var bashDurationSeconds = 0.0;
        string? bashAbilityId = null;
        string? bashCode = null;

        // Proc passives roll once per eligible target, in the candidate's
        // canonical ability order. Only supported on-attack primitives are
        // materialized in UnitDefinition.Passives.
        foreach (var passive in attacker.Definition.Passives)
        {
            if (!passive.AppliesTo(target.Definition.TargetType) ||
                !RollChance(passive.ChancePercent))
            {
                continue;
            }

            if (passive.Code == "AOcr")
            {
                rawDamage *= passive.Multiplier;
            }
            else if (passive.Code == "AHbh")
            {
                bashBonus += passive.BonusDamage;
                bashDurationSeconds = Math.Max(bashDurationSeconds, passive.DurationSeconds);
                bashAbilityId = passive.AbilityId;
                bashCode = passive.Code;
            }
        }

        var multiplier = _data.GetDamageMultiplier(attack.Type, target.Definition.ArmorType);
        // 3. Adef pierce / magic-weapon reduction before the attack x armor
        // matrix. A0AH spell resistance is never consulted for weapons, not
        // even magic weapons. A0DW aura armor is part of the armor value, then
        // A0DY flattens the remaining weapon damage (floor 15).
        // Keep rawDamage unreduced by the primary target's Adef so splash victims
        // apply their own defense factor instead of inheriting the primary's.
        // AHbh bonus damage is its own positive weapon instance: it takes the
        // same target Adef factor, armor multiplier and armor factor (then A0DY).
        var defenseFactor = AbilityRules.DefenseWeaponFactor(defense, attack.Type);
        var armorFactor = ArmorFactorFor(target);
        DamageUnit(target, ApplyWeaponFlatDamageRule(target, rawDamage * defenseFactor * multiplier * armorFactor), attacker);
        ApplyProductionCleave(attacker, target, attack, rawDamage);

        if (bashBonus > 0 && target.IsAlive)
        {
            DamageUnit(target, ApplyWeaponFlatDamageRule(target, bashBonus * defenseFactor * multiplier * armorFactor), attacker);
            if (target.IsAlive && bashDurationSeconds > 0)
            {
                _statuses.ApplyStun(
                    target,
                    bashCode ?? "stun",
                    bashAbilityId ?? string.Empty,
                    ToTicks(bashDurationSeconds));
            }
        }

        if (backstabDamage > 0 && target.IsAlive)
        {
            DamageUnit(
                target,
                ApplyWeaponFlatDamageRule(target, backstabDamage * defenseFactor * multiplier * armorFactor),
                attacker);
        }

        // Night Elf on-hit riders: Afbk mana burn, Aven poison and Awar
        // pulverize resolve after the weapon hit and before AIsb/splash.
        ApplyManaBurnOnHit(attacker, target);
        ApplyPoisonOnHit(attacker, target);
        ApplyAreaProcs(attacker, target);

        // 4. AIsb on-attack spells resolve after the weapon's passives and
        // primary hit (including bash bonus/stun) and before splash.
        ApplyOnAttackSpells(attacker, target);

        if (attack.WeaponKind == "mbounce")
        {
            ApplyBounceAttack(attacker, target, attack, rawDamage);
        }
        else
        {
            ApplySplashDamage(attacker, target, attack, rawDamage);
        }

        ApplyMultiTargetAttack(attacker, target, attack);
    }

    /// <summary>
    /// Resolves AIsb on-attack spells for one landed weapon attack. Each rule in
    /// the attacker's canonical OnAttackSpells order rolls once on the shared
    /// deterministic RNG, even when the primary target was already killed by
    /// this weapon hit or by an earlier orb; that roll is part of the replay
    /// stream. Orbs never consume mana or the weapon's cooldown (the cooldown is
    /// armed once by UpdateUnits after the whole attack resolves).
    /// </summary>
    private void ApplyOnAttackSpells(UnitState attacker, UnitState primaryTarget)
    {
        foreach (var spell in attacker.Definition.Abilities.OnAttackSpells)
        {
            if (!RollChance(spell.ChancePercent))
            {
                continue;
            }

            if (spell.TriggeredCode == "AEer")
            {
                if (IsSpellTarget(attacker, primaryTarget, spell))
                {
                    ApplyEntanglingRoot(
                        attacker,
                        primaryTarget,
                        spell.TriggeredAbilityId,
                        spell.BuffId,
                        spell.Damage,
                        spell.DurationSeconds ?? 0.0,
                        spell.HeroDurationSeconds);
                }

                continue;
            }

            if (_slice.IsProduction && spell.TriggeredCode is "ANbf" or "ANfl")
            {
                ApplyDirectionalSpell(attacker, primaryTarget, spell);
                continue;
            }

            if (spell.TriggeredCode == "ANbf")
            {
                // Frozen MVP rule for A0C9/ANbf: only the current attack target,
                // 70 instant spell damage; no cone/area and no retarget when the
                // primary is already dead.
                if (spell.TargetMode == "attack_target" &&
                    IsSpellTarget(attacker, primaryTarget, spell))
                {
                    ApplySpellDamage(attacker, primaryTarget, spell.Damage);
                }

                continue;
            }

            if (spell.TriggeredCode != "AOcl")
            {
                continue;
            }

            if (!IsSpellTarget(attacker, primaryTarget, spell))
            {
                // Dead or disallowed primary: the trigger fizzles and never
                // starts a fresh chain from some other unit.
                continue;
            }

            // Target-type legality (air/ground/neutral...) comes from AOcl's
            // own Targets list; same-lane/hostile/alive/unhit/distance selection
            // and InstanceId tie-breaking live in AbilityRules.SelectChainTargets.
            var eligible = new List<UnitState>(_units.Count);
            foreach (var unit in _units)
            {
                if (spell.Targets.Count == 0 ||
                    spell.Targets.Contains(unit.Definition.TargetType, StringComparer.OrdinalIgnoreCase))
                {
                    eligible.Add(unit);
                }
            }

            var maxTargets = spell.MaxTargets ?? 1;
            var radius = spell.Area ?? 0.0;
            var falloff = spell.DamageReductionPerJump ?? 0.0;
            var chain = AbilityRules.SelectChainTargets(
                attacker,
                primaryTarget,
                maxTargets,
                radius,
                eligible);
            for (var index = 0; index < chain.Count; index++)
            {
                ApplySpellDamage(
                    attacker,
                    chain[index],
                    AbilityRules.ChainStep(spell.Damage, falloff, index));
            }
        }
    }

    private static bool IsSpellTarget(UnitState attacker, UnitState target, OnAttackSpellRule spell) =>
        target.IsAlive &&
        target.Owner != attacker.Owner &&
        target.Lane == attacker.Lane &&
        (spell.Targets.Count == 0 ||
         spell.Targets.Contains(target.Definition.TargetType, StringComparer.OrdinalIgnoreCase));

    private void ApplySplashDamage(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage)
    {
        if (attack.WeaponKind == "mbounce" ||
            attack.SplashTargets.Count == 0 ||
            attack.Targets.Count == 0 ||
            (attack.FullDamageArea <= 0 && attack.HalfDamageArea <= 0 && attack.QuarterDamageArea <= 0))
        {
            return;
        }

        var targets = new List<(UnitState Unit, double Factor, double Distance)>();
        foreach (var other in _units)
        {
            if (ReferenceEquals(other, primaryTarget) ||
                other.Owner == attacker.Owner ||
                other.Lane != primaryTarget.Lane ||
                !other.IsAlive)
            {
                continue;
            }

            // Splash follows the weapon's ordinary unit-target set; structures
            // and non-unit target classes are not modeled as area victims.
            if (!attack.Targets.Contains(other.Definition.TargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!attack.SplashTargets.Contains("enemies", StringComparer.OrdinalIgnoreCase) &&
                !attack.SplashTargets.Contains("enemy", StringComparer.OrdinalIgnoreCase) &&
                !attack.SplashTargets.Contains(other.Definition.TargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var dx = other.X - primaryTarget.X;
            var dy = other.Y - primaryTarget.Y;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            var factor = CombatTargeting.SplashFactor(attack, distance);
            if (factor > 0)
            {
                targets.Add((other, factor, distance));
            }
        }

        // Deterministic application order: nearest first, then instance order.
        targets.Sort((left, right) =>
        {
            var byDistance = left.Distance.CompareTo(right.Distance);
            return byDistance != 0
                ? byDistance
                : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
        });

        foreach (var (splashTarget, factor, _) in targets)
        {
            var multiplier = _data.GetDamageMultiplier(attack.Type, splashTarget.Definition.ArmorType);
            var armorFactor = ArmorFactorFor(splashTarget);
            var defenseFactor = AbilityRules.DefenseWeaponFactor(
                splashTarget.Definition.Abilities.Defense,
                attack.Type);
            DamageUnit(
                splashTarget,
                ApplyWeaponFlatDamageRule(splashTarget, rawDamage * factor * defenseFactor * multiplier * armorFactor),
                attacker);
        }
    }

    private void DamageUnit(UnitState target, double damage, UnitState attacker)
    {
        DamageUnit(target, damage, attacker.Owner);
    }

    private void DamageUnit(UnitState target, double damage, FactionId attackerOwner)
    {
        if (!target.IsAlive || damage <= 0)
        {
            return;
        }

        target.Hp -= damage;
        if (target.Hp > 0)
        {
            return;
        }

        target.Hp = 0;
        target.IsAlive = false;
        RecordFallenHuman(target);
        var attackerFaction = GetFaction(attackerOwner);
        var victimFaction = GetFaction(target.Owner);
        attackerFaction.Kills++;
        attackerFaction.BountyGoldEarned += target.Definition.BountyGold;
        attackerFaction.Gold += target.Definition.BountyGold;
        victimFaction.UnitsLost++;
        ApplyDeathAreaDamage(target);
    }

    private void ApplyAttackToCastle(UnitState attacker, FactionState defender, AttackProfile attack)
    {
        var rawDamage = RollOutgoingWeaponDamage(attacker, attack);
        var castle = SliceOf(defender.Id).Castle;
        var multiplier = _data.GetDamageMultiplier(attack.Type, castle.ArmorType);
        var damage = rawDamage * multiplier * ArmorFormula.DamageFactor(castle.Armor);
        defender.CastleHp = Math.Max(0.0, defender.CastleHp - damage);

        if (defender.CastleHp <= 0)
        {
            Outcome = attacker.Owner == FactionId.Player
                ? BattleOutcome.PlayerWin
                : BattleOutcome.EnemyWin;
        }
    }

    private double RollDamage(AttackProfile attack)
    {
        var total = attack.Plus;
        for (var i = 0; i < attack.Dice; i++)
        {
            total += _rng.NextInt(1, attack.Sides);
        }

        return total;
    }

    private bool RollChance(double chancePercent) =>
        AbilityRules.RollSucceeds(_rng.NextInt(1, 100), chancePercent);

    private void RunAi()
    {
        if (!_aiEnabled || Tick < _aiDelayTicks)
        {
            return;
        }

        if ((Tick - _aiDelayTicks) % _aiIntervalTicks != 0)
        {
            return;
        }

        if (_slice.IsProduction)
        {
            if (IsTechModeEnabled && Enemy.TechStructure is not { IsBusy: true } &&
                TryAdvanceTechnology(Enemy, out _))
            {
                return;
            }

            RunProductionAi();
            return;
        }

        AdvanceAiPhase();
        if (_aiPhase == AiEconomyPhase.Complete)
        {
            return;
        }

        if (_aiPhase == AiEconomyPhase.Opening)
        {
            // Buy the best scoring building that is affordable right now.
            // If none is, wait for income instead of saving up for one target.
            // The first empty slot fixes which lane this root will serve.
            var emptySlot = FindFirstEmptySlot(Enemy);
            if (emptySlot is null)
            {
                return;
            }

            var lane = DefaultLaneForSlot(emptySlot.Value);
            foreach (var candidate in RankOpeningCandidates(lane))
            {
                if (!CanAfford(Enemy, candidate))
                {
                    continue;
                }

                if (TryStartBuilding(Enemy, candidate, out _, preferredSlot: emptySlot))
                {
                    AdvanceAiPhase();
                    return;
                }
            }

            return;
        }

        var upgrades = _aiPhase == AiEconomyPhase.Growth
            ? _slice.AiEconomy.GrowthUpgradeIds
            : _slice.AiEconomy.LateUpgradeIds;
        // Prefer a currently actionable source. If every source is still under
        // construction, report the intended upgrade and wait for it to finish.
        var upgrade = ChooseUpgrade(upgrades) ?? ChooseUpgrade(upgrades, allowUnderConstruction: true);
        if (upgrade is null)
        {
            return;
        }

        if (TryStartBuilding(
                Enemy,
                upgrade.Value.Definition,
                out _,
                preferredSlot: upgrade.Value.TargetSlot))
        {
            AdvanceAiPhase();
        }
    }

    private void AdvanceAiPhase()
    {
        if (_aiPhase == AiEconomyPhase.Opening &&
            !Enemy.Slots.Any(slot => slot is null))
        {
            _aiPhase = AiEconomyPhase.Growth;
        }

        if (_aiPhase == AiEconomyPhase.Growth)
        {
            if (!HasAiUpgradeSource(_slice.AiEconomy.GrowthUpgradeIds))
            {
                _aiPhase = AiEconomyPhase.Late;
            }
        }

        if (_aiPhase == AiEconomyPhase.Late)
        {
            if (!HasAiUpgradeSource(_slice.AiEconomy.LateUpgradeIds))
            {
                _aiPhase = AiEconomyPhase.Complete;
            }
        }
    }

    private bool HasAiUpgradeSource(IReadOnlyList<string> upgradeIds)
    {
        foreach (var upgradeId in upgradeIds)
        {
            var sourceId = _data.GetBuilding(upgradeId).PreviousBuildingId;
            if (Enemy.Slots.Any(slot => slot?.Definition.Id == sourceId))
            {
                return true;
            }
        }

        return false;
    }

    private (BuildingDefinition Definition, bool Waiting, BattleLane Lane)? ResolveAiTarget()
    {
        if (_aiPhase == AiEconomyPhase.Opening)
        {
            var emptySlot = FindFirstEmptySlot(Enemy);
            if (emptySlot is null)
            {
                return null;
            }

            var lane = DefaultLaneForSlot(emptySlot.Value);
            var ranked = RankOpeningCandidates(lane);
            if (ranked.Count == 0)
            {
                return null;
            }

            foreach (var candidate in ranked)
            {
                if (CanAfford(Enemy, candidate))
                {
                    return (candidate, false, lane);
                }
            }

            return (ranked[0], true, lane);
        }

        var upgradeIds = _aiPhase == AiEconomyPhase.Growth
            ? _slice.AiEconomy.GrowthUpgradeIds
            : _slice.AiEconomy.LateUpgradeIds;
        var upgrade = ChooseUpgrade(upgradeIds) ??
            ChooseUpgrade(upgradeIds, allowUnderConstruction: true);
        if (upgrade is null)
        {
            return null;
        }

        return (
            upgrade.Value.Definition,
            !CanAfford(Enemy, upgrade.Value.Definition),
            DefaultLaneForSlot(upgrade.Value.TargetSlot));
    }

    private static int? FindFirstEmptySlot(FactionState faction)
    {
        for (var index = 0; index < faction.Slots.Count; index++)
        {
            if (faction.Slots[index] is null)
            {
                return index;
            }
        }

        return null;
    }

    private List<UnitDefinition> CurrentPlayerArmy(BattleLane lane) =>
        _units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Lane == lane)
            .Select(unit => unit.Definition)
            .ToList();

    private List<UnitDefinition> CurrentPlayerArmy() =>
        _units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player)
            .Select(unit => unit.Definition)
            .ToList();

    private static bool CanAfford(FactionState faction, BuildingDefinition definition) =>
        faction.Gold >= definition.GoldCost && faction.Lumber >= definition.LumberCost;

    private List<BuildingDefinition> RankOpeningCandidates(BattleLane lane)
    {
        // The pool already contains only legal root buildings (validated at load).
        // OrderByDescending is stable, so equal scores keep the data-file order.
        var pool = _slice.AiEconomy.OpeningBuildPool;
        return pool
            .Select((id, order) =>
            {
                var definition = _data.GetBuilding(id);
                var unit = _data.GetUnit(definition.SpawnUnitId!);
                var cost = Math.Max(1, definition.GoldCost + definition.LumberCost);
                return (Definition: definition, Order: order,
                    Score: ScoreUnitForLane(unit, lane) / cost);
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Order)
            .Select(item => item.Definition)
            .ToList();
    }

    // Upgrades keep the established M2-D global-composition scoring. The first
    // eligible source slot in slot order receives the upgrade; TargetLane then
    // reports the lane that slot belongs to.
    private (BuildingDefinition Definition, int TargetSlot)? ChooseUpgrade(
        IReadOnlyList<string> upgradeIds,
        bool allowUnderConstruction = false)
    {
        (BuildingDefinition Definition, int TargetSlot)? best = null;
        var bestScore = double.NegativeInfinity;
        var enemyArmy = CurrentPlayerArmy();
        foreach (var upgradeId in upgradeIds)
        {
            var upgrade = _data.GetBuilding(upgradeId);
            var sourceId = upgrade.PreviousBuildingId
                ?? throw new InvalidOperationException($"AI upgrade '{upgradeId}' has no source building.");
            var sourceUnit = _data.GetUnit(_data.GetBuilding(sourceId).SpawnUnitId!);
            var upgradeUnit = _data.GetUnit(upgrade.SpawnUnitId!);
            var cost = Math.Max(1, upgrade.GoldCost + upgrade.LumberCost);
            var targetSlot = -1;
            for (var slotIndex = 0; slotIndex < Enemy.Slots.Count; slotIndex++)
            {
                var building = Enemy.Slots[slotIndex];
                if (building is null ||
                    (!allowUnderConstruction && building.IsUnderConstruction) ||
                    building.Definition.Id != sourceId)
                {
                    continue;
                }

                targetSlot = slotIndex;
                break;
            }

            if (targetSlot < 0)
            {
                continue;
            }

            var gain = ScoreUnitAgainstArmy(upgradeUnit, enemyArmy) -
                ScoreUnitAgainstArmy(sourceUnit, enemyArmy);
            var score = gain / cost;
            if (score > bestScore)
            {
                best = (upgrade, targetSlot);
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>
    /// M2-E lane-aware opening signal. The target slot's lane gets 25% of the
    /// weight and the whole opposing army gets 75%, so the AI nudges its choice
    /// toward the composition it will actually meet without ignoring the other
    /// lane or overturning the established M2-D balance. When that lane has no
    /// living enemies yet, fall back to the global army (or the usual ground
    /// baseline when the opponent has no units at all). This is a new
    /// deterministic heuristic, not a fixed game rule.
    /// </summary>
    private double ScoreUnitForLane(UnitDefinition unit, BattleLane lane)
    {
        var laneArmy = CurrentPlayerArmy(lane);
        var globalArmy = CurrentPlayerArmy();
        if (laneArmy.Count == 0)
        {
            return ScoreUnitAgainstArmy(unit, globalArmy);
        }

        // If both lanes currently have the same composition, the weighted
        // blend is mathematically the old global score. Return that exact
        // value instead of letting floating-point rounding break ties.
        if (IsHalfOfGlobalArmy(laneArmy, globalArmy))
        {
            return ScoreUnitAgainstArmy(unit, globalArmy);
        }

        return AiLaneSignalWeight * ScoreUnitAgainstArmy(unit, laneArmy) +
            (1.0 - AiLaneSignalWeight) * ScoreUnitAgainstArmy(unit, globalArmy);
    }

    private static bool IsHalfOfGlobalArmy(
        IReadOnlyList<UnitDefinition> laneArmy,
        IReadOnlyList<UnitDefinition> globalArmy)
    {
        if (laneArmy.Count * 2 != globalArmy.Count)
        {
            return false;
        }

        var laneCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var unit in laneArmy)
        {
            laneCounts[unit.Id] = laneCounts.GetValueOrDefault(unit.Id) + 1;
        }

        var globalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var unit in globalArmy)
        {
            globalCounts[unit.Id] = globalCounts.GetValueOrDefault(unit.Id) + 1;
        }

        foreach (var pair in globalCounts)
        {
            if (pair.Value != laneCounts.GetValueOrDefault(pair.Key) * 2)
            {
                return false;
            }
        }

        return laneCounts.Count == globalCounts.Count;
    }

    /// <summary>
    /// Deterministic matchup score for a candidate unit. The average is taken
    /// over the opponent's currently alive units, weighted equally. Offense uses
    /// the first attack that can target each enemy type; incoming damage uses
    /// enemy attacks that can target the candidate. Units with no eligible
    /// attack against any current enemy score zero. With no enemies, a
    /// ground-target baseline is used so dedicated anti-air units are not
    /// overvalued as an opening. Proc/splash bonuses are outside this score.
    /// </summary>
    private double ScoreUnitAgainstArmy(
        UnitDefinition unit,
        IReadOnlyList<UnitDefinition> enemyArmy)
    {
        var attack = unit.PrimaryAttack;
        var dps = (attack.Dice * (attack.Sides + 1) / 2.0 + attack.Plus) /
            attack.CooldownSeconds;
        if (enemyArmy.Count == 0)
        {
            return CombatTargeting.FirstAttackAgainstType(unit, "ground") is null
                ? 0
                : dps * unit.MaxHp;
        }

        double offense = 0;
        double incoming = 0;
        foreach (var enemy in enemyArmy)
        {
            var offenseAttack = CombatTargeting.FirstAttackAgainstType(unit, enemy.TargetType);
            if (offenseAttack is not null)
            {
                offense += _data.GetDamageMultiplier(offenseAttack.Type, enemy.ArmorType) *
                    ArmorFormula.DamageFactor(enemy.Armor);
            }

            var incomingAttack = CombatTargeting.FirstAttackAgainstType(enemy, unit.TargetType);
            if (incomingAttack is not null)
            {
                incoming += _data.GetDamageMultiplier(incomingAttack.Type, unit.ArmorType) *
                    ArmorFormula.DamageFactor(unit.Armor);
            }
        }

        offense /= enemyArmy.Count;
        incoming /= enemyArmy.Count;
        // A capped defense heuristic avoids treating immunity as infinite
        // score. It is an AI weighting choice, not a combat rule.
        var defense = incoming > 1e-9
            ? Math.Min(4.0, 1.0 / incoming)
            : 4.0;
        return dps * unit.MaxHp * offense * defense;
    }

    private bool CheckCanStart(
        FactionState faction,
        BuildingDefinition definition,
        out string reason,
        out int targetSlot,
        out bool isUpgrade,
        int? preferredSlot = null,
        bool strictSlot = false)
    {
        targetSlot = -1;
        isUpgrade = definition.PreviousBuildingId is not null;

        if (Outcome != BattleOutcome.Ongoing)
        {
            reason = "对局已经结束。";
            return false;
        }

        if (SliceOf(faction.Id).ProductionRules is { } production &&
            (production.EnforceTechRequirements || IsTechModeEnabled) &&
            faction.TechLevel < definition.RequiredTechLevel)
        {
            reason = $"需要技术水平 {definition.RequiredTechLevel}。";
            return false;
        }

        if (isUpgrade)
        {
            if (preferredSlot is int preferred)
            {
                if (preferred >= 0 &&
                    preferred < faction.Slots.Count &&
                    faction.Slots[preferred] is { } preferredBuilding &&
                    !preferredBuilding.IsUnderConstruction &&
                    preferredBuilding.Definition.Id == definition.PreviousBuildingId)
                {
                    targetSlot = preferred;
                }
                else if (strictSlot)
                {
                    reason = $"所选建筑无法升级为{definition.Name}。";
                    return false;
                }
            }

            for (var index = 0; targetSlot < 0 && index < faction.Slots.Count; index++)
            {
                var building = faction.Slots[index];
                if (building is not null &&
                    !building.IsUnderConstruction &&
                    building.Definition.Id == definition.PreviousBuildingId)
                {
                    targetSlot = index;
                    break;
                }
            }

            if (targetSlot < 0)
            {
                var previous = _data.GetBuilding(definition.PreviousBuildingId!);
                reason = $"需要一座可升级的{previous.Name}。";
                return false;
            }
        }
        else
        {
            if (preferredSlot is int preferred &&
                preferred >= 0 &&
                preferred < faction.Slots.Count &&
                faction.Slots[preferred] is null)
            {
                targetSlot = preferred;
            }

            for (var index = 0; targetSlot < 0 && index < faction.Slots.Count; index++)
            {
                if (faction.Slots[index] is null)
                {
                    targetSlot = index;
                    break;
                }
            }

            if (targetSlot < 0)
            {
                reason = "没有空闲的建筑位。";
                return false;
            }
        }

        if (SliceOf(faction.Id).ProductionRules is { } rules && definition.IsLegendary)
        {
            var existingLegendaries = faction.FoodUsed;
            if (isUpgrade && faction.Slots[targetSlot]?.Definition.IsLegendary == true)
            {
                existingLegendaries--;
            }

            if (existingLegendaries + rules.LegendaryFoodCost > faction.FoodCap)
            {
                reason = $"食物不足：传说建筑需要 {rules.LegendaryFoodCost} 食物，当前没有空闲食物。";
                return false;
            }
        }

        if (faction.Gold < definition.GoldCost)
        {
            reason = $"金币不足：需要 {definition.GoldCost} 金，现有 {faction.Gold}。";
            return false;
        }

        if (faction.Lumber < definition.LumberCost)
        {
            reason = $"木材不足：需要 {definition.LumberCost} 木，现有 {faction.Lumber}。";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private bool TryStartBuilding(
        FactionState faction,
        BuildingDefinition definition,
        out string message,
        int? preferredSlot = null,
        bool strictSlot = false,
        double? centerX = null,
        double? centerY = null)
    {
        if (!CheckCanStart(
                faction,
                definition,
                out var reason,
                out var targetSlot,
                out var isUpgrade,
                preferredSlot,
                strictSlot))
        {
            message = reason;
            return false;
        }

        double resolvedX;
        double resolvedY;
        if (isUpgrade)
        {
            var source = faction.SlotsMutable[targetSlot]!;
            resolvedX = source.CenterX;
            resolvedY = source.CenterY;
        }
        else
        {
            if (centerX.HasValue != centerY.HasValue)
            {
                message = "请同时提供建造位置的横向和纵向坐标。";
                return false;
            }

            if (centerX is double explicitX && centerY is double explicitY)
            {
                resolvedX = explicitX;
                resolvedY = explicitY;
            }
            else
            {
                (resolvedX, resolvedY) = DefaultPlacementCenter(faction, targetSlot);
            }

            var placement = CheckPlacement(faction.Id, resolvedX, resolvedY);
            if (!placement.Valid)
            {
                message = placement.Reason;
                return false;
            }
        }

        faction.Gold -= definition.GoldCost;
        faction.Lumber -= definition.LumberCost;
        var totalTicks = ToTicks(definition.BuildTimeSeconds);
        var spawnIntervalTicks = IntervalTicksFor(definition);

        if (isUpgrade)
        {
            var building = faction.SlotsMutable[targetSlot]!;
            var previousName = building.Definition.Name;
            building.Definition = definition;
            building.Hp = definition.MaxHp;
            building.IsUnderConstruction = true;
            building.ConstructionTotalTicks = totalTicks;
            building.ConstructionRemainingTicks = totalTicks;
            building.SpawnRemainingTicks = 0;
            building.SpawnIntervalTicks = spawnIntervalTicks;
            building.IsAutoSpawnEnabled = true;
            var timing = SliceOf(faction.Id).SpawnImmediatelyOnCompletion
                ? "完工即出兵"
                : $"完工后训练 {spawnIntervalTicks * SimConstants.SecondsPerTick:0.#} 秒";
            message = $"开始升级 {previousName} → {definition.Name}（{CostText(definition)}），取消原出兵读条，{timing}，在场单位保留。";
        }
        else
        {
            var building = new BuildingState(faction.Id, targetSlot, definition, resolvedX, resolvedY)
            {
                IsUnderConstruction = true,
                ConstructionTotalTicks = totalTicks,
                ConstructionRemainingTicks = totalTicks,
                SpawnRemainingTicks = 0,
                SpawnIntervalTicks = spawnIntervalTicks,
            };
            faction.SlotsMutable[targetSlot] = building;
            var laneName = LaneName(BattleGeometry.LaneForY(resolvedY));
            message = $"开始建造 {definition.Name}（{CostText(definition)}），落点{laneName}，之后从{laneName}出兵。";
        }

        return true;
    }

    private (double X, double Y) DefaultPlacementCenter(FactionState faction, int targetSlot)
    {
        if (_slice.IsProduction)
        {
            var anchorLane = targetSlot < 9 ? BattleLane.Top : BattleLane.Bottom;
            var productionZone = GetPlacementZone(faction.Id, anchorLane);
            var local = targetSlot < 9 ? targetSlot : targetSlot - 9;
            var column = local % 3;
            var row = local / 3;
            var x = productionZone.X + productionZone.Width * 0.5 + (column - 1) * 220;
            var y = anchorLane == BattleLane.Top
                ? productionZone.Y + productionZone.Height * 0.5 + (row - 1) * 92
                : productionZone.Y + productionZone.Height * 0.5 + (row == 0 ? -46 : 46);
            return (x, y);
        }

        var lane = BattleGeometry.LaneForSlot(targetSlot);
        var zone = GetPlacementZone(faction.Id, lane);
        var horizontalFraction = targetSlot / 2 == 0 ? 0.32 : 0.68;
        return (
            zone.X + zone.Width * horizontalFraction,
            zone.Y + zone.Height * 0.5);
    }

    private BattleLane DefaultLaneForSlot(int slotIndex) =>
        _slice.IsProduction
            ? slotIndex < 9 ? BattleLane.Top : BattleLane.Bottom
            : BattleGeometry.LaneForSlot(slotIndex);

    private static FactionId OpponentOf(FactionId faction) =>
        faction == FactionId.Player ? FactionId.Enemy : FactionId.Player;

    private static string CostText(BuildingDefinition definition) =>
        definition.LumberCost > 0
            ? $"{definition.GoldCost} 金 + {definition.LumberCost} 木"
            : $"{definition.GoldCost} 金";

    private static int ToTicks(double seconds) =>
        Math.Max(
            1,
            (int)Math.Round(
                seconds * SimConstants.TicksPerSecond,
                MidpointRounding.AwayFromZero));
}
