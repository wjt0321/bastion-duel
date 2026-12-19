using Godot;

namespace BastionDuel.Game;

/// <summary>Concise rules quick-lookup cards; no interactive tutorial.</summary>
public partial class HelpPanel : Control
{
    [Signal]
    public delegate void BackRequestedEventHandler();

    public Button BackButton { get; private set; } = null!;

    public int OpeningGold { get; set; }
    public int OpeningLumber { get; set; }
    public double IncomeIntervalSeconds { get; set; }
    public double BaseIncomeRate { get; set; }
    public int PlayerActionCount { get; set; } = 17;

    private Label _buildCardBody = null!;

    private int BaseIncomePerPayout =>
        (int)Math.Floor(BaseIncomeRate * IncomeIntervalSeconds + 1e-9);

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
            "人族 / 夜精靈 / 機械 三族 1v1 · 只列关键规则与操作；完整建筑/兵种/道具/机制资料后续迁入图鉴（当前占位）",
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
            $"摧毁敌方主堡即获胜，我方主堡被毁则战败。初始 {OpeningGold} 金 / {OpeningLumber} 木，基础每 {IncomeIntervalSeconds:0.#} 秒 +{BaseIncomePerPayout} 金；主堡开局 10 秒保护。");
        _buildCardBody = AddCard(grid, "建", UiPalette.Blue, "建造与布防",
            BuildCardText(PlayerActionCount));
        AddCard(grid, "升", Color.FromHtml("#e5bc5f"), "升级：有钱即可直接升",
            "资源够且来源已建成就能直接升级。旧读条取消，场上部队保留。新建与升级完工后，首兵均要训练完整周期。执枪手两条分支二选一。");
        AddCard(grid, "路", Color.FromHtml("#5fe0cb"), "单路战线与经济",
            $"单路中央战线：所有部队沿同一条长战线推进，只攻击敌兵与主堡。首建奖励先后为20和15金。每{IncomeIntervalSeconds:0.#}秒结算收入，每25金逐档加税，占住中央战线主导再加5%。");
        AddCard(grid, "兵", Color.FromHtml("#b89df2"), "兵种与功能建筑",
            "人族：守护塔最多攻击3个目标。号角使附近友军攻速提高33%，持续60秒。远程火炮向敌方区域随机炮击。神殿有15%概率复制非传奇新兵。機械：发电站/核电厂为附近建筑与出兵提供护甲、回蓝、生命/伤害加成与维修光环；蓝/红盾发电机定期为友军附盾，抵挡敌方建筑特殊伤害。");
        AddCard(grid, "店", UiPalette.Green, "商店 · 模式 · 快捷键",
            "主菜单可分别选择我方 / 敌方种族（人族 17 项、夜精靈 13 项、機械 17 项建筑升级，各 13 兵种），并切换科技模式与核战模式。道具商店含卷轴、核弹、爆破等（人族 16 项含财宝箱 h012，夜精靈 15 项，機械 17 项含专属 I0M1 超频模块 / I0M2 能量护盾）。自动出兵按钮只控兵节奏，不再是升级前置。空格/Esc 暂停，R 重开；灰显建筑格悬停可看不可下单原因。");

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

    public void SetPlayerActionCount(int actionCount)
    {
        PlayerActionCount = actionCount;
        if (_buildCardBody is not null)
        {
            _buildCardBody.Text = BuildCardText(actionCount);
        }
    }

    private static string BuildCardText(int actionCount) =>
        $"按 {UiLayout.HotkeyHint(actionCount)} 或点底部建筑格，再在己方发光建造区左键落点。拖动建筑只改布防位置，所有建筑共用中央战线，不影响出兵路线。";

    private static Label AddCard(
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
        return bodyLabel;
    }
}
