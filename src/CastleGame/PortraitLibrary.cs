using Godot;

namespace BastionDuel.Game;

/// <summary>
/// 87.4 hand-painted unit portraits. Dock cards use the head/shoulder crop and
/// hover cards the full-body crop, both rendered at the exact pixel size the
/// caller asks for, so one dock never mixes two portrait scales. Units without
/// a portrait return null and the caller falls back to the sprite thumbnail.
/// </summary>
public static class PortraitLibrary
{
    private const string Root = "res://assets/portraits";
    private const string IndexPath = Root + "/index.json";

    private static readonly Dictionary<string, string> HeadPaths = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> FullPaths = new(StringComparer.Ordinal);

    /// <summary>
    /// Same-species variant unit IDs (summon tiers, hydra splits, variant skeletons/imps)
    /// that share their Chinese name and base sprite with a canonical unit. Mapping them
    /// to the canonical portrait keeps all 153 unit IDs on hand-painted portraits instead
    /// of falling back to raw pixel sprite thumbnails on some cards.
    /// </summary>
    public static int AliasCount => PortraitAliases.Count;

    private static readonly Dictionary<string, string> PortraitAliases = new(StringComparer.Ordinal)
    {
        ["n00C"] = "u002",
        ["n01M"] = "u002",
        ["u00B"] = "u002",
        ["n00M"] = "n02F",
        ["n00N"] = "n02F",
        ["n00O"] = "n02F",
        ["n00P"] = "n02F",
        ["n00Q"] = "n02F",
        ["n00R"] = "n02F",
        ["n01L"] = "n00D",
        ["u003"] = "u00A",
        ["n01Q"] = "n01P",
        ["n01R"] = "n01P",
    };
    private static readonly Dictionary<string, Texture2D> Cache = new(StringComparer.Ordinal);
    private static bool _loaded;

    public static bool IsLoaded => _loaded;

    public static int PortraitCount
    {
        get
        {
            EnsureLoaded();
            return HeadPaths.Count;
        }
    }

    public static void Reload()
    {
        HeadPaths.Clear();
        FullPaths.Clear();
        Cache.Clear();
        _loaded = false;
    }

    public static bool HasPortrait(string? unitId)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(unitId))
        {
            return false;
        }

        return HeadPaths.ContainsKey(unitId) ||
            (PortraitAliases.TryGetValue(unitId, out var target) && HeadPaths.ContainsKey(target));
    }

    public static Texture2D? GetHead(string? unitId, int sizePx, bool grayscale = false) =>
        Get(unitId, HeadPaths, "head", sizePx, grayscale);

    public static Texture2D? GetFull(string? unitId, int sizePx, bool grayscale = false) =>
        Get(unitId, FullPaths, "full", sizePx, grayscale);

    private static Texture2D? Get(
        string? unitId,
        Dictionary<string, string> paths,
        string kind,
        int sizePx,
        bool grayscale)
    {
        if (string.IsNullOrEmpty(unitId) || sizePx <= 0)
        {
            return null;
        }

        EnsureLoaded();
        var resolvedId = unitId;
        if (!paths.ContainsKey(resolvedId) && PortraitAliases.TryGetValue(resolvedId, out var aliasTarget))
        {
            resolvedId = aliasTarget;
        }

        var path = paths.TryGetValue(resolvedId, out var mapped)
            ? mapped
            : $"{Root}/{resolvedId}_{kind}.png";
        var key = $"{path}|{sizePx}|{(grayscale ? 1 : 0)}";
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (!ResourceLoader.Exists(path) || ResourceLoader.Load(path) is not Texture2D source)
        {
            return null;
        }

        var texture = Build(source, sizePx, grayscale);
        Cache[key] = texture;
        return texture;
    }

    private static Texture2D Build(Texture2D source, int sizePx, bool grayscale)
    {
        var image = source.GetImage();
        if (image is null)
        {
            return source;
        }

        if (image.IsCompressed())
        {
            image.Decompress();
        }

        if (image.GetFormat() != Image.Format.Rgba8)
        {
            image.Convert(Image.Format.Rgba8);
        }

        if (image.GetWidth() != sizePx || image.GetHeight() != sizePx)
        {
            image.Resize(sizePx, sizePx, Image.Interpolation.Lanczos);
        }

        if (grayscale)
        {
            var data = image.GetData();
            for (var i = 0; i + 3 < data.Length; i += 4)
            {
                var gray = (int)((data[i] * 0.299f) + (data[i + 1] * 0.587f) + (data[i + 2] * 0.114f));
                gray = (int)(gray * 0.6f);
                data[i] = (byte)Math.Clamp(gray, 0, 255);
                data[i + 1] = (byte)Math.Clamp((int)(gray * 1.02f), 0, 255);
                data[i + 2] = (byte)Math.Clamp((int)(gray * 1.08f), 0, 255);
            }

            image = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        }

        return ImageTexture.CreateFromImage(image);
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        if (!Godot.FileAccess.FileExists(IndexPath))
        {
            return;
        }

        using var file = Godot.FileAccess.Open(IndexPath, Godot.FileAccess.ModeFlags.Read);
        if (file is null)
        {
            return;
        }

        var parsed = Json.ParseString(file.GetAsText());
        if (parsed.VariantType == Variant.Type.Array)
        {
            ReadEntries(parsed.AsGodotArray());
            return;
        }

        if (parsed.VariantType != Variant.Type.Dictionary)
        {
            return;
        }

        var dict = parsed.AsGodotDictionary();
        if (dict.TryGetValue("portraits", out var list) && list.VariantType == Variant.Type.Array)
        {
            ReadEntries(list.AsGodotArray());
            return;
        }

        foreach (var entry in dict)
        {
            var unitId = entry.Key.AsString();
            if (!string.IsNullOrEmpty(unitId))
            {
                ReadEntry(unitId, entry.Value);
            }
        }
    }

    private static void ReadEntries(Godot.Collections.Array entries)
    {
        foreach (var entry in entries)
        {
            if (entry.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            var dict = entry.AsGodotDictionary();
            var unitId = FirstString(dict, "unitId", "unit_id", "unit", "id");
            if (!string.IsNullOrEmpty(unitId))
            {
                ReadEntry(unitId, entry);
            }
        }
    }

    private static void ReadEntry(string unitId, Variant value)
    {
        if (value.VariantType == Variant.Type.String)
        {
            var single = Normalize(value.AsString());
            if (single.Contains("_head", StringComparison.Ordinal))
            {
                HeadPaths[unitId] = single;
            }
            else if (single.Contains("_full", StringComparison.Ordinal))
            {
                FullPaths[unitId] = single;
            }

            return;
        }

        if (value.VariantType != Variant.Type.Dictionary)
        {
            return;
        }

        var dict = value.AsGodotDictionary();
        var head = FirstString(dict, "head", "headPath", "headFile", "head_file");
        var full = FirstString(dict, "full", "fullPath", "fullFile", "full_file");
        if (!string.IsNullOrEmpty(head))
        {
            HeadPaths[unitId] = Normalize(head);
        }

        if (!string.IsNullOrEmpty(full))
        {
            FullPaths[unitId] = Normalize(full);
        }
    }

    private static string FirstString(Godot.Collections.Dictionary dict, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (dict.TryGetValue(key, out var value) && value.VariantType == Variant.Type.String)
            {
                var text = value.AsString();
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
            }
        }

        return string.Empty;
    }

    private static string Normalize(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        return path.StartsWith("res://", StringComparison.Ordinal)
            ? path
            : $"{Root}/{path.TrimStart('/')}";
    }
}
