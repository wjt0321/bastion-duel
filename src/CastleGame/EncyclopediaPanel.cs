using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Interactive ten-race encyclopedia and 7x8 attack-vs-armor damage matrix,
/// driven directly by GameData and PixelArtLibrary with zero raw IDs in UI text.
/// </summary>
public partial class EncyclopediaPanel : Control
{
    [Signal]
    public delegate void BackRequestedEventHandler();

    public Button BackButton { get; private set; } = null!;

    private static readonly AttackType[] MatrixAttacks =
    {
        AttackType.Normal,
        AttackType.Pierce,
        AttackType.Magic,
        AttackType.Siege,
        AttackType.Spells,
        AttackType.Hero,
        AttackType.Chaos,
    };

    private static readonly ArmorType[] MatrixArmors =
    {
        ArmorType.Small,
        ArmorType.Medium,
        ArmorType.Large,
        ArmorType.Fort,
        ArmorType.Normal,
        ArmorType.Hero,
        ArmorType.Divine,
        ArmorType.None,
    };

    private GameData? _data;
    private string _activeTab = "人類";
    private readonly Dictionary<string, Button> _tabButtons = new(StringComparer.Ordinal);
    private Label _summaryLabel = null!;
    private Control _contentHost = null!;
    private ScrollContainer _scroll = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    /// <summary>Binds live game data and refreshes the currently selected tab.</summary>
    public void Configure(GameData data)
    {
        _data = data;
        if (_contentHost is not null)
        {
            RenderActiveTab();
        }
    }

    public void RefreshView()
    {
        if (_data is not null && _contentHost is not null)
        {
            RenderActiveTab();
        }
    }

    private void BuildInterface()
    {
        UiKit.AddBackground(this);

        var margin = new MarginContainer { Name = "Margin" };
        UiKit.AddFullRect(this, margin);
        margin.AddThemeConstantOverride("margin_left", 48);
        margin.AddThemeConstantOverride("margin_right", 48);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_bottom", 24);

        var root = new VBoxContainer { Name = "Root" };
        root.AddThemeConstantOverride("separation", 10);
        margin.AddChild(root);

        root.AddChild(UiKit.CreateLabel("Title", "十族图鉴与攻防克制", 38, UiPalette.BrightText));
        root.AddChild(UiKit.CreateLabel(
            "Subtitle",
            "点击种族浏览全部建筑、兵种像素立绘、升级来源与技能；点击「攻防克制表」查看真实伤害倍率。",
            17,
            UiPalette.DimText,
            wrap: true));

        var tabBar = new HBoxContainer { Name = "TabBar" };
        tabBar.AddThemeConstantOverride("separation", 6);
        root.AddChild(tabBar);

        foreach (var race in MenuPanel.PlayableRaceIds)
        {
            var tab = CreateTabButton($"Tab_{race}", ZhHans.Simplify(race), race);
            tabBar.AddChild(tab);
        }

        var matrixTab = CreateTabButton("Tab_Matrix", "攻防克制表", "__matrix__");
        matrixTab.CustomMinimumSize = new Vector2(148, 42);
        tabBar.AddChild(matrixTab);

        _summaryLabel = UiKit.CreateLabel("Summary", "正在载入图鉴数据……", 17, UiPalette.Accent, wrap: true);
        root.AddChild(_summaryLabel);

        _scroll = new ScrollContainer
        {
            Name = "BodyViewport",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(_scroll);

        _contentHost = new VBoxContainer
        {
            Name = "ContentHost",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _scroll.AddChild(_contentHost);

        var footer = new HBoxContainer { Name = "Footer" };
        footer.AddThemeConstantOverride("separation", 20);
        root.AddChild(footer);

        BackButton = UiKit.CreateButton("BackButton", "返回主菜单", 22, accent: true);
        BackButton.CustomMinimumSize = new Vector2(240, 50);
        BackButton.Pressed += () => EmitSignal(SignalName.BackRequested);
        footer.AddChild(BackButton);

        footer.AddChild(UiKit.CreateLabel(
            "FooterHint",
            "Esc 也可返回 · 对局中鼠标悬停任意在场单位或敌我建筑同样可查属性与技能。",
            16,
            UiPalette.DimText,
            wrap: true));

        UpdateTabStyles();
        if (_data is not null)
        {
            RenderActiveTab();
        }
    }

    private Button CreateTabButton(string name, string text, string tabKey)
    {
        var btn = UiKit.CreateButton(name, text, 17, accent: false);
        btn.ToggleMode = true;
        btn.CustomMinimumSize = new Vector2(0, 42);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        btn.AddThemeStyleboxOverride("pressed", UiKit.MakeButtonBox("#163047", UiPalette.Accent.ToHtml(false), 2));
        btn.AddThemeStyleboxOverride("hover_pressed", UiKit.MakeButtonBox("#1c3c57", UiPalette.Accent.ToHtml(false), 2));
        btn.AddThemeColorOverride("font_pressed_color", UiPalette.Accent);
        btn.Pressed += () =>
        {
            _activeTab = tabKey;
            UpdateTabStyles();
            RenderActiveTab();
            _scroll.ScrollVertical = 0;
        };
        _tabButtons[tabKey] = btn;
        return btn;
    }

    private void UpdateTabStyles()
    {
        foreach (var (key, btn) in _tabButtons)
        {
            btn.ButtonPressed = key == _activeTab;
        }
    }

    private void ClearContent()
    {
        foreach (var child in _contentHost.GetChildren().ToArray())
        {
            _contentHost.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void RenderActiveTab()
    {
        ClearContent();
        if (_data is null)
        {
            _summaryLabel.Text = "图鉴数据尚未就绪。";
            return;
        }

        if (_activeTab == "__matrix__")
        {
            RenderDamageMatrix(_data);
        }
        else
        {
            RenderRaceCards(_data, _activeTab);
        }
    }

    private void RenderRaceCards(GameData data, string race)
    {
        if (!data.TryGetRaceSlice(race, out var slice))
        {
            _summaryLabel.Text = $"{ZhHans.Simplify(race)} 数据未加载。";
            return;
        }

        var buildings = slice.Buildings.Select(data.GetBuilding).ToList();
        var producerCount = buildings.Count(b => b.SpawnUnitId is not null);
        var funcCount = buildings.Count - producerCount;
        _summaryLabel.Text =
            $"{ZhHans.Simplify(race)}：共 {buildings.Count} 项建筑与升级（产兵 {producerCount} 项 · 功能建筑 {funcCount} 座）";

        var grid = new GridContainer
        {
            Name = "RaceGrid",
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 12);
        _contentHost.AddChild(grid);

        foreach (var b in buildings)
        {
            grid.AddChild(BuildEntryCard(data, slice, b));
        }
    }

    private Control BuildEntryCard(GameData data, SliceConfig slice, BuildingDefinition b)
    {
        var isFunc = b.SpawnUnitId is null;
        var borderColor = isFunc ? UiPalette.Accent.ToHtml(false) : UiPalette.PanelBorder.ToHtml(false);
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var box = UiKit.MakePanelBox(borderColor, 1, 12, "#0f1d2b");
        box.CornerRadiusTopLeft = 8;
        box.CornerRadiusTopRight = 8;
        box.CornerRadiusBottomLeft = 8;
        box.CornerRadiusBottomRight = 8;
        card.AddThemeStyleboxOverride("panel", box);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);

        var tex = b.SpawnUnitId is { Length: > 0 } uid
            ? PixelArtLibrary.GetCardUnitTexture(b.Id, uid, 0, 56) ?? PixelArtLibrary.GetCardBuildingTexture(b.Id, 56)
            : PixelArtLibrary.GetCardBuildingTexture(b.Id, 56);
        if (tex is not null)
        {
            var icon = new TextureRect
            {
                Texture = tex,
                CustomMinimumSize = new Vector2(56, 56),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            row.AddChild(icon);
        }
        else
        {
            var badge = UiKit.CreateLabel(
                "Badge",
                isFunc ? "功" : "兵",
                22,
                isFunc ? UiPalette.Accent : UiPalette.Blue,
                center: true);
            badge.CustomMinimumSize = new Vector2(56, 56);
            badge.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(badge);
        }

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        textCol.AddThemeConstantOverride("separation", 3);
        row.AddChild(textCol);

        var tierLabel = b.RequiredTechLevel switch
        {
            0 => "基础",
            1 => "1级",
            2 => "2级",
            _ => "3级",
        };
        var costText = b.LumberCost > 0 ? $"{b.GoldCost}金+{b.LumberCost}木" : $"{b.GoldCost}金";
        var fromText = b.PreviousBuildingId is { Length: > 0 } prevId && data.Buildings.TryGetValue(prevId, out var prev)
            ? $" · 由「{ZhHans.Simplify(prev.Name)}」升级"
            : string.Empty;
        textCol.AddChild(UiKit.CreateLabel(
            "Header",
            $"{ZhHans.Simplify(b.Name)}  [{tierLabel}]  {costText}{fromText}",
            17,
            isFunc ? UiPalette.Accent : UiPalette.BrightText,
            wrap: true));

        if (b.SpawnUnitId is { Length: > 0 } unitId && data.Units.TryGetValue(unitId, out var u))
        {
            var interval = slice.ProductionRules?.SpawnIntervalSecondsByBuildingId.TryGetValue(b.Id, out var ov) == true && ov > 0
                ? ov
                : u.SpawnIntervalSeconds;
            var atkText = u.Attacks.Count > 0
                ? $"{ProductionHudCatalog.AttackLabel(u.Attacks[0].Type)} {u.Attacks[0].Plus + u.Attacks[0].Dice}-{u.Attacks[0].Plus + u.Attacks[0].Dice * u.Attacks[0].Sides} / {u.Attacks[0].CooldownSeconds:0.##}s / 射程{u.Attacks[0].Range:0}"
                : "无普攻";
            var flyText = u.IsFlying ? "飞行" : "地面";
            textCol.AddChild(UiKit.CreateLabel(
                "Stats",
                $"产出：{ZhHans.Simplify(u.Name)}（每{interval:0.#}s）· HP {u.MaxHp:0} · {ProductionHudCatalog.ArmorLabel(u.ArmorType)}{u.Armor:0.#} · 移速{u.MoveSpeed:0} · {flyText} · {atkText}",
                14,
                UiPalette.SoftText,
                wrap: true));
            textCol.AddChild(UiKit.CreateLabel(
                "Skills",
                ProductionHudCatalog.UnitSkillsLine(u),
                13,
                UiPalette.DimText,
                wrap: true));
        }
        else
        {
            textCol.AddChild(UiKit.CreateLabel(
                "Stats",
                "功能建筑 · 提供光环增益、防御塔炮击、冻结干扰或资源复制等战场效果（可在对局底部悬停查看详细数值）。",
                14,
                UiPalette.SoftText,
                wrap: true));
        }

        return card;
    }

    private void RenderDamageMatrix(GameData data)
    {
        _summaryLabel.Text = "攻防克制倍率表（行 = 攻击类型，列 = 护甲类型；绿字 ≥125% 克制，红字 ≤75% 受减伤）";

        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.PanelBorder, 1, 18, "#0f1d2b"));
        _contentHost.AddChild(panel);

        var grid = new GridContainer
        {
            Name = "DamageMatrixGrid",
            Columns = MatrixArmors.Length + 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        panel.AddChild(grid);

        grid.AddChild(MakeMatrixCell("攻击 \\ 护甲", UiPalette.Accent, isHeader: true));
        foreach (var armor in MatrixArmors)
        {
            grid.AddChild(MakeMatrixCell(ProductionHudCatalog.ArmorLabel(armor), UiPalette.Blue, isHeader: true));
        }

        foreach (var attack in MatrixAttacks)
        {
            grid.AddChild(MakeMatrixCell(ProductionHudCatalog.AttackLabel(attack), UiPalette.BrightText, isHeader: true));
            foreach (var armor in MatrixArmors)
            {
                var mult = data.GetDamageMultiplier(attack, armor);
                var pct = (int)Math.Round(mult * 100.0);
                var color = pct >= 125
                    ? UiPalette.Green
                    : pct <= 75
                        ? UiPalette.ErrorText
                        : UiPalette.SoftText;
                grid.AddChild(MakeMatrixCell($"{pct}%", color, isHeader: false));
            }
        }
    }

    private static Control MakeMatrixCell(string text, Color color, bool isHeader)
    {
        var box = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 44),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        box.AddThemeStyleboxOverride(
            "panel",
            UiKit.MakePanelBox(isHeader ? "#2a4459" : "#1d3040", 1, 6, isHeader ? "#132332" : "#0b1620"));
        var label = UiKit.CreateLabel("Cell", text, isHeader ? 16 : 18, color, center: true);
        label.VerticalAlignment = VerticalAlignment.Center;
        box.AddChild(label);
        return box;
    }
}
