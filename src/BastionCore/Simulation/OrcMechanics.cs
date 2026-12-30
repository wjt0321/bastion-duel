using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Orc combat primitives: Absk berserk (kill-refreshed self buff), Aweb/Aens
/// grounding, Adts detection, Aoar self-heal, Ainf inner fire blessing,
/// AIsb/ANab voodoo hex and the A095 twin-ward cast (o00F hex ward + o00G
/// heal ward). Numbers come from canonical abilities.json or the explicit
/// orc_rules / scripted_casts entries in orc_production.json; adopted
/// interpretations are recorded in project documentation.
/// </summary>
public sealed partial class BattleSimulation
{
    private sealed class OrcWard
    {
        public required FactionId Owner { get; init; }
        public required UnitState Source { get; init; }
        public required BattleLane Lane { get; init; }
        public required double X { get; init; }
        public required double Y { get; init; }
        public required long ExpiresAtTick { get; init; }
        public long CreatedAtTick { get; init; }
        public required bool IsHex { get; init; }
        public double DamagePerSecond { get; init; }
        public double DamageRadius { get; init; }
        public double SlowRadius { get; init; }
        public double SlowFactor { get; init; } = 1.0;
        public double HealRadius { get; init; }
        public double HealPercentPerSecond { get; init; }
        public long NextDamageTick { get; set; }
    }

    private readonly List<OrcWard> _orcWards = new();

    /// <summary>Read-only snapshot of the A095 wards currently alive on the field.</summary>
    public IReadOnlyList<OrcWardSnapshot> ActiveOrcWards
    {
        get
        {
            if (_orcWards.Count == 0)
            {
                return Array.Empty<OrcWardSnapshot>();
            }

            var result = new OrcWardSnapshot[_orcWards.Count];
            for (var index = 0; index < _orcWards.Count; index++)
            {
                var ward = _orcWards[index];
                result[index] = new OrcWardSnapshot(
                    ward.Owner,
                    ward.Source.InstanceId,
                    ward.Lane,
                    ward.X,
                    ward.Y,
                    ward.IsHex,
                    ward.IsHex ? ward.DamageRadius : ward.HealRadius,
                    ward.IsHex ? ward.SlowRadius : ward.HealRadius,
                    ward.CreatedAtTick,
                    ward.ExpiresAtTick);
            }

            return result;
        }
    }

    private double BerserkHaste(UnitState unit) =>
        Tick < unit.BerserkExpiresAtTick && unit.Definition.Abilities.Berserk is { } berserk
            ? berserk.AttackSpeedBonus
            : 0.0;

    /// <summary>Absk: a kill by the berserker refreshes its timed self buff.</summary>
    private void OnUnitKilled(UnitState? killer, UnitState target)
    {
        if (killer is null || !killer.IsAlive || killer.Owner == target.Owner ||
            killer.Definition.Abilities.Berserk is not { } berserk)
        {
            return;
        }

        var seconds = killer.Definition.IsHero ? berserk.HeroDurationSeconds : berserk.DurationSeconds;
        if (seconds <= 0)
        {
            return;
        }

        killer.BerserkExpiresAtTick = Math.Max(
            killer.BerserkExpiresAtTick,
            Tick + ToTicks(seconds));
        RecordAbilityFx(
            AbilityFxKind.Berserk,
            killer,
            killer,
            killer.X,
            killer.Y,
            killer.X,
            killer.Y);
    }

    /// <summary>
    /// Adts detection: a living detector reveals stealthed enemies within its
    /// radius on the same lane. Without a detector in range the stealth holds.
    /// </summary>
    private bool IsHiddenFrom(UnitState viewer, UnitState candidate)
    {
        if (!candidate.IsStealthed)
        {
            return false;
        }

        if (viewer.Definition.Abilities.Detection is { } detection &&
            viewer.Lane == candidate.Lane)
        {
            var dx = candidate.X - viewer.X;
            var dy = candidate.Y - viewer.Y;
            if (dx * dx + dy * dy <= detection.Radius * detection.Radius + 1e-9)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Aweb/Aens grounding: the victim is rooted on the ground for the
    /// duration and reads as a ground unit so melee and ground-only attacks
    /// can reach it. Range is already validated by the caster.
    /// </summary>
    private void ApplyGrounded(
        UnitState source,
        UnitState target,
        string abilityId,
        string? buffId,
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
        target.GroundedTicksRemaining = Math.Max(target.GroundedTicksRemaining, ticks);
        RecordAbilityFx(
            AbilityFxKind.Grounding,
            source,
            target,
            source.X,
            source.Y,
            target.X,
            target.Y, drivesCastAnimation: true);
    }

    /// <summary>Aweb (A0F8) auto-cast: root the nearest airborne enemy in range.</summary>
    private void TryGroundingCast(UnitState caster, GroundingRule rule)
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
                !RuleTargetsType(rule.Targets, other.EffectiveTargetType))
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

        if (best is null)
        {
            return;
        }

        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        ApplyGrounded(
            caster,
            best,
            rule.AbilityId,
            null,
            rule.DurationSeconds,
            rule.HeroDurationSeconds);
    }

    /// <summary>
    /// Ainf inner fire autocast (orc o003 A02M): bless the lowest-health
    /// friendly unit in range that does not already carry the buff. The buff
    /// adds armor, HP regen and (when DataA is present) outgoing damage.
    /// </summary>
    private void TryInnerFireBlessing(UnitState caster, InnerFireRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        UnitState? best = null;
        var bestFraction = double.PositiveInfinity;
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                !RuleTargetsType(rule.Targets, ally.EffectiveTargetType) ||
                !OrganicAllowed(rule.Targets, ally))
            {
                continue;
            }

            if (_innerFireBuffs.TryGetValue(ally.InstanceId, out var current) &&
                Tick < current.ExpiresAtTick)
            {
                continue;
            }

            var dx = ally.X - caster.X;
            var dy = ally.Y - caster.Y;
            if (dx * dx + dy * dy > rangeSquared)
            {
                continue;
            }

            if (ally.HealthFraction < bestFraction - 1e-9 ||
                (Math.Abs(ally.HealthFraction - bestFraction) <= 1e-9 &&
                 best is not null &&
                 ally.InstanceId < best.InstanceId))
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
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        _innerFireBuffs[best.InstanceId] = new InnerFireState
        {
            ArmorBonus = rule.ArmorBonus,
            HpRegenPerSecond = rule.HpRegenPerSecond,
            BonusDamageFactor = rule.BonusDamageFactor,
            ExpiresAtTick = Tick + ToTicks(rule.DurationSeconds),
        };
        RecordAbilityFx(
            AbilityFxKind.InnerFire,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y, drivesCastAnimation: true);
    }

    /// <summary>
    /// A095 (script kh): on cast, place a heal ward (o00G) at radius 100 and a
    /// hex ward (o00F) at radius 200 around the caster at independent seeded
    /// random angles. A cast requires an enemy unit in range; mana and the
    /// shared ability cooldown are spent only when the cast happens.
    /// </summary>
    private void TryWardCast(UnitState caster, WardCastRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var rangeSquared = rule.Range * rule.Range + 1e-9;
        var hasTarget = false;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                IsHiddenFrom(caster, other))
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            if (dx * dx + dy * dy <= rangeSquared)
            {
                hasTarget = true;
                break;
            }
        }

        if (!hasTarget)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);

        var healAngle = _rng.NextInt(0, 3599) * (Math.PI / 1800.0);
        var hexAngle = _rng.NextInt(0, 3599) * (Math.PI / 1800.0);
        var healX = caster.X + 100.0 * Math.Cos(healAngle);
        var healY = caster.Y + 100.0 * Math.Sin(healAngle);
        var hexX = caster.X + 200.0 * Math.Cos(hexAngle);
        var hexY = caster.Y + 200.0 * Math.Sin(hexAngle);
        _orcWards.Add(new OrcWard
        {
            Owner = caster.Owner,
            Source = caster,
            Lane = caster.Lane,
            X = healX,
            Y = healY,
            ExpiresAtTick = Tick + ToTicks(rule.HealWardDurationSeconds),
            CreatedAtTick = Tick,
            IsHex = false,
            HealRadius = rule.HealWardRadius,
            HealPercentPerSecond = rule.HealWardPercentPerSecond,
        });
        _orcWards.Add(new OrcWard
        {
            Owner = caster.Owner,
            Source = caster,
            Lane = caster.Lane,
            X = hexX,
            Y = hexY,
            ExpiresAtTick = Tick + ToTicks(rule.HexWardDurationSeconds),
            CreatedAtTick = Tick,
            IsHex = true,
            DamagePerSecond = rule.HexWardDamagePerSecond,
            DamageRadius = rule.HexWardDamageRadius,
            SlowRadius = rule.HexWardSlowRadius,
            SlowFactor = 1.0 - rule.HexWardSlowFactor,
            NextDamageTick = Tick + SimConstants.TicksPerSecond,
        });
        RecordAbilityFx(
            AbilityFxKind.HealWard,
            caster,
            null,
            caster.X,
            caster.Y,
            healX,
            healY,
            rule.HealWardRadius, drivesCastAnimation: true);
        RecordAbilityFx(
            AbilityFxKind.HexWard,
            caster,
            null,
            caster.X,
            caster.Y,
            hexX,
            hexY,
            rule.HexWardSlowRadius, drivesCastAnimation: true);
    }

    /// <summary>
    /// Advances the temporary A095 wards: the hex ward pulses 25 spell damage
    /// per second inside 650 (S00A's 700 slow aura is evaluated continuously
    /// by OrcWardSlowFactors), and the heal ward restores 2% max HP per second
    /// to non-mechanical allies inside 700.
    /// </summary>
    private void UpdateOrcWards()
    {
        if (_orcWards.Count == 0)
        {
            return;
        }

        _orcWards.RemoveAll(ward => Tick > ward.ExpiresAtTick);
        foreach (var ward in _orcWards)
        {
            if (ward.IsHex)
            {
                if (Tick < ward.NextDamageTick || Tick > ward.ExpiresAtTick)
                {
                    continue;
                }

                ward.NextDamageTick += SimConstants.TicksPerSecond;
                var damageSquared = ward.DamageRadius * ward.DamageRadius + 1e-9;
                var victims = new List<UnitState>();
                foreach (var other in _units)
                {
                    if (!other.IsAlive || other.Owner == ward.Owner || other.Lane != ward.Lane)
                    {
                        continue;
                    }

                    if (!RuleTargetsType(WardTargetTypes, other.EffectiveTargetType))
                    {
                        continue;
                    }

                    var dx = other.X - ward.X;
                    var dy = other.Y - ward.Y;
                    if (dx * dx + dy * dy <= damageSquared)
                    {
                        victims.Add(other);
                    }
                }

                foreach (var victim in victims)
                {
                    ApplySpellDamageWithFeedback(ward.Source, victim, ward.DamagePerSecond, new HitFeedbackContext(UnitHitCategory.Dot)
                    {
                        Element = HitElementKind.Poison,
                    });
                }
            }
            else
            {
                var healSquared = ward.HealRadius * ward.HealRadius + 1e-9;
                var healFraction = ward.HealPercentPerSecond / 100.0 * SimConstants.SecondsPerTick;
                foreach (var ally in _units)
                {
                    if (!ally.IsAlive || ally.Owner != ward.Owner || ally.Lane != ward.Lane ||
                        ally.Definition.IsMechanical ||
                        !RuleTargetsType(WardTargetTypes, ally.EffectiveTargetType))
                    {
                        continue;
                    }

                    var dx = ally.X - ward.X;
                    var dy = ally.Y - ward.Y;
                    if (dx * dx + dy * dy > healSquared || ally.Hp >= ally.MaxHp)
                    {
                        continue;
                    }

                    ally.Hp = Math.Min(ally.MaxHp, ally.Hp + ally.MaxHp * healFraction);
                }
            }
        }
    }

    private static readonly IReadOnlyList<string> WardTargetTypes = new[] { "ground", "air" };

    /// <summary>S00A hex ward aura: enemy move and attack slow inside 700.</summary>
    private (double Move, double Attack) OrcWardSlowFactors(UnitState target)
    {
        if (_orcWards.Count == 0)
        {
            return (1.0, 1.0);
        }

        var factor = 1.0;
        foreach (var ward in _orcWards)
        {
            if (!ward.IsHex || ward.Owner == target.Owner || ward.Lane != target.Lane)
            {
                continue;
            }

            var dx = target.X - ward.X;
            var dy = target.Y - ward.Y;
            if (dx * dx + dy * dy <= ward.SlowRadius * ward.SlowRadius + 1e-9)
            {
                factor = Math.Min(factor, ward.SlowFactor);
            }
        }

        return (factor, factor);
    }

    /// <summary>
    /// A0EV/A0EX voodoo hex: on a landed attack, enemies (organic only)
    /// within 400 of the primary target are slowed (−15% move/attack), lose
    /// 2 armor and burn for 40 spell damage per second. Hero duration 2s,
    /// normal 5s; fully independent from A095's own cooldown.
    /// </summary>
    private void ApplyVoodooHex(UnitState attacker, UnitState primaryTarget, OnAttackSpellRule spell)
    {
        var radius = spell.Area ?? 0.0;
        var radiusSquared = radius * radius + 1e-9;
        var victims = new List<(UnitState Unit, double DistanceSquared)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == attacker.Owner || other.Lane != primaryTarget.Lane)
            {
                continue;
            }

            if (!RuleTargetsType(spell.Targets, other.EffectiveTargetType) ||
                !OrganicAllowed(spell.Targets, other))
            {
                continue;
            }

            var dx = other.X - primaryTarget.X;
            var dy = other.Y - primaryTarget.Y;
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

        var affected = false;
        foreach (var (victim, _) in victims)
        {
            var seconds = victim.Definition.IsHero
                ? spell.HeroDurationSeconds
                : spell.DurationSeconds ?? 0.0;
            if (seconds <= 0)
            {
                continue;
            }

            var baseTicks = ToTicks(seconds);
            var ticks = ScaleStatusDurationTicks(victim, baseTicks);
            if (ticks <= 0)
            {
                continue;
            }

            affected = true;
            var moveFactor = 1.0 - spell.MoveSpeedSlow;
            var attackFactor = 1.0 - spell.AttackSpeedSlow;
            if (moveFactor < 1.0 || attackFactor < 1.0)
            {
                ApplyMechanicalSlow(victim, moveFactor, attackFactor, ticks);
            }

            if (spell.ArmorReduction > 0)
            {
                var current = victim.VoodooArmorShredTicksRemaining > 0
                    ? victim.VoodooArmorShredAmount
                    : 0.0;
                victim.VoodooArmorShredAmount = Math.Max(current, spell.ArmorReduction);
                victim.VoodooArmorShredTicksRemaining = Math.Max(
                    victim.VoodooArmorShredTicksRemaining,
                    ticks);
            }

            if (spell.DamagePerSecond > 0)
            {
                _statuses.ApplyBurn(
                    victim,
                    attacker,
                    "voodoo:" + spell.TriggeredAbilityId,
                    spell.TriggeredAbilityId,
                    spell.DamagePerSecond,
                    baseTicks,
                    SimConstants.TicksPerSecond);
            }
        }

        if (affected)
        {
            RecordAbilityFx(
                AbilityFxKind.VoodooHex,
                attacker,
                primaryTarget,
                attacker.X,
                attacker.Y,
                primaryTarget.X,
                primaryTarget.Y,
                radius);
        }
    }
}
