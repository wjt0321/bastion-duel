using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>
/// Presentation-only 2D collision body and soft-separation solver for battle units.
/// Gives each unit a deterministic visual collision radius and spreads overlapping
/// squads across the central bridge corridor without mutating simulation coordinates,
/// combat ranges, balance, or RNG state.
/// </summary>
public static class UnitCrowdPresentation
{
    /// <summary>Walkable visual corridor top inside the painted bridge curbs (420..676).</summary>
    public const double CorridorTop = 444.0;

    /// <summary>Walkable visual corridor bottom inside the painted bridge curbs (420..676).</summary>
    public const double CorridorBottom = 652.0;

    public const double SmallCollisionRadius = 17.0;
    public const double MediumCollisionRadius = 22.0;
    public const double LargeCollisionRadius = 28.0;
    public const double MaxCollisionRadius = LargeCollisionRadius;

    /// <summary>Returns the visual collision radius (in arena pixels) for a unit archetype.</summary>
    public static double CollisionRadiusFor(UnitDefinition definition)
    {
        if (definition.IsLegendary || definition.IsHero || definition.MaxHp >= 1200)
        {
            return LargeCollisionRadius;
        }

        if (definition.IsFlying)
        {
            return MediumCollisionRadius;
        }

        if (definition.IsMechanical || definition.MaxHp >= 550 || definition.BountyGold >= 28)
        {
            return MediumCollisionRadius;
        }

        return SmallCollisionRadius;
    }
}

/// <summary>
/// Stateful per-tick crowd separation solver used by the view layer.
/// Maintains smooth per-unit visual offsets from logical coordinates so units
/// form readable ranks across the road width instead of stacking on a single point.
/// </summary>
public sealed class UnitCrowdSolver
{
    private const int SolverIterations = 3;
    private const double MaxOffsetX = 42.0;
    private const double MaxStepDelta = 11.0;
    private const double OffsetSpringX = 0.08;
    private const double OffsetSpringY = 0.015;

    private readonly Dictionary<long, (double OffsetX, double OffsetY)> _offsets = new();
    private readonly List<UnitState> _groundLayer = new();
    private readonly List<UnitState> _airLayer = new();
    private readonly HashSet<long> _aliveIds = new();
    private readonly List<long> _staleIds = new();
    private double[] _posX = Array.Empty<double>();
    private double[] _posY = Array.Empty<double>();
    private double[] _pushX = Array.Empty<double>();
    private double[] _pushY = Array.Empty<double>();

    public int TrackedUnitCount => _offsets.Count;

    public void Reset()
    {
        _offsets.Clear();
        _groundLayer.Clear();
        _airLayer.Clear();
        _aliveIds.Clear();
        _staleIds.Clear();
    }

    public (double X, double Y) GetVisualWorldPos(UnitState unit)
    {
        if (_offsets.TryGetValue(unit.InstanceId, out var offset))
        {
            return ClampToCorridor(unit.X + offset.OffsetX, unit.Y + offset.OffsetY);
        }

        return ClampToCorridor(unit.X, unit.Y);
    }

    public (double OffsetX, double OffsetY) GetOffset(long instanceId) =>
        _offsets.TryGetValue(instanceId, out var offset) ? offset : (0.0, 0.0);

    /// <summary>
    /// Advances separation by one simulation tick for all living units.
    /// Ground and flying units are separated in independent layers.
    /// </summary>
    public void Step(IReadOnlyList<UnitState> units)
    {
        _aliveIds.Clear();
        _groundLayer.Clear();
        _airLayer.Clear();

        for (var i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            if (!unit.IsAlive)
            {
                continue;
            }

            _aliveIds.Add(unit.InstanceId);
            if (!_offsets.ContainsKey(unit.InstanceId))
            {
                _offsets[unit.InstanceId] = InitialSpreadOffset(unit);
            }

            if (unit.Definition.IsFlying)
            {
                _airLayer.Add(unit);
            }
            else
            {
                _groundLayer.Add(unit);
            }
        }

        PruneStaleOffsets();
        SolveLayer(_groundLayer);
        SolveLayer(_airLayer);
    }

    private static (double OffsetX, double OffsetY) InitialSpreadOffset(UnitState unit)
    {
        // Give newly spawned units a tiny deterministic vertical seed so units
        // arriving on the exact same spawn coordinate separate cleanly on tick 1.
        var slot = (int)(unit.InstanceId % 5) - 2;
        return (0.0, slot * 6.0);
    }

    private void PruneStaleOffsets()
    {
        if (_offsets.Count == _aliveIds.Count)
        {
            return;
        }

        _staleIds.Clear();
        foreach (var id in _offsets.Keys)
        {
            if (!_aliveIds.Contains(id))
            {
                _staleIds.Add(id);
            }
        }

        for (var i = 0; i < _staleIds.Count; i++)
        {
            _offsets.Remove(_staleIds[i]);
        }
    }

    private void EnsureBuffers(int count)
    {
        if (_posX.Length >= count)
        {
            return;
        }

        var nextSize = Math.Max(count, Math.Max(32, _posX.Length * 2));
        _posX = new double[nextSize];
        _posY = new double[nextSize];
        _pushX = new double[nextSize];
        _pushY = new double[nextSize];
    }

    private static int CompareForSweep(UnitState a, UnitState b)
    {
        var cmp = a.X.CompareTo(b.X);
        return cmp != 0 ? cmp : a.InstanceId.CompareTo(b.InstanceId);
    }

    private void SolveLayer(List<UnitState> layer)
    {
        var count = layer.Count;
        if (count == 0)
        {
            return;
        }

        layer.Sort(CompareForSweep);
        EnsureBuffers(count);

        for (var i = 0; i < count; i++)
        {
            var unit = layer[i];
            var prev = _offsets[unit.InstanceId];
            // Gently relax horizontal offset back toward the logical front line while
            // letting vertical rank positions stay stable across the corridor.
            var relaxedX = prev.OffsetX * (1.0 - OffsetSpringX);
            var relaxedY = prev.OffsetY * (1.0 - OffsetSpringY);
            var clamped = ClampToCorridor(unit.X + relaxedX, unit.Y + relaxedY);
            _posX[i] = clamped.X;
            _posY[i] = clamped.Y;
        }

        if (count >= 2)
        {
            for (var iter = 0; iter < SolverIterations; iter++)
            {
                Array.Clear(_pushX, 0, count);
                Array.Clear(_pushY, 0, count);

                for (var i = 0; i < count; i++)
                {
                    var a = layer[i];
                    var rA = UnitCrowdPresentation.CollisionRadiusFor(a.Definition);
                    var maxReachX = rA + UnitCrowdPresentation.MaxCollisionRadius + MaxOffsetX * 2.0;

                    for (var j = i + 1; j < count; j++)
                    {
                        var b = layer[j];
                        if (b.X - a.X >= maxReachX)
                        {
                            break;
                        }

                        var minDist = rA + UnitCrowdPresentation.CollisionRadiusFor(b.Definition);
                        var dx = _posX[j] - _posX[i];
                        if (Math.Abs(dx) >= minDist)
                        {
                            continue;
                        }

                        var dy = _posY[j] - _posY[i];
                        if (Math.Abs(dy) >= minDist)
                        {
                            continue;
                        }

                        var distSq = dx * dx + dy * dy;
                        if (distSq >= minDist * minDist)
                        {
                            continue;
                        }

                        var sameFaction = a.Owner == b.Owner;
                        double nx;
                        double ny;
                        double overlap;

                        if (distSq < 1e-8)
                        {
                            overlap = minDist;
                            var detSignY = (((a.InstanceId * 31 + b.InstanceId * 17) & 1) == 0) ? 1.0 : -1.0;
                            if (_posY[i] <= UnitCrowdPresentation.CorridorTop + 10.0)
                            {
                                detSignY = 1.0;
                            }
                            else if (_posY[i] >= UnitCrowdPresentation.CorridorBottom - 10.0)
                            {
                                detSignY = -1.0;
                            }

                            if (sameFaction)
                            {
                                var detSignX = (((a.InstanceId + b.InstanceId) & 2) == 0) ? 1.0 : -1.0;
                                nx = 0.25 * detSignX;
                                ny = 0.968 * detSignY;
                            }
                            else
                            {
                                var hostileSignX = a.Owner == FactionId.Player ? 1.0 : -1.0;
                                nx = 0.92 * hostileSignX;
                                ny = 0.39 * detSignY;
                            }
                        }
                        else
                        {
                            var dist = Math.Sqrt(distSq);
                            overlap = minDist - dist;
                            nx = dx / dist;
                            ny = dy / dist;
                        }

                        double sepX;
                        double sepY;
                        if (sameFaction)
                        {
                            // Spread allies primarily along the road height so frontlines form
                            // wide readable ranks instead of collapsing into a narrow strip.
                            if (Math.Abs(ny) < 0.42)
                            {
                                var midY = (_posY[i] + _posY[j]) * 0.5;
                                var roomBelow = UnitCrowdPresentation.CorridorBottom - midY;
                                var roomAbove = midY - UnitCrowdPresentation.CorridorTop;
                                double slideDir;
                                if (Math.Abs(roomBelow - roomAbove) > 18.0)
                                {
                                    slideDir = roomBelow > roomAbove ? 1.0 : -1.0;
                                }
                                else
                                {
                                    slideDir = (((a.InstanceId + b.InstanceId) & 1) == 0) ? 1.0 : -1.0;
                                }

                                ny += slideDir * 0.55;
                                var len = Math.Sqrt(nx * nx + ny * ny);
                                nx /= len;
                                ny /= len;
                            }

                            const double allyStrength = 0.48;
                            sepX = nx * overlap * allyStrength * 0.55;
                            sepY = ny * overlap * allyStrength * 1.05;
                        }
                        else
                        {
                            // Keep opposing squads from clipping through each other on contact.
                            const double hostileStrength = 0.62;
                            var rawX = nx * overlap * hostileStrength;
                            if (a.Owner == FactionId.Player && b.Owner == FactionId.Enemy)
                            {
                                rawX = Math.Abs(rawX);
                            }
                            else if (a.Owner == FactionId.Enemy && b.Owner == FactionId.Player)
                            {
                                rawX = -Math.Abs(rawX);
                            }

                            sepX = rawX;
                            sepY = ny * overlap * hostileStrength * 0.65;
                        }

                        _pushX[i] -= sepX * 0.5;
                        _pushY[i] -= sepY * 0.5;
                        _pushX[j] += sepX * 0.5;
                        _pushY[j] += sepY * 0.5;
                    }
                }

                for (var i = 0; i < count; i++)
                {
                    var unit = layer[i];
                    var nextX = _posX[i] + _pushX[i];
                    var nextY = _posY[i] + _pushY[i];
                    // Keep horizontal drift bounded around the logical combat position.
                    nextX = Math.Clamp(nextX, unit.X - MaxOffsetX, unit.X + MaxOffsetX);
                    var clamped = ClampToCorridor(nextX, nextY);
                    _posX[i] = clamped.X;
                    _posY[i] = clamped.Y;
                }
            }
        }

        for (var i = 0; i < count; i++)
        {
            var unit = layer[i];
            var prev = _offsets[unit.InstanceId];
            var targetOffsetX = Math.Clamp(_posX[i] - unit.X, -MaxOffsetX, MaxOffsetX);
            var targetOffsetY = _posY[i] - unit.Y;

            // Smooth per-tick velocity limit prevents sudden jitter in dense clashes.
            var dOffX = targetOffsetX - prev.OffsetX;
            var dOffY = targetOffsetY - prev.OffsetY;
            var deltaSq = dOffX * dOffX + dOffY * dOffY;
            if (deltaSq > MaxStepDelta * MaxStepDelta)
            {
                var scale = MaxStepDelta / Math.Sqrt(deltaSq);
                dOffX *= scale;
                dOffY *= scale;
            }

            var finalPos = ClampToCorridor(
                unit.X + Math.Clamp(prev.OffsetX + dOffX, -MaxOffsetX, MaxOffsetX),
                unit.Y + prev.OffsetY + dOffY);
            _offsets[unit.InstanceId] = (finalPos.X - unit.X, finalPos.Y - unit.Y);
        }
    }

    private static (double X, double Y) ClampToCorridor(double x, double y) => (
        Math.Clamp(x, BattleGeometry.PlayerCastleFrontX + 1.0, BattleGeometry.EnemyCastleFrontX - 1.0),
        Math.Clamp(y, UnitCrowdPresentation.CorridorTop, UnitCrowdPresentation.CorridorBottom));
}
