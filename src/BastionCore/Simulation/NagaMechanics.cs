using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Naga combat primitives: queen purge (A02U, script slot 24 Sh), queen summon
/// (A02S AOsf) with 45 s timed-life lobsters, red-snake mana shield (A0GA ANms),
/// carapace damage-taken factor (A01C/A0G7 AUts), carapace orb stun (A0G5 ACtb
/// and A0G9 AUcs on-attack triggers live in BS.cs), murloc double spawn
/// (A07J/Ic/Rc via preset list), three-generation hydra death splits and the
/// four functional buildings (h00G coral statue, h00I pyramid, h00N tidal
/// guard, h00M siren oracle). Unit ids and tuning numbers come from preset
/// naga_rules and canonical abilities.json; adopted interpretations are
/// recorded in design notes and preset notes.
/// </summary>
public sealed partial class BattleSimulation
{
    // Adopted auto-cast trigger distance for the mana shield (the Table Range
    // field of ANms is the buff range 128, not a useful enemy-detection radius).
    private const double NagaManaShieldEnemyTriggerRange = 600.0;

    private sealed record PendingNagaSplit(FactionId Owner, string ChildUnitId, UnitState Anchor, int? InheritedTechTier = null);

    private readonly List<PendingNagaSplit> _pendingNagaSplits = new();

    public bool IsManaShieldActive(UnitState unit) => unit.IsAlive && unit.ManaShieldActive;

    private NagaRules? NagaRulesOf(FactionId owner) => SliceOf(owner).ProductionRules?.NagaRules;

    private static bool NagaTargetsMatch(IReadOnlyList<string> targets, string targetType) =>
        targets.Count == 0 || targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Runs at the end of UpdateUnits (after the per-unit movement/combat loop
    /// has finished, outside its foreach), so removing expired summons and
    /// appending pending split children is safe here.
    /// </summary>
    private void UpdateNagaAbilities()
    {
        // Timed-life summons (n00W 45 s): despawn cleanly without bounty, kill
        // credit, UnitsLost or death-triggered passives.
        if (_units.Any(unit => unit.ExpiresAtTick > 0 && Tick >= unit.ExpiresAtTick))
        {
            _units.RemoveAll(unit =>
                unit.ExpiresAtTick > 0 && Tick >= unit.ExpiresAtTick);
        }

        ResolveNagaPendingSplits();

        if (Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var unitCount = _units.Count;
        for (var index = 0; index < unitCount; index++)
        {
            var unit = _units[index];
            if (!unit.IsAlive || Outcome != BattleOutcome.Ongoing ||
                unit.StunTicksRemaining > 0 || unit.SpawnProtectionTicksRemaining > 0 ||
                IsElfIncapacitated(unit))
            {
                continue;
            }

            var abilities = unit.Definition.ProductionAbilities;
            if (abilities.PurgeCast is { } purge)
            {
                TryNagaPurge(unit, purge);
            }

            if (abilities.Summon is { } summon)
            {
                TryNagaSummon(unit, summon);
            }

            if (abilities.ManaShield is { } shield)
            {
                UpdateNagaManaShield(unit, shield);
            }
        }
    }

    private void ResolveNagaPendingSplits()
    {
        if (_pendingNagaSplits.Count == 0)
        {
            return;
        }

        var pending = _pendingNagaSplits.ToArray();
        _pendingNagaSplits.Clear();
        foreach (var entry in pending)
        {
            if (Outcome != BattleOutcome.Ongoing)
            {
                break;
            }

            if (!_data.Units.TryGetValue(entry.ChildUnitId, out var definition))
            {
                continue;
            }

            var cap = GetMaxAliveUnits(entry.Owner);
            if (cap > 0 && GetAliveUnitCount(entry.Owner) >= cap)
            {
                continue;
            }

            // SpawnUnitInstance anchors X/Y on the dead parent reference without
            // mutating it. Children inherit the parent's effective tech tier.
            SpawnUnitInstance(GetFaction(entry.Owner), definition, entry.Anchor.Lane, entry.Anchor, entry.InheritedTechTier);
        }
    }

    private void TryNagaPurge(UnitState caster, PurgeCastRule rule)
    {
        if (Tick < caster.PurgeCastReadyAtTick || caster.Mana < rule.ManaCost)
        {
            return;
        }

        UnitState? best = null;
        var bestDistanceSquared = double.PositiveInfinity;
        var rangeSquared = rule.Range * rule.Range;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                IsPhaseShifted(other) || other.SpawnProtectionTicksRemaining > 0 ||
                IsHiddenFrom(caster, other) ||
                !NagaTargetsMatch(rule.Targets, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            var distSquared = dx * dx + dy * dy;
            if (distSquared > rangeSquared + 1e-9 || distSquared >= bestDistanceSquared)
            {
                continue;
            }

            best = other;
            bestDistanceSquared = distSquared;
        }

        if (best is null)
        {
            return;
        }

        caster.Mana -= rule.ManaCost;
        caster.PurgeCastReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        ApplyPurge(caster, best);
        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        var ticks = ScaleStatusDurationTicks(best, ToTicks(seconds));
        ApplyMechanicalSlow(best, rule.MoveSpeedFactor, rule.AttackSpeedFactor, ticks);
        RecordAbilityFx(
            AbilityFxKind.NagaPurge,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y, drivesCastAnimation: true);
    }

    private void TryNagaSummon(UnitState caster, SummonRule rule)
    {
        if (Tick < caster.SummonReadyAtTick || caster.Mana < rule.ManaCost ||
            !_data.Units.TryGetValue(rule.SummonUnitId, out var definition))
        {
            return;
        }

        // Summon only when an enemy unit is engaged in this lane (or caster is hurt).
        var enemyNear = _units.Any(other =>
            other.IsAlive && other.Owner != caster.Owner && other.Lane == caster.Lane &&
            other.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(other));
        if (!enemyNear && caster.Hp >= caster.MaxHp)
        {
            return;
        }

        var cap = GetMaxAliveUnits(caster.Owner);
        var alive = GetAliveUnitCount(caster.Owner);
        var room = cap > 0 ? Math.Max(0, cap - alive) : rule.Count;
        var count = Math.Min(rule.Count, room);
        if (count <= 0)
        {
            return;
        }

        caster.Mana -= rule.ManaCost;
        caster.SummonReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        UnitState? lastSpawned = null;
        var expiresAt = Tick + ToTicks(rule.DurationSeconds);
        for (var index = 0; index < count; index++)
        {
            var child = SpawnUnitInstance(GetFaction(caster.Owner), definition, caster.Lane, caster, TechTierOf(caster));
            child.ExpiresAtTick = expiresAt;
            lastSpawned = child;
        }

        if (lastSpawned is not null)
        {
            RecordAbilityFx(
                AbilityFxKind.NagaSummon,
                caster,
                lastSpawned,
                caster.X,
                caster.Y,
                lastSpawned.X,
                lastSpawned.Y, drivesCastAnimation: true);
        }
    }

    private void UpdateNagaManaShield(UnitState unit, ManaShieldRule rule)
    {
        if (unit.ManaShieldActive)
        {
            if (unit.Mana <= 1e-6)
            {
                unit.ManaShieldActive = false;
            }

            return;
        }

        if (Tick < unit.ManaShieldReadyAtTick || unit.Mana < rule.ManaCost)
        {
            return;
        }

        var enemyClose = _units.Any(other =>
            other.IsAlive && other.Owner != unit.Owner && other.Lane == unit.Lane &&
            !IsPhaseShifted(other) &&
            DistanceSquared(unit, other) <= NagaManaShieldEnemyTriggerRange * NagaManaShieldEnemyTriggerRange);
        if (!enemyClose && unit.Hp >= unit.MaxHp)
        {
            return;
        }

        unit.Mana -= rule.ManaCost;
        unit.ManaShieldActive = true;
        unit.ManaShieldReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        RecordAbilityFx(
            AbilityFxKind.NagaManaShield,
            unit,
            unit,
            unit.X,
            unit.Y,
            unit.X,
            unit.Y, drivesCastAnimation: true);
    }

    private static double DistanceSquared(UnitState left, UnitState right)
    {
        var dx = left.X - right.X;
        var dy = left.Y - right.Y;
        return dx * dx + dy * dy;
    }

    private void AbsorbWithNagaManaShield(UnitState target, ref double damage, out double absorbedAmount)
    {
        absorbedAmount = 0.0;
        var absorbPerMana = target.Definition.ProductionAbilities.ManaShield?.DamageAbsorbPerMana ?? 0.0;
        if (absorbPerMana <= 0 || target.Mana <= 0)
        {
            target.ManaShieldActive = false;
            return;
        }

        var manaBefore = target.Mana;
        var absorb = Math.Min(damage, target.Mana * absorbPerMana);
        absorbedAmount = absorb;
        target.Mana = Math.Max(0.0, target.Mana - absorb / absorbPerMana);
        damage -= absorb;
        if (target.Mana <= 1e-6)
        {
            target.ManaShieldActive = false;
            // Presentation-only shield-break cue when mana depletes from an active shield (no RNG/damage side effects).
            if (manaBefore > 0.0)
            {
                RecordCombatPopup(target.Owner, CombatPopupKind.ShieldBreak, target.X, target.Y, 1);
            }
        }
    }

    private void ApplyNagaCarapaceOrb(UnitState attacker, UnitState primaryTarget, OnAttackSpellRule spell)
    {
        if (Tick < attacker.CarapaceOrbReadyAtTick || !IsSpellTarget(attacker, primaryTarget, spell))
        {
            return;
        }

        attacker.CarapaceOrbReadyAtTick = Tick + ToTicks(Math.Max(0.1, spell.CooldownSeconds));
        RecordAbilityFx(
            AbilityFxKind.NagaCarapaceOrb,
            attacker,
            primaryTarget,
            attacker.X,
            attacker.Y,
            primaryTarget.X,
            primaryTarget.Y);
        ApplySpellDamage(attacker, primaryTarget, spell.Damage);
        if (!primaryTarget.IsAlive)
        {
            return;
        }

        var seconds = primaryTarget.Definition.IsHero
            ? spell.HeroDurationSeconds
            : spell.DurationSeconds ?? 0.0;
        if (seconds > 0)
        {
            _statuses.ApplyStun(
                primaryTarget,
                "naga-carapace-orb",
                spell.TriggeredAbilityId,
                ToTicks(seconds));
        }
    }

    private void OnNagaUnitDeath(UnitState target)
    {
        var naga = NagaRulesOf(target.Owner);
        if (naga is null ||
            !naga.DeathSplits.TryGetValue(target.Definition.Id, out var split))
        {
            return;
        }

        var parentTier = TechTierOf(target);
        for (var index = 0; index < split.Count; index++)
        {
            _pendingNagaSplits.Add(new PendingNagaSplit(target.Owner, split.ChildUnitId, target, parentTier));
        }
    }

    private int CountCompletedNagaBuildings(FactionId owner, string buildingId)
    {
        var count = 0;
        foreach (var slot in GetFaction(owner).Slots)
        {
            if (slot is { IsUnderConstruction: false } && !slot.IsDestroyed &&
                string.Equals(slot.Definition.Id, buildingId, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    private double NagaCoralUnitRegenBonus(UnitState unit)
    {
        var naga = NagaRulesOf(unit.Owner);
        if (naga is null)
        {
            return 0.0;
        }

        return CountCompletedNagaBuildings(unit.Owner, naga.CoralStatue.BuildingId) *
               naga.CoralStatue.UnitHpRegenPerSecond;
    }

    private double NagaCoralBuildingRegenBonus(BuildingState building)
    {
        var naga = NagaRulesOf(building.Owner);
        if (naga is null || building.IsUnderConstruction)
        {
            return 0.0;
        }

        return CountCompletedNagaBuildings(building.Owner, naga.CoralStatue.BuildingId) *
               naga.CoralStatue.BuildingHpRegenPerSecond;
    }

    private bool UpdateNagaFunctionalBuilding(BuildingState building)
    {
        var rules = NagaRulesOf(building.Owner);
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.Pyramid.BuildingId, StringComparison.Ordinal))
        {
            UpdateNagaPyramid(building, rules.Pyramid);
            return true;
        }

        if (string.Equals(id, rules.TidalGuard.BuildingId, StringComparison.Ordinal))
        {
            UpdateNagaTidalGuard(building, rules.TidalGuard);
            return true;
        }

        if (string.Equals(id, rules.SirenOracle.BuildingId, StringComparison.Ordinal))
        {
            UpdateNagaSirenOracle(building, rules.SirenOracle);
            return true;
        }

        // Coral statue is an aura (handled in regen); suppress human fallback logic.
        return string.Equals(id, rules.CoralStatue.BuildingId, StringComparison.Ordinal);
    }

    private List<UnitState> NagaEnemyBuildingCandidates(BuildingState building, bool groundOnly)
    {
        var candidates = new List<UnitState>();
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner == building.Owner ||
                unit.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(unit) ||
                (groundOnly && unit.EffectiveTargetType != "ground"))
            {
                continue;
            }

            candidates.Add(unit);
        }

        return candidates;
    }

    private void UpdateNagaPyramid(BuildingState building, NagaPyramidRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = NagaEnemyBuildingCandidates(building, groundOnly: true);
        if (candidates.Count == 0)
        {
            return;
        }

        var center = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordStructureAbilityFx(
            AbilityFxKind.NagaPyramid,
            building.Owner,
            building.Definition.Id,
            center,
            building.CenterX,
            building.CenterY,
            center.X,
            center.Y,
            rule.Radius);

        var radiusSquared = rule.Radius * rule.Radius;
        var affected = _units.Where(unit =>
            unit.IsAlive && unit.Owner != building.Owner &&
            unit.EffectiveTargetType == "ground" &&
            unit.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(unit) &&
            (unit.X - center.X) * (unit.X - center.X) + (unit.Y - center.Y) * (unit.Y - center.Y) <=
            radiusSquared + 1e-9).ToArray();
        foreach (var victim in affected)
        {
            var hpBefore = victim.Hp;
            DamageUnit(victim, ResolveSpellDamage(victim, rule.Damage), building.Owner);
            RecordFunctionalDamage(building, hpBefore, victim);
            if (victim.IsAlive)
            {
                var ticks = ScaleStatusDurationTicks(victim, ToTicks(rule.DurationSeconds));
                ApplyMechanicalSlow(victim, rule.MoveSpeedFactor, rule.AttackSpeedFactor, ticks);
            }
        }
    }

    private void UpdateNagaTidalGuard(BuildingState building, NagaTidalGuardRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = NagaEnemyBuildingCandidates(building, groundOnly: true);
        if (candidates.Count == 0)
        {
            return;
        }

        var center = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordStructureAbilityFx(
            AbilityFxKind.NagaTidalWave,
            building.Owner,
            building.Definition.Id,
            center,
            building.CenterX,
            building.CenterY,
            center.X,
            center.Y,
            rule.SplashRadius);

        var radiusSquared = rule.SplashRadius * rule.SplashRadius;
        var affected = _units.Where(unit =>
            unit.IsAlive && unit.Owner != building.Owner &&
            unit.EffectiveTargetType == "ground" &&
            unit.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(unit) &&
            (unit.X - center.X) * (unit.X - center.X) + (unit.Y - center.Y) * (unit.Y - center.Y) <=
            radiusSquared + 1e-9).ToArray();
        foreach (var victim in affected)
        {
            var hpBefore = victim.Hp;
            DamageUnit(victim, ResolveSpellDamage(victim, rule.Damage), building.Owner);
            RecordFunctionalDamage(building, hpBefore, victim);
        }
    }

    /// <summary>
    /// h00M siren oracle (script Nh 9423-9430 + gB 2573-2588 + ANch charm):
    /// picks a random enemy from the whole hostile pool (air and ground), arms
    /// the 18 s cooldown, then applies eligibility checks (A070 immune, level
    /// above MaxUnitLevel, n01T resist roll, new-owner MaxAliveUnits cap). Like
    /// script and ElfSheep, failed eligibility after the pick still consumes the
    /// cooldown. On success UnitState.Owner is permanently changed so movement
    /// direction and targeting flip automatically.
    /// </summary>
    private void UpdateNagaSirenOracle(BuildingState building, NagaSirenOracleRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = NagaEnemyBuildingCandidates(building, groundOnly: false);
        if (candidates.Count == 0)
        {
            return;
        }

        var target = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);

        if (target.Definition.Level > rule.MaxUnitLevel ||
            target.Definition.IsHero ||
            rule.ImmuneAbilityIds.Any(id => target.Definition.AbilityIds.Contains(id, StringComparer.Ordinal)) ||
            (rule.ResistUnitIds.Contains(target.Definition.Id, StringComparer.Ordinal) &&
             RollChance(rule.ResistChancePercent)))
        {
            return;
        }

        var cap = NagaRulesOf(building.Owner) is not null
            ? GetMaxAliveUnits(building.Owner)
            : 0;
        if (cap > 0 && GetAliveUnitCount(building.Owner) >= cap)
        {
            return;
        }

        RecordStructureAbilityFx(
            AbilityFxKind.NagaCharm,
            building.Owner,
            building.Definition.Id,
            target,
            building.CenterX,
            building.CenterY,
            target.X,
            target.Y);

        target.Owner = building.Owner;
        var tuning = SliceOf(building.Owner).ProductionRules?.CombatTuning;
        target.TuningMaxHpScale = tuning is null ? 1.0 : tuning.MaxHpPercent / 100.0;
        target.TuningWeaponDamageScale = tuning is null ? 1.0 : tuning.WeaponDamagePercent / 100.0;
        target.Hp = Math.Min(target.Hp, target.MaxHp);
        target.IsBombardingCastle = false;
    }
}
