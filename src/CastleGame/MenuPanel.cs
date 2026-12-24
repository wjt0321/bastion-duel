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
    public static readonly string[] PlayableRaceIds = { "人類", "夜精靈", "機械", "獸人", "北方", "精靈" };
    public string PlayerRace { get; private set; } = "人類";
    public string EnemyRace { get; private set; } = "人類";
    public Button PlayerRaceButton { get; private set; } = null!;
    public Button EnemyRaceButton { get; private set; } = null!;
    public bool HasOpenRaceDropdown => _openRaceDropdown is not null;
    public bool IsRaceDropdownOpen(bool playerSide) => _openRaceDropdown?.IsPlayerSide == playerSide;
    public IReadOnlyList<Button> OpenRaceOptionButtons =>
        (IReadOnlyList<Button>?)_openRaceDropdown?.OptionButtons ?? Array.Empty<Button>();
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
    private Control _raceDropdownLayer = null!;
    private ColorRect _raceDropdownBackdrop = null!;
    private PanelContainer _raceDropdownPanel = null!;
    private VBoxContainer _raceDropdownList = null!;
    private RaceDropdownState? _openRaceDropdown;

    private sealed class RaceDropdownState
    {
        public bool IsPlayerSide { get; init; }
        public List<Button> OptionButtons { get; } = new();
        public List<string> Races { get; } = new();
    }

    public IReadOnlyList<Button> HoverButtons =>
        _openRaceDropdown is { OptionButtons.Count: > 0 }
            ? _openRaceDropdown.OptionButtons.Concat(_hoverButtons).ToList()
            : _hoverButtons;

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
            "Subtitle", "堡垒对决 · 人族 / 夜精靈 / 機械 / 獸人 / 北方 / 精靈 六族对战", 25, UiPalette.SoftText, center: true));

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
            accentStyle: true,
            iconKey: "menu_start");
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
        PlayerRaceButton.Pressed += () => ToggleRaceDropdown(playerSide: true);
        raceColumn.AddChild(PlayerRaceButton);

        EnemyRaceButton = CreateRaceCell("EnemyRaceButton", "敌", UiPalette.Red);
        EnemyRaceButton.Pressed += () => ToggleRaceDropdown(playerSide: false);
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
            "TechModeButton", "科", UiPalette.Blue, "科技限制", string.Empty, 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_tech");
        TechModeButton.Pressed += ToggleTechMode;
        grid.AddChild(TechModeButton);

        NuclearModeButton = CreateMenuCell(
            "NuclearModeButton", "核", UiPalette.Red, "核战模式", string.Empty, 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_nuclear");
        NuclearModeButton.Pressed += ToggleNuclearMode;
        grid.AddChild(NuclearModeButton);

        EncyclopediaButton = CreateMenuCell(
            "EncyclopediaButton", "鉴", UiPalette.Green, "图鉴（占位）", "建筑 / 兵种 / 道具 / 机制", 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_encyclopedia");
        EncyclopediaButton.Pressed += () => EmitSignal(SignalName.EncyclopediaRequested);
        grid.AddChild(EncyclopediaButton);

        HelpButton = CreateMenuCell(
            "HelpButton", "说", UiPalette.BlueRim, "玩法说明", "精简速查 · 规则与操作", 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_help");
        HelpButton.Pressed += () => EmitSignal(SignalName.HelpRequested);
        grid.AddChild(HelpButton);

        SettingsButton = CreateMenuCell(
            "SettingsButton", "显", Color.FromHtml("#93adc0"), "显示设置", "窗口 / 全屏 / 分辨率", 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_settings");
        SettingsButton.Pressed += () => EmitSignal(SignalName.SettingsRequested);
        grid.AddChild(SettingsButton);

        QuitButton = CreateMenuCell(
            "QuitButton", "退", Color.FromHtml("#ff9d91"), "退出游戏", "关闭游戏返回桌面", 22, 14, 40, 20, 74, 10, 6, accentStyle: false, iconKey: "menu_quit");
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
            $"六族：人族 17 项 / 夜精靈 13 项 / 機械 17 项 / 獸人 13 项 / 北方 19 项 / 精靈 16 项建筑升级（13/13/13/13/15/13 条产兵线）· 各 13 或 15 兵种 · 菜单可选我方/敌方种族 · 15格自由布防 · {OpeningGold}金{OpeningLumber}木起手 · 可选科技/核战模式",
            14,
            UiPalette.DimText,
            wrap: true,
            center: true));

        BuildRaceDropdownLayer();
        RefreshModeCells();
        RefreshRaceCells();
    }

    private void BuildRaceDropdownLayer()
    {
        _raceDropdownLayer = new Control
        {
            Name = "RaceDropdownLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        UiKit.AddFullRect(this, _raceDropdownLayer);

        _raceDropdownBackdrop = new ColorRect
        {
            Name = "RaceDropdownBackdrop",
            Color = Colors.Transparent,
            MouseFilter = MouseFilterEnum.Stop,
        };
        UiKit.AddFullRect(_raceDropdownLayer, _raceDropdownBackdrop);
        _raceDropdownBackdrop.GuiInput += OnRaceDropdownBackdropInput;

        _raceDropdownPanel = new PanelContainer
        {
            Name = "RaceDropdownPanel",
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
        };
        _raceDropdownPanel.AddThemeStyleboxOverride(
            "panel",
            UiKit.MakePanelBox(UiPalette.PanelBorder, 2, 8, "#0d1a27"));
        _raceDropdownLayer.AddChild(_raceDropdownPanel);

        _raceDropdownList = new VBoxContainer { Name = "RaceDropdownList" };
        _raceDropdownList.AddThemeConstantOverride("separation", 4);
        _raceDropdownPanel.AddChild(_raceDropdownList);
    }

    public override void _Input(InputEvent @event)
    {
        if (_openRaceDropdown is null)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            CloseRaceDropdown();
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnRaceDropdownBackdropInput(InputEvent @event)
    {
        if (_openRaceDropdown is null ||
            @event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            return;
        }

        CloseRaceDropdown();
        AcceptEvent();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !Visible && _openRaceDropdown is not null)
        {
            CloseRaceDropdown();
        }
    }

    public Button? GetOpenRaceOptionButton(string race)
    {
        if (_openRaceDropdown is null)
        {
            return null;
        }

        var index = _openRaceDropdown.Races.IndexOf(race);
        return index >= 0 ? _openRaceDropdown.OptionButtons[index] : null;
    }

    private void ToggleRaceDropdown(bool playerSide)
    {
        if (_openRaceDropdown is not null && _openRaceDropdown.IsPlayerSide == playerSide)
        {
            CloseRaceDropdown();
            return;
        }

        _openRaceDropdown = new RaceDropdownState { IsPlayerSide = playerSide };
        RebuildRaceDropdownOptions();
        PositionRaceDropdown();
        _raceDropdownLayer.Visible = true;
        _raceDropdownPanel.Visible = true;
        RefreshRaceCells();
    }

    private void CloseRaceDropdown()
    {
        if (_openRaceDropdown is null)
        {
            return;
        }

        _openRaceDropdown = null;
        ClearRaceDropdownOptions();
        _raceDropdownPanel.Visible = false;
        _raceDropdownLayer.Visible = false;
        RefreshRaceCells();
    }

    private void ClearRaceDropdownOptions()
    {
        _openRaceDropdown?.OptionButtons.Clear();
        _openRaceDropdown?.Races.Clear();
        foreach (var child in _raceDropdownList.GetChildren())
        {
            _raceDropdownList.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void RebuildRaceDropdownOptions()
    {
        if (_openRaceDropdown is null)
        {
            return;
        }

        ClearRaceDropdownOptions();
        var side = _openRaceDropdown.IsPlayerSide;
        var accent = side ? UiPalette.Blue : UiPalette.Red;
        var current = side ? PlayerRace : EnemyRace;
        for (var index = 0; index < PlayableRaceIds.Length; index++)
        {
            var race = PlayableRaceIds[index];
            var isCurrent = race == current;
            var option = UiKit.CreateButton($"RaceOption{index}Button", string.Empty, 16, isCurrent);
            option.CustomMinimumSize = new Vector2(0, 42);
            option.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var raceName = RaceName(race);
            ButtonCell.Attach(
                option,
                raceName[..1],
                accent,
                raceName,
                isCurrent ? "当前选择" : RaceOptionSummary(race),
                17,
                12,
                26,
                14,
                marginLeft: 8,
                marginRight: 8,
                marginTop: 2,
                marginBottom: 2,
                gap: 8,
                iconKey: RaceIconKey(race));
            _openRaceDropdown.OptionButtons.Add(option);
            _openRaceDropdown.Races.Add(race);
            _raceDropdownList.AddChild(option);
            var selectedRace = race;
            option.Pressed += () => SelectRaceFromDropdown(side, selectedRace);
        }
    }

    private void PositionRaceDropdown()
    {
        if (_openRaceDropdown is null)
        {
            return;
        }

        var trigger = _openRaceDropdown.IsPlayerSide ? PlayerRaceButton : EnemyRaceButton;
        var origin = trigger.GlobalPosition - _raceDropdownLayer.GlobalPosition;
        const float optionHeight = 42f;
        const float separation = 4f;
        const float padding = 8f;
        var count = _openRaceDropdown.OptionButtons.Count;
        var width = Mathf.Max(trigger.Size.X, 292f);
        var height = padding * 2f + count * optionHeight + Mathf.Max(0, count - 1) * separation;
        _raceDropdownPanel.Position = new Vector2(origin.X, origin.Y + trigger.Size.Y + 4f);
        _raceDropdownPanel.Size = new Vector2(width, height);
    }

    private void SelectRaceFromDropdown(bool playerSide, string race)
    {
        if (playerSide)
        {
            PlayerRace = PlayableRaceIds.Contains(race) ? race : PlayableRaceIds[0];
        }
        else
        {
            EnemyRace = PlayableRaceIds.Contains(race) ? race : PlayableRaceIds[0];
        }

        CloseRaceDropdown();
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
        bool accentStyle,
        string? iconKey = null)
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
            gap: 10,
            iconKey: iconKey);
        _hoverButtons.Add(button);
        return button;
    }

    private void RefreshModeCells()
    {
        _cells[TechModeButton].SetText(
            "科技限制",
            TechModeEnabled
                ? "开 · 高级兵需研究解锁"
                : "关 · 全兵种免研究直接建");
        _cells[NuclearModeButton].SetText(
            "核战模式",
            NuclearModeEnabled
                ? "开 · 上架核弹发射器"
                : "关 · 不上架核弹发射器");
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

    private static string RaceIconKey(string race) => race switch
    {
        "人類" => "race_human",
        "夜精靈" => "race_nightelf",
        "機械" => "race_mech",
        "獸人" => "race_orc",
        "北方" => "race_north",
        "精靈" => "race_elf",
        _ => "race_human",
    };

    private static string RaceName(string race) => ZhHans.Simplify(race);

    private static string RaceSummary(string race) => race switch
    {
        "夜精靈" => "13 项 / 13 兵种",
        "機械" => "17 项 / 13 兵种（含 4 功能建筑 · 2 专属商店项）",
        "獸人" => "13 项 / 13 兵种",
        "北方" => "19 项 / 15 兵种",
        "精靈" => "16 项 / 13 兵种",
        _ => "17 项 / 13 兵种",
    };

    private static string RaceOptionSummary(string race) => race switch
    {
        "機械" => "17 项 / 13 兵种 · 4 功能建筑",
        "北方" => "19 项 / 15 兵种 · 7 条产兵线",
        "精靈" => "16 项 / 13 兵种 · 3 座功能建筑",
        _ => RaceSummary(race),
    };

    public void SelectRaces(string playerRace, string enemyRace)
    {
        PlayerRace = PlayableRaceIds.Contains(playerRace) ? playerRace : PlayableRaceIds[0];
        EnemyRace = PlayableRaceIds.Contains(enemyRace) ? enemyRace : PlayableRaceIds[0];
        RefreshRaceCells();
        if (_openRaceDropdown is not null)
        {
            RebuildRaceDropdownOptions();
            PositionRaceDropdown();
        }
    }

    private void RefreshRaceCells()
    {
        _eyebrow.Text = ZhHans.Simplify(
            $"正式生产 · {RaceName(PlayerRace)} vs {RaceName(EnemyRace)} · 1 人 vs AI");
        var playerOpen = _openRaceDropdown is { IsPlayerSide: true };
        var enemyOpen = _openRaceDropdown is { IsPlayerSide: false };
        var raceCount = PlayableRaceIds.Length;
        _cells[PlayerRaceButton].SetText(
            $"我方 · {RaceName(PlayerRace)}",
            playerOpen ? $"点击收起 · {raceCount} 个种族" : $"点击展开 · {raceCount} 个种族");
        _cells[EnemyRaceButton].SetText(
            $"敌方 · {RaceName(EnemyRace)}",
            enemyOpen ? $"点击收起 · {raceCount} 个种族" : $"点击展开 · {raceCount} 个种族");
        _cells[PlayerRaceButton].SetIconKey(RaceIconKey(PlayerRace));
        _cells[EnemyRaceButton].SetIconKey(RaceIconKey(EnemyRace));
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
        if (_openRaceDropdown is not null && control is Button optionButton)
        {
            var optionIndex = _openRaceDropdown.OptionButtons.IndexOf(optionButton);
            if (optionIndex >= 0)
            {
                return RaceOptionHover(_openRaceDropdown.IsPlayerSide, _openRaceDropdown.Races[optionIndex]);
            }
        }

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
                    new HudRow("当前开关", $"科技限制 {(TechModeEnabled ? "开（高级兵需研究）" : "关（全兵种免研究）")} · 核战模式 {(NuclearModeEnabled ? "开" : "关")}"),
                },
                new[]
                {
                    new HudSection("目标", "摧毁敌方主堡即获胜；我方主堡被摧毁则战败。"),
                    new HudSection("操作", $"点击或按 {PlayerHotkeyHint()} 选择建筑，再在己方发光建造区左键落点；悬停底部格子可查看造价、收入、兵种属性、技能与不可下单原因。"),
                    new HudSection("种族", "人族 17 项建筑/升级（含财宝箱）；夜精靈 13 项建筑/升级；機械 17 项建筑/升级（13 产兵线 + 4 座功能建筑 + 2 项专属商店商品）；獸人 13 项建筑/升级（13 产兵线）；北方 19 项建筑/升级（15 产兵线 · 7 条产兵根 + 4 座功能建筑：冷冻蘑菇、冰霜发射器线、零度冻结发射器）；精靈 16 项建筑/升级（13 产兵线 · 7 条产兵根 + 3 座功能建筑：正义的金色神殿、魔法之城、光之塔），六族各 13 或 15 种产兵，均开放科技/核战/通用商店。"),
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
                "科技限制",
                TechModeEnabled ? "当前：开（高级兵需研究解锁）" : "当前：关（全兵种免研究直接建）",
                "科",
                UiPalette.Blue,
                new[]
                {
                    new HudRow("当前状态", TechModeEnabled
                        ? "开启 · 开局科技 0 级，高级兵需研究解锁"
                        : "关闭 · 开局科技 1–3 级，全兵种免研究直接建"),
                    new HudRow("适用", "下一局生效；可在开局前反复切换"),
                },
                new[]
                {
                    new HudSection("关闭（默认）", "全兵种免研究：开局即拥有科技 1–3 级，本族所有建筑/升级都能直接建造，没有科技门槛。"),
                    new HudSection("开启", "高级兵需研究：双方从 0 级开始；对局中按 T 或点底栏“科技研究”，依次研究 科技帐篷 → 科技小屋 → 科技馆 → 科技馆，获得科技 1–3 级后才能建造/升级有科技要求的建筑。"),
                },
                "点击切换开关；详细说明随状态更新。",
                460f,
                PlaceRight: true);
        }

        if (control == NuclearModeButton)
        {
            return new HoverHudContent(
                "核战模式",
                NuclearModeEnabled ? "当前：开（商店上架核弹发射器）" : "当前：关（商店不上架核弹发射器）",
                "核",
                UiPalette.Red,
                new[]
                {
                    new HudRow("当前状态", NuclearModeEnabled ? "开启 · 本局可用核弹发射器" : "关闭 · 本局禁用核弹发射器"),
                    new HudRow("适用", "下一局生效；AI 不购买、不建造核弹发射器"),
                },
                new[]
                {
                    new HudSection("关闭（默认）", "道具商店不上架核弹发射器，商店该卡灰显。"),
                    new HudSection("开启", "商店上架核弹发射器：1200金，库存上限10、每120秒恢复1；部署施工20秒，完工每5秒发射，5秒后导弹出现并飞行10秒落地，不可拦截；落点按400/800/1200三环各结算600英雄/火焰伤害（仅伤敌方）。"),
                },
                "点击切换开关；开启后本局商店上架核弹发射器。",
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
                    new HudSection("之后会放什么", "六族建筑/升级、13/15 种产兵、商店条目与核心机制的统一查阅页，替代把所有长文塞进玩法说明。"),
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
        var races = string.Join(" / ", PlayableRaceIds.Select(RaceName));
        return new HoverHudContent(
            title,
            ZhHans.Simplify($"{side}当前：{RaceName(current)} · 点击展开下拉菜单"),
            emblem,
            accent,
            new[]
            {
                new HudRow("当前选择", $"{RaceName(current)} · {RaceSummary(current)}"),
                new HudRow("可选种族", races),
                new HudRow("本局组合", ZhHans.Simplify($"我方 {RaceName(PlayerRace)} vs 敌方 {RaceName(EnemyRace)}")),
            },
            new[]
            {
                new HudSection("人族", "17 项建筑/升级、13 种产兵与 4 座功能建筑；商店含财宝箱。"),
                new HudSection("夜精靈", "13 项建筑/升级、13 种产兵；隐身背刺、根须缠绕、毒素减速、多重射击、弹跳攻击与死亡爆破。"),
                new HudSection("機械", "17 项建筑/升级、13 种产兵与 4 座功能建筑（发电站、核电厂、蓝/红盾发电机）；手雷、防空火箭、燃烧弹、护盾与维修光环。"),
                new HudSection("獸人", "13 项建筑/升级、13 种产兵；狂暴、天罗地网、心灵之火、妖术、治疗/妖风结界与灵魂收割。"),
                new HudSection("北方", "19 项建筑/升级、15 种产兵（7 条产兵线）与 4 座功能建筑（冷冻蘑菇、冰霜发射器、强效冰霜发射器、零度冻结发射器）；冰霜装甲、冻结反制、怒吼破甲减伤、动地跺、寒冰爆裂、威压减伤、耀目法光回蓝与寒冰吐息。"),
                new HudSection("精靈", "16 项建筑/升级、13 种产兵（7 条产兵线）与 3 座功能建筑（正义的金色神殿、魔法之城、光之塔）；治疗波、梦境、连锁闪电、精灵之火、吸血、凤凰之印、日光突击、相移，以及恩典光环、变羊与光束。"),
                new HudSection("通用系统", "六族均开放科技限制、核战模式与通用道具商店；人族含财宝箱，機械另有 2 项专属商品。"),
            },
            "点击展开下拉菜单后点选种族；开局前可反复切换，默认 人族 vs 人族。",
            470f,
            PlaceRight: true);
    }

    private HoverHudContent RaceOptionHover(bool playerSide, string race)
    {
        var side = playerSide ? "我方" : "敌方";
        var current = playerSide ? PlayerRace : EnemyRace;
        var isCurrent = current == race;
        return new HoverHudContent(
            playerSide ? "我方种族" : "敌方种族",
            ZhHans.Simplify($"{side}候选：{RaceName(race)} · {RaceSummary(race)}"),
            playerSide ? "我" : "敌",
            playerSide ? UiPalette.Blue : UiPalette.Red,
            new[]
            {
                new HudRow("候选项", $"{RaceName(race)} · {RaceSummary(race)}"),
                new HudRow("当前状态", isCurrent ? "已是本局选择" : "点击后立即切换并收起菜单"),
                new HudRow("本局组合", ZhHans.Simplify($"我方 {RaceName(PlayerRace)} vs 敌方 {RaceName(EnemyRace)}")),
            },
            new[]
            {
                new HudSection("说明", "点击选项立即切换种族并收起下拉菜单；开局前可反复展开选择。"),
            },
            "点击选项完成选择。",
            470f,
            PlaceRight: true);
    }
}
