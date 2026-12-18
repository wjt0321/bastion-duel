using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// I00F/A0BI has a one-entry spellbook list (A0BH), so its audited behavior
/// is deterministic. The compact shop directly uses it on the oldest enemy
/// as an adopted target picker; these tests prove cost, area, and real kills.
/// </summary>
public class ProductionSpellbookTests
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
    public void Spellbook_Charges325OnlyWhenAValidCenterExists()
    {
        var sim = new BattleSimulation(Profile(), seed: 2, enableAi: false);
        var gold = sim.Player.Gold;
        Assert.False(sim.TryPlayerUseSpellbook(out var noTarget));
        Assert.Contains("敌方单位", noTarget);
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Equal(0, sim.Player.SpellbookUses);
        Assert.Equal(0, sim.Player.SpellbookPurchases);
    }

    [Fact]
    public void Spellbook_IsDeterministicThreeWaveAreaDamageThatKillsOnlyEnemyUnitsInRadius()
    {
        var data = Profile();
        var sim = new BattleSimulation(data, seed: 13, enableAi: false);
        SimHarness.StepTicks(sim, 11000);
        Assert.True(sim.TryPlayerAction("h000", out var placed), placed);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepTicks(sim, 525);
        var distant = sim.Units.Last(unit => unit.Owner == FactionId.Enemy);
        distant.X = 250;

        var enemies = sim.Units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy)
            .OrderBy(unit => unit.InstanceId).ToList();
        Assert.NotEmpty(enemies);
        var center = enemies[0];
        var affected = enemies.Where(unit =>
        {
            var dx = unit.X - center.X;
            var dy = unit.Y - center.Y;
            return dx * dx + dy * dy <= 900 * 900 + 1e-9;
        }).ToDictionary(unit => unit.InstanceId, unit => unit.Hp);
        var unaffected = enemies.Where(unit => !affected.ContainsKey(unit.InstanceId))
            .ToDictionary(unit => unit.InstanceId, unit => unit.Hp);
        var friendlyHp = sim.Units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Player)
            .ToDictionary(unit => unit.InstanceId, unit => unit.Hp);
        Assert.NotEmpty(affected);
        Assert.NotEmpty(unaffected);
        Assert.NotEmpty(friendlyHp);
        var goldBefore = sim.Player.Gold;
        var bountyBefore = sim.Player.BountyGoldEarned;

        Assert.True(sim.TryPlayerUseSpellbook(out var used), used);
        Assert.Equal(goldBefore - 325 + (sim.Player.BountyGoldEarned - bountyBefore), sim.Player.Gold);
        Assert.Equal(1, sim.Player.SpellbookPurchases);
        Assert.Equal(1, sim.Player.SpellbookUses);
        Assert.Equal(3, BattleSimulation.SpellbookI00FWaves);
        Assert.Equal(affected.Count, sim.LastSpellbookAffectedTargets);
        Assert.Contains("不随机", used);
        Assert.Contains("3波", used);
        Assert.All(enemies.Where(unit => affected.ContainsKey(unit.InstanceId)),
            unit => Assert.False(unit.IsAlive));
        Assert.All(unaffected, pair => Assert.Equal(pair.Value, enemies.First(unit => unit.InstanceId == pair.Key).Hp));
        Assert.All(sim.Units.Where(unit => friendlyHp.ContainsKey(unit.InstanceId)),
            unit => Assert.Equal(friendlyHp[unit.InstanceId], unit.Hp));
    }
}
