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
/// at most one tip is active at a time, critical castle alerts and drag operations
/// suppress display, and AirCounter is skipped (not failed) when no unanswerable
/// threat needs teaching. Persistence is handled by caller only in normal play.
/// Bit positions of onboarding_completed_mask are immutable for save compatibility.
/// </summary>
public sealed class OnboardingGuideState
{
    public const int BuildFirstBit = 1;
    public const int FirstTrainingBit = 2;
    public const int MidLaneBit = 4;
    public const int AirCounterBit = 8;
    public const int FirstUpgradeBit = 16;
    public const int AllStepsMask = BuildFirstBit | FirstTrainingBit | MidLaneBit | AirCounterBit | FirstUpgradeBit;

    private const int StepsOtherThanAirCounterMask = AllStepsMask & ~AirCounterBit;
    private const int ApproachReadTicks = 250; // 10s "已读" auto-dismiss
    private const int UpgradeReadTicks = 375; // 15s shown upgrade hint
    private const int AirCounterReadTicks = 500; // 20s shown counter hint graduates as read
    /// <summary>Quiet ticks after "知道了" so another tip does not instantly pop under the cursor.</summary>
    public const int DismissCooldownTicks = 125;

    private long _dismissSuppressUntilTick = -1;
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

    public void DismissCurrentStep(long currentTick = -1)
    {
        if (_currentStep != OnboardingStep.None)
        {
            MarkCompleted(_currentStep);
            _visibleStep = OnboardingStep.None;
            _visibleAccumTicks = 0;
        }

        if (currentTick >= 0)
        {
            _dismissSuppressUntilTick = currentTick + DismissCooldownTicks;
        }
    }

    public void SkipAll()
    {
        SkippedAll = true;
        _currentStep = OnboardingStep.None;
        _visibleStep = OnboardingStep.None;
        _dismissSuppressUntilTick = -1;
    }

    public void ResetAllForReplay()
    {
        CompletedMask = 0;
        SkippedAll = false;
        _dismissSuppressUntilTick = -1;
        _currentStep = OnboardingStep.None;
        _visibleStep = OnboardingStep.None;
        _visibleAccumTicks = 0;
        _airCounterWasShown = false;
        _upgradeWasShown = false;
    }

    /// <summary>
    /// Full-screen guide suppression is reserved for critical castle HP (&lt;35%).
    /// Ordinary siege noise and 3s audio alert tails no longer blank every lesson.
    /// </summary>
    public static bool IsMainBaseAlertActive(BattleSimulation sim, double lastCastleAlertGameSeconds)
    {
        _ = lastCastleAlertGameSeconds;
        return sim.Player.CastleHp < sim.Player.CastleMaxHp * 0.35;
    }

    /// <summary>
    /// True only when ENEMY units are bombarding the PLAYER castle. Note that Core
    /// GetProductionCastleAttackers(owner) counts units owned BY owner that are
    /// bombarding (so FactionId.Enemy is who is attacking our castle).
    /// </summary>
    public static bool IsPlayerCastleUnderSiege(BattleSimulation sim) =>
        sim.GetProductionCastleAttackers(FactionId.Enemy) > 0;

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

        if (_dismissSuppressUntilTick > sim.Tick)
        {
            _currentStep = OnboardingStep.None;
            return null;
        }

        // Trigger each incomplete step independently; later steps are not blocked by a
        // situational step (e.g. no air force ever arriving) whose trigger is absent.
        OnboardingTipView? candidate =
            TryBuildFirstProduction(sim, hotkeyLabelForAction) ??
            TryBuildFirstTraining(sim) ??
            TryBuildMidLane(sim, isSiegeUnderWay: IsPlayerCastleUnderSiege(sim)) ??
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
        else if (_visibleStep == OnboardingStep.AirCounter && _visibleAccumTicks >= AirCounterReadTicks)
        {
            MarkCompleted(OnboardingStep.AirCounter);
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
        if (sim.GetLaneOwner() == FactionId.Player) MarkCompleted(OnboardingStep.ApproachMidLane);
        foreach (var ev in sim.RecentBuildingCompletedEvents)
        {
            if (ev.Owner == FactionId.Player && ev.IsUpgrade)
            {
                MarkCompleted(OnboardingStep.FirstUpgrade);
            }
        }

        if (!IsCompleted(OnboardingStep.AirCounter))
        {
            var hasTaughtDomainCounter = sim.Units.Any(u =>
                u.IsAlive && u.Owner == FactionId.Player &&
                CombatTargeting.FirstAttackAgainstType(u.Definition, _airCounterDomain) is not null);
            if (_airCounterWasShown && hasTaughtDomainCounter)
            {
                // Shown lesson satisfied by fielding a counter unit for the taught domain.
                MarkCompleted(OnboardingStep.AirCounter);
            }
            else if (!_airCounterWasShown && sim.Player.UnitsSpawned > 0 &&
                     sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Player &&
                         CombatTargeting.FirstAttackAgainstType(u.Definition, "air") is not null))
            {
                // Player already fields anti-air after producing troops: already knows the lesson.
                MarkCompleted(OnboardingStep.AirCounter);
            }
            else if ((CompletedMask & StepsOtherThanAirCounterMask) == StepsOtherThanAirCounterMask &&
                     FindUnanswerableThreat(sim) is null)
            {
                // All four other milestones done (e.g. legacy save mask=23) and no threat
                // currently needs a counter lesson: skip cleanly instead of blocking Done.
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
            text = $"点下方「{bName}」卡片再点上方己方建造格（或把{bName}拖到己方上方或下方建造区，也可按 {hotkeyLabelForAction(p.Index)}），造好后自动训练{unitName}。";
        }
        else
        {
            var gap = Math.Max(0, p.Action.GoldCost - sim.Player.Gold);
            text = $"第一座产兵建筑推荐「{bName}」（产{unitName}）：金币还差 {gap} 金（共需 {p.Action.GoldCost} 金），攒够后点下方卡片即可。";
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

    private OnboardingTipView? TryBuildMidLane(BattleSimulation sim, bool isSiegeUnderWay)
    {
        // AI holding the bridge must NOT swallow the lesson (only player's own claim or
        // 10s read completion graduates it). During active siege on our base we hold
        // back only this "leave base for mid" step, not the other lessons.
        if (IsCompleted(OnboardingStep.ApproachMidLane) || isSiegeUnderWay || sim.GetLaneOwner() == FactionId.Player)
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
        var prefix = sim.GetLaneOwner() == FactionId.Enemy
            ? "桥区当前由敌方控制：派己方地面兵进界碑之间赶走敌军即可夺回。"
            : string.Empty;
        var text = $"{prefix}派地面兵走进中央两座界碑之间：只有自己一方的地面兵在界内时每周期金币 +{pct}%。空军不能占点。不想再看可点右上角「知道了」。";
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

        if (FindUnanswerableThreat(sim) is not { } threat)
        {
            return null;
        }

        var domain = threat.EffectiveTargetType;
        var domainLabel = domain == "air" ? "无法对空" : "无法对地";

        // Pick a representative own unit near threat that cannot target its domain, else a field unit far away.
        var mismatchOwn = sim.Units
            .Where(u => u.IsAlive && u.Owner == FactionId.Player &&
                CombatTargeting.FirstAttackAgainstType(u.Definition, domain) is null)
            .OrderBy(u => DistanceSquared(u, threat))
            .FirstOrDefault();

        var counter = CounterAdviceLogic.FindBestCounter(sim, domain, threat.Definition.ArmorType);
        if (counter is null)
        {
            return null;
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
            text = $"提示：你的{refName}{domainLabel}。推荐点下方「{bName}」反制（热键 {hotkeyLabelForAction(c.ActionIndex)}）；鼠标悬停敌军可看克制关系。";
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

    /// <summary>
    /// Closest visible enemy threat (ordered from player base side) that no alive player
    /// unit can attack and for which a counter card exists. Pure query, no field writes.
    /// </summary>
    private static UnitState? FindUnanswerableThreat(BattleSimulation sim)
    {
        foreach (var threat in sim.Units
                     .Where(u => u.IsAlive && u.Owner == FactionId.Enemy && sim.IsUnitVisibleToFaction(FactionId.Player, u))
                     .OrderBy(u => u.X)
                     .ThenBy(u => u.InstanceId))
        {
            var domain = threat.EffectiveTargetType;
            var anyOwnCanHit = sim.Units.Any(u =>
                u.IsAlive && u.Owner == FactionId.Player &&
                CombatTargeting.FirstAttackAgainstType(u.Definition, domain) is not null);
            if (anyOwnCanHit)
            {
                continue;
            }

            if (CounterAdviceLogic.FindBestCounter(sim, domain, threat.Definition.ArmorType) is not null)
            {
                return threat;
            }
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
            var text = $"可以升级了：点下方「{bName}」卡片（热键 {hotkeyLabelForAction(i)}），{unlockText}。造价 {costText}，{gapText}。";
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
