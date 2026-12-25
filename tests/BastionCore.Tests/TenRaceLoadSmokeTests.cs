using BastionDuel.Core.Data;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Ten-race preset loading smoke: every hand-authored slice loads with its
/// rules block, abilities merge cleanly and hand-registered summon units exist.
/// </summary>
public class TenRaceLoadSmokeTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void TenRaceSlices_AllLoadWithExpectedRulesAndManualUnits()
    {
        Assert.Equal(10, Production.RaceSlices.Count);

        var chaos = Production.GetRaceSlice("混亂");
        Assert.Equal("混亂", chaos.PlayerRace);
        Assert.Equal(16, chaos.Buildings.Count);
        Assert.NotNull(chaos.ProductionRules?.ChaosRules);

        var undead = Production.GetRaceSlice("不死");
        Assert.Equal("不死", undead.PlayerRace);
        Assert.Equal(16, undead.Buildings.Count);
        Assert.NotNull(undead.ProductionRules?.UndeadRules);

        var fallen = Production.GetRaceSlice("墮落");
        Assert.Equal("墮落", fallen.PlayerRace);
        Assert.Equal(16, fallen.Buildings.Count);
        Assert.NotNull(fallen.ProductionRules?.FallenRules);

        foreach (var id in new[] { "n00M", "n00R", "n00Q", "n00N", "n00O", "n00P", "n02V", "n01S" })
        {
            var unit = Production.GetUnit(id);
            Assert.False(unit.IsSapper, $"{id} unexpected sapper flag");
            Assert.False(unit.IsHero);
        }

        foreach (var id in new[] { "u002", "n00D", "u00A", "n00C", "u00B", "n01L", "u003", "n01M", "h01V" })
        {
            var unit = Production.GetUnit(id);
            Assert.True(unit.IsUndead, $"{id} must be undead");
            Assert.False(unit.IsHero);
        }

        Assert.NotNull(Production.GetUnit("n01C"));
        Assert.True(Production.GetBuilding("h02C").IsLegendary);
        Assert.True(Production.GetUnit("h02A").IsLegendary);
    }
}
