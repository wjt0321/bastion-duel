using System.Text.Json;

namespace BastionDuel.Game;

public readonly record struct ActionOffset(float X, float Y);

public static class ActionClipKeys
{
    public const string Move = "move";
    public const string Attack = "attack";
    public const string AttackAir = "attackAir";
    public const string AttackGround = "attackGround";
    public const string Cast = "cast";
    public const string CastInterrupt = "castInterrupt";
    public const string Hit = "hit";
    public const string Rotor = "rotor";
    public const string Crash = "crash";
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
        float recoverSpanTicks)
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
        if (recElapsed >= recoverSpanTicks || clip.RecoverIndex <= clip.ContactIndex)
        {
            return null;
        }

        return SelectWeightedSubRange(
            clip.Weights,
            clip.ContactIndex + 1,
            Math.Min(clip.FrameCount, clip.RecoverIndex + 1),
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
        float recoverSpanTicks)
    {
        if (effectiveElapsedSinceLaunchTicks >= 0f)
        {
            return SelectStrikeFrame(clip, effectiveElapsedSinceLaunchTicks, contactHoldTicks, recoverSpanTicks);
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
    double ContinuousTick);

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

        // 2. Paladin real cast release segment (only after actual cast event; never replays glow-up).
        if (spec.Template == "paladin_cast" &&
            spec.TryGetClip(ActionClipKeys.Cast, out var castClip) &&
            i.HasCastEvent &&
            i.ElapsedSinceCastTicks >= -0.5f)
        {
            var release = UnitActionSetLogic.SelectCastReleaseFrame(castClip, MathF.Max(0f, i.ElapsedSinceCastTicks), i.CastWindowTicks * 0.72f);
            if (release is { } relIdx)
            {
                return new ActionSamplePoseDecision(ActionClipKeys.Cast, relIdx, "Cast", true, true, null);
            }
        }

        // 3. Mortar reload / railgun charge & fire cycle (launch-locked contact frame).
        if ((spec.Template == "mortar_reload" || spec.Template == "railgun_tank") &&
            spec.TryGetClip(ActionClipKeys.Attack, out var cycleClip))
        {
            var elapsed = i.HasAttackEvent ? i.ElapsedSinceAttackTicks : -1f;
            var isPreRollWindow = elapsed < 0f && i.RemainingCooldownTicks > 0f && i.RemainingCooldownTicks <= PreRollLeadTicks;
            var cycle = UnitActionSetLogic.SelectReloadCycleFrame(cycleClip, MathF.Max(0f, i.RemainingCooldownTicks), PreRollLeadTicks, elapsed, 2.4f, 8f);
            if (cycle is { } cIdx)
            {
                var fired = !isPreRollWindow && elapsed >= 0f;
                return new ActionSamplePoseDecision(
                    ActionClipKeys.Attack,
                    cIdx,
                    fired ? "Attack" : "None",
                    true,
                    true,
                    fired ? cycleClip.Muzzle : null);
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
                    var idx = UnitActionSetLogic.SelectStrikeFrame(infClip, elapsed, 3f, MathF.Max(4f, i.AttackWindowTicks * 0.8f));
                    if (idx is { } v) return new ActionSamplePoseDecision(ActionClipKeys.Attack, v, "Attack", true, true, null);
                    break;
                }
                case "melee_strike" when spec.TryGetClip(ActionClipKeys.Attack, out var meleeClip):
                {
                    var hold = MathF.Max(2.5f, meleeClip.ContactIndex >= 3 ? 3.5f : 3f);
                    var idx = UnitActionSetLogic.SelectStrikeFrame(meleeClip, elapsed, hold, MathF.Max(4f, i.AttackWindowTicks * 0.8f));
                    if (idx is { } v) return new ActionSamplePoseDecision(ActionClipKeys.Attack, v, "Attack", true, true, null);
                    break;
                }
                case "ranged_shot":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var shotClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(shotClip, elapsed, 2.4f, MathF.Max(4f, i.AttackWindowTicks * 0.8f));
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", true, true, shotClip.Muzzle);
                    }
                    break;
                }
                case "rifleman_shoot":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var rClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(rClip, elapsed, 2.2f, MathF.Max(4f, i.AttackWindowTicks * 0.8f));
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", false, false, rClip.Muzzle);
                    }
                    break;
                }
                case "blackhawk_flight":
                {
                    var key = ResolveRangedClipKey(spec, i.TargetIsAir);
                    if (key is not null && spec.TryGetClip(key, out var bhClip))
                    {
                        var idx = UnitActionSetLogic.SelectStrikeFrame(bhClip, elapsed, 2f, MathF.Max(4f, i.AttackWindowTicks * 0.8f));
                        if (idx is { } v) return new ActionSamplePoseDecision(key, v, "Attack", true, true, bhClip.Muzzle);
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

        // 7. Predictive windup anticipation (cooldown prediction; collapses back to idle if cancelled or stunned).
        if (i.WindupT > 0.06f)
        {
            var windKey = spec.Template == "rifleman_shoot" || spec.Template == "blackhawk_flight" || spec.Template == "ranged_shot"
                ? ResolveRangedClipKey(spec, i.TargetIsAir)
                : ActionClipKeys.Attack;
            if (windKey is not null && spec.TryGetClip(windKey, out var wClip))
            {
                return new ActionSamplePoseDecision(windKey, UnitActionSetLogic.SelectWindupFrame(wClip, i.WindupT), "None", true, false, null);
            }
        }

        // 8. Tracked locomotion (railgun tank track cycle driven by ground distance, not wall clock).
        if (i.IsMoving && !i.IsAirborne && spec.TryGetClip(ActionClipKeys.Move, out var moveClip) && moveClip.Loop)
        {
            return new ActionSamplePoseDecision(ActionClipKeys.Move, UnitActionSetLogic.SelectLoopIndex(moveClip, i.WalkPhase01), "Walk", true, true, null);
        }

        return fallback;
    }

    /// <summary>
    /// When a custom action sample unit has finished its custom strike/recovery or release segment, suppress legacy
    /// attack/cast frames inside the remaining legacy window so walk/idle resumes instead of replaying attack_2 or cast_0.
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
        if (spec is null)
        {
            return false;
        }

        var inAttackTail = hasAttackEvent && elapsedSinceAttackTicks >= 0f && elapsedSinceAttackTicks < MathF.Max(attackWindowTicks, 14f);
        var inCastTail = hasCastEvent && elapsedSinceCastTicks >= 0f && elapsedSinceCastTicks < castWindowTicks;
        return inAttackTail || inCastTail;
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
