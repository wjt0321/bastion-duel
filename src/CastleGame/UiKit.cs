using Godot;

namespace BastionDuel.Game;

/// <summary>Shared product-shell palette, aligned with BattleView's placeholder art.</summary>
public static class UiPalette
{
    public static readonly Color Background = Color.FromHtml("#08121b");
    public static readonly Color PanelStrong = Color.FromHtml("#101f2f");
    public static readonly Color PanelBorder = Color.FromHtml("#223a4f");
    public static readonly Color Blue = Color.FromHtml("#58b6ff");
    public static readonly Color BlueRim = Color.FromHtml("#8fd3ff");
    public static readonly Color Red = Color.FromHtml("#ff806a");
    public static readonly Color Green = Color.FromHtml("#72d48a");
    public static readonly Color Accent = Color.FromHtml("#ffe3a1");
    public static readonly Color BrightText = Color.FromHtml("#ecf5fb");
    public static readonly Color SoftText = Color.FromHtml("#aec6d7");
    public static readonly Color DimText = Color.FromHtml("#7892a7");
    public static readonly Color ErrorText = Color.FromHtml("#ff9d91");
}

/// <summary>Shared builders for real Godot Controls (buttons, labels, panels).</summary>
public static class UiKit
{
    public enum ActionButtonTone
    {
        Standard,
        RecommendedReady,
        RecommendedWaiting,
        Pending,
    }

    /// <summary>
    /// Production building families for the bottom bar. Buildings on the same
    /// upgrade line share one colour so later upgrades are not mistaken for
    /// unrelated buttons.
    /// </summary>
    public enum ActionFamily
    {
        Default,
        Army,
        Rifle,
        Church,
        Griffin,
        FireMage,
        ArcaneSanctum,
        WeaponLab,
        Support,
    }

    /// <summary>Accent colour for one production building family; shared by
    /// cell icon placeholders and matching hover HUD headers.</summary>
    public static Color ActionFamilyAccent(ActionFamily family) => family switch
    {
        ActionFamily.Army => Color.FromHtml("#6fb9f5"),
        ActionFamily.Rifle => Color.FromHtml("#5fe0cb"),
        ActionFamily.Church => Color.FromHtml("#e5bc5f"),
        ActionFamily.Griffin => Color.FromHtml("#b89df2"),
        ActionFamily.FireMage => Color.FromHtml("#ff9478"),
        ActionFamily.ArcaneSanctum => Color.FromHtml("#e58ad8"),
        ActionFamily.WeaponLab => Color.FromHtml("#b6cf6e"),
        ActionFamily.Support => Color.FromHtml("#93adc0"),
        _ => Color.FromHtml("#7cc9f7"),
    };

    public static StyleBoxFlat MakeButtonBox(string background, string border, int borderWidth)
    {
        return new StyleBoxFlat
        {
            BgColor = Color.FromHtml(background),
            BorderColor = Color.FromHtml(border),
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 10,
            CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        };
    }

    public static void ApplyButtonIcon(Button button, string iconKey, int sizePx = 28, int leftMargin = 28)
    {
        var tex = PixelArtLibrary.GetUiIconThumb(iconKey, sizePx);
        if (tex is null)
        {
            return;
        }

        button.Icon = tex;
        button.IconAlignment = HorizontalAlignment.Left;
        button.Alignment = HorizontalAlignment.Left;
        button.ExpandIcon = false;
        button.AddThemeConstantOverride("h_separation", 10);

        // Adjust only ContentMarginLeft on a duplicate stylebox so shared styles
        // stay untouched and colors/borders/disabled states remain identical.
        foreach (var sbName in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            var sb = button.GetThemeStylebox(sbName);
            if (sb is StyleBoxFlat flat)
            {
                var copy = (StyleBoxFlat)flat.Duplicate();
                copy.ContentMarginLeft = leftMargin;
                button.AddThemeStyleboxOverride(sbName, copy);
            }
        }
    }

    public static Button CreateButton(string name, string text, int fontSize, bool accent)
    {
        var button = new Button
        {
            Name = name,
            Text = ZhHans.Simplify(text),
            FocusMode = Control.FocusModeEnum.None,
            AutowrapMode = TextServer.AutowrapMode.Off,
        };
        ApplyButtonStyle(button, fontSize, accent);
        return button;
    }

    public static void ApplyButtonStyle(Button button, int fontSize, bool accent)
    {
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", Color.FromHtml(accent ? "#ffe3a1" : "#e4f1fa"));
        button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride("font_pressed_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride("font_hover_pressed_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride("font_disabled_color", Color.FromHtml("#60798d"));

        button.AddThemeStyleboxOverride(
            "normal",
            MakeButtonBox(accent ? "#293d4d" : "#1a2f43", accent ? "#a9854e" : "#355a78", 2));
        button.AddThemeStyleboxOverride(
            "hover",
            MakeButtonBox(accent ? "#344c5f" : "#24465f", accent ? "#ffe1a3" : "#7cc9f7", 2));
        button.AddThemeStyleboxOverride(
            "pressed",
            MakeButtonBox("#132433", accent ? "#ffe1a3" : "#8fd3ff", 2));
        button.AddThemeStyleboxOverride(
            "hover_pressed",
            MakeButtonBox("#132433", accent ? "#ffe1a3" : "#8fd3ff", 2));
        button.AddThemeStyleboxOverride(
            "disabled",
            MakeButtonBox("#101b26", "#263746", 1));
    }

    /// <summary>
    /// Compact two-line action button style. Gold marks the HUD's current
    /// recommendation (bright when executable, muted while waiting for
    /// resources/construction); cyan marks the action currently being placed
    /// or waiting for an upgrade source. Otherwise production building
    /// buttons take their upgrade-line family colour (same line = same
    /// colour) while they are actually purchasable; when disabled (not
    /// enough gold/lumber, missing prerequisite, full slots, paused, etc.)
    /// they switch to a neutral gray box with a thin family-coloured border
    /// so affordable buttons stand out while the upgrade line stays visible.
    /// Legacy buttons keep the blue when no family is supplied.
    /// </summary>
    public static void ApplyActionButtonStyle(
        Button button,
        int fontSize,
        ActionButtonTone tone,
        ActionFamily family = ActionFamily.Default)
    {
        var (normal, hover, border, hoverBorder, text, disabledText, width) = tone switch
        {
            ActionButtonTone.RecommendedReady =>
                ("#3d3319", "#58471e", "#ffd36a", "#ffe7a3", "#fff2bd", "#60798d", 3),
            ActionButtonTone.RecommendedWaiting =>
                ("#302a1c", "#302a1c", "#c7a45a", "#ffe7a3", "#ffe3a1", "#f0d793", 2),
            ActionButtonTone.Pending =>
                ("#1b4861", "#285977", "#aee4ff", "#c3e8ff", "#ffffff", "#60798d", 3),
            _ => FamilyPalette(family),
        };

        static (string Normal, string Hover, string Border, string HoverBorder, string Text, string DisabledText, int Width)
            FamilyPalette(ActionFamily family) => family switch
        {
            ActionFamily.Army =>
                ("#1e3f5e", "#2a547a", "#6fb9f5", "#b7deff", "#eaf5ff", "#9db7cc", 2),
            ActionFamily.Rifle =>
                ("#154a47", "#1f625d", "#5fe0cb", "#b8fff4", "#e7fffb", "#97c7bf", 2),
            ActionFamily.Church =>
                ("#4a3a18", "#614d21", "#e5bc5f", "#ffe6a8", "#fff5d6", "#c7b487", 2),
            ActionFamily.Griffin =>
                ("#382b56", "#4a3970", "#b89df2", "#dccdff", "#f3ecff", "#b4a6d0", 2),
            ActionFamily.FireMage =>
                ("#552a26", "#6e3831", "#ff9478", "#ffc3b0", "#ffece5", "#d0a79b", 2),
            ActionFamily.ArcaneSanctum =>
                ("#4b2447", "#63305d", "#e58ad8", "#f7c2ef", "#ffeafb", "#c9a6c5", 2),
            ActionFamily.WeaponLab =>
                ("#35421f", "#46572a", "#b6cf6e", "#d9e8a5", "#f4fadf", "#b8c297", 2),
            ActionFamily.Support =>
                ("#293846", "#364b5d", "#93adc0", "#c5d8e6", "#e8f2f9", "#9aafbf", 2),
            _ =>
                ("#1a2f43", "#24465f", "#355a78", "#ffe7a3", "#e4f1fa", "#60798d", 2),
        };

        StyleBoxFlat ActionBox(string background, string outline, int borderWidth)
        {
            var box = MakeButtonBox(background, outline, borderWidth);
            box.ContentMarginTop = 4;
            box.ContentMarginBottom = 4;
            box.ContentMarginLeft = 8;
            box.ContentMarginRight = 8;
            box.CornerRadiusTopLeft = 8;
            box.CornerRadiusTopRight = 8;
            box.CornerRadiusBottomLeft = 8;
            box.CornerRadiusBottomRight = 8;
            return box;
        }

        var grayWhenDisabled = family != ActionFamily.Default && tone == ActionButtonTone.Standard;
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", Color.FromHtml(text));
        button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride("font_pressed_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride("font_hover_pressed_color", Color.FromHtml("#ffffff"));
        button.AddThemeColorOverride(
            "font_disabled_color",
            Color.FromHtml(grayWhenDisabled ? "#98a2ab" : disabledText));
        button.AddThemeStyleboxOverride("normal", ActionBox(normal, border, width));
        button.AddThemeStyleboxOverride("hover", ActionBox(hover, hoverBorder, width));
        button.AddThemeStyleboxOverride("pressed", ActionBox("#132433", hoverBorder, width));
        button.AddThemeStyleboxOverride("hover_pressed", ActionBox("#132433", hoverBorder, width));
        // Disabled production cells stay clearly gray (so affordable cells
        // stand out) while keeping a thinner outline in their family colour:
        // the upgrade line remains readable even when a button is dimmed.
        button.AddThemeStyleboxOverride(
            "disabled",
            grayWhenDisabled
                ? ActionBox("#24272a", border, 2)
                : ActionBox(normal, border, width));
    }

    /// <summary>
    /// Item-shop card style: affordable and currently usable items glow with
    /// a bright blue frame; anything unaffordable, sold out or otherwise
    /// unavailable stays flat neutral gray so the shop reads at a glance.
    /// </summary>
    public static void ApplyShopItemStyle(Button button, int fontSize, bool available)
    {
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        if (available)
        {
            button.AddThemeColorOverride("font_color", Color.FromHtml("#f2faff"));
            button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#ffffff"));
            button.AddThemeColorOverride("font_pressed_color", Color.FromHtml("#ffffff"));
            button.AddThemeColorOverride("font_hover_pressed_color", Color.FromHtml("#ffffff"));
            button.AddThemeColorOverride("font_disabled_color", Color.FromHtml("#8b949c"));
            button.AddThemeStyleboxOverride("normal", MakeButtonBox("#1c3a52", "#7cc9f7", 2));
            button.AddThemeStyleboxOverride("hover", MakeButtonBox("#28506f", "#c4e9ff", 2));
            button.AddThemeStyleboxOverride("pressed", MakeButtonBox("#142c40", "#8fd3ff", 2));
            button.AddThemeStyleboxOverride("hover_pressed", MakeButtonBox("#142c40", "#8fd3ff", 2));
            button.AddThemeStyleboxOverride("disabled", MakeButtonBox("#1d2024", "#3c4247", 1));
            return;
        }

        button.AddThemeColorOverride("font_color", Color.FromHtml("#8b949c"));
        button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#8b949c"));
        button.AddThemeColorOverride("font_pressed_color", Color.FromHtml("#8b949c"));
        button.AddThemeColorOverride("font_hover_pressed_color", Color.FromHtml("#8b949c"));
        button.AddThemeColorOverride("font_disabled_color", Color.FromHtml("#8b949c"));
        button.AddThemeStyleboxOverride("normal", MakeButtonBox("#1d2024", "#3c4247", 1));
        button.AddThemeStyleboxOverride("hover", MakeButtonBox("#1d2024", "#3c4247", 1));
        button.AddThemeStyleboxOverride("pressed", MakeButtonBox("#1d2024", "#3c4247", 1));
        button.AddThemeStyleboxOverride("hover_pressed", MakeButtonBox("#1d2024", "#3c4247", 1));
        button.AddThemeStyleboxOverride("disabled", MakeButtonBox("#1d2024", "#3c4247", 1));
    }

    public static StyleBoxFlat MakePanelBox(string border = "#223a4f", int borderWidth = 2, int margin = 40, string background = "#101f2f")
    {
        return MakePanelBox(Color.FromHtml(border), borderWidth, margin, background);
    }

    public static StyleBoxFlat MakePanelBox(Color border, int borderWidth = 2, int margin = 40, string background = "#101f2f")
    {
        return new StyleBoxFlat
        {
            BgColor = Color.FromHtml(background),
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 16,
            CornerRadiusTopRight = 16,
            CornerRadiusBottomLeft = 16,
            CornerRadiusBottomRight = 16,
            ContentMarginLeft = margin,
            ContentMarginRight = margin,
            ContentMarginTop = margin,
            ContentMarginBottom = margin,
        };
    }

    public static Label CreateLabel(string name, string text, int fontSize, Color color, bool wrap = false, bool center = false)
    {
        var label = new Label
        {
            Name = name,
            Text = ZhHans.Simplify(text),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
        };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        if (center)
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
        }

        if (wrap)
        {
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        return label;
    }

    public static T AddFullRect<T>(Control parent, T child) where T : Control
    {
        parent.AddChild(child);
        child.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return child;
    }

    public static ColorRect AddBackground(Control parent)
    {
        var background = new ColorRect
        {
            Name = "Background",
            Color = UiPalette.Background,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddFullRect(parent, background);
        return background;
    }
}
