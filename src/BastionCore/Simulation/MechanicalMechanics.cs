using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// 機械 (mechanical) race mechanics. Every number is read from the
/// mechanical_rules / exclusive_shop_items block of data/mech_production.json
/// or from canonical ability rows; adopted interpretations are stored with the
/// preset notes and covered by regression tests.
/// </summary>
public sealed partial class BattleSimulation
{
    private sealed record PendingGrenade(
        UnitState Caster,
        FactionId Owner,
        BattleLane Lane,
        double FromX,
        double FromY,
        double X,
        double Y,
        long FiredTick,
        long ImpactTick,
        GrenadeRule Rule);

    private readonly List<PendingGrenade> _mechGrenades = new();
    public int PendingGrenadeCount => _mechGrenades.Count;
    public IReadOnlyList<MechGrenadeSnapshot> MechGrenades =>
        _mechGrenades
            .Select(g => new MechGrenadeSnapshot(g.Owner, g.FromX, g.FromY, g.X, g.Y, g.FiredTick, g.ImpactTick, g.Rule.Radius))
            .ToArray();

    private MechanicalRules? MechanicalRulesOf(FactionId faction) =>
        SliceOf(faction).ProductionRules?.MechanicalRules;

    private static IEnumerable<BuildingState> CompletedMechanicalBuildings(
        FactionState faction,
        string buildingId)
    {
        foreach (var slot in faction.Slots)
        {
            if (slot is { IsUnderConstruction: false, IsDestroyed: false } building &&
                string.Equals(building.Definition.Id, buildingId, StringComparison.Ordinal))
            {
                yield return building;
            }
        }
    }

    private static bool WithinRadius(double ax, double ay, double bx, double by, double radius)
    {
        if (radius <= 0)
        {
            return false;
        }

        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy <= radius * radius + 1e-9;
    }

    // ------------------------------------------------------------------
    // Spawn buffs from completed power plants near the producing building.
    // ------------------------------------------------------------------

    private void ApplyMechanicalSpawnBuffs(UnitState unit, BuildingState producer)
    {
        var rules = MechanicalRulesOf(producer.Owner);
        if (rules is null)
        {
            return;
        }

        var faction = GetFaction(producer.Owner);
        var hp = 0.0;
        var armor = 0.0;
        var damage = 0.0;
        var haste = 0.0;
        foreach (var rule in new[] { rules.PowerPlant, rules.NuclearPlant })
        {
            BuildingState? activePlant = null;
            foreach (var plant in CompletedMechanicalBuildings(faction, rule.BuildingId))
            {
                if (WithinRadius(plant.CenterX, plant.CenterY, producer.CenterX, producer.CenterY, rule.AuraRadius))
                {
                    activePlant = plant;
                    break;
                }
            }

            if (activePlant is null)
            {
                continue;
            }

            activePlant.FunctionalTriggerCount++;
            activePlant.FunctionalUnitsAffected++;
            activePlant.LastFunctionalTriggerTick = Tick;
            hp = Math.Max(hp, rule.SpawnHpBonus);
            armor += rule.SpawnArmorBonus;
            damage += rule.SpawnDamageBonus;
            haste += rule.SpawnAttackSpeedBonus;
        }

        if (hp <= 0 && armor <= 0 && damage <= 0 && haste <= 0)
        {
            return;
        }

        unit.MechBonusHp = hp;
        unit.Hp += hp;
        unit.MechArmorBonus = armor;
        unit.MechDamageBonus = damage;
        unit.MechAttackSpeedBonus = haste;
    }

    // ------------------------------------------------------------------
    // Building support auras (armor / mana regen / tower damage / repair).
    // ------------------------------------------------------------------

    private double MechanicalBuildingArmorBonus(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null || building.IsDestroyed)
        {
            return 0.0;
        }

        var faction = GetFaction(building.Owner);
        var best = 0.0;
        foreach (var rule in new[] { rules.PowerPlant, rules.NuclearPlant })
        {
            if (rule.BuildingArmorBonus <= best)
            {
                continue;
            }

            foreach (var plant in CompletedMechanicalBuildings(faction, rule.BuildingId))
            {
                if (WithinRadius(plant.CenterX, plant.CenterY, building.CenterX, building.CenterY, rule.AuraRadius))
                {
                    best = Math.Max(best, rule.BuildingArmorBonus);
                    break;
                }
            }
        }

        return best;
    }

    private double MechanicalBuildingManaRegenBonus(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null || building.IsDestroyed)
        {
            return 0.0;
        }

        var faction = GetFaction(building.Owner);
        var best = 0.0;
        foreach (var rule in new[] { rules.PowerPlant, rules.NuclearPlant })
        {
            if (rule.BuildingManaRegenBonus <= best)
            {
                continue;
            }

            foreach (var plant in CompletedMechanicalBuildings(faction, rule.BuildingId))
            {
                if (WithinRadius(plant.CenterX, plant.CenterY, building.CenterX, building.CenterY, rule.AuraRadius))
                {
                    best = Math.Max(best, rule.BuildingManaRegenBonus);
                    break;
                }
            }
        }

        return best;
    }

    private double MechanicalTowerDamageBonus(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null || building.IsDestroyed)
        {
            return 0.0;
        }

        var faction = GetFaction(building.Owner);
        var best = 0.0;
        foreach (var rule in new[] { rules.PowerPlant, rules.NuclearPlant })
        {
            if (rule.TowerDamageBonus <= best)
            {
                continue;
            }

            foreach (var plant in CompletedMechanicalBuildings(faction, rule.BuildingId))
            {
                if (WithinRadius(plant.CenterX, plant.CenterY, building.CenterX, building.CenterY, rule.AuraRadius))
                {
                    best = Math.Max(best, rule.TowerDamageBonus);
                    break;
                }
            }
        }

        return best;
    }

    private double MechanicalBuildingRegenPerSecond(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null || building.IsDestroyed)
        {
            return 0.0;
        }

        var plant = rules.NuclearPlant;
        var faction = GetFaction(building.Owner);
        var total = 0.0;
        foreach (var source in CompletedMechanicalBuildings(faction, plant.BuildingId))
        {
            if (plant.ReactorRegenPerSecond > 0 &&
                WithinRadius(source.CenterX, source.CenterY, building.CenterX, building.CenterY, plant.ReactorRadius))
            {
                total += plant.ReactorRegenPerSecond;
            }

            if (plant.TechnicianRegenPerSecond > 0 &&
                Tick < source.TechnicianActiveUntilTick &&
                WithinRadius(source.CenterX, source.CenterY, building.CenterX, building.CenterY, plant.TechnicianRadius))
            {
                total += plant.TechnicianRegenPerSecond;
            }
        }

        return total;
    }

    private double MechanicalUnitRegenBonus(UnitState unit)
    {
        var rules = MechanicalRulesOf(unit.Owner);
        if (rules is null)
        {
            return 0.0;
        }

        var plant = rules.NuclearPlant;
        if (plant.TechnicianRegenPerSecond <= 0)
        {
            return 0.0;
        }

        var faction = GetFaction(unit.Owner);
        var best = 0.0;
        foreach (var source in CompletedMechanicalBuildings(faction, plant.BuildingId))
        {
            if (Tick < source.TechnicianActiveUntilTick &&
                WithinRadius(source.CenterX, source.CenterY, unit.X, unit.Y, plant.TechnicianRadius))
            {
                best = Math.Max(best, plant.TechnicianRegenPerSecond);
            }
        }

        return best;
    }

    // ------------------------------------------------------------------
    // Functional buildings: power plant, nuclear plant, shield generators.
    // ------------------------------------------------------------------

    private void OnMechanicalBuildingCompleted(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null)
        {
            return;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.PowerPlant.BuildingId, StringComparison.Ordinal))
        {
            building.CleanseRemainingTicks = rules.PowerPlant.CleanseIntervalSeconds > 0
                ? ToTicks(rules.PowerPlant.CleanseIntervalSeconds)
                : 0;
        }
        else if (string.Equals(id, rules.NuclearPlant.BuildingId, StringComparison.Ordinal))
        {
            building.CleanseRemainingTicks = rules.NuclearPlant.CleanseIntervalSeconds > 0
                ? ToTicks(rules.NuclearPlant.CleanseIntervalSeconds)
                : 0;
            building.AttackCooldownTicksRemaining = rules.NuclearPlant.TechnicianIntervalSeconds > 0
                ? ToTicks(rules.NuclearPlant.TechnicianIntervalSeconds)
                : 0;
            building.TechnicianActiveUntilTick = 0;
        }
        else if (string.Equals(id, rules.BlueShield.BuildingId, StringComparison.Ordinal) ||
                 string.Equals(id, rules.RedShield.BuildingId, StringComparison.Ordinal))
        {
            building.AttackCooldownTicksRemaining = 0;
        }
    }

    /// <summary>
    /// Runs the per-tick routine of a mechanical functional building. Returns
    /// false when the building is not one of the four mechanical structures so
    /// the caller can fall through to the human structure branches.
    /// </summary>
    private bool UpdateMechanicalFunctionalBuilding(BuildingState building)
    {
        var rules = MechanicalRulesOf(building.Owner);
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        if (string.Equals(id, rules.PowerPlant.BuildingId, StringComparison.Ordinal))
        {
            UpdateMechanicalCleanse(building, rules.PowerPlant);
            return true;
        }

        if (string.Equals(id, rules.NuclearPlant.BuildingId, StringComparison.Ordinal))
        {
            UpdateMechanicalCleanse(building, rules.NuclearPlant);
            var plant = rules.NuclearPlant;
            if (plant.TechnicianIntervalSeconds > 0 && building.AttackCooldownTicksRemaining <= 0)
            {
                building.TechnicianActiveUntilTick = Tick + ToTicks(plant.TechnicianDurationSeconds);
                building.AttackCooldownTicksRemaining = ToTicks(plant.TechnicianIntervalSeconds);
            }

            return true;
        }

        if (string.Equals(id, rules.BlueShield.BuildingId, StringComparison.Ordinal))
        {
            return UpdateShieldGenerator(building, rules.BlueShield, shieldLevel: 1);
        }

        if (string.Equals(id, rules.RedShield.BuildingId, StringComparison.Ordinal))
        {
            return UpdateShieldGenerator(building, rules.RedShield, shieldLevel: 2);
        }

        return false;
    }

    private void UpdateMechanicalCleanse(BuildingState building, PowerAuraRule rule)
    {
        if (rule.CleanseIntervalSeconds <= 0 || rule.CleanseRadius <= 0)
        {
            return;
        }

        if (building.CleanseRemainingTicks <= 0)
        {
            building.CleanseRemainingTicks = ToTicks(rule.CleanseIntervalSeconds);
        }

        building.CleanseRemainingTicks--;
        if (building.CleanseRemainingTicks > 0)
        {
            return;
        }

        building.CleanseRemainingTicks = ToTicks(rule.CleanseIntervalSeconds);
        if (!RollChance(rule.CleanseChancePercent))
        {
            return;
        }

        var cleared = ClearUnitDebuffsInRadius(building.Owner, building.CenterX, building.CenterY, rule.CleanseRadius);
        if (cleared > 0)
        {
            building.FunctionalUnitsAffected += cleared;
            building.FunctionalTriggerCount++;
            building.LastFunctionalTriggerTick = Tick;
        }
    }

    /// <summary>
    /// Dispels negative statuses from living allied units inside the power /
    /// nuclear plant cleanse radius. Positive buffs, shields, spawn protection,
    /// phase shift and timed-life expiry are never touched. Returns how many
    /// units actually had at least one negative status removed.
    /// </summary>
    private int ClearUnitDebuffsInRadius(FactionId owner, double centerX, double centerY, double radius)
    {
        var cleared = 0;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner != owner ||
                !WithinRadius(centerX, centerY, unit.X, unit.Y, radius) ||
                !HasDispellableDebuff(unit))
            {
                continue;
            }

            unit.StunTicksRemaining = 0;
            unit.SleepTicksRemaining = 0;
            unit.SheepTicksRemaining = 0;
            unit.RootTicksRemaining = 0;
            unit.SlowTicksRemaining = 0;
            unit.SlowMoveSpeedFactor = 1.0;
            unit.SlowAttackSpeedFactor = 1.0;
            unit.VenomTicksRemaining = 0;
            unit.VenomMoveSpeedFactor = 1.0;
            unit.VenomAttackSpeedFactor = 1.0;
            unit.GroundedTicksRemaining = 0;
            unit.NorthEntangleTicksRemaining = 0;
            unit.NorthEntangleDamagePerSecond = 0.0;
            unit.NorthEntangleNextTickInTicks = 0;
            unit.FaerieFireTicksRemaining = 0;
            unit.FaerieFireArmorReduction = 0.0;
            unit.VoodooArmorShredTicksRemaining = 0;
            unit.VoodooArmorShredAmount = 0.0;
            unit.NorthWeakenTicksRemaining = 0;
            unit.NorthWeakenDamageFactor = 1.0;
            cleared++;
        }

        return cleared;
    }

    private static bool HasDispellableDebuff(UnitState unit) =>
        unit.StunTicksRemaining > 0 ||
        unit.SleepTicksRemaining > 0 ||
        unit.SheepTicksRemaining > 0 ||
        unit.RootTicksRemaining > 0 ||
        unit.SlowTicksRemaining > 0 ||
        unit.VenomTicksRemaining > 0 ||
        unit.GroundedTicksRemaining > 0 ||
        unit.NorthEntangleTicksRemaining > 0 ||
        unit.FaerieFireTicksRemaining > 0 ||
        unit.VoodooArmorShredTicksRemaining > 0 ||
        unit.NorthWeakenTicksRemaining > 0;

    private bool UpdateShieldGenerator(BuildingState building, ShieldGeneratorRule rule, int shieldLevel)
    {
        if (building.AttackCooldownTicksRemaining > 0)
        {
            return true;
        }

        if (TryCastEnergyShield(building, rule, shieldLevel))
        {
            building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
            building.FunctionalUnitsAffected++;
        }

        return true;
    }

    /// <summary>Read-only count of allied non-destroyed buildings inside a power/nuclear plant aura.</summary>
    public int CountBuildingsInPowerPlantAura(BuildingState plant)
    {
        var rules = MechanicalRulesOf(plant.Owner);
        if (rules is null)
        {
            return 0;
        }

        double radius;
        if (plant.Definition.Id == rules.PowerPlant.BuildingId)
        {
            radius = rules.PowerPlant.AuraRadius;
        }
        else if (plant.Definition.Id == rules.NuclearPlant.BuildingId)
        {
            radius = rules.NuclearPlant.AuraRadius;
        }
        else
        {
            return 0;
        }

        var count = 0;
        foreach (var other in GetFaction(plant.Owner).Slots)
        {
            if (other is null || other.IsDestroyed || ReferenceEquals(other, plant))
            {
                continue;
            }

            if (WithinRadius(plant.CenterX, plant.CenterY, other.CenterX, other.CenterY, radius))
            {
                count++;
            }
        }

        return count;
    }

    private bool TryCastEnergyShield(BuildingState building, ShieldGeneratorRule rule, int shieldLevel)
    {
        var candidates = new List<UnitState>();
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.Owner == building.Owner && unit.ShieldLevel < shieldLevel)
            {
                candidates.Add(unit);
            }
        }

        if (candidates.Count == 0)
        {
            // Never consume cooldown or inflate stats when nobody needs this shield layer.
            return false;
        }

        var pick = candidates[_rng.NextInt(0, candidates.Count - 1)];
        pick.ShieldLevel = shieldLevel;
        pick.ShieldArmorBonus = rule.ArmorBonus;
        RecordFactionAbilityFx(AbilityFxKind.MechShieldApply, building.Owner, building.CenterX, building.CenterY, pick.X, pick.Y, shieldLevel);
        return true;
    }

    // ------------------------------------------------------------------
    // Shield / stim-pack blocking of enemy building damage.
    // ------------------------------------------------------------------

    /// <summary>
    /// Called right before enemy building damage (guard tower shot, remote
    /// cannon blast, nuclear strike ring) is applied to a unit. Returns true
    /// when the hit is blocked; on return true damage is reduced to zero.
    /// </summary>
    private bool TryBlockEnemyBuildingEffect(UnitState target, ref double damage)
    {
        if (!target.IsAlive || damage <= 0)
        {
            return false;
        }

        if (target.ShieldLevel > 0)
        {
            damage = 0;
            if (target.ShieldLevel >= 2)
            {
                var rules = MechanicalRulesOf(target.Owner);
                var oldBonus = target.MechBonusHp;
                var newBonus = Math.Max(oldBonus, rules?.RedShield.FirstHitMaxHpBonus ?? 0);
                target.MechBonusHp = newBonus;
                target.Hp += newBonus - oldBonus;
                if (rules?.RedShield is { } red)
                {
                    target.Hp = Math.Min(target.MaxHp, target.Hp + red.FirstHitHeal);
                    target.Mana = Math.Min(target.MaxMana, target.Mana + red.FirstHitMana);
                }

                // A red shield absorbs its first hit and drops to the blue
                // layer (one remaining hit, blue armor bonus).
                target.ShieldLevel = 1;
                target.ShieldArmorBonus = rules?.BlueShield.ArmorBonus ?? 0;
            }
            else
            {
                target.ShieldLevel = 0;
                target.ShieldArmorBonus = 0;
            }

            RecordAbilityFx(AbilityFxKind.MechShieldBreak, target, target, target.X, target.Y, target.X, target.Y, 60.0);
            RecordCombatPopup(target.Owner, CombatPopupKind.ShieldBreak, target.X, target.Y, 1);
            return true;
        }

        if (target.Definition.Abilities.StimPack is { } stim &&
            RollChance(stim.BlockChancePercent))
        {
            var maxStacks = (int)Math.Floor(stim.MaxBonus / stim.PerStackBonus + 1e-9);
            target.StimPackStacks = Math.Min(maxStacks, target.StimPackStacks + 1);
            damage = 0;
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // Unit attack riders: Afrb, Abof, mline spill, Aprg purge.
    // ------------------------------------------------------------------

    private void ApplyMechanicalOnHit(UnitState attacker, UnitState primaryTarget, AttackProfile attack)
    {
        if (!_slice.IsProduction)
        {
            return;
        }

        var abilities = attacker.Definition.Abilities;
        if (abilities.SlowAttack is { } slow && primaryTarget.IsAlive &&
            RuleTargetsType(slow.Targets, primaryTarget.EffectiveTargetType))
        {
            var seconds = primaryTarget.Definition.IsHero ? slow.HeroDurationSeconds : slow.DurationSeconds;
            var ticks = ScaleStatusDurationTicks(primaryTarget, ToTicks(seconds));
            ApplyMechanicalSlow(primaryTarget, 1.0 - slow.SlowFactor, 1.0 - slow.SlowFactor, ticks);
        }

        if (abilities.BurningAttack is { } burn)
        {
            var radiusSquared = burn.Radius * burn.Radius + 1e-9;
            var victims = new List<(UnitState Unit, double DistanceSquared)>();
            foreach (var other in _units)
            {
                if (!other.IsAlive || other.Owner == attacker.Owner || other.Lane != primaryTarget.Lane)
                {
                    continue;
                }

                if (!string.Equals(other.EffectiveTargetType, "ground", StringComparison.Ordinal) ||
                    !RuleTargetsType(burn.Targets, other.EffectiveTargetType))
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
            var durationTicks = ToTicks(burn.DurationSeconds);
            const int intervalTicks = SimConstants.TicksPerSecond;
            var damagePerTick = ToPerTickDamage(burn.DamagePerSecond, intervalTicks);
            foreach (var (victim, _) in victims)
            {
                _statuses.ApplyBurn(
                    victim,
                    attacker,
                    "abof:" + burn.AbilityId,
                    burn.AbilityId,
                    damagePerTick,
                    durationTicks,
                    intervalTicks);
            }
        }
    }

    /// <summary>
    /// mline straight-line spill (z002/z003): every same-lane enemy (other
    /// than the primary target) inside a spillRadius-wide corridor extending
    /// spillDistance behind the primary target takes full weapon spill damage.
    /// </summary>
    private void ApplyLineSpillAttack(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage)
    {
        if (attack.WeaponKind != "mline" ||
            (attack.SpillDistance <= 0 && attack.SpillRadius <= 0) ||
            attack.Targets.Count == 0)
        {
            return;
        }

        var dx = primaryTarget.X - attacker.X;
        var dy = primaryTarget.Y - attacker.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        double forwardX;
        double forwardY;
        if (length > 1e-9)
        {
            forwardX = dx / length;
            forwardY = dy / length;
        }
        else
        {
            forwardX = attacker.Owner == FactionId.Player ? 1.0 : -1.0;
            forwardY = 0.0;
        }

        var spillDistance = Math.Max(0.0, attack.SpillDistance);
        var spillRadius = Math.Max(0.0, attack.SpillRadius);
        var victims = new List<(UnitState Unit, double Along, double Perp, double DistanceSquared)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == attacker.Owner ||
                other.Lane != primaryTarget.Lane ||
                ReferenceEquals(other, primaryTarget) ||
                !attack.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var rx = other.X - primaryTarget.X;
            var ry = other.Y - primaryTarget.Y;
            var along = rx * forwardX + ry * forwardY;
            var perp = Math.Abs(rx * forwardY - ry * forwardX);
            if (along < -1e-9 || along > spillDistance + 1e-9 || perp > spillRadius + 1e-9)
            {
                continue;
            }

            victims.Add((other, along, perp, rx * rx + ry * ry));
        }

        victims.Sort((left, right) =>
        {
            var byAlong = left.Along.CompareTo(right.Along);
            return byAlong != 0
                ? byAlong
                : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
        });
        if (victims.Count > 0)
        {
            var lastVictim = victims[^1].Unit;
            RecordAbilityFx(AbilityFxKind.LineSpillBeam, attacker, lastVictim, attacker.X, attacker.Y, lastVictim.X, lastVictim.Y, spillRadius);
        }

        foreach (var (victim, _, _, _) in victims)
        {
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
                new HitFeedbackContext(UnitHitCategory.Splash));
        }
    }

    /// <summary>Aprg purge: strips positive buffs/shields and slows movement.</summary>
    private void ApplyPurge(UnitState attacker, UnitState target)
    {
        if (!target.IsAlive)
        {
            return;
        }

        _innerFireBuffs.Remove(target.InstanceId);
        _scrollArmorBuffs.Remove(target.InstanceId);
        target.HasteExpiresAt = 0;
        target.ShieldLevel = 0;
        target.ShieldArmorBonus = 0;
    }

    // ------------------------------------------------------------------
    // Grenade (A09D) and instant anti-air rockets (Apxf 0.01s rows).
    // ------------------------------------------------------------------

    private void TryGrenadeCast(UnitState caster, GrenadeRule rule)
    {
        var rangeSquared = rule.Range * rule.Range + 1e-9;
        UnitState? target = null;
        var bestDistanceSquared = double.PositiveInfinity;
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == caster.Owner ||
                other.Lane != caster.Lane ||
                IsHiddenFrom(caster, other) ||
                other.SpawnProtectionTicksRemaining > 0 ||
                (rule.ExcludeHeroes && other.Definition.IsHero) ||
                !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType))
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
                 target is not null &&
                 other.InstanceId < target.InstanceId))
            {
                target = other;
                bestDistanceSquared = distanceSquared;
            }
        }

        if (target is null)
        {
            return;
        }

        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        var travelTicks = Math.Max(
            1,
            (int)Math.Ceiling(bestDistanceSquared <= 0
                ? 0.0
                : Math.Sqrt(bestDistanceSquared) / rule.ProjectileSpeed * SimConstants.TicksPerSecond));
        _mechGrenades.Add(new PendingGrenade(
            caster,
            caster.Owner,
            caster.Lane,
            caster.X,
            caster.Y,
            target.X,
            target.Y,
            Tick,
            Tick + travelTicks,
            rule));
    }

    private void UpdateMechanicalProjectiles()
    {
        for (var index = 0; index < _mechGrenades.Count && Outcome == BattleOutcome.Ongoing;)
        {
            var grenade = _mechGrenades[index];
            if (grenade.ImpactTick > Tick)
            {
                index++;
                continue;
            }

            _mechGrenades.RemoveAt(index);
            ResolveGrenade(grenade);
        }
    }

    private void ResolveGrenade(PendingGrenade grenade)
    {
        var rule = grenade.Rule;
        RecordAbilityFx(AbilityFxKind.MechGrenadeBlast, grenade.Caster, null, grenade.FromX, grenade.FromY, grenade.X, grenade.Y, rule.Radius);
        var radiusSquared = rule.Radius * rule.Radius + 1e-9;
        var victims = new List<(UnitState Unit, double DistanceSquared)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == grenade.Owner ||
                other.Lane != grenade.Lane ||
                IsHiddenFrom(grenade.Caster, other) ||
                other.SpawnProtectionTicksRemaining > 0 ||
                (rule.ExcludeHeroes && other.Definition.IsHero) ||
                !RuleTargetsType(rule.TargetTypes, other.EffectiveTargetType))
            {
                continue;
            }

            var dx = other.X - grenade.X;
            var dy = other.Y - grenade.Y;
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
        foreach (var (victim, _) in victims)
        {
            ApplySpellDamage(grenade.Caster, victim, rule.Damage);
            if (!victim.IsAlive)
            {
                continue;
            }

            var seconds = victim.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
            var ticks = ScaleStatusDurationTicks(victim, ToTicks(seconds));
            ApplyMechanicalSlow(victim, 1.0 - rule.SlowFactor, 1.0 - rule.SlowFactor, ticks);
            var burned = Math.Min(victim.Mana, rule.ManaBurnCap);
            if (burned > 0 && victim.IsAlive)
            {
                victim.Mana -= burned;
                var burnDamage = burned *
                    _data.GetDamageMultiplier(AttackType.Chaos, victim.Definition.ArmorType) *
                    ArmorFactorFor(victim);
                DamageUnitWithFeedback(victim, burnDamage, grenade.Caster.Owner, grenade.Caster, new HitFeedbackContext(UnitHitCategory.Spell)
                {
                    Element = HitElementKind.Fire,
                });
            }
        }
    }

    /// <summary>
    /// Apxf instant strikes (no DataB, 0.01s duration): every cooldown, one
    /// random enemy of the rule's own target types within Radius takes DataA
    /// spell damage. The mechanical rockets (A09F / A0C4..A0C6) list only
    /// air, so they stay anti-air; the elf A0EE lists ground.
    /// </summary>
    private void UpdateAntiAirRockets(UnitState unit)
    {
        var rockets = unit.Definition.Abilities.AntiAirRockets;
        if (rockets.Count == 0)
        {
            return;
        }

        if (unit.AntiAirRocketCooldownTicks is null ||
            unit.AntiAirRocketCooldownTicks.Length != rockets.Count)
        {
            unit.AntiAirRocketCooldownTicks = new int[rockets.Count];
        }

        var cooldowns = unit.AntiAirRocketCooldownTicks;
        for (var index = 0; index < cooldowns.Length; index++)
        {
            if (cooldowns[index] > 0)
            {
                cooldowns[index]--;
            }
        }

        if (unit.StunTicksRemaining > 0 || unit.SpawnProtectionTicksRemaining > 0 ||
            IsElfIncapacitated(unit))
        {
            return;
        }

        for (var index = 0; index < rockets.Count; index++)
        {
            if (cooldowns[index] > 0)
            {
                continue;
            }

            var rocket = rockets[index];
            var radiusSquared = rocket.Radius * rocket.Radius + 1e-9;
            var candidates = new List<UnitState>();
            foreach (var other in _units)
            {
                if (!other.IsAlive ||
                    other.Owner == unit.Owner ||
                    other.Lane != unit.Lane ||
                    IsHiddenFrom(unit, other) ||
                    other.SpawnProtectionTicksRemaining > 0 ||
                    !RuleTargetsType(rocket.Targets, other.EffectiveTargetType))
                {
                    continue;
                }

                var dx = other.X - unit.X;
                var dy = other.Y - unit.Y;
                if (dx * dx + dy * dy <= radiusSquared)
                {
                    candidates.Add(other);
                }
            }

            if (candidates.Count == 0)
            {
                continue;
            }

            var victim = candidates[_rng.NextInt(0, candidates.Count - 1)];
            cooldowns[index] = ToTicks(rocket.CooldownSeconds);
            RecordAbilityFx(AbilityFxKind.AntiAirRocket, unit, victim, unit.X, unit.Y, victim.X, victim.Y, 45.0);
            ApplySpellDamage(unit, victim, rocket.Damage);
        }
    }

    // ------------------------------------------------------------------
    // Slows and attack / movement factors.
    // ------------------------------------------------------------------

    private static void ApplyMechanicalSlow(UnitState target, double moveFactor, double attackFactor, int ticks)
    {
        if (!target.IsAlive || ticks <= 0)
        {
            return;
        }

        if (target.SlowTicksRemaining <= 0)
        {
            target.SlowMoveSpeedFactor = 1.0;
            target.SlowAttackSpeedFactor = 1.0;
        }

        target.SlowMoveSpeedFactor = Math.Min(target.SlowMoveSpeedFactor, Math.Clamp(moveFactor, 0.05, 1.0));
        target.SlowAttackSpeedFactor = Math.Min(target.SlowAttackSpeedFactor, Math.Clamp(attackFactor, 0.05, 1.0));
        target.SlowTicksRemaining = Math.Max(target.SlowTicksRemaining, ticks);
    }

    private (double Move, double Attack) EnemySlowAuraFactors(UnitState target)
    {
        if (!_slice.IsProduction)
        {
            return (1.0, 1.0);
        }

        var move = 1.0;
        var attack = 1.0;
        foreach (var source in _units)
        {
            if (!source.IsAlive ||
                source.Owner == target.Owner ||
                source.Lane != target.Lane)
            {
                continue;
            }

            if (source.Definition.Abilities.EnemySlowAura is not { } aura ||
                !RuleTargetsType(aura.Targets, target.EffectiveTargetType))
            {
                continue;
            }

            var dx = target.X - source.X;
            var dy = target.Y - source.Y;
            if (dx * dx + dy * dy > aura.Radius * aura.Radius + 1e-9)
            {
                continue;
            }

            move = Math.Min(move, aura.MoveSpeedFactor);
            attack = Math.Min(attack, aura.AttackSpeedFactor);
        }

        return (move, attack);
    }

    private double MechanicalMovementFactor(UnitState unit)
    {
        var timed = unit.SlowTicksRemaining > 0 ? unit.SlowMoveSpeedFactor : 1.0;
        var (auraMove, _) = EnemySlowAuraFactors(unit);
        var (wardMove, _) = OrcWardSlowFactors(unit);
        var (orbMove, _) = NorthOrbSlowFactors(unit);
        return timed * auraMove * wardMove * orbMove;
    }

    private double MechanicalAttackSlowFactor(UnitState unit)
    {
        var timed = unit.SlowTicksRemaining > 0 ? unit.SlowAttackSpeedFactor : 1.0;
        var (_, auraAttack) = EnemySlowAuraFactors(unit);
        var (_, wardAttack) = OrcWardSlowFactors(unit);
        var (_, orbAttack) = NorthOrbSlowFactors(unit);
        return timed * auraAttack * wardAttack * orbAttack;
    }

    private double MechanicalHasteBonus(UnitState unit)
    {
        var bonus = unit.MechAttackSpeedBonus;
        if (unit.Definition.Abilities.StimPack is { } stim)
        {
            var stimBonus = Math.Min(stim.MaxBonus, unit.StimPackStacks * stim.PerStackBonus);
            bonus += stimBonus;
        }

        var faction = GetFaction(unit.Owner);
        if (faction.MechOverclockExpiresAtTick > Tick)
        {
            bonus += faction.MechOverclockBonus;
        }

        return bonus;
    }

    public double GetMechanicalHasteBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0.0 : MechanicalHasteBonus(unit);
    }

    public double GetMechOverclockRemainingSeconds(FactionId faction)
    {
        var state = GetFaction(faction);
        return state.MechOverclockExpiresAtTick > Tick
            ? (state.MechOverclockExpiresAtTick - Tick) * SimConstants.SecondsPerTick
            : 0.0;
    }
}
