using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Shared pixel-art texture bank used by BOTH the battlefield renderer and the
/// bottom card HUD. Battlefield sprites use the full-resolution HD source frames
/// (drawn 1:1 for crisp pixel detail). Card thumbnails are pre-filtered from the
/// exact same source frames via LANCZOS into small transparent mips of the exact
/// slot size, so the card draws them 1:1 on the card background without any
/// opaque backing patches and without Nearest minification dropouts.
/// Loaded by default from res://assets/pixel, or from an external directory via
/// --pixel-art-dir. File bytes are read through Godot.FileAccess so loading works
/// identically in the project directory and inside an exported .pck (where raw
/// PNGs are included via export_presets.cfg include_filter).
/// </summary>
public static class PixelArtLibrary
{
    private sealed class UnitEntry
    {
        public Texture2D[] Frames = Array.Empty<Texture2D>();
        public Texture2D[] FlippedFrames = Array.Empty<Texture2D>();
        public Texture2D[] AttackFrames = Array.Empty<Texture2D>();
        public Texture2D[] AttackFlippedFrames = Array.Empty<Texture2D>();
        public Texture2D[] CastFrames = Array.Empty<Texture2D>();
        public Texture2D[] CastFlippedFrames = Array.Empty<Texture2D>();
        public Texture2D[] DeathFrames = Array.Empty<Texture2D>();
        public Texture2D[] DeathFlippedFrames = Array.Empty<Texture2D>();
        public UnitActionSetSpec? ActionSpec;
        public Dictionary<string, Texture2D[]> ActionNormal = new(StringComparer.Ordinal);
        public Dictionary<string, Texture2D[]> ActionFlipped = new(StringComparer.Ordinal);
        public float ContentTopRatio = 0.08f;
        public float ContentHeightRatio = 0.72f;
        public float ContentWidthRatio = 0.62f;
    }

    public sealed class FxTextureSet
    {
        public string Kind { get; init; } = string.Empty;
        public string Anchor { get; init; } = "center";
        public int FrameWidth { get; init; } = 64;
        public int FrameHeight { get; init; } = 64;
        public Texture2D[] Frames { get; init; } = Array.Empty<Texture2D>();
    }

    private static readonly Dictionary<string, UnitEntry> UnitMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> BuildingMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> BuildingIconMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string?> BuildingUnitMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> CastleMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> UiIconMap = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, FxTextureSet> FxMap = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<(Texture2D Source, int Size, bool TrimBottom, bool Grayscale), Texture2D> CardThumbCache = new();

    public static bool IsLoaded { get; private set; }
    public static int FrameWidth { get; private set; } = 96;
    public static int FrameHeight { get; private set; } = 96;
    public static float FootAnchorRatio { get; private set; } = 89f / 96f;
    public static int BuildingCanvasSize { get; private set; } = 128;
    public static float BuildingFootAnchorRatio { get; private set; } = 121f / 128f;
    public static Texture2D? BackgroundTexture { get; private set; }
    public static string BackgroundKey { get; private set; } = BackgroundThemeLogic.MeadowKey;
    private static string? _backgroundRootDir;
    private static string _meadowBackgroundPath = "backgrounds/lane_meadow.png";
    private static readonly Dictionary<string, string> BackgroundPaths = new(StringComparer.Ordinal);

    public static void Reset()
    {
        UnitMap.Clear();
        BuildingMap.Clear();
        BuildingIconMap.Clear();
        BuildingUnitMap.Clear();
        CastleMap.Clear();
        UiIconMap.Clear();
        FxMap.Clear();
        CardThumbCache.Clear();
        if (BackgroundTexture is not null)
        {
            BackgroundTexture.Dispose();
        }

        BackgroundTexture = null;
        BackgroundKey = BackgroundThemeLogic.MeadowKey;
        _backgroundRootDir = null;
        _meadowBackgroundPath = "backgrounds/lane_meadow.png";
        BackgroundPaths.Clear();
        IsLoaded = false;
        FrameWidth = 96;
        FrameHeight = 96;
        FootAnchorRatio = 89f / 96f;
        BuildingCanvasSize = 128;
        BuildingFootAnchorRatio = 121f / 128f;
    }

    /// <summary>Loads manifest.json from an external filesystem directory.</summary>
    public static string? LoadFromDirectory(string directory) =>
        LoadFromRoot(Path.GetFullPath(directory), strict: true);

    /// <summary>Loads pixel art bundled inside the project/exported package (res://).</summary>
    public static string? LoadFromResource(string resRoot) =>
        LoadFromRoot(resRoot.TrimEnd('/'), strict: false);

    private static string? LoadFromRoot(string rootDir, bool strict)
    {
        Reset();
        try
        {
            _backgroundRootDir = rootDir;
            var manifestPath = CombinePath(rootDir, "manifest.json");
            if (!Godot.FileAccess.FileExists(manifestPath))
            {
                return strict ? $"manifest.json not found in {rootDir}" : null;
            }

            var manifestText = ReadTextFile(manifestPath);
            if (manifestText is null)
            {
                return strict ? $"cannot read {manifestPath}" : null;
            }

            using var doc = JsonDocument.Parse(manifestText);
            var root = doc.RootElement;
            if (root.TryGetProperty("frameWidth", out var fw) && fw.ValueKind == JsonValueKind.Number)
            {
                FrameWidth = fw.GetInt32();
            }

            if (root.TryGetProperty("frameHeight", out var fh) && fh.ValueKind == JsonValueKind.Number)
            {
                FrameHeight = fh.GetInt32();
            }

            if (root.TryGetProperty("footAnchorY", out var ay) && ay.ValueKind == JsonValueKind.Number)
            {
                FootAnchorRatio = (float)(ay.GetDouble() + 1.0) / Math.Max(1, FrameHeight);
            }

            if (root.TryGetProperty("buildingCanvasSize", out var bs) && bs.ValueKind == JsonValueKind.Number)
            {
                BuildingCanvasSize = bs.GetInt32();
            }

            if (root.TryGetProperty("buildingFootAnchorY", out var bay) && bay.ValueKind == JsonValueKind.Number)
            {
                BuildingFootAnchorRatio = (float)(bay.GetDouble() + 1.0) / Math.Max(1, BuildingCanvasSize);
            }

            var loadedUnits = 0;
            if (root.TryGetProperty("units", out var unitsEl) && unitsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in unitsEl.EnumerateObject())
                {
                    if (!prop.Value.TryGetProperty("frames", out var framesEl) ||
                        framesEl.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    var normal = LoadTextureArray(
                        rootDir,
                        framesEl,
                        out var flipped,
                        out var walkTop,
                        out var walkHeightRatio,
                        out var walkWidthRatio);
                    Texture2D[] attackNormal = Array.Empty<Texture2D>();
                    Texture2D[] attackFlipped = Array.Empty<Texture2D>();
                    var atkTop = 1f;
                    if (prop.Value.TryGetProperty("attackFrames", out var atkEl) &&
                        atkEl.ValueKind == JsonValueKind.Array)
                    {
                        attackNormal = LoadTextureArray(rootDir, atkEl, out attackFlipped, out atkTop, out _, out _);
                    }

                    Texture2D[] castNormal = Array.Empty<Texture2D>();
                    Texture2D[] castFlipped = Array.Empty<Texture2D>();
                    var castTop = 1f;
                    if (prop.Value.TryGetProperty("castFrames", out var castEl) &&
                        castEl.ValueKind == JsonValueKind.Array)
                    {
                        castNormal = LoadTextureArray(rootDir, castEl, out castFlipped, out castTop, out _, out _);
                    }

                    Texture2D[] deathNormal = Array.Empty<Texture2D>();
                    Texture2D[] deathFlipped = Array.Empty<Texture2D>();
                    if (prop.Value.TryGetProperty("deathFrames", out var deathEl) &&
                        deathEl.ValueKind == JsonValueKind.Array)
                    {
                        deathNormal = LoadTextureArray(rootDir, deathEl, out deathFlipped, out _, out _, out _);
                    }

                    UnitActionSetSpec? actionSpec = null;
                    var actionMinTopRatio = 1f;
                    var actionNormal = new Dictionary<string, Texture2D[]>(StringComparer.Ordinal);
                    var actionFlipped = new Dictionary<string, Texture2D[]>(StringComparer.Ordinal);
                    if (prop.Value.TryGetProperty("actionSet", out var asEl) && asEl.ValueKind == JsonValueKind.Object)
                    {
                        actionSpec = UnitActionSetSpec.FromJson(asEl);
                        if (actionSpec is not null)
                        {
                            foreach (var kv in actionSpec.Clips)
                            {
                                var (norm, flip) = LoadFramePaths(rootDir, kv.Value.FramePaths, out var clipTopRatio);
                                if (norm.Length == kv.Value.FrameCount)
                                {
                                    actionNormal[kv.Key] = norm;
                                    actionFlipped[kv.Key] = flip;
                                    if (clipTopRatio < actionMinTopRatio)
                                    {
                                        actionMinTopRatio = clipTopRatio;
                                    }
                                }
                                else
                                {
                                    // Missing frames must never produce a partially-shifted pose table: drop the whole action set to fallback.
                                    actionSpec = null;
                                    actionMinTopRatio = 1f;
                                    actionNormal.Clear();
                                    actionFlipped.Clear();
                                    break;
                                }
                            }
                        }
                    }

                    if (normal.Length > 0)
                    {
                        // 86.8.4 (R6): include actionSet clip top bounds so raised weapons/staves never sit under HP bars.
                        var minTop = Math.Min(Math.Min(walkTop, atkTop), Math.Min(castTop, actionMinTopRatio));
                        var contentTop = minTop < 0.99f ? Math.Clamp(minTop, 0f, 0.85f) : 0.08f;
                        UnitMap[prop.Name] = new UnitEntry
                        {
                            Frames = normal,
                            FlippedFrames = flipped,
                            AttackFrames = attackNormal,
                            AttackFlippedFrames = attackFlipped,
                            CastFrames = castNormal,
                            CastFlippedFrames = castFlipped,
                            DeathFrames = deathNormal,
                            DeathFlippedFrames = deathFlipped,
                            ActionSpec = actionSpec,
                            ActionNormal = actionNormal,
                            ActionFlipped = actionFlipped,
                            ContentTopRatio = contentTop,
                            ContentHeightRatio = walkHeightRatio,
                            ContentWidthRatio = walkWidthRatio,
                        };
                        loadedUnits++;
                    }
                }
            }

            if (root.TryGetProperty("buildings", out var bEl) && bEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in bEl.EnumerateObject())
                {
                    if (prop.Value.TryGetProperty("unitId", out var uEl) &&
                        uEl.ValueKind == JsonValueKind.String)
                    {
                        BuildingUnitMap[prop.Name] = uEl.GetString();
                    }
                    else
                    {
                        BuildingUnitMap[prop.Name] = null;
                    }

                    var relIcon = prop.Value.TryGetProperty("iconImage", out var iconEl) && iconEl.ValueKind == JsonValueKind.String
                        ? iconEl.GetString()
                        : null;
                    if (!string.IsNullOrWhiteSpace(relIcon))
                    {
                        var iconTex = LoadTextureFromFile(rootDir, relIcon);
                        if (iconTex is not null)
                        {
                            BuildingIconMap[prop.Name] = iconTex;
                        }
                    }

                    if (!prop.Value.TryGetProperty("image", out var imgEl) || imgEl.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var tex = LoadTextureFromFile(rootDir, imgEl.GetString());
                    if (tex is not null)
                    {
                        BuildingMap[prop.Name] = tex;
                    }
                }
            }

            if (root.TryGetProperty("castles", out var cEl) && cEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in cEl.EnumerateObject())
                {
                    var relCi = prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString()
                        : prop.Value.TryGetProperty("image", out var ci) && ci.ValueKind == JsonValueKind.String
                            ? ci.GetString()
                            : null;
                    var cTex = LoadTextureFromFile(rootDir, relCi);
                    if (cTex is not null)
                    {
                        CastleMap[prop.Name] = cTex;
                    }
                }
            }

            if (root.TryGetProperty("uiIcons", out var uiEl) && uiEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in uiEl.EnumerateObject())
                {
                    var relUi = prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString()
                        : null;
                    var uiTex = LoadTextureFromFile(rootDir, relUi);
                    if (uiTex is not null)
                    {
                        UiIconMap[prop.Name] = uiTex;
                    }
                }
            }

            if (root.TryGetProperty("fx", out var fxEl) && fxEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in fxEl.EnumerateObject())
                {
                    if (!prop.Value.TryGetProperty("frames", out var fxFramesEl) ||
                        fxFramesEl.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    var kind = prop.Value.TryGetProperty("kind", out var kEl) && kEl.ValueKind == JsonValueKind.String
                        ? kEl.GetString() ?? string.Empty
                        : string.Empty;
                    var anchor = prop.Value.TryGetProperty("anchor", out var aEl) && aEl.ValueKind == JsonValueKind.String
                        ? aEl.GetString() ?? "center"
                        : "center";
                    var fxW = prop.Value.TryGetProperty("frameWidth", out var fwEl) && fwEl.ValueKind == JsonValueKind.Number
                        ? fwEl.GetInt32()
                        : 64;
                    var fxH = prop.Value.TryGetProperty("frameHeight", out var fhEl) && fhEl.ValueKind == JsonValueKind.Number
                        ? fhEl.GetInt32()
                        : 64;

                    var loadedFrames = new List<Texture2D>();
                    foreach (var item in fxFramesEl.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.String)
                        {
                            continue;
                        }

                        var tex = LoadTextureFromFile(rootDir, item.GetString());
                        if (tex is not null)
                        {
                            loadedFrames.Add(tex);
                        }
                    }

                    if (loadedFrames.Count > 0)
                    {
                        FxMap[prop.Name] = new FxTextureSet
                        {
                            Kind = kind,
                            Anchor = anchor,
                            FrameWidth = fxW,
                            FrameHeight = fxH,
                            Frames = loadedFrames.ToArray(),
                        };
                    }
                }
            }

            if (root.TryGetProperty("backgrounds", out var bgsProp) && bgsProp.ValueKind == JsonValueKind.Object)
            {
                foreach (var bgEntry in bgsProp.EnumerateObject())
                {
                    if (bgEntry.Value.ValueKind == JsonValueKind.String && bgEntry.Value.GetString() is { Length: > 0 } bgRel)
                    {
                        BackgroundPaths[bgEntry.Name] = bgRel;
                    }
                }
            }

            if (root.TryGetProperty("background", out var bgProp) && bgProp.ValueKind == JsonValueKind.String && bgProp.GetString() is { Length: > 0 } legacyBg)
            {
                _meadowBackgroundPath = legacyBg;
                BackgroundPaths[BackgroundThemeLogic.MeadowKey] = legacyBg;
            }
            else if (BackgroundPaths.TryGetValue(BackgroundThemeLogic.MeadowKey, out var dictMeadow))
            {
                _meadowBackgroundPath = dictMeadow;
            }

            BackgroundTexture = LoadTextureFromFile(rootDir, _meadowBackgroundPath);
            BackgroundKey = BackgroundThemeLogic.MeadowKey;

            if (BackgroundTexture is null)
            {
                foreach (var candidate in new[]
                {
                    "backgrounds/lane_meadow.png",
                    "terrain/battlefield_preview_1920x1080.png",
                    "terrain/bright_lane_bg.png",
                })
                {
                    BackgroundTexture = LoadTextureFromFile(rootDir, candidate);
                    if (BackgroundTexture is not null)
                    {
                        break;
                    }
                }
            }

            IsLoaded = loadedUnits > 0 || BuildingMap.Count > 0 || BackgroundTexture is not null;
            GD.Print($"[BastionDuel] pixel art loaded: units={UnitMap.Count} buildings={BuildingMap.Count} background={(BackgroundTexture is not null)} from {rootDir}");
            if (FxMap.Count > 0)
            {
                GD.Print($"[BastionDuel] fx art loaded: count={FxMap.Count} from {rootDir}");
            }
            return IsLoaded ? null : "manifest produced zero textures";
        }
        catch (Exception ex)
        {
            Reset();
            return ex.Message;
        }
    }

    private static string CombinePath(string root, string rel)
    {
        var cleanRel = rel.Replace('\\', '/').TrimStart('/');
        if (root.StartsWith("res://", StringComparison.Ordinal) || root.StartsWith("user://", StringComparison.Ordinal))
        {
            return $"{root}/{cleanRel}";
        }

        return Path.Combine(root, cleanRel.Replace('/', Path.DirectorySeparatorChar));
    }

    private static byte[]? ReadFileBytes(string path)
    {
        if (!Godot.FileAccess.FileExists(path))
        {
            return null;
        }

        using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (f is null)
        {
            return null;
        }

        var bytes = f.GetBuffer((long)f.GetLength());
        return bytes.Length > 0 ? bytes : null;
    }

    private static string? ReadTextFile(string path)
    {
        var bytes = ReadFileBytes(path);
        return bytes is null ? null : System.Text.Encoding.UTF8.GetString(bytes);
    }

    private static (Texture2D[] Normal, Texture2D[] Flipped) LoadFramePaths(string rootDir, IReadOnlyList<string> relPaths, out float minContentTopRatio)
    {
        var normal = new List<Texture2D>(relPaths.Count);
        var flip = new List<Texture2D>(relPaths.Count);
        minContentTopRatio = 1f;
        foreach (var rel in relPaths)
        {
            var img = LoadImageFromFile(rootDir, rel);
            if (img is null)
            {
                continue;
            }

            MeasureOpaqueBounds(img, out var topRatio, out _, out _);
            if (topRatio < minContentTopRatio)
            {
                minContentTopRatio = topRatio;
            }

            normal.Add(ImageTexture.CreateFromImage(img));
            img.FlipX();
            flip.Add(ImageTexture.CreateFromImage(img));
            img.Dispose();
        }

        return (normal.ToArray(), flip.ToArray());
    }

    public static UnitActionSetSpec? GetUnitActionSetSpec(string? unitId) =>
        unitId is not null && UnitMap.TryGetValue(unitId, out var entry) ? entry.ActionSpec : null;

    public static Texture2D? GetUnitActionFrame(string? unitId, string clipKey, int frameIndex, bool flipX = false)
    {
        if (unitId is null || !UnitMap.TryGetValue(unitId, out var entry) || entry.ActionSpec is null)
        {
            return null;
        }

        if (!entry.ActionNormal.TryGetValue(clipKey, out var normal))
        {
            return null;
        }

        var frames = flipX ? entry.ActionFlipped[clipKey] : normal;
        if (frames.Length == 0)
        {
            return null;
        }

        var idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        return frames[idx];
    }

    private static Texture2D[] LoadTextureArray(
        string rootDir,
        JsonElement arrayEl,
        out Texture2D[] flipped,
        out float minContentTopRatio,
        out float visibleHeightRatio,
        out float visibleWidthRatio)
    {
        var normal = new List<Texture2D>();
        var flip = new List<Texture2D>();
        minContentTopRatio = 1f;
        visibleHeightRatio = 0.72f;
        visibleWidthRatio = 0.62f;
        var measuredFirst = false;
        foreach (var frameEl in arrayEl.EnumerateArray())
        {
            if (frameEl.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var rel = frameEl.GetString();
            var img = LoadImageFromFile(rootDir, rel);
            if (img is null)
            {
                continue;
            }

            MeasureOpaqueBounds(img, out var topRatio, out var heightRatio, out var widthRatio);
            if (topRatio < minContentTopRatio)
            {
                minContentTopRatio = topRatio;
            }

            if (!measuredFirst)
            {
                visibleHeightRatio = heightRatio;
                visibleWidthRatio = widthRatio;
                measuredFirst = true;
            }

            normal.Add(ImageTexture.CreateFromImage(img));
            img.FlipX();
            flip.Add(ImageTexture.CreateFromImage(img));
            img.Dispose();
        }

        flipped = flip.ToArray();
        return normal.ToArray();
    }

    private static void MeasureOpaqueBounds(
        Image img,
        out float topRatio,
        out float heightRatio,
        out float widthRatio)
    {
        var w = img.GetWidth();
        var h = img.GetHeight();
        if (w <= 0 || h <= 0)
        {
            topRatio = 0.08f;
            heightRatio = 0.72f;
            widthRatio = 0.62f;
            return;
        }

        var minX = w;
        var maxX = -1;
        var minY = h;
        var maxY = -1;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (img.GetPixel(x, y).A > 0.06f)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxY < minY || maxX < minX)
        {
            topRatio = 0.08f;
            heightRatio = 0.72f;
            widthRatio = 0.62f;
            return;
        }

        topRatio = minY / (float)h;
        heightRatio = (maxY - minY + 1) / (float)h;
        widthRatio = (maxX - minX + 1) / (float)w;
    }

    /// <summary>Returns the topmost visible pixel row ratio [0, 0.85] for aligning unit HP bars above short sprites.</summary>
    public static float GetUnitContentTopRatio(string unitId) =>
        UnitMap.TryGetValue(unitId, out var entry) ? entry.ContentTopRatio : 0.08f;

    /// <summary>Returns measured opaque height ratio of walk frame 0 in [0, 1].</summary>
    public static float GetUnitContentHeightRatio(string unitId) =>
        UnitMap.TryGetValue(unitId, out var entry) ? entry.ContentHeightRatio : 0.72f;

    /// <summary>Returns measured opaque width ratio of walk frame 0 in [0, 1].</summary>
    public static float GetUnitContentWidthRatio(string unitId) =>
        UnitMap.TryGetValue(unitId, out var entry) ? entry.ContentWidthRatio : 0.62f;

    public static bool HasBackgroundEntry(string key) => BackgroundPaths.ContainsKey(key);

    public static string? GetBackgroundPath(string key) => BackgroundPaths.TryGetValue(key, out var p) ? p : null;

    /// <summary>
    /// Switch only the battlefield background texture (never reloads unit/building atlases, never touches battle RNG).
    /// Disposes the previous owned background texture so switching themes does not leak GPU textures.
    /// Missing key or missing texture falls back to meadow; if meadow is unavailable too, keeps geometric fallback.
    /// </summary>
    public static string SetBackground(string? key)
    {
        var norm = BackgroundThemeLogic.NormalizeKey(key);
        var rootDir = _backgroundRootDir;
        if (rootDir is null)
        {
            return BackgroundKey;
        }

        if (BackgroundPaths.TryGetValue(norm, out var rel) &&
            LoadTextureFromFile(rootDir, rel) is { } tex)
        {
            ReplaceOwnedBackground(tex, norm);
            return BackgroundKey;
        }

        var meadowRel = BackgroundPaths.TryGetValue(BackgroundThemeLogic.MeadowKey, out var mRel) ? mRel : _meadowBackgroundPath;
        if (LoadTextureFromFile(rootDir, meadowRel) is { } meadowTex)
        {
            ReplaceOwnedBackground(meadowTex, BackgroundThemeLogic.MeadowKey);
        }

        return BackgroundKey;
    }

    private static void ReplaceOwnedBackground(Texture2D next, string key)
    {
        var prev = BackgroundTexture;
        BackgroundTexture = next;
        BackgroundKey = key;
        if (prev is not null && !ReferenceEquals(prev, next))
        {
            prev.Dispose();
        }

        GD.Print($"[BastionDuel] background switched: key={key} size={next.GetWidth()}x{next.GetHeight()}");
    }

    private static Texture2D? LoadTextureFromFile(string rootDir, string? rel)
    {
        var img = LoadImageFromFile(rootDir, rel);
        if (img is null)
        {
            return null;
        }

        var tex = ImageTexture.CreateFromImage(img);
        img.Dispose();
        return tex;
    }

    private static Image? LoadImageFromFile(string rootDir, string? rel)
    {
        if (string.IsNullOrWhiteSpace(rel))
        {
            return null;
        }

        // Inside the project or an exported .pck: Godot imports PNGs to .ctex and
        // remaps their paths, so ResourceLoader resolves them in both modes.
        // External --pixel-art-dir paths fall through to raw PNG bytes below.
        if (rootDir.StartsWith("res://", StringComparison.Ordinal))
        {
            var resPath = CombinePath(rootDir, rel);
            if (ResourceLoader.Exists(resPath, "Texture2D"))
            {
                var tex = ResourceLoader.Load<Texture2D>(resPath);
                var resImg = tex?.GetImage();
                if (resImg is not null && !resImg.IsEmpty())
                {
                    if (resImg.GetFormat() != Image.Format.Rgba8)
                    {
                        resImg.Convert(Image.Format.Rgba8);
                    }

                    return resImg;
                }

                resImg?.Dispose();
            }
        }

        var bytes = ReadFileBytes(CombinePath(rootDir, rel));
        if (bytes is null)
        {
            return null;
        }

        var image = new Image();
        var err = image.LoadPngFromBuffer(bytes);
        if (err != Error.Ok || image.IsEmpty())
        {
            image.Dispose();
            return null;
        }

        if (image.GetFormat() != Image.Format.Rgba8)
        {
            image.Convert(Image.Format.Rgba8);
        }

        return image;
    }

    public static Texture2D? GetUnitFrame(string? unitId, int frameIndex, bool flipX = false)
    {
        if (unitId is null || !UnitMap.TryGetValue(unitId, out var entry) || entry.Frames.Length == 0)
        {
            return null;
        }

        var frames = flipX ? entry.FlippedFrames : entry.Frames;
        var idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        return frames[idx];
    }

    public static int GetUnitWalkFrameCount(string? unitId) =>
        unitId is not null && UnitMap.TryGetValue(unitId, out var entry) && entry.Frames.Length > 0
            ? entry.Frames.Length
            : 4;

    public static bool HasUnitAttack(string? unitId) =>
        unitId is not null &&
        UnitMap.TryGetValue(unitId, out var entry) &&
        entry.AttackFrames.Length > 0;

    public static Texture2D? GetUnitAttackFrame(string? unitId, int frameIndex, bool flipX = false)
    {
        if (!HasUnitAttack(unitId))
        {
            return null;
        }

        var entry = UnitMap[unitId!];
        var frames = flipX ? entry.AttackFlippedFrames : entry.AttackFrames;
        var idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        return frames[idx];
    }

    public static bool HasUnitCast(string? unitId) =>
        unitId is not null &&
        UnitMap.TryGetValue(unitId, out var entry) &&
        entry.CastFrames.Length > 0;

    public static Texture2D? GetUnitCastFrame(string? unitId, int frameIndex, bool flipX = false)
    {
        if (!HasUnitCast(unitId))
        {
            return null;
        }

        var entry = UnitMap[unitId!];
        var frames = flipX ? entry.CastFlippedFrames : entry.CastFrames;
        var idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        return frames[idx];
    }

    public static bool HasUnitDeath(string? unitId) =>
        unitId is not null &&
        UnitMap.TryGetValue(unitId, out var entry) &&
        entry.DeathFrames.Length > 0;

    /// <summary>True when the unit has a dedicated actionSet death or air crash clip ().</summary>
    public static bool HasUnitActionDeathOrCrash(string? unitId)
    {
        var spec = GetUnitActionSetSpec(unitId);
        if (spec is null) return false;
        return (spec.TryGetClip(ActionClipKeys.Death, out var d) && d.FrameCount > 0) ||
               (spec.TryGetClip(ActionClipKeys.Crash, out var c) && c.FrameCount > 0);
    }

    public static Texture2D? GetUnitDeathFrame(string? unitId, int frameIndex, bool flipX = false)
    {
        if (!HasUnitDeath(unitId))
        {
            return null;
        }

        var entry = UnitMap[unitId!];
        var frames = flipX ? entry.DeathFlippedFrames : entry.DeathFrames;
        var idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        return frames[idx];
    }

    /// <summary>Full-resolution source frame (kept for callers needing the raw sprite).</summary>
    public static Texture2D? GetCardUnitFrame(string buildingId, string? unitId, int frameIndex) =>
        GetCardUnitTexture(buildingId, unitId, frameIndex, sizePx: 0);

    /// <summary>
    /// Transparent card thumbnail pre-filtered from the shared source texture.
    /// When sizePx &gt; 0, returns an ImageTexture of exactly sizePx x sizePx so the
    /// card draws it 1:1 with no runtime scaling. No opaque background is baked in.
    /// </summary>
    public static Texture2D? GetCardUnitTexture(string buildingId, string? unitId, int frameIndex, int sizePx, bool grayscale = false)
    {
        if (BuildingIconMap.TryGetValue(buildingId, out var iconTex))
        {
            return sizePx > 0 ? GetOrCreateThumb(iconTex, sizePx, trimBottom: false, grayscale) : iconTex;
        }

        var direct = GetUnitFrame(unitId, frameIndex);
        if (direct is not null)
        {
            return sizePx > 0 ? GetOrCreateThumb(direct, sizePx, trimBottom: true, grayscale) : direct;
        }

        if (BuildingUnitMap.TryGetValue(buildingId, out var mapped) && mapped is not null)
        {
            var fallback = GetUnitFrame(mapped, frameIndex);
            return fallback is not null && sizePx > 0
                ? GetOrCreateThumb(fallback, sizePx, trimBottom: true, grayscale)
                : fallback;
        }

        return null;
    }

    public static Texture2D? GetBuildingTexture(string? buildingId) =>
        buildingId is not null && BuildingMap.TryGetValue(buildingId, out var tex) ? tex : null;

    public static Texture2D? GetCardBuildingTexture(string buildingId, int sizePx, bool grayscale = false)
    {
        var source = GetBuildingTexture(buildingId);
        if (source is null || sizePx <= 0)
        {
            return source;
        }

        return GetOrCreateThumb(source, sizePx, trimBottom: false, grayscale);
    }

    public static Texture2D? GetUnitThumb(string? unitId, int sizePx, bool grayscale = false)
    {
        var source = GetUnitFrame(unitId, 0);
        if (source is null || sizePx <= 0)
        {
            return source;
        }

        return GetOrCreateThumb(source, sizePx, trimBottom: true, grayscale);
    }

    private static Texture2D GetOrCreateThumb(Texture2D source, int sizePx, bool trimBottom, bool grayscale = false)
    {
        var key = (source, sizePx, trimBottom, grayscale);
        if (CardThumbCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var src = source.GetImage();
        if (src.GetFormat() != Image.Format.Rgba8)
        {
            src.Convert(Image.Format.Rgba8);
        }

        var used = FindContentRect(src);
        Texture2D result;
        using (var region = src.GetRegion(used))
        {
            var maxDim = Math.Max(8, sizePx - 1);
            var regionW = region.GetWidth();
            var regionH = region.GetHeight();
            // Integer-factor nearest neighbour shrink (§6.3 / batch 87.5.1):
            // pick the smallest integer step whose result still fits the box and
            // resample with NEAREST, so the pixels stay crisp instead of being
            // blurred by a non-integer Lanczos pre-scale. The result is then
            // blitted 1:1 into the square canvas.
            var factor = Math.Max(1, (int)Math.Ceiling(Math.Max(regionW, regionH) / (double)maxDim));
            var w = Math.Max(1, (int)Math.Ceiling(regionW / (double)factor));
            var h = Math.Max(1, (int)Math.Ceiling(regionH / (double)factor));
            if (w != regionW || h != regionH)
            {
                region.Resize(w, h, Image.Interpolation.Nearest);
            }

            using var canvas = Image.CreateEmpty(sizePx, sizePx, false, Image.Format.Rgba8);
            canvas.Fill(new Color(0f, 0f, 0f, 0f));
            var x = (sizePx - w) / 2;
            var y = trimBottom ? sizePx - h - 2 : (sizePx - h) / 2;
            canvas.BlitRect(region, new Rect2I(0, 0, w, h), new Vector2I(x, y));
            if (grayscale)
            {
                ApplyGrayscale(canvas, brightness: 0.56f, lift: 0);
            }

            result = ImageTexture.CreateFromImage(canvas);
        }

        src.Dispose();
        CardThumbCache[key] = result;
        return result;
    }

    /// <summary>
    /// Convert an RGBA8 image in place to a soft neutral grayscale (alpha kept
    /// intact so transparent pixels never turn into an opaque grey square).
    /// </summary>
    private static void ApplyGrayscale(Image image, float brightness, int lift)
    {
        var w = image.GetWidth();
        var h = image.GetHeight();
        var bytes = image.GetData();
        for (var i = 0; i + 3 < bytes.Length; i += 4)
        {
            if (bytes[i + 3] == 0)
            {
                continue;
            }

            var lum = (bytes[i] * 299 + bytes[i + 1] * 587 + bytes[i + 2] * 114) / 1000;
            var gray = (int)Math.Clamp(lum * brightness + lift, 0, 255);
            bytes[i] = (byte)gray;
            bytes[i + 1] = (byte)gray;
            bytes[i + 2] = (byte)gray;
        }

        image.SetData(w, h, false, Image.Format.Rgba8, bytes);
    }

    private static Rect2I FindContentRect(Image image)
    {
        var w = image.GetWidth();
        var h = image.GetHeight();
        var data = image.GetData();
        var minX = w;
        var minY = h;
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                if (data[row + x * 4 + 3] > 24)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
        {
            return new Rect2I(0, 0, w, h);
        }

        var x0 = Math.Max(0, minX - 1);
        var y0 = Math.Max(0, minY - 1);
        var x1 = Math.Min(w, maxX + 2);
        var y1 = Math.Min(h, maxY + 2);
        return new Rect2I(x0, y0, x1 - x0, y1 - y0);
    }

    public static Texture2D? GetUiIconThumb(string? iconKey, int sizePx, bool grayscale = false)
    {
        if (iconKey is null || !UiIconMap.TryGetValue(iconKey, out var tex) || sizePx <= 0)
        {
            return null;
        }

        return GetOrCreateThumb(tex, sizePx, trimBottom: false, grayscale);
    }

    public static Texture2D? GetFxThumb(string? fxKey, int frameIndex, int sizePx, bool grayscale = false)
    {
        if (string.IsNullOrWhiteSpace(fxKey) || sizePx <= 0 ||
            !FxMap.TryGetValue(fxKey, out var set) || set.Frames.Length == 0)
        {
            return null;
        }

        var idx = Math.Clamp(frameIndex, 0, set.Frames.Length - 1);
        return GetOrCreateThumb(set.Frames[idx], sizePx, trimBottom: false, grayscale);
    }

    public static bool HasFx(string? key) =>
        !string.IsNullOrWhiteSpace(key) &&
        FxMap.TryGetValue(key, out var set) &&
        set.Frames.Length > 0;

    public static Texture2D[] GetFxFrames(string key) =>
        FxMap.TryGetValue(key, out var set) ? set.Frames : Array.Empty<Texture2D>();

    public static bool TryGetFx(string key, out FxTextureSet set) =>
        FxMap.TryGetValue(key, out set!);

    private static readonly IReadOnlyDictionary<string, string> CastleTextureKeyByRace = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["人類"] = "human",
        ["精靈"] = "elf",
        ["夜精靈"] = "nightelf",
        ["機械"] = "mech",
        ["獸人"] = "orc",
        ["北方"] = "north",
        ["納迦"] = "naga",
        ["混亂"] = "chaos",
        ["不死"] = "undead",
        ["墮落"] = "fallen",
    };

    public static Texture2D? GetCastleTexture(BattleSimulation sim, FactionId owner)
    {
        var race = owner == FactionId.Player ? sim.PlayerSlice.PlayerRace : sim.EnemySlice.PlayerRace;
        var key = CastleTextureKeyByRace.TryGetValue(race, out var mappedKey) ? mappedKey : "human";
        if (CastleMap.TryGetValue(key, out var tex))
        {
            return tex;
        }

        return CastleMap.TryGetValue("human", out var fallbackTex) ? fallbackTex : null;
    }
}
