using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class BuildingPlacementTests
{
    private static double LowerCenterY(BattleSimulation sim, FactionId faction = FactionId.Player) =>
        sim.GetPlacementZone(faction, PlacementPlot.Lower).Y +
        sim.GetPlacementZone(faction, PlacementPlot.Lower).Height * 0.5;

    private static double UpperCenterY(BattleSimulation sim, FactionId faction = FactionId.Player) =>
        sim.GetPlacementZone(faction, PlacementPlot.Upper).Y +
        sim.GetPlacementZone(faction, PlacementPlot.Upper).Height * 0.5;

    private static double CenterX(BattleSimulation sim, PlacementPlot plot, FactionId faction = FactionId.Player)
    {
        var zone = sim.GetPlacementZone(faction, plot);
        return zone.X + zone.Width * 0.5;
    }

    [Fact]
    public void PlaceAtLowerPlot_StartsInLowerPlot_EvenWhenUsingFirstInternalSlot()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var y = LowerCenterY(sim);
        var x = CenterX(sim, PlacementPlot.Lower);

        Assert.True(sim.TryPlayerPlace("h000", x, y, out var message));
        var building = sim.Player.Slots[0];
        Assert.NotNull(building);
        Assert.Equal(x, building!.CenterX, precision: 12);
        Assert.Equal(y, building.CenterY, precision: 12);
        Assert.Equal(BattleLane.Single, building.Lane);
        Assert.Contains("开始建造 軍營", message);
        Assert.Contains("中央战线", message);

        SimHarness.StepTicks(sim, 25);
        var spawned = Assert.Single(sim.Units);
        Assert.Equal("hfoo", spawned.Definition.Id);
        Assert.Equal(BattleLane.Single, spawned.Lane);
    }

    [Fact]
    public void FourFreeBuildingsCanAllBeInLowerPlot_AndFifthIsRejected()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(
            data.WithSlice(data.Slice with { StartingGold = 2000 }),
            seed: 1,
            enableAi: false);
        var zone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);

        // 3 slots on the first row and 1 on a second row. All fit the same
        // lower plot: the plot is only a construction area, not a combat lane.
        var positions = new (double X, double Y)[]
        {
            (zone.X + 104, zone.Y + 42),
            (zone.X + 312, zone.Y + 42),
            (zone.X + 520, zone.Y + 42),
            (zone.X + 104, zone.Y + 134),
        };
        foreach (var (x, y) in positions)
        {
            Assert.True(sim.TryPlayerPlace("h000", x, y, out var message), message);
        }

        Assert.All(sim.Player.Slots, slot =>
        {
            Assert.NotNull(slot);
            Assert.Equal(BattleLane.Single, slot!.Lane);
        });

        var goldBefore = sim.Player.Gold;
        Assert.False(sim.TryPlayerPlace("h003", zone.X + 312, zone.Y + 134, out var fullMessage));
        Assert.Equal("没有空闲的建筑位。", fullMessage);
        Assert.Equal(goldBefore, sim.Player.Gold);
    }

    [Fact]
    public void CheckPlacement_RejectsOutsideOwnZoneOverlapsAndNonFinitePoints()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var bottom = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);
        var top = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        var enemyBottom = sim.GetPlacementZone(FactionId.Enemy, PlacementPlot.Lower);
        var x = bottom.X + bottom.Width * 0.5;
        var y = bottom.Y + bottom.Height * 0.5;

        Assert.True(sim.TryPlayerPlace("h000", x, y, out _));
        Assert.False(sim.CheckPlacement(FactionId.Player, x, y).Valid);
        Assert.Contains("重叠", sim.CheckPlacement(FactionId.Player, x, y).Reason);
        Assert.False(sim.CheckPlacement(
            FactionId.Player,
            enemyBottom.X + enemyBottom.Width * 0.5,
            enemyBottom.Y + enemyBottom.Height * 0.5).Valid);
        Assert.False(sim.CheckPlacement(FactionId.Player, top.X + 4, top.Y + 4).Valid);
        Assert.False(sim.CheckPlacement(FactionId.Player, double.NaN, y).Valid);
        Assert.False(sim.CheckPlacement(FactionId.Player, x, double.PositiveInfinity).Valid);

        var goldBefore = sim.Player.Gold;
        Assert.False(sim.TryPlayerPlace("h003", top.X + 4, top.Y + 4, out var message));
        Assert.Contains("建造区", message);
        Assert.Equal(goldBefore, sim.Player.Gold);
    }

    [Fact]
    public void DraggingExistingBuilding_MovesPlotButFutureUnitsStillUseSingleLane()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var bottomX = CenterX(sim, PlacementPlot.Lower);
        var bottomY = LowerCenterY(sim);
        var topX = CenterX(sim, PlacementPlot.Upper);
        var topY = UpperCenterY(sim);
        Assert.True(sim.TryPlayerPlace("h000", bottomX, bottomY, out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Single(sim.Units);
        Assert.Equal(BattleLane.Single, sim.Units[0].Lane);

        Assert.True(sim.TryPlayerMove(0, topX, topY, out var moveMessage));
        Assert.Contains("新落点", moveMessage);
        Assert.Contains("中央战线", moveMessage);
        Assert.Equal(BattleLane.Single, sim.Player.Slots[0]!.Lane);
        Assert.Equal(topX, sim.Player.Slots[0]!.CenterX, precision: 12);
        Assert.Equal(topY, sim.Player.Slots[0]!.CenterY, precision: 12);
        Assert.Equal(BattleLane.Single, sim.Units[0].Lane);

        SimHarness.StepTicks(sim, 500);
        var spawned = sim.Units
            .Where(unit => unit.Owner == FactionId.Player)
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.Equal(2, spawned.Length);
        Assert.All(spawned, unit => Assert.Equal(BattleLane.Single, unit.Lane));
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Single, 1), spawned[1].Y);
    }

    [Fact]
    public void DraggingExistingBuilding_AllowsOverlapWithItsOldFootprint_ButNotAnotherBuilding()
    {
        var sim = new BattleSimulation(
            SimHarness.LoadWith(gold: 750),
            seed: 1,
            enableAi: false);
        var zone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        var y = zone.Y + zone.Height * 0.5;
        Assert.True(sim.TryPlayerPlace("h000", zone.X + 150, y, out _));
        Assert.True(sim.TryPlayerPlace("h003", zone.X + 500, y, out _));

        // Moving by less than one footprint overlaps only the old self, which
        // is ignored while dragging that same slot.
        Assert.True(sim.TryPlayerMove(0, zone.X + 190, y, out _));
        Assert.Equal(zone.X + 190, sim.Player.Slots[0]!.CenterX, precision: 12);

        var xBefore = sim.Player.Slots[0]!.CenterX;
        Assert.False(sim.TryPlayerMove(0, zone.X + 500, y, out var overlapMessage));
        Assert.Contains("重叠", overlapMessage);
        Assert.Equal(xBefore, sim.Player.Slots[0]!.CenterX, precision: 12);
        Assert.False(sim.TryPlayerMove(0, zone.X + 4, y, out var outsideMessage));
        Assert.Contains("建造区", outsideMessage);
        Assert.Equal(xBefore, sim.Player.Slots[0]!.CenterX, precision: 12);
        Assert.False(sim.TryPlayerMove(9, zone.X + 190, y, out _));
    }

    [Fact]
    public void PlayerUpgrade_UsesExplicitSourceBuildingAndKeepsItsPositionAndSingleLane()
    {
        var sim = new BattleSimulation(
            SimHarness.LoadWith(gold: 750),
            seed: 1,
            enableAi: false);
        var topZone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        var bottomZone = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);
        var topPosition = (X: topZone.X + 206, Y: topZone.Y + topZone.Height * 0.5);
        var bottomPosition = (X: bottomZone.X + 206, Y: bottomZone.Y + bottomZone.Height * 0.5);
        Assert.True(sim.TryPlayerPlace("h000", topPosition.X, topPosition.Y, out _));
        Assert.True(sim.TryPlayerPlace("h000", bottomPosition.X, bottomPosition.Y, out _));
        SimHarness.StepTicks(sim, 25);

        Assert.True(sim.TryPlayerUpgrade("h039", 1, out var message));
        Assert.Contains("开始升级 軍營 → 據點", message);
        Assert.Equal("h000", sim.Player.Slots[0]!.Definition.Id);
        Assert.Equal("h039", sim.Player.Slots[1]!.Definition.Id);
        Assert.Equal(bottomPosition.X, sim.Player.Slots[1]!.CenterX, precision: 12);
        Assert.Equal(bottomPosition.Y, sim.Player.Slots[1]!.CenterY, precision: 12);
        Assert.Equal(BattleLane.Single, sim.Player.Slots[1]!.Lane);

        var goldBefore = sim.Player.Gold;
        Assert.False(sim.TryPlayerUpgrade("h039", 1, out var wrongSource));
        Assert.Contains("无法升级", wrongSource);
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal("h000", sim.Player.Slots[0]!.Definition.Id);
    }
}
