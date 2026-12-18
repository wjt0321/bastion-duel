using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Read-only projectile snapshot for presentation and replay fingerprints.
/// Coordinates are in the 2880-wide single-lane arena world space (drawn in a 1920x1080 viewport).
/// </summary>
public sealed record ProjectileSnapshot(
    long ProjectileId,
    string AbilityId,
    FactionId Owner,
    BattleLane Lane,
    long CasterInstanceId,
    long TargetInstanceId,
    double X,
    double Y,
    double Speed);

/// <summary>
/// Homing projectiles for periodic abilities and placed staves.
/// Projectiles track their target only: if the target dies they
/// fizzle without retargeting; if the caster dies they keep flying and still
/// credit the caster's faction on impact.
/// </summary>
public sealed class ProjectileBoard
{
    private sealed class TrackedProjectile
    {
        public required long ProjectileId { get; init; }
        public required UnitState Target { get; init; }
        public required FactionId Owner { get; init; }
        public required string AbilityId { get; init; }
        public required double Speed { get; init; }
        public UnitState? Caster { get; init; }
        public PeriodicAbilityRule? Rule { get; init; }
        public double ItemDamage { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    private readonly List<TrackedProjectile> _active = new();
    private long _nextProjectileId;

    public IReadOnlyList<ProjectileSnapshot> Snapshots =>
        _active.Select(projectile => new ProjectileSnapshot(
            ProjectileId: projectile.ProjectileId,
            AbilityId: projectile.AbilityId,
            Owner: projectile.Owner,
            Lane: projectile.Caster?.Lane ?? projectile.Target.Lane,
            CasterInstanceId: projectile.Caster?.InstanceId ?? 0,
            TargetInstanceId: projectile.Target.InstanceId,
            X: projectile.X,
            Y: projectile.Y,
            Speed: projectile.Speed)).ToArray();

    public long Launch(UnitState caster, UnitState target, PeriodicAbilityRule rule)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(rule);
        if (!caster.IsAlive || !target.IsAlive || !double.IsFinite(rule.MissileSpeed) || rule.MissileSpeed <= 0)
        {
            return 0;
        }

        _nextProjectileId++;
        _active.Add(new TrackedProjectile
        {
            ProjectileId = _nextProjectileId,
            Owner = caster.Owner,
            AbilityId = rule.AbilityId,
            Speed = rule.MissileSpeed,
            Caster = caster,
            Target = target,
            Rule = rule,
            X = caster.X,
            Y = caster.Y,
        });
        return _nextProjectileId;
    }

    internal void LaunchStaff(FactionId owner, PlacedItem source, UnitState target,
        string abilityId, double damage, double speed)
    {
        _active.Add(new TrackedProjectile
        {
            ProjectileId = ++_nextProjectileId,
            Target = target,
            Owner = owner,
            AbilityId = abilityId,
            Speed = speed,
            ItemDamage = damage,
            X = source.X,
            Y = source.Y,
        });
    }

    public void Step(double dt, Action<UnitState, UnitState, PeriodicAbilityRule> onHit,
        Action<FactionId, UnitState, double>? onItemHit = null)
    {
        ArgumentNullException.ThrowIfNull(onHit);
        for (var index = 0; index < _active.Count; index++)
        {
            var projectile = _active[index];
            if (!projectile.Target.IsAlive)
            {
                _active.RemoveAt(index);
                index--;
                continue;
            }

            var dx = projectile.Target.X - projectile.X;
            var dy = projectile.Target.Y - projectile.Y;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            var stepDistance = projectile.Speed * dt;
            if (distance <= stepDistance + 1e-9 || distance <= 1e-9)
            {
                projectile.X = projectile.Target.X;
                projectile.Y = projectile.Target.Y;
                _active.RemoveAt(index);
                index--;
                if (projectile.Caster is { } caster && projectile.Rule is { } rule)
                {
                    onHit(caster, projectile.Target, rule);
                }
                else
                {
                    ArgumentNullException.ThrowIfNull(onItemHit);
                    onItemHit(projectile.Owner, projectile.Target, projectile.ItemDamage);
                }
            }
            else
            {
                projectile.X += dx / distance * stepDistance;
                projectile.Y += dy / distance * stepDistance;
            }
        }
    }
}
