using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// I00B nuclear launcher (item I00B / structure h06K / auto ability A072).
/// The audited raw chain is: the item only exists in the nuclear-mode shop
/// (1200 gold, stock 10, one restock every 120 seconds); A07S builds h06K in
/// 20 seconds; once complete h06K fires every 5 seconds; the missile appears
/// five seconds later 2500 units behind a random point in the opponent's
/// half, flies 10 units per tick for 250 ticks, then resolves 600 hero / fire
/// damage at radii 400, 800 and 1200 in that order. Everything here is
/// production-only and deterministic through the battle RNG.
/// </summary>
public sealed partial class BattleSimulation
{
    public const string NuclearLauncherBuildingId = "h06K";
    public const int NuclearLauncherGoldCost = 1200;
    public const int NuclearLauncherMaxStock = 10;
    public const int NuclearStockRegenTicks = 3000;
    public const double NuclearLauncherStockRegenSeconds = 120.0;
    public const double NuclearStrikeCooldownSeconds = 5.0;
    public const double NuclearMissileDelaySeconds = 5.0;
    public const double NuclearMissileFlightSeconds = 10.0;
    public const int NuclearLaunchDelayTicks = 125;
    public const int NuclearFlightTicks = 250;
    public const int NuclearImpactDelayTicks = NuclearLaunchDelayTicks + NuclearFlightTicks;
    public const double NuclearMissileStartBackoff = 2500.0;
    public const double NuclearMissileStepPerTick = 10.0;
    public const double NuclearBlastInnerRadius = 400.0;
    public const double NuclearBlastMidRadius = 800.0;
    public const double NuclearBlastOuterRadius = 1200.0;
    public const double NuclearBlastDamagePerRing = 600.0;
    public const int NuclearBlastFxTicks = 150;

    private sealed class NuclearStrike
    {
        public long StrikeId { get; init; }
        public FactionId Owner { get; init; }
        public int LauncherSlot { get; init; }
        public long LaunchTick { get; init; }
        public long ImpactTick { get; init; }
        public double StartX { get; init; }
        public double StartY { get; init; }
        public double TargetX { get; init; }
        public double TargetY { get; init; }
        public double DirectionX { get; init; }
        public double DirectionY { get; init; }
        public bool Resolved { get; set; }
    }

    /// <summary>Read-only snapshot of one in-flight nuclear strike for the view and tests.</summary>
    public sealed record NuclearStrikeSnapshot(
        long StrikeId,
        FactionId Owner,
        int LauncherSlot,
        long LaunchTick,
        long ImpactTick,
        double StartX,
        double StartY,
        double TargetX,
        double TargetY,
        double DirectionX,
        double DirectionY,
        bool MissileLaunched,
        bool MissileInFlight,
        double MissileX,
        double MissileY,
        int TicksUntilImpact);

    /// <summary>Read-only result of one resolved nuclear blast.</summary>
    public sealed record NuclearBlastSnapshot(
        long StrikeId,
        FactionId Owner,
        long Tick,
        double X,
        double Y,
        int UnitHits,
        int BuildingHits,
        double CastleDamage);

    private readonly List<NuclearStrike> _nuclearStrikes = new();
    private readonly List<NuclearBlastSnapshot> _recentNuclearBlasts = new();
    private long _nextNuclearStrikeId;
    public int NuclearStrikesLaunched { get; private set; }
    public int NuclearStrikesResolved { get; private set; }
    public int NuclearStrikesInFlight => _nuclearStrikes.Count;
    public IReadOnlyList<NuclearBlastSnapshot> RecentNuclearBlasts => _recentNuclearBlasts;

    /// <summary>
    /// Snapshot of every unresolved strike at the current tick. Missile
    /// position follows the 10-units-per-tick flight from the backoff spawn
    /// point toward the recorded target.
    /// </summary>
    public IReadOnlyList<NuclearStrikeSnapshot> NuclearStrikes
    {
        get
        {
            if (_nuclearStrikes.Count == 0)
            {
                return Array.Empty<NuclearStrikeSnapshot>();
            }

            var result = new List<NuclearStrikeSnapshot>(_nuclearStrikes.Count);
            foreach (var strike in _nuclearStrikes)
            {
                var appearedTick = strike.LaunchTick + NuclearLaunchDelayTicks;
                var elapsedFlight = Math.Clamp((int)(Tick - appearedTick), 0, NuclearFlightTicks);
                var travelled = Math.Min(
                    NuclearMissileStartBackoff,
                    elapsedFlight * NuclearMissileStepPerTick);
                result.Add(new NuclearStrikeSnapshot(
                    StrikeId: strike.StrikeId,
                    Owner: strike.Owner,
                    LauncherSlot: strike.LauncherSlot,
                    LaunchTick: strike.LaunchTick,
                    ImpactTick: strike.ImpactTick,
                    StartX: strike.StartX,
                    StartY: strike.StartY,
                    TargetX: strike.TargetX,
                    TargetY: strike.TargetY,
                    DirectionX: strike.DirectionX,
                    DirectionY: strike.DirectionY,
                    MissileLaunched: Tick >= strike.LaunchTick + NuclearLaunchDelayTicks,
                    MissileInFlight: Tick >= appearedTick && Tick < strike.ImpactTick,
                    MissileX: strike.StartX + strike.DirectionX * travelled,
                    MissileY: strike.StartY + strike.DirectionY * travelled,
                    TicksUntilImpact: (int)Math.Max(0, strike.ImpactTick - Tick)));
            }

            return result;
        }
    }

    /// <summary>Seconds until the next restock for a faction with stock below the cap.</summary>
    public double GetNuclearLauncherStockRegenSeconds(FactionId faction) =>
        GetFaction(faction).NuclearLauncherStockRegenTicksRemaining * SimConstants.SecondsPerTick;

    /// <summary>Placed launcher structures (including ones still under construction).</summary>
    public int GetNuclearLauncherCount(FactionId owner) =>
        !_slice.IsProduction
            ? 0
            : GetFaction(owner).Slots.Count(slot =>
                slot is { IsDestroyed: false } && slot.Definition.Id == NuclearLauncherBuildingId);

    private void UpdateNuclearLauncherStock()
    {
        if (!_slice.IsProduction)
        {
            return;
        }

        foreach (var faction in new[] { Player, Enemy })
        {
            if (faction.NuclearLauncherStock >= NuclearLauncherMaxStock)
            {
                faction.NuclearLauncherStockRegenTicksRemaining = NuclearStockRegenTicks;
                continue;
            }

            if (faction.NuclearLauncherStockRegenTicksRemaining > 0)
            {
                faction.NuclearLauncherStockRegenTicksRemaining--;
            }

            if (faction.NuclearLauncherStockRegenTicksRemaining <= 0)
            {
                faction.NuclearLauncherStock++;
                faction.NuclearLauncherStockRegenTicksRemaining = NuclearStockRegenTicks;
            }
        }
    }

    private (double X, double Y) RandomEnemyPoint(FactionId owner)
    {
        // The nuke targets the opponent's back base region. In this arena the
        // adopted region is the opposing half of the painted playfield
        // (x 1440..2880 or 0..1440, y 100..858) with an integer-pixel grid.
        var halfWidth = (int)(BattleGeometry.ArenaWidth * 0.5);
        var minY = (int)BattleGeometry.ArenaPlayfieldTop;
        var maxY = (int)BattleGeometry.ArenaPlayfieldBottom;
        var targetX = owner == FactionId.Player
            ? BattleGeometry.ArenaWidth * 0.5 + _rng.NextInt(0, halfWidth)
            : _rng.NextInt(0, halfWidth);
        return (targetX, _rng.NextInt(minY, maxY));
    }

    private void FireNuclearLauncher(BuildingState launcher)
    {
        launcher.AttackCooldownTicksRemaining = ToTicks(NuclearStrikeCooldownSeconds);
        var (targetX, targetY) = RandomEnemyPoint(launcher.Owner);

        var dx = targetX - launcher.CenterX;
        var dy = targetY - launcher.CenterY;
        var length = Math.Sqrt(dx * dx + dy * dy);
        double directionX;
        double directionY;
        if (length > 1e-9)
        {
            directionX = dx / length;
            directionY = dy / length;
        }
        else
        {
            directionX = launcher.Owner == FactionId.Player ? 1.0 : -1.0;
            directionY = 0.0;
        }

        _nextNuclearStrikeId++;
        _nuclearStrikes.Add(new NuclearStrike
        {
            StrikeId = _nextNuclearStrikeId,
            Owner = launcher.Owner,
            LauncherSlot = launcher.SlotIndex,
            LaunchTick = Tick,
            ImpactTick = Tick + NuclearImpactDelayTicks,
            StartX = targetX - directionX * NuclearMissileStartBackoff,
            StartY = targetY - directionY * NuclearMissileStartBackoff,
            TargetX = targetX,
            TargetY = targetY,
            DirectionX = directionX,
            DirectionY = directionY,
        });
        NuclearStrikesLaunched++;
    }

    private void UpdateNuclearStrikes()
    {
        _recentNuclearBlasts.RemoveAll(blast => Tick - blast.Tick > NuclearBlastFxTicks);
        if (!_slice.IsProduction || _nuclearStrikes.Count == 0)
        {
            return;
        }

        for (var index = 0; index < _nuclearStrikes.Count; index++)
        {
            var strike = _nuclearStrikes[index];
            if (strike.Resolved || Tick < strike.ImpactTick)
            {
                continue;
            }

            ResolveNuclearStrike(strike);
            strike.Resolved = true;
            if (Outcome != BattleOutcome.Ongoing)
            {
                break;
            }
        }

        if (_nuclearStrikes.Any(strike => strike.Resolved))
        {
            _nuclearStrikes.RemoveAll(strike => strike.Resolved);
        }
    }

    private void ResolveNuclearStrike(NuclearStrike strike)
    {
        var attackerOwner = strike.Owner;
        var defenderOwner = OpponentOf(attackerOwner);
        var defender = GetFaction(defenderOwner);
        var castle = SliceOf(defenderOwner).Castle;
        const AttackType attackType = AttackType.Hero;
        var radii = new[]
        {
            NuclearBlastInnerRadius,
            NuclearBlastMidRadius,
            NuclearBlastOuterRadius,
        };
        var unitHits = 0;
        var buildingHits = 0;
        var castleDamage = 0.0;

        // Inner 400 -> 800 -> 1200, each a separate 600 hero/fire hit.
        // A target inside the inner ring is therefore hit three times;
        // there is no distance falloff and armor still applies.
        foreach (var radius in radii)
        {
            var radiusSquared = radius * radius + 1e-9;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || unit.Owner != defenderOwner)
                {
                    continue;
                }

                var dx = unit.X - strike.TargetX;
                var dy = unit.Y - strike.TargetY;
                if (dx * dx + dy * dy > radiusSquared)
                {
                    continue;
                }

                var scaled = NuclearBlastDamagePerRing *
                             _data.GetDamageMultiplier(attackType, unit.Definition.ArmorType) *
                             ArmorFactorFor(unit);
                if (TryBlockEnemyBuildingEffect(unit, ref scaled))
                {
                    continue;
                }

                DamageUnit(unit, scaled, attackerOwner);
                unitHits++;
            }

            foreach (var building in defender.Slots)
            {
                if (building is null || building.IsDestroyed)
                {
                    continue;
                }

                var dx = building.CenterX - strike.TargetX;
                var dy = building.CenterY - strike.TargetY;
                if (dx * dx + dy * dy > radiusSquared)
                {
                    continue;
                }

                var scaled = NuclearBlastDamagePerRing *
                             _data.GetDamageMultiplier(attackType, building.Definition.ArmorType) *
                             BuildingArmorFactor(building);
                DamageProductionBuilding(building, scaled, attackerOwner);
                buildingHits++;
            }

            if (!IsCastleInvulnerable(defenderOwner) &&
                DistanceToCastleRect(defenderOwner, strike.TargetX, strike.TargetY) <= radius + 1e-9)
            {
                castleDamage += NuclearBlastDamagePerRing *
                                _data.GetDamageMultiplier(attackType, castle.ArmorType) *
                                ArmorFormula.DamageFactor(castle.Armor);
            }
        }

        if (castleDamage > 0)
        {
            defender.CastleHp = Math.Max(0.0, defender.CastleHp - castleDamage);
            RecordBuildingHitFx(defenderOwner, defender.Id == FactionId.Player ? BattleGeometry.PlayerCastleFrontX - 84.0 : BattleGeometry.EnemyCastleFrontX + 84.0, BattleGeometry.SingleLaneCenterY, 140.0, castleDamage, defender.CastleHp <= 0, isCastle: true);
            if (defender.CastleHp <= 0)
            {
                Outcome = attackerOwner == FactionId.Player
                    ? BattleOutcome.PlayerWin
                    : BattleOutcome.EnemyWin;
            }
        }

        NuclearStrikesResolved++;
        _recentNuclearBlasts.Add(new NuclearBlastSnapshot(
            StrikeId: strike.StrikeId,
            Owner: attackerOwner,
            Tick: Tick,
            X: strike.TargetX,
            Y: strike.TargetY,
            UnitHits: unitHits,
            BuildingHits: buildingHits,
            CastleDamage: castleDamage));
    }

    /// <summary>
    /// Distance from a point to the painted castle footprint in arena
    /// coordinates. The view paints a 136px-wide castle; at the 1920/2880
    /// horizontal scale that is 204 world units (player: x=6..210,
    /// enemy: x=2670..2874, y=382..676). Used by the nuclear blast and cannon
    /// so a detonation over the enemy base can still damage the main castle.
    /// </summary>
    private static double DistanceToCastleRect(FactionId owner, double x, double y)
    {
        const double width = 204.0;
        var minX = owner == FactionId.Player
            ? BattleGeometry.PlayerCastleFrontX - width
            : BattleGeometry.EnemyCastleFrontX;
        var maxX = minX + width;
        const double minY = 382.0;
        const double maxY = 676.0;
        var dx = Math.Max(0.0, Math.Max(minX - x, x - maxX));
        var dy = Math.Max(0.0, Math.Max(minY - y, y - maxY));
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
