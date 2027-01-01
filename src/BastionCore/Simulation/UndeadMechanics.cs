using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Undead (不死) race mechanics. Rules come from undead_production.json
/// (production_rules.undead_rules); corpse pool is maintained independently
/// from the human resurrection list.
/// </summary>
public sealed partial class BattleSimulation
{
    private const int UndeadCorpsePoolCapacity = 512;
    private const string UndeadBloodCurseDotGroup = "blood_curse_b02b";

    private readonly List<UndeadCorpseRecord> _undeadCorpses = new();
    private long _undeadCorpseSequence;
    private readonly List<UndeadPendingSpawn> _pendingUndeadSpawns = new();
    private readonly HashSet<BuildingState> _undeadInitializedBuildings = new();

    private readonly Dictionary<long, long> _undeadRaiseDeadReadyAt = new();
    private readonly Dictionary<long, long> _undeadSlowCastReadyAt = new();
    private readonly Dictionary<long, UndeadSlowDebuffState> _undeadSlowDebuffs = new();
    private readonly Dictionary<long, long> _undeadBloodCurseReadyAt = new();
    private readonly List<UndeadDotState> _undeadBloodCurseDots = new();
    private readonly Dictionary<long, UndeadInfectionState> _undeadInfections = new();
    private readonly List<UndeadPendingProc> _undeadLichKingPending = new();
    private readonly List<UndeadDecayZoneState> _undeadDecayZones = new();

    private readonly HashSet<long> _undeadDecaySlowUnitIds = new();
    private double _undeadDecayMoveSpeedFactor = 1.0;
    private readonly Dictionary<FactionId, long> _undeadDecayCityNextPulseTick = new();
    private long _undeadCorruptionNextPulseTick = -1;
    private long _undeadDiseaseNextPulseTick = -1;
    private long _undeadBleedNextPulseTick = -1;
    private readonly HashSet<long> _undeadAliveIdsScratch = new();

    private UndeadRules? UndeadRulesOf(FactionId owner) => SliceOf(owner).ProductionRules?.UndeadRules;

    private UndeadRules? UndeadActiveRules() => UndeadRulesOf(Player.Id) ?? UndeadRulesOf(Enemy.Id);

    private void UpdateUndeadAbilities()
    {
        if (UndeadActiveRules() is not { } rules || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        UndeadConsumePendingSpawns();
        UndeadUpdateDecayCity(rules.DecayCity);
        UndeadUpdateRaiseDead(rules);
        UndeadUpdateSlowCast(rules.SlowCast);
        UndeadUpdateBloodCurses(rules.BloodCurses);
        UndeadUpdateDisease(rules.DiseaseCloud);
        UndeadUpdateCorruption(rules.CorruptionAura);
        UndeadUpdateBleed(rules.BleedAura);
        UndeadResolveLichKingPending(rules.LichKingProc);
        UndeadAdvanceDecayZones(rules.LichKingProc);
        UndeadAdvanceBloodCurseDots();
        UndeadAdvanceInfections();

        var retention = Math.Max(0, rules.CorpseRetentionTicks);
        _undeadCorpses.RemoveAll(corpse => Tick - corpse.FallenAtTick > retention);
        UndeadPruneUnitTimers();
    }

    private bool UpdateUndeadFunctionalBuilding(BuildingState building)
    {
        var rules = UndeadRulesOf(building.Owner) ?? UndeadActiveRules();
        if (rules is null)
        {
            return false;
        }

        var id = building.Definition.Id;
        var isTemple = id == rules.SkullTemple.BuildingId;
        var isPit = id == rules.DeathPit.BuildingId;
        var isDecayCity = id == rules.DecayCity.BuildingId;
        if (!isTemple && !isPit && !isDecayCity)
        {
            return false;
        }

        // Decay city is a pure passive handled inside UpdateUndeadAbilities.
        if (isDecayCity)
        {
            return true;
        }

        if (building.IsUnderConstruction || building.IsDestroyed || building.NorthFrozenTicksRemaining > 0)
        {
            return true;
        }

        if (isTemple)
        {
            UndeadRunSkullTemple(building, rules.SkullTemple);
        }
        else if (isPit)
        {
            UndeadRunDeathPit(building, rules.DeathPit);
        }

        return true;
    }

    private double UndeadMoveSpeedFactor(UnitState unit)
    {
        var factor = _undeadDecaySlowUnitIds.Contains(unit.InstanceId) ? _undeadDecayMoveSpeedFactor : 1.0;
        if (_undeadSlowDebuffs.TryGetValue(unit.InstanceId, out var slow) && Tick < slow.ExpireTick)
        {
            factor *= slow.MoveFactor;
        }

        return factor;
    }

    private double UndeadAttackSpeedBonus(UnitState unit) => 0.0;

    private double UndeadAttackSpeedSlowFactor(UnitState unit) =>
        _undeadSlowDebuffs.TryGetValue(unit.InstanceId, out var slow) && Tick < slow.ExpireTick
            ? slow.AttackFactor
            : 1.0;

    private double UndeadEnemyArmorShred(UnitState target) => 0.0;

    private void ApplyUndeadOnHit(UnitState attacker, UnitState target, AttackProfile attack, double hpLost)
    {
        if (UndeadActiveRules() is not { } rules)
        {
            return;
        }

        var vamp = rules.VampiricAura;
        if (hpLost > 0 && attacker.IsAlive &&
            (!vamp.OrganicOnly || !target.Definition.IsMechanical) &&
            (vamp.IncludeAir || target.EffectiveTargetType != "air"))
        {
            var lifesteal = UndeadEffectiveLifesteal(attacker, vamp);
            if (lifesteal > 0)
            {
                attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + hpLost * lifesteal);
            }
        }

        var lk = rules.LichKingProc;
        if (attacker.IsAlive && attacker.Definition.Id == lk.UnitId &&
            attacker.Definition.AbilityIds.Contains(lk.MarkerAbilityId))
        {
            var roll = _rng.NextInt(0, 99);
            UndeadScheduleLichKingBranch(attacker, target, roll);
        }
    }

    private void OnUndeadUnitDeath(UnitState target, UnitState? killer)
    {
        if (UndeadActiveRules() is not { } rules)
        {
            return;
        }

        var vc = rules.VampireConversion;
        var converted = false;
        if (killer is { IsAlive: true } &&
            vc.KillConversionByUnitId.TryGetValue(killer.Definition.Id, out var productId) &&
            !vc.TargetExcludedAbilityIds.Any(id => target.Definition.AbilityIds.Contains(id)) &&
            (!vc.ExcludeUndeadTargets || !target.Definition.IsUndead) &&
            (!vc.ExcludeMechanicalTargets || !target.Definition.IsMechanical) &&
            (!vc.RespectMaxAliveUnits || !IsUnitPopulationFull(killer.Owner)))
        {
            _pendingUndeadSpawns.Add(new UndeadPendingSpawn(
                killer.Owner,
                productId,
                target.X,
                target.Y,
                0,
                0,
                RespectPopulationCap: vc.RespectMaxAliveUnits,
                GrantSpawnProtection: false,
                InheritedTechTier: TechTierOf(killer)));
            converted = true;
        }

        if (killer is { IsAlive: true } &&
            vc.KillHealFractionByUnitId.TryGetValue(killer.Definition.Id, out var healFraction) &&
            healFraction > 0)
        {
            killer.Hp = Math.Min(killer.MaxHp, killer.Hp + killer.MaxHp * healFraction);
        }

        if (converted && vc.RemoveVictimCorpse)
        {
            return;
        }

        if ((rules.CorpseRequireSapper && !target.Definition.IsSapper) ||
            (rules.CorpseExcludeMechanical && target.Definition.IsMechanical) ||
            (rules.CorpseExcludeFlying && target.Definition.IsFlying) ||
            (rules.CorpseExcludedAbilityIds.Count > 0 &&
             target.Definition.AbilityIds.Any(id => rules.CorpseExcludedAbilityIds.Contains(id))) ||
            (rules.CorpseOwnerFilter == "own" && UndeadRulesOf(target.Owner) is null))
        {
            return;
        }

        _undeadCorpses.Add(new UndeadCorpseRecord(
            ++_undeadCorpseSequence,
            target.Owner,
            target.X,
            target.Y,
            Tick));
        while (_undeadCorpses.Count > UndeadCorpsePoolCapacity)
        {
            _undeadCorpses.RemoveAt(0);
        }
    }

    private void UndeadConsumePendingSpawns()
    {
        if (_pendingUndeadSpawns.Count == 0)
        {
            return;
        }

        var pending = _pendingUndeadSpawns.ToArray();
        _pendingUndeadSpawns.Clear();
        foreach (var item in pending)
        {
            if (item.RespectPopulationCap && IsUnitPopulationFull(item.Owner))
            {
                continue;
            }

            var baseDef = _data.GetUnit(item.UnitId);
            var definition = UndeadBuffedDefinition(baseDef, item.BonusAttack, item.BonusArmor);
            SpawnSummonedUnitAt(
                item.Owner,
                definition,
                item.X,
                item.Y,
                lifetimeSeconds: null,
                grantSpawnProtection: item.GrantSpawnProtection,
                inheritedTechTier: item.InheritedTechTier);
        }
    }

    private static UnitDefinition UndeadBuffedDefinition(UnitDefinition baseDef, int bonusAttack, int bonusArmor)
    {
        if (bonusAttack == 0 && bonusArmor == 0)
        {
            return baseDef;
        }

        var buffedAttacks = baseDef.Attacks
            .Select(a => a with { Plus = a.Plus + bonusAttack })
            .ToArray();
        return baseDef with { Armor = baseDef.Armor + bonusArmor, Attacks = buffedAttacks };
    }

    private List<UndeadCorpseRecord> UndeadCorpseCandidates(double x, double y, double radius) =>
        _undeadCorpses
            .Where(corpse =>
            {
                var dx = corpse.X - x;
                var dy = corpse.Y - y;
                return dx * dx + dy * dy <= radius * radius + 1e-9;
            })
            .ToList();

    private void UndeadUpdateRaiseDead(UndeadRules rules)
    {
        var rd = rules.RaiseDead;
        foreach (var unit in _units.ToArray())
        {
            if (!unit.IsAlive || unit.StunTicksRemaining > 0)
            {
                continue;
            }

            var tier = rd.Tiers.FirstOrDefault(t => t.CasterUnitId == unit.Definition.Id);
            if (tier is null)
            {
                continue;
            }

            if (_undeadRaiseDeadReadyAt.TryGetValue(unit.InstanceId, out var readyAt) && Tick < readyAt)
            {
                continue;
            }

            if (unit.Mana + 1e-9 < tier.ManaCost)
            {
                continue;
            }

            if (rd.RespectMaxAliveUnits && IsUnitPopulationFull(unit.Owner))
            {
                continue;
            }

            var corpsesPerSkeleton = Math.Max(1, tier.CorpsesPerSkeleton);
            var candidates = UndeadCorpseCandidates(unit.X, unit.Y, tier.CorpseSearchRadius);
            if (candidates.Count < corpsesPerSkeleton)
            {
                continue;
            }

            _undeadRaiseDeadReadyAt[unit.InstanceId] = Tick + ToTicks(tier.CooldownSeconds);
            unit.Mana = Math.Max(0, unit.Mana - tier.ManaCost);

            for (var s = 0; s < Math.Max(1, tier.SkeletonCount); s++)
            {
                if (rd.RespectMaxAliveUnits && IsUnitPopulationFull(unit.Owner))
                {
                    break;
                }

                candidates = UndeadCorpseCandidates(unit.X, unit.Y, tier.CorpseSearchRadius);
                if (candidates.Count < corpsesPerSkeleton)
                {
                    break;
                }

                var chosen = new List<UndeadCorpseRecord>(corpsesPerSkeleton);
                for (var k = 0; k < corpsesPerSkeleton; k++)
                {
                    var index = _rng.NextInt(0, candidates.Count - 1);
                    chosen.Add(candidates[index]);
                    candidates.RemoveAt(index);
                }

                foreach (var corpse in chosen)
                {
                    if (rd.ConsumeCorpse)
                    {
                        _undeadCorpses.RemoveAll(c => c.Id == corpse.Id);
                    }
                }

                var productId = UndeadPickWeightedPoolId(tier.PoolWeights);
                var baseDef = _data.GetUnit(productId);
                var definition = UndeadBuffedDefinition(baseDef, tier.BonusAttackDamage, tier.BonusArmor);
                var life = rd.PermanentSummons ? (double?)null : tier.CooldownSeconds;
                var spawned = SpawnSummonedUnitAt(
                    unit.Owner,
                    definition,
                    chosen[0].X,
                    chosen[0].Y,
                    lifetimeSeconds: life,
                    grantSpawnProtection: false,
                    inheritedTechTier: TechTierOf(unit));
                RecordAbilityFx(AbilityFxKind.UndeadRaise, unit, spawned, unit.X, unit.Y, spawned.X, spawned.Y, drivesCastAnimation: true);
            }
        }
    }

    private string UndeadPickWeightedPoolId(IReadOnlyDictionary<string, double> weights)
    {
        var entries = weights.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToArray();
        const double scale = 100000.0;
        var tickets = entries
            .Select(kv => Math.Max(0, (int)Math.Round(kv.Value * scale)))
            .ToArray();
        var total = tickets.Sum();
        if (entries.Length == 0 || total <= 0)
        {
            return entries.Length > 0 ? entries[0].Key : string.Empty;
        }

        var roll = _rng.NextInt(1, total);
        var cumulative = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            cumulative += tickets[i];
            if (roll <= cumulative)
            {
                return entries[i].Key;
            }
        }

        return entries[^1].Key;
    }

    private void UndeadRunSkullTemple(BuildingState building, UndeadSkullTempleRule rule)
    {
        if (_undeadInitializedBuildings.Add(building))
        {
            building.AttackCooldownTicksRemaining = ToTicks(rule.InitialDelaySeconds);
            building.SkipNextFunctionalTriggerCount = true;
            return;
        }

        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        if (rule.RespectMaxAliveUnits && IsUnitPopulationFull(building.Owner))
        {
            return;
        }

        var candidates = rule.GlobalCorpseSearch
            ? _undeadCorpses.ToList()
            : UndeadCorpseCandidates(building.CenterX, building.CenterY, rule.CorpseSearchRadius);
        if (candidates.Count == 0)
        {
            if (rule.ConsumeCooldownWhenNoCorpse)
            {
                building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
            }

            return;
        }

        var corpse = candidates[_rng.NextInt(0, candidates.Count - 1)];
        if (rule.ConsumeCorpse)
        {
            _undeadCorpses.RemoveAll(c => c.Id == corpse.Id);
        }

        var unitId = _rng.NextInt(0, 99) < rule.GeneralChancePercent
            ? rule.GeneralUnitId
            : rule.StandardPoolUnitIds[_rng.NextInt(0, rule.StandardPoolUnitIds.Count - 1)];
        var definition = _data.GetUnit(unitId);
        for (var i = 0; i < Math.Max(1, rule.SpawnCount); i++)
        {
            if (rule.RespectMaxAliveUnits && IsUnitPopulationFull(building.Owner))
            {
                break;
            }

            SpawnSummonedUnitAt(
                building.Owner,
                definition,
                corpse.X,
                corpse.Y,
                lifetimeSeconds: null,
                grantSpawnProtection: true,
                inheritedTechTier: building.Definition.RequiredTechLevel);
        }

        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        RecordStructureAbilityFx(
            AbilityFxKind.UndeadRaise,
            building.Owner,
            building.Definition.Id,
            null,
            building.CenterX,
            building.CenterY,
            corpse.X,
            corpse.Y);
    }

    private void UndeadRunDeathPit(BuildingState building, UndeadDeathPitRule rule)
    {
        if (_undeadInitializedBuildings.Add(building))
        {
            building.AttackCooldownTicksRemaining = ToTicks(rule.InitialDelaySeconds);
            building.SkipNextFunctionalTriggerCount = true;
            return;
        }

        if (building.AttackCooldownTicksRemaining > 0)
        {
            return;
        }

        var radiusSquared = rule.TargetRadius * rule.TargetRadius;
        var candidates = _units
            .Where(unit =>
            {
                if (!unit.IsAlive || unit.Owner == building.Owner ||
                    (!rule.IncludeAir && unit.EffectiveTargetType == "air") ||
                    (!rule.IncludeGround && unit.EffectiveTargetType == "ground"))
                {
                    return false;
                }

                var dx = unit.X - building.CenterX;
                var dy = unit.Y - building.CenterY;
                return dx * dx + dy * dy <= radiusSquared + 1e-9;
            })
            .ToList();

        var targetable = candidates
            .Where(unit => unit.SpawnProtectionTicksRemaining <= 0 && !IsPhaseShifted(unit))
            .ToList();

        if (targetable.Count == 0)
        {
            // Keep cooldown ready when alive enemies exist in range but all are
            // protected or phase-shifted; only the true empty-range branch consumes cooldown.
            if (candidates.Count > 0)
            {
                return;
            }

            if (rule.ConsumeCooldownOnImmune)
            {
                building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
            }

            return;
        }

        var victim = targetable[_rng.NextInt(0, targetable.Count - 1)];
        var immune = rule.ImmuneAbilityIds.Any(id => victim.Definition.AbilityIds.Contains(id));
        var resisted = !immune &&
                       rule.ResistUnitIds.Contains(victim.Definition.Id) &&
                       RollChance(rule.ResistChancePercent);

        RecordStructureAbilityFx(
            AbilityFxKind.UndeadSpell,
            building.Owner,
            building.Definition.Id,
            victim,
            building.CenterX,
            building.CenterY,
            victim.X,
            victim.Y);

        if (immune || resisted)
        {
            building.AttackCooldownTicksRemaining = rule.ConsumeCooldownOnImmune
                ? ToTicks(rule.CooldownSeconds)
                : 0;
            return;
        }

        building.AttackCooldownTicksRemaining = ToTicks(rule.CooldownSeconds);
        var damage = rule.BypassArmorAndResistance ? rule.Damage : ResolveSpellDamage(victim, rule.Damage);
        var hpBefore = victim.Hp;
        DamageUnitCore(victim, damage, building.Owner, grantBounty: true);
        RecordFunctionalDamage(building, hpBefore, victim);
    }

    private void UndeadUpdateDecayCity(UndeadDecayCityRule rule)
    {
        _undeadDecaySlowUnitIds.Clear();
        _undeadDecayMoveSpeedFactor = rule.MoveSpeedFactor;

        foreach (var faction in new[] { Player, Enemy })
        {
            var cities = faction.Slots
                .Where(b => b is { IsUnderConstruction: false, IsDestroyed: false } &&
                            b.Definition.Id == rule.BuildingId)
                .Cast<BuildingState>()
                .ToList();
            if (cities.Count == 0)
            {
                _undeadDecayCityNextPulseTick.Remove(faction.Id);
                continue;
            }

            bool Affected(UnitState unit)
            {
                if (!unit.IsAlive ||
                    (rule.EnemyOnly && unit.Owner == faction.Id) ||
                    (rule.ExcludeMechanical && unit.Definition.IsMechanical) ||
                    (!rule.IncludeAir && unit.EffectiveTargetType == "air") ||
                    (!rule.IncludeGround && unit.EffectiveTargetType == "ground") ||
                    IsPhaseShifted(unit))
                {
                    return false;
                }

                foreach (var city in cities)
                {
                    var dx = unit.X - city.CenterX;
                    var dy = unit.Y - city.CenterY;
                    if (dx * dx + dy * dy <= rule.Radius * rule.Radius + 1e-9)
                    {
                        return true;
                    }
                }

                return false;
            }

            foreach (var unit in _units)
            {
                if (Affected(unit))
                {
                    _undeadDecaySlowUnitIds.Add(unit.InstanceId);
                }
            }

            var interval = Math.Max(1, ToTicks(rule.PulseIntervalSeconds));
            if (!_undeadDecayCityNextPulseTick.TryGetValue(faction.Id, out var nextPulse))
            {
                _undeadDecayCityNextPulseTick[faction.Id] = Tick + interval;
                continue;
            }

            if (Tick < nextPulse)
            {
                continue;
            }

            _undeadDecayCityNextPulseTick[faction.Id] = Tick + interval;
            foreach (var unit in _units.ToArray())
            {
                if (!Affected(unit))
                {
                    continue;
                }

                var raw = rule.DamagePerSecond * rule.PulseIntervalSeconds;
                var damage = rule.DamageType == "spell" ? ResolveSpellDamage(unit, raw) : raw;
                DamageUnitCore(unit, damage, faction.Id, grantBounty: true);
            }
        }
    }

    private double UndeadEffectiveLifesteal(UnitState attacker, UndeadVampiricAuraRule vamp)
    {
        var best = 0.0;
        foreach (var id in attacker.Definition.AbilityIds)
        {
            if (vamp.SelfLifestealByAbilityId.TryGetValue(id, out var selfFactor))
            {
                best = Math.Max(best, selfFactor);
            }
        }

        var radiusSquared = vamp.Radius * vamp.Radius;
        foreach (var source in _units)
        {
            if (!source.IsAlive || source.Owner != attacker.Owner)
            {
                continue;
            }

            var dx = source.X - attacker.X;
            var dy = source.Y - attacker.Y;
            if (dx * dx + dy * dy > radiusSquared + 1e-9)
            {
                continue;
            }

            foreach (var id in source.Definition.AbilityIds)
            {
                if (vamp.AllyLifestealByAbilityId.TryGetValue(id, out var allyFactor))
                {
                    best = Math.Max(best, allyFactor);
                }
            }
        }

        return best;
    }

    private void UndeadUpdateSlowCast(UndeadSlowCastRule rule)
    {
        foreach (var caster in _units.ToArray())
        {
            if (!caster.IsAlive || caster.Definition.Id != rule.UnitId || caster.StunTicksRemaining > 0)
            {
                continue;
            }

            if (_undeadSlowCastReadyAt.TryGetValue(caster.InstanceId, out var readyAt) && Tick < readyAt)
            {
                continue;
            }

            if (caster.Mana + 1e-9 < rule.ManaCost)
            {
                continue;
            }

            UnitState? best = null;
            var bestScore = double.MaxValue;
            var radiusSquared = rule.Range * rule.Range;
            foreach (var candidate in _units)
            {
                if (!candidate.IsAlive || candidate.Owner == caster.Owner || IsPhaseShifted(candidate))
                {
                    continue;
                }

                var dx = candidate.X - caster.X;
                var dy = candidate.Y - caster.Y;
                var distSquared = dx * dx + dy * dy;
                if (distSquared > radiusSquared + 1e-9)
                {
                    continue;
                }

                var alreadySlowed = _undeadSlowDebuffs.TryGetValue(candidate.InstanceId, out var debuff) &&
                                    Tick < debuff.ExpireTick;
                var score = (alreadySlowed ? 1.0e12 : 0.0) + distSquared;
                if (score < bestScore - 1e-9 ||
                    (Math.Abs(score - bestScore) <= 1e-9 && best is not null && candidate.InstanceId < best.InstanceId))
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            if (best is null)
            {
                continue;
            }

            caster.Mana = Math.Max(0, caster.Mana - rule.ManaCost);
            _undeadSlowCastReadyAt[caster.InstanceId] = Tick + ToTicks(rule.CooldownSeconds);
            var duration = best.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
            _undeadSlowDebuffs[best.InstanceId] = new UndeadSlowDebuffState(
                Tick + ToTicks(duration),
                1.0 - rule.MoveSpeedSlow,
                1.0 - rule.AttackSpeedSlow);
            RecordAbilityFx(AbilityFxKind.UndeadSpell, caster, best, caster.X, caster.Y, best.X, best.Y, drivesCastAnimation: true);
        }
    }

    private void UndeadUpdateBloodCurses(IReadOnlyList<UndeadBloodCurseRule> rules)
    {
        var pulseTicks = Math.Max(1, ToTicks(1.0));
        foreach (var rule in rules)
        {
            foreach (var caster in _units.ToArray())
            {
                if (!caster.IsAlive || caster.Definition.Id != rule.UnitId || caster.StunTicksRemaining > 0 ||
                    (rule.AbilityIds.Count > 0 &&
                     !rule.AbilityIds.Any(id => caster.Definition.AbilityIds.Contains(id))))
                {
                    continue;
                }

                if (_undeadBloodCurseReadyAt.TryGetValue(caster.InstanceId, out var readyAt) && Tick < readyAt)
                {
                    continue;
                }

                var radiusSquared = rule.SearchRadius * rule.SearchRadius;
                var candidates = _units
                    .Where(target =>
                    {
                        if (!target.IsAlive || target.Owner == caster.Owner ||
                            target.EffectiveTargetType != "ground" || IsPhaseShifted(target))
                        {
                            return false;
                        }

                        var dx = target.X - caster.X;
                        var dy = target.Y - caster.Y;
                        return dx * dx + dy * dy <= radiusSquared + 1e-9;
                    })
                    .Select(target => (Unit: target, Dist: UndeadDistSq(caster.X, caster.Y, target.X, target.Y)))
                    .OrderBy(item => item.Dist)
                    .ThenBy(item => item.Unit.InstanceId)
                    .Select(item => item.Unit)
                    .ToList();

                if (candidates.Count == 0)
                {
                    continue;
                }

                _undeadBloodCurseReadyAt[caster.InstanceId] = Tick + ToTicks(rule.CooldownSeconds);
                var shots = Math.Max(1, rule.ShotCount);
                var spread = Math.Min(shots, candidates.Count);
                for (var s = 0; s < shots; s++)
                {
                    var target = candidates[s % spread];
                    if (!target.IsAlive)
                    {
                        continue;
                    }

                    DamageUnitCore(
                        target,
                        ResolveSpellDamage(target, rule.InitialSpellDamage),
                        caster.Owner,
                        caster,
                        grantBounty: true);

                    if (UndeadBloodCurseDotAllowed(rule) && target.IsAlive)
                    {
                        UndeadApplyBloodCurseDot(rule, target, caster, pulseTicks);
                    }
                }

                RecordAbilityFx(AbilityFxKind.UndeadSpell, caster, candidates[0], caster.X, caster.Y, candidates[0].X, candidates[0].Y, drivesCastAnimation: true);
            }
        }
    }

    private static bool UndeadBloodCurseDotAllowed(UndeadBloodCurseRule rule) =>
        rule.DotPerSecond > 0 && rule.DurationSeconds > 0;

    private void UndeadApplyBloodCurseDot(UndeadBloodCurseRule rule, UnitState target, UnitState caster, int pulseTicks)
    {
        var duration = target.Definition.IsHero ? rule.HeroDurationSeconds : rule.DurationSeconds;
        var pulses = Math.Max(1, (int)Math.Round(duration));
        var existing = _undeadBloodCurseDots
            .Where(d => d.TargetInstanceId == target.InstanceId && d.GroupKey == UndeadBloodCurseDotGroup)
            .ToList();

        if (rule.DotStacks <= 1)
        {
            if (existing.Count > 0)
            {
                var primary = existing[0];
                primary.Dps = Math.Max(primary.Dps, rule.DotPerSecond);
                primary.RemainingPulses = pulses;
                primary.NextPulseTick = Tick + pulseTicks;
                primary.Owner = caster.Owner;
                primary.SourceInstanceId = caster.InstanceId;
                foreach (var duplicate in existing.Skip(1))
                {
                    _undeadBloodCurseDots.Remove(duplicate);
                }
                return;
            }
        }
        else if (existing.Count >= rule.DotStacks)
        {
            var oldest = existing[0];
            oldest.RemainingPulses = pulses;
            oldest.NextPulseTick = Tick + pulseTicks;
            return;
        }

        _undeadBloodCurseDots.Add(new UndeadDotState(
            target.InstanceId,
            rule.DotPerSecond,
            pulses,
            Tick + pulseTicks,
            pulseTicks,
            caster.Owner,
            caster.InstanceId,
            UndeadBloodCurseDotGroup));
    }

    private void UndeadAdvanceBloodCurseDots()
    {
        for (var i = _undeadBloodCurseDots.Count - 1; i >= 0; i--)
        {
            var dot = _undeadBloodCurseDots[i];
            var victim = _units.FirstOrDefault(u => u.InstanceId == dot.TargetInstanceId && u.IsAlive);
            if (victim is null || dot.RemainingPulses <= 0)
            {
                _undeadBloodCurseDots.RemoveAt(i);
                continue;
            }

            if (Tick >= dot.NextPulseTick)
            {
                var source = _units.FirstOrDefault(u => u.InstanceId == dot.SourceInstanceId && u.IsAlive);
                DamageUnitCore(
                    victim,
                    ResolveSpellDamage(victim, dot.Dps),
                    dot.Owner,
                    source,
                    grantBounty: true);
                dot.RemainingPulses--;
                dot.NextPulseTick = Tick + dot.PulseTicks;
            }

            if (dot.RemainingPulses <= 0 || !victim.IsAlive)
            {
                _undeadBloodCurseDots.RemoveAt(i);
            }
        }
    }

    private void UndeadUpdateDisease(UndeadDiseaseCloudRule? rule)
    {
        if (rule is null)
        {
            return;
        }

        var interval = Math.Max(1, ToTicks(rule.InfectIntervalSeconds));
        if (_undeadDiseaseNextPulseTick < 0)
        {
            _undeadDiseaseNextPulseTick = Tick + interval;
            return;
        }

        if (Tick < _undeadDiseaseNextPulseTick)
        {
            return;
        }

        _undeadDiseaseNextPulseTick = Tick + interval;
        var pulseTicks = Math.Max(1, ToTicks(1.0));
        var durationTicks = Math.Max(1, ToTicks(rule.InfectionDurationSeconds));
        foreach (var source in _units.ToArray())
        {
            if (!source.IsAlive || source.Definition.Id != rule.UnitId)
            {
                continue;
            }

            foreach (var target in _units.ToArray())
            {
                if (!target.IsAlive || target.Owner == source.Owner || IsPhaseShifted(target) ||
                    (rule.ExcludeMechanical && target.Definition.IsMechanical) ||
                    (!rule.IncludeAir && target.EffectiveTargetType == "air") ||
                    UndeadDistSq(source.X, source.Y, target.X, target.Y) > rule.Radius * rule.Radius + 1e-9)
                {
                    continue;
                }

                if (_undeadInfections.TryGetValue(target.InstanceId, out var infection) && rule.StackMode == "refresh")
                {
                    infection.ExpireTick = Math.Max(infection.ExpireTick, Tick + durationTicks);
                    infection.Dps = Math.Max(infection.Dps, rule.InfectionDamagePerSecond);
                    continue;
                }

                _undeadInfections[target.InstanceId] = new UndeadInfectionState(
                    rule.InfectionDamagePerSecond,
                    Tick + durationTicks,
                    Tick + pulseTicks,
                    source.Owner,
                    source.InstanceId);
            }
        }
    }

    private void UndeadAdvanceInfections()
    {
        var pulseTicks = Math.Max(1, ToTicks(1.0));
        foreach (var pair in _undeadInfections.ToArray())
        {
            var infection = pair.Value;
            var victim = _units.FirstOrDefault(u => u.InstanceId == pair.Key && u.IsAlive);
            if (victim is null || Tick >= infection.ExpireTick)
            {
                _undeadInfections.Remove(pair.Key);
                continue;
            }

            if (Tick >= infection.NextPulseTick)
            {
                var source = _units.FirstOrDefault(u => u.InstanceId == infection.SourceInstanceId && u.IsAlive);
                DamageUnitCore(
                    victim,
                    ResolveSpellDamage(victim, infection.Dps),
                    infection.SourceOwner,
                    source,
                    grantBounty: true);
                infection.NextPulseTick = Tick + pulseTicks;
            }
        }
    }

    private void UndeadUpdateCorruption(UndeadCorruptionAuraRule rule)
    {
        var interval = Math.Max(1, ToTicks(rule.PulseIntervalSeconds));
        if (_undeadCorruptionNextPulseTick < 0)
        {
            _undeadCorruptionNextPulseTick = Tick + interval;
            return;
        }

        if (Tick < _undeadCorruptionNextPulseTick)
        {
            return;
        }

        _undeadCorruptionNextPulseTick = Tick + interval;
        var hitByAbility = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in _units.ToArray())
        {
            if (!source.IsAlive)
            {
                continue;
            }

            foreach (var aura in rule.Auras)
            {
                if (aura.UnitId != source.Definition.Id)
                {
                    continue;
                }

                var radiusSquared = aura.Radius * aura.Radius;
                foreach (var victim in _units.ToArray())
                {
                    if (!victim.IsAlive || victim.Owner == source.Owner || IsPhaseShifted(victim) ||
                        (rule.ExcludeMechanical && victim.Definition.IsMechanical) ||
                        (!rule.IncludeAir && victim.EffectiveTargetType == "air") ||
                        UndeadDistSq(source.X, source.Y, victim.X, victim.Y) > radiusSquared + 1e-9)
                    {
                        continue;
                    }

                    if (!hitByAbility.Add(aura.AbilityId + ":" + victim.InstanceId))
                    {
                        continue;
                    }

                    var raw = aura.DamagePerSecond * rule.PulseIntervalSeconds;
                    var damage = rule.DamageType == "spell" ? ResolveSpellDamage(victim, raw) : raw;
                    DamageUnitCore(victim, damage, source.Owner, source, grantBounty: true);
                }
            }
        }
    }

    private void UndeadUpdateBleed(UndeadBleedAuraRule? rule)
    {
        if (rule is null)
        {
            return;
        }

        var interval = Math.Max(1, ToTicks(rule.PulseIntervalSeconds));
        if (_undeadBleedNextPulseTick < 0)
        {
            _undeadBleedNextPulseTick = Tick + interval;
            return;
        }

        if (Tick < _undeadBleedNextPulseTick)
        {
            return;
        }

        _undeadBleedNextPulseTick = Tick + interval;
        var damagePerPulse = -rule.HpRegenDeltaPerSecond * rule.PulseIntervalSeconds;
        if (damagePerPulse <= 0)
        {
            return;
        }

        var victims = new Dictionary<long, (UnitState Victim, UnitState Source)>();
        foreach (var source in _units.ToArray())
        {
            if (!source.IsAlive || source.Definition.Id != rule.UnitId)
            {
                continue;
            }

            var radiusSquared = rule.Radius * rule.Radius;
            foreach (var target in _units)
            {
                if (!target.IsAlive || (rule.EnemyOnly && target.Owner == source.Owner) ||
                    (rule.OrganicOnly && target.Definition.IsMechanical) ||
                    UndeadDistSq(source.X, source.Y, target.X, target.Y) > radiusSquared + 1e-9)
                {
                    continue;
                }

                if (!victims.ContainsKey(target.InstanceId))
                {
                    victims[target.InstanceId] = (target, source);
                }
            }
        }

        foreach (var pair in victims.Values.ToArray())
        {
            DamageUnitCore(pair.Victim, damagePerPulse, pair.Source.Owner, pair.Source, grantBounty: true);
        }
    }

    private void UndeadScheduleLichKingBranch(UnitState caster, UnitState target, int roll)
    {
        var lk = UndeadRulesOf(caster.Owner)?.LichKingProc ?? UndeadActiveRules()?.LichKingProc;
        if (lk is null)
        {
            return;
        }

        var immune = lk.SoulConsumeImmuneAbilityIds.Any(id => target.Definition.AbilityIds.Contains(id));
        var mechanicalImmune = lk.SoulConsumeExcludeMechanical && target.Definition.IsMechanical;
        var executeAt = Tick + ToTicks(lk.ProcDelaySeconds);
        if (roll < lk.SoulConsumeChancePercent && !immune && !mechanicalImmune)
        {
            _undeadLichKingPending.Add(new UndeadPendingProc(
                true,
                executeAt,
                caster.InstanceId,
                caster.Owner,
                target.InstanceId,
                target.X,
                target.Y));
        }
        else if (roll < lk.SoulConsumeChancePercent + lk.DecayChancePercent)
        {
            _undeadLichKingPending.Add(new UndeadPendingProc(
                false,
                executeAt,
                caster.InstanceId,
                caster.Owner,
                target.InstanceId,
                target.X,
                target.Y));
        }
    }

    private void UndeadResolveLichKingPending(UndeadLichKingProcRule rule)
    {
        if (_undeadLichKingPending.Count == 0)
        {
            return;
        }

        var due = _undeadLichKingPending
            .Where(p => Tick >= p.ExecuteAtTick)
            .OrderBy(p => p.ExecuteAtTick)
            .ToList();
        if (due.Count == 0)
        {
            return;
        }

        _undeadLichKingPending.RemoveAll(p => Tick >= p.ExecuteAtTick);
        var pulseTicks = Math.Max(1, ToTicks(1.0));
        foreach (var item in due)
        {
            var target = _units.FirstOrDefault(u => u.InstanceId == item.TargetInstanceId && u.IsAlive);
            if (target is null)
            {
                continue;
            }

            var caster = _units.FirstOrDefault(u => u.InstanceId == item.CasterInstanceId && u.IsAlive);
            if (item.IsSoulConsume)
            {
                var heal = target.Hp * rule.SoulConsumeHealCurrentHpFraction;
                DamageUnitCore(target, rule.SoulConsumeDamage, item.CasterOwner, caster, grantBounty: true);
                if (caster is { IsAlive: true } && heal > 0)
                {
                    caster.Hp = Math.Min(caster.MaxHp, caster.Hp + heal);
                    RecordAbilityFx(AbilityFxKind.UndeadSpell, caster, target, caster.X, caster.Y, target.X, target.Y);
                }
            }
            else
            {
                var duration = target.Definition.IsHero ? rule.DecayHeroDurationSeconds : rule.DecayDurationSeconds;
                _undeadDecayZones.Add(new UndeadDecayZoneState(
                    target.X,
                    target.Y,
                    rule.DecayRadius,
                    item.CasterOwner,
                    item.CasterInstanceId,
                    rule.DecayMaxHpPercentPerSecond / 100.0,
                    rule.DecayIncludeAir,
                    rule.DecayIncludeGround,
                    rule.DecayExcludeMechanical,
                    Tick + pulseTicks,
                    Math.Max(1, (int)Math.Round(duration)),
                    pulseTicks));
            }
        }
    }

    private void UndeadAdvanceDecayZones(UndeadLichKingProcRule rule)
    {
        for (var i = _undeadDecayZones.Count - 1; i >= 0; i--)
        {
            var zone = _undeadDecayZones[i];
            if (zone.RemainingPulses <= 0)
            {
                _undeadDecayZones.RemoveAt(i);
                continue;
            }

            if (Tick < zone.NextPulseTick)
            {
                continue;
            }

            zone.NextPulseTick = Tick + zone.PulseTicks;
            zone.RemainingPulses--;
            var source = _units.FirstOrDefault(u => u.InstanceId == zone.CasterInstanceId && u.IsAlive);
            foreach (var victim in _units.ToArray())
            {
                if (!victim.IsAlive || victim.Owner == zone.Owner ||
                    (zone.ExcludeMechanical && victim.Definition.IsMechanical) ||
                    (!zone.IncludeAir && victim.EffectiveTargetType == "air") ||
                    (!zone.IncludeGround && victim.EffectiveTargetType == "ground") ||
                    IsPhaseShifted(victim) ||
                    UndeadDistSq(zone.X, zone.Y, victim.X, victim.Y) > zone.Radius * zone.Radius + 1e-9)
                {
                    continue;
                }

                DamageUnitCore(
                    victim,
                    ResolveSpellDamage(victim, victim.MaxHp * zone.MaxHpPercentPerSecond),
                    zone.Owner,
                    source,
                    grantBounty: true);
            }
        }
    }

    private static double UndeadDistSq(double ax, double ay, double bx, double by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy;
    }

    private void UndeadPruneUnitTimers()
    {
        _undeadAliveIdsScratch.Clear();
        foreach (var unit in _units)
        {
            if (unit.IsAlive)
            {
                _undeadAliveIdsScratch.Add(unit.InstanceId);
            }
        }

        foreach (var key in _undeadRaiseDeadReadyAt.Keys.Where(k => !_undeadAliveIdsScratch.Contains(k)).ToArray())
        {
            _undeadRaiseDeadReadyAt.Remove(key);
        }

        foreach (var key in _undeadSlowCastReadyAt.Keys.Where(k => !_undeadAliveIdsScratch.Contains(k)).ToArray())
        {
            _undeadSlowCastReadyAt.Remove(key);
        }

        foreach (var key in _undeadBloodCurseReadyAt.Keys.Where(k => !_undeadAliveIdsScratch.Contains(k)).ToArray())
        {
            _undeadBloodCurseReadyAt.Remove(key);
        }

        foreach (var pair in _undeadSlowDebuffs.ToArray())
        {
            if (Tick >= pair.Value.ExpireTick || !_undeadAliveIdsScratch.Contains(pair.Key))
            {
                _undeadSlowDebuffs.Remove(pair.Key);
            }
        }
    }

    private sealed record UndeadCorpseRecord(long Id, FactionId Owner, double X, double Y, long FallenAtTick);

    private sealed record UndeadPendingSpawn(
        FactionId Owner,
        string UnitId,
        double X,
        double Y,
        int BonusAttack,
        int BonusArmor,
        bool RespectPopulationCap,
        bool GrantSpawnProtection,
        int? InheritedTechTier = null);

    private sealed record UndeadSlowDebuffState(long ExpireTick, double MoveFactor, double AttackFactor);

    private sealed class UndeadDotState(
        long targetInstanceId,
        double dps,
        int remainingPulses,
        long nextPulseTick,
        int pulseTicks,
        FactionId owner,
        long sourceInstanceId,
        string groupKey)
    {
        public long TargetInstanceId { get; } = targetInstanceId;
        public double Dps { get; set; } = dps;
        public int RemainingPulses { get; set; } = remainingPulses;
        public long NextPulseTick { get; set; } = nextPulseTick;
        public int PulseTicks { get; } = pulseTicks;
        public FactionId Owner { get; set; } = owner;
        public long SourceInstanceId { get; set; } = sourceInstanceId;
        public string GroupKey { get; } = groupKey;
    }

    private sealed class UndeadInfectionState(
        double dps,
        long expireTick,
        long nextPulseTick,
        FactionId sourceOwner,
        long sourceInstanceId)
    {
        public double Dps { get; set; } = dps;
        public long ExpireTick { get; set; } = expireTick;
        public long NextPulseTick { get; set; } = nextPulseTick;
        public FactionId SourceOwner { get; } = sourceOwner;
        public long SourceInstanceId { get; } = sourceInstanceId;
    }

    private sealed record UndeadPendingProc(
        bool IsSoulConsume,
        long ExecuteAtTick,
        long CasterInstanceId,
        FactionId CasterOwner,
        long TargetInstanceId,
        double X,
        double Y);

    private sealed class UndeadDecayZoneState(
        double x,
        double y,
        double radius,
        FactionId owner,
        long casterInstanceId,
        double maxHpFractionPerSecond,
        bool includeAir,
        bool includeGround,
        bool excludeMechanical,
        long nextPulseTick,
        int remainingPulses,
        int pulseTicks)
    {
        public double X { get; } = x;
        public double Y { get; } = y;
        public double Radius { get; } = radius;
        public FactionId Owner { get; } = owner;
        public long CasterInstanceId { get; } = casterInstanceId;
        public double MaxHpPercentPerSecond { get; } = maxHpFractionPerSecond;
        public bool IncludeAir { get; } = includeAir;
        public bool IncludeGround { get; } = includeGround;
        public bool ExcludeMechanical { get; } = excludeMechanical;
        public long NextPulseTick { get; set; } = nextPulseTick;
        public int RemainingPulses { get; set; } = remainingPulses;
        public int PulseTicks { get; } = pulseTicks;
    }
}
