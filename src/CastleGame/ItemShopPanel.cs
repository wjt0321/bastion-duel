using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Dedicated item counter. The compact bottom toolbar had reached 9px type;
/// this panel owns every direct-buy item button while battle ticking is held.
/// </summary>
public partial class ItemShopPanel : Control
{
    [Signal]
    public delegate void BuyRequestedEventHandler(string itemId);

    [Signal]
    public delegate void CloseRequestedEventHandler();

    public Button CloseButton { get; private set; } = null!;
    public readonly Dictionary<string, Button> ItemButtons = new(StringComparer.Ordinal);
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
        content.AddChild(UiKit.CreateLabel("Eyebrow", "人族商店 · 战斗中暂停选购", 20, UiPalette.Blue, center: true));
        content.AddChild(UiKit.CreateLabel("Title", "道具与补给", 42, UiPalette.BrightText, center: true));
        _resources = UiKit.CreateLabel("Resources", "", 21, UiPalette.SoftText, center: true);
        content.AddChild(_resources);
        _staffStatus = UiKit.CreateLabel("StaffStatus", "", 18, UiPalette.SoftText, center: true);
        content.AddChild(_staffStatus);
        content.AddChild(UiKit.CreateLabel(
            "Boundary",
            "闪电球首次买入即释放；之后持有免费再用。被动直接启用，同名不叠加。核弹发射器仅在核战模式上架，采用库存10/每120秒恢复1；没有六格背包与其他库存上限，亦未实作全部道具。治疗卷轴I005每张150金，点卡后在战场选落点，半径1000内己方存活单位回复400生命、150法力（有法力池者）并+8护甲30秒，成功才扣费；不模拟物品冷却与库存恢复。",
            17,
            UiPalette.DimText,
            wrap: true,
            center: true));
        var grid = new GridContainer { Name = "ShopGrid", Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 8);
        content.AddChild(grid);
        AddItem(grid, "I006", "闪电球 I006");
        AddItem(grid, "I00J", "神奇法珠 I00J");
        AddItem(grid, "I008", "双倍攻击 I008");
        AddItem(grid, "I007", "四倍攻击 I007");
        AddItem(grid, "I003", "攻击战鼓 I003");
        AddItem(grid, "I00A", "加速号角 I00A");
        AddItem(grid, "I00E", "法力恢复符文 I00E");
        AddItem(grid, "I00G", "血月之心 I00G");
        AddItem(grid, "I009", "修理之歌 I009");
        AddItem(grid, "I001", "爆破法杖 I001");
        AddItem(grid, "I002", "强效爆破法杖 I002");
        _highStaffInfo = UiKit.CreateLabel(
            "I00HInfo",
            "至尊爆破法杖 I00H\n合成产物，不直接出售\nI001+I002 或 2×I001 自动链结",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true);
        _highStaffInfo.CustomMinimumSize = new Vector2(392, 84);
        _highStaffInfo.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        grid.AddChild(_highStaffInfo);
        AddItem(grid, "I00C", "地雷 I00C");
        AddItem(grid, "I00F", "RS-魔法 I00F");
        AddItem(grid, "I005", "治疗卷轴 I005");
        AddItem(grid, "h012", "财宝箱 h012");
        AddItem(grid, "I00B", "核弹发射器 I00B");
        CloseButton = UiKit.CreateButton("ShopCloseButton", "关闭商店 · 继续对局（Esc）", 23, accent: true);
        CloseButton.CustomMinimumSize = new Vector2(0, 58);
        CloseButton.Pressed += () => EmitSignal(SignalName.CloseRequested);
        content.AddChild(CloseButton);
        content.AddChild(UiKit.CreateLabel(
            "Footer",
            "按钮灰显表示尚无敌方目标、冷却中或已被动生效；金币不足仍可按，状态列会显示差额。打开商店期间模拟暂停，不补算时间。",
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
        grid.AddChild(button);
        ItemButtons[id] = button;
    }

    public void UpdateView(BattleSimulation sim)
    {
        var p = sim.Player;
        _resources.Text = $"金 {p.Gold}　木 {p.Lumber}　食物 {p.FoodUsed}/{p.FoodCap}　击杀 {p.Kills}　已合成：{string.Join("、", p.PassiveItemIds)}";
        _staffStatus.Text =
            $"爆破法杖持有：I001×{p.ExplosiveStaffI001Count}　I002×{p.ExplosiveStaffI002Count}　I00H×{p.ExplosiveStaffI00HCount}　" +
            $"目前对敌单位 {GetExplosiveDamage(p):0}伤/秒；友方单位护甲+{GetExplosiveArmor(p):0}";
        _highStaffInfo.Text =
            $"至尊爆破法杖 I00H ×{p.ExplosiveStaffI00HCount}\n合成产物，不直接出售\n250伤/秒（200每0.8秒）・友方单位护甲+4";
        UpdateOrb(sim, "I006", "闪电球 I006", p.HasLightningBallItem,
            p.LightningCooldownTicksRemaining, sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Enemy));
        UpdateOrb(sim, "I00J", "神奇法珠 I00J", p.HasLightningJadeItem,
            p.LightningJadeCooldownTicksRemaining, sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Enemy));
        var remainingDouble = Math.Max(0, p.DoubleAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem("I008", "双倍攻击 I008 · 600金", true,
            remainingDouble > 0 ? $"生效中 {remainingDouble:0.0} 秒 · +100%\n再购可延长，不叠加" : "消耗型 · 29秒友军伤害+100%\n限地面/空中单位，不含建筑");
        var remainingQuad = Math.Max(0, p.QuadAttackExpiresAtTick - sim.Tick) * SimConstants.SecondsPerTick;
        SetItem("I007", "四倍攻击 I007 · 1400金", true,
            remainingQuad > 0 ? $"生效中 {remainingQuad:0.0} 秒 · +300%\n再购可延长，不叠加" : "消耗型 · 29秒友军伤害+300%\n限地面/空中单位，不含建筑");
        UpdatePassive(sim, "I003", "攻击战鼓 I003 · 650金", 650, "全图友军单位伤害 +33%\n永久 · 同名不可叠加");
        UpdatePassive(sim, "I00A", "加速号角 I00A · 600金", 600, "全图友军移速 +15%\n攻速 +30% · 同名不可叠加");
        UpdatePassive(sim, "I00E", "法力恢复符文 I00E · 500金", 500, "友方有法力单位回蓝 +12%\n全域 · 同名不可叠加");
        UpdatePassive(sim, "I00G", "血月之心 I00G · 620金", 620, "所有敌方单位护甲 -5\n全域 · 同名不可叠加");
        SetItem("I009", $"修理之歌 I009 · 500金 · 已购{p.RepairSongStacks}层", true,
            "友方建筑每秒 +3.5生命，可重复叠加\n本作采用：全局全部己方生产建筑，含施工中");
        UpdateExplosiveStaff(sim, "I001", "爆破法杖 I001 · 150金/200木", 150, 200,
            p.ExplosiveStaffI001Count, "敌方单位每秒60伤 · 友方单位护甲+2\n全域Apxf/AHad光环 · 再买可合成");
        UpdateExplosiveStaff(sim, "I002", "强效爆破法杖 I002 · 300金/600木", 300, 600,
            p.ExplosiveStaffI002Count, "敌方单位每秒140伤 · 友方单位护甲+3\n全域Apxf/AHad光环 · 再买可合成");
        SetItem("I00C", "地雷 I00C · 400金", !p.HasMineItem,
            p.HasMineItem
                ? "已生效 · 武器基础伤害 +9\n全图友军生效；爆炸效果不实装"
                : "友方单位武器伤害 +9\n全图友军生效；爆炸效果不实装");
        var hasEnemy = sim.Units.Any(u => u.IsAlive && u.Owner == FactionId.Enemy);
        SetItem("I00F", "RS-魔法 I00F · 325金", hasEnemy,
            "法术池仅A0BH · 不随机\n购买即释放3波范围伤害，自动选最早敌人为中心");
        var hasFriendlyUnit = sim.Units.Any(u => u.IsAlive && u.Owner == p.Id);
        SetItem("I005", "治疗卷轴 I005 · 150金", hasFriendlyUnit,
            hasFriendlyUnit
                ? "点此进入落点 · 半径1000友军\n+400生命 +150法力 +8护甲30秒"
                : "尚无存活友方单位\n+400生命 +150法力 +8护甲30秒");
        var vaults = sim.GetTreasuryVaultCount(p.Id);
        SetItem("h012", $"财宝箱 h012 · 350金/500木 · 已建{vaults}", true,
            $"点此进入选路落点 · 收入倍率 ×{sim.GetTreasuryVaultIncomeMultiplier(p.Id):0.####}\n需tec3 · 1秒650HP · 完工才计入，被毁即回落");
        UpdateNuclearLauncher(sim);
    }

    private void UpdateNuclearLauncher(BattleSimulation sim)
    {
        var p = sim.Player;
        var max = BattleSimulation.NuclearLauncherMaxStock;
        if (!sim.IsNuclearModeEnabled)
        {
            SetItem("I00B", "核弹发射器 I00B · 1200金 · 核战未开启", false,
                "需在主菜单开启“核战模式”后上架\nI00B：库存10 · 每120秒恢复1 · 20秒施工");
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
            ? "核战模式 · 部署点在此进入选路落点\n库存恢复后可再次部署"
            : $"核战模式 · 已部署 {built} 座\n点此进入选路落点 · 确认后扣1200金与1库存\n20秒建成1000HP · 完工每5秒发射 · 被毁不取消已发射导弹";
        SetItem("I00B", $"核弹发射器 I00B · 1200金 · {status}", stock > 0, info);
    }

    private static double GetExplosiveDamage(FactionState p) =>
        (p.ExplosiveStaffI001Count > 0 ? 60 : 0) +
        (p.ExplosiveStaffI002Count > 0 ? 140 : 0) +
        (p.ExplosiveStaffI00HCount > 0 ? 250 : 0);

    private static double GetExplosiveArmor(FactionState p) =>
        p.ExplosiveStaffI00HCount > 0 ? 4 :
        p.ExplosiveStaffI002Count > 0 ? 3 :
        p.ExplosiveStaffI001Count > 0 ? 2 : 0;

    private void UpdateExplosiveStaff(BattleSimulation sim, string id, string name, int gold, int lumber,
        int owned, string normal)
    {
        SetItem(id, name, true,
            owned > 0 ? $"已持有×{owned} · 再次购买会自动合成升级\n{normal}" : normal);
    }

    private void UpdateOrb(BattleSimulation sim, string id, string name, bool owned, int cooldown, bool hasTarget)
    {
        var seconds = cooldown * SimConstants.SecondsPerTick;
        // Leave insufficient-gold buttons clickable so the core returns the
        // exact shortfall message and the bright label remains legible.
        var enabled = hasTarget && cooldown <= 0;
        var description = cooldown > 0 ? $"冷却中 {seconds:0.0} 秒 · 已拥有\n冷却完毕可免费再用"
            : owned ? "已拥有 · 免费释放\n1000法伤/10目标/半径600 · 各自60秒冷却"
            : "首次550金 → 购入并立即释放\n1000法伤/10目标/半径600 · 之后免费再用";
        SetItem(id, name + (owned ? " · 已拥有" : " · 首次550金"), enabled, description);
    }

    private void UpdatePassive(BattleSimulation sim, string id, string name, int cost, string normal)
    {
        var owned = sim.Player.HasItemAura(id);
        SetItem(id, name, !owned,
            owned ? "已生效（可能由合作力量 I00I 提供）\n永久 · 同名不可叠加" : normal);
    }

    private void SetItem(string id, string name, bool enabled, string description)
    {
        if (!ItemButtons.TryGetValue(id, out var button))
        {
            return;
        }

        button.Disabled = !enabled;
        button.Text = name + "\n" + description;
        button.TooltipText = description;
    }
}
