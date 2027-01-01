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
    Single = 0,
}

/// <summary>
/// Build plots are only construction areas above and below the single central
/// battlefield. They never choose a combat lane any more.
/// </summary>
public enum PlacementPlot
{
    Upper = 0,
    Lower = 1,
}

/// <summary>
/// Shared 2D arena coordinates for the slice simulation and its view.
/// The 6400-wide logical arena supports epic march -> clash -> siege pacing
/// with a free scrolling/zoomable RTS camera (0.30x full overview to 0.85x close-up).
/// </summary>
public static class BattleGeometry
{
    public const double ArenaWidth = 6400;
    public const double ArenaHeight = 1080;
    /// <summary>Painted playfield top/bottom (below top HUD, above bottom panel).</summary>
    public const double ArenaPlayfieldTop = 100;
    public const double ArenaPlayfieldBottom = 858;
    public const int LaneCount = 1;
    public const double SingleLaneCenterY = 548;
    public const double LaneRowSpacing = 26;
    public const double PlayerSpawnX = 270;
    public const double EnemySpawnX = ArenaWidth - PlayerSpawnX;
    public const double PlayerCastleFrontX = 210;
    public const double EnemyCastleFrontX = ArenaWidth - PlayerCastleFrontX;

    public static double LaneCenterY(BattleLane lane) => SingleLaneCenterY;

    /// <summary>
    /// All automated slot placement uses the one central battle route.
    /// Construction plots are chosen by DefaultPlacementCenter instead.
    /// </summary>
    public static BattleLane LaneForSlot(int slotIndex) => BattleLane.Single;

    public static BattleLane LaneForY(double centerY) => BattleLane.Single;

    public static double SpawnY(BattleLane lane, long laneSequence)
    {
        // Per-faction sequence: center row first, then below, then above.
        // All units still march along the same single battlefield.
        var row = (int)(laneSequence % 3) switch
        {
            0 => 0,
            1 => 1,
            _ => -1,
        };
        return SingleLaneCenterY + row * LaneRowSpacing;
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
    /// <summary>Tick when the current bounded gate wave started holding ready producers; -1 when inactive.</summary>
    public long GateWaveHoldStartTick { get; internal set; } = -1;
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
    /// <summary>Total item-shop purchases/consumables successfully used by this faction.</summary>
    public int ShopPurchaseCount { get; internal set; }
    /// <summary>Total gold spent on item-shop purchases by this faction.</summary>
    public int ShopItemGoldSpent { get; internal set; }
    public int FoodCap { get; internal set; }
    public int TechLevel { get; internal set; }
    public int TacticalStrikeCharges { get; internal set; } = 1;
    public long MechOverclockExpiresAtTick { get; internal set; }
    public double MechOverclockBonus { get; internal set; }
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
    internal int CleanseRemainingTicks { get; set; }
    internal bool SkipNextFunctionalTriggerCount { get; set; }
    internal bool ChaosCooldownInitialized { get; set; }
    internal long TechnicianActiveUntilTick { get; set; }
    /// <summary>Afrz building freeze (north h048/h03L): production and building abilities are paused while positive.</summary>
    internal int NorthFrozenTicksRemaining { get; set; }
    internal long NorthFrozenAppliedAtTick { get; set; }
    public bool IsNorthFrozen => NorthFrozenTicksRemaining > 0;
    public int FrozenTicksRemaining => NorthFrozenTicksRemaining;
    public int FunctionalTriggerCount { get; internal set; }
    public double FunctionalTotalDamage { get; internal set; }
    public double FunctionalTotalHealing { get; internal set; }
    public int FunctionalUnitsAffected { get; internal set; }
    public long LastFunctionalTriggerTick { get; internal set; } = -100;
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
        double y,
        CombatTuningRule? tuning = null)
    {
        InstanceId = instanceId;
        Owner = owner;
        Definition = definition;
        Lane = lane;
        X = x;
        Y = y;
        TuningMaxHpScale = tuning is null ? 1.0 : tuning.MaxHpPercent / 100.0;
        TuningWeaponDamageScale = tuning is null ? 1.0 : tuning.WeaponDamagePercent / 100.0;
        Hp = MaxHp;
    }

    public long InstanceId { get; }
    public FactionId Owner { get; internal set; }
    public UnitDefinition Definition { get; }
    public BattleLane Lane { get; }
    public double X { get; internal set; }
    public double Y { get; internal set; }
    public double Hp { get; internal set; }
    public double Mana { get; internal set; }
    public int BlessingHpBonus { get; internal set; }
    public double MechBonusHp { get; internal set; }
    public double MechArmorBonus { get; internal set; }
    public double MechDamageBonus { get; internal set; }
    public double MechAttackSpeedBonus { get; internal set; }
    public int StimPackStacks { get; internal set; }
    public int ShieldLevel { get; internal set; }
    public double ShieldArmorBonus { get; internal set; }
    internal int SlowTicksRemaining { get; set; }
    internal double SlowMoveSpeedFactor { get; set; } = 1.0;
    internal double SlowAttackSpeedFactor { get; set; } = 1.0;
    internal int[]? AntiAirRocketCooldownTicks { get; set; }
    internal double TuningMaxHpScale { get; set; } = 1.0;
    internal double TuningWeaponDamageScale { get; set; } = 1.0;
    /// <summary>Inherited tech tier for summoned, split, revived, or variant units not directly listed in building spawns.</summary>
    public int? TechTierOverride { get; internal set; }
    public double MaxHp => Definition.MaxHp * TuningMaxHpScale + BlessingHpBonus + MechBonusHp;
    internal long InnerFireReadyAt { get; set; }
    internal long ResurrectionReadyAt { get; set; }
    internal long ManaBonusRestoredAt { get; set; }
    internal long ConeReadyAt { get; set; }
    internal long HasteExpiresAt { get; set; }
    internal double AttackTickRemainder { get; set; }
    internal int RootTicksRemaining { get; set; }
    /// <summary>Anti-permafrost immunity window after a North freeze/root expires.</summary>
    internal long NorthRootImmuneUntilTick { get; set; }
    internal int VenomTicksRemaining { get; set; }
    internal double VenomMoveSpeedFactor { get; set; } = 1.0;
    internal double VenomAttackSpeedFactor { get; set; } = 1.0;
    /// <summary>Aweb/Aens grounding: while positive the unit counts as ground and cannot move.</summary>
    internal int GroundedTicksRemaining { get; set; }
    /// <summary>Absk berserk expiry tick (Tick &lt; expiry is active).</summary>
    internal long BerserkExpiresAtTick { get; set; }
    /// <summary>A0EX voodoo temporary armor reduction.</summary>
    internal int VoodooArmorShredTicksRemaining { get; set; }
    internal double VoodooArmorShredAmount { get; set; }
    /// <summary>A0EV/A0EX voodoo cooldown; independent from the A095 ward cast cooldown.</summary>
    internal long VoodooReadyAtTick { get; set; }
    /// <summary>ANht howl weaken: while positive the unit deals NorthWeakenDamageFactor of its weapon damage.</summary>
    internal int NorthWeakenTicksRemaining { get; set; }
    internal double NorthWeakenDamageFactor { get; set; } = 1.0;
    /// <summary>Afrz frost breath cooldown; the freeze triggers once the tick is reached.</summary>
    internal long FreezeAttackReadyAtTick { get; set; }
    /// <summary>A04H entangling roots from a north h03O frost orb: remaining ticks and 1/s spell damage.</summary>
    internal int NorthEntangleTicksRemaining { get; set; }
    internal int NorthEntangleNextTickInTicks { get; set; }
    internal double NorthEntangleDamagePerSecond { get; set; }
    internal FactionId NorthEntangleOwner { get; set; }
    public bool IsStealthed { get; internal set; }
    internal long StealthExpiresAtTick { get; set; }
    /// <summary>Afae faerie fire (A00W): remaining ticks and armor reduction while positive.</summary>
    internal int FaerieFireTicksRemaining { get; set; }
    internal double FaerieFireArmorReduction { get; set; }
    internal long FaerieFireReadyAtTick { get; set; }
    /// <summary>AUsl sleep (A0EY / ACsl): cannot move, attack or cast; wakes on damage.</summary>
    internal int SleepTicksRemaining { get; set; }
    internal long SleepReadyAtTick { get; set; }
    /// <summary>Apsh phase shift: out of existence while Tick is below the expiry tick.</summary>
    internal long PhaseShiftExpiresAtTick { get; set; }
    internal long PhaseShiftReadyAtTick { get; set; }
    /// <summary>ANba phoenix mark (A0EA): remaining ticks, marker owner and summon while positive.</summary>
    internal int PhoenixMarkTicksRemaining { get; set; }
    internal FactionId PhoenixMarkOwner { get; set; }
    internal string? PhoenixMarkSummonUnitId { get; set; }
    internal int PhoenixMarkSummonCount { get; set; }
    internal long PhoenixMarkReadyAtTick { get; set; }
    /// <summary>h00Z sheep: cannot move, attack or cast; can still be damaged.</summary>
    internal int SheepTicksRemaining { get; set; }
    /// <summary>Elf production casts with their own cooldowns.</summary>
    internal long HealingWaveReadyAtTick { get; set; }
    internal long SunStrikeReadyAtTick { get; set; }
    /// <summary>Naga queen purge/summon independent cooldowns and ANms shield state.</summary>
    internal long PurgeCastReadyAtTick { get; set; }
    internal long SummonReadyAtTick { get; set; }
    internal bool ManaShieldActive { get; set; }
    internal long ManaShieldReadyAtTick { get; set; }
    internal long CarapaceOrbReadyAtTick { get; set; }
    /// <summary>Timed-life summon expiry tick (0 = no expiry; n00W lobster).</summary>
    internal long ExpiresAtTick { get; set; }
    public double MaxMana => Definition.ManaMax;
    public int AttackCooldownTicksRemaining { get; internal set; }
    public int SpawnProtectionTicksRemaining { get; internal set; }
    public bool IsSpawnProtected => SpawnProtectionTicksRemaining > 0;
    public int AbilityCooldownTicksRemaining { get; internal set; }
    public int StunTicksRemaining { get; internal set; }
    public bool IsAlive { get; internal set; } = true;
    /// <summary>
    /// True while a living, unstunned unit has no unit/structure target in
    /// range and instead holds position to attack the enemy castle. The HUD
    /// uses this read-only state to distinguish a siege volley from a stall.
    /// </summary>
    public bool IsBombardingCastle { get; internal set; }
    /// <summary>Read-only presentation mirror of the target selected on the latest tick (for predictive windup &amp; facing).</summary>
    public long? CurrentTargetInstanceId { get; internal set; }
    /// <summary>Read-only world X of the currently locked unit/castle target on the latest tick, null when not engaged.</summary>
    public double? CurrentAttackTargetX { get; internal set; }
    public double EffectiveMoveSpeed =>
        Definition.MoveSpeed * (Definition.Abilities.Defense?.MoveSpeedFactor ?? 1.0);
    /// <summary>
    /// Target classification used by weapon selection, splash and spells. A
    /// grounded flying unit (Aweb/Aens) reads as ground so melee attacks can
    /// reach it; every other unit keeps its canonical target type.
    /// </summary>
    public string EffectiveTargetType => GroundedTicksRemaining > 0 ? "ground" : Definition.TargetType;
    public bool IsRooted => RootTicksRemaining > 0;
    public bool IsPoisoned => VenomTicksRemaining > 0;
    public bool IsSlowed => SlowTicksRemaining > 0;
    public bool IsWeakened => NorthWeakenTicksRemaining > 0;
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
    BattleLane? TargetLane = null,
    bool SavingForTechnology = false);

/// <summary>
/// One resolved damage application during the most recent
/// <see cref="BattleSimulation.Step"/>. Amount is the effective HP removed
/// after guards and on-hit modifiers. This is read-only telemetry for
/// deterministic balance probes and never feeds combat or AI decisions.
/// </summary>
public sealed record StepDamageEvent(
    long Tick,
    FactionId SourceOwner,
    long? SourceInstanceId,
    string? SourceUnitId,
    FactionId TargetOwner,
    long? TargetInstanceId,
    string? TargetUnitId,
    bool TargetIsCastle,
    double Amount);

/// <summary>
/// Deterministic fixed-tick simulation for the small human-mirror slice.
/// All rules live here; the Godot layer only reads state and forwards intent.
/// </summary>
public enum AiDifficulty
{
    Casual = 0,
    Standard = 1,
    Hard = 2,
}

public sealed record TacticalStrikeState(
    long StrikeId,
    FactionId Owner,
    double TargetX,
    double TargetY,
    int TicksUntilImpact,
    double Radius);

public sealed partial class BattleSimulation
{
    public const double TacticalStrikeUnlockSeconds = 90.0;
    public const int TacticalStrikeDelayTicks = 30;
    public const double TacticalStrikeRadius = 420.0;
    public const double TacticalStrikeDamage = 450.0;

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
    private readonly int _playerInvulnerabilityTicks;
    private readonly ExpeditionModifiers? _expedition;
    private readonly MatchMutators _mutators;
    private readonly int _aiDelayTicks;
    private readonly int _aiIntervalTicks;
    private DeterministicRng _rng;
    private readonly UnitStatusBoard _statuses = new();
    private readonly ProjectileBoard _projectiles = new();
    private readonly UnitArmorAuraBoard _armorAuras = new();
    private readonly List<AttackFxEvent> _attackFx = new();
    private readonly List<StepDamageEvent> _stepDamageEvents = new();
    private readonly List<CombatPopupEvent> _combatPopups = new();
    private readonly List<UnitHitFxEvent> _unitHitFx = new();
    private readonly List<BuildingHitFxEvent> _buildingHitFx = new();
    private long _nextUnitHitFxId;
    private long _nextBuildingHitFxId;
    private readonly List<TechCompletedEvent> _techCompletedEvents = new();
    private long _nextTechCompletedEventId;
    private readonly List<BuildingCompletedEvent> _buildingCompletedEvents = new();
    private long _nextBuildingCompletedEventId;
    private readonly List<LaneOwnerChangedEvent> _laneOwnerChangedEvents = new();
    private readonly List<LaneIncomeSettledEvent> _laneIncomeSettledEvents = new();
    private long _nextLaneOwnerEventId;
    private long _nextLaneIncomeEventId;
    private readonly int[] _totalLaneBonusGold = new int[2];
    private readonly List<TacticalStrikeState> _tacticalStrikes = new();
    private long _nextCombatPopupId;
    private long _nextTacticalStrikeId;
    private int _enemyTacticalStrikeCooldownTicks;
    public const int EnemyTacticalStrikeCooldownTicks = 200; // 8.0s between multi-charge AI strikes
    public AiDifficulty Difficulty { get; }
    public MatchMutators ActiveMutators => _mutators;
    public IReadOnlyList<TacticalStrikeState> TacticalStrikes => _tacticalStrikes;
    public IReadOnlyList<CombatPopupEvent> RecentCombatPopups => _combatPopups;
    public const int CombatPopupLifetimeTicks = 30;
    /// <summary>
    /// Real hit/avoidance/shield presentation events (iteration 82 A1), pruned by
    /// HitFxCatalog.MaxEventAgeTicks after impact time rather than cleared per Step.
    /// </summary>
    public IReadOnlyList<UnitHitFxEvent> RecentUnitHitFx => _unitHitFx;
    public IReadOnlyList<UnitHitFxEvent> RecentHitFx => _unitHitFx;
    public IReadOnlyList<BuildingHitFxEvent> RecentBuildingHitFx => _buildingHitFx;

    /// <summary>Read-only tech completion presentation stream (45 tick retention, never feeds RNG).</summary>
    public IReadOnlyList<TechCompletedEvent> RecentTechCompletedEvents => _techCompletedEvents;

    /// <summary>Read-only building completion presentation stream (45 tick retention, snapshot coords).</summary>
    public IReadOnlyList<BuildingCompletedEvent> RecentBuildingCompletedEvents => _buildingCompletedEvents;

    /// <summary>Read-only lane ownership flip stream (45 tick retention, presentation only).</summary>
    public IReadOnlyList<LaneOwnerChangedEvent> RecentLaneOwnerChangedEvents => _laneOwnerChangedEvents;

    /// <summary>Read-only per-faction income settlement stream with exact lane bonus delta (45 tick retention).</summary>
    public IReadOnlyList<LaneIncomeSettledEvent> RecentLaneIncomeSettledEvents => _laneIncomeSettledEvents;
    private const int MaxCombatPopups = 32;
    private readonly double[] _totalUnitDamageDealt = new double[2];
    private readonly double[] _totalCastleDamageDealt = new double[2];
    private readonly double[,] _tierUnitDamageDealt = new double[2, 4];
    private readonly Dictionary<string, int> _unitTechTiers = new(StringComparer.Ordinal);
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
        string? enemyRace = null,
        AiDifficulty aiDifficulty = AiDifficulty.Standard,
        ExpeditionModifiers? expeditionModifiers = null,
        MatchMutators? matchMutators = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = enableTechMode ? data.WithTechMode() : data;
        _playerSlice = ResolveRaceSlice(_data, playerRace, nameof(playerRace));
        _enemySlice = ResolveRaceSlice(_data, enemyRace, nameof(enemyRace));
        if (_playerSlice.IsProduction != _enemySlice.IsProduction)
        {
            throw new ArgumentException("A match cannot mix a production slice with a legacy slice.");
        }

        _slice = _playerSlice;
        _aiEnabled = enableAi;
        Difficulty = aiDifficulty;
        _expedition = expeditionModifiers;
        _mutators = matchMutators ?? MatchMutators.None;
        _incomeIntervalTicks = Math.Max(1, ToTicks(_slice.IncomeIntervalSeconds));
        var baseAiInterval = _slice.AiDecisionIntervalSeconds;
        var scaledAiInterval = aiDifficulty switch
        {
            AiDifficulty.Casual => baseAiInterval * 1.6,
            AiDifficulty.Hard => baseAiInterval * 0.75,
            _ => baseAiInterval,
        };
        _aiIntervalTicks = Math.Max(1, ToTicks(scaledAiInterval));
        var scaledDelay = aiDifficulty switch
        {
            AiDifficulty.Casual => _slice.FirstAiActionDelaySeconds + 6.0,
            AiDifficulty.Hard => Math.Max(2.0, _slice.FirstAiActionDelaySeconds - 2.0),
            _ => _slice.FirstAiActionDelaySeconds,
        };
        _aiDelayTicks = Math.Max(
            0,
            (int)Math.Ceiling(
                scaledDelay * SimConstants.TicksPerSecond - 1e-9));
        _invulnerabilityTicks = Math.Max(
            0,
            (int)Math.Ceiling(
                _slice.Castle.InvulnerableSeconds * SimConstants.TicksPerSecond - 1e-9));
        _playerInvulnerabilityTicks = _expedition is { PlayerCastleInvulnerableSeconds: > 0.0 }
            ? Math.Max(_invulnerabilityTicks, ToTicks(_expedition.PlayerCastleInvulnerableSeconds))
            : _invulnerabilityTicks;
        _rng = new DeterministicRng(seed);
        var mutatorDoubleEco = _playerSlice.IsProduction && _mutators.DoubleEconomy;
        var playerGoldBase = mutatorDoubleEco ? _playerSlice.StartingGold * 2 : _playerSlice.StartingGold;
        var playerLumberBase = mutatorDoubleEco ? _playerSlice.StartingLumber + 200 : _playerSlice.StartingLumber;
        var enemyGoldBase = mutatorDoubleEco ? _enemySlice.StartingGold * 2 : _enemySlice.StartingGold;
        var enemyLumberBase = mutatorDoubleEco ? _enemySlice.StartingLumber + 200 : _enemySlice.StartingLumber;
        var extraStrikeCharges = _mutators.TacticalBarrage ? MatchMutators.TacticalBarrageExtraCharges : 0;

        var playerGold = playerGoldBase + (_expedition?.BonusPlayerGold ?? 0);
        var playerLumber = playerLumberBase + (_expedition?.BonusPlayerLumber ?? 0);
        var playerCastleHp = _playerSlice.Castle.MaxHp + (_expedition?.BonusPlayerCastleHp ?? 0);
        var enemyCastleHp = Math.Max(
            1,
            (int)Math.Round(_enemySlice.Castle.MaxHp * (_expedition?.EnemyCastleHpMultiplier ?? 1.0)));
        Player = new FactionState(
            FactionId.Player,
            "你",
            playerGold,
            playerLumber,
            playerCastleHp,
            _playerSlice.BuildingSlots,
            _playerSlice.PlayerRace)
        {
            TacticalStrikeCharges = 1 + extraStrikeCharges + Math.Max(0, _expedition?.ExtraPlayerTacticalStrikes ?? 0),
        };
        Enemy = new FactionState(
            FactionId.Enemy,
            "AI",
            enemyGoldBase,
            enemyLumberBase,
            enemyCastleHp,
            _enemySlice.BuildingSlots,
            _enemySlice.PlayerRace)
        {
            TacticalStrikeCharges = 1 + extraStrikeCharges,
        };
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

        foreach (var slice in new[] { _playerSlice, _enemySlice })
        {
            foreach (var buildingId in slice.Buildings)
            {
                var buildingDef = _data.GetBuilding(buildingId);
                if (buildingDef.SpawnUnitId is not { Length: > 0 } unitId)
                {
                    continue;
                }

                _unitTechTiers[unitId] = _unitTechTiers.TryGetValue(unitId, out var prev)
                    ? Math.Max(prev, buildingDef.RequiredTechLevel)
                    : buildingDef.RequiredTechLevel;
            }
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
    /// <summary>
    /// Effective damage resolved during the most recent Step (cleared at the
    /// start of each Step). Telemetry only; never feeds combat or AI.
    /// </summary>
    public IReadOnlyList<StepDamageEvent> StepDamageEvents => _stepDamageEvents;

    /// <summary>Cumulative unit damage dealt by the given faction across the entire match.</summary>
    public double GetTotalUnitDamageDealt(FactionId owner) => _totalUnitDamageDealt[(int)owner];

    /// <summary>Cumulative castle damage dealt by the given faction across the entire match.</summary>
    public double GetTotalCastleDamageDealt(FactionId owner) => _totalCastleDamageDealt[(int)owner];

    /// <summary>Cumulative unit damage dealt by units of the specified tech tier (0..3).</summary>
    public double GetTierUnitDamageDealt(FactionId owner, int tier) =>
        tier is >= 0 and <= 3 ? _tierUnitDamageDealt[(int)owner, tier] : 0.0;

    /// <summary>True when a defensive gate wave is currently holding ready producers for this faction.</summary>
    public bool IsGateWaveActive(FactionId owner) => GetFaction(owner).GateWaveHoldStartTick >= 0;

    /// <summary>Public read-only lookup for a unit's effective tech tier (0..3).</summary>
    public int GetEffectiveTechTier(UnitState unit) => TechTierOf(unit);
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
    public FactionId? GetLaneOwner() => _laneOwners[0];

    public bool IsLaneDominatedBy(FactionId faction) => _laneOwners[0] == faction;

    public double GetIncomeMultiplier(FactionId faction) =>
        IsLaneDominatedBy(faction)
            ? 1.0 + SliceOf(faction).LaneEconomy.DominanceIncomeBonus
            : 1.0;

    /// <summary>Claim band bounds from active slice config (HUD never hardcodes 2200/4200).</summary>
    public double LaneClaimLeft => _slice.LaneEconomy.ClaimCenterX - _slice.LaneEconomy.ClaimHalfWidth;
    public double LaneClaimRight => _slice.LaneEconomy.ClaimCenterX + _slice.LaneEconomy.ClaimHalfWidth;
    public double LaneClaimCenter => _slice.LaneEconomy.ClaimCenterX;
    public double GetLaneDominanceBonusRatio(FactionId faction) => SliceOf(faction).LaneEconomy.DominanceIncomeBonus;
    public int IncomeIntervalTicks => _incomeIntervalTicks;
    public int GetTotalLaneBonusGold(FactionId faction) => _totalLaneBonusGold[(int)faction];
    public int GetNextIncomeGoldWithoutLaneBonus(FactionState faction) => ComputeIncomeGold(faction, 1.0);

    /// <summary>
    /// Estimated lane bonus for the next payout using the current owner. Unsettled preview only;
    /// the actual paid difference is reported in <see cref="RecentLaneIncomeSettledEvents"/>.
    /// </summary>
    public int GetNextLaneBonusPreviewGold(FactionId faction)
    {
        var state = GetFaction(faction);
        return Math.Max(0, ComputeIncomeGold(state, GetIncomeMultiplier(faction)) - ComputeIncomeGold(state, 1.0));
    }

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
        Tick < (faction == FactionId.Player ? _playerInvulnerabilityTicks : _invulnerabilityTicks);

    /// <summary>
    /// Team-level public visibility for HUD/minimap/counter cards: friendly units and non-stealthed
    /// enemies are visible; stealthed enemies require a living allied detector in radius on the same lane.
    /// Read-only; never alters targeting rules.
    /// </summary>
    public bool IsUnitVisibleToFaction(FactionId viewerFaction, UnitState candidate)
    {
        if (!candidate.IsAlive)
        {
            return false;
        }

        if (candidate.Owner == viewerFaction || !candidate.IsStealthed)
        {
            return true;
        }

        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != viewerFaction || ally.Lane != candidate.Lane)
            {
                continue;
            }

            if (ally.Definition.Abilities.Detection is { } detection)
            {
                var dx = candidate.X - ally.X;
                var dy = candidate.Y - ally.Y;
                if (dx * dx + dy * dy <= detection.Radius * detection.Radius + 1e-9)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Effective spawn interval in ticks for this match (tech overrides + expedition factor applied).</summary>
    public int GetEffectiveSpawnIntervalTicks(BuildingDefinition definition, FactionId owner) =>
        IntervalTicksFor(definition, owner);

    /// <summary>Effective build duration in ticks at 25 Hz rounding.</summary>
    public int GetEffectiveBuildTimeTicks(BuildingDefinition definition) =>
        ToTicks(definition.BuildTimeSeconds);

    /// <summary>Read-only reason a placed producer is advancing or holding its spawn timer.</summary>
    public ProducerTrainingState GetProducerTrainingState(BuildingState building)
    {
        if (building.IsDestroyed) return ProducerTrainingState.Destroyed;
        if (building.Definition.SpawnUnitId is not { Length: > 0 }) return ProducerTrainingState.NotProducer;
        if (building.IsUnderConstruction) return ProducerTrainingState.UnderConstruction;
        if (!building.IsAutoSpawnEnabled) return ProducerTrainingState.PausedByPlayer;
        if (building.NorthFrozenTicksRemaining > 0) return ProducerTrainingState.Frozen;
        if (building.SpawnIntervalTicks <= 0) return ProducerTrainingState.NotProducer;

        var maxAliveUnits = GetMaxAliveUnits(building.Owner);
        if (maxAliveUnits > 0 && GetAliveUnitCount(building.Owner) >= maxAliveUnits)
        {
            return ProducerTrainingState.PopulationFull;
        }

        var gateWave = SliceOf(building.Owner).ProductionRules?.GateWave;
        if (gateWave is { Enabled: true } && IsGateUnderPressure(building.Owner, gateWave.Radius))
        {
            return ProducerTrainingState.GateWaveHolding;
        }

        return ProducerTrainingState.Training;
    }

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
            !IsElfIncapacitated(unit) &&
            unit.Definition.Abilities.Periodics.Count > 0;
    }

    /// <summary>
    /// Triggered spell damage (A0CA/A0C8/A01B and burn ticks). Spells never roll
    /// AEev evasion, the armor factor, A0DW aura armor or A0DY flat reduction.
    /// take Adef's magic/spell factor and A0AH's spell-resistance factor
    /// multiplicatively. Production also applies the Spells / armor-type matrix.
    /// </summary>
    public void ApplySpellDamage(UnitState source, UnitState target, double rawDamage) =>
        ApplySpellDamageWithFeedback(source, target, rawDamage, null);

    public void ApplySpellDamageWithFeedback(UnitState source, UnitState target, double rawDamage, HitFeedbackContext? hitContext)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsAlive || !double.IsFinite(rawDamage) || rawDamage <= 0)
        {
            return;
        }

        DamageUnitWithFeedback(target, ResolveSpellDamage(target, rawDamage), source.Owner, source, hitContext);
    }

    private void ApplyStatusDamageWithKind(UnitState source, UnitState target, double damage, string statusId)
    {
        ApplySpellDamageWithFeedback(source, target, damage, new HitFeedbackContext(UnitHitCategory.Dot)
        {
            Element = ResolveDotElement(statusId),
        });
    }

    private static HitElementKind ResolveDotElement(string statusId)
    {
        if (statusId.StartsWith("venom:", StringComparison.Ordinal) ||
            statusId.Contains("poison", StringComparison.OrdinalIgnoreCase))
        {
            return HitElementKind.Poison;
        }

        if (statusId.StartsWith("root:", StringComparison.Ordinal))
        {
            return HitElementKind.Poison;
        }

        if (statusId.StartsWith("voodoo:", StringComparison.Ordinal))
        {
            return HitElementKind.Arcane;
        }

        return HitElementKind.Fire;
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
    public int GetNextIncomeGold(FactionState faction) =>
        ComputeIncomeGold(faction, GetIncomeMultiplier(faction.Id));

    private int ComputeIncomeGold(FactionState faction, double control)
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
        if (!slice.IsProduction)
        {
            return (int)Math.Floor(baseGold * control + 1e-9);
        }

        // The chest bonus is truncated before marginal tax.
        // Keep fractional tax bands until after the final lane multiplier.
        var taxable = (int)(baseGold * (decimal)GetTreasuryVaultIncomeMultiplier(faction.Id));
        var payout = (int)(IncomeAfterTax(taxable) * (decimal)control);
        if (_mutators.DoubleEconomy)
        {
            payout = Math.Max(payout + 1, (int)Math.Floor(payout * 1.5 + 1e-9));
        }

        if (faction.Id == FactionId.Player && _expedition is { PlayerIncomeMultiplier: > 1.0001 })
        {
            payout = (int)Math.Round(payout * _expedition.PlayerIncomeMultiplier, MidpointRounding.AwayFromZero);
        }

        return payout;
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
    /// One of the two construction plots for this faction. Both plots sit above
    /// and below the single central battlefield and feed the same battle route.
    /// The view uses the same rectangles for background hints and previews.
    /// </summary>
    public PlacementZoneConfig GetPlacementZone(FactionId faction, PlacementPlot plot) =>
        (faction, plot) switch
        {
            (FactionId.Player, PlacementPlot.Upper) => _slice.BuildingPlacement.PlayerTop,
            (FactionId.Player, PlacementPlot.Lower) => _slice.BuildingPlacement.PlayerBottom,
            (FactionId.Enemy, PlacementPlot.Upper) => _slice.BuildingPlacement.EnemyTop,
            (FactionId.Enemy, PlacementPlot.Lower) => _slice.BuildingPlacement.EnemyBottom,
            _ => throw new ArgumentOutOfRangeException(nameof(faction)),
        };

    /// <summary>
    /// Both construction plots for the faction, upper first.
    /// </summary>
    public IReadOnlyList<PlacementZoneConfig> GetPlacementZones(FactionId faction) =>
        new[]
        {
            GetPlacementZone(faction, PlacementPlot.Upper),
            GetPlacementZone(faction, PlacementPlot.Lower),
        };

    /// <summary>
    /// Checks whether a building footprint may sit here. The entire footprint
    /// must stay inside either own-faction construction plot, must not overlap
    /// another building, and a new building also needs an empty slot. A
    /// relocation ignores the moving building's old footprint.
    /// </summary>
    public PlacementStatus CheckPlacement(
        FactionId faction,
        double centerX,
        double centerY,
        int? movingSlot = null)
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            return new PlacementStatus(false, "对局已经结束。");
        }

        if (!double.IsFinite(centerX) ||
            !double.IsFinite(centerY) ||
            centerX < 0 ||
            centerX > BattleGeometry.ArenaWidth)
        {
            return new PlacementStatus(false, "无效的建造位置。");
        }

        var state = GetFaction(faction);
        if (movingSlot is int ignored)
        {
            if (ignored < 0 ||
                ignored >= state.Slots.Count ||
                state.Slots[ignored] is null ||
                state.Slots[ignored]!.Owner != faction)
            {
                return new PlacementStatus(false, "找不到要移动的建筑。");
            }
        }
        else if (!state.Slots.Any(slot => slot is null))
        {
            return new PlacementStatus(false, "没有空闲的建筑位。");
        }

        var halfWidth = _slice.BuildingPlacement.Width * 0.5;
        var halfHeight = _slice.BuildingPlacement.Height * 0.5;
        const double epsilon = 1e-9;
        var insidePlot = false;
        foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
        {
            var zone = GetPlacementZone(faction, plot);
            if (centerX - halfWidth >= zone.X - epsilon &&
                centerX + halfWidth <= zone.X + zone.Width + epsilon &&
                centerY - halfHeight >= zone.Y - epsilon &&
                centerY + halfHeight <= zone.Y + zone.Height + epsilon)
            {
                insidePlot = true;
                break;
            }
        }

        if (!insidePlot)
        {
            return new PlacementStatus(false, "请把建筑完整放在己方的建造区内。");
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
                return new PlacementStatus(false, "这里和已有建筑重叠，请换个位置。");
            }
        }

        return new PlacementStatus(true, string.Empty);
    }

    /// <summary>Starts a root building at an explicit free-form position.</summary>
    public bool TryPlayerPlace(
        string buildingId,
        double centerX,
        double centerY,
        out string message)
    {
        if (!TryResolvePlayerPlacementDefinition(buildingId, out var definition, out var resolveError))
        {
            message = resolveError;
            return false;
        }

        var isNuclearLauncher = buildingId == NuclearLauncherBuildingId;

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

    /// <summary>
    /// Read-only start eligibility (special vault/nuclear rules + CheckCanStart tech,
    /// slot, legendary food and gold/lumber checks). Never mutates simulation state.
    /// </summary>
    public bool CheckPlayerPlacementStart(string buildingId, out string message, out int goldCost)
    {
        goldCost = 0;
        if (!TryResolvePlayerPlacementDefinition(buildingId, out var definition, out var resolveError))
        {
            message = resolveError;
            return false;
        }

        goldCost = definition.GoldCost;
        if (!CheckCanStart(Player, definition, out var reason, out _, out _))
        {
            message = reason;
            return false;
        }

        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Read-only combined check (start rules + geometry/overlap) shared with the map
    /// placement preview so preview color/label match TryPlayerPlace exactly.
    /// </summary>
    public bool CheckPlayerPlacement(
        string buildingId,
        double centerX,
        double centerY,
        out string message,
        out int goldCost)
    {
        if (!CheckPlayerPlacementStart(buildingId, out message, out goldCost))
        {
            return false;
        }

        var placement = CheckPlacement(FactionId.Player, centerX, centerY);
        if (!placement.Valid)
        {
            message = placement.Reason;
            return false;
        }

        message = string.Empty;
        return true;
    }

    /// <summary>Exact gold cost charged on placement (never falls back to 0 for h012/h06K).</summary>
    public int GetPlayerPlacementGoldCost(string buildingId)
    {
        if (TryResolvePlayerPlacementDefinition(buildingId, out var definition, out _))
        {
            return definition.GoldCost;
        }

        return _data.GetBuilding(buildingId).GoldCost;
    }

    private bool TryResolvePlayerPlacementDefinition(
        string buildingId,
        out BuildingDefinition definition,
        out string errorMessage)
    {
        // h012 and h06K are production-only raw structures rather than
        // members of the canonical 17-action slice. The player may place them
        // freely through the same lane-zone pipeline as any other root.
        var playerProduction = _playerSlice.ProductionRules;
        var isNuclearLauncher = buildingId == NuclearLauncherBuildingId &&
            playerProduction?.BuildingCombat.ContainsKey(NuclearLauncherBuildingId) == true;
        if (isNuclearLauncher)
        {
            if (!IsNuclearModeEnabled)
            {
                definition = null!;
                errorMessage = "核弹发射器仅在主菜单开启“核战模式”后可用。";
                return false;
            }

            if (Player.NuclearLauncherStock <= 0)
            {
                var waitSeconds = Player.NuclearLauncherStockRegenTicksRemaining * SimConstants.SecondsPerTick;
                definition = null!;
                errorMessage = $"核弹发射器库存不足（0/{NuclearLauncherMaxStock}），约 {waitSeconds:0} 秒后恢复 1 枚。";
                return false;
            }

            definition = _data.GetBuilding(buildingId);
            errorMessage = string.Empty;
            return true;
        }

        if (buildingId == "h012" && playerProduction?.BuildingCombat.ContainsKey("h012") == true)
        {
            definition = _data.GetBuilding(buildingId);
            errorMessage = string.Empty;
            return true;
        }

        if (buildingId is "h012" or NuclearLauncherBuildingId)
        {
            definition = null!;
            errorMessage = "当前种族的商店/核战系统不提供该生产建筑。";
            return false;
        }

        definition = GetSliceBuildingDefinition(buildingId, FactionId.Player);
        errorMessage = string.Empty;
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

    public bool HasAnyPlayerSpawner() =>
        _slice.IsProduction &&
        Player.Slots.Any(b => b is { IsDestroyed: false, IsUnderConstruction: false, SpawnIntervalTicks: > 0 } &&
                              b.Definition.SpawnUnitId is not null);

    public bool HasAnyPlayerAutoSpawnEnabled() =>
        _slice.IsProduction &&
        Player.Slots.Any(b => b is { IsDestroyed: false, IsUnderConstruction: false, SpawnIntervalTicks: > 0, IsAutoSpawnEnabled: true } &&
                              b.Definition.SpawnUnitId is not null);

    /// <summary>Toggles automatic spawning for all completed player spawner buildings.</summary>
    public bool TrySetAllPlayerAutoSpawn(bool enabled, out string message)
    {
        if (!_slice.IsProduction)
        {
            message = "当前规则不支持全局切换自动出兵。";
            return false;
        }

        var total = 0;
        var changed = 0;
        foreach (var building in Player.Slots)
        {
            if (building is null || building.IsDestroyed || building.IsUnderConstruction ||
                building.SpawnIntervalTicks <= 0 || building.Definition.SpawnUnitId is null)
            {
                continue;
            }

            total++;
            if (building.IsAutoSpawnEnabled != enabled)
            {
                building.IsAutoSpawnEnabled = enabled;
                changed++;
            }
        }

        if (total == 0)
        {
            message = "尚无已完工的产兵建筑。";
            return false;
        }

        message = enabled
            ? $"已恢复全部 {total} 座兵营自动出兵（变动 {changed} 座）。"
            : $"已暂停全部 {total} 座兵营自动出兵（变动 {changed} 座，按 G 恢复）。";
        return true;
    }

    /// <summary>
    /// Upgrades the selected building using its direct upgrade target, or the
    /// first affordable branch when the building has multiple upgrade branches.
    /// </summary>
    public bool TryQuickUpgradePlayerBuilding(int slotIndex, out string message)
    {
        if (slotIndex < 0 || slotIndex >= Player.Slots.Count ||
            Player.Slots[slotIndex] is not { IsDestroyed: false } building)
        {
            message = "请先选中一座己方建筑。";
            return false;
        }

        if (building.IsUnderConstruction)
        {
            message = "当前建筑正在施工中。";
            return false;
        }

        var candidates = new List<BuildingDefinition>();
        foreach (var bid in _playerSlice.Buildings)
        {
            var def = _data.GetBuilding(bid);
            if (string.Equals(def.PreviousBuildingId, building.Definition.Id, StringComparison.Ordinal))
            {
                candidates.Add(def);
            }
        }

        if (candidates.Count == 0)
        {
            message = "当前建筑已达最高级或无可升级项。";
            return false;
        }

        if (candidates.Count == 1)
        {
            return TryPlayerUpgrade(candidates[0].Id, slotIndex, out message);
        }

        // Multiple mutually exclusive upgrade branches: never spend the player's
        // gold on an arbitrary branch chosen by list order. Ask for an explicit card.
        var branchNames = string.Join(" / ", candidates.Select(c => c.Name));
        message = $"存在多个升级分支（{branchNames}），请点击底部对应升级卡选择，快捷升级不会自动替选分支。";
        return false;
    }

    private void RecordCombatPopup(
        FactionId owner,
        CombatPopupKind kind,
        double x,
        double y,
        int value,
        int impactDelayTicks = 0)
    {
        if (_combatPopups.Count >= MaxCombatPopups)
        {
            _combatPopups.RemoveAt(0);
        }

        _nextCombatPopupId++;
        _combatPopups.Add(new CombatPopupEvent(_nextCombatPopupId, Tick, owner, kind, x, y, value, Math.Max(0, impactDelayTicks)));
    }

    /// <summary>
    /// Read-only sidecar writer for UnitHitFxEvent (never calls RNG, never mutates damage/HP).
    /// Direction is anchored so TargetX - SourceX always points away from the attacker.
    /// </summary>
    private void RecordUnitHitFx(
        UnitState target,
        double amount,
        double damageFraction,
        UnitState? killer,
        HitFeedbackContext context)
    {
        _nextUnitHitFxId++;
        var sx = context.SourceX ?? killer?.X ?? target.X;
        var sy = context.SourceY ?? killer?.Y ?? target.Y;
        if (Math.Abs(target.X - sx) < 1e-6)
        {
            var pushDir = target.Owner == FactionId.Player ? 1.0 : -1.0;
            sx = target.X - pushDir * 16.0;
        }

        _unitHitFx.Add(new UnitHitFxEvent(
            EventId: _nextUnitHitFxId,
            Tick: Tick,
            SourceInstanceId: context.SourceInstanceId ?? killer?.InstanceId,
            SourceX: sx,
            SourceY: sy,
            TargetInstanceId: target.InstanceId,
            TargetX: target.X,
            TargetY: target.Y,
            Amount: Math.Max(0.0, amount),
            DamageFraction: Math.Max(0.0, damageFraction),
            Category: context.Category,
            IsCrit: context.IsCrit,
            IsBash: context.IsBash,
            IsBackstab: context.IsBackstab,
            WasEvaded: context.WasEvaded,
            FullyAbsorbedByShield: context.FullyAbsorbedByShield,
            ImpactDelayTicks: Math.Max(0, context.ImpactDelayTicks),
            AttackFxEventId: context.AttackFxEventId,
            Element: context.Element,
            TargetMaterial: HitMaterialCatalog.ResolveForUnit(target.Definition),
            ShieldAbsorbedAmount: Math.Max(0.0, context.ShieldAbsorbedAmount)));
    }

    private void RecordBuildingHitFx(
        FactionId owner,
        double centerX,
        double centerY,
        double radius,
        double amount,
        bool isDestroyed,
        bool isCastle,
        int impactDelayTicks = 0,
        int slotIndex = -1)
    {
        _nextBuildingHitFxId++;
        _buildingHitFx.Add(new BuildingHitFxEvent(
            EventId: _nextBuildingHitFxId,
            Tick: Tick,
            Owner: owner,
            TargetX: centerX,
            TargetY: centerY,
            Radius: radius,
            Amount: Math.Max(0.0, amount),
            IsDestroyed: isDestroyed,
            IsCastle: isCastle,
            ImpactDelayTicks: Math.Max(0, impactDelayTicks),
            SlotIndex: slotIndex));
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
        message = $"已将 {building.Definition.Name} 移到新落点；之后的新单位仍从中央战线出兵。";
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

    public void Step()
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        Tick++;
        _stepDamageEvents.Clear();
        _attackFx.RemoveAll(attack => Tick - attack.Tick > AttackFxCatalog.MaxEventAgeTicks);
        _abilityFx.RemoveAll(fx => Tick - fx.Tick > AbilityFxCatalog.MaxEventAgeTicks);
        _combatPopups.RemoveAll(p => Tick - p.Tick > CombatPopupLifetimeTicks + p.ImpactDelayTicks);
        _unitHitFx.RemoveAll(ev => Tick - ev.ImpactTick > HitFxCatalog.MaxEventAgeTicks);
        _buildingHitFx.RemoveAll(ev => Tick - ev.ImpactTick > HitFxCatalog.MaxEventAgeTicks);
        _techCompletedEvents.RemoveAll(e => Tick - e.Tick > HitFxCatalog.MaxEventAgeTicks);
        _buildingCompletedEvents.RemoveAll(e => Tick - e.Tick > HitFxCatalog.MaxEventAgeTicks);
        _laneOwnerChangedEvents.RemoveAll(e => Tick - e.Tick > HitFxCatalog.MaxEventAgeTicks);
        _laneIncomeSettledEvents.RemoveAll(e => Tick - e.Tick > HitFxCatalog.MaxEventAgeTicks);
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
            UpdateTacticalStrikes();
        }

        // UpdateUnits or a resolved nuclear blast may destroy the enemy
        // castle and set Outcome mid-tick. Once that happens the rest of this
        // tick is frozen too: no burn/stun advance, no new periodic cast, no
        // projectile movement/hit, cleanup or lane recount. Later Step() calls
        // return at the top for the same reason.
        if (Outcome == BattleOutcome.Ongoing)
        {
            _statuses.AdvanceWithKind(_units, ApplyStatusDamageWithKind);
            FireExplosiveStaves();
            UpdateOrcWards();
            UpdatePeriodicAbilities();
            _projectiles.Step(SimConstants.SecondsPerTick, OnPeriodicProjectileHit, ApplyItemSpellDamage);
            UpdateMechanicalProjectiles();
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
        var control = GetIncomeMultiplier(faction.Id);
        var payout = ComputeIncomeGold(faction, control);
        var payoutWithoutLane = ComputeIncomeGold(faction, 1.0);
        var bonusGold = payout - payoutWithoutLane;
        faction.Gold += payout;
        if (bonusGold > 0)
        {
            _totalLaneBonusGold[(int)faction.Id] += bonusGold;
        }

        _laneIncomeSettledEvents.Add(new LaneIncomeSettledEvent(
            ++_nextLaneIncomeEventId,
            Tick,
            faction.Id,
            GetLaneOwner(),
            payout,
            bonusGold));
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
                var previousOwner = _laneOwners[laneIndex];
                _laneOwners[laneIndex] = claimant;
                _laneOwnerChangedEvents.Add(new LaneOwnerChangedEvent(
                    ++_nextLaneOwnerEventId,
                    Tick,
                    previousOwner,
                    claimant.Value));
            }
        }
    }

    private void UpdateBuildings(FactionState faction)
    {
        var rules = SliceOf(faction.Id).ProductionRules;
        var maxAliveUnits = GetMaxAliveUnits(faction.Id);
        var gateWave = rules?.GateWave;
        var gatePressure = gateWave is { Enabled: true } && IsGateUnderPressure(faction.Id, gateWave.Radius);
        if (!gatePressure)
        {
            faction.GateWaveHoldStartTick = -1;
        }

        List<(int SlotIndex, BuildingState Building)>? readyProducers = null;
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

            if (!IsGateWaveProducer(building))
            {
                continue;
            }

            if (maxAliveUnits > 0 && GetAliveUnitCount(faction.Id) >= maxAliveUnits)
            {
                // Hold the timer while the field is full so a winning army
                // cannot bank an unbounded pile at the enemy gate.
                continue;
            }

            if (building.SpawnRemainingTicks > 0)
            {
                building.SpawnRemainingTicks--;
            }

            if (building.SpawnRemainingTicks > 0)
            {
                continue;
            }

            if (gatePressure)
            {
                // Hold ready producers for the bounded wave release below.
                continue;
            }

            readyProducers ??= new List<(int, BuildingState)>();
            readyProducers.Add((index, building));
        }

        if (readyProducers is not null)
        {
            // When multiple producers become ready on the same tick (especially right
            // as a population slot frees up), let higher-tier producers spawn first.
            readyProducers.Sort((a, b) =>
            {
                var byTier = b.Building.Definition.RequiredTechLevel.CompareTo(a.Building.Definition.RequiredTechLevel);
                return byTier != 0 ? byTier : a.SlotIndex.CompareTo(b.SlotIndex);
            });
            foreach (var item in readyProducers)
            {
                if (maxAliveUnits > 0 && GetAliveUnitCount(faction.Id) >= maxAliveUnits)
                {
                    break;
                }

                SpawnUnitFromBuilding(item.Building, faction);
                item.Building.SpawnRemainingTicks = item.Building.SpawnIntervalTicks;
            }
        }

        if (gateWave is { Enabled: true } && gatePressure &&
            maxAliveUnits > 0 && GetAliveUnitCount(faction.Id) >= maxAliveUnits)
        {
            return;
        }

        if (gateWave is { Enabled: true } && gatePressure && HasReadyGateWaveProducer(faction))
        {
            if (faction.GateWaveHoldStartTick < 0)
            {
                faction.GateWaveHoldStartTick = Tick;
            }

            var holdTicks = ToTicks(gateWave.HoldSeconds);
            if (AllGateWaveProducersReady(faction) || Tick - faction.GateWaveHoldStartTick >= holdTicks)
            {
                ReleaseGateWave(faction, maxAliveUnits);
            }
        }
    }

    private static bool IsGateWaveProducer(BuildingState building) =>
        !building.IsUnderConstruction && !building.IsDestroyed &&
        building.NorthFrozenTicksRemaining <= 0 &&
        building.IsAutoSpawnEnabled && building.SpawnIntervalTicks > 0 &&
        building.Definition.SpawnUnitId is not null;

    private bool IsGateUnderPressure(FactionId owner, double radius)
    {
        var frontX = owner == FactionId.Player
            ? BattleGeometry.PlayerCastleFrontX
            : BattleGeometry.EnemyCastleFrontX;
        var radiusSquared = radius * radius + 1e-6;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner == owner)
            {
                continue;
            }

            var dx = unit.X - frontX;
            var dy = unit.Y - BattleGeometry.SingleLaneCenterY;
            if (dx * dx + dy * dy <= radiusSquared)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasReadyGateWaveProducer(FactionState faction)
    {
        foreach (var building in faction.SlotsMutable)
        {
            if (building is not null && IsGateWaveProducer(building) && building.SpawnRemainingTicks <= 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool AllGateWaveProducersReady(FactionState faction)
    {
        var any = false;
        foreach (var building in faction.SlotsMutable)
        {
            if (building is null || !IsGateWaveProducer(building))
            {
                continue;
            }

            any = true;
            if (building.SpawnRemainingTicks > 0)
            {
                return false;
            }
        }

        return any;
    }

    private void ReleaseGateWave(FactionState faction, int maxAliveUnits)
    {
        var ready = new List<(int SlotIndex, BuildingState Building)>();
        for (var index = 0; index < faction.SlotsMutable.Length; index++)
        {
            var building = faction.SlotsMutable[index];
            if (building is null || !IsGateWaveProducer(building) || building.SpawnRemainingTicks > 0)
            {
                continue;
            }

            ready.Add((index, building));
        }

        ready.Sort((a, b) =>
        {
            var byTier = b.Building.Definition.RequiredTechLevel.CompareTo(a.Building.Definition.RequiredTechLevel);
            return byTier != 0 ? byTier : a.SlotIndex.CompareTo(b.SlotIndex);
        });
        foreach (var item in ready)
        {
            if (maxAliveUnits > 0 && GetAliveUnitCount(faction.Id) >= maxAliveUnits)
            {
                break;
            }

            SpawnUnitFromBuilding(item.Building, faction);
            item.Building.SpawnRemainingTicks = item.Building.SpawnIntervalTicks;
        }

        faction.GateWaveHoldStartTick = -1;
    }

    /// <summary>Living units currently on the field for the given faction.</summary>
    public int GetAliveUnitCount(FactionId owner)
    {
        var count = 0;
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.Owner == owner)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Configured living-unit cap for the faction; zero disables the cap.</summary>
    public int GetMaxAliveUnits(FactionId owner)
    {
        var baseCap = SliceOf(owner).ProductionRules?.MaxAliveUnits ?? 0;
        if (baseCap > 0 && _mutators.HighPopulation)
        {
            return Math.Max(baseCap, MatchMutators.HighPopulationMinCap);
        }

        return baseCap;
    }

    /// <summary>True while the faction is at its living-unit cap and production timers are held.</summary>
    public bool IsUnitPopulationFull(FactionId owner)
    {
        var maxAliveUnits = GetMaxAliveUnits(owner);
        return maxAliveUnits > 0 && GetAliveUnitCount(owner) >= maxAliveUnits;
    }

    public int GetLumberRefund(BuildingDefinition definition)
    {
        var slice = _data.TryGetRaceSlice(definition.Race, out var raceSlice) ? raceSlice : _slice;
        return ComputeLumberRefund(slice, definition);
    }

    public static int ComputeLumberRefund(SliceConfig slice, BuildingDefinition definition)
    {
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

        building.SpawnIntervalTicks = IntervalTicksFor(definition, faction.Id);
        building.SpawnRemainingTicks = building.SpawnIntervalTicks;
        building.IsAutoSpawnEnabled = true;
        OnMechanicalBuildingCompleted(building);
        if (building.SpawnIntervalTicks > 0 && slice.SpawnImmediatelyOnCompletion)
        {
            SpawnUnitFromBuilding(building, faction);
        }

        var isNewConstruction = definition.PreviousBuildingId is null && definition.Id != NuclearLauncherBuildingId;
        _buildingCompletedEvents.Add(new BuildingCompletedEvent(
            ++_nextBuildingCompletedEventId,
            Tick,
            faction.Id,
            building.CenterX,
            building.CenterY,
            definition.PreviousBuildingId is not null,
            isNewConstruction,
            definition.Id));
    }

    private int IntervalTicksFor(BuildingDefinition definition, FactionId owner = FactionId.Enemy)
    {
        if (_slice.IsProduction && definition.SpawnUnitId is null)
        {
            return 0;
        }

        var unit = _data.GetUnit(
            definition.SpawnUnitId
            ?? throw new InvalidOperationException($"Building '{definition.Id}' has no spawn unit."));
        var slice = _data.TryGetRaceSlice(definition.Race, out var raceSlice) ? raceSlice : _slice;
        var baseTicks = slice.ProductionRules?.SpawnIntervalSecondsByBuildingId.TryGetValue(definition.Id, out var overrideSeconds) == true &&
            overrideSeconds > 0
            ? ToTicks(overrideSeconds)
            : ToTicks(unit.SpawnIntervalSeconds);
        if (owner == FactionId.Player && _expedition is { PlayerSpawnIntervalFactor: < 0.9999 })
        {
            return Math.Max(SimConstants.TicksPerSecond, (int)Math.Round(baseTicks * _expedition.PlayerSpawnIntervalFactor));
        }

        return baseTicks;
    }

    private void SpawnUnitFromBuilding(BuildingState building, FactionState faction)
    {
        var definition = _data.GetUnit(
            building.Definition.SpawnUnitId
            ?? throw new InvalidOperationException(
                $"Building '{building.Definition.Id}' has no spawn unit."));

        var lane = building.Lane;
        var production = SliceOf(faction.Id).ProductionRules;
        var cap = GetMaxAliveUnits(faction.Id);
        if (cap > 0 && GetAliveUnitCount(faction.Id) >= cap)
        {
            // Immediate construction spawns and temple duplicates must obey
            // the same field cap as the regular production timer.
            return;
        }

        definition = ChaosSpawnDefinitionOverride(building, definition);
        int? variantTier =
            !string.Equals(definition.Id, building.Definition.SpawnUnitId, StringComparison.Ordinal) &&
            !_unitTechTiers.ContainsKey(definition.Id)
                ? building.Definition.RequiredTechLevel
                : null;
        var spawnedUnit = SpawnUnitInstance(faction, definition, lane, inheritedTechTier: variantTier);
        ApplyMechanicalSpawnBuffs(spawnedUnit, building);
        if (production?.NagaRules is { } nagaSpawnRules &&
            nagaSpawnRules.FishDoubleSpawnUnitIds.Contains(definition.Id, StringComparer.Ordinal) &&
            (cap <= 0 || GetAliveUnitCount(faction.Id) < cap))
        {
            // Murloc double spawn.
            var extraMurloc = SpawnUnitInstance(faction, definition, lane, spawnedUnit, variantTier);
            ApplyMechanicalSpawnBuffs(extraMurloc, building);
        }

        if (production is not null && !definition.AbilityIds.Contains("A07H"))
        {
            var completedTemples = faction.Slots
                .OfType<BuildingState>()
                .Where(slot => !slot.IsUnderConstruction &&
                               !slot.IsDestroyed &&
                               slot.Definition.Id == "h05G")
                .ToArray();
            foreach (var temple in completedTemples)
            {
                if (cap > 0 && GetAliveUnitCount(faction.Id) >= cap)
                {
                    break;
                }

                if (RollChance(production.HeroTempleDuplicateChancePercent))
                {
                    var duplicate = SpawnUnitInstance(faction, definition, lane, spawnedUnit, variantTier);
                    ApplyMechanicalSpawnBuffs(duplicate, building);
                    temple.FunctionalTriggerCount++;
                    temple.FunctionalUnitsAffected++;
                    temple.LastFunctionalTriggerTick = Tick;
                    RecordFactionAbilityFx(
                        AbilityFxKind.GraceRevive,
                        faction.Id,
                        temple.CenterX,
                        temple.CenterY,
                        duplicate.X,
                        duplicate.Y,
                        48.0);
                }
            }
        }
    }

    private UnitState SpawnUnitInstance(
        FactionState faction,
        UnitDefinition definition,
        BattleLane lane,
        UnitState? spawnedUnit = null,
        int? inheritedTechTier = null)
    {
        _nextUnitInstanceId++;
        var x = spawnedUnit?.X ?? (faction.Id == FactionId.Player
            ? BattleGeometry.PlayerSpawnX
            : BattleGeometry.EnemySpawnX);
        var y = spawnedUnit?.Y ?? BattleGeometry.SpawnY(lane, _laneSpawnSequence[(int)faction.Id, (int)lane]++);
        var tuning = SliceOf(faction.Id).ProductionRules?.CombatTuning;
        var unit = new UnitState(_nextUnitInstanceId, faction.Id, definition, lane, x, y, tuning)
        {
            TechTierOverride = inheritedTechTier,
        };
        if (faction.Id == FactionId.Player && _expedition is not null)
        {
            if (Math.Abs(_expedition.PlayerUnitHpMultiplier - 1.0) > 1e-4)
            {
                unit.TuningMaxHpScale *= _expedition.PlayerUnitHpMultiplier;
                unit.Hp = unit.MaxHp;
            }

            if (Math.Abs(_expedition.PlayerUnitDamageMultiplier - 1.0) > 1e-4)
            {
                unit.TuningWeaponDamageScale *= _expedition.PlayerUnitDamageMultiplier;
            }
        }
        var protectionSeconds = SliceOf(faction.Id).ProductionRules?.SpawnProtectionSeconds ?? 0.0;
        if (protectionSeconds > 0)
        {
            unit.SpawnProtectionTicksRemaining = Math.Max(1, ToTicks(protectionSeconds));
        }
        if (definition.ManaStart > 0)
        {
            unit.Mana = Math.Min(definition.ManaMax, definition.ManaStart);
        }

        _units.Add(unit);
        faction.UnitsSpawned++;
        return unit;
    }

    /// <summary>
    /// Spawn a summoned unit at an explicit arena position (ring offsets, corpse
    /// positions). Callers outside UpdateUnits' per-unit loop only.
    /// </summary>
    private UnitState SpawnSummonedUnitAt(
        FactionId owner,
        UnitDefinition definition,
        double x,
        double y,
        double? lifetimeSeconds = null,
        bool grantSpawnProtection = false,
        int? inheritedTechTier = null)
    {
        var lane = BattleGeometry.LaneForY(y);
        var unit = SpawnUnitInstance(GetFaction(owner), definition, lane, inheritedTechTier: inheritedTechTier);
        unit.X = Math.Clamp(x, BattleGeometry.PlayerCastleFrontX + 1.0, BattleGeometry.EnemyCastleFrontX - 1.0);
        unit.Y = y;
        if (!grantSpawnProtection)
        {
            unit.SpawnProtectionTicksRemaining = 0;
        }

        if (lifetimeSeconds is double life && life > 0)
        {
            unit.ExpiresAtTick = Tick + ToTicks(life);
        }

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
        var voodooShred = target.VoodooArmorShredTicksRemaining > 0
            ? target.VoodooArmorShredAmount
            : 0.0;
        var faerieFire = target.FaerieFireTicksRemaining > 0
            ? target.FaerieFireArmorReduction
            : 0.0;
        return ArmorFormula.DamageFactor(
            target.Definition.Armor + _armorAuras.GetBonusArmor(target.InstanceId) +
            ProductionArmorBonus(target) + target.MechArmorBonus + target.ShieldArmorBonus +
            (target.Definition.ProductionAbilities.Carapace?.ArmorBonus ?? 0.0) -
            voodooShred - faerieFire - bloodMoon -
            ChaosEnemyArmorShred(target) - UndeadEnemyArmorShred(target) - FallenEnemyArmorShred(target));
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
            unit.CurrentTargetInstanceId = null;
            unit.CurrentAttackTargetX = null;
            if (Outcome != BattleOutcome.Ongoing)
            {
                break;
            }

            if (unit.Hp < unit.MaxHp)
            {
                var regen = unit.Definition.HpRegen + ProductionHpRegenBonus(unit) +
                            MechanicalUnitRegenBonus(unit) +
                            NagaCoralUnitRegenBonus(unit) +
                            (unit.Definition.Abilities.HealingAura?.HpPerSecond ?? 0.0);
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

            if (unit.SpawnProtectionTicksRemaining > 0)
            {
                unit.SpawnProtectionTicksRemaining--;
            }

            if (unit.RootTicksRemaining > 0)
            {
                unit.RootTicksRemaining--;
            }

            if (unit.VenomTicksRemaining > 0)
            {
                unit.VenomTicksRemaining--;
            }

            if (unit.GroundedTicksRemaining > 0)
            {
                unit.GroundedTicksRemaining--;
            }

            if (unit.VoodooArmorShredTicksRemaining > 0)
            {
                unit.VoodooArmorShredTicksRemaining--;
                if (unit.VoodooArmorShredTicksRemaining == 0)
                {
                    unit.VoodooArmorShredAmount = 0.0;
                }
            }

            if (unit.NorthWeakenTicksRemaining > 0)
            {
                unit.NorthWeakenTicksRemaining--;
                if (unit.NorthWeakenTicksRemaining == 0)
                {
                    unit.NorthWeakenDamageFactor = 1.0;
                }
            }

            if (unit.SlowTicksRemaining > 0)
            {
                unit.SlowTicksRemaining--;
                if (unit.SlowTicksRemaining == 0)
                {
                    unit.SlowMoveSpeedFactor = 1.0;
                    unit.SlowAttackSpeedFactor = 1.0;
                }
            }

            if (unit.FaerieFireTicksRemaining > 0)
            {
                unit.FaerieFireTicksRemaining--;
                if (unit.FaerieFireTicksRemaining == 0)
                {
                    unit.FaerieFireArmorReduction = 0.0;
                }
            }

            if (unit.SleepTicksRemaining > 0)
            {
                unit.SleepTicksRemaining--;
            }

            if (unit.SheepTicksRemaining > 0)
            {
                unit.SheepTicksRemaining--;
            }

            if (unit.PhoenixMarkTicksRemaining > 0)
            {
                unit.PhoenixMarkTicksRemaining--;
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

            if (IsElfIncapacitated(unit))
            {
                // Asleep, sheeped or phased: no movement, attack or cast.
                continue;
            }

            if (unit.SpawnProtectionTicksRemaining > 0)
            {
                // Spawn-protected units are still materializing: they hold
                // position and do not attack or cast until protection reaches
                // zero. This stops fresh defenders from acting invisibly while
                // attackers are shelling the castle, and prevents them from
                // moving out of an attacker's weapon range before the normal
                // per-tick unit-target pass can reacquire them.
                continue;
            }

            var target = FindTargetUnit(unit, out var unitAttack);
            if (target is not null && unitAttack is not null)
            {
                unit.CurrentTargetInstanceId = target.InstanceId;
                unit.CurrentAttackTargetX = target.X;
                if (unit.AttackCooldownTicksRemaining == 0)
                {
                    var unitAttackFx = RecordAttackFxWithFeedback(unit, target, defender: null, unitAttack);
                    ApplyAttackToUnitWithFeedback(unit, target, unitAttack, unitAttackFx, unitAttackFx?.ImpactDelayTicks ?? 0);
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
                unit.CurrentAttackTargetX = enemy.Id == FactionId.Player
                    ? BattleGeometry.PlayerCastleFrontX - 84.0
                    : BattleGeometry.EnemyCastleFrontX + 84.0;
                if (unit.AttackCooldownTicksRemaining == 0 && !IsCastleInvulnerable(enemy.Id))
                {
                    var castleAttackFx = RecordAttackFxWithFeedback(unit, target: null, defender: enemy, castleAttack);
                    ApplyAttackToCastleWithFeedback(unit, enemy, castleAttack, castleAttackFx, castleAttackFx?.ImpactDelayTicks ?? 0);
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

    private void RecordAttackFx(UnitState attacker, UnitState? target, FactionState? defender) =>
        RecordAttackFxWithFeedback(attacker, target, defender, null);

    private AttackFxEvent? RecordAttackFxWithFeedback(
        UnitState attacker,
        UnitState? target,
        FactionState? defender,
        AttackProfile? attack = null)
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
            // Aim just inside the painted castle's front wall.
            toX = defender.Id == FactionId.Player
                ? BattleGeometry.PlayerCastleFrontX - 84.0
                : BattleGeometry.EnemyCastleFrontX + 84.0;
            toY = BattleGeometry.LaneCenterY(attacker.Lane);
        }
        else
        {
            return null;
        }

        var profile = AttackFxCatalog.ResolveForAttack(attacker.Definition, attack);
        var worldDistance = double.Hypot(toX - attacker.X, toY - attacker.Y);
        var cooldownSeconds = attack?.CooldownSeconds ?? attacker.Definition.PrimaryAttack.CooldownSeconds;
        _nextAttackFxId++;
        var fxEvent = new AttackFxEvent(
            EventId: _nextAttackFxId,
            Tick: Tick,
            Owner: attacker.Owner,
            AttackerInstanceId: attacker.InstanceId,
            UnitId: attacker.Definition.Id,
            Profile: profile,
            TargetInstanceId: targetInstanceId,
            FromX: attacker.X,
            FromY: attacker.Y,
            ToX: toX,
            ToY: toY,
            Weapon: attack ?? attacker.Definition.PrimaryAttack,
            EffectiveCooldownSeconds: cooldownSeconds,
            ImpactDelayTicks: profile.ImpactDelayTicks(worldDistance));
        _attackFx.Add(fxEvent);
        return fxEvent;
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
            if (unit.StunTicksRemaining > 0 || unit.SpawnProtectionTicksRemaining > 0 ||
                IsElfIncapacitated(unit))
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
                IsHiddenFrom(caster, other) ||
                IsPhaseShifted(other) ||
                other.SpawnProtectionTicksRemaining > 0 ||
                !periodic.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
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
                IsHiddenFrom(attacker, other) ||
                IsPhaseShifted(other) ||
                other.SpawnProtectionTicksRemaining > 0)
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
                other.EffectiveTargetType,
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

    private double UnitStepPerTick(UnitState unit) =>
        GetCurrentMoveSpeedPerSecond(unit) * SimConstants.SecondsPerTick;

    /// <summary>
    /// Current effective ground speed (px/s) including defense form factor, item/tech/production multipliers,
    /// venom slow, wind-walk stealth haste, berserk and endgame scaling (86.8.4 R2: `run` state reads actual speed).
    /// </summary>
    public double GetCurrentMoveSpeedPerSecond(UnitState unit)
    {
        var itemHorn = GetFaction(unit.Owner).HasItemAura("I00A") ? 1.0 + ItemSpeedHornMoveBonus : 1.0;
        var venom = unit.VenomTicksRemaining > 0 ? unit.VenomMoveSpeedFactor : 1.0;
        var stealth = unit.IsStealthed && unit.Definition.Abilities.WindWalk is { } walk
            ? 1.0 + walk.MoveSpeedBonus
            : 1.0;
        var berserk = Tick < unit.BerserkExpiresAtTick && unit.Definition.Abilities.Berserk is { } rage
            ? 1.0 + rage.MoveSpeedBonus
            : 1.0;
        return unit.EffectiveMoveSpeed * itemHorn * ProductionMoveSpeedFactor(unit) * venom * stealth * berserk *
               EndgameMoveSpeedFactor;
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

    private void ApplyAttackToUnit(UnitState attacker, UnitState target, AttackProfile attack) =>
        ApplyAttackToUnitWithFeedback(attacker, target, attack, null, 0);

    private void ApplyAttackToUnitWithFeedback(
        UnitState attacker,
        UnitState target,
        AttackProfile attack,
        AttackFxEvent? fxEvent,
        int impactDelayTicks)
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
        var attackFxEventId = fxEvent?.EventId ?? 0;

        if (ChaosAttackMisses(attacker, target))
        {
            if (fxEvent is not null)
            {
                fxEvent.Evaded = true;
            }

            RecordUnitHitFx(target, 0.0, 0.0, attacker, new HitFeedbackContext(UnitHitCategory.Weapon)
            {
                WasEvaded = true,
                ImpactDelayTicks = impactDelayTicks,
                AttackFxEventId = attackFxEventId,
            });
            RecordCombatPopup(target.Owner, CombatPopupKind.Evade, target.X, target.Y, 0, impactDelayTicks);
            return;
        }

        // 1. Evasion (AEev) only avoids weapon attacks; a miss consumes no damage dice.
        foreach (var evasion in targetAbilities.Evasions)
        {
            if (evasion.AppliesTo(target.EffectiveTargetType) &&
                AbilityRules.Evades(evasion.EvasionChance * 100.0, ref _rng))
            {
                if (fxEvent is not null)
                {
                    fxEvent.Evaded = true;
                }

                RecordUnitHitFx(target, 0.0, 0.0, attacker, new HitFeedbackContext(UnitHitCategory.Weapon)
                {
                    WasEvaded = true,
                    ImpactDelayTicks = impactDelayTicks,
                    AttackFxEventId = attackFxEventId,
                });
                RecordCombatPopup(target.Owner, CombatPopupKind.Evade, target.X, target.Y, 0, impactDelayTicks);
                return;
            }
        }

        var rawDamage = RollOutgoingWeaponDamage(attacker, attack) * UnitWeaponDamageScale(attacker, target) *
                        ChaosWeaponDamageFactor(attacker) * FallenWeaponDamageFactor(attacker);
        var defense = targetAbilities.Defense;

        // 2. Adef reflects ranged pierce back as the base attack hit. Reflected
        // damage never re-rolls crit/bash/evasion/reflect and ignores armor.
        if (defense is not null &&
            AbilityRules.IsRangedPierce(attack) &&
            AbilityRules.Reflects(defense.RangedPierceReflectChancePercent, ref _rng))
        {
            RecordCombatPopup(target.Owner, CombatPopupKind.Reflect, target.X, target.Y, (int)Math.Round(rawDamage), impactDelayTicks);
            DamageUnitWithFeedback(attacker, rawDamage, target.Owner, target, new HitFeedbackContext(UnitHitCategory.Reflect)
            {
                ImpactDelayTicks = impactDelayTicks,
                AttackFxEventId = attackFxEventId,
            });
            return;
        }

        var bashBonus = 0.0;
        var bashDurationSeconds = 0.0;
        string? bashAbilityId = null;
        string? bashCode = null;
        var isCrit = false;

        // Proc passives roll once per eligible target, in the candidate's
        // canonical ability order. Only supported on-attack primitives are
        // materialized in UnitDefinition.Passives.
        foreach (var passive in attacker.Definition.Passives)
        {
            if (!passive.AppliesTo(target.EffectiveTargetType) ||
                !RollChance(passive.ChancePercent))
            {
                continue;
            }

            if (passive.Code == "AOcr")
            {
                rawDamage *= passive.Multiplier;
                isCrit = true;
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
        var hpBeforeHit = target.Hp;
        DamageUnitWithFeedback(
            target,
            ApplyWeaponFlatDamageRule(target, rawDamage * defenseFactor * multiplier * armorFactor),
            attacker.Owner,
            attacker,
            new HitFeedbackContext(UnitHitCategory.Weapon)
            {
                IsCrit = isCrit,
                ImpactDelayTicks = impactDelayTicks,
                AttackFxEventId = attackFxEventId,
            });
        var dealt = hpBeforeHit - target.Hp;
        if (isCrit && dealt >= 1.0)
        {
            RecordCombatPopup(attacker.Owner, CombatPopupKind.Crit, target.X, target.Y, (int)Math.Round(dealt), impactDelayTicks);
        }

        ApplyElfLifesteal(attacker, target, dealt);
        ApplyProductionCleaveWithFeedback(attacker, target, attack, rawDamage, impactDelayTicks, attackFxEventId);

        if ((bashBonus > 0 || bashDurationSeconds > 0) && bashAbilityId is not null && target.IsAlive)
        {
            if (bashBonus > 0)
            {
                DamageUnitWithFeedback(
                    target,
                    ApplyWeaponFlatDamageRule(target, bashBonus * UnitWeaponDamageScale(attacker) * defenseFactor * multiplier * armorFactor),
                    attacker.Owner,
                    attacker,
                    new HitFeedbackContext(UnitHitCategory.Weapon)
                    {
                        IsBash = true,
                        ImpactDelayTicks = impactDelayTicks,
                        AttackFxEventId = attackFxEventId,
                    });
            }
            else if (bashDurationSeconds > 0)
            {
                // Pure stun bash still shows its signature ring even with zero bonus damage.
                RecordUnitHitFx(target, 0.0, 0.0, attacker, new HitFeedbackContext(UnitHitCategory.Weapon)
                {
                    IsBash = true,
                    ImpactDelayTicks = impactDelayTicks,
                    AttackFxEventId = attackFxEventId,
                });
            }

            if (target.IsAlive && bashDurationSeconds > 0)
            {
                _statuses.ApplyStun(
                    target,
                    bashCode ?? "stun",
                    bashAbilityId ?? string.Empty,
                    ToTicks(bashDurationSeconds));
            }

            RecordCombatPopup(attacker.Owner, CombatPopupKind.Bash, target.X, target.Y, (int)Math.Round(bashBonus), impactDelayTicks);
        }

        if (backstabDamage > 0 && target.IsAlive)
        {
            var preBackstabHp = target.Hp;
            DamageUnitWithFeedback(
                target,
                ApplyWeaponFlatDamageRule(target, backstabDamage * UnitWeaponDamageScale(attacker) * defenseFactor * multiplier * armorFactor),
                attacker.Owner,
                attacker,
                new HitFeedbackContext(UnitHitCategory.Weapon)
                {
                    IsBackstab = true,
                    ImpactDelayTicks = impactDelayTicks,
                    AttackFxEventId = attackFxEventId,
                });
            var backstabDealt = preBackstabHp - target.Hp;
            if (backstabDealt >= 1.0)
            {
                RecordCombatPopup(attacker.Owner, CombatPopupKind.Backstab, target.X, target.Y, (int)Math.Round(backstabDealt), impactDelayTicks);
            }
        }

        // Night Elf on-hit riders: Afbk mana burn, Aven poison and Awar
        // pulverize resolve after the weapon hit and before AIsb/splash.
        ApplyManaBurnOnHit(attacker, target);
        ApplyPoisonOnHit(attacker, target);
        var threeRaceHpLost = Math.Max(0.0, hpBeforeHit - target.Hp);
        ApplyChaosOnHit(attacker, target, attack, threeRaceHpLost);
        ApplyUndeadOnHit(attacker, target, attack, threeRaceHpLost);
        ApplyFallenOnHit(attacker, target, attack, threeRaceHpLost);
        ApplyAreaProcs(attacker, target);
        ApplyMechanicalOnHit(attacker, target, attack);
        ApplyNorthOnHit(attacker, target, attack);
        ApplyElfPhoenixMark(attacker, target, defenseFactor, multiplier, armorFactor);

        // 4. AIsb on-attack spells resolve after the weapon's passives and
        // primary hit (including bash bonus/stun) and before splash.
        ApplyOnAttackSpells(attacker, target);

        if (attack.WeaponKind == "mbounce")
        {
            ApplyBounceAttack(attacker, target, attack, rawDamage);
        }
        else
        {
            ApplySplashDamageWithFeedback(attacker, target, attack, rawDamage, impactDelayTicks, attackFxEventId);
        }

        if (attack.WeaponKind == "mline")
        {
            ApplyLineSpillAttack(attacker, target, attack, rawDamage);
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

            if (spell.TriggeredCode == "Aprg")
            {
                if (IsSpellTarget(attacker, primaryTarget, spell))
                {
                    ApplyPurge(attacker, primaryTarget);
                    var slowFactor = 1.0 - spell.SlowFactor;
                    var seconds = primaryTarget.Definition.IsHero
                        ? spell.HeroDurationSeconds
                        : spell.DurationSeconds ?? 0.0;
                    if (slowFactor < 1.0 && seconds > 0)
                    {
                        var ticks = ScaleStatusDurationTicks(primaryTarget, ToTicks(seconds));
                        ApplyMechanicalSlow(primaryTarget, slowFactor, 1.0, ticks);
                    }
                }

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

            if (spell.TriggeredCode == "ANab")
            {
                // A0EV/A0EX voodoo: 100% on-attack area hex around the primary
                // target on its own 15s cooldown, independent from A095 wards.
                if (Tick < attacker.VoodooReadyAtTick ||
                    !IsSpellTarget(attacker, primaryTarget, spell) ||
                    !OrganicAllowed(spell.Targets, primaryTarget))
                {
                    continue;
                }

                ApplyVoodooHex(attacker, primaryTarget, spell);
                attacker.VoodooReadyAtTick = Tick + ToTicks(spell.CooldownSeconds);
                continue;
            }

            if (spell.TriggeredCode == "ACtb")
            {
                ApplyNagaCarapaceOrb(attacker, primaryTarget, spell);
                continue;
            }

            if (_slice.IsProduction && spell.TriggeredCode is "ANbf" or "ANfl" or "AUcs")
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
                    RecordAbilityFx(AbilityFxKind.BreathCone, attacker, primaryTarget, attacker.X, attacker.Y, primaryTarget.X, primaryTarget.Y, spell.Area ?? 140.0);
                    ApplySpellDamage(attacker, primaryTarget, spell.Damage);
                }

                continue;
            }

            if (spell.TriggeredCode == "AUsl")
            {
                TryElfSleep(attacker, primaryTarget, spell);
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
                    spell.Targets.Contains(unit.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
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
            var prevX = attacker.X;
            var prevY = attacker.Y;
            for (var index = 0; index < chain.Count; index++)
            {
                var hopTarget = chain[index];
                RecordAbilityFx(
                    AbilityFxKind.ChainLightning,
                    attacker,
                    hopTarget,
                    prevX,
                    prevY,
                    hopTarget.X,
                    hopTarget.Y,
                    radius);
                prevX = hopTarget.X;
                prevY = hopTarget.Y;
                ApplySpellDamage(
                    attacker,
                    hopTarget,
                    AbilityRules.ChainStep(spell.Damage, falloff, index));
            }
        }
    }

    private static bool IsSpellTarget(UnitState attacker, UnitState target, OnAttackSpellRule spell) =>
        target.IsAlive &&
        target.Owner != attacker.Owner &&
        target.Lane == attacker.Lane &&
        (spell.Targets.Count == 0 ||
         spell.Targets.Contains(target.EffectiveTargetType, StringComparer.OrdinalIgnoreCase));

    private void ApplySplashDamage(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage) =>
        ApplySplashDamageWithFeedback(attacker, primaryTarget, attack, rawDamage, 0, 0);

    private void ApplySplashDamageWithFeedback(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage,
        int impactDelayTicks,
        long attackFxEventId)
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
            if (!attack.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!attack.SplashTargets.Contains("enemies", StringComparer.OrdinalIgnoreCase) &&
                !attack.SplashTargets.Contains("enemy", StringComparer.OrdinalIgnoreCase) &&
                !attack.SplashTargets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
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
            DamageUnitWithFeedback(
                splashTarget,
                ApplyWeaponFlatDamageRule(splashTarget, rawDamage * factor * defenseFactor * multiplier * armorFactor),
                attacker.Owner,
                attacker,
                new HitFeedbackContext(UnitHitCategory.Splash)
                {
                    ImpactDelayTicks = impactDelayTicks,
                    AttackFxEventId = attackFxEventId,
                });
        }
    }

    private void DamageUnit(UnitState target, double damage, UnitState attacker) =>
        DamageUnitCore(target, damage, attacker.Owner, killer: attacker, grantBounty: true);

    private void DamageUnit(UnitState target, double damage, FactionId attackerOwner) =>
        DamageUnitCore(target, damage, attackerOwner, killer: null, grantBounty: true);

    private void DamageUnit(UnitState target, double damage, FactionId attackerOwner, UnitState? killer) =>
        DamageUnitCore(target, damage, attackerOwner, killer, grantBounty: true);

    private void DamageUnitWithFeedback(UnitState target, double damage, FactionId attackerOwner, UnitState? killer, HitFeedbackContext? context) =>
        DamageUnitCoreWithFeedback(target, damage, attackerOwner, killer, grantBounty: true, context: context);

    private void DamageUnitCore(UnitState target, double damage, FactionId attackerOwner, UnitState? killer = null, bool grantBounty = true) =>
        DamageUnitCoreWithFeedback(target, damage, attackerOwner, killer, grantBounty, context: null);

    private void DamageUnitCoreWithFeedback(UnitState target, double damage, FactionId attackerOwner, UnitState? killer, bool grantBounty, HitFeedbackContext? context)
    {
        if (!target.IsAlive || damage <= 0 || target.SpawnProtectionTicksRemaining > 0)
        {
            return;
        }

        if (IsPhaseShifted(target))
        {
            return;
        }

        if (TryElfPhaseShift(target))
        {
            // Apsh: the triggering instance is negated and the unit phases out.
            return;
        }

        // AUsl sleep ends on the first damage instance that lands.
        target.SleepTicksRemaining = 0;

        // Absk berserk raises every damage instance taken while active.
        if (Tick < target.BerserkExpiresAtTick && target.Definition.Abilities.Berserk is { } berserkRule)
        {
            damage *= 1.0 + berserkRule.DamageTakenBonus;
        }

        // Naga AUts carapace: single damage-taken multiplier at the choke point.
        if (target.Definition.ProductionAbilities.Carapace is { } carapaceRule)
        {
            damage *= carapaceRule.DamageTakenFactor;
        }

        // Naga ANms mana shield: active shield absorbs damage using mana first.
        var shieldAbsorbed = 0.0;
        if (target.ManaShieldActive)
        {
            AbsorbWithNagaManaShield(target, ref damage, out shieldAbsorbed);
            if (damage <= 1e-9)
            {
                // Naga Mana Shield absorbed the entire blow: shield ripple, never flesh flash.
                RecordUnitHitFx(target, 0.0, 0.0, killer, new HitFeedbackContext(UnitHitCategory.Shield)
                {
                    FullyAbsorbedByShield = true,
                    ShieldAbsorbedAmount = shieldAbsorbed,
                    ImpactDelayTicks = context?.ImpactDelayTicks ?? 0,
                    AttackFxEventId = context?.AttackFxEventId ?? 0,
                    Element = HitElementKind.Frost,
                });
                return;
            }
        }

        var effectiveDamage = Math.Min(damage, target.Hp);
        target.Hp -= damage;
        if (effectiveDamage > 0)
        {
            var dealerOwner = killer?.Owner ?? attackerOwner;
            _totalUnitDamageDealt[(int)dealerOwner] += effectiveDamage;
            var dealerTier = killer is not null ? Math.Clamp(TechTierOf(killer), 0, 3) : 0;
            _tierUnitDamageDealt[(int)dealerOwner, dealerTier] += effectiveDamage;
            _stepDamageEvents.Add(new StepDamageEvent(
                Tick,
                dealerOwner,
                killer?.InstanceId,
                killer?.Definition.Id,
                target.Owner,
                target.InstanceId,
                target.Definition.Id,
                TargetIsCastle: false,
                effectiveDamage));
        }
        if (effectiveDamage > 0)
        {
            // Emit before re-entrant death callbacks so EventId order follows causality.
            var hitContext = context ?? new HitFeedbackContext(UnitHitCategory.Spell);
            if (shieldAbsorbed > 0.0)
            {
                hitContext = hitContext with { ShieldAbsorbedAmount = shieldAbsorbed };
            }

            RecordUnitHitFx(
                target,
                effectiveDamage,
                effectiveDamage / Math.Max(1.0, target.MaxHp),
                killer,
                hitContext);
        }
        if (target.Hp > 0)
        {
            return;
        }

        target.Hp = 0;
        target.IsAlive = false;
        RecordFallenHuman(target);
        OnElfUnitDeath(target);
        OnNagaUnitDeath(target);
        OnChaosUnitDeath(target, killer);
        OnUndeadUnitDeath(target, killer);
        OnFallenUnitDeath(target, killer);
        var attackerFaction = GetFaction(attackerOwner);
        var victimFaction = GetFaction(target.Owner);
        attackerFaction.Kills++;
        if (grantBounty)
        {
            attackerFaction.BountyGoldEarned += target.Definition.BountyGold;
            attackerFaction.Gold += target.Definition.BountyGold;
            if (attackerOwner == FactionId.Player && target.Definition.BountyGold > 0)
            {
                RecordCombatPopup(FactionId.Player, CombatPopupKind.Bounty, target.X, target.Y, target.Definition.BountyGold);
            }
        }

        victimFaction.UnitsLost++;
        OnUnitKilled(killer, target);
        ApplyDeathAreaDamage(target);
    }

    private void ApplyAttackToCastle(UnitState attacker, FactionState defender, AttackProfile attack) =>
        ApplyAttackToCastleWithFeedback(attacker, defender, attack, null, 0);

    private void ApplyAttackToCastleWithFeedback(UnitState attacker, FactionState defender, AttackProfile attack, AttackFxEvent? fxEvent, int impactDelayTicks)
    {
        // ANde pulverize (n02B A08R): weapon damage against structures is scaled.
        var rawDamage = RollOutgoingWeaponDamage(attacker, attack) * NorthStructureDamageFactor(attacker) *
                        ChaosWeaponDamageFactor(attacker) * FallenWeaponDamageFactor(attacker) *
                        TierCastleDamageScale(attacker) * EndgameDamageFactor;
        var castle = SliceOf(defender.Id).Castle;
        var multiplier = _data.GetDamageMultiplier(attack.Type, castle.ArmorType);
        var damage = rawDamage * multiplier * ArmorFormula.DamageFactor(castle.Armor);
        var effectiveDamage = Math.Min(damage, defender.CastleHp);
        defender.CastleHp = Math.Max(0.0, defender.CastleHp - damage);
        var castleFrontX = defender.Id == FactionId.Player ? BattleGeometry.PlayerCastleFrontX - 84.0 : BattleGeometry.EnemyCastleFrontX + 84.0;
        var castleLaneY = fxEvent?.ToY ?? BattleGeometry.LaneCenterY(attacker.Lane);
        RecordBuildingHitFx(defender.Id, castleFrontX, castleLaneY, 110.0, effectiveDamage, defender.CastleHp <= 0, isCastle: true, impactDelayTicks);
        if (effectiveDamage > 0)
        {
            _totalCastleDamageDealt[(int)attacker.Owner] += effectiveDamage;
            _stepDamageEvents.Add(new StepDamageEvent(
                Tick,
                attacker.Owner,
                attacker.InstanceId,
                attacker.Definition.Id,
                defender.Id,
                TargetInstanceId: null,
                TargetUnitId: null,
                TargetIsCastle: true,
                effectiveDamage));
        }

        if (defender.CastleHp <= 0)
        {
            Outcome = attacker.Owner == FactionId.Player
                ? BattleOutcome.PlayerWin
                : BattleOutcome.EnemyWin;
        }
    }

    /// <summary>
    /// Scales unit weapon damage against units (plus tier-based castle scaling
    /// is applied separately in ApplyAttackToCastle). Spell damage is unaffected.
    /// </summary>
    private double UnitWeaponDamageScale(UnitState attacker, UnitState? target = null) =>
        (SliceOf(attacker.Owner).ProductionRules?.UnitWeaponDamageMultiplier ?? 1.0) *
        attacker.TuningWeaponDamageScale * TierWeaponDamageScale(attacker) * TierUnderdogScale(attacker, target) * EndgameDamageFactor *
        (1.0 + attacker.MechDamageBonus);

    private static void RecordFunctionalDamage(BuildingState? source, double hpBefore, UnitState target)
    {
        if (source is null)
        {
            return;
        }

        var dealt = hpBefore - Math.Max(0.0, target.Hp);
        if (dealt > 0.0)
        {
            source.FunctionalTotalDamage += dealt;
        }
    }

    private static void RecordFunctionalBuildingDamage(BuildingState? source, double hpBefore, BuildingState target)
    {
        if (source is null)
        {
            return;
        }

        var dealt = hpBefore - Math.Max(0.0, target.Hp);
        if (dealt > 0.0)
        {
            source.FunctionalTotalDamage += dealt;
        }
    }

    private double TierUnderdogScale(UnitState attacker, UnitState? target)
    {
        if (target is null) return 1.0;
        var factor = SliceOf(attacker.Owner).ProductionRules?.TierUnderdogDamageFactor ?? 1.0;
        if (factor >= 1.0) return 1.0;
        var gap = TechTierOf(target) - TechTierOf(attacker);
        return gap <= 0 ? 1.0 : Math.Pow(factor, gap);
    }

    private int TechTierOf(UnitState unit) =>
        unit.TechTierOverride
        ?? (_unitTechTiers.TryGetValue(unit.Definition.Id, out var tier)
            ? tier
            : unit.Definition.IsLegendary ? 3 : 0);

    private double TierWeaponDamageScale(UnitState attacker)
    {
        var tiers = SliceOf(attacker.Owner).ProductionRules?.TierWeaponDamageMultipliers;
        return tiers is not null && tiers.TryGetValue(TechTierOf(attacker), out var scale) ? scale : 1.0;
    }

    private double TierCastleDamageScale(UnitState attacker)
    {
        var tiers = SliceOf(attacker.Owner).ProductionRules?.TierCastleDamageMultipliers;
        return tiers is not null && tiers.TryGetValue(TechTierOf(attacker), out var scale) ? scale : 1.0;
    }

    private double GetEndgameStartSeconds(EndgameAccelerationRule rule) =>
        _mutators.BlitzEndgame ? Math.Min(rule.StartSeconds, MatchMutators.BlitzEndgameStartSeconds) : rule.StartSeconds;

    public bool IsEndgameAccelerationActive =>
        SliceOf(FactionId.Player).ProductionRules?.EndgameAcceleration is { Enabled: true } endgame &&
        ElapsedSeconds >= GetEndgameStartSeconds(endgame);

    public double EndgameDamageFactor => EndgameAccelerationFactor(isMoveSpeed: false);
    public double EndgameMoveSpeedFactor => EndgameAccelerationFactor(isMoveSpeed: true);

    private double EndgameAccelerationFactor(bool isMoveSpeed)
    {
        var rule = SliceOf(FactionId.Player).ProductionRules?.EndgameAcceleration;
        if (rule is null || !rule.Enabled)
        {
            return 1.0;
        }

        var startSeconds = GetEndgameStartSeconds(rule);
        if (ElapsedSeconds <= startSeconds)
        {
            return 1.0;
        }

        var stepScale = _mutators.BlitzEndgame ? MatchMutators.BlitzEndgameStepMultiplier : 1.0;
        var minutes = (ElapsedSeconds - startSeconds) / 60.0;
        return isMoveSpeed
            ? 1.0 + Math.Min(rule.MaxMoveSpeedBonus * stepScale, rule.MoveSpeedBonusPerMinute * stepScale * minutes)
            : 1.0 + Math.Min(rule.MaxDamageBonus * stepScale, rule.DamageBonusPerMinute * stepScale * minutes);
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
            RunAiShop();
            if (IsTechModeEnabled && TechOpeningComplete && TechResearchRosterReady &&
                Enemy.TechStructure is not { IsBusy: true })
            {
                TryAdvanceTechnology(Enemy, out _);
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

    // Upgrades keep the established global-composition scoring. The first
    // eligible source slot in slot order receives the upgrade.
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
    /// Single-route opening signal: every candidate is scored against the
    /// opponent's whole living army, which is also what it will meet on the
    /// one central battlefield.
    /// </summary>
    private double ScoreUnitForLane(UnitDefinition unit, BattleLane lane) =>
        ScoreUnitAgainstArmy(unit, CurrentPlayerArmy());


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
        var spawnIntervalTicks = IntervalTicksFor(definition, faction.Id);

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
            message = $"开始升级 {previousName} → {definition.Name}（{CostText(definition)}），取消原出兵读条并开启自动出兵，{timing}，在场单位保留。";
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
            message = $"开始建造 {definition.Name}（{CostText(definition)}），完工后从中央战线出兵。";
        }

        return true;
    }

    /// <summary>
    /// Voluntarily demolish a player building slot, refunding 50% of its gold cost,
    /// clearing its income contribution and legendary food usage automatically, and freeing the slot.
    /// </summary>
    public bool TryPlayerDemolish(int slotIndex, out string message)
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            message = "对局已结束，无法拆除建筑。";
            return false;
        }

        if (slotIndex < 0 || slotIndex >= Player.SlotsMutable.Length)
        {
            message = "无效的建筑槽位。";
            return false;
        }

        var building = Player.SlotsMutable[slotIndex];
        if (building is null || building.IsDestroyed)
        {
            message = "该槽位没有可拆除的建筑。";
            return false;
        }

        var name = building.Definition.Name;
        var refundGold = Math.Max(0, (int)Math.Floor(building.Definition.GoldCost * 0.5));
        Player.Gold += refundGold;
        Player.SlotsMutable[slotIndex] = null;
        message = $"已拆除 {name}，返还 {refundGold} 金（木材不返还）。";
        return true;
    }

    private double GetBaseTacticalStrikeUnlockSeconds() =>
        _mutators.TacticalBarrage ? MatchMutators.TacticalBarrageUnlockSeconds : TacticalStrikeUnlockSeconds;

    /// <summary>Seconds left before the free once-per-match tactical strike unlocks.</summary>
    public double GetTacticalStrikeUnlockRemainingSeconds()
    {
        var baseUnlock = GetBaseTacticalStrikeUnlockSeconds();
        var unlockAt = _expedition is not null
            ? Math.Min(baseUnlock, _expedition.PlayerTacticalStrikeUnlockSeconds)
            : baseUnlock;
        return Math.Max(0.0, unlockAt - ElapsedSeconds);
    }

    public bool CanPlayerUseTacticalStrike(out string reason)
    {
        if (Outcome != BattleOutcome.Ongoing)
        {
            reason = "对局已结束。";
            return false;
        }

        if (!_slice.IsProduction)
        {
            reason = "当前模式不支持战术打击。";
            return false;
        }

        if (Player.TacticalStrikeCharges <= 0)
        {
            reason = "本局战术打击已使用。";
            return false;
        }

        var remain = GetTacticalStrikeUnlockRemainingSeconds();
        if (remain > 0.05)
        {
            reason = $"战术打击 {remain:0} 秒后解锁。";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public bool TryPlayerTacticalStrike(double worldX, out string message)
    {
        if (!CanPlayerUseTacticalStrike(out message))
        {
            return false;
        }

        var clampedX = Math.Clamp(
            worldX,
            BattleGeometry.PlayerCastleFrontX + 40.0,
            BattleGeometry.EnemyCastleFrontX - 40.0);
        Player.TacticalStrikeCharges--;
        _nextTacticalStrikeId++;
        _tacticalStrikes.Add(new TacticalStrikeState(
            _nextTacticalStrikeId,
            FactionId.Player,
            clampedX,
            BattleGeometry.SingleLaneCenterY,
            TacticalStrikeDelayTicks,
            TacticalStrikeRadius));
        message = "战术打击已锁定，1.2 秒后落下！";
        return true;
    }

    private void UpdateTacticalStrikes()
    {
        if (_enemyTacticalStrikeCooldownTicks > 0)
        {
            _enemyTacticalStrikeCooldownTicks--;
        }

        if (_aiEnabled &&
            Difficulty != AiDifficulty.Casual &&
            _slice.IsProduction &&
            Enemy.TacticalStrikeCharges > 0 &&
            _enemyTacticalStrikeCooldownTicks <= 0 &&
            ElapsedSeconds >= GetBaseTacticalStrikeUnlockSeconds())
        {
            var eligiblePlayerUnits = _units
                .Where(u => u.IsAlive && u.Owner == FactionId.Player &&
                            !u.IsSpawnProtected && !IsPhaseShifted(u))
                .ToList();

            var foundTarget = false;
            var targetX = 0.0;
            if (Difficulty == AiDifficulty.Hard)
            {
                var enemyHalf = eligiblePlayerUnits.Where(u => u.X >= BattleGeometry.ArenaWidth * 0.51).ToList();
                foundTarget = TryPickEnemyTacticalStrikeTargetX(enemyHalf, minClusterSize: 3, out targetX);
            }
            else
            {
                // Standard: fire on a >=4 cluster pushed past center-east, or >=3 near enemy castle.
                var pushedUnits = eligiblePlayerUnits.Where(u => u.X >= BattleGeometry.ArenaWidth * 0.56).ToList();
                foundTarget = TryPickEnemyTacticalStrikeTargetX(pushedUnits, minClusterSize: 4, out targetX);
                if (!foundTarget)
                {
                    var nearCastle = eligiblePlayerUnits.Where(u => u.X >= BattleGeometry.ArenaWidth * 0.70).ToList();
                    foundTarget = TryPickEnemyTacticalStrikeTargetX(nearCastle, minClusterSize: 3, out targetX);
                }
            }

            if (foundTarget)
            {
                Enemy.TacticalStrikeCharges--;
                _enemyTacticalStrikeCooldownTicks = EnemyTacticalStrikeCooldownTicks;
                _nextTacticalStrikeId++;
                _tacticalStrikes.Add(new TacticalStrikeState(
                    _nextTacticalStrikeId,
                    FactionId.Enemy,
                    targetX,
                    BattleGeometry.SingleLaneCenterY,
                    TacticalStrikeDelayTicks,
                    TacticalStrikeRadius));
            }
        }

        if (_tacticalStrikes.Count == 0)
        {
            return;
        }

        for (var i = _tacticalStrikes.Count - 1; i >= 0; i--)
        {
            var strike = _tacticalStrikes[i];
            var nextTicks = strike.TicksUntilImpact - 1;
            if (nextTicks > 0)
            {
                _tacticalStrikes[i] = strike with { TicksUntilImpact = nextTicks };
                continue;
            }

            _tacticalStrikes.RemoveAt(i);
            foreach (var unit in _units.ToArray())
            {
                if (!unit.IsAlive || unit.Owner == strike.Owner ||
                    unit.IsSpawnProtected || IsPhaseShifted(unit))
                {
                    continue;
                }

                if (Math.Abs(unit.X - strike.TargetX) <= strike.Radius + 1e-6)
                {
                    DamageUnit(unit, ResolveSpellDamage(unit, TacticalStrikeDamage), strike.Owner);
                }
            }

            RecordStructureAbilityFx(
                AbilityFxKind.SunStrike,
                strike.Owner,
                "tactical",
                null,
                strike.TargetX,
                strike.TargetY,
                strike.TargetX,
                strike.TargetY,
                strike.Radius);
        }
    }

    private static bool TryPickEnemyTacticalStrikeTargetX(
        List<UnitState> candidates,
        int minClusterSize,
        out double targetX)
    {
        targetX = 0.0;
        if (candidates.Count < minClusterSize)
        {
            return false;
        }

        var bestCount = 0;
        var bestTotalHp = -1.0;
        var bestMeanX = -1.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            var anchorX = candidates[i].X;
            var count = 0;
            var totalHp = 0.0;
            var sumX = 0.0;
            for (var j = 0; j < candidates.Count; j++)
            {
                var u = candidates[j];
                if (Math.Abs(u.X - anchorX) <= TacticalStrikeRadius + 1e-6)
                {
                    count++;
                    totalHp += u.Hp;
                    sumX += u.X;
                }
            }

            if (count < minClusterSize)
            {
                continue;
            }

            var meanX = sumX / count;
            var isBetter = count > bestCount ||
                           (count == bestCount && totalHp > bestTotalHp + 1e-6) ||
                           (count == bestCount && Math.Abs(totalHp - bestTotalHp) <= 1e-6 && meanX > bestMeanX);
            if (isBetter)
            {
                bestCount = count;
                bestTotalHp = totalHp;
                bestMeanX = meanX;
            }
        }

        if (bestCount < minClusterSize)
        {
            return false;
        }

        targetX = Math.Clamp(
            bestMeanX,
            BattleGeometry.PlayerCastleFrontX + 40.0,
            BattleGeometry.EnemyCastleFrontX - 40.0);
        return true;
    }

    internal (double X, double Y) DefaultPlacementCenterForSlot(FactionId faction, int targetSlot) =>
        DefaultPlacementCenter(faction == FactionId.Player ? Player : Enemy, targetSlot);

    private (double X, double Y) DefaultPlacementCenter(FactionState faction, int targetSlot)
    {
        if (_slice.IsProduction)
        {
            var plot = targetSlot < 9 ? PlacementPlot.Upper : PlacementPlot.Lower;
            var productionZone = GetPlacementZone(faction.Id, plot);
            var local = targetSlot < 9 ? targetSlot : targetSlot - 9;
            var column = local % 3;
            var row = local / 3;
            var columnSpacing = productionZone.Width * (220.0 / 716.0);
            var x = productionZone.X + productionZone.Width * 0.5 + (column - 1) * columnSpacing;
            var y = plot == PlacementPlot.Upper
                ? productionZone.Y + productionZone.Height * 0.5 + (row - 1) * 92
                : productionZone.Y + productionZone.Height * 0.5 + (row == 0 ? -46 : 46);
            return (x, y);
        }

        var legacyPlot = targetSlot % 2 == 0 ? PlacementPlot.Upper : PlacementPlot.Lower;
        var zone = GetPlacementZone(faction.Id, legacyPlot);
        var horizontalFraction = targetSlot / 2 == 0 ? 0.32 : 0.68;
        return (
            zone.X + zone.Width * horizontalFraction,
            zone.Y + zone.Height * 0.5);
    }

    private BattleLane DefaultLaneForSlot(int slotIndex) => BattleLane.Single;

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
