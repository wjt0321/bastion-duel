using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// h012 is a production-only human structure outside the canonical action list.
/// These checks cover its definition, the exact non-compounding RM income
/// table, under-construction exclusion, real destruction and bounty.
/// </summary>
public class ProductionTreasuryVaultTests
{
    private static GameData Rich()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return data.WithSlice(data.Slice with { StartingGold = 100_000, StartingLumber = 100_000 });
    }

    [Fact]
    public void TreasuryVault_UsesAuditedRecordAndRealIncomeTableThroughElevenCompletedVaults()
    {
        var data = Rich();
        Assert.True(data.Buildings.ContainsKey("h012"));
        var definition = data.GetBuilding("h012");
        Assert.Equal(350, definition.GoldCost);
        Assert.Equal(500, definition.LumberCost);
        Assert.Equal(650, definition.MaxHp);
        Assert.Equal(5, definition.Armor);
        Assert.Equal(BastionDuel.Core.Rules.ArmorType.Fort, definition.ArmorType);
        Assert.Equal(3, definition.RequiredTechLevel);
        Assert.Equal(1.0, definition.BuildTimeSeconds);
        Assert.Null(definition.SpawnUnitId);
        var rules = data.Slice.ProductionRules!;
        Assert.Equal(0.5, rules.BuildingCombat["h012"].HpRegenPerSecond);
        Assert.Equal(99, rules.BuildingCombat["h012"].BountyGold);
        Assert.Equal(0.0, rules.IncomeFactorByBuildingId["h012"]);
        Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId["h012"]);

        var sim = new BattleSimulation(data, seed: 2, enableAi: false);
        var baselineIncome = sim.GetNextIncomeGold(sim.Player);
        Assert.Equal(5, baselineIncome);
        Assert.Equal(0, sim.GetTreasuryVaultCount(sim.Player.Id));
        Assert.Equal(1.0, sim.GetTreasuryVaultIncomeMultiplier(sim.Player.Id));
        var expected = new[]
        {
            1.0, 1.25, 1.4625, 1.6425, 1.795, 1.925, 2.035, 2.13, 2.21, 2.2775,
        };
        for (var count = 1; count <= 11; count++)
        {
            var goldBefore = sim.Player.Gold;
            var lumberBefore = sim.Player.Lumber;
            Assert.True(sim.TryPlayerBuildTreasuryVault(out var started), started);
            Assert.Equal(goldBefore - 350, sim.Player.Gold);
            Assert.Equal(lumberBefore - 500, sim.Player.Lumber);
            var building = Assert.IsType<BuildingState>(sim.Player.Slots[count - 1]);
            Assert.Equal("h012", building.Definition.Id);
            Assert.True(building.IsUnderConstruction);
            // Construction does not yet count toward the RM completion increment.
            Assert.Equal(count - 1, sim.GetTreasuryVaultCount(sim.Player.Id));
            Assert.Equal(25, building.ConstructionTotalTicks);
            SimHarness.StepTicks(sim, 25);
            Assert.False(building.IsUnderConstruction);
            Assert.Equal(building.MaxHp, building.Hp);
            Assert.Equal(count, sim.GetTreasuryVaultCount(sim.Player.Id));
            var factor = count < expected.Length ? expected[count] : expected[^1] + (count - 9) * 0.0625;
            Assert.Equal(factor, sim.GetTreasuryVaultIncomeMultiplier(sim.Player.Id), 10);
            Assert.Equal((int)Math.Floor(baselineIncome * factor + 1e-9), sim.GetNextIncomeGold(sim.Player));
        }
    }

    [Fact]
    public void TreasuryVault_RequiresTechLevelThreeInOptionalTechMode()
    {
        var data = Rich();
        var sim = new BattleSimulation(data, seed: 2, enableAi: false, enableTechMode: true);
        var gold = sim.Player.Gold;
        Assert.False(sim.TryPlayerBuildTreasuryVault(out var blocked));
        Assert.Contains("技术水平 3", blocked);
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Equal(0, sim.GetTreasuryVaultCount(sim.Player.Id));
    }

    [Fact]
    public void TreasuryVault_CanBeFreelyPlacedInBottomZoneAndRejectsWrongPlacementWithoutCharge()
    {
        var data = Rich();
        var sim = new BattleSimulation(data, seed: 2, enableAi: false);
        var gold = sim.Player.Gold;
        Assert.False(sim.TryPlayerPlace("h012", 5, 5, out var outside), outside);
        Assert.Contains("建造区", outside);
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Null(sim.Player.Slots[0]);

        var zone = data.Slice.BuildingPlacement.PlayerBottom;
        var x = zone.X + zone.Width * 0.5;
        var y = zone.Y + zone.Height * 0.5;
        Assert.Equal(BattleLane.Single, BattleGeometry.LaneForY(y));
        Assert.True(sim.TryPlayerPlace("h012", x, y, out var placed), placed);
        var vault = Assert.IsType<BuildingState>(sim.Player.Slots[0]);
        Assert.Equal("h012", vault.Definition.Id);
        Assert.Equal(x, vault.CenterX);
        Assert.Equal(y, vault.CenterY);
        Assert.Equal(gold - 350, sim.Player.Gold);
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(1, sim.GetTreasuryVaultCount(sim.Player.Id));
        Assert.Equal(6, sim.GetNextIncomeGold(sim.Player));
    }

    [Fact]
    public void TreasuryVault_IsRealBuildingAndDestructionRemovesItsIncomeMultiplier()
    {
        var sim = new BattleSimulation(Rich(), seed: 7, enableAi: false);
        Assert.True(sim.TryPlayerBuildTreasuryVault(out var started), started);
        SimHarness.StepTicks(sim, 25);
        var vault = Assert.IsType<BuildingState>(sim.Player.Slots[0]);
        Assert.Equal(1, sim.GetTreasuryVaultCount(sim.Player.Id));
        var boostedIncome = sim.GetNextIncomeGold(sim.Player);
        Assert.Equal(6, boostedIncome);

        // Normal units ignore buildings; destruction is staged through the
        // shared non-unit damage path (nuclear strikes).
        SimHarness.DamageProductionBuilding(sim, vault, vault.MaxHp + 1, FactionId.Enemy);
        Assert.True(vault.IsDestroyed);
        Assert.Equal(0, vault.Hp);
        Assert.Null(sim.Player.Slots[0]);
        Assert.Equal(1, sim.Player.BuildingsLost);
        Assert.Equal(1, sim.Enemy.BuildingsDestroyed);
        Assert.True(sim.Enemy.BountyGoldEarned >= 99);
        Assert.Equal(0, sim.GetTreasuryVaultCount(sim.Player.Id));
        Assert.Equal(1.0, sim.GetTreasuryVaultIncomeMultiplier(sim.Player.Id));
        Assert.Equal(5, sim.GetNextIncomeGold(sim.Player));
        Assert.True(boostedIncome > sim.GetNextIncomeGold(sim.Player));
    }
}
