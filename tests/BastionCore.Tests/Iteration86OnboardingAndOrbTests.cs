using System.Reflection;
using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.7 tests: owned orb quick buttons (outside _toolCells, shown only when
/// owned, free recast with live CD), onboarding AirCounter graduation & legacy
/// mask=23 compatibility (immutable bit masks), AI bridge claim not swallowing the
/// mid-lane lesson, siege alerts not blanking the whole guide, and clean status line.
/// </summary>
public sealed class Iteration86OnboardingAndOrbTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
    private static string RepoRoot => Directory.GetParent(TestData.DirectoryPath)!.FullName;

    private static string ReadSource(string relativePath) =>
        File.ReadAllText(Path.Combine(RepoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void Onboarding_BitMaskLayoutIsImmutable()
    {
        Assert.Equal(1, OnboardingGuideState.BuildFirstBit);
        Assert.Equal(2, OnboardingGuideState.FirstTrainingBit);
        Assert.Equal(4, OnboardingGuideState.MidLaneBit);
        Assert.Equal(8, OnboardingGuideState.AirCounterBit);
        Assert.Equal(16, OnboardingGuideState.FirstUpgradeBit);
        Assert.Equal(31, OnboardingGuideState.AllStepsMask);
        Assert.Equal(23, OnboardingGuideState.BuildFirstBit | OnboardingGuideState.FirstTrainingBit |
                         OnboardingGuideState.MidLaneBit | OnboardingGuideState.FirstUpgradeBit);

        var src = ReadSource("src/CastleGame/OnboardingGuideLogic.cs");
        foreach (var literal in new[]
                 {
                     "BuildFirstBit = 1;", "FirstTrainingBit = 2;", "MidLaneBit = 4;",
                     "AirCounterBit = 8;", "FirstUpgradeBit = 16;",
                 })
        {
            Assert.Contains(literal, src);
        }

        var store = ReadSource("src/CastleGame/PlayerProfileStore.cs");
        Assert.Contains("\"onboarding_completed_mask\"", store);
    }

    [Fact]
    public void Onboarding_LegacyMask23GraduatesImmediatelyWhenNoUnanswerableThreat()
    {
        var sim = NewHumanSim();
        var guide = new OnboardingGuideState(completedMask: 23);
        var open = new GuideFrameContext(false, false, false);

        var tip = guide.Evaluate(sim, open, i => i.ToString());
        Assert.Null(tip);
        Assert.True(guide.Done);
        Assert.Equal(OnboardingGuideState.AllStepsMask, guide.CompletedMask);
    }

    [Fact]
    public void Onboarding_LegacyMask23WithAirThreatShowsLessonThenCompletesWithCounter()
    {
        var sim = NewHumanSim();
        AddCompletedProducer(sim, 0);
        var footmanId = Production.GetBuilding("h000").SpawnUnitId!;
        var hawkUnitId = Production.GetBuilding("h05J").SpawnUnitId!;
        InjectUnit(sim, FactionId.Player, footmanId, 900, 8101, stun: true);
        InjectUnit(sim, FactionId.Enemy, hawkUnitId, 1300, 8102, stun: true);

        var guide = new OnboardingGuideState(completedMask: 23);
        var open = new GuideFrameContext(false, false, false);
        var tip = guide.Evaluate(sim, open, i => i.ToString());

        Assert.NotNull(tip);
        Assert.Equal(OnboardingStep.AirCounter, tip!.Step);
        Assert.False(guide.Done);

        // Field an anti-air unit -> graduates and reaches full Done.
        var rifleId = Production.GetBuilding("h003").SpawnUnitId!;
        Assert.NotNull(CombatTargeting.FirstAttackAgainstType(Production.GetUnit(rifleId), "air"));
        InjectUnit(sim, FactionId.Player, rifleId, 910, 8103, stun: true);
        var after = guide.Evaluate(sim, open, i => i.ToString());
        Assert.Null(after);
        Assert.True(guide.Done);
        Assert.Equal(31, guide.CompletedMask);
    }

    [Fact]
    public void Onboarding_AirCounterShownButUnpurchasedAutoGraduatesAfterReadWindow()
    {
        var sim = NewHumanSim();
        AddCompletedProducer(sim, 0);
        var footmanId = Production.GetBuilding("h000").SpawnUnitId!;
        var hawkUnitId = Production.GetBuilding("h05J").SpawnUnitId!;
        InjectUnit(sim, FactionId.Player, footmanId, 900, 8201, stun: true);
        InjectUnit(sim, FactionId.Enemy, hawkUnitId, 1300, 8202, stun: true);

        var guide = new OnboardingGuideState(completedMask: 23);
        var open = new GuideFrameContext(false, false, false);
        var first = guide.Evaluate(sim, open, i => i.ToString());
        Assert.Equal(OnboardingStep.AirCounter, first?.Step);
        Assert.False(guide.Done);

        // Advance +10 ticks per call (AccumulateVisibleTicks accepts delta <= 25).
        // After 200 ticks (8s) it must still be teaching (not prematurely dismissed).
        for (var i = 0; i < 20; i++)
        {
            SetTick(sim, sim.Tick + 10);
            guide.Evaluate(sim, open, i2 => i2.ToString());
        }

        Assert.False(guide.Done);
        Assert.Equal(OnboardingStep.AirCounter, guide.CurrentStep);

        // Keep advancing without buying anything: 20s read completion must graduate it.
        for (var i = 0; i < 40 && !guide.Done; i++)
        {
            SetTick(sim, sim.Tick + 10);
            guide.Evaluate(sim, open, i2 => i2.ToString());
        }

        Assert.True(guide.Done);
        Assert.Equal(OnboardingGuideState.AllStepsMask, guide.CompletedMask);
    }

    [Fact]
    public void Onboarding_AiBridgeOwnershipDoesNotSwallowMidLaneLesson()
    {
        var sim = NewHumanSim();
        var guide = new OnboardingGuideState(completedMask: OnboardingGuideState.BuildFirstBit | OnboardingGuideState.FirstTrainingBit);
        var open = new GuideFrameContext(false, false, false);

        // AI owns the bridge.
        var laneOwners = (FactionId?[])typeof(BattleSimulation)
            .GetField("_laneOwners", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        laneOwners[0] = FactionId.Enemy;

        // Player ground unit near the bridge band so the lesson trigger condition holds.
        var footmanId = Production.GetBuilding("h000").SpawnUnitId!;
        var midX = (sim.LaneClaimLeft + sim.LaneClaimRight) * 0.5;
        InjectUnit(sim, FactionId.Player, footmanId, midX, 8301, stun: true);

        var tip = guide.Evaluate(sim, open, i => i.ToString());
        Assert.NotNull(tip);
        Assert.Equal(OnboardingStep.ApproachMidLane, tip!.Step);
        Assert.Contains("敌方", tip.Text);
        Assert.Contains("夺回", tip.Text);
        // AI ownership alone must NOT mark the player's lesson bit complete on frame 1.
        Assert.Equal(0, guide.CompletedMask & OnboardingGuideState.MidLaneBit);
        Assert.False(guide.Done);

        // Still on AI ownership: after 10s of accumulated reading it graduates by read time.
        for (var i = 0; i < 30; i++)
        {
            SetTick(sim, sim.Tick + 10);
            guide.Evaluate(sim, open, i2 => i2.ToString());
        }

        Assert.True((guide.CompletedMask & OnboardingGuideState.MidLaneBit) != 0);
    }

    [Fact]
    public void Onboarding_SiegeAlertOnlyHoldsMidLaneStep_NotWholeGuide_AndChecksRightAttackerSide()
    {
        var sim = NewHumanSim();
        var guide = new OnboardingGuideState();
        var open = new GuideFrameContext(false, false, false);

        // Our own units bombarding the AI castle must NOT trigger our base-siege state.
        InjectUnit(sim, FactionId.Player, "hfoo", 1500, 8401, stun: true).IsBombardingCastle = true;
        Assert.False(OnboardingGuideState.IsPlayerCastleUnderSiege(sim));

        // Now actual ENEMY units bombard our castle while our castle HP is still healthy.
        InjectUnit(sim, FactionId.Enemy, "hfoo", 500, 8402, stun: true).IsBombardingCastle = true;
        Assert.True(OnboardingGuideState.IsPlayerCastleUnderSiege(sim));
        Assert.False(OnboardingGuideState.IsMainBaseAlertActive(sim, sim.ElapsedSeconds - 0.2));

        // Build GuideFrameContext exactly like Main.UpdateOnboardingHud does (from live sim state).
        GuideFrameContext LiveFrame() => new(
            OnboardingGuideState.IsMainBaseAlertActive(sim, sim.ElapsedSeconds - 0.2), false, false);

        // Guide still teaches first production instead of being completely blanked out.
        var tip = guide.Evaluate(sim, LiveFrame(), i => i.ToString());
        Assert.NotNull(tip);
        Assert.Equal(OnboardingStep.BuildFirstProduction, tip!.Step);

        // Also verify mid-lane (leave base) step alone is held during siege once earlier steps are done.
        var midGuide = new OnboardingGuideState(completedMask: OnboardingGuideState.BuildFirstBit | OnboardingGuideState.FirstTrainingBit);
        var laneOwners = (FactionId?[])typeof(BattleSimulation)
            .GetField("_laneOwners", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        laneOwners[0] = FactionId.Enemy;
        var footmanId = Production.GetBuilding("h000").SpawnUnitId!;
        InjectUnit(sim, FactionId.Player, footmanId, (sim.LaneClaimLeft + sim.LaneClaimRight) * 0.5, 8403, stun: true);
        var duringSiege = midGuide.Evaluate(sim, LiveFrame(), i => i.ToString());
        Assert.NotEqual(OnboardingStep.ApproachMidLane, duringSiege?.Step);
        Assert.Equal(0, midGuide.CompletedMask & OnboardingGuideState.MidLaneBit);

        // Critical HP (<35%) still suppresses fullscreen guide for survival focus.
        sim.Player.CastleHp = sim.Player.CastleMaxHp * 0.30;
        Assert.True(OnboardingGuideState.IsMainBaseAlertActive(sim, -100));
        Assert.Null(guide.Evaluate(sim, LiveFrame(), i => i.ToString()));
    }

    [Fact]
    public void OrbCore_FirstBuyCostsGoldThenRecastIsFreeAndOrbsAreIndependent()
    {
        var human = Production.GetRaceSlice("人類") with { StartingGold = 5000 };
        var sim = new BattleSimulation(Production.WithSlice(human), seed: 8607, enableAi: false,
            enableTechMode: false, enableNuclearMode: false, playerRace: "人類", enemyRace: "人類");

        var enemyA = InjectUnit(sim, FactionId.Enemy, "hfoo", 1200, 8501, stun: true, maxHp: 1_000_000);
        var enemyB = InjectUnit(sim, FactionId.Enemy, "hfoo", 1240, 8502, stun: true, maxHp: 1_000_000);

        // I006 / I00J first enter shop stock at their configured first-sale time (30s).
        var firstSaleSeconds = Math.Max(sim.GetShopFirstSaleSeconds("I006"), sim.GetShopFirstSaleSeconds("I00J"));
        SimHarness.StepTicks(sim, (firstSaleSeconds + 1) * 25);
        Assert.True(enemyA.IsAlive && enemyB.IsAlive);

        var goldBeforeBuy = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningBall(out _));
        Assert.Equal(goldBeforeBuy - BattleSimulation.LightningBallGoldCost, sim.Player.Gold);
        Assert.True(sim.Player.HasLightningBallItem);
        Assert.True(sim.Player.LightningCooldownTicksRemaining > 0);
        Assert.Equal(0, sim.Player.LightningJadeCooldownTicksRemaining);

        // Cooldown blocks immediate recast and takes no extra gold.
        Assert.False(sim.TryPlayerUseLightningBall(out _));

        // Reset lightning-ball cooldown only; jade cooldown untouched.
        SetIntProperty(sim.Player, "LightningCooldownTicksRemaining", 0);
        var goldBeforeRecast = sim.Player.Gold;
        var hpBeforeRecast = enemyA.Hp + enemyB.Hp;
        Assert.True(sim.TryPlayerUseLightningBall(out _));
        Assert.Equal(goldBeforeRecast, sim.Player.Gold); // free recast!
        Assert.True(sim.Player.LightningCooldownTicksRemaining > 0);
        Assert.True(enemyA.Hp + enemyB.Hp < hpBeforeRecast); // actually dealt damage

        // Jade orb still available independently and also free on its second cast.
        var goldBeforeJade = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningJade(out _));
        Assert.Equal(goldBeforeJade - BattleSimulation.LightningBallGoldCost, sim.Player.Gold);
        Assert.True(sim.Player.HasLightningJadeItem);
        Assert.True(sim.Player.LightningJadeCooldownTicksRemaining > 0);

        SetIntProperty(sim.Player, "LightningJadeCooldownTicksRemaining", 0);
        var goldBeforeJadeRecast = sim.Player.Gold;
        Assert.True(sim.TryPlayerUseLightningJade(out _));
        Assert.Equal(goldBeforeJadeRecast, sim.Player.Gold);
    }

    [Fact]
    public void OrbQuickButtons_MountedIndependentlyOutsideToolCellsAndTextShowsCd()
    {
        Assert.Contains("12.3s", MechanismTextLogic.OrbQuickButtonText("闪电球", 12.34, true));
        Assert.Contains("免费放", MechanismTextLogic.OrbQuickButtonText("闪电球", 0, true));
        Assert.Contains("无目标", MechanismTextLogic.OrbQuickButtonText("神奇法珠", 0, false));

        var tooltip = MechanismTextLogic.OrbQuickButtonTooltip("神奇法珠", 12.0);
        Assert.Contains("免费重放", tooltip);
        Assert.Contains($"{BattleSimulation.LightningBallDamage:0}", tooltip);
        Assert.Contains($"{BattleSimulation.LightningBallCooldownSeconds:0} 秒", tooltip);
        Assert.Contains("各自独立", tooltip);

        var main = ReadSource("src/CastleGame/Main.cs");
        Assert.Contains("_lightningButton = CreateButton(", main);
        Assert.Contains("_jadeButton = CreateButton(", main);
        Assert.Contains("_lightningButton.Pressed += OnLightningBallPressed;", main);
        Assert.Contains("_jadeButton.Pressed += OnLightningJadePressed;", main);
        Assert.Contains("_lightningButton.Visible = false;", main);
        Assert.Contains("_jadeButton.Visible = false;", main);
        Assert.DoesNotContain("_toolCells[_lightningButton]", main);
        Assert.DoesNotContain("_toolCells[_jadeButton]", main);
        Assert.DoesNotContain("CreateToolCellButton(\n            \"Lightning", main);

        var orbStart = main.IndexOf("private void UpdateOrbButton(", StringComparison.Ordinal);
        Assert.True(orbStart > 0);
        var orbEnd = main.IndexOf("\n    private ", orbStart + 30, StringComparison.Ordinal);
        var orbBody = main.Substring(orbStart, orbEnd - orbStart);
        Assert.Contains("button.Visible = owned;", orbBody);
        Assert.Contains("OrbQuickButtonText(", orbBody);
        Assert.DoesNotContain("_toolCells", orbBody);

        var view = ReadSource("src/CastleGame/BattleView.cs");
        Assert.DoesNotContain("不是卡住", view);
        Assert.Contains("UiLayout.ProductionToolX - 56f", view);
        Assert.Contains("GetProductionCastleAttackers(FactionId.Enemy)", view);
    }

    private static BattleSimulation NewHumanSim() =>
        new(Production, seed: 8607, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");

    private static void SetTick(BattleSimulation sim, long tick) =>
        typeof(BattleSimulation)
            .GetProperty("Tick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(sim, tick);

    private static void SetIntProperty(object target, string propertyName, int value) =>
        target.GetType()
            .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(target, value);

    private static void AddCompletedProducer(BattleSimulation sim, int slotIndex)
    {
        var bDef = Production.GetBuilding("h000");
        var building = new BuildingState(
            FactionId.Player,
            slotIndex,
            bDef,
            400,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            IsUnderConstruction = false,
        };
        sim.Player.SlotsMutable[slotIndex] = building;
    }

    private static UnitState InjectUnit(
        BattleSimulation sim,
        FactionId owner,
        string unitId,
        double x,
        long instanceId,
        bool stun,
        int maxHp = 1_000_000)
    {
        var copy = Production.GetUnit(unitId) with
        {
            MaxHp = maxHp,
            HpRegen = 0.0,
            MoveSpeed = stun ? 0 : Production.GetUnit(unitId).MoveSpeed,
        };
        var unit = new UnitState(
            instanceId,
            owner,
            copy,
            BattleLane.Single,
            x,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            SpawnProtectionTicksRemaining = 0,
        };
        if (stun)
        {
            unit.StunTicksRemaining = 100_000;
        }

        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Add(unit);
        return unit;
    }
}
