using Godot;

namespace BastionDuel.Game;

/// <summary>Persisted window/fullscreen and resolution choice.</summary>
public sealed record DisplaySettings(bool Fullscreen, int Width, int Height);

/// <summary>ConfigFile persistence for display preferences (never battle state).</summary>
public static class DisplaySettingsStore
{
    public const string DefaultSettingsPath = "user://settings.cfg";
    public const string CaptureSettingsPath = "user://settings.capture.cfg";
    public const string Section = "display";
    public const int DefaultWidth = 1280;
    public const int DefaultHeight = 720;

    /// <summary>
    /// Active persistence path. Normal play and smoke use the real
    /// user://settings.cfg; the developer capture probe switches to an
    /// isolated file so it can never read or overwrite player preferences.
    /// </summary>
    public static string SettingsPath { get; private set; } = DefaultSettingsPath;

    public static DisplaySettings Default => new(false, DefaultWidth, DefaultHeight);

    public static void UseDefaultSettingsPath() => SettingsPath = DefaultSettingsPath;

    public static void UseCaptureSettingsPath() => SettingsPath = CaptureSettingsPath;

    public static void UseSettingsPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Settings path must not be empty.", nameof(path));
        }

        SettingsPath = path;
    }

    public static bool IsSupportedResolution(int width, int height) =>
        (width, height) is (1280, 720) or (1600, 900) or (1920, 1080);

    public static DisplaySettings Load()
    {
        var config = new ConfigFile();
        if (config.Load(SettingsPath) != Error.Ok)
        {
            return Default;
        }

        var fullscreen = config.GetValue(Section, "fullscreen", false).AsBool();
        var width = config.GetValue(Section, "width", DefaultWidth).AsInt32();
        var height = config.GetValue(Section, "height", DefaultHeight).AsInt32();
        if (!IsSupportedResolution(width, height))
        {
            width = DefaultWidth;
            height = DefaultHeight;
        }

        return new DisplaySettings(fullscreen, width, height);
    }

    public static Error Save(DisplaySettings settings)
    {
        var config = new ConfigFile();
        // Preserve any existing [audio] settings stored in the same file.
        _ = config.Load(SettingsPath);
        config.SetValue(Section, "fullscreen", settings.Fullscreen);
        config.SetValue(Section, "width", settings.Width);
        config.SetValue(Section, "height", settings.Height);
        return config.Save(SettingsPath);
    }

    public static void Apply(DisplaySettings settings, Window window)
    {
        if (settings.Fullscreen)
        {
            if (window.Mode == Window.ModeEnum.Fullscreen)
            {
                return;
            }

            // Remember the chosen windowed size so returning from fullscreen
            // restores the same resolution the player picked.
            window.Mode = Window.ModeEnum.Windowed;
            window.Size = new Vector2I(settings.Width, settings.Height);
            window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }

        if (window.Mode != Window.ModeEnum.Windowed)
        {
            window.Mode = Window.ModeEnum.Windowed;
        }

        window.Size = new Vector2I(settings.Width, settings.Height);
    }

    public static string Describe(DisplaySettings settings) =>
        $"{(settings.Fullscreen ? "全屏" : "窗口")} · {settings.Width} × {settings.Height}";
}

/// <summary>Display settings screen using real toggle Buttons and ConfigFile persistence.</summary>
public partial class DisplaySettingsPanel : Control
{
    [Signal]
    public delegate void BackRequestedEventHandler();

    [Signal]
    public delegate void AudioSettingsChangedEventHandler();

    [Signal]
    public delegate void PreviewSfxRequestedEventHandler();

    public Button WindowedButton { get; private set; } = null!;
    public Button FullscreenButton { get; private set; } = null!;
    public Button Resolution1280Button { get; private set; } = null!;
    public Button Resolution1600Button { get; private set; } = null!;
    public Button Resolution1920Button { get; private set; } = null!;
    public Button ApplyButton { get; private set; } = null!;
    public Button BackButton { get; private set; } = null!;
    public AudioSettings CurrentAudioSettings => new(_pendingMuted, _pendingSfxVolume, _pendingBgmVolume);

    /// <summary>The "已保存" state shown by the panel; advances only after a successful Save.</summary>
    public DisplaySettings SavedSettings => _saved;
    public DisplaySettings PendingSettings => new(_pendingFullscreen, _pendingWidth, _pendingHeight);
    public bool LastApplySucceeded { get; private set; }
    public string StatusText => _statusLabel?.Text ?? string.Empty;

    private Label _statusLabel = null!;
    private DisplaySettings _saved = DisplaySettingsStore.Default;
    private bool _pendingFullscreen;
    private int _pendingWidth = DisplaySettingsStore.DefaultWidth;
    private int _pendingHeight = DisplaySettingsStore.DefaultHeight;
    private bool _pendingMuted;
    private float _pendingSfxVolume = 0.70f;
    private float _pendingBgmVolume = 0.35f;
    private readonly List<(Button Btn, float Volume)> _sfxButtons = new();
    private readonly List<(Button Btn, float Volume)> _bgmButtons = new();
    private Button? _previewSfxButton;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
        ReloadFromDisk();
    }

    /// <summary>Re-reads the active settings path and selects its values (used each time the screen opens).</summary>
    public void ReloadFromDisk()
    {
        _saved = DisplaySettingsStore.Load();
        var audio = AudioSettingsStore.Load();
        LastApplySucceeded = false;
        _pendingFullscreen = _saved.Fullscreen;
        _pendingWidth = _saved.Width;
        _pendingHeight = _saved.Height;
        _pendingMuted = audio.Muted;
        _pendingSfxVolume = audio.SfxVolume;
        _pendingBgmVolume = audio.BgmVolume;
        RefreshToggles();
        if (_statusLabel is not null)
        {
            _statusLabel.AddThemeColorOverride("font_color", UiPalette.SoftText);
            _statusLabel.Text = $"已保存：{DisplaySettingsStore.Describe(_saved)} · {DisplaySettingsStore.DefaultSettingsPath}";
        }
    }

    public void ApplySavedToWindow()
    {
        var saved = DisplaySettingsStore.Load();
        DisplaySettingsStore.Apply(saved, GetWindow());
    }

    private void BuildInterface()
    {
        UiKit.AddBackground(this);

        var margin = new MarginContainer { Name = "Margin" };
        UiKit.AddFullRect(this, margin);
        margin.AddThemeConstantOverride("margin_left", 64);
        margin.AddThemeConstantOverride("margin_right", 64);
        margin.AddThemeConstantOverride("margin_top", 44);
        margin.AddThemeConstantOverride("margin_bottom", 40);

        var root = new VBoxContainer { Name = "Root" };
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);

        root.AddChild(UiKit.CreateLabel("Title", "画面与音频设置", 44, UiPalette.BrightText));
        root.AddChild(UiKit.CreateLabel(
            "Subtitle",
            $"窗口模式、分辨率与音效/背景音乐偏好会保存到 {DisplaySettingsStore.DefaultSettingsPath}，下次启动继续生效；本作没有局中存档。",
            20,
            UiPalette.DimText,
            wrap: true));

        var center = new CenterContainer
        {
            Name = "SettingsCenter",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        root.AddChild(center);

        var card = new PanelContainer
        {
            Name = "SettingsCard",
            CustomMinimumSize = new Vector2(1220, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakePanelBox(UiPalette.PanelBorder, 2, 42));
        center.AddChild(card);

        var content = new VBoxContainer { Name = "SettingsContent" };
        content.AddThemeConstantOverride("separation", 14);
        card.AddChild(content);

        content.AddChild(UiKit.CreateLabel("WindowModeHeading", "窗口模式", 26, UiPalette.Blue));
        var modeRow = new HBoxContainer { Name = "ModeRow" };
        modeRow.AddThemeConstantOverride("separation", 16);
        content.AddChild(modeRow);
        var modeGroup = new ButtonGroup();
        WindowedButton = CreateToggleButton("WindowedButton", "窗口", UiPalette.Blue, modeGroup);
        UiKit.ApplyButtonIcon(WindowedButton, "opt_window", 28);
        WindowedButton.Pressed += () =>
        {
            _pendingFullscreen = false;
            RefreshToggles();
            ShowPendingStatus();
        };
        modeRow.AddChild(WindowedButton);
        FullscreenButton = CreateToggleButton("FullscreenButton", "全屏", UiPalette.Accent, modeGroup);
        UiKit.ApplyButtonIcon(FullscreenButton, "opt_fullscreen", 28);
        FullscreenButton.Pressed += () =>
        {
            _pendingFullscreen = true;
            RefreshToggles();
            ShowPendingStatus();
        };
        modeRow.AddChild(FullscreenButton);

        content.AddChild(UiKit.CreateLabel("ResolutionHeading", "窗口分辨率", 26, UiPalette.Blue));
        var resolutionRow = new HBoxContainer { Name = "ResolutionRow" };
        resolutionRow.AddThemeConstantOverride("separation", 16);
        content.AddChild(resolutionRow);
        var resolutionGroup = new ButtonGroup();
        Resolution1280Button = CreateToggleButton("Resolution1280Button", "1280 × 720（最低）", UiPalette.Blue, resolutionGroup);
        UiKit.ApplyButtonIcon(Resolution1280Button, "opt_resolution", 28);
        Resolution1280Button.Pressed += () => SelectPendingResolution(1280, 720);
        resolutionRow.AddChild(Resolution1280Button);
        Resolution1600Button = CreateToggleButton("Resolution1600Button", "1600 × 900", UiPalette.Blue, resolutionGroup);
        UiKit.ApplyButtonIcon(Resolution1600Button, "opt_resolution", 28);
        Resolution1600Button.Pressed += () => SelectPendingResolution(1600, 900);
        resolutionRow.AddChild(Resolution1600Button);
        Resolution1920Button = CreateToggleButton("Resolution1920Button", "1920 × 1080", UiPalette.Blue, resolutionGroup);
        UiKit.ApplyButtonIcon(Resolution1920Button, "opt_resolution", 28);
        Resolution1920Button.Pressed += () => SelectPendingResolution(1920, 1080);
        resolutionRow.AddChild(Resolution1920Button);

        content.AddChild(UiKit.CreateLabel(
            "ResolutionHint",
            "全屏使用桌面分辨率；切回窗口时恢复所选分辨率。最低窗口 1280×720，界面保持 1920×1080 逻辑画布等比缩放，不裁剪按钮。",
            19,
            UiPalette.DimText,
            wrap: true));

        content.AddChild(UiKit.CreateLabel("AudioHeading", "音频设置（AI 交响配乐与分层立体声场音效）", 26, UiPalette.Blue));
        var sfxRow = new HBoxContainer { Name = "SfxRow" };
        sfxRow.AddThemeConstantOverride("separation", 12);
        content.AddChild(sfxRow);
        var sfxLabel = UiKit.CreateLabel("SfxLabel", "音效音量", 21, UiPalette.SoftText);
        sfxLabel.CustomMinimumSize = new Vector2(120, 0);
        sfxLabel.VerticalAlignment = VerticalAlignment.Center;
        sfxRow.AddChild(sfxLabel);
        var sfxGroup = new ButtonGroup();
        foreach (var (text, vol) in new[] { ("静音", 0f), ("30%", 0.30f), ("70%", 0.70f), ("100%", 1.0f) })
        {
            var btn = CreateToggleButton($"Sfx_{text}", text, UiPalette.Accent, sfxGroup);
            btn.CustomMinimumSize = new Vector2(0, 48);
            var captured = vol;
            btn.Pressed += () =>
            {
                _pendingSfxVolume = captured;
                _pendingMuted = captured <= 0.001f && _pendingBgmVolume <= 0.001f;
                RefreshToggles();
                ShowPendingStatus();
            };
            sfxRow.AddChild(btn);
            _sfxButtons.Add((btn, captured));
        }

        _previewSfxButton = UiKit.CreateButton("PreviewSfxButton", "试听音效", 20, accent: false);
        _previewSfxButton.CustomMinimumSize = new Vector2(140, 48);
        _previewSfxButton.Pressed += () => EmitSignal(SignalName.PreviewSfxRequested);
        sfxRow.AddChild(_previewSfxButton);

        var bgmRow = new HBoxContainer { Name = "BgmRow" };
        bgmRow.AddThemeConstantOverride("separation", 12);
        content.AddChild(bgmRow);
        var bgmLabel = UiKit.CreateLabel("BgmLabel", "背景音乐", 21, UiPalette.SoftText);
        bgmLabel.CustomMinimumSize = new Vector2(120, 0);
        bgmLabel.VerticalAlignment = VerticalAlignment.Center;
        bgmRow.AddChild(bgmLabel);
        var bgmGroup = new ButtonGroup();
        foreach (var (text, vol) in new[] { ("关闭", 0f), ("柔和", 0.35f), ("标准", 0.80f) })
        {
            var btn = CreateToggleButton($"Bgm_{text}", text, UiPalette.Blue, bgmGroup);
            btn.CustomMinimumSize = new Vector2(0, 48);
            var captured = vol;
            btn.Pressed += () =>
            {
                _pendingBgmVolume = captured;
                _pendingMuted = captured <= 0.001f && _pendingSfxVolume <= 0.001f;
                RefreshToggles();
                ShowPendingStatus();
            };
            bgmRow.AddChild(btn);
            _bgmButtons.Add((btn, captured));
        }

        _statusLabel = UiKit.CreateLabel("Status", string.Empty, 20, UiPalette.SoftText, wrap: true);
        content.AddChild(_statusLabel);

        var actions = new HBoxContainer { Name = "Actions" };
        actions.AddThemeConstantOverride("separation", 18);
        content.AddChild(actions);

        ApplyButton = UiKit.CreateButton("ApplyButton", "应用并保存", 27, accent: true);
        UiKit.ApplyButtonIcon(ApplyButton, "opt_apply", 30);
        ApplyButton.CustomMinimumSize = new Vector2(0, 64);
        ApplyButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ApplyButton.Pressed += ApplyAndSave;
        actions.AddChild(ApplyButton);

        BackButton = UiKit.CreateButton("BackButton", "返回主菜单", 26, accent: false);
        UiKit.ApplyButtonIcon(BackButton, "icon_back", 30);
        BackButton.CustomMinimumSize = new Vector2(0, 64);
        BackButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BackButton.Pressed += () => EmitSignal(SignalName.BackRequested);
        actions.AddChild(BackButton);

        content.AddChild(UiKit.CreateLabel(
            "Footer",
            "点选只改变待应用项，不会立刻改窗口；点击“应用并保存”才生效并写入设置。返回而不应用会保留上次保存的值，不会写盘。",
            18,
            UiPalette.DimText,
            wrap: true));
    }

    private static Button CreateToggleButton(string name, string text, Color pressedAccent, ButtonGroup group)
    {
        var button = UiKit.CreateButton(name, text, 24, accent: false);
        button.ToggleMode = true;
        button.ButtonGroup = group;
        button.CustomMinimumSize = new Vector2(0, 62);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // Selected toggle buttons use the pressed stylebox; give it a clearer rim.
        button.AddThemeStyleboxOverride(
            "pressed",
            UiKit.MakeButtonBox("#132433", UiPalette.Accent.ToHtml(false), 2));
        button.AddThemeStyleboxOverride(
            "hover_pressed",
            UiKit.MakeButtonBox("#1b3145", UiPalette.Accent.ToHtml(false), 2));
        // Keep an unselected hovered toggle visually quieter than the selected
        // (pressed) toggle so "窗口 / 全屏" never both look active.
        button.AddThemeStyleboxOverride(
            "hover",
            UiKit.MakeButtonBox("#1b3145", "#4d7fa3", 2));
        button.AddThemeColorOverride("font_pressed_color", pressedAccent);
        button.AddThemeColorOverride("font_hover_pressed_color", pressedAccent);
        return button;
    }

    private void SelectPendingResolution(int width, int height)
    {
        _pendingWidth = width;
        _pendingHeight = height;
        RefreshToggles();
        ShowPendingStatus();
    }

    private void RefreshToggles()
    {
        if (WindowedButton is null)
        {
            return;
        }

        WindowedButton.ButtonPressed = !_pendingFullscreen;
        FullscreenButton.ButtonPressed = _pendingFullscreen;
        Resolution1280Button.ButtonPressed = _pendingWidth == 1280 && _pendingHeight == 720;
        Resolution1600Button.ButtonPressed = _pendingWidth == 1600 && _pendingHeight == 900;
        Resolution1920Button.ButtonPressed = _pendingWidth == 1920 && _pendingHeight == 1080;
        foreach (var (btn, vol) in _sfxButtons)
        {
            btn.ButtonPressed = MathF.Abs(_pendingSfxVolume - vol) < 0.06f;
        }

        foreach (var (btn, vol) in _bgmButtons)
        {
            // Standard tier moved to 0.80 (M8.2); legacy saved 0.65 still highlights the Standard button.
            btn.ButtonPressed = MathF.Abs(_pendingBgmVolume - vol) < 0.06f ||
                (vol >= 0.79f && _pendingBgmVolume >= 0.60f && _pendingBgmVolume <= 0.70f);
        }
    }

    private void ShowPendingStatus()
    {
        var pending = new DisplaySettings(_pendingFullscreen, _pendingWidth, _pendingHeight);
        _statusLabel.AddThemeColorOverride("font_color", UiPalette.SoftText);
        _statusLabel.Text =
            $"已保存：{DisplaySettingsStore.Describe(_saved)} · 待应用：{DisplaySettingsStore.Describe(pending)}（尚未生效）";
    }

    private void ApplyAndSave()
    {
        var settings = new DisplaySettings(_pendingFullscreen, _pendingWidth, _pendingHeight);
        var error = DisplaySettingsStore.Save(settings);
        var audioSettings = CurrentAudioSettings;
        var audioError = error == Error.Ok ? AudioSettingsStore.Save(audioSettings) : error;
        DisplaySettingsStore.Apply(settings, GetWindow());
        LastApplySucceeded = error == Error.Ok && audioError == Error.Ok;
        EmitSignal(SignalName.AudioSettingsChanged);
        if (LastApplySucceeded)
        {
            _saved = settings;
            _statusLabel.AddThemeColorOverride("font_color", UiPalette.Green);
            _statusLabel.Text = $"已应用并保存：{DisplaySettingsStore.Describe(settings)} · 音效 {audioSettings.SfxVolume * 100:0}% · 音乐 {audioSettings.BgmVolume * 100:0}%";
        }
        else
        {
            // Do not advance the "已保存" state when ConfigFile.Save failed:
            // keep it identical to what is actually on disk (or the default
            // when the path is unreadable), while pending keeps the user's
            // choice for a retry.
            _saved = DisplaySettingsStore.Load();
            _statusLabel.AddThemeColorOverride("font_color", UiPalette.ErrorText);
            _statusLabel.Text =
                $"已应用到本次窗口，但写入 {DisplaySettingsStore.DefaultSettingsPath} 失败：{error}；" +
                $"已保存仍为 {DisplaySettingsStore.Describe(_saved)}（与磁盘一致），可修正后重试“应用并保存”。";
        }
    }
}
