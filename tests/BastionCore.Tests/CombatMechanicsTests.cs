using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

public class CombatMechanicsTests
{
    [Fact]
    public void CombatTargeting_RespectsTargetTypesRangesAndMinimumRange()
    {
        var data = TestData.Load();
        var footman = data.GetUnit("hfoo");
        var gryphon = data.GetUnit("h016");
        var rifleman = data.GetUnit("hrif");
        var mortar = data.GetUnit("hmtm");
        var sniper = data.GetUnit("h05C");

        Assert.True(gryphon.IsFlying);
        Assert.Equal("air", gryphon.TargetType);
        Assert.Equal("ground", footman.TargetType);

        // A ground-only weapon cannot acquire a flying unit, even point blank.
        Assert.Null(CombatTargeting.SelectAttack(footman, gryphon.TargetType, 90));
        Assert.NotNull(CombatTargeting.SelectAttack(rifleman, gryphon.TargetType, 450));
        Assert.Null(CombatTargeting.SelectAttack(mortar, gryphon.TargetType, 300));
        Assert.Null(CombatTargeting.SelectAttack(sniper, "ground", 100));

        // Range boundaries are inclusive; hmtm also enforces its 250 minimum range.
        Assert.NotNull(CombatTargeting.SelectAttack(footman, "ground", 90));
        Assert.Null(CombatTargeting.SelectAttack(footman, "ground", 90.01));
        Assert.Null(CombatTargeting.SelectAttack(mortar, "ground", 249.99));
        Assert.Same(mortar.PrimaryAttack, CombatTargeting.SelectAttack(mortar, "ground", 250));
        Assert.Same(mortar.PrimaryAttack, CombatTargeting.SelectAttack(mortar, "ground", 1000));
        Assert.Null(CombatTargeting.SelectAttack(mortar, "ground", 1000.01));

        // h05C switches from its air-only main gun to its structure-only secondary.
        Assert.Same(sniper.Attacks[0], CombatTargeting.SelectAttack(sniper, "air", 100));
        Assert.Same(sniper.Attacks[1], CombatTargeting.SelectAttack(sniper, "structure", 100));
        Assert.Null(CombatTargeting.SelectAttack(sniper, "structure", 501));
        Assert.Null(CombatTargeting.SelectAttack(sniper, "ground", 800));
    }

    [Fact]
    public void SplashFactor_UsesDataDrivenFullHalfQuarterBands()
    {
        var data = TestData.Load();
        var mortar = data.GetUnit("hmtm").PrimaryAttack;
        var heavy = data.GetUnit("h0A2").PrimaryAttack;

        Assert.Equal(1.0, CombatTargeting.SplashFactor(mortar, 0), precision: 12);
        Assert.Equal(1.0, CombatTargeting.SplashFactor(mortar, 25), precision: 12);
        Assert.Equal(0.5, CombatTargeting.SplashFactor(mortar, 25.01), precision: 12);
        Assert.Equal(0.5, CombatTargeting.SplashFactor(mortar, 130), precision: 12);
        Assert.Equal(0.2, CombatTargeting.SplashFactor(mortar, 130.01), precision: 12);
        Assert.Equal(0.2, CombatTargeting.SplashFactor(mortar, 220), precision: 12);
        Assert.Equal(0.0, CombatTargeting.SplashFactor(mortar, 220.01), precision: 12);

        Assert.Equal(1.0, CombatTargeting.SplashFactor(heavy, 50), precision: 12);
        Assert.Equal(0.65, CombatTargeting.SplashFactor(heavy, 50.01), precision: 12);
        Assert.Equal(0.65, CombatTargeting.SplashFactor(heavy, 120), precision: 12);
        Assert.Equal(0.25, CombatTargeting.SplashFactor(heavy, 120.01), precision: 12);
        Assert.Equal(0.25, CombatTargeting.SplashFactor(heavy, 180), precision: 12);
        Assert.Equal(0.0, CombatTargeting.SplashFactor(heavy, 180.01), precision: 12);
    }

    [Fact]
    public void MortarShot_DamagesPrimaryAtFullOtherSameLaneUnitAtHalfAndSkipsOtherLane()
    {
        var data = LoadWith(gold: 2000);
        var sim = new BattleSimulation(data, seed: 11, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h004", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);

        var mortar = Assert.Single(
            sim.Units,
            unit => unit.Owner == FactionId.Player && unit.Definition.Id == "hmtm");
        Assert.Equal(BattleLane.Top, mortar.Lane);
        var topEnemies = sim.Units
            .Where(unit => unit.Owner == FactionId.Enemy &&
                           unit.Definition.Id == "hfoo" &&
                           unit.Lane == BattleLane.Top)
            .ToArray();
        var bottomEnemies = sim.Units
            .Where(unit => unit.Owner == FactionId.Enemy &&
                           unit.Definition.Id == "hfoo" &&
                           unit.Lane == BattleLane.Bottom)
            .ToArray();
        Assert.Equal(2, topEnemies.Length);
        Assert.Single(bottomEnemies);

        var guard = 0;
        while (topEnemies.All(unit => Math.Abs(unit.Hp - unit.MaxHp) < 1e-9) && guard < 1500)
        {
            sim.Step();
            guard++;
        }

        Assert.True(guard < 1500, "The mortar never fired.");
        var losses = topEnemies
            .Select(unit => unit.MaxHp - unit.Hp)
            .Where(loss => loss > 1e-9)
            .OrderByDescending(loss => loss)
            .ToArray();
        Assert.Equal(2, losses.Length);
        // One HP-regen tick can land between the shot and our observation.
        Assert.InRange(losses[0] / losses[1], 1.999, 2.001);
        Assert.Equal(bottomEnemies[0].MaxHp, bottomEnemies[0].Hp, precision: 12);
    }

    [Fact]
    public void RiflemanCriticalStrike_ReachesTheBoostedDamageBand()
    {
        var data = TestData.Load();
        var normalFactor = 0.7 * ArmorFormula.DamageFactor(4);
        var foundCrit = false;

        for (var seed = 1; seed <= 80 && !foundCrit; seed++)
        {
            var sim = new BattleSimulation(data, (ulong)seed, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(sim, 25);
            var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");

            var guard = 0;
            while (Math.Abs(footman.Hp - footman.MaxHp) < 1e-9 && guard < 1500)
            {
                sim.Step();
                guard++;
            }

            Assert.True(guard < 1500);
            var loss = footman.MaxHp - footman.Hp;
            if (loss > 36.0 * normalFactor + 1e-9 && loss <= 54.0 * normalFactor + 1e-9)
            {
                foundCrit = true;
            }
        }

        Assert.True(foundCrit, "AOcr (A02L) never produced a 1.5x hit across the fixed seed sweep.");
    }

    [Fact]
    public void FlyingGryphon_CannotBeHitByMelee_AndCanBashStunGroundTargets()
    {
        var data = LoadWith(gold: 2000);
        var sawBashStun = false;
        var sawGriffonSurvive = false;

        for (var seed = 1; seed <= 80 && !sawBashStun; seed++)
        {
            var sim = new BattleSimulation(data, (ulong)seed, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h015", out _));
            StepTicks(sim, 25);

            var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
            var gryphon = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
            Assert.True(gryphon.Definition.IsFlying);

            var guard = 0;
            while (footman.IsAlive && guard < 3000)
            {
                sim.Step();
                guard++;
                sawBashStun |= footman.StunTicksRemaining > 0;
            }

            Assert.True(guard < 3000);
            Assert.Equal(gryphon.MaxHp, gryphon.Hp, precision: 12);
            sawGriffonSurvive = true;
        }

        Assert.True(sawGriffonSurvive);
        Assert.True(sawBashStun, "AHbh (A05K) never stunned the ground footman across the seed sweep.");
    }

    [Fact]
    public void MortarLab_UsesOcIncomeRefundAndSpawnsMortar()
    {
        var data = LoadWith(gold: 2000);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);

        Assert.True(sim.TryIssueAction(FactionId.Player, "h004", out _));
        Assert.Equal(1790, sim.Player.Gold);
        Assert.Equal(15, sim.GetNextIncomeGold(sim.Player));

        StepTicks(sim, 25);
        Assert.Equal(283, sim.Player.Lumber); // 125 + round(210 * 0.75)
        Assert.Equal(18, sim.GetNextIncomeGold(sim.Player)); // floor((1.5 + 210*0.18/100) * 10)
        Assert.Single(sim.Units, unit => unit.Definition.Id == "hmtm");
    }

    [Fact]
    public void SniperHall_UpgradesFromRifleBarracksAndSpawnsH05C()
    {
        var data = LoadWith(gold: 3000);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        StepTicks(sim, 25);
        Assert.Single(sim.Units, unit => unit.Definition.Id == "hrif");

        Assert.True(sim.TryPlayerAction("h0A1", out _));
        StepTicks(sim, 25);
        Assert.Equal("h0A1", sim.Player.Slots[0]!.Definition.Id);
        var sniper = Assert.Single(sim.Units, unit => unit.Definition.Id == "h05C");
        Assert.Equal(2, sniper.Definition.Attacks.Count);
        Assert.Equal("air", sniper.Definition.Attacks[0].Targets[0]);
    }

    [Fact]
    public void HeavyGunnerHall_UnlocksFromRifleBarracksAndSpawnsH0A2()
    {
        var data = LoadWith(gold: 3000);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        StepTicks(sim, 25);

        var actions = sim.GetPlayerActions();
        Assert.True(actions[7].Enabled);
        Assert.True(actions[8].Enabled);
        Assert.True(sim.TryPlayerAction("h05D", out _));
        StepTicks(sim, 25);
        Assert.Equal("h05D", sim.Player.Slots[0]!.Definition.Id);
        Assert.Single(sim.Units, unit => unit.Definition.Id == "h0A2");
    }

    [Fact]
    public void BuildSlots_ProduceUnitsOnTheirRowLaneAndKeepThatLane()
    {
        var data = LoadWith(gold: 2000);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        }

        Assert.Equal(
            new[] { BattleLane.Top, BattleLane.Bottom, BattleLane.Top, BattleLane.Bottom },
            sim.Player.Slots.Select(slot => slot!.Lane));
        StepTicks(sim, 25);

        var units = sim.Units.OrderBy(unit => unit.InstanceId).ToArray();
        Assert.Equal(4, units.Length);
        Assert.Equal(
            new[] { BattleLane.Top, BattleLane.Bottom, BattleLane.Top, BattleLane.Bottom },
            units.Select(unit => unit.Lane));
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Top, 0), units[0].Y);
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Bottom, 0), units[1].Y);
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Top, 1), units[2].Y);
        Assert.Equal(BattleGeometry.SpawnY(BattleLane.Bottom, 1), units[3].Y);

        var ysBefore = units.Select(unit => unit.Y).ToArray();
        StepTicks(sim, 60);
        Assert.Equal(ysBefore, units.Select(unit => unit.Y));
        Assert.Equal(ysBefore, sim.Units.OrderBy(unit => unit.InstanceId).Select(unit => unit.Y));
    }

    [Fact]
    public void DefendAndEvasion_WithRealPresetValues_ProcAndReplayDeterministically()
    {
        var data = LoadWith(gold: 3000);
        var sawProtectorEvade = false;
        var sawProtectorReflect = false;
        var sawProtectorReduced = false;
        var sawGuardianReflect = false;
        var sawGuardianReduced = false;

        for (ulong seed = 1; seed <= 60; seed++)
        {
            var protectorSim = new BattleSimulation(data, seed, enableAi: false);
            Assert.True(protectorSim.TryIssueAction(FactionId.Player, "h003", out _));
            Assert.True(protectorSim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(protectorSim, 25);
            var rifleman = Assert.Single(protectorSim.Units, unit => unit.Definition.Id == "hrif");
            var footman = Assert.Single(protectorSim.Units, unit => unit.Definition.Id == "hfoo");
            protectorSim.ApplySpellDamage(rifleman, footman, 100000);
            StepTicks(protectorSim, 1);
            Assert.True(protectorSim.TryIssueAction(FactionId.Enemy, "h039", out _));
            StepTicks(protectorSim, 25);
            var protector = Assert.Single(protectorSim.Units, unit => unit.Definition.Id == "h03A");

            var guard = 0;
            while ((rifleman.IsAlive && protector.IsAlive) && guard++ < 1500)
            {
                var rifleHpBefore = rifleman.Hp;
                var protectorHpBefore = protector.Hp;
                var swinging = rifleman.AttackCooldownTicksRemaining == 0;
                protectorSim.Step();
                if (!swinging || !rifleman.IsAlive || !protector.IsAlive)
                {
                    continue;
                }

                if (Math.Abs(rifleman.Hp - rifleHpBefore) < 1e-9 &&
                    Math.Abs(protector.Hp - protectorHpBefore) < 1e-9)
                {
                    sawProtectorEvade = true;
                }
                else if (rifleman.Hp < rifleHpBefore && Math.Abs(protector.Hp - protectorHpBefore) < 1e-9)
                {
                    sawProtectorReflect = true;
                }
                else
                {
                    // Non-reflected hit: raw (32..36, or 1.5x crit) * 0.40 * 0.70 * armor(7).
                    var loss = protectorHpBefore - protector.Hp;
                    var maxNormal = 36.0 * 0.4 * 0.7 * ArmorFormula.DamageFactor(7);
                    var minCrit = 48.0 * 0.4 * 0.7 * ArmorFormula.DamageFactor(7);
                    // One 1.75 hp/s regen tick (0.07) can land on h03A before the hit resolves.
                    const double regenTick = 1.75 * SimConstants.SecondsPerTick;
                    Assert.True(
                        loss <= maxNormal + regenTick + 1e-9 || loss >= minCrit - regenTick - 1e-9,
                        $"seed={seed} loss={loss} maxNormal={maxNormal} minCrit={minCrit}");
                    sawProtectorReduced = true;
                }
            }

            var guardianSim = new BattleSimulation(data, seed, enableAi: false);
            Assert.True(guardianSim.TryIssueAction(FactionId.Player, "h003", out _));
            Assert.True(guardianSim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(guardianSim, 25);
            var guardianRifle = Assert.Single(guardianSim.Units, unit => unit.Definition.Id == "hrif");
            var initialFootman = Assert.Single(guardianSim.Units, unit => unit.Definition.Id == "hfoo");
            guardianSim.ApplySpellDamage(guardianRifle, initialFootman, 100000);
            StepTicks(guardianSim, 1);
            Assert.True(guardianSim.TryIssueAction(FactionId.Enemy, "h039", out _));
            StepTicks(guardianSim, 25);
            var intermediate = Assert.Single(guardianSim.Units, unit => unit.Definition.Id == "h03A");
            guardianSim.ApplySpellDamage(guardianRifle, intermediate, 100000);
            StepTicks(guardianSim, 1);
            Assert.True(guardianSim.TryIssueAction(FactionId.Enemy, "h036", out _));
            StepTicks(guardianSim, 25);
            var guardian = Assert.Single(guardianSim.Units, unit => unit.Definition.Id == "h027");

            guard = 0;
            while (guardianRifle.IsAlive && guardian.IsAlive && guard++ < 1500)
            {
                var rifleHpBefore = guardianRifle.Hp;
                var guardianHpBefore = guardian.Hp;
                guardianSim.Step();
                if (!guardianRifle.IsAlive || !guardian.IsAlive)
                {
                    continue;
                }

                if (guardianRifle.Hp < rifleHpBefore && Math.Abs(guardian.Hp - guardianHpBefore) < 1e-9)
                {
                    sawGuardianReflect = true;
                }
                else if (guardian.Hp < guardianHpBefore)
                {
                    sawGuardianReduced = true;
                }
            }
        }

        Assert.True(sawProtectorEvade, "A00U (15%) never evaded a rifle shot across seeds 1..60.");
        Assert.True(sawProtectorReflect, "A03G (50%) never reflected a ranged pierce shot.");
        Assert.True(sawProtectorReduced, "A03G never reduced a non-reflected pierce shot.");
        Assert.True(sawGuardianReflect, "A0DO (60%) never reflected a ranged pierce shot.");
        Assert.True(sawGuardianReduced, "A0DO never reduced a non-reflected pierce shot.");

        var replayPlan = new[] { "h000", "h039", "h000", "h003", "h000", "h0A1" };
        var first = RunWithPlayerPlan(TestData.Load(), seed: 23, replayPlan, ticks: 3000);
        var second = RunWithPlayerPlan(TestData.Load(), seed: 23, replayPlan, ticks: 3000);
        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.Player.Kills, second.Player.Kills);
        Assert.Equal(first.Enemy.Kills, second.Enemy.Kills);
        Assert.Equal(
            first.Units.Select(unit => (unit.InstanceId, unit.Hp, unit.X)),
            second.Units.Select(unit => (unit.InstanceId, unit.Hp, unit.X)));
    }

    [Fact]
    public void SplashDamage_OnSecondaryDefendTarget_AppliesPierceReduction()
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            abilities["records"]!.AsArray()
                .Single(node => node!["id"]!.GetValue<string>() == "A03G")!
                ["levels"]![0]!["data"]!["F"] = 0;
        });
        workspace.EditUnits(units =>
        {
            var records = units["records"]!.AsArray();
            var heavy = records.Single(node => node!["id"]!.GetValue<string>() == "h0A2")!;
            heavy["attacks"]![0]!["damage"]!["dice"] = 1;
            heavy["attacks"]![0]!["damage"]!["sides"] = 1;
            heavy["attacks"]![0]!["damage"]!["plus"] = 99;
            var protector = records.Single(node => node!["id"]!.GetValue<string>() == "h03A")!;
            protector["armor"] = 0;
            protector["hp_regen"] = 0;
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(
            data.WithSlice(data.Slice with { StartingGold = 3000 }),
            seed: 19,
            enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // slot 0 (top)
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h006", out _)); // slot 1 (bottom)
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // slot 2 (top)
        StepTicks(sim, 25);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h05D", out _));
        StepTicks(sim, 25);
        var heavy = Assert.Single(sim.Units, unit => unit.Definition.Id == "h0A2");
        foreach (var leftover in sim.Units
                     .Where(unit => !ReferenceEquals(unit, heavy) &&
                                    (unit.Owner == FactionId.Player || unit.Definition.Id != "h03A"))
                     .ToArray())
        {
            sim.ApplySpellDamage(heavy, leftover, 100000);
        }

        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var defenders = sim.Units
            .Where(unit => unit.Owner == FactionId.Enemy && unit.Definition.Id == "h03A")
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.Equal(2, defenders.Length);

        StepUntil(sim, () => defenders[0].Hp < defenders[0].MaxHp, 1500);
        // The second h03A spawned 25 ticks later, lagging ~79 units behind (inside
        // the 50..120 half-splash band): primary 100 * 0.40 * 0.70 = 28, and the
        // secondary applies its own Adef once: 100 * 0.65 * 0.40 * 0.70 = 18.2.
        Assert.Equal(28.0, defenders[0].MaxHp - defenders[0].Hp, precision: 9);
        Assert.Equal(18.2, defenders[1].MaxHp - defenders[1].Hp, precision: 9);
        Assert.Equal(heavy.MaxHp, heavy.Hp, precision: 12);
    }

}
