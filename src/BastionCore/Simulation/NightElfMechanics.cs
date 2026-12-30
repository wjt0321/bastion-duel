using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Night Elf combat primitives (Awar/Aroc/Afbk/Aven/Adda/AOwk/AEer/ANpa/Ahea
/// targeting). All numbers come from canonical abilities.json or the explicit
/// scripted_casts entries in nightelf_production.json.
/// </summary>
public sealed partial class BattleSimulation
{
    /// <summary>Auto-cast gate: shadow units only re-enter wind walk at 50+ mana.</summary>
    public const double WindWalkCastManaThreshold = 50.0;

    internal SliceConfig SliceOf(FactionId faction) =>
        faction == FactionId.Player ? _playerSlice : _enemySlice;

    private static int ScaleStatusDurationTicks(UnitState target, int baseTicks)
    {
        var factor = target.Definition.Abilities.NegativeStatusResistance?.DurationFactor ?? 1.0;
        return Math.Max(0, (int)Math.Round(baseTicks * factor, MidpointRounding.AwayFromZero));
    }

    private static bool RuleTargetsType(IReadOnlyList<string> targets, string targetType) =>
        targets.Count == 0 || targets.Contains(targetType, StringComparer.OrdinalIgnoreCase);

    private static bool OrganicAllowed(IReadOnlyList<string> targets, UnitState candidate) =>
        !targets.Contains("organic", StringComparer.OrdinalIgnoreCase) || !candidate.Definition.IsMechanical;

    internal static bool AutoHealTargetAllowed(AutoHealRule rule, UnitState ally) =>
        RuleTargetsType(rule.Targets, ally.EffectiveTargetType) && OrganicAllowed(rule.Targets, ally);

    /// <summary>Abfk feedback: burns up to DataA mana and deals DataB x burned as spell damage.</summary>
    private void ApplyManaBurnOnHit(UnitState attacker, UnitState target)
    {
        if (attacker.Definition.Abilities.ManaBurn is not { } rule || !target.IsAlive)
        {
            return;
        }

        if (!RuleTargetsType(rule.Targets, target.EffectiveTargetType) ||
            target.MaxMana <= 0 || target.Mana <= 0)
        {
            return;
        }

        var burned = Math.Min(target.Mana, rule.ManaBurn);
        if (burned <= 0)
        {
            return;
        }

        target.Mana -= burned;
        RecordAbilityFx(AbilityFxKind.ManaBurn, attacker, target, attacker.X, attacker.Y, target.X, target.Y, 40.0);
        if (burned >= 5.0)
        {
            RecordCombatPopup(attacker.Owner, CombatPopupKind.ManaBurn, target.X, target.Y, (int)Math.Round(burned));
        }

        ApplySpellDamage(attacker, target, burned * rule.DamageMultiplier);
    }

    /// <summary>
    /// Awar pulverize: on a landed basic attack roll DataA% once; on success deal
    /// DataB normal damage around the primary target (full inside DataC, half
    /// inside DataD), excluding the primary and only to same-lane ground enemies.
    /// </summary>
    private void ApplyAreaProcs(UnitState attacker, UnitState primaryTarget)
    {
        foreach (var proc in attacker.Definition.Abilities.AreaProcs)
        {
            if (!RuleTargetsType(proc.Targets, primaryTarget.EffectiveTargetType))
            {
                continue;
            }

            if (!RollChance(proc.ChancePercent))
            {
                continue;
            }

            var fullSquared = proc.FullRadius * proc.FullRadius;
            var halfSquared = proc.HalfRadius * proc.HalfRadius;
            var victims = new List<(UnitState Unit, double Factor, double DistanceSquared)>();
            foreach (var other in _units)
            {
                if (!other.IsAlive ||
                    other.Owner == attacker.Owner ||
                    other.Lane != primaryTarget.Lane ||
                    ReferenceEquals(other, primaryTarget) ||
                    !string.Equals(other.EffectiveTargetType, "ground", StringComparison.Ordinal) ||
                    !RuleTargetsType(proc.Targets, other.EffectiveTargetType))
                {
                    continue;
                }

                var dx = other.X - primaryTarget.X;
                var dy = other.Y - primaryTarget.Y;
                var distanceSquared = dx * dx + dy * dy;
                var factor = distanceSquared <= fullSquared + 1e-9
                    ? 1.0
                    : distanceSquared <= halfSquared + 1e-9 ? 0.5 : 0.0;
                if (factor > 0)
                {
                    victims.Add((other, factor, distanceSquared));
                }
            }

            victims.Sort((left, right) =>
            {
                var byDistance = left.DistanceSquared.CompareTo(right.DistanceSquared);
                return byDistance != 0
                    ? byDistance
                    : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
            });
            if (victims.Count > 0)
            {
                RecordAbilityFx(AbilityFxKind.PulverizeWave, attacker, primaryTarget, attacker.X, attacker.Y, primaryTarget.X, primaryTarget.Y, proc.HalfRadius > 0 ? proc.HalfRadius : proc.FullRadius);
            }

            foreach (var (victim, factor, _) in victims)
            {
                var scaled = proc.Damage * factor *
                    AbilityRules.DefenseWeaponFactor(victim.Definition.Abilities.Defense, AttackType.Normal) *
                    _data.GetDamageMultiplier(AttackType.Normal, victim.Definition.ArmorType) *
                    ArmorFactorFor(victim);
                DamageUnitWithFeedback(victim, ApplyWeaponFlatDamageRule(victim, scaled), attacker.Owner, attacker, new HitFeedbackContext(UnitHitCategory.Splash));
            }
        }
    }

    /// <summary>
    /// Aroc multi-shot: after the primary hit, the same weapon resolves
    /// independently against up to TargetCount-1 nearest same-lane eligible
    /// enemies within Data(Area) of the attacker (total = DataC + 2).
    /// </summary>
    private void ApplyMultiTargetAttack(UnitState attacker, UnitState primaryTarget, AttackProfile attack)
    {
        var rule = attacker.Definition.Abilities.MultiTargetAttack;
        if (rule is null || rule.TargetCount <= 1)
        {
            return;
        }

        var radiusSquared = rule.Radius * rule.Radius + 1e-9;
        var candidates = new List<(UnitState Unit, double DistanceSquared)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == attacker.Owner ||
                other.Lane != attacker.Lane ||
                ReferenceEquals(other, primaryTarget) ||
                !RuleTargetsType(rule.Targets, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - attacker.X;
            var dy = other.Y - attacker.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= radiusSquared)
            {
                candidates.Add((other, distanceSquared));
            }
        }

        candidates.Sort((left, right) =>
        {
            var byDistance = left.DistanceSquared.CompareTo(right.DistanceSquared);
            return byDistance != 0
                ? byDistance
                : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
        });

        var extraCount = Math.Min(rule.TargetCount - 1, candidates.Count);
        for (var index = 0; index < extraCount; index++)
        {
            var victim = candidates[index].Unit;
            if (!victim.IsAlive)
            {
                continue;
            }

            var extraAttackFx = RecordAttackFxWithFeedback(attacker, victim, defender: null, attack);

            var evaded = false;
            foreach (var evasion in victim.Definition.Abilities.Evasions)
            {
                if (evasion.AppliesTo(victim.EffectiveTargetType) &&
                    AbilityRules.Evades(evasion.EvasionChance * 100.0, ref _rng))
                {
                    evaded = true;
                    break;
                }
            }

            if (evaded)
            {
                if (extraAttackFx is not null)
                {
                    extraAttackFx.Evaded = true;
                }

                RecordUnitHitFx(victim, 0.0, 0.0, attacker, new HitFeedbackContext(UnitHitCategory.Weapon)
                {
                    WasEvaded = true,
                    ImpactDelayTicks = extraAttackFx?.ImpactDelayTicks ?? 0,
                    AttackFxEventId = extraAttackFx?.EventId ?? 0,
                });
                RecordCombatPopup(victim.Owner, CombatPopupKind.Evade, victim.X, victim.Y, 0, extraAttackFx?.ImpactDelayTicks ?? 0);
                continue;
            }

            var rawDamage = RollOutgoingWeaponDamage(attacker, attack) * UnitWeaponDamageScale(attacker);
            var defenseFactor = AbilityRules.DefenseWeaponFactor(
                victim.Definition.Abilities.Defense,
                attack.Type);
            var multiplier = _data.GetDamageMultiplier(attack.Type, victim.Definition.ArmorType);
            DamageUnitWithFeedback(
                victim,
                ApplyWeaponFlatDamageRule(
                    victim,
                    rawDamage * defenseFactor * multiplier * ArmorFactorFor(victim)),
                attacker.Owner,
                attacker,
                new HitFeedbackContext(UnitHitCategory.Weapon)
                {
                    ImpactDelayTicks = extraAttackFx?.ImpactDelayTicks ?? 0,
                    AttackFxEventId = extraAttackFx?.EventId ?? 0,
                });
        }
    }

    /// <summary>
    /// mbounce (e002 throwing glaive): up to TargetCount total targets; each
    /// bounce jumps to the nearest eligible same-lane enemy within the
    /// weapon's FullDamageArea of the previous victim and loses DamageLoss
    /// of the previous hit's damage (0.3 -> 70%, 49%, 34.3%).
    /// </summary>
    private void ApplyBounceAttack(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage)
    {
        if (attack.WeaponKind != "mbounce" || attack.TargetCount <= 1)
        {
            return;
        }

        var radius = attack.FullDamageArea > 0 ? attack.FullDamageArea : attack.Range;
        var radiusSquared = radius * radius + 1e-9;
        var used = new HashSet<long> { primaryTarget.InstanceId };
        var previous = primaryTarget;
        var factor = 1.0;
        for (var bounce = 0; bounce < attack.TargetCount - 1; bounce++)
        {
            UnitState? next = null;
            var bestDistanceSquared = double.PositiveInfinity;
            foreach (var other in _units)
            {
                if (!other.IsAlive ||
                    other.Owner == attacker.Owner ||
                    other.Lane != primaryTarget.Lane ||
                    used.Contains(other.InstanceId) ||
                    !attack.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                var dx = other.X - previous.X;
                var dy = other.Y - previous.Y;
                var distanceSquared = dx * dx + dy * dy;
                if (distanceSquared > radiusSquared)
                {
                    continue;
                }

                if (distanceSquared < bestDistanceSquared ||
                    (distanceSquared == bestDistanceSquared &&
                     next is not null &&
                     other.InstanceId < next.InstanceId))
                {
                    next = other;
                    bestDistanceSquared = distanceSquared;
                }
            }

            if (next is null)
            {
                break;
            }

            used.Add(next.InstanceId);
            _nextAttackFxId++;
            var bounceProfile = AttackFxCatalog.ResolveForAttack(attacker.Definition, attack);
            var bounceDelay = bounceProfile.ImpactDelayTicks(double.Hypot(next.X - previous.X, next.Y - previous.Y));
            var bounceFxId = _nextAttackFxId;
            _attackFx.Add(new AttackFxEvent(
                EventId: bounceFxId,
                Tick: Tick,
                Owner: attacker.Owner,
                AttackerInstanceId: attacker.InstanceId,
                UnitId: attacker.Definition.Id,
                Profile: bounceProfile,
                TargetInstanceId: next.InstanceId,
                FromX: previous.X,
                FromY: previous.Y,
                ToX: next.X,
                ToY: next.Y,
                Weapon: attack,
                EffectiveCooldownSeconds: attack.CooldownSeconds,
                ImpactDelayTicks: bounceDelay));
            factor *= 1.0 - attack.DamageLoss;
            var scaled = rawDamage * factor *
                AbilityRules.DefenseWeaponFactor(next.Definition.Abilities.Defense, attack.Type) *
                _data.GetDamageMultiplier(attack.Type, next.Definition.ArmorType) *
                ArmorFactorFor(next);
            DamageUnitWithFeedback(next, ApplyWeaponFlatDamageRule(next, scaled), attacker.Owner, attacker, new HitFeedbackContext(UnitHitCategory.Weapon)
            {
                ImpactDelayTicks = bounceDelay,
                AttackFxEventId = bounceFxId,
            });
            previous = next;
        }
    }

    /// <summary>Aven poison: refreshes the 1-second damage pulse and the move/attack slow.</summary>
    private void ApplyPoisonOnHit(UnitState attacker, UnitState target)
    {
        if (attacker.Definition.Abilities.PoisonAttack is not { } rule || !target.IsAlive)
        {
            return;
        }

        if (!RuleTargetsType(rule.Targets, target.EffectiveTargetType) ||
            !OrganicAllowed(rule.Targets, target))
        {
            return;
        }

        var seconds = target.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        if (seconds <= 0)
        {
            return;
        }

        var baseTicks = ToTicks(seconds);
        var ticks = ScaleStatusDurationTicks(target, baseTicks);
        if (ticks <= 0)
        {
            return;
        }

        target.VenomTicksRemaining = Math.Max(target.VenomTicksRemaining, ticks);
        target.VenomMoveSpeedFactor = 1.0 - rule.MoveSpeedSlow;
        target.VenomAttackSpeedFactor = 1.0 - rule.AttackSpeedSlow;
        _statuses.ApplyBurn(
            target,
            attacker,
            "venom:" + rule.AbilityId,
            rule.AbilityId,
            rule.DamagePerSecond,
            baseTicks,
            SimConstants.TicksPerSecond);
    }

    /// <summary>AEer entangling roots: movement lock plus a 1-second spell damage pulse.</summary>
    private void ApplyEntanglingRoot(
        UnitState source,
        UnitState target,
        string abilityId,
        string? buffId,
        double damagePerSecond,
        double durationSeconds,
        double heroDurationSeconds)
    {
        if (!target.IsAlive)
        {
            return;
        }

        var seconds = target.Definition.IsHero ? heroDurationSeconds : durationSeconds;
        if (seconds <= 0)
        {
            return;
        }

        var baseTicks = ToTicks(seconds);
        var ticks = ScaleStatusDurationTicks(target, baseTicks);
        if (ticks <= 0)
        {
            return;
        }

        target.RootTicksRemaining = Math.Max(target.RootTicksRemaining, ticks);
        _statuses.ApplyBurn(
            target,
            source,
            "root:" + (buffId ?? abilityId),
            abilityId,
            damagePerSecond,
            baseTicks,
            SimConstants.TicksPerSecond);
    }

    private UnitState? FindScriptedCastTarget(UnitState caster, ScriptedCastRule rule)
    {
        UnitState? best = null;
        var bestDistanceSquared = double.PositiveInfinity;
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == caster.Owner ||
                other.Lane != caster.Lane ||
                IsHiddenFrom(caster, other) ||
                !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType) ||
                (rule.ExcludeHeroes && other.Definition.IsHero))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared > rangeSquared)
            {
                continue;
            }

            if (distanceSquared < bestDistanceSquared ||
                (distanceSquared == bestDistanceSquared &&
                 best is not null &&
                 other.InstanceId < best.InstanceId))
            {
                best = other;
                bestDistanceSquared = distanceSquared;
            }
        }

        return best;
    }

    private void TryScriptedCast(UnitState caster, ScriptedCastRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var primary = FindScriptedCastTarget(caster, rule);
        if (primary is null)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        if (rule.MaxTargets <= 1 || rule.Radius <= 0)
        {
            ApplyScriptedCastEffect(caster, primary, rule);
            return;
        }

        var radiusSquared = rule.Radius * rule.Radius + 1e-9;
        var victims = new List<(UnitState Unit, double DistanceSquared)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == caster.Owner ||
                other.Lane != caster.Lane ||
                IsHiddenFrom(caster, other) ||
                !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType) ||
                (rule.ExcludeHeroes && other.Definition.IsHero))
            {
                continue;
            }

            var dx = other.X - primary.X;
            var dy = other.Y - primary.Y;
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
        foreach (var (victim, _) in victims.Take(rule.MaxTargets))
        {
            ApplyScriptedCastEffect(caster, victim, rule);
        }
    }

    /// <summary>
    /// AEer entangling roots vs Aens ensnare (orc troll hunter A06I): the
    /// ensnare script roots the air target on the ground without damage.
    /// </summary>
    private void ApplyScriptedCastEffect(UnitState caster, UnitState target, ScriptedCastRule rule)
    {
        if (rule.TriggeredCode is "AUfn" or "ANht" or "AOws")
        {
            ApplyNorthScriptedCastEffect(caster, target, rule);
            return;
        }

        if (string.Equals(rule.TriggeredCode, "Aens", StringComparison.Ordinal))
        {
            ApplyGrounded(
                caster,
                target,
                rule.TriggeredAbilityId,
                rule.BuffId,
                rule.DurationSeconds,
                rule.HeroDurationSeconds);
            return;
        }

        ApplyEntanglingRoot(
            caster,
            target,
            rule.TriggeredAbilityId,
            rule.BuffId,
            rule.DamagePerSecond,
            rule.DurationSeconds,
            rule.HeroDurationSeconds);
    }

    private void TryWindWalk(UnitState unit, WindWalkRule rule)
    {
        if (unit.IsStealthed || unit.StunTicksRemaining > 0)
        {
            return;
        }

        if (unit.Mana + 1e-9 < WindWalkCastManaThreshold ||
            unit.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        unit.Mana = Math.Max(0.0, unit.Mana - rule.ManaCost);
        unit.IsStealthed = true;
        var seconds = unit.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        unit.StealthExpiresAtTick = Tick + ToTicks(seconds);
    }

    /// <summary>
    /// Adda death blast plus Asds self destruct. Adda keeps its
    /// single-radius behavior when DataC/DataD are blank; the mechanical
    /// rows add an outer ring (DataC radius, DataD damage). n01V carries both
    /// Asds and Adda, and both blasts stack on death as printed on the card.
    /// </summary>
    private void ApplyDeathAreaDamage(UnitState deadUnit)
    {
        var abilities = deadUnit.Definition.Abilities;
        if (abilities.DeathAreaDamage is { } rule)
        {
            ApplyDeathRing(deadUnit, rule.Radius, rule.Damage, rule.OuterRadius, rule.OuterDamage, rule.Targets);
        }

        if (abilities.SelfDestruct is { } selfDestruct)
        {
            ApplyDeathRing(
                deadUnit,
                selfDestruct.InnerRadius,
                selfDestruct.InnerDamage,
                selfDestruct.OuterRadius,
                selfDestruct.OuterDamage,
                selfDestruct.Targets);
        }
    }

    private void ApplyDeathRing(
        UnitState deadUnit,
        double innerRadius,
        double innerDamage,
        double outerRadius,
        double outerDamage,
        IReadOnlyList<string> targets)
    {
        var innerSquared = innerRadius * innerRadius + 1e-9;
        var outerSquared = outerRadius > innerRadius
            ? outerRadius * outerRadius + 1e-9
            : innerSquared;
        var victims = new List<(UnitState Unit, double Damage)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == deadUnit.Owner ||
                other.Lane != deadUnit.Lane ||
                !string.Equals(other.EffectiveTargetType, "ground", StringComparison.Ordinal) ||
                !RuleTargetsType(targets, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - deadUnit.X;
            var dy = other.Y - deadUnit.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= innerSquared)
            {
                if (innerDamage > 0)
                {
                    victims.Add((other, innerDamage));
                }
            }
            else if (outerRadius > innerRadius && distanceSquared <= outerSquared && outerDamage > 0)
            {
                victims.Add((other, outerDamage));
            }
        }

        if (victims.Count > 0 || innerDamage > 0)
        {
            RecordAbilityFx(
                AbilityFxKind.DeathExplosion,
                deadUnit,
                null,
                deadUnit.X,
                deadUnit.Y,
                deadUnit.X,
                deadUnit.Y,
                Math.Max(innerRadius, outerRadius));
        }

        foreach (var (victim, damage) in victims)
        {
            ApplySpellDamage(deadUnit, victim, damage);
        }
    }
}
