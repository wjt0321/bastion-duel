using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 83 batch 83.1: read-only lane ownership / income sidecar contracts.
/// Verifies payout-before-flip ordering on the same tick, exact lane bonus delta
/// from the shared settlement pipeline (including tax/vault/mutator/rounding),
/// zero-delta handling, cumulative bonus totals, and zero RNG side effects.
/// </summary>
public sealed class Iteration83LanePresentationTests
{
    private static readonly GameData Production =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void AirOnlyAndEmptyBand_KeepUnowned_AndSettleZeroLaneBonus()
    {
        var sim = CreateSim();
        var airId = UnitFromBuilding("h015");
        Assert.True(Production.GetUnit(airId).IsFlying);
        InjectUnit(sim, FactionId.Player, airId, sim.LaneClaimCenter);

        SimHarness.StepTicks(sim, sim.IncomeIntervalTicks + 1);

        Assert.Null(sim.GetLaneOwner());
        Assert.Empty(sim.RecentLaneOwnerChangedEvents);
        var playerSettlements = sim.RecentLaneIncomeSettledEvents
            .Where(e => e.Faction == FactionId.Player).ToList();
        Assert.NotEmpty(playerSettlements);
        Assert.All(playerSettlements, e =>
        {
            Assert.Equal(0, e.LaneBonusGold);
            Assert.Null(e.OwnerAtSettlement);
        });
        Assert.Equal(0, sim.GetTotalLaneBonusGold(FactionId.Player));
        Assert.Equal(0, sim.GetNextLaneBonusPreviewGold(FactionId.Player));
    }

    [Fact]
    public void ExclusiveGround_EmitsFlipEvent_AndPaysExactPipelineBonusAcrossPayouts()
    {
        var custom = Production.WithSlice(Production.Slice with { BaseIncomeRate = 8.0 });
        var sim = new BattleSimulation(
            custom, seed: 83, enableAi: false, enableTechMode: true,
            matchMutators: new MatchMutators(DoubleEconomy: true));
        InjectUnit(sim, FactionId.Player, UnitFromBuilding("h000"), sim.LaneClaimCenter);

        StepUntilCondition(sim, () => sim.GetLaneOwner() == FactionId.Player, 100);
        Assert.Single(sim.RecentLaneOwnerChangedEvents, e =>
            e.PreviousOwner == null && e.NewOwner == FactionId.Player);

        var expectedPreview = sim.GetNextIncomeGold(sim.Player);
        var basePayout = sim.GetNextIncomeGoldWithoutLaneBonus(sim.Player);
        Assert.Equal(expectedPreview - basePayout, sim.GetNextLaneBonusPreviewGold(FactionId.Player));

        SimHarness.StepTicks(sim, sim.TicksUntilNextIncome - 1);
        var goldBefore = sim.Player.Gold;
        sim.Step();

        var settlement = Assert.Single(sim.RecentLaneIncomeSettledEvents,
            e => e.Faction == FactionId.Player && e.Tick == sim.Tick);
        Assert.Equal(FactionId.Player, settlement.OwnerAtSettlement);
        Assert.Equal(goldBefore + settlement.PaidGold, sim.Player.Gold);
        Assert.Equal(expectedPreview, settlement.PaidGold);
        Assert.Equal(expectedPreview - basePayout, settlement.LaneBonusGold);
        Assert.True(settlement.LaneBonusGold > 0);
        Assert.Equal(settlement.LaneBonusGold, sim.GetTotalLaneBonusGold(FactionId.Player));
    }

    [Fact]
    public void HighIncomeVaultTaxes_KeepExactBonusDifference()
    {
        // High base income crosses marginal tax bands; naive 5% multiplication in HUD would differ.
        var custom = Production.WithSlice(Production.Slice with { BaseIncomeRate = 26.0 });
        var sim = new BattleSimulation(custom, seed: 5, enableAi: false, enableTechMode: true);
        InjectUnit(sim, FactionId.Player, UnitFromBuilding("h000"), sim.LaneClaimCenter);
        StepUntilCondition(sim, () => sim.IsLaneDominatedBy(FactionId.Player), 100);

        SimHarness.StepTicks(sim, sim.TicksUntilNextIncome - 1);
        sim.Step();
        var settlement = Assert.Single(sim.RecentLaneIncomeSettledEvents,
            e => e.Faction == FactionId.Player && e.Tick == sim.Tick);
        var withoutBonus = sim.GetNextIncomeGoldWithoutLaneBonus(sim.Player);
        Assert.Equal(settlement.PaidGold - withoutBonus, settlement.LaneBonusGold);
        Assert.Equal(settlement.PaidGold - withoutBonus, sim.GetNextLaneBonusPreviewGold(FactionId.Player));
        Assert.True(settlement.LaneBonusGold > 0);
    }

    [Fact]
    public void SameTickIncomeThenFlip_PaysUnderOldOwnerAndAppliesNewOwnerNextCycle()
    {
        var sim = CreateSim();
        // Advance to exactly one tick before an income settlement tick with lane still unowned.
        var ticksToPayMinusOne = sim.IncomeIntervalTicks - 1;
        SimHarness.StepTicks(sim, ticksToPayMinusOne);
        Assert.Equal(1, sim.TicksUntilNextIncome);
        Assert.Null(sim.GetLaneOwner());

        InjectUnit(sim, FactionId.Enemy, UnitFromBuilding("h000"), sim.LaneClaimCenter);
        var goldBefore = sim.Enemy.Gold;
        var expectedOldOwnerPayout = sim.GetNextIncomeGold(sim.Enemy);
        sim.Step();

        Assert.Equal(0, sim.Tick % sim.IncomeIntervalTicks);
        Assert.Equal(FactionId.Enemy, sim.GetLaneOwner());
        var settlement = Assert.Single(sim.RecentLaneIncomeSettledEvents,
            e => e.Faction == FactionId.Enemy && e.Tick == sim.Tick);
        // PayIncome runs before UpdateLaneOwners -> paid under previous owner (null), zero bonus.
        Assert.Null(settlement.OwnerAtSettlement);
        Assert.Equal(0, settlement.LaneBonusGold);
        Assert.Equal(expectedOldOwnerPayout, settlement.PaidGold);
        Assert.Equal(goldBefore + settlement.PaidGold, sim.Enemy.Gold);
        Assert.Single(sim.RecentLaneOwnerChangedEvents, e =>
            e.Tick == sim.Tick && e.PreviousOwner == null && e.NewOwner == FactionId.Enemy);

        SimHarness.StepTicks(sim, sim.TicksUntilNextIncome);
        var nextSettlement = Assert.Single(sim.RecentLaneIncomeSettledEvents,
            e => e.Faction == FactionId.Enemy && e.Tick == sim.Tick);
        Assert.Equal(FactionId.Enemy, nextSettlement.OwnerAtSettlement);
        Assert.True(nextSettlement.LaneBonusGold > 0);
    }

    [Fact]
    public void ContestedBand_KeepsOwnerAndEmptyAfterFlip_BothKeepPreviousOwner()
    {
        // Both sides present from start -> unowned, zero flip events.
        var contested = CreateSim();
        InjectUnit(contested, FactionId.Player, UnitFromBuilding("h000"), contested.LaneClaimLeft + 30);
        InjectUnit(contested, FactionId.Enemy, UnitFromBuilding("h000"), contested.LaneClaimRight - 30);
        SimHarness.StepTicks(contested, 40);
        Assert.Null(contested.GetLaneOwner());
        Assert.Empty(contested.RecentLaneOwnerChangedEvents);

        // Claim first, then opponent enters -> contested keeps old owner and emits no flip.
        var keepOwner = CreateSim();
        InjectUnit(keepOwner, FactionId.Player, UnitFromBuilding("h000"), keepOwner.LaneClaimLeft + 30);
        SimHarness.StepTicks(keepOwner, 3);
        Assert.Equal(FactionId.Player, keepOwner.GetLaneOwner());
        InjectUnit(keepOwner, FactionId.Enemy, UnitFromBuilding("h000"), keepOwner.LaneClaimRight - 30);
        var flipsBefore = keepOwner.RecentLaneOwnerChangedEvents.Count;
        SimHarness.StepTicks(keepOwner, 30);
        Assert.Equal(FactionId.Player, keepOwner.GetLaneOwner());
        Assert.Equal(flipsBefore, keepOwner.RecentLaneOwnerChangedEvents.Count);

        // Stealthed enemy ground alone in band claims per core rules (ownership is public).
        var stealthSim = CreateSim();
        var stealthed = InjectUnit(stealthSim, FactionId.Enemy, UnitFromBuilding("h000"), stealthSim.LaneClaimCenter);
        stealthed.IsStealthed = true;
        stealthed.StealthExpiresAtTick = 100_000;
        SimHarness.StepTicks(stealthSim, 5);
        Assert.Equal(FactionId.Enemy, stealthSim.GetLaneOwner());
    }

    [Fact]
    public void LowPayoutRounding_YieldsZeroLaneBonusWithoutFakeGold()
    {
        var custom = Production.WithSlice(Production.Slice with { BaseIncomeRate = 0.45 });
        var sim = new BattleSimulation(custom, seed: 7, enableAi: false, enableTechMode: true);
        InjectUnit(sim, FactionId.Player, UnitFromBuilding("h000"), sim.LaneClaimCenter);
        StepUntilCondition(sim, () => sim.IsLaneDominatedBy(FactionId.Player), 100);

        Assert.Equal(1.05, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        SimHarness.StepTicks(sim, sim.TicksUntilNextIncome);
        var settlement = sim.RecentLaneIncomeSettledEvents.Last(e => e.Faction == FactionId.Player);
        Assert.Equal(0, settlement.LaneBonusGold);
        Assert.Equal(0, sim.GetTotalLaneBonusGold(FactionId.Player));
    }

    [Fact]
    public void LaneSidecar_DoesNotConsumeRngOrChangeSimulationTrajectory()
    {
        var a = new BattleSimulation(Production, seed: 12345, enableAi: true, enableTechMode: true);
        var b = new BattleSimulation(Production, seed: 12345, enableAi: true, enableTechMode: true);
        for (var i = 0; i < 1500 && a.Outcome == BattleOutcome.Ongoing; i++)
        {
            a.Step();
            b.Step();
            // Exercise every new read-only API on b each tick; it must not perturb state or RNG.
            _ = b.GetNextLaneBonusPreviewGold(FactionId.Player);
            _ = b.GetNextIncomeGoldWithoutLaneBonus(b.Enemy);
            _ = b.GetTotalLaneBonusGold(FactionId.Player);
            foreach (var ev in b.RecentLaneIncomeSettledEvents) { _ = ev.LaneBonusGold; }
            foreach (var ev in b.RecentLaneOwnerChangedEvents) { _ = ev.NewOwner; }

            Assert.Equal(a.RngState, b.RngState);
            Assert.Equal(a.Player.Gold, b.Player.Gold);
            Assert.Equal(a.Enemy.Gold, b.Enemy.Gold);
            Assert.Equal(a.GetLaneOwner(), b.GetLaneOwner());
            Assert.Equal(a.Outcome, b.Outcome);
            Assert.Equal(a.Player.UnitsSpawned, b.Player.UnitsSpawned);
        }
        Assert.Equal(a.Player.UnitsSpawned, b.Player.UnitsSpawned);
        Assert.True(a.Enemy.UnitsSpawned > 0 || a.Units.Count > 0, "simulation should have active units");
    }

    private static BattleSimulation CreateSim(double baseRate = 8.0)
    {
        var data = baseRate == Production.Slice.BaseIncomeRate
            ? Production
            : Production.WithSlice(Production.Slice with { BaseIncomeRate = baseRate });
        return new BattleSimulation(data, seed: 42, enableAi: false, enableTechMode: true);
    }

    private static string UnitFromBuilding(string buildingId) =>
        Production.GetBuilding(buildingId).SpawnUnitId!;

    private static UnitState InjectUnit(BattleSimulation sim, FactionId owner, string unitId, double x)
    {
        var dataField = typeof(BattleSimulation).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var data = (GameData)dataField.GetValue(sim)!;
        var def = data.GetUnit(unitId) with { MaxHp = 1_000_000, MoveSpeed = 0 };
        var unit = new UnitState(
            900000 + sim.Tick * 10 + (int)owner,
            owner, def, BattleLane.Single, x,
            BattleGeometry.LaneCenterY(BattleLane.Single));
        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

    private static void StepUntilCondition(BattleSimulation sim, Func<bool> condition, int maxTicks)
    {
        var guard = 0;
        while (!condition() && guard++ < maxTicks)
        {
            sim.Step();
        }
        Assert.True(condition());
    }
}
