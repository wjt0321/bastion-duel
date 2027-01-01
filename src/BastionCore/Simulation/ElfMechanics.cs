using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Elf combat primitives: Ahea healing wave (A0A7 / A00X), ANpa sun strike
/// (A08V), Afae faerie fire (A00W), AUsl sleep (A0EY / ACsl), AIva lifesteal
/// (S003), ANba phoenix mark (A0EA) with its n028 summon, Apsh phase shift
/// (n02U) and the three functional buildings (h059 grace aura, h00Z sheep,
/// h005 beam). Unit numbers come from canonical abilities.json and
/// units.json; the scripted values the canonical rows do not carry live in
/// the elf_rules block of elf_production.json. Adopted interpretations are
/// recorded in project documentation.
/// </summary>
public sealed partial class BattleSimulation
{
    private sealed record PendingElfSummon(FactionId Owner, string UnitId, UnitState At, int? InheritedTechTier = null);

    private sealed record PendingGraceRevive(
        FactionId Owner,
        UnitDefinition Definition,
        BattleLane Lane,
        double X,
        double Y,
        long ResolveAtTick,
        int? InheritedTechTier = null,
        long PopulationRetryUntilTick = 0);

    /// <summary>Max seconds a grace revive waits for population space before expiring.</summary>
    public const double GracePopulationRetryWindowSeconds = 5.0;

    /// <summary>Interval between grace revive population retries inside the window.</summary>
    public const double GracePopulationRetryIntervalSeconds = 1.0;

    private readonly List<PendingElfSummon> _pendingElfSummons = new();
    private readonly List<PendingGraceRevive> _pendingGraceRevives = new();

    private ElfRules? ElfRulesOf(FactionId owner) => SliceOf(owner).ProductionRules?.ElfRules;

    /// <summary>True while Apsh phase shift keeps the unit out of existence.</summary>
    public bool IsPhaseShifted(UnitState unit) => Tick < unit.PhaseShiftExpiresAtTick;

    /// <summary>True while an AUsl sleep keeps the unit from moving, attacking or casting.</summary>
    public bool IsAsleep(UnitState unit) => unit.SleepTicksRemaining > 0;

    /// <summary>True while the h00Z sheep keeps the unit from moving, attacking or casting.</summary>
    public bool IsSheeped(UnitState unit) => unit.SheepTicksRemaining > 0;

    /// <summary>True while Afae faerie fire reduces the unit's armor.</summary>
    public bool HasFaerieFire(UnitState unit) => unit.FaerieFireTicksRemaining > 0;

    /// <summary>True while an ANba phoenix mark is on the unit.</summary>
    public bool HasPhoenixMark(UnitState unit) => unit.PhoenixMarkTicksRemaining > 0;

    private bool IsElfIncapacitated(UnitState unit) =>
        unit.SleepTicksRemaining > 0 || unit.SheepTicksRemaining > 0 || IsPhaseShifted(unit);

    /// <summary>
    /// Runs the elf unit auto-casts on their own cooldowns (independent from
    /// the shared periodic ability cooldown) and resolves the summons and
    /// grace-aura revives queued during this tick's combat.
    /// </summary>
    private void UpdateElfAbilities()
    {
        ResolveElfPending();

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

            if (unit.Definition.ProductionAbilities.HealingWave is { } healingWave)
            {
                TryHealingWave(unit, healingWave);
            }

            if (unit.Definition.ProductionAbilities.SunStrike is { } sunStrike)
            {
                TrySunStrike(unit, sunStrike);
            }

            if (unit.Definition.Abilities.FaerieFire is { } faerieFire)
            {
                TryFaerieFire(unit, faerieFire);
            }
        }
    }

    private void ResolveElfPending()
    {
        if (_pendingElfSummons.Count > 0)
        {
            var summons = _pendingElfSummons.ToArray();
            _pendingElfSummons.Clear();
            foreach (var summon in summons)
            {
                if (Outcome != BattleOutcome.Ongoing)
                {
                    break;
                }

                if (!_data.Units.TryGetValue(summon.UnitId, out var definition))
                {
                    continue;
                }

                // A summon adds a unit to the field, so it obeys the same cap
                // as training, temple duplication and resurrection.
                var cap = GetMaxAliveUnits(summon.Owner);
                if (cap > 0 && GetAliveUnitCount(summon.Owner) >= cap)
                {
                    continue;
                }

                // The dead unit is only a position anchor for the summon.
                SpawnUnitInstance(GetFaction(summon.Owner), definition, summon.At.Lane, summon.At, summon.InheritedTechTier);
            }
        }

        if (_pendingGraceRevives.Count == 0)
        {
            return;
        }

        var pending = _pendingGraceRevives.ToArray();
        _pendingGraceRevives.Clear();
        foreach (var entry in pending)
        {
            if (Tick < entry.ResolveAtTick)
            {
                _pendingGraceRevives.Add(entry);
                continue;
            }

            if (Outcome != BattleOutcome.Ongoing)
            {
                continue;
            }

            if (ElfRulesOf(entry.Owner)?.GraceAura is not { } rule)
            {
                continue;
            }

            var temples = CountCompletedElfBuildings(entry.Owner, rule.BuildingId);
            var rolls = Math.Min(temples, rule.MaxRolls);
            if (rolls <= 0)
            {
                continue;
            }

            var production = SliceOf(entry.Owner).ProductionRules;
            var cap = GetMaxAliveUnits(entry.Owner);
            if (cap > 0 && GetAliveUnitCount(entry.Owner) >= cap)
            {
                // Full population opens a short retry window instead of dropping the
                // revive outright. Probability rolls only happen once a slot is free,
                // so waiting in the queue can never farm extra chances.
                var retryUntil = entry.PopulationRetryUntilTick > 0
                    ? entry.PopulationRetryUntilTick
                    : Tick + ToTicks(GracePopulationRetryWindowSeconds);
                if (Tick < retryUntil)
                {
                    _pendingGraceRevives.Add(entry with
                    {
                        ResolveAtTick = Math.Min(Tick + ToTicks(GracePopulationRetryIntervalSeconds), retryUntil),
                        PopulationRetryUntilTick = retryUntil,
                    });
                }

                continue;
            }

            var succeeded = false;
            for (var roll = 0; roll < rolls && !succeeded; roll++)
            {
                succeeded = RollChance(rule.ChancePercent);
            }

            if (!succeeded)
            {
                continue;
            }

            _nextUnitInstanceId++;
            var revived = new UnitState(
                _nextUnitInstanceId,
                entry.Owner,
                entry.Definition,
                entry.Lane,
                entry.X,
                entry.Y,
                production?.CombatTuning)
            {
                Mana = Math.Min(entry.Definition.ManaMax, entry.Definition.ManaStart),
                TechTierOverride = entry.InheritedTechTier,
            };
            _units.Add(revived);
            GetFaction(entry.Owner).UnitsRevived++;
            RecordStructureAbilityFx(
                AbilityFxKind.GraceRevive,
                entry.Owner,
                rule.BuildingId,
                revived,
                entry.X,
                entry.Y,
                entry.X,
                entry.Y);
        }
    }

    private int CountCompletedElfBuildings(FactionId owner, string buildingId)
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

    /// <summary>
    /// Queues the two death-triggered elf effects: a marked unit's phoenix
    /// summon and the h059 grace-aura revive roll. Nothing is added to the
    /// roster here because deaths happen while UpdateUnits iterates it.
    /// </summary>
    private void OnElfUnitDeath(UnitState target)
    {
        if (target.PhoenixMarkTicksRemaining > 0 &&
            !string.IsNullOrEmpty(target.PhoenixMarkSummonUnitId))
        {
            for (var index = 0; index < target.PhoenixMarkSummonCount; index++)
            {
                _pendingElfSummons.Add(
                    new PendingElfSummon(target.PhoenixMarkOwner, target.PhoenixMarkSummonUnitId, target, TechTierOf(target)));
            }
        }

        if (ElfRulesOf(target.Owner)?.GraceAura is not { } grace ||
            CountCompletedElfBuildings(target.Owner, grace.BuildingId) == 0)
        {
            return;
        }

        foreach (var excluded in grace.ExcludedAbilityIds)
        {
            if (target.Definition.AbilityIds.Contains(excluded, StringComparer.Ordinal))
            {
                return;
            }
        }

        _pendingGraceRevives.Add(new PendingGraceRevive(
            target.Owner,
            target.Definition,
            target.Lane,
            target.X,
            target.Y,
            Tick + ToTicks(grace.DelaySeconds),
            target.TechTierOverride));
    }

    // ------------------------------------------------------------------
    // Unit casts.
    // ------------------------------------------------------------------

    /// <summary>
    /// Ahea healing wave (the map script re-casts A0A7 / A00X as A0A8 / A00Y):
    /// heals the most wounded friendly unit in range, then bounces to the
    /// nearest not-yet-hit ally within BounceRadius of the previous target,
    /// each bounce healing (1 - ReductionPerBounce) of the previous one. A
    /// full-health ally still consumes a bounce, as in the engine
    /// spell. Mana and cooldown are spent only when a wounded target exists.
    /// </summary>
    private void TryHealingWave(UnitState caster, HealingWaveRule rule)
    {
        if (Tick < caster.HealingWaveReadyAtTick || caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        UnitState? best = null;
        var bestFraction = 1.0;
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                ally.HealthFraction >= bestFraction - 1e-9 || IsPhaseShifted(ally) ||
                !RuleTargetsType(rule.Targets, ally.EffectiveTargetType) ||
                !OrganicAllowed(rule.Targets, ally))
            {
                continue;
            }

            var dx = ally.X - caster.X;
            var dy = ally.Y - caster.Y;
            if (dx * dx + dy * dy <= rangeSquared)
            {
                best = ally;
                bestFraction = ally.HealthFraction;
            }
        }

        if (best is null)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.HealingWaveReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);

        var hit = new List<UnitState>(rule.MaxTargets) { best };
        var amount = rule.HealAmount;
        var previous = best;
        HealElfUnit(best, amount);
        RecordAbilityFx(
            AbilityFxKind.HealingWave,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y,
            rule.BounceRadius, drivesCastAnimation: true);

        var bounceSquared = rule.BounceRadius * rule.BounceRadius + 1e-9;
        while (hit.Count < rule.MaxTargets)
        {
            UnitState? next = null;
            var nextDistanceSquared = double.PositiveInfinity;
            foreach (var ally in _units)
            {
                if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                    IsPhaseShifted(ally) || hit.Contains(ally) ||
                    !RuleTargetsType(rule.Targets, ally.EffectiveTargetType) ||
                    !OrganicAllowed(rule.Targets, ally))
                {
                    continue;
                }

                var dx = ally.X - previous.X;
                var dy = ally.Y - previous.Y;
                var distanceSquared = dx * dx + dy * dy;
                if (distanceSquared <= bounceSquared && distanceSquared < nextDistanceSquared)
                {
                    next = ally;
                    nextDistanceSquared = distanceSquared;
                }
            }

            if (next is null)
            {
                break;
            }

            amount *= 1.0 - rule.ReductionPerBounce;
            HealElfUnit(next, amount);
            RecordAbilityFx(
                AbilityFxKind.HealingWave,
                caster,
                next,
                previous.X,
                previous.Y,
                next.X,
                next.Y,
                rule.BounceRadius, drivesCastAnimation: true);
            hit.Add(next);
            previous = next;
        }
    }

    private static void HealElfUnit(UnitState unit, double amount)
    {
        if (amount <= 0)
        {
            return;
        }

        unit.Hp = Math.Min(unit.MaxHp, unit.Hp + amount);
    }

    private bool IsSunStrikeTarget(UnitState caster, UnitState other) =>
        other.IsAlive &&
        other.Owner != caster.Owner &&
        other.Lane == caster.Lane &&
        other.Definition.IsFlying &&
        !other.Definition.IsMechanical &&
        !IsHiddenFrom(caster, other) &&
        other.SpawnProtectionTicksRemaining <= 0 &&
        !IsPhaseShifted(other);

    /// <summary>
    /// ANpa sun strike (A08V, triggered SPELL_Dragonhawk): the cast target is the
    /// nearest enemy flying non-mechanical unit in range; up to MaxTargets
    /// such units within Radius of it each take Damage spell damage and are
    /// stunned (nearest first, then instance order). Stays ready while no
    /// legal target exists.
    /// </summary>
    private void TrySunStrike(UnitState caster, SunStrikeRule rule)
    {
        if (Tick < caster.SunStrikeReadyAtTick || caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSquared = rule.Range * rule.Range + 1e-9;
        UnitState? castTarget = null;
        var bestDistanceSquared = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!IsSunStrikeTarget(caster, other))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= rangeSquared && distanceSquared < bestDistanceSquared)
            {
                castTarget = other;
                bestDistanceSquared = distanceSquared;
            }
        }

        if (castTarget is null)
        {
            return;
        }

        var victims = new List<(UnitState Unit, double DistanceSquared)>();
        var radiusSquared = rule.Radius * rule.Radius + 1e-9;
        foreach (var other in _units)
        {
            if (!IsSunStrikeTarget(caster, other))
            {
                continue;
            }

            var dx = other.X - castTarget.X;
            var dy = other.Y - castTarget.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= radiusSquared)
            {
                victims.Add((other, distanceSquared));
            }
        }

        victims.Sort((left, right) =>
        {
            var byDistance = left.DistanceSquared.CompareTo(right.DistanceSquared);
            return byDistance != 0
                ? byDistance
                : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
        });

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.SunStrikeReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        RecordAbilityFx(
            AbilityFxKind.SunStrike,
            caster,
            castTarget,
            caster.X,
            caster.Y,
            castTarget.X,
            castTarget.Y,
            rule.Radius, drivesCastAnimation: true);

        var count = Math.Min(victims.Count, rule.MaxTargets);
        for (var index = 0; index < count; index++)
        {
            var victim = victims[index].Unit;
            ApplySpellDamage(caster, victim, rule.Damage);
            if (!victim.IsAlive)
            {
                continue;
            }

            var seconds = victim.Definition.IsHero ? rule.HeroStunSeconds : rule.StunSeconds;
            var ticks = ToTicks(seconds);
            if (ticks > 0)
            {
                _statuses.ApplyStun(victim, "elf-sun-strike", rule.AbilityId, ticks);
            }
        }
    }

    /// <summary>
    /// Afae faerie fire (A00W): auto-cast on the nearest enemy in range that
    /// does not carry the debuff yet; its armor is reduced for the duration
    /// (heroes: HeroDurationSeconds). A repeat cast never stacks.
    /// </summary>
    private void TryFaerieFire(UnitState caster, FaerieFireRule rule)
    {
        if (Tick < caster.FaerieFireReadyAtTick || caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSquared = rule.Range * rule.Range + 1e-9;
        UnitState? best = null;
        var bestDistanceSquared = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                other.FaerieFireTicksRemaining > 0 || IsHiddenFrom(caster, other) ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) ||
                !RuleTargetsType(rule.Targets, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= rangeSquared && distanceSquared < bestDistanceSquared)
            {
                best = other;
                bestDistanceSquared = distanceSquared;
            }
        }

        if (best is null)
        {
            return;
        }

        var seconds = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        var ticks = ScaleStatusDurationTicks(best, ToTicks(seconds));
        if (ticks <= 0)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.FaerieFireReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        best.FaerieFireTicksRemaining = Math.Max(best.FaerieFireTicksRemaining, ticks);
        best.FaerieFireArmorReduction = Math.Max(best.FaerieFireArmorReduction, rule.ArmorReduction);
        RecordAbilityFx(
            AbilityFxKind.FaerieFire,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y, drivesCastAnimation: true);
    }

    // ------------------------------------------------------------------
    // On-attack and on-damage riders.
    // ------------------------------------------------------------------

    /// <summary>
    /// AUsl sleep (A0EY / ACsl): the attack target sleeps for the duration
    /// (heroes: HeroDurationSeconds) and wakes on the next damage instance.
    /// Mana and the spell's own cooldown are spent only on a landed cast.
    /// </summary>
    private void TryElfSleep(UnitState attacker, UnitState target, OnAttackSpellRule spell)
    {
        if (Tick < attacker.SleepReadyAtTick || attacker.Mana + 1e-9 < spell.ManaCost ||
            !IsSpellTarget(attacker, target, spell))
        {
            return;
        }

        var seconds = target.Definition.IsHero ? spell.HeroDurationSeconds : spell.DurationSeconds ?? 0.0;
        var ticks = ScaleStatusDurationTicks(target, ToTicks(seconds));
        if (ticks <= 0)
        {
            return;
        }

        attacker.Mana = Math.Max(0.0, attacker.Mana - spell.ManaCost);
        attacker.SleepReadyAtTick = Tick + ToTicks(spell.CooldownSeconds);
        target.SleepTicksRemaining = Math.Max(target.SleepTicksRemaining, ticks);
        RecordAbilityFx(
            AbilityFxKind.Sleep,
            attacker,
            target,
            attacker.X,
            attacker.Y,
            target.X,
            target.Y, drivesCastAnimation: true);
    }

    /// <summary>
    /// AIva lifesteal (S003): the primary weapon hit heals the attacker by
    /// Fraction of the health it removed. Splash, bonus damage and spells
    /// never feed it.
    /// </summary>
    private void ApplyElfLifesteal(UnitState attacker, UnitState target, double damageDealt)
    {
        if (damageDealt <= 0 || !attacker.IsAlive ||
            attacker.Definition.Abilities.Lifesteal is not { } rule ||
            !RuleTargetsType(rule.Targets, target.EffectiveTargetType))
        {
            return;
        }

        var before = attacker.Hp;
        attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + damageDealt * rule.Fraction);
        var healed = attacker.Hp - before;
        if (healed >= 18.0)
        {
            RecordCombatPopup(attacker.Owner, CombatPopupKind.Heal, attacker.X, attacker.Y, (int)Math.Round(healed));
        }
    }

    /// <summary>
    /// ANba phoenix mark (A0EA): an attack against a ground, organic,
    /// non-legendary target spends mana and the cooldown, adds BonusDamage
    /// as one more weapon-damage instance of the attacker's attack type and
    /// marks the target. A marked unit that dies summons SummonCount copies
    /// of SummonUnitId for the marker's owner. The ability row's own range
    /// (600) is narrower than the unit's 650 weapon range and is not used as
    /// a gate: an attack that lands is in range, exactly like the other
    /// on-attack triggers.
    /// </summary>
    private void ApplyElfPhoenixMark(
        UnitState attacker,
        UnitState target,
        double defenseFactor,
        double multiplier,
        double armorFactor)
    {
        if (attacker.Definition.Abilities.PhoenixMark is not { } rule ||
            !attacker.IsAlive || !target.IsAlive || target.Definition.IsLegendary ||
            IsPhaseShifted(target) ||
            Tick < attacker.PhoenixMarkReadyAtTick || attacker.Mana + 1e-9 < rule.ManaCost ||
            !RuleTargetsType(rule.Targets, target.EffectiveTargetType) ||
            !OrganicAllowed(rule.Targets, target))
        {
            return;
        }

        attacker.Mana = Math.Max(0.0, attacker.Mana - rule.ManaCost);
        attacker.PhoenixMarkReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        target.PhoenixMarkTicksRemaining = Math.Max(
            target.PhoenixMarkTicksRemaining,
            ToTicks(rule.DurationSeconds));
        target.PhoenixMarkOwner = attacker.Owner;
        target.PhoenixMarkSummonUnitId = rule.SummonUnitId;
        target.PhoenixMarkSummonCount = rule.SummonCount;
        RecordAbilityFx(
            AbilityFxKind.PhoenixMark,
            attacker,
            target,
            attacker.X,
            attacker.Y,
            target.X,
            target.Y);

        DamageUnitWithFeedback(
            target,
            ApplyWeaponFlatDamageRule(
                target,
                rule.BonusDamage * UnitWeaponDamageScale(attacker) * defenseFactor * multiplier * armorFactor),
            attacker.Owner,
            attacker,
            new HitFeedbackContext(UnitHitCategory.Weapon));
    }

    /// <summary>
    /// Apsh phase shift: the first damage instance that reaches a ready unit
    /// with enough mana is negated and the unit leaves existence for the
    /// duration (invulnerable, untargetable, unable to attack). Returns true
    /// when the triggering instance must be dropped.
    /// </summary>
    private bool TryElfPhaseShift(UnitState target)
    {
        if (target.Definition.Abilities.PhaseShift is not { } rule ||
            IsPhaseShifted(target) || Tick < target.PhaseShiftReadyAtTick ||
            target.Mana + 1e-9 < rule.ManaCost)
        {
            return false;
        }

        var seconds = target.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        target.Mana = Math.Max(0.0, target.Mana - rule.ManaCost);
        target.PhaseShiftExpiresAtTick = Tick + ToTicks(seconds);
        target.PhaseShiftReadyAtTick = Tick + ToTicks(rule.CooldownSeconds);
        RecordAbilityFx(
            AbilityFxKind.PhaseShift,
            target,
            target,
            target.X,
            target.Y,
            target.X,
            target.Y);
        return true;
    }

    // ------------------------------------------------------------------
    // Functional buildings.
    // ------------------------------------------------------------------

    /// <summary>
    /// Runs the per-tick routine of the three elf functional buildings.
    /// Returns false when the building is not one of them so the caller can
    /// fall through to the other structure branches.
    /// </summary>
    private bool UpdateElfFunctionalBuilding(BuildingState building)
    {
        var rules = ElfRulesOf(building.Owner);
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.Sheep.BuildingId, StringComparison.Ordinal))
        {
            UpdateElfSheep(building, rules.Sheep);
            return true;
        }

        if (string.Equals(id, rules.Beam.BuildingId, StringComparison.Ordinal))
        {
            UpdateElfBeam(building, rules.Beam);
            return true;
        }

        // The grace aura has no per-tick routine: revives are queued on death.
        return string.Equals(id, rules.GraceAura.BuildingId, StringComparison.Ordinal);
    }

    private List<UnitState> ElfBuildingCandidates(BuildingState building)
    {
        var candidates = new List<UnitState>();
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.Owner != building.Owner &&
                unit.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(unit))
            {
                candidates.Add(unit);
            }
        }

        return candidates;
    }

    /// <summary>
    /// h00Z sheep (A017): every cooldown, turn one random enemy unit into a
    /// sheep for 45 s. A sheep cannot move, attack or cast but can still be
    /// damaged. Units carrying an immune ability (A070) are unaffected and
    /// n01T resists 60% of the time; both outcomes still spend the cooldown.
    /// Stays ready while no enemy unit exists.
    /// </summary>
    private void UpdateElfSheep(BuildingState building, ElfSheepRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = ElfBuildingCandidates(building);
        if (candidates.Count == 0)
        {
            return;
        }

        var target = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        foreach (var immune in rule.ImmuneAbilityIds)
        {
            if (target.Definition.AbilityIds.Contains(immune, StringComparer.Ordinal))
            {
                return;
            }
        }

        if (rule.ResistUnitIds.Contains(target.Definition.Id, StringComparer.Ordinal) &&
            RollChance(rule.ResistChancePercent))
        {
            return;
        }

        var ticks = ScaleStatusDurationTicks(target, ToTicks(rule.DurationSeconds));
        if (ticks <= 0)
        {
            return;
        }

        target.SheepTicksRemaining = Math.Max(target.SheepTicksRemaining, ticks);
        RecordStructureAbilityFx(
            AbilityFxKind.Sheep,
            building.Owner,
            building.Definition.Id,
            target,
            building.CenterX,
            building.CenterY,
            target.X,
            target.Y);
    }

    /// <summary>
    /// h005 beam (A000): every cooldown, deal Damage spell damage to one
    /// random enemy unit anywhere on the field. Stays ready while no enemy
    /// unit exists.
    /// </summary>
    private void UpdateElfBeam(BuildingState building, ElfBeamRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = ElfBuildingCandidates(building);
        if (candidates.Count == 0)
        {
            return;
        }

        var target = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordStructureAbilityFx(
            AbilityFxKind.Beam,
            building.Owner,
            building.Definition.Id,
            target,
            building.CenterX,
            building.CenterY,
            target.X,
            target.Y);
        ApplyElfBuildingSpellDamage(building, target, rule.Damage);
    }

    private void ApplyElfBuildingSpellDamage(BuildingState building, UnitState target, double rawDamage)
    {
        if (!target.IsAlive || rawDamage <= 0)
        {
            return;
        }

        var hpBefore = target.Hp;
        DamageUnit(target, ResolveSpellDamage(target, rawDamage), building.Owner);
        RecordFunctionalDamage(building, hpBefore, target);
    }

    /// <summary>
    /// Presentation cue for an effect cast by a structure. The source is a
    /// building, so the event carries its id with instance id 0.
    /// </summary>
    private void RecordStructureAbilityFx(
        AbilityFxKind kind,
        FactionId owner,
        string sourceId,
        UnitState? target,
        double fromX,
        double fromY,
        double toX,
        double toY,
        double radius = 0.0)
    {
        _nextAbilityFxId++;
        _abilityFx.Add(new AbilityFxEvent(
            EventId: _nextAbilityFxId,
            Tick: Tick,
            Kind: kind,
            Owner: owner,
            SourceInstanceId: 0,
            SourceUnitId: sourceId,
            TargetInstanceId: target?.InstanceId,
            FromX: fromX,
            FromY: fromY,
            ToX: toX,
            ToY: toY,
            Radius: radius));
    }
}
