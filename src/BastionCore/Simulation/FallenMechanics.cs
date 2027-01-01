using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Fallen (race index 7) runtime mechanics. All numbers come from
/// production_rules.fallen_rules (SliceOf(owner).ProductionRules.FallenRules).
/// Cooldowns for unit auto-casts are tracked here by InstanceId so they never
/// contend with the shared AbilityCooldownTicksRemaining slot. Incinerate
/// stacks and corruption-eye windows are also owned by this partial.
/// </summary>
public sealed partial class BattleSimulation
{
    private sealed class FallenIncinerateStackState
    {
        public int Stacks { get; set; }
        public long ExpiresAtTick { get; set; }
        public long SourceInstanceId { get; set; }
        public FactionId SourceOwner { get; set; }
    }

    private readonly Dictionary<long, FallenIncinerateStackState> _fallenIncinerateStacks = new();
    private readonly Dictionary<long, long> _fallenImpaleReadyAtTick = new();
    private readonly Dictionary<long, long> _fallenSpellStealReadyAtTick = new();
    private readonly Dictionary<long, double> _fallenHasteAttackBonuses = new();
    private readonly Dictionary<long, double> _fallenHasteMoveFactors = new();
    private readonly Dictionary<FactionId, List<long>> _fallenEyeExpiriesByVictimFaction = new();
    private readonly HashSet<BuildingState> _fallenInitializedBuildings = new();

    private FallenRules? FallenRulesOf(FactionId owner) => SliceOf(owner).ProductionRules?.FallenRules;

    private void UpdateFallenAbilities()
    {
        // Timed-life tentacles (ExpiresAtTick) are despawned globally by
        // UpdateNagaAbilities right before this method, without bounty.
        PruneFallenExpiredState();
        UpdateFallenHasteCache();

        foreach (var unit in _units.ToArray())
        {
            if (!unit.IsAlive || unit.StunTicksRemaining > 0 || unit.SleepTicksRemaining > 0 ||
                IsPhaseShifted(unit) || Outcome != BattleOutcome.Ongoing)
            {
                continue;
            }

            var rules = FallenRulesOf(unit.Owner);
            if (rules is null)
            {
                continue;
            }

            if (rules.Impale is { } impale && string.Equals(unit.Definition.Id, impale.UnitId, StringComparison.Ordinal))
            {
                TryFallenImpale(unit, impale);
            }

            foreach (var steal in rules.SpellSteals)
            {
                if (string.Equals(unit.Definition.Id, steal.UnitId, StringComparison.Ordinal))
                {
                    TryFallenSpellSteal(unit, steal);
                }
            }
        }
    }

    private bool UpdateFallenFunctionalBuilding(BuildingState building)
    {
        var rules = FallenRulesOf(building.Owner);
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        var isWell = string.Equals(id, rules.WellOfPain.BuildingId, StringComparison.Ordinal);
        var isForgotten = string.Equals(id, rules.ForgottenOne.BuildingId, StringComparison.Ordinal);
        var isEye = string.Equals(id, rules.EyeOfCorruption.BuildingId, StringComparison.Ordinal);
        if (!isWell && !isForgotten && !isEye)
        {
            return false;
        }

        if (building.IsUnderConstruction || building.IsDestroyed)
        {
            return true;
        }

        // Lazy initial cooldown on the first tick a completed building is seen.
        // Upgrade/replacement produces a new BuildingState reference and is
        // initialized afresh. initial=0 arms ready state immediately.
        if (_fallenInitializedBuildings.Add(building))
        {
            var initialSeconds = isWell
                ? rules.WellOfPain.InitialCooldownSeconds
                : isForgotten
                    ? rules.ForgottenOne.InitialCooldownSeconds
                    : rules.EyeOfCorruption.InitialCooldownSeconds;
            if (initialSeconds > 0)
            {
                building.AttackCooldownTicksRemaining = ToTicks(initialSeconds);
                building.SkipNextFunctionalTriggerCount = true;
                return true;
            }

            building.AttackCooldownTicksRemaining = 0;
        }

        if (isWell)
        {
            UpdateFallenWellOfPain(building, rules.WellOfPain);
        }
        else if (isForgotten)
        {
            UpdateFallenForgottenOne(building, rules.ForgottenOne);
        }
        else
        {
            UpdateFallenEyeOfCorruption(building, rules.EyeOfCorruption);
        }

        return true;
    }

    private double FallenMoveSpeedFactor(UnitState unit) =>
        _fallenHasteMoveFactors.TryGetValue(unit.InstanceId, out var factor) ? factor : 1.0;

    private double FallenAttackSpeedBonus(UnitState unit) =>
        _fallenHasteAttackBonuses.TryGetValue(unit.InstanceId, out var bonus) ? bonus : 0.0;

    private double FallenAttackSpeedSlowFactor(UnitState unit) => 1.0;

    private double FallenWeaponDamageFactor(UnitState attacker) => 1.0;

    /// <summary>
    /// Positive armor reduction to subtract from target's effective armor in
    /// ArmorFactorFor. Pure query: never mutates dictionaries or lists.
    /// A05G (-4) same-aura sources do not stack with themselves; Eye (-12)
    /// non-stacking windows add once; A05G and Eye stack with each other.
    /// </summary>
    private double FallenEnemyArmorShred(UnitState target)
    {
        if (!target.IsAlive || target.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(target))
        {
            return 0.0;
        }

        var rules = FallenRulesOf(OpponentOf(target.Owner));
        if (rules is null)
        {
            return 0.0;
        }

        var shred = 0.0;
        foreach (var aura in rules.EnemyArmorAuras)
        {
            if (shred >= aura.ArmorReduction)
            {
                continue;
            }

            var radiusSquared = aura.Radius * aura.Radius + 1e-9;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || unit.Owner == target.Owner || unit.Lane != target.Lane ||
                    !string.Equals(unit.Definition.Id, aura.UnitId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (FallenPointDistanceSquared(unit.X, unit.Y, target.X, target.Y) <= radiusSquared)
                {
                    shred = Math.Max(shred, aura.ArmorReduction);
                    break;
                }
            }
        }

        if (rules.EyeOfCorruption is { } eye &&
            !FallenHasImmunityMarker(target) &&
            _fallenEyeExpiriesByVictimFaction.TryGetValue(target.Owner, out var expiries) &&
            expiries.Any(expiry => expiry > Tick))
        {
            shred += eye.ArmorReduction;
        }

        return shred;
    }

    private void ApplyFallenOnHit(UnitState attacker, UnitState target, AttackProfile attack, double hpLost)
    {
        var rules = FallenRulesOf(attacker.Owner);
        if (rules is null)
        {
            return;
        }

        // Acri: reduces weapon output damage (not attack/move speed). Same buff
        // non-stacking is handled inside ApplyNorthWeaken via min factor + max
        // remaining ticks; PC floor is 5% outgoing damage for DataC=1.0.
        foreach (var cripple in rules.CrippleStrikes)
        {
            if (!string.Equals(cripple.UnitId, attacker.Definition.Id, StringComparison.Ordinal))
            {
                continue;
            }

            if (!target.IsAlive || target.Owner == attacker.Owner ||
                target.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(target))
            {
                continue;
            }

            if (RollChance(cripple.ChancePercent))
            {
                var duration = target.Definition.IsHero ? cripple.HeroDurationSeconds : cripple.DurationSeconds;
                ApplyNorthWeaken(target, cripple.DamageReduction, ToTicks(duration));
            }
        }

        // ANic incinerate: each landed attack by the carrier refreshes the 2 s
        // stacking window and adds stack_damage * stacks (first hit +7, second
        // +14, ...). Excludes mechanical targets (targs organic).
        if (rules.Incinerate is { } inc && string.Equals(inc.UnitId, attacker.Definition.Id, StringComparison.Ordinal) &&
            target.IsAlive && target.Owner != attacker.Owner && !target.Definition.IsMechanical &&
            target.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(target))
        {
            if (!_fallenIncinerateStacks.TryGetValue(target.InstanceId, out var stack) ||
                Tick >= stack.ExpiresAtTick ||
                stack.SourceInstanceId != attacker.InstanceId)
            {
                stack = new FallenIncinerateStackState { Stacks = 0 };
                _fallenIncinerateStacks[target.InstanceId] = stack;
            }

            stack.Stacks++;
            stack.ExpiresAtTick = Tick + ToTicks(inc.StackDurationSeconds);
            stack.SourceInstanceId = attacker.InstanceId;
            stack.SourceOwner = attacker.Owner;

            var stackRaw = inc.StackDamage * stack.Stacks;
            DamageUnitWithFeedback(target, ResolveSpellDamage(target, stackRaw), attacker.Owner, attacker, new HitFeedbackContext(UnitHitCategory.Spell)
            {
                Element = HitElementKind.Fire,
            });
        }

        // Afak orb of annihilation: autocast orb. When mana >= mana_cost, spend
        // mana_cost and resolve +bonus_damage on the primary target plus the
        // 75/175/250 splash rings (100% / HalfFactor / QuarterFactor) of total
        // average weapon damage (+bonus) through the weapon attack/armor matrix.
        // Native msplash areas are 0 on both carriers so ApplySplashDamage is a
        // no-op (no double splash). When mana is insufficient the orb does not
        // trigger at all (ordinary attack only).
        foreach (var orb in rules.OrbSplashes)
        {
            if (string.Equals(orb.UnitId, attacker.Definition.Id, StringComparison.Ordinal) &&
                attacker.Mana >= orb.ManaCost)
            {
                ApplyFallenOrbSplash(attacker, target, attack, orb);
            }
        }
    }

    private void OnFallenUnitDeath(UnitState target, UnitState? killer)
    {
        if (!_fallenIncinerateStacks.Remove(target.InstanceId, out var stack) || Tick >= stack.ExpiresAtTick)
        {
            return;
        }

        var inc = FallenRulesOf(stack.SourceOwner)?.Incinerate;
        if (inc is null)
        {
            return;
        }

        // Remove-before-damage (Remove above) guarantees a unit can never
        // recursively re-trigger its own explosion, even when chain deaths
        // occur synchronously inside DamageUnit. No units are spawned here.
        var outerSquared = inc.OuterRadius * inc.OuterRadius + 1e-9;
        var victims = new List<(UnitState Victim, double Raw, double DistanceSquared)>();
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner == stack.SourceOwner || unit.Lane != target.Lane ||
                unit.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(unit))
            {
                continue;
            }

            var d2 = FallenPointDistanceSquared(unit.X, unit.Y, target.X, target.Y);
            if (d2 > outerSquared)
            {
                continue;
            }

            var raw = d2 <= inc.InnerRadius * inc.InnerRadius + 1e-9 ? inc.InnerDamage : inc.OuterDamage;
            victims.Add((unit, raw, d2));
        }

        victims.Sort((left, right) =>
        {
            var byDistance = left.DistanceSquared.CompareTo(right.DistanceSquared);
            return byDistance != 0 ? byDistance : left.Victim.InstanceId.CompareTo(right.Victim.InstanceId);
        });

        RecordAbilityFx(
            AbilityFxKind.FallenIncinerate,
            killer ?? target,
            target,
            target.X,
            target.Y,
            target.X,
            target.Y,
            inc.OuterRadius);

        foreach (var (victim, raw, _) in victims)
        {
            if (!victim.IsAlive)
            {
                continue;
            }

            DamageUnitCore(victim, ResolveSpellDamage(victim, raw), stack.SourceOwner, killer, grantBounty: true);
        }
    }

    private void ApplyFallenOrbSplash(UnitState attacker, UnitState target, AttackProfile attack, FallenOrbSplashRule orb)
    {
        attacker.Mana -= orb.ManaCost;

        var scale = UnitWeaponDamageScale(attacker) * ProductionOutgoingDamageMultiplier(attacker);
        var averageRoll = attack.Plus + attack.Dice * (attack.Sides + 1) * 0.5 + ProductionWeaponFlatDamageBonus(attacker);

        // Primary target bonus: DataA added weapon damage resolved with the
        // weapon matrix so Adef/armor apply once and msplash never sees it.
        if (target.IsAlive)
        {
            DamageUnitWithFeedback(
                target,
                FallenResolveWeaponDamage(attacker, target, attack, orb.BonusDamage * scale),
                attacker.Owner,
                attacker,
                new HitFeedbackContext(UnitHitCategory.Weapon));
        }

        // Splash rings around the primary target (not centered on attacker).
        // Base = average weapon roll + DataA bonus (pre-matrix, post scale).
        var splashRaw = (averageRoll + orb.BonusDamage) * scale;
        var outerSquared = orb.OuterRadius * orb.OuterRadius + 1e-9;
        var fullSquared = orb.FullRadius * orb.FullRadius + 1e-9;
        var halfSquared = orb.HalfRadius * orb.HalfRadius + 1e-9;
        var splashTargets = new List<(UnitState Victim, double Factor, double DistanceSquared)>();

        foreach (var other in _units)
        {
            if (!other.IsAlive || ReferenceEquals(other, target) || other.Owner == attacker.Owner ||
                other.Lane != target.Lane ||
                !attack.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var d2 = FallenPointDistanceSquared(other.X, other.Y, target.X, target.Y);
            if (d2 > outerSquared)
            {
                continue;
            }

            var factor = d2 <= fullSquared ? 1.0 : d2 <= halfSquared ? orb.HalfFactor : orb.QuarterFactor;
            splashTargets.Add((other, factor, d2));
        }

        splashTargets.Sort((left, right) =>
        {
            var byDistance = left.DistanceSquared.CompareTo(right.DistanceSquared);
            return byDistance != 0 ? byDistance : left.Victim.InstanceId.CompareTo(right.Victim.InstanceId);
        });

        foreach (var (victim, factor, _) in splashTargets)
        {
            if (!victim.IsAlive)
            {
                continue;
            }

            var scaled = FallenResolveWeaponDamage(attacker, victim, attack, splashRaw * factor);
            DamageUnitWithFeedback(victim, scaled, attacker.Owner, attacker, new HitFeedbackContext(UnitHitCategory.Splash));
        }
    }

    private double FallenResolveWeaponDamage(UnitState attacker, UnitState victim, AttackProfile attack, double rawDamage)
    {
        var defenseFactor = AbilityRules.DefenseWeaponFactor(victim.Definition.Abilities.Defense, attack.Type);
        var multiplier = _data.GetDamageMultiplier(attack.Type, victim.Definition.ArmorType);
        var armorFactor = ArmorFactorFor(victim);
        return ApplyWeaponFlatDamageRule(victim, rawDamage * defenseFactor * multiplier * armorFactor);
    }

    private void TryFallenImpale(UnitState caster, FallenImpaleRule rule)
    {
        if (caster.Mana < rule.ManaCost ||
            (_fallenImpaleReadyAtTick.TryGetValue(caster.InstanceId, out var readyAt) && Tick < readyAt))
        {
            return;
        }

        // Table targs: enemies,ground,nonhero,vulnerable within Rng (400).
        UnitState? target = null;
        var bestDistanceSquared = double.PositiveInfinity;
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner ||
                other.EffectiveTargetType != "ground" || other.Definition.IsHero ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) || IsHiddenFrom(caster, other))
            {
                continue;
            }

            var d2 = FallenPointDistanceSquared(caster.X, caster.Y, other.X, other.Y);
            if (d2 > rangeSquared)
            {
                continue;
            }

            if (d2 < bestDistanceSquared - 1e-9 ||
                (Math.Abs(d2 - bestDistanceSquared) <= 1e-9 && (target is null || other.InstanceId < target.InstanceId)))
            {
                bestDistanceSquared = d2;
                target = other;
            }
        }

        if (target is null)
        {
            return;
        }

        caster.Mana -= rule.ManaCost;
        _fallenImpaleReadyAtTick[caster.InstanceId] = Tick + ToTicks(rule.CooldownSeconds);

        // script jh (L9635-9653): 4 spokes at baseAngle + [10, 0, -10, -20] deg
        // (point order at SpokeDistance=100 only sets direction). Each spoke
        // travels LineTravelLength (800) from the caster and is resolved
        // independently per line (script spawns 4 separate AUim impales, so a
        // victim standing in two overlapping corridors is hit by both).
        // Table Area=200 is full corridor width, hence half-width = LineRadius/2.
        var baseAngle = Math.Atan2(target.Y - caster.Y, target.X - caster.X);
        var halfWidth = rule.LineRadius * 0.5;
        var halfWidthSquared = halfWidth * halfWidth + 1e-9;
        var lengthSquared = rule.LineTravelLength * rule.LineTravelLength;

        foreach (var offsetDegrees in rule.AngleOffsetsDegrees)
        {
            var angle = baseAngle + offsetDegrees * (Math.PI / 180.0);
            var endX = caster.X + Math.Cos(angle) * rule.LineTravelLength;
            var endY = caster.Y + Math.Sin(angle) * rule.LineTravelLength;

            RecordAbilityFx(
                AbilityFxKind.FallenImpale,
                caster,
                target,
                caster.X,
                caster.Y,
                endX,
                endY,
                rule.LineRadius, drivesCastAnimation: true);

            var victims = _units.Where(victim =>
                victim.IsAlive && victim.Owner != caster.Owner &&
                victim.EffectiveTargetType == "ground" && !victim.Definition.IsHero &&
                victim.Lane == caster.Lane).ToArray();

            foreach (var victim in victims)
            {
                if (!victim.IsAlive)
                {
                    continue;
                }

                var distSquared = FallenDistanceToSegmentSquared(
                    victim.X, victim.Y, caster.X, caster.Y, endX, endY, lengthSquared);
                if (distSquared > halfWidthSquared)
                {
                    continue;
                }

                DamageUnitCore(victim, ResolveSpellDamage(victim, rule.Damage), caster.Owner, caster, grantBounty: true);
                var stunSeconds = victim.Definition.IsHero ? rule.HeroStunSeconds : rule.StunSeconds;
                _statuses.ApplyStun(victim, "fallen-impale", rule.AbilityId, ToTicks(stunSeconds));
            }
        }
    }

    private void TryFallenSpellSteal(UnitState caster, FallenSpellStealRule rule)
    {
        if (caster.Mana < rule.ManaCost ||
            (_fallenSpellStealReadyAtTick.TryGetValue(caster.InstanceId, out var readyAt) && Tick < readyAt))
        {
            return;
        }

        // First-version PC approximation of Asps (audit 3.3.2 tier 1):
        // find the nearest enemy in Rng carrying one supported positive buff
        // and steal up to max_effects (1) of them onto the caster. Supported
        // transfers: InnerFire, ScrollArmor, FrostArmor and ShieldArmor.
        // Only 1 buff is removed (not a full purge). Unhandled positive buffs
        // are left alone; if nothing stealable is in range, neither mana nor
        // cooldown is consumed. Radius (Area) neighbor spreading is omitted
        // because stolen buffs are applied to the caster itself.
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        UnitState? victim = null;
        var bestDistanceSquared = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner ||
                other.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(other) || IsHiddenFrom(caster, other) ||
                !FallenHasStealableBuff(other))
            {
                continue;
            }

            var d2 = FallenPointDistanceSquared(caster.X, caster.Y, other.X, other.Y);
            if (d2 > rangeSquared)
            {
                continue;
            }

            if (d2 < bestDistanceSquared - 1e-9 ||
                (Math.Abs(d2 - bestDistanceSquared) <= 1e-9 && (victim is null || other.InstanceId < victim.InstanceId)))
            {
                bestDistanceSquared = d2;
                victim = other;
            }
        }

        if (victim is null)
        {
            return;
        }

        var stolen = 0;
        var maxEffects = Math.Max(1, rule.MaxEffects);
        while (stolen < maxEffects && FallenStealOneBuffFrom(victim, caster))
        {
            stolen++;
        }

        if (stolen == 0)
        {
            return;
        }

        caster.Mana -= rule.ManaCost;
        _fallenSpellStealReadyAtTick[caster.InstanceId] = Tick + ToTicks(rule.CooldownSeconds);
        RecordAbilityFx(
            AbilityFxKind.FallenCorruption,
            caster,
            victim,
            caster.X,
            caster.Y,
            victim.X,
            victim.Y,
            rule.Radius, drivesCastAnimation: true);
    }

    private bool FallenHasStealableBuff(UnitState unit)
    {
        if (_innerFireBuffs.TryGetValue(unit.InstanceId, out var fire) && Tick < fire.ExpiresAtTick)
        {
            return true;
        }

        if (_scrollArmorBuffs.TryGetValue(unit.InstanceId, out var scroll) && Tick <= scroll.ExpiresAtTick)
        {
            return true;
        }

        if (_frostArmorBuffs.TryGetValue(unit.InstanceId, out var frost) && Tick < frost.ExpiresAtTick)
        {
            return true;
        }

        return unit.ShieldLevel > 0 || unit.ShieldArmorBonus > 0;
    }

    private bool FallenStealOneBuffFrom(UnitState victim, UnitState caster)
    {
        if (_innerFireBuffs.TryGetValue(victim.InstanceId, out var fire) && Tick < fire.ExpiresAtTick)
        {
            _innerFireBuffs.Remove(victim.InstanceId);
            _innerFireBuffs[caster.InstanceId] = new InnerFireState
            {
                ArmorBonus = fire.ArmorBonus,
                HpRegenPerSecond = fire.HpRegenPerSecond,
                BonusDamageFactor = fire.BonusDamageFactor,
                ExpiresAtTick = fire.ExpiresAtTick,
            };
            return true;
        }

        if (_scrollArmorBuffs.TryGetValue(victim.InstanceId, out var scroll) && Tick <= scroll.ExpiresAtTick)
        {
            _scrollArmorBuffs.Remove(victim.InstanceId);
            _scrollArmorBuffs[caster.InstanceId] = new ScrollArmorState
            {
                ArmorBonus = scroll.ArmorBonus,
                ExpiresAtTick = scroll.ExpiresAtTick,
            };
            return true;
        }

        if (_frostArmorBuffs.TryGetValue(victim.InstanceId, out var frost) && Tick < frost.ExpiresAtTick)
        {
            _frostArmorBuffs.Remove(victim.InstanceId);
            _frostArmorBuffs[caster.InstanceId] = new FrostArmorState
            {
                ArmorBonus = frost.ArmorBonus,
                FreezeDurationSeconds = frost.FreezeDurationSeconds,
                FreezeHeroDurationSeconds = frost.FreezeHeroDurationSeconds,
                ExpiresAtTick = frost.ExpiresAtTick,
            };
            return true;
        }

        if (victim.ShieldLevel > 0 || victim.ShieldArmorBonus > 0)
        {
            var level = victim.ShieldLevel;
            var armor = victim.ShieldArmorBonus;
            victim.ShieldLevel = 0;
            victim.ShieldArmorBonus = 0;
            caster.ShieldLevel = level;
            caster.ShieldArmorBonus = armor;
            return true;
        }

        return false;
    }

    private void UpdateFallenHasteCache()
    {
        _fallenHasteAttackBonuses.Clear();
        _fallenHasteMoveFactors.Clear();

        foreach (var source in _units)
        {
            if (!source.IsAlive)
            {
                continue;
            }

            var haste = FallenRulesOf(source.Owner)?.HasteAura;
            if (haste is null || !string.Equals(source.Definition.Id, haste.UnitId, StringComparison.Ordinal))
            {
                continue;
            }

            var radiusSquared = haste.Radius * haste.Radius + 1e-9;
            foreach (var ally in _units)
            {
                if (!ally.IsAlive || ally.Owner != source.Owner || ally.Lane != source.Lane)
                {
                    continue;
                }

                if (FallenPointDistanceSquared(source.X, source.Y, ally.X, ally.Y) > radiusSquared)
                {
                    continue;
                }

                if (haste.AttackSpeedBonus != 0)
                {
                    var currentBonus = _fallenHasteAttackBonuses.GetValueOrDefault(ally.InstanceId);
                    _fallenHasteAttackBonuses[ally.InstanceId] = Math.Max(currentBonus, haste.AttackSpeedBonus);
                }

                if (haste.MoveSpeedBonus != 0)
                {
                    var moveFactor = 1.0 + haste.MoveSpeedBonus;
                    var currentMove = _fallenHasteMoveFactors.GetValueOrDefault(ally.InstanceId, 1.0);
                    _fallenHasteMoveFactors[ally.InstanceId] = Math.Max(currentMove, moveFactor);
                }
            }
        }
    }

    private void PruneFallenExpiredState()
    {
        foreach (var key in _fallenIncinerateStacks
                     .Where(pair => Tick >= pair.Value.ExpiresAtTick ||
                                    !_units.Any(unit => unit.InstanceId == pair.Key && unit.IsAlive))
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            _fallenIncinerateStacks.Remove(key);
        }

        foreach (var key in _fallenImpaleReadyAtTick.Keys
                     .Where(key => !_units.Any(unit => unit.InstanceId == key && unit.IsAlive))
                     .ToArray())
        {
            _fallenImpaleReadyAtTick.Remove(key);
        }

        foreach (var key in _fallenSpellStealReadyAtTick.Keys
                     .Where(key => !_units.Any(unit => unit.InstanceId == key && unit.IsAlive))
                     .ToArray())
        {
            _fallenSpellStealReadyAtTick.Remove(key);
        }

        foreach (var pair in _fallenEyeExpiriesByVictimFaction)
        {
            pair.Value.RemoveAll(expiry => expiry <= Tick);
        }
    }

    private void UpdateFallenWellOfPain(BuildingState building, FallenWellOfPainRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        // I5 pool: every living enemy unit on the whole map (air and ground).
        var candidates = _units.Where(unit =>
            unit.IsAlive && unit.Owner != building.Owner &&
            unit.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(unit)).ToArray();
        if (candidates.Length == 0)
        {
            // script nA returns null: cast ends with no cooldown consumed.
            return;
        }

        var victim = candidates[_rng.NextInt(0, candidates.Length - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordStructureAbilityFx(
            AbilityFxKind.FallenCorruption,
            building.Owner,
            building.Definition.Id,
            victim,
            building.CenterX,
            building.CenterY,
            victim.X,
            victim.Y);

        // script HB: A070 immunity negates the 200 damage after the target was
        // already chosen and the cast entered cooldown (dispel visual only).
        if (rule.HonorImmunityMarker && FallenHasImmunityMarker(victim))
        {
            return;
        }

        var hpBefore = victim.Hp;
        DamageUnitCore(victim, ResolveSpellDamage(victim, rule.Damage), building.Owner, grantBounty: true);
        RecordFunctionalDamage(building, hpBefore, victim);
    }

    private void UpdateFallenForgottenOne(BuildingState building, FallenForgottenOneRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        // script Eh uses L5 (non-flying enemy list) -> ground-only center target,
        // and Eh does not call HB (A070 center is allowed unless rule overrides).
        var candidates = new List<UnitState>();
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner == building.Owner ||
                unit.SpawnProtectionTicksRemaining > 0 || IsPhaseShifted(unit) ||
                (rule.GroundTargetOnly && unit.EffectiveTargetType != "ground") ||
                (rule.HonorImmunityMarkerForCenter && FallenHasImmunityMarker(unit)))
            {
                continue;
            }

            candidates.Add(unit);
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var maxAlive = GetMaxAliveUnits(building.Owner);
        var currentAlive = GetAliveUnitCount(building.Owner);
        var room = maxAlive > 0 ? Math.Max(0, maxAlive - currentAlive) : rule.TentacleCount;
        var spawnCount = Math.Min(rule.TentacleCount, room);
        if (spawnCount <= 0)
        {
            // Respect MaxAliveUnits; stay ready until population frees up.
            return;
        }

        var center = candidates[_rng.NextInt(0, candidates.Count - 1)];
        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        var definition = _data.GetUnit(rule.TentacleUnitId);

        for (var i = 0; i < spawnCount; i++)
        {
            var angle = i * (2.0 * Math.PI / rule.TentacleCount);
            var x = center.X + Math.Cos(angle) * rule.RingRadius;
            var y = center.Y + Math.Sin(angle) * rule.RingRadius;
            // lifetimeSeconds sets ExpiresAtTick = Tick + ToTicks(lifetime);
            // UpdateNagaAbilities removes them on expiry with no bounty/kills.
            _ = SpawnSummonedUnitAt(
                building.Owner,
                definition,
                x,
                y,
                lifetimeSeconds: rule.LifetimeSeconds,
                grantSpawnProtection: false,
                inheritedTechTier: building.Definition.RequiredTechLevel);
        }

        RecordStructureAbilityFx(
            AbilityFxKind.FallenCorruption,
            building.Owner,
            building.Definition.Id,
            center,
            building.CenterX,
            building.CenterY,
            center.X,
            center.Y,
            rule.RingRadius);
    }

    private void UpdateFallenEyeOfCorruption(BuildingState building, FallenEyeOfCorruptionRule rule)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var firstEnemy = _units.FirstOrDefault(unit => unit.IsAlive && unit.Owner != building.Owner);
        if (firstEnemy is null)
        {
            return;
        }

        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        var victimFaction = OpponentOf(building.Owner);
        if (!_fallenEyeExpiriesByVictimFaction.TryGetValue(victimFaction, out var expiries))
        {
            expiries = new List<long>();
            _fallenEyeExpiriesByVictimFaction[victimFaction] = expiries;
        }

        expiries.RemoveAll(expiry => expiry <= Tick);
        expiries.Add(Tick + ToTicks(rule.DurationSeconds));

        RecordStructureAbilityFx(
            AbilityFxKind.FallenCorruption,
            building.Owner,
            building.Definition.Id,
            null,
            building.CenterX,
            building.CenterY,
            building.CenterX,
            building.CenterY,
            rule.Radius);
    }

    private static bool FallenHasImmunityMarker(UnitState unit) =>
        unit.Definition.AbilityIds.Contains("A070", StringComparer.Ordinal);

    private static double FallenPointDistanceSquared(double ax, double ay, double bx, double by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy;
    }

    private static double FallenDistanceToSegmentSquared(
        double px,
        double py,
        double startX,
        double startY,
        double endX,
        double endY,
        double lengthSquared)
    {
        if (lengthSquared <= 0)
        {
            return FallenPointDistanceSquared(px, py, startX, startY);
        }

        var dx = endX - startX;
        var dy = endY - startY;
        var t = Math.Clamp(((px - startX) * dx + (py - startY) * dy) / lengthSquared, 0.0, 1.0);
        var closestX = startX + t * dx;
        var closestY = startY + t * dy;
        return FallenPointDistanceSquared(px, py, closestX, closestY);
    }
}
