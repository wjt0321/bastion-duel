using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Placeholder encyclopedia entry. It reserves the structure/categories so
/// the long-form building/unit/item/mechanic data can move here later; this
/// round does not claim that the full encyclopedia content exists yet.
/// </summary>
public partial class EncyclopediaPanel : Control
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
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);

        root.AddChild(UiKit.CreateLabel("Title", "图鉴（占位）", 44, UiPalette.BrightText));
        root.AddChild(UiKit.CreateLabel(
            "Subtitle",
            "建筑 / 兵种 / 道具 / 机制 · 资料迁入入口（当前为占位页，尚未接入完整图鉴数据）",
            19,
            UiPalette.DimText,
            wrap: true));

        var notice = new PanelContainer
        {
            Name = "PlaceholderNotice",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var noticeBox = UiKit.MakePanelBox(UiPalette.Blue, 1, 16, "#0f1d2b");
        noticeBox.CornerRadiusTopLeft = 10;
        noticeBox.CornerRadiusTopRight = 10;
        noticeBox.CornerRadiusBottomLeft = 10;
        noticeBox.CornerRadiusBottomRight = 10;
        notice.AddThemeStyleboxOverride("panel", noticeBox);
        root.AddChild(notice);
        var noticeLabel = UiKit.CreateLabel(
            "NoticeText",
            "本页仅预留图鉴分类与入口，不能替代完整图鉴。现在可先用：①主菜单“玩法说明（速查）”；②对局底部建筑格鼠标悬停的悬浮 HUD（造价、收入/返木、升级线、兵种属性与技能、不可下单原因）。",
            17,
            UiPalette.BrightText,
            wrap: true);
        noticeLabel.AddThemeConstantOverride("line_spacing", 4);
        notice.AddChild(noticeLabel);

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
            Name = "CategoryGrid",
            Columns = 2,
            CustomMinimumSize = new Vector2(1792, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
        bodyCenter.AddChild(grid);

        AddCategory(
            grid, "建", UiPalette.Blue, "建筑", "人族 17 项 · 夜精靈 13 项 · 機械 17 项 · 獸人 13 项 · 北方 19 项 · 精靈 16 项 · 納迦 16 项 · 混亂 16 项 · 不死 16 项 · 墮落 16 项",
            "人族：军营线、执枪手分支、教堂线、狮鹫线、火法师塔、魔法密室、武器实验室与 4 座功能建筑；夜精靈：猎人大厅线、阴影之屋线、月亮神殿线、石头人营线、奇迹之泉、林精之屋与攻城工厂；機械：火枪驻地线、钢弹制造厂、自爆机甲工厂、战机工厂线、魔像工厂线、坦克工厂线（含二选一分支）、电磁坦克工厂、护盾发电机线，以及发电站、核电厂 4 座功能建筑；獸人：战士大厅线、科多农场分支线、萨满帐篷线（降神殿）、巨魔小屋线（巨魔领地）、猎鹰营地、攻城工厂与兽之魂殿（3 座图腾/蛇岩功能建筑后续补充）；北方：雪狼岩线（可升冰岩、冰川）、霜爪之岩线（冰霜之爪）、冬宫、冰之圣殿线（冰霜圣殿、冰雪之旅店）、圆顶冰屋分支线（弑空堡垒／尖锥冰屋）、蓝龙巢穴线（寒冰龙殿）、猛玛山穴，以及冷冻蘑菇、冰霜发射器、强效冰霜发射器、零度冻结发射器 4 座功能建筑；精靈：魔法学校线（幽玄梦境、至尊魔法塔）、射箭场线（精灵神射手、凤凰居所）、荣誉殿堂线（长者殿）、幻影虚光线（幻影极光）、血精灵战争学院、高等精灵攻城工厂、龙鹰传送门，以及正义的金色神殿、魔法之城、光之塔 3 座功能建筑；納迦：鱼人小屋线（鱼人营地、鱼人要塞）、沼泽塘线（沼泽潭或勒奈喷泉分支）、龙龟池线（海龟神殿）、产卵场线（皇家产卵场）、娜迦之泉、翼蛇庙，以及珊瑚雕像、古代金字塔、潮汐卫士、塞壬神谕 4 座功能建筑；混亂：小恶魔分叉（恶魔猎人／异型深渊）、混沌堡垒线（大堡垒、至尊堡垒）、贪婪祭坛线（幻惑深渊）、地狱犬线（狂人祭坛）、红龙巢穴、恶魔之地、魔门，以及噩梦方尖碑、火山、毁灭之塔 3 座功能建筑；不死：亡灵巫师线（神殿、高塔）、吸血鬼线（墓地、墓地之巅）、僵尸线（污染农场、肮脏粮仓）三条三级链，屠宰场、闹鬼矿坑、龙之墓、地狱之塔 4 个独立根，以及骷髅神殿、死亡坑、腐朽之城 3 座功能建筑；墮落：堕落古树线、地狱之门线（战车、坦克、紫焱地狱火）两条三级链，虚空影龙线、虚空行者线两条二级链，地狱犬神殿、恶魔雕像、虚空神木 3 个独立根，以及痛苦之井、遗忘触手、腐败之眼 3 座功能建筑。后续迁入完整造价、施工、收入、返木、升级线与采用口径。");
        AddCategory(
            grid, "兵", Color.FromHtml("#5fe0cb"), "兵种", "人族、夜精靈、機械、獸人、精靈、混亂、不死、墮落各 13 种，北方 15 种，納迦 12 种产兵单位",
            "人族：步兵、守护者、永恒守护者、执枪手、重炮手、神枪手、十字军、圣骑士、狮鹫骑士、雷霆狮鹫骑士、火法师、迫击炮、术士；夜精靈：女猎手、游侠、亚马逊女王、德鲁伊、大德鲁伊长老、刺客、暗杀者、阿尔法、石巨人、山地巨人、精灵龙、林精、掷刃者；機械：火枪手、榴弹火枪手、掠夺者钢弹、自爆机甲、黑鹰直升机、阿帕契直升机、铁巨人、金刚魔像、轻型坦克、突击坦克、重型坦克、M1A2 战车、电磁坦克；獸人：战士、进阶战士、斧王、科多、破法科多骑士、攻防科多骑士、萨满、古尔丹、巨魔猎人、森林巨魔领主、猎鹰狙击手骑士、兽人攻城车、灵魂行者；北方：霜狼、北极熊、狼人骑士、冰霜雪人、古代雪人、寒冬骑士、冰霜法师学徒、冰霜法师、冰雪女王、冰巨人、弑空法师、愤怒的冰巨人、蓝霜之龙、寒冰咒龙、猛玛象；精靈：女巫、梦境女巫、巫师、射手、精灵神射手、凤凰精灵使、精灵战士、精灵长老战士、幻影战士、幻影长老战士、嗜血者、弩炮、龙鹰骑士（凤凰之印召唤的凤凰不计入产兵）；納迦：鱼人、鱼人战士、鱼人泰坦、毒蜥蜴、赤蛇、远古九头蛇、龙龟、深海巨龟、娜迦守护者、娜迦皇家卫队、娜迦皇后、翼蛇（皇后召唤的龙虾与九头蛇分裂体不计入产兵）。后续迁入属性、攻击、技能与触发条件。");
        AddCategory(
            grid, "具", UiPalette.Accent, "道具", "按种族 15–17 项商店条目",
            "治疗卷轴、闪电球 / 神奇法珠、被动光环四件套、双倍 / 四倍攻击、修理之歌、爆破法杖、地雷、RS-魔法、财宝箱与核弹发射器；機械另有 2 项专属商品：超频模块（全图友军攻速 +35%，20 秒）与能量护盾（全体存活友军附蓝盾）。后续迁入价格、冷却、合成与采用边界。");
        AddCategory(
            grid, "制", Color.FromHtml("#e58ad8"), "机制", "规则与采用口径",
            "经济与单路、自由布防、升级规则、科技限制、核战模式、战线主导、溅射/光环/法力与已排除项。后续从现有规则文档整理成可查阅条目。");

        var footer = new HBoxContainer { Name = "Footer" };
        footer.AddThemeConstantOverride("separation", 22);
        root.AddChild(footer);

        BackButton = UiKit.CreateButton("BackButton", "返回主菜单", 25, accent: true);
        BackButton.CustomMinimumSize = new Vector2(290, 56);
        BackButton.Pressed += () => EmitSignal(SignalName.BackRequested);
        footer.AddChild(BackButton);

        var hint = UiKit.CreateLabel(
            "FooterHint",
            "Esc 也可返回 · 占位页不包含完整图鉴资料 · 后续版本迁入",
            17,
            UiPalette.DimText,
            wrap: true);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(hint);
    }

    private static void AddCategory(
        GridContainer grid,
        string emblem,
        Color accent,
        string title,
        string count,
        string description)
    {
        var card = new PanelContainer
        {
            Name = "CategoryCard",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var box = UiKit.MakePanelBox(UiPalette.PanelBorder, 1, 24, "#0f1d2b");
        box.CornerRadiusTopLeft = 12;
        box.CornerRadiusTopRight = 12;
        box.CornerRadiusBottomLeft = 12;
        box.CornerRadiusBottomRight = 12;
        card.AddThemeStyleboxOverride("panel", box);
        grid.AddChild(card);

        var content = new VBoxContainer { Name = "CategoryContent", MouseFilter = MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 8);
        card.AddChild(content);

        var header = new HBoxContainer { Name = "CategoryHeader", MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 10);
        content.AddChild(header);

        var badge = new PanelContainer
        {
            Name = "CategoryBadge",
            CustomMinimumSize = new Vector2(40, 40),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var badgeBox = new StyleBoxFlat
        {
            BgColor = accent.Darkened(0.64f),
            BorderColor = accent.Darkened(0.12f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 0,
            ContentMarginRight = 0,
            ContentMarginTop = 0,
            ContentMarginBottom = 0,
        };
        badge.AddThemeStyleboxOverride("panel", badgeBox);
        var glyph = UiKit.CreateLabel("Glyph", emblem, 20, accent.Lightened(0.34f), center: true);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        badge.AddChild(glyph);
        header.AddChild(badge);

        var titles = new VBoxContainer { Name = "CategoryTitles", MouseFilter = MouseFilterEnum.Ignore };
        titles.AddThemeConstantOverride("separation", 0);
        titles.AddChild(UiKit.CreateLabel("CategoryTitle", title, 26, UiPalette.BrightText));
        titles.AddChild(UiKit.CreateLabel("CategoryCount", count, 16, accent.Lightened(0.20f)));
        header.AddChild(titles);

        var body = UiKit.CreateLabel("CategoryBody", description, 18, UiPalette.SoftText, wrap: true);
        body.AddThemeConstantOverride("line_spacing", 6);
        content.AddChild(body);
        content.AddChild(UiKit.CreateLabel(
            "CategoryStatus",
            "资料迁入中 · 占位",
            15,
            UiPalette.DimText));
    }
}
