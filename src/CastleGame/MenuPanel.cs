using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Main menu built from compact icon-placeholder cells. Each cell shows only a
/// short title/status; detailed explanations live in the floating hover HUD.
/// </summary>
public partial class MenuPanel : Control
{
    [Signal]
    public delegate void StartRequestedEventHandler();

    [Signal]
    public delegate void HelpRequestedEventHandler();

    [Signal]
    public delegate void EncyclopediaRequestedEventHandler();

    [Signal]
    public delegate void SettingsRequestedEventHandler();

    [Signal]
    public delegate void QuitRequestedEventHandler();

    public Button StartButton { get; private set; } = null!;
    public Button HelpButton { get; private set; } = null!;
    public Button EncyclopediaButton { get; private set; } = null!;
    public Button SettingsButton { get; private set; } = null!;
    public Button QuitButton { get; private set; } = null!;
    public Button TechModeButton { get; private set; } = null!;
    public bool TechModeEnabled { get; private set; }
    public Button NuclearModeButton { get; private set; } = null!;
    public bool NuclearModeEnabled { get; private set; }
    public static readonly string[] PlayableRaceIds = { "人類", "夜精靈", "機械" };
    public string PlayerRace { get; private set; } = "人類";
    public string EnemyRace { get; private set; } = "人類";
    public Button PlayerRaceButton { get; private set; } = null!;
    public Button EnemyRaceButton { get; private set; } = null!;
    public int OpeningGold { get; set; }
    public int OpeningLumber { get; set; }
    public double IncomeIntervalSeconds { get; set; }
    public double BaseIncomeRate { get; set; }
    public System.Func<string, int>? ActionCountForRace { get; set; }

    private int BaseIncomePerPayout =>
        (int)Math.Floor(BaseIncomeRate * IncomeIntervalSeconds + 1e-9);

    private readonly List<Button> _hoverButtons = new();
    private readonly Dictionary<Button, ButtonCell> _cells = new();
    private PanelContainer _menuCard = null!;
    private Label _eyebrow = null!;
    private Label _controlsHint = null!;

    public IReadOnlyList<Button> HoverButtons => _hoverButtons;

    public Rect2 CardRect => _menuCard.GetGlobalRect();

    /// <summary>True when the control sits on the left half of the menu card.</summary>
    public bool IsLeftSideControl(Control control)
    {
        var card = CardRect;
        var rect = control.GetGlobalRect();
        return rect.Position.X + rect.Size.X * 0.5f < card.Position.X + card.Size.X * 0.5f;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    private void BuildInterface()
    {
        UiKit.AddBackground(this);

        var center = new CenterContainer { Name = "MenuCenter" };
        UiKit.AddFullRect(this, center);

        _menuCard = new PanelContainer
        {
            Name = "MenuCard",
            CustomMinimumSize = new Vector2(860, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _menuCard.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.PanelBorder, 2, 34));
        center.AddChild(_menuCard);

        var content = new VBoxContainer { Name = "MenuContent" };
        content.AddThemeConstantOverride("separation", 10);
        _menuCard.AddChild(content);

        content.AddChild(new ColorRect
        {
            Name = "Accent",
            Color = UiPalette.Blue,
            CustomMinimumSize = new Vector2(0, 4),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        _eyebrow = UiKit.CreateLabel("Eyebrow", string.Empty, 20, UiPalette.Blue, center: true);
        content.AddChild(_eyebrow);
        content.AddChild(UiKit.CreateLabel(
            "Title", "BASTION DUEL", 64, UiPalette.BrightText, center: true));
        content.AddChild(UiKit.CreateLabel(
            "Subtitle", "堡垒对决 · 人族 / 夜精靈 / 機械 三族对战", 25, UiPalette.SoftText, center: true));

        content.AddChild(new Control { Name = "Gap", CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });

        var startRow = new HBoxContainer { Name = "StartRow" };
        startRow.AddThemeConstantOverride("separation", 10);
        content.AddChild(startRow);

        StartButton = CreateMenuCell(
            "StartButton",
            "战",
            UiPalette.Accent,
            "开始对局",
            $"1 人 vs AI · 从 {OpeningGold} 金 / {OpeningLumber} 木开局",
            30,
            16,
            46,
            23,
            92,
            14,
            8,
            accentStyle: true);
        StartButton.Pressed += () => EmitSignal(SignalName.StartRequested);
        startRow.AddChild(StartButton);

        var raceColumn = new VBoxContainer
        {
            Name = "RaceColumn",
            CustomMinimumSize = new Vector2(312, 0),
        };
        raceColumn.AddThemeConstantOverride("separation", 4);
        startRow.AddChild(raceColumn);

        PlayerRaceButton = CreateRaceCell("PlayerRaceButton", "我", UiPalette.Blue);
        PlayerRaceButton.Pressed += TogglePlayerRace;
        raceColumn.AddChild(PlayerRaceButton);

        EnemyRaceButton = CreateRaceCell("EnemyRaceButton", "敌", UiPalette.Red);
        EnemyRaceButton.Pressed += ToggleEnemyRace;
        raceColumn.AddChild(EnemyRaceButton);

        var grid = new GridContainer
        {
            Name = "MenuGrid",
            Columns = 2,
        };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 10);
        content.AddChild(grid);

        TechModeButton = CreateMenuCell(
            "TechModeButton", "科", UiPalette.Blue, "科技模式", string.Empty, 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        TechModeButton.Pressed += ToggleTechMode;
        grid.AddChild(TechModeButton);

        NuclearModeButton = CreateMenuCell(
            "NuclearModeButton", "核", UiPalette.Red, "核战模式", string.Empty, 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        NuclearModeButton.Pressed += ToggleNuclearMode;
        grid.AddChild(NuclearModeButton);

        EncyclopediaButton = CreateMenuCell(
            "EncyclopediaButton", "鉴", UiPalette.Green, "图鉴（占位）", "建筑 / 兵种 / 道具 / 机制", 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        EncyclopediaButton.Pressed += () => EmitSignal(SignalName.EncyclopediaRequested);
        grid.AddChild(EncyclopediaButton);

        HelpButton = CreateMenuCell(
            "HelpButton", "说", UiPalette.BlueRim, "玩法说明", "精简速查 · 规则与操作", 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        HelpButton.Pressed += () => EmitSignal(SignalName.HelpRequested);
        grid.AddChild(HelpButton);

        SettingsButton = CreateMenuCell(
            "SettingsButton", "显", Color.FromHtml("#93adc0"), "显示设置", "窗口 / 全屏 / 分辨率", 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        SettingsButton.Pressed += () => EmitSignal(SignalName.SettingsRequested);
        grid.AddChild(SettingsButton);

        QuitButton = CreateMenuCell(
            "QuitButton", "退", Color.FromHtml("#ff9d91"), "退出游戏", "关闭游戏返回桌面", 22, 14, 40, 20, 74, 10, 6, accentStyle: false);
        QuitButton.Pressed += () => EmitSignal(SignalName.QuitRequested);
        grid.AddChild(QuitButton);

        content.AddChild(new Control { Name = "Gap2", CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        _controlsHint = UiKit.CreateLabel(
            "ControlsHint",
            string.Empty,
            15,
            UiPalette.SoftText,
            wrap: true,
            center: true);
        content.AddChild(_controlsHint);
        content.AddChild(UiKit.CreateLabel(
            "ScopeHint",
            $"三族：人族 17 项 / 夜精靈 13 项 / 機械 17 项建筑升级（13 产兵 + 4 功能）· 各 13 兵种 · 菜单可选我方/敌方种族 · 15格自由布防 · {OpeningGold}金{OpeningLumber}木起手 · 可选科技/核战模式",
            14,
            UiPalette.DimText,
            wrap: true,
            center: true));

        RefreshModeCells();
        RefreshRaceCells();
    }

    private Button CreateRaceCell(string name, string emblem, Color accent)
    {
        var button = UiKit.CreateButton(name, string.Empty, 16, false);
        button.CustomMinimumSize = new Vector2(0, 44);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cells[button] = ButtonCell.Attach(
            button,
            emblem,
            accent,
            "种族",
            string.Empty,
            16,
            11,
            24,
            14,
            marginLeft: 6,
            marginRight: 6,
            marginTop: 1,
            marginBottom: 1,
            gap: 6);
        _hoverButtons.Add(button);
        return button;
    }

    private Button CreateMenuCell(
        string name,
        string emblem,
        Color accent,
        string title,
        string subtitle,
        int titleFontSize,
        int subtitleFontSize,
        int iconSize,
        int iconFontSize,
        int height,
        int marginLeftRight,
        int marginTopBottom,
        bool accentStyle)
    {
        var button = UiKit.CreateButton(name, string.Empty, titleFontSize, accentStyle);
        button.CustomMinimumSize = new Vector2(0, height);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cells[button] = ButtonCell.Attach(
            button,
            emblem,
            accent,
            title,
            subtitle,
            titleFontSize,
            subtitleFontSize,
            iconSize,
            iconFontSize,
            marginLeft: marginLeftRight,
            marginRight: marginLeftRight,
            marginTop: marginTopBottom,
            marginBottom: marginTopBottom,
            gap: 10);
        _hoverButtons.Add(button);
        return button;
    }

    private void RefreshModeCells()
    {
        _cells[TechModeButton].SetText(
            "科技模式",
            TechModeEnabled
                ? "开 · 初始封锁需研究"
                : "关 · 普通模式全解锁");
        _cells[NuclearModeButton].SetText(
            "核战模式",
            NuclearModeEnabled
                ? "开 · 上架核弹发射器"
                : "关 · 不上架 I00B");
    }

    private void ToggleTechMode()
    {
        TechModeEnabled = !TechModeEnabled;
        RefreshModeCells();
    }

    private void ToggleNuclearMode()
    {
        NuclearModeEnabled = !NuclearModeEnabled;
        RefreshModeCells();
    }

    private static string NextRace(string race)
    {
        var index = Array.IndexOf(PlayableRaceIds, race);
        return index < 0
            ? PlayableRaceIds[0]
            : PlayableRaceIds[(index + 1) % PlayableRaceIds.Length];
    }

    private static string RaceName(string race) => ZhHans.Simplify(race);

    private static string RaceSummary(string race) => race switch
    {
        "夜精靈" => "13 项 / 13 兵种",
        "機械" => "17 项 / 13 兵种（含 4 功能建筑 · 2 专属商店项）",
        _ => "17 项 / 13 兵种",
    };

    public void SelectRaces(string playerRace, string enemyRace)
    {
        PlayerRace = PlayableRaceIds.Contains(playerRace) ? playerRace : PlayableRaceIds[0];
        EnemyRace = PlayableRaceIds.Contains(enemyRace) ? enemyRace : PlayableRaceIds[0];
        RefreshRaceCells();
    }

    private void TogglePlayerRace()
    {
        PlayerRace = NextRace(PlayerRace);
        RefreshRaceCells();
    }

    private void ToggleEnemyRace()
    {
        EnemyRace = NextRace(EnemyRace);
        RefreshRaceCells();
    }

    private void RefreshRaceCells()
    {
        _eyebrow.Text = ZhHans.Simplify(
            $"正式生产 · {RaceName(PlayerRace)} vs {RaceName(EnemyRace)} · 1 人 vs AI");
        _cells[PlayerRaceButton].SetText(
            $"我方 · {RaceName(PlayerRace)}",
            $"点击切换 {RaceName(NextRace(PlayerRace))}");
        _cells[EnemyRaceButton].SetText(
            $"敌方 · {RaceName(EnemyRace)}",
            $"点击切换 {RaceName(NextRace(EnemyRace))}");
        _cells[StartButton].SetText(
            "开始对局",
            ZhHans.Simplify($"{RaceName(PlayerRace)} vs {RaceName(EnemyRace)} · {OpeningGold} 金 / {OpeningLumber} 木开局"));
        _controlsHint.Text = ZhHans.Simplify(
            $"对局内：{PlayerHotkeyHint()} 建造升级 · 鼠标悬停格子看悬浮 HUD 详情 · 选中建筑后点右下“自动出兵” · 空格或 Esc 暂停 · R 重开");
    }

    private string PlayerHotkeyHint()
    {
        var actionCount = ActionCountForRace?.Invoke(PlayerRace) ?? 17;
        return UiLayout.HotkeyHint(actionCount);
    }

    public HoverHudContent GetHoverContent(Control control)
    {
        if (control == StartButton)
        {
            return new HoverHudContent(
                "开始对局",
                ZhHans.Simplify($"正式生产 · {RaceName(PlayerRace)} vs {RaceName(EnemyRace)} · 1 人 vs AI"),
                "战",
                UiPalette.Accent,
                new[]
                {
                    new HudRow("我方种族", $"{RaceName(PlayerRace)} · {RaceSummary(PlayerRace)}"),
                    new HudRow("敌方种族", $"{RaceName(EnemyRace)} · {RaceSummary(EnemyRace)}"),
                    new HudRow("开局经济", $"{OpeningGold} 金 / {OpeningLumber} 木；基础收入每 {IncomeIntervalSeconds:0.#} 秒 +{BaseIncomePerPayout} 金"),
                    new HudRow("地图规则", "单路中央战线 · 主堡开局 10 秒保护 · 15 个建筑位"),
                    new HudRow("当前开关", $"科技模式 {(TechModeEnabled ? "开" : "关")} · 核战模式 {(NuclearModeEnabled ? "开" : "关")}"),
                },
                new[]
                {
                    new HudSection("目标", "摧毁敌方主堡即获胜；我方主堡被摧毁则战败。"),
                    new HudSection("操作", $"点击或按 {PlayerHotkeyHint()} 选择建筑，再在己方发光建造区左键落点；悬停底部格子可查看造价、收入、兵种属性、技能与不可下单原因。"),
                    new HudSection("种族", "人族 17 项建筑/升级（含财宝箱 h012）；夜精靈 13 项建筑/升级；機械 17 项建筑/升级（13 产兵线 + 4 座功能建筑 + 2 项专属商店商品），三族各 13 种产兵，均开放科技/核战/通用商店。"),
                },
                "点击开始；对局内悬停底部格子可随时查看详细数据。",
                470f,
                PlaceRight: true);
        }

        if (control == PlayerRaceButton)
        {
            return RaceHover("我方种族", PlayerRace, "我方", UiPalette.Blue, "我");
        }

        if (control == EnemyRaceButton)
        {
            return RaceHover("敌方种族", EnemyRace, "敌方", UiPalette.Red, "敌");
        }

        if (control == TechModeButton)
        {
            return new HoverHudContent(
                "科技模式",
                TechModeEnabled ? "当前：开（初始封锁，需研究 tec1–3）" : "当前：关（普通模式）",
                "科",
                UiPalette.Blue,
                new[]
                {
                    new HudRow("当前状态", TechModeEnabled ? "开启 · 开局科技 0 级" : "关闭 · 开局拥有 tec1–3"),
                    new HudRow("适用", "下一局生效；可在开局前反复切换"),
                },
                new[]
                {
                    new HudSection("关闭（默认）", "普通模式，开局即拥有 tec1–3，本族建筑没有科技硬门槛。"),
                    new HudSection("开启", "双方从 0 级开始；对局中按 T 或点底栏“科技研究”，依次研究科技帐篷 → 科技小屋 → 科技馆 → 科技馆，获得 tec1–3 后才能建造/升级对应建筑。"),
                },
                "点击切换开关；详细说明随状态更新。",
                460f,
                PlaceRight: true);
        }

        if (control == NuclearModeButton)
        {
            return new HoverHudContent(
                "核战模式",
                NuclearModeEnabled ? "当前：开（商店上架 I00B）" : "当前：关（商店不上架 I00B）",
                "核",
                UiPalette.Red,
                new[]
                {
                    new HudRow("当前状态", NuclearModeEnabled ? "开启 · 本局可用 I00B" : "关闭 · 本局禁用 I00B"),
                    new HudRow("适用", "下一局生效；AI 不购买、不建造核弹发射器"),
                },
                new[]
                {
                    new HudSection("关闭（默认）", "道具商店不上架 I00B 核弹发射器，商店该卡灰显。"),
                    new HudSection("开启", "商店上架 I00B：1200金，库存上限10、每120秒恢复1；部署施工20秒，完工每5秒发射，5秒后导弹出现并飞行10秒落地，不可拦截；落点按400/800/1200三环各结算600英雄/火焰伤害（仅伤敌方）。"),
                },
                "点击切换开关；本模式说明随状态更新。",
                460f,
                PlaceRight: true);
        }

        if (control == EncyclopediaButton)
        {
            return new HoverHudContent(
                "图鉴（占位）",
                "资料查阅入口 · 当前为占位页",
                "鉴",
                UiPalette.Green,
                new[]
                {
                    new HudRow("当前状态", "占位：尚未接入完整建筑/兵种/道具/机制资料"),
                    new HudRow("规划分类", "建筑 · 兵种 · 道具 · 机制"),
                },
                new[]
                {
                    new HudSection("之后会放什么", "三族建筑/升级、13 种产兵、商店条目与核心机制的统一查阅页，替代把所有长文塞进玩法说明。"),
                    new HudSection("现在怎么看", "底部建筑格鼠标悬停会显示造价、升级线、单位属性与技能；玩法说明已精简为速查卡片。"),
                },
                "点击进入占位页查看分类，Esc 或返回按钮回到主菜单。",
                460f,
                PlaceRight: true);
        }

        if (control == HelpButton)
        {
            return new HoverHudContent(
                "玩法说明",
                "精简速查 · 规则与操作",
                "说",
                UiPalette.BlueRim,
                new[]
                {
                    new HudRow("内容", "目标、建造/升级、单路中央战线与经济、功能建筑、商店/模式、暂停与结算"),
                    new HudRow("风格", "短卡片速查；不再堆叠超长规则墙"),
                },
                new[]
                {
                    new HudSection("建造与升级", "升级可直接下单，取消旧读条并保留场上部队。新建与升级完工后，等待完整训练周期再出兵。"),
                    new HudSection("更多资料", "详细建筑、兵种、道具与机制后续迁入图鉴；当前可先看底部建筑格悬浮 HUD。"),
                },
                "点击打开精简玩法说明；Esc 或返回按钮回到主菜单。",
                460f,
                PlaceRight: true);
        }

        if (control == SettingsButton)
        {
            return new HoverHudContent(
                "显示设置",
                "窗口 / 全屏 / 分辨率",
                "显",
                Color.FromHtml("#93adc0"),
                new[]
                {
                    new HudRow("可选项", "窗口或全屏；1280×720 / 1600×900 / 1920×1080"),
                    new HudRow("保存", "点击应用后保存到本机并立即生效"),
                },
                new[]
                {
                    new HudSection("说明", "设置只影响窗口显示；不会改变对局规则或存档。"),
                },
                "点击进入显示设置面板。",
                460f,
                PlaceRight: true);
        }

        if (control == QuitButton)
        {
            return new HoverHudContent(
                "退出游戏",
                "关闭游戏返回桌面",
                "退",
                Color.FromHtml("#ff9d91"),
                new[]
                {
                    new HudRow("动作", "立即退出游戏"),
                },
                new[]
                {
                    new HudSection("提示", "当前不会保存进行中的对局；如果只是想回主菜单，请在对局内打开暂停面板选择“返回主菜单”。"),
                },
                "点击退出游戏。",
                460f,
                PlaceRight: true);
        }

        throw new InvalidOperationException("Unknown menu hover control.");
    }

    private HoverHudContent RaceHover(string title, string current, string side, Color accent, string emblem)
    {
        var other = NextRace(current);
        return new HoverHudContent(
            title,
            ZhHans.Simplify($"{side}当前：{RaceName(current)} · 点击切换为 {RaceName(other)}"),
            emblem,
            accent,
            new[]
            {
                new HudRow("当前选择", $"{RaceName(current)} · {RaceSummary(current)}"),
                new HudRow("点击切换", $"{RaceName(other)} · {RaceSummary(other)}"),
                new HudRow("本局组合", ZhHans.Simplify($"我方 {RaceName(PlayerRace)} vs 敌方 {RaceName(EnemyRace)}")),
            },
            new[]
            {
                new HudSection("人族", "17 项建筑/升级、13 种产兵与 4 座功能建筑；商店含财宝箱 h012。"),
                new HudSection("夜精靈", "13 项建筑/升级、13 种产兵；隐身背刺、根须缠绕、毒素减速、多重射击、弹跳攻击与死亡爆破。"),
                new HudSection("機械", "17 项建筑/升级、13 种产兵与 4 座功能建筑（发电站、核电厂、蓝/红盾发电机）；手雷、防空火箭、燃烧弹、护盾与维修光环。"),
                new HudSection("通用系统", "三族均开放科技模式、核战模式 I00B 与通用道具商店；人族含财宝箱 h012，機械另有 2 项专属商品。"),
            },
            "点击切换种族；开局前可反复切换，默认 人族 vs 人族。",
            470f,
            PlaceRight: true);
    }
}
