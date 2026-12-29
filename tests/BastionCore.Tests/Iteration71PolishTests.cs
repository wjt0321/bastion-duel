using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 71 core regression tests:
/// 1) North anti-permafrost immunity window stops overlapping freeze roots from
///    locking units forever while allowing a fresh freeze after the grace period.
/// 2) AI item shop actively purchases & casts offensive/defensive items
///    (Lightning Ball, RS-Magic, Healing Scroll, passive auras) using its own
///    team stock and publishes EnemyLastShopNotice without touching Player stock.
/// </summary>
public class Iteration71PolishTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void NorthRoot_AntiPermafrostBlocksOverlapAndGrantsPostThawImmunity()
    {
        var sim = new BattleSimulation(Production, seed: 71, enableAi: false, enableTechMode: false, playerRace: "北方", enemyRace: "人類");
        var victim = new UnitState(9901, FactionId.Enemy, Production.GetUnit("hfoo"), BattleLane.Single, 1400, BattleGeometry.LaneCenterY(BattleLane.Single));
        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        units.Add(victim);

        var applyRoot = typeof(BattleSimulation).GetMethod("ApplyNorthRoot", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // First freeze applies cleanly (1.5s = 38 ticks).
        applyRoot.Invoke(sim, new object[] { victim, 1.5 });
        Assert.Equal(38, victim.RootTicksRemaining);

        // Step 20 ticks; trying to refresh root mid-freeze is ignored (no chain-lock).
        SimHarness.StepTicks(sim, 20);
        Assert.Equal(18, victim.RootTicksRemaining);
        applyRoot.Invoke(sim, new object[] { victim, 4.0 });
        Assert.Equal(18, victim.RootTicksRemaining);

        // After thaw (18 more ticks + 20 ticks inside 2.0s=50-tick grace), still immune.
        SimHarness.StepTicks(sim, 38);
        Assert.Equal(0, victim.RootTicksRemaining);
        applyRoot.Invoke(sim, new object[] { victim, 4.0 });
        Assert.Equal(0, victim.RootTicksRemaining);

        // Once the 2.0s post-thaw immunity expires, a fresh North freeze lands normally.
        SimHarness.StepTicks(sim, 35);
        applyRoot.Invoke(sim, new object[] { victim, 1.5 });
        Assert.Equal(38, victim.RootTicksRemaining);
    }

    [Fact]
    public void AiShop_BuysLightningBallWithOwnStockAndPublishesNotice()
    {
        var human = Production.GetRaceSlice("人類");
        var durable = human with { Castle = human.Castle with { MaxHp = 500000 } };
        var data = Production.WithSlice(durable);
        var sim = new BattleSimulation(
            data,
            seed: 7102,
            enableAi: true,
            enableTechMode: false,
            playerRace: "人類",
            enemyRace: "人類",
            aiDifficulty: AiDifficulty.Standard);

        // Advance to 120s so I006 is in stock and AI shop is eligible.
        SimHarness.StepTicks(sim, 120 * SimConstants.TicksPerSecond);
        Assert.Equal(BattleOutcome.Ongoing, sim.Outcome);

        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var def = Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0 };
        for (var i = 0; i < 6; i++)
        {
            units.Add(new UnitState(8100 + i, FactionId.Player, def, BattleLane.Single, 2600 + i * 20, BattleGeometry.LaneCenterY(BattleLane.Single)));
        }

        sim.Enemy.Gold = 5000;
        sim.Enemy.GrantPassiveItem("I00A");
        sim.Enemy.GrantPassiveItem("I003");
        sim.Enemy.GrantPassiveItem("I00G");

        var playerStockBefore = sim.GetShopStock("I006")!.Value.Count;

        // Run a few seconds of simulation so AI shop triggers Lightning Ball.
        SimHarness.StepTicks(sim, 10 * SimConstants.TicksPerSecond);

        Assert.True(sim.Enemy.HasLightningBallItem, "Standard AI should purchase Lightning Ball against 6 player units.");
        Assert.True(sim.Enemy.LightningBallUses >= 1);
        Assert.False(string.IsNullOrWhiteSpace(sim.EnemyLastShopNotice));
        Assert.Equal(playerStockBefore, sim.GetShopStock("I006")!.Value.Count);
    }

    [Fact]
    public void NorthPreset_CombatTuningAndFrostLauncherAreModerated()
    {
        var north = Production.GetRaceSlice("北方").ProductionRules!;
        Assert.Equal(110, north.CombatTuning.MaxHpPercent);
        Assert.Equal(110, north.CombatTuning.WeaponDamagePercent);
        Assert.Equal(16, north.NorthRules!.FrostLauncher.CooldownSeconds);
        Assert.Equal(6.5, north.NorthRules.FrostLauncher.FreezeSeconds);
    }
}
