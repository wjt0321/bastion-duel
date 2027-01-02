using Godot;

namespace BastionDuel.Game;

/// <summary>
/// 87.6 motion layer: tween helpers for panel enter / exit, button press and
/// card hover. The numbers live in BastionDuel.Core.Ui.UiMotionLogic (M1–M9);
/// this class only wires them to tweens.
///
/// Rules (§07): every tween runs in idle process via CreateTween(),
/// nothing touches Engine.TimeScale, and capture / probe runs jump straight to
/// the end state through <see cref="Instant"/> so screenshots never land on a
/// half-finished frame.
/// </summary>
public static class UiMotion
{
    /// <summary>True while capture / probe runs: motion jumps to the end state.</summary>
    public static bool Instant { get; set; }

    /// <summary>M1 panel enter: 180ms fade-in + 0.96 → 1.0 scale.</summary>
    public const float PanelEnterSeconds = 0.18f;

    /// <summary>M2 panel exit: 120ms fade-out.</summary>
    public const float PanelExitSeconds = 0.12f;

    /// <summary>M3 button press: 0.96 for 80ms, then 120ms spring back.</summary>
    public const float PressSeconds = 0.08f;
    public const float ReleaseSeconds = 0.12f;

    /// <summary>M4 card hover: 2px lift + edge glow over 120ms.</summary>
    public const float CardHoverSeconds = 0.12f;
    public const float CardHoverLiftPx = 2f;

    public const float PanelEnterScale = 0.96f;
    public const float PressScale = 0.96f;

    private static readonly Dictionary<ulong, Tween> PanelTweens = new();
    private static readonly Dictionary<ulong, int> ExitTokens = new();
    private static int _exitTokenCounter;

    private static ulong Key(Control panel) => panel.GetInstanceId();

    private static void KillPanelTween(Control panel)
    {
        var key = Key(panel);
        if (PanelTweens.Remove(key, out var tween) && tween.IsValid())
        {
            tween.Kill();
        }

        // Dropping the token makes any pending exit callback a no-op, so a panel
        // that is reopened mid-fade can never be hidden by the stale callback.
        ExitTokens.Remove(key);
    }

    /// <summary>M1: fade + scale a panel in. Safe to call on an already visible panel.</summary>
    public static void PanelEnter(Control? panel)
    {
        if (panel is null || !panel.IsInsideTree())
        {
            return;
        }

        KillPanelTween(panel);
        panel.PivotOffset = panel.Size * 0.5f;
        if (Instant)
        {
            panel.Modulate = Colors.White;
            panel.Scale = Vector2.One;
            return;
        }

        var key = Key(panel);
        panel.Modulate = new Color(1f, 1f, 1f, 0f);
        panel.Scale = new Vector2(PanelEnterScale, PanelEnterScale);
        var tween = panel.CreateTween();
        PanelTweens[key] = tween;
        tween.SetParallel(true);
        tween.TweenProperty(panel, "modulate:a", 1f, PanelEnterSeconds);
        tween.TweenProperty(panel, "scale", Vector2.One, PanelEnterSeconds)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(panel))
            {
                PanelTweens.Remove(key);
            }
        }));
    }

    /// <summary>M2: fade a panel out, then run the caller's hide callback.</summary>
    public static void PanelExit(Control? panel, Action? onDone)
    {
        if (panel is null || !panel.IsInsideTree() || Instant)
        {
            onDone?.Invoke();
            return;
        }

        KillPanelTween(panel);
        var key = Key(panel);
        var token = ++_exitTokenCounter;
        ExitTokens[key] = token;
        var tween = panel.CreateTween();
        PanelTweens[key] = tween;
        tween.TweenProperty(panel, "modulate:a", 0f, PanelExitSeconds);
        tween.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(panel))
            {
                return;
            }

            PanelTweens.Remove(key);
            if (!ExitTokens.TryGetValue(key, out var current) || current != token)
            {
                return;
            }

            ExitTokens.Remove(key);
            onDone?.Invoke();
        }));
    }

    /// <summary>True while a panel is still fading out (M2 in flight).</summary>
    public static bool IsExiting(Control? panel) =>
        panel is not null && GodotObject.IsInstanceValid(panel) && ExitTokens.ContainsKey(Key(panel));

    /// <summary>
    /// Drops any in-flight enter / exit tween and restores the fully visible state.
    /// Used by the synchronous reset paths (new battle, results, back to menu) that
    /// must never leave a half-faded panel behind.
    /// </summary>
    public static void CancelExit(Control? panel)
    {
        if (panel is null || !GodotObject.IsInstanceValid(panel))
        {
            return;
        }

        KillPanelTween(panel);
        panel.Modulate = Colors.White;
        panel.Scale = Vector2.One;
    }

    /// <summary>M3: press scale 0.96 then spring back.</summary>
    public static void ButtonPress(Control? button)
    {
        if (button is null || !button.IsInsideTree() || Instant)
        {
            return;
        }

        button.PivotOffset = button.Size * 0.5f;
        var tween = button.CreateTween();
        tween.TweenProperty(button, "scale", new Vector2(PressScale, PressScale), PressSeconds);
        tween.TweenProperty(button, "scale", Vector2.One, ReleaseSeconds)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }
}