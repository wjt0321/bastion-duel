using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

/// <summary>The four-step technology campus. It is faction-owned, not one of the 17 economy building slots.</summary>
public sealed class TechStructureState
{
    internal TechStructureState(TechChainStep definition)
    {
        Definition = definition;
        RemainingTicks = 0;
    }

    public TechChainStep Definition { get; internal set; }
    public int RemainingTicks { get; internal set; }
    public bool IsBusy => RemainingTicks > 0;
}

public sealed partial class BattleSimulation
{
    public TechChainStep? GetNextTechUpgrade(FactionState faction)
    {
        var slice = SliceOf(faction.Id);
        if (!slice.IsProduction || !IsTechModeEnabled)
        {
            return null;
        }

        var rules = slice.ProductionRules!.Technology;
        if (faction.TechStructure is not { } structure)
        {
            return rules.First;
        }

        if (structure.IsBusy)
        {
            return null;
        }

        var index = -1;
        for (var i = 0; i < rules.Chain.Count; i++)
        {
            if (rules.Chain[i].BuildingId == structure.Definition.BuildingId)
            {
                index = i;
                break;
            }
        }

        return index >= 0 && index + 1 < rules.Chain.Count ? rules.Chain[index + 1] : null;
    }

    /// <summary>Builds the tent then researches Tech1/Tech2/Tech3 in order, charging the listed prices.</summary>
    public bool TryPlayerAdvanceTechnology(out string message) => TryAdvanceTechnology(Player, out message);

    private bool TryAdvanceTechnology(FactionState faction, out string message)
    {
        if (!SliceOf(faction.Id).IsProduction || !IsTechModeEnabled)
        {
            message = "科技限制未开启（全兵种免研究）；普通模式已预解锁科技1–3级。";
            return false;
        }

        if (Outcome != BattleOutcome.Ongoing)
        {
            message = "对局已结束。";
            return false;
        }

        if (faction.TechStructure is { IsBusy: true })
        {
            message = "科技园区正在施工/研究，请等待当前等级完成。";
            return false;
        }

        var next = GetNextTechUpgrade(faction);
        if (next is null)
        {
            message = faction.TechStructure is null
                ? "当前无法开始科技研究。"
                : "科技3已完成，全部科技前置已解锁。";
            return false;
        }

        var (goldCost, lumberCost) = GetEffectiveTechCost(faction, next);
        if (faction.Gold < goldCost || faction.Lumber < lumberCost)
        {
            message = $"科技「{next.Name}」需要{goldCost}金+{lumberCost}木。";
            return false;
        }

        faction.Gold -= goldCost;
        faction.Lumber -= lumberCost;
        if (faction.TechStructure is null)
        {
            faction.TechStructure = new TechStructureState(next);
        }
        else
        {
            faction.TechStructure.Definition = next;
        }

        faction.TechStructure.RemainingTicks = ToTicks(next.BuildTimeSeconds);
        message = $"开始科技「{next.Name}」，需{next.BuildTimeSeconds:0.0}秒；完成后提升至科技{next.GrantsTechLevel}级。";
        return true;
    }

    public (int GoldCost, int LumberCost) GetEffectiveTechCost(FactionState faction, TechChainStep step)
    {
        if (faction.Id == FactionId.Player && _expedition is { PlayerTechCostFactor: < 0.9999 })
        {
            return (
                Math.Max(0, (int)Math.Floor(step.GoldCost * _expedition.PlayerTechCostFactor)),
                Math.Max(0, (int)Math.Floor(step.LumberCost * _expedition.PlayerTechCostFactor)));
        }

        return (step.GoldCost, step.LumberCost);
    }

    private void UpdateTechnologyStructures()
    {
        if (!_slice.IsProduction || !IsTechModeEnabled || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        foreach (var faction in new[] { Player, Enemy })
        {
            if (faction.TechStructure is not { RemainingTicks: > 0 } structure)
            {
                continue;
            }

            structure.RemainingTicks--;
            if (structure.RemainingTicks > 0)
            {
                continue;
            }

            var prevTechLevel = faction.TechLevel;
            faction.TechLevel = Math.Max(prevTechLevel, structure.Definition.GrantsTechLevel);
            if (faction.TechLevel > prevTechLevel)
            {
                _techCompletedEvents.Add(new TechCompletedEvent(
                    ++_nextTechCompletedEventId,
                    Tick,
                    faction.Id,
                    faction.TechLevel,
                    structure.Definition.BuildingId));
            }
        }
    }
}
