using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class ProductionHumanTests
{
    private static GameData Production() => GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static GameData Rich(double gold = 100000, double lumber = 100000)
    {
        var data = Production();
        var slice = data.Slice;
        return data.WithSlice(slice with
        {
            StartingGold = (int)gold,
            StartingLumber = (int)lumber,
        });
    }

    [Fact]
    public void ProductionProfile_LoadsAllSeventeenBuildingsAndAllThirteenHumanSpawns()
    {
        var data = Production();

        Assert.True(data.Slice.IsProduction);
        Assert.Equal("bastionduel.production.human.v1", data.Slice.Schema);
        Assert.Equal(17, data.Slice.Buildings.Count);
        Assert.Equal(17, data.Slice.Buildings.Select(id => data.GetBuilding(id)).Count());
        var spawned = data.Slice.Buildings
            .Select(id => data.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .Select(id => data.GetUnit(id!))
            .ToList();
        Assert.Equal(13, spawned.Count);
        Assert.Contains(spawned, unit => unit.Id == "h03B" && unit.Name == "十字軍");
        Assert.Contains(spawned, unit => unit.Id == "h03C" && unit.Name == "聖騎士");
        Assert.Contains(spawned, unit => unit.Id == "h00Y" && unit.Name == "雷霆獅鷲騎士");
        Assert.Contains(spawned, unit => unit.Id == "n005" && unit.Name == "術士");
        Assert.Equal(17, data.Slice.Buildings.Count(id => data.GetBuilding(id).Race == "人類"));
        Assert.Equal(10000, data.Slice.Castle.MaxHp);
        Assert.False(data.Slice.SpawnImmediatelyOnCompletion);
        Assert.Equal(500, data.Slice.StartingGold);
        Assert.Equal(125, data.Slice.StartingLumber);
        Assert.Equal(1.0, data.Slice.BaseIncomeRate);
        Assert.Equal(5.0, data.Slice.IncomeIntervalSeconds);
        Assert.False(data.Slice.ProductionRules!.EnforceTechRequirements);
    }

    [Fact]
    public void ProductionProfile_PreservesUnitManaAndConstructionRequirements()
    {
        var data = Production();
        var paladin = data.GetUnit("h03C");
        Assert.Equal(300, paladin.ManaMax);
        Assert.Equal(200, paladin.ManaStart);
        Assert.Equal(2.5, paladin.ManaRegenPerSecond);
        Assert.Equal(3, data.GetBuilding("h036").RequiredTechLevel);
        Assert.True(data.GetBuilding("h036").IsLegendary);
        Assert.True(data.GetBuilding("h09J").IsLegendary);
        Assert.True(data.GetBuilding("h05G").IsLegendary);
        Assert.Equal(3, new[] { "h036", "h09J", "h05G" }.Count(id => data.GetBuilding(id).IsLegendary));
        Assert.Equal(1200, data.GetBuilding("h000").MaxHp);
        Assert.NotEmpty(data.GetBuilding("h037").Description);
    }

    [Fact]
    public void ProductionStartsAtOpeningEconomyAndUsesFifteenGeometricPlaces_NotTheOldFourSlotSlice()
    {
        var data = Rich();
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);

        Assert.True(sim.IsProduction);
        Assert.Equal(15, sim.Player.Slots.Count);
        Assert.Equal(1, sim.Player.FoodCap);
        Assert.Equal(0, sim.Player.FoodUsed);
        Assert.Equal(17, sim.GetPlayerActions().Count);
        Assert.Equal(5, sim.GetNextIncomeGold(sim.Player));

        for (var i = 0; i < 15; i++)
        {
            Assert.True(sim.TryPlayerAction("h000", out var message), $"slot {i}: {message}");
        }

        Assert.False(sim.TryPlayerAction("h000", out var fullReason));
        Assert.Contains("空闲", fullReason);
        Assert.All(sim.Player.Slots, slot => Assert.NotNull(slot));
        for (var a = 0; a < sim.Player.Slots.Count; a++)
        {
            for (var b = a + 1; b < sim.Player.Slots.Count; b++)
            {
                var left = sim.Player.Slots[a]!;
                var right = sim.Player.Slots[b]!;
                Assert.True(
                    Math.Abs(left.CenterX - right.CenterX) >= data.Slice.BuildingPlacement.Width ||
                    Math.Abs(left.CenterY - right.CenterY) >= data.Slice.BuildingPlacement.Height,
                    $"Production anchors {a} and {b} overlap.");
            }
        }
    }

    [Fact]
    public void CompleteBarracks_PaysLumberRefundAndIncomeShare()
    {
        var sim = new BattleSimulation(Production(), seed: 1, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 25);

        Assert.False(sim.Player.Slots[0]!.IsUnderConstruction);
        Assert.Equal(225, sim.Player.Lumber);
        Assert.Equal(0, sim.Player.UnitsSpawned);
        Assert.Equal(250, sim.Player.Slots[0]!.SpawnRemainingTicks);
        Assert.Equal(420, sim.Player.Gold);
        // IO = 1.0 base + 100 * 0.40 / 100 = 1.4; floor(1.4 * 5) = 7.
        Assert.Equal(7, sim.GetNextIncomeGold(sim.Player));
    }

    [Fact]
    public void ProductionUpgrade_WithoutStoppingAutoSpawn_CancelsOldTimerSpawnsUpgradedUnitAndKeepsFieldUnits()
    {
        var sim = new BattleSimulation(Rich(), seed: 1, enableAi: false);
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 25);
        var source = sim.Player.Slots[0]!;
        Assert.Equal("h000", source.Definition.Id);
        Assert.False(source.IsUnderConstruction);
        Assert.True(source.IsAutoSpawnEnabled);
        Assert.True(source.SpawnRemainingTicks > 0);

        // Let the low-tier barracks run its spawn timer and put a unit on the field.
        SimHarness.StepTicks(sim, 500);
        var fieldInfantry = sim.Units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo")
            .ToList();
        Assert.NotEmpty(fieldInfantry);

        var goldBefore = sim.Player.Gold;
        var lumberBefore = sim.Player.Lumber;
        var upgradeAction = sim.GetPlayerActions().Single(action => action.BuildingId == "h039");
        Assert.True(upgradeAction.Enabled, upgradeAction.Reason);
        Assert.True(sim.Player.Slots[0]!.IsAutoSpawnEnabled);

        // Round30 rule: no need to stop auto-spawn; paying starts the upgrade directly.
        Assert.True(sim.TryPlayerUpgrade("h039", 0, out var started), started);
        Assert.Contains("取消原出兵读条", started);
        var upgrading = sim.Player.Slots[0]!;
        Assert.Equal("h039", upgrading.Definition.Id);
        Assert.True(upgrading.IsUnderConstruction);
        Assert.True(upgrading.IsAutoSpawnEnabled);
        Assert.Equal(0, upgrading.SpawnRemainingTicks);
        Assert.Equal(goldBefore - 175, sim.Player.Gold);
        Assert.Equal(lumberBefore, sim.Player.Lumber);

        var infantryBeforeCompletion = sim.Units
            .Count(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo");
        Assert.Equal(fieldInfantry.Count, infantryBeforeCompletion);
        SimHarness.StepTicks(sim, 20);
        Assert.Equal(
            infantryBeforeCompletion,
            sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo"));

        SimHarness.StepTicks(sim, 5);
        Assert.False(upgrading.IsUnderConstruction);
        Assert.True(upgrading.IsAutoSpawnEnabled);
        Assert.Equal(275, upgrading.SpawnRemainingTicks);
        SimHarness.StepTicks(sim, 274);
        Assert.DoesNotContain(sim.Units, unit => unit.Definition.Id == "h03A");
        Assert.Equal(1, upgrading.SpawnRemainingTicks);
        sim.Step();
        var playerUnits = sim.Units
            .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player)
            .ToList();
        Assert.Equal(1, playerUnits.Count(unit => unit.Definition.Id == "h03A"));
        Assert.Equal(infantryBeforeCompletion, playerUnits.Count(unit => unit.Definition.Id == "hfoo"));
        Assert.All(fieldInfantry, unit => Assert.True(unit.IsAlive));
        // IO = 1.0 + (100 * 0.40 + 175 * 0.40) / 100 = 2.1; floor(2.1 * 5) = 10.
        Assert.Equal(10, sim.GetNextIncomeGold(sim.Player));
    }

    [Fact]
    public void LegendaryFoodCap_AllowsOneLegendaryAndBlocksTheSecondUntilFoodIncreases()
    {
        var sim = new BattleSimulation(Rich(), seed: 1, enableAi: false);
        Assert.True(sim.TryPlayerAction("h05G", out var first), first);
        Assert.Equal(1, sim.Player.FoodUsed);
        Assert.False(sim.TryPlayerAction("h05G", out var second));
        Assert.Contains("食物不足", second);
        var richer = Rich();
        var twoFood = richer.WithSlice(richer.Slice with
        {
            ProductionRules = richer.Slice.ProductionRules! with { StartingFoodCap = 2 },
        });
        var expanded = new BattleSimulation(twoFood, seed: 1, enableAi: false);
        Assert.True(expanded.TryPlayerAction("h05G", out _));
        Assert.True(expanded.TryPlayerAction("h05G", out var increased), increased);
        Assert.Equal(2, expanded.Player.FoodUsed);
    }

    [Fact]
    public void NewHumanMechanics_AreLoadedFromCanonicalAbilityData()
    {
        var data = Production();
        var crusader = data.GetUnit("h03B").ProductionAbilities;
        Assert.NotNull(crusader.Cleave);
        Assert.Equal(175.0, crusader.Cleave!.Radius);
        Assert.Equal(0.25, crusader.Cleave.Fraction);
        Assert.Equal(25.0, crusader.AutoHeal!.HealAmount);
        Assert.Equal(7.0, crusader.AutoHeal.CooldownSeconds);
        Assert.Equal(33.0, crusader.AutoHeal.ManaCost);
        Assert.Equal(300.0, crusader.AutoHeal.Range);
        Assert.Equal(6, crusader.InnerFire!.ArmorBonus);
        Assert.Equal(16.0, crusader.InnerFire.HpRegenPerSecond);
        Assert.Equal(800.0, crusader.InnerFire.Range);
        Assert.Equal(10.0, crusader.InnerFire.DurationSeconds);

        var paladin = data.GetUnit("h03C");
        Assert.Equal(9, paladin.ProductionAbilities.InnerFire!.ArmorBonus);
        Assert.Equal(24.0, paladin.ProductionAbilities.InnerFire.HpRegenPerSecond);
        Assert.Equal(40.0, paladin.ProductionAbilities.Resurrect!.CooldownSeconds);
        Assert.Equal(70.0, paladin.ProductionAbilities.Resurrect.ManaCost);
        Assert.Equal(900.0, paladin.ProductionAbilities.Resurrect.Area);
        Assert.Equal(3.0, paladin.Abilities.ArmorAura!.ArmorBonus);
        Assert.Equal(400.0, paladin.Abilities.ArmorAura.Radius);
        Assert.Contains("air", paladin.Abilities.ArmorAura.Targets);

        var thunder = data.GetUnit("h00Y");
        Assert.Equal(0.2, Assert.Single(thunder.Abilities.Evasions).EvasionChance);
        Assert.Equal(0.3, thunder.Abilities.SpellResistance!.SpellDamageFactor);
        Assert.Equal(700.0, thunder.ProductionAbilities.RangedDamageAura!.Radius);
        Assert.Equal(0.4, thunder.ProductionAbilities.RangedDamageAura.BonusFraction);
        var fork = Assert.Single(thunder.Abilities.OnAttackSpells);
        Assert.Equal("ANfl", fork.TriggeredCode);
        Assert.Equal(100.0, fork.ChancePercent);
        Assert.Equal(80.0, fork.Damage);
        Assert.Equal(4, fork.MaxTargets);
        Assert.Equal(480.0, fork.Range);

        var warlock = data.GetUnit("n005").ProductionAbilities;
        Assert.Equal(1.0, warlock.ManaRegenAura!.ManaPerSecond);
        Assert.Equal(80.0, warlock.MagicBurst!.TriggerRange);
        Assert.Equal(35.0, warlock.MagicBurst!.ManaCost);
        Assert.Equal(12.0, warlock.MagicBurst.CooldownSeconds);
        Assert.Equal(270.0, warlock.MagicBurst.Damage);
        Assert.Equal(370.0, warlock.MagicBurst.Radius);
    }

    [Fact]
    public void Crusader_BlessesOnlyAfterHealing_AndWarlockGainsPersonalManaRegen()
    {
        var sim = new BattleSimulation(Rich(), seed: 3, enableAi: false);
        Assert.True(sim.TryPlayerAction("h037", out _));
        SimHarness.StepTicks(sim, 320);
        var crusader = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03B");
        Assert.Equal(0, sim.GetProductionArmorBonus(crusader.InstanceId));
        sim.ApplySpellDamage(crusader, crusader, 100);
        sim.Step();
        Assert.Equal(6.0, sim.GetProductionArmorBonus(crusader.InstanceId));
        Assert.Equal(16.0, sim.GetProductionHpRegenBonus(crusader.InstanceId));

        var magic = new BattleSimulation(Rich(), seed: 3, enableAi: false);
        Assert.True(magic.TryPlayerAction("h00K", out _));
        SimHarness.StepTicks(magic, 320);
        var warlock = Assert.Single(magic.Units, unit => unit.Definition.Id == "n005");
        Assert.Equal(1.0, magic.GetProductionManaRegenBonus(warlock.InstanceId));
    }

    [Fact]
    public void GuardTower_ShootsThreeOfFourEnemiesPerVolley()
    {
        var sim = new BattleSimulation(Rich(), seed: 5, enableAi: false);
        Assert.True(sim.TryPlayerAction("h008", out _));
        for (var index = 0; index < 4; index++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        }
        SimHarness.StepTicks(sim, 275);
        Assert.Equal(4, sim.Enemy.UnitsSpawned);
        SimHarness.StepUntil(sim, () => sim.Units.Any(unit => unit.Hp < unit.MaxHp), 600);
        Assert.Equal(3, sim.Units.Count(unit => unit.Hp < unit.MaxHp));
    }

    [Fact]
    public void ProductionAi_CanDevelopForLongEnoughWithoutLegacyNineItemCrash()
    {
        var sim = new BattleSimulation(Production(), seed: 9, enableAi: true);
        for (var tick = 0; tick < 4000 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
        }

        var enemyBuilt = sim.Enemy.Slots.Count(slot => slot is not null);
        Assert.True(enemyBuilt >= 2, $"Production AI only placed {enemyBuilt} buildings in 160 seconds.");
        Assert.Contains(sim.Units, unit => unit.Owner == FactionId.Enemy);
        Assert.Equal(15, sim.Enemy.Slots.Count);
    }

    [Fact]
    public void ProductionAi_WithExpensivePlanHead_StillBuildsCheaperRootInsteadOfWaiting()
    {
        // Reproduces the reported 03:31 stall shape: the plan head is 教堂
        // (280 gold) but the AI only has enough for a cheaper planned root
        // (second 军营, 100 gold). It must pick the affordable root, and the
        // read-only status must report that root instead of "waiting".
        var sim = new BattleSimulation(Rich(105, 540), seed: 13, enableAi: true);
        var status = sim.GetAiStatus();
        Assert.Equal("h000", status.NextBuildingId);
        Assert.False(status.WaitingForResources);

        SimHarness.StepTicks(sim, 300);
        Assert.Contains(sim.Enemy.Slots, slot => slot?.Definition.Id == "h000");
    }

    [Fact]
    public void ProductionAi_WhenNothingAffordable_StatusShowsCheapestUpcomingTarget()
    {
        // Screenshot-like purse (83 gold, 540 lumber) with empty slots: the plan
        // head is the 280-gold church, but the next affordable action is a
        // 100-gold barracks. Status must report that, and the AI must build as
        // soon as income carries it past 100 gold instead of waiting for 280.
        var sim = new BattleSimulation(Rich(83, 540), seed: 13, enableAi: true);
        var status = sim.GetAiStatus();
        Assert.Equal("h000", status.NextBuildingId);
        Assert.True(status.WaitingForResources);

        SimHarness.StepTicks(sim, 1200);
        Assert.Contains(sim.Enemy.Slots, slot => slot?.Definition.Id == "h000");
    }

    [Fact]
    public void ProductionAi_AtOpeningEconomy_KeepsBuildingPastTheExpensiveChurchHead()
    {
        // Before the fallback fix the opening economy stalled after 军营+执枪手
        // until 175 gold for 据点 finished arriving. Cover past the reported
        // 03:31 mark (5275 ticks at 25 Hz).
        var data = Production();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000 },
        });
        var sim = new BattleSimulation(data, seed: 9, enableAi: true);
        var trace = new List<string>();
        var lastCount = 0;
        var maxSlotCount = 0;
        var sawChurchLine = false;
        long? thirdBuiltTick = null;
        for (var tick = 0; tick < 5300 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            sim.Step();
            var count = sim.Enemy.Slots.Count(slot => slot is not null);
            if (count > maxSlotCount) maxSlotCount = count;
            sawChurchLine |= sim.Enemy.Slots.Any(slot => slot?.Definition.Id is "h037" or "h038");
            if (count > lastCount)
            {
                lastCount = count;
                if (count >= 3 && thirdBuiltTick is null)
                {
                    thirdBuiltTick = sim.Tick;
                }

                var names = sim.Enemy.Slots.Where(slot => slot is not null).Select(slot => slot!.Definition.Id);
                var ai = sim.GetAiStatus();
                trace.Add($"t={sim.Tick / 25.0:0.0}s gold={sim.Enemy.Gold} lumber={sim.Enemy.Lumber} " +
                          $"built={string.Join(',', names)} next={ai.NextBuildingId} wait={ai.WaitingForResources}");
            }
        }

        var built = sim.Enemy.Slots
            .Where(slot => slot is not null)
            .Select(slot => slot!.Definition.Id)
            .ToArray();
        var status = sim.GetAiStatus();
        var state = $"tick={sim.Tick} built={string.Join(',', built)} gold={sim.Enemy.Gold} " +
                    $"lumber={sim.Enemy.Lumber} outcome={sim.Outcome} next={status.NextBuildingId} " +
                    $"wait={status.WaitingForResources} thirdTick={thirdBuiltTick} trace={string.Join(" | ", trace)}";
        Assert.Equal(BattleOutcome.Ongoing, sim.Outcome);
        Assert.True(built.Length >= 3, $"AI must not idle behind the 280-gold church; {state}");
        Assert.True(thirdBuiltTick is not null and <= 3300, $"third building arrived too late; {state}");
        // With the 500-gold opening and the research tech chain, the AI reached
        // the church (h037) well before tick 3300 and keeps expanding instead of
        // stalling. Whether it is mid-save (WaitingForResources) or affordable at
        // the exact sample tick fluctuates with pacing, so assert expansion past
        // the 3-slot church milestone plus a concrete pending target.
        // The church h037 may itself be upgraded in place into h038 (教會); either
        // proves construction passed the expensive church head. Also require it
        // kept expanding (4+ slots) or reached the T3 church upgrade h038.
        Assert.True(sawChurchLine, $"church line never built; {state}");
        Assert.True(maxSlotCount >= 4 || built.Contains("h038"), $"AI stopped expanding after the church; {state}");
        Assert.False(string.IsNullOrEmpty(status.NextBuildingId), $"{state}");
    }

    [Fact]
    public void ProductionRefunds_MatchClassAndLegendaryExemptions()
    {
        var rules = Production().Slice.ProductionRules!;
        Assert.Equal(1.0, rules.LumberRefundFactorByBuildingId["h000"]);
        Assert.Equal(0.75, rules.LumberRefundFactorByBuildingId["h004"]);
        foreach (var id in new[] { "h008", "h010", "h001", "h036", "h09J", "h05G" })
        {
            Assert.Equal(0.0, rules.LumberRefundFactorByBuildingId[id]);
        }

        Assert.Equal(2.0, rules.BuildingCombat["h008"].HpRegenPerSecond);
        Assert.Equal(49, rules.BuildingCombat["h008"].BountyGold);
        Assert.Equal(139, rules.BuildingCombat["h05G"].BountyGold);
    }

    [Fact]
    public void ProductionUnits_PassEnemyFunctionalBuilding_AndOnlyAttackCastle()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 7, enableAi: false);
        // h003 trains riflemen (500 range). From the castle assault anchor
        // (x=1620) the enemy slot-0 h010 sits inside weapon range, but lane
        // units must only fight enemy units and the enemy castle; they must
        // not stop to shell the building.
        Assert.True(sim.TryPlayerAction("h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h010", out _));
        SimHarness.StepTicks(sim, 50);
        var target = sim.Enemy.Slots[0]!;
        Assert.Equal("h010", target.Definition.Id);
        var castleBefore = sim.Enemy.CastleHp;
        var buildingHpBefore = target.Hp;

        SimHarness.StepUntil(sim, () => sim.Enemy.CastleHp < castleBefore, 3000);
        Assert.True(sim.Enemy.CastleHp < castleBefore);
        Assert.False(target.IsDestroyed);
        Assert.Equal(buildingHpBefore, target.Hp, 5);
        Assert.Same(target, sim.Enemy.Slots[0]);
        Assert.Equal(0, sim.Player.BuildingsDestroyed);
        Assert.Contains(sim.Units, unit => unit.Owner == FactionId.Player && unit.IsBombardingCastle);
    }

    [Fact]
    public void ProductionAi_LongRunEventuallyUsesFunctionalBuildingsUpgradeLinesAndFoodEconomy()
    {
        var data = Rich(100_000, 100_000);
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 11, enableAi: true);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var tick = 0; tick < 20_000 &&
                            sim.GetAiStatus().Phase != BastionDuel.Core.Simulation.AiEconomyPhase.Complete; tick++)
        {
            sim.Step();
            foreach (var building in sim.Enemy.Slots)
            {
                if (building is not null)
                {
                    seen.Add(building.Definition.Id);
                }
            }
        }

        var state = $"tick={sim.Tick} seen={string.Join(',', seen)} food={sim.Enemy.FoodUsed}/{sim.Enemy.FoodCap} " +
                    $"purchases={sim.Enemy.FoodPurchases} next={sim.GetAiStatus().NextBuildingId} " +
                    $"outcome={sim.Outcome} gold={sim.Enemy.Gold} lumber={sim.Enemy.Lumber}";
        Assert.True(sim.GetAiStatus().Phase == BastionDuel.Core.Simulation.AiEconomyPhase.Complete, state);
        foreach (var id in new[] { "h008", "h010", "h001", "h05G", "h036", "h038", "h09J", "h0A1", "h05D" })
        {
            Assert.True(seen.Contains(id), $"AI never built {id}; {state}");
        }

        Assert.True(sim.Enemy.FoodPurchases >= 1, state);
        Assert.All(sim.Enemy.Slots, slot => Assert.NotNull(slot));
    }

    [Fact]
    public void OptionalTechMode_LocksRequirementsUntilTentChainGrantsMarkersInOrder()
    {
        var normal = new BattleSimulation(Rich(), seed: 2, enableAi: false);
        Assert.False(normal.IsTechModeEnabled);
        Assert.Equal(3, normal.Player.TechLevel);
        Assert.False(normal.TryPlayerAdvanceTechnology(out _));

        var sim = new BattleSimulation(Rich(), seed: 2, enableAi: false, enableTechMode: true);
        Assert.True(sim.IsTechModeEnabled);
        Assert.Equal(0, sim.Player.TechLevel);
        Assert.False(sim.TryPlayerAction("h037", out var locked));
        Assert.Contains("技术水平", locked);
        Assert.Equal(new[] { "h0AW", "h0AT", "h0AX", "h0AY" },
            sim.Data.Slice.ProductionRules!.Technology.Chain.Select(step => step.BuildingId));

        var chain = sim.Data.Slice.ProductionRules!.Technology.Chain;
        Assert.True(chain.Sum(step => step.GoldCost) >= 450, "research chain must keep a meaningful gold investment");
        Assert.True(chain.Sum(step => step.BuildTimeSeconds) >= 70.0, "research build time must exceed 70s total");
        for (var index = 0; index < chain.Count; index++)
        {
            var goldBefore = sim.Player.Gold;
            var lumberBefore = sim.Player.Lumber;
            Assert.True(sim.TryPlayerAdvanceTechnology(out var started), started);
            Assert.Equal(goldBefore - chain[index].GoldCost, sim.Player.Gold);
            Assert.Equal(lumberBefore - chain[index].LumberCost, sim.Player.Lumber);
            Assert.True(sim.Player.TechStructure!.IsBusy);
            var stepTicks = (int)Math.Ceiling(chain[index].BuildTimeSeconds * SimConstants.TicksPerSecond) + 2;
            SimHarness.StepTicks(sim, stepTicks);
            Assert.False(sim.Player.TechStructure!.IsBusy);
            Assert.Equal(Math.Max(0, index), sim.Player.TechLevel);
        }

        Assert.Equal(3, sim.Player.TechLevel);
        Assert.True(sim.TryPlayerAction("h037", out var unlocked), unlocked);
        Assert.Null(sim.GetNextTechUpgrade(sim.Player));
    }

    [Fact]
    public void ProductionAi_ResearchesOptionalTechModeAndStillBuilds()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 12, enableAi: true, enableTechMode: true);
        for (var tick = 0; tick < 20_000 && sim.Enemy.TechLevel < 3; tick++)
        {
            sim.Step();
        }

        Assert.Equal(3, sim.Enemy.TechLevel);
        Assert.Equal("h0AY", sim.Enemy.TechStructure!.Definition.BuildingId);
        Assert.True(sim.Enemy.Slots.Count(slot => slot is not null) >= 3);
    }

    [Fact]
    public void GoldForLumberExchange_AppliesBothGuardsAgainstStartingResources()
    {
        var first = new BattleSimulation(Rich(1201, 0), seed: 2, enableAi: false);
        Assert.True(first.TryPlayerPurchaseWood(out _));
        Assert.Equal(951, first.Player.Gold);
        Assert.Equal(500, first.Player.Lumber);
        Assert.False(first.TryPlayerPurchaseWood(out _));

        var both = new BattleSimulation(Rich(3000, 400), seed: 2, enableAi: false);
        Assert.True(both.TryPlayerPurchaseWood(out _));
        Assert.Equal(2000, both.Player.Gold);
        Assert.Equal(2400, both.Player.Lumber);

        var boundary = new BattleSimulation(Rich(1000, 0), seed: 2, enableAi: false);
        Assert.False(boundary.TryPlayerPurchaseWood(out _));
    }

    [Fact]
    public void FoodCostsOneThousandAndStopsAtNineSuccessfulPurchases()
    {
        foreach (var gold in new[] { 500, 501, 999, 1000 })
        {
            var sim = new BattleSimulation(Rich(gold, 0), seed: 2, enableAi: false);
            var canBuy = gold == 1000;
            Assert.Equal(canBuy, sim.CanPlayerBuyFoodIncrease(out _));
            Assert.Equal(canBuy, sim.TryPlayerBuyFoodIncrease(out _));
            Assert.Equal(canBuy ? 0 : gold, sim.Player.Gold);
            Assert.Equal(canBuy ? 2 : 1, sim.Player.FoodCap);
            Assert.Equal(canBuy ? 1 : 0, sim.Player.FoodPurchases);
            Assert.False(sim.TryPlayerBuyFoodIncrease(out _));
        }

        var maximum = new BattleSimulation(Rich(50000, 0), seed: 2, enableAi: false);
        for (var purchase = 0; purchase < 9; purchase++)
        {
            Assert.True(maximum.TryPlayerBuyFoodIncrease(out _));
        }

        Assert.Equal(9, maximum.Player.FoodPurchases);
        Assert.Equal(10, maximum.Player.FoodCap);
        var goldBefore = maximum.Player.Gold;
        Assert.False(maximum.TryPlayerBuyFoodIncrease(out _));
        Assert.Equal(goldBefore, maximum.Player.Gold);
    }

    [Fact]
    public void ItemI006_LightningBallCharges550HasSixtySecondReusableCooldownAndDamagesEnemyUnits()
    {
        var noTarget = new BattleSimulation(Rich(), seed: 2, enableAi: false);
        Assert.False(noTarget.TryPlayerUseLightningBall(out _));
        Assert.Equal(100000, noTarget.Player.Gold);
        Assert.Equal(0, noTarget.Player.LightningBallUses);

        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 13, enableAi: true);
        for (var tick = 0; tick < 4000 &&
                            (!sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy) ||
                             sim.GetShopStock("I006") is not { Count: > 0 }); tick++)
        {
            sim.Step();
        }

        var targets = sim.Units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy).ToList();
        Assert.NotEmpty(targets);
        var hpBefore = targets.Sum(unit => unit.Hp);
        var goldBefore = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningBall(out var used), used);
        Assert.Equal(1, sim.Player.LightningBallUses);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.True(sim.Player.HasLightningBallItem);
        Assert.False(sim.Player.HasLightningJadeItem);
        Assert.Equal(60 * SimConstants.TicksPerSecond, sim.Player.LightningCooldownTicksRemaining);
        Assert.InRange(sim.LastLightningBallHitCount, 1, 10);
        Assert.True(targets.Sum(unit => unit.IsAlive ? unit.Hp : 0) < hpBefore);
        Assert.True(sim.Player.Gold >= goldBefore - 550);
        Assert.False(sim.TryPlayerUseLightningBall(out _));
        Assert.Equal(1, sim.Player.LightningBallUses);

        SimHarness.StepTicks(sim, 60 * SimConstants.TicksPerSecond);
        Assert.Equal(0, sim.Player.LightningCooldownTicksRemaining);
        var goldBeforeReuse = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningBall(out var reused), reused);
        Assert.Equal(2, sim.Player.LightningBallUses);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.True(sim.Player.Gold >= goldBeforeReuse);
    }

    [Fact]
    public void PermanentItemAuras_ChargeAuditedPricesOnceAndRejectDuplicates()
    {
        var sim = new BattleSimulation(Rich(3000, 0), seed: 2, enableAi: false);
        SimHarness.StepTicks(sim, 1500);
        var prices = new Dictionary<string, int>
        {
            ["I003"] = 380,
            ["I00A"] = 350,
            ["I00E"] = 300,
            ["I00G"] = 400,
        };
        foreach (var (id, price) in prices)
        {
            var before = sim.Player.Gold;
            Assert.True(sim.TryPlayerBuyPassiveItem(id, out var message), message);
            Assert.Equal(before - price, sim.Player.Gold);
            if (id != "I00G")
            {
                Assert.True(sim.Player.HasPassiveItem(id));
            }
        }

        // Fourth acquisition consumes the four items and grants
        // I00I (all four auras) plus the extra I00J (Lightning Ball ability).
        Assert.True(sim.Player.HasPassiveItem("I00I"));
        Assert.True(sim.Player.HasPassiveItem("I00J"));
        Assert.True(sim.Player.HasLightningJadeItem);
        Assert.False(sim.Player.HasLightningBallItem);
        Assert.Equal(2, sim.Player.PassiveItemIds.Count);
        Assert.All(new[] { "I003", "I00A", "I00E", "I00G" }, id => Assert.True(sim.Player.HasItemAura(id)));
        var gold = sim.Player.Gold;
        Assert.False(sim.Player.HasItemAura("I005"));
        Assert.False(sim.Player.HasItemAura("I008"));
        Assert.False(sim.TryPlayerBuyPassiveItem("I003", out _));
        Assert.False(sim.TryPlayerBuyPassiveItem("I999", out _));
        Assert.Equal(gold, sim.Player.Gold);
    }

    [Fact]
    public void AttackDrumSpeedHornManaRuneAndBloodMoon_ModifyRealProductionUnitStats()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 5, enableAi: false);
        SimHarness.StepTicks(sim, 1500);
        Assert.True(sim.TryPlayerAction("h000", out var built), built);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepTicks(sim, 525);

        var playerUnit = sim.Units.First(unit => unit.IsAlive && unit.Owner == FactionId.Player);
        var enemyUnit = sim.Units.First(unit => unit.IsAlive && unit.Owner == FactionId.Enemy);
        var damageBefore = sim.GetProductionOutgoingDamageMultiplier(playerUnit.InstanceId);
        var attackCooldownBefore = sim.GetProductionAttackCooldownTicks(playerUnit.InstanceId, 10.0);
        var armorFactorBefore = sim.GetProductionArmorFactor(enemyUnit.InstanceId);

        Assert.True(sim.TryPlayerBuyPassiveItem("I003", out _));
        Assert.Equal(damageBefore * 1.33, sim.GetProductionOutgoingDamageMultiplier(playerUnit.InstanceId), 6);
        Assert.True(sim.TryPlayerBuyPassiveItem("I00A", out _));
        // 10 seconds is 250 ticks at 25 Hz; +30% haste gives round(250 / 1.3) = 192.
        Assert.Equal(192, sim.GetProductionAttackCooldownTicks(playerUnit.InstanceId, 10.0));
        Assert.Equal(250, attackCooldownBefore);
        Assert.True(sim.TryPlayerBuyPassiveItem("I00G", out _));
        Assert.True(sim.GetProductionArmorFactor(enemyUnit.InstanceId) > armorFactorBefore);
        var armoredFactorAfterBloodMoon = sim.GetProductionArmorFactor(enemyUnit.InstanceId);

        Assert.True(sim.TryPlayerBuyPassiveItem("I00E", out var synthesized), synthesized);
        Assert.Contains("合作力量", synthesized);
        Assert.True(sim.Player.HasPassiveItem("I00I"));
        Assert.True(sim.Player.HasPassiveItem("I00J"));
        Assert.True(sim.Player.HasLightningJadeItem);
        Assert.False(sim.Player.HasLightningBallItem);
        Assert.False(sim.Player.HasPassiveItem("I003"));
        Assert.Equal(damageBefore * 1.33, sim.GetProductionOutgoingDamageMultiplier(playerUnit.InstanceId), 6);
        Assert.Equal(192, sim.GetProductionAttackCooldownTicks(playerUnit.InstanceId, 10.0));
        Assert.Equal(armoredFactorAfterBloodMoon, sim.GetProductionArmorFactor(enemyUnit.InstanceId));
        var goldAfterSynthesis = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningJade(out var orbCast), orbCast);
        Assert.Equal(0, sim.Player.LightningBallPurchases);
        Assert.Equal(0, sim.Player.LightningJadePurchases);
        Assert.Equal(1, sim.Player.LightningJadeUses);
        Assert.True(sim.Player.Gold >= goldAfterSynthesis);
        Assert.Equal(60 * SimConstants.TicksPerSecond, sim.Player.LightningJadeCooldownTicksRemaining);
        Assert.Equal(0, sim.Player.LightningCooldownTicksRemaining);

        var casterSim = new BattleSimulation(Rich(), seed: 5, enableAi: false);
        SimHarness.StepTicks(casterSim, 750);
        Assert.True(casterSim.TryPlayerAction("h037", out var builtCaster), builtCaster);
        SimHarness.StepTicks(casterSim, 750);
        var caster = casterSim.Units.First(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.MaxMana > 0);
        var regenBefore = casterSim.GetProductionManaRegenRate(caster.InstanceId);
        Assert.True(casterSim.TryPlayerBuyPassiveItem("I00E", out _));
        Assert.Equal(regenBefore, casterSim.GetProductionManaRegenRate(caster.InstanceId), 6);

        var moveSim = new BattleSimulation(Rich(), seed: 5, enableAi: false);
        SimHarness.StepTicks(moveSim, 475);
        Assert.True(moveSim.TryPlayerAction("h000", out var builtMover), builtMover);
        SimHarness.StepTicks(moveSim, 275);
        var mover = moveSim.Units.First(unit => unit.IsAlive && unit.Owner == FactionId.Player);
        for (var tick = 0; tick < 100 && mover.IsSpawnProtected; tick++)
        {
            moveSim.Step();
        }
        Assert.False(mover.IsSpawnProtected);
        var x0 = mover.X;
        moveSim.Step();
        var normalStep = mover.X - x0;
        Assert.True(normalStep > 0);
        Assert.True(moveSim.TryPlayerBuyPassiveItem("I00A", out _));
        x0 = mover.X;
        moveSim.Step();
        var hornStep = mover.X - x0;
        Assert.InRange(hornStep, normalStep * 1.15 - 1e-6, normalStep * 1.15 + 1e-6);
    }

    [Fact]
    public void I006AndI00J_HaveIndependentCooldownsAndEachCanBeBoughtOnceFor550()
    {
        var data = Rich();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 14, enableAi: true);
        for (var tick = 0; tick < 4000 &&
                            (!sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy) ||
                             sim.GetShopStock("I006") is not { Count: > 0 } ||
                             sim.GetShopStock("I00J") is not { Count: > 0 }); tick++)
        {
            sim.Step();
        }

        Assert.True(sim.TryPlayerUseLightningBall(out var ball), ball);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.Equal(0, sim.Player.LightningJadePurchases);
        Assert.Equal(60 * SimConstants.TicksPerSecond, sim.Player.LightningCooldownTicksRemaining);
        Assert.Equal(0, sim.Player.LightningJadeCooldownTicksRemaining);
        Assert.False(sim.TryPlayerUseLightningBall(out _));
        for (var tick = 0; tick < 1000 &&
                            !sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy); tick++)
        {
            sim.Step();
        }

        // I00J is also directly purchasable for 550; its ANef cooldown is
        // independent from I006's AOcl even though both use ability A02H.
        Assert.True(sim.TryPlayerUseLightningJade(out var jade), jade);
        Assert.Equal(1, sim.Player.LightningJadePurchases);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.Equal(60 * SimConstants.TicksPerSecond, sim.Player.LightningJadeCooldownTicksRemaining);
        Assert.False(sim.TryPlayerUseLightningJade(out _));

        SimHarness.StepTicks(sim, 60 * SimConstants.TicksPerSecond);
        Assert.Equal(0, sim.Player.LightningCooldownTicksRemaining);
        Assert.Equal(0, sim.Player.LightningJadeCooldownTicksRemaining);
        Assert.True(sim.TryPlayerUseLightningBall(out var ballAgain), ballAgain);
        Assert.True(sim.TryPlayerUseLightningJade(out var jadeAgain), jadeAgain);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.Equal(1, sim.Player.LightningJadePurchases);
        Assert.Equal(2, sim.Player.LightningBallUses);
        Assert.Equal(2, sim.Player.LightningJadeUses);
    }

    [Fact]
    public void OwnedOrb_ReusesFreeAtZeroGold_WithoutShopStockOrCharge()
    {
        var data = Rich(1000, 0);
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000, InvulnerableSeconds = 0 },
        });
        var sim = new BattleSimulation(data, seed: 14, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        for (var tick = 0; tick < 2000 &&
                            (sim.Tick < 750 ||
                             !sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy)); tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Tick >= 750);
        Assert.Contains(sim.Units, unit => unit.IsAlive && unit.Owner == FactionId.Enemy);
        Assert.True(sim.GetShopStock("I006") is { Count: > 0 });
        Assert.Equal(new ShopPrice(550, 0), sim.GetShopPrice("I006"));
        Assert.True(sim.TryPlayerUseLightningBall(out var first), first);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.True(sim.Player.HasLightningBallItem);
        sim.Player.Gold = 0;
        sim.Player.Lumber = 0;

        SimHarness.StepTicks(sim, 60 * SimConstants.TicksPerSecond);
        Assert.Equal(0, sim.Player.LightningCooldownTicksRemaining);
        Assert.Contains(sim.Units, unit => unit.IsAlive && unit.Owner == FactionId.Enemy);
        Assert.True(sim.GetShopStock("I006") is { Count: 0 });
        var goldBeforeReuse = sim.Player.Gold;
        var lumberBeforeReuse = sim.Player.Lumber;
        var bountyBeforeReuse = sim.Player.BountyGoldEarned;
        Assert.True(goldBeforeReuse < 550);
        Assert.True(sim.TryPlayerUseLightningBall(out var second), second);
        Assert.Contains("免费", second);
        Assert.Equal(1, sim.Player.LightningBallPurchases);
        Assert.Equal(2, sim.Player.LightningBallUses);
        // The strike kills the only target; the only gold change allowed is its kill bounty,
        // never a second 550-gold charge for reusing an owned orb.
        Assert.Equal(goldBeforeReuse + (sim.Player.BountyGoldEarned - bountyBeforeReuse), sim.Player.Gold);
        Assert.Equal(lumberBeforeReuse, sim.Player.Lumber);
    }

    [Fact]
    public void TimedAttackItems_RespectRestockAndUse29SecondsAdditiveBonus()
    {
        // 3000 ticks (120s) pays 24 x +5 = 120 gold at the 5-second cadence,
        // leaving 319: one short of I008's 320-gold price after its 120s first sale.
        var poor = new BattleSimulation(Rich(199, 0), seed: 2, enableAi: false);
        SimHarness.StepTicks(poor, 3000);
        Assert.True(poor.GetShopStock("I008") is { Count: > 0 });
        var poorDoubleOk = poor.TryPlayerBuyTimedAttackItem("I008", out var poorDoubleMessage);
        Assert.False(poorDoubleOk);
        Assert.Contains("320金", poorDoubleMessage);
        Assert.Equal(319, poor.Player.Gold);

        // Step to 600s so I007 is actually stocked; 199 + 120 x +5 = 799,
        // still far short of its 1400-gold price.
        SimHarness.StepTicks(poor, 12000);
        Assert.True(poor.GetShopStock("I007") is { Count: > 0 });
        var poorQuadOk = poor.TryPlayerBuyTimedAttackItem("I007", out var poorQuadMessage);
        Assert.False(poorQuadOk);
        Assert.Contains("1400金", poorQuadMessage);
        Assert.False(poor.TryPlayerBuyTimedAttackItem("I999", out _));
        Assert.Equal(799, poor.Player.Gold);

        var sim = new BattleSimulation(Rich(), seed: 2, enableAi: false);
        SimHarness.StepTicks(sim, 15000);
        Assert.True(sim.TryPlayerAction("h000", out var built), built);
        SimHarness.StepTicks(sim, 275);
        var fighter = Assert.Single(sim.Units);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        var baseline = sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId);
        var gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyTimedAttackItem("I008", out var doubleMsg), doubleMsg);
        Assert.Equal(gold - BattleSimulation.DoubleAttackGoldCost, sim.Player.Gold);
        Assert.Equal(sim.Tick + 29 * SimConstants.TicksPerSecond, sim.Player.DoubleAttackExpiresAtTick);
        Assert.Equal(baseline * 2.0, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);

        var oldExpiry = sim.Player.DoubleAttackExpiresAtTick;
        SimHarness.StepTicks(sim, 1499);
        Assert.False(sim.TryPlayerBuyTimedAttackItem("I008", out _));
        Assert.Equal(baseline, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);
        sim.Step();
        gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyTimedAttackItem("I008", out _));
        Assert.Equal(gold - BattleSimulation.DoubleAttackGoldCost, sim.Player.Gold);
        Assert.True(sim.Player.DoubleAttackExpiresAtTick > oldExpiry);
        Assert.Equal(2, sim.Player.DoubleAttackItemUses);
        Assert.Equal(baseline * 2.0, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);

        gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyTimedAttackItem("I007", out _));
        Assert.Equal(gold - 1400, sim.Player.Gold);
        Assert.Equal(1, sim.Player.QuadAttackItemUses);
        Assert.Equal(baseline * 5.0, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);
        Assert.True(sim.TryPlayerBuyPassiveItem("I003", out _));
        Assert.Equal(baseline * 5.33, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);

        // Active at tick < expiry, expired when Tick reaches the two end ticks.
        SimHarness.StepTicks(sim, 29 * SimConstants.TicksPerSecond - 1);
        Assert.True(sim.Player.DoubleAttackExpiresAtTick > sim.Tick);
        SimHarness.StepTicks(sim, 1);
        Assert.Equal(sim.Tick, sim.Player.DoubleAttackExpiresAtTick);
        Assert.Equal(sim.Tick, sim.Player.QuadAttackExpiresAtTick);
        Assert.Equal(baseline * 1.33, sim.GetProductionOutgoingDamageMultiplier(fighter.InstanceId), 6);
    }

    [Fact]
    public void I009RepairSong_IsStackableCharges500AndActuallyHealsDamagedFriendlyBuilding()
    {
        var sim = new BattleSimulation(Rich(), seed: 7, enableAi: false);
        SimHarness.StepTicks(sim, 750);
        var goldBefore = sim.Player.Gold;
        Assert.True(sim.TryPlayerPlaceItem("I009", 360, 300, out _));
        Assert.Equal(goldBefore - 500, sim.Player.Gold);
        Assert.False(sim.TryPlayerBuyRepairSong(out _));
        SimHarness.StepTicks(sim, 1500);
        goldBefore = sim.Player.Gold;
        Assert.True(sim.TryPlayerPlaceItem("I009", 360, 300, out _));
        Assert.Equal(goldBefore - 500, sim.Player.Gold);
        Assert.Equal(2, sim.Player.RepairSongStacks);
        Assert.True(sim.TryPlayerAction("h010", out var built), built);
        SimHarness.StepTicks(sim, 60);
        var target = sim.Player.Slots[0]!;
        Assert.Equal("h010", target.Definition.Id);
        Assert.False(target.IsUnderConstruction);

        // Normal units no longer target buildings. Stage the damaged state
        // through the same core building-damage path used by non-unit effects
        // (nuclear strikes) so this test measures pure repair-song healing.
        SimHarness.DamageProductionBuilding(sim, target, target.MaxHp * 0.3, FactionId.Enemy);
        Assert.True(target.Hp < target.MaxHp * 0.8,
            $"hp={target.Hp}/{target.MaxHp} tick={sim.Tick} outcome={sim.Outcome} " +
            $"destroyed={target.IsDestroyed} underConstruction={target.IsUnderConstruction}");
        var hpBefore = target.Hp;
        sim.Step();
        var expectedHeal = (0.5 + 2 * 3.5) * SimConstants.SecondsPerTick;
        Assert.Equal(Math.Min(target.MaxHp, hpBefore + expectedHeal), target.Hp, 5);

        // 750 ticks (30s) pays 6 x +5 = 30 gold at the 5-second cadence, leaving
        // 499: one short of the 500-gold repair song after its 30s first sale.
        var poor = new BattleSimulation(Rich(469, 0), seed: 7, enableAi: false);
        SimHarness.StepTicks(poor, 750);
        Assert.True(poor.GetShopStock("I009") is { Count: > 0 });
        var poorRepairOk = poor.TryPlayerBuyRepairSong(out var poorRepairMessage);
        Assert.False(poorRepairOk);
        Assert.Contains("需要 500 金", poorRepairMessage);
        Assert.Equal(0, poor.Player.RepairSongStacks);
        Assert.Equal(499, poor.Player.Gold);
    }

    [Fact]
    public void ExplosiveStaves_ChargeGoldAndLumber_AndFollowSynthesisChain()
    {
        var sim = new BattleSimulation(Rich(10000, 10000), seed: 3, enableAi: false);
        SimHarness.StepTicks(sim, 750);
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        Assert.True(sim.TryPlayerBuyExplosiveStaff("I001", out _));
        Assert.Equal((1, 0, 0), (sim.Player.ExplosiveStaffI001Count, sim.Player.ExplosiveStaffI002Count,
            sim.Player.ExplosiveStaffI00HCount));
        Assert.Equal(gold - 150, sim.Player.Gold);
        Assert.Equal(lumber - 200, sim.Player.Lumber);

        SimHarness.StepTicks(sim, 2250);
        gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyExplosiveStaff("I001", out var twoLow));
        Assert.Contains("强效爆破法杖", twoLow);
        Assert.Equal((0, 1, 0), (sim.Player.ExplosiveStaffI001Count, sim.Player.ExplosiveStaffI002Count,
            sim.Player.ExplosiveStaffI00HCount));
        Assert.Equal(gold - 150, sim.Player.Gold);
        Assert.Equal(lumber - 400, sim.Player.Lumber);

        SimHarness.StepTicks(sim, 2250);
        gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyExplosiveStaff("I001", out var midPlusLow));
        Assert.Equal(gold - 150, sim.Player.Gold);
        Assert.Contains("至尊爆破法杖", midPlusLow);
        Assert.Equal((0, 0, 1), (sim.Player.ExplosiveStaffI001Count, sim.Player.ExplosiveStaffI002Count,
            sim.Player.ExplosiveStaffI00HCount));

        // A held I00H plus a newly bought I001 are legal; a later I002
        // consumes that pair into another I00H under the same synthesis rules.
        SimHarness.StepTicks(sim, 2250);
        gold = sim.Player.Gold;
        Assert.True(sim.TryPlayerBuyExplosiveStaff("I001", out _));
        Assert.Equal((1, 0, 1), (sim.Player.ExplosiveStaffI001Count, sim.Player.ExplosiveStaffI002Count,
            sim.Player.ExplosiveStaffI00HCount));
        Assert.True(sim.TryPlayerBuyExplosiveStaff("I002", out var secondHigh));
        Assert.Contains("至尊爆破法杖", secondHigh);
        Assert.Equal((0, 0, 2), (sim.Player.ExplosiveStaffI001Count, sim.Player.ExplosiveStaffI002Count,
            sim.Player.ExplosiveStaffI00HCount));
        Assert.Equal(gold - 450, sim.Player.Gold);
        Assert.Equal(lumber - 1400, sim.Player.Lumber);
        Assert.False(sim.TryPlayerBuyExplosiveStaff("I00H", out _));

        // 750 ticks (30s) pays 6 x +5 = 30 gold at the 5-second cadence and
        // unlocks I001's 30s first sale, so both failures below are price gates.
        var poorGold = new BattleSimulation(Rich(119, 10000), seed: 3, enableAi: false);
        SimHarness.StepTicks(poorGold, 750);
        Assert.True(poorGold.GetShopStock("I001") is { Count: > 0 });
        var poorGoldOk = poorGold.TryPlayerBuyExplosiveStaff("I001", out var poorGoldMessage);
        Assert.False(poorGoldOk);
        Assert.Contains("需要 150 金", poorGoldMessage);
        Assert.Equal(149, poorGold.Player.Gold);
        var poorLumber = new BattleSimulation(Rich(9970, 199), seed: 3, enableAi: false);
        SimHarness.StepTicks(poorLumber, 750);
        Assert.True(poorLumber.GetShopStock("I001") is { Count: > 0 });
        var poorLumberOk = poorLumber.TryPlayerBuyExplosiveStaff("I001", out var poorLumberMessage);
        Assert.False(poorLumberOk);
        Assert.Contains("需要 150 金", poorLumberMessage);
        Assert.Equal(10000, poorLumber.Player.Gold);
        Assert.Equal(199, poorLumber.Player.Lumber);
    }

    [Fact]
    public void ExplosiveStaffI001_AffordabilityBoundaries_At150GoldAnd200Lumber()
    {
        Assert.Equal(new ShopPrice(150, 200), new BattleSimulation(Rich(), seed: 1, enableAi: false).GetShopPrice("I001"));
        var cases = new[]
        {
            (StartGold: 119, StartLumber: 200, Gold: 149, Lumber: 200, CanBuy: false),
            (StartGold: 120, StartLumber: 199, Gold: 150, Lumber: 199, CanBuy: false),
            (StartGold: 120, StartLumber: 200, Gold: 150, Lumber: 200, CanBuy: true),
        };
        foreach (var item in cases)
        {
            var sim = new BattleSimulation(Rich(item.StartGold, item.StartLumber), seed: 3, enableAi: false);
            SimHarness.StepTicks(sim, 750);
            Assert.True(sim.GetShopStock("I001") is { Count: > 0 });
            Assert.Equal(item.Gold, sim.Player.Gold);
            Assert.Equal(item.Lumber, sim.Player.Lumber);
            var ok = sim.TryPlayerBuyExplosiveStaff("I001", out var message);
            Assert.Equal(item.CanBuy, ok);
            if (item.CanBuy)
            {
                Assert.Equal(1, sim.Player.ExplosiveStaffI001Count);
                Assert.Equal(0, sim.Player.Gold);
                Assert.Equal(0, sim.Player.Lumber);
                Assert.True(sim.GetShopStock("I001") is { Count: 0 });
            }
            else
            {
                Assert.Equal("需要 150 金、200 木。", message);
                Assert.Equal(item.Gold, sim.Player.Gold);
                Assert.Equal(item.Lumber, sim.Player.Lumber);
                Assert.Equal(0, sim.Player.ExplosiveStaffI001Count);
                Assert.True(sim.GetShopStock("I001") is { Count: > 0 });
            }
        }
    }

    [Theory]
    [InlineData("I001", 60, 25)]
    [InlineData("I002", 140, 25)]
    [InlineData("I00H", 200, 20)]
    public void StaffFiresAtNearestEnemyInRange_AtItsOwnInterval(string id, int damage, int period)
    {
        var sim = new BattleSimulation(Rich(), seed: 9, enableAi: false);
        SimHarness.StepTicks(sim, 3750);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepTicks(sim, 525);
        var inside = sim.Units[0];
        var outside = sim.Units[1];
        inside.X = 1549;
        outside.X = 1551;
        inside.Y = outside.Y = 300;
        inside.StunTicksRemaining = outside.StunTicksRemaining = 100;

        if (id == "I00H")
        {
            Assert.True(sim.TryPlayerPlaceItem("I001", 200, 300, out _));
        }
        Assert.True(sim.TryPlayerPlaceItem(id == "I001" ? "I001" : "I002", 800, 300, out _));
        Assert.Equal(id, Assert.Single(sim.Player.PlacedItems).Id);
        Assert.Equal(damage * 25.0 / period, sim.GetExplosiveStaffDamagePerSecond(FactionId.Player));
        var travelTicks = id == "I001" ? 18 : 9;
        SimHarness.StepTicks(sim, travelTicks - 1);
        Assert.Equal(inside.InstanceId, Assert.Single(sim.Projectiles).TargetInstanceId);
        Assert.Equal(inside.MaxHp, inside.Hp);
        sim.Step();
        Assert.Equal(damage, inside.MaxHp - inside.Hp);
        inside.Hp = inside.MaxHp;
        SimHarness.StepTicks(sim, period - 1);
        Assert.Equal(inside.MaxHp, inside.Hp);
        sim.Step();
        Assert.Equal(damage, inside.MaxHp - inside.Hp);
        Assert.Equal(outside.MaxHp, outside.Hp);
        Assert.All(sim.Enemy.Slots.OfType<BuildingState>(), building => Assert.Equal(building.MaxHp, building.Hp));
    }

    [Fact]
    public void StaffArmor_FollowsSynthesizedLocationAndUsesStrongestNearbyTier()
    {
        var sim = new BattleSimulation(Rich(), seed: 4, enableAi: false);
        SimHarness.StepTicks(sim, 750);
        Assert.True(sim.TryPlayerPlaceItem("I001", 100, 300, out _));
        Assert.Equal(2, sim.GetExplosiveStaffArmorBonus(FactionId.Player, 599, 300));
        Assert.Equal(0, sim.GetExplosiveStaffArmorBonus(FactionId.Player, 601, 300));
        SimHarness.StepTicks(sim, 2250);
        Assert.True(sim.TryPlayerPlaceItem("I001", 800, 300, out _));
        Assert.Equal(0, sim.GetExplosiveStaffArmorBonus(FactionId.Player, 100, 300));
        Assert.Equal(3, sim.GetExplosiveStaffArmorBonus(FactionId.Player, 800, 300));
        SimHarness.StepTicks(sim, 2250);
        Assert.True(sim.TryPlayerPlaceItem("I001", 800, 300, out _));
        SimHarness.StepTicks(sim, 2250);
        Assert.True(sim.TryPlayerPlaceItem("I001", 800, 300, out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 275);
        var unit = Assert.Single(sim.Units);
        unit.X = 1299;
        unit.Y = 300;
        Assert.Equal(4, sim.GetProductionArmorBonus(unit.InstanceId));
        Assert.Equal(ArmorFormula.DamageFactor(unit.Definition.Armor + 4), sim.GetProductionArmorFactor(unit.InstanceId), 6);
        Assert.True(sim.TryPlayerPlaceItem("I002", 800, 300, out _));
        Assert.Equal(2, sim.Player.ExplosiveStaffI00HCount);
        Assert.Equal(500, sim.GetExplosiveStaffDamagePerSecond(FactionId.Player));
        Assert.Equal(4, sim.GetProductionArmorBonus(unit.InstanceId));
        unit.X = 1301;
        Assert.Equal(0, sim.GetProductionArmorBonus(unit.InstanceId));
    }
}
