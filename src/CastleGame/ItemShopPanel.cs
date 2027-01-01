using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Dedicated item counter. The compact bottom toolbar had reached 9px type;
/// this panel owns every direct-buy item button while battle ticking is held.
/// Every card is state-driven: bright and clickable only when its rule gate
/// passes, stock is available and the player can pay the core shop price;
/// otherwise it stays neutral gray and names the shortfall or restock time.
/// </summary>
public partial class ItemShopPanel : Control
{
    [Signal]
    public delegate void BuyRequestedEventHandler(string itemId);

    [Signal]
    public delegate void CloseRequestedEventHandler();

    private sealed class ShopCardWidgets
    {
        public TextureRect IconRect { get; init; } = null!;
        public PanelContainer IconFrame { get; init; } = null!;
        public RichTextLabel TitleLabel { get; init; } = null!;
        public RichTextLabel DescLabel { get; init; } = null!;
        public RichTextLabel MetaLabel { get; init; } = null!;
    }

    public Button CloseButton { get; private set; } = null!;
    public readonly Dictionary<string, Button> ItemButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ShopCardWidgets> _cardWidgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _itemLit = new(StringComparer.Ordinal);
    private readonly List<string> _exclusiveIds = new();
    private GridContainer _grid = null!;
    private Label _eyebrow = null!;
    private RichTextLabel _resources = null!;
    private RichTextLabel _staffStatus = null!;
    private RichTextLabel _highStaffInfo = null!;
    private TextureRect _highStaffIcon = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade = new ColorRect
        {
            Name = "ShopShade",
            Color = new Color(0.015f, 0.035f, 0.065f, 0.94f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer { Name = "ShopCenter" };
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var card = new PanelContainer
        {
            Name = "ShopCard",
            CustomMinimumSize = new Vector2(1300, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.Blue, 3, 30));
        center.AddChild(card);
        var content = new VBoxContainer { Name = "ShopContent" };
        content.AddThemeConstantOverride("separation", 8);
        card.AddChild(content);
        _eyebrow = UiKit.CreateLabel("Eyebrow", "商店 · 选购期间暂停对局", 19, UiPalette.Blue, center: true);
        content.AddChild(_eyebrow);
        content.AddChild(UiKit.CreateLabel("Title", "道具与补给", 38, UiPalette.BrightText, center: true));
        _resources = CreateCenteredRich("Resources", 19, UiPalette.SoftText);
        content.AddChild(_resources);
        _staffStatus = CreateCenteredRich("StaffStatus", 16, UiPalette.SoftText);
        content.AddChild(_staffStatus);
        var boundary = CreateCenteredRich("Boundary", 15, UiPalette.DimText);
        boundary.Text = "[center]" + HoverTextFormatter.ToBbcode(
            "治疗卷轴在战场内选点：半径 1000 内有存活友军且金币足够才扣 150金；法杖和修理之歌在己方半场选点，合成品落在最后确认位置；闪电球与法珠首次购买后可免费再用。",
            UiPalette.DimText) + "[/center]";
        content.AddChild(boundary);

        _grid = new GridContainer { Name = "ShopGrid", Columns = 3 };
        _grid.AddThemeConstantOverride("h_separation", 12);
        _grid.AddThemeConstantOverride("v_separation", 8);
        content.AddChild(_grid);
        AddItem(_grid, "I006", "闪电球");
        AddItem(_grid, "I00J", "神奇法珠");
        AddItem(_grid, "I008", "双倍攻击");
        AddItem(_grid, "I007", "四倍攻击");
        AddItem(_grid, "I003", "攻击战鼓");
        AddItem(_grid, "I00A", "加速号角");
        AddItem(_grid, "I00E", "法力恢复符文");
        AddItem(_grid, "I00G", "血月之心");
        AddItem(_grid, "I009", "修理之歌");
        AddItem(_grid, "I001", "爆破法杖");
        AddItem(_grid, "I002", "强效爆破法杖");
        _grid.AddChild(CreateHighStaffCard());
        AddItem(_grid, "I00C", "地雷");
        AddItem(_grid, "I00F", "RS-魔法");
        AddItem(_grid, "I005", "治疗卷轴");
        AddItem(_grid, "h012", "财宝箱");
        AddItem(_grid, "I00B", "核弹发射器");

        CloseButton = UiKit.CreateButton("ShopCloseButton", "关闭商店 · 继续对局（Esc）", 22, accent: true);
        CloseButton.CustomMinimumSize = new Vector2(0, 54);
        CloseButton.Pressed += () => EmitSignal(SignalName.CloseRequested);
        content.AddChild(CloseButton);
        var footer = CreateCenteredRich("Footer", 15, UiPalette.DimText);
        footer.Text = "[center]" + HoverTextFormatter.ToBbcode(
            "库存按对局时间恢复。亮蓝 = 可购买且可立即使用；灰色 = 金币不足、售罄或条件未满足（差额与补货时间见卡片）。",
            UiPalette.DimText) + "[/center]";
        content.AddChild(footer);
    }

    private static RichTextLabel CreateCenteredRich(string name, int fontSize, Color baseColor)
    {
        var rtl = new RichTextLabel
        {
            Name = name,
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", baseColor);
        return rtl;
    }

    private PanelContainer CreateHighStaffCard()
    {
        var panel = new PanelContainer
        {
            Name = "I00HInfoCard",
            CustomMinimumSize = new Vector2(408, 86),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var style = new StyleBoxFlat
        {
            BgColor = Color.FromHtml("#0d1824"),
            BorderColor = Color.FromHtml("#3a5268"),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        panel.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        panel.AddChild(row);

        var iconFrame = CreateIconFrame(Color.FromHtml("#4b6378"), out _highStaffIcon);
        row.AddChild(iconFrame);

        _highStaffInfo = new RichTextLabel
        {
            Name = "I00HInfo",
            BbcodeEnabled = true,
            FitContent = false,
            ScrollActive = false,
            SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _highStaffInfo.AddThemeFontSizeOverride("normal_font_size", 14);
        _highStaffInfo.AddThemeColorOverride("default_color", UiPalette.DimText);
        _highStaffInfo.AddThemeConstantOverride("line_separation", 2);
        row.AddChild(_highStaffInfo);
        return panel;
    }

    private static PanelContainer CreateIconFrame(Color borderColor, out TextureRect rect)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(52, 52),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = Color.FromHtml("#0c1824"),
            BorderColor = borderColor,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 4,
            ContentMarginRight = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        });
        rect = new TextureRect
        {
            CustomMinimumSize = new Vector2(42, 42),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddChild(rect);
        return frame;
    }

    private void AddItem(GridContainer grid, string id, string name)
    {
        var button = UiKit.CreateButton($"ShopItem{id}Button", string.Empty, 16, accent: false);
        button.CustomMinimumSize = new Vector2(408, 86);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.Pressed += () => EmitSignal(SignalName.BuyRequested, id);
        UiKit.ApplyShopItemStyle(button, 16, available: false);
        ApplyHiddenButtonTextColors(button);
        _itemLit[id] = false;

        var margin = new MarginContainer
        {
            Name = "CardMargin",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 10);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        button.AddChild(margin);

        var row = new HBoxContainer
        {
            Name = "CardRow",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 10);
        margin.AddChild(row);

        var iconFrame = CreateIconFrame(Color.FromHtml("#3c5064"), out var iconRect);
        row.AddChild(iconFrame);

        var textCol = new VBoxContainer
        {
            Name = "TextCol",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        textCol.AddThemeConstantOverride("separation", 2);
        row.AddChild(textCol);

        var titleLbl = MakeCardRich("TitleLbl", 16, UiPalette.BrightText);
        var descLbl = MakeCardRich("DescLbl", 13, UiPalette.SoftText);
        var metaLbl = MakeCardRich("MetaLbl", 13, UiPalette.DimText);
        textCol.AddChild(titleLbl);
        textCol.AddChild(descLbl);
        textCol.AddChild(metaLbl);

        _cardWidgets[id] = new ShopCardWidgets
        {
            IconRect = iconRect,
            IconFrame = iconFrame,
            TitleLabel = titleLbl,
            DescLabel = descLbl,
            MetaLabel = metaLbl,
        };

        grid.AddChild(button);
        ItemButtons[id] = button;
    }

    private static RichTextLabel MakeCardRich(string name, int fontSize, Color baseColor)
    {
        var rtl = new RichTextLabel
        {
            Name = name,
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", baseColor);
        return rtl;
    }

    private static Texture2D? ResolveShopItemIcon(string id, bool dimmed) => id switch
    {
        "I006" => PixelArtLibrary.GetFxThumb("orb_lightning", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_gem", 42, dimmed),
        "I00J" => PixelArtLibrary.GetFxThumb("orb_arcane", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_gem", 42, dimmed),
        "I008" => PixelArtLibrary.GetFxThumb("rage_burst", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_swords", 42, dimmed),
        "I007" => PixelArtLibrary.GetFxThumb("chaos_roar", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_swords", 42, dimmed),
        "I003" => PixelArtLibrary.GetUiIconThumb("shop_drum", 42, dimmed),
        "I00A" => PixelArtLibrary.GetUiIconThumb("shop_horn", 42, dimmed),
        "I00E" => PixelArtLibrary.GetUiIconThumb("shop_mana_rune", 42, dimmed),
        "I00G" => PixelArtLibrary.GetUiIconThumb("shop_blood_moon", 42, dimmed),
        "I009" => PixelArtLibrary.GetUiIconThumb("shop_repair_song", 42, dimmed),
        "I001" => PixelArtLibrary.GetUiIconThumb("shop_staff_1", 42, dimmed),
        "I002" => PixelArtLibrary.GetUiIconThumb("shop_staff_2", 42, dimmed),
        "I00H" => PixelArtLibrary.GetFxThumb("sun_pillar", 3, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("shop_staff_2", 42, dimmed),
        "I00C" => PixelArtLibrary.GetUiIconThumb("shop_mine", 42, dimmed),
        "I00F" => PixelArtLibrary.GetUiIconThumb("shop_spellbook", 42, dimmed),
        "I005" => PixelArtLibrary.GetFxThumb("heal_light", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_hp", 42, dimmed),
        "h012" => PixelArtLibrary.GetCardBuildingTexture("h012", 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_gold", 42, dimmed),
        "I00B" => PixelArtLibrary.GetFxThumb("nuclear_blast", 2, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("menu_nuclear", 42, dimmed),
        "I0M1" => PixelArtLibrary.GetFxThumb("cast_spark", 1, 42, dimmed) ?? PixelArtLibrary.GetUiIconThumb("icon_speed", 42, dimmed),
        "I0M2" => PixelArtLibrary.GetUiIconThumb("icon_shield_magic", 42, dimmed),
        _ => PixelArtLibrary.GetUiIconThumb("icon_gem", 42, dimmed),
    };

    public void UpdateView(BattleSimulation sim)
    {
        var p = sim.Player;
        var hasVault = sim.PlayerSlice.ProductionRules?.BuildingCombat.ContainsKey("h012") == true;
        SyncExclusiveItems(sim);
        _eyebrow.Text = ZhHans.Simplify($"{sim.PlayerSlice.PlayerRace}商店 · 选购期间暂停对局");
        if (ItemButtons.TryGetValue("h012", out var vaultButton))
        {
            vaultButton.Visible = hasVault;
        }

        _resources.Text = "[center]" + HoverTextFormatter.ToBbcode(
            $"金 {p.Gold}　木 {p.Lumber}　传说食物 {p.FoodUsed}/{p.FoodCap}　击杀 {p.Kills}　持有被动：{PassiveItemsText(p)}",
            UiPalette.SoftText) + "[/center]";
        _staffStatus.Text = "[center]" + HoverTextFormatter.ToBbcode(
            $"爆破法杖持有：爆破法杖×{p.ExplosiveStaffI001Count}　强效×{p.ExplosiveStaffI002Count}　至尊×{p.ExplosiveStaffI00HCount}　射程 750 · 护甲半径 500 · 修理半径 700",
            UiPalette.SoftText) + "[/center]";

        _highStaffIcon.Texture = ResolveShopItemIcon("I00H", dimmed: p.ExplosiveStaffI00HCount == 0);
        _highStaffInfo.Text = HoverTextFormatter.ToBbcode(
            $"至尊爆破法杖 ×{p.ExplosiveStaffI00HCount}（合成产物）\n2×爆破法杖 → 强效；爆破 + 强效 → 至尊\n每 0.8秒 200伤 · 范围护甲 +4",
            p.ExplosiveStaffI00HCount > 0 ? UiPalette.SoftText : UiPalette.DimText);

        var hasEnemy = sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Enemy);
        var hasFriendlyUnit = sim.Units.Any(u => u.IsAlive && u.Owner == p.Id);
        UpdateOrb(sim, "I006", "闪电球", p.HasLightningBallItem,
            p.LightningCooldownTicksRemaining, hasEnemy);
        UpdateOrb(sim, "I00J", "神奇法珠", p.HasLightningJadeItem,
            p.LightningJadeCooldownTicksRemaining, hasEnemy);
        var remainingDouble = Math.Max(0, p.DoubleAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem(sim, "I008", $"双倍攻击 · {BattleSimulation.DoubleAttackGoldCost}金", true,
            remainingDouble > 0 ? $"生效中 {remainingDouble:0.0} 秒 · +100%\n持续 29秒 · 60秒补货" : "29秒友军伤害 +100%（不含建筑）\n消耗型 · 60秒补货");
        var remainingQuad = Math.Max(0, p.QuadAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem(sim, "I007", "四倍攻击 · 1400金", true,
            remainingQuad > 0 ? $"生效中 {remainingQuad:0.0} 秒 · +300%\n持续 29秒 · 60秒补货" : "29秒友军伤害 +300%（不含建筑）\n消耗型 · 60秒补货");
        UpdatePassive(sim, "I003", $"攻击战鼓 · {BattleSimulation.AttackDrumGoldCost}金", "全图友军攻击伤害 +33%\n永久 · 同名不可叠加");
        UpdatePassive(sim, "I00A", $"加速号角 · {BattleSimulation.ItemSpeedHornGoldCost}金", "全图友军移速 +15% · 攻速 +30%\n永久 · 同名不可叠加");
        UpdatePassive(sim, "I00E", $"法力恢复符文 · {BattleSimulation.ManaRuneGoldCost}金", "仅号角回蓝速度 +12%（唯一回蓝建筑）\n全军永久 · 同名不可叠加");
        UpdatePassive(sim, "I00G", $"血月之心 · {BattleSimulation.BloodMoonGoldCost}金", "所有敌方单位护甲 -5\n全域 · 同名不可叠加");
        SetItem(sim, "I009", $"修理之歌 · 500金 · 已购{p.RepairSongStacks}层", true,
            "半径 700 友方建筑每秒回复 3.5生命\n在己方半场选点，可叠加");
        SetItem(sim, "I001", "爆破法杖 · 150金/200木", true,
            $"每 1秒对 750 内最近敌兵发 1 枚 {BattleSimulation.ExplosiveStaffI001DamagePerSecond:0} 伤单体追踪弹\n在 500 范围给建筑加 {BattleSimulation.ExplosiveStaffI001ArmorBonus:0} 护甲（取最高不叠）· 2×合成强效");
        SetItem(sim, "I002", "强效爆破法杖 · 300金/600木", true,
            $"每 1秒对 750 内最近敌兵发 1 枚 {BattleSimulation.ExplosiveStaffI002DamagePerSecond:0} 伤单体追踪弹\n在 500 范围给建筑加 {BattleSimulation.ExplosiveStaffI002ArmorBonus:0} 护甲（取最高不叠）· 与爆破合成至尊");
        SetItem(sim, "I00C", $"地雷 · {BattleSimulation.MineItemGoldCost}金", !p.HasMineItem,
            p.HasMineItem
                ? $"已生效 · 全图友军武器基础伤害 +{BattleSimulation.MineItemWeaponDamageBonus:0}\n永久生效，不含法术与建筑"
                : $"全图友军武器基础伤害 +{BattleSimulation.MineItemWeaponDamageBonus:0}\n永久生效 · 不含法术与建筑 · 不可重复购买");
        SetItem(sim, "I00F", "RS-魔法 · 325金", hasEnemy,
            hasEnemy ? "对最早敌兵范围 900 释放 3波法伤\n固定范围法术清场"
                     : "暂无敌军目标\n购买时释放 3波范围法伤");
        SetItem(sim, "I005", "治疗卷轴 · 150金", hasFriendlyUnit,
            hasFriendlyUnit
                ? "半径 1000 · +400血 +150蓝 +8甲 30秒\n选定有友军的落点后消耗"
                : "尚无存活友方单位\n+400生命 +150法力 +8护甲 30秒");
        if (hasVault)
        {
            var vaults = sim.GetTreasuryVaultCount(p.Id);
            SetItem(sim, "h012", $"财宝箱 · 350金/500木 · 已建{vaults}", true,
                $"收入倍率 ×{sim.GetTreasuryVaultIncomeMultiplier(p.Id):0.####} · 需科技 3 级\n施工 1秒 · HP 650 · 完工计入");
        }

        UpdateNuclearLauncher(sim);
        UpdateExclusiveItems(sim);
    }

    private void SyncExclusiveItems(BattleSimulation sim)
    {
        var rules = sim.PlayerSlice.ProductionRules?.ExclusiveShopItems;
        var count = rules?.Count ?? 0;
        var matches = count == _exclusiveIds.Count;
        if (matches && rules is not null)
        {
            for (var i = 0; i < count; i++)
            {
                if (!string.Equals(rules[i].Id, _exclusiveIds[i], StringComparison.Ordinal))
                {
                    matches = false;
                    break;
                }
            }
        }

        if (matches)
        {
            return;
        }

        foreach (var id in _exclusiveIds)
        {
            if (ItemButtons.Remove(id, out var oldButton))
            {
                _itemLit.Remove(id);
                _cardWidgets.Remove(id);
                if (oldButton.GetParent() == _grid)
                {
                    _grid.RemoveChild(oldButton);
                }

                oldButton.QueueFree();
            }
        }

        _exclusiveIds.Clear();
        if (rules is null)
        {
            return;
        }

        foreach (var rule in rules)
        {
            AddItem(_grid, rule.Id, ZhHans.Simplify(rule.Name));
            _exclusiveIds.Add(rule.Id);
        }
    }

    private void UpdateExclusiveItems(BattleSimulation sim)
    {
        var rules = sim.PlayerSlice.ProductionRules?.ExclusiveShopItems;
        if (rules is null || rules.Count == 0)
        {
            return;
        }

        var player = sim.Player;
        var hasFriendlyUnit = sim.Units.Any(u => u.IsAlive && u.Owner == player.Id);
        foreach (var rule in rules)
        {
            if (rule.Effect == "attack_speed")
            {
                var remaining = sim.GetMechOverclockRemainingSeconds(player.Id);
                var description = remaining > 0
                    ? $"生效中 {remaining:0.0} 秒 · 友军攻速 +{rule.Value * 100:0.#}%"
                    : $"消耗型 · {rule.DurationSeconds:0.#}秒友军攻速 +{rule.Value * 100:0.#}%";
                SetItem(sim, rule.Id,
                    $"{ZhHans.Simplify(rule.Name)} · {rule.GoldCost}金", true, description);
            }
            else if (rule.Effect == "shield")
            {
                SetItem(sim, rule.Id,
                    $"{ZhHans.Simplify(rule.Name)} · {rule.GoldCost}金", hasFriendlyUnit,
                    $"全体存活友军 +{rule.Value:0} 护甲蓝盾（挡 1 次建筑特殊伤害）");
            }
        }
    }

    private void UpdateNuclearLauncher(BattleSimulation sim)
    {
        if (ItemButtons.TryGetValue("I00B", out var nuclearButton))
        {
            nuclearButton.Visible = sim.IsNuclearModeEnabled;
        }

        if (!sim.IsNuclearModeEnabled)
        {
            return;
        }

        var p = sim.Player;
        var max = BattleSimulation.NuclearLauncherMaxStock;
        var stock = p.NuclearLauncherStock;
        var regenSeconds = sim.GetNuclearLauncherStockRegenSeconds(p.Id);
        var built = sim.GetNuclearLauncherCount(p.Id);
        var status = stock <= 0
            ? $"库存不足 · {regenSeconds:0}秒后+1"
            : stock < max
                ? $"库存 {stock}/{max} · 下一枚 {regenSeconds:0}秒"
                : $"库存 {stock}/{max} · 已满";
        var info = stock <= 0
            ? "核战模式 · 点此进入地图部署落点\n库存恢复后可再次部署"
            : $"核战模式 · 已部署 {built} 座 · 施工 20秒\n完工每 5秒发射 · HP 1000";
        SetItem(sim, "I00B", $"核弹发射器 · 1200金 · {status}", stock > 0, info);
    }

    private void UpdateOrb(BattleSimulation sim, string id, string name, bool owned, int cooldown, bool hasTarget)
    {
        var seconds = cooldown * SimConstants.SecondsPerTick;
        var enabled = hasTarget && cooldown <= 0;
        var description = cooldown > 0
            ? $"冷却中 {seconds:0.0} 秒 · 已拥有\n冷却完毕可免费再用"
            : owned
                ? "已拥有 · 免费释放（1000法伤 / 10目标）\n半径 600 · 60秒冷却"
                : "1000法伤 · 10目标 · 半径 600\n首次购买后每 60秒免费再用";
        if (!hasTarget && cooldown <= 0)
        {
            description = "暂无敌军目标\n1000法伤 · 10目标 · 半径 600";
        }

        SetItem(sim, id, name + (owned ? " · 已拥有" : " · 首次 550金"), enabled, description);
    }

    private void UpdatePassive(BattleSimulation sim, string id, string name, string normal)
    {
        var owned = sim.Player.HasItemAura(id);
        SetItem(sim, id, name, !owned,
            owned ? "已生效（含合作力量）\n永久 · 同名不可叠加" : normal);
    }

    private void SetItem(BattleSimulation sim, string id, string title, bool ruleEnabled, string description)
    {
        if (!ItemButtons.TryGetValue(id, out var button))
        {
            return;
        }

        var p = sim.Player;
        var ownedOrb = id switch
        {
            "I006" => p.HasLightningBallItem,
            "I00J" => p.HasLightningJadeItem,
            _ => false,
        };
        var ownedSkip = ownedOrb ||
            (id is "I003" or "I00A" or "I00E" or "I00G" && p.HasItemAura(id)) ||
            (id == "I00C" && p.HasMineItem);
        var price = sim.GetShopPrice(id);
        var shortGold = 0;
        var shortLumber = 0;
        if (!ownedOrb && price is { } priceValue)
        {
            shortGold = Math.Max(0, priceValue.Gold - p.Gold);
            shortLumber = Math.Max(0, priceValue.Lumber - p.Lumber);
        }

        var affordable = shortGold == 0 && shortLumber == 0;
        var stock = sim.GetShopStock(id);
        var stockOk = ownedOrb || stock is null || stock.Value.Count > 0;
        var enabled = ruleEnabled && affordable && stockOk;
        string? placementBlock = null;
        if (id == "h012" && !sim.CheckPlayerPlacementStart("h012", out var vaultBlockReason, out _))
        {
            enabled = false;
            placementBlock = vaultBlockReason;
        }

        string? supply = null;
        if (stock is { } stockValue && !ownedSkip)
        {
            var seconds = (int)Math.Ceiling(stockValue.NextSupplyTicks * SimConstants.SecondsPerTick);
            supply = stockValue.AwaitingFirstSale
                ? $"{seconds} 秒后上架"
                : $"库存 {stockValue.Count}/{stockValue.Capacity}" +
                  (seconds > 0 ? $" · {seconds} 秒后补货" : string.Empty);
        }

        string? statusLine = supply;
        if (ruleEnabled && !affordable && (stock is null || ownedSkip || stockOk))
        {
            statusLine = ShortfallText(shortGold, shortLumber);
        }

        if (placementBlock is not null)
        {
            statusLine = placementBlock;
        }

        button.Disabled = !enabled;
        button.Text = string.IsNullOrEmpty(statusLine)
            ? title + "\n" + description
            : title + "\n" + description + "\n" + statusLine;

        if (_cardWidgets.TryGetValue(id, out var widgets))
        {
            widgets.IconRect.Texture = ResolveShopItemIcon(id, dimmed: !enabled);
            widgets.IconRect.Modulate = enabled ? Colors.White : new Color(0.75f, 0.78f, 0.82f, 0.72f);
            if (widgets.IconFrame.GetThemeStylebox("panel") is StyleBoxFlat iconBox)
            {
                iconBox.BorderColor = enabled ? UiPalette.Blue.Lightened(0.25f) : Color.FromHtml("#33414e");
                iconBox.BgColor = enabled ? Color.FromHtml("#12263a") : Color.FromHtml("#0c131a");
            }

            var titleColor = enabled ? UiPalette.BrightText : Color.FromHtml("#8b98a6");
            var descColor = enabled ? UiPalette.SoftText : Color.FromHtml("#6d7b88");
            var metaColor = !enabled && ruleEnabled && !affordable
                ? Color.FromHtml("#ff8a7a")
                : enabled
                    ? Color.FromHtml("#9bc4dc")
                    : Color.FromHtml("#687582");
            widgets.TitleLabel.Text = HoverTextFormatter.ToBbcode(title, titleColor);
            widgets.DescLabel.Text = HoverTextFormatter.ToBbcode(description, descColor);
            widgets.MetaLabel.Text = string.IsNullOrEmpty(statusLine)
                ? string.Empty
                : HoverTextFormatter.ToBbcode(statusLine, metaColor);
        }

        var tooltip = description;
        if (price is { } priceTextValue)
        {
            tooltip += $"\n价格：{priceTextValue.Gold}金" +
                       (priceTextValue.Lumber > 0 ? $" + {priceTextValue.Lumber}木" : string.Empty);
        }

        if (!string.IsNullOrEmpty(statusLine))
        {
            tooltip += "\n" + statusLine;
        }

        button.TooltipText = tooltip;
        if (!_itemLit.TryGetValue(id, out var lit) || lit != enabled)
        {
            UiKit.ApplyShopItemStyle(button, 16, enabled);
            ApplyHiddenButtonTextColors(button);
            _itemLit[id] = enabled;
        }
    }

    private static void ApplyHiddenButtonTextColors(Button button)
    {
        var transparent = new Color(0f, 0f, 0f, 0f);
        button.AddThemeColorOverride("font_color", transparent);
        button.AddThemeColorOverride("font_hover_color", transparent);
        button.AddThemeColorOverride("font_pressed_color", transparent);
        button.AddThemeColorOverride("font_focus_color", transparent);
        button.AddThemeColorOverride("font_disabled_color", transparent);
    }

    private static string PassiveItemsText(FactionState player)
    {
        var names = new List<string>();
        foreach (var id in player.PassiveItemIds)
        {
            var name = id switch
            {
                "I003" => "攻击战鼓",
                "I00A" => "加速号角",
                "I00E" => "法力恢复符文",
                "I00G" => "血月之心",
                "I00I" => "合作力量",
                _ => null,
            };
            if (name is not null)
            {
                names.Add(name);
            }
        }

        return names.Count > 0 ? string.Join("、", names) : "无";
    }

    private static string ShortfallText(int shortGold, int shortLumber)
    {
        var parts = new List<string>();
        if (shortGold > 0)
        {
            parts.Add($"还差 {shortGold} 金");
        }

        if (shortLumber > 0)
        {
            parts.Add($"还差 {shortLumber} 木");
        }

        return string.Join(" · ", parts);
    }
}
