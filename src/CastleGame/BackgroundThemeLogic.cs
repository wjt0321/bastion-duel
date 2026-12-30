namespace BastionDuel.Game;

/// <summary>
/// Godot-free battlefield background theme rules (83.2/83.4).
/// Selection never touches battle RNG; fallback is always meadow then legacy geometric ground.
/// </summary>
public static class BackgroundThemeLogic
{
    public const string MeadowKey = "meadow";
    public const string SnowGorgeKey = "snowgorge";
    public const string ForgeCityKey = "forgeworks";
    public const string TideCourtKey = "tidalcourt";

    public static readonly string[] OrderedKeys =
    {
        MeadowKey,
        SnowGorgeKey,
        ForgeCityKey,
        TideCourtKey,
    };

    /// <summary>Keys currently shipped in the build (83.2 shipped meadow + snowgorge; 83.4 ships all four).</summary>
    public static readonly string[] AvailableKeys =
    {
        MeadowKey,
        SnowGorgeKey,
        ForgeCityKey,
        TideCourtKey,
    };

    public static string NormalizeKey(string? key) =>
        key is not null && Array.Exists(AvailableKeys, k => string.Equals(k, key, StringComparison.Ordinal))
            ? key
            : MeadowKey;

    public static string DisplayName(string? key) => NormalizeKey(key) switch
    {
        SnowGorgeKey => "天门雪峡",
        ForgeCityKey => "熔冠铸城",
        TideCourtKey => "潮汐王庭",
        _ => "草原古桥",
    };

    public static string NextAvailableKey(string? key)
    {
        var current = NormalizeKey(key);
        var idx = Array.IndexOf(AvailableKeys, current);
        return AvailableKeys[(idx + 1) % AvailableKeys.Length];
    }

    /// <summary>New full-arena themes paint their own bridge, chasm/terrain and road in one 3840x1080 canvas.</summary>
    public static bool PaintsOwnTerrain(string? key) => NormalizeKey(key) != MeadowKey;

    public static BackgroundAmbientStyle AmbientStyleFor(string? key) => NormalizeKey(key) switch
    {
        SnowGorgeKey => new BackgroundAmbientStyle(
            CloudAlphaScale: 0.85f,
            MoteKind: BackgroundMoteKind.Snow,
            MoteCount: 34,
            MoteAlpha: 0.46f,
            ChasmDrift: true),
        ForgeCityKey => new BackgroundAmbientStyle(
            CloudAlphaScale: 0.72f,
            MoteKind: BackgroundMoteKind.EmberAsh,
            MoteCount: 26,
            MoteAlpha: 0.42f,
            ChasmDrift: true),
        TideCourtKey => new BackgroundAmbientStyle(
            CloudAlphaScale: 0.80f,
            MoteKind: BackgroundMoteKind.SeaMist,
            MoteCount: 28,
            MoteAlpha: 0.34f,
            ChasmDrift: true),
        _ => new BackgroundAmbientStyle(
            CloudAlphaScale: 1f,
            MoteKind: BackgroundMoteKind.Pollen,
            MoteCount: 18,
            MoteAlpha: 0.30f,
            ChasmDrift: false),
    };

    /// <summary>Map world X in [0, 6400] to pixel X of a full-arena 3840px background canvas.</summary>
    public static float WorldXToCanvasPixel(double worldX, double arenaWidth) =>
        (float)(worldX / arenaWidth * 3840.0);
}

public readonly record struct BackgroundAmbientStyle(
    float CloudAlphaScale,
    BackgroundMoteKind MoteKind,
    int MoteCount,
    float MoteAlpha,
    bool ChasmDrift);

public enum BackgroundMoteKind
{
    Pollen,
    Snow,
    EmberAsh,
    SeaMist,
}
