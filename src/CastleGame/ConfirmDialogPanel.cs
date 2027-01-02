using BastionDuel.Core.Ui;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Modal confirmation dialog for the destructive actions of §08 I1/I2
/// (leaving the game / restarting the battle). The action matrix lives in
/// BastionDuel.Core.Ui.ConfirmDialogLogic so it can be unit-tested without the
/// engine; this class only draws it and reports the chosen action.
/// </summary>
public partial class ConfirmDialogPanel : Control
{
    private ColorRect _backdrop = null!;
    private PanelContainer _card = null!;
    private Label _titleLabel = null!;
    private Label _bodyLabel = null!;
    private HBoxContainer _buttonRow = null!;
    private ConfirmKind _kind = ConfirmKind.ExitGame;

    /// <summary>Raised with the dialog kind and the chosen action key.</summary>
    public event Action<ConfirmKind, string>? Chosen;

    /// <summary>True while the dialog is on screen.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Kind of dialog currently shown.</summary>
    public ConfirmKind Kind => _kind;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = HudOverlayPolicy.ConfirmDialogZIndex;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _backdrop = new ColorRect
        {
            Name = "ConfirmBackdrop",
            // 87.6 M9: backdrop dims to 40% (was a near-opaque 88%).
            Color = new Color(UiPalette.Ink, (float)UiMotionLogic.ConfirmBackdropMaxAlpha),
            MouseFilter = MouseFilterEnum.Stop,
        };
        UiKit.AddFullRect(this, _backdrop);
        _backdrop.GuiInput += OnBackdropInput;

        var center = new CenterContainer { Name = "ConfirmCenter" };
        UiKit.AddFullRect(this, center);

        _card = new PanelContainer
        {
            Name = "ConfirmCard",
            CustomMinimumSize = new Vector2(560, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(40f, 34f));
        center.AddChild(_card);

        var content = new VBoxContainer { Name = "ConfirmContent" };
        content.AddThemeConstantOverride("separation", 12);
        _card.AddChild(content);

        _titleLabel = UiKit.CreateLabel("ConfirmTitle", string.Empty, 26, UiPalette.BrightText, center: true, title: true);
        content.AddChild(_titleLabel);

        _bodyLabel = UiKit.CreateLabel("ConfirmBody", string.Empty, 15, UiPalette.SoftText, wrap: true, center: true);
        content.AddChild(_bodyLabel);

        _buttonRow = new HBoxContainer { Name = "ConfirmButtons" };
        _buttonRow.AddThemeConstantOverride("separation", 12);
        _buttonRow.Alignment = BoxContainer.AlignmentMode.Center;
        content.AddChild(_buttonRow);

        Visible = false;
    }

    /// <summary>Opens the dialog for one kind of confirmation.</summary>
    public void Show(ConfirmKind kind)
    {
        _kind = kind;
        _titleLabel.Text = ConfirmDialogLogic.Title(kind);
        _bodyLabel.Text = ConfirmDialogLogic.Body(kind);
        RebuildButtons(kind);
        UiMotion.CancelExit(this);
        Modulate = Colors.White;
        MouseFilter = MouseFilterEnum.Stop;
        IsOpen = true;
        Visible = true;

        // 87.6 M9: card enters like a panel (180ms), backdrop dims 0 → 40% with it.
        if (UiMotion.Instant)
        {
            _backdrop.Color = new Color(UiPalette.Ink, (float)UiMotionLogic.ConfirmBackdropMaxAlpha);
            _card.Modulate = Colors.White;
            _card.Scale = Vector2.One;
            return;
        }

        _backdrop.Color = new Color(UiPalette.Ink, 0f);
        UiMotion.PanelEnter(_card);
        var tween = _backdrop.CreateTween();
        tween.TweenProperty(
            _backdrop,
            "color:a",
            (float)UiMotionLogic.ConfirmBackdropMaxAlpha,
            (float)UiMotionLogic.ConfirmEnterSeconds);
    }

    /// <summary>Closes the dialog without choosing anything.</summary>
    public new void Hide()
    {
        if (!IsOpen && !Visible)
        {
            return;
        }

        // Input blocking stops at once; the 120ms fade-out (M2) only affects pixels.
        IsOpen = false;
        MouseFilter = MouseFilterEnum.Ignore;
        UiMotion.PanelExit(this, () =>
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Visible = false;
            }
        });
    }

    /// <summary>
    /// Offers a key press to the dialog. Returns true when the dialog consumed
    /// the key (Escape cancels, Enter confirms).
    /// </summary>
    public bool HandleKey(InputEventKey key)
    {
        if (!IsOpen)
        {
            return false;
        }

        var action = ConfirmDialogLogic.ResolveKey(_kind, MapRole(key), IsOpen);
        if (action is null)
        {
            return false;
        }

        Choose(action);
        return true;
    }

    private void RebuildButtons(ConfirmKind kind)
    {
        foreach (var child in _buttonRow.GetChildren())
        {
            _buttonRow.RemoveChild(child);
            child.QueueFree();
        }

        var defaultAction = ConfirmDialogLogic.DefaultConfirmAction(kind);
        foreach (var spec in ConfirmDialogLogic.Buttons(kind))
        {
            var button = UiKit.CreateButton(
                "ConfirmButton_" + spec.ActionKey,
                spec.Label,
                18,
                accent: spec.ActionKey == defaultAction);
            button.CustomMinimumSize = new Vector2(148, 42);
            button.FocusMode = FocusModeEnum.None;
            button.Pressed += () => Choose(spec.ActionKey);
            _buttonRow.AddChild(button);
        }
    }

    private void Choose(string actionKey)
    {
        var kind = _kind;
        Hide();
        Chosen?.Invoke(kind, actionKey);
    }

    private void OnBackdropInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            Choose(ConfirmDialogLogic.CancelAction);
        }
    }

    private static ConfirmKeyRole MapRole(InputEventKey key)
    {
        if (key.Keycode == Key.Escape)
        {
            return ConfirmKeyRole.Escape;
        }

        if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter)
        {
            return ConfirmKeyRole.Enter;
        }

        return ConfirmKeyRole.None;
    }
}
