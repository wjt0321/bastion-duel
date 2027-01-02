using System.Text.Json;

namespace BastionDuel.Game;

public readonly record struct ActionOffset(float X, float Y);

public static class ActionClipKeys
{
    public const string Spawn = "spawn";
    public const string Move = "move";
    public const string Run = "run";
    public const string Attack = "attack";
    public const string AttackWindup = "attackWindup";
    public const string AttackStrike = "attackStrike";
    public const string AttackRecover = "attackRecover";
    public const string AttackAir = "attackAir";
    public const string AttackGround = "attackGround";
    public const string Cast = "cast";
    public const string CastInterrupt = "castInterrupt";
    public const string Hit = "hit";
    public const string Rotor = "rotor";
    public const string Crash = "crash";
    public const string Death = "death";
}

/// <summary>Optional multi-frame action clip description (weights, contact/recover indices, mount &amp; muzzle anchors).</summary>
public sealed record ActionClipSpec(
    IReadOnlyList<string> FramePaths,
    IReadOnlyList<float> Weights,
    bool Loop,
    int ContactIndex,
    int RecoverIndex,
    ActionOffset? Muzzle,
    ActionOffset? Mount)
{
    public int FrameCount => FramePaths.Count;
}

/// <summary>
/// Optional `units.<id>.actionSet` descriptor parsed from manifest.json.
/// Godot-free (System.Text.Json only) so BastionCore.Tests can verify selection and weights directly.
/// </summary>
public sealed record UnitActionSetSpec(
    int Version,
    string Template,
    bool DisableBodySquash,
    bool SeparateRotor,
    IReadOnlyDictionary<string, ActionClipSpec> Clips)
{
    public bool TryGetClip(string key, out ActionClipSpec clip) => Clips.TryGetValue(key, out clip!);

    public static UnitActionSetSpec? FromJson(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("clips", out var clipsEl) ||
            clipsEl.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var version = element.TryGetProperty("version", out var vEl) && vEl.ValueKind == JsonValueKind.Number
            ? vEl.GetInt32()
            : 1;
        var template = element.TryGetProperty("template", out var tEl) && tEl.ValueKind == JsonValueKind.String
            ? tEl.GetString() ?? string.Empty
            : string.Empty;
        var disableSquash = element.TryGetProperty("disableBodySquash", out var dsEl) &&
            (dsEl.ValueKind is JsonValueKind.True or JsonValueKind.False) && dsEl.GetBoolean();
        var separateRotor = element.TryGetProperty("separateRotor", out var srEl) &&
            (srEl.ValueKind is JsonValueKind.True or JsonValueKind.False) && srEl.GetBoolean();

        var clips = new Dictionary<string, ActionClipSpec>(StringComparer.Ordinal);
        foreach (var prop in clipsEl.EnumerateObject())
        {
            var clip = ParseClip(prop.Value);
            if (clip is not null)
            {
                clips[prop.Name] = clip;
            }
        }

        return clips.Count > 0 ? new UnitActionSetSpec(version, template, disableSquash, separateRotor, clips) : null;
    }

    private static ActionClipSpec? ParseClip(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object ||
            !el.TryGetProperty("frames", out var framesEl) ||
            framesEl.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var paths = new List<string>();
        foreach (var item in framesEl.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } s)
            {
                paths.Add(s);
            }
        }

        if (paths.Count == 0)
        {
            return null;
        }

        var weights = new List<float>();
        if (el.TryGetProperty("weights", out var wEl) && wEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var w in wEl.EnumerateArray())
            {
                if (w.ValueKind == JsonValueKind.Number)
                {
                    weights.Add(MathF.Max(0.05f, (float)w.GetDouble()));
                }
            }
        }

        while (weights.Count < paths.Count)
        {
            weights.Add(1f);
        }

        var loop = el.TryGetProperty("loop", out var lEl) &&
            (lEl.ValueKind is JsonValueKind.True or JsonValueKind.False) && lEl.GetBoolean();
        var contact = ReadIndex(el, "contactIndex", 0, paths.Count);
        var recover = ReadIndex(el, "recoverIndex", paths.Count - 1, paths.Count);
        return new ActionClipSpec(paths, weights, loop, contact, recover, ReadOffset(el, "muzzle"), ReadOffset(el, "mount"));
    }

    private static int ReadIndex(JsonElement el, string name, int fallback, int count) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number
            ? Math.Clamp(p.GetInt32(), 0, count - 1)
            : Math.Clamp(fallback, 0, count - 1);

    private static ActionOffset? ReadOffset(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var vals = new List<float>();
        foreach (var v in p.EnumerateArray())
        {
            if (v.ValueKind == JsonValueKind.Number)
            {
                vals.Add((float)v.GetDouble());
            }
        }

        return vals.Count >= 2 ? new ActionOffset(vals[0], vals[1]) : null;
    }
}

/// <summary>
/// Causal multi-frame action selector for 83.2 template units. All methods are pure and frame-rate independent:
/// age inputs are continuous game ticks (not render frames), so 60 FPS and 144 FPS pick the same pose at the same instant.
/// </summary>
public static class UnitActionSetLogic
{
    /// <summary>Weighted pick inside the whole clip for loop animations (move / rotor). Phase wraps into [0,1).</summary>
    public static int SelectLoopIndex(ActionClipSpec clip, double phase01)
    {
        if (clip.FrameCount <= 1)
        {
            return 0;
        }

        var wrapped = phase01 - Math.Floor(phase01);
        return SelectWeightedSubRange(clip.Weights, 0, clip.FrameCount, (float)wrapped);
    }

    /// <summary>Weighted pick over sub-range [start, endExclusive).</summary>
    public static int SelectWeightedSubRange(IReadOnlyList<float> weights, int start, int endExclusive, float ratio01)
    {
        if (endExclusive <= start)
        {
            return Math.Max(0, start);
        }

        var span = endExclusive - start;
        var total = 0.0;
        for (var i = start; i < endExclusive; i++)
        {
            total += WeightAt(weights, i);
        }

        if (total <= 1e-6)
        {
            return start + Math.Clamp((int)(Math.Clamp(ratio01, 0f, 0.99999f) * span), 0, span - 1);
        }

        var target = Math.Clamp(ratio01, 0f, 0.99999f) * total;
        var acc = 0.0;
        for (var i = start; i < endExclusive; i++)
        {
            acc += WeightAt(weights, i);
            if (target < acc)
            {
                return i;
            }
        }

        return endExclusive - 1;
    }

    /// <summary>Windup / anticipation frames before launch: indices [0, ContactIndex-1] (e.g. pull-back, over-shoulder).</summary>
    public static int SelectWindupFrame(ActionClipSpec clip, float windupRatio01)
    {
        if (clip.ContactIndex <= 0)
        {
            return clip.ContactIndex;
        }

        return SelectWeightedSubRange(clip.Weights, 0, clip.ContactIndex, windupRatio01);
    }

    /// <summary>
    /// Strike pose after launch: locks ContactIndex for [0, contactHoldTicks) so contact frame coincides with
    /// real damage tick / impact sparks / hit reaction, then plays [ContactIndex+1 .. N-1] recovery frames.
    /// Returns null once the strike/recovery window has ended (back to locomotion/idle).
    /// </summary>
    public static int? SelectStrikeFrame(
        ActionClipSpec clip,
        float effectiveElapsedSinceLaunchTicks,
        float contactHoldTicks,
        float recoverSpanTicks,
        bool includePostRecoverTail = false)
    {
        if (effectiveElapsedSinceLaunchTicks < 0f)
        {
            return null;
        }

        if (effectiveElapsedSinceLaunchTicks < contactHoldTicks)
        {
            return clip.ContactIndex;
        }

        var recElapsed = effectiveElapsedSinceLaunchTicks - contactHoldTicks;
        // Iteration 86.8.3 (S7): pose state machine opts into [ContactIndex+1 .. FrameCount-1] so follow-through
        // frames after RecoverIndex are not dropped; 4-arg direct callers keep the legacy [ci+1..ri] segment.
        var endExclusive = includePostRecoverTail
            ? clip.FrameCount
            : Math.Min(clip.FrameCount, clip.RecoverIndex + 1);
        var hasTailFrames = includePostRecoverTail
            ? clip.ContactIndex + 1 < endExclusive
            : clip.RecoverIndex > clip.ContactIndex;
        if (recElapsed >= recoverSpanTicks || !hasTailFrames)
        {
            return null;
        }

        return SelectWeightedSubRange(
            clip.Weights,
            clip.ContactIndex + 1,
            endExclusive,
            recElapsed / recoverSpanTicks);
    }

    /// <summary>
    /// Mortar reload-to-reset 8-frame cycle: reload poses [0..ContactIndex-1] play during the tail of cooldown,
    /// firing frame ContactIndex locks at launch Tick (muzzle flash on launch frame), then carriage rebound frames.
    /// </summary>
    public static int? SelectReloadCycleFrame(
        ActionClipSpec clip,
        float remainingCooldownTicks,
        float reloadLeadTicks,
        float effectiveElapsedSinceLaunchTicks,
        float contactHoldTicks,
        float recoverSpanTicks,
        bool includePostRecoverTail = false)
    {
        if (effectiveElapsedSinceLaunchTicks >= 0f)
        {
            return SelectStrikeFrame(clip, effectiveElapsedSinceLaunchTicks, contactHoldTicks, recoverSpanTicks, includePostRecoverTail);
        }

        if (reloadLeadTicks <= 0.01f || remainingCooldownTicks < 0f || remainingCooldownTicks > reloadLeadTicks)
        {
            return null;
        }

        var ratio = Math.Clamp(1f - remainingCooldownTicks / reloadLeadTicks, 0f, 0.9999f);
        if (clip.ContactIndex <= 0)
        {
            return clip.ContactIndex;
        }

        return SelectWeightedSubRange(clip.Weights, 0, clip.ContactIndex, ratio);
    }

    /// <summary>Real cast event release segment: starts at ContactIndex (raise-arm release) and plays afterglow frames.</summary>
    public static int? SelectCastReleaseFrame(ActionClipSpec clip, float effectiveElapsedSinceCastTicks, float releaseSpanTicks)
    {
        if (effectiveElapsedSinceCastTicks < 0f || effectiveElapsedSinceCastTicks >= releaseSpanTicks)
        {
            return null;
        }

        var ratio = releaseSpanTicks <= 0.01f ? 0.999f : effectiveElapsedSinceCastTicks / releaseSpanTicks;
        return SelectWeightedSubRange(clip.Weights, clip.ContactIndex, clip.FrameCount, ratio);
    }

    /// <summary>Pre-cast glow concentration frames [0..ContactIndex-1] driven by real ability cooldown prediction.</summary>
    public static int SelectCastChargeFrame(ActionClipSpec clip, float chargeRatio01) =>
        SelectWindupFrame(clip, chargeRatio01);

    /// <summary>Rotor frame index from continuous game clock so pause/speed changes never jump backwards.</summary>
    public static int SelectRotorFrame(ActionClipSpec clip, double continuousTick, float framesPerGameSecond = 18f)
    {
        if (clip.FrameCount <= 1)
        {
            return 0;
        }

        var gameSeconds = continuousTick / 25.0;
        return SelectLoopIndex(clip, gameSeconds * framesPerGameSecond / clip.FrameCount);
    }

    private static double WeightAt(IReadOnlyList<float> weights, int index) =>
        index >= 0 && index < weights.Count && weights[index] > 0f ? weights[index] : 1.0;

    /// <summary>Full-range weighted pick for standalone one-shot sub-clips (spawn / attackWindup / attackRecover).</summary>
    public static int SelectProgressFrame(ActionClipSpec clip, float ratio01)
    {
        if (clip.FrameCount <= 1)
        {
            return 0;
        }

        return SelectWeightedSubRange(clip.Weights, 0, clip.FrameCount, Math.Clamp(ratio01, 0f, 0.99999f));
    }

    /// <summary>Recovery (backswing) segment frame from standalone recover clip: plays all frames once over recoverSpanTicks.</summary>
    public static int? SelectRecoverSegmentFrame(ActionClipSpec clip, float elapsedInRecoverTicks, float recoverSpanTicks)
    {
        if (elapsedInRecoverTicks < 0f || elapsedInRecoverTicks >= recoverSpanTicks)
        {
            return null;
        }

        var ratio = recoverSpanTicks <= 0.01f ? 0.999f : elapsedInRecoverTicks / recoverSpanTicks;
        return SelectProgressFrame(clip, ratio);
    }

    /// <summary>
    /// Death / crash clip playback for corpse ghosts: frames play across [0, animTicks), last frame holds
    /// until holdEndTicks, then linear alpha fade reaches 0 at fadeEndTicks. Returns false outside lifetime.
    /// </summary>
    public static bool TrySelectDeathClipFrame(
        ActionClipSpec clip,
        float elapsedTicks,
        float animTicks,
        float holdEndTicks,
        float fadeEndTicks,
        out int frameIndex,
        out float alpha)
    {
        frameIndex = Math.Max(0, clip.FrameCount - 1);
        alpha = 0f;
        if (clip.FrameCount == 0 || elapsedTicks < 0f || elapsedTicks >= fadeEndTicks || fadeEndTicks <= holdEndTicks)
        {
            return false;
        }

        if (elapsedTicks < animTicks)
        {
            frameIndex = SelectProgressFrame(clip, Math.Clamp(elapsedTicks / MathF.Max(0.01f, animTicks), 0f, 0.9999f));
            alpha = 1f;
            return true;
        }

        alpha = elapsedTicks < holdEndTicks
            ? 1f
            : Math.Clamp(1f - (elapsedTicks - holdEndTicks) / (fadeEndTicks - holdEndTicks), 0f, 1f);
        return true;
    }

    /// <summary>Convert canvas-space muzzle/mount anchor (in 96px frame) to screen offset relative to foot anchor; X flips with facing.</summary>
    public static (float OffsetX, float OffsetY) ResolveMountOffsetFromAnchor(
        float canvasX,
        float canvasY,
        float footAnchorCanvasX,
        float footAnchorCanvasY,
        bool flipX) =>
        ((canvasX - footAnchorCanvasX) * (flipX ? -1f : 1f), canvasY - footAnchorCanvasY);

}

/// <summary>Immutable inputs for single-frame action sample selection (all times in continuous game ticks).</summary>
public readonly record struct ActionSamplePoseInput(
    UnitActionSetSpec? Spec,
    bool SecondaryMotion,
    bool IsStunned,
    bool IsSheeped,
    bool IsAirborne,
    bool HasAttackEvent,
    float ElapsedSinceAttackTicks,
    int AttackWindowTicks,
    float RemainingCooldownTicks,
    float WindupT,
    bool TargetIsAir,
    bool HasCastEvent,
    float ElapsedSinceCastTicks,
    float CastWindowTicks,
    float AbilityCooldownRemainingTicks,
    float LocalHitAgeTicks,
    bool HeavyHit,
    bool ShouldFlinch,
    bool InterruptActive,
    float InterruptAgeTicks,
    bool IsMoving,
    double WalkPhase01,
    double ContinuousTick,
    // Optional 85.1 eight-state inputs (defaulted so legacy positional callers stay source-compatible).
    float MoveSpeed = 0f,
    double StrideDistancePhase = -1.0,
    bool SpawnWindowActive = false,
    float SpawnProgress01 = 1f,
    bool MediumHit = false,
    // Iteration 86.8 optional inputs (defaulted so 83/85 positional & `with` callers stay source-compatible).
    float WindupProgress01 = -1f,
    bool HasLegacyCastFrames = false,
    bool HasLegacyAttackFrames = false,
    // Iteration 87 locomotion hysteresis: per-unit run/move latch decided in BattleView (null keeps legacy MoveSpeed>=threshold rule).
    bool? RunClipOverride = null);

/// <summary>
/// Result of action sample selection. ClipKey == null means caller must use the legacy 4-frame pipeline.
/// ActionKindLabel is "Attack", "Cast", "Walk" or "None" (kept as string so this file stays free of Godot/UI enums).
/// </summary>
public readonly record struct ActionSamplePoseDecision(
    string? ClipKey,
    int FrameIndex,
    string ActionKindLabel,
    bool SuppressStrikeBodyMotion,
    bool SuppressWalkBob,
    ActionOffset? Muzzle);

public static partial class UnitActionSetPose
{
    private const float PreRollLeadTicks = 18f;
    private const float InterruptSpanTicks = 8f;
    private const float CastChargeLeadTicks = 10f;

    /// <summary>Ground units at or above this move speed use the dedicated run clip when moving (S3).</summary>
    public const float RunMoveSpeedThreshold = 285f;
    /// <summary>Duration of the S1 spawn entrance window in continuous game ticks (0.64s at 25 Hz).</summary>
    public const float SpawnWindowTicks = 16f;
    /// <summary>Short flinch duration for medium non-heavy hits so they read lighter than heavy flinches (S7).</summary>
    public const float MediumHitSpanTicks = 2.6f;
    /// <summary>Legacy pixel arrays (attackFrames / castFrames) always carry 4 frames (, ).</summary>
    public const int LegacyActionFrameCount = 4;

    /// <summary>Strike-segment parameters shared by the staged attack branch and its tail-suppression invariant test.</summary>
    public static void ComputeStagedAttackSpans(int attackWindowTicks, bool hasRecoverClip, out float contactHold, out float strikeTailSpan, out float recoverSpan)
    {
        contactHold = 3f;
        strikeTailSpan = MathF.Max(4f, attackWindowTicks * 0.32f);
        recoverSpan = hasRecoverClip ? MathF.Max(4f, attackWindowTicks * 0.38f) : 0f;
    }

    public static ActionSamplePoseDecision EvaluatePose(in ActionSamplePoseInput i)
    {
        var fallback = new ActionSamplePoseDecision(null, 0, "None", false, false, null);
        var spec = i.Spec;
        if (spec is null || i.IsSheeped || spec.Clips.Count == 0)
        {
            return fallback;
        }

        // 1. Paladin cast interruption has highest priority: never show release afterglow on a stunned/interrupted cast.
        if (spec.TryGetClip(ActionClipKeys.CastInterrupt, out var interruptClip))
        {
            var stunnedInCastWindow = i.IsStunned && i.HasCastEvent &&
                i.ElapsedSinceCastTicks >= -2f && i.ElapsedSinceCastTicks < i.CastWindowTicks;
            if (i.InterruptActive || stunnedInCastWindow)
            {
                var age = i.InterruptActive ? MathF.Max(0f, i.InterruptAgeTicks) : MathF.Max(0f, i.ElapsedSinceCastTicks);
                var idx = Math.Clamp((int)(age / InterruptSpanTicks * interruptClip.FrameCount), 0, interruptClip.FrameCount - 1);
                return new ActionSamplePoseDecision(ActionClipKeys.CastInterrupt, idx, "Cast", true, true, null);
            }
        }

        if (i.IsStunned)
        {
            return fallback;
        }

        // S1 spawn entrance: real spawn clip frames replace pure code drop-and-squash while the window lasts.
        // Live attack strike or active cast still wins so spawned units never lose combat feedback.
        if (i.SpawnWindowActive &&
            i.WindupT <= 0.01f &&
            !(i.HasAttackEvent && i.ElapsedSinceAttackTicks >= 0f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks) &&
            !(i.HasCastEvent && i.ElapsedSinceCastTicks >= 0f && i.ElapsedSinceCastTicks < i.CastWindowTicks * 0.72f) &&
            spec.TryGetClip(ActionClipKeys.Spawn, out var spawnClip))
        {
            var idx = UnitActionSetLogic.SelectProgressFrame(spawnClip, i.SpawnProgress01);
            return new ActionSamplePoseDecision(ActionClipKeys.Spawn, idx, "None", true, true, null);
        }

        // 2. Paladin real cast release segment (only after actual cast event; never replays glow-up).
        // Iteration 86.8.1: release spans the full cast window (was CastWindowTicks * 0.72, leaving 10.8..15 tick gap).
        var inCastWindow = i.HasCastEvent && i.ElapsedSinceCastTicks >= 0f && i.ElapsedSinceCastTicks < i.CastWindowTicks;
        var inStrikeNow = i.HasAttackEvent && i.ElapsedSinceAttackTicks >= -0.05f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks;
        var castBeatsAttack = !inStrikeNow || i.ElapsedSinceCastTicks <= i.ElapsedSinceAttackTicks;
        if (spec.Template == "paladin_cast" &&
            spec.TryGetClip(ActionClipKeys.Cast, out var castClip) &&
            i.HasCastEvent &&
            i.ElapsedSinceCastTicks >= -0.5f &&
            i.ElapsedSinceCastTicks < i.CastWindowTicks &&
            castBeatsAttack)
        {
            var release = UnitActionSetLogic.SelectCastReleaseFrame(castClip, MathF.Max(0f, i.ElapsedSinceCastTicks), i.CastWindowTicks);
            if (release is { } relIdx)
            {
                return new ActionSamplePoseDecision(ActionClipKeys.Cast, relIdx, "Cast", true, true, null);
            }
        }

        // 2b. Generic cast event playback for non-paladin casters (86.8.1 S2).
        // Uses actionSet `cast` clip when present, else falls back to the unit's legacy 4-frame castFrames array.
        // Cast wins over simultaneous locomotion/windup and over strike when its event is at least as recent.
        if (spec.Template != "paladin_cast" && inCastWindow && castBeatsAttack)
        {
            if (spec.TryGetClip(ActionClipKeys.Cast, out var actionCastClip) && actionCastClip.FrameCount > 0)
            {
                var cIdx = UnitActionSetLogic.SelectProgressFrame(
                    actionCastClip,
                    i.ElapsedSinceCastTicks / MathF.Max(1f, i.CastWindowTicks));
                return new ActionSamplePoseDecision(ActionClipKeys.Cast, cIdx, "Cast", true, true, null);
            }

            if (i.HasLegacyCastFrames)
            {
                var castRatio = Math.Clamp(i.ElapsedSinceCastTicks / MathF.Max(1f, i.CastWindowTicks), 0f, 0.999f);
                var legacyIdx = Math.Clamp((int)(castRatio * LegacyActionFrameCount), 0, LegacyActionFrameCount - 1);
                return new ActionSamplePoseDecision(ActionClipKeys.Cast, legacyIdx, "Cast", true, true, null);
            }
        }

        // 3. Mortar reload / railgun charge & fire cycle (launch-locked contact frame).
        // Iteration 86.8.3 (S5): pre-roll is keyed on "follow-through finished AND cooldown within PreRollLeadTicks"
        // instead of `elapsed < 0` (elapsed = now - lastShot is always >= 0 once a unit has fired, which made pre-roll dead).
        // Marching units with a ready weapon (RemainingCooldownTicks == 0 and not in follow-through) still fall through to `move`.
        if ((spec.Template == "mortar_reload" || spec.Template == "railgun_tank") &&
            spec.TryGetClip(ActionClipKeys.Attack, out var cycleClip))
        {
            var elapsed = i.HasAttackEvent ? i.ElapsedSinceAttackTicks : -1f;
            const float holdTicks = 2.4f;
            var tailWindow = MathF.Max(i.AttackWindowTicks, 14f);
            var recoverSpan = MathF.Max(4f, MathF.Min(tailWindow - holdTicks - 1.2f, tailWindow * 0.78f));
            var inFollowThrough = elapsed >= 0f && elapsed < holdTicks + recoverSpan;
            var isPreRollWindow = !inFollowThrough &&
                i.RemainingCooldownTicks > 0f &&
                i.RemainingCooldownTicks <= PreRollLeadTicks;
            if (inFollowThrough || (isPreRollWindow && !i.IsMoving))
            {
                var cycleElapsed = inFollowThrough ? elapsed : -1f;
                var cycle = UnitActionSetLogic.SelectReloadCycleFrame(cycleClip, MathF.Max(0f, i.RemainingCooldownTicks), PreRollLeadTicks, cycleElapsed, holdTicks, recoverSpan, includePostRecoverTail: true);
                if (cycle is { } cIdx)
                {
                    var fired = inFollowThrough;
                    return new ActionSamplePoseDecision(
                        ActionClipKeys.Attack,
                        cIdx,
                        fired ? "Attack" : "None",
                        true,
                        true,
                        fired ? cycleClip.Muzzle : null);
                }
            }
        }

        // 4a. Standard split attack slots (S5 attackStrike + S6 attackRecover), template-independent.
        // ContactIndex locks during [0, contactHold) after real launch so strike lands with hit FX / hitstop;
        // recover clip then plays smoothly back to stance while ShouldSuppressLegacyActionTail hides legacy attack_2.
        if (spec.TryGetClip(ActionClipKeys.AttackStrike, out var stageStrike) &&
            i.HasAttackEvent &&
            i.ElapsedSinceAttackTicks >= -0.05f &&
            i.WindupT <= 0.06f)
        {
            var elapsed = MathF.Max(0f, i.ElapsedSinceAttackTicks);
            var hasRec = spec.TryGetClip(ActionClipKeys.AttackRecover, out var recClip);
            ComputeStagedAttackSpans(i.AttackWindowTicks, hasRec, out var hold, out var strikeSpan, out var recSpan);
            var sIdx = UnitActionSetLogic.SelectStrikeFrame(stageStrike, elapsed, hold, strikeSpan);
            if (sIdx is { } sv)
            {
                return new ActionSamplePoseDecision(ActionClipKeys.AttackStrike, sv, "Attack", true, true, stageStrike.Muzzle);
            }

            if (hasRec && recSpan > 0.01f)
            {
                var recAge = elapsed - hold - strikeSpan;
                var rIdx = UnitActionSetLogic.SelectRecoverSegmentFrame(recClip, recAge, recSpan);
                if (rIdx is { } rv)
                {
                    // Recovery poses carry their own settling silhouette; no attack lunge body curve.
                    return new ActionSamplePoseDecision(ActionClipKeys.AttackRecover, rv, "None", true, true, null);
                }
            }
        }

        // 4. Strike window (causal: only after real AttackFxEvent launch tick; frame never advances past contact before launch).
        if (i.HasAttackEvent && i.ElapsedSinceAttackTicks >= -0.05f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks)
        {
            var elapsed = MathF.Max(0f, i.ElapsedSinceAttackTicks);
            switch (spec.Template)
            {
                case "infantry_slash" when spec.TryGetClip(ActionClipKeys.Attack, out var infClip):
                {
                    var idx = UnitActionSetLogic.SelectStrikeFrame(infClip, elapsed, 3f, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                    if (idx is { } v) return new ActionSamplePoseDecision(ActionClipKeys.Attack, v, "Attack", true, true, null);
                    break;
                }
                case "melee_strike" when spec.TryGetClip(ActionClipKeys.Attack, out var meleeClip):
                {
                    var hold = MathF.Max(2.5f, meleeClip.ContactIndex >= 3 ? 3.5f : 3f);
                    var idx = UnitActionSetLogic.SelectStrikeFrame(meleeClip, elapsed, hold, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                    if (idx is { } v) return new ActionSamplePoseDecision(ActionClipKeys.Attack, v, "Attack", true, true, null);
                    break;
                }
                case "ranged_shot":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var shotClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(shotClip, elapsed, 2.4f, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", true, true, shotClip.Muzzle);
                    }
                    break;
                }
                case "rifleman_shoot":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var rClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(rClip, elapsed, 2.2f, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", false, false, rClip.Muzzle);
                    }
                    break;
                }
                case "blackhawk_flight":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var bhClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(bhClip, elapsed, 2f, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", true, true, bhClip.Muzzle);
                    }
                    break;
                }
                case "paladin_cast":
                {
                    // 86.8.2 (S1): paladin basic attack maps to melee swing frames, never to locomotion.
                    // Prefer dedicated `attack` actionSet clip if present (future ComfyUI batch); otherwise map legacy 4-frame attackFrames.
                    if (spec.TryGetClip(ActionClipKeys.Attack, out var palAtkClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(palAtkClip, elapsed, 2.6f, MathF.Max(4f, i.AttackWindowTicks * 0.8f), includePostRecoverTail: true);
                        if (idx is { } pv) return new ActionSamplePoseDecision(ActionClipKeys.Attack, pv, "Attack", true, true, palAtkClip.Muzzle);
                    }
                    else if (i.HasLegacyAttackFrames)
                    {
                        var swingRatio = Math.Clamp(elapsed / MathF.Max(1f, i.AttackWindowTicks), 0f, 0.9999f);
                        var legacyIdx = swingRatio < 0.22f ? 1 : swingRatio < 0.62f ? 2 : 3;
                        return new ActionSamplePoseDecision(ActionClipKeys.Attack, legacyIdx, "Attack", false, false, null);
                    }
                    break;
                }
            }
        }

        // 5. Paladin pre-cast glow concentration (cooldown tail only, never on stun; no success FX emitted here).
        if (spec.Template == "paladin_cast" &&
            i.AbilityCooldownRemainingTicks > 0f &&
            i.AbilityCooldownRemainingTicks <= CastChargeLeadTicks &&
            !i.IsMoving &&
            i.WindupT <= 0.01f &&
            spec.TryGetClip(ActionClipKeys.Cast, out var chargeClip))
        {
            var ratio = 1f - i.AbilityCooldownRemainingTicks / CastChargeLeadTicks;
            return new ActionSamplePoseDecision(ActionClipKeys.Cast, UnitActionSetLogic.SelectCastChargeFrame(chargeClip, ratio), "None", true, true, null);
        }

        // 6. Heavy hit flinch pose (hit clip; never overrides strike/windup/cast).
        if (i.SecondaryMotion &&
            i.HeavyHit &&
            i.ShouldFlinch &&
            i.LocalHitAgeTicks >= 0f &&
            i.LocalHitAgeTicks < 4.5f &&
            i.WindupT <= 0.01f &&
            !(i.HasAttackEvent && i.ElapsedSinceAttackTicks >= 0f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks * 0.5f) &&
            spec.TryGetClip(ActionClipKeys.Hit, out var hitClip))
        {
            var idx = Math.Clamp((int)(i.LocalHitAgeTicks / 4.5f * hitClip.FrameCount), 0, hitClip.FrameCount - 1);
            return new ActionSamplePoseDecision(ActionClipKeys.Hit, idx, "None", true, true, null);
        }

        // 6b. Medium/light graded flinch (S7): brief first-frame recoil only, never competes with strike/windup.
        if (i.SecondaryMotion &&
            !i.HeavyHit &&
            i.MediumHit &&
            i.LocalHitAgeTicks >= 0f &&
            i.LocalHitAgeTicks < MediumHitSpanTicks &&
            i.WindupT <= 0.01f &&
            !(i.HasAttackEvent && i.ElapsedSinceAttackTicks >= 0f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks * 0.5f) &&
            spec.TryGetClip(ActionClipKeys.Hit, out var mediumHitClip))
        {
            return new ActionSamplePoseDecision(ActionClipKeys.Hit, 0, "None", true, true, null);
        }

        // 7. Predictive windup anticipation (cooldown prediction; collapses back to idle if cancelled or stunned).
        // 86.8.3 (R4): WindupProgress01 (pure time phase) drives frame ratio & gating when provided;
        // WindupT (movement-damped blend) stays for procedural body coil weight only.
        var windRatio = i.WindupProgress01 >= 0f ? Math.Clamp(i.WindupProgress01, 0f, 1f) : Math.Clamp(i.WindupT, 0f, 1f);
        if (windRatio > 0.06f)
        {
            // S4 standalone attackWindup slot takes precedence when provided (frames = pure windup poses).
            if (spec.TryGetClip(ActionClipKeys.AttackWindup, out var windupOnly))
            {
                var wIdx = UnitActionSetLogic.SelectProgressFrame(windupOnly, windRatio);
                return new ActionSamplePoseDecision(ActionClipKeys.AttackWindup, wIdx, "None", true, false, null);
            }

            var windKey = spec.Template == "rifleman_shoot" || spec.Template == "blackhawk_flight" || spec.Template == "ranged_shot"
                ? ResolveRangedClipKey(spec, i.TargetIsAir)
                : ActionClipKeys.Attack;
            if (windKey is not null && spec.TryGetClip(windKey, out var wClip))
            {
                return new ActionSamplePoseDecision(windKey, UnitActionSetLogic.SelectWindupFrame(wClip, windRatio), "None", true, false, null);
            }

            // 86.8.2: paladin (or any unit without `attack` clip) uses legacy attack_0 as windup frame (never walk).
            if (windKey == ActionClipKeys.Attack && i.HasLegacyAttackFrames)
            {
                return new ActionSamplePoseDecision(ActionClipKeys.Attack, 0, "None", true, false, null);
            }
        }

        // 8. Locomotion: S3 run for fast ground units (>=285 move speed), else S2 move cycle.
        // StrideDistancePhase (= smoothDist / stride) is normalized by the chosen clip's own FrameCount so
        // changing between move(6) and run(8) never causes N-times gait speed or phase jumps.
        if (i.IsMoving && !i.IsAirborne)
        {
            var useRunClip = i.RunClipOverride ?? (i.MoveSpeed >= RunMoveSpeedThreshold);
            if (useRunClip &&
                spec.TryGetClip(ActionClipKeys.Run, out var runClip) &&
                runClip.Loop)
            {
                var runPhase = i.StrideDistancePhase >= 0.0
                    ? i.StrideDistancePhase / runClip.FrameCount
                    : i.WalkPhase01;
                return new ActionSamplePoseDecision(ActionClipKeys.Run, UnitActionSetLogic.SelectLoopIndex(runClip, runPhase), "Walk", true, true, null);
            }

            if (spec.TryGetClip(ActionClipKeys.Move, out var moveClip) && moveClip.Loop)
            {
                var movePhase = i.StrideDistancePhase >= 0.0
                    ? i.StrideDistancePhase / moveClip.FrameCount
                    : i.WalkPhase01;
                return new ActionSamplePoseDecision(ActionClipKeys.Move, UnitActionSetLogic.SelectLoopIndex(moveClip, movePhase), "Walk", true, true, null);
            }
        }

        // Airborne locomotion for units with a dedicated wingbeat `move` clip: keep flapping while cruising,
        // slowing to a gentle continuous hover beat when holding position (never squash the whole body).
        if (i.IsAirborne &&
            !spec.SeparateRotor &&
            !(i.HasAttackEvent && i.ElapsedSinceAttackTicks >= 0f && i.ElapsedSinceAttackTicks < i.AttackWindowTicks) &&
            !(i.HasCastEvent && i.ElapsedSinceCastTicks >= 0f && i.ElapsedSinceCastTicks < i.CastWindowTicks) &&
            spec.TryGetClip(ActionClipKeys.Move, out var airMoveClip) &&
            airMoveClip.Loop)
        {
            var airPhase = i.IsMoving && i.StrideDistancePhase >= 0.0
                ? i.StrideDistancePhase / airMoveClip.FrameCount
                : i.ContinuousTick / 25.0 * 0.85;
            return new ActionSamplePoseDecision(ActionClipKeys.Move, UnitActionSetLogic.SelectLoopIndex(airMoveClip, airPhase), "Walk", true, true, null);
        }

        return fallback;
    }

    /// <summary>
    /// When a custom action sample unit has finished its custom strike/recovery segment, suppress legacy
    /// attack frames inside the remaining legacy window so walk/idle resumes instead of replaying attack_2.
    /// Iteration 86.8.1 (S2): inCastTail suppression removed — legacy 4-frame castFrames must play for the 33
    /// units whose actionSet has no `cast` clip (and never intercept real casts or paladin cast release).
    /// </summary>
    public static bool ShouldSuppressLegacyActionTail(
        UnitActionSetSpec? spec,
        bool hasAttackEvent,
        float elapsedSinceAttackTicks,
        float attackWindowTicks,
        bool hasCastEvent,
        float elapsedSinceCastTicks,
        float castWindowTicks)
    {
        _ = hasCastEvent;
        _ = elapsedSinceCastTicks;
        _ = castWindowTicks;
        if (spec is null)
        {
            return false;
        }

        var inAttackTail = hasAttackEvent && elapsedSinceAttackTicks >= 0f && elapsedSinceAttackTicks < MathF.Max(attackWindowTicks, 14f);
        return inAttackTail;
    }

    private static string? ResolveRangedClipKey(UnitActionSetSpec spec, bool targetIsAir)
    {
        var primary = targetIsAir ? ActionClipKeys.AttackAir : ActionClipKeys.AttackGround;
        var secondary = targetIsAir ? ActionClipKeys.AttackGround : ActionClipKeys.AttackAir;
        if (spec.Clips.ContainsKey(primary)) return primary;
        if (spec.Clips.ContainsKey(secondary)) return secondary;
        return spec.Clips.ContainsKey(ActionClipKeys.Attack) ? ActionClipKeys.Attack : null;
    }
}
