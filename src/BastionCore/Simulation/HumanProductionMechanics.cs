using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

public sealed partial class BattleSimulation
{
    private sealed class InnerFireState
    {
        public int ArmorBonus { get; init; }
        public double HpRegenPerSecond { get; init; }
        public double BonusDamageFactor { get; init; }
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
        long FallenAtTick,
        int? InheritedTechTier = null);

    private readonly Dictionary<long, InnerFireState> _innerFireBuffs = new();
    private readonly Dictionary<long, ScrollArmorState> _scrollArmorBuffs = new();
    private readonly List<FallenUnit> _fallenUnits = new();
    private readonly Dictionary<long, double> _rangedDamageAuras = new();
    public const double HornPulseRadius = 500;
    public const int HornBuffSeconds = 60;
    public const int HornManaCost = 7;
    public const int HornMaxMana = 10;
    private const int BlessingHp = 100;
    private const double BurstManaSuppressionSeconds = 11.9;
    private const double CannonMissileSpeed = 20000; // h001 cannon shell travel speed
    public readonly record struct CannonShot(FactionId Owner, double OriginX, double OriginY,
        double X, double Y, int RawDamage, long FiredAt, long ImpactAt, BuildingState? SourceBuilding = null);

    private readonly List<CannonShot> _cannonShots = new();
    public IReadOnlyList<CannonShot> CannonShots => _cannonShots;

    private double ProductionArmorBonus(UnitState target)
    {
        var innerFire = _innerFireBuffs.TryGetValue(target.InstanceId, out var buff) && Tick < buff.ExpiresAtTick
            ? buff.ArmorBonus
            : 0.0;
        var scrollArmor = _scrollArmorBuffs.TryGetValue(target.InstanceId, out var scroll) &&
                          Tick <= scroll.ExpiresAtTick
            ? scroll.ArmorBonus
            : 0.0;
        // Item AHad armor aura for friendly units; the matching structure
        // coverage is applied where building weapon damage is evaluated.
        return innerFire + scrollArmor + NorthFrostArmorArmorBonus(target) +
               GetExplosiveStaffArmorBonus(target.Owner, target.X, target.Y);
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
        _innerFireBuffs.TryGetValue(target.InstanceId, out var buff) && Tick < buff.ExpiresAtTick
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
        if (_playerSlice.ProductionRules?.BuildingCombat.ContainsKey("h012") != true)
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

        var fireBonus = _innerFireBuffs.TryGetValue(attacker.InstanceId, out var fire) &&
                        Tick < fire.ExpiresAtTick
            ? fire.BonusDamageFactor
            : 0.0;
        return (1.0 + aura) * (1.0 + itemBonus) * (1.0 + fireBonus) * NorthOutgoingDamageFactor(attacker);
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

        var factor = 1.0;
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
                factor = EternalGuardMoveSpeedFactor;
                break;
            }
        }

        var hornMove = 1.0 + HornMoveSpeed(unit);
        return factor * hornMove * MechanicalMovementFactor(unit) *
               ChaosMoveSpeedFactor(unit) * UndeadMoveSpeedFactor(unit) * FallenMoveSpeedFactor(unit);
    }

    public double GetProductionArmorBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null
            ? 0.0
            : ProductionArmorBonus(unit) + unit.MechArmorBonus + unit.ShieldArmorBonus;
    }

    public double GetProductionHpRegenBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0.0 : ProductionHpRegenBonus(unit);
    }

    public double GetProductionAttackSpeedBonus(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0 : HornHaste(unit) + MechanicalHasteBonus(unit) + BerserkHaste(unit);
    }

    private double HornHaste(UnitState unit) =>
        unit.HasteExpiresAt > Tick ? SliceOf(unit.Owner).ProductionRules!.HornAttackSpeedBonus : 0.0;

    private double HornMoveSpeed(UnitState unit) =>
        unit.HasteExpiresAt > Tick ? SliceOf(unit.Owner).ProductionRules!.HornMoveSpeedBonus : 0.0;

    private void UpdateHorn(BuildingState horn)
    {
        var regen = (GetFaction(horn.Owner).HasItemAura("I00E") ? 1.0 + ManaRuneRegenBonus : 1.0) *
                    (1.0 + MechanicalBuildingManaRegenBonus(horn));
        horn.Mana = Math.Min(HornMaxMana, horn.Mana + regen * SimConstants.SecondsPerTick);
        if (horn.Mana + 1e-9 < HornManaCost || horn.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var affected = 0;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner != horn.Owner || !unit.Definition.IsSapper)
            {
                continue;
            }

            var dx = unit.X - horn.CenterX;
            var dy = unit.Y - horn.CenterY;
            if (dx * dx + dy * dy <= HornPulseRadius * HornPulseRadius)
            {
                unit.HasteExpiresAt = Tick + ToTicks(HornBuffSeconds);
                affected++;
            }
        }

        if (affected > 0)
        {
            horn.Mana = Math.Max(0, horn.Mana - HornManaCost);
            horn.AttackCooldownTicksRemaining = ToTicks(1);
            horn.FunctionalTriggerCount++;
            horn.FunctionalUnitsAffected += affected;
            horn.LastFunctionalTriggerTick = Tick;
            RecordFactionAbilityFx(
                AbilityFxKind.ChaosRoar,
                horn.Owner,
                horn.CenterX,
                horn.CenterY,
                horn.CenterX,
                horn.CenterY,
                HornPulseRadius);
        }
    }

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
        if (!_slice.IsProduction)
        {
            return;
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
                        recipient.Lane != source.Lane ||
                        !(damageAura.AffectsRanged && IsRangedUnit(recipient.Definition)) &&
                        !(damageAura.AffectsMelee && !IsRangedUnit(recipient.Definition)))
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
        }
    }

    private static bool IsRangedUnit(UnitDefinition definition) =>
        definition.PrimaryAttack.Range > 128.0;

    private double ProductionManaRegenBonus(UnitState unit)
    {
        if (Tick < unit.ManaBonusRestoredAt)
        {
            return 0.0;
        }

        // Self-only AHab rows add a flat amount; friendly-area rows (A042)
        // apply the strongest fraction of the recipient's own regen inside
        // the source's radius (same owner and lane, source included).
        var flat = unit.Definition.ProductionAbilities.ManaRegenAura?.ManaPerSecond ?? 0.0;
        var fraction = 0.0;
        foreach (var source in _units)
        {
            if (!source.IsAlive || source.Owner != unit.Owner || source.Lane != unit.Lane)
            {
                continue;
            }

            if (source.Definition.ProductionAbilities.ManaRegenAura is not
                { Radius: > 0, RegenBonusFraction: > 0 } areaAura)
            {
                continue;
            }

            var dx = unit.X - source.X;
            var dy = unit.Y - source.Y;
            if (dx * dx + dy * dy > areaAura.Radius * areaAura.Radius + 1e-9)
            {
                continue;
            }

            fraction = Math.Max(fraction, areaAura.RegenBonusFraction);
        }

        return flat + fraction * unit.Definition.ManaRegenPerSecond;
    }

    private double ProductionManaRegenPerSecond(UnitState unit) =>
        unit.Definition.ManaRegenPerSecond + ProductionManaRegenBonus(unit);

    private void UpdateProductionAbilities()
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        UpdateElfAbilities();
        UpdateNagaAbilities();
        UpdateChaosAbilities();
        UpdateUndeadAbilities();
        UpdateFallenAbilities();

        foreach (var key in _innerFireBuffs
                     .Where(pair => Tick >= pair.Value.ExpiresAtTick ||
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

        PruneFrostArmorBuffs();
        _fallenUnits.RemoveAll(fallen => Tick - fallen.FallenAtTick > 3600);
        // Resurrections append to the live list. Process the existing casters once.
        var casterCount = _units.Count;
        for (var index = 0; index < casterCount; index++)
        {
            var unit = _units[index];
            if (!unit.IsAlive || Outcome != BattleOutcome.Ongoing)
            {
                continue;
            }

            // Anti-air rockets run on their own per-rocket cooldowns even when
            // the shared weapon ability cooldown is busy.
            UpdateAntiAirRockets(unit);

            if (unit.StunTicksRemaining > 0 || unit.SpawnProtectionTicksRemaining > 0 ||
                unit.AbilityCooldownTicksRemaining > 0)
            {
                continue;
            }

            var abilities = unit.Definition.ProductionAbilities;
            if (unit.Definition.Abilities.WindWalk is { } windWalk)
            {
                TryWindWalk(unit, windWalk);
            }

            if (unit.Definition.Abilities.Grounding is { } grounding)
            {
                TryGroundingCast(unit, grounding);
            }

            if (abilities.ScriptedCast is { } scriptedCast)
            {
                TryScriptedCast(unit, scriptedCast);
            }

            if (abilities.WardCast is { } wardCast)
            {
                TryWardCast(unit, wardCast);
            }

            if (abilities.Grenade is { } grenade)
            {
                TryGrenadeCast(unit, grenade);
            }

            if (abilities.FrostArmor is { } frostArmor)
            {
                TryFrostArmorCast(unit, frostArmor);
            }

            if (abilities.AutoHeal is { } heal)
            {
                TryAutoHeal(unit, heal);
            }
            else if (abilities.InnerFire is { } innerFire)
            {
                TryInnerFireBlessing(unit, innerFire);
            }
            else if (abilities.MagicBurst is { } burst)
            {
                TryMagicBurst(unit, burst);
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
                ally.HealthFraction >= bestFraction - 1e-9 ||
                !AutoHealTargetAllowed(rule, ally))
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
        RecordAbilityFx(
            AbilityFxKind.AutoHeal,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y,
            rule.Range, drivesCastAnimation: true);

        // A03K issues Inner Fire on its heal target. Only A03I also carries
        // the paladin's blessing and resurrection trigger.
        var abilities = caster.Definition.ProductionAbilities;
        if (abilities.InnerFire is not { } fire || Tick < caster.InnerFireReadyAt)
        {
            return;
        }

        caster.InnerFireReadyAt = Tick + ToTicks(fire.CooldownSeconds);
        if (!_innerFireBuffs.TryGetValue(best.InstanceId, out var current) ||
            Tick >= current.ExpiresAtTick || current.ArmorBonus <= fire.ArmorBonus)
        {
            _innerFireBuffs[best.InstanceId] = new InnerFireState
            {
                ArmorBonus = fire.ArmorBonus,
                HpRegenPerSecond = fire.HpRegenPerSecond,
                BonusDamageFactor = fire.BonusDamageFactor,
                ExpiresAtTick = Tick + ToTicks(fire.DurationSeconds),
            };
        }

        RecordAbilityFx(
            AbilityFxKind.InnerFire,
            caster,
            best,
            caster.X,
            caster.Y,
            best.X,
            best.Y, drivesCastAnimation: true);

        if (fire.AbilityId == "A03I")
        {
            best.BlessingHpBonus = BlessingHp;
            if (abilities.Resurrect is { } resurrect)
            {
                TryResurrect(caster, resurrect);
            }
        }
    }

    private void TryResurrect(UnitState caster, ResurrectRule rule)
    {
        if (Tick < caster.ResurrectionReadyAt || caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var cap = GetMaxAliveUnits(caster.Owner);
        if (cap > 0 && GetAliveUnitCount(caster.Owner) >= cap)
        {
            // Resurrection adds a unit to the field, so it must obey the same
            // field cap as training and temple duplication. Leave the corpse,
            // mana and cooldown untouched when the field is full.
            return;
        }

        var bestIndex = -1;
        var bestDistanceSquared = rule.Area * rule.Area + 1e-9;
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
            fallenUnit.Y,
            SliceOf(caster.Owner).ProductionRules?.CombatTuning)
        {
            Mana = fallenUnit.Definition.Id == "h03C"
                ? 30
                : Math.Min(fallenUnit.Definition.ManaMax, fallenUnit.Definition.ManaStart),
            TechTierOverride = fallenUnit.InheritedTechTier,
        };
        _units.Add(revived);
        GetFaction(caster.Owner).UnitsRevived++;
        RecordAbilityFx(AbilityFxKind.Resurrect, caster, revived, caster.X, caster.Y, revived.X, revived.Y, 90.0, drivesCastAnimation: true);
        RecordCombatPopup(caster.Owner, CombatPopupKind.Resurrect, revived.X, revived.Y, 1);
        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.ResurrectionReadyAt = Tick + ToTicks(rule.CooldownSeconds);
    }

    private void TryMagicBurst(UnitState caster, MagicBurstRule rule)
    {
        if (caster.Mana + 1e-9 < rule.ManaCost)
        {
            return;
        }

        var radiusSquared = rule.Radius * rule.Radius;
        var triggerSquared = rule.TriggerRange * rule.TriggerRange;
        var triggered = false;
        foreach (var other in _units)
        {
            if (!other.IsAlive ||
                other.Owner == caster.Owner ||
                other.Definition.IsHero ||
                IsHiddenFrom(caster, other) ||
                IsPhaseShifted(other) ||
                other.SpawnProtectionTicksRemaining > 0)
            {
                continue;
            }

            var dx = other.X - caster.X;
            var dy = other.Y - caster.Y;
            if (dx * dx + dy * dy <= triggerSquared + 1e-9)
            {
                triggered = true;
                break;
            }
        }

        if (!triggered)
        {
            return;
        }

        caster.Mana = Math.Max(0.0, caster.Mana - rule.ManaCost);
        caster.AbilityCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        caster.ManaBonusRestoredAt = Tick + ToTicks(BurstManaSuppressionSeconds);
        RecordAbilityFx(AbilityFxKind.MagicBurst, caster, null, caster.X, caster.Y, caster.X, caster.Y, rule.Radius, drivesCastAnimation: true);
        foreach (var victim in _units)
        {
            var dx = victim.X - caster.X;
            var dy = victim.Y - caster.Y;
            if (victim.IsAlive &&
                victim.Owner != caster.Owner &&
                !IsHiddenFrom(caster, victim) &&
                !IsPhaseShifted(victim) &&
                victim.SpawnProtectionTicksRemaining <= 0 &&
                dx * dx + dy * dy <= radiusSquared + 1e-9)
            {
                ApplySpellDamage(caster, victim, rule.Damage);
            }
        }
    }

    private void ApplyProductionCleave(UnitState attacker, UnitState primaryTarget, AttackProfile attack, double rawDamage) =>
        ApplyProductionCleaveWithFeedback(attacker, primaryTarget, attack, rawDamage, 0, 0);

    private void ApplyProductionCleaveWithFeedback(
        UnitState attacker,
        UnitState primaryTarget,
        AttackProfile attack,
        double rawDamage,
        int impactDelayTicks,
        long attackFxEventId)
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
                            other.EffectiveTargetType == "ground")
            .Select(other => (Unit: other, Dx: other.X - primaryTarget.X, Dy: other.Y - primaryTarget.Y))
            .Where(item => item.Dx * item.Dx + item.Dy * item.Dy <= radiusSquared + 1e-9)
            .OrderBy(item => item.Dx * item.Dx + item.Dy * item.Dy)
            .ThenBy(item => item.Unit.InstanceId)
            .ToList();
        if (victims.Count > 0)
        {
            RecordAbilityFx(AbilityFxKind.CleaveArc, attacker, primaryTarget, attacker.X, attacker.Y, primaryTarget.X, primaryTarget.Y, cleave.Radius);
        }

        foreach (var (victim, _, _) in victims)
        {
            var multiplier = _data.GetDamageMultiplier(attack.Type, victim.Definition.ArmorType);
            var armorFactor = ArmorFactorFor(victim);
            var defenseFactor = AbilityRules.DefenseWeaponFactor(
                victim.Definition.Abilities.Defense,
                attack.Type);
            DamageUnitWithFeedback(
                victim,
                ApplyWeaponFlatDamageRule(
                    victim,
                    rawDamage * cleave.Fraction * defenseFactor * multiplier * armorFactor),
                attacker.Owner,
                attacker,
                new HitFeedbackContext(UnitHitCategory.Splash)
                {
                    ImpactDelayTicks = impactDelayTicks,
                    AttackFxEventId = attackFxEventId,
                });
        }
    }

    private void RecordFallenHuman(UnitState target)
    {
        var definition = target.Definition;
        if (!SliceOf(target.Owner).IsProduction || !definition.IsSapper || definition.IsMechanical ||
            definition.IsFlying || definition.AbilityIds.Contains("A07H", StringComparer.Ordinal))
        {
            return;
        }

        _fallenUnits.Add(new FallenUnit(
            target.Owner,
            target.Definition,
            target.Lane,
            target.X,
            target.Y,
            Tick,
            target.TechTierOverride));
    }

    // Approximate ANbf/ANfl by a widening volume clipped to the spell's reach.
    // The landed attack supplies the forward direction, even on a lethal hit.
    private void ApplyDirectionalSpell(UnitState attacker, UnitState primary, OnAttackSpellRule spell)
    {
        if (Tick < attacker.ConeReadyAt)
        {
            return;
        }

        var dx = primary.X - attacker.X;
        var dy = primary.Y - attacker.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var forwardX = length > 0 ? dx / length : attacker.Owner == FactionId.Player ? 1 : -1;
        var forwardY = length > 0 ? dy / length : 0;
        var reach = Math.Min(spell.ConeLength, spell.Range ?? spell.ConeLength);
        var startRadius = spell.Area ?? 0;
        var eligible = new List<(UnitState Unit, double Distance)>();
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Owner == attacker.Owner ||
                !spell.Targets.Contains(other.EffectiveTargetType, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var x = other.X - attacker.X;
            var y = other.Y - attacker.Y;
            var along = x * forwardX + y * forwardY;
            var distanceSquared = x * x + y * y;
            if (along < 0 || distanceSquared > reach * reach + 1e-9)
            {
                continue;
            }

            var width = startRadius + (spell.ConeEndRadius - startRadius) * along / reach;
            if (Math.Abs(x * forwardY - y * forwardX) <= width + 1e-9)
            {
                eligible.Add((other, other == primary ? -1 : distanceSquared));
            }
        }

        attacker.ConeReadyAt = Tick + (long)Math.Ceiling(spell.CooldownSeconds * SimConstants.TicksPerSecond);
        RecordAbilityFx(
            AbilityFxKind.BreathCone,
            attacker,
            primary,
            attacker.X,
            attacker.Y,
            attacker.X + forwardX * reach,
            attacker.Y + forwardY * reach,
            Math.Max(spell.ConeEndRadius, 120.0), drivesCastAnimation: true);
        foreach (var hit in eligible.OrderBy(item => item.Distance)
                     .ThenBy(item => item.Unit.InstanceId).Take(spell.MaxTargets ?? int.MaxValue))
        {
            ApplySpellDamage(attacker, hit.Unit, spell.Damage);
        }
    }

    private void StartWeaponCooldown(UnitState unit, double seconds)
    {
        var exact = WeaponCooldownTicks(unit, seconds);
        unit.AttackCooldownTicksRemaining = RoundCooldown(exact);
        if (_slice.IsProduction)
        {
            // Carry sub-tick error across attacks, avoiding a systematic loss at 25 Hz.
            unit.AttackTickRemainder = exact - unit.AttackCooldownTicksRemaining;
        }
    }

    private int AttackCooldownTicksFor(UnitState unit, double baseCooldownSeconds) =>
        RoundCooldown(WeaponCooldownTicks(unit, baseCooldownSeconds));

    private static int RoundCooldown(double ticks) =>
        Math.Max(1, (int)Math.Round(ticks, MidpointRounding.AwayFromZero));

    private double WeaponCooldownTicks(UnitState unit, double baseCooldownSeconds)
    {
        var haste = HornHaste(unit) + MechanicalHasteBonus(unit) + BerserkHaste(unit) +
                    ChaosAttackSpeedBonus(unit) + UndeadAttackSpeedBonus(unit) + FallenAttackSpeedBonus(unit);
        if (GetFaction(unit.Owner).HasItemAura("I00A"))
        {
            haste += ItemSpeedHornAttackSpeedBonus;
        }
        var venom = unit.VenomTicksRemaining > 0 ? unit.VenomAttackSpeedFactor : 1.0;
        var mechanicalSlow = MechanicalAttackSlowFactor(unit) *
                             ChaosAttackSpeedSlowFactor(unit) * UndeadAttackSpeedSlowFactor(unit) *
                             FallenAttackSpeedSlowFactor(unit);
        return baseCooldownSeconds * SimConstants.TicksPerSecond / ((1.0 + haste) * venom * mechanicalSlow) +
               unit.AttackTickRemainder;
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

                var combat = SliceOf(building.Owner).ProductionRules!.BuildingCombat[building.Definition.Id];
                var repairPerSecond = RepairPerSecond(building);
                var baseRegen = building.IsUnderConstruction ? 0.0 : combat.HpRegenPerSecond;
                var coralRegen = building.IsUnderConstruction ? 0.0 : NagaCoralBuildingRegenBonus(building);
                var totalRegen = baseRegen + coralRegen + repairPerSecond;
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

                if (building.NorthFrozenTicksRemaining > 0)
                {
                    if (building.NorthFrozenAppliedAtTick != Tick)
                    {
                        building.NorthFrozenTicksRemaining--;
                    }

                    continue;
                }

                if (building.AttackCooldownTicksRemaining > 0)
                {
                    building.AttackCooldownTicksRemaining--;
                }

                if (building.Definition.Id == "h010")
                {
                    UpdateHorn(building);
                    continue;
                }

                var cdBeforeFunc = building.AttackCooldownTicksRemaining;
                var handledFunc =
                    UpdateMechanicalFunctionalBuilding(building) ||
                    UpdateNorthFunctionalBuilding(building) ||
                    UpdateElfFunctionalBuilding(building) ||
                    UpdateNagaFunctionalBuilding(building) ||
                    UpdateChaosFunctionalBuilding(building) ||
                    UpdateUndeadFunctionalBuilding(building) ||
                    UpdateFallenFunctionalBuilding(building);
                if (handledFunc)
                {
                    if (building.SkipNextFunctionalTriggerCount)
                    {
                        building.SkipNextFunctionalTriggerCount = false;
                    }
                    else if (cdBeforeFunc <= 0 && building.AttackCooldownTicksRemaining > 0)
                    {
                        building.FunctionalTriggerCount++;
                        building.LastFunctionalTriggerTick = Tick;
                    }

                    continue;
                }

                if (building.Definition.Id == "h001" &&
                    (building.ArtilleryTarget is null || Tick % ToTicks(9) == 0))
                {
                    building.ArtilleryTarget = RandomEnemyPoint(building.Owner);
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

        // Resolve after movement. A shot keeps its aimed point even if the
        // firing building is destroyed or receives a new attack-ground order.
        for (var index = 0; index < _cannonShots.Count && Outcome == BattleOutcome.Ongoing;)
        {
            var shot = _cannonShots[index];
            if (shot.ImpactAt > Tick)
            {
                index++;
                continue;
            }

            _cannonShots.RemoveAt(index);
            ResolveCannonImpact(shot);
        }

        UpdateNorthFieldEffects();
    }

    // Building damage stays as the shared destruction/bounty path for
    // non-unit effects (nuclear strikes and cannon fire). Normal units never select enemy
    // buildings: they only fight enemy units and the enemy castle.
    private void DamageProductionBuilding(BuildingState building, double damage, FactionId attackerOwner) =>
        DamageProductionBuildingCore(building, damage, attackerOwner, grantBounty: true);

    private void DamageProductionBuildingCore(BuildingState building, double damage, FactionId attackerOwner, bool grantBounty)
    {
        if (building.IsDestroyed || !double.IsFinite(damage) || damage <= 0)
        {
            return;
        }

        var hpBeforeBuildingHit = building.Hp;
        building.Hp -= damage;
        RecordBuildingHitFx(
            building.Owner,
            building.CenterX,
            building.CenterY,
            64.0,
            Math.Min(damage, Math.Max(0.0, hpBeforeBuildingHit)),
            isDestroyed: building.Hp <= 0,
            isCastle: false,
            slotIndex: building.SlotIndex);
        if (building.Hp > 0)
        {
            return;
        }

        building.Hp = 0;
        building.IsDestroyed = true;
        var owner = GetFaction(building.Owner);
        var attacker = GetFaction(attackerOwner);
        // All production buildings have a deterministic 1d1 in addition to their base bounty.
        var bounty = SliceOf(building.Owner).ProductionRules!.BuildingCombat[building.Definition.Id].BountyGold + 1;
        owner.BuildingsLost++;
        attacker.BuildingsDestroyed++;
        if (grantBounty)
        {
            attacker.BountyGoldEarned += bounty;
            attacker.Gold += bounty;
        }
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
        var rules = SliceOf(tower.Owner).ProductionRules!;
        var targets = _units
            .Where(unit => unit.IsAlive &&
                           unit.Owner != tower.Owner &&
                           unit.Lane == tower.Lane &&
                           !unit.IsStealthed &&
                           !IsPhaseShifted(unit) &&
                           unit.SpawnProtectionTicksRemaining <= 0 &&
                           Math.Abs(unit.X - tower.CenterX) <= rules.GuardTowerRange + 1e-9)
            .OrderBy(unit => Math.Abs(unit.X - tower.CenterX))
            .ThenBy(unit => unit.InstanceId)
            .Take(rules.GuardTowerTargets)
            .ToArray();
        if (targets.Length == 0)
        {
            return;
        }

        // Chaos 1x36+44 every 1.5s across up to 3 targets inside GuardTowerRange.
        tower.AttackCooldownTicksRemaining = ToTicks(1.5);
        tower.FunctionalTriggerCount++;
        tower.LastFunctionalTriggerTick = Tick;
        foreach (var target in targets)
        {
            if (!target.IsAlive)
            {
                continue;
            }

            RecordFactionAbilityFx(AbilityFxKind.GuardTowerBolt, tower.Owner, tower.CenterX, tower.CenterY, target.X, target.Y, 40.0);
            var raw = _rng.NextInt(1, 36) + 44;
            var scaled = raw * (1.0 + MechanicalTowerDamageBonus(tower)) *
                         _data.GetDamageMultiplier(AttackType.Chaos, target.Definition.ArmorType) *
                         ArmorFactorFor(target);
            if (TryBlockEnemyBuildingEffect(target, ref scaled))
            {
                continue;
            }

            var dealt = ApplyWeaponFlatDamageRule(target, scaled);
            tower.FunctionalTotalDamage += dealt;
            tower.FunctionalUnitsAffected++;
            DamageUnitWithFeedback(target, dealt, tower.Owner, null, new HitFeedbackContext(UnitHitCategory.Weapon));
        }
    }

    private void FireRemoteCannon(BuildingState cannon)
    {
        var (x, y) = cannon.ArtilleryTarget!.Value;
        var distance = double.Hypot(cannon.CenterX - x, cannon.CenterY - y);
        var travel = Math.Max(1, (int)Math.Ceiling(distance * SimConstants.TicksPerSecond / CannonMissileSpeed));
        cannon.AttackCooldownTicksRemaining = ToTicks(SliceOf(cannon.Owner).ProductionRules!.RemoteCannonCooldownSeconds);
        var rawCannon = (int)Math.Round((_rng.NextInt(1, 131) + 399) *
                                        (1.0 + MechanicalTowerDamageBonus(cannon)));
        cannon.FunctionalTriggerCount++;
        cannon.LastFunctionalTriggerTick = Tick;
        _cannonShots.Add(new CannonShot(cannon.Owner, cannon.CenterX, cannon.CenterY,
            x, y, rawCannon, Tick, Tick + travel, cannon));
    }

    private void ResolveCannonImpact(CannonShot shot)
    {
        var rules = SliceOf(shot.Owner).ProductionRules!;
        var defender = GetFaction(OpponentOf(shot.Owner));
        var x = shot.X;
        var y = shot.Y;

        double DamageAt(double distance, ArmorType armorType, double armorFactor)
        {
            var falloff = distance <= 60 ? 1.0 : distance <= 150 ? 0.5 :
                distance <= rules.RemoteCannonRadius ? 0.2 : 0;
            return shot.RawDamage * falloff * _data.GetDamageMultiplier(AttackType.Siege, armorType) * armorFactor;
        }

        foreach (var target in _units)
        {
            if (!target.IsAlive || target.Owner != defender.Id || target.Definition.IsFlying)
            {
                continue;
            }

            var distance = double.Hypot(target.X - x, target.Y - y);
            var damage = DamageAt(distance, target.Definition.ArmorType, ArmorFactorFor(target));
            if (damage > 0)
            {
                if (TryBlockEnemyBuildingEffect(target, ref damage))
                {
                    continue;
                }

                var hpBefore = target.Hp;
                DamageUnitWithFeedback(target, ApplyWeaponFlatDamageRule(target, damage), shot.Owner, null, new HitFeedbackContext(UnitHitCategory.Splash));
                RecordFunctionalDamage(shot.SourceBuilding, hpBefore, target);
            }
        }

        foreach (var building in defender.Slots)
        {
            if (building is null || building.IsDestroyed)
            {
                continue;
            }
            var distance = double.Hypot(building.CenterX - x, building.CenterY - y);
            var damage = DamageAt(distance, building.Definition.ArmorType, BuildingArmorFactor(building));
            var buildingHpBefore = building.Hp;
            DamageProductionBuilding(building, damage, shot.Owner);
            RecordFunctionalBuildingDamage(shot.SourceBuilding, buildingHpBefore, building);
        }

        if (IsCastleInvulnerable(defender.Id))
        {
            return;
        }

        var castle = SliceOf(defender.Id).Castle;
        var castleDamage = DamageAt(DistanceToCastleRect(defender.Id, x, y),
            castle.ArmorType, ArmorFormula.DamageFactor(castle.Armor));
        var castleHpBefore = defender.CastleHp;
        defender.CastleHp = Math.Max(0.0, defender.CastleHp - castleDamage);
        if (shot.SourceBuilding is not null && castleHpBefore - defender.CastleHp > 0.0)
        {
            shot.SourceBuilding.FunctionalTotalDamage += castleHpBefore - defender.CastleHp;
        }
        RecordBuildingHitFx(defender.Id, defender.Id == FactionId.Player ? BattleGeometry.PlayerCastleFrontX - 84.0 : BattleGeometry.EnemyCastleFrontX + 84.0, BattleGeometry.SingleLaneCenterY, 110.0, castleDamage, defender.CastleHp <= 0, isCastle: true);
        if (defender.CastleHp <= 0)
        {
            Outcome = shot.Owner == FactionId.Player ? BattleOutcome.PlayerWin : BattleOutcome.EnemyWin;
        }
    }
}
