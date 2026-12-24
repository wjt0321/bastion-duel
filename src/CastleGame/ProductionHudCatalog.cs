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
        "h05T" => "枪",
        "h09P" => "厂",
        "h05U" => "钢",
        "h05M" => "爆",
        "h05J" => "机",
        "h09L" => "直",
        "h05V" => "魔",
        "h097" => "金",
        "h05X" => "坦",
        "h09I" => "突",
        "h09B" => "重",
        "h09H" => "战",
        "h05L" => "磁",
        "h09T" => "电",
        "h069" => "核",
        "h06J" => "蓝",
        "h05R" => "红",
        "h029" => "战",
        "h02U" => "进",
        "h031" => "狂",
        "h02K" => "科",
        "h092" => "破",
        "h035" => "攻",
        "h02B" => "萨",
        "h02J" => "降",
        "h02H" => "巨",
        "h05E" => "领",
        "h02P" => "鹰",
        "h02I" => "工",
        "o000" => "魂",
        "h049" => "狼",
        "h04F" => "熊",
        "h03W" => "骑",
        "h03T" => "雪",
        "h043" => "古",
        "h03S" => "寒",
        "h03K" => "学",
        "h03J" => "法",
        "h021" => "女",
        "h02E" => "巨",
        "h03U" => "弑",
        "h02F" => "怒",
        "h03I" => "蓝",
        "h02G" => "咒",
        "h03Q" => "象",
        "h047" => "菇",
        "h048" => "霜",
        "h03L" => "强",
        "h03O" => "零",
        "h09X" => "魔",
        "h02S" => "梦",
        "h00X" => "巫",
        "h08X" => "弓",
        "h08Y" => "神",
        "h02D" => "凤",
        "h00T" => "荣",
        "h03F" => "长",
        "h014" => "影",
        "h02Q" => "极",
        "h00V" => "血",
        "h070" => "弩",
        "h06Y" => "鹰",
        "h059" => "恩",
        "h00Z" => "羊",
        "h005" => "光",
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
        "h05T" => "火枪手 · 直线溅射",
        "h09P" => "榴弹火枪 · 手雷",
        "h05U" => "钢弹 · 防空减速",
        "h05M" => "自爆机甲",
        "h05J" => "直升机 · 对空",
        "h09L" => "阿帕契 · 重炮",
        "h05V" => "铁巨人 · 重击",
        "h097" => "金刚魔像 · 传说",
        "h05X" => "轻型坦克 · 减甲",
        "h09I" => "突击坦克 · 溅射",
        "h09B" => "重型坦克 · 火箭",
        "h09H" => "M1A2 · 传说战车",
        "h05L" => "电磁坦克 · 对空",
        "h09T" => "发电站 · 光环",
        "h069" => "核电厂 · 强化",
        "h06J" => "蓝盾发电机",
        "h05R" => "红盾发电机",
        "h029" => "战士 · 暴击",
        "h02U" => "进阶战士 · 暴击25%",
        "h031" => "斧王 · 暴击粉碎",
        "h02K" => "科多 · 近战前排",
        "h092" => "破法科多 · 魔抗",
        "h035" => "攻防科多 · 近战光环",
        "h02B" => "萨满 · 心灵之火",
        "h02J" => "传说 · 古尔丹",
        "h02H" => "巨魔猎人 · 狂暴",
        "h05E" => "巨魔领主 · 天罗",
        "h02P" => "猎鹰 · 飞行毒矛",
        "h02I" => "攻城车 · 燃烧炮",
        "o000" => "灵魂行者 · 收割",
        "h049" => "霜狼 · 近战",
        "h04F" => "北极熊 · 扩散",
        "h03W" => "狼人骑士 · 跺地",
        "h03T" => "冰霜雪人 · 粉碎",
        "h043" => "古代雪人 · 怒吼",
        "h03S" => "寒冬骑士 · 光环",
        "h03K" => "冰霜学徒 · 冰甲",
        "h03J" => "冰霜法师 · 冰甲",
        "h021" => "冰雪女王 · 传说",
        "h02E" => "冰巨人 · 霜冻",
        "h03U" => "弑空法师 · 对空",
        "h02F" => "冰巨人 · 多重",
        "h03I" => "蓝霜之龙 · 溅射",
        "h02G" => "寒冰咒龙 · 传说",
        "h03Q" => "猛玛象 · 威压",
        "h047" => "冻结对空",
        "h048" => "冻结建筑",
        "h03L" => "强效冰箭",
        "h03O" => "传说 · 冰球",
        "h09X" => "女巫 · 治疗波",
        "h02S" => "梦境女巫 · 沉睡",
        "h00X" => "巫师 · 群疗",
        "h08X" => "射手 · 远程",
        "h08Y" => "神射手 · 重击",
        "h02D" => "凤凰使 · 传说",
        "h00T" => "精灵战士 · 前排",
        "h03F" => "长老战士 · 暴击",
        "h014" => "幻影战士 · 闪避",
        "h02Q" => "幻影长老 · 相移",
        "h00V" => "嗜血者 · 吸血",
        "h070" => "弩炮 · 攻城",
        "h06Y" => "龙鹰骑士 · 对空",
        "h059" => "恩典复活",
        "h00Z" => "变羊",
        "h005" => "光束",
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
                    ? $"需科技 {definition.RequiredTechLevel} 级（当前科技 {player.TechLevel}/3）"
                    : $"需科技 {definition.RequiredTechLevel} 级（普通模式已解锁）"));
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
        var production = sim.PlayerSlice.ProductionRules;
        var hasVault = production?.BuildingCombat.ContainsKey("h012") == true;
        var exclusive = production?.ExclusiveShopItems ?? Array.Empty<ExclusiveShopItemRule>();
        var directCount = 15 + (hasVault ? 1 : 0) + exclusive.Count;
        var entries = hasVault
            ? $"{directCount} 项：15 项道具直购 + 财宝箱入口" +
              (exclusive.Count > 0 ? $" + {exclusive.Count} 项专属商品" : string.Empty) + " + 至尊爆破法杖信息格"
            : $"{directCount} 项：15 项道具直购" +
              (exclusive.Count > 0 ? $" + {exclusive.Count} 项专属商品" : "（本族不含财宝箱）") + " + 至尊爆破法杖信息格";
        var rows = new List<HudRow>
        {
            new("状态", locked ? LockedStatus(paused) : "可打开（打开期间对局冻结，不补时）"),
            new("条目", entries),
        };
        var sections = new List<HudSection>
        {
            new("常用道具", "治疗卷轴 150金（选点，半径1000：回血400 / 法力150 / +8护甲30秒）。闪电球与神奇法珠：首次各550金，1000法伤最多10跳。攻击战鼓、加速号角、法力恢复符文、血月之心四件套自动合成合作力量并赠神奇法珠。"),
            new("消耗与爆破", "法杖和修理之歌在己方半场选点。双倍攻击第300秒上架，四倍攻击第600秒上架。库存按对局时间恢复。"),
            new("核战模式", "主菜单开启核战模式后，商店上架核弹发射器：1200金，库存上限10、每120秒恢复1；部署施工20秒后每5秒发射，不可拦截。"),
        };
        if (exclusive.Count > 0)
        {
            sections.Add(new HudSection(
                "机械专属",
                string.Join("；", exclusive.Select(item =>
                    $"{ZhHans.Simplify(item.Name)}（{item.GoldCost}金，库存{item.StockCapacity}，{item.RefillSeconds:0}秒补货）：{ZhHans.Simplify(item.Description)}"))));
        }

        return new HoverHudContent(
            "道具商店", $"{directCount} 项 · 含卷轴 / 核弹 / 爆破", "店", UiPalette.Accent,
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
            new("科技限制", sim.IsTechModeEnabled ? "开 · 高级兵需逐级研究" : "关 · 全兵种免研究直接建"),
            new("当前科技", $"{sim.Player.TechLevel}/3"),
        };
        if (sim.IsTechModeEnabled)
        {
            if (sim.Player.TechStructure is { IsBusy: true } busy)
            {
                rows.Add(new HudRow("研究中", $"{ZhHans.Simplify(busy.Definition.Name)}（完成后解锁对应科技等级）"));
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
            rows.Add(new HudRow("下一步", "当前无需研究；主菜单开启“科技限制”后才可研究"));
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
            new("科技链", "科技帐篷(45金) → 科技小屋(30金+20木，科技1级) → 科技馆(75金+50木，科技2级) → 科技馆(85金+65木，科技3级)。每级研究时间1秒，不占地图建筑位。"),
            new("说明", "科技限制关闭（默认）时开局即拥有科技1–3级，全兵种免研究可直接建造；开启后双方从0级开始，高级兵需研究科技达到对应等级后才能建造/升级。"),
        };
        return new HoverHudContent(
            "科技研究", sim.IsTechModeEnabled ? $"科技 {sim.Player.TechLevel}/3 · 按 T 推进" : "关闭 · 全兵种免研究", "科", UiPalette.Blue,
            rows, sections,
            "科技限制开关位于主菜单，开局时确定。",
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
        "h05T" or "h09P" => "火枪驻地线",
        "h05J" or "h09L" => "战机工厂线",
        "h05V" or "h097" => "魔像工厂线",
        "h05X" or "h09I" or "h09B" or "h09H" => "坦克工厂线",
        "h06J" or "h05R" => "护盾发电机线",
        "h05U" => "钢弹制造厂",
        "h05M" => "自爆机甲工厂",
        "h05L" => "电磁坦克工厂",
        "h09T" => "发电站",
        "h069" => "核电厂",
        "h029" or "h02U" or "h031" => "战士大厅线",
        "h02K" or "h092" or "h035" => "科多农场线",
        "h02B" or "h02J" => "萨满帐篷线",
        "h02H" or "h05E" => "巨魔小屋线",
        "h02P" => "猎鹰族营地",
        "h02I" => "兽人攻城工厂",
        "o000" => "兽之魂殿",
        "h049" or "h04F" or "h03W" => "雪狼岩线",
        "h03T" or "h043" => "霜爪之岩线",
        "h03S" => "冬宫",
        "h03K" or "h03J" or "h021" => "冰之圣殿线",
        "h02E" or "h03U" or "h02F" => "圆顶冰屋线",
        "h03I" or "h02G" => "蓝龙巢穴线",
        "h03Q" => "猛玛山穴",
        "h047" => "冷冻蘑菇",
        "h048" or "h03L" => "冰霜发射器线",
        "h03O" => "零度冻结发射器",
        "h09X" or "h02S" or "h00X" => "魔法学校线",
        "h08X" or "h08Y" or "h02D" => "射箭场线",
        "h00T" or "h03F" => "荣誉殿堂线",
        "h014" or "h02Q" => "幻影虚光线",
        "h00V" => "血精灵战争学院",
        "h070" => "高等精灵攻城工厂",
        "h06Y" => "龙鹰传送门",
        "h059" => "正义的金色神殿",
        "h00Z" => "魔法之城",
        "h005" => "光之塔",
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
        "h07O" => "需科技1级；产出石巨人：近战普通攻击，50%几率硬化皮肤抵挡35伤害。可升级为山之古。",
        "h07N" => "石头人营升级，需科技3级；产出山地巨人：75%几率硬化皮肤抵挡50伤害，25%粉碎（100伤害）。",
        "h00B" => "需科技1级；产出精灵龙：飞行、魔攻，自动治疗有机友军175生命（6秒/20蓝），命中反馈25法力。",
        "h073" => "需科技1级；产出林精：命中附加毒素（持续伤害并减速20%），25%几率根须缠绕3秒。",
        "h011" => "需科技2级；产出掷刃者：超远攻城攻击、弹跳最多4目标（逐跳衰减30%），不可攻击飞行。",
        "h05T" => "建成后每 10 秒产出 1 名火枪手：混乱直线溅射（沿弹道前方 150、宽 90）；死亡爆破 125 范围 vs 外环 250。可升级为兵工厂。",
        "h09P" => "由火枪驻地升级。每 16 秒产出 1 名榴弹火枪手：手雷（每 15 秒，600 射程，300 范围 20 法术伤害 + 减速 50% 3 秒 + 燃烧最多 100 法力）；死亡时自爆与死亡爆破叠加。",
        "h05U" => "建成后每 10 秒产出 1 名掠夺者钢弹：400 射程炮击溅射、命中减速 30%；兴奋剂 60% 概率格挡敌方建筑特殊伤害并叠加攻速（每层 +50%，最多 4 层）。",
        "h05M" => "建成后每 10 秒产出 1 名自爆机甲：死亡时自毁（150 范围 300 法伤，外环 300 范围 150，对建筑 ×0.75）与死亡爆破叠加。",
        "h05J" => "建成后每 10 秒产出 1 名黑鹰直升机：飞行；对空穿刺 500 射程 / 对地攻城 400 射程双武器；对空 30% 重击（+40 伤害，眩晕 1 秒）。可升级为阿帕契直升机工厂。",
        "h09L" => "由战斗机工厂升级。每 16 秒产出 1 名阿帕契直升机：飞行；对空穿刺 / 对地攻城溅射（50/120/200）；对空 40% 重击（+50 伤害，眩晕 1.2 秒）。",
        "h05V" => "建成后每 10 秒产出 1 名铁巨人：法术伤害 ×0.7；25% 重击（+40 伤害，眩晕 2 秒）；25% 粉碎（60 伤害，全额 150 / 半额 250）。可升级为珍贵魔像工厂。",
        "h097" => "由魔像工厂升级。每 28 秒产出 1 名传说单位金刚魔像（占 1 食物）：法术伤害 ×0.1；50% 重击（+100 伤害，眩晕 2 秒）；50% 粉碎（150 伤害）。",
        "h05X" => "建成后每 10 秒产出 1 名轻型坦克：每击削减目标 12 护甲（最低 5）。可升级为突击坦克工厂或重型坦克工厂（二选一）。",
        "h09I" => "由坦克工厂升级。每 18 秒产出 1 名突击坦克：攻城溅射（40/100/150）；每击削减目标 18 护甲（最低 5）。",
        "h09B" => "由坦克工厂升级。每 18 秒产出 1 名重型坦克：防空火箭（每 1 秒向 850 内随机空中敌人发射 1 枚 50 法伤火箭）；每击削减目标 24 护甲。可升级为 M1A2 战车工厂。",
        "h09H" => "由重型坦克工厂升级，占 1 食物。每 26 秒产出传说单位 M1A2 战车：防空火箭三连装（各 1 秒冷却）；每击削减目标 28 护甲；命中对 250 范围地面敌人施加燃烧（每秒 24，持续 2.51 秒）。",
        "h05L" => "建成后每 10 秒产出 1 名电磁坦克：对空对地；法术伤害 ×0.6；25% 概率净化攻击（清除目标正面增益并减速 30%，4 秒）；600 范围敌方移速/攻速 -12% 光环。",
        "h09T" => "功能建筑（不产兵）：180 范围内友方建筑 +4 护甲、+0.15 回蓝；范围内新出兵 +100 生命、+2 护甲、+25% 伤害；每 4 秒 50% 概率清除 252 范围内友军负面效果（当前无建筑负面状态，仅计时）。",
        "h069" => "功能建筑（不产兵，需科技3级）：180 范围内友方建筑 +6 护甲、+0.25 回蓝；新出兵 +300 生命、+3 护甲、+35% 伤害、+15% 攻速；每 2 秒 50% 概率 252 范围清负面；300 范围友方建筑每秒回复 5 生命；每 60 秒触发 120 秒维修技术员，400 范围友军建筑与单位每秒回复 2 生命。",
        "h06J" => "功能建筑（不产兵）：每 7 秒为一名随机存活友军附加蓝盾（+2 护甲，抵挡 1 次敌方建筑特殊伤害）。可升级为红盾发电机。",
        "h05R" => "由蓝盾发电机升级。每 7 秒为随机存活友军附加红盾（+4 护甲，抵挡 2 次敌方建筑特殊伤害；首次受击 +200 当前生命、+100 法力并提升 100 生命上限，随后降为蓝盾）。",
        "h029" => "建成后每 10 秒产出 1 名战士（10% 几率 2 倍暴击）；可升级为进阶战士大厅、再升为超级战士大厅。",
        "h02U" => "由战士大厅升级；每 14 秒产出 1 名进阶战士（25% 几率 2 倍暴击）。可继续升级为超级战士大厅。",
        "h031" => "进阶战士大厅升级；每 18 秒产出斧王：30% 几率 3 倍暴击、35% 几率粉碎 130 伤害（全额 200／半额 200）、15% 几率闪避。",
        "h02K" => "建成后每 10 秒产出 1 名科多：高生命近战前排；可升级为破法者科多农场或攻防科多农场（二选一）。",
        "h092" => "由科多农场升级；每 16 秒产出 1 名抗魔科多骑士：所受法术伤害 ×0.2。",
        "h035" => "由科多农场升级；每 18 秒产出 1 名攻防科多骑士：900 范围近战友军伤害 +20%，900 范围友军护甲 +3。",
        "h02B" => "建成后每 10 秒产出 1 名萨满：自动心灵之火（耗 35 蓝、冷却 6 秒、600 范围），为未受增益的友军增加护甲 4、每秒回复 3 生命、伤害 +33%，持续 60 秒。可升级为降神殿。",
        "h02J" => "由萨满帐篷升级，占 1 食物；每 28 秒产出传说单位古尔丹：妖术攻击、治疗/妖风双结界、700 范围反隐、所受法术伤害 ×0.3 与受击减伤 12。",
        "h02H" => "建成后每 10 秒产出 1 名巨魔猎人：击杀狂暴 6 秒（攻速 +200%、移速 +25%、受伤 +10%），自动天罗地网网住敌方空中单位。可升级为巨魔领地。",
        "h05E" => "由巨魔小屋升级；每 28 秒产出森林巨魔领主：800 射程天罗地网、20% 几率 2 倍暴击、15% 几率重击（眩晕 1 秒）、所受法术伤害 ×0.3、每秒回复 8 生命、击杀狂暴 6 秒。",
        "h02P" => "需科技 1 级；每 10 秒产出 1 名猎鹰狙击手骑士：飞行，毒素攻击每秒 4 点伤害并降低移速/攻速 20%（3 秒，英雄 0.75 秒）。",
        "h02I" => "需科技 2 级；每 10 秒产出 1 名兽人攻城车：机械单位，超远射程攻城（最小射程 250），不可攻击飞行；命中对 225 范围地面敌人施加燃烧（每秒 48 法术伤害，持续 2.51 秒）。",
        "o000" => "需科技 1 级；每 10 秒产出 1 名灵魂行者：8% 几率灵魂收割直接击杀目标；攻击烧毁最多 50 法力并造成等量法术伤害。",
        "h049" => "建成后每 10 秒产出 1 名霜狼（10% 几率暴击 ×1.5）；可升级为冰岩、再升为冰川。",
        "h04F" => "由雪狼岩升级，需科技 1 级；每 14 秒产出 1 名北极熊（扩散攻击 27%、10% 几率暴击 ×2）。可继续升级为冰川。",
        "h03W" => "由冰岩升级，需科技 3 级；每 18 秒产出 1 名狼人骑士（动地跺、15% 几率暴击 ×3、扩散攻击 40%）。",
        "h03T" => "需科技 1 级；每 10 秒产出 1 名冰霜雪人（25% 几率粉碎 80 伤害）。可升级为冰霜之爪。",
        "h043" => "由霜爪之岩升级，需科技 3 级；每 16 秒产出 1 名古代雪人（30% 几率粉碎 140 伤害、怒吼 850 范围破甲 4 并减伤 30%）。",
        "h03S" => "需科技 3 级；每 10 秒产出 1 名寒冬骑士（450 范围敌方移速/攻速 -16% 光环、40% 粉碎、10% 重击眩晕 2 秒、同时攻击 3 个目标）。",
        "h03K" => "建成后每 10 秒产出 1 名冰霜法师学徒（375 射程魔法、10% 几率冻结 7 秒并持续伤害、自动施放冰霜装甲 +3.5 甲并反冻）。可升级为冰霜圣殿。",
        "h03J" => "由冰之圣殿升级，需科技 2 级；每 14 秒产出 1 名冰霜法师（400 射程魔法、命中减速 30%、10% 几率冻结 10 秒、冰霜装甲 +6 甲并反冻）。可继续升级为冰雪之旅店。",
        "h021" => "由冰霜圣殿升级，需科技 3 级，占 1 食物；每 28 秒产出传说单位冰雪女王（传奇法术抗性、60% 几率冻结 4 秒、350 范围 320 寒冰爆裂、800 范围友军回蓝 +30%）。",
        "h02E" => "建成后每 10 秒产出 1 名冰巨人（380 射程穿刺、5% 几率冻结 7 秒并持续伤害）。可二选一升级为弑空堡垒或尖锥冰屋。",
        "h03U" => "由圆顶冰屋升级；每 14 秒产出 1 名弑空法师（800 射程魔法、只攻击空中单位、30% 几率对 500 范围最多 3 个空中单位造成 50 法术伤害）。",
        "h02F" => "由圆顶冰屋升级；每 14 秒产出 1 名愤怒的冰巨人（400 射程穿刺、只攻击地面、一次攻击 3 个目标、8% 几率冻结 7 秒并持续伤害）。",
        "h03I" => "需科技 1 级；每 10 秒产出 1 名蓝霜之龙（飞行、混乱溅射、命中减速 30% 持续 5 秒）。可升级为寒冰龙殿。",
        "h02G" => "由蓝龙巢穴升级，需科技 3 级，占 1 食物；每 28 秒产出传说单位寒冰咒龙（飞行、传奇法术抗性、寒冰吐息 280 范围 200 伤害、480 范围空中压制光环、绝对零度冻结 1.5 秒与魔法抗性）。",
        "h03Q" => "需科技 1 级；每 10 秒产出 1 名猛玛象（近战攻城、对主堡伤害 ×1.5、硬化皮肤减伤 20 与法术伤害 ×0.7、300 范围敌方伤害 -20% 威压）。",
        "h047" => "功能建筑（不产兵，需科技 2 级）：每 8 秒锁定一名随机敌方空中单位，造成 300 点法术伤害并眩晕 5 秒（英雄 2.5 秒）；无空中目标时保持就绪。",
        "h048" => "功能建筑（不产兵，需科技 2 级）：每 12 秒向随机敌方已建成建筑发射冰霜箭，造成 50 点法术伤害并冻结 10 秒；冻结期间目标停产且不推进技能冷却。可升级为强效冰霜发射器。",
        "h03L" => "由冰霜发射器升级（需科技 3 级）：每 22 秒向随机敌方建筑发射冰箭，造成 100 点法术伤害并冻结 12 秒；以目标为圆心 250 范围内其他敌方建筑同样受 100 伤害并冻结 12 秒，范围内敌方单位受 100 点法术伤害，地面单位定身 12 秒（英雄 3 秒）。",
        "h03O" => "功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：每 40 秒向敌方方向发射 3 枚冰球并沿战场反弹；冰球 700 范围内敌方每 0.33 秒受 20 点法术伤害、750 范围内移速与攻速 -40%；每 2 秒随机锁定 700 范围内一名敌人：空中单位受 125 点法术伤害并眩晕 8 秒（英雄 4 秒），地面单位眩晕 0.5 秒、定身 15 秒（英雄 3.75 秒）且每秒受 15 点法术伤害。",
        "h09X" => "需科技 2 级；建成后每 10 秒产出 1 名女巫：远程魔法攻击、治疗波（200 生命、最多 2 个目标、每跳 -40%）、25% 几率连锁闪电（150 伤害、最多 2 个目标）。可二选一升级为幽玄梦境或至尊魔法塔。",
        "h02S" => "由魔法学校升级，需科技 2 级；每 18 秒产出 1 名梦境女巫：治疗波、每次攻击使目标沉睡 10 秒（英雄 5 秒，耗 40 蓝、冷却 6 秒，受伤即醒）。",
        "h00X" => "由魔法学校升级，需科技 3 级，占 1 食物；每 28 秒产出传说单位巫师：治疗波（900 生命、最多 6 个目标、每跳 -20%）、40% 几率连锁闪电（230 伤害、最多 7 个目标）、每 3 秒火球（75 法术伤害并燃烧 4 秒、每秒 25）。",
        "h08X" => "建成后每 10 秒产出 1 名射手：远程穿刺、10% 几率重击（+50 伤害、眩晕 0.5 秒）、15% 闪避。可升级为精灵神射手。",
        "h08Y" => "由射箭场升级，需科技 2 级；每 16 秒产出 1 名精灵神射手：20% 几率重击（+125 伤害、眩晕 0.5 秒）、25% 闪避。可继续升级为凤凰居所。",
        "h02D" => "由精灵神射手升级，需科技 3 级，占 1 食物；每 28 秒产出传说单位凤凰精灵使：凤凰之印、凤凰一击、天空霸主、凤凰灵气。",
        "h00T" => "建成后每 10 秒产出 1 名精灵战士：近战前排、25% 几率暴击 ×2.5、15% 闪避、所受法术伤害 ×0.8。可升级为长者殿。",
        "h03F" => "由荣誉殿堂升级，需科技 2 级；每 18 秒产出 1 名精灵长老战士：30% 几率暴击 ×3、25% 闪避、命中反馈 40 法力、所受法术伤害 ×0.6。",
        "h014" => "需科技 1 级；建成后每 10 秒产出 1 名幻影战士：50% 闪避、20% 几率暴击 ×3。可升级为幻影极光。",
        "h02Q" => "由幻影虚光升级，需科技 1 级；每 18 秒产出 1 名幻影长老战士：相移（受伤时耗 20 蓝进入 2 秒无敌，冷却 6 秒）、55% 闪避、30% 几率暴击 ×3。",
        "h00V" => "需科技 1 级；建成后每 10 秒产出 1 名嗜血者：吸血（造成伤害的 10% 回复自身）、自动施放精灵之火（900 范围最近敌人护甲 -6，持续 30 秒，耗 20 蓝、冷却 6 秒）。",
        "h070" => "需科技 2 级；建成后每 10 秒产出 1 名弩炮：机械单位，超远射程攻城（最小射程 250），不可攻击飞行。",
        "h06Y" => "需科技 2 级；建成后每 10 秒产出 1 名龙鹰骑士：飞行、只攻击空中单位；自动施放日光突击（800 范围内有敌方飞行非机械单位时，对目标周围 400 范围最多 4 个敌方飞行非机械单位各造成 350 法术伤害并眩晕 3 秒，耗 60 蓝、冷却 20 秒）。",
        "h059" => "功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：友方单位死亡 2 秒后，每座神殿掷一次 15% 概率（最多 2 次），成功则在原位满血复活。",
        "h00Z" => "功能建筑（不产兵，需科技 2 级）：每 12 秒将一个随机敌方单位变羊 45 秒；羊化期间不能移动、攻击或施法，仍可被攻击。",
        "h005" => "功能建筑（不产兵，需科技 2 级）：每 3.5 秒向一个随机敌方单位发射光束，造成 160 点法术伤害。",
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
            "z002" => "直线溅射：混乱弹道沿前方 150、宽 90；死亡爆破：125 范围 75 法伤（外环 250 范围 38）。",
            "z003" => "手雷：每 15 秒对 600 内敌方地面投掷，300 范围 20 法术伤害并减速 50%（3 秒），燃烧最多 100 法力；死亡：自爆 125 范围 125 法伤（外环 250 范围 69）。",
            "n01T" => "炮击溅射（半额 125 / 四分之一 300）；命中减速 30%（1 秒）；兴奋剂：60% 概率格挡敌方建筑特殊伤害并 +1 层攻速（每层 +50%，最多 4 层）。",
            "n01V" => "自爆：死亡时 150 范围 300 法伤（外环 300 范围 150，对建筑 ×0.75）；死亡爆破：150 范围 150 法伤（外环 280 范围 75）。",
            "h06Q" => "飞行；双武器：对空穿刺（500 射程）/ 对地攻城（400 射程）；对空 30% 重击（+40 伤害，眩晕 1 秒）。",
            "h06R" => "飞行；双武器：对空穿刺（500 射程）/ 对地攻城溅射（400 射程，50/120/200）；对空 40% 重击（+50 伤害，眩晕 1.2 秒）。",
            "n01X" => "法术伤害 ×0.7；25% 重击（+40 伤害，眩晕 2 秒）；25% 粉碎：60 伤害（全额 150 / 半额 250）。",
            "n024" => "传奇；法术伤害 ×0.1；50% 重击（+100 伤害，眩晕 2 秒）；50% 粉碎：150 伤害（全额 150 / 半额 250）。",
            "h06T" => "每击削减目标 12 护甲（最低 5）。",
            "h099" => "攻城溅射（40/100/150）；每击削减目标 18 护甲（最低 5）。",
            "h06S" => "防空火箭：每 1 秒向 850 内随机敌方空中单位发射 1 枚（50 法伤）；每击削减目标 24 护甲（最低 5）。",
            "h002" => "传奇；普攻溅射 100/200/250（半额/四分之一）；防空火箭三连装（各 1 秒冷却，每枚 50 法伤）；每击削减目标 28 护甲（最低 5）；命中对 250 范围地面敌人施加燃烧（每秒 24，持续 2.51 秒）。",
            "h01H" => "法术伤害 ×0.6；25% 概率净化攻击：清除目标正面增益并减速 30%（4 秒）；600 范围敌方移速/攻速 -12%。",
            "o002" => "10% 几率暴击 ×2。",
            "o004" => "25% 几率暴击 ×2。",
            "o005" => "30% 几率暴击 ×3；35% 几率粉碎：130 伤害（全额 200／半额 200）；15% 几率闪避。",
            "o003" => "自动心灵之火：耗 35 蓝、冷却 6 秒、600 范围；为未受增益的友军（优先生命比例最低）施加 60 秒增益：护甲 +4、每秒回复 3 生命、伤害 +33%。",
            "o007" => "无主动技能；高生命近战前排。",
            "o008" => "900 范围近战友军伤害 +20%；900 范围友军护甲 +3。",
            "o009" => "飞行；毒素：每秒 4 点伤害，移速/攻速 -20%，持续 3 秒（英雄 0.75 秒）。",
            "o00B" => "所受法术伤害 ×0.2。",
            "n00V" => "击杀后狂暴 6 秒（攻速 +200%、移速 +25%、受伤 +10%）；自动天罗地网：600 射程网住最近敌方空中单位 12 秒（英雄 3 秒），落地不可移动并可按地面单位攻击。",
            "n01O" => "自动天罗地网：800 射程网住最近敌方空中单位 12 秒（英雄 12 秒）；20% 几率暴击 ×2；15% 几率重击（眩晕 1 秒）；所受法术伤害 ×0.3；每秒回复 8 生命；击杀后狂暴 6 秒（攻速 +200%、移速 +25%、受伤 +10%）。",
            "h06U" => "攻击时对主目标 400 范围有机敌人施放妖术（独立 15 秒冷却）：移速/攻速 -15%、护甲 -2 并每秒受 40 法术伤害，持续 5 秒（英雄 2 秒）；每 15 秒耗 50 蓝、480 内有敌人时召唤治疗结界（10 秒，700 范围非机械友军每秒恢复 2% 最大生命）与妖风结界（8 秒，650 范围每秒 25 法术伤害、700 范围移速/攻速 -25%）；700 范围反隐；所受法术伤害 ×0.3；每次受击减伤 12（最低保留 5）。",
            "o001" => "机械；超远射程攻城（最小射程 250），不可攻击飞行；分档溅射；命中对 225 范围地面敌人施加燃烧（每秒 48 法术伤害，持续 2.51 秒，英雄 1.01 秒）。",
            "o00E" => "灵魂收割：8% 几率使目标直接死亡；灵魂吸收：命中烧毁最多 50 法力并造成等量法术伤害。",
            "n017" => "10% 几率暴击 ×1.5；近战普通攻击。",
            "n018" => "扩散攻击：命中对前方 200 范围敌人造成 27% 伤害；10% 几率暴击 ×2。",
            "n016" => "动地跺：耗 25 蓝、12 秒冷却，使 350 范围地面敌人昏迷 3.5 秒并受 75 法术伤害；15% 几率暴击 ×3（可暴击建筑）；扩散攻击：前方 250 范围 40% 伤害。",
            "n012" => "粉碎：25% 几率造成 80 伤害（全额 150／半额 250）。",
            "n013" => "粉碎：30% 几率造成 140 伤害（全额 150／半额 250）；怒吼：耗 20 蓝、15 秒冷却，10 秒内使 850 范围敌人护甲 -4、伤害 -30%（英雄 2.5 秒）。",
            "n014" => "冰冻光环：450 范围敌方移速/攻速 -16%；重击：10% 几率 +120 伤害并眩晕 2 秒；粉碎：40% 几率 80 额外伤害（全额 100／半额 200）；同时攻击最多 3 个目标（逐目标衰减 20%）。",
            "n015" => "冰霜攻击：10% 几率冻结地面目标 7 秒并每秒 15 伤害；冰霜装甲：耗 35 蓝、8 秒冷却，为 800 内友军 +3.5 护甲 30 秒，近战攻击者被冻结 4 秒（英雄 1 秒）。",
            "o00A" => "冰冷攻击：命中减速 30% 持续 5 秒（英雄 1.25 秒）；冰霜攻击：10% 几率冻结地面目标 10 秒并每秒 20 伤害；冰霜装甲：耗 35 蓝、8 秒冷却，为 800 内友军 +6 护甲 45 秒，近战攻击者被冻结 6 秒（英雄 1.5 秒）。",
            "o00D" => "传奇；法术抗性 70%；冰霜冻结：命中 60% 几率冻结地面目标 4 秒（英雄 2 秒）；寒冰爆裂：耗 125 蓝、10 秒冷却，350 范围 320 法术伤害；耀目法光：800 范围友军法力恢复 +30%。",
            "n02J" => "霜冻攻击：对地攻击 5% 几率冻结目标 7 秒并每秒 15 伤害。",
            "o00C" => "只攻击空中单位；空中冷链：命中 30% 几率对 500 范围最多 3 个空中单位造成 50 法术伤害。",
            "n02L" => "只攻击地面单位；多重射击：一次攻击 3 个目标；霜冻攻击：8% 几率冻结目标 7 秒并每秒 15 伤害。",
            "n010" => "飞行；溅射伤害：40/125/175 范围（60%/30%）；冰冷攻击：命中减速 30% 持续 5 秒（英雄 1.25 秒）。",
            "n02M" => "飞行；传奇法术抗性 70%；绝对零度：命中冻结目标 1.5 秒（英雄 0.5 秒）；寒冰吐息：每 6 秒对 280 范围造成 200 法术伤害；龙族威压：480 范围敌方空中单位移速/攻速 -15%；魔法抗性：所受魔法伤害 ×0.75、负面状态时长 ×0.5；攻击溅射 40/125/200（60%/30%）。",
            "n02B" => "猛击：对主堡伤害 ×1.5；硬化皮肤：每次受击减伤 20（最低 5），所受法术伤害 ×0.7；威压：300 范围敌方伤害 -20%。",
            "h07B" => "治疗波：耗 50 蓝、冷却 12 秒，为 500 范围内最伤的友军恢复 200 生命，并弹跳到 500 范围内最近的未命中友军（最多 2 个目标，每跳 -40%）；连锁闪电：25% 几率，150 伤害，最多 2 个目标，每跳 -30%。",
            "h02M" => "治疗波：耗 50 蓝、冷却 12 秒，为 500 范围内最伤的友军恢复 200 生命，并弹跳到 500 范围内最近的未命中友军（最多 2 个目标，每跳 -40%）；梦境：每次攻击耗 40 蓝使目标沉睡 10 秒（英雄 5 秒），冷却 6 秒，受伤即醒。",
            "h00W" => "传奇；治疗波：耗 70 蓝、冷却 8 秒，900 生命、最多 6 个目标、每跳 -20%；连锁闪电：40% 几率，230 伤害，最多 7 个目标，每跳 -20%；火球：每 3 秒对 700 范围内敌人造成 75 法术伤害并燃烧 4 秒（每秒 25）；所受法术伤害 ×0.3；免疫变羊。",
            "n022" => "重击：10% 几率 +50 伤害并眩晕 0.5 秒；15% 闪避。",
            "n023" => "重击：20% 几率 +125 伤害并眩晕 0.5 秒；25% 闪避。",
            "n02H" => "传奇；凤凰之印：攻击地面、有机、非传说敌人时耗 40 蓝、冷却 8 秒，附加 30 点攻击伤害并标记 30 秒，标记期间该单位死亡则在原位召唤凤凰；凤凰一击：每 6 秒对 700 范围内一个地面敌人造成 200 伤害；天空霸主：对空 30% 几率 +200 伤害并眩晕 1.5 秒；凤凰灵气：800 范围友军法力恢复 +25%；40% 闪避；所受法术伤害 ×0.3；免疫变羊。",
            "n006" => "25% 几率暴击 ×2.5；15% 闪避；所受法术伤害 ×0.8。",
            "n00Y" => "30% 几率暴击 ×3；25% 闪避；反馈：命中烧毁最多 40 法力并造成等量法术伤害；所受法术伤害 ×0.6。",
            "n02A" => "50% 闪避；20% 几率暴击 ×3。",
            "n02U" => "相移：受到伤害时耗 20 蓝进入相移 2 秒（冷却 6 秒），期间不受任何伤害也不能攻击；55% 闪避；30% 几率暴击 ×3。",
            "h00U" => "吸血：武器造成伤害的 10% 回复自身；精灵之火：耗 20 蓝、冷却 6 秒，使 900 范围内最近的未带该效果的敌人护甲 -6，持续 30 秒（英雄 7.5 秒）。",
            "e005" => "机械；超远射程攻城（最小射程 250），不可攻击飞行。",
            "n01Y" => "飞行；只攻击空中单位；日光突击：耗 60 蓝、冷却 20 秒，800 范围内有敌方飞行非机械单位时施放，对目标周围 400 范围内最多 4 个敌方飞行非机械单位各造成 350 法术伤害并眩晕 3 秒。",
            "n028" => "由凤凰之印召唤的飞行单位；混乱溅射攻击。",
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
            if (string.Equals(flat.Code, "Assk", StringComparison.Ordinal))
            {
                parts.Add($"装甲减伤：每次受到的攻击伤害降低{flat.FlatReduction:0.#}（最低保留{flat.MinimumDamage:0.#}）");
            }
            else
            {
                parts.Add(flat.ChancePercent >= 100.0
                    ? $"硬化皮肤：抵挡{flat.FlatReduction:0.#}伤害"
                    : $"硬化皮肤：{flat.ChancePercent:0.#}%几率抵挡{flat.FlatReduction:0.#}伤害");
            }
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
            parts.Add(death.OuterRadius > death.Radius && death.OuterDamage > 0
                ? $"死亡爆破：{death.Radius:0}范围{death.Damage:0}法术伤害（外环{death.OuterRadius:0}范围{death.OuterDamage:0}）"
                : $"死亡爆破：{death.Radius:0}范围{death.Damage:0}法术伤害");
        }

        if (abilities.SelfDestruct is { } selfDestruct)
        {
            parts.Add($"自爆：{selfDestruct.InnerRadius:0}范围{selfDestruct.InnerDamage:0}法术伤害（外环{selfDestruct.OuterRadius:0}范围{selfDestruct.OuterDamage:0}，对建筑×{selfDestruct.StructureFactor:0.##}）");
        }

        if (abilities.SlowAttack is { } slowAttack)
        {
            parts.Add($"命中减速{slowAttack.SlowFactor * 100:0.#}%（{slowAttack.DurationSeconds:0.##}秒）");
        }

        if (abilities.StimPack is { } stim)
        {
            parts.Add($"兴奋剂：{stim.BlockChancePercent:0.#}%概率格挡敌方建筑特殊伤害并叠加攻速（每层+{stim.PerStackBonus * 100:0.#}%，上限+{stim.MaxBonus * 100:0.#}%）");
        }

        foreach (var rocket in abilities.AntiAirRockets)
        {
            parts.Add($"防空火箭：每{rocket.CooldownSeconds:0.#}秒向{rocket.Radius:0}内随机敌方空中单位造成{rocket.Damage:0.#}法术伤害");
        }

        if (abilities.EnemySlowAura is { } aura)
        {
            parts.Add($"减速光环：{aura.Radius:0}范围敌方移速/攻速×{aura.MoveSpeedFactor:0.##}／{aura.AttackSpeedFactor:0.##}");
        }

        if (abilities.BurningAttack is { } burning)
        {
            parts.Add($"燃烧：命中{burning.Radius:0}范围地面敌人每秒{burning.DamagePerSecond:0.#}伤害，持续{burning.DurationSeconds:0.##}秒");
        }

        if (abilities.WindWalk is { } windWalk)
        {
            parts.Add($"隐身：蓝量≥50自动施放（耗{windWalk.ManaCost:0.#}蓝），破隐首击背刺+{windWalk.BackstabDamage:0}伤害");
        }

        if (abilities.Berserk is { } berserk)
        {
            parts.Add($"击杀后狂暴{berserk.DurationSeconds:0.#}秒：攻速+{berserk.AttackSpeedBonus * 100:0.#}%、移速+{berserk.MoveSpeedBonus * 100:0.#}%、受伤+{berserk.DamageTakenBonus * 100:0.#}%");
        }

        if (abilities.Grounding is { } grounding)
        {
            parts.Add($"自动天罗地网：{grounding.Range:0}射程网住最近敌方空中单位{grounding.DurationSeconds:0.#}秒（英雄{grounding.HeroDurationSeconds:0.#}秒），落地不可移动并可按地面单位攻击");
        }

        if (abilities.Detection is { } detection)
        {
            parts.Add($"{detection.Radius:0}范围反隐");
        }

        if (abilities.HealingAura is { } healingAura && healingAura.HpPerSecond > 0)
        {
            parts.Add($"每秒回复{healingAura.HpPerSecond:0.#}生命");
        }

        if (unit.ProductionAbilities.RangedDamageAura is { } rangedAura)
        {
            var scope = rangedAura.AffectsMelee && !rangedAura.AffectsRanged
                ? "近战友军"
                : rangedAura.AffectsRanged && !rangedAura.AffectsMelee
                    ? "远程友军"
                    : "友军";
            parts.Add($"{rangedAura.Radius:0}范围{scope}伤害+{rangedAura.BonusFraction * 100:0.#}%");
        }

        if (abilities.ArmorAura is { } armorAura)
        {
            parts.Add($"{armorAura.Radius:0}范围友军护甲+{armorAura.ArmorBonus:0.#}");
        }

        if (unit.ProductionAbilities.InnerFire is { } innerFire)
        {
            var damageText = innerFire.BonusDamageFactor > 0
                ? $"+伤害{innerFire.BonusDamageFactor * 100:0.#}%"
                : string.Empty;
            parts.Add($"自动心灵之火：耗{innerFire.ManaCost:0.#}蓝、冷却{innerFire.CooldownSeconds:0.#}秒，施加{innerFire.DurationSeconds:0.#}秒增益（护甲+{innerFire.ArmorBonus}、每秒回复{innerFire.HpRegenPerSecond:0.#}生命{damageText}）");
        }

        if (unit.ProductionAbilities.WardCast is { } wardCast)
        {
            parts.Add($"结界：每{wardCast.CooldownSeconds:0.#}秒耗{wardCast.ManaCost:0.#}蓝，在{wardCast.Range:0}内有敌人时召唤治疗结界（{wardCast.HealWardDurationSeconds:0.#}秒，{wardCast.HealWardRadius:0}范围非机械友军每秒恢复{wardCast.HealWardPercentPerSecond:0.#}%最大生命）与妖风结界（{wardCast.HexWardDurationSeconds:0.#}秒，{wardCast.HexWardDamageRadius:0}范围每秒{wardCast.HexWardDamagePerSecond:0.#}法术伤害、{wardCast.HexWardSlowRadius:0}范围移速/攻速-{wardCast.HexWardSlowFactor * 100:0.#}%）");
        }

        foreach (var cast in abilities.OnAttackSpells)
        {
            if (cast.TriggeredCode == "AEer")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率根须缠绕：{cast.Damage:0.#}伤害/秒，持续{cast.DurationSeconds:0.##}秒");
            }
            else if (cast.TriggeredCode == "ANab")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率妖术：目标{cast.Area ?? 0:0}范围有机敌人移速/攻速-{cast.MoveSpeedSlow * 100:0.#}%、护甲-{cast.ArmorReduction:0.#}并每秒{cast.DamagePerSecond:0.#}法术伤害，持续{cast.DurationSeconds ?? 0:0.##}秒（独立{cast.CooldownSeconds:0.#}秒冷却）");
            }
            else if (cast.TriggeredCode == "AOcl")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率连锁闪电：{cast.Damage:0}伤害");
            }
            else if (cast.TriggeredCode == "Aprg")
            {
                parts.Add($"{cast.ChancePercent:0.#}%几率净化：清除正面增益并减速{cast.SlowFactor * 100:0.#}%（{cast.DurationSeconds ?? 0:0.##}秒）");
            }
        }

        if (unit.ProductionAbilities.AutoHeal is { } heal)
        {
            parts.Add($"治疗：{heal.HealAmount:0}生命（{heal.CooldownSeconds:0.#}秒／耗{heal.ManaCost:0.#}蓝，优先有机友军）");
        }

        if (unit.ProductionAbilities.ScriptedCast is { } scripted)
        {
            var targetText = scripted.MaxTargets > 1 ? $"最多{scripted.MaxTargets}目标" : "单体";
            if (string.Equals(scripted.TriggeredCode, "Aens", StringComparison.Ordinal))
            {
                parts.Add($"天罗地网（{targetText}）：耗{scripted.ManaCost:0.#}蓝，{scripted.DurationSeconds:0.##}秒内使空中目标落地定身（英雄{scripted.HeroDurationSeconds:0.##}秒）并按地面单位受击");
            }
            else
            {
                parts.Add($"根须缠绕（{targetText}）：耗{scripted.ManaCost:0.#}蓝，{scripted.DamagePerSecond:0.#}伤害/秒，持续{scripted.DurationSeconds:0.##}秒");
            }
        }

        if (unit.ProductionAbilities.MagicBurst is { } burst)
        {
            parts.Add($"魔爆：耗{burst.ManaCost:0.#}蓝，{burst.Radius:0}范围{burst.Damage:0}法术伤害");
        }

        if (unit.ProductionAbilities.Grenade is { } grenade)
        {
            parts.Add($"手雷：每{grenade.CooldownSeconds:0.#}秒投向{grenade.Range:0}内敌方地面，{grenade.Radius:0}范围{grenade.Damage:0.#}法伤并减速{grenade.SlowFactor * 100:0.#}%（{grenade.DurationSeconds:0.#}秒），燃烧最多{grenade.ManaBurnCap:0.#}法力");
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

