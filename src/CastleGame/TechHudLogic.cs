using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

/// <summary>
/// Pure text builder for the technology tool hover card. Godot-free so it can be
/// regression-tested offline against real race slices and tech chain steps
/// (including the tent step which is not in the normal building table).
/// </summary>
public static class TechHudLogic
{
    public sealed record Summary(
        string Subtitle,
        IReadOnlyList<(string Label, string Value)> Rows,
        string ChainHeading,
        string ChainBody);

    public static Summary BuildSummary(BattleSimulation sim, string? lockedStatusText)
    {
        var rows = new List<(string Label, string Value)>
        {
            ("科技限制", sim.IsTechModeEnabled ? "开 · 高级兵需逐级研究" : "关 · 全兵种免研究直接建"),
            ("当前科技", $"{sim.Player.TechLevel}/3"),
        };

        if (sim.IsTechModeEnabled)
        {
            if (sim.Player.TechStructure is { IsBusy: true } busy)
            {
                var goal = busy.Definition.GrantsTechLevel > 0
                    ? $"完成后提升至科技 {busy.Definition.GrantsTechLevel} 级"
                    : "前置营地，完成后解锁科技 1 级研究资格（科技等级暂不变）";
                rows.Add(("研究中", $"{ZhHans.Simplify(busy.Definition.Name)}（{goal}）"));
            }
            else
            {
                var next = sim.GetNextTechUpgrade(sim.Player);
                rows.Add(("下一步", DescribeNextStep(sim, next)));
            }
        }
        else
        {
            rows.Add(("下一步", "当前无需研究；主菜单开启“科技限制”后才可研究"));
        }

        var status = lockedStatusText ?? ResolveStatus(sim);
        rows.Add(("状态", status));

        var techRule = sim.PlayerSlice.ProductionRules?.Technology;
        if (sim.IsTechModeEnabled && techRule is not null)
        {
            var chainParts = techRule.Chain.Select(step =>
            {
                // Step.Name comes directly from the technology chain JSON: tent steps
                // are deliberately absent from the normal building table.
                var shortName = ZhHans.Simplify(step.Name).Split(" · ")[0];
                var cost = step.LumberCost > 0 ? $"{step.GoldCost}金+{step.LumberCost}木" : $"{step.GoldCost}金";
                var levelText = step.GrantsTechLevel > 0 ? $"科技{step.GrantsTechLevel}级" : "前置营地，不升科技等级";
                return $"{shortName}({cost}，{step.BuildTimeSeconds:0.#}秒，{levelText})";
            });
            var totalGold = techRule.Chain.Sum(s => s.GoldCost);
            var totalLumber = techRule.Chain.Sum(s => s.LumberCost);
            var totalTime = techRule.Chain.Sum(s => s.BuildTimeSeconds);
            var body = string.Join(" → ", chainParts) +
                       $"\n合计 {totalGold}金" +
                       (totalLumber > 0 ? $" + {totalLumber}木" : "") +
                       $" · 纯施工 {totalTime:0.#}秒（不占建筑位）\n" +
                       "注：首座前置营地完工后科技等级仍为 0，需继续研究科技 1 级才会变为 1/3。";
            return new Summary(
                $"科技 {sim.Player.TechLevel}/3 · 按 T 推进",
                rows,
                "研究链",
                body);
        }

        return new Summary(
            "关闭 · 全兵种免研究",
            rows,
            "当前模式说明",
            "当前未开启科技限制，所有兵种建筑无需研究直接建造。开启科技限制后，需先建造科技前置营地，再逐级研发科技 1–3 级（科技园区不占地图建筑槽位）。");
    }

    private static string DescribeNextStep(BattleSimulation sim, TechChainStep? next)
    {
        if (next is null)
        {
            return sim.Player.TechStructure is null
                ? "当前科技链不可用"
                : "3/3 已完成，全部科技解锁";
        }

        var name = ZhHans.Simplify(next.Name);
        var baseText = $"{name} · {next.GoldCost}金+{next.LumberCost}木 · {next.BuildTimeSeconds:0.#}秒";
        return next.GrantsTechLevel > 0
            ? $"{baseText}（目标：科技 {next.GrantsTechLevel} 级）"
            : $"{baseText}（前置营地：完成后可研究科技 1，当前科技等级不变）";
    }

    private static string ResolveStatus(BattleSimulation sim)
    {
        if (!sim.IsTechModeEnabled)
        {
            return "无需研究（科技限制未开启）";
        }

        if (sim.Player.TechStructure is { IsBusy: true })
        {
            return "研究中，请等待完成";
        }

        if (sim.GetNextTechUpgrade(sim.Player) is not { } nextTech)
        {
            return "已完成最高科技";
        }

        var (gold, lumber) = sim.GetEffectiveTechCost(sim.Player, nextTech);
        return sim.Player.Gold >= gold && sim.Player.Lumber >= lumber
            ? "可研究（点击或按 T）"
            : $"资源不足（需 {gold}金" + (lumber > 0 ? $"+{lumber}木）" : "）");
    }
}
