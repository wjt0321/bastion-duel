using Godot;

namespace BastionDuel.Game;

/// <summary>
/// 87.6 motion layer: tween helpers for panel enter / exit and button press.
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

    public const float PanelEnterScale = 0.96f;
    public const float PressScale = 0.96f;

    /// <summary>M1: fade + scale a panel in. Safe to call on an already visible panel.</summary>
    public static void PanelEnter(Control? panel)
    {
        if (panel is null || !panel.IsInsideTree())
        {
            return;
        }

        panel.PivotOffset = panel.Size * 0.5f;
        if (Instant)
        {
            panel.Modulate = Colors.White;
            panel.Scale = Vector2.One;
            return;
        }

        panel.Modulate = new Color(1f, 1f, 1f, 0f);
        panel.Scale = new Vector2(PanelEnterScale, PanelEnterScale);
        var tween = panel.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(panel, "modulate:a", 1f, PanelEnterSeconds);
        tween.TweenProperty(panel, "scale", Vector2.One, PanelEnterSeconds)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }

    /// <summary>M2: fade a panel out, then run the caller's hide callback.</summary>
    public static void PanelExit(Control? panel, Action? onDone)
    {
        if (panel is null || !panel.IsInsideTree() || Instant)
        {
            onDone?.Invoke();
            return;
        }

        var tween = panel.CreateTween();
        tween.TweenProperty(panel, "modulate:a", 0f, PanelExitSeconds);
        tween.TweenCallback(Callable.From(() => onDone?.Invoke()));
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