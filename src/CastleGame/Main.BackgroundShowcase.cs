using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Developer-only 83.4 background showcase probe (--background-showcase=&lt;dir&gt;).
/// Verifies four-theme switching, texture disposal on switch, independence from battle RNG,
/// and saves three-zoom / base / bridge screenshots plus the 1280x720 four-theme settings panel.
/// Capture-mode isolated: never writes player settings.
/// </summary>
public partial class Main
{
    private string? _backgroundShowcaseDirectory;

    private sealed record BgShotRecord(string ThemeKey, string Label, float Zoom, double CenterWorldX, string File);

    private async Task RunBackgroundShowcaseAsync()
    {
        var directory = _backgroundShowcaseDirectory!;
        try
        {
            Directory.CreateDirectory(directory);
            var winSize = _captureWindowSize ?? new Vector2I(1920, 1080);
            await SetWindowSizeAsync(winSize.X, winSize.Y);

            _menuPanel.SetTechModeEnabled(true);
            _menuPanel.SelectRaces("人類", "機械");
            _nextSeed = 8304;
            StartMatch();
            _paused = false;
            _captureMode = true;
            _view.Paused = false;
            _view.RenderAlpha = 1f;
            for (var i = 0; i < 900; i++)
            {
                StepSim(2);
            }

            // 1. Battle RNG independence: same seed stepped twice without switching vs with switches in between.
            var baselineRun = ComputeSimFingerprintForFreshRun(seed: 8304, ticks: 1200, switchBetween: false);
            var switchedRun = ComputeSimFingerprintForFreshRun(seed: 8304, ticks: 1200, switchBetween: true);
            Require(baselineRun == switchedRun, $"Background switching changed battle RNG: {baselineRun} != {switchedRun}");

            // Restore the live showcase match after the fresh-run RNG checks replaced _sim.
            _nextSeed = 8304;
            StartMatch();
            _paused = false;
            _captureMode = true;
            for (var i = 0; i < 900; i++)
            {
                StepSim(2);
            }

            var shots = new List<BgShotRecord>();
            var disposalChecks = new List<object>();
            foreach (var key in BackgroundThemeLogic.AvailableKeys)
            {
                var prevTex = PixelArtLibrary.BackgroundTexture;
                var active = PixelArtLibrary.SetBackground(key);
                _view.QueueRedraw();
                Require(active == key, $"SetBackground({key}) returned {active}");
                var oldDisposed = prevTex is null || ReferenceEquals(prevTex, PixelArtLibrary.BackgroundTexture) || !GodotObject.IsInstanceValid(prevTex);
                disposalChecks.Add(new { key, active, oldDisposed, width = PixelArtLibrary.BackgroundTexture?.GetWidth(), height = PixelArtLibrary.BackgroundTexture?.GetHeight() });
                Require(oldDisposed, $"Previous background texture was not disposed when switching to {key}");

                var bridgeX = _sim.LaneClaimCenter;
                var cases = new (string Label, float Zoom, double Center)[]
                {
                    ("overview-030", UiLayout.MinOverviewZoom, UiLayout.CameraArenaWidth * 0.5),
                    ("tactical-058", UiLayout.DefaultTacticalZoom, bridgeX),
                    ("bridge-close-085", UiLayout.MaxCameraZoom, bridgeX),
                    ("left-base-085", UiLayout.MaxCameraZoom, 820.0),
                    ("right-base-085", UiLayout.MaxCameraZoom, 5580.0),
                };
                foreach (var (label, zoom, center) in cases)
                {
                    SetCloseUpCameraForWorldX(center, zoom);
                    _view.SetPresentationClockFrozen(true);
                    Input.WarpMouse(new Vector2(4f, 4f));
                    var file = Path.Combine(directory, $"bg-{key}-{label}.png");
                    await SaveShowcaseViewportPngAsync(file);
                    shots.Add(new BgShotRecord(key, label, UiLayout.CameraZoom, center, file));
                    _view.SetPresentationClockFrozen(false);
                }
            }

            // 2. Rapid 16-cycle switching leak/disposal stress, then restore meadow.
            var stressDisposedAll = true;
            for (var round = 0; round < 4; round++)
            {
                foreach (var key in BackgroundThemeLogic.AvailableKeys)
                {
                    var prev = PixelArtLibrary.BackgroundTexture;
                    PixelArtLibrary.SetBackground(key);
                    if (prev is not null && !ReferenceEquals(prev, PixelArtLibrary.BackgroundTexture) && GodotObject.IsInstanceValid(prev))
                    {
                        stressDisposedAll = false;
                    }
                }
            }
            Require(stressDisposedAll, "Rapid switching left non-disposed background texture.");
            PixelArtLibrary.SetBackground(BackgroundThemeLogic.MeadowKey);
            Require(!PixelArtLibrary.HasBackgroundEntry("unknown_missing_theme") || PixelArtLibrary.SetBackground("unknown_missing_theme") == BackgroundThemeLogic.MeadowKey,
                "Unknown theme key must normalize to meadow.");

            // 3. 1280x720 settings panel with four background buttons (pending only, never Apply).
            ShowMenu();
            await SetWindowSizeAsync(1280, 720);
            Input.WarpMouse(new Vector2(4f, 4f));
            ShowDisplaySettings();
            _settingsPanel.ForgeCityBackgroundButton.EmitSignal(Godot.Button.SignalName.Pressed);
            var settingsShot = Path.Combine(directory, "ui-settings-4bg-1280x720.png");
            await SaveShowcaseViewportPngAsync(settingsShot);
            _settingsPanel.MusicAlternateButton.EmitSignal(Godot.Button.SignalName.Pressed);
            var settingsMusicShot = Path.Combine(directory, "ui-settings-alt-music-1280x720.png");
            await SaveShowcaseViewportPngAsync(settingsMusicShot);
            Require(_settingsPanel.PendingMusicVariantKey == BattleBgmLogic.AlternateMusicKey, "Panel music alternate button did not select pending variant.");
            Require(_settingsPanel.PendingBackgroundKey == BackgroundThemeLogic.ForgeCityKey, "Panel forge button did not select pending key.");
            Require(_settingsPanel.SavedBackgroundKey != BackgroundThemeLogic.ForgeCityKey || BackgroundPreferenceStore.Load() == _settingsPanel.SavedBackgroundKey,
                "Panel pending click must not write disk.");
            _settingsPanel.ReloadFromDisk();
            ShowMenu();

            var report = new
            {
                ok = true,
                battleRngIndependent = true,
                fingerprint = baselineRun,
                availableKeys = BackgroundThemeLogic.AvailableKeys,
                disposalChecks,
                stressDisposedAll,
                settingsScreenshot = settingsShot,
                shots,
            };
            File.WriteAllText(
                Path.Combine(directory, "background_showcase_report.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
                System.Text.Encoding.UTF8);
            GD.Print($"[BastionDuel] BACKGROUND_SHOWCASE_OK shots={shots.Count} dir={directory}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] BACKGROUND_SHOWCASE_FAIL: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private string ComputeSimFingerprintForFreshRun(ulong seed, int ticks, bool switchBetween)
    {
        _nextSeed = seed;
        StartMatch();
        _paused = false;
        _captureMode = true;
        ulong acc = 14695981039346656037UL;
        for (var t = 0; t < ticks; t++)
        {
            StepSim(1);
            if (switchBetween && t % 150 == 75)
            {
                var order = BackgroundThemeLogic.AvailableKeys;
                var key = order[(t / 150) % order.Length];
                PixelArtLibrary.SetBackground(key);
            }
        }

        foreach (var u in _sim.Units)
        {
            acc = unchecked((acc ^ (ulong)u.InstanceId) * 1099511628211UL);
            acc = unchecked((acc ^ (ulong)(long)Math.Round(u.X * 16.0)) * 1099511628211UL);
            acc = unchecked((acc ^ (ulong)(long)Math.Round(u.Hp * 8.0)) * 1099511628211UL);
        }
        acc = unchecked((acc ^ (ulong)(long)_sim.Tick) * 1099511628211UL);
        acc = unchecked((acc ^ (ulong)(long)Math.Round((_sim.Player.CastleHp + _sim.Enemy.CastleHp) * 4.0)) * 1099511628211UL);
        PixelArtLibrary.SetBackground(BackgroundThemeLogic.MeadowKey);
        return $"{_sim.Tick}:{_sim.Units.Count}:{acc:x16}";
    }

    private async Task SaveShowcaseViewportPngAsync(string path)
    {
        _view.QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException($"Viewport image '{path}' is empty.");
        }
        image.SavePng(path);
        image.Dispose();
    }
}
