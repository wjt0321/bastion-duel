using System.Collections.ObjectModel;

namespace BastionDuel.Game;

/// <summary>
/// Godot-free registry that maps a stable semantic key to exactly one UI icon
/// key (§6.3).
///
/// Why it exists: <c>icon_swords</c> used to mean "auto spawn", "attack",
/// "weapon", "damage", "unit", "shop item fallback" and "skill fallback" at the
/// same time, <c>menu_tech</c> meant "tech level", "tech research tool" and
/// "tech limit toggle", and <c>icon_crown</c> was a catch-all. This table
/// removes the overload: every semantic key owns one icon key, and no icon key
/// is shared by two semantics.
///
/// Rules:
///   * semantic keys are stable English identifiers (never rename casually);
///   * one icon key == one meaning (the static constructor throws on a
///     duplicated icon key);
///   * every icon key must exist in <c>assets/pixel/manifest.json</c>
///     (<c>uiIcons</c> section) so the texture lookup never silently fails;
///   * unknown semantics resolve to <see cref="PlaceholderIconKey"/> and are
///     accumulated in <see cref="MissingSemantics"/> for diagnostics.
///
/// Pure logic on purpose: no <c>using Godot</c>, so it stays offline testable.
/// </summary>
public static class UiIconSemantics
{
    /// <summary>
    /// Explicit placeholder icon key used when a semantic key has no mapping.
    ///
    /// NOTE: the repository has no "question mark" artwork. This is a
    /// temporary stand-in picked from the existing <c>uiIcons</c> set
    /// (a manual you open when a row is undocumented). When a dedicated
    /// <c>icon_missing</c> asset lands (32x32, transparent background, 1px
    /// dark outline, grey plate with a question mark) it should be registered
    /// in the manifest and this constant should point at it.
    /// </summary>
    public const string PlaceholderIconKey = "menu_help";

    /// <summary>Semantic key that explicitly requests the placeholder icon.</summary>
    public const string MissingSemanticKey = "missing";

    private static readonly Dictionary<string, string> SemanticIcons = new()
    {
        // --- resources and combat statistics (hover card rows) ---
        ["hp"] = "icon_hp",
        ["mana"] = "icon_mana",
        ["armor"] = "icon_armor",
        ["gold"] = "icon_gold",
        ["lumber"] = "icon_lumber",
        ["population"] = "icon_population",
        ["timer"] = "icon_clock",
        ["kills"] = "icon_skull",
        ["range"] = "icon_range",
        ["speed"] = "icon_speed",
        ["faction"] = "icon_crown",
        ["upgrade"] = "opt_apply",

        // --- combat and unit production (the former icon_swords overload) ---
        ["attack"] = "icon_swords",
        ["weapon"] = "shop_staff_1",
        ["damage"] = "shop_mine",
        ["unit"] = "shop_drum",
        ["auto_spawn"] = "shop_horn",

        // --- tech family (the former menu_tech overload) ---
        ["tech_research"] = "menu_tech",
        ["tech_level"] = "menu_encyclopedia",
        ["tech_limit_toggle"] = "menu_settings",

        // --- match modes and menu affordances that carry a real meaning ---
        ["challenge"] = "menu_start",
        ["mutation"] = "shop_mana_rune",
        ["nuclear_mode"] = "menu_nuclear",

        // --- fallbacks ---
        ["shop_item_fallback"] = "icon_gem",
        ["skill_fallback"] = "shop_spellbook",
        [MissingSemanticKey] = PlaceholderIconKey,

        // --- skill / status buckets (behaviour of ProductionHudCatalog) ---
        ["skill_crit"] = "status_crit",
        ["skill_evade"] = "status_evade",
        ["skill_reflect"] = "status_reflect",
        ["skill_stun"] = "status_stun",
        ["skill_slow"] = "status_slow",
        ["skill_root"] = "status_root",
        ["skill_poison"] = "status_poison",
        ["skill_burn"] = "status_burn",
        ["skill_armor_shred"] = "status_armor_shred",
        ["skill_weaken"] = "status_weaken",
        ["skill_berserk"] = "status_berserk",
        ["skill_haste"] = "status_haste",
        ["skill_mana_shield"] = "status_mana_shield",
        ["skill_shield_blue"] = "status_shield_blue",
        ["skill_buff_armor"] = "status_buff_armor",
        ["skill_lifesteal"] = "status_lifesteal",
        ["skill_stealth"] = "status_stealth",
        ["skill_sleep"] = "status_sleep",
        ["skill_sheep"] = "status_sheep",
        ["skill_legendary"] = "icon_star",
        ["skill_buff_atk"] = "status_buff_atk",
    };

    private static readonly ReadOnlyDictionary<string, string> ReadOnlyIcons =
        new(SemanticIcons);

    private static readonly HashSet<string> Missing = new(StringComparer.Ordinal);
    private static readonly object MissingGate = new();

    static UiIconSemantics()
    {
        var owner = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in SemanticIcons)
        {
            if (owner.TryGetValue(pair.Value, out var other))
            {
                throw new InvalidOperationException(
                    $"UiIconSemantics: icon '{pair.Value}' is used by both '{other}' and '{pair.Key}'.");
            }

            owner[pair.Value] = pair.Key;
        }

        if (!SemanticIcons.TryGetValue(MissingSemanticKey, out var placeholder) ||
            !string.Equals(placeholder, PlaceholderIconKey, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "UiIconSemantics: the 'missing' semantic must map to PlaceholderIconKey.");
        }
    }

    /// <summary>All known semantic keys with their single icon key.</summary>
    public static IReadOnlyDictionary<string, string> Map => ReadOnlyIcons;

    /// <summary>
    /// Semantic keys that were requested at runtime but have no mapping.
    /// Accumulated across the session so a single read shows every gap.
    /// </summary>
    public static IReadOnlyCollection<string> MissingSemantics
    {
        get
        {
            lock (MissingGate)
            {
                return new HashSet<string>(Missing, StringComparer.Ordinal);
            }
        }
    }

    /// <summary>
    /// Icon key for a semantic key. Unknown (or empty) semantic keys resolve to
    /// <see cref="PlaceholderIconKey"/> and are recorded in
    /// <see cref="MissingSemantics"/>.
    /// </summary>
    public static string IconKeyFor(string semantic)
    {
        if (!string.IsNullOrEmpty(semantic) && SemanticIcons.TryGetValue(semantic, out var iconKey))
        {
            return iconKey;
        }

        if (!string.IsNullOrEmpty(semantic))
        {
            lock (MissingGate)
            {
                Missing.Add(semantic);
            }
        }

        return PlaceholderIconKey;
    }

    /// <summary>
    /// Non-mutating lookup: returns false and leaves the missing collection
    /// untouched when the semantic key is unknown.
    /// </summary>
    public static bool TryGetIconKey(string semantic, out string iconKey)
    {
        if (!string.IsNullOrEmpty(semantic) && SemanticIcons.TryGetValue(semantic, out var found))
        {
            iconKey = found;
            return true;
        }

        iconKey = PlaceholderIconKey;
        return false;
    }
}
