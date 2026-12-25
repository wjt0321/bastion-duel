using System.Globalization;
using System.Text;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

public class BattleSimulationTests
{
    private static readonly string[] PlayerMeleePlan =
    {
        "h000", "h000", "h000", "h000", "h039", "h039", "h039", "h036", "h036", "h036",
    };

    private static readonly string[] PlayerDualLaneUpgradePlan =
    {
        // On the 4800-wide map the AI fields three gryphons plus h036; pure melee
        // loses air control (h05C from h0A1 only hits air/structures). Mix in
        // gryphons and riflemen while still hitting h039 and h0A1 milestones.
        "h015", "h000", "h003", "h015", "h0A1", "h039",
    };

    [Fact]
    public void NewBattle_StartsWithConfiguredEconomyAndLockedCastle()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 7, enableAi: false);

        Assert.Equal(0, sim.Tick);
        Assert.Equal(0.0, sim.ElapsedSeconds);
        Assert.Equal(BattleOutcome.Ongoing, sim.Outcome);
        Assert.Empty(sim.Units);
        Assert.Equal(500, sim.Player.Gold);
        Assert.Equal(125, sim.Player.Lumber);
        Assert.Equal(500, sim.Enemy.Gold);
        Assert.Equal(125, sim.Enemy.Lumber);
        Assert.Equal(14000.0, sim.Player.CastleHp, precision: 12);
        Assert.Equal(14000.0, sim.Enemy.CastleHp, precision: 12);
        Assert.Equal(14000, sim.Player.CastleMaxHp);
        Assert.Equal(4, sim.Player.Slots.Count);
        Assert.All(sim.Player.Slots, Assert.Null);
        Assert.All(sim.Enemy.Slots, Assert.Null);
        Assert.True(sim.IsCastleInvulnerable(FactionId.Player));
        Assert.True(sim.IsCastleInvulnerable(FactionId.Enemy));
        Assert.Equal(250, sim.TicksUntilNextIncome);
        Assert.Equal(10.0, sim.TimeUntilNextIncomeSeconds, precision: 12);
        Assert.Equal(12, sim.GetNextIncomeGold(sim.Player));
        Assert.Equal(12, sim.GetNextIncomeGold(sim.Enemy));

        var actions = sim.GetPlayerActions();
        Assert.Equal(
            new[] { "h000", "h003", "h039", "h036", "h006", "h015", "h004", "h05D", "h0A1" },
            actions.Select(a => a.BuildingId));
        Assert.True(actions[0].Enabled);
        Assert.True(actions[1].Enabled);
        Assert.False(actions[2].Enabled);
        Assert.False(actions[3].Enabled);
        Assert.True(actions[4].Enabled);
        Assert.True(actions[5].Enabled);
        Assert.True(actions[6].Enabled);
        Assert.False(actions[7].Enabled);
        Assert.False(actions[8].Enabled);
        Assert.Equal("需要一座可升级的軍營。", actions[2].Reason);
        Assert.Equal("需要一座可升级的據點。", actions[3].Reason);
        Assert.Equal("需要一座可升级的執槍手訓練營。", actions[7].Reason);
        Assert.Equal("需要一座可升级的執槍手訓練營。", actions[8].Reason);
        Assert.False(actions[0].IsUpgrade);
        Assert.True(actions[2].IsUpgrade);
        Assert.Equal("軍營", actions[2].UpgradesFromName);
        Assert.Equal("據點", actions[3].UpgradesFromName);
        Assert.Equal("火法師塔", actions[4].Name);
        Assert.Equal("獅鷲岩", actions[5].Name);
        Assert.Equal(100, actions[0].GoldCost);
        Assert.Equal(140, actions[1].GoldCost);
        Assert.Equal(175, actions[2].GoldCost);
        Assert.Equal(475, actions[3].GoldCost);
        Assert.Equal(375, actions[3].LumberCost);
        Assert.Equal(290, actions[4].GoldCost);
        Assert.Equal(250, actions[5].GoldCost);
        Assert.Equal("武器實驗室", actions[6].Name);
        Assert.Equal(210, actions[6].GoldCost);
        Assert.Equal("女砲手大廳", actions[7].Name);
        Assert.Equal(180, actions[7].GoldCost);
        Assert.Equal("神槍手大廳", actions[8].Name);
        Assert.Equal(160, actions[8].GoldCost);
    }

    [Fact]
    public void DefaultCastleInvulnerability_LastsThirtySeconds()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);

        StepTicks(sim, 749);
        Assert.True(sim.IsCastleInvulnerable(FactionId.Player));
        Assert.True(sim.IsCastleInvulnerable(FactionId.Enemy));

        sim.Step();
        Assert.Equal(750, sim.Tick);
        Assert.False(sim.IsCastleInvulnerable(FactionId.Player));
        Assert.False(sim.IsCastleInvulnerable(FactionId.Enemy));
    }

    [Fact]
    public void Gryphons_ReachTheCastleAtTheGraceBoundary()
    {
        var sim = new BattleSimulation(LoadWith(gold: 500), seed: 5, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        StepTicks(sim, 25);
        var spawned = sim.Units
            .Where(unit => unit.Owner == FactionId.Player && unit.Definition.Id == "h016")
            .ToArray();
        Assert.Equal(2, spawned.Length);
        Assert.All(spawned, unit => Assert.Equal(BattleLane.Single, unit.Lane));

        StepTicks(sim, 724);
        Assert.Equal(749, sim.Tick);
        Assert.True(sim.IsCastleInvulnerable(FactionId.Enemy));
        Assert.Equal(sim.Enemy.CastleMaxHp, sim.Enemy.CastleHp, precision: 12);
        var attackers = sim.Units
            .Where(unit => unit.Owner == FactionId.Player && unit.Definition.Id == "h016")
            .ToArray();
        Assert.True(attackers.Length >= 2);
        var vanguard = attackers.Where(unit => unit.InstanceId <= 2).ToArray();
        Assert.Equal(2, vanguard.Length);
        // h016 holds at its 450-range castle firing line off the enemy castle front.
        var firingLine = BattleGeometry.EnemyCastleFrontX - 450.0;
        Assert.All(vanguard, unit => Assert.InRange(unit.X, firingLine - 20.0, firingLine + 20.0));

        sim.Step();
        Assert.Equal(750, sim.Tick);
        Assert.False(sim.IsCastleInvulnerable(FactionId.Enemy));
        Assert.True(sim.Enemy.CastleHp < sim.Enemy.CastleMaxHp);
    }

    [Fact]
    public void Income_PaysEvery250TicksWithTheBaseRate()
    {
        var sim = new BattleSimulation(LoadWith(gold: 250, baseRate: 0.5), seed: 7, enableAi: false);

        for (var i = 0; i < 249; i++)
        {
            sim.Step();
        }

        Assert.Equal(249, sim.Tick);
        Assert.Equal(250, sim.Player.Gold);
        Assert.Equal(250, sim.Enemy.Gold);
        Assert.Equal(1, sim.TicksUntilNextIncome);

        sim.Step();
        Assert.Equal(250, sim.Tick);
        Assert.Equal(255, sim.Player.Gold);
        Assert.Equal(255, sim.Enemy.Gold);
        Assert.Equal(250, sim.TicksUntilNextIncome);

        for (var i = 0; i < 249; i++)
        {
            sim.Step();
        }

        Assert.Equal(499, sim.Tick);
        Assert.Equal(255, sim.Player.Gold);
        sim.Step();
        Assert.Equal(500, sim.Tick);
        Assert.Equal(260, sim.Player.Gold);
        Assert.Equal(260, sim.Enemy.Gold);
    }

    [Fact]
    public void Income_CountsOnlyCompletedBuildingsAndFloorsTheResult()
    {
        var sim = new BattleSimulation(LoadWith(gold: 250, baseRate: 0.5), seed: 7, enableAi: false);

        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.Equal(150, sim.Player.Gold);
        Assert.Equal(5, sim.GetNextIncomeGold(sim.Player));

        StepTicks(sim, 25);
        Assert.Equal(150, sim.Player.Gold);
        Assert.Equal(225, sim.Player.Lumber);
        Assert.Equal(7, sim.GetNextIncomeGold(sim.Player));

        Assert.True(sim.TryPlayerAction("h003", out _));
        Assert.Equal(10, sim.Player.Gold);
        Assert.Equal(7, sim.GetNextIncomeGold(sim.Player));

        StepTicks(sim, 25);
        Assert.Equal(10, sim.Player.Gold);
        Assert.Equal(365, sim.Player.Lumber);
        Assert.Equal(9, sim.GetNextIncomeGold(sim.Player));

        StepTicks(sim, 200);
        Assert.Equal(250, sim.Tick);
        Assert.Equal(19, sim.Player.Gold);
        Assert.Equal(255, sim.Enemy.Gold);
        Assert.Equal(9, sim.GetNextIncomeGold(sim.Player));
    }

    [Fact]
    public void Barracks_CompletesBuildsIn25TicksRefundsAndSpawnsOnItsCadence()
    {
        var sim = new BattleSimulation(LoadWith(gold: 250, baseRate: 0.5), seed: 2024, enableAi: false);

        Assert.True(sim.TryPlayerAction("h000", out var message));
        Assert.Contains("开始建造 軍營", message);
        Assert.Equal(150, sim.Player.Gold);
        Assert.Equal(125, sim.Player.Lumber);
        var building = sim.Player.Slots[0];
        Assert.NotNull(building);
        Assert.Equal("h000", building!.Definition.Id);
        Assert.True(building.IsUnderConstruction);
        Assert.Equal(25, building.ConstructionTotalTicks);
        Assert.Equal(25, building.ConstructionRemainingTicks);
        Assert.Equal(500, building.SpawnIntervalTicks);
        Assert.Equal(0, building.SpawnRemainingTicks);
        Assert.Equal(0, sim.Player.UnitsSpawned);
        Assert.Empty(sim.Units);

        StepTicks(sim, 24);
        Assert.Equal(24, sim.Tick);
        Assert.Equal(1, building.ConstructionRemainingTicks);
        Assert.True(building.IsUnderConstruction);
        Assert.Equal(0, sim.Player.UnitsSpawned);

        sim.Step();
        Assert.Equal(25, sim.Tick);
        Assert.False(building.IsUnderConstruction);
        Assert.Equal(0, building.ConstructionRemainingTicks);
        Assert.Equal(225, sim.Player.Lumber);
        Assert.Equal(1, sim.Player.UnitsSpawned);
        Assert.Single(sim.Units);
        Assert.Equal(500, building.SpawnRemainingTicks);
        Assert.Equal(7, sim.GetNextIncomeGold(sim.Player));

        var first = sim.Units[0];
        Assert.Equal(1, first.InstanceId);
        Assert.Equal(FactionId.Player, first.Owner);
        Assert.Equal("hfoo", first.Definition.Id);
        Assert.Equal(250.0, first.Hp, precision: 12);
        // A unit spawned in the building phase moves once in the same tick's unit phase.
        Assert.Equal(
            BattleGeometry.PlayerSpawnX + first.Definition.MoveSpeed * SimConstants.SecondsPerTick,
            first.X,
            precision: 12);
        Assert.Equal(BattleLane.Single, first.Lane);
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Single, 0), first.Y);
        Assert.Equal(0, first.AttackCooldownTicksRemaining);

        StepTicks(sim, 499);
        Assert.Equal(524, sim.Tick);
        Assert.Equal(1, sim.Player.UnitsSpawned);
        Assert.Equal(1, building.SpawnRemainingTicks);
        Assert.Single(sim.Units);

        sim.Step();
        Assert.Equal(525, sim.Tick);
        Assert.Equal(2, sim.Player.UnitsSpawned);
        Assert.Equal(2, sim.Units.Count);
        Assert.Equal(500, building.SpawnRemainingTicks);
        Assert.Equal(2, sim.Units[1].InstanceId);
        Assert.Equal("hfoo", sim.Units[1].Definition.Id);
        Assert.Equal(BattleLane.Single, sim.Units[1].Lane);
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Single, 1), sim.Units[1].Y);
        Assert.Equal(21.0, sim.ElapsedSeconds, precision: 12);
    }

    [Fact]
    public void UpgradeChain_RefundsLumberPerRuleAndReplacesTheBuildingAndSpawn()
    {
        var data = LoadWith(gold: 2000, lumber: 125);
        var sim = new BattleSimulation(data, seed: 77, enableAi: false);

        Assert.True(sim.TryPlayerAction("h000", out _));
        StepTicks(sim, 25);
        Assert.True(sim.TryPlayerAction("h003", out _));
        StepTicks(sim, 25);
        Assert.Equal(1760, sim.Player.Gold);
        Assert.Equal(365, sim.Player.Lumber);
        Assert.Equal(2, sim.Player.UnitsSpawned);

        Assert.True(sim.TryPlayerAction("h039", out var upgradeMessage));
        Assert.Contains("开始升级 軍營 → 據點", upgradeMessage);
        Assert.Equal(1585, sim.Player.Gold);
        Assert.Equal(365, sim.Player.Lumber);
        var upgraded = sim.Player.Slots[0]!;
        Assert.Equal("h039", upgraded.Definition.Id);
        Assert.True(upgraded.IsUnderConstruction);
        Assert.Equal(700, upgraded.SpawnIntervalTicks);
        Assert.False(sim.TryPlayerAction("h036", out var missingPredecessor));
        Assert.Equal("需要一座可升级的據點。", missingPredecessor);
        Assert.Equal(1585, sim.Player.Gold);

        sim.Units[0].X = data.Slice.LaneEconomy.ClaimCenterX;
        StepTicks(sim, 25);
        Assert.Equal(75, sim.Tick);
        Assert.False(upgraded.IsUnderConstruction);
        Assert.Equal(540, sim.Player.Lumber); // +175 for h039
        Assert.Equal(3, sim.Player.UnitsSpawned);
        Assert.Equal("h03A", sim.Units[^1].Definition.Id);
        Assert.Equal(700, upgraded.SpawnIntervalTicks);
        // On the 4800-wide map footmen take longer than 75 ticks to walk from
        // spawn x=270 to the x=2400 claim band; place a living ground unit in
        // the band before stepping so exclusive presence flips lane ownership.
        Assert.True(sim.IsLaneDominatedBy(FactionId.Player));
        Assert.Equal(1.05, sim.GetIncomeMultiplier(FactionId.Player), precision: 12);
        // Base 1.5 + .28 + .35 = 2.13 -> 21 gold; final 21 * 1.05 truncates to 22.
        Assert.Equal(22, sim.GetNextIncomeGold(sim.Player));

        Assert.True(sim.TryPlayerAction("h036", out var finalUpgradeMessage));
        Assert.Contains("开始升级 據點 → 永恆守護", finalUpgradeMessage);
        Assert.Equal(1110, sim.Player.Gold);
        Assert.Equal(165, sim.Player.Lumber);
        Assert.Equal("h036", sim.Player.Slots[0]!.Definition.Id);
        Assert.True(sim.Player.Slots[0]!.IsUnderConstruction);

        StepTicks(sim, 25);
        Assert.Equal(100, sim.Tick);
        Assert.False(sim.Player.Slots[0]!.IsUnderConstruction);
        Assert.Equal(165, sim.Player.Lumber); // h036 carries A06V: no lumber refund
        Assert.Equal(4, sim.Player.UnitsSpawned);
        Assert.Equal("h027", sim.Units[^1].Definition.Id);
        Assert.Equal(1300, sim.Player.Slots[0]!.SpawnIntervalTicks);
        // Base 1.5 + .28 + .95 = 2.73 -> 27 gold; dominated 27 * 1.05 truncates to 28.
        Assert.Equal(28, sim.GetNextIncomeGold(sim.Player));
        Assert.Equal(4, sim.Units.Count);
        Assert.Contains(sim.Units, u => u.Definition.Id == "hfoo");
        Assert.Contains(sim.Units, u => u.Definition.Id == "hrif");
        Assert.Contains(sim.Units, u => u.Definition.Id == "h03A");
        Assert.Contains(sim.Units, u => u.Definition.Id == "h027");
    }

    [Fact]
    public void Actions_RejectWithoutMutatingAndExplainWhy()
    {
        var poor = new BattleSimulation(LoadWith(gold: 50), seed: 1, enableAi: false);
        Assert.False(poor.TryPlayerAction("h000", out var goldMessage));
        Assert.Equal("金币不足：需要 100 金，现有 50。", goldMessage);
        Assert.Equal(50, poor.Player.Gold);
        Assert.Null(poor.Player.Slots[0]);

        var full = new BattleSimulation(LoadWith(gold: 5000), seed: 1, enableAi: false);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(full.TryPlayerAction("h000", out _));
        }

        Assert.Equal(4600, full.Player.Gold);
        Assert.False(full.TryPlayerAction("h000", out var fullMessage));
        Assert.Equal("没有空闲的建筑位。", fullMessage);
        Assert.Equal(4600, full.Player.Gold);
        Assert.All(full.Player.Slots, slot => Assert.NotNull(slot));

        var dry = new BattleSimulation(LoadWith(gold: 2000, lumber: 0), seed: 1, enableAi: false);
        Assert.True(dry.TryPlayerAction("h000", out _));
        StepTicks(dry, 25);
        Assert.True(dry.TryPlayerAction("h039", out _));
        StepTicks(dry, 25);
        Assert.Equal(275, dry.Player.Lumber);
        Assert.False(dry.TryPlayerAction("h036", out var lumberMessage));
        Assert.Equal("木材不足：需要 375 木，现有 275。", lumberMessage);
        Assert.Equal(275, dry.Player.Lumber);
        Assert.Equal("h039", dry.Player.Slots[0]!.Definition.Id);

        Assert.Throws<ArgumentException>(() => poor.TryPlayerAction("h999", out _));
    }

    [Fact]
    public void FirstRangedHit_AppliesPierceAgainstLargeAndArmorPoints_IncludingCriticalStrike()
    {
        var sim = new BattleSimulation(LoadWith(gold: 2000), seed: 2026, enableAi: false);
        Assert.True(sim.TryPlayerAction("h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));

        StepTicks(sim, 25);
        Assert.Equal(2, sim.Units.Count);
        var rifleman = Assert.Single(sim.Units, u => u.Definition.Id == "hrif");
        var footman = Assert.Single(sim.Units, u => u.Definition.Id == "hfoo");
        Assert.Equal(270.0, rifleman.Hp, precision: 12);
        Assert.Equal(250.0, footman.Hp, precision: 12);

        var guard = 0;
        while (Math.Abs(footman.Hp - footman.MaxHp) < 1e-9 && guard < 2000)
        {
            sim.Step();
            guard++;
        }

        Assert.True(guard < 2000);
        Assert.True(footman.Hp < footman.MaxHp);
        Assert.Equal(270.0, rifleman.Hp, precision: 12);

        var loss = footman.MaxHp - footman.Hp;
        var factor = 0.7 * ArmorFormula.DamageFactor(4);
        // hrif owns AOcr (A02L): 10% chance for 1.5x. The seed may crit on the
        // first hit, but the observed loss must match one of the two exact bands.
        Assert.True(
            (loss >= 32.0 * factor - 1e-9 && loss <= 36.0 * factor + 1e-9) ||
            (loss >= 48.0 * factor - 1e-9 && loss <= 54.0 * factor + 1e-9),
            $"Unexpected first hit loss {loss} (factor {factor}).");
    }

    [Fact]
    public void KillingAUnit_PaysTheFixedBountyAndUpdatesCounters()
    {
        var sim = new BattleSimulation(LoadWith(gold: 2000), seed: 42, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        Assert.Equal(2, sim.Units.Count);

        FactionState? killer = null;
        FactionState? victim = null;
        var guard = 0;
        while (killer is null && guard < 5000)
        {
            var playerGoldBefore = sim.Player.Gold;
            var enemyGoldBefore = sim.Enemy.Gold;
            var isIncomeTick = (sim.Tick + 1) % 250 == 0;
            var playerIncome = isIncomeTick ? sim.GetNextIncomeGold(sim.Player) : 0;
            var enemyIncome = isIncomeTick ? sim.GetNextIncomeGold(sim.Enemy) : 0;

            sim.Step();
            guard++;

            if (sim.Player.Kills > 0)
            {
                killer = sim.Player;
                victim = sim.Enemy;
                Assert.Equal(playerGoldBefore + playerIncome + 3, sim.Player.Gold);
                Assert.Equal(enemyGoldBefore + enemyIncome, sim.Enemy.Gold);
            }
            else if (sim.Enemy.Kills > 0)
            {
                killer = sim.Enemy;
                victim = sim.Player;
                Assert.Equal(enemyGoldBefore + enemyIncome + 3, sim.Enemy.Gold);
                Assert.Equal(playerGoldBefore + playerIncome, sim.Player.Gold);
            }
        }

        Assert.NotNull(killer);
        Assert.NotNull(victim);
        Assert.Equal(1, killer!.Kills);
        Assert.Equal(3, killer.BountyGoldEarned);
        Assert.Equal(1, victim!.UnitsLost);
        Assert.True(guard < 5000);
    }

    [Fact]
    public void AiEconomy_ExpandsThenUpgradesAndWinsAgainstAPassivePlayer()
    {
        var sim = new BattleSimulation(LoadWith(gold: 750, baseRate: 1.5), seed: 1, enableAi: true);
        var sawH039 = false;
        var sawH006 = false;
        var sawFourSlots = false;
        const long tickLimit = 10L * 60L * 25L;

        while (sim.Outcome == BattleOutcome.Ongoing && sim.Tick < tickLimit)
        {
            sim.Step();
            sawH039 |= sim.Enemy.Slots.Any(b => b?.Definition.Id == "h039");
            sawH006 |= sim.Enemy.Slots.Any(b => b?.Definition.Id == "h006");
            sawFourSlots |= sim.Enemy.Slots.All(b => b is not null);
        }

        Assert.True(sawH039);
        Assert.True(sawH006);
        Assert.True(sawFourSlots);
        Assert.Equal(BattleOutcome.EnemyWin, sim.Outcome);
        Assert.Equal(0.0, sim.Player.CastleHp);
        Assert.True(sim.Enemy.CastleHp > 0);
        Assert.True(sim.Enemy.UnitsSpawned > 0);
        Assert.InRange(sim.ElapsedSeconds, 60.0, 600.0);

        var frozenTick = sim.Tick;
        var frozenGold = sim.Player.Gold;
        sim.Step();
        Assert.Equal(frozenTick, sim.Tick);
        Assert.Equal(frozenGold, sim.Player.Gold);
        Assert.False(sim.TryPlayerAction("h000", out var endedMessage));
        Assert.Equal("对局已经结束。", endedMessage);
        Assert.All(sim.GetPlayerActions(), action => Assert.False(action.Enabled));
        Assert.All(sim.GetPlayerActions(), action => Assert.Equal("对局已经结束。", action.Reason));
    }

    [Fact]
    public void AiOpening_IsScoredAgainstTheCurrentOpponentArmy()
    {
        var data = LoadWith(gold: 750, baseRate: 1.5);

        var againstMelee = RunWithPlayerPlan(data, 1, new[] { "h000", "h000", "h000", "h000" }, 126);
        Assert.Equal("h015", againstMelee.Enemy.Slots[0]!.Definition.Id);

        var againstFire = RunWithPlayerPlan(data, 1, new[] { "h006", "h006", "h006", "h006" }, 126);
        Assert.Equal("h015", againstFire.Enemy.Slots[0]!.Definition.Id);

        var againstGryphon = RunWithPlayerPlan(data, 1, new[] { "h015", "h015", "h015", "h015" }, 126);
        Assert.Equal("h003", againstGryphon.Enemy.Slots[0]!.Definition.Id);

        var againstRifle = RunWithPlayerPlan(data, 1, new[] { "h003", "h003", "h003", "h003" }, 126);
        Assert.Equal("h000", againstRifle.Enemy.Slots[0]!.Definition.Id);

        var againstMortar = RunWithPlayerPlan(data, 1, new[] { "h004", "h004", "h004", "h004" }, 126);
        Assert.Equal("h015", againstMortar.Enemy.Slots[0]!.Definition.Id);

        var noOpponentUnits = new BattleSimulation(data, seed: 1, enableAi: true);
        StepTicks(noOpponentUnits, 126);
        Assert.Equal("h006", noOpponentUnits.Enemy.Slots[0]!.Definition.Id);
        // h05C's primary only targets air; it must not dominate the ground baseline.
        Assert.Contains("air", data.GetUnit("h05C").Attacks[0].Targets);
        Assert.DoesNotContain("ground", data.GetUnit("h05C").Attacks[0].Targets);

        var airResponse = RunWithPlayerPlan(data, 1, new[] { "h015", "h015", "h015", "h015" }, 600);
        Assert.Contains(airResponse.Enemy.Slots, slot => slot?.Definition.Id == "h0A1");
    }

    [Fact]
    public void AiOpening_ScoresTheGlobalArmy_SoEquivalentArmiesWithDifferentSlotOrdersPickTheSameCounter()
    {
        var data = LoadWith(gold: 750, baseRate: 1.5);

        // Same global multiset (one hfoo + three hrif), different slot orders.
        // With one central route there is no lane split, so both layouts feed
        // the same army signal and the AI must counter the same way.
        var meleeFirst = RunWithPlayerPlan(
            data, 1, new[] { "h000", "h003", "h003", "h003" }, 126);
        var rifleFirst = RunWithPlayerPlan(
            data, 1, new[] { "h003", "h000", "h003", "h003" }, 126);

        foreach (var sim in new[] { meleeFirst, rifleFirst })
        {
            var counts = sim.Units.Where(u => u.Owner == FactionId.Player)
                .GroupBy(u => u.Definition.Id).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(2, counts.Count);
            Assert.Equal(1, counts["hfoo"]);
            Assert.Equal(3, counts["hrif"]);
        }
        Assert.Equal("h006", meleeFirst.Enemy.Slots[0]?.Definition.Id);
        Assert.Equal("h006", rifleFirst.Enemy.Slots[0]?.Definition.Id);
    }

    [Fact]
    public void AiStatus_ReportsTheSingleLaneForEverySlot()
    {
        var sim = new BattleSimulation(LoadWith(gold: 750, baseRate: 1.5), seed: 1, enableAi: true);

        var initial = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Opening, initial.Phase);
        Assert.Equal(BattleLane.Single, initial.TargetLane);

        StepTicks(sim, 126);
        Assert.NotNull(sim.Enemy.Slots[0]);
        var second = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Opening, second.Phase);
        Assert.Equal(BattleLane.Single, second.TargetLane);
    }

    [Fact]
    public void AiEconomy_MovesFromOpeningToGrowthToLateWithVisibleGoals()
    {
        var sim = new BattleSimulation(LoadWith(gold: 750, baseRate: 1.5), seed: 1, enableAi: true);
        var planIndex = 0;

        void Advance(int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                sim.Step();
                if (planIndex < PlayerMeleePlan.Length &&
                    sim.TryPlayerAction(PlayerMeleePlan[planIndex], out _))
                {
                    planIndex++;
                }
            }
        }

        var opening = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Opening, opening.Phase);
        Assert.Equal("h006", opening.NextBuildingId);
        Assert.False(opening.WaitingForResources);

        while (sim.Outcome == BattleOutcome.Ongoing &&
               sim.GetAiStatus().Phase == AiEconomyPhase.Opening &&
               sim.Tick < 1500)
        {
            Advance(1);
        }

        var growth = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Growth, growth.Phase);
        Assert.Equal("h039", growth.NextBuildingId);
        Assert.Equal(BattleLane.Single, growth.TargetLane);
        Assert.True(growth.WaitingForResources);
        Assert.Equal(
            new[] { "h015", "h015", "h015", "h000" },
            sim.Enemy.Slots
                .Where(slot => slot is not null)
                .Select(slot => slot!.Definition.Id));

        while (sim.GetAiStatus().Phase == AiEconomyPhase.Growth &&
               sim.Outcome == BattleOutcome.Ongoing &&
               sim.Tick < 4000)
        {
            Advance(1);
        }

        Assert.Equal(BattleOutcome.Ongoing, sim.Outcome);
        Assert.True(sim.Tick < 4000);
        var late = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Late, late.Phase);
        Assert.Equal("h036", late.NextBuildingId);
        Assert.Equal(BattleLane.Single, late.TargetLane);
        Assert.True(late.WaitingForResources);
        Advance(25);
        Assert.Equal(
            new[] { "h015", "h015", "h015", "h039" },
            sim.Enemy.Slots.Select(slot => slot?.Definition.Id));
    }

    [Fact]
    public void AiEconomy_BuysAffordableAlternativeInsteadOfHoarding()
    {
        var data = TestData.Load();
        var lowGold = data.WithSlice(data.Slice with
        {
            StartingGold = 230,
        });
        var sim = new BattleSimulation(lowGold, seed: 1, enableAi: true);

        StepTicks(sim, 140);

        Assert.Equal(30, sim.Enemy.Gold);
        Assert.Equal(
            new[] { "h000", "h000" },
            sim.Enemy.Slots.Where(slot => slot is not null).Select(slot => slot!.Definition.Id));
        var status = sim.GetAiStatus();
        Assert.Equal(AiEconomyPhase.Opening, status.Phase);
        Assert.Equal("h006", status.NextBuildingId);
        Assert.True(status.WaitingForResources);
    }

    [Fact]
    public void AiEconomy_ExecutesLateH036WhenItCanAffordIt()
    {
        var data = TestData.Load();
        var rich = data.WithSlice(data.Slice with
        {
            StartingGold = 5000,
            StartingLumber = 2000,
            AiEconomy = data.Slice.AiEconomy with
            {
                OpeningBuildPool = new[] { "h000" },
                GrowthUpgradeIds = new[] { "h039" },
            },
        });
        var sim = new BattleSimulation(rich, seed: 1, enableAi: true);
        var sawH036 = false;
        var sawComplete = false;

        while (sim.Outcome == BattleOutcome.Ongoing && sim.Tick < 10L * 60L * 25L)
        {
            sim.Step();
            sawH036 |= sim.Enemy.Slots.Any(slot => slot?.Definition.Id == "h036");
            sawComplete |= sim.GetAiStatus().Phase == AiEconomyPhase.Complete;
        }

        Assert.True(sawH036);
        Assert.True(sawComplete);
        Assert.Equal(4, sim.Enemy.Slots.Count(slot => slot?.Definition.Id == "h036"));
        Assert.Equal(BattleOutcome.EnemyWin, sim.Outcome);
        Assert.Equal(AiEconomyPhase.Complete, sim.GetAiStatus().Phase);
    }

    [Fact]
    public void ScriptedPlayer_UpgradedMeleeAndSniperPlanWinsAgainstTheCompositionAi()
    {
        // This fixture exercises the historical upgrade plan under the
        // fast-turnaround mechanics economy. Default pacing has its own matrix.
        var sim = new BattleSimulation(LoadWith(gold: 750, baseRate: 1.5), seed: 1, enableAi: true);
        var plan = PlayerDualLaneUpgradePlan;
        var planIndex = 0;
        var sawH039 = false;
        var sawH0A1 = false;
        var sawPlayerUnit = false;
        const long tickLimit = 15L * 60L * 25L;

        while (sim.Outcome == BattleOutcome.Ongoing && sim.Tick < tickLimit)
        {
            sim.Step();
            if (planIndex < plan.Length && sim.TryPlayerAction(plan[planIndex], out _))
            {
                planIndex++;
            }

            sawH039 |= sim.Player.Slots.Any(b => b?.Definition.Id == "h039");
            sawH0A1 |= sim.Player.Slots.Any(b => b?.Definition.Id == "h0A1");
            sawPlayerUnit |= sim.Units.Any(unit =>
                unit.Owner == FactionId.Player && unit.Lane == BattleLane.Single);
        }

        Assert.Equal(BattleOutcome.PlayerWin, sim.Outcome);
        Assert.Equal(0.0, sim.Enemy.CastleHp);
        Assert.True(sim.Player.CastleHp > 0);
        Assert.True(sawH039);
        Assert.True(sawH0A1);
        Assert.True(sawPlayerUnit);
        Assert.Equal("h015", sim.Player.Slots[0]?.Definition.Id);
        Assert.Equal("h039", sim.Player.Slots[1]?.Definition.Id);
        Assert.Equal("h0A1", sim.Player.Slots[2]?.Definition.Id);
        Assert.Equal("h015", sim.Player.Slots[3]?.Definition.Id);
        Assert.Equal(plan.Length, planIndex);
        Assert.InRange(sim.ElapsedSeconds, 60.0, 600.0);
    }

    [Fact]
    public void SameSeedAndInputs_ReplayTheSameBattle_DifferentSeedsDiverge()
    {
        var first = FingerprintBattle(seed: 12345, ticks: 3000);
        var second = FingerprintBattle(seed: 12345, ticks: 3000);
        var other = FingerprintBattle(seed: 99999, ticks: 3000);

        // The replay fixture must actually exercise statuses and projectiles,
        // otherwise the comparisons below would only cover empty snapshots.
        Assert.True(first.StatusSamples > 0, "Replay fingerprint sampled no live statuses.");
        Assert.True(first.ProjectileSamples > 0, "Replay fingerprint sampled no in-flight projectiles.");
        Assert.Equal(first.StatusSamples, second.StatusSamples);
        Assert.Equal(first.ProjectileSamples, second.ProjectileSamples);
        Assert.Equal(first.Text, second.Text);
        Assert.NotEqual(first.Text, other.Text);
    }

    private sealed record BattleFingerprint(string Text, int StatusSamples, int ProjectileSamples);

    private static BattleFingerprint FingerprintBattle(ulong seed, int ticks)
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed, enableAi: true);
        // Include h006 so the fingerprint covers A0CA projectiles, burn statuses,
        // ability cooldowns, stun, and the deterministic RNG stream.
        var plan = new[] { "h006", "h006", "h000", "h039", "h000", "h003", "h000", "h0A1" };
        var planIndex = 0;
        var history = new StringBuilder();
        var statusSamples = 0;
        var projectileSamples = 0;

        for (var i = 0; i < ticks && sim.Outcome == BattleOutcome.Ongoing; i++)
        {
            sim.Step();
            if (planIndex < plan.Length && sim.TryPlayerAction(plan[planIndex], out _))
            {
                planIndex++;
            }

            // Record every tick's live statuses/projectiles with every dynamic
            // snapshot field so replay equality is not just an end-state check.
            history.Append("|t").Append(sim.Tick);
            AppendDynamicSamples(history, sim, ref statusSamples, ref projectileSamples);
        }

        var text = new StringBuilder();
        text.Append("tick=").Append(sim.Tick).Append(";outcome=").Append(sim.Outcome);
        text.Append(";rng=").Append(sim.RngState);
        AppendFaction(text, "P", sim.Player);
        AppendFaction(text, "E", sim.Enemy);
        foreach (var unit in sim.Units)
        {
            text.Append("|u:").Append(unit.InstanceId).Append(',')
                .Append(unit.Owner).Append(',').Append(unit.Definition.Id).Append(',')
                .Append(unit.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Hp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.AttackCooldownTicksRemaining).Append(',')
                .Append(unit.AbilityCooldownTicksRemaining).Append(',')
                .Append(unit.StunTicksRemaining);
            foreach (var status in sim.GetStatuses(unit.InstanceId))
            {
                AppendStatus(text, status);
            }
        }

        foreach (var projectile in sim.Projectiles)
        {
            AppendProjectile(text, projectile);
        }

        text.Append("|history:").Append(history);
        return new BattleFingerprint(text.ToString(), statusSamples, projectileSamples);
    }

    private static void AppendDynamicSamples(
        StringBuilder text,
        BattleSimulation sim,
        ref int statusSamples,
        ref int projectileSamples)
    {
        foreach (var unit in sim.Units)
        {
            foreach (var status in sim.GetStatuses(unit.InstanceId))
            {
                AppendStatus(text, status);
                statusSamples++;
            }
        }

        foreach (var projectile in sim.Projectiles)
        {
            AppendProjectile(text, projectile);
            projectileSamples++;
        }
    }

    private static void AppendStatus(StringBuilder text, StatusSnapshot status)
    {
        text.Append("|s:").Append(status.UnitInstanceId).Append(',')
            .Append(status.Kind).Append(',')
            .Append(status.StatusId).Append(',')
            .Append(status.AbilityId).Append(',')
            .Append(status.RemainingTicks).Append(',')
            .Append(status.TotalTicks).Append(',')
            .Append(status.NextTickInTicks).Append(',')
            .Append(status.DamagePerTick.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(status.SourceInstanceId);
    }

    private static void AppendProjectile(StringBuilder text, ProjectileSnapshot projectile)
    {
        text.Append("|p:").Append(projectile.ProjectileId).Append(',')
            .Append(projectile.AbilityId).Append(',')
            .Append(projectile.Owner).Append(',')
            .Append(projectile.Lane).Append(',')
            .Append(projectile.CasterInstanceId).Append(',')
            .Append(projectile.TargetInstanceId).Append(',')
            .Append(projectile.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(projectile.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(projectile.Speed.ToString("R", CultureInfo.InvariantCulture));
    }

    private static void AppendFaction(StringBuilder text, string name, FactionState faction)
    {
        text.Append('|').Append(name).Append(':')
            .Append(faction.Gold).Append(',').Append(faction.Lumber).Append(',')
            .Append(faction.CastleHp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(faction.Kills).Append(',').Append(faction.UnitsLost).Append(',')
            .Append(faction.UnitsSpawned).Append(',').Append(faction.BountyGoldEarned);
        foreach (var building in faction.Slots)
        {
            text.Append("|b:");
            if (building is null)
            {
                text.Append('-');
                continue;
            }

            text.Append(building.Definition.Id).Append(',')
                .Append(building.IsUnderConstruction).Append(',')
                .Append(building.ConstructionRemainingTicks).Append(',')
                .Append(building.SpawnRemainingTicks).Append(',')
                .Append(building.SpawnIntervalTicks);
        }
    }
}
