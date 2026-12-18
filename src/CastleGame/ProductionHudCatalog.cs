using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Presentation catalog for the compact production cells and their floating
/// HUD details. It only reads GameData definitions and read-only simulation
/// state; every build/upgrade eligibility decision stays in BattleSimulation.
/// </summary>
public static class ProductionHudCatalog
{
    public const float BuildingHudWidth = 520f;
    public const float ToolHudWidth = 500f;

    public static string EmblemFor(string buildingId) => buildingId switch
    {
        "h000" => "营",
        "h039" => "据",
        "h036" => "恒",
        "h003" => "枪",
        "h05D" => "炮",
        "h0A1" => "狙",
        "h006" => "火",
        "h015" => "鹫",
        "h09J" => "雷",
        "h004" => "迫",
        "h037" => "十",
        "h038" => "圣",
        "h00K" => "术",
        "h008" => "塔",
        "h010" => "号",
        "h001" => "炮",
        "h05G" => "殿",
        "h00S" => "猎",
        "h03D" => "侠",
        "h03E" => "亚",
        "h07M" => "影",
        "h07L" => "会",
        "h028" => "庭",
        "h088" => "月",
        "h07D" => "坛",
        "h07O" => "石",
        "h07N" => "山",
        "h00B" => "泉",
        "h073" => "林",
        "h011" => "攻",
        _ => "建",
    };

    public static string ShortTagFor(string buildingId) => buildingId switch
    {
        "h000" => "近战前排",
        "h039" => "守护者",
        "h036" => "600减速",
        "h003" => "远程后排",
        "h05D" => "重炮溅射",
        "h0A1" => "对空神枪",
        "h006" => "火球燃烧",
        "h015" => "飞行连锁",
        "h004" => "迫击溅射",
        "h037" => "十字军",
        "h038" => "圣骑士",
        "h09J" => "传奇雷霆",
        "h00K" => "术士",
        "h008" => "守护塔",
        "h010" => "攻速鼓舞",
        "h001" => "远程火炮",
        "h05G" => "神殿复制",
        "h00S" => "女猎手 · 远程",
        "h03D" => "游侠 · 多重3",
        "h03E" => "传说 · 多重7",
        "h07M" => "刺客 · 隐身",
        "h07L" => "暗杀者 · 背刺",
        "h028" => "传说 · 阿尔法",
        "h088" => "德鲁伊 · 根须",
        "h07D" => "大德鲁伊 · 群缠",
        "h07O" => "石巨人 · 硬化",
        "h07N" => "山地巨人 · 粉碎",
        "h00B" => "精灵龙 · 飞行",
        "h073" => "林精 · 毒藤",
        "h011" => "掷刃者 · 弹跳",
        _ => "建筑",
    };

    public static string CellTitle(GameData data, string buildingId, string hotkeyLabel) =>
        ZhHans.Simplify($"[{hotkeyLabel}] {ProductionBarLayout.BadgeFor(data, buildingId)} {data.GetBuilding(buildingId).Name}");

    public static string CellSubtitle(GameData data, string buildingId)
    {
        var definition = data.GetBuilding(buildingId);
        var cost = definition.LumberCost > 0
            ? $"{definition.GoldCost}金{definition.LumberCost}木"
            : $"{definition.GoldCost}金";
        return ZhHans.Simplify($"{cost} · {ShortTagFor(buildingId)}");
    }

    public static HoverHudContent BuildBuilding(
        GameData data,
        BattleSimulation sim,
        string buildingId,
        string hotkeyLabel,
        PlayerActionStatus action,
        bool locked,
        bool paused,
        bool recommended,
        bool pending)
    {
        var definition = data.GetBuilding(buildingId);
        var accent = UiKit.ActionFamilyAccent(UiLayout.ProductionActionFamily(buildingId));
        var family = FamilyLabel(buildingId);
        var player = sim.Player;
        var slice = sim.PlayerSlice;
        var production = slice.ProductionRules;
        var rows = new List<HudRow>
        {
            new("造价", CostText(definition)),
            new("施工", $"{definition.BuildTimeSeconds:0.#} 秒{(action.IsUpgrade ? "（同槽升级）" : string.Empty)}"),
        };

        if (production is not null)
        {
            rows.Add(new HudRow(
                "食物",
                definition.IsLegendary
                    ? $"占 {production.LegendaryFoodCost}（当前 {player.FoodUsed}/{player.FoodCap}）"
                    : $"不占（当前 {player.FoodUsed}/{player.FoodCap}）"));
        }

        if (production is not null &&
            production.IncomeFactorByBuildingId.TryGetValue(definition.Id, out var incomeFactor))
        {
            var interval = slice.IncomeIntervalSeconds;
            var contribution = incomeFactor * definition.GoldCost / 100.0 * interval;
            rows.Add(new HudRow(
                "收入",
                $"税前 +{contribution:0.#} 金/{interval:0}秒（完工计入）"));
        }

        if (production is not null &&
            production.LumberRefundFactorByBuildingId.TryGetValue(definition.Id, out var refundFactor))
        {
            rows.Add(new HudRow(
                "返木",
                refundFactor > 0
                    ? $"完工返 {sim.GetLumberRefund(definition)} 木（{refundFactor * 100:0}%）"
                    : "完工不返木"));
        }

        if (definition.RequiredTechLevel > 0)
        {
            rows.Add(new HudRow(
                "科技",
                sim.IsTechModeEnabled
                    ? $"需 tec{definition.RequiredTechLevel}（当前科技 {player.TechLevel}/3）"
                    : $"需 tec{definition.RequiredTechLevel}（普通模式已解锁）"));
        }

        if (action.IsUpgrade)
        {
            rows.Add(new HudRow("槽位", "同槽替换，保留位置与出兵路线"));
        }
        else
        {
            var freeSlots = player.Slots.Count(slot => slot is null);
            rows.Add(new HudRow("槽位", $"空闲 {freeSlots}/{player.Slots.Count}"));
        }

        rows.Add(new HudRow("升级线", UpgradeLine(data, slice, definition)));
        rows.Add(new HudRow(
            "当前",
            BuildActionStatus(action, locked, paused, recommended, pending)));

        var sections = new List<HudSection>
        {
            new("定位与机制", MechanismFor(buildingId)),
        };

        if (definition.SpawnUnitId is string unitId)
        {
            var unit = data.GetUnit(unitId);
            var spawnSeconds = production is not null &&
                production.SpawnIntervalSecondsByBuildingId.TryGetValue(definition.Id, out var overrideSeconds) &&
                overrideSeconds > 0
                ? overrideSeconds
                : unit.SpawnIntervalSeconds;
            sections.Add(new HudSection(
                $"兵种：{ZhHans.Simplify(unit.Name)}",
                $"{UnitStatsLine(unit)}\n{UnitAttackLine(unit)}\n{UnitSkillsLine(unit)}" +
                $"\n完工后首兵及后续周期 {spawnSeconds:0.#} 秒 · 赏金 {unit.BountyGold} 金" +
                (unit.IsFlying ? " · 飞行单位" : string.Empty)));
        }

        if (action.IsUpgrade)
        {
            sections.Add(new HudSection(
                "升级与首兵",
                "升级可直接下单。旧读条作废，在场单位保留，完工后按新兵种完整周期训练。"));
        }

        return new HoverHudContent(
            Title: ZhHans.Simplify(definition.Name),
            Subtitle: $"[{hotkeyLabel}] {family} · 快捷键 {hotkeyLabel}",
            Emblem: EmblemFor(buildingId),
            Accent: accent,
            Rows: rows,
            Sections: sections,
            Footer: "悬浮 HUD · 数值取自当前生产规则；点击格子后按提示选点或选择升级来源。",
            Width: BuildingHudWidth);
    }

    public static HoverHudContent BuildTool(
        GameData data,
        BattleSimulation sim,
        string toolId,
        int? selectedSlot,
        bool locked,
        bool paused)
    {
        return toolId switch
        {
            "shop" => BuildShopTool(sim, locked, paused),
            "autospawn" => BuildAutoSpawnTool(data, sim, selectedSlot, locked, paused),
            "tech" => BuildTechTool(sim, locked, paused),
            "wood" => BuildWoodTool(sim, locked, paused),
            "food" => BuildFoodTool(data, sim, locked, paused),
            "restart" => BuildRestartTool(locked, paused),
            _ => throw new ArgumentOutOfRangeException(nameof(toolId), toolId, "Unknown production tool."),
        };
    }

    private static HoverHudContent BuildShopTool(BattleSimulation sim, bool locked, bool paused)
    {
        var hasVault = sim.PlayerSlice.ProductionRules?.BuildingCombat.ContainsKey("h012") == true;
        var rows = new List<HudRow>
        {
            new("状态", locked ? LockedStatus(paused) : "可打开（打开期间对局冻结，不补时）"),
            new("条目", hasVault
                ? "16 项：15 项道具直购 + 财宝箱 h012 入口 + I00H 信息格"
                : "15 项：15 项道具直购（夜精靈不含财宝箱 h012）+ I00H 信息格"),
        };
        var sections = new List<HudSection>
        {
            new("常用道具", "I005 治疗卷轴 150金（选点，半径1000：回血400 / 法力150 / +8护甲30秒）。I006 闪电球与 I00J 神奇法珠：首次各550金，1000法伤最多10跳。I003/I00A/I00E/I00G 四件套自动合成 I00I 并赠 I00J。"),
            new("消耗与爆破", "法杖和修理之歌在己方半场选点。双倍攻击第300秒上架，四倍攻击第600秒上架。库存按对局时间恢复。"),
            new("核战模式", "主菜单开启核战模式后，商店上架 I00B 核弹发射器：1200金，库存上限10、每120秒恢复1；部署施工20秒后每5秒发射，不可拦截。"),
        };
        return new HoverHudContent(
            "道具商店", "16 项 · 含卷轴 / 核弹 / 爆破", "店", UiPalette.Accent,
            rows, sections,
            "点击打开商店浮层；Esc 或关闭按钮返回。",
            ToolHudWidth);
    }

    private static HoverHudContent BuildAutoSpawnTool(
        GameData data,
        BattleSimulation sim,
        int? selectedSlot,
        bool locked,
        bool paused)
    {
        BuildingState? selected = selectedSlot is int slot &&
                                  slot >= 0 &&
                                  slot < sim.Player.Slots.Count
            ? sim.Player.Slots[slot]
            : null;
        var canToggle = !locked &&
                        selected is { IsUnderConstruction: false } &&
                        selected.Definition.SpawnUnitId is not null;
        string selectedText = selected is null
            ? "未选中（先左键点选己方已建成产兵建筑）"
            : $"{ZhHans.Simplify(selected.Definition.Name)} · {(selected.IsUnderConstruction ? "施工中" : selected.Definition.SpawnUnitId is null ? "不产兵" : "可产兵")}";
        string spawnState = canToggle
            ? selected!.IsAutoSpawnEnabled
                ? $"开 · 每 {selected.SpawnIntervalTicks * SimConstants.SecondsPerTick:0.#} 秒产出"
                : "关 · 暂停产出（可随时恢复）"
            : "—";
        if (locked)
        {
            spawnState = LockedStatus(paused);
        }

        var rows = new List<HudRow>
        {
            new("选中", selectedText),
            new("状态", spawnState),
            new("位次", selectedSlot is int index ? $"建筑位 #{index + 1}" : "—"),
        };
        var sections = new List<HudSection>
        {
            new("作用", "只控制选中产兵建筑是否继续出兵，适合控兵节奏或攒兵；不再作为升级前置。"),
            new("升级规则", "升级取消原读条并保留在场单位。完工时开启自动生产，首兵等待完整周期。"),
        };
        return new HoverHudContent(
            "自动出兵", canToggle ? "点击切换开 / 关" : "先选己方已建成产兵建筑", "兵", UiPalette.Blue,
            rows, sections,
            "快捷键不绑定该按钮；升级前无需先停出兵。",
            ToolHudWidth);
    }

    private static HoverHudContent BuildTechTool(BattleSimulation sim, bool locked, bool paused)
    {
        var rows = new List<HudRow>
        {
            new("科技模式", sim.IsTechModeEnabled ? "开 · 初始封锁，需逐级研究" : "关 · 普通模式（tec1–3 全解锁）"),
            new("当前科技", $"{sim.Player.TechLevel}/3"),
        };
        if (sim.IsTechModeEnabled)
        {
            if (sim.Player.TechStructure is { IsBusy: true } busy)
            {
                rows.Add(new HudRow("研究中", $"{ZhHans.Simplify(busy.Definition.Name)}（完成后发放对应 tec 标记）"));
            }
            else
            {
                var next = sim.GetNextTechUpgrade(sim.Player);
                rows.Add(new HudRow(
                    "下一步",
                    next is null
                        ? "3/3 已完成，全部科技解锁"
                        : $"{ZhHans.Simplify(next.Name)} · {next.GoldCost}金+{next.LumberCost}木 · {next.BuildTimeSeconds:0.#}秒"));
            }
        }
        else
        {
            rows.Add(new HudRow("下一步", "主菜单开启科技模式后可用"));
        }

        rows.Add(new HudRow(
            "状态",
            locked
                ? LockedStatus(paused)
                : sim.IsTechModeEnabled &&
                  sim.Player.TechStructure is not { IsBusy: true } &&
                  sim.GetNextTechUpgrade(sim.Player) is { } nextTech &&
                  sim.Player.Gold >= nextTech.GoldCost &&
                  sim.Player.Lumber >= nextTech.LumberCost
                    ? "可研究（点击或按 T）"
                    : sim.IsTechModeEnabled && sim.GetNextTechUpgrade(sim.Player) is null
                        ? "已完成最高科技"
                        : "条件未满足"));

        var sections = new List<HudSection>
        {
            new("科技链", "科技帐篷(400金) → 科技小屋(125金+200木，tec1) → 科技馆(300金+400木，tec2) → 科技馆(400金+550木，tec3)。每级研究时间1秒，不占17项建筑格。"),
            new("说明", "关闭科技模式时开局即拥有 tec1–3；开启后双方从0级开始，需要先研究科技才能建造/升级有科技要求的建筑。"),
        };
        return new HoverHudContent(
            "科技研究", sim.IsTechModeEnabled ? $"科技 {sim.Player.TechLevel}/3 · 按 T 推进" : "关闭 · 主菜单可开启科技模式", "科", UiPalette.Blue,
            rows, sections,
            "科技模式开关位于主菜单，开局时确定。",
            ToolHudWidth);
    }

    private static HoverHudContent BuildWoodTool(BattleSimulation sim, bool locked, bool paused)
    {
        var player = sim.Player;
        var canBuyWood = !locked &&
                         ((player.Gold > 1000 && player.Lumber < 550) ||
                          (player.Gold > 2000 && player.Lumber < 1500));
        var activeRule = player.Gold > 1000 && player.Lumber < 550
            ? "金>1000且木<550：250金 → 500木"
            : player.Gold > 2000 && player.Lumber < 1500
                ? "金>2000且木<1500：750金 → 1500木"
                : "当前不满足兑换阈值";
        var rows = new List<HudRow>
        {
            new("当前资源", $"金 {player.Gold} · 木 {player.Lumber}"),
            new("档位", activeRule),
            new("状态", locked ? LockedStatus(paused) : canBuyWood ? "可兑换（点击执行）" : "条件未满足"),
        };
        var sections = new List<HudSection>
        {
            new("规则", "金>1000且木<550时扣250金换500木；金>2000且木<1500时扣750金换1500木。"),
            new("说明", "本作改为手动按钮，不会自动扣款；只有点击且满足条件时才兑换。"),
        };
        return new HoverHudContent(
            "金币购木", "金>1000 木<550 → 250金换500木", "木", UiPalette.Green,
            rows, sections,
            "资源不足或对局已暂停/结束时按钮灰显。",
            ToolHudWidth);
    }

    private static HoverHudContent BuildFoodTool(GameData data, BattleSimulation sim, bool locked, bool paused)
    {
        var player = sim.Player;
        var legendaryFood = sim.PlayerSlice.ProductionRules?.LegendaryFoodCost ?? 1;
        var legendaryNames = string.Join(
            "、",
            sim.PlayerSlice.Buildings
                .Select(id => data.GetBuilding(id))
                .Where(building => building.IsLegendary)
                .Select(building => ZhHans.Simplify(building.Name)));
        sim.CanPlayerBuyFoodIncrease(out var purchaseStatus);
        var rows = new List<HudRow>
        {
            new("食物上限", $"{player.FoodUsed}/{player.FoodCap}（传说建筑每座占 {legendaryFood} 食物）"),
            new("已购次数", $"{player.FoodPurchases}/{BattleSimulation.FoodPurchaseLimit}"),
            new("价格", $"{BattleSimulation.FoodPurchaseCost} 金 → 食物上限 +1"),
            new("状态", locked ? LockedStatus(paused) : purchaseStatus),
        };
        var sections = new List<HudSection>
        {
            new("规则", $"每局可购买 {BattleSimulation.FoodPurchaseLimit} 次，成功后立即增加食物上限。"),
            new("用途", $"传说建筑（{legendaryNames}）各占1点食物；初始上限1，食物不足时会被核心拒绝并灰显。"),
        };
        return new HoverHudContent(
            "食物补给", $"{player.FoodUsed}/{player.FoodCap} · {BattleSimulation.FoodPurchaseCost}金 → 上限+1", "食", UiPalette.Accent,
            rows, sections,
            "点击提高食物上限；不占建筑格。",
            ToolHudWidth);
    }

    private static HoverHudContent BuildRestartTool(bool locked, bool paused)
    {
        var rows = new List<HudRow>
        {
            new("状态", locked ? LockedStatus(paused) : "可重新开始（快捷键 R）"),
            new("范围", "清空双方建筑/单位/暂停与选点状态，以新 seed 重开"),
        };
        var sections = new List<HudSection>
        {
            new("提示", paused ? "已暂停时请使用暂停面板中的“重新开始”；暂停面板也可继续或返回主菜单。" : "重新开始会立刻开始一局新的 1v1，不保留上一局经济或布防。"),
        };
        return new HoverHudContent(
            "重新开始", "R · 再开一局", "重", UiPalette.Red,
            rows, sections,
            "对局结束后请使用结算面板的“再来一局”或“返回主菜单”。",
            ToolHudWidth);
    }

    private static string BuildActionStatus(
        PlayerActionStatus action,
        bool locked,
        bool paused,
        bool recommended,
        bool pending)
    {
        if (locked)
        {
            return LockedStatus(paused);
        }

        if (pending)
        {
            return action.IsUpgrade ? "等待在地图上点选升级来源" : "等待在己方建造区左键落点";
        }

        if (!action.Enabled)
        {
            return action.Reason;
        }

        var prefix = recommended ? "可下单 · 指挥台推荐 · " : string.Empty;
        return action.IsUpgrade
            ? prefix + "可升级（点击后自动或手动选择来源）"
            : prefix + "可建造（点击后在己方上部/下部建造区落点）";
    }

    private static string LockedStatus(bool paused) =>
        paused ? "已暂停：继续后才能操作" : "对局已结束";

    private static string CostText(BuildingDefinition definition) =>
        definition.LumberCost > 0
            ? $"{definition.GoldCost} 金 + {definition.LumberCost} 木"
            : $"{definition.GoldCost} 金";

    private static string FamilyLabel(string buildingId) => buildingId switch
    {
        "h000" or "h039" or "h036" => "军营线",
        "h003" or "h05D" or "h0A1" => "执枪手线",
        "h037" or "h038" => "教堂线",
        "h015" or "h09J" => "狮鹫线",
        "h006" => "火法师塔",
        "h004" => "武器实验室",
        "h00K" => "魔法密室",
        "h00S" or "h03D" or "h03E" => "猎人大厅线",
        "h07M" or "h07L" or "h028" => "阴影之屋线",
        "h088" or "h07D" => "月亮神殿线",
        "h07O" or "h07N" => "石头人营线",
        "h00B" => "奇迹之泉",
        "h073" => "林精之屋",
        "h011" => "攻城工厂",
        _ => "功能建筑",
    };

    private static string UpgradeLine(GameData data, SliceConfig slice, BuildingDefinition definition)
    {
        var previous = definition.PreviousBuildingId is null
            ? null
            : ZhHans.Simplify(data.GetBuilding(definition.PreviousBuildingId).Name);
        var next = NextChain(data, slice, definition.Id);
        if (previous is not null && next is not null)
        {
            return $"由 {previous} 升级 → {next}";
        }

        if (previous is not null)
        {
            return $"由 {previous} 升级 · 升级线终点";
        }

        if (next is not null)
        {
            return $"可升为 {next}";
        }

        return "无后续升级";
    }

    private static string? NextChain(GameData data, SliceConfig slice, string buildingId)
    {
        var nextIds = slice.Buildings
            .Where(id => data.GetBuilding(id).PreviousBuildingId == buildingId)
            .ToList();
        if (nextIds.Count == 0)
        {
            return null;
        }

        if (nextIds.Count == 1)
        {
            var nextId = nextIds[0];
            var nextName = ZhHans.Simplify(data.GetBuilding(nextId).Name);
            var deeper = NextChain(data, slice, nextId);
            return deeper is null ? nextName : $"{nextName} → {deeper}";
        }

        var names = string.Join(" / ", nextIds.Select(id => ZhHans.Simplify(data.GetBuilding(id).Name)));
        return $"{names}（二选一，分支互斥）";
    }

    private static string MechanismFor(string buildingId) => buildingId switch
    {
        "h000" => "建成后每20秒产出1名步兵；可依次升级为据点、永恒守护。升级替换同一建筑位并保留位置与出兵路线。",
        "h039" => "由军营升级；产出守护者（15%闪避、防守反击）。可继续升级为永恒守护。",
        "h036" => "据点升级，占1食物。建筑使600范围内敌军移速降低60%，同类效果取最高值。",
        "h003" => "建成后每22秒产出1名执枪手；可二选一升级为女炮手大厅（重炮溅射）或神枪手大厅（对空），两条分支互斥。",
        "h05D" => "由执枪手训练营升级；产出重炮手：不可攻击飞行、溅射伤害、20%概率2倍暴击。",
        "h0A1" => "由执枪手训练营升级；产出神枪手：只攻击飞行单位，防空专精40%概率3倍伤害。",
        "h006" => "建成后每29秒产出1名火法师：远程魔法攻击、火球25伤害并使目标燃烧6秒（每秒6点）。",
        "h004" => "建成后每25秒产出1名迫击炮：超远射程攻城、分档溅射，不可攻击飞行单位。",
        "h00K" => "每30秒产出术士。非英雄敌军进入80范围时触发魔爆，对370范围内敌军造成270点法术伤害。",
        "h037" => "每29秒产出十字军。治疗友军后，给该目标施加10秒心灵之火。",
        "h038" => "教堂升级。圣骑士治疗友军后祝福同一目标，提升100生命上限，并尝试复活附近一名友军。",
        "h015" => "建成后每27秒产出1名狮鹫骑士：飞行、450射程魔法攻击、15%重击、10%连锁闪电（最多5敌、150伤害递减）。",
        "h09J" => "由狮鹫岩升级，占1食物。雷霆狮鹫骑士对前方最多4个敌人施放叉状闪电，冷却0.85秒。",
        "h008" => "完工后自动防守。每约1.5秒对横向600距离内至多3个敌人造成混乱伤害。",
        "h010" => "消耗7蓝，使500范围友军攻速提高33%，持续60秒。离开范围后增益仍有效。",
        "h001" => "每9秒重选敌方区域内的落点，每12秒炮击一次，400–530攻城伤害，溅射半径60/150/320。",
        "h05G" => "不产兵；传说建筑占1食物；每座使非传说来源每次产兵有15%概率立即额外复制1名新兵（不复制传奇单位）。",
        "h00S" => "建成后产出女猎手：远程穿刺（400射程）、8%闪避；可升级为游侠大厅、再升为亚马逊大厅。",
        "h03D" => "由猎人大厅升级；产出游侠：多重射击3目标、15%闪避。可继续升级为亚马逊大厅。",
        "h03E" => "游侠大厅升级，占1食物。产出传说单位亚马逊女王：多重射击7目标、25%闪避、传奇法术抗性。",
        "h07M" => "建成后产出刺客：15%闪避、反馈、背刺，蓝量足够时自动隐身。可升级为影之公会、暗影庭园。",
        "h07L" => "由阴影之屋升级；产出暗杀者：25%闪避、反馈60法力、背刺200伤害、蓝量足够时自动隐身。",
        "h028" => "影之公会升级，占1食物。产出传说单位阿尔法：反馈、影袭、刺心、死亡爆破、40%闪避与传奇法术抗性。",
        "h088" => "建成后产出德鲁伊：远程混乱攻击与30%溅射，自动对800范围内敌人施放根须缠绕（5秒，15/秒）。",
        "h07D" => "月亮神殿升级；产出大德鲁伊长老：55%溅射，根须缠绕最多3个目标（8秒，35/秒）。",
        "h07O" => "需 tec1；产出石巨人：近战普通攻击，50%几率硬化皮肤抵挡35伤害。可升级为山之古。",
        "h07N" => "石头人营升级，需 tec3；产出山地巨人：75%几率硬化皮肤抵挡50伤害，25%粉碎（100伤害）。",
        "h00B" => "需 tec1；产出精灵龙：飞行、魔攻，自动治疗有机友军175生命（6秒/20蓝），命中反馈25法力。",
        "h073" => "需 tec1；产出林精：命中附加毒素（持续伤害并减速20%），25%几率根须缠绕3秒。",
        "h011" => "需 tec2；产出掷刃者：超远攻城攻击、弹跳最多4目标（逐跳衰减30%），不可攻击飞行。",
        _ => string.Empty,
    };

    private static string UnitStatsLine(UnitDefinition unit)
    {
        var flying = unit.IsFlying ? " · 飞行" : string.Empty;
        var speed = unit.MoveSpeed * (unit.Abilities.Defense?.MoveSpeedFactor ?? 1.0);
        return $"属性：HP {unit.MaxHp} · 护甲 {unit.Armor}（{ArmorLabel(unit.ArmorType)}） · 移速 {speed:0}{flying}";
    }

    private static string UnitAttackLine(UnitDefinition unit)
    {
        var attack = unit.PrimaryAttack;
        var average = attack.Dice * (attack.Sides + 1) / 2.0 + attack.Plus;
        var dps = average / attack.CooldownSeconds;
        var range = attack.Range <= 150 ? $"近战 {attack.Range:0}" : $"{attack.Range:0}";
        var targets = attack.Targets.Contains("air")
            ? attack.Targets.Contains("ground") ? "空地" : "仅对空"
            : "对地";
        return $"攻击：{AttackLabel(attack.Type)} · 射程 {range} · 目标 {targets} · 平均 {average:0.#} / {attack.CooldownSeconds:0.##} 秒（约 {dps:0.#} DPS）";
    }

    private static string UnitSkillsLine(UnitDefinition unit)
    {
        var skills = unit.Id switch
        {
            "hfoo" => "10%闪避；近战普通攻击。",
            "h03A" => "15%闪避；防守：50%反射远程穿刺并降低所受法术/魔法伤害。",
            "h027" => "传奇；法术抗性70%、护甲光环、强韧和高伤抵抗。",
            "hrif" => "致命一击：10%概率1.5倍伤害。",
            "h0A2" => "不可攻击飞行；溅射伤害；20%致命一击（2倍伤害）。",
            "h05C" => "不可攻击地面；防空专精：40%概率3倍伤害。",
            "h03B" => "175范围分裂25%，20%重击眩晕2秒。治疗25（7秒/33蓝），目标10秒内+6甲、每秒回复16生命。",
            "h03C" => "分裂25%，20%重击，护甲光环+3。治疗25（33蓝），祝福10秒内+9甲、每秒回24生命。复活耗70蓝，冷却40秒。",
            "h016" => "飞行；重击15%（25伤/2秒）；连锁闪电10%（最多5敌，150伤害递减）。",
            "h00Y" => "飞行，叉状闪电每目标80伤害。700范围远程友军+40%伤害，20%闪避，法术抗性70%。",
            "h013" => "火球25伤害，每秒6点持续6秒。普攻25%触发前方70点范围伤害。",
            "hmtm" => "超远射程攻城；分档溅射；不可攻击飞行。",
            "n005" => "魔爆消耗35蓝，冷却12秒。自身每秒基础回蓝1，额外回蓝1，施法后额外回蓝暂停约12秒。",
            _ => DeriveSkillsLine(unit),
        };
        return $"技能：{skills}";
    }

    /// <summary>Rule-driven skill summary for units without a hand-written blurb.</summary>
    private static string DeriveSkillsLine(UnitDefinition unit)
    {
        var abilities = unit.Abilities;
        var parts = new List<string>();
        foreach (var evasion in abilities.Evasions)
        {
            if (evasion.EvasionChance > 0)
            {
                parts.Add($"{evasion.EvasionChance * 100:0.#}%闪避");
            }
        }

        if (abilities.Defense is { } defense)
        {
            if (defense.PierceDamageFactor < 1.0)
            {
                parts.Add($"穿刺伤害×{defense.PierceDamageFactor:0.##}");
            }

            if (defense.MagicSpellDamageFactor < 1.0)
            {
                parts.Add($"法术/魔法伤害×{defense.MagicSpellDamageFactor:0.##}");
            }

            if (defense.RangedPierceReflectChancePercent > 0)
            {
                parts.Add($"{defense.RangedPierceReflectChancePercent:0.#}%反射远程穿刺");
            }
        }

        if (abilities.SpellResistance is { } resistance && resistance.SpellDamageFactor < 1.0)
        {
            parts.Add($"传奇法术抗性：所受法术伤害×{resistance.SpellDamageFactor:0.##}");
        }

        if (abilities.NegativeStatusResistance is { } negative && negative.DurationFactor < 1.0)
        {
            parts.Add($"负面状态时长×{negative.DurationFactor:0.##}");
        }

        if (abilities.FlatDamage is { } flat)
        {
            parts.Add(flat.ChancePercent >= 100.0
                ? $"硬化皮肤：抵挡{flat.FlatReduction:0.#}伤害"
                : $"硬化皮肤：{flat.ChancePercent:0.#}%几率抵挡{flat.FlatReduction:0.#}伤害");
        }

        var passiveDescriptions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var passive in unit.Passives)
        {
            string? description = passive.Code switch
            {
                "AOcr" => $"{passive.ChancePercent:0.#}%几率暴击×{passive.Multiplier:0.##}",
                "AHbh" => $"{passive.ChancePercent:0.#}%重击（+{passive.BonusDamage:0.#}伤害，眩晕{passive.DurationSeconds:0.#}秒）",
                _ => null,
            };
            if (description is not null && passiveDescriptions.Add(description))
            {
                parts.Add(description);
            }
        }

        foreach (var proc in abilities.AreaProcs)
        {
            parts.Add($"粉碎：{proc.ChancePercent:0.#}%触发，{proc.Damage:0.#}伤害（全额{proc.FullRadius:0}／半额{proc.HalfRadius:0}）");
        }

        if (abilities.MultiTargetAttack is { } multi)
        {
            parts.Add($"多重射击：最多{multi.TargetCount}目标（半径{multi.Radius:0}）");
        }

        if (abilities.ManaBurn is { } burn)
        {
            parts.Add($"反馈：命中烧毁最多{burn.ManaBurn:0.#}法力并按{burn.DamageMultiplier:0.##}倍造成法术伤害");
        }

        if (abilities.PoisonAttack is { } poison)
        {
            parts.Add($"毒素：每秒{poison.DamagePerSecond:0.#}伤害，移速/攻速-{poison.MoveSpeedSlow * 100:0.#}%／-{poison.AttackSpeedSlow * 100:0.#}%");
        }

        if (abilities.DeathAreaDamage is { } death)
        {
            parts.Add($"死亡爆破：{death.Radius:0}范围{death.Damage:0}法术伤害");
        }

        if (abilities.WindWalk is { } windWalk)
        {
            parts.Add($"隐身：蓝量≥50自动施放（耗{windWalk.ManaCost:0.#}蓝），破隐首击背刺+{windWalk.BackstabDamage:0}伤害");
        }

        foreach (var cast in abilities.OnAttackSpells)
        {
            if (cast.TriggeredCode == "AEer")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率根须缠绕：{cast.Damage:0.#}伤害/秒，持续{cast.DurationSeconds:0.##}秒");
            }
            else if (cast.TriggeredCode == "AOcl")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率连锁闪电：{cast.Damage:0}伤害");
            }
        }

        if (unit.ProductionAbilities.AutoHeal is { } heal)
        {
            parts.Add($"治疗：{heal.HealAmount:0}生命（{heal.CooldownSeconds:0.#}秒／耗{heal.ManaCost:0.#}蓝，优先有机友军）");
        }

        if (unit.ProductionAbilities.ScriptedCast is { } scripted)
        {
            var targetText = scripted.MaxTargets > 1 ? $"最多{scripted.MaxTargets}目标" : "单体";
            parts.Add($"根须缠绕（{targetText}）：耗{scripted.ManaCost:0.#}蓝，{scripted.DamagePerSecond:0.#}伤害/秒，持续{scripted.DurationSeconds:0.##}秒");
        }

        if (unit.ProductionAbilities.MagicBurst is { } burst)
        {
            parts.Add($"魔爆：耗{burst.ManaCost:0.#}蓝，{burst.Radius:0}范围{burst.Damage:0}法术伤害");
        }

        return parts.Count == 0
            ? "无主动/触发技能；普攻与兵种属性决定输出。"
            : string.Join("；", parts) + "。";
    }

    private static string ArmorLabel(ArmorType armorType) => armorType switch
    {
        ArmorType.Small => "轻甲",
        ArmorType.Medium => "中甲",
        ArmorType.Large => "重甲",
        ArmorType.Fort => "城甲",
        ArmorType.Normal => "普通甲",
        ArmorType.Hero => "英雄甲",
        ArmorType.Divine => "神圣甲",
        ArmorType.None => "无甲",
        _ => armorType.ToString(),
    };

    private static string AttackLabel(AttackType attackType) => attackType switch
    {
        AttackType.Normal => "普通",
        AttackType.Pierce => "穿刺",
        AttackType.Magic => "魔法",
        AttackType.Siege => "攻城",
        AttackType.Spells => "法术",
        AttackType.Hero => "英雄",
        AttackType.Chaos => "混乱",
        _ => attackType.ToString(),
    };
}

