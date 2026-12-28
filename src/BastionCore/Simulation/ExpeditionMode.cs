using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

/// <summary>One roguelite-style boon offered between Expedition stages.</summary>
public sealed record ExpeditionBlessing(
    string Id,
    string Title,
    string Subtitle,
    string Description);

/// <summary>Immutable per-match modifiers applied on top of standard rules during an Expedition.</summary>
public sealed record ExpeditionModifiers(
    int BonusPlayerGold = 0,
    int BonusPlayerLumber = 0,
    double PlayerIncomeMultiplier = 1.0,
    double PlayerUnitHpMultiplier = 1.0,
    double PlayerUnitDamageMultiplier = 1.0,
    double PlayerTechCostFactor = 1.0,
    int ExtraPlayerTacticalStrikes = 0,
    double PlayerTacticalStrikeUnlockSeconds = BattleSimulation.TacticalStrikeUnlockSeconds,
    int BonusPlayerCastleHp = 0,
    double PlayerCastleInvulnerableSeconds = 0.0,
    double PlayerSpawnIntervalFactor = 1.0,
    double EnemyCastleHpMultiplier = 1.0);

public sealed record ExpeditionStageSpec(
    int StageNumber,
    int TotalStages,
    string EnemyRace,
    AiDifficulty Difficulty,
    string StageLabel,
    double EnemyCastleHpMultiplier);

public static class ExpeditionCatalog
{
    public static readonly IReadOnlyList<ExpeditionBlessing> All = new[]
    {
        new ExpeditionBlessing("starting_gold", "战争军费", "开局爆发", "每关开局额外获得 +200 金币与 +80 木材，更快铺开前期兵营。"),
        new ExpeditionBlessing("income_boost", "商贸繁荣", "经济成长", "每 5 秒基础与建筑收入结算提升 +20%，中后期资金更充裕。"),
        new ExpeditionBlessing("unit_hp", "钢铁意志", "全军坦度", "我方所有产出与召唤单位的最大生命值 +15%。"),
        new ExpeditionBlessing("unit_damage", "锋锐战刃", "全军输出", "我方所有单位的武器攻击伤害 +15%。"),
        new ExpeditionBlessing("tech_discount", "学术启蒙", "科技提速", "升级科技时的金币与木材消耗降低 30%。"),
        new ExpeditionBlessing("tactical_arsenal", "火力支援", "战术打击", "每关免费战术打击次数 +1，且解锁时间提前至 60 秒。"),
        new ExpeditionBlessing("castle_fortify", "坚固城防", "主堡防御", "我方主堡生命上限 +3000，开局无敌保护延长至 20 秒。"),
        new ExpeditionBlessing("fast_training", "精锐动员", "爆兵节奏", "我方所有产兵建筑的训练周期缩短 12%。"),
    };

    public static ExpeditionBlessing? FindById(string? id) =>
        id is null ? null : All.FirstOrDefault(b => string.Equals(b.Id, id, StringComparison.Ordinal));
}

/// <summary>Deterministic run state for the 5-stage single-player Expedition challenge.</summary>
public sealed class ExpeditionRunState
{
    public const int TotalStages = 5;

    private readonly List<ExpeditionStageSpec> _stages;
    private readonly List<ExpeditionBlessing> _activeBlessings = new();

    private ExpeditionRunState(string playerRace, ulong seed, List<ExpeditionStageSpec> stages)
    {
        PlayerRace = playerRace;
        Seed = seed;
        _stages = stages;
    }

    public string PlayerRace { get; }
    public ulong Seed { get; }
    public int CurrentStageIndex { get; private set; }
    public IReadOnlyList<ExpeditionStageSpec> Stages => _stages;
    public IReadOnlyList<ExpeditionBlessing> ActiveBlessings => _activeBlessings;
    public bool IsFinalStage => CurrentStageIndex >= _stages.Count - 1;

    public static ExpeditionRunState CreateNew(string playerRace, ulong seed, IReadOnlyList<string> allRaces)
    {
        var rng = new DeterministicRng(seed ^ 0x51A7E2B3uL);
        var candidates = allRaces
            .Where(r => !string.Equals(r, playerRace, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (candidates.Count < TotalStages)
        {
            candidates = allRaces.Distinct(StringComparer.Ordinal).ToList();
        }

        // Fisher-Yates shuffle with explicit deterministic seed.
        for (var i = candidates.Count - 1; i > 0; i--)
        {
            var j = rng.NextInt(0, i);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        var templates = new (AiDifficulty Diff, string Label, double CastleMult)[]
        {
            (AiDifficulty.Casual, "序幕试炼", 1.00),
            (AiDifficulty.Standard, "前线遭遇", 1.00),
            (AiDifficulty.Standard, "精英防线", 1.15),
            (AiDifficulty.Hard, "铁血强敌", 1.00),
            (AiDifficulty.Hard, "终极决战", 1.25),
        };

        var stages = new List<ExpeditionStageSpec>(TotalStages);
        for (var i = 0; i < TotalStages; i++)
        {
            var enemyRace = candidates[i % candidates.Count];
            var (diff, label, mult) = templates[i];
            stages.Add(new ExpeditionStageSpec(i + 1, TotalStages, enemyRace, diff, label, mult));
        }

        return new ExpeditionRunState(playerRace, seed, stages);
    }

    public ExpeditionStageSpec GetCurrentStage() =>
        _stages[Math.Clamp(CurrentStageIndex, 0, _stages.Count - 1)];

    public ExpeditionModifiers BuildModifiers()
    {
        var bonusGold = 0;
        var bonusLumber = 0;
        var incomeMult = 1.0;
        var hpMult = 1.0;
        var dmgMult = 1.0;
        var techCost = 1.0;
        var extraStrikes = 0;
        var strikeUnlock = BattleSimulation.TacticalStrikeUnlockSeconds;
        var bonusCastleHp = 0;
        var invulnSec = 0.0;
        var spawnFactor = 1.0;

        foreach (var b in _activeBlessings)
        {
            switch (b.Id)
            {
                case "starting_gold":
                    bonusGold += 200;
                    bonusLumber += 80;
                    break;
                case "income_boost":
                    incomeMult += 0.20;
                    break;
                case "unit_hp":
                    hpMult += 0.15;
                    break;
                case "unit_damage":
                    dmgMult += 0.15;
                    break;
                case "tech_discount":
                    techCost *= 0.70;
                    break;
                case "tactical_arsenal":
                    extraStrikes += 1;
                    strikeUnlock = Math.Min(strikeUnlock, 60.0);
                    break;
                case "castle_fortify":
                    bonusCastleHp += 3000;
                    invulnSec = Math.Max(invulnSec, 20.0);
                    break;
                case "fast_training":
                    spawnFactor *= 0.88;
                    break;
            }
        }

        return new ExpeditionModifiers(
            BonusPlayerGold: bonusGold,
            BonusPlayerLumber: bonusLumber,
            PlayerIncomeMultiplier: incomeMult,
            PlayerUnitHpMultiplier: hpMult,
            PlayerUnitDamageMultiplier: dmgMult,
            PlayerTechCostFactor: techCost,
            ExtraPlayerTacticalStrikes: extraStrikes,
            PlayerTacticalStrikeUnlockSeconds: strikeUnlock,
            BonusPlayerCastleHp: bonusCastleHp,
            PlayerCastleInvulnerableSeconds: invulnSec,
            PlayerSpawnIntervalFactor: spawnFactor,
            EnemyCastleHpMultiplier: GetCurrentStage().EnemyCastleHpMultiplier);
    }

    public IReadOnlyList<ExpeditionBlessing> RollBlessingChoices(int count = 3)
    {
        var owned = _activeBlessings.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var pool = ExpeditionCatalog.All.Where(b => !owned.Contains(b.Id)).ToList();
        if (pool.Count == 0)
        {
            return Array.Empty<ExpeditionBlessing>();
        }

        var rng = new DeterministicRng(Seed ^ ((ulong)(CurrentStageIndex + 1) * 0x9E3779B97F4A7C15uL));
        for (var i = pool.Count - 1; i > 0; i--)
        {
            var j = rng.NextInt(0, i);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        return pool.Take(Math.Min(count, pool.Count)).ToList();
    }

    public bool SelectBlessingAndAdvance(string blessingId)
    {
        var blessing = ExpeditionCatalog.FindById(blessingId);
        if (blessing is null)
        {
            return false;
        }

        if (_activeBlessings.All(b => b.Id != blessing.Id))
        {
            _activeBlessings.Add(blessing);
        }

        if (CurrentStageIndex < _stages.Count - 1)
        {
            CurrentStageIndex++;
            return true;
        }

        return false;
    }
}
