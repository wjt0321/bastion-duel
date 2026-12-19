using System.Reflection;
using System.Runtime.ExceptionServices;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// T2/T3 tier attribution and castle-damage coverage for the read-only
/// StepDamageEvents telemetry. Tier lookup mirrors the deterministic probe:
/// a unit inherits the highest RequiredTechLevel among its producing buildings.
/// </summary>
public class StepDamageEventsTierAndCastleTests
{
    private const string HumanRace = "人類";
    private static readonly GameData Data = TestData.Load();

    [Fact]
    public void UnitDamageEvents_ExposeTier2AndTier3SourceAndTargetUnits()
    {
        Assert.Equal(0, TierOfUnit("hfoo"));
        Assert.Equal(2, TierOfUnit("h03A"));
        Assert.Equal(3, TierOfUnit("h027"));

        var tier2 = Data.GetUnit("h03A") with { Abilities = UnitAbilityRules.Empty };
        var tier3 = Data.GetUnit("h027") with { Abilities = UnitAbilityRules.Empty };
        var sim = new BattleSimulation(Data, seed: 7, enableAi: false);
        var tier2Unit = AddUnit(sim, tier2, FactionId.Player, 700, 501);
        var tier3Unit = AddUnit(sim, tier3, FactionId.Enemy, 760, 502);

        var observed = new List<StepDamageEvent>();
        for (var tick = 0; tick < 900; tick++)
        {
            sim.Step();
            observed.AddRange(sim.StepDamageEvents);
            if (observed.Any(hit => !hit.TargetIsCastle &&
                    hit.SourceUnitId == tier2.Id && hit.TargetUnitId == tier3.Id) &&
                observed.Any(hit => !hit.TargetIsCastle &&
                    hit.SourceUnitId == tier3.Id && hit.TargetUnitId == tier2.Id))
            {
                break;
            }
        }

        Assert.Contains(observed, hit => !hit.TargetIsCastle &&
            hit.SourceUnitId == tier2.Id && hit.TargetUnitId == tier3.Id);
        Assert.Contains(observed, hit => !hit.TargetIsCastle &&
            hit.SourceUnitId == tier3.Id && hit.TargetUnitId == tier2.Id);

        var tier2Hit = observed.First(hit => !hit.TargetIsCastle &&
            hit.SourceUnitId == tier2.Id && hit.TargetUnitId == tier3.Id);
        Assert.Equal(FactionId.Player, tier2Hit.SourceOwner);
        Assert.Equal(FactionId.Enemy, tier2Hit.TargetOwner);
        Assert.Equal(tier2Unit.InstanceId, tier2Hit.SourceInstanceId);
        Assert.Equal(tier3Unit.InstanceId, tier2Hit.TargetInstanceId);
        Assert.Equal(2, TierOfUnit(tier2Hit.SourceUnitId!));
        Assert.Equal(3, TierOfUnit(tier2Hit.TargetUnitId!));
        Assert.True(tier2Hit.Amount > 0);

        var tier3Hit = observed.First(hit => !hit.TargetIsCastle &&
            hit.SourceUnitId == tier3.Id && hit.TargetUnitId == tier2.Id);
        Assert.Equal(FactionId.Enemy, tier3Hit.SourceOwner);
        Assert.Equal(FactionId.Player, tier3Hit.TargetOwner);
        Assert.Equal(tier3Unit.InstanceId, tier3Hit.SourceInstanceId);
        Assert.Equal(tier2Unit.InstanceId, tier3Hit.TargetInstanceId);
        Assert.Equal(3, TierOfUnit(tier3Hit.SourceUnitId!));
        Assert.Equal(2, TierOfUnit(tier3Hit.TargetUnitId!));
        Assert.True(tier3Hit.Amount > 0);
    }

    [Fact]
    public void CastleDamageEvents_ExposeTier2AndTier3AttackersAndEffectiveHpLoss()
    {
        var tier2 = Data.GetUnit("h03A") with { Abilities = UnitAbilityRules.Empty };
        var tier3 = Data.GetUnit("h027") with { Abilities = UnitAbilityRules.Empty };
        var sim = new BattleSimulation(Data, seed: 3, enableAi: false);
        var tier2Unit = AddUnit(sim, tier2, FactionId.Player, 700, 601);
        var tier3Unit = AddUnit(sim, tier3, FactionId.Player, 760, 602);
        var castleBefore = sim.Enemy.CastleHp;

        InvokePrivate(sim, "ApplyAttackToCastle", tier2Unit, sim.Enemy, tier2.PrimaryAttack);
        var afterTier2 = sim.Enemy.CastleHp;
        InvokePrivate(sim, "ApplyAttackToCastle", tier3Unit, sim.Enemy, tier3.PrimaryAttack);
        var afterTier3 = sim.Enemy.CastleHp;

        Assert.Equal(2, sim.StepDamageEvents.Count);
        var tier2Hit = sim.StepDamageEvents[0];
        Assert.True(tier2Hit.TargetIsCastle);
        Assert.Equal(FactionId.Player, tier2Hit.SourceOwner);
        Assert.Equal(FactionId.Enemy, tier2Hit.TargetOwner);
        Assert.Equal(tier2Unit.InstanceId, tier2Hit.SourceInstanceId);
        Assert.Equal(tier2.Id, tier2Hit.SourceUnitId);
        Assert.Equal(2, TierOfUnit(tier2Hit.SourceUnitId!));
        Assert.Null(tier2Hit.TargetInstanceId);
        Assert.Null(tier2Hit.TargetUnitId);
        Assert.True(tier2Hit.Amount > 0);
        Assert.True(afterTier2 < castleBefore);
        Assert.Equal(castleBefore - afterTier2, tier2Hit.Amount, precision: 6);

        var tier3Hit = sim.StepDamageEvents[1];
        Assert.True(tier3Hit.TargetIsCastle);
        Assert.Equal(FactionId.Player, tier3Hit.SourceOwner);
        Assert.Equal(FactionId.Enemy, tier3Hit.TargetOwner);
        Assert.Equal(tier3Unit.InstanceId, tier3Hit.SourceInstanceId);
        Assert.Equal(tier3.Id, tier3Hit.SourceUnitId);
        Assert.Equal(3, TierOfUnit(tier3Hit.SourceUnitId!));
        Assert.Null(tier3Hit.TargetInstanceId);
        Assert.Null(tier3Hit.TargetUnitId);
        Assert.True(tier3Hit.Amount > 0);
        Assert.True(afterTier3 < afterTier2);
        Assert.Equal(afterTier2 - afterTier3, tier3Hit.Amount, precision: 6);
        Assert.Equal(castleBefore - afterTier3, tier2Hit.Amount + tier3Hit.Amount, precision: 6);
    }

    [Fact]
    public void CastleDamageEvent_CapsEffectiveAmountAtRemainingCastleHpAndFinishesBattle()
    {
        const double remaining = 0.75;
        var tier3 = Data.GetUnit("h027") with { Abilities = UnitAbilityRules.Empty };
        var sim = new BattleSimulation(Data, seed: 5, enableAi: false);
        var attacker = AddUnit(sim, tier3, FactionId.Player, 700, 701);
        typeof(FactionState)
            .GetProperty(nameof(FactionState.CastleHp), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(sim.Enemy, remaining);

        InvokePrivate(sim, "ApplyAttackToCastle", attacker, sim.Enemy, tier3.PrimaryAttack);

        var hit = Assert.Single(sim.StepDamageEvents);
        Assert.True(hit.TargetIsCastle);
        Assert.Equal(FactionId.Player, hit.SourceOwner);
        Assert.Equal(FactionId.Enemy, hit.TargetOwner);
        Assert.Equal(tier3.Id, hit.SourceUnitId);
        Assert.Equal(3, TierOfUnit(hit.SourceUnitId!));
        Assert.Null(hit.TargetInstanceId);
        Assert.Null(hit.TargetUnitId);
        Assert.Equal(remaining, hit.Amount, precision: 6);
        Assert.Equal(0.0, sim.Enemy.CastleHp, precision: 6);
        Assert.Equal(BattleOutcome.PlayerWin, sim.Outcome);
    }

    private static int TierOfUnit(string unitId)
    {
        Assert.True(Data.TryGetRaceSlice(HumanRace, out var slice));
        var tiers = slice.Buildings
            .Select(id => Data.GetBuilding(id))
            .Where(building => building.SpawnUnitId == unitId)
            .Select(building => building.RequiredTechLevel)
            .ToArray();
        Assert.NotEmpty(tiers);
        return tiers.Max();
    }

    private static UnitState AddUnit(
        BattleSimulation sim,
        UnitDefinition definition,
        FactionId owner,
        double x,
        long instanceId)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition,
            BattleLane.Single,
            x,
            BattleGeometry.SingleLaneCenterY);
        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

    private static void InvokePrivate(BattleSimulation sim, string name, params object?[] args)
    {
        var method = typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(BattleSimulation), name);
        try
        {
            method.Invoke(sim, args);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }
}
