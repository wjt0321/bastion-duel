using Godot;

namespace BastionDuel.Game;

/// <summary>Concise rules quick-lookup cards; no interactive tutorial.</summary>
public partial class HelpPanel : Control
{
    [Signal]
    public delegate void BackRequestedEventHandler();

    public Button BackButton { get; private set; } = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    private void BuildInterface()
    {
        UiKit.AddBackground(this);

        var margin = new MarginContainer { Name = "Margin" };
        UiKit.AddFullRect(this, margin);
        margin.AddThemeConstantOverride("margin_left", 64);
        margin.AddThemeConstantOverride("margin_right", 64);
        margin.AddThemeConstantOverride("margin_top", 42);
        margin.AddThemeConstantOverride("margin_bottom", 34);

        var root = new VBoxContainer { Name = "Root" };
        root.AddThemeConstantOverride("separation", 10);
        margin.AddChild(root);

        root.AddChild(UiKit.CreateLabel("Title", "玩法说明（速查）", 44, UiPalette.BrightText));
        root.AddChild(UiKit.CreateLabel(
            "Subtitle",
            "完整人族 1v1 · 只列关键规则与操作；完整建筑/兵种/道具/机制资料后续迁入图鉴（当前占位）",
            19,
            UiPalette.DimText,
            wrap: true));

        var bodyViewport = new ScrollContainer
        {
            Name = "BodyViewport",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(bodyViewport);

        var bodyCenter = new CenterContainer
        {
            Name = "BodyCenter",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bodyViewport.AddChild(bodyCenter);

        var grid = new GridContainer
        {
            Name = "QuickCards",
            Columns = 3,
            CustomMinimumSize = new Vector2(1792, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
        bodyCenter.AddChild(grid);

        AddCard(grid, "战", UiPalette.Accent, "目标与开局",
            "摧毁敌方主堡即获胜，我方主堡被毁则战败。初始 250 金 / 125 木，基础每 10 秒 +5 金；主堡开局 10 秒保护。");
        AddCard(grid, "建", UiPalette.Blue, "建造与布防",
            "按 1–9 / 0 / F1–F7 或点底部建筑格，再在己方发光建造区左键落点。拖动建筑可换位/换路，只影响之后新出的兵。");
        AddCard(grid, "升", Color.FromHtml("#e5bc5f"), "升级：有钱即可直接升",
            "无需先关闭自动出兵：资源够且来源已建成就能直接升级。升级会取消当前出兵读条，完工立即产出高级兵，已在场单位保留；执枪手两条分支二选一。");
        AddCard(grid, "路", Color.FromHtml("#5fe0cb"), "两路与经济",
            "上下两路独立出兵与索敌，共同攻击敌方主堡；常规单位只打敌方单位和主堡，不打敌方建筑。建筑按各自权重计入每 10 秒收入并返木；同时主导两路 +5%。");
        AddCard(grid, "兵", Color.FromHtml("#b89df2"), "兵种与功能建筑",
            "13 种产兵技能由核心自动触发。4 座功能建筑：守护塔（3 目标）、加速号角（+33% 攻速）、远程火炮（越线炮击主堡）、英雄神殿（15% 复制新兵）。传说建筑占 1 食物，初始上限 1。");
        AddCard(grid, "店", UiPalette.Green, "商店 · 模式 · 快捷键",
            "道具商店含卷轴、核弹、爆破等 16 项；主菜单可选科技模式与核战模式。自动出兵按钮只控兵节奏，不再是升级前置。空格/Esc 暂停，R 重开；灰显建筑格悬停可看不可下单原因。");

        var footer = new HBoxContainer { Name = "Footer" };
        footer.AddThemeConstantOverride("separation", 22);
        root.AddChild(footer);

        BackButton = UiKit.CreateButton("BackButton", "返回主菜单", 25, accent: true);
        BackButton.CustomMinimumSize = new Vector2(290, 56);
        BackButton.Pressed += () => EmitSignal(SignalName.BackRequested);
        footer.AddChild(BackButton);

        var hint = UiKit.CreateLabel(
            "FooterHint",
            "Esc 也可返回 · 底部建筑格鼠标悬停看悬浮 HUD 详情 · 图鉴资料后续开放",
            18,
            UiPalette.DimText,
            wrap: true);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(hint);
    }

    private static void AddCard(
        GridContainer grid,
        string emblem,
        Color accent,
        string heading,
        string body)
    {
        var card = new PanelContainer
        {
            Name = "QuickCard",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var box = UiKit.MakePanelBox(UiPalette.PanelBorder, 1, 22, "#0f1d2b");
        box.CornerRadiusTopLeft = 12;
        box.CornerRadiusTopRight = 12;
        box.CornerRadiusBottomLeft = 12;
        box.CornerRadiusBottomRight = 12;
        card.AddThemeStyleboxOverride("panel", box);
        grid.AddChild(card);

        var content = new VBoxContainer { Name = "CardContent", MouseFilter = MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 7);
        card.AddChild(content);

        var header = new HBoxContainer { Name = "CardHeader", MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 9);
        content.AddChild(header);

        var badge = new PanelContainer
        {
            Name = "CardBadge",
            CustomMinimumSize = new Vector2(34, 34),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var badgeBox = new StyleBoxFlat
        {
            BgColor = accent.Darkened(0.66f),
            BorderColor = accent.Darkened(0.12f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 0,
            ContentMarginRight = 0,
            ContentMarginTop = 0,
            ContentMarginBottom = 0,
        };
        badge.AddThemeStyleboxOverride("panel", badgeBox);
        var glyph = UiKit.CreateLabel("Glyph", emblem, 18, accent.Lightened(0.34f), center: true);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        badge.AddChild(glyph);
        header.AddChild(badge);

        var title = UiKit.CreateLabel("CardTitle", heading, 23, accent.Lightened(0.16f), wrap: true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(title);

        var bodyLabel = UiKit.CreateLabel("CardBody", body, 18, UiPalette.SoftText, wrap: true);
        bodyLabel.AddThemeConstantOverride("line_spacing", 6);
        content.AddChild(bodyLabel);
    }
}
