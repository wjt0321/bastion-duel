using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class UnitCrowdPresentationTests
{
    private static UnitDefinition MakeUnitDef(
        string id,
        int maxHp = 300,
        bool isFlying = false,
        bool isMechanical = false,
        bool isLegendary = false,
        int bountyGold = 10) =>
        new(
            Id: id,
            Name: id,
            Race: "Human",
            MaxHp: maxHp,
            Armor: 0,
            ArmorType: ArmorType.Medium,
            Attacks:
            [
                new AttackProfile(
                    Type: AttackType.Normal,
                    Dice: 1,
                    Sides: 4,
                    Plus: 10,
                    CooldownSeconds: 1.0,
                    Range: 100,
                    Targets: ["ground"],
                    WeaponKind: "normal",
                    MinRange: 0,
                    SplashTargets: [],
                    FullDamageArea: 0,
                    HalfDamageArea: 0,
                    QuarterDamageArea: 0,
                    HalfDamageFactor: 0,
                    QuarterDamageFactor: 0,
                    TargetCount: 1,
                    DamageLoss: 0,
                    SpillDistance: 0,
                    SpillRadius: 0),
            ],
            MoveSpeed: 220,
            SpawnIntervalSeconds: 10,
            BountyGold: bountyGold,
            HpRegen: 0,
            IsFlying: isFlying,
            TargetType: isFlying ? "air" : "ground",
            MoveType: isFlying ? "fly" : "foot",
            AbilityIds: [],
            Passives: [],
            Abilities: new UnitAbilityRules([], [], [], null, null, null, null, null, [], [], [], []))
        {
            IsMechanical = isMechanical,
            IsLegendary = isLegendary,
        };

    private static UnitState MakeUnit(
        long id,
        FactionId owner,
        UnitDefinition def,
        double x,
        double y) =>
        new(id, owner, def, BattleLane.Single, x, y);

    [Fact]
    public void CollisionRadius_ScalesByArchetypeSize()
    {
        var footman = MakeUnitDef("foot", maxHp: 300);
        var knight = MakeUnitDef("knight", maxHp: 700);
        var tank = MakeUnitDef("tank", maxHp: 800, isMechanical: true);
        var gryphon = MakeUnitDef("fly", maxHp: 400, isFlying: true);
        var titan = MakeUnitDef("titan", maxHp: 1800, isLegendary: true);

        Assert.Equal(UnitCrowdPresentation.SmallCollisionRadius, UnitCrowdPresentation.CollisionRadiusFor(footman));
        Assert.Equal(UnitCrowdPresentation.MediumCollisionRadius, UnitCrowdPresentation.CollisionRadiusFor(knight));
        Assert.Equal(UnitCrowdPresentation.MediumCollisionRadius, UnitCrowdPresentation.CollisionRadiusFor(tank));
        Assert.Equal(UnitCrowdPresentation.MediumCollisionRadius, UnitCrowdPresentation.CollisionRadiusFor(gryphon));
        Assert.Equal(UnitCrowdPresentation.LargeCollisionRadius, UnitCrowdPresentation.CollisionRadiusFor(titan));
    }

    [Fact]
    public void StackedAllies_SeparateIntoReadableRanksWithinCorridor()
    {
        var solver = new UnitCrowdSolver();
        var footman = MakeUnitDef("foot", maxHp: 300);
        var units = new List<UnitState>();
        for (var i = 1; i <= 8; i++)
        {
            units.Add(MakeUnit(i, FactionId.Player, footman, 3200.0, BattleGeometry.SingleLaneCenterY));
        }

        for (var tick = 0; tick < 20; tick++)
        {
            solver.Step(units);
        }

        var positions = units.Select(u => solver.GetVisualWorldPos(u)).ToArray();

        // All units remain strictly inside the road corridor.
        Assert.All(positions, p =>
        {
            Assert.InRange(p.Y, UnitCrowdPresentation.CorridorTop, UnitCrowdPresentation.CorridorBottom);
            Assert.InRange(p.X, BattleGeometry.PlayerCastleFrontX + 1.0, BattleGeometry.EnemyCastleFrontX - 1.0);
        });

        // Vertical spread expands far beyond the old 52px three-row strip.
        var spanY = positions.Max(p => p.Y) - positions.Min(p => p.Y);
        Assert.True(spanY >= 80.0, $"Expected stacked squad to spread vertically, actual spanY={spanY:F1}");

        // No pair remains stacked on top of each other.
        var minPairDist = double.PositiveInfinity;
        for (var i = 0; i < positions.Length; i++)
        {
            for (var j = i + 1; j < positions.Length; j++)
            {
                var d = double.Hypot(positions[j].X - positions[i].X, positions[j].Y - positions[i].Y);
                if (d < minPairDist)
                {
                    minPairDist = d;
                }
            }
        }

        Assert.True(minPairDist >= 24.0, $"Expected separated allies, actual minPairDist={minPairDist:F2}");

        // Logical simulation coordinates are untouched.
        Assert.All(units, u =>
        {
            Assert.Equal(3200.0, u.X);
            Assert.Equal(BattleGeometry.SingleLaneCenterY, u.Y);
        });
    }

    [Fact]
    public void OpposingMeleeUnits_SeparateWithoutClippingAcrossSides()
    {
        var solver = new UnitCrowdSolver();
        var knight = MakeUnitDef("knight", maxHp: 700);
        var playerUnit = MakeUnit(1, FactionId.Player, knight, 3200.0, BattleGeometry.SingleLaneCenterY);
        var enemyUnit = MakeUnit(2, FactionId.Enemy, knight, 3204.0, BattleGeometry.SingleLaneCenterY);
        var units = new List<UnitState> { playerUnit, enemyUnit };

        for (var tick = 0; tick < 15; tick++)
        {
            solver.Step(units);
        }

        var pPos = solver.GetVisualWorldPos(playerUnit);
        var ePos = solver.GetVisualWorldPos(enemyUnit);
        var dist = double.Hypot(ePos.X - pPos.X, ePos.Y - pPos.Y);

        Assert.True(pPos.X < ePos.X, $"Player unit ({pPos.X:F1}) should stay left of enemy unit ({ePos.X:F1})");
        Assert.True(dist >= 36.0, $"Expected opposing units to hold contact spacing, actual dist={dist:F2}");
    }

    [Fact]
    public void GroundAndFlyingLayers_DoNotCollideWithEachOther()
    {
        var solver = new UnitCrowdSolver();
        var groundDef = MakeUnitDef("foot", maxHp: 300, isFlying: false);
        var airDef = MakeUnitDef("fly", maxHp: 300, isFlying: true);
        var ground = MakeUnit(10, FactionId.Player, groundDef, 3000.0, BattleGeometry.SingleLaneCenterY);
        var air = MakeUnit(11, FactionId.Player, airDef, 3000.0, BattleGeometry.SingleLaneCenterY);
        var units = new List<UnitState> { ground, air };

        for (var tick = 0; tick < 10; tick++)
        {
            solver.Step(units);
        }

        var gOff = solver.GetOffset(ground.InstanceId);
        var aOff = solver.GetOffset(air.InstanceId);
        // With only one unit per layer, neither pushes the other horizontally.
        Assert.Equal(0.0, gOff.OffsetX, precision: 6);
        Assert.Equal(0.0, aOff.OffsetX, precision: 6);
    }

    [Fact]
    public void Solver_IsDeterministicAndPrunesDeadUnits()
    {
        var solverA = new UnitCrowdSolver();
        var solverB = new UnitCrowdSolver();
        var def = MakeUnitDef("foot", maxHp: 300);

        var unitsA = new List<UnitState>
        {
            MakeUnit(1, FactionId.Player, def, 3100.0, 548.0),
            MakeUnit(2, FactionId.Player, def, 3100.0, 548.0),
            MakeUnit(3, FactionId.Enemy, def, 3110.0, 548.0),
        };
        var unitsB = new List<UnitState>
        {
            MakeUnit(1, FactionId.Player, def, 3100.0, 548.0),
            MakeUnit(2, FactionId.Player, def, 3100.0, 548.0),
            MakeUnit(3, FactionId.Enemy, def, 3110.0, 548.0),
        };

        for (var tick = 0; tick < 12; tick++)
        {
            solverA.Step(unitsA);
            solverB.Step(unitsB);
        }

        for (var i = 0; i < unitsA.Count; i++)
        {
            Assert.Equal(solverA.GetVisualWorldPos(unitsA[i]), solverB.GetVisualWorldPos(unitsB[i]));
        }

        Assert.Equal(3, solverA.TrackedUnitCount);
        unitsA[1].IsAlive = false;
        solverA.Step(unitsA);
        Assert.Equal(2, solverA.TrackedUnitCount);

        solverA.Reset();
        Assert.Equal(0, solverA.TrackedUnitCount);
    }
}
