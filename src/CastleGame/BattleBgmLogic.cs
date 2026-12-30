namespace BastionDuel.Game;

/// <summary>Logical BGM stage owned by Main's match state machine (independent of alternate track selection).</summary>
public enum BgmLogicStage
{
    None = 0,
    Menu = 1,
    March = 2,
    Battle = 3,
    Endgame = 4,
}

/// <summary>Concrete music track choice after applying the player's music variant preference.</summary>
public enum BgmTrackChoice
{
    None = 0,
    Menu = 1,
    March = 2,
    Battle = 3,
    Endgame = 4,
    MarchAlt = 5,
    BattleAlt = 6,
}

public readonly record struct BgmStageInput(
    BgmLogicStage CurrentStage,
    double ElapsedSeconds,
    double SecondsSinceLastSwitch,
    double? LastAttackActivityGameSeconds,
    int UnitsCount,
    double PlayerCastleHpRatio,
    double EnemyCastleHpRatio,
    bool EndgameAcceleration,
    bool FirstBattleFallbackConsumed);

public readonly record struct BgmStageDecision(
    BgmLogicStage TargetStage,
    bool NextFirstBattleFallbackConsumed,
    string Reason);

/// <summary>
/// Godot-free BGM stage rules for 83.4.
/// Fixes the silent-match loop where elapsed&gt;=40s or units&gt;=8 stayed true forever while 8s-silence retreated
/// March back on: the initial non-contact march trigger (40s / 8 units) is now consumed once, and after
/// disengaging back to March only fresh attack activity re-enters Battle.
/// </summary>
public static class BattleBgmLogic
{
    public const string ClassicMusicKey = "classic";
    public const string AlternateMusicKey = "alternate";

    public const double MinNonEndgameDwellSeconds = 12.0;
    public const double DisengageSilenceSeconds = 8.0;
    public const double InitialMarchFallbackSeconds = 40.0;
    public const int InitialUnitsTriggerCount = 8;
    public const double FreshAttackWindowSeconds = 2.5;

    public static string NormalizeMusicVariant(string? key) =>
        string.Equals(key, AlternateMusicKey, StringComparison.Ordinal) ? AlternateMusicKey : ClassicMusicKey;

    public static string MusicVariantDisplayName(string? key) =>
        NormalizeMusicVariant(key) == AlternateMusicKey ? "原创备选" : "经典配乐";

    public static BgmTrackChoice ResolveTrack(BgmLogicStage stage, bool useAlternateMusic) => stage switch
    {
        BgmLogicStage.Menu => BgmTrackChoice.Menu,
        BgmLogicStage.March => useAlternateMusic ? BgmTrackChoice.MarchAlt : BgmTrackChoice.March,
        BgmLogicStage.Battle => useAlternateMusic ? BgmTrackChoice.BattleAlt : BgmTrackChoice.Battle,
        BgmLogicStage.Endgame => BgmTrackChoice.Endgame,
        _ => BgmTrackChoice.None,
    };

    public static BgmStageDecision EvaluateStage(in BgmStageInput input)
    {
        var consumed = input.FirstBattleFallbackConsumed;
        var current = input.CurrentStage;

        // Endgame latches until match end and ignores non-endgame dwell (matches prior Main behavior).
        if (current == BgmLogicStage.Endgame)
        {
            return new BgmStageDecision(BgmLogicStage.Endgame, consumed, "endgame_hold");
        }

        if (input.EndgameAcceleration || input.PlayerCastleHpRatio <= 0.65 || input.EnemyCastleHpRatio <= 0.65)
        {
            return new BgmStageDecision(BgmLogicStage.Endgame, true, "endgame_enter");
        }

        if (current is not (BgmLogicStage.March or BgmLogicStage.Battle))
        {
            return new BgmStageDecision(current, consumed, "scene_controlled");
        }

        if (input.SecondsSinceLastSwitch < MinNonEndgameDwellSeconds)
        {
            return new BgmStageDecision(current, consumed, "dwell_hold");
        }

        var lastAttack = input.LastAttackActivityGameSeconds;
        var hasFreshAttack = lastAttack.HasValue &&
                             (input.ElapsedSeconds - lastAttack.Value) <= FreshAttackWindowSeconds &&
                             (input.ElapsedSeconds - lastAttack.Value) >= -0.001;

        if (current != BgmLogicStage.Battle)
        {
            // Real re-engagement (or first contact from March) always enters Battle.
            if (hasFreshAttack)
            {
                return new BgmStageDecision(BgmLogicStage.Battle, true, "engage_attack");
            }

            // One-time initial march pacing fallback ONLY before the first battle trigger has ever fired.
            if (!consumed &&
                (input.ElapsedSeconds >= InitialMarchFallbackSeconds || input.UnitsCount >= InitialUnitsTriggerCount))
            {
                return new BgmStageDecision(BgmLogicStage.Battle, true, "initial_march_trigger");
            }

            return new BgmStageDecision(current, consumed, "march_hold");
        }

        // In Battle: retreat to March only after 8s without new attack events and healthy castles.
        var quietLongEnough = !lastAttack.HasValue || (input.ElapsedSeconds - lastAttack.Value) >= DisengageSilenceSeconds;
        if (quietLongEnough)
        {
            return new BgmStageDecision(BgmLogicStage.March, true, "disengage_8s_silence");
        }

        return new BgmStageDecision(BgmLogicStage.Battle, consumed, "battle_hold");
    }
}
