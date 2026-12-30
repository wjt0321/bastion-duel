using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

public enum OnboardingStep
{
    None = 0,
    BuildFirstProduction = 1,
    FirstBuildingTraining = 2,
    ApproachMidLane = 3,
    AirCounter = 4,
    FirstUpgrade = 5,
}

public enum OnboardingAnchorKind
{
    Card,
    WorldBuilding,
    TopBridgeBadge,
    WorldUnit,
}

public readonly record struct GuideFrameContext(
    bool MainBaseAlertActive,
    bool Dragging,
    bool SuppressedByOverlay);

public sealed record OnboardingTipView(
    OnboardingStep Step,
    int StepNumber,
    string Text,
    OnboardingAnchorKind AnchorKind,
    string? TargetBuildingId,
    int? TargetSlotIndex,
    long? TargetUnitInstanceId,
    int? HighlightActionIndex,
    bool HighlightBridgeBadge);

/// <summary>
/// Pure first-match hover onboarding state machine. Completed steps never regress,
/// at most one tip is active at a time, emergency castle alerts and drag operations
/// suppress display, and AirCounter is skipped (not failed) when no unanswerable air
/// threat ever appears. Persistence is handled by caller only in normal play.
/// </summary>
public sealed class OnboardingGuideState
{
    public const int BuildFirstBit = 1;
    public const int FirstTrainingBit = 2;
    public const int MidLaneBit = 4;
    public const int AirCounterBit = 8;
    public const int FirstUpgradeBit = 16;
    public const int AllStepsMask = BuildFirstBit | FirstTrainingBit | MidLaneBit | AirCounterBit | FirstUpgradeBit;

    private const int ApproachReadTicks = 250; // 10s "已读" auto-dismiss
    private const int UpgradeReadTicks = 375; // 15s shown upgrade hint

    private OnboardingStep _currentStep = OnboardingStep.None;
    private OnboardingStep _visibleStep = OnboardingStep.None;
    private long _visibleStartTick;
    private int _visibleAccumTicks;
    private bool _airCounterWasShown;
    private string _airCounterDomain = "air";
    private bool _upgradeWasShown;

    public OnboardingGuideState(int completedMask = 0, bool skippedAll = false)
    {
        CompletedMask = completedMask & AllStepsMask;
        SkippedAll = skippedAll;
    }

    public int CompletedMask { get; private set; }
    public bool SkippedAll { get; private set; }
    public bool Done => SkippedAll || (CompletedMask & AllStepsMask) == AllStepsMask;
    public OnboardingStep CurrentStep => _currentStep;

    public static int BitFor(OnboardingStep step) => step switch
    {
        OnboardingStep.BuildFirstProduction => BuildFirstBit,
        OnboardingStep.FirstBuildingTraining => FirstTrainingBit,
        OnboardingStep.ApproachMidLane => MidLaneBit,
        OnboardingStep.AirCounter => AirCounterBit,
        OnboardingStep.FirstUpgrade => FirstUpgradeBit,
        _ => 0,
    };

    private bool IsCompleted(OnboardingStep step) => (CompletedMask & BitFor(step)) != 0;

    private void MarkCompleted(OnboardingStep step)
    {
        CompletedMask |= BitFor(step);
        if (_currentStep == step) _currentStep = OnboardingStep.None;
    }

    public void DismissCurrentStep()
    {
        if (_currentStep != OnboardingStep.None)
        {
            MarkCompleted(_currentStep);
            _visibleStep = OnboardingStep.None;
            _visibleAccumTicks = 0;
        }
    }

    public void SkipAll()
    {
        SkippedAll = true;
        _currentStep = OnboardingStep.None;
        _visibleStep = OnboardingStep.None;
    }

    public void ResetAllForReplay()
    {
        CompletedMask = 0;
        SkippedAll = false;
        _currentStep = OnboardingStep.None;
        _visibleStep = OnboardingStep.None;
        _visibleAccumTicks = 0;
        _airCounterWasShown = false;
        _upgradeWasShown = false;
    }

    public static bool IsMainBaseAlertActive(BattleSimulation sim, double lastCastleAlertGameSeconds)
    {
        if (sim.Player.CastleHp < sim.Player.CastleMaxHp * 0.35)
        {
            return true;
        }

        if (sim.GetProductionCastleAttackers(FactionId.Player) > 0)
        {
            return true;
        }

        return sim.ElapsedSeconds - lastCastleAlertGameSeconds < 3.0;
    }

    public OnboardingTipView? Evaluate(
        BattleSimulation sim,
        GuideFrameContext frame,
        Func<int, string> hotkeyLabelForAction)
    {
        ArgumentNullException.ThrowIfNull(sim);
        ArgumentNullException.ThrowIfNull(hotkeyLabelForAction);

        UpdatePassiveCompletions(sim);

        if (!frame.SuppressedByOverlay && !frame.Dragging && !frame.MainBaseAlertActive)
        {
            AccumulateVisibleTicks(sim.Tick);
            UpdateTimedReadCompletions(sim.Tick);
        }

        if (Done)
        {
            _currentStep = OnboardingStep.None;
            return null;
        }

        // Trigger each incomplete step independently; later steps are not blocked by a
        // situational step (e.g. no air force ever arriving) whose trigger is absent.
        OnboardingTipView? candidate =
            TryBuildFirstProduction(sim, hotkeyLabelForAction) ??
            TryBuildFirstTraining(sim) ??
            TryBuildMidLane(sim) ??
            TryBuildAirCounter(sim, hotkeyLabelForAction) ??
            TryBuildFirstUpgrade(sim, hotkeyLabelForAction);

        _currentStep = candidate?.Step ?? OnboardingStep.None;
        if (candidate is null || frame.SuppressedByOverlay || frame.Dragging || frame.MainBaseAlertActive)
        {
            return null;
        }

        if (_visibleStep != candidate.Step)
        {
            _visibleStep = candidate.Step;
            _visibleStartTick = sim.Tick;
            _visibleAccumTicks = 0;
        }

        if (candidate.Step == OnboardingStep.AirCounter)
        {
            _airCounterWasShown = true;
        }
        else if (candidate.Step == OnboardingStep.FirstUpgrade)
        {
            _upgradeWasShown = true;
        }

        return candidate;
    }

    private void AccumulateVisibleTicks(long tick)
    {
        if (_visibleStep == OnboardingStep.None)
        {
            return;
        }

        var delta = (int)Math.Max(0, Math.Min(25, tick - _visibleStartTick));
        _visibleAccumTicks += delta;
        _visibleStartTick = tick;
    }

    private void UpdateTimedReadCompletions(long tick)
    {
        if (_visibleStep == OnboardingStep.ApproachMidLane && _visibleAccumTicks >= ApproachReadTicks)
        {
            MarkCompleted(OnboardingStep.ApproachMidLane);
            _visibleStep = OnboardingStep.None;
        }
        else if (_visibleStep == OnboardingStep.FirstUpgrade &&
                 (_upgradeWasShown && _visibleAccumTicks >= UpgradeReadTicks))
        {
            MarkCompleted(OnboardingStep.FirstUpgrade);
            _visibleStep = OnboardingStep.None;
        }
        _ = tick;
    }

    private void UpdatePassiveCompletions(BattleSimulation sim)
    {
        var hasProducer = sim.Player.Slots.Any(b =>
            b is { IsDestroyed: false } && b.Definition.SpawnUnitId is { Length: > 0 });
        if (hasProducer) MarkCompleted(OnboardingStep.BuildFirstProduction);
        if (sim.Player.UnitsSpawned > 0) MarkCompleted(OnboardingStep.FirstBuildingTraining);
        if (sim.GetLaneOwner() != null) MarkCompleted(OnboardingStep.ApproachMidLane);
        foreach (var ev in sim.RecentBuildingCompletedEvents)
        {
            if (ev.Owner == FactionId.Player && ev.IsUpgrade)
            {
                MarkCompleted(OnboardingStep.FirstUpgrade);
            }
        }

        if (_airCounterWasShown && !IsCompleted(OnboardingStep.AirCounter))
        {
            var hasEffectiveCounter = sim.Units.Any(u =>
                u.IsAlive && u.Owner == FactionId.Player &&
                CombatTargeting.FirstAttackAgainstType(u.Definition, _airCounterDomain) is not null);
            if (hasEffectiveCounter)
            {
                MarkCompleted(OnboardingStep.AirCounter);
            }
        }

        // Upgrade step shown but condition lost (gold spent elsewhere / tech lost) -> stop.
        if (_upgradeWasShown && !IsCompleted(OnboardingStep.FirstUpgrade) &&
            sim.GetPlayerActions().All(a => !(a.IsUpgrade && a.Enabled)))
        {
            MarkCompleted(OnboardingStep.FirstUpgrade);
        }
    }

    private OnboardingTipView? TryBuildFirstProduction(BattleSimulation sim, Func<int, string> hotkeyLabelForAction)
    {
        if (IsCompleted(OnboardingStep.BuildFirstProduction))
        {
            return null;
        }

        var data = sim.Data;
        var actions = sim.GetPlayerActions();
        (int Index, PlayerActionStatus Action, UnitDefinition Unit, BuildingDefinition BDef)? affordable = null;
        (int Index, PlayerActionStatus Action, UnitDefinition Unit, BuildingDefinition BDef)? cheapestGround = null;

        for (var i = 0; i < actions.Count; i++)
        {
            var a = actions[i];
            var b = data.GetBuilding(a.BuildingId);
            if (a.IsUpgrade || b.PreviousBuildingId is not null ||
                b.SpawnUnitId is not { Length: > 0 } uid || !data.Units.TryGetValue(uid, out var unit) || unit.IsFlying)
            {
                continue;
            }

            if (a.Enabled && affordable is null)
            {
                affordable = (i, a, unit, b);
            }

            if (cheapestGround is null || a.GoldCost < cheapestGround.Value.Action.GoldCost)
            {
                cheapestGround = (i, a, unit, b);
            }
        }

        var pick = affordable ?? cheapestGround;
        if (pick is null)
        {
            return null;
        }

        var p = pick.Value;
        var bName = ZhHans.Simplify(p.BDef.Name);
        var unitName = ZhHans.Simplify(p.Unit.Name);
        string text;
        if (p.Action.Enabled)
        {
            text = $"把{bName}拖到己方上方或下方建造区，完工后自动训练{unitName}。也可按 {hotkeyLabelForAction(p.Index)} 下单。";
        }
        else
        {
            var gap = Math.Max(0, p.Action.GoldCost - sim.Player.Gold);
            text = $"首座地面产兵建筑选{bName}（{unitName}）：金币还差 {gap} 金（需 {p.Action.GoldCost} 金）。";
        }

        return new OnboardingTipView(
            OnboardingStep.BuildFirstProduction, 1, text,
            OnboardingAnchorKind.Card, p.Action.BuildingId, null, null,
            p.Index, HighlightBridgeBadge: false);
    }

    private OnboardingTipView? TryBuildFirstTraining(BattleSimulation sim)
    {
        if (IsCompleted(OnboardingStep.FirstBuildingTraining) || sim.Player.UnitsSpawned > 0)
        {
            return null;
        }

        for (var slot = 0; slot < sim.Player.Slots.Count; slot++)
        {
            var b = sim.Player.Slots[slot];
            if (b is not { IsDestroyed: false } || b.Definition.SpawnUnitId is not { Length: > 0 })
            {
                continue;
            }

            var bName = ZhHans.Simplify(b.Definition.Name);
            var state = sim.GetProducerTrainingState(b);
            var intervalTicks = b.SpawnIntervalTicks > 0
                ? b.SpawnIntervalTicks
                : sim.GetEffectiveSpawnIntervalTicks(b.Definition, FactionId.Player);
            var intervalSec = HudMechanismText.FormatSecondsFromTicks(intervalTicks);
            var buildSec = HudMechanismText.FormatSecondsFromTicks(sim.GetEffectiveBuildTimeTicks(b.Definition));
            string body;
            if (state == ProducerTrainingState.UnderConstruction)
            {
                var remBuild = Math.Max(1, (int)Math.Ceiling(Math.Max(0, b.ConstructionRemainingTicks) * SimConstants.SecondsPerTick));
                body = $"施工中（还需 {remBuild} 秒）。建造 {buildSec} 秒，完工后约 {intervalSec} 秒出首兵。";
            }
            else
            {
                body = HudMechanismText.ProducerStateText(state, b, intervalTicks) + "。";
            }

            return new OnboardingTipView(
                OnboardingStep.FirstBuildingTraining, 2, $"{bName}：{body}",
                OnboardingAnchorKind.WorldBuilding, b.Definition.Id, slot, null, null,
                HighlightBridgeBadge: false);
        }

        return null;
    }

    private OnboardingTipView? TryBuildMidLane(BattleSimulation sim)
    {
        if (IsCompleted(OnboardingStep.ApproachMidLane) || sim.GetLaneOwner() != null)
        {
            return null;
        }

        var nearBand = sim.Units.Any(u =>
            u.IsAlive && u.Owner == FactionId.Player && !u.Definition.IsFlying &&
            u.X >= sim.LaneClaimLeft - 700.0 && u.X <= sim.LaneClaimRight + 700.0);
        if (!nearBand)
        {
            return null;
        }

        var pct = (sim.GetLaneDominanceBonusRatio(FactionId.Player) * 100.0).ToString("0.#");
        var text = $"地面兵独占中区，周期金币 +{pct}%。界碑之间（{sim.LaneClaimLeft:0}–{sim.LaneClaimRight:0}）仅一方有存活地面兵时归该方，空军不能占点。";
        return new OnboardingTipView(
            OnboardingStep.ApproachMidLane, 3, text,
            OnboardingAnchorKind.TopBridgeBadge, null, null, null, null,
            HighlightBridgeBadge: true);
    }

    private OnboardingTipView? TryBuildAirCounter(BattleSimulation sim, Func<int, string> hotkeyLabelForAction)
    {
        if (IsCompleted(OnboardingStep.AirCounter))
        {
            return null;
        }

        var hasProducer = sim.Player.Slots.Any(b =>
            b is { IsDestroyed: false } && b.Definition.SpawnUnitId is { Length: > 0 });
        if (!hasProducer)
        {
            return null;
        }

        var data = sim.Data;
        // Most urgent visible enemy closest to player base that at least one relevant own unit cannot target.
        var threats = sim.Units
            .Where(u => u.IsAlive && u.Owner == FactionId.Enemy && sim.IsUnitVisibleToFaction(FactionId.Player, u))
            .OrderBy(u => u.X)
            .ThenBy(u => u.InstanceId)
            .ToList();

        foreach (var threat in threats)
        {
            var domain = threat.EffectiveTargetType;
            var domainLabel = domain == "air" ? "无法对空" : "无法对地";

            // Pick a representative own unit near threat that cannot target its domain, else a field unit far away.
            var mismatchOwn = sim.Units
                .Where(u => u.IsAlive && u.Owner == FactionId.Player &&
                    CombatTargeting.FirstAttackAgainstType(u.Definition, domain) is null)
                .OrderBy(u => DistanceSquared(u, threat))
                .FirstOrDefault();

            // Only trigger when player lacks effective field counter for this domain:
            // already owning effective anti-air stops/skips the lesson (never a failure).
            var anyOwnCanHit = sim.Units.Any(u =>
                u.IsAlive && u.Owner == FactionId.Player &&
                CombatTargeting.FirstAttackAgainstType(u.Definition, domain) is not null);
            if (anyOwnCanHit)
            {
                continue;
            }

            var counter = CounterAdviceLogic.FindBestCounter(sim, domain, threat.Definition.ArmorType);
            if (counter is null)
            {
                continue;
            }

            string refName;
            if (mismatchOwn is not null)
            {
                refName = ZhHans.Simplify(mismatchOwn.Definition.Name);
            }
            else
            {
                // Use the player's most numerous unit type name, or first reference producer unit.
                refName = ZhHans.Simplify(sim.Units.FirstOrDefault(u => u.IsAlive && u.Owner == FactionId.Player)?.Definition.Name
                    ?? FallbackUnitName(sim));
            }

            var c = counter.Value;
            var bName = ZhHans.Simplify(c.Action.Name);
            string text;
            if (c.Action.Enabled)
            {
                text = $"{refName}{domainLabel}。可建{bName}反制（热键 {hotkeyLabelForAction(c.ActionIndex)}）；悬浮敌军可看完整克制卡。";
            }
            else
            {
                text = $"{refName}{domainLabel}。反制 {bName} 暂未就绪：{CounterAdviceLogic.LockedReasonShort(sim, c.Action)}。";
            }

            _airCounterDomain = domain;
            return new OnboardingTipView(
                OnboardingStep.AirCounter, 4, text,
                OnboardingAnchorKind.WorldUnit, bName.Length > 0 ? c.Action.BuildingId : null, null, threat.InstanceId,
                c.ActionIndex, HighlightBridgeBadge: false);
        }

        return null;
    }

    private static string FallbackUnitName(BattleSimulation sim)
    {
        var firstProducer = sim.Player.Slots.FirstOrDefault(b =>
            b is { IsDestroyed: false } && b.Definition.SpawnUnitId is { Length: > 0 });
        return firstProducer is null
            ? "地面兵"
            : ZhHans.Simplify(sim.Data.GetUnit(firstProducer.Definition.SpawnUnitId!).Name);
    }

    private static double DistanceSquared(UnitState a, UnitState b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    private OnboardingTipView? TryBuildFirstUpgrade(BattleSimulation sim, Func<int, string> hotkeyLabelForAction)
    {
        if (IsCompleted(OnboardingStep.FirstUpgrade))
        {
            return null;
        }

        var data = sim.Data;
        var actions = sim.GetPlayerActions();
        for (var i = 0; i < actions.Count; i++)
        {
            var a = actions[i];
            if (!a.IsUpgrade || !a.Enabled)
            {
                continue;
            }

            var def = data.GetBuilding(a.BuildingId);
            var bName = ZhHans.Simplify(a.Name);
            string unlockText = "强化产兵线";
            if (def.SpawnUnitId is { Length: > 0 } uid && data.Units.TryGetValue(uid, out var unit))
            {
                var prevB = def.PreviousBuildingId is { Length: > 0 } prevId ? data.GetBuilding(prevId) : null;
                var prevUnitId = prevB?.SpawnUnitId;
                unlockText = prevUnitId != unit.Id
                    ? $"可解锁 {ZhHans.Simplify(unit.Name)}"
                    : $"强化 {ZhHans.Simplify(unit.Name)}";
            }

            var costText = a.LumberCost > 0 ? $"{a.GoldCost} 金 / {a.LumberCost} 木" : $"{a.GoldCost} 金";
            var gapText = sim.Player.Gold >= a.GoldCost
                ? $"当前金币 {sim.Player.Gold} 充足"
                : $"金币还差 {a.GoldCost - sim.Player.Gold} 金";
            var text = $"具备升级条件：{bName}（热键 {hotkeyLabelForAction(i)}）{unlockText}。造价 {costText}，{gapText}。";
            if (sim.IsTechModeEnabled)
            {
                text += $" 当前科技 {sim.Player.TechLevel}/3。";
            }

            return new OnboardingTipView(
                OnboardingStep.FirstUpgrade, 5, text,
                OnboardingAnchorKind.Card, a.BuildingId, null, null, i,
                HighlightBridgeBadge: false);
        }

        return null;
    }
}
