using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// I005/A08Y casts A02G (AIda, 卷軸治癒) at the chosen point:
/// area 1000 friendly units get 400 HP, 150
/// mana when they have a mana pool, and +8 armor for 30 seconds (BuffID
/// B01C). These tests cover the adopted 150-gold direct-use entry.
/// </summary>
public class ProductionHealingScrollTests
{
    private static GameData Profile()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return data.WithSlice(data.Slice with
        {
            StartingGold = 100_000,
            StartingLumber = 100_000,
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
    }

    [Fact]
    public void HealingScroll_Charges150AndHealsBuffsFriendlyUnitsOnly()
    {
        var sim = new BattleSimulation(Profile(), seed: 3, enableAi: false);
        Assert.True(sim.TryPlayerAction("h037", out var churchPlaced), churchPlaced);
        Assert.True(sim.TryPlayerAction("h000", out var barracksPlaced), barracksPlaced);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h037", out var enemyPlaced), enemyPlaced);

        UnitState? Victim()
        {
            var playerUnits = sim.Units
                .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player)
                .ToList();
            if (playerUnits.Count < 2)
            {
                return null;
            }

            var candidate = playerUnits.FirstOrDefault(unit =>
                unit.Definition.Id == "h03B" && unit.Hp <= unit.MaxHp - 60);
            if (candidate is null)
            {
                return null;
            }

            var allNearby = playerUnits.All(unit =>
            {
                var dx = unit.X - candidate.X;
                var dy = unit.Y - candidate.Y;
                return dx * dx + dy * dy <= 900 * 900;
            });
            return allNearby ? candidate : null;
        }

        SimHarness.StepTicks(sim, 750); // I005 first sale at 30s
        SimHarness.StepUntil(sim, () => Victim() is not null, 4000);
        var victim = Victim();
        Assert.NotNull(victim);
        var centerX = victim!.X;
        var centerY = victim.Y;
        var radiusSquared = BattleSimulation.HealingScrollRadius * BattleSimulation.HealingScrollRadius;
        var friendlies = sim.Units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                           (unit.X - centerX) * (unit.X - centerX) +
                           (unit.Y - centerY) * (unit.Y - centerY) <= radiusSquared + 1e-9)
            .ToList();
        Assert.True(friendlies.Count >= 2);
        Assert.Equal(friendlies.Count, sim.CountPlayerUnitsInHealingScrollArea(centerX, centerY));
        var enemy = sim.Units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy)
            .OrderBy(unit =>
            {
                var dx = unit.X - centerX;
                var dy = unit.Y - centerY;
                return dx * dx + dy * dy;
            })
            .First();
        var enemyDistanceSquared = (enemy.X - centerX) * (enemy.X - centerX) +
                                   (enemy.Y - centerY) * (enemy.Y - centerY);
        Assert.True(enemyDistanceSquared <= radiusSquared, "enemy duelist should be inside the scroll radius");
        Assert.Contains(sim.Units, unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo");

        var friendlyBefore = friendlies.ToDictionary(
            unit => unit.InstanceId,
            unit => (unit.Hp, unit.Mana, Armor: sim.GetProductionArmorBonus(unit.InstanceId),
                Factor: sim.GetProductionArmorFactor(unit.InstanceId)));
        var enemyHpBefore = enemy.Hp;
        var enemyManaBefore = enemy.Mana;
        var enemyArmorBefore = sim.GetProductionArmorBonus(enemy.InstanceId);
        var buildingsBefore = sim.Player.Slots
            .Where(slot => slot is not null)
            .ToDictionary(slot => slot!.SlotIndex, slot => slot!.Hp);
        var goldBefore = sim.Player.Gold;

        Assert.True(sim.TryPlayerUseHealingScroll(centerX, centerY, out var used), used);
        Assert.Contains("治疗卷轴", used);
        Assert.Equal(goldBefore - BattleSimulation.HealingScrollGoldCost, sim.Player.Gold);
        Assert.Equal(1, sim.Player.HealingScrollUses);
        Assert.Equal(friendlies.Count, sim.LastHealingScrollAffectedUnits);

        var healedHp = 0.0;
        foreach (var unit in friendlies)
        {
            var before = friendlyBefore[unit.InstanceId];
            var expectedHp = Math.Min(unit.MaxHp, before.Hp + BattleSimulation.HealingScrollHeal);
            Assert.Equal(expectedHp, unit.Hp, 6);
            if (unit.MaxMana > 0)
            {
                Assert.Equal(
                    Math.Min(unit.MaxMana, before.Mana + BattleSimulation.HealingScrollMana),
                    unit.Mana,
                    6);
            }
            else
            {
                Assert.Equal(before.Mana, unit.Mana, 6);
            }

            Assert.Equal(before.Armor + BattleSimulation.HealingScrollArmorBonus,
                sim.GetProductionArmorBonus(unit.InstanceId), 5);
            Assert.True(sim.GetProductionArmorFactor(unit.InstanceId) < before.Factor);
            healedHp += unit.Hp - before.Hp;
        }

        Assert.True(healedHp > 0, "at least the damaged crusader should be healed");
        Assert.True(victim.Hp > friendlyBefore[victim.InstanceId].Hp);
        Assert.Equal(enemyHpBefore, enemy.Hp, 6);
        Assert.Equal(enemyManaBefore, enemy.Mana, 6);
        Assert.Equal(enemyArmorBefore, sim.GetProductionArmorBonus(enemy.InstanceId), 5);
        foreach (var pair in buildingsBefore)
        {
            Assert.Equal(pair.Value, sim.Player.Slots[pair.Key]!.Hp, 6);
        }

        Assert.Equal(BattleSimulation.HealingScrollRadius, 1000);
        Assert.Equal(BattleSimulation.HealingScrollHeal, 400);
        Assert.Equal(BattleSimulation.HealingScrollMana, 150);
        Assert.Equal(BattleSimulation.HealingScrollArmorBonus, 8);
        Assert.Equal(BattleSimulation.HealingScrollDurationSeconds, 30);
    }

    [Fact]
    public void HealingScroll_RequiresFriendlyInRadius1000_AndChargesOnlyOnSuccess()
    {
        var sim = new BattleSimulation(Profile(), seed: 4, enableAi: false);
        var emptyGold = sim.Player.Gold;
        Assert.False(sim.TryPlayerUseHealingScroll(960, 492, out var empty));
        Assert.Contains("没有己方存活单位", empty);
        Assert.Equal(emptyGold, sim.Player.Gold);
        Assert.Equal(0, sim.Player.HealingScrollUses);

        Assert.True(sim.TryPlayerAction("h000", out var placed), placed);
        SimHarness.StepTicks(sim, 320);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        SimHarness.StepTicks(sim, 750 - 320);
        var gold = sim.Player.Gold;
        var unit = Assert.Single(sim.Units, candidate => candidate.IsAlive && candidate.Owner == FactionId.Player);
        Assert.Equal(0, unit.Mana);
        Assert.Equal(0, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        var baselineFactor = sim.GetProductionArmorFactor(unit.InstanceId);

        Assert.False(sim.TryPlayerUseHealingScroll(double.NaN, unit.Y, out var invalid));
        Assert.Contains("无效", invalid);
        Assert.False(sim.TryPlayerUseHealingScroll(double.PositiveInfinity, unit.Y, out var invalid2));
        Assert.Contains("无效", invalid2);
        Assert.Equal(gold, sim.Player.Gold);

        Assert.False(sim.TryPlayerUseHealingScroll(unit.X - 1000.5, unit.Y, out var outside));
        Assert.Contains("半径1000内没有己方存活单位", outside);
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Equal(0, sim.Player.HealingScrollUses);

        Assert.True(sim.TryPlayerUseHealingScroll(unit.X - 1000, unit.Y, out var edge), edge);
        Assert.Equal(1, sim.LastHealingScrollAffectedUnits);
        Assert.Equal(gold - 150, sim.Player.Gold);
        Assert.Equal(1, sim.Player.HealingScrollUses);
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        Assert.True(sim.GetProductionArmorFactor(unit.InstanceId) < baselineFactor);
        Assert.Equal(0, unit.Mana);

        var poorData = Profile();
        poorData = poorData.WithSlice(poorData.Slice with { StartingGold = 100 });
        var poor = new BattleSimulation(poorData, seed: 5, enableAi: false);
        Assert.True(poor.TryPlayerAction("h000", out var poorPlaced), poorPlaced);
        SimHarness.StepTicks(poor, 320);
        Assert.True(poor.TrySetPlayerAutoSpawn(0, false, out _));
        SimHarness.StepTicks(poor, 750 - 320);
        var balance = poor.Player.Gold;
        var poorUnit = Assert.Single(poor.Units, candidate => candidate.IsAlive && candidate.Owner == FactionId.Player);
        Assert.False(poor.TryPlayerUseHealingScroll(poorUnit.X, poorUnit.Y, out var shortfall));
        Assert.Contains("150金", shortfall);
        Assert.Equal(balance, poor.Player.Gold);
        Assert.Equal(0, poor.Player.HealingScrollUses);
        Assert.Equal(0, poor.LastHealingScrollAffectedUnits);
    }

    [Fact]
    public void HealingScroll_ArmorLasts30Seconds_AndRefreshDoesNotStack()
    {
        var sim = new BattleSimulation(Profile(), seed: 6, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out var placed), placed);
        SimHarness.StepTicks(sim, 320);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        SimHarness.StepTicks(sim, 750 - 320);
        var unit = Assert.Single(sim.Units, candidate => candidate.IsAlive && candidate.Owner == FactionId.Player);
        var baselineFactor = sim.GetProductionArmorFactor(unit.InstanceId);
        var goldBefore = sim.Player.Gold;

        Assert.True(sim.TryPlayerUseHealingScroll(unit.X, unit.Y, out var first), first);
        Assert.Equal(goldBefore - 150, sim.Player.Gold);
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        Assert.True(sim.GetProductionArmorFactor(unit.InstanceId) < baselineFactor);

        SimHarness.StepTicks(sim, 500);
        Assert.True(unit.IsAlive);
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        var goldBeforeSecond = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseHealingScroll(unit.X, unit.Y, out var refreshed), refreshed);
        Assert.Equal(goldBeforeSecond - 150, sim.Player.Gold);
        Assert.Equal(2, sim.Player.HealingScrollUses);
        // Same B01C buff: refresh, never 8+8.
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);

        SimHarness.StepTicks(sim, 749);
        Assert.True(unit.IsAlive);
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(8, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(0, sim.GetProductionArmorBonus(unit.InstanceId), 5);
        Assert.Equal(baselineFactor, sim.GetProductionArmorFactor(unit.InstanceId), 10);
    }
}
