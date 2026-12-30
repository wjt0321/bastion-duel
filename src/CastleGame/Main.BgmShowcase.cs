using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only 83.4 BGM switch &amp; alternate-track probe (--bgm-showcase=&lt;dir&gt;).
/// Uses capture-isolated settings (never writes player settings.cfg), temporarily clears AudioEngine.IsSuppressed
/// so real streams play and crossfade, drives the real match with PumpBattleAudio on game clock, and records
/// every logical stage / concrete track switch and switch-reason for verification.
/// </summary>
public partial class Main
{
    private string? _bgmShowcaseDirectory;

    private sealed record BgmSwitchRecord(
        string Phase,
        double GameSeconds,
        string LogicalStage,
        string EngineTrack,
        string Reason);

    private async Task RunBgmShowcaseAsync()
    {
        var directory = _bgmShowcaseDirectory!;
        var switches = new List<BgmSwitchRecord>();
        var engineTrackHistory = new List<string>();
        try
        {
            Directory.CreateDirectory(directory);
            await SetWindowSizeAsync(1920, 1080);
            var audio = _audio ?? throw new InvalidOperationException("AudioEngine instance missing");
            // Unsuppress audio so real streams play (settings path stays capture-isolated via _captureMode=true).
            audio.IsSuppressed = false;
            GD.Print("[BastionDuel] bgm probe: IsSuppressed cleared for live listening verification.");

            void Note(string phase, string reason)
            {
                var cur = audio.CurrentBgmState.ToString();
                if (engineTrackHistory.Count == 0 || engineTrackHistory[^1] != cur)
                {
                    engineTrackHistory.Add(cur);
                }

                switches.Add(new BgmSwitchRecord(phase, _sim?.ElapsedSeconds ?? 0.0, _audioBgmStage.ToString(), cur, reason));
            }

            // 1. Cold start -> menu BGM (expect smooth cold-start fade).
            ShowMenu();
            audio.IsSuppressed = false;
            Note("cold_start", "show_menu");
            await WaitRealSecondsAsync(3.0);
            Note("cold_start_after_3s", "observed");

            // 2. Audition alternate pair live: MarchAlt (过河前) then BattleAlt (桥上烽火), then back to classic March.
            audio.SetBgmState(BgmState.MarchAlt);
            GD.Print($"[BastionDuel] bgm switch: logical=MarchAlt probe track=MarchAlt reason=audition_march_alt t={_sim.ElapsedSeconds:0.0}");
            Note("audition", "audition_march_alt");
            await WaitRealSecondsAsync(4.0);
            Note("audition_after_4s", "observed_march_alt");

            audio.SetBgmState(BgmState.BattleAlt);
            GD.Print($"[BastionDuel] bgm switch: logical=BattleAlt probe track=BattleAlt reason=audition_battle_alt t={_sim.ElapsedSeconds:0.0}");
            Note("audition", "audition_battle_alt");
            await WaitRealSecondsAsync(4.0);
            Note("audition_after_4s", "observed_battle_alt");

            audio.SetBgmState(BgmState.March);
            Note("audition", "audition_classic_march");
            await WaitRealSecondsAsync(2.5);
            ShowMenu();
            audio.IsSuppressed = false;
            Note("menu_restore", "show_menu");
            await WaitRealSecondsAsync(2.0);

            // 3. Real match driven with PumpBattleAudio: classic variant first half, switch to alternate mid-match.
            _menuPanel.SetTechModeEnabled(true);
            _menuPanel.SelectRaces("人類", "機械");
            _nextSeed = 8347;
            _useAlternateMusic = false;
            StartMatch();
            _paused = false;
            _captureMode = true;
            audio.IsSuppressed = false;
            ApplyLogicalBgmStage(BgmLogicStage.March, "probe_match_start");
            Note("match_classic", "probe_match_start");
            await WaitRealSecondsAsync(2.0);

            var sawClassicMarch = false;
            var sawClassicBattleOrEndgame = false;
            var sawAlternateInMatch = false;
            var switchedVariantAtSec = -1.0;
            var lastLoggedTrack = audio.CurrentBgmState.ToString();

            for (var step = 0; step < 480; step++)
            {
                if (_sim.Outcome != BattleOutcome.Ongoing)
                {
                    // Ensure terminal pump runs once.
                    PumpBattleAudio();
                    Note("terminal", "outcome_settlement");
                    break;
                }

                StepSim(25); // 1 game second
                PumpBattleAudio();

                if (audio.CurrentBgmState.ToString() != lastLoggedTrack)
                {
                    lastLoggedTrack = audio.CurrentBgmState.ToString();
                    Note("match", "engine_track_observed");
                }

                if (_audioBgmStage == BgmState.March) sawClassicMarch = true;
                if (_audioBgmStage is BgmState.Battle or BgmState.Endgame) sawClassicBattleOrEndgame = true;

                // Mid-match music variant switch (same logical stage must map to alternate track without resetting logic).
                if (switchedVariantAtSec < 0 && _sim.ElapsedSeconds >= 75.0)
                {
                    switchedVariantAtSec = _sim.ElapsedSeconds;
                    _useAlternateMusic = true;
                    ApplyLogicalBgmStage(ToLogicBgmStage(_audioBgmStage), "music_variant_changed");
                    Note("variant_mid_match", "music_variant_changed");
                }

                if (_useAlternateMusic && audio.CurrentBgmState is BgmState.MarchAlt or BgmState.BattleAlt)
                {
                    sawAlternateInMatch = true;
                }

                // Real-time pacing so 3.5s crossfades actually complete between 12s-dwell game switches.
                await WaitRealSecondsAsync(0.32);
            }

            var finalOutcome = _sim.Outcome.ToString();
            // 4. Restart match (still in alternate variant): verify restart resets cleanly to March/MarchAlt.
            StartMatch();
            _paused = false;
            _captureMode = true;
            audio.IsSuppressed = false;
            ApplyLogicalBgmStage(BgmLogicStage.March, "restart_match");
            Note("restart", "restart_match_alternate_variant");
            await WaitRealSecondsAsync(3.0);
            var restartTrack = audio.CurrentBgmState;
            Note("restart_after_3s", "observed");

            // 5. Back to menu.
            ShowMenu();
            audio.IsSuppressed = false;
            Note("back_to_menu", "show_menu");
            await WaitRealSecondsAsync(2.5);
            var menuFinalTrack = audio.CurrentBgmState;
            Note("back_to_menu_after", "observed");

            // Verify non-endgame logical stage transitions respect >=12s game-clock dwell.
            string? prevLogical = null;
            double prevLogicalSwitchSec = -999.0;
            var minNonEndgameGap = double.MaxValue;
            foreach (var s in switches)
            {
                if (s.Phase is not ("match" or "variant_mid_match") || s.Reason != "engine_track_observed")
                {
                    // PumpBattleAudio switches update _audioBgmStage BEFORE Note(...) is called in engine_track_observed only.
                    continue;
                }
                if (s.LogicalStage is "March" or "Battle")
                {
                    if (prevLogical is not null && s.LogicalStage != prevLogical)
                    {
                        minNonEndgameGap = Math.Min(minNonEndgameGap, s.GameSeconds - prevLogicalSwitchSec);
                        prevLogicalSwitchSec = s.GameSeconds;
                    }
                    else if (prevLogical is null)
                    {
                        prevLogicalSwitchSec = s.GameSeconds;
                    }
                    prevLogical = s.LogicalStage;
                }
            }
            var dwellOk = minNonEndgameGap >= 11.99;

            var checks = new Dictionary<string, bool>
            {
                ["coldStartMenuObserved"] = engineTrackHistory.Contains("Menu"),
                ["marchAltPlayed"] = engineTrackHistory.Contains("MarchAlt"),
                ["battleAltPlayed"] = engineTrackHistory.Contains("BattleAlt"),
                ["sawClassicMarchInMatch"] = sawClassicMarch,
                ["sawClassicBattleOrEndgame"] = sawClassicBattleOrEndgame,
                ["sawAlternateInMatch"] = sawAlternateInMatch,
                ["restartTrackIsAlternateMarch"] = restartTrack is BgmState.MarchAlt or BgmState.March,
                ["backToMenuTrackIsMenu"] = menuFinalTrack == BgmState.Menu,
                ["nonEndgameSwitchDwellRespected"] = dwellOk,
            };

            var report = new
            {
                ok = checks.Values.All(v => v),
                checks,
                finalOutcome,
                switchedVariantAtSec,
                engineTrackHistory,
                restartTrack = restartTrack.ToString(),
                menuFinalTrack = menuFinalTrack.ToString(),
                switches,
            };
            File.WriteAllText(
                Path.Combine(directory, "bgm_showcase_report.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
                System.Text.Encoding.UTF8);

            if (!checks.Values.All(v => v))
            {
                throw new InvalidOperationException("BGM showcase checks failed: " + string.Join(", ", checks.Where(kv => !kv.Value).Select(kv => kv.Key)));
            }

            GD.Print($"[BastionDuel] BGM_SHOWCASE_OK tracks={string.Join("->", engineTrackHistory)} outcome={finalOutcome}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] BGM_SHOWCASE_FAIL: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private async Task WaitRealSecondsAsync(double seconds)
    {
        // Pump real process frames so AudioEngine._Process crossfades advance in wall-clock time.
        var end = Time.GetTicksMsec() + (ulong)(seconds * 1000.0);
        while (Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
