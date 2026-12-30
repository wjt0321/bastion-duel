using System.Text.Json;
using Godot;

namespace BastionDuel.Game;

/// <summary>Persisted audio preferences stored alongside display settings.</summary>
public sealed record AudioSettings(bool Muted, float SfxVolume, float BgmVolume);

/// <summary>Reads and writes the [audio] section inside DisplaySettingsStore.SettingsPath.</summary>
public static class AudioSettingsStore
{
    public const string Section = "audio";
    public static AudioSettings Default => new(false, 0.70f, 0.35f);

    public static AudioSettings Load()
    {
        var config = new ConfigFile();
        if (config.Load(DisplaySettingsStore.SettingsPath) != Error.Ok)
        {
            return Default;
        }

        var muted = config.GetValue(Section, "muted", false).AsBool();
        var sfx = (float)Math.Clamp(config.GetValue(Section, "sfx_volume", 0.70).AsDouble(), 0.0, 1.0);
        var bgm = (float)Math.Clamp(config.GetValue(Section, "bgm_volume", 0.35).AsDouble(), 0.0, 1.0);
        return new AudioSettings(muted, sfx, bgm);
    }

    public static Error Save(AudioSettings settings)
    {
        var config = new ConfigFile();
        // Preserve any existing [display] settings stored in the same file.
        _ = config.Load(DisplaySettingsStore.SettingsPath);
        config.SetValue(Section, "muted", settings.Muted);
        config.SetValue(Section, "sfx_volume", Math.Clamp(settings.SfxVolume, 0f, 1f));
        config.SetValue(Section, "bgm_volume", Math.Clamp(settings.BgmVolume, 0f, 1f));
        return config.Save(DisplaySettingsStore.SettingsPath);
    }
}

public enum SoundCue
{
    Build,
    Upgrade,
    Demolish,
    GoldPayout,
    TechComplete,
    ShopBuy,
    MeleeHit,
    RangedShot,
    MagicShot,
    Explosion,
    SpellCast,
    CastleAlert,
    EndgameHorn,
    Victory,
    Defeat,
    UiClick,
    MeleeArmorHit,
    MeleeSoftHit,
    ArrowSoftHit,
    BulletChassisHit,
    ShellStoneHit,
    ShieldAbsorbHit,
    ShieldBreakHit,
}

/// <summary>Background-music states; the engine crossfades between them.</summary>
public enum BgmState
{
    None = 0,
    Menu = 1,
    March = 2,
    Battle = 3,
    Endgame = 4,
    MarchAlt = 5,
    BattleAlt = 6,
}

/// <summary>
/// Audio engine . Loads the baked asset set from res://assets/audio
/// (manifest + ResourceLoader, with a raw-bytes fallback for a source tree that
/// has not been imported yet), falls back to the built-in synthesizer for
/// anything missing, plays SFX through a priority-managed voice pool and
/// crossfades BGM states. Stays silent in headless mode or when suppressed by
/// probes.
/// </summary>
public partial class AudioEngine : Node
{
    private const int SampleRate = 22050;
    private const int SfxPoolSize = 20;
    private const int ReservedVoiceSlots = 2;
    private const int ReservedMinPriority = 4;
    private const int MaxPendingSfx = 64;
    private const int MaxBusyRetryCount = 4;
    private const int DuckPriority = 4;
    private const double DefaultBgmCrossfadeSeconds = 3.5;
    private const double ColdStartBgmFadeSeconds = 1.6;
    private const double OutcomeBgmFadeSeconds = 1.0;
    private const double CooldownZoneWidthWorld = 600.0;
    private const string AudioRoot = "res://assets/audio";
    private const string ManifestPath = AudioRoot + "/manifest.json";
    private const string SfxBusName = "SFX";
    private const string SfxCombatBusName = "SFX_Combat";
    private const string SfxBuildingBusName = "SFX_Building";
    private const string SfxUiBusName = "SFX_UI";
    private const string SfxAlertBusName = "SFX_Alert";
    private const string BgmBusName = "BGM";
    private const string MasterBusName = "Master";

    private static readonly string[] CombatPanBusNames =
    {
        "SFX_Combat_P0", "SFX_Combat_P1", "SFX_Combat_P2", "SFX_Combat_P3",
        "SFX_Combat_P4", "SFX_Combat_P5", "SFX_Combat_P6",
    };

    private sealed class CueEntry
    {
        public AudioStream[] Variants = Array.Empty<AudioStream>();
        public int LastVariant = -1;
        public float Gain;
        public ulong CooldownMs;
        public float PitchJitter;
        public int MaxVoices = 4;
        public int Priority;
        public bool FromAssets;
        public string Layer = "combat";
    }

    /// <summary>
    /// Fixed pool slot with its own AudioStreamPlayer. A retiring slot keeps IsRetiring=true until its
    /// fade reaches 0 and Stop() runs, so its player is NEVER reused on the same frame it was stolen.
    /// </summary>
    private sealed class Voice
    {
        public AudioStreamPlayer Player = null!;
        public SoundCue Cue;
        public int Priority;
        public ulong StartedMs;
        public float BaseVolumeDb;
        public bool InUse;
        public bool IsRetiring;
        public float FadeOutRemaining;
        public float FadeOutDuration = AudioMixingMath.RetireFadeSeconds;
        public float RetireStartLinear = 1f;
        public double? WorldX;
        public string Layer = "combat";
    }

    private sealed class PendingSfx
    {
        public SoundCue Cue;
        public float PitchScale;
        public float RemainingGameSeconds;
        public double? WorldX;
        public bool HighImportance;
        public string? CooldownGroup;
        public double? CustomCooldownMs;
        public float GainMultiplier;
        public int RetryCount;
    }

    private sealed class BgmActiveTrack
    {
        public AudioStreamPlayer Player = null!;
        public AudioStream Stream = null!;
        public float TargetLinear;
        public double Elapsed;
        public double Duration = DefaultBgmCrossfadeSeconds;
        public float CurrentLinear;
        public bool SmoothStepFade;
    }

    private sealed class BgmFadeSlot
    {
        public AudioStreamPlayer Player = null!;
        public float StartLinear;
        public double Elapsed;
        public double Duration = DefaultBgmCrossfadeSeconds;
    }

    private sealed record BgmAsset(string File, float Gain);

    private sealed record SfxAsset(
        string[] Files,
        float Gain,
        ulong CooldownMs,
        float PitchJitter,
        int MaxVoices,
        int Priority,
        string Layer);

    private sealed record AudioManifest(Dictionary<string, BgmAsset> Bgm, Dictionary<string, SfxAsset> Sfx);

    private readonly Dictionary<SoundCue, CueEntry> _cues = new();
    private readonly Dictionary<(SoundCue Cue, string Group, int ZoneBucket), ulong> _lastPlayMs = new();
    private readonly List<Voice> _voices = new();
    private readonly List<Voice> _retiring = new();
    private readonly List<PendingSfx> _pending = new();
    private readonly Dictionary<BgmState, AudioStream> _bgmStreams = new();
    private readonly Dictionary<BgmState, float> _bgmGains = new();
    private readonly Random _rng = new(0x5EEDC0DE);

    private readonly List<AudioStreamPlayer> _bgmPlayers = new();
    private BgmActiveTrack? _bgmActive;
    private readonly List<BgmFadeSlot> _bgmFades = new();
    private BgmState _bgmState = BgmState.None;
    private bool _suppressed;
    private bool _disabled;
    private bool _gameAudioPaused;
    private bool _windowUnfocused;
    private float _audioTimeScale = 1f;
    private AudioSettings _settings = AudioSettingsStore.Default;
    private bool _hasViewport;
    private double _viewCameraCenterX = 3200.0;
    private float _viewWorldScaleX = 0.58f;
    private float _viewWidth = 1920f;
    private float _viewMinZoom = 0.30f;
    private float _viewMaxZoom = 0.85f;

    // User volume dB and duck/pause/focus offsets are stored separately and summed on the bus.
    private float _sfxUserTargetDb;
    private float _sfxUserCurrentDb;
    private float _bgmUserTargetDb;
    private float _bgmUserCurrentDb;
    private float _bgmPauseOffsetDb;
    private float _bgmFocusOffsetDb;
    private bool _volumesInitialized;

    private float _bgmDuckDb;
    private float _bgmDuckStartDb;
    private float _bgmDuckTargetDb = -7f;
    private double _bgmDuckAttack = 0.035;
    private double _bgmDuckHold = 0.5;
    private double _bgmDuckRelease = 0.7;
    private double _bgmDuckElapsed;
    private bool _bgmDuckActive;

    public AudioSettings CurrentSettings => _settings;

    public BgmState CurrentBgmState => _bgmState;

    public bool IsGameAudioPaused => _gameAudioPaused;

    public float AudioTimeScale => _audioTimeScale;

    public int PendingSfxCount => _pending.Count;

    /// <summary>False forces the synthesized fallback (--audio-assets=off).</summary>
    public bool UseAssetFiles { get; set; } = true;

    /// <summary>True once at least one file asset was decoded.</summary>
    public bool AssetsLoaded { get; private set; }

    public bool IsSuppressed
    {
        get => _suppressed;
        set
        {
            if (_suppressed == value)
            {
                return;
            }

            _suppressed = value;
            if (!_disabled && _bgmPlayers.Count > 0)
            {
                ApplyVolumes();
                RefreshBgmPlayback();
            }
        }
    }

    public override void _Ready()
    {
        _settings = AudioSettingsStore.Load();
        var manifest = LoadManifest(out var manifestError);

        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
        {
            _disabled = true;
            // Headless runs cannot decode audio, but the manifest must still be valid
            // so the smoke log proves the shipped asset set is intact.
            GD.Print(manifest is null
                ? $"[BastionDuel] audio assets unavailable, synthesized fallback in effect: {manifestError}"
                : $"[BastionDuel] audio manifest ok: cues={manifest.Sfx.Count} bgm={manifest.Bgm.Count} files={CountExistingFiles(manifest)}");
            return;
        }

        EnsureBuses();
        BuildSynthFallback();
        if (!UseAssetFiles)
        {
            GD.Print("[BastionDuel] audio assets disabled by --audio-assets=off, using synthesized fallback");
        }
        else if (manifest is null)
        {
            GD.Print($"[BastionDuel] audio assets unavailable, synthesized fallback in effect: {manifestError}");
        }
        else
        {
            ApplyManifest(manifest);
        }

        CreatePlayers();
        ApplyVolumes();
        RefreshBgmPlayback();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationApplicationFocusOut)
        {
            // Window lost focus: duck BGM smoothly to -24 dB over 200 ms and block new SFX.
            _windowUnfocused = true;
            if (!_disabled && _bgmPlayers.Count > 0)
            {
                ApplyVolumes();
            }
        }
        else if (what == NotificationApplicationFocusIn)
        {
            // Focus restored: recover over 300 ms; manual mute still respected via bus mute.
            _windowUnfocused = false;
            if (!_disabled && _bgmPlayers.Count > 0)
            {
                ApplyVolumes();
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_disabled)
        {
            return;
        }

        var dt = Math.Max(0.0, delta);
        SweepFinishedVoices();
        UpdateRetiringVoices(dt);
        UpdatePendingSfx(dt);
        UpdateBgmCrossfades(dt);
        UpdateDuck(dt);
        UpdateSmoothBusVolumes(dt);
    }

    public void ApplySettings(AudioSettings settings)
    {
        _settings = settings;
        if (!_disabled)
        {
            ApplyVolumes();
        }
    }

    /// <summary>Switches background music with an equal-power crossfade (default 3.5 s for 88-136 BPM tracks).</summary>
    public void SetBgmState(BgmState state, double crossfadeSeconds = DefaultBgmCrossfadeSeconds)
    {
        _bgmState = state;
        if (_disabled || _bgmPlayers.Count == 0)
        {
            return;
        }

        if (state == BgmState.None)
        {
            FadeOutBgm(OutcomeBgmFadeSeconds);
        }
        else
        {
            RefreshBgmPlayback(crossfadeSeconds);
        }
    }

    /// <summary>
    /// Game pause / item shop open: BGM eases to -10 dB over 200 ms, pending game-clock timers freeze,
    /// and new combat SFX are not dispatched (UI clicks on the pause panel still work).
    /// </summary>
    public void SetGameAudioPaused(bool paused)
    {
        _gameAudioPaused = paused;
    }

    /// <summary>Synchronizes game speed multiplier (1.0 / 1.5 / 2.0) for delayed SFX timers.</summary>
    public void SetAudioTimeScale(float scale)
    {
        _audioTimeScale = Math.Clamp(scale, 0.1f, 4f);
    }

    /// <summary>
    /// Resets per-battle audio state: clears delayed queue and cooldown history, fades all active SFX
    /// out within 40 ms (retiring list, never hard Stop), and clears ducking. Called on StartMatch / ShowMenu.
    /// </summary>
    public void ResetBattleAudio()
    {
        _pending.Clear();
        _lastPlayMs.Clear();
        foreach (var voice in _voices)
        {
            if (voice.InUse)
            {
                RetireVoice(voice, AudioMixingMath.ResetFadeSeconds);
            }
        }

        _bgmDuckActive = false;
        _bgmDuckDb = 0f;
        _bgmDuckElapsed = 0.0;
        if (!_disabled && _bgmPlayers.Count > 0)
        {
            ApplyBgmBusVolume();
        }
    }

    /// <summary>
    /// Auditions a representative combat sound at the requested (pending) SFX volume without changing
    /// saved settings or muting state. Uses a self-cleaning one-shot player outside the combat voice pool.
    /// </summary>
    public void PreviewSfx(float previewSfxVolume, float pitchScale = 1f)
    {
        if (_disabled || _suppressed || !_cues.TryGetValue(SoundCue.MeleeHit, out var entry) || entry.Variants.Length == 0)
        {
            return;
        }

        var effectiveVol = Math.Clamp(previewSfxVolume, 0.05f, 1f);
        var busMuted = _settings.Muted || _settings.SfxVolume <= 0.001f || _windowUnfocused;
        float previewLinear;
        if (busMuted)
        {
            previewLinear = AudioMixingMath.ComputeSfxGainFromVolume(effectiveVol) * entry.Gain;
        }
        else
        {
            // Compensate for the current (saved) SFX bus gain so the audition reflects pending volume.
            var busGain = Math.Max(0.05f, AudioMixingMath.ComputeSfxGainFromVolume(_settings.SfxVolume));
            previewLinear = AudioMixingMath.ComputeSfxGainFromVolume(effectiveVol) / busGain * entry.Gain;
        }

        var player = new AudioStreamPlayer
        {
            Name = "PreviewSfxOneShot",
            Bus = busMuted ? MasterBusName : SfxUiBusName,
            Stream = entry.Variants[NextVariant(entry)],
            VolumeDb = AudioMixingMath.LinearToDb(Math.Clamp(previewLinear, 0.01f, 1.4f)),
            PitchScale = Math.Clamp(pitchScale, 0.5f, 2f),
        };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    /// <summary>Updates the active RTS camera viewport for spatial SFX culling and panning.</summary>
    public void SetAudioViewport(double cameraCenterX, float worldScaleX, float viewportWidth, float minZoom, float maxZoom)
    {
        _hasViewport = true;
        _viewCameraCenterX = cameraCenterX;
        _viewWorldScaleX = worldScaleX;
        _viewWidth = viewportWidth;
        _viewMinZoom = minZoom;
        _viewMaxZoom = maxZoom;
    }

    public void PlaySfx(
        SoundCue cue,
        float pitchScale = 1f,
        string? cooldownGroup = null,
        double? customCooldownMs = null,
        float gainMultiplier = 1f)
    {
        if (!PlaySfxInternal(cue, pitchScale, gainMultiplier, pan: 0f, worldX: null, highImportance: false, cooldownGroup, customCooldownMs))
        {
            QueueBusyRetry(cue, worldX: null, pitchScale, highImportance: false, cooldownGroup, customCooldownMs, gainMultiplier);
        }
    }

    /// <summary>
    /// Plays a battlefield SFX positioned at a world X coordinate: culls far off-screen noise,
    /// scales gain with viewport depth and zoom, and picks one of 7 pan sub-buses on SFX_Combat.
    /// </summary>
    public void PlaySfxWorld(
        SoundCue cue,
        double worldX,
        float pitchScale = 1f,
        bool highImportance = false,
        string? cooldownGroup = null,
        double? customCooldownMs = null,
        float gainMultiplier = 1f)
    {
        if (!TryPlaySfxWorld(cue, worldX, pitchScale, highImportance, cooldownGroup, customCooldownMs, gainMultiplier))
        {
            QueueBusyRetry(cue, worldX, pitchScale, highImportance, cooldownGroup, customCooldownMs, gainMultiplier);
        }
    }

    /// <summary>Runs spatial culling/gain/pan then tries to play. Returns true only when pool is busy and a retry makes sense.</summary>
    private bool TryPlaySfxWorld(
        SoundCue cue,
        double worldX,
        float pitchScale,
        bool highImportance,
        string? cooldownGroup,
        double? customCooldownMs,
        float gainMultiplier)
    {
        if (!_hasViewport)
        {
            return PlaySfxInternal(cue, pitchScale, gainMultiplier, pan: 0f, worldX: worldX, highImportance, cooldownGroup, customCooldownMs);
        }

        if (!UnitAnimationTiming.ComputeSpatialSfxMix(
                worldX,
                _viewCameraCenterX,
                _viewWorldScaleX,
                _viewWidth,
                _viewMinZoom,
                _viewMaxZoom,
                highImportance,
                out var spatialGain,
                out var pan))
        {
            return false;
        }

        return PlaySfxInternal(cue, pitchScale, spatialGain * gainMultiplier, pan, worldX, highImportance, cooldownGroup, customCooldownMs);
    }

    /// <summary>Returns true only when the pool is momentarily busy/stealing (retry after retire fade is worthwhile).</summary>
    private bool PlaySfxInternal(
        SoundCue cue,
        float pitchScale,
        float gainMultiplier,
        float pan,
        double? worldX,
        bool highImportance,
        string? cooldownGroup,
        double? customCooldownMs)
    {
        if (_disabled || _suppressed || _settings.Muted || _settings.SfxVolume <= 0.001f || _windowUnfocused)
        {
            return false;
        }

        if (!_cues.TryGetValue(cue, out var entry) || entry.Variants.Length == 0 || _voices.Count == 0)
        {
            return false;
        }

        var isCombatLayer = entry.Layer is "combat" or "spell" || IsCombatCue(cue);
        if (_gameAudioPaused && isCombatLayer)
        {
            return false;
        }

        var effectivePriority = highImportance ? Math.Max(2, entry.Priority) : entry.Priority;
        var isRoutineCombat = effectivePriority <= 2 && IsCombatCue(cue);
        var activeCombat = isRoutineCombat ? CountActiveCombatVoices() : 0;
        var baseCooldownMs = (ulong)Math.Max(0.0, customCooldownMs ?? entry.CooldownMs);
        // highImportance never widens cooldown via crowd pressure, but still obeys base/group cooldown.
        var effectiveCooldown = isRoutineCombat && !highImportance
            ? UnitAnimationTiming.ComputeCrowdCooldownMs(baseCooldownMs, activeCombat)
            : baseCooldownMs;

        var key = (cue, cooldownGroup ?? string.Empty, AudioMixingMath.ComputeCooldownZoneBucket(worldX, CooldownZoneWidthWorld));
        var now = Time.GetTicksMsec();
        if (effectiveCooldown > 0 && _lastPlayMs.TryGetValue(key, out var last) && now - last < effectiveCooldown)
        {
            return false;
        }

        var (voice, retryLater) = AcquireVoice(cue, entry, effectivePriority, isRoutineCombat);
        if (voice is null)
        {
            return retryLater;
        }

        var crowdGain = isRoutineCombat ? UnitAnimationTiming.ComputeCrowdSfxGain(activeCombat) : 1f;
        var finalGain = Math.Clamp(entry.Gain * gainMultiplier * crowdGain, 0.01f, 1.5f);
        var volumeDb = AudioMixingMath.LinearToDb(finalGain);

        _lastPlayMs[key] = now;
        voice.Player.Bus = SelectBusForEntry(entry, cue, pan);
        voice.Player.Stream = entry.Variants[NextVariant(entry)];
        voice.BaseVolumeDb = volumeDb;
        voice.Player.VolumeDb = volumeDb;
        var jitter = entry.PitchJitter <= 0f ? 1f : 1f + (float)(_rng.NextDouble() * 2.0 - 1.0) * entry.PitchJitter;
        voice.Player.PitchScale = Math.Clamp(pitchScale * jitter, 0.5f, 2f);
        voice.Cue = cue;
        voice.Priority = effectivePriority;
        voice.StartedMs = now;
        voice.InUse = true;
        voice.IsRetiring = false;
        voice.FadeOutRemaining = 0f;
        voice.WorldX = worldX;
        voice.Layer = entry.Layer;
        voice.Player.Play();

        if (cue is SoundCue.Victory or SoundCue.Defeat)
        {
            StartDuck(-10f, attackSeconds: 0.08, holdSeconds: 1.5, releaseSeconds: 1.2);
        }
        else if (entry.Priority >= DuckPriority || entry.Layer is "alert" or "stinger")
        {
            StartDuck(-7f, attackSeconds: 0.035, holdSeconds: 0.5, releaseSeconds: 0.7);
        }

        return false;
    }

    /// <summary>Queues a cue in game seconds (follows 1.5x/2x speed and freezes while game-audio paused).</summary>
    public void PlaySfxDelayed(
        SoundCue cue,
        double delaySeconds,
        float pitchScale = 1f,
        string? cooldownGroup = null,
        double? customCooldownMs = null,
        float gainMultiplier = 1f)
    {
        if (_disabled || _suppressed)
        {
            return;
        }

        if (delaySeconds <= 0.0)
        {
            PlaySfx(cue, pitchScale, cooldownGroup, customCooldownMs, gainMultiplier);
            return;
        }

        _pending.Add(new PendingSfx
        {
            Cue = cue,
            PitchScale = pitchScale,
            RemainingGameSeconds = (float)delaySeconds,
            CooldownGroup = cooldownGroup,
            CustomCooldownMs = customCooldownMs,
            GainMultiplier = gainMultiplier,
        });
    }

    /// <summary>Queues a world-positioned cue in game seconds (projectile/mortar impact).</summary>
    public void PlaySfxWorldDelayed(
        SoundCue cue,
        double worldX,
        double delaySeconds,
        float pitchScale = 1f,
        bool highImportance = false,
        string? cooldownGroup = null,
        double? customCooldownMs = null,
        float gainMultiplier = 1f)
    {
        if (_disabled || _suppressed)
        {
            return;
        }

        if (delaySeconds <= 0.0)
        {
            PlaySfxWorld(cue, worldX, pitchScale, highImportance, cooldownGroup, customCooldownMs, gainMultiplier);
            return;
        }

        _pending.Add(new PendingSfx
        {
            Cue = cue,
            PitchScale = pitchScale,
            RemainingGameSeconds = (float)delaySeconds,
            WorldX = worldX,
            HighImportance = highImportance,
            CooldownGroup = cooldownGroup,
            CustomCooldownMs = customCooldownMs,
            GainMultiplier = gainMultiplier,
        });
    }

    private void UpdatePendingSfx(double dt)
    {
        if (_pending.Count == 0)
        {
            return;
        }

        // FIFO order, game-clock timers: paused freezes countdown so pending never fire mid-pause.
        for (var i = 0; i < _pending.Count; i++)
        {
            var pending = _pending[i];
            pending.RemainingGameSeconds = AudioMixingMath.AdvancePendingGameSeconds(
                pending.RemainingGameSeconds,
                dt,
                _audioTimeScale,
                _gameAudioPaused || _windowUnfocused);
            if (pending.RemainingGameSeconds > 0f)
            {
                continue;
            }

            bool retryLater;
            if (pending.WorldX is double wx)
            {
                retryLater = TryPlaySfxWorld(pending.Cue, wx, pending.PitchScale, pending.HighImportance, pending.CooldownGroup, pending.CustomCooldownMs, pending.GainMultiplier);
            }
            else
            {
                retryLater = PlaySfxInternal(pending.Cue, pending.PitchScale, pending.GainMultiplier, pan: 0f, worldX: null, pending.HighImportance, pending.CooldownGroup, pending.CustomCooldownMs);
            }

            // Pool momentarily full (e.g. retiring fade in flight or a lower-priority victim fading out): retry shortly.
            if (retryLater && pending.RetryCount < MaxBusyRetryCount && !_gameAudioPaused && !_windowUnfocused)
            {
                pending.RetryCount++;
                pending.RemainingGameSeconds = ComputeBusyRetryGameSeconds();
                continue;
            }

            _pending.RemoveAt(i);
            i--;
        }
    }

    private void QueueBusyRetry(
        SoundCue cue,
        double? worldX,
        float pitchScale,
        bool highImportance,
        string? cooldownGroup,
        double? customCooldownMs,
        float gainMultiplier)
    {
        if (_pending.Count >= MaxPendingSfx || _gameAudioPaused || _windowUnfocused || _disabled || _suppressed)
        {
            return;
        }

        _pending.Add(new PendingSfx
        {
            Cue = cue,
            PitchScale = pitchScale,
            RemainingGameSeconds = ComputeBusyRetryGameSeconds(),
            WorldX = worldX,
            HighImportance = highImportance,
            CooldownGroup = cooldownGroup,
            CustomCooldownMs = customCooldownMs,
            GainMultiplier = gainMultiplier,
            RetryCount = 1,
        });
    }

    private static float ComputeBusyRetryGameSeconds() =>
        AudioMixingMath.RetireFadeSeconds + 0.015f;

    private static bool IsCombatCue(SoundCue cue) =>
        cue is SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot or SoundCue.Explosion or SoundCue.SpellCast
            or SoundCue.MeleeArmorHit or SoundCue.MeleeSoftHit or SoundCue.ArrowSoftHit or SoundCue.BulletChassisHit
            or SoundCue.ShellStoneHit or SoundCue.ShieldAbsorbHit or SoundCue.ShieldBreakHit;

    private int CountActiveCombatVoices()
    {
        var count = 0;
        var halfVisible = _viewWidth / (2.0 * Math.Max(0.05, _viewWorldScaleX));
        for (var i = 0; i < _voices.Count; i++)
        {
            var voice = _voices[i];
            if (!voice.InUse || !voice.Player.Playing || !IsCombatCue(voice.Cue))
            {
                continue;
            }

            // Only count voices within +-1.2x half-viewport so offscreen battles never dilute crowd gain.
            if (_hasViewport && voice.WorldX is double wx && Math.Abs(wx - _viewCameraCenterX) > halfVisible * 1.2)
            {
                continue;
            }

            count++;
        }

        return count;
    }

    private static string SelectBusForEntry(CueEntry entry, SoundCue cue, float pan)
    {
        if (cue == SoundCue.TechComplete)
        {
            return SfxAlertBusName;
        }

        switch (entry.Layer)
        {
            case "combat":
            case "spell":
            {
                var bucket = AudioMixingMath.ResolvePanBucket(pan, out _);
                return CombatPanBusNames[bucket];
            }
            case "ui":
                return SfxUiBusName;
            case "alert":
            case "stinger":
                return SfxAlertBusName;
            default:
                return SfxBuildingBusName;
        }
    }

    private (Voice? Voice, bool RetryLater) AcquireVoice(SoundCue cue, CueEntry entry, int effectivePriority, bool isRoutineCombat)
    {
        var sameCue = 0;
        Voice? oldestSame = null;
        var activeVoices = new List<Voice>(_voices.Count);
        foreach (var voice in _voices)
        {
            // Only genuinely sounding voices count toward maxVoices and stealing candidates; finished/zombie or
            // mid-retire slots never enter candidates, keeping candidates and activeVoices index-aligned.
            if (!AudioMixingMath.CountsAsActiveVoice(voice.InUse, voice.IsRetiring, voice.Player.Playing))
            {
                continue;
            }

            activeVoices.Add(voice);
            if (voice.Cue == cue)
            {
                sameCue++;
                if (oldestSame is null || voice.StartedMs < oldestSame.StartedMs)
                {
                    oldestSame = voice;
                }
            }
        }

        if (sameCue >= entry.MaxVoices && isRoutineCombat)
        {
            // Routine combat overflow politely drops instead of chopping an active tail.
            return (null, false);
        }

        var candidates = new List<AudioMixingMath.VoiceCandidate>(activeVoices.Count);
        foreach (var v in activeVoices)
        {
            candidates.Add(new AudioMixingMath.VoiceCandidate(v.Priority, v.StartedMs));
        }

        // Applies reserve-slot soft cap (priority >= ReservedMinPriority) and strict lower-priority stealing rules.
        var decision = AudioMixingMath.DecideVoiceAllocation(
            candidates,
            SfxPoolSize,
            ReservedVoiceSlots,
            effectivePriority,
            ReservedMinPriority);
        if (!decision.CanPlay)
        {
            return (null, false);
        }

        // Prefer a truly free physical slot (neither active nor mid-retire). Never kill a healthy voice to free one.
        var freeSlot = FindFreeSlot();
        if (freeSlot is not null)
        {
            if (sameCue >= entry.MaxVoices && oldestSame is not null)
            {
                // Per-cue cap reached: fade oldest same-cue tail out over 30 ms on its own player while new plays on free slot.
                RetireVoice(oldestSame, AudioMixingMath.RetireFadeSeconds);
            }

            return (freeSlot, false);
        }

        // No physical slot free right now. If stealing a strictly lower-priority victim is allowed, fade that victim out
        // (never hard-cut, never reuse its player this frame) and signal the caller to retry after the fade instead of
        // dropping both old and new sounds.
        if (decision.VictimIndex >= 0 && decision.VictimIndex < activeVoices.Count)
        {
            RetireVoice(activeVoices[decision.VictimIndex], AudioMixingMath.RetireFadeSeconds);
        }

        return (null, true);
    }

    private void SweepFinishedVoices()
    {
        foreach (var voice in _voices)
        {
            if (AudioMixingMath.ShouldReleaseVoice(voice.InUse, voice.IsRetiring, voice.Player.Playing))
            {
                ReleaseVoiceSlot(voice);
            }
        }
    }

    private void ReleaseVoiceSlot(Voice voice)
    {
        if (voice.IsRetiring)
        {
            return;
        }

        voice.InUse = false;
        voice.Player.VolumeDb = -80f;
        voice.Priority = 0;
        voice.WorldX = null;
    }

    private Voice? FindFreeSlot()
    {
        foreach (var voice in _voices)
        {
            if (!voice.InUse && !voice.IsRetiring)
            {
                return voice;
            }
        }

        return null;
    }

    private void RetireVoice(Voice voice, float durationSeconds)
    {
        var db = voice.Player.VolumeDb;
        var currentLinear = db <= -79f ? 0f : MathF.Pow(10f, db / 20f);
        voice.InUse = false;
        voice.WorldX = null;
        voice.RetireStartLinear = Math.Clamp(currentLinear, 0.0001f, 4f);
        voice.FadeOutDuration = MathF.Max(0.005f, durationSeconds);
        voice.FadeOutRemaining = voice.FadeOutDuration;
        if (!voice.IsRetiring)
        {
            voice.IsRetiring = true;
            _retiring.Add(voice);
        }
    }

    private void UpdateRetiringVoices(double dt)
    {
        for (var i = _retiring.Count - 1; i >= 0; i--)
        {
            var voice = _retiring[i];
            voice.FadeOutRemaining -= (float)dt;
            if (voice.FadeOutRemaining <= 0f)
            {
                voice.Player.Stop();
                voice.Player.VolumeDb = -80f;
                voice.FadeOutRemaining = 0f;
                voice.IsRetiring = false;
                _retiring.RemoveAt(i);
                continue;
            }

            var amp = AudioMixingMath.ComputeRetireAmplitude(voice.FadeOutRemaining, voice.FadeOutDuration);
            voice.Player.VolumeDb = AudioMixingMath.LinearToDb(MathF.Max(0.0001f, voice.RetireStartLinear * amp));
        }
    }

    private int NextVariant(CueEntry entry)
    {
        var count = entry.Variants.Length;
        if (count == 1)
        {
            entry.LastVariant = 0;
            return 0;
        }

        // Never repeat the variant that just played.
        var index = _rng.Next(count - 1);
        if (entry.LastVariant >= 0 && index >= entry.LastVariant)
        {
            index++;
        }

        entry.LastVariant = index;
        return index;
    }

    private void CreatePlayers()
    {
        for (var i = 0; i < SfxPoolSize; i++)
        {
            var player = new AudioStreamPlayer { Name = $"Sfx{i}", Bus = SfxUiBusName, VolumeDb = -80f };
            AddChild(player);
            var voice = new Voice { Player = player };
            player.Finished += () =>
            {
                if (!voice.IsRetiring)
                {
                    ReleaseVoiceSlot(voice);
                }
            };
            _voices.Add(voice);
        }

        for (var i = 0; i < 4; i++)
        {
            var player = new AudioStreamPlayer { Name = $"Bgm{i}", Bus = BgmBusName, VolumeDb = -80f };
            AddChild(player);
            _bgmPlayers.Add(player);
        }
    }

    private static void EnsureBuses()
    {
        // Master gets a final safety limiter at -1.0 dBFS so no combination of sub-buses clips output.
        var masterIndex = AudioServer.GetBusIndex(MasterBusName);
        if (masterIndex >= 0)
        {
            EnsureLimiter(masterIndex, -1.0f);
        }

        // BGM masters are lossless -18 LUFS with natural dynamics; do NOT run a -18 dB / 2:1 compressor
        // directly on them (it squeezed normal musical level, added pumping/grit, and dulled transients).
        // Master -1.0 dB limiter remains as safety net for two-track crossfade overlap.
        EnsureBus(BgmBusName, MasterBusName);

        EnsureBus(SfxBusName, MasterBusName);
        var combat = EnsureBus(SfxCombatBusName, SfxBusName);
        EnsureCompressor(combat, threshold: -10f, ratio: 1.5f, attackUs: 15000f, releaseMs: 90f);
        EnsureLimiter(combat, -1.5f);

        for (var i = 0; i < CombatPanBusNames.Length && i < AudioMixingMath.PanBusCount; i++)
        {
            var panBus = EnsureBus(CombatPanBusNames[i], SfxCombatBusName);
            EnsurePanner(panBus, AudioMixingMath.PanBusValues[i]);
        }

        // Non-combat buses stay out of the combat compressor chain (centered, no reverb).
        EnsureBus(SfxBuildingBusName, SfxBusName);
        EnsureBus(SfxUiBusName, SfxBusName);
        EnsureBus(SfxAlertBusName, SfxBusName);
    }

    private static int EnsureBus(string name, string send)
    {
        var index = AudioServer.GetBusIndex(name);
        if (index < 0)
        {
            AudioServer.AddBus();
            index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, name);
        }

        // Idempotent even when bus already exists: verify send & base volume rather than returning early.
        AudioServer.SetBusSend(index, send);
        AudioServer.SetBusVolumeDb(index, 0f);
        return index;
    }

    private static void EnsureCompressor(int index, float threshold, float ratio, float attackUs, float releaseMs)
    {
        AudioEffectCompressor? effect = null;
        for (var i = 0; i < AudioServer.GetBusEffectCount(index); i++)
        {
            if (AudioServer.GetBusEffect(index, i) is AudioEffectCompressor existing)
            {
                effect = existing;
                break;
            }
        }

        effect ??= new AudioEffectCompressor();
        effect.Threshold = threshold;
        effect.Ratio = ratio;
        effect.AttackUs = attackUs;
        effect.ReleaseMs = releaseMs;
        effect.Gain = 0f;
        effect.Mix = 1f;
        if (!BusHasEffectInstance(index, effect))
        {
            AudioServer.AddBusEffect(index, effect);
        }
    }

    private static void EnsureLimiter(int index, float ceilingDb)
    {
        AudioEffectHardLimiter? effect = null;
        for (var i = 0; i < AudioServer.GetBusEffectCount(index); i++)
        {
            if (AudioServer.GetBusEffect(index, i) is AudioEffectHardLimiter existing)
            {
                effect = existing;
                break;
            }
        }

        effect ??= new AudioEffectHardLimiter();
        effect.CeilingDb = ceilingDb;
        if (!BusHasEffectInstance(index, effect))
        {
            AudioServer.AddBusEffect(index, effect);
        }
    }

    private static void EnsurePanner(int index, float pan)
    {
        AudioEffectPanner? effect = null;
        for (var i = 0; i < AudioServer.GetBusEffectCount(index); i++)
        {
            if (AudioServer.GetBusEffect(index, i) is AudioEffectPanner existing)
            {
                effect = existing;
                break;
            }
        }

        effect ??= new AudioEffectPanner();
        effect.Pan = pan;
        if (!BusHasEffectInstance(index, effect))
        {
            AudioServer.AddBusEffect(index, effect);
        }
    }

    private static bool BusHasEffectInstance(int busIndex, AudioEffect effect)
    {
        for (var i = 0; i < AudioServer.GetBusEffectCount(busIndex); i++)
        {
            if (ReferenceEquals(AudioServer.GetBusEffect(busIndex, i), effect))
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyVolumes()
    {
        if (_disabled)
        {
            return;
        }

        _sfxUserTargetDb = AudioMixingMath.LinearToDb(AudioMixingMath.ComputeSfxGainFromVolume(_settings.SfxVolume));
        _bgmUserTargetDb = AudioMixingMath.LinearToDb(AudioMixingMath.ComputeBgmGainFromVolume(_settings.BgmVolume));
        if (!_volumesInitialized)
        {
            _sfxUserCurrentDb = _sfxUserTargetDb;
            _bgmUserCurrentDb = _bgmUserTargetDb;
            _bgmPauseOffsetDb = _gameAudioPaused ? -10f : 0f;
            _bgmFocusOffsetDb = _windowUnfocused ? -24f : 0f;
            _volumesInitialized = true;
        }

        var sfxIndex = AudioServer.GetBusIndex(SfxBusName);
        if (sfxIndex >= 0)
        {
            AudioServer.SetBusMute(sfxIndex, _settings.Muted || _settings.SfxVolume <= 0.001f || _suppressed || _windowUnfocused);
            AudioServer.SetBusVolumeDb(sfxIndex, _sfxUserCurrentDb);
        }

        ApplyBgmBusVolume();
    }

    private void ApplyBgmBusVolume()
    {
        var index = AudioServer.GetBusIndex(BgmBusName);
        if (index < 0)
        {
            return;
        }

        // Mute bus instead of stopping playback so unmuting resumes in the same bar.
        AudioServer.SetBusMute(index, _settings.Muted || _settings.BgmVolume <= 0.001f || _suppressed);
        AudioServer.SetBusVolumeDb(index, _bgmUserCurrentDb + _bgmDuckDb + _bgmPauseOffsetDb + _bgmFocusOffsetDb);
    }

    private void UpdateSmoothBusVolumes(double dt)
    {
        if (_bgmPlayers.Count == 0)
        {
            return;
        }

        _sfxUserCurrentDb = AudioMixingMath.StepVolumeDb(_sfxUserCurrentDb, _sfxUserTargetDb, dt, rampSeconds: 0.15);
        _bgmUserCurrentDb = AudioMixingMath.StepVolumeDb(_bgmUserCurrentDb, _bgmUserTargetDb, dt, rampSeconds: 0.15);
        _bgmPauseOffsetDb = AudioMixingMath.StepVolumeDb(
            _bgmPauseOffsetDb, _gameAudioPaused ? -10f : 0f, dt, rampSeconds: 0.2);
        _bgmFocusOffsetDb = AudioMixingMath.StepVolumeDb(
            _bgmFocusOffsetDb, _windowUnfocused ? -24f : 0f, dt, rampSeconds: _windowUnfocused ? 0.2 : 0.3);

        var sfxIndex = AudioServer.GetBusIndex(SfxBusName);
        if (sfxIndex >= 0)
        {
            AudioServer.SetBusVolumeDb(sfxIndex, _sfxUserCurrentDb);
        }

        ApplyBgmBusVolume();
    }

    private void RefreshBgmPlayback(double crossfadeSeconds = DefaultBgmCrossfadeSeconds)
    {
        if (_bgmPlayers.Count == 0)
        {
            return;
        }

        if (_suppressed || _bgmState == BgmState.None || !_bgmStreams.TryGetValue(_bgmState, out var stream))
        {
            if (_bgmActive is not null)
            {
                FadeOutBgm(OutcomeBgmFadeSeconds);
            }

            return;
        }

        var gain = _bgmGains.GetValueOrDefault(_bgmState, 1f);
        if (_bgmActive is not null && _bgmActive.Player.Playing && ReferenceEquals(_bgmActive.Stream, stream))
        {
            // Already playing the right track (even if muted): keep position & gain.
            _bgmActive.TargetLinear = gain;
            return;
        }

        var coldStart = !IsAnyBgmSounding();
        StartBgm(stream, gain, coldStart ? ColdStartBgmFadeSeconds : crossfadeSeconds, smoothStepFade: coldStart);
    }

    private bool IsAnyBgmSounding()
    {
        if (_bgmActive is not null && _bgmActive.Player.Playing)
        {
            return true;
        }

        foreach (var fade in _bgmFades)
        {
            if (fade.Player.Playing)
            {
                return true;
            }
        }

        return false;
    }

    public void FadeOutBgm(double fadeSeconds = OutcomeBgmFadeSeconds)
    {
        if (_bgmActive is null)
        {
            return;
        }

        BeginFadeSlot(_bgmActive.Player, _bgmActive.CurrentLinear, Math.Max(0.05, fadeSeconds));
        _bgmActive = null;
    }

    private void StartBgm(AudioStream stream, float targetLinearGain, double crossfadeSeconds, bool smoothStepFade = false)
    {
        var duration = Math.Max(0.05, crossfadeSeconds);
        var next = PickUnusedBgmPlayer();
        if (next is null)
        {
            return;
        }

        // Retire previous active track into an independent fade slot from its CURRENT actual linear gain;
        // never Stop() an in-progress fade slot to make room (only reclaim in 4-track overflow).
        if (_bgmActive is not null)
        {
            var prev = _bgmActive;
            _bgmActive = null;
            if (prev.Player.Playing)
            {
                BeginFadeSlot(prev.Player, prev.CurrentLinear, duration);
            }
            else
            {
                prev.Player.Stop();
            }
        }

        next.Stream = stream;
        next.VolumeDb = -80f;
        next.Play();
        GD.Print($"[BastionDuel] bgm track play: state={_bgmState} length={stream.GetLength():0.00}s fade={duration:0.00}s smooth={smoothStepFade}");
        _bgmActive = new BgmActiveTrack
        {
            Player = next,
            Stream = stream,
            TargetLinear = targetLinearGain,
            Elapsed = 0.0,
            Duration = duration,
            CurrentLinear = 0f,
            SmoothStepFade = smoothStepFade,
        };
        ApplyBgmBusVolume();
    }

    private AudioStreamPlayer? PickUnusedBgmPlayer()
    {
        foreach (var player in _bgmPlayers)
        {
            var usedByActive = _bgmActive is not null && ReferenceEquals(player, _bgmActive.Player);
            if (usedByActive)
            {
                continue;
            }

            var usedByFade = false;
            foreach (var fade in _bgmFades)
            {
                if (ReferenceEquals(player, fade.Player))
                {
                    usedByFade = true;
                    break;
                }
            }

            if (!usedByFade)
            {
                return player;
            }
        }

        // 4 players all busy (1 active + 3 fades): reclaim the oldest fade only as a last resort.
        if (_bgmFades.Count > 0)
        {
            var oldestIndex = 0;
            for (var i = 1; i < _bgmFades.Count; i++)
            {
                if (_bgmFades[i].Elapsed > _bgmFades[oldestIndex].Elapsed)
                {
                    oldestIndex = i;
                }
            }

            var oldest = _bgmFades[oldestIndex];
            oldest.Player.Stop();
            oldest.Player.VolumeDb = -80f;
            _bgmFades.RemoveAt(oldestIndex);
            return oldest.Player;
        }

        return null;
    }

    private void BeginFadeSlot(AudioStreamPlayer player, float startLinear, double duration)
    {
        // If this player was already fading (should not happen since we pick unused), merge cleanly.
        for (var i = _bgmFades.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_bgmFades[i].Player, player))
            {
                _bgmFades.RemoveAt(i);
            }
        }

        _bgmFades.Add(new BgmFadeSlot
        {
            Player = player,
            StartLinear = Math.Max(0f, startLinear),
            Elapsed = 0.0,
            Duration = Math.Max(0.05, duration),
        });
    }

    private void UpdateBgmCrossfades(double dt)
    {
        if (_bgmActive is not null)
        {
            _bgmActive.Elapsed += dt;
            var u = Math.Clamp(_bgmActive.Elapsed / _bgmActive.Duration, 0.0, 1.0);
            float gainB;
            if (_bgmActive.SmoothStepFade)
            {
                gainB = AudioMixingMath.ComputeSmoothstep01(u);
            }
            else
            {
                AudioMixingMath.ComputeEqualPowerGains(u, out _, out gainB);
            }

            _bgmActive.CurrentLinear = _bgmActive.TargetLinear * gainB;
            _bgmActive.Player.VolumeDb = AudioMixingMath.LinearToDb(Math.Max(0.0001f, _bgmActive.CurrentLinear));
        }

        for (var i = _bgmFades.Count - 1; i >= 0; i--)
        {
            var fade = _bgmFades[i];
            fade.Elapsed += dt;
            var u = Math.Clamp(fade.Elapsed / fade.Duration, 0.0, 1.0);
            if (u >= 1.0)
            {
                fade.Player.Stop();
                fade.Player.VolumeDb = -80f;
                _bgmFades.RemoveAt(i);
                continue;
            }

            AudioMixingMath.ComputeEqualPowerGains(u, out var gainA, out _);
            var linear = fade.StartLinear * gainA;
            fade.Player.VolumeDb = AudioMixingMath.LinearToDb(Math.Max(0.0001f, linear));
        }
    }

    private void StartDuck(float targetDb, double attackSeconds, double holdSeconds, double releaseSeconds)
    {
        if (!_bgmDuckActive || targetDb <= _bgmDuckDb)
        {
            // Restart envelope from CURRENT smoothed dB (never jumps in one frame).
            _bgmDuckStartDb = _bgmDuckDb;
            _bgmDuckTargetDb = targetDb;
            _bgmDuckAttack = attackSeconds;
            _bgmDuckHold = holdSeconds;
            _bgmDuckRelease = releaseSeconds;
            _bgmDuckElapsed = 0.0;
            _bgmDuckActive = true;
            return;
        }

        // A deeper duck is already active: hold that deeper level longer instead of lifting it upward.
        _bgmDuckElapsed = Math.Min(_bgmDuckElapsed, _bgmDuckAttack);
        _bgmDuckHold = Math.Max(_bgmDuckHold, holdSeconds);
    }

    private void UpdateDuck(double dt)
    {
        if (!_bgmDuckActive)
        {
            _bgmDuckDb = 0f;
            return;
        }

        _bgmDuckElapsed += dt;
        var total = _bgmDuckAttack + _bgmDuckHold + _bgmDuckRelease;
        if (_bgmDuckElapsed >= total)
        {
            _bgmDuckDb = 0f;
            _bgmDuckActive = false;
            return;
        }

        _bgmDuckDb = AudioMixingMath.ComputeDuckEnvelopeDb(
            _bgmDuckElapsed, _bgmDuckStartDb, _bgmDuckTargetDb, _bgmDuckAttack, _bgmDuckHold, _bgmDuckRelease);
    }

    // ---------------------------------------------------------------------
    // Asset manifest
    // ---------------------------------------------------------------------

    private static AudioManifest? LoadManifest(out string error)
    {
        error = string.Empty;
        if (!Godot.FileAccess.FileExists(ManifestPath))
        {
            error = "manifest.json not found";
            return null;
        }

        var text = Godot.FileAccess.GetFileAsString(ManifestPath);
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "manifest.json is empty";
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var bgm = new Dictionary<string, BgmAsset>(StringComparer.OrdinalIgnoreCase);
            var sfx = new Dictionary<string, SfxAsset>(StringComparer.Ordinal);

            if (root.TryGetProperty("bgm", out var bgmEl) && bgmEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in bgmEl.EnumerateObject())
                {
                    var file = ReadString(prop.Value, "file");
                    if (file.Length == 0)
                    {
                        continue;
                    }

                    bgm[prop.Name] = new BgmAsset(file, ReadFloat(prop.Value, "gain", 1f));
                }
            }

            if (root.TryGetProperty("sfx", out var sfxEl) && sfxEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in sfxEl.EnumerateObject())
                {
                    var files = new List<string>();
                    if (prop.Value.TryGetProperty("files", out var filesEl) && filesEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in filesEl.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } file)
                            {
                                files.Add(file);
                            }
                        }
                    }

                    if (files.Count == 0)
                    {
                        continue;
                    }

                    var layer = ReadString(prop.Value, "layer");
                    sfx[prop.Name] = new SfxAsset(
                        files.ToArray(),
                        ReadFloat(prop.Value, "gain", 0.8f),
                        (ulong)Math.Clamp(ReadFloat(prop.Value, "cooldownMs", 60f), 0f, 10000f),
                        ReadFloat(prop.Value, "pitchJitter", 0f),
                        (int)ReadFloat(prop.Value, "maxVoices", 4f),
                        (int)ReadFloat(prop.Value, "priority", 1f),
                        layer.Length > 0 ? layer : "combat");
                }
            }

            return new AudioManifest(bgm, sfx);
        }
        catch (JsonException ex)
        {
            error = "manifest.json is not valid JSON: " + ex.Message;
            return null;
        }
    }

    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static float ReadFloat(JsonElement element, string name, float fallback) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? (float)value.GetDouble()
            : fallback;

    private static int CountExistingFiles(AudioManifest manifest)
    {
        var count = 0;
        foreach (var entry in manifest.Bgm.Values)
        {
            if (Godot.FileAccess.FileExists($"{AudioRoot}/{entry.File}"))
            {
                count++;
            }
        }

        foreach (var entry in manifest.Sfx.Values)
        {
            foreach (var file in entry.Files)
            {
                if (Godot.FileAccess.FileExists($"{AudioRoot}/{file}"))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private void ApplyManifest(AudioManifest manifest)
    {
        var loadedFiles = 0;
        var loadedCues = 0;
        foreach (var (name, asset) in manifest.Sfx)
        {
            if (!Enum.TryParse<SoundCue>(name, ignoreCase: false, out var cue) || !_cues.TryGetValue(cue, out var entry))
            {
                continue;
            }

            var streams = new List<AudioStream>();
            foreach (var file in asset.Files)
            {
                var stream = LoadStream(file, loop: false);
                if (stream is null)
                {
                    continue;
                }

                streams.Add(stream);
                loadedFiles++;
            }

            if (streams.Count == 0)
            {
                continue;
            }

            entry.Variants = streams.ToArray();
            entry.LastVariant = -1;
            entry.Gain = Math.Clamp(asset.Gain, 0.05f, 1.5f);
            entry.CooldownMs = asset.CooldownMs;
            entry.PitchJitter = Math.Clamp(asset.PitchJitter, 0f, 0.2f);
            entry.MaxVoices = Math.Clamp(asset.MaxVoices, 1, SfxPoolSize);
            entry.Priority = Math.Clamp(asset.Priority, 0, 9);
            entry.Layer = asset.Layer;
            entry.FromAssets = true;
            loadedCues++;
        }

        var loadedBgm = 0;
        foreach (var (name, asset) in manifest.Bgm)
        {
            if (!Enum.TryParse<BgmState>(name, ignoreCase: true, out var state) || state == BgmState.None)
            {
                continue;
            }

            var stream = LoadStream(asset.File, loop: true);
            if (stream is null)
            {
                continue;
            }

            _bgmStreams[state] = stream;
            _bgmGains[state] = Math.Clamp(asset.Gain, 0.05f, 1.5f);
            loadedFiles++;
            loadedBgm++;
        }

        AssetsLoaded = loadedFiles > 0;
        GD.Print($"[BastionDuel] audio assets loaded: files={loadedFiles} cues={loadedCues} bgm={loadedBgm}");
    }

    private static AudioStream? LoadStream(string relativePath, bool loop)
    {
        var path = $"{AudioRoot}/{relativePath}";
        var hasRawBytes = Godot.FileAccess.FileExists(path);

        try
        {
            // Exported builds remap an imported source to its imported resource and
            // do not ship the raw file, so ResourceLoader is the primary path (same
            // as PixelArtLibrary). Raw bytes only cover a source tree that has not
            // been imported yet.
            AudioStream? stream = null;
            if (ResourceLoader.Exists(path))
            {
                stream = ResourceLoader.Load<AudioStream>(path);
            }

            if (stream is null && hasRawBytes)
            {
                var bytes = Godot.FileAccess.GetFileAsBytes(path);
                if (bytes.Length > 0)
                {
                    var extension = Path.GetExtension(relativePath).ToLowerInvariant();
                    stream = extension switch
                    {
                        ".ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes),
                        ".mp3" => AudioStreamMP3.LoadFromBuffer(bytes),
                        ".wav" => AudioStreamWav.LoadFromBuffer(bytes),
                        _ => null,
                    };
                }
            }

            switch (stream)
            {
                case AudioStreamOggVorbis ogg:
                    ogg.Loop = loop;
                    break;
                case AudioStreamMP3 mp3:
                    mp3.Loop = loop;
                    break;
                case AudioStreamWav wav when loop:
                    wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                    wav.LoopBegin = 0;
                    wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
                    break;
            }

            return stream;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] audio asset failed to decode: {path} ({ex.Message})");
            return null;
        }
    }

    // ---------------------------------------------------------------------
    // Synthesized fallback (used when assets are missing or disabled)
    // ---------------------------------------------------------------------

    private void BuildSynthFallback()
    {
        foreach (var cue in Enum.GetValues<SoundCue>())
        {
            _cues[cue] = new CueEntry
            {
                Variants = new[] { SynthCue(cue) },
                // Bus runs at calibrated 0 dB (no hidden SfxTrim): use DefaultGain directly so fallback never overdrives.
                Gain = Math.Min(1.2f, DefaultGain(cue)),
                CooldownMs = DefaultCooldownMs(cue),
                PitchJitter = DefaultPitchJitter(cue),
                Priority = DefaultPriority(cue),
                MaxVoices = 4,
            };
        }

        var loop = SynthGentleBgmLoop();
        foreach (var state in new[] { BgmState.Menu, BgmState.March, BgmState.Battle, BgmState.Endgame, BgmState.MarchAlt, BgmState.BattleAlt })
        {
            _bgmStreams[state] = loop;
            _bgmGains[state] = 1f;
        }
    }

    private static ulong DefaultCooldownMs(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit => 140,
        SoundCue.RangedShot => 160,
        SoundCue.MagicShot => 160,
        SoundCue.SpellCast => 180,
        SoundCue.Explosion => 140,
        SoundCue.CastleAlert => 1500,
        SoundCue.GoldPayout => 500,
        SoundCue.UiClick => 45,
        SoundCue.MeleeArmorHit or SoundCue.MeleeSoftHit => 65,
        SoundCue.ArrowSoftHit or SoundCue.BulletChassisHit => 85,
        SoundCue.ShellStoneHit => 180,
        SoundCue.ShieldAbsorbHit => 140,
        SoundCue.ShieldBreakHit => 180,
        _ => 60,
    };

    private static float DefaultGain(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit => 0.42f,
        SoundCue.RangedShot => 0.30f,
        SoundCue.MagicShot => 0.36f,
        SoundCue.SpellCast => 0.45f,
        SoundCue.Explosion => 0.60f,
        SoundCue.GoldPayout => 0.36f,
        SoundCue.UiClick => 0.32f,
        SoundCue.CastleAlert => 0.55f,
        SoundCue.EndgameHorn => 0.65f,
        SoundCue.MeleeArmorHit => 0.55f,
        SoundCue.MeleeSoftHit => 0.55f,
        SoundCue.ArrowSoftHit => 0.5f,
        SoundCue.BulletChassisHit => 0.5f,
        SoundCue.ShellStoneHit => 0.62f,
        SoundCue.ShieldAbsorbHit => 0.48f,
        SoundCue.ShieldBreakHit => 0.56f,
        _ => 0.58f,
    };

    private static float DefaultPitchJitter(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot or SoundCue.Explosion => 0.06f,
        SoundCue.MeleeArmorHit or SoundCue.MeleeSoftHit or SoundCue.ArrowSoftHit or SoundCue.BulletChassisHit
            or SoundCue.ShellStoneHit => 0.05f,
        SoundCue.ShieldAbsorbHit or SoundCue.ShieldBreakHit => 0.03f,
        _ => 0f,
    };

    private static int DefaultPriority(SoundCue cue) => cue switch
    {
        SoundCue.Victory or SoundCue.Defeat => 5,
        SoundCue.CastleAlert or SoundCue.EndgameHorn => 4,
        SoundCue.UiClick or SoundCue.TechComplete => 3,
        SoundCue.ShieldBreakHit => 4,
        SoundCue.MeleeArmorHit or SoundCue.MeleeSoftHit or SoundCue.ArrowSoftHit
            or SoundCue.BulletChassisHit or SoundCue.ShellStoneHit or SoundCue.ShieldAbsorbHit => 3,
        SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot => 1,
        _ => 2,
    };

    private static AudioStreamWav SynthCue(SoundCue cue) => cue switch
    {
        SoundCue.UiClick => SynthTone(580, 760, 0.055, WaveKind.Triangle, 0.7f),
        SoundCue.Build => SynthSequence(new[] { (220.0, 0.07), (330.0, 0.09) }, WaveKind.Square, 0.45f),
        SoundCue.Upgrade => SynthSequence(new[] { (330.0, 0.07), (440.0, 0.07), (587.3, 0.13) }, WaveKind.Triangle, 0.7f),
        SoundCue.Demolish => SynthNoiseBurst(0.22, 0.65f, lowPass: 0.35f),
        SoundCue.GoldPayout => SynthSequence(new[] { (880.0, 0.055), (1174.7, 0.11) }, WaveKind.Sine, 0.65f),
        SoundCue.TechComplete => SynthSequence(new[] { (392.0, 0.09), (493.9, 0.09), (587.3, 0.09), (784.0, 0.20) }, WaveKind.Triangle, 0.7f),
        SoundCue.ShopBuy => SynthSequence(new[] { (523.3, 0.06), (659.3, 0.06), (784.0, 0.12) }, WaveKind.Sine, 0.7f),
        SoundCue.MeleeHit => SynthNoiseBurst(0.08, 0.5f, lowPass: 0.25f),
        SoundCue.MeleeArmorHit => SynthSequence(new[] { (1180.0, 0.04), (1730.0, 0.07) }, WaveKind.Triangle, 0.55f),
        SoundCue.MeleeSoftHit => SynthNoiseBurst(0.08, 0.5f, lowPass: 0.2f),
        SoundCue.ArrowSoftHit => SynthTone(310, 130, 0.07, WaveKind.Triangle, 0.5f),
        SoundCue.BulletChassisHit => SynthTone(2100, 1400, 0.05, WaveKind.Square, 0.35f),
        SoundCue.ShellStoneHit => SynthNoiseBurst(0.3, 0.8f, lowPass: 0.13f),
        SoundCue.ShieldAbsorbHit => SynthTone(190, 120, 0.12, WaveKind.Sine, 0.5f),
        SoundCue.ShieldBreakHit => SynthSequence(new[] { (2900.0, 0.04), (4300.0, 0.09) }, WaveKind.Triangle, 0.5f),
        SoundCue.RangedShot => SynthTone(760, 290, 0.075, WaveKind.Triangle, 0.5f),
        SoundCue.MagicShot => SynthTone(520, 980, 0.14, WaveKind.Sine, 0.5f),
        SoundCue.Explosion => SynthNoiseBurst(0.32, 0.8f, lowPass: 0.14f),
        SoundCue.SpellCast => SynthTone(360, 920, 0.19, WaveKind.Sine, 0.55f),
        SoundCue.CastleAlert => SynthSequence(new[] { (246.9, 0.12), (196.0, 0.18) }, WaveKind.Square, 0.42f),
        SoundCue.EndgameHorn => SynthSequence(new[] { (196.0, 0.18), (246.9, 0.18), (293.7, 0.32) }, WaveKind.Triangle, 0.75f),
        SoundCue.Victory => SynthSequence(new[] { (523.3, 0.12), (659.3, 0.12), (784.0, 0.14), (1046.5, 0.36) }, WaveKind.Triangle, 0.75f),
        SoundCue.Defeat => SynthSequence(new[] { (392.0, 0.16), (349.2, 0.16), (293.7, 0.20), (220.0, 0.42) }, WaveKind.Triangle, 0.72f),
        _ => SynthTone(440, 440, 0.05, WaveKind.Sine, 0.4f),
    };

    private enum WaveKind
    {
        Sine,
        Triangle,
        Square,
    }

    private static float SampleWave(WaveKind kind, double phase)
    {
        var p = phase - Math.Floor(phase);
        return kind switch
        {
            WaveKind.Triangle => (float)(p < 0.5 ? p * 4.0 - 1.0 : 3.0 - p * 4.0),
            WaveKind.Square => p < 0.5 ? 0.55f : -0.55f,
            _ => MathF.Sin((float)(p * Math.Tau)),
        };
    }

    private static AudioStreamWav BuildWav(float[] samples, bool loop = false)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var clamped = Math.Clamp(samples[i], -1f, 1f);
            var pcm = (short)(clamped * 32767f);
            bytes[i * 2] = (byte)(pcm & 0xFF);
            bytes[i * 2 + 1] = (byte)(pcm >> 8);
        }

        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = bytes,
        };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = samples.Length;
        }

        return wav;
    }

    private static AudioStreamWav SynthTone(double startHz, double endHz, double durationSec, WaveKind wave, float gain)
    {
        var count = Math.Max(64, (int)(SampleRate * durationSec));
        var buf = new float[count];
        var phase = 0.0;
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)count;
            var freq = startHz + (endHz - startHz) * t;
            phase += freq / SampleRate;
            var env = MathF.Min(1f, i / 120f) * MathF.Pow(1f - (float)t, 1.4f);
            buf[i] = SampleWave(wave, phase) * env * gain;
        }

        return BuildWav(buf);
    }

    private static AudioStreamWav SynthSequence((double Freq, double Dur)[] notes, WaveKind wave, float gain)
    {
        var total = 0;
        foreach (var (_, dur) in notes)
        {
            total += Math.Max(64, (int)(SampleRate * dur));
        }

        var buf = new float[total];
        var offset = 0;
        var phase = 0.0;
        foreach (var (freq, dur) in notes)
        {
            var len = Math.Max(64, (int)(SampleRate * dur));
            for (var i = 0; i < len && offset + i < total; i++)
            {
                phase += freq / SampleRate;
                var t = i / (double)len;
                var env = MathF.Min(1f, i / 80f) * MathF.Pow(1f - (float)t, 1.2f);
                buf[offset + i] = SampleWave(wave, phase) * env * gain;
            }

            offset += len;
        }

        return BuildWav(buf);
    }

    private static AudioStreamWav SynthNoiseBurst(double durationSec, float gain, float lowPass)
    {
        var count = Math.Max(64, (int)(SampleRate * durationSec));
        var buf = new float[count];
        uint rng = 0x9E3779B9u;
        var prev = 0f;
        for (var i = 0; i < count; i++)
        {
            rng = rng * 1664525u + 1013904223u;
            var white = ((rng >> 8) / (float)0x00FFFFFF) * 2f - 1f;
            prev += lowPass * (white - prev);
            var t = i / (float)count;
            var env = MathF.Pow(1f - t, 1.8f);
            buf[i] = prev * env * gain;
        }

        return BuildWav(buf);
    }

    private static AudioStreamWav SynthGentleBgmLoop()
    {
        // Warm 16-second ambient fantasy pentatonic arpeggio loop.
        const double beatSec = 0.5;
        var chords = new[]
        {
            new[] { 196.00, 293.66, 392.00, 440.00 }, // G5/9
            new[] { 164.81, 246.94, 329.63, 392.00 }, // Em7
            new[] { 130.81, 196.00, 261.63, 329.63 }, // Cmaj7
            new[] { 146.83, 220.00, 293.66, 369.99 }, // Dmaj
        };
        var melody = new[]
        {
            392.00, 440.00, 493.88, 392.00, 523.25, 493.88, 440.00, 392.00,
            329.63, 392.00, 440.00, 329.63, 392.00, 369.99, 293.66, 329.63,
            261.63, 329.63, 392.00, 440.00, 523.25, 493.88, 440.00, 392.00,
            293.66, 369.99, 440.00, 369.99, 392.00, 329.63, 293.66, 392.00,
        };
        var total = (int)(SampleRate * melody.Length * beatSec);
        var buf = new float[total];
        var bassPhase = 0.0;
        var melPhase = 0.0;
        var padPhase = 0.0;
        for (var i = 0; i < total; i++)
        {
            var sec = i / (double)SampleRate;
            var step = Math.Min(melody.Length - 1, (int)(sec / beatSec));
            var stepT = (sec % beatSec) / beatSec;
            var chord = chords[(step / 8) % chords.Length];

            bassPhase += (chord[0] * 0.5) / SampleRate;
            padPhase += chord[1] / SampleRate;
            melPhase += melody[step] / SampleRate;

            var melEnv = MathF.Min(1f, (float)stepT * 14f) * MathF.Pow(1f - (float)stepT, 1.8f);
            var bass = SampleWave(WaveKind.Sine, bassPhase) * 0.16f;
            var pad = SampleWave(WaveKind.Sine, padPhase) * 0.09f;
            var mel = SampleWave(WaveKind.Triangle, melPhase) * 0.18f * melEnv;
            buf[i] = bass + pad + mel;
        }

        // Cross-fade last 100ms slightly for seamless looping.
        var fadeLen = Math.Min(SampleRate / 10, total / 8);
        for (var i = 0; i < fadeLen; i++)
        {
            var alpha = i / (float)fadeLen;
            var tailIdx = total - fadeLen + i;
            buf[tailIdx] = buf[tailIdx] * (1f - alpha) + buf[i] * alpha;
        }

        return BuildWav(buf, loop: true);
    }

}
