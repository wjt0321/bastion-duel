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

    public Button CloseButton { get; private set; } = null!;
    public readonly Dictionary<string, Button> ItemButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _itemLit = new(StringComparer.Ordinal);
    private readonly List<string> _exclusiveIds = new();
    private GridContainer _grid = null!;
    private Label _eyebrow = null!;
    private Label _resources = null!;
    private Label _staffStatus = null!;
    private Label _highStaffInfo = null!;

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
            CustomMinimumSize = new Vector2(1260, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.Blue, 3, 38));
        center.AddChild(card);
        var content = new VBoxContainer { Name = "ShopContent" };
        content.AddThemeConstantOverride("separation", 8);
        card.AddChild(content);
        _eyebrow = UiKit.CreateLabel("Eyebrow", "商店 · 选购期间暂停对局", 20, UiPalette.Blue, center: true);
        content.AddChild(_eyebrow);
        content.AddChild(UiKit.CreateLabel("Title", "道具与补给", 42, UiPalette.BrightText, center: true));
        _resources = UiKit.CreateLabel("Resources", "", 21, UiPalette.SoftText, center: true);
        content.AddChild(_resources);
        _staffStatus = UiKit.CreateLabel("StaffStatus", "", 18, UiPalette.SoftText, center: true);
        content.AddChild(_staffStatus);
        content.AddChild(UiKit.CreateLabel(
            "Boundary",
            "治疗卷轴在战场内选点：半径1000内有存活友军且金币足够才扣150金；\n法杖和修理之歌在己方半场选点，合成品落在最后确认的位置；闪电球与法珠首次购买后可免费再用。",
            17,
            UiPalette.DimText,
            wrap: true,
            center: true));
        _grid = new GridContainer { Name = "ShopGrid", Columns = 3 };
        _grid.AddThemeConstantOverride("h_separation", 14);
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
        _highStaffInfo = UiKit.CreateLabel(
            "I00HInfo",
            "至尊爆破法杖\n合成产物，不直接出售\n爆破法杖+强效爆破法杖 → 至尊爆破法杖",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true);
        _highStaffInfo.CustomMinimumSize = new Vector2(392, 84);
        _highStaffInfo.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _grid.AddChild(_highStaffInfo);
        AddItem(_grid, "I00C", "地雷");
        AddItem(_grid, "I00F", "RS-魔法");
        AddItem(_grid, "I005", "治疗卷轴");
        AddItem(_grid, "h012", "财宝箱");
        AddItem(_grid, "I00B", "核弹发射器");
        CloseButton = UiKit.CreateButton("ShopCloseButton", "关闭商店 · 继续对局（Esc）", 23, accent: true);
        CloseButton.CustomMinimumSize = new Vector2(0, 58);
        CloseButton.Pressed += () => EmitSignal(SignalName.CloseRequested);
        content.AddChild(CloseButton);
        content.AddChild(UiKit.CreateLabel(
            "Footer",
            "库存按对局时间恢复。亮蓝 = 买得起且可立即使用；灰色 = 买不起、售罄或条件未满足（差额与补货时间见卡片）。",
            17,
            UiPalette.DimText,
            wrap: true,
            center: true));
    }

    private void AddItem(GridContainer grid, string id, string name)
    {
        var button = UiKit.CreateButton($"ShopItem{ id }Button", name, 19, accent: false);
        button.CustomMinimumSize = new Vector2(392, 84);
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        button.Pressed += () => EmitSignal(SignalName.BuyRequested, id);
        UiKit.ApplyShopItemStyle(button, 19, available: false);
        _itemLit[id] = false;
        grid.AddChild(button);
        ItemButtons[id] = button;
    }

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

        _resources.Text = $"金 {p.Gold}　木 {p.Lumber}　食物 {p.FoodUsed}/{p.FoodCap}　击杀 {p.Kills}　持有被动 {PassiveItemsText(p)}";
        _staffStatus.Text =
            $"爆破法杖持有：爆破法杖×{p.ExplosiveStaffI001Count}　强效爆破法杖×{p.ExplosiveStaffI002Count}　至尊爆破法杖×{p.ExplosiveStaffI00HCount}　" +
            "射程 750 · 护甲半径 500 · 修理半径 700";
        _highStaffInfo.Text =
            $"至尊爆破法杖 ×{p.ExplosiveStaffI00HCount}\n2×爆破法杖 → 强效爆破法杖；爆破法杖+强效爆破法杖 → 至尊爆破法杖\n每0.8秒200伤 · 范围护甲+4";

        var hasEnemy = sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Enemy);
        var hasFriendlyUnit = sim.Units.Any(u => u.IsAlive && u.Owner == p.Id);
        UpdateOrb(sim, "I006", "闪电球", p.HasLightningBallItem,
            p.LightningCooldownTicksRemaining, hasEnemy);
        UpdateOrb(sim, "I00J", "神奇法珠", p.HasLightningJadeItem,
            p.LightningJadeCooldownTicksRemaining, hasEnemy);
        var remainingDouble = Math.Max(0, p.DoubleAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem(sim, "I008", $"双倍攻击 · {BattleSimulation.DoubleAttackGoldCost}金", true,
            remainingDouble > 0 ? $"生效中 {remainingDouble:0.0} 秒 · +100%\n持续29秒 · 60秒补货" : "消耗型 · 29秒友军伤害+100%\n限地面/空中单位，不含建筑");
        var remainingQuad = Math.Max(0, p.QuadAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem(sim, "I007", "四倍攻击 · 1400金", true,
            remainingQuad > 0 ? $"生效中 {remainingQuad:0.0} 秒 · +300%\n持续29秒 · 60秒补货" : "消耗型 · 29秒友军伤害+300%\n限地面/空中单位，不含建筑");
        UpdatePassive(sim, "I003", $"攻击战鼓 · {BattleSimulation.AttackDrumGoldCost}金", "全图友军单位伤害 +33%\n永久 · 同名不可叠加");
        UpdatePassive(sim, "I00A", $"加速号角 · {BattleSimulation.ItemSpeedHornGoldCost}金", "全图友军移速+15% · 攻速+30%\n永久 · 同名不可叠加");
        UpdatePassive(sim, "I00E", $"法力恢复符文 · {BattleSimulation.ManaRuneGoldCost}金", "友方建筑回蓝 +12%\n全域 · 同名不可叠加");
        UpdatePassive(sim, "I00G", $"血月之心 · {BattleSimulation.BloodMoonGoldCost}金", "所有敌方单位护甲 -5\n全域 · 同名不可叠加");
        SetItem(sim, "I009", $"修理之歌 · 500金 · 已购{p.RepairSongStacks}层", true,
            "700范围友方建筑每秒回复3.5生命\n在己方半场选点，可叠加");
        SetItem(sim, "I001", "爆破法杖 · 150金/200木", true,
            "每秒60伤 · 护甲+2 · 选点放置\n两把合成强效爆破法杖；爆破法杖+强效爆破法杖合成至尊爆破法杖");
        SetItem(sim, "I002", "强效爆破法杖 · 300金/600木", true,
            "每秒140伤 · 护甲+3 · 选点放置\n和爆破法杖合成至尊爆破法杖");
        SetItem(sim, "I00C", $"地雷 · {BattleSimulation.MineItemGoldCost}金", !p.HasMineItem,
            p.HasMineItem
                ? "已生效 · 武器基础伤害 +9\n全图友军生效；爆炸效果不实装"
                : "友方单位武器伤害 +9\n全图友军生效；爆炸效果不实装");
        SetItem(sim, "I00F", "RS-魔法 · 325金", hasEnemy,
            hasEnemy ? "自动对最早的敌兵释放3波范围伤害\n固定法术，不随机"
                     : "暂无敌军目标\n购买时释放3波范围伤害");
        SetItem(sim, "I005", "治疗卷轴 · 150金", hasFriendlyUnit,
            hasFriendlyUnit
                ? "范围1000 · +400血 +150蓝 +8甲30秒\n选定有友军的落点后消耗"
                : "尚无存活友方单位\n+400生命 +150法力 +8护甲30秒");
        if (hasVault)
        {
            var vaults = sim.GetTreasuryVaultCount(p.Id);
            SetItem(sim, "h012", $"财宝箱 · 350金/500木 · 已建{vaults}", true,
                $"点此进入地图落点 · 收入倍率 ×{sim.GetTreasuryVaultIncomeMultiplier(p.Id):0.####}\n需科技3级 · 1秒650HP · 完工才计入，被毁即回落");
        }

        UpdateNuclearLauncher(sim);
        UpdateExclusiveItems(sim);
    }

    /// <summary>
    /// Adds or removes the current race's preset-exclusive cards (機械:
    /// I0M1 超频模块 / I0M2 能量护盾) so switching races never leaves a
    /// stale card from another slice in the grid.
    /// </summary>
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
                    ? $"生效中 {remaining:0.0} 秒 · 全图友军攻速 +{rule.Value * 100:0.#}%"
                    : $"消耗型 · {rule.DurationSeconds:0.#}秒全图友军攻速 +{rule.Value * 100:0.#}%";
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
        var p = sim.Player;
        var max = BattleSimulation.NuclearLauncherMaxStock;
        if (!sim.IsNuclearModeEnabled)
        {
            SetItem(sim, "I00B", "核弹发射器 · 1200金 · 核战未开启", false,
                "需在主菜单开启“核战模式”后上架\n库存10 · 每120秒恢复1 · 20秒施工");
            return;
        }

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
            : $"核战模式 · 已部署 {built} 座\n点此进入地图落点 · 确认后扣1200金与1库存\n20秒建成1000HP · 完工每5秒发射 · 被毁不取消已发射导弹";
        SetItem(sim, "I00B", $"核弹发射器 · 1200金 · {status}", stock > 0, info);
    }

    private void UpdateOrb(BattleSimulation sim, string id, string name, bool owned, int cooldown, bool hasTarget)
    {
        var seconds = cooldown * SimConstants.SecondsPerTick;
        var enabled = hasTarget && cooldown <= 0;
        var description = cooldown > 0
            ? $"冷却中 {seconds:0.0} 秒 · 已拥有\n冷却完毕可免费再用"
            : owned
                ? "已拥有 · 免费释放\n1000法伤/10目标/半径600 · 各自60秒冷却"
                : "1000法伤 · 10目标 · 半径600\n首次购买时释放，之后每60秒免费再用";
        if (!hasTarget && cooldown <= 0)
        {
            description = "暂无敌军目标\n1000法伤 · 10目标 · 半径600";
        }

        SetItem(sim, id, name + (owned ? " · 已拥有" : " · 首次550金"), enabled, description);
    }

    private void UpdatePassive(BattleSimulation sim, string id, string name, string normal)
    {
        var owned = sim.Player.HasItemAura(id);
        SetItem(sim, id, name, !owned,
            owned ? "已生效（可能由合作力量提供）\n永久 · 同名不可叠加" : normal);
    }

    /// <summary>
    /// Final card state for one shop item. Rule eligibility comes from the
    /// caller; price, ownership exemption and stock come from BastionCore so
    /// the UI never duplicates economy values.
    /// </summary>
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

        string? supply = null;
        if (stock is { } stockValue && !ownedSkip)
        {
            var seconds = (int)Math.Ceiling(stockValue.NextSupplyTicks * SimConstants.SecondsPerTick);
            supply = stockValue.AwaitingFirstSale
                ? $"{seconds} 秒后上架"
                : $"库存 {stockValue.Count}/{stockValue.Capacity}" +
                  (seconds > 0 ? $" · {seconds} 秒后补货" : string.Empty);
        }

        var descriptionLines = description.Split('\n');
        var line1 = descriptionLines.Length > 0 ? descriptionLines[0] : string.Empty;
        var line2 = descriptionLines.Length > 1 ? descriptionLines[1] : string.Empty;
        if (supply is not null)
        {
            line2 = supply;
        }

        if (ruleEnabled && !affordable && (stock is null || ownedSkip || stockOk))
        {
            line2 = ShortfallText(shortGold, shortLumber);
        }

        button.Disabled = !enabled;
        button.Text = string.IsNullOrEmpty(line2)
            ? title + "\n" + line1
            : title + "\n" + line1 + "\n" + line2;

        var tooltip = description;
        if (price is { } priceTextValue)
        {
            tooltip += $"\n价格：{priceTextValue.Gold}金" +
                       (priceTextValue.Lumber > 0 ? $" + {priceTextValue.Lumber}木" : string.Empty);
        }

        if (ruleEnabled && !affordable)
        {
            tooltip += "\n" + ShortfallText(shortGold, shortLumber);
        }
        else if (!enabled && supply is not null)
        {
            tooltip += "\n" + supply;
        }

        button.TooltipText = tooltip;
        if (!_itemLit.TryGetValue(id, out var lit) || lit != enabled)
        {
            UiKit.ApplyShopItemStyle(button, 19, enabled);
            _itemLit[id] = enabled;
        }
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
