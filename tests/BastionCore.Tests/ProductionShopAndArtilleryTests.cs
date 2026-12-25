using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;
using static BastionDuel.Core.Tests.ProductionBalanceTests;

namespace BastionDuel.Core.Tests;

public class ProductionShopAndArtilleryTests
{
    [Theory]
    [InlineData("I006", 30)]
    [InlineData("I00J", 30)]
    [InlineData("I003", 30)]
    [InlineData("I00A", 30)]
    [InlineData("I00G", 30)]
    [InlineData("I00E", 60)]
    [InlineData("I009", 30)]
    [InlineData("I001", 30)]
    [InlineData("I002", 150)]
    [InlineData("I00C", 0)]
    [InlineData("I00F", 440)]
    public void DirectShopUsesFirstSaleTimes(string id, int seconds)
    {
        var sim = Match();
        if (seconds > 0)
        {
            SimHarness.StepTicks(sim, seconds * 25 - 1);
            Assert.Equal(new ShopStock(0, 1, 1, true), sim.GetShopStock(id));
            sim.Step();
        }
        Assert.Equal(new ShopStock(1, 1, 0, false), sim.GetShopStock(id));
        Assert.Null(sim.GetShopStock("I00H"));
    }

    [Theory]
    [InlineData("I005", 30, 2, 90, 150)]
    [InlineData("I008", 120, 1, 60, 320)]
    [InlineData("I007", 600, 1, 60, 1400)]
    public void ConsumablesDeductStockAndGoldOnlyOnSuccess(string id, int seconds, int capacity, int refill, int cost)
    {
        var sim = Match();
        SimHarness.StepTicks(sim, seconds * 25 - 276);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 275);
        var footman = Assert.Single(sim.Units);
        bool Buy() => id == "I005"
            ? sim.TryPlayerUseHealingScroll(footman.X, footman.Y, out _)
            : sim.TryPlayerBuyTimedAttackItem(id, out _);

        var gold = sim.Player.Gold;
        Assert.False(Buy());
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Equal(new ShopStock(0, capacity, 1, true), sim.GetShopStock(id));
        sim.Step();
        Assert.Equal(new ShopStock(capacity, capacity, 0, false), sim.GetShopStock(id));
        gold = sim.Player.Gold;
        for (var index = 0; index < capacity; index++)
        {
            Assert.True(Buy());
        }
        Assert.False(Buy());
        Assert.Equal(gold - cost * capacity, sim.Player.Gold);
        Assert.Equal(new ShopStock(0, capacity, refill * 25, false), sim.GetShopStock(id));
        SimHarness.StepTicks(sim, refill * 25 - 1);
        Assert.False(Buy());
        sim.Step();
        Assert.Equal(1, sim.GetShopStock(id)!.Value.Count);
        Assert.True(Buy());
        Assert.Equal(0, sim.GetShopStock(id)!.Value.Count);
        SimHarness.StepTicks(sim, refill * 25 * capacity);
        Assert.Equal(new ShopStock(capacity, capacity, 0, false), sim.GetShopStock(id));
    }

    [Fact]
    public void RejectedPlacementsAndSynthesisRespectDirectStock()
    {
        var sim = Match();
        SimHarness.StepTicks(sim, 749);
        Assert.False(sim.TryPlayerPlaceItem("I001", 400, 300, out _));
        sim.Step();
        var budget = (sim.Player.Gold, sim.Player.Lumber);
        Assert.False(sim.TryPlayerPlaceItem("I001", BattleGeometry.ArenaWidth / 2 + 1, 300, out _));
        Assert.False(sim.TryPlayerPlaceItem("I001", 400, 858, out _));
        Assert.False(sim.TryPlayerPlaceItem("I001", double.NaN, 300, out _));
        Assert.True(sim.CanPlacePlayerItem("I001", 960, 100, out _));
        Assert.Equal(budget, (sim.Player.Gold, sim.Player.Lumber));
        Assert.Empty(sim.Player.PlacedItems);
        Assert.True(sim.TryPlayerPlaceItem("I001", 960, 100, out _));
        SimHarness.StepTicks(sim, 2249);
        Assert.False(sim.TryPlayerPlaceItem("I001", 300, 420, out _));
        sim.Step();
        Assert.True(sim.TryPlayerPlaceItem("I001", 300, 420, out _));
        var staff = Assert.Single(sim.Player.PlacedItems);
        Assert.Equal(("I002", 300d, 420d), (staff.Id, staff.X, staff.Y));
        Assert.Equal(new ShopStock(0, 1, 750, true), sim.GetShopStock("I002"));
        SimHarness.StepTicks(sim, 750);
        Assert.True(sim.TryPlayerPlaceItem("I002", 300, 420, out _));
        Assert.Equal(2, sim.Player.ExplosiveStaffI002Count);
        Assert.Equal(280, sim.GetExplosiveStaffDamagePerSecond(FactionId.Player));
    }

    [Theory]
    [InlineData(699, 4.0)]
    [InlineData(701, 0.5)]
    public void RepairSongUsesRadiusAroundItsPoint(int distance, double expectedPerSecond)
    {
        var sim = Match();
        Assert.True(sim.TryPlayerPlace("h010", 800, 300, out _));
        SimHarness.StepTicks(sim, 750);
        var building = sim.Player.Slots[0]!;
        SimHarness.DamageProductionBuilding(sim, building, 100, FactionId.Enemy);
        var hp = building.Hp;
        Assert.True(sim.TryPlayerPlaceItem("I009", 800 - distance, 300, out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(expectedPerSecond, building.Hp - hp, 6);
    }

    [Fact]
    public void CannonRetargetsOnGlobalTicksButEachWeaponHasItsOwnCooldown()
    {
        static List<(long Tick, double X, double Y, double Hp)> Run()
        {
            var sim = Match(15);
            Assert.True(sim.TryPlayerAction("h001", out _));
            SimHarness.StepTicks(sim, 50);
            var first = sim.Player.Slots[0]!;
            Assert.Equal(300, first.AttackCooldownTicksRemaining);
            var firstPoint = first.ArtilleryTarget;
            Assert.NotNull(firstPoint);
            SimHarness.StepTicks(sim, 25);
            Assert.True(sim.TryPlayerAction("h001", out _));
            SimHarness.StepTicks(sim, 50);
            var second = sim.Player.Slots[1]!;
            Assert.Equal(300, second.AttackCooldownTicksRemaining);
            var secondPoint = second.ArtilleryTarget;
            var samples = new List<(long, double, double, double)>();
            SimHarness.StepTicks(sim, 99);
            Assert.Equal(firstPoint, first.ArtilleryTarget);
            Assert.Equal(secondPoint, second.ArtilleryTarget);
            foreach (var tick in new[] { 225, 350, 425, 450 })
            {
                SimHarness.StepTicks(sim, tick - (int)sim.Tick);
                Assert.Equal(300 - (tick - 50) % 300, first.AttackCooldownTicksRemaining);
                Assert.Equal(300 - (tick - 125) % 300, second.AttackCooldownTicksRemaining);
                Assert.Equal(tick % 225 == 0, firstPoint != first.ArtilleryTarget);
                Assert.Equal(tick % 225 == 0, secondPoint != second.ArtilleryTarget);
                firstPoint = first.ArtilleryTarget;
                secondPoint = second.ArtilleryTarget;
                foreach (var point in new[] { firstPoint, secondPoint })
                {
                    var (x, y) = point!.Value;
                    Assert.InRange(x, BattleGeometry.ArenaWidth / 2, BattleGeometry.ArenaWidth);
                    Assert.InRange(y, 100, 858);
                    samples.Add((sim.Tick, x, y, sim.Enemy.CastleHp));
                }
            }
            return samples;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void CannonUsesOneSplashRingAndRespectsProtectionAndEndOfBattle()
    {
        static double DamageAt(double distance, int tick)
        {
            var startTick = (double)(tick - 8);
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var probe = Match(4);
                Assert.True(probe.TryPlayerAction("h001", out _));
                while (probe.Player.Slots[0]!.IsUnderConstruction || probe.Tick < (long)startTick)
                {
                    probe.Player.Slots[0]!.AttackCooldownTicksRemaining = 10;
                    probe.Step();
                }
                var probeCannon = probe.Player.Slots[0]!;
                probeCannon.ArtilleryTarget = (BattleGeometry.EnemyCastleFrontX - distance, BattleGeometry.SingleLaneCenterY);
                probeCannon.AttackCooldownTicksRemaining = 1;
                probe.Step();
                var probeShot = Assert.Single(probe.CannonShots);
                if (probeShot.ImpactAt == tick)
                {
                    var sim = Match(4);
                    Assert.True(sim.TryPlayerAction("h001", out _));
                    var cannon = sim.Player.Slots[0]!;
                    while (cannon.IsUnderConstruction || sim.Tick < (long)startTick)
                    {
                        cannon.AttackCooldownTicksRemaining = 10;
                        sim.Step();
                    }
                    cannon.ArtilleryTarget = (BattleGeometry.EnemyCastleFrontX - distance, BattleGeometry.SingleLaneCenterY);
                    cannon.AttackCooldownTicksRemaining = 1;
                    sim.Step();
                    var shot = Assert.Single(sim.CannonShots);
                    Assert.Equal(tick, shot.ImpactAt);
                    Assert.Equal(sim.Enemy.CastleMaxHp, sim.Enemy.CastleHp);
                    cannon.ArtilleryTarget = (1000, 100);
                    SimHarness.StepTicks(sim, (int)(shot.ImpactAt - sim.Tick));
                    return sim.Enemy.CastleMaxHp - sim.Enemy.CastleHp;
                }

                startTick += tick - probeShot.ImpactAt;
            }

            throw new Xunit.Sdk.XunitException($"Cannon shot did not land on tick {tick}.");
        }

        Assert.Equal(0, DamageAt(0, 249));
        var full = DamageAt(0, 250);
        Assert.InRange(full, 400 * 1.6 / 1.3, 530 * 1.6 / 1.3);
        Assert.Equal(full, DamageAt(60, 250), 6);
        Assert.Equal(full * 0.5, DamageAt(100, 250), 6);
        Assert.Equal(full * 0.5, DamageAt(150, 250), 6);
        Assert.Equal(full * 0.2, DamageAt(200, 250), 6);
        Assert.Equal(full * 0.2, DamageAt(320, 250), 6);
        Assert.Equal(0, DamageAt(321, 250));

        var sim = Match();
        Assert.True(sim.TryPlayerAction("h001", out _));
        SimHarness.StepTicks(sim, 246);
        var weapon = sim.Player.Slots[0]!;
        weapon.ArtilleryTarget = (BattleGeometry.EnemyCastleFrontX + 84.0, BattleGeometry.SingleLaneCenterY);
        weapon.AttackCooldownTicksRemaining = 1;
        sim.Enemy.CastleHp = 1;
        sim.Player.Lumber = 125;
        SimHarness.StepUntil(sim, () => sim.Outcome != BattleOutcome.Ongoing, 500);
        Assert.True(sim.Tick >= 250);
        Assert.Equal(BattleOutcome.PlayerWin, sim.Outcome);
        Assert.False(sim.TryPlayerPurchaseWood(out _));
        Assert.False(sim.TryPlayerBuyFoodIncrease(out _));
        sim.Step();
        var endedTick = sim.Tick;
        Assert.True(endedTick >= 250);
    }

    [Fact]
    public void StaffArmorReducesActualCannonDamageOnlyInsideTheAura()
    {
        static double Impact(int distance)
        {
            var sim = Match(3);
            SimHarness.StepTicks(sim, 750);
            Assert.True(sim.TryPlayerPlace("h010", 800, 300, out _));
            Assert.True(sim.TryPlayerPlaceItem("I001", 800 - distance, 300, out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h001", out _));
            SimHarness.StepTicks(sim, 50);
            var building = sim.Player.Slots[0]!;
            var cannon = sim.Enemy.Slots[0]!;
            SimHarness.StepTicks(sim, 3);
            building.Hp = building.MaxHp;
            cannon.ArtilleryTarget = (building.CenterX, building.CenterY);
            cannon.AttackCooldownTicksRemaining = 1;
            sim.Step();
            SimHarness.StepUntil(sim, () => building.Hp < building.MaxHp, 600);
            return building.MaxHp - building.Hp;
        }

        var unprotected = Impact(501);
        Assert.True(unprotected > 0);
        Assert.Equal(unprotected * ArmorFormula.DamageFactor(7) / ArmorFormula.DamageFactor(5), Impact(499), 5);
    }

    [Fact]
    public void CannonHitsGroundUnitsAtImpactEvenIfTheFiringSiteWasDestroyed()
    {
        var sim = Match(9);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepTicks(sim, 475);
        Assert.True(sim.TryPlayerAction("h001", out _));
        SimHarness.StepTicks(sim, 50);
        var shot = Assert.Single(sim.CannonShots);
        var cannon = sim.Player.Slots[0]!;
        SimHarness.DamageProductionBuilding(sim, cannon, cannon.MaxHp, FactionId.Enemy);
        var entered = sim.Units[0];
        var escaped = sim.Units[1];
        entered.X = shot.X;
        escaped.X = shot.X - 321;
        entered.Y = escaped.Y = shot.Y;
        entered.StunTicksRemaining = escaped.StunTicksRemaining = 10;
        var gold = sim.Player.Gold;
        SimHarness.StepTicks(sim, (int)(shot.ImpactAt - sim.Tick));
        Assert.Empty(sim.CannonShots);
        Assert.False(entered.IsAlive);
        Assert.Equal(escaped.MaxHp, escaped.Hp);
        Assert.Equal(gold + 4, sim.Player.Gold);
        Assert.Equal(1, sim.Player.Kills);
    }
}
