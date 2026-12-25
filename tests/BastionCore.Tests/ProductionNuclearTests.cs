using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// I00B nuclear launcher regressions: h06K registration, nuclear-mode
/// gate and stock, 20s construction, 5s launch cycle, 5s+10s missile flight,
/// three-ring hero/fire damage (400/800/1200, 600 each, hero->fort 0.60 plus
/// armor), friendly-fire exclusion and destroyed-launcher missile survival.
/// </summary>
public class ProductionNuclearTests
{
    private static GameData RichWithHugeCastle()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return data.WithSlice(data.Slice with
        {
            StartingGold = 100_000,
            StartingLumber = 100_000,
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
    }

    private static void SetUnitPosition(UnitState unit, double x, double y)
    {
        typeof(UnitState).GetProperty(nameof(UnitState.X))!.SetValue(unit, x);
        typeof(UnitState).GetProperty(nameof(UnitState.Y))!.SetValue(unit, y);
    }

    private static void SetUnitHp(UnitState unit, double hp) =>
        typeof(UnitState).GetProperty(nameof(UnitState.Hp))!.SetValue(unit, hp);

    private static int RingsHit(double x, double y, double targetX, double targetY)
    {
        var distance = Math.Sqrt((x - targetX) * (x - targetX) + (y - targetY) * (y - targetY));
        var hits = 0;
        foreach (var radius in new[] { 400.0, 800.0, 1200.0 })
        {
            if (distance <= radius + 1e-9)
            {
                hits++;
            }
        }

        return hits;
    }

    private static double DistanceToCastleRect(FactionId owner, double x, double y)
    {
        const double width = 204.0;
        var minX = owner == FactionId.Player
            ? BattleGeometry.PlayerCastleFrontX - width
            : BattleGeometry.EnemyCastleFrontX;
        var maxX = minX + width;
        const double minY = 382.0;
        const double maxY = 676.0;
        var dx = Math.Max(0.0, Math.Max(minX - x, x - maxX));
        var dy = Math.Max(0.0, Math.Max(minY - y, y - maxY));
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// A point exactly <paramref name="distance"/> away from the target that
    /// stays inside the arena horizontally away from the left wall clamp.
    /// </summary>
    private static (double X, double Y) PointAtDistanceInsideArena(double targetX, double targetY, double distance)
    {
        var corners = new[]
        {
            (230.0, 0.0), (230.0, 1080.0),
            (BattleGeometry.ArenaWidth - 1.0, 0.0), (BattleGeometry.ArenaWidth - 1.0, 1080.0),
        };
        var best = corners[0];
        var bestDistanceSquared = double.NegativeInfinity;
        foreach (var corner in corners)
        {
            var dx = corner.Item1 - targetX;
            var dy = corner.Item2 - targetY;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared > bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                best = corner;
            }
        }

        var ux = best.Item1 - targetX;
        var uy = best.Item2 - targetY;
        var length = Math.Sqrt(ux * ux + uy * uy);
        return (targetX + ux / length * distance, targetY + uy / length * distance);
    }

    [Fact]
    public void NuclearLauncher_UsesAuditedRawRecordAndIsNotInCanonicalActionList()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        Assert.True(data.Buildings.ContainsKey("h06K"));
        Assert.DoesNotContain("h06K", data.Slice.Buildings);
        Assert.Equal(17, data.Slice.Buildings.Count);

        var definition = data.GetBuilding("h06K");
        Assert.Equal("核子发射器", definition.Name);
        Assert.Equal(1200, definition.GoldCost);
        Assert.Equal(0, definition.LumberCost);
        Assert.Equal(20.0, definition.BuildTimeSeconds);
        Assert.Equal(1000, definition.MaxHp);
        Assert.Equal(5, definition.Armor);
        Assert.Equal(ArmorType.Fort, definition.ArmorType);
        Assert.Equal(0, definition.RequiredTechLevel);
        Assert.False(definition.IsLegendary);
        Assert.Null(definition.SpawnUnitId);
        Assert.Null(definition.PreviousBuildingId);

        var rules = data.Slice.ProductionRules!;
        Assert.Equal(4.0, rules.BuildingCombat["h06K"].HpRegenPerSecond);
        Assert.Equal(249, rules.BuildingCombat["h06K"].BountyGold);
        Assert.Equal(0.0, rules.IncomeFactorByBuildingId["h06K"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h06K"]);

        // h06K stays outside the canonical 17-action list; only the explicit
        // TryPlayerPlace path accepts it while nuclear mode is enabled.
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        Assert.Throws<ArgumentException>(() => sim.TryPlayerAction("h06K", out _));
        Assert.Throws<ArgumentException>(() => sim.TryIssueAction(FactionId.Enemy, "h06K", out _));
    }

    [Fact]
    public void NuclearLauncher_RequiresModeAndConsumesStockAndGoldOnlyOnConfirmedPlacement()
    {
        var data = RichWithHugeCastle();
        var off = new BattleSimulation(data, seed: 1, enableAi: false);
        Assert.False(off.IsNuclearModeEnabled);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock, off.Player.NuclearLauncherStock);
        var goldBefore = off.Player.Gold;
        Assert.False(off.TryPlayerPlace("h06K", 576, 718, out var disabled), disabled);
        Assert.Contains("核战模式", disabled);
        Assert.Equal(goldBefore, off.Player.Gold);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock, off.Player.NuclearLauncherStock);
        Assert.Null(off.Player.Slots[0]);

        var sim = new BattleSimulation(data, seed: 1, enableAi: false, enableNuclearMode: true);
        Assert.True(sim.IsNuclearModeEnabled);
        var lumberBefore = sim.Player.Lumber;
        Assert.False(sim.TryPlayerPlace("h06K", 5, 5, out var outside), outside);
        Assert.Contains("建造区", outside);
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock, sim.Player.NuclearLauncherStock);
        Assert.Null(sim.Player.Slots[0]);

        Assert.True(sim.TryPlayerPlace("h06K", 576, 718, out var placed), placed);
        var launcher = Assert.IsType<BuildingState>(sim.Player.Slots[0]);
        Assert.Equal("h06K", launcher.Definition.Id);
        Assert.Equal(BattleLane.Single, launcher.Lane);
        Assert.Equal(576, launcher.CenterX);
        Assert.Equal(718, launcher.CenterY);
        Assert.Equal(1000, launcher.MaxHp);
        Assert.True(launcher.IsUnderConstruction);
        Assert.Equal(500, launcher.ConstructionTotalTicks);
        Assert.Equal(500, launcher.ConstructionRemainingTicks);
        Assert.Equal(goldBefore - 1200, sim.Player.Gold);
        Assert.Equal(lumberBefore, sim.Player.Lumber);
        Assert.Equal(BattleSimulation.NuclearLauncherMaxStock - 1, sim.Player.NuclearLauncherStock);
        Assert.Equal(1, sim.Player.NuclearLauncherPurchases);
        Assert.Equal(1, sim.GetNuclearLauncherCount(FactionId.Player));
        Assert.Equal(0, sim.GetNuclearLauncherCount(FactionId.Enemy));
    }

    [Fact]
    public void NuclearLauncher_StockRegeneratesOnePer120SecondsAtCapAndBlocksAtZero()
    {
        var data = RichWithHugeCastle();
        var sim = new BattleSimulation(data, seed: 2, enableAi: false, enableNuclearMode: true);
        Assert.True(sim.TryPlayerPlace("h06K", 576, 718, out var placed), placed);
        Assert.Equal(9, sim.Player.NuclearLauncherStock);
        Assert.Equal(120.0, sim.GetNuclearLauncherStockRegenSeconds(FactionId.Player), 6);

        SimHarness.StepTicks(sim, 2999);
        Assert.Equal(9, sim.Player.NuclearLauncherStock);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(10, sim.Player.NuclearLauncherStock);
        Assert.Equal(120.0, sim.GetNuclearLauncherStockRegenSeconds(FactionId.Player), 6);
        SimHarness.StepTicks(sim, 3000);
        Assert.Equal(10, sim.Player.NuclearLauncherStock);

        // Empty stock rejects a fresh placement without charging anything.
        typeof(FactionState).GetProperty(nameof(FactionState.NuclearLauncherStock))!.SetValue(sim.Player, 0);
        var goldBefore = sim.Player.Gold;
        Assert.False(sim.TryPlayerPlace("h06K", 356, 179, out var blocked), blocked);
        Assert.Contains("库存不足", blocked);
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal(0, sim.Player.NuclearLauncherStock);
        Assert.Null(sim.Player.Slots[1]);

        SimHarness.StepTicks(sim, 2999);
        Assert.Equal(0, sim.Player.NuclearLauncherStock);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(1, sim.Player.NuclearLauncherStock);
    }

    [Fact]
    public void NuclearLauncher_CompletesIn20sFiresEvery5sAndMissileFliesFor10sAfter5sDelay()
    {
        var data = RichWithHugeCastle();
        var sim = new BattleSimulation(data, seed: 11, enableAi: false, enableNuclearMode: true);
        Assert.True(sim.TryPlayerPlace("h06K", 576, 718, out var placed), placed);
        var launcher = Assert.IsType<BuildingState>(sim.Player.Slots[0]);

        SimHarness.StepTicks(sim, 499);
        Assert.True(launcher.IsUnderConstruction);
        Assert.Equal(0, sim.NuclearStrikesLaunched);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(500, sim.Tick);
        Assert.False(launcher.IsUnderConstruction);
        Assert.Equal(1, sim.NuclearStrikesLaunched);

        var strike = Assert.Single(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);
        Assert.Equal(500, strike.LaunchTick);
        Assert.Equal(875, strike.ImpactTick);
        Assert.Equal(FactionId.Player, strike.Owner);
        Assert.Equal(0, strike.LauncherSlot);
        Assert.InRange(strike.TargetX, BattleGeometry.ArenaWidth / 2, BattleGeometry.ArenaWidth - 1);
        Assert.InRange(strike.TargetY, BattleGeometry.ArenaPlayfieldTop, BattleGeometry.ArenaPlayfieldBottom - 1);
        var startToTarget = Math.Sqrt(
            (strike.TargetX - strike.StartX) * (strike.TargetX - strike.StartX) +
            (strike.TargetY - strike.StartY) * (strike.TargetY - strike.StartY));
        Assert.Equal(BattleSimulation.NuclearMissileStartBackoff, startToTarget, 6);
        var launcherDx = strike.TargetX - launcher.CenterX;
        var launcherDy = strike.TargetY - launcher.CenterY;
        var launcherLength = Math.Sqrt(launcherDx * launcherDx + launcherDy * launcherDy);
        Assert.Equal(launcherDx / launcherLength, strike.DirectionX, 9);
        Assert.Equal(launcherDy / launcherLength, strike.DirectionY, 9);
        Assert.False(strike.MissileLaunched);
        Assert.False(strike.MissileInFlight);

        SimHarness.StepTicks(sim, 124);
        Assert.Equal(624, sim.Tick);
        var beforeAppear = Assert.Single(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);
        Assert.False(beforeAppear.MissileLaunched);
        Assert.False(beforeAppear.MissileInFlight);
        Assert.Equal(1, sim.NuclearStrikesLaunched);

        SimHarness.StepTicks(sim, 1);
        Assert.Equal(625, sim.Tick);
        Assert.Equal(2, sim.NuclearStrikesLaunched); // second volley 5s after the first
        var appeared = Assert.Single(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);
        Assert.True(appeared.MissileLaunched);
        Assert.True(appeared.MissileInFlight);
        Assert.Equal(strike.StartX, appeared.MissileX, 6);
        Assert.Equal(strike.StartY, appeared.MissileY, 6);
        Assert.Equal(250, appeared.TicksUntilImpact);

        SimHarness.StepTicks(sim, 249);
        Assert.Equal(874, sim.Tick);
        var inFlight = Assert.Single(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);
        Assert.True(inFlight.MissileLaunched);
        Assert.True(inFlight.MissileInFlight);
        Assert.Equal(1, inFlight.TicksUntilImpact);
        Assert.Equal(strike.TargetX - strike.DirectionX * 10.0, inFlight.MissileX, 6);
        Assert.Equal(strike.TargetY - strike.DirectionY * 10.0, inFlight.MissileY, 6);
        Assert.Equal(0, sim.NuclearStrikesResolved);
        Assert.Equal(3, sim.NuclearStrikesLaunched); // volleys at ticks 500, 625 and 750

        SimHarness.StepTicks(sim, 1);
        Assert.Equal(875, sim.Tick);
        Assert.Equal(1, sim.NuclearStrikesResolved);
        // Strike 1 lands; the launcher also fires its tick-875 volley.
        Assert.Equal(4, sim.NuclearStrikesLaunched);
        var blast = Assert.Single(sim.RecentNuclearBlasts, candidate => candidate.StrikeId == 1);
        Assert.Equal(875, blast.Tick);
        Assert.Equal(strike.TargetX, blast.X);
        Assert.Equal(strike.TargetY, blast.Y);
        Assert.DoesNotContain(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);
        Assert.Equal(3, sim.NuclearStrikesInFlight);
    }

    [Fact]
    public void NuclearBlast_AppliesThreeHeroFortRingsToEnemyUnitsBuildingsAndCastle_WithoutFriendlyFire()
    {
        var data = RichWithHugeCastle();
        BattleSimulation? sim = null;
        BattleSimulation.NuclearStrikeSnapshot? firstStrike = null;
        for (ulong candidateSeed = 1; candidateSeed <= 64 && sim is null; candidateSeed++)
        {
            var probe = new BattleSimulation(data, candidateSeed, enableAi: false, enableNuclearMode: true);
            Assert.True(probe.TryPlayerPlace("h06K", 576, 718, out var placed), placed);
            Assert.True(probe.TryPlayerPlace("h010", 820, 718, out var allyPlaced), allyPlaced);
            for (var i = 0; i < 3; i++)
            {
                Assert.True(probe.TryIssueAction(FactionId.Enemy, "h000", out var enemyBuilt), enemyBuilt);
            }

            SimHarness.StepTicks(probe, 500);
            var launched = probe.NuclearStrikes.FirstOrDefault(s => s.StrikeId == 1);
            if (launched is null)
            {
                continue;
            }

            sim = probe;
            firstStrike = launched;
        }

        Assert.NotNull(sim);
        Assert.NotNull(firstStrike);
        var targetX = firstStrike!.TargetX;
        var targetY = firstStrike.TargetY;

        SimHarness.StepTicks(sim!, 374);
        Assert.Equal(874, sim!.Tick);
        var enemyUnits = sim.Units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy)
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.True(enemyUnits.Length >= 3, $"Expected at least three enemy units, got {enemyUnits.Length}.");
        var radii = new[] { 300.0, 650.0, 1050.0 };
        for (var index = 0; index < enemyUnits.Length; index++)
        {
            var point = PointAtDistanceInsideArena(targetX, targetY, radii[Math.Min(index, radii.Length - 1)]);
            SetUnitPosition(enemyUnits[index], point.X, point.Y);
            SetUnitHp(enemyUnits[index], 100_000);
        }

        var allyBuilding = sim.Player.Slots[1]!;
        Assert.Equal("h010", allyBuilding.Definition.Id);
        var allyPoint = PointAtDistanceInsideArena(targetX, targetY, 200.0);
        typeof(BuildingState).GetProperty(nameof(BuildingState.CenterX))!.SetValue(allyBuilding, allyPoint.X);
        typeof(BuildingState).GetProperty(nameof(BuildingState.CenterY))!.SetValue(allyBuilding, allyPoint.Y);
        var allyHpBefore = allyBuilding.Hp;
        var launcher = sim.Player.Slots[0]!;
        var launcherHpBefore = launcher.Hp;
        var enemyBuildingsBefore = sim.Enemy.Slots
            .Where(building => building is { IsDestroyed: false })
            .Select(building => (Building: building!, Hp: building!.Hp))
            .ToArray();
        Assert.Equal(3, enemyBuildingsBefore.Length);
        var castleBefore = sim.Enemy.CastleHp;

        SimHarness.StepTicks(sim, 1);
        Assert.Equal(875, sim.Tick);
        var blast = Assert.Single(sim.RecentNuclearBlasts, candidate => candidate.StrikeId == 1);
        Assert.Equal(875, blast.Tick);
        Assert.Equal(targetX, blast.X);
        Assert.Equal(targetY, blast.Y);

        var totalUnitHits = 0;
        for (var index = 0; index < enemyUnits.Length; index++)
        {
            var unit = enemyUnits[index];
            var hits = RingsHit(unit.X, unit.Y, targetX, targetY);
            totalUnitHits += hits;
            if (index < radii.Length)
            {
                Assert.Equal(3 - index, hits);
            }

            var perHit = BattleSimulation.NuclearBlastDamagePerRing *
                         data.GetDamageMultiplier(AttackType.Hero, unit.Definition.ArmorType) *
                         ArmorFormula.DamageFactor(unit.Definition.Armor);
            Assert.Equal(100_000 - hits * perHit, unit.Hp, 5);
        }

        Assert.Equal(totalUnitHits, blast.UnitHits);

        var buildingRegen = data.Slice.ProductionRules!.BuildingCombat["h000"].HpRegenPerSecond *
                            SimConstants.SecondsPerTick;
        var totalBuildingHits = 0;
        foreach (var (building, hpBefore) in enemyBuildingsBefore)
        {
            var hits = RingsHit(building.CenterX, building.CenterY, targetX, targetY);
            totalBuildingHits += hits;
            var perHit = BattleSimulation.NuclearBlastDamagePerRing *
                         data.GetDamageMultiplier(AttackType.Hero, building.Definition.ArmorType) *
                         ArmorFormula.DamageFactor(building.Definition.Armor);
            var remaining = hpBefore - hits * perHit;
            if (remaining <= 0)
            {
                Assert.True(building.IsDestroyed);
                Assert.Equal(0.0, building.Hp);
            }
            else
            {
                Assert.False(building.IsDestroyed);
                Assert.Equal(Math.Min(building.MaxHp, remaining + buildingRegen), building.Hp, 5);
            }
        }

        Assert.Equal(totalBuildingHits, blast.BuildingHits);

        var castleDamage = 0.0;
        var castleDistance = DistanceToCastleRect(FactionId.Enemy, targetX, targetY);
        foreach (var radius in new[] { 400.0, 800.0, 1200.0 })
        {
            if (castleDistance <= radius + 1e-9)
            {
                castleDamage += BattleSimulation.NuclearBlastDamagePerRing *
                                data.GetDamageMultiplier(AttackType.Hero, data.Slice.Castle.ArmorType) *
                                ArmorFormula.DamageFactor(data.Slice.Castle.Armor);
            }
        }

        var castleRegen = data.Slice.Castle.HpRegenPerSecond * SimConstants.SecondsPerTick;
        Assert.Equal(castleDamage, blast.CastleDamage, 5);
        var castleAtBlast = Math.Min(sim.Enemy.CastleMaxHp, castleBefore + castleRegen);
        Assert.Equal(castleAtBlast - castleDamage, sim.Enemy.CastleHp, 5);

        // The player's own blast never damages the player's structures, even
        // ally building has been moved directly inside the inner ring.
        Assert.Equal(allyHpBefore, allyBuilding.Hp, 6);
        Assert.Equal(launcherHpBefore, launcher.Hp, 6);
    }

    [Fact]
    public void NuclearLauncher_DestroyedAfterLaunch_DoesNotCancelMissileInFlight_AndPaysBounty()
    {
        var data = RichWithHugeCastle();
        var sim = new BattleSimulation(data, seed: 3, enableAi: false, enableNuclearMode: true);
        Assert.True(sim.TryPlayerPlace("h06K", 576, 718, out var placed), placed);
        var launcher = Assert.IsType<BuildingState>(sim.Player.Slots[0]);

        SimHarness.StepUntil(sim, () => sim.NuclearStrikesLaunched >= 1, 700);
        Assert.True(sim.NuclearStrikesLaunched >= 1);
        Assert.False(launcher.IsUnderConstruction);
        Assert.False(launcher.IsDestroyed);
        var firstStrike = sim.NuclearStrikes.First(candidate => candidate.StrikeId == 1);
        Assert.True(firstStrike.ImpactTick > sim.Tick);

        // Destroy the launcher while strike 1 is still in flight. Normal
        // units no longer target buildings, so use the shared building-damage
        // path (the same entry nuclear resolution uses).
        var bountyBefore = sim.Enemy.Gold;
        SimHarness.DamageProductionBuilding(sim, launcher, launcher.Hp + 1, FactionId.Enemy);
        Assert.True(launcher.IsDestroyed);
        Assert.Equal(0.0, launcher.Hp);
        Assert.Null(sim.Player.Slots[0]);
        Assert.Equal(0, sim.GetNuclearLauncherCount(FactionId.Player));
        Assert.Equal(1, sim.Enemy.BuildingsDestroyed);
        Assert.True(sim.Enemy.BountyGoldEarned >= 249);
        Assert.True(sim.Enemy.Gold >= bountyBefore + 249);
        Assert.Contains(sim.NuclearStrikes, candidate => candidate.StrikeId == 1);

        var resolvedBefore = sim.NuclearStrikesResolved;
        SimHarness.StepUntil(sim, () => sim.NuclearStrikesResolved > resolvedBefore, 500);
        Assert.Contains(sim.RecentNuclearBlasts, blast => blast.StrikeId == 1);
    }
}
