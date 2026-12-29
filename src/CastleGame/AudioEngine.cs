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
}

/// <summary>Background-music states; the engine crossfades between them.</summary>
public enum BgmState
{
    None = 0,
    Menu = 1,
    March = 2,
    Battle = 3,
    Endgame = 4,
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
    private const int SfxPoolSize = 12;
    private const float SfxTrim = 0.48f;
    private const float BgmTrim = 0.48f;
    private const double BgmCrossfadeSeconds = 2.0;
    private const double BgmDuckHoldSeconds = 0.35;
    private const double BgmDuckRecoverSeconds = 0.25;
    private const float BgmDuckDb = -4.2f;
    private const int DuckPriority = 4;
    private const float VoiceFadeOutSeconds = 0.025f;
    private const string AudioRoot = "res://assets/audio";
    private const string ManifestPath = AudioRoot + "/manifest.json";
    private const string SfxBusName = "SFX";
    private const string SfxLeftBusName = "SFX_L";
    private const string SfxCenterBusName = "SFX_C";
    private const string SfxRightBusName = "SFX_R";
    private const string BgmBusName = "BGM";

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
    }

    private sealed class Voice
    {
        public AudioStreamPlayer Player = null!;
        public SoundCue Cue;
        public int Priority;
        public ulong StartedMs;
        public float BaseVolumeDb;
        public float FadeOutRemaining;
    }

    private sealed record PendingSfx(SoundCue Cue, float PitchScale, ulong DueMs, double? WorldX = null, bool HighImportance = false);

    private sealed record BgmAsset(string File, float Gain);

    private sealed record SfxAsset(string[] Files, float Gain, ulong CooldownMs, float PitchJitter, int MaxVoices, int Priority);

    private sealed record AudioManifest(Dictionary<string, BgmAsset> Bgm, Dictionary<string, SfxAsset> Sfx);

    private readonly Dictionary<SoundCue, CueEntry> _cues = new();
    private readonly Dictionary<SoundCue, ulong> _lastPlayMs = new();
    private readonly List<Voice> _voices = new();
    private readonly List<PendingSfx> _pending = new();
    private readonly Dictionary<BgmState, AudioStream> _bgmStreams = new();
    private readonly Dictionary<BgmState, float> _bgmGains = new();
    private readonly Random _rng = new(0x5EEDC0DE);

    private AudioStreamPlayer? _bgmA;
    private AudioStreamPlayer? _bgmB;
    private AudioStreamPlayer? _bgmCurrent;
    private AudioStreamPlayer? _bgmFading;
    private double _bgmFade = 1.0;
    private float _bgmCurrentGain;
    private float _bgmFadingGain;
    private float _bgmDuckDb;
    private ulong _bgmDuckStartMs;
    private BgmState _bgmState = BgmState.None;
    private bool _suppressed;
    private bool _disabled;
    private AudioSettings _settings = AudioSettingsStore.Default;
    private bool _hasViewport;
    private double _viewCameraCenterX = 3200.0;
    private float _viewWorldScaleX = 0.58f;
    private float _viewWidth = 1920f;
    private float _viewMinZoom = 0.30f;
    private float _viewMaxZoom = 0.85f;

    public AudioSettings CurrentSettings => _settings;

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
            if (!_disabled && _bgmA is not null)
            {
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

    public override void _Process(double delta)
    {
        if (_disabled)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        for (var i = 0; i < _voices.Count; i++)
        {
            var voice = _voices[i];
            if (voice.FadeOutRemaining <= 0f)
            {
                continue;
            }

            voice.FadeOutRemaining -= (float)delta;
            if (voice.FadeOutRemaining <= 0f)
            {
                voice.FadeOutRemaining = 0f;
                voice.Player.Stop();
            }
            else
            {
                var t = Math.Clamp(voice.FadeOutRemaining / VoiceFadeOutSeconds, 0f, 1f);
                voice.Player.VolumeDb = voice.BaseVolumeDb + LinearToDb(MathF.Max(0.01f, t));
            }
        }

        if (_pending.Count > 0)
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].DueMs > now)
                {
                    continue;
                }

                var pending = _pending[i];
                _pending.RemoveAt(i);
                if (pending.WorldX is double wx)
                {
                    PlaySfxWorld(pending.Cue, wx, pending.PitchScale, pending.HighImportance);
                }
                else
                {
                    PlaySfx(pending.Cue, pending.PitchScale);
                }
            }
        }

        if (_bgmFade < 1.0)
        {
            _bgmFade = Math.Min(1.0, _bgmFade + delta / BgmCrossfadeSeconds);
            ApplyBgmFade();
        }

        UpdateBgmDuck(now);
    }

    public void ApplySettings(AudioSettings settings)
    {
        _settings = settings;
        ApplyVolumes();
        RefreshBgmPlayback();
    }

    /// <summary>Switches the background music; the engine crossfades to the new state.</summary>
    public void SetBgmState(BgmState state)
    {
        _bgmState = state;
        if (!_disabled && _bgmA is not null)
        {
            RefreshBgmPlayback();
        }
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

    public void PlaySfx(SoundCue cue, float pitchScale = 1f) =>
        PlaySfxInternal(cue, pitchScale, gainMultiplier: 1f, pan: 0f);

    /// <summary>
    /// Plays a battlefield SFX positioned at a world X coordinate: culls
    /// far off-screen noise, scales gain with zoom, and applies subtle stereo pan.
    /// </summary>
    public void PlaySfxWorld(SoundCue cue, double worldX, float pitchScale = 1f, bool highImportance = false)
    {
        if (!_hasViewport)
        {
            PlaySfxInternal(cue, pitchScale, gainMultiplier: 1f, pan: 0f);
            return;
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
            return;
        }

        PlaySfxInternal(cue, pitchScale, spatialGain, pan);
    }

    private void PlaySfxInternal(SoundCue cue, float pitchScale, float gainMultiplier, float pan)
    {
        if (_disabled || _suppressed || _settings.Muted || _settings.SfxVolume <= 0.01f)
        {
            return;
        }

        if (!_cues.TryGetValue(cue, out var entry) || entry.Variants.Length == 0 || _voices.Count == 0)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        var isRoutineCombat = entry.Priority <= 2 && IsCombatCue(cue);
        var activeCombat = isRoutineCombat ? CountActiveCombatVoices() : 0;
        var effectiveCooldown = isRoutineCombat
            ? UnitAnimationTiming.ComputeCrowdCooldownMs(entry.CooldownMs, activeCombat)
            : entry.CooldownMs;
        if (effectiveCooldown > 0 && _lastPlayMs.TryGetValue(cue, out var last) && now - last < effectiveCooldown)
        {
            return;
        }

        var voice = AcquireVoice(cue, entry, now);
        if (voice is null)
        {
            return;
        }

        var crowdGain = isRoutineCombat ? UnitAnimationTiming.ComputeCrowdSfxGain(activeCombat) : 1f;
        var finalGain = Math.Clamp(entry.Gain * gainMultiplier * crowdGain, 0.02f, 1.5f);
        var volumeDb = LinearToDb(finalGain);

        _lastPlayMs[cue] = now;
        voice.FadeOutRemaining = 0f;
        voice.Player.Bus = SelectPanBus(pan);
        voice.Player.Stream = entry.Variants[NextVariant(entry)];
        voice.BaseVolumeDb = volumeDb;
        voice.Player.VolumeDb = volumeDb;
        var jitter = entry.PitchJitter <= 0f ? 1f : 1f + (float)(_rng.NextDouble() * 2.0 - 1.0) * entry.PitchJitter;
        voice.Player.PitchScale = Math.Clamp(pitchScale * jitter, 0.5f, 2f);
        voice.Cue = cue;
        voice.Priority = entry.Priority;
        voice.StartedMs = now;
        voice.Player.Play();

        if (entry.Priority >= DuckPriority)
        {
            DuckBgm(now);
        }
    }

    /// <summary>Queues a cue to play after a delay (used for projectile impacts).</summary>
    public void PlaySfxDelayed(SoundCue cue, double delaySeconds, float pitchScale = 1f)
    {
        if (_disabled || _suppressed)
        {
            return;
        }

        if (delaySeconds <= 0.0)
        {
            PlaySfx(cue, pitchScale);
            return;
        }

        _pending.Add(new PendingSfx(cue, pitchScale, Time.GetTicksMsec() + (ulong)Math.Round(delaySeconds * 1000.0)));
    }

    /// <summary>Queues a world-positioned cue to play after a delay (projectile impact).</summary>
    public void PlaySfxWorldDelayed(SoundCue cue, double worldX, double delaySeconds, float pitchScale = 1f, bool highImportance = false)
    {
        if (_disabled || _suppressed)
        {
            return;
        }

        if (delaySeconds <= 0.0)
        {
            PlaySfxWorld(cue, worldX, pitchScale, highImportance);
            return;
        }

        _pending.Add(new PendingSfx(cue, pitchScale, Time.GetTicksMsec() + (ulong)Math.Round(delaySeconds * 1000.0), worldX, highImportance));
    }

    private static bool IsCombatCue(SoundCue cue) =>
        cue is SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot or SoundCue.Explosion or SoundCue.SpellCast;

    private int CountActiveCombatVoices()
    {
        var count = 0;
        for (var i = 0; i < _voices.Count; i++)
        {
            var voice = _voices[i];
            if (voice.Player.Playing && voice.FadeOutRemaining <= 0f && IsCombatCue(voice.Cue))
            {
                count++;
            }
        }

        return count;
    }

    private static string SelectPanBus(float pan) => pan switch
    {
        < -0.18f => SfxLeftBusName,
        > 0.18f => SfxRightBusName,
        _ => SfxCenterBusName,
    };

    private Voice? AcquireVoice(SoundCue cue, CueEntry entry, ulong now)
    {
        // Per-cue cap: for routine combat sounds, politely drop the overflow
        // instead of hard-chopping an active tail (prevents clicky muddiness).
        var sameCue = 0;
        Voice? oldestSame = null;
        foreach (var voice in _voices)
        {
            if (!voice.Player.Playing || voice.FadeOutRemaining > 0f || voice.Cue != cue)
            {
                continue;
            }

            sameCue++;
            if (oldestSame is null || voice.StartedMs < oldestSame.StartedMs)
            {
                oldestSame = voice;
            }
        }

        if (sameCue >= entry.MaxVoices)
        {
            if (entry.Priority <= 2 && IsCombatCue(cue))
            {
                return null;
            }

            if (oldestSame is not null)
            {
                // Fade out the old voice and grab a free slot if one exists.
                oldestSame.FadeOutRemaining = VoiceFadeOutSeconds;
                foreach (var free in _voices)
                {
                    if (!free.Player.Playing)
                    {
                        return free;
                    }
                }

                oldestSame.Player.Stop();
                oldestSame.FadeOutRemaining = 0f;
                return oldestSame;
            }
        }

        foreach (var voice in _voices)
        {
            if (!voice.Player.Playing)
            {
                return voice;
            }
        }

        // Pool exhausted: never cut off active sounds for a low-priority routine hit.
        if (entry.Priority <= 1)
        {
            return null;
        }

        // Prefer stealing a voice already fading out, else lowest-priority oldest voice.
        Voice? victim = null;
        foreach (var voice in _voices)
        {
            if (voice.FadeOutRemaining > 0f)
            {
                victim = voice;
                break;
            }

            if (victim is null ||
                voice.Priority < victim.Priority ||
                (voice.Priority == victim.Priority && voice.StartedMs < victim.StartedMs))
            {
                victim = voice;
            }
        }

        if (victim is null || victim.Priority > entry.Priority)
        {
            return null;
        }

        victim.Player.Stop();
        victim.FadeOutRemaining = 0f;
        return victim;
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
            var player = new AudioStreamPlayer { Name = $"Sfx{i}", Bus = SfxCenterBusName };
            AddChild(player);
            _voices.Add(new Voice { Player = player });
        }

        _bgmA = new AudioStreamPlayer { Name = "BgmA", Bus = BgmBusName, VolumeDb = -80f };
        _bgmB = new AudioStreamPlayer { Name = "BgmB", Bus = BgmBusName, VolumeDb = -80f };
        AddChild(_bgmA);
        AddChild(_bgmB);
    }

    private static void EnsureBuses()
    {
        EnsureBus(SfxBusName, withDynamics: true);
        EnsurePanSubBus(SfxLeftBusName, -0.42f);
        EnsurePanSubBus(SfxCenterBusName, 0f);
        EnsurePanSubBus(SfxRightBusName, 0.42f);
        EnsureBus(BgmBusName, withDynamics: false);
    }

    private static void EnsureBus(string name, bool withDynamics)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
        {
            return;
        }

        AudioServer.AddBus();
        var index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, "Master");
        if (withDynamics)
        {
            // Gentle bus glue compression + safety limiter keeps dense clashes crisp without pumping.
            AudioServer.AddBusEffect(index, new AudioEffectCompressor
            {
                Threshold = -11f,
                Ratio = 3.0f,
                AttackUs = 4000f,
                ReleaseMs = 110f,
            });
            AudioServer.AddBusEffect(index, new AudioEffectHardLimiter { CeilingDb = -0.8f });
        }
    }

    private static void EnsurePanSubBus(string name, float pan)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
        {
            return;
        }

        AudioServer.AddBus();
        var index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, SfxBusName);
        if (MathF.Abs(pan) > 0.01f)
        {
            AudioServer.AddBusEffect(index, new AudioEffectPanner { Pan = pan });
        }
    }

    private void ApplyVolumes()
    {
        if (_disabled)
        {
            return;
        }

        var sfxIndex = AudioServer.GetBusIndex(SfxBusName);
        if (sfxIndex >= 0)
        {
            AudioServer.SetBusMute(sfxIndex, _settings.Muted || _settings.SfxVolume <= 0.01f);
            AudioServer.SetBusVolumeDb(sfxIndex, LinearToDb(_settings.SfxVolume * SfxTrim));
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

        AudioServer.SetBusMute(index, _settings.Muted || _settings.BgmVolume <= 0.01f);
        AudioServer.SetBusVolumeDb(index, LinearToDb(_settings.BgmVolume * BgmTrim) + _bgmDuckDb);
    }

    private void RefreshBgmPlayback()
    {
        if (_suppressed || _settings.Muted || _settings.BgmVolume <= 0.01f)
        {
            HardStopBgm();
            return;
        }

        if (_bgmState == BgmState.None || !_bgmStreams.ContainsKey(_bgmState))
        {
            FadeOutBgm();
            return;
        }

        var stream = _bgmStreams[_bgmState];
        if (_bgmCurrent is not null && _bgmCurrent.Playing && ReferenceEquals(_bgmCurrent.Stream, stream))
        {
            return;
        }

        StartBgm(stream, _bgmGains[_bgmState]);
    }

    private void FadeOutBgm()
    {
        if (_bgmCurrent is null)
        {
            return;
        }

        if (_bgmFading is not null)
        {
            _bgmFading.Stop();
            _bgmFading = null;
        }

        _bgmFading = _bgmCurrent;
        _bgmFadingGain = _bgmCurrentGain;
        _bgmCurrent = null;
        _bgmCurrentGain = 0f;
        _bgmFade = 0.0;
        ApplyBgmFade();
    }

    private void StartBgm(AudioStream stream, float gain)
    {
        var next = ReferenceEquals(_bgmCurrent, _bgmA) ? _bgmB! : _bgmA!;
        if (_bgmFading is not null)
        {
            _bgmFading.Stop();
            _bgmFading = null;
        }

        _bgmFading = _bgmCurrent;
        _bgmFadingGain = _bgmCurrentGain;
        _bgmCurrent = next;
        _bgmCurrentGain = gain;
        next.Stream = stream;
        next.VolumeDb = -80f;
        next.Play();
        _bgmFade = 0.0;
        ApplyBgmFade();
    }

    private void HardStopBgm()
    {
        _bgmA?.Stop();
        _bgmB?.Stop();
        _bgmCurrent = null;
        _bgmFading = null;
        _bgmFade = 1.0;
    }

    private void ApplyBgmFade()
    {
        var t = (float)_bgmFade;
        if (_bgmCurrent is not null)
        {
            _bgmCurrent.VolumeDb = LinearToDb(Math.Max(0.0001f, _bgmCurrentGain * t));
        }

        if (_bgmFading is not null)
        {
            if (t >= 1f)
            {
                _bgmFading.Stop();
                _bgmFading = null;
            }
            else
            {
                _bgmFading.VolumeDb = LinearToDb(Math.Max(0.0001f, _bgmFadingGain * (1f - t)));
            }
        }
    }

    private void DuckBgm(ulong now)
    {
        _bgmDuckStartMs = now;
        SetBgmDuck(BgmDuckDb);
    }

    private void UpdateBgmDuck(ulong now)
    {
        if (_bgmDuckDb == 0f)
        {
            return;
        }

        var elapsed = (now - _bgmDuckStartMs) / 1000.0;
        if (elapsed < BgmDuckHoldSeconds)
        {
            return;
        }

        var t = (elapsed - BgmDuckHoldSeconds) / BgmDuckRecoverSeconds;
        if (t >= 1.0)
        {
            SetBgmDuck(0f);
            return;
        }

        SetBgmDuck(BgmDuckDb * (float)(1.0 - t));
    }

    private void SetBgmDuck(float db)
    {
        if (MathF.Abs(db - _bgmDuckDb) < 0.05f)
        {
            return;
        }

        _bgmDuckDb = db;
        ApplyBgmBusVolume();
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

                    sfx[prop.Name] = new SfxAsset(
                        files.ToArray(),
                        ReadFloat(prop.Value, "gain", 0.8f),
                        (ulong)Math.Clamp(ReadFloat(prop.Value, "cooldownMs", 60f), 0f, 10000f),
                        ReadFloat(prop.Value, "pitchJitter", 0f),
                        (int)ReadFloat(prop.Value, "maxVoices", 4f),
                        (int)ReadFloat(prop.Value, "priority", 1f));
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
                // The old engine applied these gains directly; scale them up so the
                // shared SFX bus trim lands on the same loudness as before.
                Gain = Math.Min(1.2f, DefaultGain(cue) / SfxTrim),
                CooldownMs = DefaultCooldownMs(cue),
                PitchJitter = DefaultPitchJitter(cue),
                Priority = DefaultPriority(cue),
                MaxVoices = 4,
            };
        }

        var loop = SynthGentleBgmLoop();
        foreach (var state in new[] { BgmState.Menu, BgmState.March, BgmState.Battle, BgmState.Endgame })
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
        _ => 0.58f,
    };

    private static float DefaultPitchJitter(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot or SoundCue.Explosion => 0.06f,
        _ => 0f,
    };

    private static int DefaultPriority(SoundCue cue) => cue switch
    {
        SoundCue.Victory or SoundCue.Defeat => 5,
        SoundCue.CastleAlert or SoundCue.EndgameHorn => 4,
        SoundCue.UiClick or SoundCue.TechComplete => 3,
        SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.MagicShot => 1,
        _ => 2,
    };

    private static float LinearToDb(float linear) =>
        linear <= 0.001f ? -80f : Math.Clamp(20f * MathF.Log10(linear), -60f, 6f);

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
