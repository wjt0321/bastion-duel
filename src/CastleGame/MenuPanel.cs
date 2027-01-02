using BastionDuel.Core.Simulation;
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
    public delegate void ExpeditionRequestedEventHandler();

    [Signal]
    public delegate void DailyChallengeRequestedEventHandler();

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
    public bool TechModeEnabled { get; private set; } = true;
    public Button NuclearModeButton { get; private set; } = null!;
    public bool NuclearModeEnabled { get; private set; }
    public Button AiDifficultyButton { get; private set; } = null!;
    public Button RandomRaceButton { get; private set; } = null!;
    public Button ExpeditionButton { get; private set; } = null!;
    public Button DailyChallengeButton { get; private set; } = null!;
    public Button MutatorButton { get; private set; } = null!;
    public MatchMutators SelectedMutators { get; private set; } = MatchMutators.None;
    public AiDifficulty SelectedAiDifficulty { get; private set; } = AiDifficulty.Standard;
    public static readonly string[] PlayableRaceIds = { "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落" };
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
    private Label _profileLabel = null!;
    private Control _raceDropdownLayer = null!;
    private ColorRect _raceDropdownBackdrop = null!;
    private PanelContainer _raceDropdownPanel = null!;
    private VBoxContainer _raceDropdownList = null!;
    private Control _mutatorOverlay = null!;
    private Button _mutDoubleEcoBtn = null!;
    private Button _mutHighPopBtn = null!;
    private Button _mutBlitzBtn = null!;
    private Button _mutBarrageBtn = null!;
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
        _menuCard.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(34f, 34f));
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
        _eyebrow = UiKit.CreateLabel("Eyebrow", string.Empty, 21, UiPalette.Blue, center: true);
        content.AddChild(_eyebrow);
        content.AddChild(UiKit.CreateLabel(
            "Title", "BASTION DUEL", 78, UiPalette.BrightText, center: true, title: true));
        content.AddChild(UiKit.CreateLabel(
            "Subtitle", "堡垒对决 · 人類 / 夜精靈 / 機械 / 獸人 / 北方 / 精靈 / 納迦 / 混亂 / 不死 / 墮落 十族对战", 26, UiPalette.SoftText, center: true));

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
            26,
            15,
            46,
            21,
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

        var optionBar = new HBoxContainer { Name = "QuickOptionBar" };
        optionBar.AddThemeConstantOverride("separation", 12);
        content.AddChild(optionBar);

        AiDifficultyButton = UiKit.CreateButton("AiDifficultyButton", "AI 难度：标准", 15, accent: false);
        AiDifficultyButton.CustomMinimumSize = new Vector2(0, 38);
        AiDifficultyButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AiDifficultyButton.Pressed += CycleAiDifficulty;
        _hoverButtons.Add(AiDifficultyButton);
        optionBar.AddChild(AiDifficultyButton);

        RandomRaceButton = UiKit.CreateButton("RandomRaceButton", "随机双方种族", 15, accent: false);
        RandomRaceButton.CustomMinimumSize = new Vector2(0, 38);
        RandomRaceButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        RandomRaceButton.Pressed += RandomizeBothRaces;
        _hoverButtons.Add(RandomRaceButton);
        optionBar.AddChild(RandomRaceButton);

        ExpeditionButton = UiKit.CreateButton("ExpeditionButton", "十族远征（5关闯关）", 15, accent: true);
        ExpeditionButton.CustomMinimumSize = new Vector2(0, 38);
        ExpeditionButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ExpeditionButton.Pressed += () => EmitSignal(SignalName.ExpeditionRequested);
        _hoverButtons.Add(ExpeditionButton);
        optionBar.AddChild(ExpeditionButton);

        var challengeBar = new HBoxContainer { Name = "ChallengeBar" };
        challengeBar.AddThemeConstantOverride("separation", 12);
        content.AddChild(challengeBar);

        DailyChallengeButton = UiKit.CreateButton(
            "DailyChallengeButton",
            string.Empty,
            15,
            accent: false);
        DailyChallengeButton.CustomMinimumSize = new Vector2(0, 36);
        DailyChallengeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        DailyChallengeButton.Pressed += () => EmitSignal(SignalName.DailyChallengeRequested);
        _hoverButtons.Add(DailyChallengeButton);
        challengeBar.AddChild(DailyChallengeButton);
        RefreshDailyChallengeButton();

        MutatorButton = UiKit.CreateButton("MutatorButton", "对局词条：标准", 15, accent: false);
        MutatorButton.CustomMinimumSize = new Vector2(220, 36);
        MutatorButton.Pressed += OpenMutatorOverlay;
        _hoverButtons.Add(MutatorButton);
        challengeBar.AddChild(MutatorButton);

        var grid = new GridContainer
        {
            Name = "MenuGrid",
            Columns = 2,
        };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 10);
        content.AddChild(grid);

        TechModeButton = CreateMenuCell(
            "TechModeButton", "科", UiPalette.Blue, "科技限制", string.Empty, 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: UiIconSemantics.IconKeyFor("tech_limit_toggle"));
        TechModeButton.Pressed += ToggleTechMode;
        grid.AddChild(TechModeButton);

        NuclearModeButton = CreateMenuCell(
            "NuclearModeButton", "核", UiPalette.Red, "核战模式", string.Empty, 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: UiIconSemantics.IconKeyFor("nuclear_mode"));
        NuclearModeButton.Pressed += ToggleNuclearMode;
        grid.AddChild(NuclearModeButton);

        EncyclopediaButton = CreateMenuCell(
            "EncyclopediaButton", "鉴", UiPalette.Green, "十族图鉴", "建筑 / 兵种 / 技能 / 克制表", 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: "menu_encyclopedia");
        EncyclopediaButton.Pressed += () => EmitSignal(SignalName.EncyclopediaRequested);
        grid.AddChild(EncyclopediaButton);

        HelpButton = CreateMenuCell(
            "HelpButton", "说", UiPalette.BlueRim, "玩法说明", "精简速查 · 规则与操作", 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: "menu_help");
        HelpButton.Pressed += () => EmitSignal(SignalName.HelpRequested);
        grid.AddChild(HelpButton);

        SettingsButton = CreateMenuCell(
            "SettingsButton", "音", UiPalette.FamilySupport, "画面与音频", "窗口 / 分辨率 / 音效与音乐", 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: "menu_settings");
        SettingsButton.Pressed += () => EmitSignal(SignalName.SettingsRequested);
        grid.AddChild(SettingsButton);

        QuitButton = CreateMenuCell(
            "QuitButton", "退", UiPalette.ErrorText, "退出游戏", "关闭游戏返回桌面", 21, 14, 40, 21, 74, 10, 6, accentStyle: false, iconKey: "menu_quit");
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
            $"十族：人族 17 / 夜精靈 13 / 機械 17 / 獸人 13 / 北方 19 / 精靈 16 / 納迦 16 / 混亂 16 / 不死 16 / 墮落 16 项建筑升级 · 15格自由布防 · {OpeningGold}金{OpeningLumber}木起手 · 可选科技/核战模式",
            14,
            UiPalette.DimText,
            wrap: true,
            center: true));
        _profileLabel = UiKit.CreateLabel(
            "ProfileHint",
            PlayerProfileStore.FormatSummary(),
            14,
            UiPalette.Accent,
            wrap: true,
            center: true);
        content.AddChild(_profileLabel);

        BuildRaceDropdownLayer();
        BuildMutatorOverlay();
        RefreshModeCells();
        RefreshRaceCells();
        RefreshMutatorUi();
    }

    private void BuildMutatorOverlay()
    {
        _mutatorOverlay = new Control
        {
            Name = "MutatorOverlay",
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
        };
        UiKit.AddFullRect(this, _mutatorOverlay);

        var backdrop = new ColorRect
        {
            Name = "MutatorBackdrop",
            Color = new Color(UiPalette.Ink, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        UiKit.AddFullRect(_mutatorOverlay, backdrop);
        backdrop.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                _mutatorOverlay.Visible = false;
                AcceptEvent();
            }
        };

        var center = new CenterContainer { Name = "MutatorCenter" };
        UiKit.AddFullRect(_mutatorOverlay, center);

        var card = new PanelContainer
        {
            Name = "MutatorCard",
            CustomMinimumSize = new Vector2(620, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(26f, 26f));
        center.AddChild(card);

        var body = new VBoxContainer { Name = "MutatorBody" };
        body.AddThemeConstantOverride("separation", 10);
        card.AddChild(body);

        body.AddChild(UiKit.CreateLabel("MutatorTitle", "自由对局词条（双方对称生效）", 26, UiPalette.BrightText, center: true, title: true));
        body.AddChild(UiKit.CreateLabel(
            "MutatorSub",
            "仅作用于「开始对局」自由遭遇战；每日挑战使用当日固定词条，十族远征保持纯祝福平衡。",
            14,
            UiPalette.SoftText,
            wrap: true,
            center: true));

        _mutDoubleEcoBtn = CreateMutatorToggle("MutDoubleEco", () =>
        {
            SelectedMutators = SelectedMutators with { DoubleEconomy = !SelectedMutators.DoubleEconomy };
            RefreshMutatorUi();
        });
        body.AddChild(_mutDoubleEcoBtn);

        _mutHighPopBtn = CreateMutatorToggle("MutHighPop", () =>
        {
            SelectedMutators = SelectedMutators with { HighPopulation = !SelectedMutators.HighPopulation };
            RefreshMutatorUi();
        });
        body.AddChild(_mutHighPopBtn);

        _mutBlitzBtn = CreateMutatorToggle("MutBlitz", () =>
        {
            SelectedMutators = SelectedMutators with { BlitzEndgame = !SelectedMutators.BlitzEndgame };
            RefreshMutatorUi();
        });
        body.AddChild(_mutBlitzBtn);

        _mutBarrageBtn = CreateMutatorToggle("MutBarrage", () =>
        {
            SelectedMutators = SelectedMutators with { TacticalBarrage = !SelectedMutators.TacticalBarrage };
            RefreshMutatorUi();
        });
        body.AddChild(_mutBarrageBtn);

        var actions = new HBoxContainer { Name = "MutatorActions" };
        actions.AddThemeConstantOverride("separation", 12);
        body.AddChild(actions);

        var clearBtn = UiKit.CreateButton("MutatorClear", "清空全部", 15, accent: false);
        clearBtn.CustomMinimumSize = new Vector2(0, 40);
        clearBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        clearBtn.Pressed += () =>
        {
            SelectedMutators = MatchMutators.None;
            RefreshMutatorUi();
        };
        actions.AddChild(clearBtn);

        var doneBtn = UiKit.CreateButton("MutatorDone", "完成", 15, accent: true);
        doneBtn.CustomMinimumSize = new Vector2(0, 40);
        doneBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        doneBtn.Pressed += () => _mutatorOverlay.Visible = false;
        actions.AddChild(doneBtn);
    }

    private static Button CreateMutatorToggle(string name, Action onToggle)
    {
        var btn = UiKit.CreateButton(name, string.Empty, 15, accent: false);
        btn.CustomMinimumSize = new Vector2(0, 44);
        btn.Alignment = HorizontalAlignment.Left;
        btn.Pressed += onToggle;
        return btn;
    }

    private void OpenMutatorOverlay()
    {
        CloseRaceDropdown();
        RefreshMutatorUi();
        _mutatorOverlay.Visible = true;
    }

    public void RefreshDailyChallengeButton()
    {
        if (DailyChallengeButton is null)
        {
            return;
        }

        var daily = DailyChallengeSpec.ForToday();
        var cleared = PlayerProfileStore.Load().HasClearedDailyDate(daily.DateKey);
        var mark = cleared ? " ✓" : string.Empty;
        DailyChallengeButton.Text = ZhHans.Simplify(
            $"每日挑战{mark} · {daily.PlayerRace} vs {daily.EnemyRace} · {daily.Mutators.FormatShortTags()}");
    }

    private void RefreshMutatorUi()
    {
        if (MutatorButton is null)
        {
            return;
        }

        MutatorButton.Text = SelectedMutators.HasAny
            ? $"对局词条：已启 {SelectedMutators.ActiveCount} 项"
            : "对局词条：标准";
        _mutDoubleEcoBtn.Text = $"{(SelectedMutators.DoubleEconomy ? "✓" : "○")}  双倍财政  —  开局金币 ×2、木材 +200，定时收入 ×1.5";
        _mutHighPopBtn.Text = $"{(SelectedMutators.HighPopulation ? "✓" : "○")}  大军压境  —  双方场上人口上限提升至 24";
        _mutBlitzBtn.Text = $"{(SelectedMutators.BlitzEndgame ? "✓" : "○")}  极速终盘  —  终盘加速提前至 180 秒且步长 ×1.25";
        _mutBarrageBtn.Text = $"{(SelectedMutators.TacticalBarrage ? "✓" : "○")}  战术齐射  —  双方初始战术打击 3 发且 45 秒解锁";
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
        _raceDropdownPanel.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(8f, 8f));
        _raceDropdownLayer.AddChild(_raceDropdownPanel);

        _raceDropdownList = new VBoxContainer { Name = "RaceDropdownList" };
        _raceDropdownList.AddThemeConstantOverride("separation", 4);
        _raceDropdownPanel.AddChild(_raceDropdownList);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            if (_mutatorOverlay is { Visible: true })
            {
                _mutatorOverlay.Visible = false;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_openRaceDropdown is not null)
            {
                CloseRaceDropdown();
                GetViewport().SetInputAsHandled();
            }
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
            var option = UiKit.CreateButton($"RaceOption{index}Button", string.Empty, 15, isCurrent);
            option.CustomMinimumSize = new Vector2(0, 42);
            option.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var raceName = RaceName(race);
            ButtonCell.Attach(
                option,
                raceName[..1],
                accent,
                raceName,
                isCurrent ? "当前选择" : RaceOptionSummary(race),
                18,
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
        var pos = new Vector2(origin.X, origin.Y + trigger.Size.Y + 4f);
        var layerHeight = _raceDropdownLayer.Size.Y;
        if (layerHeight > 0 && pos.Y + height > layerHeight - 8f)
        {
            pos.Y = Mathf.Max(8f, origin.Y - height - 4f);
        }

        _raceDropdownPanel.Position = pos;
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
        var button = UiKit.CreateButton(name, string.Empty, 15, false);
        button.CustomMinimumSize = new Vector2(0, 44);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cells[button] = ButtonCell.Attach(
            button,
            emblem,
            accent,
            "种族",
            string.Empty,
            15,
            12,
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

    public void SetTechModeEnabled(bool enabled)
    {
        if (TechModeEnabled != enabled)
        {
            ToggleTechMode();
        }
    }

    private void ToggleNuclearMode()
    {
        NuclearModeEnabled = !NuclearModeEnabled;
        RefreshModeCells();
    }

    internal static string RaceIconKey(string race) => race switch
    {
        "人類" => "race_human",
        "夜精靈" => "race_nightelf",
        "機械" => "race_mech",
        "獸人" => "race_orc",
        "北方" => "race_north",
        "精靈" => "race_elf",
        "納迦" => "race_naga",
        "混亂" => "race_chaos",
        "不死" => "race_undead",
        "墮落" => "race_fallen",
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
        "納迦" => "16 项 / 12 兵种",
        "混亂" => "16 项 / 13 兵种 · 3 座功能建筑",
        "不死" => "16 项 / 13 兵种 · 3 条三级链",
        "墮落" => "16 项 / 13 兵种 · 3 座功能建筑",
        _ => "17 项 / 13 兵种",
    };

    private static string RaceOptionSummary(string race) => race switch
    {
        "機械" => "17 项 / 13 兵种 · 4 功能建筑",
        "北方" => "19 项 / 15 兵种 · 7 条产兵线",
        "精靈" => "16 项 / 13 兵种 · 3 座功能建筑",
        "納迦" => "16 项 / 12 兵种 · 4 座功能建筑",
        "混亂" => "16 项 / 13 兵种 · 诱捕/俘虏/寄生",
        "不死" => "16 项 / 13 兵种 · 骷髅海/吸血转化",
        "墮落" => "16 项 / 13 兵种 · 地刺/触手监狱",
        _ => RaceSummary(race),
    };

    public void SetProfileSummary(string text)
    {
        if (_profileLabel is not null)
        {
            _profileLabel.Text = text;
        }
    }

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

    private void CycleAiDifficulty()
    {
        SelectedAiDifficulty = SelectedAiDifficulty switch
        {
            AiDifficulty.Standard => AiDifficulty.Hard,
            AiDifficulty.Hard => AiDifficulty.Casual,
            _ => AiDifficulty.Standard,
        };
        if (AiDifficultyButton is not null)
        {
            AiDifficultyButton.Text = $"AI 难度：{DifficultyLabel(SelectedAiDifficulty)}";
        }
    }

    private void RandomizeBothRaces()
    {
        var rng = System.Random.Shared;
        var p = PlayableRaceIds[rng.Next(PlayableRaceIds.Length)];
        var e = PlayableRaceIds[rng.Next(PlayableRaceIds.Length)];
        SelectRaces(p, e);
    }

    private static string DifficultyLabel(AiDifficulty difficulty) => difficulty switch
    {
        AiDifficulty.Casual => "休闲",
        AiDifficulty.Hard => "困难",
        _ => "标准",
    };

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
                ZhHans.Simplify($"我方 {RaceName(PlayerRace)} vs 敌方 {RaceName(EnemyRace)} · 1 人 vs AI"),
                "战",
                UiPalette.Accent,
                new[]
                {
                    new HudRow("开局资源", $"{OpeningGold} 金 · {OpeningLumber} 木 · 每 {IncomeIntervalSeconds:0.#} 秒 +{BaseIncomePerPayout} 金"),
                    new HudRow("当前配置", $"科技限制 {(TechModeEnabled ? "开启" : "关闭")} · 核战 {(NuclearModeEnabled ? "开启" : "关闭")} · AI {DifficultyLabel(SelectedAiDifficulty)}"),
                    new HudRow("对局规则", "单路中央战线 · 主堡保护 10 秒 · 15 建筑位"),
                },
                new[]
                {
                    new HudSection("快捷操作", $"按 {PlayerHotkeyHint()} 或拖拽底部卡片落点；悬停场上单位/建筑可看实时详情。"),
                },
                "点击立即开战！",
                450f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb("menu_start", 40));
        }

        if (control == AiDifficultyButton)
        {
            return new HoverHudContent(
                "AI 难度",
                $"当前：{DifficultyLabel(SelectedAiDifficulty)}",
                "难",
                UiPalette.Accent,
                new[]
                {
                    new HudRow("休闲", "节奏宽松，不使用主动商店道具与战术打击"),
                    new HudRow("标准", "平衡节奏、常规购装，前线聚群时释放战术打击"),
                    new HudRow("困难", "决策更快，优先针对空军升级并积极释放战术打击"),
                },
                Array.Empty<HudSection>(),
                "点击循环切换：标准 → 困难 → 休闲。",
                430f,
                PlaceLeft: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("upgrade"), 40));
        }

        if (control == ExpeditionButton)
        {
            return new HoverHudContent(
                "十族远征（5关闯关）",
                $"使用当前「{RaceName(PlayerRace)}」连续挑战 5 个不同种族",
                "征",
                UiPalette.Accent,
                new[]
                {
                    new HudRow("关卡梯度", "休闲 → 标准 → 精英(×1.15) → 困难 → 终极决战(×1.25)"),
                    new HudRow("肉鸽祝福", "每破 1 关从 3 项祝福中任选 1 项叠加强化"),
                    new HudRow("规则模式", "默认开启科技限制 · 通关计入生涯战绩"),
                },
                Array.Empty<HudSection>(),
                "点击立即启程！",
                450f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("faction"), 40));
        }

        if (control == DailyChallengeButton)
        {
            var daily = DailyChallengeSpec.ForToday();
            return new HoverHudContent(
                "每日种子挑战",
                ZhHans.Simplify($"{daily.DateKey} · {daily.PlayerRace} vs {daily.EnemyRace}"),
                "日",
                UiPalette.Blue,
                new[]
                {
                    new HudRow("固定规则", "困难 AI · 科技限制开启 · 当日固定种子"),
                    new HudRow("今日词条", daily.Mutators.FormatShortTags()),
                    new HudRow("本地纪录", "胜利自动打卡并记录最快通关用时"),
                },
                Array.Empty<HudSection>(),
                "点击直接开战今日挑战。",
                440f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("challenge"), 40));
        }

        if (control == MutatorButton)
        {
            return new HoverHudContent(
                "对局词条",
                $"当前：{SelectedMutators.FormatShortTags()}",
                "词",
                UiPalette.Accent,
                new[]
                {
                    new HudRow("双倍财政", "开局金币 ×2、木材 +200，定时收入 ×1.5"),
                    new HudRow("大军压境", "双方人口上限提升至 24"),
                    new HudRow("极速终盘", "终盘加速提前至 180 秒且增幅 ×1.25"),
                    new HudRow("战术齐射", "双方初始 3 发战术打击且 45 秒解锁"),
                },
                Array.Empty<HudSection>(),
                "点击勾选词条；所有词条对双方完全对称。",
                450f,
                PlaceLeft: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("mutation"), 40));
        }

        if (control == RandomRaceButton)
        {
            return new HoverHudContent(
                "随机双方种族",
                "一键抽取新的十族对阵组合",
                "随",
                UiPalette.Blue,
                Array.Empty<HudRow>(),
                Array.Empty<HudSection>(),
                "点击立即随机更换我方与敌方种族。",
                360f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("faction"), 40));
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
                        : "关闭 · 开局科技 3 级，全兵种免研究直接建"),
                    new HudRow("研究热键", "对局中按 T 依次推进 科技 1–3 级"),
                },
                new[]
                {
                    new HudSection("模式差异", "• 开启（默认）：按 T 逐步解锁高阶兵与终极建筑\n• 关闭：开局即享全兵种免研究直接建造"),
                },
                "点击切换开关，下一局生效。",
                440f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("tech_limit_toggle"), 40));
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
                    new HudRow("当前状态", NuclearModeEnabled ? "开启 · 商店上架核弹发射器" : "关闭 · 禁用核弹发射器"),
                    new HudRow("规格", "1200金 · 施工 20秒 · 每 5秒发射不可拦截导弹"),
                },
                new[]
                {
                    new HudSection("说明", "落点按三环造成大范围火焰爆发伤害（仅伤敌方）；AI 不购买核弹发射器。"),
                },
                "点击切换开关，下一局生效。",
                440f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("nuclear_mode"), 40));
        }

        if (control == EncyclopediaButton)
        {
            return new HoverHudContent(
                "十族图鉴",
                "互动资料库 · 建筑 / 兵种 / 克制表",
                "鉴",
                UiPalette.Green,
                new[]
                {
                    new HudRow("包含内容", "十族全部建筑与升级、兵种属性与 7×8 攻防克制矩阵"),
                    new HudRow("用途", "随时查阅兵种克制与升级链，辅助排兵布阵"),
                },
                Array.Empty<HudSection>(),
                "点击打开互动图鉴；Esc 返回主菜单。",
                430f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb("menu_encyclopedia", 40));
        }

        if (control == HelpButton)
        {
            return new HoverHudContent(
                "玩法说明",
                "分标签速查 · 规则与快捷键",
                "说",
                UiPalette.BlueRim,
                new[]
                {
                    new HudRow("标签页", "快速上手 · 模式与系统 · 快捷键一览"),
                    new HudRow("更多资料", "完整兵种数据与克制表见主菜单「十族图鉴」"),
                },
                Array.Empty<HudSection>(),
                "点击打开玩法说明；Esc 返回主菜单。",
                430f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb("menu_help", 40));
        }

        if (control == SettingsButton)
        {
            return new HoverHudContent(
                "画面与音频",
                "窗口 / 全屏 / 分辨率 / 音效与音乐",
                "音",
                UiPalette.FamilySupport,
                new[]
                {
                    new HudRow("画面", "窗口或全屏 · 1280×720 / 1600×900 / 1920×1080"),
                    new HudRow("音频", "主音量、像素音效与背景音乐开关"),
                },
                Array.Empty<HudSection>(),
                "点击进入画面与音频设置面板。",
                420f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb("menu_settings", 40));
        }

        if (control == QuitButton)
        {
            return new HoverHudContent(
                "退出游戏",
                "关闭游戏返回桌面",
                "退",
                UiPalette.ErrorText,
                new[]
                {
                    new HudRow("动作", "立即关闭客户端"),
                },
                Array.Empty<HudSection>(),
                "点击退出游戏。",
                360f,
                PlaceRight: true,
                Icon: PixelArtLibrary.GetUiIconThumb("menu_quit", 40));
        }

        throw new InvalidOperationException("Unknown menu hover control.");
    }

    private HoverHudContent RaceHover(string title, string current, string side, Color accent, string emblem)
    {
        return new HoverHudContent(
            title,
            ZhHans.Simplify($"{side}当前：{RaceName(current)} · 点击展开下拉菜单"),
            emblem,
            accent,
            new[]
            {
                new HudRow("当前选择", $"{RaceName(current)} · {RaceSummary(current)}"),
                new HudRow("本局组合", ZhHans.Simplify($"我方 {RaceName(PlayerRace)} vs 敌方 {RaceName(EnemyRace)}")),
            },
            new[]
            {
                new HudSection(RaceName(current), RaceMechanismBrief(current)),
            },
            "点击展开十族下拉列表；悬停选项可实时预览。",
            410f,
            PlaceRight: true,
            Icon: PixelArtLibrary.GetUiIconThumb(RaceIconKey(current), 40));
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
                new HudRow("状态", isCurrent ? "当前已选" : "点击后立即切换"),
            },
            new[]
            {
                new HudSection(RaceName(race), RaceMechanismBrief(race)),
            },
            "点击选项完成选择。",
            400f,
            PlaceRight: true,
            Icon: PixelArtLibrary.GetUiIconThumb(RaceIconKey(race), 40));
    }

    private static string RaceMechanismBrief(string race) => race switch
    {
        "人類" => "17 项建筑/升级、13 种产兵与 4 座功能建筑；商店含财宝箱。",
        "夜精靈" => "13 项建筑/升级、13 种产兵；隐身背刺、根须缠绕、毒素减速、多重射击、弹跳攻击与死亡爆破。",
        "機械" => "17 项建筑/升级、13 种产兵与 4 座功能建筑（发电站、核电厂、蓝/红盾发电机）；手雷、防空火箭、燃烧弹、护盾与维修光环。",
        "獸人" => "13 项建筑/升级、13 种产兵；狂暴、天罗地网、心灵之火、妖术、治疗/妖风结界与灵魂收割。",
        "北方" => "19 项建筑/升级、15 种产兵（7 条产兵线）与 4 座功能建筑（冷冻蘑菇、冰霜发射器、强效冰霜发射器、零度冻结发射器）；冰霜装甲、冻结反制、怒吼破甲减伤、动地跺与寒冰吐息等。",
        "精靈" => "16 项建筑/升级、13 种产兵（7 条产兵线）与 3 座功能建筑（正义的金色神殿、魔法之城、光之塔）；治疗波、梦境、连锁闪电、吸血、凤凰之印、相移与变羊等。",
        "納迦" => "16 项建筑/升级、12 种产兵（6 条产兵线）与 4 座功能建筑（珊瑚雕像、古代金字塔、潮汐卫士、塞壬神谕）；鱼人双出、诱捕、净化、九头蛇三代分裂与永久夺取控制权。",
        "混亂" => "16 项建筑/升级、13 种产兵与 3 座功能建筑（噩梦方尖碑、火山、毁灭之塔）；诱捕、寄生、诅咒 miss、永久俘虏、献祭与减甲光环、至尊咆哮与 666 变体。",
        "不死" => "16 项建筑/升级、13 种产兵（巫师、吸血鬼、僵尸三条三级链）与 3 座功能建筑（骷髅神殿、死亡坑、腐朽之城）；尸体池复活骷髅海、吸血转化、血咒、疾病云雾与巫妖王吸魂凋零。",
        "墮落" => "16 项建筑/升级、13 种产兵与 3 座功能建筑（痛苦之井、遗忘触手、腐败之眼）；残废削攻、燃灰爆炸、毁灭之球溅射、法术盗取、四向地刺与限时触手。",
        _ => "详见玩法说明与百科。",
    };
}
