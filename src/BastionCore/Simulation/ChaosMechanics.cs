using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Chaos (混亂) race mechanics. Rules come from chaos_production.json
/// (production_rules.chaos_rules); unit ids and ability ids are data-driven.
///
/// Notes on shared wiring:
/// - UpdateChaosAbilities runs once per tick from UpdateProductionAbilities,
///   outside UpdateUnits' foreach and outside UpdateProductionStructures'
///   building loop. Summons from death callbacks are queued and spawned here.
/// - Query hooks only read dictionaries and compare Tick against expiry ticks
///   (no RNG, no mana/cooldown mutation). Aura snapshots are rebuilt per tick.
/// - ChaosEnemyArmorShred returns net armor reduction: ArmorFactorFor subtracts
///   it, so supreme roar's +armor is applied as negative shred.
/// </summary>
public sealed partial class BattleSimulation
{
    private const string ChaosLegendaryMarkerAbilityId = "A06V";

    private readonly record struct PendingChaosSummon(
        FactionId Owner,
        string UnitId,
        int Count,
        double X,
        double Y,
        int? InheritedTechTier = null);

    private readonly record struct ChaosCurseState(double MissChance, long ExpiresAtTick);
    private readonly record struct ChaosParasiteState(
        FactionId CasterOwner,
        long ExpiresAtTick,
        string SummonUnitId,
        int SummonCount,
        int? InheritedTechTier = null);
    private readonly record struct ChaosTimedSlow(long ExpiresAtTick, double MoveFactor, double AttackFactor);
    private readonly record struct ChaosBloodlustState(long ExpiresAtTick, double AttackSpeedBonus, double MoveSpeedBonus);
    private readonly record struct ChaosRoarState(long ExpiresAtTick, double WeaponDamageBonus, double ArmorBonus);

    private sealed class ChaosShadowDotState
    {
        public long ExpiresAtTick { get; init; }
        public long NextTickAtTick { get; set; }
        public int IntervalTicks { get; init; }
        public double TickDamage { get; init; }
        public FactionId SourceOwner { get; init; }
    }

    private sealed class ChaosNightmareParasiteState
    {
        public FactionId SourceOwner { get; init; }
        public BuildingState? SourceBuilding { get; init; }
        public long ExpiresAtTick { get; init; }
        public double Dps { get; init; }
        public string SummonUnitId { get; init; } = string.Empty;
        public int SummonCount { get; init; }
        public int? InheritedTechTier { get; init; }
        public double Accumulator { get; set; }
    }

    private sealed class ChaosVolcanoZone
    {
        public FactionId Owner { get; init; }
        public BuildingState? SourceBuilding { get; init; }
        public double X { get; init; }
        public double Y { get; init; }
        public int RemainingTicks { get; set; }
        public double Accumulator { get; set; }
        public double Dps { get; init; }
        public double Radius { get; init; }
        public int MaxUnitTargets { get; init; }
        public double BuildingDamageFactor { get; init; }
    }

    private readonly Dictionary<(long UnitId, string AbilityId), long> _chaosCooldownReadyAt = new();
    private readonly Queue<PendingChaosSummon> _pendingChaosSummons = new();

    private readonly Dictionary<long, ChaosCurseState> _chaosCurses = new();
    private readonly Dictionary<long, ChaosParasiteState> _chaosParasites = new();
    private readonly Dictionary<long, ChaosNightmareParasiteState> _chaosNightmareParasites = new();
    private readonly Dictionary<long, ChaosShadowDotState> _chaosShadowDots = new();
    private readonly Dictionary<long, ChaosTimedSlow> _chaosShadowSlows = new();
    private readonly Dictionary<long, ChaosTimedSlow> _chaosAutocastSlows = new();
    private readonly Dictionary<long, ChaosBloodlustState> _chaosBloodlusts = new();
    private readonly Dictionary<long, ChaosRoarState> _chaosRoarBuffs = new();
    private readonly List<ChaosVolcanoZone> _chaosVolcanoZones = new();
    private readonly Dictionary<(long SourceId, string AbilityId), double> _chaosImmolationAccum = new();

    // Per-tick aura snapshots (purely read by query hooks).
    private readonly Dictionary<long, double> _chaosEnemySlowMoveFactor = new();
    private readonly Dictionary<long, double> _chaosEnemySlowAttackFactor = new();
    private readonly Dictionary<long, double> _chaosUnholyMoveBonus = new();
    private readonly Dictionary<long, double> _chaosUnholyRegenBonus = new();
    private readonly Dictionary<long, double> _chaosArmorShredByUnitId = new();

    private ChaosRules? ChaosRulesOf(FactionId owner) => SliceOf(owner).ProductionRules?.ChaosRules;

    private ChaosRules? ActiveChaosRules =>
        SliceOf(FactionId.Player).ProductionRules?.ChaosRules ??
        SliceOf(FactionId.Enemy).ProductionRules?.ChaosRules;

    private static bool ChaosTargetsMatch(IReadOnlyList<string> targets, string targetType) =>
        targets.Count == 0 || targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);

    private static bool ChaosAirOrGround(UnitState unit) =>
        unit.EffectiveTargetType is "air" or "ground";

    private static double ChaosDistSq(double ax, double ay, double bx, double by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy;
    }

    private bool ChaosCooldownReady(long unitId, string abilityId) =>
        !_chaosCooldownReadyAt.TryGetValue((unitId, abilityId), out var readyAt) || Tick >= readyAt;

    private void ArmChaosCooldown(long unitId, string abilityId, double cooldownSeconds) =>
        _chaosCooldownReadyAt[(unitId, abilityId)] = Tick + ToTicks(cooldownSeconds);

    private static bool ChaosTargetsAllowed(IReadOnlyList<string> targets, UnitState candidate) =>
        ChaosTargetsMatch(targets, candidate.EffectiveTargetType);

    private void UpdateChaosAbilities()
    {
        DrainPendingChaosSummons();
        if (Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var rules = ActiveChaosRules;
        if (rules is null)
        {
            return;
        }

        var dt = SimConstants.SecondsPerTick;
        var aliveById = new Dictionary<long, UnitState>(_units.Count);
        foreach (var unit in _units)
        {
            if (unit.IsAlive)
            {
                aliveById[unit.InstanceId] = unit;
            }
        }

        PruneChaosExpiredStates(aliveById);
        RecomputeChaosAuraSnapshots(rules, aliveById);
        ApplyChaosUnholyRegen(aliveById, dt);
        TickChaosShadowDots(aliveById);
        TickChaosNightmareParasites(aliveById, dt);
        TickChaosImmolations(rules, dt);
        TickChaosVolcanoZones(dt);

        var count = _units.Count;
        for (var index = 0; index < count; index++)
        {
            var unit = _units[index];
            if (!unit.IsAlive || unit.StunTicksRemaining > 0 ||
                unit.SpawnProtectionTicksRemaining > 0 || IsElfIncapacitated(unit))
            {
                continue;
            }

            UpdateChaosUnitAutoCasts(rules, unit);
        }
    }

    private void DrainPendingChaosSummons()
    {
        if (_pendingChaosSummons.Count == 0)
        {
            return;
        }

        var pending = _pendingChaosSummons.ToArray();
        _pendingChaosSummons.Clear();
        foreach (var entry in pending)
        {
            if (Outcome != BattleOutcome.Ongoing ||
                !_data.Units.TryGetValue(entry.UnitId, out var definition))
            {
                continue;
            }

            var cap = GetMaxAliveUnits(entry.Owner);
            for (var i = 0; i < entry.Count; i++)
            {
                if (cap > 0 && GetAliveUnitCount(entry.Owner) >= cap)
                {
                    break;
                }

                var child = SpawnSummonedUnitAt(
                    entry.Owner,
                    definition,
                    entry.X,
                    entry.Y,
                    inheritedTechTier: entry.InheritedTechTier);
                RecordAbilityFx(
                    AbilityFxKind.ChaosSummon,
                    child,
                    child,
                    entry.X,
                    entry.Y,
                    child.X,
                    child.Y);
            }
        }
    }

    private void PruneChaosExpiredStates(Dictionary<long, UnitState> aliveById)
    {
        foreach (var key in _chaosCurses
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosCurses.Remove(key);
        }

        // Hosts that died while parasitized were already removed (and queued
        // for summoning) inside OnChaosUnitDeath. Anything left with a dead host
        // here expired naturally and must never summon.
        foreach (var key in _chaosParasites
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosParasites.Remove(key);
        }

        foreach (var key in _chaosNightmareParasites
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosNightmareParasites.Remove(key);
        }

        foreach (var key in _chaosShadowDots
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosShadowDots.Remove(key);
        }

        foreach (var key in _chaosShadowSlows
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosShadowSlows.Remove(key);
        }

        foreach (var key in _chaosAutocastSlows
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosAutocastSlows.Remove(key);
        }

        foreach (var key in _chaosBloodlusts
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosBloodlusts.Remove(key);
        }

        foreach (var key in _chaosRoarBuffs
                     .Where(kv => !aliveById.ContainsKey(kv.Key) || Tick >= kv.Value.ExpiresAtTick)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosRoarBuffs.Remove(key);
        }

        foreach (var key in _chaosCooldownReadyAt
                     .Where(kv => !aliveById.ContainsKey(kv.Key.UnitId) || Tick >= kv.Value)
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosCooldownReadyAt.Remove(key);
        }

        foreach (var key in _chaosImmolationAccum
                     .Where(kv => !aliveById.ContainsKey(kv.Key.SourceId))
                     .Select(kv => kv.Key).ToArray())
        {
            _chaosImmolationAccum.Remove(key);
        }
    }

    private void RecomputeChaosAuraSnapshots(ChaosRules rules, Dictionary<long, UnitState> aliveById)
    {
        _chaosEnemySlowMoveFactor.Clear();
        _chaosEnemySlowAttackFactor.Clear();
        _chaosUnholyMoveBonus.Clear();
        _chaosUnholyRegenBonus.Clear();
        _chaosArmorShredByUnitId.Clear();

        if (rules.UnholyAuras.Count == 0 && rules.EnemySlowAuras.Count == 0 &&
            rules.EnemyArmorAuras.Count == 0)
        {
            return;
        }

        foreach (var source in aliveById.Values)
        {
            if (rules.UnholyAuras.Count > 0)
            {
                foreach (var rule in rules.UnholyAuras)
                {
                    if (!source.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal))
                    {
                        continue;
                    }

                    var radiusSq = rule.Radius * rule.Radius + 1e-9;
                    foreach (var ally in aliveById.Values)
                    {
                        if (ally.Owner != source.Owner || ally.Lane != source.Lane ||
                            (!rule.IncludeFlying && ally.EffectiveTargetType == "air") ||
                            ChaosDistSq(source.X, source.Y, ally.X, ally.Y) > radiusSq)
                        {
                            continue;
                        }

                        _chaosUnholyMoveBonus[ally.InstanceId] = _chaosUnholyMoveBonus.TryGetValue(
                            ally.InstanceId, out var moveBonus) ? Math.Max(moveBonus, rule.MoveSpeedBonus) : rule.MoveSpeedBonus;
                        _chaosUnholyRegenBonus[ally.InstanceId] = _chaosUnholyRegenBonus.TryGetValue(
                            ally.InstanceId, out var regen) ? Math.Max(regen, rule.HpRegenPerSecond) : rule.HpRegenPerSecond;
                    }
                }
            }

            if (rules.EnemySlowAuras.Count > 0)
            {
                foreach (var rule in rules.EnemySlowAuras)
                {
                    if (!source.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal))
                    {
                        continue;
                    }

                    var radiusSq = rule.Radius * rule.Radius + 1e-9;
                    foreach (var target in aliveById.Values)
                    {
                        if (target.Owner == source.Owner || target.Lane != source.Lane ||
                            !ChaosAirOrGround(target) ||
                            ChaosDistSq(source.X, source.Y, target.X, target.Y) > radiusSq)
                        {
                            continue;
                        }

                        // Multiple slow aura sources take the strongest (min) factor.
                        _chaosEnemySlowMoveFactor[target.InstanceId] = _chaosEnemySlowMoveFactor.TryGetValue(
                            target.InstanceId, out var moveF) ? Math.Min(moveF, rule.MoveSpeedFactor) : rule.MoveSpeedFactor;
                        _chaosEnemySlowAttackFactor[target.InstanceId] = _chaosEnemySlowAttackFactor.TryGetValue(
                            target.InstanceId, out var atkF) ? Math.Min(atkF, rule.AttackSpeedFactor) : rule.AttackSpeedFactor;
                    }
                }
            }

            if (rules.EnemyArmorAuras.Count > 0)
            {
                foreach (var rule in rules.EnemyArmorAuras)
                {
                    if (!source.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal))
                    {
                        continue;
                    }

                    // ArmorDelta is negative (-3/-4); store positive reduction.
                    var reduction = Math.Max(0.0, -rule.ArmorDelta);
                    if (reduction <= 0)
                    {
                        continue;
                    }

                    var radiusSq = rule.Radius * rule.Radius + 1e-9;
                    foreach (var target in aliveById.Values)
                    {
                        if (target.Owner == source.Owner || target.Lane != source.Lane ||
                            !ChaosAirOrGround(target) ||
                            ChaosDistSq(source.X, source.Y, target.X, target.Y) > radiusSq)
                        {
                            continue;
                        }

                        // Different armor-reduction auras do not sum: take the largest shred.
                        _chaosArmorShredByUnitId[target.InstanceId] = _chaosArmorShredByUnitId.TryGetValue(
                            target.InstanceId, out var existing) ? Math.Max(existing, reduction) : reduction;
                    }
                }
            }
        }
    }

    private void ApplyChaosUnholyRegen(Dictionary<long, UnitState> aliveById, double dt)
    {
        if (_chaosUnholyRegenBonus.Count == 0)
        {
            return;
        }

        foreach (var pair in _chaosUnholyRegenBonus)
        {
            if (aliveById.TryGetValue(pair.Key, out var unit) && unit.IsAlive && unit.Hp < unit.MaxHp)
            {
                unit.Hp = Math.Min(unit.MaxHp, unit.Hp + pair.Value * dt);
            }
        }
    }

    private void TickChaosShadowDots(Dictionary<long, UnitState> aliveById)
    {
        if (_chaosShadowDots.Count == 0)
        {
            return;
        }

        foreach (var unitId in _chaosShadowDots.Keys.ToArray())
        {
            if (!_chaosShadowDots.TryGetValue(unitId, out var dot))
            {
                continue;
            }

            if (!aliveById.TryGetValue(unitId, out var victim) || !victim.IsAlive ||
                Tick >= dot.ExpiresAtTick)
            {
                _chaosShadowDots.Remove(unitId);
                continue;
            }

            if (Tick >= dot.NextTickAtTick)
            {
                DamageUnitCore(victim, ResolveSpellDamage(victim, dot.TickDamage), dot.SourceOwner, grantBounty: true);
                dot.NextTickAtTick += dot.IntervalTicks;
                if (!victim.IsAlive)
                {
                    _chaosShadowDots.Remove(unitId);
                }
            }
        }
    }

    private void TickChaosNightmareParasites(Dictionary<long, UnitState> aliveById, double dt)
    {
        if (_chaosNightmareParasites.Count == 0)
        {
            return;
        }

        foreach (var unitId in _chaosNightmareParasites.Keys.ToArray())
        {
            if (!_chaosNightmareParasites.TryGetValue(unitId, out var state))
            {
                continue;
            }

            if (!aliveById.TryGetValue(unitId, out var victim) || !victim.IsAlive ||
                Tick >= state.ExpiresAtTick)
            {
                _chaosNightmareParasites.Remove(unitId);
                continue;
            }

            state.Accumulator += dt;
            while (state.Accumulator >= 0.5 - 1e-9 && victim.IsAlive)
            {
                state.Accumulator -= 0.5;
                var hpBefore = victim.Hp;
                DamageUnitCore(victim, ResolveSpellDamage(victim, state.Dps * 0.5), state.SourceOwner, grantBounty: true);
                RecordFunctionalDamage(state.SourceBuilding, hpBefore, victim);
            }

            if (!victim.IsAlive)
            {
                _chaosNightmareParasites.Remove(unitId);
            }
        }
    }

    private void TickChaosImmolations(ChaosRules rules, double dt)
    {
        if (rules.Immolations.Count == 0)
        {
            return;
        }

        foreach (var source in _units)
        {
            if (!source.IsAlive)
            {
                continue;
            }

            foreach (var rule in rules.Immolations)
            {
                var matches = source.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
                              rule.UnitIds.Contains(source.Definition.Id, StringComparer.Ordinal);
                if (!matches)
                {
                    continue;
                }

                var key = (source.InstanceId, rule.AbilityId);
                var acc = _chaosImmolationAccum.GetValueOrDefault(key) + dt;
                var pulse = acc >= 0.5 - 1e-9;
                if (pulse)
                {
                    acc -= 0.5;
                }

                _chaosImmolationAccum[key] = acc;
                if (!pulse)
                {
                    continue;
                }

                var radiusSq = rule.Radius * rule.Radius + 1e-9;
                var victims = _units.Where(victim =>
                    victim.IsAlive && victim.Owner != source.Owner && victim.Lane == source.Lane &&
                    ChaosTargetsAllowed(rule.Targets, victim) && !IsPhaseShifted(victim) &&
                    ChaosDistSq(source.X, source.Y, victim.X, victim.Y) <= radiusSq).ToArray();
                foreach (var victim in victims)
                {
                    // ApplySpellDamage runs spell matrix + AIsr resistance and calls
                    // DamageUnit with source as killer (credits bounty normally).
                    ApplySpellDamageWithFeedback(source, victim, rule.Dps * 0.5, new HitFeedbackContext(UnitHitCategory.Dot)
                    {
                        Element = HitElementKind.Fire,
                    });
                }
            }
        }
    }

    private void TickChaosVolcanoZones(double dt)
    {
        if (_chaosVolcanoZones.Count == 0)
        {
            return;
        }

        for (var index = _chaosVolcanoZones.Count - 1; index >= 0; index--)
        {
            var zone = _chaosVolcanoZones[index];
            zone.Accumulator += dt;
            var radiusSq = zone.Radius * zone.Radius + 1e-9;

            // Table A01I: DataA1=25 per DataB1=0.25s = 100 dps, max 6 ground units per pulse.
            while (zone.Accumulator >= 0.25 - 1e-9)
            {
                zone.Accumulator -= 0.25;
                var victims = _units
                    .Where(unit => unit.IsAlive && unit.Owner != zone.Owner &&
                                   unit.EffectiveTargetType == "ground" &&
                                   ChaosDistSq(unit.X, unit.Y, zone.X, zone.Y) <= radiusSq)
                    .Select(unit => (Unit: unit, Dist: ChaosDistSq(unit.X, unit.Y, zone.X, zone.Y)))
                    .OrderBy(item => item.Dist)
                    .ThenBy(item => item.Unit.InstanceId)
                    .Take(zone.MaxUnitTargets)
                    .Select(item => item.Unit)
                    .ToArray();
                foreach (var victim in victims)
                {
                    var hpBefore = victim.Hp;
                    DamageUnitCore(victim, ResolveSpellDamage(victim, zone.Dps * 0.25), zone.Owner, grantBounty: true);
                    RecordFunctionalDamage(zone.SourceBuilding, hpBefore, victim);
                }

                var defender = GetFaction(OpponentOf(zone.Owner));
                var castleId = SliceOf(defender.Id).Castle.Id;
                var buildings = defender.Slots
                    .Where(b => b is { IsUnderConstruction: false, IsDestroyed: false } &&
                                b.Definition.Id != castleId &&
                                ChaosDistSq(b.CenterX, b.CenterY, zone.X, zone.Y) <= radiusSq)
                    .Select(b => b!)
                    .ToArray();
                var buildingRaw = zone.Dps * zone.BuildingDamageFactor * 0.25;
                foreach (var targetBuilding in buildings)
                {
                    var buildingHpBefore = targetBuilding.Hp;
                    DamageProductionBuilding(targetBuilding, buildingRaw, zone.Owner);
                    RecordFunctionalBuildingDamage(zone.SourceBuilding, buildingHpBefore, targetBuilding);
                }
            }

            zone.RemainingTicks--;
            if (zone.RemainingTicks <= 0)
            {
                _chaosVolcanoZones.RemoveAt(index);
            }
        }
    }

    private void UpdateChaosUnitAutoCasts(ChaosRules rules, UnitState unit)
    {
        TryChaosEnsnare(rules.Ensnare, unit);
        TryChaosParasite(rules.Parasite, unit);
        foreach (var curse in rules.Curses)
        {
            TryChaosCurse(curse, unit);
        }

        TryChaosBloodlust(rules.Bloodlust, unit);
        TryChaosSupremeRoar(rules.SupremeRoar, unit);
        foreach (var slow in rules.SlowAutocasts)
        {
            if (string.Equals(unit.Definition.Id, slow.OwnerUnitId, StringComparison.Ordinal) ||
                unit.Definition.AbilityIds.Contains(slow.AbilityId, StringComparer.Ordinal))
            {
                TryChaosSlowAutocast(slow, unit);
            }
        }
    }

    private void TryChaosEnsnare(ChaosEnsnareRule rule, UnitState caster)
    {
        if (!caster.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
            !ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSq = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistSq = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) ||
                IsHiddenFrom(caster, other) || !ChaosTargetsAllowed(rule.Targets, other))
            {
                continue;
            }

            var dSq = ChaosDistSq(caster.X, caster.Y, other.X, other.Y);
            if (dSq > rangeSq || dSq > bestDistSq ||
                (dSq == bestDistSq && best is not null && other.InstanceId >= best.InstanceId))
            {
                continue;
            }

            best = other;
            bestDistSq = dSq;
        }

        if (best is null)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);
        ApplyGrounded(caster, best, rule.TriggeredAbilityId, null, rule.DurationSeconds, rule.HeroDurationSeconds);
    }

    private void TryChaosParasite(ChaosParasiteRule rule, UnitState caster)
    {
        if (!caster.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
            !ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSq = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistSq = double.PositiveInfinity;

        // Table targs friend,ground,organic (no self tag): never parasitize self.
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.InstanceId == caster.InstanceId ||
                other.Owner != caster.Owner || other.Lane != caster.Lane ||
                other.EffectiveTargetType != "ground" || other.Definition.IsMechanical ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) ||
                (_chaosParasites.TryGetValue(other.InstanceId, out var existing) && Tick < existing.ExpiresAtTick))
            {
                continue;
            }

            var dSq = ChaosDistSq(caster.X, caster.Y, other.X, other.Y);
            if (dSq > rangeSq || dSq > bestDistSq ||
                (dSq == bestDistSq && best is not null && other.InstanceId >= best.InstanceId))
            {
                continue;
            }

            best = other;
            bestDistSq = dSq;
        }

        if (best is null)
        {
            return;
        }

        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);
        _chaosParasites[best.InstanceId] = new ChaosParasiteState(
            caster.Owner, Tick + ToTicks(seconds), rule.SummonUnitId, rule.SummonCount, TechTierOf(caster));
        RecordAbilityFx(AbilityFxKind.ChaosSpell, caster, best, caster.X, caster.Y, best.X, best.Y, drivesCastAnimation: true);
    }

    private void TryChaosCurse(ChaosCurseRule rule, UnitState caster)
    {
        if (!caster.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
            !ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSq = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistSq = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) ||
                IsHiddenFrom(caster, other) || !ChaosAirOrGround(other) ||
                (_chaosCurses.TryGetValue(other.InstanceId, out var curse) && Tick < curse.ExpiresAtTick))
            {
                continue;
            }

            var dSq = ChaosDistSq(caster.X, caster.Y, other.X, other.Y);
            if (dSq > rangeSq || dSq > bestDistSq ||
                (dSq == bestDistSq && best is not null && other.InstanceId >= best.InstanceId))
            {
                continue;
            }

            best = other;
            bestDistSq = dSq;
        }

        if (best is null)
        {
            return;
        }

        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        var ticks = Math.Max(1, ScaleStatusDurationTicks(best, ToTicks(seconds)));
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);
        _chaosCurses[best.InstanceId] = new ChaosCurseState(rule.MissChance, Tick + ticks);
        RecordAbilityFx(AbilityFxKind.ChaosSpell, caster, best, caster.X, caster.Y, best.X, best.Y, drivesCastAnimation: true);
    }

    private void TryChaosBloodlust(ChaosBloodlustRule rule, UnitState caster)
    {
        if (!caster.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
            !ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSq = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistSq = double.PositiveInfinity;
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                !ChaosAirOrGround(ally) || IsPhaseShifted(ally) ||
                (_chaosBloodlusts.TryGetValue(ally.InstanceId, out var active) && Tick < active.ExpiresAtTick))
            {
                continue;
            }

            var dSq = ChaosDistSq(caster.X, caster.Y, ally.X, ally.Y);
            if (dSq > rangeSq || dSq > bestDistSq ||
                (dSq == bestDistSq && best is not null && ally.InstanceId >= best.InstanceId))
            {
                continue;
            }

            best = ally;
            bestDistSq = dSq;
        }

        if (best is null)
        {
            return;
        }

        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);
        _chaosBloodlusts[best.InstanceId] = new ChaosBloodlustState(
            Tick + ToTicks(seconds), rule.AttackSpeedBonus, rule.MoveSpeedBonus);
        RecordAbilityFx(AbilityFxKind.ChaosSpell, caster, best, caster.X, caster.Y, best.X, best.Y, drivesCastAnimation: true);
    }

    private void TryChaosSupremeRoar(ChaosSupremeRoarRule rule, UnitState caster)
    {
        if (!caster.Definition.AbilityIds.Contains(rule.AbilityId, StringComparer.Ordinal) ||
            !ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        // Outer A03S shell targs: enemies,ground,nonhero within trigger_range (400).
        var triggerSq = rule.TriggerRange * rule.TriggerRange + 1e-9;
        var enemyNear = _units.Any(other =>
            other.IsAlive && other.Owner != caster.Owner && other.Lane == caster.Lane &&
            other.EffectiveTargetType == "ground" && !other.Definition.IsHero &&
            !IsPhaseShifted(other) &&
            ChaosDistSq(caster.X, caster.Y, other.X, other.Y) <= triggerSq);
        if (!enemyNear)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);

        var radiusSq = rule.Radius * rule.Radius + 1e-9;
        var durationTicks = ToTicks(rule.DurationSeconds);
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                !ChaosAirOrGround(ally) ||
                ChaosDistSq(caster.X, caster.Y, ally.X, ally.Y) > radiusSq)
            {
                continue;
            }

            _chaosRoarBuffs[ally.InstanceId] = new ChaosRoarState(
                Tick + durationTicks, rule.WeaponDamageBonus, rule.ArmorBonus);
        }

        RecordAbilityFx(AbilityFxKind.ChaosRoar, caster, caster, caster.X, caster.Y, caster.X, caster.Y, rule.Radius, drivesCastAnimation: true);
    }

    private void TryChaosSlowAutocast(ChaosSlowAutocastRule rule, UnitState caster)
    {
        if (!ChaosCooldownReady(caster.InstanceId, rule.AbilityId) ||
            caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSq = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistSq = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) ||
                IsHiddenFrom(caster, other) || !ChaosTargetsAllowed(rule.Targets, other))
            {
                continue;
            }

            var dSq = ChaosDistSq(caster.X, caster.Y, other.X, other.Y);
            if (dSq > rangeSq || dSq > bestDistSq ||
                (dSq == bestDistSq && best is not null && other.InstanceId >= best.InstanceId))
            {
                continue;
            }

            best = other;
            bestDistSq = dSq;
        }

        if (best is null)
        {
            return;
        }

        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        var ticks = Math.Max(1, ScaleStatusDurationTicks(best, ToTicks(seconds)));
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        ArmChaosCooldown(caster.InstanceId, rule.AbilityId, rule.CooldownSeconds);
        _chaosAutocastSlows[best.InstanceId] = new ChaosTimedSlow(
            Tick + ticks, rule.MoveSpeedFactor, rule.AttackSpeedFactor);
        RecordAbilityFx(AbilityFxKind.ChaosSpell, caster, best, caster.X, caster.Y, best.X, best.Y, drivesCastAnimation: true);
    }

    private bool UpdateChaosFunctionalBuilding(BuildingState building)
    {
        var rules = ChaosRulesOf(building.Owner) ?? ActiveChaosRules;
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.NightmareObelisk.BuildingId, StringComparison.Ordinal))
        {
            if (!building.IsDestroyed && !building.IsUnderConstruction)
            {
                UpdateChaosNightmareObelisk(building, rules.NightmareObelisk);
            }

            return true;
        }

        if (string.Equals(id, rules.Volcano.BuildingId, StringComparison.Ordinal))
        {
            if (!building.IsDestroyed && !building.IsUnderConstruction)
            {
                UpdateChaosVolcano(building, rules.Volcano);
            }

            return true;
        }

        if (string.Equals(id, rules.DestructionTower.BuildingId, StringComparison.Ordinal))
        {
            if (!building.IsDestroyed && !building.IsUnderConstruction)
            {
                UpdateChaosDestructionTower(building, rules.DestructionTower);
            }

            return true;
        }

        return false;
    }

    private bool ChaosBuildingCooldownReady(BuildingState building, double cooldownSeconds)
    {
        if (!building.ChaosCooldownInitialized)
        {
            // All three rC towers start their full cycle after completion.
            // Tracked on the building instance itself so standard per-tick
            // decrement, HUD cooldown display, trigger counting and slot
            // replacement all behave consistently.
            building.ChaosCooldownInitialized = true;
            building.AttackCooldownTicksRemaining = ToTicks(cooldownSeconds);
            building.SkipNextFunctionalTriggerCount = true;
            return false;
        }

        return building.AttackCooldownTicksRemaining <= 0;
    }

    private void ArmChaosBuildingCooldown(BuildingState building, double cooldownSeconds) =>
        building.AttackCooldownTicksRemaining = ToTicks(cooldownSeconds);

    private void UpdateChaosNightmareObelisk(BuildingState building, ChaosNightmareObeliskRule rule)
    {
        if (!ChaosBuildingCooldownReady(building, rule.CooldownSeconds))
        {
            return;
        }

        // Table targs: ground,enemies,organic,nonhero (machines/siege immune).
        var candidates = _units.Where(unit =>
            unit.IsAlive && unit.Owner != building.Owner && unit.Lane == building.Lane &&
            unit.EffectiveTargetType == "ground" && !unit.Definition.IsMechanical &&
            !unit.Definition.IsHero && unit.SpawnProtectionTicksRemaining <= 0 &&
            !IsPhaseShifted(unit) &&
            !(_chaosNightmareParasites.TryGetValue(unit.InstanceId, out var active) && Tick < active.ExpiresAtTick))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var target = candidates[_rng.NextInt(0, candidates.Count - 1)];
        ArmChaosBuildingCooldown(building, rule.CooldownSeconds);
        _chaosNightmareParasites[target.InstanceId] = new ChaosNightmareParasiteState
        {
            SourceOwner = building.Owner,
            SourceBuilding = building,
            ExpiresAtTick = Tick + ToTicks(rule.DurationSeconds),
            Dps = rule.Dps,
            SummonUnitId = rule.SummonUnitId,
            SummonCount = rule.SummonCount,
            InheritedTechTier = building.Definition.RequiredTechLevel,
        };
        RecordStructureAbilityFx(
            AbilityFxKind.ChaosSpell,
            building.Owner,
            building.Definition.Id,
            target,
            building.CenterX,
            building.CenterY,
            target.X,
            target.Y);
    }

    private void UpdateChaosVolcano(BuildingState building, ChaosVolcanoRule rule)
    {
        if (!ChaosBuildingCooldownReady(building, rule.CooldownSeconds))
        {
            return;
        }

        // script Fh picks from L5: hostile ground units in the same lane.
        var candidates = _units.Where(unit =>
            unit.IsAlive && unit.Owner != building.Owner && unit.Lane == building.Lane &&
            unit.EffectiveTargetType == "ground" && unit.SpawnProtectionTicksRemaining <= 0 &&
            !IsPhaseShifted(unit)).ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var center = candidates[_rng.NextInt(0, candidates.Count - 1)];
        ArmChaosBuildingCooldown(building, rule.CooldownSeconds);
        _chaosVolcanoZones.Add(new ChaosVolcanoZone
        {
            Owner = building.Owner,
            SourceBuilding = building,
            X = center.X,
            Y = center.Y,
            RemainingTicks = ToTicks(rule.DurationSeconds),
            Dps = rule.Dps,
            Radius = rule.Radius,
            MaxUnitTargets = rule.MaxUnitTargets,
            BuildingDamageFactor = rule.BuildingDamageFactor,
        });
        RecordStructureAbilityFx(
            AbilityFxKind.ChaosSpell,
            building.Owner,
            building.Definition.Id,
            center,
            building.CenterX,
            building.CenterY,
            center.X,
            center.Y,
            rule.Radius);
    }

    private void UpdateChaosDestructionTower(BuildingState building, ChaosDestructionTowerRule rule)
    {
        if (!ChaosBuildingCooldownReady(building, rule.CooldownSeconds))
        {
            return;
        }

        // script J5 pool: completed non-castle buildings (hcas is not in Slots; id check is belt-and-braces).
        var enemyFaction = GetFaction(OpponentOf(building.Owner));
        var castleId = SliceOf(enemyFaction.Id).Castle.Id;
        var pool = enemyFaction.Slots
            .Where(b => b is { IsUnderConstruction: false, IsDestroyed: false } && b.Definition.Id != castleId)
            .Select(b => b!)
            .ToList();

        // Cooldown is consumed even when the pool is empty or all draws hit A06V/legendary.
        ArmChaosBuildingCooldown(building, rule.CooldownSeconds);

        BuildingState? chosen = null;
        if (pool.Count > 0)
        {
            for (var draw = 0; draw < rule.MaxRandomDraws; draw++)
            {
                var candidate = pool[_rng.NextInt(0, pool.Count - 1)];
                if (!IsChaosDestructionExempt(candidate.Definition, rule))
                {
                    chosen = candidate;
                    break;
                }
            }
        }

        if (chosen is null)
        {
            return;
        }

        RecordStructureAbilityFx(
            AbilityFxKind.ChaosSpell,
            building.Owner,
            building.Definition.Id,
            null,
            building.CenterX,
            building.CenterY,
            chosen.CenterX,
            chosen.CenterY);

        // KillUnit-equivalent: lethal damage, no bounty when rule.GrantBounty is false.
        var chosenHpBefore = chosen.Hp;
        DamageProductionBuildingCore(
            chosen,
            chosen.Hp + 999999.0,
            building.Owner,
            grantBounty: rule.GrantBounty);
        RecordFunctionalBuildingDamage(building, chosenHpBefore, chosen);
    }

    private static bool IsChaosDestructionExempt(BuildingDefinition definition, ChaosDestructionTowerRule rule)
    {
        // On Chaos buildings A06V and IsLegendary (P-flag) are equivalent; BuildingDefinition has no AbilityIds.
        var hasA06VMarker = definition.IsLegendary &&
                            rule.ExcludeAbilityIds.Contains(ChaosLegendaryMarkerAbilityId, StringComparer.Ordinal);
        return (rule.ExcludeLegendary && definition.IsLegendary) || hasA06VMarker;
    }

    private double ChaosMoveSpeedFactor(UnitState unit)
    {
        var factor = 1.0;
        if (_chaosEnemySlowMoveFactor.TryGetValue(unit.InstanceId, out var auraSlow))
        {
            factor *= auraSlow;
        }

        if (_chaosUnholyMoveBonus.TryGetValue(unit.InstanceId, out var unholyBonus))
        {
            factor *= 1.0 + unholyBonus;
        }

        if (_chaosShadowSlows.TryGetValue(unit.InstanceId, out var shadowSlow) && Tick < shadowSlow.ExpiresAtTick)
        {
            factor *= shadowSlow.MoveFactor;
        }

        if (_chaosAutocastSlows.TryGetValue(unit.InstanceId, out var autocastSlow) && Tick < autocastSlow.ExpiresAtTick)
        {
            factor *= autocastSlow.MoveFactor;
        }

        if (_chaosBloodlusts.TryGetValue(unit.InstanceId, out var bloodlust) &&
            Tick < bloodlust.ExpiresAtTick && bloodlust.MoveSpeedBonus != 0.0)
        {
            factor *= 1.0 + bloodlust.MoveSpeedBonus;
        }

        return factor;
    }

    private double ChaosAttackSpeedBonus(UnitState unit) =>
        _chaosBloodlusts.TryGetValue(unit.InstanceId, out var bloodlust) && Tick < bloodlust.ExpiresAtTick
            ? bloodlust.AttackSpeedBonus
            : 0.0;

    private double ChaosAttackSpeedSlowFactor(UnitState unit)
    {
        var factor = 1.0;
        if (_chaosEnemySlowAttackFactor.TryGetValue(unit.InstanceId, out var auraAttackSlow))
        {
            factor *= auraAttackSlow;
        }

        if (_chaosShadowSlows.TryGetValue(unit.InstanceId, out var shadowSlow) && Tick < shadowSlow.ExpiresAtTick)
        {
            factor *= shadowSlow.AttackFactor;
        }

        if (_chaosAutocastSlows.TryGetValue(unit.InstanceId, out var autocastSlow) && Tick < autocastSlow.ExpiresAtTick)
        {
            factor *= autocastSlow.AttackFactor;
        }

        return factor;
    }

    private double ChaosWeaponDamageFactor(UnitState attacker) =>
        _chaosRoarBuffs.TryGetValue(attacker.InstanceId, out var roar) && Tick < roar.ExpiresAtTick
            ? 1.0 + roar.WeaponDamageBonus
            : 1.0;

    private double ChaosEnemyArmorShred(UnitState target)
    {
        var shred = _chaosArmorShredByUnitId.GetValueOrDefault(target.InstanceId);
        if (_chaosRoarBuffs.TryGetValue(target.InstanceId, out var roar) && Tick < roar.ExpiresAtTick)
        {
            // ArmorFactorFor subtracts ChaosEnemyArmorShred, so subtracting a
            // negative net shred grants +ArmorBonus without touching shared buff boards.
            shred -= roar.ArmorBonus;
        }

        return shred;
    }

    private bool ChaosAttackMisses(UnitState attacker, UnitState target)
    {
        if (_chaosCurses.Count == 0 ||
            !_chaosCurses.TryGetValue(attacker.InstanceId, out var curse) ||
            Tick >= curse.ExpiresAtTick)
        {
            return false;
        }

        // Curse miss chance is a fraction (0.33 / 0.70); RollChance takes 0-100.
        return RollChance(curse.MissChance * 100.0);
    }

    private UnitDefinition ChaosSpawnDefinitionOverride(BuildingState building, UnitDefinition definition)
    {
        var rules = ChaosRulesOf(building.Owner);
        if (rules is null || !rules.SpawnReplacements.TryGetValue(building.Definition.Id, out var options) ||
            options.Count == 0)
        {
            return definition;
        }

        // Single uniform roll over [0, 10000) mapped against cumulative weights
        // (5 / 9 / 21.5 x 4 = 100%); script Ic ReplaceUnitBJ never double-spawns.
        var roll = _rng.NextInt(0, 9999);
        var cumulative = 0.0;
        foreach (var option in options)
        {
            cumulative += option.ProbabilityPercent * 100.0;
            if (roll < cumulative)
            {
                return _data.Units.TryGetValue(option.UnitId, out var replacement)
                    ? replacement
                    : definition;
            }
        }

        return definition;
    }

    private void ApplyChaosOnHit(UnitState attacker, UnitState target, AttackProfile attack, double hpLost)
    {
        if (!target.IsAlive || target.Owner == attacker.Owner)
        {
            return;
        }

        var rules = ActiveChaosRules;
        if (rules is null)
        {
            return;
        }

        var ss = rules.ShadowStrike;
        if (attacker.Definition.AbilityIds.Contains(ss.AbilityId, StringComparer.Ordinal) &&
            ChaosCooldownReady(attacker.InstanceId, ss.AbilityId) &&
            ChaosAirOrGround(target) && !IsPhaseShifted(target) &&
            ChaosDistSq(attacker.X, attacker.Y, target.X, target.Y) <= ss.Range * ss.Range + 1e-9 &&
            RollChance(ss.ChancePercent))
        {
            ArmChaosCooldown(attacker.InstanceId, ss.AbilityId, ss.CooldownSeconds);
            RecordAbilityFx(AbilityFxKind.ChaosSpell, attacker, target, attacker.X, attacker.Y, target.X, target.Y);
            ApplySpellDamage(attacker, target, ss.InstantDamage);
            if (target.IsAlive)
            {
                var dotSeconds = target.Definition.IsHero ? ss.HeroDurationSeconds : ss.DurationSeconds;
                var intervalTicks = Math.Max(1, ToTicks(ss.TickIntervalSeconds));
                _chaosShadowDots[target.InstanceId] = new ChaosShadowDotState
                {
                    ExpiresAtTick = Tick + ToTicks(dotSeconds),
                    NextTickAtTick = Tick + intervalTicks,
                    IntervalTicks = intervalTicks,
                    TickDamage = ss.TickDamage,
                    SourceOwner = attacker.Owner,
                };
                _chaosShadowSlows[target.InstanceId] = new ChaosTimedSlow(
                    Tick + ToTicks(ss.SlowDurationSeconds), ss.MoveSpeedFactor, ss.AttackSpeedFactor);
            }
        }

        var orb = rules.CaptureOrb;
        if (!target.IsAlive || !attacker.Definition.AbilityIds.Contains(orb.AbilityId, StringComparer.Ordinal) ||
            (orb.ExcludeHeroFlag && target.Definition.IsHero) ||
            !ChaosAirOrGround(target) || IsPhaseShifted(target) ||
            !ChaosCooldownReady(attacker.InstanceId, orb.AbilityId))
        {
            return;
        }

        if (orb.ExcludeAbilityIds.Count > 0 &&
            orb.ExcludeAbilityIds.Any(id => target.Definition.AbilityIds.Contains(id, StringComparer.Ordinal)))
        {
            return;
        }

        // MaxNeutralLevel only constrains neutral wild units; PC has no neutral faction.

        // Cap-full check happens before the chance roll and consumes no cooldown.
        if (orb.RespectUnitCap && IsUnitPopulationFull(attacker.Owner))
        {
            return;
        }

        if (!RollChance(orb.ChancePercent))
        {
            return;
        }

        target.Owner = attacker.Owner;
        var tuning = SliceOf(attacker.Owner).ProductionRules?.CombatTuning;
        target.TuningMaxHpScale = tuning is null ? 1.0 : tuning.MaxHpPercent / 100.0;
        target.TuningWeaponDamageScale = tuning is null ? 1.0 : tuning.WeaponDamagePercent / 100.0;
        target.Hp = Math.Min(target.Hp, target.MaxHp);
        target.IsBombardingCastle = false;
        _chaosCurses.Remove(target.InstanceId);
        ArmChaosCooldown(attacker.InstanceId, orb.AbilityId, orb.CooldownSeconds);
        RecordAbilityFx(AbilityFxKind.ChaosSpell, attacker, target, attacker.X, attacker.Y, target.X, target.Y);
    }

    private void OnChaosUnitDeath(UnitState target, UnitState? killer)
    {
        // Never spawn or touch _units here: this runs inside DamageUnit, often
        // inside UpdateUnits' foreach. Queue summons for UpdateChaosAbilities.
        if (_chaosParasites.Remove(target.InstanceId, out var parasite) && Tick < parasite.ExpiresAtTick)
        {
            _pendingChaosSummons.Enqueue(new PendingChaosSummon(
                parasite.CasterOwner, parasite.SummonUnitId, parasite.SummonCount, target.X, target.Y, parasite.InheritedTechTier));
        }

        if (_chaosNightmareParasites.Remove(target.InstanceId, out var nightmare) && Tick < nightmare.ExpiresAtTick)
        {
            _pendingChaosSummons.Enqueue(new PendingChaosSummon(
                nightmare.SourceOwner, nightmare.SummonUnitId, nightmare.SummonCount, target.X, target.Y, nightmare.InheritedTechTier));
        }
    }
}
