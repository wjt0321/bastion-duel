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
        "h010" => "号角光环",
        "h001" => "远程火炮",
        "h05G" => "神殿复制",
        _ => "建筑",
    };

    public static string CellTitle(GameData data, string buildingId, string hotkeyLabel) =>
        ZhHans.Simplify($"[{hotkeyLabel}] {data.GetBuilding(buildingId).Name}");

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
        var production = data.Slice.ProductionRules;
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
            var interval = data.Slice.IncomeIntervalSeconds;
            var contribution = incomeFactor * definition.GoldCost / 100.0 * interval;
            rows.Add(new HudRow(
                "收入",
                $"+{contribution:0.#} 金/{interval:0}秒（系数 {incomeFactor:0.##}，完工后计入）"));
        }

        if (production is not null &&
            production.LumberRefundFactorByBuildingId.TryGetValue(definition.Id, out var refundFactor))
        {
            rows.Add(new HudRow(
                "返木",
                refundFactor > 0
                    ? $"完工返 {(int)Math.Round(definition.GoldCost * refundFactor, MidpointRounding.AwayFromZero)} 木（{refundFactor * 100:0}%）"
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

        rows.Add(new HudRow("升级线", UpgradeLine(data, definition)));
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
            sections.Add(new HudSection(
                $"兵种：{ZhHans.Simplify(unit.Name)}",
                $"{UnitStatsLine(unit)}\n{UnitAttackLine(unit)}\n{UnitSkillsLine(unit)}" +
                $"\n产出间隔每 {unit.SpawnIntervalSeconds:0.#} 秒 · 赏金 {unit.BountyGold} 金" +
                (unit.IsFlying ? " · 飞行单位" : string.Empty)));
        }

        if (action.IsUpgrade)
        {
            sections.Add(new HudSection(
                "升级规则（round30）",
                "有钱即可直接升级，无需先关闭自动出兵。升级会立即取消来源建筑当前的低级出兵读条；完工后立即产出高级兵，已在场的低级兵保留。"));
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
            "shop" => BuildShopTool(locked, paused),
            "autospawn" => BuildAutoSpawnTool(data, sim, selectedSlot, locked, paused),
            "tech" => BuildTechTool(sim, locked, paused),
            "wood" => BuildWoodTool(sim, locked, paused),
            "food" => BuildFoodTool(data, sim, locked, paused),
            "restart" => BuildRestartTool(locked, paused),
            _ => throw new ArgumentOutOfRangeException(nameof(toolId), toolId, "Unknown production tool."),
        };
    }

    private static HoverHudContent BuildShopTool(bool locked, bool paused)
    {
        var rows = new List<HudRow>
        {
            new("状态", locked ? LockedStatus(paused) : "可打开（打开期间对局冻结，不补时）"),
            new("条目", "16 项：15 项道具直购 + 财宝箱 h012 入口 + I00H 信息格"),
        };
        var sections = new List<HudSection>
        {
            new("常用道具", "I005 治疗卷轴 150金（选点，半径1000：回血400 / 法力150 / +8护甲30秒）。I006 闪电球与 I00J 神奇法珠：首次各550金，1000法伤最多10跳。I003/I00A/I00E/I00G 四件套自动合成 I00I 并赠 I00J。"),
            new("消耗与爆破", "I001/I002 爆破法杖直购；I008 双倍攻击 600金、I007 四倍攻击 1400金（实际29秒）；I009 修理之歌 500金可叠加；I00C 地雷、I00F RS-魔法为采用口径。"),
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
            new("升级规则（round30）", "升级不再要求关闭自动出兵。升级会取消当前出兵读条，完工立即产出高级兵，已在场单位保留；升级完成后建筑重新开启自动出兵。"),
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
        var legendaryFood = data.Slice.ProductionRules?.LegendaryFoodCost ?? 1;
        var canBuy = !locked && player.Gold > 500 && player.FoodPurchases < 9;
        var rows = new List<HudRow>
        {
            new("食物上限", $"{player.FoodUsed}/{player.FoodCap}（传说建筑每座占 {legendaryFood} 食物）"),
            new("已购次数", $"{player.FoodPurchases}/9"),
            new("价格", "1000金 → 食物上限 +1（要求金>500，扣后可为负）"),
            new("状态", locked ? LockedStatus(paused) : canBuy ? "可购买（点击执行）" : player.Gold <= 500 ? "金币不足：需要金>500" : "已达到9次上限"),
        };
        var sections = new List<HudSection>
        {
            new("规则", "金币严格大于500时可花1000金使食物上限+1；最多成功9次。"),
            new("用途", "传说建筑（永恒守护、狮鹫雷电岩、英雄神殿）各占1点食物；初始上限1，食物不足时会被核心拒绝并灰显。"),
        };
        return new HoverHudContent(
            "食物补给", $"{player.FoodUsed}/{player.FoodCap} · 1000金 → 上限+1", "食", UiPalette.Accent,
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
            : prefix + "可建造（点击后在己方上路/下路建造区落点）";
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
        _ => "功能建筑",
    };

    private static string UpgradeLine(GameData data, BuildingDefinition definition)
    {
        var previous = definition.PreviousBuildingId is null
            ? null
            : ZhHans.Simplify(data.GetBuilding(definition.PreviousBuildingId).Name);
        var next = NextChain(data, definition.Id);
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

    private static string? NextChain(GameData data, string buildingId)
    {
        var nextIds = data.Slice.Buildings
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
            var deeper = NextChain(data, nextId);
            return deeper is null ? nextName : $"{nextName} → {deeper}";
        }

        var names = string.Join(" / ", nextIds.Select(id => ZhHans.Simplify(data.GetBuilding(id).Name)));
        return $"{names}（二选一，分支互斥）";
    }

    private static string MechanismFor(string buildingId) => buildingId switch
    {
        "h000" => "建成后每20秒产出1名步兵；可依次升级为据点、永恒守护。升级替换同一建筑位并保留位置与出兵路线。",
        "h039" => "由军营升级；产出守护者（15%闪避、防守反击）。可继续升级为永恒守护。",
        "h036" => "由据点升级的传说建筑，占1食物；产出的永恒守护者与建筑完工后使600范围内敌军移速×0.40（仅移速、不叠加）。",
        "h003" => "建成后每22秒产出1名执枪手；可二选一升级为女炮手大厅（重炮溅射）或神枪手大厅（对空），两条分支互斥。",
        "h05D" => "由执枪手训练营升级；产出重炮手：不可攻击飞行、溅射伤害、20%概率2倍暴击。",
        "h0A1" => "由执枪手训练营升级；产出神枪手：只攻击飞行单位，防空专精40%概率3倍伤害。",
        "h006" => "建成后每29秒产出1名火法师：远程魔法攻击、火球25伤害并使目标燃烧6秒（每秒6点）。",
        "h004" => "建成后每25秒产出1名迫击炮：超远射程攻城、分档溅射，不可攻击飞行单位。",
        "h00K" => "建成后每30秒产出1名术士：370范围270魔法爆（35蓝/12秒冷却），并提供友方回蓝光环。",
        "h037" => "建成后每29秒产出1名十字军：分裂25%、20%重击眩晕2秒、自动治疗25（7秒/33蓝）、Inner Fire +6甲/+16生命回复。",
        "h038" => "由教堂升级；产出圣骑士：自动治疗25、复活非传奇友军（40秒/70蓝）、Inner Fire +9甲/+24生命回复、+3护甲光环。",
        "h015" => "建成后每27秒产出1名狮鹫骑士：飞行、450射程魔法攻击、15%重击、10%连锁闪电（最多5敌、150伤害递减）。",
        "h09J" => "由狮鹫岩升级的传说建筑，占1食物；产出雷霆狮鹫骑士：飞行、英雄480射程、100%叉状闪电（最多4敌80伤害）、700范围远程友军+40%伤害、20%闪避、法抗70%。",
        "h008" => "不产兵；建成后自动防守，射程600，混乱伤害、约1.5秒冷却、同时攻击至多3个目标。",
        "h010" => "不产兵；为附近友军提供+33%攻击速度光环（当前采用半径900）。",
        "h001" => "不产兵；每12秒越线炮击敌方主堡，400~530攻城伤害并带三档溅射（60/150/320范围）。",
        "h05G" => "不产兵；传说建筑占1食物；每座使非传说来源每次产兵有15%概率立即额外复制1名新兵（不复制传奇单位）。",
        _ => string.Empty,
    };

    private static string UnitStatsLine(UnitDefinition unit)
    {
        var flying = unit.IsFlying ? " · 飞行" : string.Empty;
        return $"属性：HP {unit.MaxHp} · 护甲 {unit.Armor}（{ArmorLabel(unit.ArmorType)}） · 移速 {unit.MoveSpeed:0}{flying}";
    }

    private static string UnitAttackLine(UnitDefinition unit)
    {
        var attack = unit.PrimaryAttack;
        var average = attack.Dice * (attack.Sides + 1) / 2.0 + attack.Plus;
        var dps = average / attack.CooldownSeconds;
        var range = attack.Range <= 150 ? $"近战 {attack.Range:0}" : $"{attack.Range:0}";
        var targets = unit.TargetType == "air" ? "仅对空" : "对地";
        return $"攻击：{AttackLabel(attack.Type)} · 射程 {range} · 目标 {targets} · 平均 {average:0.#} / {attack.CooldownSeconds:0.##} 秒（约 {dps:0.#} DPS）";
    }

    private static string UnitSkillsLine(UnitDefinition unit)
    {
        var skills = unit.Id switch
        {
            "hfoo" => "10%闪避；近战普通攻击。",
            "h03A" => "15%闪避；防守：50%反射远程穿刺并降低所受法术/魔法伤害。",
            "h027" => "传奇；600范围敌军移速×0.40；法术抗性70%、护甲光环/强韧/高伤抵抗。",
            "hrif" => "致命一击：10%概率1.5倍伤害。",
            "h0A2" => "不可攻击飞行；溅射伤害；20%致命一击（2倍伤害）。",
            "h05C" => "不可攻击地面；防空专精：40%概率3倍伤害。",
            "h03B" => "分裂25%（175范围）；20%重击眩晕2秒；自动治疗25（7秒/33蓝）；Inner Fire +6甲/+16生命回复。",
            "h03C" => "分裂25%；20%重击眩晕2秒；自动治疗25；复活非传奇友军（40秒/70蓝）；Inner Fire +9甲/+24回复；+3护甲光环。",
            "h016" => "飞行；重击15%（25伤/2秒）；连锁闪电10%（最多5敌，150伤害递减）。",
            "h00Y" => "飞行；叉状闪电100%最多4敌80伤；700范围远程友军+40%伤害；20%闪避；法术抗性70%。",
            "h013" => "远程魔法；火球25伤害并使目标燃烧6秒（每秒6点）。",
            "hmtm" => "超远射程攻城；分档溅射；不可攻击飞行。",
            "n005" => "魔法爆：370范围270魔法伤害（35蓝/12秒）；辉煌光环提供友方回蓝。",
            _ => "技能由核心自动触发；完整资料后续迁入图鉴。",
        };
        return $"技能：{skills}";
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

