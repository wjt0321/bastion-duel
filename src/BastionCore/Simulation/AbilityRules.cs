using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Pure, deterministic passive-ability primitives shared by BattleSimulation.
/// Percent chances use a 1..100 inclusive roll; callers convert AEev's stored
/// ratio (0.10/0.15) to percent before rolling.
/// </summary>
public static class AbilityRules
{
    public static bool RollSucceeds(int roll, double chancePercent) =>
        chancePercent > 0 && roll <= chancePercent;

    public static bool Evades(double chancePercent, ref DeterministicRng rng) =>
        RollSucceeds(rng.NextInt(1, 100), chancePercent);

    public static bool Reflects(double chancePercent, ref DeterministicRng rng) =>
        RollSucceeds(rng.NextInt(1, 100), chancePercent);

    /// <summary>
    /// Ranged pierce weapons (missile/msplash/mbounce/mline/artillery) can be
    /// reflected by Adef; melee (normal) and instant attacks cannot.
    /// </summary>
    public static bool IsRangedPierce(AttackProfile attack) =>
        attack.Type == AttackType.Pierce &&
        attack.WeaponKind is not ("normal" or "instant" or "");

    public static double DefenseWeaponFactor(DefenseRule? defense, AttackType attackType) =>
        (defense, attackType) switch
        {
            (null, _) => 1.0,
            ({ }, _) when attackType == AttackType.Pierce => defense.PierceDamageFactor,
            ({ }, _) when attackType is AttackType.Magic or AttackType.Spells => defense.MagicSpellDamageFactor,
            _ => 1.0,
        };

    /// <summary>
    /// A0AH/AIsr spell resistance: multiplies only spell damage by the frozen
    /// adopted factor (h027: 0.30). Weapon attacks — including magic weapon
    /// attacks — never call this primitive; they only take Adef.
    /// </summary>
    public static double ApplySpellResistance(double raw, UnitAbilityRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!double.IsFinite(raw) || raw < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(raw));
        }

        return raw * (rules.SpellResistance?.SpellDamageFactor ?? 1.0);
    }

    /// <summary>
    /// A0DY/Assk hardened skin: applied only to a positive weapon-damage
    /// instance after Adef and the armor factor (including A0DW aura armor):
    /// max(raw - 35, 15). The floor may raise a low positive hit to 15; a zero
    /// hit is not a damage instance and stays zero. Spells never call this.
    /// </summary>
    public static double ApplyFlatDamageRule(double raw, FlatDamageRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!double.IsFinite(raw) || raw < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(raw));
        }

        return raw <= 0 ? 0.0 : Math.Max(raw - rule.FlatReduction, rule.MinimumDamage);
    }

    /// <summary>
    /// A0DW/AHad recipients for one living source: living same-owner, same-lane
    /// ground (non-flying) units within the inclusive radius, source itself
    /// included, in the roster order of <paramref name="units"/>. Callers grant
    /// the bonus non-stackingly (max) so multiple sources never add up.
    /// </summary>
    public static IReadOnlyList<UnitState> SelectAuraRecipients(
        UnitState source,
        double radius,
        IReadOnlyList<UnitState> units,
        bool includeFlying = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(units);
        if (!source.IsAlive || !double.IsFinite(radius) || radius <= 0)
        {
            return Array.Empty<UnitState>();
        }

        var radiusSquared = radius * radius;
        var recipients = new List<UnitState>();
        foreach (var candidate in units)
        {
            if (!candidate.IsAlive ||
                candidate.Owner != source.Owner ||
                candidate.Lane != source.Lane ||
                (!includeFlying && candidate.Definition.IsFlying))
            {
                continue;
            }

            var dx = candidate.X - source.X;
            var dy = candidate.Y - source.Y;
            if (dx * dx + dy * dy > radiusSquared + 1e-9)
            {
                continue;
            }

            recipients.Add(candidate);
        }

        return recipients.AsReadOnly();
    }

    /// <summary>
    /// Chain lightning (AOcl) damage at a zero-based jump index:
    /// first × (1 - falloff)^index. A05X's DataC is the per-jump damage
    /// reduction ratio (0.25 → ×0.75 per jump): 150, 112.5, 84.375, ...
    /// </summary>
    public static double ChainStep(double first, double falloff, int index)
    {
        if (!double.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!double.IsFinite(falloff) || falloff < 0 || falloff >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(falloff));
        }

        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return first * Math.Pow(1.0 - falloff, index);
    }

    /// <summary>
    /// Ordered AOcl bounce targets for a single trigger. <paramref name="first"/>
    /// is the current attack target (the 150-damage first hit); every later jump
    /// is the nearest still-unhit living same-lane enemy within
    /// <paramref name="radius"/> of the previously hit target, exact ties broken
    /// by ascending InstanceId. At most <paramref name="max"/> targets are
    /// returned, including the first one.
    ///
    /// The first target must itself be a legal chain target (alive, hostile,
    /// same lane, not the source); otherwise the result is empty. A primary
    /// already killed by the weapon hit or an earlier orb therefore fizzles
    /// instead of being replaced by a new first target. Candidates are not
    /// re-selected after damage: the caller resolves the returned list in order.
    /// Target-type legality comes from the triggered rule, so callers pass only
    /// units whose TargetType that rule allows.
    /// </summary>
    public static IReadOnlyList<UnitState> SelectChainTargets(
        UnitState source,
        UnitState first,
        int max,
        double radius,
        IReadOnlyList<UnitState> units)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(units);
        if (max <= 0 || !IsChainTarget(source, first))
        {
            return Array.Empty<UnitState>();
        }

        var chain = new List<UnitState>(Math.Min(max, units.Count + 1)) { first };
        var radiusSquared = double.IsFinite(radius) && radius > 0 ? radius * radius : 0.0;
        while (chain.Count < max)
        {
            var previous = chain[^1];
            UnitState? best = null;
            var bestDistanceSquared = double.PositiveInfinity;
            foreach (var candidate in units)
            {
                if (!IsChainTarget(source, candidate) || chain.Contains(candidate))
                {
                    continue;
                }

                var dx = candidate.X - previous.X;
                var dy = candidate.Y - previous.Y;
                var distanceSquared = dx * dx + dy * dy;
                // Same inclusive-radius tolerance as FindPeriodicTarget.
                if (distanceSquared > radiusSquared + 1e-9)
                {
                    continue;
                }

                if (best is null ||
                    distanceSquared < bestDistanceSquared ||
                    (distanceSquared == bestDistanceSquared &&
                     candidate.InstanceId < best.InstanceId))
                {
                    best = candidate;
                    bestDistanceSquared = distanceSquared;
                }
            }

            if (best is null)
            {
                break;
            }

            chain.Add(best);
        }

        return chain.AsReadOnly();
    }

    private static bool IsChainTarget(UnitState source, UnitState candidate) =>
        candidate.IsAlive &&
        !ReferenceEquals(candidate, source) &&
        candidate.Owner != source.Owner &&
        candidate.Lane == source.Lane;
}
