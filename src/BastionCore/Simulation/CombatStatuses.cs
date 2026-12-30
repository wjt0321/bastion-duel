namespace BastionDuel.Core.Simulation;

public enum CombatStatusKind
{
    Burn,
    Stun,
}

/// <summary>
/// Read-only status snapshot for presentation and replay fingerprints.
/// RemainingTicks/TotalTicks are fixed 25 Hz ticks; NextTickInTicks counts
/// down to the next damage-over-time application (equal to RemainingTicks on
/// the final tick of a burn). DamagePerTick is the amount applied on each
/// burn damage tick (every 25 ticks here), not per simulation tick.
/// </summary>
public sealed record StatusSnapshot(
    long UnitInstanceId,
    CombatStatusKind Kind,
    string StatusId,
    string AbilityId,
    int RemainingTicks,
    int TotalTicks,
    int NextTickInTicks,
    double DamagePerTick,
    long SourceInstanceId);

/// <summary>
/// Deterministic per-unit negative status tracker. Same-name burns refresh
/// their duration and update the kill source without stacking; A07B's
/// NegativeStatusResistance scales the applied burn/stun duration.
/// </summary>
public sealed class UnitStatusBoard
{
    private sealed class BurnState
    {
        public required string StatusId { get; init; }
        public required string AbilityId { get; init; }
        public required UnitState Source { get; init; }
        public required int RemainingTicks { get; set; }
        public required int TotalTicks { get; init; }
        public required int IntervalTicks { get; init; }
        public required int NextTickInTicks { get; set; }
        public required double DamagePerTick { get; init; }
    }

    private sealed class UnitStatusState
    {
        public required UnitState Owner { get; init; }
        public int StunTotalTicks;
        public string StunStatusId = string.Empty;
        public string StunAbilityId = string.Empty;
        public readonly Dictionary<string, BurnState> Burns = new(StringComparer.Ordinal);
    }

    private static readonly IReadOnlyList<StatusSnapshot> EmptyStatuses = Array.Empty<StatusSnapshot>();
    private readonly Dictionary<long, UnitStatusState> _byUnit = new();

    /// <summary>
    /// Applies or refreshes a same-name burn. damagePerTick is the amount dealt
    /// on each burn damage tick (every intervalTicks), not per simulation tick.
    /// </summary>
    public void ApplyBurn(
        UnitState target,
        UnitState source,
        string statusId,
        string abilityId,
        double damagePerTick,
        int durationTicks,
        int intervalTicks)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        if (!target.IsAlive ||
            !double.IsFinite(damagePerTick) ||
            damagePerTick <= 0 ||
            durationTicks <= 0 ||
            intervalTicks <= 0)
        {
            return;
        }

        var factor = target.Definition.Abilities.NegativeStatusResistance?.DurationFactor ?? 1.0;
        var adjustedTicks = ScaleDuration(durationTicks, factor);
        // A07B halves the total burn duration (150 -> 75 ticks) while keeping
        // the 1-second damage cadence, yielding 3 ticks instead of 6.
        var adjustedInterval = Math.Min(intervalTicks, adjustedTicks);
        if (adjustedTicks <= 0 || adjustedInterval <= 0)
        {
            return;
        }

        var state = GetOrCreate(target);
        state.Burns[statusId] = new BurnState
        {
            StatusId = statusId,
            AbilityId = abilityId,
            Source = source,
            RemainingTicks = adjustedTicks,
            TotalTicks = adjustedTicks,
            IntervalTicks = adjustedInterval,
            NextTickInTicks = adjustedInterval,
            DamagePerTick = damagePerTick,
        };
    }

    public void ApplyStun(UnitState target, string statusId, string abilityId, int durationTicks)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsAlive || durationTicks <= 0)
        {
            return;
        }

        var factor = target.Definition.Abilities.NegativeStatusResistance?.DurationFactor ?? 1.0;
        var adjustedTicks = ScaleDuration(durationTicks, factor);
        if (adjustedTicks <= 0)
        {
            return;
        }

        var state = GetOrCreate(target);
        if (adjustedTicks >= target.StunTicksRemaining)
        {
            state.StunTotalTicks = adjustedTicks;
            state.StunStatusId = statusId;
            state.StunAbilityId = abilityId;
        }

        // BattleSimulation.UpdateUnits owns the per-tick stun countdown so a
        // stun applied during this tick lasts the full number of upcoming ticks.
        target.StunTicksRemaining = Math.Max(target.StunTicksRemaining, adjustedTicks);
    }

    public void Advance(
        IReadOnlyList<UnitState> units,
        Action<UnitState, UnitState, double> applySpellDamage)
    {
        ArgumentNullException.ThrowIfNull(applySpellDamage);
        AdvanceWithKind(units, (source, target, damage, _) => applySpellDamage(source, target, damage));
    }

    /// <summary>
    /// Same deterministic burn advance as <see cref="Advance"/>, additionally passing
    /// the status id to the damage callback so presentation can tag DoT element hints
    /// without touching damage math or RNG (iteration 82 A1).
    /// </summary>
    public void AdvanceWithKind(
        IReadOnlyList<UnitState> units,
        Action<UnitState, UnitState, double, string> applyStatusDamage)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(applyStatusDamage);
        if (_byUnit.Count == 0)
        {
            return;
        }

        var aliveIds = new HashSet<long>();
        foreach (var unit in units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            aliveIds.Add(unit.InstanceId);
            if (!_byUnit.TryGetValue(unit.InstanceId, out var state))
            {
                continue;
            }

            foreach (var burn in state.Burns.Values.ToArray())
            {
                burn.RemainingTicks--;
                burn.NextTickInTicks--;
                if (burn.NextTickInTicks <= 0)
                {
                    burn.NextTickInTicks = burn.IntervalTicks;
                    if (unit.IsAlive)
                    {
                        applyStatusDamage(burn.Source, unit, burn.DamagePerTick, burn.StatusId);
                    }
                }

                if (burn.RemainingTicks <= 0)
                {
                    state.Burns.Remove(burn.StatusId);
                }
            }
        }

        // A burn tick can kill its own owner during this Advance. Drop statuses
        // for dead units in the same tick as well as for units that already left
        // the roster, so GetStatuses never reports a dead unit's burn.
        foreach (var unitId in _byUnit.Keys.ToArray())
        {
            if (!aliveIds.Contains(unitId) || !_byUnit[unitId].Owner.IsAlive)
            {
                _byUnit.Remove(unitId);
            }
        }
    }

    public IReadOnlyList<StatusSnapshot> GetStatuses(long unitInstanceId)
    {
        if (!_byUnit.TryGetValue(unitInstanceId, out var state) || !state.Owner.IsAlive)
        {
            return EmptyStatuses;
        }

        var result = new List<StatusSnapshot>();
        if (state.Owner.IsAlive && state.Owner.StunTicksRemaining > 0)
        {
            result.Add(new StatusSnapshot(
                UnitInstanceId: unitInstanceId,
                Kind: CombatStatusKind.Stun,
                StatusId: state.StunStatusId,
                AbilityId: state.StunAbilityId,
                RemainingTicks: state.Owner.StunTicksRemaining,
                TotalTicks: state.StunTotalTicks,
                NextTickInTicks: 0,
                DamagePerTick: 0.0,
                SourceInstanceId: 0));
        }

        foreach (var burn in state.Burns.Values.OrderBy(burn => burn.StatusId, StringComparer.Ordinal))
        {
            if (burn.RemainingTicks <= 0)
            {
                continue;
            }

            result.Add(new StatusSnapshot(
                UnitInstanceId: unitInstanceId,
                Kind: CombatStatusKind.Burn,
                StatusId: burn.StatusId,
                AbilityId: burn.AbilityId,
                RemainingTicks: burn.RemainingTicks,
                TotalTicks: burn.TotalTicks,
                NextTickInTicks: burn.NextTickInTicks,
                DamagePerTick: burn.DamagePerTick,
                SourceInstanceId: burn.Source.InstanceId));
        }

        return result;
    }

    private UnitStatusState GetOrCreate(UnitState owner)
    {
        if (!_byUnit.TryGetValue(owner.InstanceId, out var state))
        {
            state = new UnitStatusState { Owner = owner };
            _byUnit.Add(owner.InstanceId, state);
        }

        return state;
    }

    private static int ScaleDuration(int baseTicks, double factor) =>
        Math.Max(0, (int)Math.Round(baseTicks * factor, MidpointRounding.AwayFromZero));
}

/// <summary>
/// Deterministic per-tick armor-aura snapshot. Recompute() clears every bonus
/// and rebuilds from the current roster: each living A0DW/AHad source grants
/// its ArmorBonus to the living same-owner, same-lane ground recipients within
/// radius (AbilityRules.SelectAuraRecipients), and multiple sources never
/// stack: a recipient keeps the maximum single-source bonus. There is no RNG;
/// the roster order is stable, so the recomputed snapshot is deterministic.
/// The snapshot changes only at a recompute: a source or recipient that dies
/// or leaves during a tick is dropped on the next tick's recompute. The board
/// is owned per BattleSimulation, so a new battle starts with no stale bonuses.
/// </summary>
public sealed class UnitArmorAuraBoard
{
    private readonly Dictionary<long, (UnitState Owner, double Bonus)> _byUnit = new();

    public void Recompute(IReadOnlyList<UnitState> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        _byUnit.Clear();
        foreach (var source in units)
        {
            var aura = source.Definition.Abilities.ArmorAura;
            if (aura is null || !source.IsAlive)
            {
                continue;
            }

            var includeFlying = aura.Targets.Contains("air", StringComparer.OrdinalIgnoreCase);
            foreach (var recipient in AbilityRules.SelectAuraRecipients(source, aura.Radius, units, includeFlying))
            {
                var bonus = _byUnit.TryGetValue(recipient.InstanceId, out var existing)
                    ? Math.Max(existing.Bonus, aura.ArmorBonus)
                    : aura.ArmorBonus;
                _byUnit[recipient.InstanceId] = (recipient, bonus);
            }
        }
    }

    public double GetBonusArmor(long unitInstanceId) =>
        _byUnit.TryGetValue(unitInstanceId, out var entry) && entry.Owner.IsAlive
            ? entry.Bonus
            : 0.0;
}
