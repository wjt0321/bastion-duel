using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class BuildingPlacementTests
{
    private static double BottomCenterY(BattleSimulation sim, FactionId faction = FactionId.Player) =>
        sim.GetPlacementZone(faction, BattleLane.Bottom).Y +
        sim.GetPlacementZone(faction, BattleLane.Bottom).Height * 0.5;

    private static double TopCenterY(BattleSimulation sim, FactionId faction = FactionId.Player) =>
        sim.GetPlacementZone(faction, BattleLane.Top).Y +
        sim.GetPlacementZone(faction, BattleLane.Top).Height * 0.5;

    private static double CenterX(BattleSimulation sim, BattleLane lane, FactionId faction = FactionId.Player)
    {
        var zone = sim.GetPlacementZone(faction, lane);
        return zone.X + zone.Width * 0.5;
    }

    [Fact]
    public void PlaceAtBottom_StartsInBottomZone_EvenWhenUsingFirstInternalSlot()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var y = BottomCenterY(sim);
        var x = CenterX(sim, BattleLane.Bottom);

        Assert.True(sim.TryPlayerPlace("h000", x, y, out var message));
        var building = sim.Player.Slots[0];
        Assert.NotNull(building);
        Assert.Equal(x, building!.CenterX, precision: 12);
        Assert.Equal(y, building.CenterY, precision: 12);
        Assert.Equal(BattleLane.Bottom, building.Lane);
        Assert.Contains("开始建造 軍營", message);

        SimHarness.StepTicks(sim, 25);
        var spawned = Assert.Single(sim.Units);
        Assert.Equal("hfoo", spawned.Definition.Id);
        Assert.Equal(BattleLane.Bottom, spawned.Lane);
    }

    [Fact]
    public void FourFreeBuildingsCanAllBeInBottomZone_AndFifthIsRejected()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(
            data.WithSlice(data.Slice with { StartingGold = 2000 }),
            seed: 1,
            enableAi: false);
        var zone = sim.GetPlacementZone(FactionId.Player, BattleLane.Bottom);

        // 3 slots on the first row and 1 on a second row. All fit the same
        // bottom zone: the lane is no longer alternated by internal slot.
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
            Assert.Equal(BattleLane.Bottom, slot!.Lane);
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
        var bottom = sim.GetPlacementZone(FactionId.Player, BattleLane.Bottom);
        var top = sim.GetPlacementZone(FactionId.Player, BattleLane.Top);
        var enemyBottom = sim.GetPlacementZone(FactionId.Enemy, BattleLane.Bottom);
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
    public void DraggingExistingBuilding_ChangesFutureLaneButNotUnitsAlreadySpawned()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        var bottomX = CenterX(sim, BattleLane.Bottom);
        var bottomY = BottomCenterY(sim);
        var topX = CenterX(sim, BattleLane.Top);
        var topY = TopCenterY(sim);
        Assert.True(sim.TryPlayerPlace("h000", bottomX, bottomY, out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Single(sim.Units);
        Assert.Equal(BattleLane.Bottom, sim.Units[0].Lane);

        Assert.True(sim.TryPlayerMove(0, topX, topY, out var moveMessage));
        Assert.Contains("上路", moveMessage);
        Assert.Equal(BattleLane.Top, sim.Player.Slots[0]!.Lane);
        Assert.Equal(topX, sim.Player.Slots[0]!.CenterX, precision: 12);
        Assert.Equal(topY, sim.Player.Slots[0]!.CenterY, precision: 12);
        Assert.Equal(BattleLane.Bottom, sim.Units[0].Lane);

        SimHarness.StepTicks(sim, 500);
        var spawned = sim.Units.Where(unit => unit.Owner == FactionId.Player).ToArray();
        Assert.Equal(2, spawned.Length);
        Assert.Contains(spawned, unit => unit.Lane == BattleLane.Bottom);
        Assert.Contains(spawned, unit => unit.Lane == BattleLane.Top);
    }

    [Fact]
    public void DraggingExistingBuilding_AllowsOverlapWithItsOldFootprint_ButNotAnotherBuilding()
    {
        var sim = new BattleSimulation(
            SimHarness.LoadWith(gold: 750),
            seed: 1,
            enableAi: false);
        var zone = sim.GetPlacementZone(FactionId.Player, BattleLane.Top);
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
    public void PlayerUpgrade_UsesExplicitSourceBuildingAndKeepsItsPositionAndLane()
    {
        var sim = new BattleSimulation(
            SimHarness.LoadWith(gold: 750),
            seed: 1,
            enableAi: false);
        var topZone = sim.GetPlacementZone(FactionId.Player, BattleLane.Top);
        var bottomZone = sim.GetPlacementZone(FactionId.Player, BattleLane.Bottom);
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
        Assert.Equal(BattleLane.Bottom, sim.Player.Slots[1]!.Lane);

        var goldBefore = sim.Player.Gold;
        Assert.False(sim.TryPlayerUpgrade("h039", 1, out var wrongSource));
        Assert.Contains("无法升级", wrongSource);
        Assert.Equal(goldBefore, sim.Player.Gold);
        Assert.Equal("h000", sim.Player.Slots[0]!.Definition.Id);
    }
}
