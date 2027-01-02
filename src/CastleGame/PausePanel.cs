using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>The single pause panel opened by both Space and Escape.</summary>
public partial class PausePanel : Control
{
    [Signal]
    public delegate void ResumeRequestedEventHandler();

    [Signal]
    public delegate void RestartRequestedEventHandler();

    [Signal]
    public delegate void MenuRequestedEventHandler();

    public Button ResumeButton { get; private set; } = null!;
    public Button RestartButton { get; private set; } = null!;
    public Button MenuButton { get; private set; } = null!;

    private Label _statsLabel = null!;
    private Label _hintLabel = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    public void SetRestartMode(bool isDailyChallenge, bool isExpedition)
    {
        var special = isDailyChallenge || isExpedition;
        if (RestartButton is not null)
        {
            RestartButton.Text = special ? "重新开始本局" : "重新开始（新 seed）";
        }

        if (_hintLabel is not null)
        {
            _hintLabel.Text = isDailyChallenge
                ? "暂停只阻止对局推进：战斗、经济、AI、技能计时与建造／升级输入停止。按 R 或下方按钮将以今日固定种子、种族与词条重开今日挑战。"
                : isExpedition
                    ? "暂停只阻止对局推进。按 R 或下方按钮将重打当前远征关卡，保留已选祝福与关卡进度（不会变回普通局）。"
                    : "暂停只阻止对局推进：战斗、经济、AI、技能计时与建造／升级输入停止；继续后不补算暂停期间的时间。按 R 仍可重开（新 seed）。";
        }
    }

    public void UpdateStats(BattleSimulation sim)
    {
        if (_statsLabel is null)
        {
            return;
        }

        _statsLabel.Text =
            $"对局 {FormatClock(sim.ElapsedSeconds)} · 你的主堡 {Math.Ceiling(sim.Player.CastleHp):0}／{sim.Player.CastleMaxHp} · " +
            $"敌方主堡 {Math.Ceiling(sim.Enemy.CastleHp):0}／{sim.Enemy.CastleMaxHp} · 击杀 {sim.Player.Kills} · 损失 {sim.Player.UnitsLost}";
    }

    private void BuildInterface()
    {
        var center = new CenterContainer { Name = "PauseCenter" };
        UiKit.AddFullRect(this, center);

        var card = new PanelContainer
        {
            Name = "PauseCard",
            CustomMinimumSize = new Vector2(920, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(46f, 46f));
        center.AddChild(card);

        var content = new VBoxContainer { Name = "PauseContent" };
        content.AddThemeConstantOverride("separation", 14);
        card.AddChild(content);

        content.AddChild(UiKit.CreateLabel(
            "Eyebrow", "对局已停止", 21, UiPalette.Blue, center: true));
        content.AddChild(UiKit.CreateLabel(
            "Title", "已暂停", 46, UiPalette.BrightText, center: true, title: true));

        _statsLabel = UiKit.CreateLabel("Stats", string.Empty, 21, UiPalette.SoftText, wrap: true, center: true);
        content.AddChild(_statsLabel);

        _hintLabel = UiKit.CreateLabel(
            "Hint",
            "暂停只阻止对局推进：战斗、经济、AI、技能计时与建造／升级输入停止；继续后不补算暂停期间的时间。按 R 仍可重开（新 seed）。",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true);
        content.AddChild(_hintLabel);

        content.AddChild(new Control { Name = "Gap", CustomMinimumSize = new Vector2(0, 8), MouseFilter = MouseFilterEnum.Ignore });

        ResumeButton = CreateActionButton("ResumeButton", "继续对局", 26, accent: true);
        UiKit.ApplyButtonIcon(ResumeButton, "icon_resume", 32, leftMargin: 238);
        ResumeButton.Pressed += () => EmitSignal(SignalName.ResumeRequested);
        content.AddChild(ResumeButton);

        RestartButton = CreateActionButton("RestartButton", "重新开始（新 seed）", 26, accent: false);
        UiKit.ApplyButtonIcon(RestartButton, "icon_restart", 28, leftMargin: 238);
        RestartButton.Pressed += () => EmitSignal(SignalName.RestartRequested);
        content.AddChild(RestartButton);

        MenuButton = CreateActionButton("MenuButton", "返回主菜单", 26, accent: false);
        UiKit.ApplyButtonIcon(MenuButton, "icon_menu", 28, leftMargin: 238);
        MenuButton.Pressed += () => EmitSignal(SignalName.MenuRequested);
        content.AddChild(MenuButton);

        content.AddChild(UiKit.CreateLabel(
            "Footer",
            "空格 / Esc 也可继续；暂停时按 R 仍可重开；重新开始会放弃本局进度并重新开局。",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true));
    }

    private static Button CreateActionButton(string name, string text, int fontSize, bool accent)
    {
        var button = UiKit.CreateButton(name, text, fontSize, accent);
        button.CustomMinimumSize = new Vector2(0, 64);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    private static string FormatClock(double seconds)
    {
        var whole = Math.Max(0, (int)Math.Floor(seconds));
        return $"{whole / 60:00}:{whole % 60:00}";
    }
}
