using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Single product palette (§4.1, batch 87.1.1). Semantic names only:
/// every shell colour comes from here, or from a member combined with
/// Darkened / Lightened / alpha. BattleView keeps its own battlefield colours.
/// </summary>
public static class UiPalette
{
    // 底与面
    public static readonly Color Ink = Color.FromHtml("#07080b");
    public static readonly Color SlateDeep = Color.FromHtml("#0f1217");
    public static readonly Color SlatePanelLo = Color.FromHtml("#171b22");
    public static readonly Color Slate = Color.FromHtml("#1b1f27");
    public static readonly Color SlateRaised = Color.FromHtml("#242934");
    public static readonly Color SlateLight = Color.FromHtml("#2c323d");

    // 顶栏 / 底栏渐变端点（87.2 / 87.3 消费）
    public static readonly Color TopGradTop = Color.FromHtml("#272d38");
    public static readonly Color TopGradMid = Color.FromHtml("#161a21");
    public static readonly Color DockGradTop = Color.FromHtml("#1c2029");
    public static readonly Color DockGradBottom = Color.FromHtml("#101318");

    // 金边
    public static readonly Color BrassHi = Color.FromHtml("#f3dc98");
    public static readonly Color Brass = Color.FromHtml("#c9a45c");
    public static readonly Color BrassLo = Color.FromHtml("#6e5527");

    // 文字
    public static readonly Color Bone = Color.FromHtml("#f0e7d2");
    public static readonly Color Ash = Color.FromHtml("#a89e88");
    public static readonly Color AshDim = Color.FromHtml("#857c6a");
    public static readonly Color ClockInk = Color.FromHtml("#f6e7b8");
    public static readonly Color ErrorText = Color.FromHtml("#ff9d91");

    // 阵营与血条渐变
    public static readonly Color PlayerBlue = Color.FromHtml("#4f8fe0");
    public static readonly Color EnemyRed = Color.FromHtml("#d8554a");
    public static readonly Color PlayerBarHi = Color.FromHtml("#a6d0ff");
    public static readonly Color PlayerBarLo = Color.FromHtml("#2a62c0");
    public static readonly Color EnemyBarHi = Color.FromHtml("#ffb3a6");
    public static readonly Color EnemyBarLo = Color.FromHtml("#a8321f");

    // 语义
    public static readonly Color Gold = Color.FromHtml("#f2c94c");
    public static readonly Color Ok = Color.FromHtml("#6fcf73");
    public static readonly Color Warn = Color.FromHtml("#ffae52");

    // 键帽
    public static readonly Color KeycapBg = Color.FromHtml("#0b0d11");
    public static readonly Color KeycapInk = Color.FromHtml("#f4f1e6");

    // 生产建筑家族（同一条升级线同色，§01 铁律 13）
    public static readonly Color FamilyArmy = Color.FromHtml("#6fb9f5");
    public static readonly Color FamilyRifle = Color.FromHtml("#5fe0cb");
    public static readonly Color FamilyChurch = Color.FromHtml("#e5bc5f");
    public static readonly Color FamilyGriffin = Color.FromHtml("#b89df2");
    public static readonly Color FamilyFireMage = Color.FromHtml("#ff9478");
    public static readonly Color FamilyArcaneSanctum = Color.FromHtml("#e58ad8");
    public static readonly Color FamilyWeaponLab = Color.FromHtml("#b6cf6e");
    public static readonly Color FamilySupport = Color.FromHtml("#93adc0");
    public static readonly Color FamilyDefault = Color.FromHtml("#7cc9f7");

    // 悬浮卡数值高亮（沿用现状值；87.4 重排悬浮卡时再评估）
    public static readonly Color StatGold = Color.FromHtml("#ffd95c");
    public static readonly Color StatLumber = Color.FromHtml("#7ef7b8");
    public static readonly Color StatTime = Color.FromHtml("#7de2ff");
    public static readonly Color StatPercent = Color.FromHtml("#ffb86c");
    public static readonly Color StatGood = Color.FromHtml("#78e69a");
    public static readonly Color StatWarn = Color.FromHtml("#ff8a7a");
    public static readonly Color StatAlly = Color.FromHtml("#73c2ff");
    public static readonly Color StatTech = Color.FromHtml("#d8b4fe");
    public static readonly Color StatHp = Color.FromHtml("#ff7b8a");
    public static readonly Color StatMana = Color.FromHtml("#66c7ff");
    public static readonly Color StatArmor = Color.FromHtml("#93c5fd");
    public static readonly Color StatAttack = Color.FromHtml("#ff9f5a");
    public static readonly Color StatControl = Color.FromHtml("#c49bff");

    // 旧名别名（87.1.1 起指向新语义色；87.2 起可逐个清理）
    public static readonly Color Background = SlateDeep;
    public static readonly Color PanelStrong = Slate;
    public static readonly Color PanelBorder = BrassLo;
    public static readonly Color Blue = PlayerBlue;
    public static readonly Color BlueRim = PlayerBlue.Lightened(0.35f);
    public static readonly Color Red = EnemyRed;
    public static readonly Color Green = Ok;
    public static readonly Color Accent = BrassHi;
    public static readonly Color BrightText = Bone;
    public static readonly Color SoftText = Ash;
    public static readonly Color DimText = AshDim;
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

    /// <summary>Title font injected by Main (87.1.3); null keeps the UI font.</summary>
    public static Font? TitleFont { get; private set; }

    /// <summary>Sets the title font; pass null to fall back to the UI font.</summary>
    public static void UseTitleFont(Font? font) => TitleFont = font;

    /// <summary>Accent colour for one production building family; shared by
    /// cell icon placeholders and matching hover HUD headers.</summary>
    public static Color ActionFamilyAccent(ActionFamily family) => family switch
    {
        ActionFamily.Army => UiPalette.FamilyArmy,
        ActionFamily.Rifle => UiPalette.FamilyRifle,
        ActionFamily.Church => UiPalette.FamilyChurch,
        ActionFamily.Griffin => UiPalette.FamilyGriffin,
        ActionFamily.FireMage => UiPalette.FamilyFireMage,
        ActionFamily.ArcaneSanctum => UiPalette.FamilyArcaneSanctum,
        ActionFamily.WeaponLab => UiPalette.FamilyWeaponLab,
        ActionFamily.Support => UiPalette.FamilySupport,
        _ => UiPalette.FamilyDefault,
    };

    /// <summary>
    /// Panel material: slate gradient, three-layer brass frame (Ink 2px /
    /// BrassLo 1px / Brass 1px) and a soft drop shadow. `frame` recolours the
    /// two inner bands for accent panels (win / lose, help cards, hover HUD).
    /// </summary>
    public static BrassStyleBox MakeSlatePanel(float marginX = 40f, float marginY = 40f, int radius = 16, Color? frame = null)
    {
        var mid = frame ?? UiPalette.BrassLo;
        var inner = frame.HasValue ? frame.Value.Lightened(0.20f) : UiPalette.Brass;
        var box = new BrassStyleBox
        {
            FillTop = UiPalette.SlateRaised,
            FillBottom = UiPalette.SlatePanelLo,
            Radius = radius,
            OuterColor = UiPalette.Ink,
            OuterWidth = 2f,
            MidColor = mid,
            MidWidth = 1f,
            InnerColor = inner,
            InnerWidth = 1f,
            ShadowColor = new Color(UiPalette.Ink, 0.6f),
            ShadowSize = 28f,
            ShadowOffset = new Vector2(0f, 12f),
        };
        box.SetContentMargin(Side.Left, marginX);
        box.SetContentMargin(Side.Right, marginX);
        box.SetContentMargin(Side.Top, marginY);
        box.SetContentMargin(Side.Bottom, marginY);
        return box;
    }

    /// <summary>Inset chip: flat dark fill, one thin brass rim, dark top band.</summary>
    public static BrassStyleBox MakeInsetChip(Color? fill = null, Color? border = null, int radius = 6, int marginX = 8, int marginY = 4)
    {
        var box = new BrassStyleBox
        {
            Fill = fill ?? UiPalette.SlateDeep,
            Radius = radius,
            MidColor = border ?? new Color(UiPalette.Brass, 0.30f),
            MidWidth = 1f,
            HighlightColor = new Color(UiPalette.Ink, 0.35f),
            HighlightHeight = 2f,
        };
        box.SetContentMargin(Side.Left, marginX);
        box.SetContentMargin(Side.Right, marginX);
        box.SetContentMargin(Side.Top, marginY);
        box.SetContentMargin(Side.Bottom, marginY);
        return box;
    }

    /// <summary>Flat fill plus one stroke: chips, badges and painted card boxes.</summary>
    public static BrassStyleBox MakeFlatBox(Color fill, Color border, float borderWidth, int radius, float marginX = 0f, float marginY = 0f)
    {
        var box = new BrassStyleBox
        {
            Fill = fill,
            Radius = radius,
            MidColor = border,
            MidWidth = borderWidth,
        };
        box.SetContentMargin(Side.Left, marginX);
        box.SetContentMargin(Side.Right, marginX);
        box.SetContentMargin(Side.Top, marginY);
        box.SetContentMargin(Side.Bottom, marginY);
        return box;
    }

    /// <summary>Button surface: gradient fill, dark outer rim, one coloured stroke.</summary>
    public static BrassStyleBox MakeButtonBox(Color background, Color border, float borderWidth)
    {
        var box = new BrassStyleBox
        {
            FillTop = background,
            FillBottom = background.Darkened(0.18f),
            Radius = 10,
            OuterColor = border.Darkened(0.45f),
            OuterWidth = 1f,
            MidColor = border,
            MidWidth = Mathf.Max(1f, borderWidth - 1f),
        };
        box.SetContentMargin(Side.Left, 10f);
        box.SetContentMargin(Side.Right, 10f);
        box.SetContentMargin(Side.Top, 8f);
        box.SetContentMargin(Side.Bottom, 8f);
        return box;
    }

    private static BrassStyleBox MakeActionBox(Color background, Color border, float borderWidth)
    {
        var box = MakeButtonBox(background, border, borderWidth);
        box.Radius = 8;
        box.SetContentMargin(Side.Left, 8f);
        box.SetContentMargin(Side.Right, 8f);
        box.SetContentMargin(Side.Top, 4f);
        box.SetContentMargin(Side.Bottom, 4f);
        return box;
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

        // Adjust only ContentMarginLeft on a clone so shared styles stay
        // untouched and colours / borders / disabled states remain identical.
        foreach (var sbName in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            if (button.GetThemeStylebox(sbName) is not BrassStyleBox box)
            {
                continue;
            }

            var copy = box.Clone();
            copy.SetContentMargin(Side.Left, leftMargin);
            button.AddThemeStyleboxOverride(sbName, copy);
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
        button.AddThemeColorOverride("font_color", accent ? UiPalette.BrassHi : UiPalette.Bone);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_disabled_color", UiPalette.AshDim);

        button.AddThemeStyleboxOverride(
            "normal",
            MakeButtonBox(UiPalette.SlateRaised, accent ? UiPalette.BrassHi : UiPalette.Brass, 2f));
        button.AddThemeStyleboxOverride("hover", MakeButtonBox(UiPalette.SlateLight, UiPalette.BrassHi, 2f));
        button.AddThemeStyleboxOverride("pressed", MakeButtonBox(UiPalette.SlateDeep, UiPalette.BrassHi, 2f));
        button.AddThemeStyleboxOverride("hover_pressed", MakeButtonBox(UiPalette.SlateDeep, UiPalette.BrassHi, 2f));
        button.AddThemeStyleboxOverride("disabled", MakeButtonBox(UiPalette.SlateDeep, UiPalette.SlateLight, 1f));

        // 87.6 M3: press scale 0.96 then spring back (idle-process tween, no TimeScale).
        button.ButtonDown += () => UiMotion.ButtonPress(button);
    }

    /// <summary>
    /// Compact two-line action button style. Gold marks the HUD's current
    /// recommendation (bright when executable, muted while waiting for
    /// resources/construction); blue marks the action currently being placed
    /// or waiting for an upgrade source. Otherwise production building
    /// buttons take their upgrade-line family colour (same line = same
    /// colour) while they are actually purchasable; when disabled (not
    /// enough gold/lumber, missing prerequisite, full slots, paused, etc.)
    /// they switch to a neutral gray box with a thin family-coloured border
    /// so affordable buttons stand out while the upgrade line stays visible.
    /// Legacy buttons keep the slate body when no family is supplied.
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
                (UiPalette.Gold.Darkened(0.70f), UiPalette.Gold.Darkened(0.60f), UiPalette.Gold, UiPalette.BrassHi, UiPalette.ClockInk, UiPalette.AshDim, 3f),
            ActionButtonTone.RecommendedWaiting =>
                (UiPalette.BrassLo.Darkened(0.45f), UiPalette.BrassLo.Darkened(0.45f), UiPalette.Brass, UiPalette.BrassHi, UiPalette.BrassHi, UiPalette.Brass, 2f),
            ActionButtonTone.Pending =>
                (UiPalette.PlayerBlue.Darkened(0.55f), UiPalette.PlayerBlue.Darkened(0.45f), UiPalette.PlayerBlue.Lightened(0.35f), UiPalette.PlayerBarHi, UiPalette.Bone, UiPalette.AshDim, 3f),
            _ => FamilyPalette(family),
        };

        static (Color Normal, Color Hover, Color Border, Color HoverBorder, Color Text, Color DisabledText, float Width)
            FamilyPalette(ActionFamily family)
        {
            if (family == ActionFamily.Default)
            {
                return (UiPalette.SlateRaised, UiPalette.SlateLight, UiPalette.Brass, UiPalette.BrassHi, UiPalette.Bone, UiPalette.AshDim, 2f);
            }

            var accent = ActionFamilyAccent(family);
            return (
                accent.Darkened(0.66f),
                accent.Darkened(0.56f),
                accent.Darkened(0.08f),
                accent.Lightened(0.35f),
                accent.Lightened(0.72f),
                UiPalette.AshDim,
                2f);
        }

        var grayWhenDisabled = family != ActionFamily.Default && tone == ActionButtonTone.Standard;
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", text);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_disabled_color", grayWhenDisabled ? UiPalette.Ash : disabledText);
        button.AddThemeStyleboxOverride("normal", MakeActionBox(normal, border, width));
        button.AddThemeStyleboxOverride("hover", MakeActionBox(hover, hoverBorder, width));
        button.AddThemeStyleboxOverride("pressed", MakeActionBox(UiPalette.SlateDeep, hoverBorder, width));
        button.AddThemeStyleboxOverride("hover_pressed", MakeActionBox(UiPalette.SlateDeep, hoverBorder, width));
        // Disabled production cells stay clearly gray (so affordable cells
        // stand out) while keeping a thinner outline in their family colour:
        // the upgrade line remains readable even when a button is dimmed.
        button.AddThemeStyleboxOverride(
            "disabled",
            grayWhenDisabled
                ? MakeActionBox(UiPalette.SlateRaised, border, 2f)
                : MakeActionBox(normal, border, width));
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
            button.AddThemeColorOverride("font_color", UiPalette.Bone);
            button.AddThemeColorOverride("font_hover_color", Colors.White);
            button.AddThemeColorOverride("font_pressed_color", Colors.White);
            button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
            button.AddThemeColorOverride("font_disabled_color", UiPalette.AshDim);
            button.AddThemeStyleboxOverride(
                "normal",
                MakeButtonBox(UiPalette.PlayerBlue.Darkened(0.62f), UiPalette.PlayerBlue.Lightened(0.20f), 2f));
            button.AddThemeStyleboxOverride(
                "hover",
                MakeButtonBox(UiPalette.PlayerBlue.Darkened(0.52f), UiPalette.PlayerBarHi, 2f));
            button.AddThemeStyleboxOverride(
                "pressed",
                MakeButtonBox(UiPalette.PlayerBlue.Darkened(0.72f), UiPalette.PlayerBlue.Lightened(0.35f), 2f));
            button.AddThemeStyleboxOverride(
                "hover_pressed",
                MakeButtonBox(UiPalette.PlayerBlue.Darkened(0.72f), UiPalette.PlayerBlue.Lightened(0.35f), 2f));
            button.AddThemeStyleboxOverride("disabled", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
            return;
        }

        button.AddThemeColorOverride("font_color", UiPalette.AshDim);
        button.AddThemeColorOverride("font_hover_color", UiPalette.AshDim);
        button.AddThemeColorOverride("font_pressed_color", UiPalette.AshDim);
        button.AddThemeColorOverride("font_hover_pressed_color", UiPalette.AshDim);
        button.AddThemeColorOverride("font_disabled_color", UiPalette.AshDim);
        button.AddThemeStyleboxOverride("normal", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
        button.AddThemeStyleboxOverride("hover", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
        button.AddThemeStyleboxOverride("pressed", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
        button.AddThemeStyleboxOverride("hover_pressed", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
        button.AddThemeStyleboxOverride("disabled", MakeButtonBox(UiPalette.SlateRaised, UiPalette.SlateLight, 1f));
    }

    public static Label CreateLabel(string name, string text, int fontSize, Color color, bool wrap = false, bool center = false, bool title = false)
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
        if (title && TitleFont is not null)
        {
            label.AddThemeFontOverride("font", TitleFont);
        }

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
            Color = UiPalette.SlateDeep,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddFullRect(parent, background);
        return background;
    }
}
