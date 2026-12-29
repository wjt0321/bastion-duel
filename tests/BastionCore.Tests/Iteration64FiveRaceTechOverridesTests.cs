using BastionDuel.Core.Data;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration64FiveRaceTechOverridesTests
{
    private static readonly GameData BaseData =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void AllFiveNewlyCalibratedRaces_ApplyTechModeOverridesWithoutChangingBaseValues()
    {
        var techData = BaseData.WithTechMode();

        // North: slow/cost-up cheap 0-lumber T3 (h03S), cut lumber on traditional T3 (h021/h02G).
        var northBase = BaseData.GetRaceSlice("北方").ProductionRules!;
        var northTech = techData.GetRaceSlice("北方").ProductionRules!;
        Assert.Equal(10.0, northBase.SpawnIntervalSecondsByBuildingId["h03S"]);
        Assert.Equal(12.0, northTech.SpawnIntervalSecondsByBuildingId["h03S"]);
        Assert.Equal(430, techData.GetBuilding("h03S").GoldCost);
        Assert.Equal(375, BaseData.GetBuilding("h021").LumberCost);
        Assert.Equal(220, techData.GetBuilding("h021").LumberCost);

        // Elf: relieve 375-lumber 23s T3 bottleneck (h00X/h02D).
        var elfBase = BaseData.GetRaceSlice("精靈").ProductionRules!;
        var elfTech = techData.GetRaceSlice("精靈").ProductionRules!;
        Assert.Equal(23.0, elfBase.SpawnIntervalSecondsByBuildingId["h00X"]);
        Assert.Equal(15.0, elfTech.SpawnIntervalSecondsByBuildingId["h00X"]);
        Assert.Equal(375, BaseData.GetBuilding("h00X").LumberCost);
        Assert.Equal(170, techData.GetBuilding("h00X").LumberCost);
        Assert.Equal(170, techData.GetBuilding("h02D").LumberCost);

        // Chaos: relieve expensive/slow T1-T3 progression (h01X/h01P/h007).
        var chaosBase = BaseData.GetRaceSlice("混亂").ProductionRules!;
        var chaosTech = techData.GetRaceSlice("混亂").ProductionRules!;
        Assert.Equal(22.0, chaosBase.SpawnIntervalSecondsByBuildingId["h01X"]);
        Assert.Equal(15.0, chaosTech.SpawnIntervalSecondsByBuildingId["h01X"]);
        Assert.Equal(350, BaseData.GetBuilding("h01X").LumberCost);
        Assert.Equal(195, techData.GetBuilding("h01X").LumberCost);
        Assert.Equal(395, BaseData.GetBuilding("h01P").LumberCost);
        Assert.Equal(215, techData.GetBuilding("h01P").LumberCost);

        // Undead: relieve 375-lumber 23s T3 bottleneck (h055/h02C).
        var undeadBase = BaseData.GetRaceSlice("不死").ProductionRules!;
        var undeadTech = techData.GetRaceSlice("不死").ProductionRules!;
        Assert.Equal(23.0, undeadBase.SpawnIntervalSecondsByBuildingId["h055"]);
        Assert.Equal(15.0, undeadTech.SpawnIntervalSecondsByBuildingId["h055"]);
        Assert.Equal(375, BaseData.GetBuilding("h055").LumberCost);
        Assert.Equal(195, techData.GetBuilding("h055").LumberCost);
        Assert.Equal(195, techData.GetBuilding("h02C").LumberCost);

        // Fallen: balance 0-lumber T3 (h04P) and 375-lumber T3 (h09Y/h01W).
        var fallenBase = BaseData.GetRaceSlice("墮落").ProductionRules!;
        var fallenTech = techData.GetRaceSlice("墮落").ProductionRules!;
        Assert.Equal(150, BaseData.GetBuilding("h04P").GoldCost);
        Assert.Equal(165, techData.GetBuilding("h04P").GoldCost);
        Assert.Equal(22.0, fallenBase.SpawnIntervalSecondsByBuildingId["h09Y"]);
        Assert.Equal(16.0, fallenTech.SpawnIntervalSecondsByBuildingId["h09Y"]);
        Assert.Equal(375, BaseData.GetBuilding("h09Y").LumberCost);
        Assert.Equal(210, techData.GetBuilding("h09Y").LumberCost);
        Assert.Equal(200, techData.GetBuilding("h01W").LumberCost);
    }
}
