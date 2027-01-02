namespace BastionDuel.Core.Ui;

/// <summary>Which destructive action a confirmation dialog guards (§08 I1/I2).</summary>
public enum ConfirmKind
{
    ExitGame = 0,
    RestartBattle = 1,
    ReturnToMenu = 2,
}

/// <summary>Where a confirmation request came from (top bar, hotkey, tool slot, pause panel).</summary>
public enum ConfirmTrigger
{
    None = 0,
    TopBarExit,
    HotkeyR,
    ToolSlotRestart,
    PausePanelRestart,
    PausePanelQuit,
    PausePanelMenu,
}

/// <summary>
/// Key roles the dialog reacts to. Godot key codes are mapped to these roles by
/// the engine-side shell so this matrix stays Godot-free.
/// </summary>
public enum ConfirmKeyRole
{
    None = 0,
    Escape,
    Enter,
}

/// <summary>One button of the confirmation dialog.</summary>
public readonly record struct ConfirmDialogButton(string ActionKey, string Label, bool IsDestructive);

/// <summary>
/// Pure action matrix for the exit / restart confirmation dialog (§08
/// I1, I2). Godot-free so xUnit can test the matrix without the engine:
/// which trigger raises which dialog, which buttons each dialog offers, which
/// action a key press resolves to, and which actions are destructive.
/// </summary>
public static class ConfirmDialogLogic
{
    /// <summary>Keep playing, close the dialog.</summary>
    public const string ResumeAction = "resume";

    /// <summary>Leave the battle and go back to the main menu.</summary>
    public const string MenuAction = "menu";

    /// <summary>Quit the game.</summary>
    public const string QuitAction = "quit";

    /// <summary>Throw the current run away and start over.</summary>
    public const string RestartAction = "restart";

    /// <summary>Dismiss the dialog without doing anything.</summary>
    public const string CancelAction = "cancel";

    /// <summary>Dialog headline.</summary>
    public static string Title(ConfirmKind kind) => kind switch
    {
        ConfirmKind.ExitGame => "退出游戏？",
        ConfirmKind.RestartBattle => "放弃本局进度并重新开始？",
        ConfirmKind.ReturnToMenu => "返回主菜单？",
        _ => "确认操作",
    };

    /// <summary>Dialog body line.</summary>
    public static string Body(ConfirmKind kind) => kind switch
    {
        ConfirmKind.ExitGame => "确定要关闭游戏返回桌面吗？",
        ConfirmKind.RestartBattle => "本局进度会全部丢失，战斗将从头开始。",
        ConfirmKind.ReturnToMenu => "本局尚未结束，当前进度不会保存。",
        _ => string.Empty,
    };

    /// <summary>
    /// The action Enter (and the dialog's highlighted button) resolves to: the
    /// operation the player asked to confirm.
    /// </summary>
    public static string DefaultConfirmAction(ConfirmKind kind) => kind switch
    {
        ConfirmKind.ExitGame => QuitAction,
        ConfirmKind.RestartBattle => RestartAction,
        ConfirmKind.ReturnToMenu => MenuAction,
        _ => CancelAction,
    };

    /// <summary>Buttons of one dialog, left to right.</summary>
    public static IReadOnlyList<ConfirmDialogButton> Buttons(ConfirmKind kind) => kind switch
    {
        ConfirmKind.ExitGame => new[]
        {
            new ConfirmDialogButton(QuitAction, "退出游戏", true),
            new ConfirmDialogButton(CancelAction, "取消", false),
        },
        ConfirmKind.RestartBattle => new[]
        {
            new ConfirmDialogButton(RestartAction, "重新开始", true),
            new ConfirmDialogButton(CancelAction, "取消", false),
        },
        ConfirmKind.ReturnToMenu => new[]
        {
            new ConfirmDialogButton(MenuAction, "返回主菜单", false),
            new ConfirmDialogButton(ResumeAction, "继续对局", false),
        },
        _ => Array.Empty<ConfirmDialogButton>(),
    };

    /// <summary>
    /// Which dialog a trigger raises, or null when the trigger does not apply in
    /// the current state. The pause panel owns the input while the game is
    /// paused, so top-bar / tool-slot triggers only apply when it is not; the
    /// R hotkey stays live in both states (§08 I2).
    /// </summary>
    public static ConfirmKind? KindForTrigger(ConfirmTrigger trigger, bool paused) => trigger switch
    {
        ConfirmTrigger.HotkeyR => ConfirmKind.RestartBattle,
        ConfirmTrigger.PausePanelRestart => paused ? ConfirmKind.RestartBattle : null,
        ConfirmTrigger.PausePanelQuit => paused ? ConfirmKind.ExitGame : null,
        ConfirmTrigger.PausePanelMenu => paused ? ConfirmKind.ReturnToMenu : null,
        ConfirmTrigger.TopBarExit => paused ? null : ConfirmKind.ExitGame,
        ConfirmTrigger.ToolSlotRestart => paused ? null : ConfirmKind.RestartBattle,
        _ => null,
    };

    /// <summary>
    /// Resolve a key press against the open dialog. Returns the action key to
    /// run, or null when the key must pass through (dialog closed, or a key the
    /// dialog does not own). Escape always cancels; Enter confirms.
    /// </summary>
    public static string? ResolveKey(ConfirmKind kind, ConfirmKeyRole role, bool dialogOpen) =>
        !dialogOpen
            ? null
            : role switch
            {
                ConfirmKeyRole.Escape => CancelAction,
                ConfirmKeyRole.Enter => DefaultConfirmAction(kind),
                _ => null,
            };

    /// <summary>True when the action leaves the run or the game for good.</summary>
    public static bool IsDestructive(string actionKey) =>
        actionKey is QuitAction or RestartAction;

    /// <summary>True when the action only dismisses the dialog.</summary>
    public static bool IsCancel(string actionKey) => actionKey == CancelAction;
}
