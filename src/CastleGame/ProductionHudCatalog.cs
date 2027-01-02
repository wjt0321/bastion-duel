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
    public const float BuildingHudWidth = 440f;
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
        "h00H" => "鱼",
        "h020" => "营",
        "h022" => "坦",
        "h00J" => "蜥",
        "h02X" => "蛇",
        "h05F" => "九",
        "h01B" => "龟",
        "h02W" => "巨",
        "h00F" => "卫",
        "h032" => "皇",
        "h01Z" => "后",
        "h01Y" => "翼",
        "h00G" => "珊",
        "h00I" => "塔",
        "h00N" => "潮",
        "h00M" => "惑",
        "h01I" => "魔",
        "h026" => "猎",
        "h02T" => "异",
        "h01D" => "战",
        "h03G" => "冠",
        "h01X" => "尊",
        "h01C" => "魅",
        "h01P" => "帝",
        "h009" => "犬",
        "h02V" => "狂",
        "h025" => "红",
        "h05I" => "六",
        "h007" => "炎",
        "h01M" => "碑",
        "h01F" => "山",
        "h01E" => "拳",
        "h01K" => "巫",
        "h04B" => "术",
        "h055" => "妖",
        "h01N" => "吸",
        "h054" => "血",
        "h02C" => "德",
        "h01R" => "尸",
        "h04Z" => "窒",
        "h03M" => "疫",
        "h01T" => "肉",
        "h01L" => "女",
        "h01S" => "冰",
        "h01O" => "射",
        "h056" => "骷",
        "h00A" => "坑",
        "h01Q" => "朽",
        "h04V" => "树",
        "h04W" => "林",
        "h09Y" => "灭",
        "h04Q" => "车",
        "h04P" => "坦",
        "h01W" => "紫",
        "h04O" => "影",
        "h04M" => "龙",
        "h04L" => "虚",
        "h04N" => "卫",
        "h04S" => "犬",
        "h04U" => "暗",
        "n01J" => "法",
        "h04K" => "井",
        "h04R" => "触",
        "h04T" => "眼",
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
        "h00H" => "鱼人双出",
        "h020" => "战士诱捕",
        "h022" => "泰坦双出",
        "h00J" => "毒蜥减速",
        "h02X" => "赤蛇音浪",
        "h05F" => "九头蛇分裂",
        "h01B" => "龙龟硬壳",
        "h02W" => "巨龟海波",
        "h00F" => "守卫扩散",
        "h032" => "皇家扩散",
        "h01Z" => "皇后召唤",
        "h01Y" => "飞蛇弹射",
        "h00G" => "回血光环",
        "h00I" => "地震减速",
        "h00N" => "海啸冲击",
        "h00M" => "夺控敌军",
        "h01I" => "小魔兵营",
        "h026" => "恶魔猎手",
        "h02T" => "寄生变异",
        "h01D" => "混沌战兵",
        "h03G" => "混沌冠军",
        "h01X" => "至尊咆哮",
        "h01C" => "魅魔诱惑",
        "h01P" => "女帝献祭",
        "h009" => "地狱犬群",
        "h02V" => "狂人突袭",
        "h025" => "飞行红龙",
        "h05I" => "随机护甲",
        "h007" => "炎魔领主",
        "h01M" => "噩梦寄生",
        "h01F" => "火山喷发",
        "h01E" => "地狱之拳",
        "h01K" => "亡灵召唤",
        "h04B" => "术士召唤",
        "h055" => "巫妖王座",
        "h01N" => "吸血转化",
        "h054" => "血族武士",
        "h02C" => "德古拉",
        "h01R" => "僵尸兵线",
        "h04Z" => "窒息尸群",
        "h03M" => "瘟疫携带",
        "h01T" => "血肉傀儡",
        "h01L" => "减速女妖",
        "h01S" => "冰霜巨龙",
        "h01O" => "地狱射手",
        "h056" => "抽尸成骷",
        "h00A" => "即死点名",
        "h01Q" => "全图腐朽",
        "h04V" => "树民残废",
        "h04W" => "树人分裂",
        "h09Y" => "四向地刺",
        "h04Q" => "地狱战车",
        "h04P" => "地狱坦克",
        "h01W" => "紫焱地狱",
        "h04O" => "毁灭影龙",
        "h04M" => "暗影球击",
        "h04L" => "法术盗取",
        "h04N" => "守卫盗取",
        "h04S" => "攻速光环",
        "h04U" => "暗影领主",
        "n01J" => "燃灰大法",
        "h04K" => "痛苦之井",
        "h04R" => "触手监狱",
        "h04T" => "腐败减甲",
        _ => "建筑",
    };

    public static string CellTitle(GameData data, string buildingId, string hotkeyLabel) =>
        ZhHans.Simplify($"[{hotkeyLabel}] {ProductionBarLayout.BadgeFor(data, buildingId)} {data.GetBuilding(buildingId).Name}");

    public static string CellSubtitle(GameData data, string buildingId)
    {
        var definition = data.GetBuilding(buildingId);
        var slice = data.TryGetRaceSlice(definition.Race, out var raceSlice) ? raceSlice : data.Slice;
        var refund = BattleSimulation.ComputeLumberRefund(slice, definition);
        return ZhHans.Simplify(MechanismTextLogic.CellCostTagText(
            definition.GoldCost,
            definition.LumberCost,
            refund,
            ShortTagFor(buildingId)));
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
            new("造价/施工", $"{MechanismTextLogic.CostDetailText(definition.GoldCost, definition.LumberCost, sim.GetLumberRefund(definition))} · 施工 {HudMechanismText.FormatSecondsFromTicks(sim.GetEffectiveBuildTimeTicks(definition))} 秒{(action.IsUpgrade ? "（同槽升级）" : string.Empty)}"),
        };

        var ecoParts = new List<string>();
        if (production is not null &&
            production.IncomeFactorByBuildingId.TryGetValue(definition.Id, out var incomeFactor) &&
            incomeFactor > 0)
        {
            var interval = slice.IncomeIntervalSeconds;
            var contribution = incomeFactor * definition.GoldCost / 100.0 * interval;
            ecoParts.Add($"税前 +{contribution:0.#} 金/{interval:0}秒");
        }

        if (production is not null &&
            production.LumberRefundFactorByBuildingId.TryGetValue(definition.Id, out var refundFactor) &&
            refundFactor > 0)
        {
            ecoParts.Add($"完工返 {sim.GetLumberRefund(definition)} 木（{refundFactor * 100:0}%）");
        }

        if (ecoParts.Count > 0)
        {
            rows.Add(new HudRow("经济收益", string.Join(" · ", ecoParts)));
        }

        var reqParts = new List<string>();
        // 87.4.3: list every unmet condition (previous building / tech level / affordability).
        if (definition.PreviousBuildingId is string previousId &&
            !player.Slots.Any(slot => slot is not null &&
                string.Equals(slot.Definition.Id, previousId, StringComparison.Ordinal)))
        {
            reqParts.Add($"需 {ZhHans.Simplify(data.GetBuilding(previousId).Name)}（未建造）");
        }

        if (player.Gold < definition.GoldCost)
        {
            reqParts.Add($"金币不足（需 {definition.GoldCost}，现有 {player.Gold}）");
        }

        if (player.Lumber < definition.LumberCost)
        {
            reqParts.Add($"木材不足（需 {definition.LumberCost}，现有 {player.Lumber}）");
        }

        if (definition.RequiredTechLevel > 0)
        {
            reqParts.Add(sim.IsTechModeEnabled
                ? $"需科技 {definition.RequiredTechLevel} 级（当前 {player.TechLevel}/3）"
                : $"需科技 {definition.RequiredTechLevel} 级（已免研究解锁）");
        }

        if (production is not null && definition.IsLegendary)
        {
            reqParts.Add($"传说占 {production.LegendaryFoodCost} 食物（{player.FoodUsed}/{player.FoodCap}）");
        }

        if (reqParts.Count > 0)
        {
            rows.Add(new HudRow("前置条件", string.Join(" · ", reqParts)));
        }

        var freeSlots = player.Slots.Count(slot => slot is null);
        var slotSummary = action.IsUpgrade ? "同槽替换" : $"空位 {freeSlots}/{player.Slots.Count}";
        rows.Add(new HudRow("升级", UpgradeTargetsLine(data, slice, definition.Id)));
        rows.Add(new HudRow("槽位", slotSummary));

        var statusText = BuildActionStatus(action, locked, paused, recommended, pending);
        Color? statusColor = locked || !action.Enabled
            ? Color.FromHtml("#ff8a7a")
            : pending
                ? Color.FromHtml("#ffd95c")
                : Color.FromHtml("#78e69a");
        rows.Add(new HudRow("当前状态", statusText, statusColor));

        var sections = new List<HudSection>
        {
            new("定位与机制", ZhHans.Simplify(HudMechanismText.CleanCycleText(MechanismFor(buildingId, sim.PlayerSlice.ProductionRules)))),
        };

        if (definition.SpawnUnitId is string unitId)
        {
            var unit = data.GetUnit(unitId);
            var intervalTicks = sim.GetEffectiveSpawnIntervalTicks(definition, FactionId.Player);
            var firstSpawnNote = slice.SpawnImmediatelyOnCompletion ? "完工立即出首兵" : "完工后满周期出首兵";
            sections.Add(new HudSection(
                $"产出兵种：{ZhHans.Simplify(unit.Name)}",
                $"{UnitStatsLine(unit)} · 周期 {HudMechanismText.FormatSecondsFromTicks(intervalTicks)} 秒（{firstSpawnNote}） · 赏金 {unit.BountyGold} 金\n{UnitAttackLine(unit)}\n{UnitSkillsLine(unit)}"));
            var counterLines = CounterAdviceLogic.BuildProductionCardLines(sim, definition);
            if (counterLines.Count > 0)
            {
                sections.Add(new HudSection("克制提示", string.Join("\n", counterLines)));
            }
        }

        var buildingIcon = PixelArtLibrary.GetCardUnitTexture(buildingId, definition.SpawnUnitId, 0, 40)
            ?? PixelArtLibrary.GetCardBuildingTexture(buildingId, 40);

        // 87.4.3 header status capsule: 可建造 / 需科技 / 买不起 / 不可建.
        var affordable = player.Gold >= definition.GoldCost && player.Lumber >= definition.LumberCost;
        var techOk = !sim.IsTechModeEnabled || player.TechLevel >= definition.RequiredTechLevel;
        var statusTag = locked ? "不可建" : !techOk ? "需科技" : !affordable ? "买不起" : "可建造";
        var statusTagColor = locked || !techOk || !affordable ? UiPalette.ErrorText : UiPalette.Ok;
        return new HoverHudContent(
            Title: ZhHans.Simplify(definition.Name),
            Subtitle: $"[{hotkeyLabel}] {family} · 快捷键 {hotkeyLabel}",
            Emblem: EmblemFor(buildingId),
            Accent: accent,
            Rows: rows,
            Sections: sections,
            Footer: action.IsUpgrade
                ? "点击或拖到己方金边建筑上即可直接升级，保留在场部队。"
                : "左键点击或直接拖到己方发光建造区落点；右键取消。",
            Width: BuildingHudWidth,
            Icon: buildingIcon,
            Portrait: definition.SpawnUnitId is string portraitUnitId
                ? PortraitLibrary.GetFull(portraitUnitId, 118, false)
                : null,
            StatusTag: statusTag,
            StatusTagColor: statusTagColor);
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
        var doubleFirst = sim.GetShopFirstSaleSeconds("I008");
        var doubleRefill = sim.GetShopRefillSeconds("I008");
        var quadFirst = sim.GetShopFirstSaleSeconds("I007");
        var quadRefill = sim.GetShopRefillSeconds("I007");
        var sections = new List<HudSection>
        {
            new("主力道具", "• 治疗卷轴 150金（选点回血400 / 法力150 / +8护甲30秒）\n• 闪电球与神奇法珠：首次 550金，1000法伤最多10跳\n• 四大光环集齐自动合成合作力量并赠神奇法珠"),
            new("消耗与核战", $"• {MechanismTextLogic.ShopScheduleSummary(doubleFirst, doubleRefill, quadFirst, quadRefill)}，库存随时间补货\n• 核战模式开启后上架核弹发射器：1200金，施工 20秒后每 5秒发射"),
        };
        if (exclusive.Count > 0)
        {
            sections.Add(new HudSection(
                "专属商品",
                string.Join("\n", exclusive.Select(item =>
                    $"• {ZhHans.Simplify(item.Name)}（{item.GoldCost}金 · 补货{item.RefillSeconds:0}秒）：{ZhHans.Simplify(item.Description)}"))));
        }

        return new HoverHudContent(
            "道具商店", $"{directCount} 项 · 含卷轴 / 核弹 / 爆破", "店", UiPalette.Accent,
            rows, sections,
            "点击打开商店浮层（对局自动暂停）；Esc 返回。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("icon_gem", 40));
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
            new("作用", "• 选中单建筑时控制该建筑暂停/恢复出兵\n• 未选中单建筑时按 G 或点击可一键切换全军出兵"),
        };
        return new HoverHudContent(
            "自动出兵", canToggle ? "点击切换开 / 关" : "未选单建筑时切换全军（按 G）", "兵", UiPalette.Blue,
            rows, sections,
            "升级前无需先停出兵。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("icon_swords", 40));
    }

    private static HoverHudContent BuildTechTool(BattleSimulation sim, bool locked, bool paused)
    {
        var summary = TechHudLogic.BuildSummary(sim, locked ? LockedStatus(paused) : null);
        var rows = summary.Rows.Select(r => new HudRow(r.Label, r.Value)).ToList();
        var sections = new List<HudSection>
        {
            new(summary.ChainHeading, summary.ChainBody),
        };
        return new HoverHudContent(
            "科技研究", summary.Subtitle, "科", UiPalette.Blue,
            rows, sections,
            "科技限制开关位于主菜单，开局时生效。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("menu_tech", 40));
    }

    private static HoverHudContent BuildWoodTool(BattleSimulation sim, bool locked, bool paused)
    {
        var player = sim.Player;
        var tier1 = player.Gold > 1000 && player.Lumber < 550;
        var tier2 = player.Gold > 2000 && player.Lumber < 1500;
        var canBuyWood = !locked && (tier1 || tier2);
        var activeRule = (tier1, tier2) switch
        {
            (true, true) => "两档同时满足（各按兑换前资源独立判断）",
            (true, false) => "仅档 1 满足：250金 → 500木",
            (false, true) => "仅档 2 满足：750金 → 1500木",
            _ => "当前不满足任一兑换阈值",
        };
        var rows = new List<HudRow>
        {
            new("当前资源", $"金 {player.Gold} · 木 {player.Lumber}"),
            new("本次命中", activeRule),
            new("状态", locked ? LockedStatus(paused) : canBuyWood ? "可兑换（点击执行）" : "条件未满足"),
        };
        var sections = new List<HudSection>
        {
            new("兑换档位与齐发规则", MechanismTextLogic.WoodPurchaseRuleSummary()),
        };
        return new HoverHudContent(
            "金币购木", MechanismTextLogic.WoodPurchaseSubtitle(tier1, tier2), "木", UiPalette.Green,
            rows, sections,
            "仅手动点击兑换，不会自动扣款；两档都满足时一次点击两档同时成交。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("icon_lumber", 40));
    }

    private static HoverHudContent BuildFoodTool(GameData data, BattleSimulation sim, bool locked, bool paused)
    {
        var player = sim.Player;
        var legendaryFood = sim.PlayerSlice.ProductionRules?.LegendaryFoodCost ?? 1;
        var maxAlive = sim.GetMaxAliveUnits(FactionId.Player);
        var alive = sim.GetAliveUnitCount(FactionId.Player);
        var legendaryNames = string.Join(
            "、",
            sim.PlayerSlice.Buildings
                .Select(id => data.GetBuilding(id))
                .Where(building => building.IsLegendary)
                .Select(building => ZhHans.Simplify(building.Name)));
        sim.CanPlayerBuyFoodIncrease(out var purchaseStatus);
        var rows = new List<HudRow>
        {
            new("传说食物配额", $"{player.FoodUsed}/{player.FoodCap}（传说建筑每座占 {legendaryFood} 配额）"),
            new("兵口（另一套）", $"存活 {alive}/{maxAlive}：顶栏显示的人口上限，与食物配额互不影响"),
            new("已购扩容次数", $"{player.FoodPurchases}/{BattleSimulation.FoodPurchaseLimit}"),
            new("扩容价格", $"{BattleSimulation.FoodPurchaseCost} 金 → 传说配额 +1"),
            new("状态", locked ? LockedStatus(paused) : purchaseStatus),
        };
        var sections = new List<HudSection>
        {
            new("传说建筑", $"每局最多购买 {BattleSimulation.FoodPurchaseLimit} 次配额；{legendaryNames} 各占 {legendaryFood} 食物。"),
            new("别和兵口混淆", MechanismTextLogic.FoodToolQuotaSectionText()),
        };
        return new HoverHudContent(
            "食物补给", MechanismTextLogic.FoodToolSubtitle(player.FoodUsed, player.FoodCap, BattleSimulation.FoodPurchaseCost), "食", UiPalette.Accent,
            rows, sections,
            "食物 = 传说建筑配额（非兵口）；购买后立即生效、不占地图建筑格。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("icon_population", 40));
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
            "对局结束后可在结算面板选择再来一局或返回主菜单。",
            ToolHudWidth,
            Icon: PixelArtLibrary.GetUiIconThumb("icon_restart", 40));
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
        "h00H" or "h020" or "h022" => "鱼人小屋线",
        "h00J" or "h02X" or "h05F" => "沼泽塘线",
        "h01B" or "h02W" => "龙龟池线",
        "h00F" or "h032" => "产卵场线",
        "h01Z" => "娜迦之泉",
        "h01Y" => "翼蛇庙",
        "h00G" => "珊瑚雕像",
        "h00I" => "古代金字塔",
        "h00N" => "潮汐卫士",
        "h00M" => "塞壬神谕",
        "h01I" => "小恶魔线",
        "h026" => "小恶魔分叉线",
        "h02T" => "小恶魔分叉线",
        "h01D" => "混沌堡垒线",
        "h03G" => "混沌堡垒线",
        "h01X" => "混沌堡垒线",
        "h01C" => "贪婪祭坛线",
        "h01P" => "贪婪祭坛线",
        "h009" => "地狱犬祭坛线",
        "h02V" => "地狱犬祭坛线",
        "h025" => "红龙巢穴",
        "h05I" => "恶魔之地",
        "h007" => "魔门",
        "h01M" => "噩梦方尖碑",
        "h01F" => "火山",
        "h01E" => "毁灭之塔",
        "h01K" => "亡灵巫师线",
        "h04B" => "亡灵巫师线",
        "h055" => "亡灵巫师线",
        "h01N" => "吸血鬼线",
        "h054" => "吸血鬼线",
        "h02C" => "吸血鬼线",
        "h01R" => "僵尸线",
        "h04Z" => "僵尸线",
        "h03M" => "僵尸线",
        "h01T" => "屠宰场",
        "h01L" => "闹鬼矿坑",
        "h01S" => "龙之墓",
        "h01O" => "地狱之塔",
        "h056" => "骷髅神殿",
        "h00A" => "死亡坑",
        "h01Q" => "腐朽之城",
        "h04V" => "堕落古树线",
        "h04W" => "堕落古树线",
        "h09Y" => "堕落古树线",
        "h04Q" => "地狱之门线",
        "h04P" => "地狱之门线",
        "h01W" => "地狱之门线",
        "h04O" => "虚空影龙线",
        "h04M" => "虚空影龙线",
        "h04L" => "虚空行者线",
        "h04N" => "虚空行者线",
        "h04S" => "地狱犬神殿",
        "h04U" => "恶魔雕像",
        "n01J" => "虚空神木",
        "h04K" => "痛苦之井",
        "h04R" => "遗忘触手",
        "h04T" => "腐败之眼",
        _ => "功能建筑",
    };

    /// <summary>87.4.3 upgrade row: 「升级 → A 或 B」 (branches joined with 或).</summary>
    private static string UpgradeTargetsLine(GameData data, SliceConfig slice, string buildingId)
    {
        var nextIds = slice.Buildings
            .Where(id => data.GetBuilding(id).PreviousBuildingId == buildingId)
            .ToList();
        if (nextIds.Count == 0)
        {
            return "无后续升级";
        }

        var names = nextIds.Select(id => ZhHans.Simplify(data.GetBuilding(id).Name));
        return "升级 → " + string.Join(" 或 ", names);
    }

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

    private static string MechanismFor(string buildingId, ProductionRules? rules = null) => buildingId switch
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
        "h008" => "完工后自动协防桥头与城郊。每约1.5秒对横向1150距离内至多3个敌人造成混乱伤害。",
        "h010" => MechanismTextLogic.HornMechanism(rules?.HornAttackSpeedBonus ?? 0.33, rules?.HornMoveSpeedBonus ?? 0.15),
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
        "h09T" => "功能建筑（不产兵）：385 范围友方建筑 +4 护甲、+0.15 回蓝，守护塔与远程火炮伤害 +20%；范围内新出兵 +100 生命、+2 护甲、+25% 伤害；每 4 秒 50% 概率驱散 252 范围内己方单位负面状态。",
        "h069" => "功能建筑（不产兵，需科技3级）：385 范围友方建筑 +6 护甲、+0.25 回蓝；新出兵 +300 生命、+3 护甲、+35% 伤害、+15% 攻速；300 范围建筑每秒回复 5 生命；每 2 秒 50% 概率驱散 252 范围内己方单位负面；每 60 秒开启持续 120 秒的维修技术员（400 范围建筑与单位每秒回复 2 生命）。",
        "h06J" => "功能建筑（不产兵）：每 7 秒为一名无盾友军附加蓝盾（+2 护甲，抵挡 1 次守护塔射击、远程火炮或核弹伤害），全员有盾时不空放不进冷却。可升级为红盾发电机。",
        "h05R" => "由蓝盾发电机升级。每 7 秒为未持红盾友军附加红盾（+4 护甲，抵挡 2 次守护塔射击、远程火炮或核弹伤害；首次受击 +200 当前生命、+100 法力并提升 100 生命上限，随后降为蓝盾）。",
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
        "h047" => MechanismTextLogic.NorthMechanismFor(buildingId, rules?.NorthRules) ?? string.Empty,
        "h048" => MechanismTextLogic.NorthMechanismFor(buildingId, rules?.NorthRules) ?? string.Empty,
        "h03L" => MechanismTextLogic.NorthMechanismFor(buildingId, rules?.NorthRules) ?? string.Empty,
        "h03O" => MechanismTextLogic.NorthMechanismFor(buildingId, rules?.NorthRules) ?? string.Empty,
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
        "h059" => MechanismTextLogic.GraceTempleMechanism(rules?.ElfRules?.GraceAura, rules?.MaxAliveUnits ?? 16),
        "h00Z" => "功能建筑（不产兵，需科技 2 级）：每 12 秒将一个随机敌方单位变羊 45 秒；羊化期间不能移动、攻击或施法，仍可被攻击。",
        "h005" => "功能建筑（不产兵，需科技 2 级）：每 3.5 秒向一个随机敌方单位发射光束，造成 160 点法术伤害。",
        "h00H" => "建成后每 10 秒一次训练 2 只鱼人（双出）：近战普通攻击，10% 暴击。可升级为鱼人营地。",
        "h020" => "由鱼人小屋升级（需科技 1 级）：每 13 秒一次训练 2 只鱼人战士（诱捕、重击、15% 暴击、10% 闪避）。可继续升级为鱼人要塞。",
        "h022" => "由鱼人营地升级（需科技 3 级），传说建筑占 1 食物：基础每 22 秒一次训练 2 只鱼人泰坦（科技限制开启时木耗降低且周期缩短至 15 秒）。泰坦带天罗地网、30% 暴击、30% 重击、30% 闪避、扩散、法力反馈与法术减伤。",
        "h00J" => "建成后每 10 秒产出 1 只毒蜥蜴：远程普通攻击（可攻击空中与地面），毒素降低攻击速度并持续伤害。可二选一升级为沼泽潭或勒奈喷泉（分支互斥）。",
        "h02X" => "由沼泽塘升级：每 13 秒产出 1 只赤蛇，核心输出为攻击触发的锥形音浪法术伤害，并带法力护盾吸收伤害。",
        "h05F" => "由沼泽塘升级（需科技 3 级），传说建筑占 1 食物：基础每 24 秒产出 1 只远古九头蛇（科技限制开启时木耗降低且周期缩短至 15 秒）。远古九头蛇等级 6、混乱溅射、强力攻速毒素、死亡分裂为 2 只九头蛇；建筑自身每秒回复 4 生命。",
        "h01B" => "需科技 1 级：每 11 秒产出 1 只龙龟（550 射程攻城攻击、硬壳只承受 80% 伤害、15% 重击）。可升级为海龟神殿。",
        "h02W" => "由龙龟池升级（需科技 1 级）：每 13 秒产出 1 只深海巨龟（硬壳承受 70% 伤害并加 2 护甲、海波石眩晕、20% 重击）。",
        "h00F" => "需科技 1 级：每 10 秒产出 1 名娜迦守护者（近战穿刺前排、35% 扩散攻击）。可升级为皇家产卵场。",
        "h032" => "由产卵场升级（需科技 3 级）：每 13 秒产出 1 名娜迦皇家卫队（1100 生命、9 护甲、10% 暴击、50% 扩散攻击）。",
        "h01Z" => "需科技 2 级：每 12 秒产出 1 名娜迦皇后（375 射程混乱攻击，自动净化减速敌人并召唤限时龙虾助战）。",
        "h01Y" => "需科技 1 级：每 10 秒产出 1 只翼蛇（飞行单位、420 射程魔法攻击，一次弹跳最多 3 个目标、每跳衰减 30%）。",
        "h00G" => MechanismTextLogic.CoralStatueMechanism(rules?.NagaRules?.CoralStatue),
        "h00I" => "功能建筑（不产兵，需科技 2 级）：每 7 秒在随机敌方地面位置引发地震，对落点周围 375 范围内敌方地面单位造成 40 点法术伤害，并使其移速与攻速降低 50%，持续 10 秒（仅作用地面单位）。",
        "h00N" => "功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：每 15 秒向随机敌方位置喷出海啸巨浪，对落点周围 200 范围内敌方地面单位造成 270 点法术伤害（不影响空中单位）。",
        "h00M" => "功能建筑（不产兵，需科技 2 级）：每 18 秒随机锁定一名敌方单位（含空中单位）尝试永久夺取控制权。目标等级高于 5 级、拥有法术免疫标签、属于特定抗性单位（如掠夺者钢弹有 60% 概率抵抗）或我方存活单位名额已满时本轮失败；无论成败都消耗 18 秒冷却。",
        "h01I" => "无需科技前置：每 10 秒产出 1 只小惡魔。近战小恶魔群，升级后二选一：恶魔猎人（诱捕空中）或异型变异体（寄生敌军）。",
        "h026" => "需科技 2 级：每 13 秒产出 1 只惡魔獵人。恶魔猎人带诱捕（限制空中单位机动）与诅咒攻击（令敌方普攻概率落空）。",
        "h02T" => "需科技 2 级：每 13 秒产出 1 只異型變異體。异型变异体以寄生诅咒附身敌方，宿主死亡时孵化变异体助战。",
        "h01D" => "无需科技前置：每 11 秒产出 1 只混沌戰士。混沌战士带分裂攻击，适合正面推进。可升级为混沌大堡垒。",
        "h03G" => "需科技 2 级：每 14 秒产出 1 只混沌冠軍。混沌冠军带分裂攻击与伤害增幅光环，可继续升级为传说混沌至尊堡垒。",
        "h01X" => "需科技 3 级，传说建筑占 1 食物：每 22 秒产出 1 只混沌至尊。混沌至尊兼具分裂、重击与暴击，至尊咆哮强化周围友军武器伤害与护甲。",
        "h01C" => "需科技 1 级：每 11 秒产出 1 只魅魔。远程魔法魅魔，诅咒令敌攻击落空。可升级为幻惑深渊。",
        "h01P" => "需科技 3 级，传说建筑占 1 食物：每 18 秒产出 1 只幻惑女帝。幻惑女帝带痛苦献祭灼烧周围敌军，兼吸血与范围减速光环。",
        "h009" => "需科技 3 级：每 13 秒产出 1 只混沌地獄犬。穿刺地狱犬近战突袭。可升级为混沌狂人祭坛。",
        "h02V" => "需科技 3 级：每 15 秒产出 1 只混沌狂人。混沌狂人强化中排持续作战与压制。",
        "h025" => "需科技 1 级：每 13 秒产出 1 只紅焱之龍。飞行红焱之龙，空中魔法压制与溅射输出，克制地面近战海。",
        "h05I" => "需科技 2 级：每 13 秒产出 1 只惡魔666。每周期仅出一只恶魔六六六，出生时随机变为六种护甲类型之一并继承分裂、重击、暴击、闪避与链电被动。",
        "h007" => "需科技 3 级：每 14 秒产出 1 只炎魔領主。炎魔领主高级攻坚兵，带分裂与献祭灼烧光环，攻坚火力强。",
        "h01M" => "功能建筑（不产兵，需科技 2 级）：每 20 秒对随机敌方单位种下噩梦寄生，持续造成伤害；宿主死亡时孵化一只神性护甲的噩梦召唤物（带大范围献祭灼烧光环），占用场上人口名额。",
        "h01F" => "功能建筑（不产兵，需科技 3 级）：每 12 秒在敌方区域引发火山喷发，大范围内持续灼烧并对敌方建筑造成部分伤害。",
        "h01E" => "传说功能建筑（不产兵，占 1 食物，需科技 3 级）：每 50 秒发动地狱之拳，随机点名敌方非主堡非传说建筑尝试直接摧毁（多次重抽避开豁免建筑，全豁免则本轮空转），该即死摧毁不发放建筑赏金。",
        "h01K" => "无需科技前置：每 10 秒产出 1 只不死族巫师。不死族巫师施放复活（低阶骷髅池），需防被近身切后排。",
        "h04B" => "需科技 2 级：每 13 秒产出 1 只暗黑術士。暗黑术士复活池扩大并附带远程压制能力。",
        "h055" => "需科技 3 级，传说建筑占 1 食物：每 23 秒产出 1 只巫妖王。巫妖王复活产出带攻击与护甲加成的强力骷髅群，并有吸魂与死亡凋零被动。",
        "h01N" => "需科技 1 级：每 10 秒产出 1 只吸血鬼。吸血鬼近战吸血，击杀符合条件敌人时转化并留下吸血鬼血脉。",
        "h054" => "需科技 1 级：每 13 秒产出 1 只吸血鬼武士。吸血鬼武士带血咒（持续灼烧法术）与更强吸血续航。",
        "h02C" => "需科技 3 级，传说建筑占 1 食物：每 23 秒产出 1 只德古拉。德古拉带流血减益光环、多重血咒与高倍自身吸血，输出与回复兼备。",
        "h01R" => "无需科技前置：每 10 秒产出 1 只僵尸。低价僵尸前排炮灰，腐烂光环灼烧周围敌军，配合复活滚雪球。",
        "h04Z" => "需科技 1 级：每 12 秒产出 1 只窒息殭屍。窒息僵尸强化腐烂灼烧与毒素攻击，近战消耗能力更强。",
        "h03M" => "需科技 3 级：每 16 秒产出 1 只瘟疫攜帶者。瘟疫携带者释放疾病云雾持续感染周围敌军，并附带腐烂光环与毒击。",
        "h01T" => "需科技 2 级：每 11 秒产出 1 只血肉傀儡。血肉傀儡高血量攻城前排，承受伤害保护后排施法兵种。",
        "h01L" => "需科技 2 级：每 10 秒产出 1 只女妖。女妖减速自动施法大幅削减敌方移速与攻速，保护己方输出。",
        "h01S" => "需科技 3 级：每 12 秒产出 1 只冰霜巨龍。冰霜巨龙溅射龙息兼顾对空对地压制。",
        "h01O" => "需科技 1 级：每 10 秒产出 1 只地獄射手。地狱射手远程穿刺兼带毒，击杀敌人回复自身生命。",
        "h056" => MechanismTextLogic.SkullTempleMechanism(rules?.UndeadRules?.SkullTemple, rules?.MaxAliveUnits ?? 16),
        "h00A" => "功能建筑（不产兵，需科技 2 级）：初始延迟后定期随机点名一名敌方单位降下巨额即死伤害（无视护甲与法抗）；带免疫标记的单位免疫，特定高抗目标有概率抵抗，不点名出生保护或相移中的单位。",
        "h01Q" => MechanismTextLogic.DecayCityMechanism(rules?.UndeadRules?.DecayCity),
        "h04V" => "无需科技前置：每 10 秒产出 1 只墮落樹民。堕落树民近战残废攻击（削弱敌方武器伤害），升级线根建筑。",
        "h04W" => "需科技 1 级：每 13 秒产出 1 只墮落樹人。堕落树人自带分裂攻击与重击残废，兼顾群伤与控制削弱。",
        "h09Y" => "需科技 3 级，传说建筑占 1 食物：每 22 秒产出 1 只墮落殲滅者。堕落歼灭者四向地刺造成范围法术伤害与眩晕，并带残废与暴击。",
        "h04Q" => "需科技 2 级：每 10 秒产出 1 只地獄火戰車。地狱火战车攻城溅射输出，升级线通往强力地狱火坦克。",
        "h04P" => "需科技 3 级：每 13 秒产出 1 只地獄火坦克。地狱火坦克强化生存与火力，继续升级产出传说紫焱地狱火。",
        "h01W" => "需科技 3 级，传说建筑占 1 食物：每 22 秒产出 1 只紫焱地獄火。紫焱地狱火高伤溅射与灼烧，中排攻城核心。",
        "h04O" => "需科技 1 级：每 10 秒产出 1 只虛空影龍。虚空影龙魔法飞行单位，毁灭之球攻击附加伤害与三圈溅射（需耗蓝）。",
        "h04M" => "需科技 2 级：每 13 秒产出 1 只暗影飛龍。暗影飞龙强化毁灭之球，更高加成与更广溅射伤害。",
        "h04L" => "无需科技前置：每 10 秒产出 1 只虛空行者。虚空行者带法术盗取（驱散敌方正面增益并转化）与吸血续航。",
        "h04N" => "需科技 2 级：每 13 秒产出 1 只虛空守護者。虚空守护者强化法术盗取范围与生存，兼顾前线抗伤。",
        "h04S" => "需科技 1 级：每 10 秒产出 1 只地獄犬。地狱犬提供周围友方攻速光环，独立产兵根无需前置链。",
        "h04U" => "需科技 3 级：每 13 秒产出 1 只暗影領主。暗影领主高爆发混战攻击与吸血续航，独立魔武攻坚根。",
        "n01J" => "需科技 1 级：每 11 秒产出 1 只虛空大法師。虚空大法师普攻燃灰叠加灼烧，目标死亡时触发内外圈双圈法术爆炸。",
        "h04K" => MechanismTextLogic.WellOfPainMechanism(rules?.FallenRules?.WellOfPain.CooldownSeconds ?? 4.0, rules?.FallenRules?.WellOfPain.Damage ?? 200.0),
        "h04R" => "功能建筑（不产兵）：初始冷却 12 秒，之后定期随机锁定一名敌方地面单位，在其周围圆环召唤 6 只深渊触手（近战暴击）围困并攻击敌人，触手存活 6 秒后自动消失且不给击杀赏金。" + MechanismTextLogic.TentaclePrisonCapNote(rules?.MaxAliveUnits ?? 16),
        "h04T" => "传说功能建筑（不产兵，占 1 食物）：初始冷却 50 秒，之后每 50 秒释放腐败之眼，使全图敌方非免疫单位护甲降低 12 点，持续 20 秒；多座腐败之眼效果不叠加。",
        "h012" => MechanismTextLogic.TreasuryVaultMechanism(),
        "h06K" => MechanismTextLogic.NuclearLauncherMechanism(),
        _ => string.Empty,
    };

    private static string UnitStatsLine(UnitDefinition unit)
    {
        var flying = unit.IsFlying ? " · 飞行" : string.Empty;
        var speed = unit.MoveSpeed * (unit.Abilities.Defense?.MoveSpeedFactor ?? 1.0);
        return $"属性：HP {unit.MaxHp} · 护甲 {unit.Armor}（{ArmorLabel(unit.ArmorType)}） · 移速 {speed:0}{flying}";
    }

    private static string DescribeAttackTargets(UnitDefinition unit, AttackProfile attack)
    {
        var canAir = CombatTargeting.CanUnitTarget(unit, attack, "air");
        var canGround = CombatTargeting.CanUnitTarget(unit, attack, "ground");
        if (canAir && canGround) return "空地兼顾";
        if (canAir) return "专职防空";
        if (canGround) return "仅对地";
        return "仅攻城";
    }

    private static string DescribeUnitTargets(UnitDefinition unit)
    {
        var canAir = CombatTargeting.FirstAttackAgainstType(unit, "air") is not null;
        var canGround = CombatTargeting.FirstAttackAgainstType(unit, "ground") is not null;
        if (canAir && canGround) return "空地兼顾";
        if (canAir) return "专职防空";
        return "仅对地";
    }

    private static string UnitAttackLine(UnitDefinition unit)
    {
        if (unit.Attacks.Count == 0)
        {
            return "攻击：无普攻";
        }

        if (unit.Attacks.Count == 1)
        {
            var attack = unit.PrimaryAttack;
            var average = attack.Dice * (attack.Sides + 1) / 2.0 + attack.Plus;
            var dps = average / attack.CooldownSeconds;
            var range = attack.Range <= 150 ? $"近战 {attack.Range:0}" : $"{attack.Range:0}";
            var targets = DescribeAttackTargets(unit, attack);
            return $"攻击：{AttackLabel(attack.Type)} · 射程 {range} · {targets} · 平均 {average:0.#} / {attack.CooldownSeconds:0.##} 秒（约 {dps:0.#} DPS）";
        }

        var parts = new List<string>(unit.Attacks.Count);
        for (var i = 0; i < unit.Attacks.Count; i++)
        {
            var atk = unit.Attacks[i];
            var avg = atk.Dice * (atk.Sides + 1) / 2.0 + atk.Plus;
            var range = atk.Range <= 150 ? $"近战 {atk.Range:0}" : $"{atk.Range:0}";
            var tag = DescribeAttackTargets(unit, atk);
            parts.Add($"{tag} {AttackLabel(atk.Type)} {avg:0.#}/{atk.CooldownSeconds:0.##}s（射程 {range}）");
        }

        return $"双武器（{DescribeUnitTargets(unit)}）：{string.Join(" ｜ ", parts)}";
    }

    internal static string UnitSkillsLine(UnitDefinition unit)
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
            "n003" => "每次产兵一次训练 2 只（鱼人双出）；10% 几率暴击 ×2；近战普通攻击，每秒回复 3 生命。",
            "n00I" => "每次产兵一次训练 2 只；15% 暴击 ×2、15% 重击（+25 伤害、眩晕 2 秒）、10% 闪避；自动诱捕：800 范围将敌方空中单位网到地面 6 秒（冷却 6 秒）。",
            "n00K" => "传说；每次产兵一次训练 2 只；30% 暴击 ×2、30% 重击（+50 伤害、眩晕 2 秒）、30% 闪避；扩散攻击：前方 200 范围 30% 伤害；自动诱捕：网住敌方空中单位 12 秒（冷却 6 秒、800 射程）；反馈：命中烧毁最多 80 法力并造成 2 倍烧毁值的法术伤害；所受法术伤害 ×0.3。",
            "n004" => "毒素攻击：命中使目标中毒，每秒受 12 点毒素伤害并降低攻击速度 36%，持续 4 秒（移速不变；仅对有机地面/空中单位生效）。",
            "n02Y" => "音浪：每次攻击触发（独立冷却为 0），向前方 450 距离锥形区域（起始宽 175、末端宽 300）造成 70 点法术伤害；法力护盾：附近有敌人时自动开启（耗 25 蓝、冷却 10 秒），每点法力抵挡 2 点伤害直至法力耗尽；普攻本身伤害极低（约 1–2 点），主要靠音浪输出。",
            "n01P" => "传说；混乱溅射攻击（全额 10／半额 125／四分之一 250）；毒素攻击：每秒 24 点毒素伤害并降低攻击速度 72%，持续 4 秒；每秒回复 15 生命；死亡时分裂出 2 只九头蛇（分裂体再死亡各分裂为 2 只小九头蛇，共三代）。",
            "n007" => "15% 重击（+30 伤害、眩晕 2 秒）；硬壳：每次受击只承受 80% 伤害；550 射程攻城攻击（可对空对地）。",
            "n02X" => "硬壳：每次受击只承受 70% 伤害且护甲 +2；海波石：攻击时触发（独立冷却 8 秒），对目标造成 100 点法术伤害并眩晕 2 秒（英雄 1 秒）；20% 重击（+40 伤害、眩晕 2 秒）。",
            "n002" => "扩散攻击：对前方 230 范围敌人造成 35% 伤害；近战穿刺前排（重甲 6）。",
            "n00X" => "10% 几率暴击 ×2；扩散攻击：对前方 260 范围敌人造成 50% 伤害。",
            "n00S" => "净化：耗 20 蓝、冷却 6 秒、800 射程，清除敌方目标正面增益并使其移速与攻速降低 50%，持续 8 秒（英雄 3 秒）；召唤龙虾：耗 70 蓝、冷却 60 秒，召唤 2 只限时龙虾作战 45 秒。",
            "n00H" => "飞行；弹射攻击：一次攻击最多 3 个目标，每跳伤害衰减 30%（420 射程魔法攻击）。",
            "n00W" => "由娜迦皇后召唤的龙虾，存活 45 秒后自动消失（到期不触发赏金与死亡被动）；近战普通攻击；硬化皮肤：50% 概率每次受击减免 35 点伤害（最低承受 5 点）；10% 几率暴击 ×3。",
            "n01Q" => "由远古九头蛇分裂产生的九头蛇（限时分裂链第二代）；混乱溅射攻击（全额 10／半额 75／四分之一 150）、毒素减速攻速；死亡时继续分裂为 2 只小九头蛇。",
            "n01R" => "分裂链第三代小九头蛇（最終形态，不再分裂）；混乱溅射攻击、毒素攻击（每秒 12 点、攻速降低 36%）。",
            "n00A" => "小恶魔近战群，数量压制；生命值偏低，怕范围法术。",
            "z000" => "诱捕（冷却 6 秒，射程 600）：限制空中敌人机动；诅咒攻击使目标普攻概率落空。",
            "z001" => "寄生（冷却 12 秒，蓝耗 50）：诅咒附身敌人，宿主死亡后孵化一只变异体助战。",
            "n009" => "分裂攻击（半径 175，25% 伤害）：对主目标周围地面敌人造成顺劈伤害。",
            "n00Z" => "分裂攻击（半径 200，35%）；混沌增幅光环：600 范围内友军武器伤害提高 15%（近战远程均生效，多源取最大）。",
            "n011" => "分裂攻击（半径 225，60%）+ 重击眩晕 + 10%×6 倍暴击；至尊咆哮：冷却 25 秒，525 半径内友军武器伤害提高 60%、护甲提高 5 点，持续 15 秒。",
            "n008" => "魔法远程攻击；诅咒：概率令敌方单位普通攻击未命中。",
            "n02D" => "混乱近战；献祭光环灼烧周围敌人，并带吸血与减速光环。",
            "n029" => "穿刺地狱犬（40% 分裂攻击，半径 225），机动近战输出。",
            "n02W" => "混沌狂人（40% 分裂与强化被动），持续作战能力突出。",
            "n001" => "飞行单位；混乱攻击与溅射压制地面目标。",
            "n02F" => "出生时随机替换为六种护甲类型之一（神圣、英雄、无甲、轻甲、中甲、重甲），保留链电、重击、高倍暴击、闪避与硬皮被动；不触发鱼人双出。",
            "n000" => "混乱高伤近战 + 献祭灼烧光环（半径 350，每秒 66 点伤害）+ 建筑增伤被动，正面推线核心。",
            "u005" => "亡灵巫师：复活（冷却 45 秒，蓝耗 75）消耗尸体召唤低阶骷髅（骨骼战士、射手、法师），召唤物为永久单位。",
            "u009" => "暗黑术士：强化复活（冷却 30 秒，蓝耗 75）可从更高级骷髅池召唤，并附带远程蜂群法术。",
            "u00D" => "巫妖王：高阶复活（冷却 18 秒，蓝耗 140）一次召唤 4 只附加 20 攻与 5 甲的高阶骷髅（永久存活）；普攻概率触发吸魂（巨额伤害并回复自身）或死亡凋零（范围按最大生命百分比持续掉血）。",
            "h01U" => "吸血鬼：吸血回复；击杀非不死非机械敌人时按链转化并留下吸血鬼血脉，附带血咒持续伤害。",
            "h05H" => "吸血鬼武士：吸血续航，血咒造成初始法术伤害与持续灼烧；击杀敌人可进阶转化。",
            "h02A" => "德古拉：高倍吸血与友方吸血光环，流血光环使周围敌军持续流失生命，血咒三发齐射；击杀可转化高阶血族。",
            "n00B" => "僵尸炮灰；腐烂光环每秒灼烧周围敌人。",
            "n01K" => "窒息僵尸：毒素攻击减速 + 腐烂光环灼烧周围敌军。",
            "u007" => "瘟疫携带者：疾病云雾持续感染周围敌人（重复感染刷新持续时间）+ 腐烂光环 + 毒击。",
            "n00E" => "血肉傀儡：高血量攻城近战前排，吸纳敌方火力。",
            "u001" => "女妖：自动施放减速（射程 800，耗蓝 25，冷却 10 秒），使目标移速与攻速各降低 30%，持续 35 秒。",
            "u000" => "冰霜巨龙：空军飞行单位，溅射龙息兼顾对空对地。",
            "u00H" => "地狱射手：15% 闪避，烈焰箭带毒持续伤害；击杀敌方单位回复自身 15% 生命。",
            "n01I" => "堕落树民：残废攻击使目标武器伤害降低 27%，持续 5 秒。",
            "n01H" => "堕落树人：分裂攻击 + 暴击 + 残废（攻击使目标武器伤害降低 55%，持续 10 秒）。",
            "n027" => "堕落歼灭者：分裂 + 暴击 + 强力残废 + 四向地刺（耗蓝 40、冷却 12 秒、射程 400，范围法术伤害并眩晕）。",
            "n01F" => "地狱火战车：攻城溅射远程火力。",
            "n01E" => "地狱火坦克：强化防御与攻城溅射的持续火力单位。",
            "n02E" => "紫焱地狱火：传说重型地狱火，高伤溅射与灼热压制。",
            "n01D" => "虚空影龙：毁灭之球（每次攻击耗 20 蓝触发）主目标附加伤害并三圈溅射（半额 50%、四分之一 25%）。",
            "n01B" => "暗影飞龙：毁灭之球附加 25 点伤害，三圈溅射半额 66%、四分之一 33%，耗蓝 20。",
            "n019" => "虚空行者：法术盗取（冷却 4 秒，耗蓝 40，射程 600）驱散敌方正面增益并转化，兼具吸血续航。",
            "n01A" => "虚空守护者：强化法术盗取（冷却 3 秒，耗蓝 40，射程 800）与高生存近战输出。",
            "n01G" => "地狱犬：攻速光环使 900 范围内友方单位攻速提高 18%。",
            "h04I" => "暗影领主：高面板混乱近战，吸血续航，前排攻坚。",
            "n02C" => "虚空大法师：燃灰之击——普攻叠加灼烧，带燃灰目标死亡时触发内外圈双圈法术爆炸；敌方护甲削弱光环（半径 650，减 4 点护甲）。",
            "n01C" => "深渊触手（遗忘触手召唤，限时 6 秒）：原地驻防近战攻击，20% 概率造成 2 倍暴击。",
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

    /// <summary>Hover card for any living unit on the battlefield (ally or enemy).</summary>
    public static HoverHudContent BuildWorldUnit(BattleSimulation sim, UnitState unit, Func<int, string>? hotkeyLabelForAction = null)
    {
        var isPlayer = unit.Owner == FactionId.Player;
        var def = unit.Definition;
        var tier = sim.GetEffectiveTechTier(unit);
        var tierLabel = tier switch
        {
            0 => "基础",
            1 => "1 级",
            2 => "2 级",
            _ => "3 级",
        };
        var accent = isPlayer ? UiPalette.Blue : UiPalette.Red;
        var rows = new List<HudRow>
        {
            new("阵营 / 档位", $"{(isPlayer ? "我方" : "敌方")} · {tierLabel}{(def.IsLegendary ? " · 传奇" : string.Empty)} · {(def.IsFlying ? "空中单位" : "地面单位")}"),
            new("生命", $"{Math.Ceiling(unit.Hp):0} / {Math.Ceiling(unit.MaxHp):0} · 目标 {DescribeUnitTargets(def)}"),
        };
        if (unit.MaxMana > 0)
        {
            rows.Add(new("法力", $"{Math.Floor(unit.Mana):0} / {Math.Floor(unit.MaxMana):0}"));
        }

        if (def.Attacks.Count == 1)
        {
            var atk = def.Attacks[0];
            var minDmg = atk.Plus + atk.Dice;
            var maxDmg = atk.Plus + atk.Dice * atk.Sides;
            var dmgText = minDmg == maxDmg ? $"{minDmg}" : $"{minDmg}-{maxDmg}";
            rows.Add(new("攻击", $"{AttackLabel(atk.Type)} {dmgText} · {atk.CooldownSeconds:0.##}s · 射程 {atk.Range:0} · {DescribeAttackTargets(def, atk)}"));
        }
        else if (def.Attacks.Count > 1)
        {
            for (var i = 0; i < def.Attacks.Count; i++)
            {
                var atk = def.Attacks[i];
                var minDmg = atk.Plus + atk.Dice;
                var maxDmg = atk.Plus + atk.Dice * atk.Sides;
                var dmgText = minDmg == maxDmg ? $"{minDmg}" : $"{minDmg}-{maxDmg}";
                var label = i == 0 ? "主武器" : "副武器";
                rows.Add(new(label, $"{DescribeAttackTargets(def, atk)} · {AttackLabel(atk.Type)} {dmgText} · {atk.CooldownSeconds:0.##}s · 射程 {atk.Range:0}"));
            }
        }

        rows.Add(new("护甲 / 移速", $"{ArmorLabel(def.ArmorType)} {def.Armor:0.#} · 移速 {def.MoveSpeed:0}"));

        // Structured runtime buff/debuff icon chips (aggregates all 37+ active statuses).
        var statusChips = new List<HudStatusChip>();
        if (unit.IsSpawnProtected)
        {
            statusChips.Add(new("status_shield_blue", "出生保护", true));
        }

        foreach (var badge in sim.GetActiveStatusBadges(unit))
        {
            var detail = badge.RemainingSeconds >= 0.5f
                ? $"{badge.RemainingSeconds:0.#}s"
                : badge.Stacks > 1
                    ? $"×{badge.Stacks}"
                    : null;
            statusChips.Add(new(badge.IconKey, badge.Name, badge.IsPositive, detail));
        }

        var skillItems = BuildUnitSkillItems(def);
        var sections = new List<HudSection>();
        if (isPlayer)
        {
            rows.Add(new HudRow("对敌判断", string.Join("\n", CounterAdviceLogic.BuildOwnFieldUnitLines(sim, unit))));
        }
        else
        {
            var enemyLines = CounterAdviceLogic.BuildEnemyCounterLines(sim, unit, hotkeyLabelForAction ?? (_ => string.Empty));
            var detail = enemyLines.Count > 1 ? enemyLines.Skip(1).ToList() : enemyLines;
            rows.Add(new HudRow("克制建议", string.Join("\n", detail), Color.FromHtml("#ffe3a1")));
        }

        var unitName = ZhHans.Simplify(def.Name);
        var badgeText = unitName.Length > 0 ? unitName[..1] : "兵";
        return new HoverHudContent(
            unitName,
            isPlayer ? "我方在场单位" : "敌方在场单位",
            badgeText,
            accent,
            rows,
            sections,
            "悬停场上其他单位或建筑可随时查看情报。",
            440f,
            Icon: PixelArtLibrary.GetUnitThumb(def.Id, 40),
            Portrait: PortraitLibrary.GetFull(def.Id, 118, false),
            StatusChips: statusChips.Count > 0 ? statusChips : null,
            SkillItems: skillItems.Count > 0 ? skillItems : null);
    }

    internal static List<HudSkillItem> BuildUnitSkillItems(UnitDefinition def)
    {
        var raw = ZhHans.Simplify(UnitSkillsLine(def));
        var items = new List<HudSkillItem>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return items;
        }

        var clauses = raw.Split(new[] { '；', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var clause in clauses)
        {
            var trimmed = clause.Trim().TrimEnd('。');
            if (trimmed.Length == 0)
            {
                continue;
            }

            string name;
            string summary;
            var colonIdx = trimmed.IndexOf('：');
            if (colonIdx > 0 && colonIdx <= 10)
            {
                name = trimmed[..colonIdx].Trim();
                summary = trimmed[(colonIdx + 1)..].Trim();
            }
            else
            {
                name = string.Empty;
                summary = trimmed;
            }

            items.Add(new HudSkillItem(SkillIconKeyFor(trimmed), name, summary));
        }

        return items;
    }

    /// <summary>
    /// Icon key for a skill / status line. The keyword guessing only picks a
    /// semantic key; the icon itself comes from the single-meaning registry
    /// <see cref="UiIconSemantics"/> (§6.3).
    /// </summary>
    private static string SkillIconKeyFor(string text)
        => UiIconSemantics.IconKeyFor(SkillSemanticFor(text));

    /// <summary>
    /// Maps a skill / status line to a stable semantic key. Unknown lines fall
    /// back to the dedicated "skill_fallback" semantic instead of overloading
    /// the attack icon.
    /// </summary>
    private static string SkillSemanticFor(string text)
    {
        if (text.Contains("暴击") || text.Contains("致命") || text.Contains("背刺")) return "skill_crit";
        if (text.Contains("闪避") || text.Contains("回避")) return "skill_evade";
        if (text.Contains("反射") || text.Contains("反弹") || text.Contains("荆棘")) return "skill_reflect";
        if (text.Contains("眩晕") || text.Contains("重击") || text.Contains("击晕") || text.Contains("震荡")) return "skill_stun";
        if (text.Contains("冻结") || text.Contains("冰") || text.Contains("减速") || text.Contains("缓速")) return "skill_slow";
        if (text.Contains("定身") || text.Contains("缠绕") || text.Contains("诱捕") || text.Contains("网")) return "skill_root";
        if (text.Contains("毒") || text.Contains("瘟疫") || text.Contains("寄生") || text.Contains("腐朽")) return "skill_poison";
        if (text.Contains("燃") || text.Contains("灼") || text.Contains("火焰") || text.Contains("献祭")) return "skill_burn";
        if (text.Contains("破甲") || text.Contains("减甲") || text.Contains("妖火")) return "skill_armor_shred";
        if (text.Contains("虚弱") || text.Contains("诅咒") || text.Contains("嚎叫")) return "skill_weaken";
        if (text.Contains("狂暴") || text.Contains("嗜血") || text.Contains("攻速")) return "skill_berserk";
        if (text.Contains("加速") || text.Contains("移速")) return "skill_haste";
        if (text.Contains("法力盾") || text.Contains("魔盾")) return "skill_mana_shield";
        if (text.Contains("蓝盾") || text.Contains("红盾") || text.Contains("魔免") || text.Contains("法术抗性") || text.Contains("抗魔")) return "skill_shield_blue";
        if (text.Contains("护甲") || text.Contains("光环") || text.Contains("防守") || text.Contains("强韧")) return "skill_buff_armor";
        if (text.Contains("治疗") || text.Contains("回复") || text.Contains("吸血") || text.Contains("吸魂")) return "skill_lifesteal";
        if (text.Contains("隐身") || text.Contains("潜行") || text.Contains("相位")) return "skill_stealth";
        if (text.Contains("沉睡") || text.Contains("催眠")) return "skill_sleep";
        if (text.Contains("变羊")) return "skill_sheep";
        if (text.Contains("传奇") || text.Contains("传说") || text.Contains("复活") || text.Contains("召唤")) return "skill_legendary";
        if (text.Contains("心火") || text.Contains("战吼") || text.Contains("增伤")) return "skill_buff_atk";
        return "skill_fallback";
    }

    /// <summary>Hover card for any building on the battlefield (ally or enemy).</summary>
    public static HoverHudContent BuildWorldBuilding(BattleSimulation sim, BuildingState building)
    {
        var isPlayer = building.Owner == FactionId.Player;
        var def = building.Definition;
        var accent = isPlayer ? UiPalette.Blue : UiPalette.Red;
        var trainingState = sim.GetProducerTrainingState(building);
        var stateText = building.IsDestroyed
            ? "已摧毁"
            : def.SpawnUnitId is { Length: > 0 }
                ? HudMechanismText.ProducerStateText(trainingState, building, building.SpawnIntervalTicks)
                : building.IsUnderConstruction
                    ? HudMechanismText.ProducerStateText(ProducerTrainingState.UnderConstruction, building, 0)
                    : building.IsNorthFrozen
                        ? "被冻结（暂停功能触发）"
                        : "功能建筑（运行中）";

        var rows = new List<HudRow>
        {
            new("阵营 / 科技", $"{(isPlayer ? "我方" : "敌方")} · 需求科技 {def.RequiredTechLevel} 级"),
            new("生命", $"{Math.Ceiling(building.Hp):0} / {Math.Ceiling(building.MaxHp):0}"),
            new("状态", stateText),
        };
        if (building.ProductionIncomeRateContribution > 0)
        {
            rows.Add(new("收入贡献", MechanismTextLogic.IncomeContributionText(building.ProductionIncomeRateContribution, sim.PlayerSlice.IncomeIntervalSeconds)));
        }

        if (def.SpawnUnitId is null && !building.IsUnderConstruction && !building.IsDestroyed)
        {
            if (building.AttackCooldownTicksRemaining > 0)
            {
                var cdSec = building.AttackCooldownTicksRemaining * SimConstants.SecondsPerTick;
                rows.Add(new("下次触发", $"冷却中（剩余 {cdSec:0.#} 秒）"));
            }

            if (def.Id == "h010")
            {
                rows.Add(new("号角法力", MechanismTextLogic.HornManaText(building.Mana, BattleSimulation.HornMaxMana, BattleSimulation.HornManaCost)));
            }

            if (def.Id is "h09T" or "h069")
            {
                var covered = sim.CountBuildingsInPowerPlantAura(building);
                rows.Add(new("光环覆盖", covered > 0 ? $"生效中 · 当前增幅 {covered} 座相邻建筑" : "周边暂无邻格建筑（建议紧贴兵营建造）"));
            }

            var statParts = new List<string>();
            if (building.FunctionalTriggerCount > 0) statParts.Add($"触发 {building.FunctionalTriggerCount} 次");
            if (building.FunctionalTotalDamage >= 1.0) statParts.Add($"累计伤害 {building.FunctionalTotalDamage:0}");
            if (building.FunctionalTotalHealing >= 1.0) statParts.Add($"累计治疗 {building.FunctionalTotalHealing:0}");
            if (building.FunctionalUnitsAffected > 0) statParts.Add($"作用 {building.FunctionalUnitsAffected} 人次");
            if (statParts.Count > 0)
            {
                rows.Add(new("本局战绩", string.Join(" · ", statParts)));
            }
        }

        var sections = new List<HudSection>();
        if (def.SpawnUnitId is { Length: > 0 } unitId && sim.Data.Units.TryGetValue(unitId, out var spawned))
        {
            var intervalTicks = building.SpawnIntervalTicks > 0
                ? building.SpawnIntervalTicks
                : sim.GetEffectiveSpawnIntervalTicks(def, building.Owner);
            sections.Add(new(
                $"产出：{ZhHans.Simplify(spawned.Name)}",
                $"训练周期 {HudMechanismText.FormatSecondsFromTicks(intervalTicks)} 秒 · 生命 {spawned.MaxHp:0} · 移速 {spawned.MoveSpeed:0} · {UnitSkillsLine(spawned)}"));
        }
        else
        {
            var mech = ZhHans.Simplify(MechanismFor(def.Id, sim.PlayerSlice.ProductionRules));
            sections.Add(new(
                "功能建筑定位",
                string.IsNullOrWhiteSpace(mech) ? "功能建筑：持续为战线提供光环增幅、支援炮击或控场效果。" : mech));
        }

        var buildingName = ZhHans.Simplify(def.Name);
        var badge = buildingName.Length > 0 ? buildingName[..1] : "建";
        var worldBldIcon = PixelArtLibrary.GetCardBuildingTexture(def.Id, 40)
            ?? PixelArtLibrary.GetCardUnitTexture(def.Id, def.SpawnUnitId, 0, 40);
        return new HoverHudContent(
            buildingName,
            isPlayer ? "我方建筑" : "敌方建筑",
            badge,
            accent,
            rows,
            sections,
            HudShortcutLogic.WorldBuildingFooter(
                isPlayer,
                isPlayer && sim.PlayerSlice.Buildings.Any(id =>
                    string.Equals(sim.Data.GetBuilding(id).PreviousBuildingId, def.Id, StringComparison.Ordinal))),
            440f,
            Icon: worldBldIcon,
            Portrait: def.SpawnUnitId is { Length: > 0 } portraitUnitId
                ? PortraitLibrary.GetFull(portraitUnitId, 118, false)
                : null);
    }

    internal static string ArmorLabel(ArmorType armorType) => armorType switch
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

    internal static string AttackLabel(AttackType attackType) => attackType switch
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

