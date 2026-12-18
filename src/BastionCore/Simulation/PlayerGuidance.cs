namespace BastionDuel.Core.Simulation;

/// <summary>Why the current suggested action cannot be taken yet.</summary>
public enum PlayerAdviceAvailability
{
    Ready,
    NeedGold,
    NeedLumber,
    WaitingForConstruction,
    NeedPrerequisite,
    NoFreeSlot,
    RosterComplete,
}

/// <summary>
/// Read-only coaching suggestion for the HUD. It never places, builds, spends
/// or advances anything; the player remains free to choose any enabled action.
/// </summary>
public sealed record PlayerAdvice(
    string? BuildingId,
    string Title,
    string Reason,
    bool IsUpgrade,
    int GoldCost,
    int LumberCost,
    PlayerAdviceAvailability Availability,
    int GoldShortfall = 0,
    int LumberShortfall = 0,
    int WaitTicks = 0)
{
    public bool IsComplete => BuildingId is null;
    public bool IsReady => BuildingId is not null && Availability == PlayerAdviceAvailability.Ready;
}

/// <summary>
/// Explainable opening coach for the nine-action human slice. The suggested
/// purchase order deliberately matches the proven balanced line
/// h000 -> h039 -> h000 -> h003 -> h000 -> h0A1 (17/20 vs the fixed AI in the
/// round-two matrix). It reacts to the player's actual slots: when slots fill
/// early or a rifle branch has been chosen, it proposes the available upgrade
/// instead. It is advice only, not AI, a constraint, or a balance rule.
/// </summary>
public static class PlayerAdvisor
{
    public static PlayerAdvice Recommend(BattleSimulation sim)
    {
        ArgumentNullException.ThrowIfNull(sim);

        var player = sim.Player;
        var actions = sim.GetPlayerActions();
        PlayerActionStatus Action(string id) =>
            actions.FirstOrDefault(action => action.BuildingId == id)
            ?? throw new InvalidOperationException($"Missing player action '{id}'.");

        string Name(string id) => sim.Data.GetBuilding(id).Name;
        int Count(string id) => player.Slots.Count(slot => slot is not null && slot.Definition.Id == id);

        var barracks = Count("h000");
        var strongholds = Count("h039");
        var eternalGuardians = Count("h036");
        var rifleCamps = Count("h003");
        var fusilierHalls = Count("h05D");
        var riflemanHalls = Count("h0A1");
        var armyTotal = barracks + strongholds + eternalGuardians;
        var rifleTotal = rifleCamps + fusilierHalls + riflemanHalls;
        var freeSlots = player.Slots.Count(slot => slot is null);

        PlayerAdvice Pick(string id, string title, string reason) =>
            BuildAdvice(sim, Action(id), title, reason, freeSlots);

        // The first foothold is always a barracks: it provides a lane-holding
        // body and opens the durable melee upgrade line.
        if (armyTotal == 0 && freeSlots > 0)
        {
            return Pick(
                "h000",
                $"先建「{Name("h000")}」",
                "先讓步兵頂住前排並開始佔路，建成後升級成守護者。");
        }

        // The proven opening upgrades the first barracks immediately. While
        // it is still under construction the advisor points at that upgrade
        // instead of pushing the player to spend on a random extra building.
        if (barracks > 0 && strongholds == 0 && eternalGuardians == 0)
        {
            return Pick(
                "h039",
                $"把「{Name("h000")}」升級為「{Name("h039")}」",
                "守護者更耐打，能用常駐防禦反制遠程；先穩住中央戰線前排。");
        }

        if (armyTotal > 0)
        {
            if (freeSlots > 0 && armyTotal < 2)
            {
                return Pick(
                    "h000",
                    $"再建一座「{Name("h000")}」",
                    "鋪第二條步兵線，增加能佔路與吸收傷害的前排。");
            }

            if (freeSlots > 0 && rifleTotal == 0)
            {
                return Pick(
                    "h003",
                    $"建「{Name("h003")}」",
                    "補上遠程火力，之後可依對手在女砲手與神槍手之間二選一。");
            }

            if (freeSlots > 0 && armyTotal < 3)
            {
                return Pick(
                    "h000",
                    $"補上第三座「{Name("h000")}」",
                    "三前排加一遠程，四個產兵位置都變成即戰力。");
            }

            // A rifle camp always upgrades before we start raising generic
            // barracks. Follow the branch already chosen; otherwise point at
            // the anti-air branch used by the recommended balanced lineup.
            if (rifleCamps > 0)
            {
                return fusilierHalls > 0 && riflemanHalls == 0
                    ? Pick(
                        "h05D",
                        $"把「{Name("h003")}」升級為「{Name("h05D")}」",
                        "重砲手以距離分檔濺射清理密集地面隊伍，沿用你已選的女砲手分支。")
                    : Pick(
                        "h0A1",
                        $"把「{Name("h003")}」升級為「{Name("h0A1")}」",
                        "神槍手能對空且有致命暴擊，補齊後排輸出。");
            }

            if (barracks > 0)
            {
                return Pick(
                    "h039",
                    $"把另一座「{Name("h000")}」升級為「{Name("h039")}」",
                    "花175金把基礎步兵換成更耐打的守護者，逐步升級前排。");
            }

            if (strongholds > 0)
            {
                return Pick(
                    "h036",
                    $"把「{Name("h039")}」升級為「{Name("h036")}」",
                    "永恆守護者提供護甲光環與法術抗性；這是這條線的終點，需累積475金與375木。");
            }
        }

        // Deviating by filling all four slots with rifle camps is legitimate.
        // With no room for more barracks, keep upgrading the chosen branch.
        if (rifleCamps > 0)
        {
            return fusilierHalls > 0 && riflemanHalls == 0
                ? Pick(
                    "h05D",
                    $"把「{Name("h003")}」升級為「{Name("h05D")}」",
                    "已選女砲手分支：用重砲手的範圍濺射強化你鋪出的槍手陣容。")
                : Pick(
                    "h0A1",
                    $"把「{Name("h003")}」升級為「{Name("h0A1")}」",
                    "已選神槍手分支：把槍手升級成能對空、可暴擊的後排輸出。");
        }

        return new PlayerAdvice(
            BuildingId: null,
            Title: "目前没有可升级项目",
            Reason: "建築位已滿且現有建築無法再升級；可繼續觀戰，或按 R 重開嘗試其他開局。",
            IsUpgrade: false,
            GoldCost: 0,
            LumberCost: 0,
            Availability: PlayerAdviceAvailability.RosterComplete);
    }

    private static PlayerAdvice BuildAdvice(
        BattleSimulation sim,
        PlayerActionStatus action,
        string title,
        string reason,
        int freeSlots)
    {
        var definition = sim.Data.GetBuilding(action.BuildingId);
        var goldShortfall = Math.Max(0, action.GoldCost - sim.Player.Gold);
        var lumberShortfall = Math.Max(0, action.LumberCost - sim.Player.Lumber);
        var availability = PlayerAdviceAvailability.Ready;
        var waitTicks = 0;

        if (!action.Enabled)
        {
            if (goldShortfall > 0)
            {
                availability = PlayerAdviceAvailability.NeedGold;
            }
            else if (lumberShortfall > 0)
            {
                availability = PlayerAdviceAvailability.NeedLumber;
            }
            else if (!action.IsUpgrade)
            {
                availability = freeSlots > 0
                    ? PlayerAdviceAvailability.NeedPrerequisite
                    : PlayerAdviceAvailability.NoFreeSlot;
            }
            else
            {
                var sourceId = definition.PreviousBuildingId;
                var sources = sim.Player.Slots
                    .Where(building => building is not null && building.Definition.Id == sourceId)
                    .Select(building => building!)
                    .ToList();
                if (sources.Any(building => building.IsUnderConstruction))
                {
                    availability = PlayerAdviceAvailability.WaitingForConstruction;
                    waitTicks = sources
                        .Where(building => building.IsUnderConstruction)
                        .Min(building => building.ConstructionRemainingTicks);
                }
                else
                {
                    availability = PlayerAdviceAvailability.NeedPrerequisite;
                }
            }
        }

        return new PlayerAdvice(
            BuildingId: action.BuildingId,
            Title: title,
            Reason: reason,
            IsUpgrade: action.IsUpgrade,
            GoldCost: action.GoldCost,
            LumberCost: action.LumberCost,
            Availability: availability,
            GoldShortfall: goldShortfall,
            LumberShortfall: lumberShortfall,
            WaitTicks: waitTicks);
    }
}
