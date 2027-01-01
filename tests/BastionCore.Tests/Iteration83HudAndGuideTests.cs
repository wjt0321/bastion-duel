using System.Reflection;
using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 83 batch 83.1 pure HUD / counter-card / onboarding tests.
/// </summary>
public sealed class Iteration83HudAndGuideTests
{
    private static readonly GameData Production =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void CleanCycleText_RemovesOnlySpawnCadenceNumbersAndStaleTechSeconds()
    {
        var cleaned = HudMechanismText.CleanCycleText("建成后每20秒产出1名步兵；可升级。");
        Assert.DoesNotContain("20", cleaned);
        Assert.Contains("建成后定期产出1名步兵", cleaned);

        var naga = HudMechanismText.CleanCycleText("基础每 22 秒一次训练 2 只鱼人泰坦（科技限制开启时木耗降低且周期缩短至 15 秒）。");
        Assert.DoesNotContain("22", naga);
        Assert.DoesNotContain("15 秒", naga);
        Assert.Contains("周期按本局科技模式调整", naga);

        // Ability cooldowns on functional buildings must remain untouched.
        var cooldown = "完工后自动协防。每约1.5秒造成混乱伤害；每 4 秒 50% 概率清除负面。";
        Assert.Equal(cooldown, HudMechanismText.CleanCycleText(cooldown));

        Assert.Equal("8.52", HudMechanismText.FormatSecondsFromTicks(213));
        Assert.Equal("10", HudMechanismText.FormatSecondsFromTicks(250));

        var techOn = new BattleSimulation(Production, seed: 1, enableAi: false, enableTechMode: true);
        var techOff = new BattleSimulation(Production, seed: 1, enableAi: false, enableTechMode: false);
        var barracks = Production.GetBuilding("h000");
        Assert.Equal(213, techOn.GetEffectiveSpawnIntervalTicks(barracks, FactionId.Player));
        Assert.Equal(250, techOff.GetEffectiveSpawnIntervalTicks(barracks, FactionId.Player));
    }

    [Fact]
    public void LaneSnapshot_MapsOwnerContestFlagsAndSteadyPhrases()
    {
        var snapUnowned = MakeSnapshot(owner: null, pGround: false, eGround: false, tick: 100, flipTick: -1000, flipOwner: null);
        Assert.Equal(LaneFlagKind.EmptySocket, snapUnowned.FlagKind);
        Assert.Equal("中场无主 · 地面兵独占可得 +5%", snapUnowned.StatusPhrase);
        Assert.False(snapUnowned.ShowClashSymbol);

        var snapOwn = MakeSnapshot(FactionId.Player, pGround: true, eGround: false, 100, -1000, null);
        Assert.Equal("我方占领 · 周期金币 +5%", snapOwn.StatusPhrase);
        Assert.Equal(LaneFlagKind.PlayerTriangle, snapOwn.FlagKind);
        Assert.Contains("4.2s 后发钱", snapOwn.TopBarText);

        var snapContestedOwn = MakeSnapshot(FactionId.Player, pGround: true, eGround: true, 100, -1000, null);
        Assert.Equal("双方争夺 · 我方仍享 +5%", snapContestedOwn.StatusPhrase);
        Assert.True(snapContestedOwn.ShowClashSymbol);

        var snapContestedNone = MakeSnapshot(null, true, true, 100, -1000, null);
        Assert.Equal("双方争夺 · 暂无归属", snapContestedNone.StatusPhrase);

        var snapEnemyContested = MakeSnapshot(FactionId.Enemy, true, true, 100, -1000, null);
        Assert.Equal("双方争夺 · 敌方仍享 +5%", snapEnemyContested.StatusPhrase);

        var freshLoss = MakeSnapshot(FactionId.Enemy, false, true, 110, 110, FactionId.Enemy);
        Assert.Equal("中场失守 · 敌方金币 +5%", freshLoss.StatusPhrase);
        var settledLoss = MakeSnapshot(FactionId.Enemy, false, true, 126, 110, FactionId.Enemy);
        Assert.Equal("敌方占领 · 敌方金币 +5%", settledLoss.StatusPhrase);
        Assert.Equal(LaneFlagKind.EnemySwallowtail, settledLoss.FlagKind);

        var zeroDelta = MakeSnapshot(FactionId.Player, true, false, 200, -1000, null) with
        {
            LastPlayerLaneBonusGold = 0, HasPlayerSettlement = true, LastPlayerPayoutTick = 195, CurrentTick = 200,
        };
        Assert.Equal(string.Empty, zeroDelta.SettledDeltaSuffix);
        Assert.Contains("整数截断", zeroDelta.LastSettlementLine);

        var posDelta = zeroDelta with { LastPlayerLaneBonusGold = 2 };
        Assert.Equal(" · 本次中场 +2 金", posDelta.SettledDeltaSuffix);
    }

    [Fact]
    public void LaneSnapshotFromSim_StealthNeverTriggersClashButOwnershipFollowsCore()
    {
        var sim = CreateTechOffSim();
        // Player owns lane first with visible ground unit far left inside band.
        var leftUnit = InjectUnit(sim, FactionId.Player, UnitIdOfBuilding("h000"), sim.LaneClaimLeft + 20, stun: true);
        SimHarness.StepTicks(sim, 3);
        Assert.Equal(FactionId.Player, sim.GetLaneOwner());

        // Enemy stealthed ground unit inside band: no visible clash symbol, ownership stays with core.
        var hiddenEnemy = InjectUnit(sim, FactionId.Enemy, UnitIdOfBuilding("h000"), sim.LaneClaimRight - 20, stun: true);
        hiddenEnemy.IsStealthed = true;
        hiddenEnemy.StealthExpiresAtTick = 100_000;
        SimHarness.StepTicks(sim, 3);

        var snap = LaneStatusViewLogic.Create(sim);
        Assert.True(snap.PlayerVisibleGroundInBand);
        Assert.False(snap.EnemyVisibleGroundInBand);
        Assert.False(snap.ContestedVisible);
        Assert.False(snap.ShowClashSymbol);
        Assert.Equal(sim.GetLaneOwner(), snap.Owner);
        Assert.True(sim.Units.Contains(leftUnit) && sim.Units.Contains(hiddenEnemy));

        // Without detectors, stealthed enemy is invisible to faction; add detector near -> becomes visible.
        Assert.False(sim.IsUnitVisibleToFaction(FactionId.Player, hiddenEnemy));
        var detectorDef = Production.Units.Values.First(u => u.Abilities.Detection is not null);
        var detector = InjectUnitWithDef(sim, FactionId.Player, detectorDef, hiddenEnemy.X - 40, stun: true);
        Assert.True(sim.IsUnitVisibleToFaction(FactionId.Player, hiddenEnemy));
        detector.IsAlive = false;
        Assert.False(sim.IsUnitVisibleToFaction(FactionId.Player, hiddenEnemy));
    }

    [Fact]
    public void CounterCard_InfantryCannotHitBlackHawk_RiflemanOrPierceRecommended()
    {
        var sim = CreateTechOffSim();
        sim.Player.Gold = 20000;
        sim.Player.Lumber = 500;
        var airUnit = UnitFromBuilding("h05J"); // 黑鹰直升机工厂 -> air unit
        Assert.True(Production.GetUnit(airUnit).IsFlying);
        var hawk = InjectUnitWithDef(sim, FactionId.Enemy, Production.GetUnit(airUnit), 3200, stun: true);

        // Footman from barracks vs hawk -> 无法对空.
        var footman = Production.GetUnit(UnitIdOfBuilding("h000"));
        var footmanVsHawk = CounterAdviceLogic.DescribeCardUnitVsTarget(Production, footman, hawk);
        Assert.Equal("无法对空", footmanVsHawk);

        var lines = CounterAdviceLogic.BuildEnemyCounterLines(sim, hawk, i => i < 9 ? (i + 1).ToString() : "0");
        Assert.Contains("空中", lines[0]);
        Assert.Contains(CounterAdviceLogic.ArmorName(hawk.Definition.ArmorType), lines[0]);
        Assert.Contains(lines, l => l.StartsWith("我方") && l.Contains("无法对空"));
        var recLine = lines.First(l => l.StartsWith("可建"));
        Assert.Contains("↑ 有利", recLine);
        Assert.Contains("×1.75", recLine);
        Assert.Contains("敌方还击", string.Join("\n", lines));
        Assert.Equal(CounterAdviceLogic.FootnoteText, lines[^1]);
        AssertNoRawCodes(lines);
    }

    [Fact]
    public void CounterCard_DualWeaponUsesCurrentDomainAndGroundedState()
    {
        // Find a dual-domain unit with two distinct weapon types for ground vs air (e.g. Black Hawk).
        var dual = Production.Units.Values.FirstOrDefault(u =>
            u.Attacks.Count >= 2 &&
            u.Attacks.Any(a => a.Targets.Contains("air")) &&
            u.Attacks.Any(a => a.Targets.Contains("ground")));
        Assert.NotNull(dual);
        var airWeapon = CombatTargeting.FirstAttackAgainstType(dual!, "air")!;
        var groundWeapon = CombatTargeting.FirstAttackAgainstType(dual!, "ground")!;

        var sim = CreateTechOffSim();
        var airTargetDef = UnitFromDef(airId: true);
        var groundTargetDef = UnitFromDef(airId: false);
        var airTarget = InjectUnitWithDef(sim, FactionId.Enemy, airTargetDef, 3000, stun: true);
        var groundTarget = InjectUnitWithDef(sim, FactionId.Enemy, groundTargetDef, 3100, stun: true);

        var vsAir = CounterAdviceLogic.DescribeCardUnitVsTarget(Production, dual!, airTarget);
        Assert.Contains(CounterAdviceLogic.AttackName(airWeapon.Type), vsAir);

        var vsGround = CounterAdviceLogic.DescribeCardUnitVsTarget(Production, dual!, groundTarget);
        Assert.Contains(CounterAdviceLogic.AttackName(groundWeapon.Type), vsGround);

        // Grounded flyer switches EffectiveTargetType -> dual weapon follows ground branch.
        airTarget.GroundedTicksRemaining = 100_000;
        var vsGroundedAir = CounterAdviceLogic.DescribeCardUnitVsTarget(Production, dual!, airTarget);
        Assert.Contains(CounterAdviceLogic.AttackName(groundWeapon.Type), vsGroundedAir);
    }

    [Fact]
    public void CounterCard_RangeVsCannotDomainVsPhase_AndLockedNeverSaysKeJian()
    {
        var simTech = new BattleSimulation(Production, seed: 9, enableAi: false, enableTechMode: true);
        simTech.Player.Gold = 10; // cannot afford locked candidates
        var rifle = Production.GetUnit(UnitIdOfBuilding("h003"));
        var heavyUnit = Production.Units.Values.First(u =>
            !u.IsFlying && u.ArmorType == ArmorType.Large && u.Attacks.Count > 0);
        var heavy = InjectUnitWithDef(simTech, FactionId.Enemy, heavyUnit, 3200, stun: true);

        // Far away -> out of range, favorable multiplier vs heavy armor if magic/pierce etc.
        var farText = CounterAdviceLogic.DescribeAttackerVsTargetAt(
            simTech.Data, false, rifle, heavy.X - (rifle.Attacks.Max(a => a.Range) + 500), heavy.Y, heavy);
        Assert.Contains("尚未进入射程", farText);

        var closeText = CounterAdviceLogic.DescribeAttackerVsTargetAt(
            simTech.Data, false, rifle, heavy.X - Math.Min(100.0, rifle.Attacks.Min(a => a.Range)), heavy.Y, heavy);
        Assert.DoesNotContain("尚未进入射程", closeText);

        var phaseText = CounterAdviceLogic.DescribeAttackerVsTargetAt(
            simTech.Data, true, rifle, heavy.X - 50, heavy.Y, heavy);
        Assert.Contains("当前不能攻击", phaseText);

        // Tech mode level 0 + only 10 gold -> all candidates locked; never use "可建".
        var lockedLines = CounterAdviceLogic.BuildEnemyCounterLines(simTech, heavy, i => "1");
        var candidateLine = lockedLines.FirstOrDefault(l =>
            l.Contains(" → ") && !l.StartsWith("我方") && !l.StartsWith("敌方还击"));
        Assert.NotNull(candidateLine);
        Assert.DoesNotContain("可建", candidateLine!);
        Assert.True(new[] { "需先升科技", "金币还差", "木材还差", "需要", "空闲" }.Any(k => candidateLine!.Contains(k)), candidateLine);
        AssertNoRawCodes(lockedLines);
    }

    [Fact]
    public void CounterCard_HiddenEnemyExcludedFromFrontlineReferenceAndOwnFieldLines()
    {
        var sim = CreateTechOffSim();
        var own = InjectUnitWithDef(sim, FactionId.Player, Production.GetUnit(UnitIdOfBuilding("h000")), 2000, stun: true);
        var secretDef = Production.Units.Values.First(u => u.Attacks.Count > 0) with
        {
            Name = "绝密隐形测试兽",
        };
        var hidden = InjectUnitWithDef(sim, FactionId.Enemy, secretDef, sim.LaneClaimCenter, stun: true);
        hidden.IsStealthed = true;
        hidden.StealthExpiresAtTick = 100_000;

        var cardLines = CounterAdviceLogic.BuildProductionCardLines(sim, Production.GetBuilding("h000"));
        var ownLines = CounterAdviceLogic.BuildOwnFieldUnitLines(sim, own);
        Assert.DoesNotContain(cardLines, l => l.Contains("绝密隐形测试兽"));
        Assert.DoesNotContain(ownLines, l => l.Contains("绝密隐形测试兽"));
    }

    [Fact]
    public void Onboarding_SequentialMilestonesDragSuppressionAndNeverRegress()
    {
        var sim = CreateTechOffSim();
        var guide = new OnboardingGuideState();
        Func<int, string> hk = i => (i + 1).ToString();
        var open = new GuideFrameContext(false, false, false);

        var tip0 = guide.Evaluate(sim, open, hk);
        Assert.NotNull(tip0);
        Assert.Equal(OnboardingStep.BuildFirstProduction, tip0!.Step);
        Assert.Contains("拖到己方上方或下方建造区", tip0.Text);
        Assert.Equal("h000", tip0.TargetBuildingId);
        AssertNoRawCodes(new[] { tip0.Text });

        Assert.Null(guide.Evaluate(sim, open with { Dragging = true }, hk));
        Assert.Null(guide.Evaluate(sim, open with { MainBaseAlertActive = true }, hk));
        Assert.Null(guide.Evaluate(sim, open with { SuppressedByOverlay = true }, hk));

        Assert.True(sim.TryPlayerAction("h000", out _));
        var tip1 = guide.Evaluate(sim, open, hk);
        Assert.Equal(OnboardingStep.FirstBuildingTraining, tip1?.Step);
        Assert.Contains("施工中", tip1!.Text);
        Assert.True(tip1.TargetSlotIndex.HasValue);

        // Pause auto-spawn on the building -> real pause reason, never fake timer promise.
        var placed = sim.Player.Slots[tip1.TargetSlotIndex!.Value]!;
        SimHarness.StepUntil(sim, () => !placed.IsUnderConstruction, 100);
        placed.IsAutoSpawnEnabled = false;
        SimHarness.StepTicks(sim, 1);
        var pausedTip = guide.Evaluate(sim, open, hk);
        Assert.Equal(OnboardingStep.FirstBuildingTraining, pausedTip?.Step);
        Assert.Contains("暂停出兵", pausedTip!.Text);
        placed.IsAutoSpawnEnabled = true;

        placed.IsAutoSpawnEnabled = true;
        SimHarness.StepTicks(sim, 2);
        // Destroy all remaining producers before first spawn: step 0 must never come back.
        foreach (var b in sim.Player.Slots.Where(x => x is not null)) b!.IsDestroyed = true;
        var afterDestroy = guide.Evaluate(sim, open, hk);
        Assert.NotEqual(OnboardingStep.BuildFirstProduction, afterDestroy?.Step);
        Assert.True((guide.CompletedMask & OnboardingGuideState.BuildFirstBit) != 0);
    }

    [Fact]
    public void Onboarding_AirCounterSkippedWhenNoThreatOrAlreadyHasCounter_AndHiddenEnemyDoesNotTrigger()
    {
        var sim = CreateTechOffSim();
        var guide = new OnboardingGuideState(completedMask: OnboardingGuideState.BuildFirstBit | OnboardingGuideState.FirstTrainingBit);
        Assert.True(sim.TryPlayerAction("h000", out _));
        var open = new GuideFrameContext(false, false, false);

        // Stealthed undetected air enemy: invisible -> must NOT trigger air counter.
        var hawkDef = Production.GetUnit(UnitIdOfBuilding("h05J"));
        var hiddenAir = InjectUnitWithDef(sim, FactionId.Enemy, hawkDef, 1300, stun: true);
        hiddenAir.IsStealthed = true;
        hiddenAir.StealthExpiresAtTick = 100_000;
        SimHarness.StepTicks(sim, 2);
        var noHiddenTrigger = guide.Evaluate(sim, open, i => i.ToString());
        Assert.NotEqual(OnboardingStep.AirCounter, noHiddenTrigger?.Step);

        // Visible air enemy and no AA -> AirCounter tip appears and offers air-capable counter.
        hiddenAir.IsStealthed = false;
        var footmen = InjectUnit(sim, FactionId.Player, UnitIdOfBuilding("h000"), 900, stun: true);
        Assert.NotNull(footmen);
        var airTip = guide.Evaluate(sim, open, i => i.ToString());
        Assert.Equal(OnboardingStep.AirCounter, airTip?.Step);
        Assert.Contains("无法对空", airTip!.Text);
        Assert.NotNull(airTip.HighlightActionIndex);
        Assert.Equal("air", hawkDef.TargetType);
        AssertNoRawCodes(new[] { airTip.Text });

        // Grant effective counter unit on field -> step completes and stops.
        InjectUnit(sim, FactionId.Player, UnitIdOfBuilding("h003"), 910, stun: true); // rifleman can hit air
        var afterCounter = guide.Evaluate(sim, open, i => i.ToString());
        Assert.NotEqual(OnboardingStep.AirCounter, afterCounter?.Step);
        Assert.True((guide.CompletedMask & OnboardingGuideState.AirCounterBit) != 0);

        // Skip all disables guide permanently.
        guide.SkipAll();
        Assert.True(guide.Done);
        Assert.Null(guide.Evaluate(sim, open, i => i.ToString()));
    }

    [Fact]
    public void Onboarding_MainBaseAlertDetection_FullScreenOnlyOnCriticalHp()
    {
        var sim = CreateTechOffSim();
        Assert.False(OnboardingGuideState.IsMainBaseAlertActive(sim, -100.0));
        // 86.7.2: short audio alert tails no longer blank the whole onboarding guide.
        Assert.False(OnboardingGuideState.IsMainBaseAlertActive(sim, sim.ElapsedSeconds - 0.5));
        sim.Player.CastleHp = sim.Player.CastleMaxHp * 0.30;
        Assert.True(OnboardingGuideState.IsMainBaseAlertActive(sim, -100.0));
    }

    private static UnitDefinition UnitFromDef(bool airId)
    {
        if (airId)
        {
            return Production.Units.Values.First(u => u.IsFlying && u.TargetType == "air" && u.Attacks.Count > 0);
        }
        return Production.Units.Values.First(u => !u.IsFlying && u.TargetType == "ground" && u.Attacks.Count > 0);
    }

    private static LanePresentationSnapshot MakeSnapshot(
        FactionId? owner, bool pGround, bool eGround, long tick, long flipTick, FactionId? flipOwner) =>
        new(
            owner, pGround, eGround,
            TicksUntilNextIncomeSeconds: 4.2,
            IncomeIntervalSeconds: 5.0,
            BonusPercent: 5.0,
            NextLaneBonusPreviewGold: 2,
            LastPlayerLaneBonusGold: 2,
            LastPlayerPayoutTick: tick - 5,
            HasPlayerSettlement: true,
            CurrentTick: tick,
            TotalLaneBonusGold: 8,
            LastFlipTick: flipTick,
            LastFlipNewOwner: flipOwner);

    private static BattleSimulation CreateTechOffSim() =>
        new(Production, seed: 11, enableAi: false, enableTechMode: false);

    private static string UnitIdOfBuilding(string buildingId) =>
        Production.GetBuilding(buildingId).SpawnUnitId!;

    private static string UnitFromBuilding(string buildingId) => UnitIdOfBuilding(buildingId);

    private static UnitState InjectUnit(BattleSimulation sim, FactionId owner, string unitId, double x, bool stun) =>
        InjectUnitWithDef(sim, owner, Production.GetUnit(unitId), x, stun);

    private static UnitState InjectUnitWithDef(BattleSimulation sim, FactionId owner, UnitDefinition def, double x, bool stun)
    {
        var copy = def with { MaxHp = 1_000_000, MoveSpeed = stun ? 0 : def.MoveSpeed };
        var unit = new UnitState(
            700000 + sim.Units.Count * 13 + (int)owner,
            owner, copy, BattleLane.Single, x,
            BattleGeometry.LaneCenterY(BattleLane.Single));
        if (stun)
        {
            unit.StunTicksRemaining = 100_000;
        }

        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        units.Add(unit);
        return unit;
    }

    private static void AssertNoRawCodes(IEnumerable<string> strings)
    {
        foreach (var text in strings)
        {
            var codes = Regex.Matches(text, @"(?<![A-Za-z0-9])[A-Za-z][0-9][0-9A-Za-z]{2}(?![A-Za-z0-9])")
                .Select(m => m.Value).Where(v => v != "M1A2").ToList();
            Assert.True(codes.Count == 0, $"{text} -> {string.Join(",", codes)}");
            Assert.DoesNotMatch(new Regex(@"(?<![A-Za-z0-9])tec[0-9]+(?![A-Za-z0-9])"), text);
        }
    }
}
