using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

public sealed partial class BattleSimulation
{
    private sealed class InnerFireState
    {
        public int ArmorBonus { get; init; }
        public double HpRegenPerSecond { get; init; }
        public long ExpiresAtTick { get; set; }
    }

    private sealed class ScrollArmorState
    {
        public double ArmorBonus { get; init; }
        public long ExpiresAtTick { get; set; }
    }

    private sealed record FallenUnit(
        FactionId Owner,
        UnitDefinition Definition,
        BattleLane Lane,
        double X,
        double Y,
        long FallenAtTick);

    private readonly Dictionary<long, InnerFireState> _innerFireBuffs = new();
    private readonly Dictionary<long, ScrollArmorState> _scrollArmorBuffs = new();
    private readonly List<FallenUnit> _fallenUnits = new();
    private readonly Dictionary<long, double> _rangedDamageAuras = new();
    private readonly Dictionary<long, double> _manaRegenAuras = new();
    private readonly Dictionary<long, double> _attackSpeedAuras = new();

    private double ProductionArmorBonus(UnitState target)
    {
        var innerFire = _innerFireBuffs.TryGetValue(target.InstanceId, out var buff) && Tick <= buff.ExpiresAtTick
            ? buff.ArmorBonus
            : 0.0;
        var scrollArmor = _scrollArmorBuffs.TryGetValue(target.InstanceId, out var scroll) &&
                          Tick <= scroll.ExpiresAtTick
            ? scroll.ArmorBonus
            : 0.0;
        // Item AHad armor aura for friendly units; the matching structure
        // coverage is applied where building weapon damage is evaluated.
        return innerFire + scrollArmor + GetExplosiveStaffArmorBonus(target.Owner);
    }

    /// <summary>
    /// I005/A02G grants +8 armor under BuffID B01C for 30 seconds. A repeat
    /// cast refreshes the same buff (latest expiry wins) instead of stacking
    /// the armor bonus; distinct sources such as Inner Fire still add.
    /// </summary>
    private void ApplyHealingScrollArmor(UnitState target, long expiresAtTick)
    {
        if (_scrollArmorBuffs.TryGetValue(target.InstanceId, out var existing))
        {
            existing.ExpiresAtTick = Math.Max(existing.ExpiresAtTick, expiresAtTick);
            return;
        }

        _scrollArmorBuffs[target.InstanceId] = new ScrollArmorState
        {
            ArmorBonus = HealingScrollArmorBonus,
            ExpiresAtTick = expiresAtTick,
        };
    }

    private double ProductionHpRegenBonus(UnitState target) =>
        _innerFireBuffs.TryGetValue(target.InstanceId, out var buff) && Tick <= buff.ExpiresAtTick
            ? buff.HpRegenPerSecond
            : 0.0;

    /// <summary>
    /// Compact construction entry for h012, which is absent from the canonical
    /// 17-building action list. It uses a real player slot and the ordinary
    /// cost/tech/placement/construction/attack pipeline, choosing the first
    /// free slot for callers that do not supply coordinates. The Godot shop
    /// instead routes h012 through the normal free-placement map flow and
    /// TryPlayerPlace(h012, x, y). This access path is an explicit
    /// convenience entry.
    /// </summary>
    public bool TryPlayerBuildTreasuryVault(out string message)
    {
        if (!_slice.IsProduction)
        {
            message = "当前规则没有财宝箱。";
            return false;
        }

        var definition = _data.GetBuilding("h012");
        if (!TryStartBuilding(Player, definition, out message))
        {
            return false;
        }

        message = "开始建造财宝箱：落点为本方第一个空闲建筑位；1秒后完工并计入收入倍率，被毁即移除。";
        return true;
    }

    private double ProductionOutgoingDamageMultiplier(UnitState attacker)
    {
        var aura = _rangedDamageAuras.TryGetValue(attacker.InstanceId, out var bonus) ? bonus : 0.0;
        var faction = GetFaction(attacker.Owner);
        // Adopted value: native Aakb buff semantics are additive across the
        // distinct I003 drum, I008 double and I007 quad sources. The old
        // A0BR ranged aura remains multiplicative with this item group.
        var itemBonus = faction.HasItemAura("I003") ? AttackDrumDamageBonus : 0.0;
        if (faction.DoubleAttackExpiresAtTick > Tick)
        {
            itemBonus += DoubleAttackBonus;
        }

        if (faction.QuadAttackExpiresAtTick > Tick)
        {
            itemBonus += QuadAttackBonus;
        }

        return (1.0 + aura) * (1.0 + itemBonus);
    }

    // audited from raw Aasl: Area1=600, DataA1=-.6, BuffID Basl. Both h036
    // aliases A028 and A029 use that same aura and buff group, so strongest
    // single slow (factor 0.4) is applied rather than stacking them.
    public const double EternalGuardSlowRadius = 600;
    public const double EternalGuardMoveSpeedFactor = 0.4;

    /// <summary>
    /// A finished h036 emits its enemy-only slow aura across nearby units.
    /// The compact arena applies it by Euclidean distance to the structure
    /// center, including air and both lane rows (the audited target list is
    /// air,ground,enemy,vuln,invu). It changes movement only; Aasl exposes no
    /// attack-speed field. Multiple guardians and A028/A029 do not stack.
    /// </summary>
    public double GetProductionMoveSpeedFactor(long unitInstanceId)
    {
        if (!_slice.IsProduction)
        {
            return 1.0;
        }

        var unit = _units.FirstOrDefault(candidate => candidate.IsAlive && candidate.InstanceId == unitInstanceId);
        return unit is null ? 1.0 : ProductionMoveSpeedFactor(unit);
    }

    private double ProductionMoveSpeedFactor(UnitState unit)
    {
        if (!_slice.IsProduction)
        {
            return 1.0;
        }

        var opposing = GetFaction(OpponentOf(unit.Owner));
        foreach (var building in opposing.Slots)
        {
            if (building is not { IsUnderConstruction: false, IsDestroyed: false } ||
                building.Definition.Id != "h036")
            {
                continue;
            }

            var dx = unit.X - building.CenterX;
            var dy = unit.Y - building.CenterY;
            if (dx * dx + dy * dy <= EternalGuardSlowRadius * EternalGuardSlowRadius + 1e-9)
            {
                return EternalGuardMoveSpeedFactor;
            }
        }

        return 1.0;
    }

    public double GetProductionArmorBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0.0 : ProductionArmorBonus(unit);
    }

    public double GetProductionHpRegenBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0.0 : ProductionHpRegenBonus(unit);
    }

    public double GetProductionAttackSpeedBonus(long unitInstanceId) =>
        _attackSpeedAuras.TryGetValue(unitInstanceId, out var bonus) ? bonus : 0.0;

    public double GetProductionOutgoingDamageMultiplier(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 1.0 : ProductionOutgoingDamageMultiplier(unit);
    }

    public double GetProductionManaRegenBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0.0 : ProductionManaRegenBonus(unit);
    }

    private void RecomputeProductionAuras()
    {
        _rangedDamageAuras.Clear();
        _manaRegenAuras.Clear();
        _attackSpeedAuras.Clear();
        if (!_slice.IsProduction)
        {
            return;
        }

        var production = _slice.ProductionRules!;
        foreach (var faction in new[] { Player, Enemy })
        {
            foreach (var building in faction.Slots)
            {
                if (building is not { IsUnderConstruction: false } ||
                    building.Definition.Id != "h010" ||
                    production.HornAttackSpeedBonus <= 0)
                {
                    continue;
                }

                const double hornRadius = 900.0;
                var radiusSquared = hornRadius * hornRadius;
                foreach (var recipient in _units)
                {
                    if (!recipient.IsAlive || recipient.Owner != faction.Id)
                    {
                        continue;
                    }

                    var dx = recipient.X - building.CenterX;
                    var dy = recipient.Y - building.CenterY;
                    if (dx * dx + dy * dy <= radiusSquared + 1e-9)
                    {
                        _attackSpeedAuras[recipient.InstanceId] = _attackSpeedAuras.TryGetValue(
                            recipient.InstanceId, out var existing)
                            ? Math.Max(existing, production.HornAttackSpeedBonus)
                            : production.HornAttackSpeedBonus;
                    }
                }
            }
        }

        foreach (var source in _units)
        {
            if (!source.IsAlive)
            {
                continue;
            }

            if (source.Definition.ProductionAbilities.RangedDamageAura is { } damageAura)
            {
                var radiusSquared = damageAura.Radius * damageAura.Radius;
                foreach (var recipient in _units)
                {
                    if (!recipient.IsAlive || recipient.Owner != source.Owner ||
                        recipient.Lane != source.Lane || !IsRangedUnit(recipient.Definition))
                    {
                        continue;
                    }

                    var dx = recipient.X - source.X;
                    var dy = recipient.Y - source.Y;
                    if (dx * dx + dy * dy > radiusSquared + 1e-9)
                    {
                        continue;
                    }

                    _rangedDamageAuras[recipient.InstanceId] = _rangedDamageAuras.TryGetValue(
                        recipient.InstanceId, out var existing)
                        ? Math.Max(existing, damageAura.BonusFraction)
                        : damageAura.BonusFraction;
                }
            }

            if (source.Definition.ProductionAbilities.ManaRegenAura is { } manaAura)
            {
                var radiusSquared = manaAura.Radius * manaAura.Radius;
                foreach (var recipient in _units)
                {
                    if (!recipient.IsAlive || recipient.Owner != source.Owner ||
                        recipient.Lane != source.Lane || recipient.Definition.ManaMax <= 0)
                    {
                        continue;
                    }

                    var dx = recipient.X - source.X;
                    var dy = recipient.Y - source.Y;
                    if (dx * dx + dy * dy > radiusSquared + 1e-9)
                    {
                        continue;
                    }

                    _manaRegenAuras[recipient.InstanceId] = _manaRegenAuras.TryGetValue(
                        recipient.InstanceId, out var existing)
                        ? Math.Max(existing, manaAura.ManaPerSecond)
                        : manaAura.ManaPerSecond;
                }
            }
        }
    }

    private static bool IsRangedUnit(UnitDefinition definition) =>
        definition.PrimaryAttack.Range > 128.0;

    private double ProductionManaRegenBonus(UnitState unit) =>
        _manaRegenAuras.TryGetValue(unit.InstanceId, out var bonus) ? bonus : 0.0;

    private double ProductionManaRegenPerSecond(UnitState unit)
    {
        var manaRuneFactor = GetFaction(unit.Owner).HasItemAura("I00E")
            ? 1.0 + ManaRuneRegenBonus
            : 1.0;
        return unit.Definition.ManaRegenPerSecond * manaRuneFactor + ProductionManaRegenBonus(unit);
    }

    private void UpdateProductionAbilities()
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        foreach (var key in _innerFireBuffs
                     .Where(pair => Tick > pair.Value.ExpiresAtTick ||
                                    !_units.Any(unit => unit.InstanceId == pair.Key && unit.IsAlive))
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            _innerFireBuffs.Remove(key);
        }

        foreach (var key in _scrollArmorBuffs
                     .Where(pair => Tick > pair.Value.ExpiresAtTick ||
                                    !_units.Any(unit => unit.InstanceId == pair.Key && unit.IsAlive))
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            _scrollArmorBuffs.Remove(key);
        }

        foreach (var unit in _units.ToArray())
        {
            if (!unit.IsAlive || Outcome != BattleOutcome.Ongoing ||
                unit.StunTicksRemaining > 0 || unit.AbilityCooldownTicksRemaining > 0)
            {
                continue;
            }

            var abilities = unit.Definition.ProductionAbilities;
            if (abilities.AutoHeal is { } heal)
            {
                TryAutoHeal(unit, heal);
            }
            else if (abilities.Resurrect is { } resurrect)
            {
                TryResurrect(unit, resurrect);
            }
            else if (abilities.MagicBurst is { } burst)
            {
                TryMagicBurst(unit, burst);
            }

            if (unit.AbilityCooldownTicksRemaining > 0)
            {
                continue;
            }

            if (abilities.InnerFire is { } innerFire)
            {
                TryInnerFire(unit, innerFire);
            }
        }
    }

    private void TryAutoHeal(UnitState caster, AutoHealRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        UnitState? best = null;
        var bestFraction = 1.0;
        var rangeSquared = rule.Range * rule.Range;
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane ||
                ally.HealthFraction >= bestFraction - 1e-9)
            {
                continue;
            }

            var dx = ally.X - caster.X;
            var dy = ally.Y - caster.Y;
            if (dx * dx + dy * dy <= rangeSquared + 1e-9)
            {
                best = ally;
                bestFraction = ally.HealthFraction;
            }
        }

        if (best is null)
        {
            return;
        }

        best.Hp = Math.Min(best.MaxHp, best.Hp + rule.HealAmount);
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
    }

    private void TryInnerFire(UnitState caster, InnerFireRule rule)
    {
        var rangeSquared = rule.Range * rule.Range;
        UnitState? best = null;
        var bestPriority = int.MaxValue;
        foreach (var ally in _units)
        {
            if (!ally.IsAlive || ally.Owner != caster.Owner || ally.Lane != caster.Lane)
            {
                continue;
            }

            var dx = ally.X - caster.X;
            var dy = ally.Y - caster.Y;
            if (dx * dx + dy * dy > rangeSquared + 1e-9)
            {
                continue;
            }

            _innerFireBuffs.TryGetValue(ally.InstanceId, out var active);
            var isActive = active is not null && Tick <= active.ExpiresAtTick;
            if (isActive && active!.ArmorBonus >= rule.ArmorBonus)
            {
                continue;
            }

            var priority = isActive ? 1 : 0;
            if (priority < bestPriority ||
                (priority == bestPriority && best is not null && ally.InstanceId < best.InstanceId))
            {
                best = ally;
                bestPriority = priority;
            }
        }

        if (best is null)
        {
            return;
        }

        _innerFireBuffs[best.InstanceId] = new InnerFireState
        {
            ArmorBonus = rule.ArmorBonus,
            HpRegenPerSecond = rule.HpRegenPerSecond,
            ExpiresAtTick = Tick + ToTicks(rule.DurationSeconds),
        };
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
    }

    private void TryResurrect(UnitState caster, ResurrectRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var bestIndex = -1;
        var bestDistanceSquared = rule.Area * rule.Area + 1e-9;
        // Expired corpses are removed after roughly two minutes; living
        // legendary units are never added to the fallen list at all.
        _fallenUnits.RemoveAll(fallen => Tick - fallen.FallenAtTick > 3600);
        for (var index = 0; index < _fallenUnits.Count; index++)
        {
            var fallen = _fallenUnits[index];
            if (fallen.Owner != caster.Owner)
            {
                continue;
            }

            var dx = fallen.X - caster.X;
            var dy = fallen.Y - caster.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                bestIndex = index;
            }
        }

        if (bestIndex < 0)
        {
            return;
        }

        var fallenUnit = _fallenUnits[bestIndex];
        _fallenUnits.RemoveAt(bestIndex);
        _nextUnitInstanceId++;
        var revived = new UnitState(
            _nextUnitInstanceId,
            caster.Owner,
            fallenUnit.Definition,
            fallenUnit.Lane,
            fallenUnit.X,
            fallenUnit.Y)
        {
            Mana = Math.Min(fallenUnit.Definition.ManaMax, fallenUnit.Definition.ManaStart),
        };
        _units.Add(revived);
        GetFaction(caster.Owner).UnitsRevived++;
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
    }

    private void TryMagicBurst(UnitState caster, MagicBurstRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var radiusSquared = rule.Radius * rule.Radius;
        var victims = new List<UnitState>();
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == caster.Owner || other.Lane != caster.Lane)
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            if (dx * dx + dy * dy <= radiusSquared + 1e-9)
            {
                victims.Add(other);
            }
        }

        if (victims.Count == 0)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        foreach (var victim in victims)
        {
            if (victim.IsAlive)
            {
                ApplySpellDamage(caster, victim, rule.Damage);
            }
        }
    }

    private void ApplyProductionCleave(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage)
    {
        var cleave = attacker.Definition.ProductionAbilities.Cleave;
        if (cleave is null)
        {
            return;
        }

        var radiusSquared = cleave.Radius * cleave.Radius;
        var victims = _units
            .Where(other => other.IsAlive && !ReferenceEquals(other, primaryTarget) &&
                            other.Owner != attacker.Owner && other.Lane == primaryTarget.Lane &&
                            other.Definition.TargetType == "ground")
            .Select(other => (Unit: other, Dx: other.X - primaryTarget.X, Dy: other.Y - primaryTarget.Y))
            .Where(item => item.Dx * item.Dx + item.Dy * item.Dy <= radiusSquared + 1e-9)
            .OrderBy(item => item.Dx * item.Dx + item.Dy * item.Dy)
            .ThenBy(item => item.Unit.InstanceId)
            .ToList();
        foreach (var (victim, _, _) in victims)
        {
            var multiplier = _data.GetDamageMultiplier(attack.Type, victim.Definition.ArmorType);
            var armorFactor = ArmorFactorFor(victim);
            var defenseFactor = AbilityRules.DefenseWeaponFactor(
                victim.Definition.Abilities.Defense,
                attack.Type);
            DamageUnit(
                victim,
                ApplyWeaponFlatDamageRule(
                    victim,
                    rawDamage * cleave.Fraction * defenseFactor * multiplier * armorFactor),
                attacker);
        }
    }

    private void RecordFallenHuman(UnitState target)
    {
        if (!_slice.IsProduction || target.Definition.AbilityIds.Contains("A07H", StringComparer.Ordinal))
        {
            return;
        }

        _fallenUnits.Add(new FallenUnit(
            target.Owner,
            target.Definition,
            target.Lane,
            target.X,
            target.Y,
            Tick));
    }

    private void ApplyForkedLightning(UnitState attacker, OnAttackSpellRule spell)
    {
        var maxTargets = Math.Max(1, spell.MaxTargets ?? 1);
        var radius = Math.Max(1.0, spell.Range ?? 0.0);
        var radiusSquared = radius * radius;
        var victims = _units
            .Where(other => other.IsAlive && other.Owner != attacker.Owner &&
                            other.Lane == attacker.Lane &&
                            (spell.Targets.Contains(other.Definition.TargetType, StringComparer.OrdinalIgnoreCase) ||
                             (spell.Targets.Contains("ground", StringComparer.OrdinalIgnoreCase) &&
                              spell.Targets.Contains("air", StringComparer.OrdinalIgnoreCase) &&
                              other.Definition.TargetType is "ground" or "air")))
            .Select(other => (Unit: other, Dx: other.X - attacker.X, Dy: other.Y - attacker.Y))
            .Where(item => item.Dx * item.Dx + item.Dy * item.Dy <= radiusSquared + 1e-9)
            .OrderBy(item => item.Dx * item.Dx + item.Dy * item.Dy)
            .ThenBy(item => item.Unit.InstanceId)
            .Take(maxTargets)
            .Select(item => item.Unit)
            .ToArray();
        foreach (var victim in victims)
        {
            if (victim.IsAlive)
            {
                ApplySpellDamage(attacker, victim, spell.Damage);
            }
        }
    }

    private int AttackCooldownTicksFor(UnitState unit, double baseCooldownSeconds)
    {
        var haste = _attackSpeedAuras.TryGetValue(unit.InstanceId, out var bonus) ? bonus : 0.0;
        if (GetFaction(unit.Owner).HasItemAura("I00A"))
        {
            haste += ItemSpeedHornAttackSpeedBonus;
        }
        return ToTicks(baseCooldownSeconds / (1.0 + haste));
    }

    private void UpdateProductionStructures()
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        foreach (var faction in new[] { Player, Enemy })
        {
            foreach (var building in faction.Slots)
            {
                if (building is null || building.IsDestroyed || Outcome != BattleOutcome.Ongoing)
                {
                    continue;
                }

                var combat = _slice.ProductionRules!.BuildingCombat[building.Definition.Id];
                var repairPerSecond = faction.RepairSongStacks * RepairSongHealingPerSecond;
                var baseRegen = building.IsUnderConstruction ? 0.0 : combat.HpRegenPerSecond;
                var totalRegen = baseRegen + repairPerSecond;
                if (totalRegen > 0 && building.Hp < building.MaxHp)
                {
                    building.Hp = Math.Min(
                        building.MaxHp,
                        building.Hp + totalRegen * SimConstants.SecondsPerTick);
                }

                if (building.IsUnderConstruction)
                {
                    continue;
                }

                if (building.AttackCooldownTicksRemaining > 0)
                {
                    building.AttackCooldownTicksRemaining--;
                }

                if (building.AttackCooldownTicksRemaining > 0)
                {
                    continue;
                }

                if (building.Definition.Id == "h008")
                {
                    FireGuardTower(building);
                }
                else if (building.Definition.Id == "h001")
                {
                    FireRemoteCannon(building);
                }
                else if (building.Definition.Id == NuclearLauncherBuildingId)
                {
                    FireNuclearLauncher(building);
                }
            }
        }
    }

    // Building damage stays as the shared destruction/bounty path for
    // non-unit effects (nuclear strikes). Normal units never select enemy
    // buildings: they only fight enemy units and the enemy castle.
    private void DamageProductionBuilding(BuildingState building, double damage, FactionId attackerOwner)
    {
        if (building.IsDestroyed || !double.IsFinite(damage) || damage <= 0)
        {
            return;
        }

        building.Hp -= damage;
        if (building.Hp > 0)
        {
            return;
        }

        building.Hp = 0;
        building.IsDestroyed = true;
        var owner = GetFaction(building.Owner);
        var attacker = GetFaction(attackerOwner);
        var bounty = _slice.ProductionRules!.BuildingCombat[building.Definition.Id].BountyGold;
        owner.BuildingsLost++;
        attacker.BuildingsDestroyed++;
        attacker.BountyGoldEarned += bounty;
        attacker.Gold += bounty;
        // Destroying a building removes its registered income coefficient
        // (including all predecessor gold) from the live total. No lumber
        // refund or death refund is issued for the building.
        if (owner.SlotsMutable[building.SlotIndex] == building)
        {
            owner.SlotsMutable[building.SlotIndex] = null;
        }
    }

    private void FireGuardTower(BuildingState tower)
    {
        var rules = _slice.ProductionRules!;
        var targets = _units
            .Where(unit => unit.IsAlive && unit.Owner != tower.Owner && unit.Lane == tower.Lane &&
                           Math.Abs(unit.X - tower.CenterX) <= rules.GuardTowerRange + 1e-9)
            .OrderBy(unit => Math.Abs(unit.X - tower.CenterX))
            .ThenBy(unit => unit.InstanceId)
            .Take(rules.GuardTowerTargets)
            .ToArray();
        if (targets.Length == 0)
        {
            return;
        }

        // Guard tower h008: chaos 1×36+44 every 1.5s, range 600,
        // up to 3 targets (A015 DataC1=3 wins over the card's round figure 5).
        tower.AttackCooldownTicksRemaining = ToTicks(1.5);
        foreach (var target in targets)
        {
            if (!target.IsAlive)
            {
                continue;
            }

            var raw = _rng.NextInt(1, 36) + 44;
            var scaled = raw * _data.GetDamageMultiplier(AttackType.Chaos, target.Definition.ArmorType) *
                         ArmorFactorFor(target);
            DamageUnit(target, ApplyWeaponFlatDamageRule(target, scaled), tower.Owner);
        }
    }

    private void FireRemoteCannon(BuildingState cannon)
    {
        var rules = _slice.ProductionRules!;
        var enemyFaction = GetFaction(OpponentOf(cannon.Owner));
        if (enemyFaction.CastleHp <= 0)
        {
            return;
        }

        // h001 is an artillery building aimed across the whole map at the
        // enemy position. In this compressed arena its deterministic impact is
        // the enemy castle front; every 12s it rolls 1×131+399 siege damage
        // and the F60/H150/Q320 ground splash (1 / 0.5 / 0.2).
        cannon.AttackCooldownTicksRemaining = ToTicks(rules.RemoteCannonCooldownSeconds);
        var raw = _rng.NextInt(1, 131) + 399;
        var impactX = cannon.Owner == FactionId.Player
            ? BattleGeometry.EnemyCastleFrontX
            : BattleGeometry.PlayerCastleFrontX;
        const double impactY = (BattleGeometry.TopLaneCenterY + BattleGeometry.BottomLaneCenterY) * 0.5;

        foreach (var target in _units.ToArray())
        {
            if (!target.IsAlive || target.Owner == cannon.Owner || target.Definition.TargetType != "ground")
            {
                continue;
            }

            var dx = target.X - impactX;
            var dy = target.Y - impactY;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            var factor = distance <= 60.0 ? 1.0 : distance <= 150.0 ? 0.5 : distance <= rules.RemoteCannonRadius ? 0.2 : 0.0;
            if (factor <= 0)
            {
                continue;
            }

            var scaled = raw * factor * _data.GetDamageMultiplier(AttackType.Siege, target.Definition.ArmorType) *
                         ArmorFactorFor(target);
            DamageUnit(target, ApplyWeaponFlatDamageRule(target, scaled), cannon.Owner);
        }

        var castleDamage = raw * _data.GetDamageMultiplier(AttackType.Siege, _slice.Castle.ArmorType) *
                           ArmorFormula.DamageFactor(_slice.Castle.Armor);
        enemyFaction.CastleHp = Math.Max(0.0, enemyFaction.CastleHp - castleDamage);
        if (enemyFaction.CastleHp <= 0)
        {
            Outcome = cannon.Owner == FactionId.Player ? BattleOutcome.PlayerWin : BattleOutcome.EnemyWin;
        }
    }
}
