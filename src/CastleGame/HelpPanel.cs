using Godot;

namespace BastionDuel.Game;

/// <summary>Structured, tabbed quick-reference help panel.</summary>
public partial class HelpPanel : Control
{
    [Signal]
    public delegate void BackRequestedEventHandler();

    [Signal]
    public delegate void OnboardingResetRequestedEventHandler();

    public Button BackButton { get; private set; } = null!;
    public Button ResetOnboardingButton { get; private set; } = null!;

    public int OpeningGold { get; set; }
    public int OpeningLumber { get; set; }
    public double IncomeIntervalSeconds { get; set; }
    public double BaseIncomeRate { get; set; }
    public int PlayerActionCount { get; set; } = 17;

    private readonly Button[] _tabButtons = new Button[3];
    private readonly Control[] _tabPages = new Control[3];
    private Label? _buildCardBody;
    private int _activeTab;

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
        margin.AddThemeConstantOverride("margin_left", 72);
        margin.AddThemeConstantOverride("margin_right", 72);
        margin.AddThemeConstantOverride("margin_top", 40);
        margin.AddThemeConstantOverride("margin_bottom", 34);

        var root = new VBoxContainer { Name = "Root" };
        root.AddThemeConstantOverride("separation", 16);
        margin.AddChild(root);

        var header = new VBoxContainer { Name = "Header" };
        header.AddThemeConstantOverride("separation", 6);
        root.AddChild(header);

        header.AddChild(UiKit.CreateLabel("Title", "玩法说明", 40, UiPalette.BrightText));
        header.AddChild(UiKit.CreateLabel(
            "Subtitle",
            "1v1 单路攻城速查 · 完整十族建筑、兵种属性与 7×8 克制矩阵请前往主菜单「十族图鉴」查看",
            18,
            UiPalette.DimText,
            wrap: true));

        var tabBar = new HBoxContainer { Name = "TabBar" };
        tabBar.AddThemeConstantOverride("separation", 12);
        root.AddChild(tabBar);

        var tabLabels = new[] { "快速上手", "模式与系统", "快捷键一览" };
        for (var i = 0; i < tabLabels.Length; i++)
        {
            var tabIndex = i;
            var btn = new Button
            {
                Name = $"Tab{i}",
                Text = tabLabels[i],
                CustomMinimumSize = new Vector2(184, 46),
                FocusMode = FocusModeEnum.None,
            };
            btn.AddThemeFontSizeOverride("font_size", 19);
            btn.Pressed += () => SwitchTab(tabIndex);
            _tabButtons[i] = btn;
            tabBar.AddChild(btn);
        }

        var divider = new ColorRect
        {
            Name = "HeaderDivider",
            Color = Color.FromHtml("#294257"),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(divider);

        var bodyViewport = new ScrollContainer
        {
            Name = "BodyViewport",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(bodyViewport);

        var pageWrapper = new VBoxContainer
        {
            Name = "PageWrapper",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        pageWrapper.AddThemeConstantOverride("separation", 16);
        bodyViewport.AddChild(pageWrapper);

        _tabPages[0] = BuildQuickStartTab();
        _tabPages[1] = BuildModesTab();
        _tabPages[2] = BuildShortcutsTab();
        foreach (var page in _tabPages)
        {
            pageWrapper.AddChild(page);
        }

        SwitchTab(0);

        var footer = new HBoxContainer { Name = "Footer" };
        footer.AddThemeConstantOverride("separation", 24);
        root.AddChild(footer);

        BackButton = UiKit.CreateButton("BackButton", "返回主菜单", 24, accent: true);
        BackButton.CustomMinimumSize = new Vector2(260, 54);
        BackButton.Pressed += () => EmitSignal(SignalName.BackRequested);
        footer.AddChild(BackButton);

        ResetOnboardingButton = UiKit.CreateButton("ResetOnboardingButton", "重开新手提示", 20, accent: false);
        ResetOnboardingButton.CustomMinimumSize = new Vector2(240, 54);
        ResetOnboardingButton.Pressed += () => EmitSignal(SignalName.OnboardingResetRequested);
        footer.AddChild(ResetOnboardingButton);

        var hint = UiKit.CreateLabel(
            "FooterHint",
            "提示：Esc 随时返回 · 完整十族兵种与克制表请打开主菜单「十族图鉴」",
            17,
            UiPalette.DimText,
            wrap: true);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(hint);
    }

    private Control BuildQuickStartTab()
    {
        var grid = CreateCardGrid("QuickStartGrid");
        AddInfoCard(
            grid,
            "战",
            "icon_swords",
            UiPalette.Accent,
            "胜负目标与开局",
            new[]
            {
                "• 摧毁敌方主堡即获胜，我方主堡被毁则战败。",
                $"• 初始 {OpeningGold} 金 / {OpeningLumber} 木，基础每 {IncomeIntervalSeconds:0.#} 秒结算 +{BaseIncomePerPayout} 金。",
                "• 双方主堡开局享有 10 秒无敌保护，防止极端快攻。",
                "• 己方半场拥有 15 个建筑位，可自由调整布防落点。",
            });

        _buildCardBody = AddInfoCard(
            grid,
            "建",
            "menu_start",
            UiPalette.Blue,
            "建造、换位与拆除",
            BuildCardLines(PlayerActionCount));

        AddInfoCard(
            grid,
            "升",
            "menu_tech",
            Color.FromHtml("#e5bc5f"),
            "直接升级与科技链",
            new[]
            {
                "• 来源建筑完工且资源足够即可直接升级，保留场上已有部队。",
                "• 新建与升级完工后，首名单位均需等待完整训练周期。",
                "• 科技限制开启时按 T 逐级研究，解锁 1–3 级高级兵与终极建筑。",
                "• 部分兵种支持二选一升级分支，可按敌方阵容灵活切换。",
            });

        AddInfoCard(
            grid,
            "路",
            "icon_gold",
            Color.FromHtml("#5fe0cb"),
            "单路战线与滚雪球机制",
            new[]
            {
                "• 所有部队沿中央单路交锋，只攻击敌方单位与主堡。",
                "• 首建奖励每方各一次：首座完工的非升级根建筑（不含核弹井）触发，全场最先完工者得 20 金、另一方首座完工者得 15 金；收入按总值逐档加税。",
                "• 占领中央战线主导权可额外获得 +5% 周期收入加成。",
                "• 满 5 分钟进入终盘加速，攻防节奏逐步加快避免拖局。",
            });
        return grid;
    }

    private Control BuildModesTab()
    {
        var grid = CreateCardGrid("ModesGrid");
        AddInfoCard(
            grid,
            "征",
            "icon_crown",
            UiPalette.Accent,
            "十族远征（5 关肉鸽闯关）",
            new[]
            {
                "• 选定任意一族，连续挑战 5 个不同的敌方种族。",
                "• 关卡难度依次递增：休闲 → 标准 → 精英 → 困难 → 终极决战。",
                "• 每突破一关可从 3 项随机祝福中任选 1 项叠加至本轮通关。",
                "• 胜场与通关族数自动保存在本地生涯记录中。",
            });

        AddInfoCard(
            grid,
            "日",
            "icon_gem",
            UiPalette.Blue,
            "每日挑战与对局词条",
            new[]
            {
                "• 每日挑战使用固定日期种子与对手，默认困难 AI 与科技限制。",
                "• 通关后自动打卡并记录本地最快通关时间。",
                "• 自由对局可勾选 4 项对称词条：双倍财政、大军压境、极速终盘、战术齐射。",
                "• 所有词条对玩家与敌方 AI 完全对称生效。",
            });

        AddInfoCard(
            grid,
            "击",
            "menu_nuclear",
            Color.FromHtml("#ff9b66"),
            "战术打击与道具商店",
            new[]
            {
                "• 战术打击默认整局 1 发、开局 90 秒解锁；勾选「战术齐射」词条则为 3 发、45 秒解锁（远征按关卡祝福规则）。",
                "• 按 Q 后左键选落点，锁定 1.2 秒后轰击落点左右各 420 的横向条带（覆盖整条战线纵深）。",
                "• 条带内敌方士兵各受 450 点法术伤害：只打兵，不伤建筑与主堡；跳过出生保护与相移中的敌人。",
                "• 标准与困难难度敌方 AI 也会在聚群推进时释放战术打击反击。",
                "• 商店提供攻防卷轴、法杖、财宝箱，开启核战模式后上架核弹发射器。",
            });

        AddInfoCard(
            grid,
            "鉴",
            "menu_encyclopedia",
            UiPalette.Green,
            "十族图鉴与战场情报",
            new[]
            {
                "• 主菜单「十族图鉴」收录全十族建筑、升级链、兵种属性与机制。",
                "• 内置 7×8 攻击/护甲克制矩阵，便于针对敌方阵容排兵布阵。",
                "• 对局中鼠标悬停任意在场单位、敌我建筑或底栏按钮可看实时详情。",
                "• 右上角与顶栏实时显示科技等级、人口、终盘倒计时与战线态势条。",
            });
        return grid;
    }

    private Control BuildShortcutsTab()
    {
        var grid = CreateCardGrid("ShortcutsGrid");
        AddShortcutCard(
            grid,
            "操",
            "menu_settings",
            UiPalette.Blue,
            "建造与操作",
            new (string Key, string Desc)[]
            {
                ("1–9 / 0 / F1–F9", "按顺序选择底部建筑或升级卡"),
                ("左键点击 / 拖拽", "在己方发光区放置建筑或调整已有建筑位置"),
                ("右键 / Esc", "取消当前放置、升级或打击选定"),
                ("U", "快捷升级当前选中的己方建筑"),
                ("G", "切换全军自动出兵开关"),
                ("Delete / Backspace", "拆除选中建筑（3秒内连按两次确认），返还50%金币、不退木材"),
            });

        AddShortcutCard(
            grid,
            "战",
            "icon_swords",
            UiPalette.Accent,
            "战术与视图",
            new (string Key, string Desc)[]
            {
                ("Q", "战术打击选定模式（默认 1 发 90 秒解锁；战术齐射词条 3 发 45 秒解锁）"),
                ("T", "打开或执行科技研究，解锁高级兵种"),
                ("Tab / =", "循环切换对局倍速：1x / 1.5x / 2x"),
                ("鼠标悬停", "实时查看场上单位、敌我建筑与底栏按钮详情"),
                ("空格 / Esc", "打开或关闭暂停菜单"),
                ("R", "快速重新开始当前对局"),
            });
        return grid;
    }

    private void SwitchTab(int index)
    {
        _activeTab = Math.Clamp(index, 0, _tabPages.Length - 1);
        for (var i = 0; i < _tabPages.Length; i++)
        {
            _tabPages[i].Visible = i == _activeTab;
            StyleTabButton(_tabButtons[i], i == _activeTab);
        }
    }

    private static void StyleTabButton(Button button, bool active)
    {
        var box = new StyleBoxFlat
        {
            BgColor = active ? Color.FromHtml("#1c354c") : Color.FromHtml("#0e1a27"),
            BorderColor = active ? UiPalette.Accent : UiPalette.PanelBorder,
            BorderWidthLeft = active ? 2 : 1,
            BorderWidthTop = active ? 2 : 1,
            BorderWidthRight = active ? 2 : 1,
            BorderWidthBottom = active ? 3 : 1,
            CornerRadiusTopLeft = 9,
            CornerRadiusTopRight = 9,
            CornerRadiusBottomLeft = 9,
            CornerRadiusBottomRight = 9,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        };
        var hover = (StyleBoxFlat)box.Duplicate();
        hover.BgColor = active ? Color.FromHtml("#22405b") : Color.FromHtml("#15273a");
        hover.BorderColor = active ? UiPalette.Accent : UiPalette.BlueRim;

        button.AddThemeStyleboxOverride("normal", box);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        button.AddThemeColorOverride("font_color", active ? UiPalette.BrightText : UiPalette.SoftText);
        button.AddThemeColorOverride("font_hover_color", UiPalette.BrightText);
    }

    public void SetPlayerActionCount(int actionCount)
    {
        PlayerActionCount = actionCount;
        if (_buildCardBody is not null)
        {
            _buildCardBody.Text = string.Join("\n", BuildCardLines(actionCount));
        }
    }

    private static string[] BuildCardLines(int actionCount) =>
        new[]
        {
            $"• 按 {UiLayout.HotkeyHint(actionCount)} 或点击底部建筑格，再在己方发光区左键落点。",
            "• 按住左键拖拽建筑即可换位，不会影响中央战线出兵路线。",
            "• 选中己方建筑后按 U 快捷升级（多分支请点卡片选），按 Delete 两次确认拆除（返 50% 金、不退木）。",
            "• 右下角或按 G 可切换全军自动出兵开关。",
        };

    private static GridContainer CreateCardGrid(string name)
    {
        var grid = new GridContainer
        {
            Name = name,
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 22);
        grid.AddThemeConstantOverride("v_separation", 22);
        return grid;
    }

    private static PanelContainer CreateCardContainer(GridContainer grid, Color accent, out VBoxContainer content)
    {
        var card = new PanelContainer
        {
            Name = "HelpCard",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var box = UiKit.MakePanelBox(accent.Darkened(0.45f), 1, 24, "#0f1d2b");
        box.CornerRadiusTopLeft = 12;
        box.CornerRadiusTopRight = 12;
        box.CornerRadiusBottomLeft = 12;
        box.CornerRadiusBottomRight = 12;
        box.ShadowColor = new Color(0f, 0f, 0f, 0.28f);
        box.ShadowSize = 6;
        box.ShadowOffset = new Vector2(0, 3);
        card.AddThemeStyleboxOverride("panel", box);
        grid.AddChild(card);

        content = new VBoxContainer { Name = "CardContent", MouseFilter = MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 12);
        card.AddChild(content);
        return card;
    }

    private static void AddCardHeader(VBoxContainer content, string emblem, string? iconKey, Color accent, string heading)
    {
        var header = new HBoxContainer { Name = "CardHeader", MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 12);
        content.AddChild(header);

        var badge = new PanelContainer
        {
            Name = "CardBadge",
            CustomMinimumSize = new Vector2(40, 40),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var badgeBox = new StyleBoxFlat
        {
            BgColor = accent.Darkened(0.68f),
            BorderColor = accent.Darkened(0.08f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 3,
            ContentMarginRight = 3,
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };
        badge.AddThemeStyleboxOverride("panel", badgeBox);
        var iconTex = PixelArtLibrary.GetUiIconThumb(iconKey, 32);
        if (iconTex is not null)
        {
            badge.AddChild(new TextureRect
            {
                Name = "CardIcon",
                Texture = iconTex,
                CustomMinimumSize = new Vector2(30, 30),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            });
        }
        else
        {
            var glyph = UiKit.CreateLabel("Glyph", emblem, 20, accent.Lightened(0.34f), center: true);
            glyph.VerticalAlignment = VerticalAlignment.Center;
            badge.AddChild(glyph);
        }
        header.AddChild(badge);

        var title = UiKit.CreateLabel("CardTitle", heading, 24, accent.Lightened(0.18f), wrap: true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(title);

        content.AddChild(new ColorRect
        {
            Name = "CardRule",
            Color = Color.FromHtml("#22374b"),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        });
    }

    private static Label AddInfoCard(
        GridContainer grid,
        string emblem,
        string? iconKey,
        Color accent,
        string heading,
        IEnumerable<string> lines)
    {
        CreateCardContainer(grid, accent, out var content);
        AddCardHeader(content, emblem, iconKey, accent, heading);

        var bodyLabel = UiKit.CreateLabel("CardBody", string.Join("\n", lines), 19, UiPalette.SoftText, wrap: true);
        bodyLabel.AddThemeConstantOverride("line_spacing", 8);
        bodyLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        content.AddChild(bodyLabel);
        return bodyLabel;
    }

    private static void AddShortcutCard(
        GridContainer grid,
        string emblem,
        string? iconKey,
        Color accent,
        string heading,
        IReadOnlyList<(string Key, string Desc)> entries)
    {
        CreateCardContainer(grid, accent, out var content);
        AddCardHeader(content, emblem, iconKey, accent, heading);

        var list = new VBoxContainer { Name = "ShortcutList", MouseFilter = MouseFilterEnum.Ignore };
        list.AddThemeConstantOverride("separation", 12);
        content.AddChild(list);

        foreach (var (key, desc) in entries)
        {
            var row = new HBoxContainer { Name = "ShortcutRow", MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 14);

            var pill = new PanelContainer
            {
                Name = "Keycap",
                CustomMinimumSize = new Vector2(188, 38),
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            var pillBox = new StyleBoxFlat
            {
                BgColor = Color.FromHtml("#182c3f"),
                BorderColor = accent.Darkened(0.15f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 7,
                CornerRadiusTopRight = 7,
                CornerRadiusBottomLeft = 7,
                CornerRadiusBottomRight = 7,
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 5,
                ContentMarginBottom = 5,
            };
            pill.AddThemeStyleboxOverride("panel", pillBox);
            var keyLabel = UiKit.CreateLabel("KeyLabel", key, 16, UiPalette.BrightText, center: true);
            keyLabel.VerticalAlignment = VerticalAlignment.Center;
            pill.AddChild(keyLabel);
            row.AddChild(pill);

            var descLabel = UiKit.CreateLabel("DescLabel", desc, 18, UiPalette.SoftText, wrap: true);
            descLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            descLabel.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(descLabel);

            list.AddChild(row);
        }
    }
}
