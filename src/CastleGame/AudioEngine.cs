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
    Explosion,
    SpellCast,
    CastleAlert,
    EndgameHorn,
    Victory,
    Defeat,
    UiClick,
}

/// <summary>
/// Pure procedural retro-pixel audio engine. Synthesizes crisp 16-bit PCM sound
/// effects and a soft pentatonic loop in memory with zero external audio assets.
/// Automatically stays silent in headless mode or when suppressed by probes.
/// </summary>
public partial class AudioEngine : Node
{
    private const int SampleRate = 22050;
    private const int SfxPoolSize = 8;

    private readonly Dictionary<SoundCue, AudioStreamWav> _streams = new();
    private readonly Dictionary<SoundCue, ulong> _lastPlayMs = new();
    private readonly List<AudioStreamPlayer> _sfxPool = new();
    private AudioStreamPlayer? _bgmPlayer;
    private AudioStreamWav? _bgmStream;
    private int _poolCursor;
    private bool _disabled;
    private bool _bgmDesired;
    private AudioSettings _settings = AudioSettingsStore.Default;

    public bool IsSuppressed { get; set; }
    public AudioSettings CurrentSettings => _settings;

    public override void _Ready()
    {
        _settings = AudioSettingsStore.Load();
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
        {
            _disabled = true;
            return;
        }

        BuildStreams();
        for (var i = 0; i < SfxPoolSize; i++)
        {
            var player = new AudioStreamPlayer { Name = $"Sfx{i}" };
            AddChild(player);
            _sfxPool.Add(player);
        }

        _bgmPlayer = new AudioStreamPlayer { Name = "Bgm", Stream = _bgmStream };
        AddChild(_bgmPlayer);
        ApplyVolumes();
    }

    public void ApplySettings(AudioSettings settings)
    {
        _settings = settings;
        ApplyVolumes();
        UpdateBgmPlayback();
    }

    public void SetBgmPlaying(bool active)
    {
        _bgmDesired = active;
        UpdateBgmPlayback();
    }

    public void PlaySfx(SoundCue cue)
    {
        if (_disabled || IsSuppressed || _settings.Muted || _settings.SfxVolume <= 0.01f)
        {
            return;
        }

        if (!_streams.TryGetValue(cue, out var stream) || _sfxPool.Count == 0)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        var cooldown = CooldownMs(cue);
        if (cooldown > 0 && _lastPlayMs.TryGetValue(cue, out var last) && now - last < cooldown)
        {
            return;
        }

        _lastPlayMs[cue] = now;
        var player = _sfxPool[_poolCursor];
        _poolCursor = (_poolCursor + 1) % _sfxPool.Count;
        player.Stream = stream;
        player.VolumeDb = LinearToDb(_settings.SfxVolume * CueGain(cue));
        player.PitchScale = PitchJitter(cue, now);
        player.Play();
    }

    private void ApplyVolumes()
    {
        if (_bgmPlayer is not null)
        {
            _bgmPlayer.VolumeDb = _settings.Muted || _settings.BgmVolume <= 0.01f
                ? -80f
                : LinearToDb(_settings.BgmVolume * 0.42f);
        }
    }

    private void UpdateBgmPlayback()
    {
        if (_disabled || _bgmPlayer is null)
        {
            return;
        }

        var shouldPlay = _bgmDesired && !IsSuppressed && !_settings.Muted && _settings.BgmVolume > 0.01f;
        if (shouldPlay && !_bgmPlayer.Playing)
        {
            _bgmPlayer.Play();
        }
        else if (!shouldPlay && _bgmPlayer.Playing)
        {
            _bgmPlayer.Stop();
        }
    }

    private static ulong CooldownMs(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit => 140,
        SoundCue.RangedShot => 160,
        SoundCue.SpellCast => 180,
        SoundCue.Explosion => 140,
        SoundCue.CastleAlert => 1500,
        SoundCue.GoldPayout => 500,
        SoundCue.UiClick => 45,
        _ => 60,
    };

    private static float CueGain(SoundCue cue) => cue switch
    {
        SoundCue.MeleeHit => 0.42f,
        SoundCue.RangedShot => 0.30f,
        SoundCue.SpellCast => 0.45f,
        SoundCue.Explosion => 0.60f,
        SoundCue.GoldPayout => 0.36f,
        SoundCue.UiClick => 0.32f,
        SoundCue.CastleAlert => 0.55f,
        SoundCue.EndgameHorn => 0.65f,
        _ => 0.58f,
    };

    private static float PitchJitter(SoundCue cue, ulong nowMs) => cue switch
    {
        SoundCue.MeleeHit or SoundCue.RangedShot or SoundCue.Explosion
            => 0.94f + ((nowMs % 13) / 100f),
        _ => 1.0f,
    };

    private static float LinearToDb(float linear) =>
        linear <= 0.001f ? -80f : Math.Clamp(20f * MathF.Log10(linear), -60f, 6f);

    private void BuildStreams()
    {
        _streams[SoundCue.UiClick] = SynthTone(580, 760, 0.055, WaveKind.Triangle, 0.7f);
        _streams[SoundCue.Build] = SynthSequence(new[] { (220.0, 0.07), (330.0, 0.09) }, WaveKind.Square, 0.45f);
        _streams[SoundCue.Upgrade] = SynthSequence(new[] { (330.0, 0.07), (440.0, 0.07), (587.3, 0.13) }, WaveKind.Triangle, 0.7f);
        _streams[SoundCue.Demolish] = SynthNoiseBurst(0.22, 0.65f, lowPass: 0.35f);
        _streams[SoundCue.GoldPayout] = SynthSequence(new[] { (880.0, 0.055), (1174.7, 0.11) }, WaveKind.Sine, 0.65f);
        _streams[SoundCue.TechComplete] = SynthSequence(new[] { (392.0, 0.09), (493.9, 0.09), (587.3, 0.09), (784.0, 0.20) }, WaveKind.Triangle, 0.7f);
        _streams[SoundCue.ShopBuy] = SynthSequence(new[] { (523.3, 0.06), (659.3, 0.06), (784.0, 0.12) }, WaveKind.Sine, 0.7f);
        _streams[SoundCue.MeleeHit] = SynthNoiseBurst(0.08, 0.5f, lowPass: 0.25f);
        _streams[SoundCue.RangedShot] = SynthTone(760, 290, 0.075, WaveKind.Triangle, 0.5f);
        _streams[SoundCue.Explosion] = SynthNoiseBurst(0.32, 0.8f, lowPass: 0.14f);
        _streams[SoundCue.SpellCast] = SynthTone(360, 920, 0.19, WaveKind.Sine, 0.55f);
        _streams[SoundCue.CastleAlert] = SynthSequence(new[] { (246.9, 0.12), (196.0, 0.18) }, WaveKind.Square, 0.42f);
        _streams[SoundCue.EndgameHorn] = SynthSequence(new[] { (196.0, 0.18), (246.9, 0.18), (293.7, 0.32) }, WaveKind.Triangle, 0.75f);
        _streams[SoundCue.Victory] = SynthSequence(new[] { (523.3, 0.12), (659.3, 0.12), (784.0, 0.14), (1046.5, 0.36) }, WaveKind.Triangle, 0.75f);
        _streams[SoundCue.Defeat] = SynthSequence(new[] { (392.0, 0.16), (349.2, 0.16), (293.7, 0.20), (220.0, 0.42) }, WaveKind.Triangle, 0.72f);
        _bgmStream = SynthGentleBgmLoop();
    }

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
            bytes[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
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
