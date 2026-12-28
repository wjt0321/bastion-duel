using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>Roguelite 3-choice blessing picker displayed between Expedition stages.</summary>
public partial class BlessingSelectPanel : Control
{
    [Signal]
    public delegate void BlessingChosenEventHandler(string blessingId);

    [Signal]
    public delegate void AbandonRequestedEventHandler();

    private Label _subtitleLabel = null!;
    private Label _ownedLabel = null!;
    private HBoxContainer _cardsRow = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    public void ShowChoices(ExpeditionRunState run)
    {
        if (_cardsRow is null)
        {
            return;
        }

        var nextIdx = Math.Min(run.CurrentStageIndex + 1, run.Stages.Count - 1);
        var nextStage = run.Stages[nextIdx];
        var diffName = nextStage.Difficulty switch
        {
            AiDifficulty.Casual => "休闲 AI",
            AiDifficulty.Hard => "困难 AI",
            _ => "标准 AI",
        };
        _subtitleLabel.Text =
            $"已突破第 {run.CurrentStageIndex + 1}/{run.Stages.Count} 关 · 下一关：第 {nextStage.StageNumber}/{nextStage.TotalStages} 关" +
            $"（{nextStage.StageLabel} · 敌方：{ZhHans.Simplify(nextStage.EnemyRace)} · {diffName}）";
        _ownedLabel.Text = run.ActiveBlessings.Count > 0
            ? "已拥有祝福：" + string.Join(" · ", run.ActiveBlessings.Select(b => b.Title))
            : "已拥有祝福：暂无（从下方 3 项中选择 1 项强化你的远征军）";

        foreach (var child in _cardsRow.GetChildren().ToArray())
        {
            _cardsRow.RemoveChild(child);
            child.QueueFree();
        }

        var choices = run.RollBlessingChoices(3);
        foreach (var blessing in choices)
        {
            _cardsRow.AddChild(BuildBlessingCard(blessing));
        }

        Visible = true;
    }

    private void BuildInterface()
    {
        var backdrop = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0.03f, 0.06f, 0.10f, 0.88f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        UiKit.AddFullRect(this, backdrop);

        var center = new CenterContainer { Name = "Center" };
        UiKit.AddFullRect(this, center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            CustomMinimumSize = new Vector2(1260, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        frame.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.Accent.ToHtml(false), 3, 38));
        center.AddChild(frame);

        var root = new VBoxContainer { Name = "Root" };
        root.AddThemeConstantOverride("separation", 16);
        frame.AddChild(root);

        root.AddChild(UiKit.CreateLabel("Title", "远征捷报 · 选择一项祝福", 46, UiPalette.Accent, center: true));
        _subtitleLabel = UiKit.CreateLabel("Subtitle", string.Empty, 20, UiPalette.BrightText, wrap: true, center: true);
        root.AddChild(_subtitleLabel);
        _ownedLabel = UiKit.CreateLabel("Owned", string.Empty, 17, UiPalette.SoftText, wrap: true, center: true);
        root.AddChild(_ownedLabel);

        _cardsRow = new HBoxContainer { Name = "CardsRow" };
        _cardsRow.AddThemeConstantOverride("separation", 20);
        root.AddChild(_cardsRow);

        var footer = new CenterContainer { Name = "Footer" };
        root.AddChild(footer);
        var abandon = UiKit.CreateButton("AbandonButton", "放弃远征并返回主菜单", 20, accent: false);
        abandon.CustomMinimumSize = new Vector2(300, 48);
        abandon.Pressed += () => EmitSignal(SignalName.AbandonRequested);
        footer.AddChild(abandon);
    }

    private Control BuildBlessingCard(ExpeditionBlessing blessing)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(340, 260),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox("#4f7da0", 2, 22, "#102030"));

        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 12);
        card.AddChild(col);

        col.AddChild(UiKit.CreateLabel("Tag", blessing.Subtitle, 16, UiPalette.Blue, center: true));
        col.AddChild(UiKit.CreateLabel("Name", blessing.Title, 30, UiPalette.Accent, center: true));
        var desc = UiKit.CreateLabel("Desc", blessing.Description, 18, UiPalette.SoftText, wrap: true, center: true);
        desc.SizeFlagsVertical = SizeFlags.ExpandFill;
        desc.VerticalAlignment = VerticalAlignment.Center;
        col.AddChild(desc);

        var pick = UiKit.CreateButton($"Pick_{blessing.Id}", "选择此祝福", 20, accent: true);
        pick.CustomMinimumSize = new Vector2(0, 50);
        var id = blessing.Id;
        pick.Pressed += () => EmitSignal(SignalName.BlessingChosen, id);
        col.AddChild(pick);
        return card;
    }
}
