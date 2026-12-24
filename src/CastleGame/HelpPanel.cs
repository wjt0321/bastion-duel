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
            "人族 / 夜精靈 / 機械 / 獸人 / 北方 / 精靈 六族 1v1 · 只列关键规则与操作；完整建筑/兵种/道具/机制资料后续迁入图鉴（当前占位）",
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
            "人族：守护塔600范围内最多攻击3个目标；加速号角耗7蓝，令500范围内友军攻速+33%持续60秒；远程火炮定期向敌方半场随机落点炮击，可伤地面单位、建筑与主堡；英雄神殿每座15%概率复制非传奇新兵。機械：发电站/核电厂为附近建筑与出兵提供范围护甲、回蓝、生命/伤害加成与周期净化，核电厂另有反应堆建筑回血与技师持续维修；蓝/红盾发电机每7秒为一名随机存活友军附盾，抵挡敌方建筑特殊伤害（红盾首次破盾回血回蓝并提升生命上限）。獸人：狂暴（击杀后 6 秒攻速与移速提升、受伤加深）、天罗地网（网住空中单位落地）、心灵之火（友军护甲/回血/伤害增益）、妖术（攻击触发范围减速减甲与持续法术伤害）、治疗/妖风结界（古尔丹定时召唤）与灵魂收割。北方：冷冻蘑菇（每8秒对随机敌方空中单位造成300法术伤害并眩晕5秒）、冰霜发射器/强效冰霜发射器（冻结随机敌方建筑并造成伤害，强效版溅射250范围）、零度冻结发射器（发射3枚冰球持续法伤、减速并周期眩晕定身）；冰霜装甲（自动为友军加护甲，被近战命中时冻结攻击者）、冰冻/减速（命中减速 30%）、怒吼（范围破甲 4 并减伤 30%）、动地跺（范围眩晕 3.5 秒）、寒冰爆裂（350 范围 320 法术伤害）、威压（300 范围敌方伤害 -20%）、耀目法光（800 范围友军回蓝 +30%）与寒冰吐息。精靈：正义的金色神殿（友方单位死亡 2 秒后，每座神殿 15% 概率使其原位满血复活，最多掷 2 次）、魔法之城（每 12 秒将一个随机敌方单位变羊 45 秒）、光之塔（每 3.5 秒向随机敌方单位发射光束，造成 160 法术伤害）；治疗波（自动治疗射程内最伤友军并弹跳）、梦境（攻击使目标沉睡 10 秒，受伤即醒）、连锁闪电、精灵之火（护甲 -6 持续 30 秒）、吸血（造成伤害的 10% 回复自身）、凤凰之印（+30 攻击并标记 30 秒，目标死亡时在原地召唤凤凰）、日光突击（对最多 4 个敌方飞行单位各造成 350 法术伤害并眩晕 3 秒）与相移（受伤时 2 秒内不再受伤）。");
        AddCard(grid, "店", UiPalette.Green, "商店 · 模式 · 快捷键",
            "主菜单可分别选择我方/敌方种族（人族17项、夜精靈13项、機械17项、獸人13项、北方19项、精靈16项建筑升级；人族/夜精靈/機械/獸人/精靈各13兵种，北方15兵种），并切换科技限制（关=全兵种免研究直接建；开=高级兵需按 T 逐级研究解锁）与核战模式。道具商店含卷轴、核弹、爆破等（人族16项含财宝箱，夜精靈15项，機械17项含专属超频模块/能量护盾，獸人15项，北方15项，精靈15项）；治疗卷轴在战场内选点，半径1000内有存活友军且金币足够才扣150金，法杖与修理之歌在己方半场选点。自动出兵按钮只控兵节奏，不再是升级前置。快捷键：1–9/0/F1–F9选建筑（夜精靈、獸人F1–F3，北方F1–F9，精靈F1–F6，其余F1–F7），空格或 Esc 暂停，R重开，T研究科技；灰显建筑格悬停可看不可下单原因。");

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
