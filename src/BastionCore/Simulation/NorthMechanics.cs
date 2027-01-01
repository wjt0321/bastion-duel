using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Northern race mechanics: frost armor (AUfu auto-cast and melee retaliation),
/// frost breath freeze (Afrz), command aura damage reduction (AOac), pulverize
/// structure damage (ANde), howl weaken (ANht), frost nova (AUfn) and stomp
/// (AOws) scripted casts. Numbers come from canonical abilities.json or the
/// preset scripted_casts; adopted interpretations live in project documentation.
/// </summary>
public sealed partial class BattleSimulation
{
    private sealed class FrostArmorState
    {
        public double ArmorBonus { get; init; }
        public double FreezeDurationSeconds { get; init; }
        public double FreezeHeroDurationSeconds { get; init; }
        public long ExpiresAtTick { get; init; }
    }

    private readonly Dictionary<long, FrostArmorState> _frostArmorBuffs = new();

    private double NorthFrostArmorArmorBonus(UnitState target) =>
        _frostArmorBuffs.TryGetValue(target.InstanceId, out var buff) && Tick < buff.ExpiresAtTick
            ? buff.ArmorBonus
            : 0.0;

    private void PruneFrostArmorBuffs()
    {
        if (_frostArmorBuffs.Count == 0)
        {
            return;
        }

        foreach (var key in _frostArmorBuffs
                     .Where(pair => Tick >= pair.Value.ExpiresAtTick ||
                                    !_units.Any(unit => unit.InstanceId == pair.Key && unit.IsAlive))
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            _frostArmorBuffs.Remove(key);
        }
    }

    /// <summary>
    /// AUfu auto-cast: pick the lowest-health friendly unit in range that does
    /// not already carry the buff (ties by InstanceId, self included), spend
    /// mana, arm the caster's shared ability cooldown and record the buff.
    /// </summary>
    private void TryFrostArmorCast(UnitState caster, FrostArmorRule rule)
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
                !RuleTargetsType(rule.Targets, ally.EffectiveTargetType))
            {
                continue;
            }

            if (_frostArmorBuffs.TryGetValue(ally.InstanceId, out var active) && Tick < active.ExpiresAtTick)
            {
                continue;
            }

            var dx = ally.X - caster.X;
            var dy = ally.Y - caster.Y;
            if (dx * dx + dy * dy > rangeSquared)
            {
                continue;
            }

            var fraction = ally.HealthFraction;
            if (fraction < bestFraction - 1e-9 ||
                (Math.Abs(fraction - bestFraction) <= 1e-9 && best is not null &&
                 ally.InstanceId < best.InstanceId))
            {
                best = ally;
                bestFraction = fraction;
            }
        }

        if (best is null)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        _frostArmorBuffs[best.InstanceId] = new FrostArmorState
        {
            ArmorBonus = rule.ArmorBonus,
            FreezeDurationSeconds = rule.FreezeDurationSeconds,
            FreezeHeroDurationSeconds = rule.FreezeHeroDurationSeconds,
            ExpiresAtTick = Tick + ToTicks(rule.ArmorDurationSeconds),
        };
        RecordAbilityFx(
            AbilityFxKind.FrostArmor,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y,
            rule.Range, drivesCastAnimation: true);
    }

    /// <summary>
    /// Post-thaw frost-immunity grace window (seconds) so overlapping North
    /// frost armor / frost breath triggers cannot chain-root a unit forever.
    /// </summary>
    public const double NorthRootImmunitySeconds = 2.0;

    private void ApplyNorthRoot(UnitState victim, double seconds)
    {
        if (!victim.IsAlive || seconds <= 0)
        {
            return;
        }

        // Anti-permafrost: while already rooted by North or inside the short
        // post-thaw frost immunity window, ignore overlapping re-applications.
        if (Tick < victim.NorthRootImmuneUntilTick)
        {
            return;
        }

        var ticks = ScaleStatusDurationTicks(victim, ToTicks(seconds));
        if (ticks <= 0)
        {
            return;
        }

        victim.RootTicksRemaining = Math.Max(victim.RootTicksRemaining, ticks);
        victim.NorthRootImmuneUntilTick = Tick + ticks + ToTicks(NorthRootImmunitySeconds);
    }

    /// <summary>
    /// North on-hit riders resolved after the weapon hit and before AIsb:
    /// frost armor retaliation (melee attackers are rooted) and Afrz frost
    /// breath (primary target plus enemies within Radius of it are rooted).
    /// </summary>
    private void ApplyNorthOnHit(UnitState attacker, UnitState target, AttackProfile attack)
    {
        if (!_slice.IsProduction)
        {
            return;
        }

        if (target.IsAlive &&
            attack.WeaponKind == "normal" &&
            attacker.IsAlive &&
            attacker.Owner != target.Owner &&
            attacker.Lane == target.Lane &&
            _frostArmorBuffs.TryGetValue(target.InstanceId, out var armor) &&
            Tick < armor.ExpiresAtTick)
        {
            var seconds = attacker.Definition.IsHero ? armor.FreezeHeroDurationSeconds : armor.FreezeDurationSeconds;
            ApplyNorthRoot(attacker, seconds);
            RecordAbilityFx(
                AbilityFxKind.FrostFreeze,
                target,
                attacker,
                target.X,
                target.Y,
                attacker.X,
                attacker.Y);
        }

        if (attacker.Definition.ProductionAbilities.FreezeAttack is not { } freeze ||
            Tick < attacker.FreezeAttackReadyAtTick ||
            target.Owner == attacker.Owner ||
            attacker.Lane != target.Lane)
        {
            return;
        }

        var centerX = target.X;
        var centerY = target.Y;
        var radiusSquared = freeze.Radius * freeze.Radius + 1e-9;
        var victims = new List<UnitState>();
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == attacker.Owner || other.Lane != attacker.Lane ||
                !RuleTargetsType(freeze.Targets, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - centerX;
            var dy = other.Y - centerY;
            if (dx * dx + dy * dy <= radiusSquared)
            {
                victims.Add(other);
            }
        }

        if (victims.Count == 0)
        {
            return;
        }

        attacker.FreezeAttackReadyAtTick = Tick + ToTicks(freeze.CooldownSeconds);
        foreach (var victim in victims.OrderBy(unit => unit.InstanceId))
        {
            var seconds = victim.Definition.IsHero ? freeze.HeroDurationSeconds : freeze.DurationSeconds;
            ApplyNorthRoot(victim, seconds);
        }

        RecordAbilityFx(
            AbilityFxKind.FrostFreeze,
            attacker,
            null,
            attacker.X,
            attacker.Y,
            centerX,
            centerY,
            freeze.Radius);
    }

    /// <summary>
    /// AOac command aura (enemies inside Radius deal reduced damage) combined
    /// with the ANht howl weaken debuff. Multiple aura sources take the minimum
    /// factor (non-stacking, same as the enemy slow aura).
    /// </summary>
    internal double NorthOutgoingDamageFactor(UnitState attacker)
    {
        if (!_slice.IsProduction)
        {
            return 1.0;
        }

        var factor = attacker.NorthWeakenTicksRemaining > 0 ? attacker.NorthWeakenDamageFactor : 1.0;
        var auraFactor = 1.0;
        foreach (var source in _units)
        {
            if (!source.IsAlive || source.Owner == attacker.Owner || source.Lane != attacker.Lane)
            {
                continue;
            }

            if (source.Definition.Abilities.EnemyDamageAura is not { } aura ||
                !RuleTargetsType(aura.Targets, attacker.EffectiveTargetType))
            {
                continue;
            }

            var dx = attacker.X - source.X;
            var dy = attacker.Y - source.Y;
            if (dx * dx + dy * dy > aura.Radius * aura.Radius + 1e-9)
            {
                continue;
            }

            auraFactor = Math.Min(auraFactor, aura.DamageFactor);
        }

        return factor * auraFactor;
    }

    private static double NorthStructureDamageFactor(UnitState attacker) =>
        attacker.Definition.Abilities.StructureDamage?.StructureFactor ?? 1.0;

    private static void ApplyNorthArmorShred(UnitState target, double amount, int ticks)
    {
        if (amount <= 0 || ticks <= 0)
        {
            return;
        }

        target.VoodooArmorShredAmount = target.VoodooArmorShredTicksRemaining > 0
            ? Math.Max(target.VoodooArmorShredAmount, amount)
            : amount;
        target.VoodooArmorShredTicksRemaining = Math.Max(target.VoodooArmorShredTicksRemaining, ticks);
    }

    private static void ApplyNorthWeaken(UnitState target, double reductionFactor, int ticks)
    {
        if (reductionFactor <= 0 || ticks <= 0)
        {
            return;
        }

        var factor = Math.Clamp(1.0 - reductionFactor, 0.05, 1.0);
        target.NorthWeakenDamageFactor = target.NorthWeakenTicksRemaining > 0
            ? Math.Min(target.NorthWeakenDamageFactor, factor)
            : factor;
        target.NorthWeakenTicksRemaining = Math.Max(target.NorthWeakenTicksRemaining, ticks);
    }

    /// <summary>
    /// Hidden triggered casts adopted for the North roster:
    /// AUfn frost nova (area spell damage around the primary target),
    /// ANht howl (armor shred and damage reduction around the caster),
    /// AOws stomp (instant damage plus stun on ground enemies around the caster).
    /// </summary>
    private void ApplyNorthScriptedCastEffect(UnitState caster, UnitState primary, ScriptedCastRule rule)
    {
        if (rule.TriggeredCode == "AUfn")
        {
            if (rule.InstantDamage <= 0 || rule.Radius <= 0)
            {
                return;
            }

            var centerX = primary.X;
            var centerY = primary.Y;
            var radiusSquared = rule.Radius * rule.Radius + 1e-9;
            var victims = new List<(UnitState Unit, double DistanceSquared)>();
            foreach (var other in _units)
            {
                if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                    IsHiddenFrom(caster, other) ||
                    !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType) ||
                    (rule.ExcludeHeroes && other.Definition.IsHero))
                {
                    continue;
                }

                var dx = other.X - centerX;
                var dy = other.Y - centerY;
                var distanceSquared = dx * dx + dy * dy;
                if (distanceSquared <= radiusSquared)
                {
                    victims.Add((other, distanceSquared));
                }
            }

            foreach (var (victim, _) in victims
                         .OrderBy(item => item.DistanceSquared)
                         .ThenBy(item => item.Unit.InstanceId))
            {
                ApplySpellDamage(caster, victim, rule.InstantDamage);
            }

            RecordAbilityFx(
                AbilityFxKind.FrostNova,
                caster,
                primary,
                caster.X,
                caster.Y,
                centerX,
                centerY,
                rule.Radius, drivesCastAnimation: true);
            return;
        }

        if (rule.TriggeredCode == "ANht")
        {
            var centerX = caster.X;
            var centerY = caster.Y;
            var radiusSquared = rule.Radius * rule.Radius + 1e-9;
            foreach (var other in _units.OrderBy(unit => unit.InstanceId).ToList())
            {
                if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                    IsHiddenFrom(caster, other) ||
                    !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType) ||
                    (rule.ExcludeHeroes && other.Definition.IsHero))
                {
                    continue;
                }

                var dx = other.X - centerX;
                var dy = other.Y - centerY;
                if (dx * dx + dy * dy > radiusSquared)
                {
                    continue;
                }

                var seconds = other.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
                var ticks = ScaleStatusDurationTicks(other, ToTicks(seconds));
                ApplyNorthArmorShred(other, rule.ArmorReduction, ticks);
                ApplyNorthWeaken(other, rule.DamageReductionFactor, ticks);
            }

            RecordAbilityFx(
                AbilityFxKind.Howl,
                caster,
                null,
                caster.X,
                caster.Y,
                caster.X,
                caster.Y,
                rule.Radius, drivesCastAnimation: true);
            return;
        }

        if (rule.TriggeredCode == "AOws")
        {
            var centerX = caster.X;
            var centerY = caster.Y;
            var radiusSquared = rule.Radius * rule.Radius + 1e-9;
            foreach (var other in _units.OrderBy(unit => unit.InstanceId).ToList())
            {
                if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane ||
                    IsHiddenFrom(caster, other) ||
                    !string.Equals(other.EffectiveTargetType, "ground", StringComparison.Ordinal) ||
                    !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType) ||
                    (rule.ExcludeHeroes && other.Definition.IsHero))
                {
                    continue;
                }

                var dx = other.X - centerX;
                var dy = other.Y - centerY;
                if (dx * dx + dy * dy > radiusSquared)
                {
                    continue;
                }

                if (rule.InstantDamage > 0)
                {
                    ApplySpellDamage(caster, other, rule.InstantDamage);
                }

                if (!other.IsAlive)
                {
                    continue;
                }

                var seconds = other.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
                if (seconds > 0)
                {
                    _statuses.ApplyStun(other, "north-stomp", rule.TriggeredAbilityId, ToTicks(seconds));
                }
            }

            RecordAbilityFx(
                AbilityFxKind.Stomp,
                caster,
                null,
                caster.X,
                caster.Y,
                caster.X,
                caster.Y,
                rule.Radius, drivesCastAnimation: true);
        }
    }

    // ------------------------------------------------------------------
    // Functional buildings: h047 cold mushroom, h048/h03L frost launchers,
    // h03O absolute zero launcher (frost orbs). The ANpa rows point at the
    // dummy unit nfbr, so every number is stored in north_rules by the
    // hand-written preset; adopted interpretations live in project documentation.
    // ------------------------------------------------------------------

    private sealed class NorthFrostOrbState
    {
        public FactionId Owner { get; init; }
        public BuildingState? SourceBuilding { get; init; }
        public NorthWinterOrbRule Rule { get; init; } = null!;
        public double X { get; set; }
        public double Y { get; set; }
        public double VelocityX { get; init; }
        public double VelocityY { get; set; }
        public int DamageCooldownTicksRemaining { get; set; }
        public int PulseCooldownTicksRemaining { get; set; }
    }

    private readonly List<NorthFrostOrbState> _northFrostOrbs = new();

    /// <summary>Read-only snapshot of live h03O frost orbs for tests and callers.</summary>
    public IReadOnlyList<NorthFrostOrbSnapshot> NorthFrostOrbs =>
        _northFrostOrbs
            .Select(orb => new NorthFrostOrbSnapshot(orb.Owner, orb.X, orb.Y))
            .ToArray();

    private NorthRules? NorthRulesOf(FactionId owner) =>
        SliceOf(owner).ProductionRules?.NorthRules;

    private void ApplyNorthBuildingSpellDamage(FactionId owner, UnitState target, double rawDamage, BuildingState? sourceBuilding = null)
    {
        if (!target.IsAlive || rawDamage <= 0)
        {
            return;
        }

        var hpBefore = target.Hp;
        DamageUnit(target, ResolveSpellDamage(target, rawDamage), owner);
        RecordFunctionalDamage(sourceBuilding, hpBefore, target);
    }

    private void ApplyNorthBuildingFreeze(BuildingState target, double seconds)
    {
        var ticks = ToTicks(seconds);
        if (ticks > 0)
        {
            target.NorthFrozenTicksRemaining = Math.Max(target.NorthFrozenTicksRemaining, ticks);
            target.NorthFrozenAppliedAtTick = Tick;
        }
    }

    private void ApplyNorthEntangle(
        UnitState victim,
        FactionId owner,
        double damagePerSecond,
        double durationSeconds,
        double heroDurationSeconds)
    {
        if (!victim.IsAlive)
        {
            return;
        }

        var seconds = victim.Definition.IsHero ? heroDurationSeconds : durationSeconds;
        var ticks = ScaleStatusDurationTicks(victim, ToTicks(seconds));
        if (ticks <= 0 || Tick < victim.NorthRootImmuneUntilTick)
        {
            return;
        }

        victim.RootTicksRemaining = Math.Max(victim.RootTicksRemaining, ticks);
        victim.NorthRootImmuneUntilTick = Tick + ticks + ToTicks(NorthRootImmunitySeconds);
        if (damagePerSecond <= 0)
        {
            return;
        }

        if (victim.NorthEntangleTicksRemaining <= 0)
        {
            victim.NorthEntangleNextTickInTicks = SimConstants.TicksPerSecond;
            victim.NorthEntangleDamagePerSecond = damagePerSecond;
        }
        else
        {
            victim.NorthEntangleDamagePerSecond = Math.Max(victim.NorthEntangleDamagePerSecond, damagePerSecond);
        }

        victim.NorthEntangleTicksRemaining = Math.Max(victim.NorthEntangleTicksRemaining, ticks);
        victim.NorthEntangleOwner = owner;
    }

    /// <summary>
    /// Runs the per-tick routine of the four North functional buildings.
    /// Returns false when the building is not one of them so the caller can
    /// fall through to the human structure branches.
    /// </summary>
    private bool UpdateNorthFunctionalBuilding(BuildingState building)
    {
        var rules = NorthRulesOf(building.Owner);
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.FrozenMushroom.BuildingId, StringComparison.Ordinal))
        {
            UpdateNorthFrozenMushroom(building, rules.FrozenMushroom);
            return true;
        }

        if (string.Equals(id, rules.FrostLauncher.BuildingId, StringComparison.Ordinal))
        {
            UpdateNorthFrostArrow(building, rules.FrostLauncher);
            return true;
        }

        if (string.Equals(id, rules.GreaterFrostLauncher.BuildingId, StringComparison.Ordinal))
        {
            UpdateNorthFrostArrow(building, rules.GreaterFrostLauncher);
            return true;
        }

        if (string.Equals(id, rules.WinterOrb.BuildingId, StringComparison.Ordinal))
        {
            UpdateNorthWinterOrb(building, rules.WinterOrb);
            return true;
        }

        return false;
    }

    /// <summary>
    /// h047 cold mushroom (A06P): every cooldown, freeze one random enemy air
    /// unit anywhere on the field for 5 s (heroes 2.5 s) and deal 300 damage.
    /// Stays ready while no air enemy exists, matching the automatic cast trigger.
    /// </summary>
    private void UpdateNorthFrozenMushroom(BuildingState building, NorthFrozenMushroomRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var candidates = new List<UnitState>();
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.Owner != building.Owner && unit.Definition.IsFlying &&
                string.Equals(unit.EffectiveTargetType, "air", StringComparison.Ordinal))
            {
                candidates.Add(unit);
            }
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var target = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordFactionAbilityFx(AbilityFxKind.NorthMushroomZap, building.Owner, building.CenterX, building.CenterY, target.X, target.Y, 60.0);
        ApplyNorthBuildingSpellDamage(building.Owner, target, rule.Damage, building);
        if (!target.IsAlive)
        {
            return;
        }

        var seconds = target.Definition.IsHero ? rule.HeroStunSeconds : rule.StunSeconds;
        // ApplyStun already scales by the target's negative-status resistance;
        // pre-scaling here halved the stun twice on A07B targets.
        _statuses.ApplyStun(target, "north-frozen-mushroom", rule.AbilityId, ToTicks(seconds));
    }

    /// <summary>
    /// h048 (A04J) / h03L (A04L): every cooldown, fire a frost arrow at a
    /// random completed enemy building. The target is frozen and takes chaos
    /// damage. h03L also splashes over SplashRadius: every other enemy
    /// building in range is frozen and damaged, every enemy unit in range
    /// takes SplashDamage, and ground units are rooted (frozen) for the
    /// splash duration (heroes shorter).
    /// </summary>
    private void UpdateNorthFrostArrow(BuildingState building, NorthFrostArrowRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var enemyOwner = OpponentOf(building.Owner);
        var enemy = GetFaction(enemyOwner);
        var buildings = new List<BuildingState>();
        foreach (var slot in enemy.Slots)
        {
            if (slot is not null && !slot.IsDestroyed && !slot.IsUnderConstruction)
            {
                buildings.Add(slot);
            }
        }

        if (buildings.Count == 0)
        {
            return;
        }

        var target = buildings[_rng.NextInt(0, buildings.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);

        var centerX = target.CenterX;
        var centerY = target.CenterY;
        var radiusSquared = rule.SplashRadius * rule.SplashRadius + 1e-9;
        var splashUnits = new List<UnitState>();
        if (rule.SplashRadius > 0)
        {
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || unit.Owner != enemyOwner)
                {
                    continue;
                }

                var dx = unit.X - centerX;
                var dy = unit.Y - centerY;
                if (dx * dx + dy * dy <= radiusSquared)
                {
                    splashUnits.Add(unit);
                }
            }
        }

        var splashBuildings = new List<BuildingState>();
        if (rule.SplashRadius > 0)
        {
            foreach (var other in buildings)
            {
                if (ReferenceEquals(other, target))
                {
                    continue;
                }

                var dx = other.CenterX - centerX;
                var dy = other.CenterY - centerY;
                if (dx * dx + dy * dy <= radiusSquared)
                {
                    splashBuildings.Add(other);
                }
            }
        }

        ApplyNorthBuildingFreeze(target, rule.FreezeSeconds);
        RecordFactionAbilityFx(
            AbilityFxKind.NorthFrostArrow,
            building.Owner,
            building.CenterX,
            building.CenterY,
            target.CenterX,
            target.CenterY,
            rule.SplashRadius > 0 ? rule.SplashRadius : 90.0);
        var targetBuildingHpBefore = target.Hp;
        DamageProductionBuilding(target, rule.Damage, building.Owner);
        RecordFunctionalBuildingDamage(building, targetBuildingHpBefore, target);

        if (rule.SplashRadius <= 0)
        {
            return;
        }

        foreach (var other in splashBuildings)
        {
            ApplyNorthBuildingFreeze(other, rule.SplashFreezeSeconds);
            var otherBuildingHpBefore = other.Hp;
            DamageProductionBuilding(other, rule.SplashDamage, building.Owner);
            RecordFunctionalBuildingDamage(building, otherBuildingHpBefore, other);
        }

        foreach (var unit in splashUnits.OrderBy(candidate => candidate.InstanceId))
        {
            ApplyNorthBuildingSpellDamage(building.Owner, unit, rule.SplashDamage, building);
            if (!unit.IsAlive)
            {
                continue;
            }

            if (string.Equals(unit.EffectiveTargetType, "ground", StringComparison.Ordinal))
            {
                var seconds = unit.Definition.IsHero
                    ? rule.SplashFreezeHeroSeconds
                    : rule.SplashFreezeSeconds;
                ApplyNorthRoot(unit, seconds);
            }
        }
    }

    /// <summary>
    /// h03O absolute zero launcher (A04I): launches three frost orbs toward
    /// the enemy side, each with its own random spread angle.
    /// </summary>
    private void UpdateNorthWinterOrb(BuildingState building, NorthWinterOrbRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        var baseAngle = building.Owner == FactionId.Player ? 0.0 : Math.PI;
        for (var index = 0; index < rule.OrbCount; index++)
        {
            var spreadDegrees = rule.OrbSpreadDegrees <= 0
                ? 0.0
                : _rng.NextInt(-1000, 1000) / 1000.0 * rule.OrbSpreadDegrees;
            var angle = baseAngle + spreadDegrees * Math.PI / 180.0;
            _northFrostOrbs.Add(new NorthFrostOrbState
            {
                Owner = building.Owner,
                SourceBuilding = building,
                Rule = rule,
                X = building.CenterX,
                Y = building.CenterY,
                VelocityX = Math.Cos(angle) * rule.OrbSpeed,
                VelocityY = Math.Sin(angle) * rule.OrbSpeed,
                DamageCooldownTicksRemaining = ToTicks(rule.OrbDamageIntervalSeconds),
                PulseCooldownTicksRemaining = ToTicks(rule.OrbPulseIntervalSeconds),
            });
        }
    }

    private void UpdateNorthFieldEffects()
    {
        UpdateNorthFrostOrbs();
        UpdateNorthEntangleBurns();
    }

    private void UpdateNorthFrostOrbs()
    {
        if (_northFrostOrbs.Count == 0)
        {
            return;
        }

        var dt = SimConstants.SecondsPerTick;
        const double top = BattleGeometry.ArenaPlayfieldTop;
        const double bottom = BattleGeometry.ArenaPlayfieldBottom;
        for (var index = _northFrostOrbs.Count - 1; index >= 0; index--)
        {
            var orb = _northFrostOrbs[index];
            var nextX = orb.X + orb.VelocityX * dt;
            var nextY = orb.Y + orb.VelocityY * dt;
            if (nextX < 0 || nextX > BattleGeometry.ArenaWidth)
            {
                _northFrostOrbs.RemoveAt(index);
                continue;
            }

            if (nextY < top)
            {
                nextY = Math.Min(bottom, top + (top - nextY));
                orb.VelocityY = Math.Abs(orb.VelocityY);
            }
            else if (nextY > bottom)
            {
                nextY = Math.Max(top, bottom - (nextY - bottom));
                orb.VelocityY = -Math.Abs(orb.VelocityY);
            }

            orb.X = nextX;
            orb.Y = nextY;
            var rule = orb.Rule;
            var damageRadiusSquared = rule.OrbDamageRadius * rule.OrbDamageRadius + 1e-9;

            orb.DamageCooldownTicksRemaining--;
            if (orb.DamageCooldownTicksRemaining <= 0)
            {
                orb.DamageCooldownTicksRemaining = ToTicks(rule.OrbDamageIntervalSeconds);
                foreach (var unit in _units.OrderBy(candidate => candidate.InstanceId).ToArray())
                {
                    if (!unit.IsAlive || unit.Owner == orb.Owner)
                    {
                        continue;
                    }

                    var dx = unit.X - orb.X;
                    var dy = unit.Y - orb.Y;
                    if (dx * dx + dy * dy <= damageRadiusSquared)
                    {
                        ApplyNorthBuildingSpellDamage(orb.Owner, unit, rule.OrbDamagePerPulse, orb.SourceBuilding);
                    }
                }
            }

            orb.PulseCooldownTicksRemaining--;
            if (orb.PulseCooldownTicksRemaining <= 0)
            {
                orb.PulseCooldownTicksRemaining = ToTicks(rule.OrbPulseIntervalSeconds);
                var candidates = new List<UnitState>();
                foreach (var unit in _units)
                {
                    if (!unit.IsAlive || unit.Owner == orb.Owner)
                    {
                        continue;
                    }

                    var dx = unit.X - orb.X;
                    var dy = unit.Y - orb.Y;
                    if (dx * dx + dy * dy <= damageRadiusSquared)
                    {
                        candidates.Add(unit);
                    }
                }

                if (candidates.Count > 0)
                {
                    var victim = candidates[_rng.NextInt(0, candidates.Count - 1)];
                    if (string.Equals(victim.EffectiveTargetType, "air", StringComparison.Ordinal))
                    {
                        ApplyNorthBuildingSpellDamage(orb.Owner, victim, rule.OrbAirDamage, orb.SourceBuilding);
                        if (victim.IsAlive)
                        {
                            var seconds = victim.Definition.IsHero
                                ? rule.OrbAirHeroStunSeconds
                                : rule.OrbAirStunSeconds;
                            // ApplyStun scales once by negative-status resistance.
                            _statuses.ApplyStun(victim, "north-winter-orb", rule.AbilityId, ToTicks(seconds));
                        }
                    }
                    else
                    {
                        // ApplyStun scales once by negative-status resistance.
                        _statuses.ApplyStun(
                            victim,
                            "north-winter-orb",
                            rule.AbilityId,
                            ToTicks(rule.OrbGroundStunSeconds));

                        ApplyNorthEntangle(
                            victim,
                            orb.Owner,
                            rule.OrbGroundDamagePerSecond,
                            rule.OrbGroundRootSeconds,
                            rule.OrbGroundRootHeroSeconds);
                    }
                }
            }
        }
    }

    private void UpdateNorthEntangleBurns()
    {
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.NorthEntangleTicksRemaining <= 0)
            {
                continue;
            }

            unit.NorthEntangleTicksRemaining--;
            unit.NorthEntangleNextTickInTicks--;
            if (unit.NorthEntangleNextTickInTicks <= 0)
            {
                unit.NorthEntangleNextTickInTicks = SimConstants.TicksPerSecond;
                if (unit.NorthEntangleDamagePerSecond > 0)
                {
                    DamageUnitWithFeedback(
                        unit,
                        ResolveSpellDamage(unit, unit.NorthEntangleDamagePerSecond),
                        unit.NorthEntangleOwner,
                        null,
                        new HitFeedbackContext(UnitHitCategory.Dot)
                        {
                            Element = HitElementKind.Poison,
                        });
                }
            }

            if (unit.NorthEntangleTicksRemaining <= 0)
            {
                unit.NorthEntangleDamagePerSecond = 0;
                unit.NorthEntangleNextTickInTicks = 0;
            }
        }
    }

    /// <summary>
    /// h03O frost orb A081 slow aura: enemies within OrbSlowRadius of any
    /// hostile orb have move and attack speed reduced by OrbSlowFactor.
    /// Non-stacking like the other slow auras.
    /// </summary>
    private (double Move, double Attack) NorthOrbSlowFactors(UnitState target)
    {
        if (_northFrostOrbs.Count == 0)
        {
            return (1.0, 1.0);
        }

        var move = 1.0;
        var attack = 1.0;
        foreach (var orb in _northFrostOrbs)
        {
            if (orb.Owner == target.Owner)
            {
                continue;
            }

            var rule = orb.Rule;
            var dx = target.X - orb.X;
            var dy = target.Y - orb.Y;
            if (dx * dx + dy * dy > rule.OrbSlowRadius * rule.OrbSlowRadius + 1e-9)
            {
                continue;
            }

            var factor = 1.0 - rule.OrbSlowFactor;
            move = Math.Min(move, factor);
            attack = Math.Min(attack, factor);
        }

        return (move, attack);
    }
}

/// <summary>Read-only position of one live h03O frost orb.</summary>
public sealed record NorthFrostOrbSnapshot(FactionId Owner, double X, double Y);
