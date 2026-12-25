using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// I00C has one combat effect: AIt9/AIat (+9 attack). These tests pin the
/// compact-shop access and make sure that +9 is a real flat weapon bonus,
/// not a label-only stat.
/// </summary>
public class ProductionMineItemTests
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
    public void MineItem_Charges250OnceRejectsDuplicateAndInsufficientGold()
    {
        var sim = new BattleSimulation(Profile(), seed: 2, enableAi: false);
        Assert.False(sim.Player.HasMineItem);
        var gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyMine(out var bought), bought);
        Assert.True(sim.Player.HasMineItem);
        Assert.Equal(gold - 250, sim.Player.Gold);
        Assert.Contains("地雷", bought);
        Assert.Contains("不实装", bought);

        Assert.False(sim.TryPlayerBuyMine(out var duplicate));
        Assert.Contains("不可重复购买", duplicate);
        Assert.Equal(gold - 250, sim.Player.Gold);

        var poorData = Profile();
        poorData = poorData.WithSlice(poorData.Slice with { StartingGold = 249 });
        var poor = new BattleSimulation(poorData, seed: 2, enableAi: false);
        Assert.False(poor.TryPlayerBuyMine(out _));
        Assert.False(poor.Player.HasMineItem);
        Assert.Equal(249, poor.Player.Gold);
    }

    [Fact]
    public void MineItem_AddsNineBeforeWeaponMultipliersAndChangesActualCastleHit()
    {
        double FirstCastleHit(bool withMine)
        {
            var data = Profile();
            var sim = new BattleSimulation(data, seed: 11, enableAi: false);
            if (withMine)
            {
                Assert.True(sim.TryPlayerBuyMine(out var message), message);
            }

            Assert.True(sim.TryPlayerAction("h000", out var placed), placed);
            var maximum = sim.Enemy.CastleHp;
            for (var tick = 0; tick < 2000 && sim.Enemy.CastleHp >= maximum; tick++)
            {
                sim.Step();
            }

            Assert.True(sim.Enemy.CastleHp < maximum, "The first player unit never hit the enemy castle.");
            return maximum - sim.Enemy.CastleHp;
        }

        var data = Profile();
        var baselineHit = FirstCastleHit(withMine: false);
        var improvedHit = FirstCastleHit(withMine: true);
        var castleScale = data.Slice.ProductionRules!.TierCastleDamageMultipliers.GetValueOrDefault(0, 1.0);
        var expectedIncrease = 9.0 * castleScale *
                               data.GetDamageMultiplier(AttackType.Normal, data.Slice.Castle.ArmorType) *
                               ArmorFormula.DamageFactor(data.Slice.Castle.Armor);
        Assert.True(expectedIncrease > 0);
        Assert.Equal(expectedIncrease, improvedHit - baselineHit, 6);
    }
}
