using BastionDuel.Core.Data;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration65TenRaceTechBalanceTests
{
    private static readonly GameData BaseData =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] AllRaces =
    {
        "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落",
    };

    [Fact]
    public void AllTenRaces_HaveActiveTechModeOverridesWithoutChangingBaseValues()
    {
        var techData = BaseData.WithTechMode();

        foreach (var race in AllRaces)
        {
            var baseSlice = BaseData.GetRaceSlice(race);
            var techSlice = techData.GetRaceSlice(race);
            var differs = baseSlice.Buildings.Any(id =>
                BaseData.GetBuilding(id).GoldCost != techData.GetBuilding(id).GoldCost ||
                BaseData.GetBuilding(id).LumberCost != techData.GetBuilding(id).LumberCost ||
                Math.Abs(
                    baseSlice.ProductionRules!.SpawnIntervalSecondsByBuildingId.GetValueOrDefault(id) -
                    techSlice.ProductionRules!.SpawnIntervalSecondsByBuildingId.GetValueOrDefault(id)) > 1e-6);
            Assert.True(differs, $"Race '{race}' must have active tech_mode_overrides.");
        }

        // Night Elf slowed in tech mode, base untouched.
        Assert.Equal(10.0, BaseData.GetRaceSlice("夜精靈").ProductionRules!.SpawnIntervalSecondsByBuildingId["h00S"]);
        Assert.Equal(14.0, techData.GetRaceSlice("夜精靈").ProductionRules!.SpawnIntervalSecondsByBuildingId["h00S"]);
        Assert.Equal(23.0, techData.GetRaceSlice("夜精靈").ProductionRules!.SpawnIntervalSecondsByBuildingId["h028"]);

        // Naga T3 unlocked for AI economy in tech mode, base untouched.
        Assert.Equal(525, BaseData.GetBuilding("h05F").GoldCost);
        Assert.Equal(395, techData.GetBuilding("h05F").GoldCost);
        Assert.Equal(185, techData.GetBuilding("h05F").LumberCost);
        Assert.Equal(14.0, techData.GetRaceSlice("納迦").ProductionRules!.SpawnIntervalSecondsByBuildingId["h05F"]);

        // Human paced faster in tech mode, base untouched.
        Assert.Equal(10.0, BaseData.GetRaceSlice("人類").ProductionRules!.SpawnIntervalSecondsByBuildingId["h000"]);
        Assert.Equal(8.5, techData.GetRaceSlice("人類").ProductionRules!.SpawnIntervalSecondsByBuildingId["h000"]);
        Assert.Equal(265, techData.GetBuilding("h036").GoldCost);
        Assert.Equal(150, techData.GetBuilding("h036").LumberCost);
    }
}
