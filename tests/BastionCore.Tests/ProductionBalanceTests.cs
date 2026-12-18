using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class ProductionBalanceTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly GameData Profile = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    internal static BattleSimulation Match(ulong seed = 13)
    {
        var data = Profile.WithSlice(Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            Castle = Profile.Slice.Castle with { MaxHp = 1000000 },
        });
        return new BattleSimulation(data, seed, enableAi: false);
    }

    [Theory]
    [InlineData("h000", "hfoo", 275, 525)]
    [InlineData("h003", "hrif", 275, 525)]
    [InlineData("h004", "hmtm", 275, 525)]
    [InlineData("h015", "h016", 275, 525)]
    [InlineData("h037", "h03B", 275, 525)]
    [InlineData("h006", "h013", 275, 525)]
    [InlineData("h00K", "n005", 275, 525)]
    [InlineData("h039", "h03A", 475, 925)]
    [InlineData("h036", "h027", 675, 1325)]
    [InlineData("h05D", "h0A2", 450, 875)]
    [InlineData("h0A1", "h05C", 475, 925)]
    [InlineData("h038", "h03C", 575, 1125)]
    [InlineData("h09J", "h00Y", 675, 1325)]
    public void BothSidesTrainFullCyclesAfterCompletion(string id, string unitId, int first, int second)
    {
        var sim = Match();
        var chain = new Stack<string>();
        for (string? next = id; next != null; next = Profile.GetBuilding(next).PreviousBuildingId)
        {
            chain.Push(next);
        }
        while (chain.TryPop(out var buildingId))
        {
            Assert.True(sim.TryPlayerAction(buildingId, out var message), message);
            Assert.True(sim.TryIssueAction(FactionId.Enemy, buildingId, out message), message);
            SimHarness.StepTicks(sim, 25);
        }

        var cycle = first - 25;
        Assert.Equal(cycle, sim.Player.Slots[0]!.SpawnRemainingTicks);
        Assert.Equal(cycle, sim.Enemy.Slots[0]!.SpawnRemainingTicks);
        if (id == "h036")
        {
            Assert.Equal(75, sim.Tick);
            Assert.Equal(725, sim.Tick + cycle);
        }
        SimHarness.StepTicks(sim, cycle - 1);
        Assert.Equal(0, sim.Player.UnitsSpawned);
        Assert.Equal(0, sim.Enemy.UnitsSpawned);
        sim.Step();
        Assert.Equal(1, sim.Player.UnitsSpawned);
        Assert.Equal(1, sim.Enemy.UnitsSpawned);
        Assert.All(sim.Units, unit => Assert.Equal(unitId, unit.Definition.Id));
        SimHarness.StepTicks(sim, second - first - 1);
        Assert.Equal(1, sim.Player.UnitsSpawned);
        Assert.Equal(1, sim.Enemy.UnitsSpawned);
        sim.Step();
        Assert.Equal(2, sim.Player.UnitsSpawned);
        Assert.Equal(2, sim.Enemy.UnitsSpawned);
    }

    [Fact]
    public void UpgradeCancelsTheLastTickOfTheOldTrainingCycle()
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 274);
        Assert.Equal(1, sim.Player.Slots[0]!.SpawnRemainingTicks);
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out _));
        sim.Step();
        Assert.Equal(0, sim.Player.UnitsSpawned);
        SimHarness.StepTicks(sim, 24);
        Assert.Equal(450, sim.Player.Slots[0]!.SpawnRemainingTicks);
        SimHarness.StepTicks(sim, 449);
        Assert.Equal(0, sim.Player.UnitsSpawned);
        sim.Step();
        Assert.Equal(749, sim.Tick);
        Assert.Equal("h03A", Assert.Single(sim.Units).Definition.Id);
    }

    [Fact]
    public void PausingTrainingPreservesTheFirstCycle()
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 125);
        var building = sim.Player.Slots[0]!;
        Assert.Equal(150, building.SpawnRemainingTicks);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        SimHarness.StepTicks(sim, 100);
        Assert.Equal(150, building.SpawnRemainingTicks);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, true, out _));
        SimHarness.StepTicks(sim, 149);
        Assert.Equal(1, building.SpawnRemainingTicks);
        Assert.Equal(0, sim.Player.UnitsSpawned);
        sim.Step();
        Assert.Equal(1, sim.Player.UnitsSpawned);
    }

    [Theory]
    [InlineData(false, 420, 415)]
    [InlineData(true, 415, 420)]
    public void FirstCompletionPaysOncePerOwnerWithPlayerWinningTies(bool enemyFirst, int player, int enemy)
    {
        var sim = new BattleSimulation(Profile, seed: 6, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        if (enemyFirst)
        {
            sim.Step();
        }
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.Equal(5, sim.GetNextIncomeGold(sim.Player));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(player, sim.Player.Gold);
        Assert.Equal(enemy, sim.Enemy.Gold);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(player - 100, sim.Player.Gold);
    }

    [Theory]
    [InlineData(250, 725)]
    [InlineData(275, 750)]
    public void OpeningUpgradeTradesInfantryProgressForEarlierGuard(int order, int guardian)
    {
        var sim = new BattleSimulation(Profile, seed: 1, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 250);
        // 500 start - 100 barracks + 20 first-build reward + 7 at ticks 125 and 250.
        Assert.Equal(434, sim.Player.Gold);
        SimHarness.StepTicks(sim, order - 250);
        var infantry = order >= 275 ? 1 : 0;
        Assert.Equal(infantry, sim.Player.UnitsSpawned);
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out _));
        SimHarness.StepTicks(sim, guardian - order - 1);
        Assert.Equal(infantry, sim.Player.UnitsSpawned);
        sim.Step();
        Assert.Equal(guardian, sim.Tick);
        Assert.Single(sim.Units, u => u.Definition.Id == "h03A");
        Assert.Equal(infantry, sim.Units.Count(u => u.Definition.Id == "hfoo"));
    }

    [Fact]
    public void IncomeUsesOldContributionUpToAndIncludingUpgradeCompletionTick()
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 225);
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out _));
        Assert.Equal(7, sim.GetNextIncomeGold(sim.Player));
        var before = sim.Player.Gold;
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(before + 7, sim.Player.Gold);
        Assert.Equal(10, sim.GetNextIncomeGold(sim.Player));
        SimHarness.StepTicks(sim, 125);
        Assert.Equal(before + 17, sim.Player.Gold);
    }

    [Theory]
    [InlineData(25, 25)]
    [InlineData(26, 25)]
    [InlineData(50, 47)]
    [InlineData(54, 50)]
    [InlineData(200, 130)]
    [InlineData(225, 135)]
    public void IncomeTaxIsMarginalWithAnEightyPercentCeiling(int taxable, int paid)
    {
        Assert.Equal(paid, (int)BattleSimulation.IncomeAfterTax(taxable));
    }

    [Theory]
    [InlineData(false, 29)]
    [InlineData(true, 29)]
    public void VaultTruncatesBeforeTaxAndSingleLaneRewardPrecedesFinalTruncation(bool earlyVault, int paid)
    {
        var sim = Match();
        for (var index = 0; index < 10; index++)
        {
            if (index == (earlyVault ? 8 : 9))
            {
                Assert.True(sim.TryPlayerBuildTreasuryVault(out _));
            }
            else
            {
                Assert.True(sim.TryPlayerAction("h000", out _));
            }
        }
        SimHarness.StepTicks(sim, 749);
        Assert.Equal(20, sim.Player.FirstConstructionReward);
        Assert.Equal(27.7m, BattleSimulation.IncomeAfterTax(28));
        // Every barracks feeds the one central route, so the player holds the
        // lane regardless of which slot the vault took.
        Assert.True(sim.IsLaneDominatedBy(FactionId.Player));
        Assert.Equal(paid, sim.GetNextIncomeGold(sim.Player));
        var before = sim.Player.Gold;
        sim.Step();
        Assert.Equal(before + paid, sim.Player.Gold);
    }

    [Fact]
    public void LumberUsesIntegerDivisionAndBountyIncludesTheOneSidedDieExactlyOnce()
    {
        var sim = new BattleSimulation(Profile, seed: 4, enableAi: false);
        Assert.Equal(157, sim.GetLumberRefund(Profile.GetBuilding("h004")));
        Assert.Equal(0, sim.GetLumberRefund(Profile.GetBuilding("h036")));
        Assert.True(sim.TryPlayerAction("h004", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(282, sim.Player.Lumber);
        Assert.Equal(4, Profile.GetUnit("hfoo").BountyGold);
        Assert.Equal(5, Profile.GetUnit("hrif").BountyGold);
        var barracks = sim.Enemy.Slots[0]!;
        var gold = sim.Player.Gold;
        SimHarness.DamageProductionBuilding(sim, barracks, barracks.MaxHp, FactionId.Player);
        SimHarness.DamageProductionBuilding(sim, barracks, barracks.MaxHp, FactionId.Player);
        Assert.Equal(20, sim.Player.BountyGoldEarned);
        Assert.Equal(gold + 20, sim.Player.Gold);
        Assert.Equal(1, sim.Player.BuildingsDestroyed);
    }

    [Theory]
    [InlineData(true, 14000)]
    [InlineData(false, 14000)]
    [InlineData(true, 5000)]
    [InlineData(false, 5000)]
    public void SingleRouteOpeningComparison(bool immediate, int castleHp)
    {
        var data = Profile.WithSlice(Profile.Slice with
        {
            SpawnImmediatelyOnCompletion = immediate,
            Castle = Profile.Slice.Castle with { MaxHp = castleHp },
        });
        var sim = new BattleSimulation(data, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        long? first = null, clash = null, upgrade = null, hit = null;
        while (sim.Outcome == BattleOutcome.Ongoing && sim.Tick < 25000)
        {
            sim.Step();
            if (sim.Player.UnitsSpawned > 0)
            {
                first ??= sim.Tick;
            }
            if (sim.Player.Gold >= 175)
            {
                upgrade ??= sim.Tick;
            }
            if (sim.Tick == 250)
            {
                Assert.True(sim.TryPlayerPlace("h000", 576, 718, out _));
                Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
                // Mirror the lower site. TryIssueAction has no coordinate parameter.
                var lower = sim.Enemy.Slots[1]!;
                lower.CenterX = BattleGeometry.ArenaWidth - 576;
                lower.CenterY = 718;
            }
            if (sim.Tick == 1250)
            {
                Assert.True(sim.TryPlayerAction("h000", out _));
            }
            if (clash == null)
            {
                foreach (var attack in sim.RecentAttackFx.Where(a => a.TargetInstanceId != null))
                {
                    clash ??= attack.Tick;
                }
            }
            if (sim.Enemy.CastleHp < castleHp || sim.Player.CastleHp < castleHp)
            {
                hit ??= sim.Tick;
            }
        }
        output.WriteLine($"Opening immediate={immediate} hp={castleHp} first={first} clash={clash} " +
            $"upgrade={upgrade} hit={hit} end={sim.Tick} outcome={sim.Outcome}");
        Assert.Equal(immediate ? 25L : 275L, first);
        // With the 500-gold opening, 175 gold for the first upgrade is already
        // available on tick 1; income rate no longer gates this probe.
        Assert.Equal(1, upgrade);
        Assert.True(first < clash && clash < hit && hit < sim.Tick);
        Assert.Equal(BattleOutcome.PlayerWin, sim.Outcome);
    }

    [Theory]
    [InlineData("h003", 500)]
    [InlineData("h004", 1000)]
    public void FirstCastleVolleyRecordsActualMarchDistance(string id, double hold)
    {
        var sim = Match(31);
        Assert.True(sim.TryPlayerAction(id, out _));
        SimHarness.StepUntil(sim, () => sim.Units.Count > 0, 700);
        var unit = Assert.Single(sim.Units);
        var spawned = sim.Tick;
        SimHarness.StepUntil(sim, () => sim.Enemy.CastleHp < sim.Enemy.CastleMaxHp, 500);
        output.WriteLine($"Assault id={id} start={spawned} hit={sim.Tick} march={unit.X - BattleGeometry.PlayerSpawnX}");
        Assert.Equal(BattleGeometry.EnemyCastleFrontX - hold, unit.X, 6);
        Assert.InRange(hold, unit.Definition.PrimaryAttack.MinRange, unit.Definition.PrimaryAttack.Range);
    }

    [Fact]
    public void TempleCopiesSpawnCoordinatesAndExcludesLegendaryUnits()
    {
        Assert.Equal(15, Profile.Slice.ProductionRules!.HeroTempleDuplicateChancePercent);
        var data = Profile.WithSlice(Profile.Slice with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
            ProductionRules = Profile.Slice.ProductionRules with
            {
                StartingFoodCap = 4,
                HeroTempleDuplicateChancePercent = 100,
            },
        });
        var sim = new BattleSimulation(data, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h05G", out _));
        Assert.True(sim.TryPlayerAction("h05G", out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h015", out _));
        SimHarness.StepTicks(sim, 25);
        Assert.True(sim.TryPlayerUpgrade("h09J", 3, out _));
        SimHarness.StepTicks(sim, 250);
        Assert.Equal(3, sim.Player.UnitsSpawned);
        var firstSpawn = sim.Units[0];
        Assert.All(sim.Units, unit =>
        {
            Assert.Equal(FactionId.Player, unit.Owner);
            Assert.Equal("hfoo", unit.Definition.Id);
            Assert.Equal((firstSpawn.Lane, firstSpawn.X, firstSpawn.Y), (unit.Lane, unit.X, unit.Y));
        });
        SimHarness.StepTicks(sim, 1050);
        Assert.Single(sim.Units, unit => unit.Definition.Id == "h00Y");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(13)]
    [InlineData(31)]
    public void AiTrainsBeforeItsFirstUpgrade(int seed)
    {
        var sim = new BattleSimulation(Profile, (ulong)seed, enableAi: true);
        SimHarness.StepUntil(sim, () => sim.Enemy.Slots.Any(b => b != null), 250);
        var placed = sim.Tick;
        var first = sim.Enemy.Slots.First(b => b != null)!;
        var id = first.Definition.Id;
        Assert.NotNull(first.Definition.SpawnUnitId);
        var intervalSeconds = Profile.GetUnit(first.Definition.SpawnUnitId!).SpawnIntervalSeconds;
        if (Profile.Slice.ProductionRules is { } productionRules &&
            productionRules.SpawnIntervalSecondsByBuildingId.TryGetValue(id, out var overrideSeconds))
        {
            intervalSeconds = overrideSeconds;
        }
        var expected = placed + first.ConstructionRemainingTicks + (int)(intervalSeconds * 25);
        SimHarness.StepUntil(sim, () => sim.Enemy.UnitsSpawned > 0, 1500);
        output.WriteLine($"AI seed={seed} site={id} order={placed} expected={expected} first={sim.Tick}");
        Assert.Equal(id, first.Definition.Id);
        Assert.Equal(expected, sim.Tick);
    }

    [Theory]
    [InlineData(5000, 1)]
    [InlineData(5000, 13)]
    [InlineData(5000, 31)]
    [InlineData(14000, 1)]
    [InlineData(14000, 13)]
    [InlineData(14000, 31)]
    public void AiCastleHealthComparison(int castleHp, int seed)
    {
        var data = Profile.WithSlice(Profile.Slice with
        {
            Castle = Profile.Slice.Castle with { MaxHp = castleHp },
        });
        var sim = new BattleSimulation(data, (ulong)seed, enableAi: true);
        Assert.True(sim.TryPlayerPlace("h000", 576, 300, out _));
        SimHarness.StepTicks(sim, 250);
        Assert.True(sim.TryPlayerPlace("h003", 576, 718, out _));
        SimHarness.StepUntil(sim, () => sim.Player.CastleHp < castleHp || sim.Enemy.CastleHp < castleHp, 5000);
        var hit = sim.Tick;
        SimHarness.StepUntil(sim, () => sim.Outcome != BattleOutcome.Ongoing, 30000);
        var aiBuildings = sim.Enemy.Slots.Count(b => b is { IsUnderConstruction: false });
        output.WriteLine($"AI match seed={seed} hp={castleHp} hit={hit} end={sim.Tick} " +
            $"outcome={sim.Outcome} aiBuildings={aiBuildings}");
        Assert.True(aiBuildings >= 2);
        Assert.True(sim.Tick > hit);
    }

    [Theory]
    [InlineData(false, false, 5)]
    [InlineData(false, true, 3)]
    [InlineData(true, false, 6)]
    [InlineData(true, true, 4)]
    public void FirstMinuteProductionIsMeasuredFromTheOrder(bool immediate, bool upgrade, int count)
    {
        var data = Profile.WithSlice(Profile.Slice with { SpawnImmediatelyOnCompletion = immediate, StartingGold = 500 });
        var sim = new BattleSimulation(data, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        if (upgrade)
        {
            SimHarness.StepTicks(sim, 25);
            Assert.True(sim.TryPlayerUpgrade("h039", 0, out _));
        }
        var before = sim.Player.UnitsSpawned;
        SimHarness.StepTicks(sim, 1500);
        Assert.Equal(count, sim.Player.UnitsSpawned - before);
    }

    [Fact]
    public void FailedUpgradePreservesPausedTrainingAndResourcesUntilAffordable()
    {
        // 245 gold leaves 172 after h000 (100), its 20 first-build reward and
        // the tick-125 payout (+7): just short of the 175 upgrade. The tick-250
        // payout (+7) makes it affordable.
        var poor = Profile.WithSlice(Profile.Slice with { StartingGold = 245 });
        var sim = new BattleSimulation(poor, seed: 31, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 125);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        var barracks = sim.Player.Slots[0]!;
        var before = (sim.Player.Gold, sim.Player.Lumber, sim.Player.FoodUsed);
        Assert.False(sim.TryPlayerUpgrade("h039", 0, out _));
        Assert.Equal(before, (sim.Player.Gold, sim.Player.Lumber, sim.Player.FoodUsed));
        Assert.Equal("h000", barracks.Definition.Id);
        Assert.False(barracks.IsAutoSpawnEnabled);
        SimHarness.StepTicks(sim, 125);
        Assert.Equal(150, barracks.SpawnRemainingTicks);
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out _));
        SimHarness.StepTicks(sim, 25);
        Assert.True(barracks.IsAutoSpawnEnabled);
        Assert.Equal(450, barracks.SpawnRemainingTicks);
    }
}
