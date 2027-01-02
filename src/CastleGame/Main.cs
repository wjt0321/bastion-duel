using System.Globalization;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

public enum AppScreen
{
    Menu,
    Battle,
}

/// <summary>
/// Product shell host. The Godot layer loads data, forwards intent to
/// BattleSimulation, and paints the authored state; it makes no rule decisions.
/// </summary>
public partial class Main : Control
{
    private enum MapInputMode
    {
        None,
        PlaceNew,
        PickUpgradeSource,
        PickScrollTarget,
        PickTacticalStrike,
    }

    private const ulong FirstSeed = 1;
    // Shell/performance probe only: opens with Fire Mages so the render probe
    // can reach A0CA tracking projectiles and burn markers under slow pacing.
    private static readonly string[] ProbeCombatPlan =
    {
        "h006", "h006", "h000", "h039", "h000", "h003", "h000", "h0A1",
    };

    private const string DefaultRaceId = "人類";
    private GameData _gameData = null!;
    private SliceConfig _slice = null!;
    private string _playerRace = DefaultRaceId;
    private string _enemyRace = DefaultRaceId;
    private string _builtPlayerRace = DefaultRaceId;
    private Control _actionBarLayer = null!;
    private BattleSimulation _sim = null!;
    private BattleView _view = null!;
    private bool _secondaryMotionEnabled = true;
    private bool _cameraShakeEnabled = true;
    private bool _audioAssetsEnabled = true;
    private Control _battleLayer = null!;
    private PlacementOverlayView _placementOverlay = null!;
    private Button[] _actionButtons = Array.Empty<Button>();
    private ButtonCell[] _actionCells = Array.Empty<ButtonCell>();
    private CardHudFace[] _cardFaces = Array.Empty<CardHudFace>();
    private bool _cardHudProbe = true;
    private bool _cardHudCaptureRequested;
    private string? _pixelDemoDirectory;
    private string _cardHudStyle = CardHudLayout.TallStyle;
    private UiKit.ActionButtonTone[] _actionButtonTones = Array.Empty<UiKit.ActionButtonTone>();
    private ProductionBarLayout? _productionLayout;
    private readonly Dictionary<Button, ButtonCell> _toolCells = new();
    private readonly Dictionary<Button, string> _toolIds = new();
    private int[] _actionHotkeyOrder = Array.Empty<int>();
    private PlayerAdvice? _advice;
    private int _adviceHotkey;
    private int _adviceSignature;
    private bool _adviceCacheValid;
    private Button _restartButton = null!;
    private Button? _speedButton;
    private Button? _strikeButton;
    private Button? _pauseChipButton;
    private Button? _cameraChipButton;
    private ConfirmDialogPanel _confirmDialog = null!;
    private LoadingScreen? _loadingScreen;
    private AudioEngine _audio = null!;
    private int _audioPrevGold = -1;
    private double _audioPrevCastleHp = -1.0;
    private double _audioLastCastleAlertSeconds = -100.0;
    private double _audioLastAlertCastleHp = -1.0;
    private long _audioLastAttackFxId;
    private long _audioLastAbilityFxId;
    private long _audioLastPopupId;
    private long _lastNotifiedEnemyStrikeId;
    private BgmState _audioBgmStage = BgmState.None;
    private bool _audioFirstBattleFallbackConsumed;
    private bool _useAlternateMusic;
    private double _audioLastBgmSwitchGameSeconds;
    private double _audioLastAttackActivityGameSeconds;
    private long _audioBgmLastAttackFxId;
    private bool _audioOutcomeSfxPlayed;
    private long _audioLastTechCompletedEventId;
    private long _audioLastBuildingCompletedEventId;
    private long _laneLastOwnerEventId;
    private double _laneLastFlipSoundGameSeconds = -10.0;
    private OnboardingGuideState _onboardingGuide = new();
    private OnboardingHud _onboardingHud = null!;
    private Panel _guideCardOutline = null!;
    private int _onboardingLastSavedMask;
    private bool _onboardingLastSavedDone;
    private double _audioLastBuildDoneSoundGameSeconds = -10.0;
    private long _audioLastEnqueuedHitFxId;
    private readonly List<UnitHitFxEvent> _audioPendingHitQueue = new();
    private readonly List<UnitHitFxEvent> _audioDueHitBuffer = new();
    private readonly Dictionary<long, AttackFxEvent> _audioAttackFxCache = new();
    private readonly List<long> _audioAttackFxCleanupKeys = new();
    private readonly HashSet<long> _audioImpactedAttackFxIds = new();
    private bool _minimapDragging;
    private bool _cameraPanDragging;
    private float _cameraPanLastScreenX;
    private static readonly double[] SpeedSteps = { 1.0, 1.5, 2.0 };
    private int _speedIndex;
    private Button? _autoSpawnButton;
    private Button? _buyFoodButton;
    private Button? _techButton;
    private Button? _buyWoodButton;
    private Button? _itemShopButton;
    private Button? _lightningButton;
    private Button? _jadeButton;
    private Button? _doubleButton;
    private Button? _quadButton;
    private Button? _repairButton;
    private Button? _drumButton;
    private Button? _itemHornButton;
    private Button? _manaRuneButton;
    private Button? _bloodMoonButton;
    private bool _enableTechMode;
    private bool _enableNuclearMode;
    private SystemFont _uiFont = null!;
    private MenuPanel _menuPanel = null!;
    private HelpPanel _helpPanel = null!;
    private EncyclopediaPanel _encyclopediaPanel = null!;
    private HoverHud _hoverHud = null!;
    private DisplaySettingsPanel _settingsPanel = null!;
    private PausePanel _pausePanel = null!;
    private ResultPanel _resultPanel = null!;
    private BlessingSelectPanel _blessingPanel = null!;
    private ExpeditionRunState? _expeditionRun;
    private DailyChallengeSpec? _activeDailyChallenge;
    private ItemShopPanel _itemShopPanel = null!;
    private string _targetItemId = "I005";
    private string TargetItemName => _targetItemId switch
    {
        "I001" => "爆破法杖",
        "I002" => "强效爆破法杖",
        "I009" => "修理之歌",
        _ => "治疗卷轴",
    };
    private AppScreen _screen = AppScreen.Menu;
    private double _accumulator;
    private bool _paused;
    private bool _itemShopOpen;
    private bool _resultShown;
    private bool _smokeRequested;
    private bool _captureMode;
    private bool _motionLive;
    private string? _captureDirectory;
    private string? _backgroundCliOverride;
    private Vector2I? _captureWindowSize;
    private float? _captureZoomOverride;
    private ulong _nextSeed = FirstSeed;
    private ulong _freshRngState;
    private int _battleGeneration;
    private (bool Exists, string Text) _realSettingsBeforeCapture;
    private MapInputMode _mapInputMode;
    private string? _pendingBuildingId;
    private int? _selectedSlot;
    private int? _pressedSlot;
    private int? _dragSlot;
    private bool _leftHeldOnMap;
    private bool _dragMoved;
    private Vector2 _pressPointer;
    private Vector2 _pointerPosition;
    private bool _cardDragActive;
    private bool _cardPressActive;
    private int _cardPressIndex = -1;
    private bool _cardPressCancelled;
    private Vector2 _cardPressScreenPos;
    private Vector2 _hoverPointer;
    private bool _hoverPointerValid;
    private bool _pushingSyntheticInput;
    private double _dragOffsetX;
    private double _dragOffsetY;

    public AppScreen Screen => _screen;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        _smokeRequested = args.Contains("--smoke");
        _motionLive = args.Contains("--motion-live");
        _captureDirectory = ParseCaptureDirectory(args);
        _captureWindowSize = ParseCaptureSizeArg(args, out var captureSizeError);
        _captureZoomOverride = ParseCaptureZoomArg(args);
        var cardHudError = ParseCardHudArgs(args, out _cardHudProbe, out _cardHudStyle);
        if (cardHudError is not null)
        {
            GD.PrintErr($"[BastionDuel] invalid card hud arguments: {cardHudError}");
            GetTree().Quit(1);
            return;
        }

        var pixelDirSet = false;
        var pixelDisabled = args.Contains("--pixel-art=off", StringComparer.Ordinal);
        foreach (var arg in args)
        {
            const string pixelPrefix = "--pixel-art-dir=";
            if (!arg.StartsWith(pixelPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            pixelDirSet = true;
            var pixelDir = arg[pixelPrefix.Length..];
            var pixelError = PixelArtLibrary.LoadFromDirectory(pixelDir);
            if (pixelError is not null)
            {
                GD.PrintErr($"[BastionDuel] pixel art load failed: {pixelError}");
                GetTree().Quit(1);
                return;
            }
        }

        if (!pixelDirSet && !pixelDisabled)
        {
            var bundledError = PixelArtLibrary.LoadFromResource("res://assets/pixel");
            if (bundledError is not null)
            {
                GD.Print($"[BastionDuel] bundled pixel art unavailable, keeping vector skin: {bundledError}");
            }
        }

        _backgroundCliOverride = ParseBackgroundArg(args);
        ApplyBattlefieldBackground(_backgroundCliOverride ?? BackgroundPreferenceStore.Load());

        // Long map stays on the full 2880-wide arena view by default (user decision:
        // keep current map). Square sprite textures are drawn in screen pixels so
        // they never squash horizontally. --pixel-camera opts into close-up follow.
        UiLayout.UniformCameraEnabled = args.Contains("--pixel-camera", StringComparer.Ordinal);
        _secondaryMotionEnabled = !args.Contains("--secondary-motion=off", StringComparer.Ordinal);
        _audioAssetsEnabled = !args.Contains("--audio-assets=off", StringComparer.Ordinal);
        _pixelDemoDirectory = ParseModeDirectory(args, "--pixel-demo=", out var pixelDemoRequested, out _);
        if (!pixelDemoRequested)
        {
            _pixelDemoDirectory = null;
        }
        _uiIconShotDirectory = ParseModeDirectory(args, "--ui-icon-shot=", out var uiIconShotRequested, out _);
        if (!uiIconShotRequested)
        {
            _uiIconShotDirectory = null;
        }
        _hudInteractProbeDirectory = ParseModeDirectory(args, "--hud-interact-probe=", out var hudProbeRequested, out _);
        if (!hudProbeRequested)
        {
            _hudInteractProbeDirectory = null;
        }
        _assetGapAuditDirectory = ParseModeDirectory(args, "--asset-gap-audit=", out var assetGapAuditRequested, out _);
        if (!assetGapAuditRequested)
        {
            _assetGapAuditDirectory = null;
        }
        _fix87VerifyDirectory = ParseModeDirectory(args, "--fix87-verify=", out var fix87VerifyRequested, out _);
        if (!fix87VerifyRequested)
        {
            _fix87VerifyDirectory = null;
        }
        _perfDirectory = ParseModeDirectory(args, "--perf=", out var perfRequested, out var perfError);
        _soakDirectory = ParseModeDirectory(args, "--soak=", out var soakRequested, out var soakError);
        _perfMode = perfRequested;
        _soakMode = soakRequested;
        _actionShowcaseDirectory = ParseModeDirectory(args, "--action-showcase=", out var showcaseRequested, out _);
        _backgroundShowcaseDirectory = ParseModeDirectory(args, "--background-showcase=", out var bgShowcaseRequested, out _);
        _actionExtShowcaseDirectory = ParseModeDirectory(args, "--action-ext-showcase=", out var extShowcaseRequested, out _);
        _action8StateShowcaseDirectory = ParseModeDirectory(args, "--action-8state-showcase=", out var state8ShowcaseRequested, out _);
        _action8StateFullShowcaseDirectory = ParseModeDirectory(args, "--action-8state-full-showcase=", out var state8FullShowcaseRequested, out _);
        for (var ai = 0; ai < args.Length; ai++)
        {
            if (args[ai].StartsWith("--action-8state-full-uids=", StringComparison.Ordinal))
                _action8StateFullUidsArg = args[ai]["--action-8state-full-uids=".Length..];
        }
        _bgmShowcaseDirectory = ParseModeDirectory(args, "--bgm-showcase=", out var bgmShowcaseRequested, out _);
        if ((showcaseRequested || bgShowcaseRequested || extShowcaseRequested || state8ShowcaseRequested || state8FullShowcaseRequested || bgmShowcaseRequested) && _captureDirectory is null)
        {
            _captureMode = true;
        }

        _captureMode = _captureMode || _actionShowcaseDirectory is not null || _backgroundShowcaseDirectory is not null ||
            _actionExtShowcaseDirectory is not null || _action8StateShowcaseDirectory is not null || _action8StateFullShowcaseDirectory is not null || _bgmShowcaseDirectory is not null ||
            _assetGapAuditDirectory is not null || _fix87VerifyDirectory is not null;
        _cardHudCaptureRequested = args.Contains("--card-hud-capture", StringComparer.Ordinal);
        // Camera trauma shake is presentation-only and must stay deterministic (zero) for capture/smoke/perf/soak/probe/shot/demo runs.
        _cameraShakeEnabled = !args.Any(arg =>
            arg.StartsWith("--capture", StringComparison.Ordinal) ||
            arg.StartsWith("--smoke", StringComparison.Ordinal) ||
            arg.StartsWith("--perf", StringComparison.Ordinal) ||
            arg.StartsWith("--soak", StringComparison.Ordinal) ||
            arg.Contains("probe", StringComparison.OrdinalIgnoreCase) ||
            arg.Contains("shot", StringComparison.OrdinalIgnoreCase) ||
            arg.Contains("demo", StringComparison.OrdinalIgnoreCase));
        var developerModeFlags = (_captureMode ? 1 : 0) + (_perfMode ? 1 : 0) + (_soakMode ? 1 : 0);
        if (perfError is not null || soakError is not null || captureSizeError is not null || developerModeFlags > 1)
        {
            GD.PrintErr(
                $"[BastionDuel] invalid developer mode arguments: {perfError ?? soakError ?? captureSizeError ?? "only one of --capture/--perf/--soak may be used"}");
            GetTree().Quit(1);
            return;
        }

        if (_captureMode)
        {
            // Capture never writes, seeds, or applies the player's real display
            // preferences. It only reads the raw settings text for a before/after
            // integrity snapshot assertion (never parsed or used for behavior);
            // the probe itself uses the isolated capture ConfigFile path and
            // seeds the persisted-fullscreen case that previously broke capture.
            _realSettingsBeforeCapture = ReadRealSettingsSnapshot();
            DisplaySettingsStore.UseCaptureSettingsPath();
            var seedError = DisplaySettingsStore.Save(new DisplaySettings(true, 1920, 1080));
            if (seedError != Error.Ok)
            {
                GD.PrintErr($"[BastionDuel] capture settings seed failed: {seedError}");
            }
        }

        _gameData = GameDataLoader.LoadProductionFromDirectory(ProjectSettings.GlobalizePath("res://data"));
        var raceArgumentError = ApplyRaceArguments(args);
        if (raceArgumentError is not null)
        {
            GD.PrintErr($"[BastionDuel] invalid race arguments: {raceArgumentError}");
            GetTree().Quit(1);
            return;
        }

        _slice = _gameData.Slice;
        // 87.6: capture / 探针 / smoke 模式动效直接跳终态（§07）；
        // --motion-live 保留真实动效，用于截中间帧与验证非 Instant 绘制路径。
        UiMotion.Instant = !_motionLive && (_captureMode || _smokeRequested || _hudInteractProbeDirectory is not null || _captureDirectory is not null);
        if (!TryConfigureDeveloperModes(args))
        {
            GetTree().Quit(1);
            return;
        }

        _uiFont = new SystemFont
        {
            FontNames = new[]
            {
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "Microsoft JhengHei UI",
                "SimHei",
                "Segoe UI",
            },
        };
        Theme = new Theme
        {
            DefaultFont = _uiFont,
            DefaultFontSize = 21,
        };
        UiKit.UseTitleFont(LoadTitleFont(_uiFont));
        GetWindow().MinSize = new Vector2I(UiLayout.MinWindowWidth, UiLayout.MinWindowHeight);

        BuildInterface();
        _menuPanel.SelectRaces(_playerRace, _enemyRace);
        ApplySelectedRaces(_playerRace, _enemyRace);
        PrintBootstrap();

        if (_smokeRequested || _captureMode)
        {
            // Developer verification keeps the historic auto-start battle behavior.
            StartMatch();
        }
        else if (_hudInteractProbeDirectory is not null)
        {
            _nextSeed = FirstSeed;
            StartMatch();
        }
        else if (_perfMode)
        {
            ConfigureDevWindow();
            _nextSeed = _scriptedSeed;
            StartMatch();
            try
            {
                BeginPerfMode();
            }
            catch (Exception exception)
            {
                FailPerf($"begin failed: {exception}");
            }
        }
        else if (_soakMode)
        {
            ConfigureDevWindow();
            StartMatch();
            _ = RunSoakAsync();
        }
        else
        {
            _settingsPanel.ApplySavedToWindow();
            ShowMenu();
            GD.Print("[BastionDuel] main menu shown | screen=Menu (normal launch)");
        }

        if (_smokeRequested)
        {
            GetTree().Quit(0);
        }
        else if (_actionShowcaseDirectory is not null)
        {
            _ = RunActionShowcaseAsync();
        }
        else if (_backgroundShowcaseDirectory is not null)
        {
            _ = RunBackgroundShowcaseAsync();
        }
        else if (_actionExtShowcaseDirectory is not null)
        {
            _ = RunActionExtShowcaseAsync();
        }
        else if (_action8StateShowcaseDirectory is not null)
        {
            _ = RunAction8StateShowcaseAsync();
        }
        else if (_action8StateFullShowcaseDirectory is not null)
        {
            _ = RunAction8StateFullShowcaseAsync();
        }
        else if (_bgmShowcaseDirectory is not null)
        {
            _ = RunBgmShowcaseAsync();
        }
        else if (_captureDirectory is not null)
        {
            _ = RunCaptureAsync();
        }
        else if (_pixelDemoDirectory is not null)
        {
            _ = RunPixelDemoAsync(_pixelDemoDirectory);
        }
        else if (_uiIconShotDirectory is not null)
        {
            _ = RunUiIconShotAsync(_uiIconShotDirectory);
        }
        else if (_hudInteractProbeDirectory is not null)
        {
            _ = RunHudInteractProbeAsync(_hudInteractProbeDirectory);
        }
        else if (_assetGapAuditDirectory is not null)
        {
            _ = RunAssetGapAuditAsync(_assetGapAuditDirectory);
        }
        else if (_fix87VerifyDirectory is not null)
        {
            _ = RunFix87VerifyAsync(_fix87VerifyDirectory);
        }
    }

    private string? _hudInteractProbeDirectory;

    private async Task RunHudInteractProbeAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            if (_captureWindowSize is { } winSize)
            {
                await SetWindowSizeAsync(winSize.X, winSize.Y);
            }

            _captureMode = true;
            _paused = false;

            async Task SendMotion(Vector2 p)
            {
                PushSyntheticInput(new InputEventMouseMotion { Position = p, GlobalPosition = p });
                await WaitCaptureFramesAsync(1);
            }

            async Task SendLeft(Vector2 p, bool pressed)
            {
                PushSyntheticInput(new InputEventMouseButton
                {
                    Position = p,
                    GlobalPosition = p,
                    ButtonIndex = MouseButton.Left,
                    ButtonMask = pressed ? MouseButtonMask.Left : (MouseButtonMask)0,
                    Pressed = pressed,
                });
                await WaitCaptureFramesAsync(2);
            }

            Vector2 CardCenter(int index) => _actionButtons[index].GlobalPosition + _actionButtons[index].Size * 0.5f;

            Vector2 FindValidScreenSpot(string buildingId)
            {
                foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
                {
                    var z = _sim.GetPlacementZone(FactionId.Player, plot);
                    for (var sy = z.Y + 18.0; sy <= z.Y + z.Height - 18.0; sy += 22.0)
                    {
                        for (var sx = z.X + 18.0; sx <= z.X + z.Width - 18.0; sx += 22.0)
                        {
                            var screen = UiLayout.WorldToScreen(new Vector2((float)sx, (float)sy));
                            var world = UiLayout.ScreenToWorld(screen);
                            if (IsPointerInField(world) &&
                                world.X < BattleGeometry.ArenaWidth * 0.5 &&
                                _sim.CheckPlacement(FactionId.Player, world.X, world.Y).Valid)
                            {
                                return screen;
                            }
                        }
                    }
                }

                throw new InvalidOperationException($"No valid placement spot on screen for {buildingId}");
            }

            // Advance until both lit (affordable) and grey (unaffordable) cards exist.
            for (var t = 0; t < 1500; t += 10)
            {
                StepSim(10);
                var acts = _sim.GetPlayerActions();
                if (_sim.Player.Gold >= 90 && acts.Any(a => a.Enabled) && acts.Any(a => !a.Enabled))
                {
                    break;
                }
            }

            UpdateButtons();
            _view.QueueRedraw();
            var initialActions = _sim.GetPlayerActions();
            var litCount = initialActions.Count(a => a.Enabled);
            var greyCount = initialActions.Count(a => !a.Enabled);
            GD.Print($"[BastionDuel] hud-interact contrast gold={_sim.Player.Gold} lit={litCount} grey={greyCount}");
            Require(litCount > 0 && greyCount > 0, $"Expected both lit and grey cards, got lit={litCount} grey={greyCount}");
            if (PixelArtLibrary.IsLoaded)
            {
                var toolWithoutIcon = _toolCells.Values.Count(c => !c.HasPixelIcon);
                Require(toolWithoutIcon == 0, $"All {_toolCells.Count} right-bottom tool buttons must render pixel icons, missing={toolWithoutIcon}");
                GD.Print($"[BastionDuel] hud-interact tool pixel icons PASS ({_toolCells.Count}/{_toolCells.Count})");
            }

            await CaptureFrameAsync(directory, "hud-lit-vs-grey");

            // A. Drag a lit new-building card onto a legal field spot -> buys & places in one gesture.
            var actionsA = _sim.GetPlayerActions();
            var dragIndex = -1;
            Vector2 spotA = default;
            for (var i = 0; i < actionsA.Count; i++)
            {
                if (!actionsA[i].Enabled || actionsA[i].IsUpgrade)
                {
                    continue;
                }

                try
                {
                    spotA = FindValidScreenSpot(actionsA[i].BuildingId);
                    dragIndex = i;
                    break;
                }
                catch (InvalidOperationException)
                {
                    // try next card
                }
            }

            Require(dragIndex >= 0, "Could not find a lit draggable new-building card.");
            var costA = actionsA[dragIndex].GoldCost;
            var slotsBeforeA = _sim.Player.Slots.Count(s => s is not null);
            var goldBeforeA = _sim.Player.Gold;
            var startA = CardCenter(dragIndex);
            await SendMotion(startA);
            await SendLeft(startA, true);
            Require(_mapInputMode == MapInputMode.None, "Pressing a card must not enter placement before drag threshold.");

            for (var step = 1; step <= 4; step++)
            {
                var p = startA.Lerp(spotA, step / 5f);
                await SendMotion(p);
                if (step == 2)
                {
                    Require(_cardDragActive, "Card drag threshold should activate drag preview.");
                    Require(_mapInputMode == MapInputMode.PlaceNew, "Dragging a new-building card should preview placement.");
                }
            }

            await SendMotion(spotA);
            UpdateButtons();
            _view.QueueRedraw();
            await CaptureFrameAsync(directory, "hud-drag-preview");
            await SendLeft(spotA, false);
            var slotsAfterA = _sim.Player.Slots.Count(s => s is not null);
            var goldAfterA = _sim.Player.Gold;
            Require(slotsAfterA == slotsBeforeA + 1, $"Drag-to-buy must add 1 building, got {slotsBeforeA} -> {slotsAfterA}");
            Require(goldBeforeA - goldAfterA == costA, $"Drag-to-buy must charge {costA} gold, got {goldBeforeA - goldAfterA}");
            Require(_mapInputMode == MapInputMode.None && !_cardDragActive, "Successful drag purchase must clear placement state.");
            GD.Print($"[BastionDuel] hud-interact A drag-to-buy PASS ({actionsA[dragIndex].BuildingId}, -{costA}g)");

            // B. Drag a card out to the field then back onto HUD and release -> cancels, no charge.
            for (var t = 0; t < 2000; t += 10)
            {
                if (_sim.GetPlayerActions().Any(a => a.Enabled && !a.IsUpgrade))
                {
                    break;
                }

                StepSim(10);
            }

            UpdateButtons();
            var actionsB = _sim.GetPlayerActions();
            var bIndex = Enumerable.Range(0, actionsB.Count).FirstOrDefault(
                i => actionsB[i].Enabled && !actionsB[i].IsUpgrade, -1);
            Require(bIndex >= 0, "Expected an affordable card for cancel test.");
            var startB = CardCenter(bIndex);
            var slotsBeforeB = _sim.Player.Slots.Count(s => s is not null);
            var goldBeforeB = _sim.Player.Gold;
            await SendMotion(startB);
            await SendLeft(startB, true);
            await SendMotion(startB.Lerp(spotA, 0.8f));
            Require(_cardDragActive, "Cancel test must enter drag state before returning to HUD.");
            await SendMotion(startB);
            await SendLeft(startB, false);
            Require(_sim.Player.Slots.Count(s => s is not null) == slotsBeforeB, "Drag back to HUD must not build anything.");
            Require(_sim.Player.Gold == goldBeforeB, "Drag back to HUD must not spend gold.");
            Require(_mapInputMode == MapInputMode.None && !_cardDragActive, "Drag back to HUD must clear all modes.");
            GD.Print("[BastionDuel] hud-interact B drag-back cancel PASS");

            // C. Grey (unaffordable/locked) card cannot be dragged to buy nor clicked to buy.
            var actionsC = _sim.GetPlayerActions();
            var greyIndex = Enumerable.Range(0, actionsC.Count).First(i => !actionsC[i].Enabled);
            var greyCenter = CardCenter(greyIndex);
            var slotsBeforeC = _sim.Player.Slots.Count(s => s is not null);
            var goldBeforeC = _sim.Player.Gold;
            await SendMotion(greyCenter);
            await SendLeft(greyCenter, true);
            await SendMotion(spotA);
            Require(!_cardDragActive, "Grey card must never start drag purchase.");
            await SendLeft(spotA, false);
            await ClickPointAsync(greyCenter);
            Require(_sim.Player.Slots.Count(s => s is not null) == slotsBeforeC, "Grey card must not place buildings.");
            Require(_sim.Player.Gold == goldBeforeC, "Grey card must not spend gold.");
            Require(_mapInputMode == MapInputMode.None, "Grey card must not leave placement mode active.");
            GD.Print("[BastionDuel] hud-interact C grey-card lock PASS");

            // D. Plain click (press+release without drag) opens placement with a
            // cursor-following ghost (also over the HUD) and right-click cancels anywhere.
            for (var t = 0; t < 2000; t += 10)
            {
                if (_sim.GetPlayerActions().Any(a => a.Enabled && !a.IsUpgrade))
                {
                    break;
                }

                StepSim(10);
            }

            UpdateButtons();
            var dIndex = Enumerable.Range(0, _sim.GetPlayerActions().Count)
                .First(i => _sim.GetPlayerActions()[i].Enabled && !_sim.GetPlayerActions()[i].IsUpgrade);
            var dBuildingId = _sim.GetPlayerActions()[dIndex].BuildingId;
            var centerD = CardCenter(dIndex);
            await SendMotion(centerD);
            await SendLeft(centerD, true);
            await SendLeft(centerD, false);
            Require(_mapInputMode == MapInputMode.PlaceNew, "Plain click on lit new-building card must open placement mode.");

            // Move cursor over the bottom HUD card area: a large translucent ghost
            // must still follow the mouse (no invisible "is it selected?" state).
            var overHud = new Vector2(centerD.X + 120f, CardHudLayout.TallPanelTop + 90f);
            await SendMotion(overHud);
            SyncPlacementOverlay();
            _placementOverlay.QueueRedraw();
            await WaitCaptureFramesAsync(2);
            Require(_placementOverlay.CarryBuildingId == dBuildingId, "Cursor carry ghost must stay active over bottom HUD.");

            // Put the carry hint pill below the cursor (above card buttons) via
            // an unoccupied HUD strip point near the top HUD edge for screenshot clarity.
            var hudStripPoint = new Vector2(980f, UiLayout.TopHudHeight - 18f);
            await SendMotion(hudStripPoint);
            SyncPlacementOverlay();
            await CaptureFrameAsync(directory, "hud-carry-ghost-outside-field");
            Require(_placementOverlay.CarryBuildingId == dBuildingId, "Cursor carry ghost must render outside field.");

            // Right-click directly on bottom HUD (outside field) cancels placement, no charge.
            var goldBeforeDCancel = _sim.Player.Gold;
            PushSyntheticInput(new InputEventMouseButton
            {
                Position = overHud,
                GlobalPosition = overHud,
                ButtonIndex = MouseButton.Right,
                ButtonMask = MouseButtonMask.Right,
                Pressed = true,
            });
            await WaitCaptureFramesAsync(2);
            Require(_mapInputMode == MapInputMode.None, "Right-click on HUD must cancel placement mode.");
            Require(_placementOverlay.CarryBuildingId is null, "Cancel must clear cursor carry ghost.");
            Require(_sim.Player.Gold == goldBeforeDCancel, "Cancelling placement must never spend gold.");
            GD.Print("[BastionDuel] hud-interact D plain-click ghost & right-click-cancel PASS");

            // F. Drag release slightly outside the zone edge auto-snaps to the nearest
            // legal free spot, buys once, and spawns a visible purchase burst.
            for (var t = 0; t < 2500; t += 10)
            {
                if (_sim.GetPlayerActions().Any(a => a.Enabled && !a.IsUpgrade))
                {
                    break;
                }

                StepSim(10);
            }

            UpdateButtons();
            var fIndex = Enumerable.Range(0, _sim.GetPlayerActions().Count)
                .FirstOrDefault(i => _sim.GetPlayerActions()[i].Enabled && !_sim.GetPlayerActions()[i].IsUpgrade, -1);
            Require(fIndex >= 0, "Snap-drop test needs an affordable new-building card.");
            var fBuildingId = _sim.GetPlayerActions()[fIndex].BuildingId;
            var costF = _sim.GetPlayerActions()[fIndex].GoldCost;
            Vector2 edgeDropScreen = default;
            var foundEdge = false;
            foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
            {
                var z = _sim.GetPlacementZone(FactionId.Player, plot);
                for (var wy = z.Y + 50.0; wy <= z.Y + z.Height - 50.0 && !foundEdge; wy += 60.0)
                {
                    foreach (var wx in new[] { z.X + z.Width + 24.0, z.X - 24.0 })
                    {
                        var raw = _sim.CheckPlacement(FactionId.Player, wx, wy);
                        if (!raw.Valid &&
                            TrySnapPlacementPosition(wx, wy, null, PlacementSnapRadiusWorld, out var sx, out var sy) &&
                            IsInDragFieldBand(UiLayout.WorldToScreen(new Vector2((float)wx, (float)wy))))
                        {
                            edgeDropScreen = UiLayout.WorldToScreen(new Vector2((float)wx, (float)wy));
                            foundEdge = true;
                            break;
                        }
                    }
                }

                if (foundEdge)
                {
                    break;
                }
            }

            Require(foundEdge, "Should find an out-of-zone-edge drop point that snaps to a valid spot.");
            var fStart = CardCenter(fIndex);
            var slotsBeforeF = _sim.Player.Slots.Count(s => s is not null);
            var goldBeforeF = _sim.Player.Gold;
            await SendMotion(fStart);
            await SendLeft(fStart, true);
            await SendMotion(fStart.Lerp(edgeDropScreen, 0.5f));
            Require(_cardDragActive, "Snap-drop test must activate card drag.");
            await SendMotion(edgeDropScreen);
            Require(_view.Preview is { Valid: true, IsSnapped: true }, "Near-miss drop preview must snap to a valid free spot.");
            await CaptureFrameAsync(directory, "hud-snap-preview");
            await SendLeft(edgeDropScreen, false);
            Require(_sim.Player.Slots.Count(s => s is not null) == slotsBeforeF + 1, "Snapped drag drop must place exactly one building.");
            Require(goldBeforeF - _sim.Player.Gold == costF, "Snapped drag drop must deduct exact building gold cost.");
            Require(_mapInputMode == MapInputMode.None && !_cardDragActive, "Drag release purchase must end placement & drag modes.");
            Require(_placementOverlay.ActiveBurstCount > 0, "Successful purchase must spawn a visible confirmation burst.");
            _placementOverlay.QueueRedraw();
            await CaptureFrameAsync(directory, "hud-purchase-confirm-burst");
            GD.Print($"[BastionDuel] hud-interact F snap-drop & purchase burst PASS ({fBuildingId} -{costF}g)");

            // E. Drag an upgrade card onto an eligible gold-framed building -> upgrades immediately.
            var upgradeIndex = -1;
            var targetSlot = -1;
            for (var t = 0; t < 12000 && upgradeIndex < 0 && _sim.Outcome == BattleOutcome.Ongoing; t += 25)
            {
                UpdateButtons();
                var acts = _sim.GetPlayerActions();
                for (var i = 0; i < acts.Count; i++)
                {
                    if (!acts[i].Enabled || !acts[i].IsUpgrade)
                    {
                        continue;
                    }

                    var eligible = EligibleUpgradeSlots(acts[i].BuildingId);
                    if (eligible.Count > 0)
                    {
                        upgradeIndex = i;
                        targetSlot = eligible[0];
                        break;
                    }
                }

                if (upgradeIndex < 0)
                {
                    StepSim(25);
                }
            }

            if (upgradeIndex >= 0)
            {
                UpdateButtons();
                var upAction = _sim.GetPlayerActions()[upgradeIndex];
                var upBuilding = _sim.Player.Slots[targetSlot]!;
                var targetScreen = UiLayout.WorldToScreen(new Vector2((float)upBuilding.CenterX, (float)upBuilding.CenterY));
                var upGoldBefore = _sim.Player.Gold;
                var upStart = CardCenter(upgradeIndex);
                await SendMotion(upStart);
                await SendLeft(upStart, true);
                await SendMotion(upStart.Lerp(targetScreen, 0.5f));
                Require(_cardDragActive && _mapInputMode == MapInputMode.PickUpgradeSource, "Upgrade drag must enter PickUpgradeSource.");
                await SendMotion(targetScreen);
                await CaptureFrameAsync(directory, "hud-upgrade-drag-preview");
                await SendLeft(targetScreen, false);
                Require(_sim.Player.Gold == upGoldBefore - upAction.GoldCost, $"Drag upgrade must charge {upAction.GoldCost}g.");
                Require(_mapInputMode == MapInputMode.None, "Drag upgrade must clear input mode on release.");
                GD.Print($"[BastionDuel] hud-interact E drag-upgrade PASS ({upAction.BuildingId} -{upAction.GoldCost}g slot={targetSlot})");
            }
            else
            {
                GD.Print("[BastionDuel] hud-interact E drag-upgrade SKIP (no eligible upgrade within tick budget)");
            }

            // G. 2027-01-02 regression: real-click confirm dialog (z-order above menu/hover HUD,
            // cancel/resume buttons clickable) and onboarding OK/Skip buttons actually close it.
            // Restart cleanly so E's long StepSim loops (or an ended outcome) cannot taint modal state.
            StartMatch();
            _paused = false;
            await WaitCaptureFramesAsync(2);
            Require(_sim.Outcome == BattleOutcome.Ongoing, "G0: fresh match outcome must be Ongoing.");
            _hoverPointer = CardCenter(0);
            _hoverPointerValid = true;
            UpdateHoverHud();
            Require(_hoverHud.Visible, "G0: hovering an action card must show hover HUD before opening a modal.");

            await PushKeyAsync(Key.Escape);
            await WaitCaptureFramesAsync(2);
            Require(_paused && _pausePanel.IsVisibleInTree(), "G1: Esc must open pause panel.");
            // Re-assert hover suppression with pointer forced onto a hovered button while modal is open.
            _hoverPointer = new Vector2(960f, 400f);
            UpdateHoverHud();
            Require(!_hoverHud.Visible, "G1: hover HUD must not float above modal/pause overlay.");
            RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.PausePanelMenu);
            await WaitCaptureFramesAsync(2);
            Require(_confirmDialog.IsOpen && _confirmDialog.IsVisibleInTree(), "F2: Pause ReturnToMenu must open confirm dialog.");
            Require(!_hoverHud.Visible, "F2: hover HUD must be dismissed while confirm dialog is open.");
            Require(_confirmDialog.ZIndex > _hoverHud.ZIndex && _confirmDialog.ZIndex > _onboardingHud.ZIndex,
                "F2: confirm dialog ZIndex must exceed hover HUD and onboarding HUD.");
            Require(!_onboardingHud.Visible, "F2: onboarding HUD must be hidden while confirm dialog is open.");
            await CaptureFrameAsync(directory, "hud-confirm-pause-menu");

            var resumeInDialog = _confirmDialog.FindChild("ConfirmButton_" + BastionDuel.Core.Ui.ConfirmDialogLogic.ResumeAction, true, false) as Button;
            Require(resumeInDialog is not null, "F2: ReturnToMenu dialog must have Continue button.");
            await ClickControlAsync(resumeInDialog!);
            Require(!_confirmDialog.IsOpen && _paused, "F2: clicking Continue must close dialog and stay paused.");
            await ClickControlAsync(_pausePanel.ResumeButton);
            Require(!_paused && !_pausePanel.IsVisibleInTree(), "F3: clicking PausePanel ResumeButton must resume battle.");
            GD.Print("[BastionDuel] hud-interact F1-F3 pause dialog & resume click PASS");

            ShowMenu();
            await WaitCaptureFramesAsync(3);
            Require(_screen == AppScreen.Menu && _menuPanel.IsVisibleInTree(), "F4: ShowMenu must show main menu.");
            await ClickControlAsync(_menuPanel.QuitButton);
            Require(_confirmDialog.IsOpen && _confirmDialog.IsVisibleInTree(), "F4: clicking MenuPanel QuitButton must open visible confirm dialog.");
            Require(_confirmDialog.GetIndex() > _menuPanel.GetIndex() && _confirmDialog.ZIndex > _menuPanel.ZIndex,
                "F4: confirm dialog must sit above MenuPanel in draw and input order.");
            await CaptureFrameAsync(directory, "hud-confirm-menu-quit");
            var cancelQuit = _confirmDialog.FindChild("ConfirmButton_" + BastionDuel.Core.Ui.ConfirmDialogLogic.CancelAction, true, false) as Button;
            Require(cancelQuit is not null, "F4: ExitGame dialog must have Cancel button.");
            await ClickControlAsync(cancelQuit!);
            Require(!_confirmDialog.IsOpen && _screen == AppScreen.Menu, "F4: Cancel on Quit dialog must close dialog and stay on menu.");
            GD.Print("[BastionDuel] hud-interact F4 menu Quit -> dialog -> Cancel PASS");

            StartMatch();
            _paused = false;
            _onboardingGuide.ResetAllForReplay();
            _onboardingHud.ResetShopStep();
            UpdateOnboardingHud();
            await WaitCaptureFramesAsync(2);
            UpdateOnboardingHud();
            Require(_onboardingHud.Visible, "F5: fresh match must show first onboarding tip.");
            var okTipBtn = _onboardingHud.FindChild("GuideOkButton", true, false) as Button;
            Require(okTipBtn is not null && okTipBtn.IsVisibleInTree(), "F5: onboarding OK button must be visible.");
            await ClickControlAsync(okTipBtn!);
            Require(!_onboardingHud.Visible, "F5: clicking 知道了 must immediately hide onboarding chip.");
            Require((_onboardingGuide.CompletedMask & OnboardingGuideState.BuildFirstBit) != 0,
                "F5: DismissStepRequested must mark current onboarding step completed.");
            for (var i = 0; i < 5; i++)
            {
                UpdateOnboardingHud();
                await WaitCaptureFramesAsync(1);
            }
            Require(!_onboardingHud.Visible || _onboardingHud.IsShopTipVisible,
                "F5: dismissed step 1 must never reappear.");

            // Replay guide state machine for real (not a fake PresentTip that Evaluate() clears on the next frame).
            _onboardingGuide.ResetAllForReplay();
            _onboardingHud.ResetShopStep();
            UpdateOnboardingHud();
            await WaitCaptureFramesAsync(2);
            UpdateOnboardingHud();
            Require(_onboardingHud.Visible, "F6: a real guide tip must be on screen before testing Skip All.");
            var skipTipBtn = _onboardingHud.FindChild("GuideSkipButton", true, false) as Button;
            Require(skipTipBtn is not null && skipTipBtn.IsVisibleInTree(), "F6: Skip All button must be visible.");
            await ClickControlAsync(skipTipBtn!);
            Require(!_onboardingHud.Visible && _onboardingGuide.SkippedAll,
                $"F6: clicking 跳过引导 must hide chip AND set SkippedAll on guide state (chipVis={_onboardingHud.Visible}, skippedAll={_onboardingGuide.SkippedAll}).");
            for (var i = 0; i < 8; i++)
            {
                UpdateOnboardingHud();
                await WaitCaptureFramesAsync(1);
            }
            Require(!_onboardingHud.Visible, "F6: skipped onboarding (including shop tip) must never come back.");
            GD.Print("[BastionDuel] hud-interact F5-F6 onboarding dismiss & skip-all stay closed PASS");

            GD.Print("[BastionDuel] hud-interact probe ALL PASS");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] hud-interact probe FAILED: {ex.Message}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private string? _uiIconShotDirectory;

    private async Task RunUiIconShotAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            if (_captureWindowSize is { } winSize)
            {
                await SetWindowSizeAsync(winSize.X, winSize.Y);
            }

            _captureMode = true;
            ShowMenu();
            await CaptureFrameAsync(directory, "ui-menu-main");

            _menuPanel.PlayerRaceButton.EmitSignal(Godot.Button.SignalName.Pressed);
            await CaptureFrameAsync(directory, "ui-menu-race-dropdown");
            _menuPanel.PlayerRaceButton.EmitSignal(Godot.Button.SignalName.Pressed);

            _menuPanel.SelectRaces("獸人", "機械");
            await CaptureFrameAsync(directory, "ui-menu-orc-vs-mech");

            ShowDisplaySettings();
            await CaptureFrameAsync(directory, "ui-settings");

            ShowMenu();
            _nextSeed = FirstSeed;
            StartMatch();
            _paused = true;
            _pausePanel.UpdateStats(_sim);
            _pausePanel.SetRestartMode(_activeDailyChallenge is not null, _expeditionRun is not null);
            ShowPanel(_pausePanel);
            _view.Paused = true;
            await CaptureFrameAsync(directory, "ui-pause");

            GD.Print($"[BastionDuel] ui icon shots saved to {directory}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ui icon shot failed: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private async Task RunPixelDemoAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            if (_captureWindowSize is { } demoWinSize)
            {
                await SetWindowSizeAsync(demoWinSize.X, demoWinSize.Y);
            }

            var pairings = new[]
            {
                ("人類", "精靈"),
                ("精靈", "人類"),
            };
            foreach (var (playerRace, enemyRace) in pairings)
            {
                ShowMenu();
                _menuPanel.SelectRaces(playerRace, enemyRace);
                _nextSeed = FirstSeed;
                StartMatch();
                _paused = false;
                _captureMode = true; // freeze auto-advance while we drive StepSim manually

                var stepBatch = 50;
                for (var tick = 0; tick < 1250; tick += stepBatch)
                {
                    if (_sim.IsProduction)
                    {
                        foreach (var bid in _slice.Buildings)
                        {
                            var def = _gameData.GetBuilding(bid);
                            if (def.SpawnUnitId is null)
                            {
                                continue;
                            }

                            _sim.TryIssueAction(FactionId.Player, bid, out _);
                        }
                    }

                    StepSim(stepBatch);
                    if (_sim.Outcome != BattleOutcome.Ongoing)
                    {
                        break;
                    }
                }

                UpdateButtons();
                _view.QueueRedraw();
                await WaitCaptureFramesAsync(2);
                var badgeProbeError = _view.VerifyBuildingLabelsForProbe(_sim);
                Require(badgeProbeError is null, $"pixel demo building label layer check failed: {badgeProbeError}");
                GD.Print($"[BastionDuel] pixel demo building_labels_verify_ok=True labels={_view.LastDrawnBadgeCount}");
                var label = $"pixel-demo-{ZhHans.Simplify(playerRace)}-vs-{ZhHans.Simplify(enemyRace)}";
                await CaptureFrameAsync(directory, label);
                GD.Print($"[BastionDuel] pixel demo saved {label}.png tick={_sim.Tick} units={_sim.Units.Count} cardHud={_view.CardHudStyle}");
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] pixel demo failed: {ex}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private long _lastHoverHudErrorLogMsec = -100000;
    private long _lastOnboardingHudErrorLogMsec = -100000;

    /// <summary>
    /// HUD hover/onboarding rendering must never abort _Process before AdvanceBattle
    /// and ShowResult. Any UI exception is throttled-logged, dismisses the hover card
    /// and the battle keeps stepping.
    /// </summary>
    private void SafeRunHudStep(Action step, ref long lastLogMsec, string label)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            var nowMs = (long)Time.GetTicksMsec();
            if (nowMs - lastLogMsec >= 5000)
            {
                lastLogMsec = nowMs;
                GD.PrintErr($"[BastionDuel] {label} suppressed HUD exception: {ex.GetType().Name}: {ex.Message}");
            }

            try
            {
                _hoverHud?.Dismiss();
            }
            catch
            {
                // Never rethrow from the HUD safety net.
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_audio is not null)
        {
            _audio.SetAudioTimeScale((float)SpeedSteps[_speedIndex]);
            _audio.SetGameAudioPaused(_screen == AppScreen.Battle && (_paused || _itemShopOpen));
        }

        SafeRunHudStep(UpdateHoverHud, ref _lastHoverHudErrorLogMsec, "UpdateHoverHud");
        SafeRunHudStep(UpdateOnboardingHud, ref _lastOnboardingHudErrorLogMsec, "UpdateOnboardingHud");
        var perfNowUs = _perfMode && !_perfFinished ? (long)Time.GetTicksUsec() : 0;
        if (_screen != AppScreen.Battle || _sim is null || _view is null)
        {
            return;
        }

        if (!_captureMode)
        {
            AdvanceBattle(delta);
            UpdateBattleCamera(delta);
        }

        if (_sim.Outcome != BattleOutcome.Ongoing && !_resultShown)
        {
            ShowResult();
        }

        _view.Paused = _paused || _itemShopOpen;
        _view.Simulation = _sim;
        _view.GameSpeedMultiplier = (float)(_captureMode ? 1.0 : SpeedSteps[_speedIndex]);
        _view.RenderAlpha = _paused || _itemShopOpen || _captureMode || _sim.Outcome != BattleOutcome.Ongoing
            ? 1f
            : (float)Math.Clamp(_accumulator / SimConstants.SecondsPerTick, 0.0, 1.0);
        _view.AdvanceVisualClock(_captureMode ? SimConstants.SecondsPerTick : delta);
        UpdateButtons();
        SyncPlacementOverlay();
        _view.QueueRedraw();
        // 83.2: pump hit audio AFTER view Paused/RenderAlpha are set for this frame, sharing the exact same
        // continuous presentation clock and DrainDueEvents rule as BattleView's hit visual consumption.
        PumpUnitHitAudioSynced();
        if (_perfMode)
        {
            AfterPerfProcessFrame(perfNowUs, delta);
        }
    }

    /// <summary>
    /// Production fixed-timestep advance. Paused, menu and finished battles do
    /// not step and never accumulate elapsed time to catch up later.
    /// </summary>
    private void AdvanceBattle(double delta)
    {
        _lastAdvanceSteps = 0;
        _lastAdvanceCapHit = false;
        if (_screen != AppScreen.Battle || _paused || _itemShopOpen || _sim is null || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var speed = _captureMode ? 1.0 : SpeedSteps[_speedIndex];
        var maxSteps = speed > 1.0 ? 16 : 8;
        _accumulator += Math.Min(delta, 0.25) * speed;
        var steps = 0;
        while (_accumulator >= SimConstants.SecondsPerTick &&
               steps < maxSteps &&
               _sim.Outcome == BattleOutcome.Ongoing)
        {
            _sim.Step();
            steps++;
            TryAdvanceScriptedPlan();
            _accumulator -= SimConstants.SecondsPerTick;
        }

        if (steps > 0 && _mapInputMode == MapInputMode.PickScrollTarget)
        {
            RefreshScrollPreview();
        }

        if (steps > 0)
        {
            PumpBattleAudio();
            PumpLaneAudioEvents();
        }

        _lastAdvanceSteps = steps;
        _lastAdvanceCapHit = steps == maxSteps && _sim.Outcome == BattleOutcome.Ongoing;
        if (steps == maxSteps && _accumulator > SimConstants.SecondsPerTick)
        {
            _accumulator = 0;
        }
    }

    private double ComputeFrontlineWorldX()
    {
        if (_sim is null)
        {
            return BattleGeometry.ArenaWidth * 0.5;
        }

        var hasPlayer = false;
        var hasEnemy = false;
        var maxPlayerX = 0.0;
        var minEnemyX = BattleGeometry.ArenaWidth;
        foreach (var unit in _sim.Units)
        {
            if (unit.Hp <= 0)
            {
                continue;
            }

            if (unit.Owner == FactionId.Player)
            {
                if (!hasPlayer || unit.X > maxPlayerX)
                {
                    maxPlayerX = unit.X;
                    hasPlayer = true;
                }
            }
            else if (!hasEnemy || unit.X < minEnemyX)
            {
                minEnemyX = unit.X;
                hasEnemy = true;
            }
        }

        if (hasPlayer && hasEnemy)
        {
            return (maxPlayerX + minEnemyX) * 0.5;
        }

        if (hasPlayer)
        {
            return maxPlayerX;
        }

        if (hasEnemy)
        {
            return minEnemyX;
        }

        return BattleGeometry.ArenaWidth * 0.5;
    }

    private void UpdateBattleCamera(double delta)
    {
        if (UiLayout.UniformCameraEnabled || _captureMode || _smokeRequested || _captureDirectory is not null)
        {
            return;
        }

        var modalOpen = _itemShopOpen ||
                        (_helpPanel?.Visible ?? false) ||
                        (_settingsPanel?.Visible ?? false) ||
                        (_encyclopediaPanel?.Visible ?? false) ||
                        (_pausePanel?.Visible ?? false);
        if (!modalOpen && !_minimapDragging && !_cameraPanDragging)
        {
            var panDir = 0;
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
            {
                panDir -= 1;
            }
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
            {
                panDir += 1;
            }

            if (panDir != 0)
            {
                UiLayout.CameraAutoFollowFrontline = false;
                var worldPanSpeed = 1380.0 / MathF.Max(0.28f, UiLayout.TargetCameraZoom);
                var nextCenter = UiLayout.TargetCameraCenterWorldX + panDir * worldPanSpeed * Math.Clamp(delta, 0.0, 0.1);
                UiLayout.SetCameraState(UiLayout.TargetCameraZoom, nextCenter, immediate: false);
            }
            else if (UiLayout.CameraAutoFollowFrontline && _sim is not null)
            {
                var frontX = ComputeFrontlineWorldX();
                var followBlend = 1.0 - Math.Exp(-3.5 * Math.Clamp(delta, 0.0, 0.1));
                var nextCenter = UiLayout.TargetCameraCenterWorldX + (frontX - UiLayout.TargetCameraCenterWorldX) * followBlend;
                UiLayout.SetCameraState(UiLayout.TargetCameraZoom, nextCenter, immediate: false);
            }
        }

        UiLayout.StepCameraSmoothing(delta);
    }

    private bool HandleBattleCameraPointerInput(InputEvent @event)
    {
        if (UiLayout.UniformCameraEnabled || _captureMode || _smokeRequested || _captureDirectory is not null)
        {
            return false;
        }

        var minimapRect = UiLayout.MinimapRect;
        var minimapHit = new Rect2(
            minimapRect.Position.X,
            minimapRect.Position.Y - 2f,
            minimapRect.Size.X,
            minimapRect.Size.Y + 4f);

        if (@event is InputEventMouseButton mouseButton)
        {
            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                if (mouseButton.Pressed && minimapHit.HasPoint(mouseButton.Position))
                {
                    _minimapDragging = true;
                    UiLayout.CameraAutoFollowFrontline = false;
                    var frac = (mouseButton.Position.X - minimapRect.Position.X) / MathF.Max(1f, minimapRect.Size.X);
                    var targetWorldX = UnitAnimationTiming.WorldXFromMinimapFraction(frac, UiLayout.CameraArenaWidth);
                    var targetZoom = UiLayout.TargetCameraZoom <= UiLayout.MinOverviewZoom + 0.02f
                        ? UiLayout.DefaultTacticalZoom
                        : UiLayout.TargetCameraZoom;
                    UiLayout.SetCameraState(targetZoom, targetWorldX, immediate: false);
                    return true;
                }

                if (!mouseButton.Pressed && _minimapDragging)
                {
                    _minimapDragging = false;
                    return true;
                }
            }

            if (mouseButton.ButtonIndex == MouseButton.Middle)
            {
                if (mouseButton.Pressed &&
                    mouseButton.Position.Y >= UiLayout.TopHudHeight &&
                    mouseButton.Position.Y <= UiLayout.BottomPanelTop)
                {
                    _cameraPanDragging = true;
                    _cameraPanLastScreenX = mouseButton.Position.X;
                    UiLayout.CameraAutoFollowFrontline = false;
                    return true;
                }

                if (!mouseButton.Pressed && _cameraPanDragging)
                {
                    _cameraPanDragging = false;
                    return true;
                }
            }

            if (mouseButton.Pressed &&
                (mouseButton.ButtonIndex == MouseButton.WheelUp || mouseButton.ButtonIndex == MouseButton.WheelDown) &&
                mouseButton.Position.Y >= UiLayout.TopHudHeight &&
                mouseButton.Position.Y <= UiLayout.BottomPanelTop)
            {
                var nextZoom = mouseButton.ButtonIndex == MouseButton.WheelUp
                    ? UiLayout.TargetCameraZoom * 1.14f
                    : UiLayout.TargetCameraZoom / 1.14f;
                UnitAnimationTiming.ComputeZoomAroundScreenX(
                    UiLayout.TargetCameraCenterWorldX,
                    UiLayout.TargetCameraZoom,
                    nextZoom,
                    mouseButton.Position.X,
                    UiLayout.Width,
                    UiLayout.CameraArenaWidth,
                    out var clampedZoom,
                    out var newCenterX);
                UiLayout.SetCameraState(clampedZoom, newCenterX, immediate: false);
                return true;
            }
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_minimapDragging)
            {
                var frac = (motion.Position.X - minimapRect.Position.X) / MathF.Max(1f, minimapRect.Size.X);
                var targetWorldX = UnitAnimationTiming.WorldXFromMinimapFraction(frac, UiLayout.CameraArenaWidth);
                UiLayout.SetCameraState(UiLayout.TargetCameraZoom, targetWorldX, immediate: true);
                return true;
            }

            if (_cameraPanDragging)
            {
                var dx = motion.Position.X - _cameraPanLastScreenX;
                _cameraPanLastScreenX = motion.Position.X;
                var worldDelta = -dx / MathF.Max(0.2f, UiLayout.CameraZoom);
                UiLayout.SetCameraState(UiLayout.CameraZoom, UiLayout.CameraCenterWorldX + worldDelta, immediate: true);
                return true;
            }
        }

        return false;
    }

    public override void _Input(InputEvent @event)
    {
        if (_confirmDialog is not null && _confirmDialog.IsOpen)
        {
            if (@event is InputEventKey confirmKey && _confirmDialog.HandleKey(confirmKey))
            {
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_captureDirectory is not null && !_pushingSyntheticInput)
        {
            // Scripted --capture runs must only see probe-injected input. Live
            // OS mouse motion (for example the real cursor sitting over the
            // window at launch) would otherwise overwrite the hover pointer
            // and dismiss floating HUDs between probe steps, or steal GUI
            // button focus before a probe click lands. Mark it handled so it
            // cannot leak into the GUI layer either.
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion hoverMotion)
        {
            _hoverPointer = hoverMotion.Position;
            _hoverPointerValid = true;
        }

        if (_screen != AppScreen.Battle || _sim is null)
        {
            return;
        }

        if (_itemShopOpen)
        {
            return;
        }

        if (@event is InputEventMouse mouseOnChip && IsPointerOverOnboardingChip(mouseOnChip.Position))
        {
            // The onboarding chip floats above battlefield coordinates, but its buttons must receive GUI clicks.
            // Never let map/card pointer handlers in _Input eat or mark-handled clicks aimed at the chip; only finish
            // a drag that genuinely started outside the chip before entering its rect.
            var finishesDragFromOutside =
                @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } &&
                (_leftHeldOnMap || _cardPressActive);
            if (!finishesDragFromOutside)
            {
                return;
            }
        }

        if (_sim.IsProduction && HandleProductionCardPointerInput(@event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!_captureMode && HandleBattleCameraPointerInput(@event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            UpdatePointer(UiLayout.ScreenToWorld(motion.Position));
            return;
        }

        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left &&
            !mouseButton.Pressed &&
            _leftHeldOnMap)
        {
            CompleteMapRelease(UiLayout.ScreenToWorld(mouseButton.Position));
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton pressedButton &&
            pressedButton.Pressed &&
            !_paused &&
            _sim.Outcome == BattleOutcome.Ongoing)
        {
            var worldPointer = UiLayout.ScreenToWorld(pressedButton.Position);
            if (pressedButton.ButtonIndex == MouseButton.Left &&
                IsPointerInField(worldPointer))
            {
                HandleMapLeftPressed(worldPointer);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (pressedButton.ButtonIndex == MouseButton.Right &&
                (IsPointerInField(worldPointer) || _mapInputMode != MapInputMode.None))
            {
                var wasPlacing = _mapInputMode != MapInputMode.None;
                CancelMapInteraction(clearSelection: true, wasPlacing ? "已取消放置/选择，未扣费。" : "已取消当前选择。");
                GetViewport().SetInputAsHandled();
                return;
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_confirmDialog is not null && _confirmDialog.IsOpen)
        {
            if (@event is InputEventKey confirmKey && _confirmDialog.HandleKey(confirmKey))
            {
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_captureDirectory is not null && !_pushingSyntheticInput)
        {
            return;
        }

        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (_screen == AppScreen.Menu)
        {
            if (key.Keycode == Key.Escape &&
                (_helpPanel.Visible || _settingsPanel.Visible || _encyclopediaPanel.Visible))
            {
                ShowMenuRoot();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_itemShopOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseItemShop();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        switch (key.Keycode)
        {
            case Key.Escape when _mapInputMode != MapInputMode.None || _leftHeldOnMap:
                CancelMapInteraction(clearSelection: true, "已取消当前选择。");
                GetViewport().SetInputAsHandled();
                return;
            case Key.Space:
            case Key.Escape:
                TogglePause();
                GetViewport().SetInputAsHandled();
                return;
            case Key.R:
                RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.HotkeyR);
                GetViewport().SetInputAsHandled();
                return;
            case Key.T when _sim is not null && _sim.IsProduction && _sim.IsTechModeEnabled:
                OnTechPressed();
                GetViewport().SetInputAsHandled();
                return;
            case Key.Tab:
            case Key.Equal:
                ToggleGameSpeed();
                GetViewport().SetInputAsHandled();
                return;
            case Key.Q when _sim is not null && !_paused && _sim.Outcome == BattleOutcome.Ongoing:
                BeginTacticalStrikeSelection();
                GetViewport().SetInputAsHandled();
                return;
            case Key.G when _sim is not null && !_paused && _sim.Outcome == BattleOutcome.Ongoing && _sim.IsProduction:
                OnToggleAllAutoSpawn();
                GetViewport().SetInputAsHandled();
                return;
            case Key.U when _sim is not null && !_paused && _sim.Outcome == BattleOutcome.Ongoing:
                if (_selectedSlot.HasValue)
                {
                    OnQuickUpgradeSelected(_selectedSlot.Value);
                }
                else
                {
                    SetStatus("请先用左键点选一座己方建筑，再按 U 快捷升级（也可直接点击底部升级卡选择来源）。", isError: true);
                    UpdateButtons();
                }

                GetViewport().SetInputAsHandled();
                return;
            case Key.Delete when _sim is not null && !_paused && _sim.Outcome == BattleOutcome.Ongoing && _selectedSlot.HasValue:
            case Key.Backspace when _sim is not null && !_paused && _sim.Outcome == BattleOutcome.Ongoing && _selectedSlot.HasValue:
                OnDemolishSelected(_selectedSlot!.Value);
                GetViewport().SetInputAsHandled();
                return;
            case Key.H when _sim is not null && !_captureMode:
            case Key.Home when _sim is not null && !_captureMode:
                UiLayout.CameraAutoFollowFrontline = false;
                UiLayout.SetCameraState(MathF.Max(UiLayout.TargetCameraZoom, UiLayout.DefaultTacticalZoom), 0.0, immediate: false);
                GetViewport().SetInputAsHandled();
                return;
            case Key.End when _sim is not null && !_captureMode:
                UiLayout.CameraAutoFollowFrontline = false;
                UiLayout.SetCameraState(MathF.Max(UiLayout.TargetCameraZoom, UiLayout.DefaultTacticalZoom), BattleGeometry.ArenaWidth, immediate: false);
                GetViewport().SetInputAsHandled();
                return;
            case Key.F when _sim is not null && !_captureMode:
                UiLayout.CameraAutoFollowFrontline = !UiLayout.CameraAutoFollowFrontline;
                if (UiLayout.CameraAutoFollowFrontline && UiLayout.IsOverviewCamera)
                {
                    UiLayout.TargetCameraZoom = UiLayout.DefaultTacticalZoom;
                }
                SetStatus(UiLayout.CameraAutoFollowFrontline ? "镜头已开启：自动跟随前线激战区（按 A/D 或拖小地图随时接管）。" : "已切换为自由手动镜头。", false);
                GetViewport().SetInputAsHandled();
                return;
            case Key.V when _sim is not null && !_captureMode:
                ToggleCameraMode();
                GetViewport().SetInputAsHandled();
                return;
        }

        if (_paused || _sim is null || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var hotkeyOrder = key.Keycode switch
        {
            Key.Key1 => 0,
            Key.Key2 => 1,
            Key.Key3 => 2,
            Key.Key4 => 3,
            Key.Key5 => 4,
            Key.Key6 => 5,
            Key.Key7 => 6,
            Key.Key8 => 7,
            Key.Key9 => 8,
            Key.Key0 => 9,
            Key.F1 => 10,
            Key.F2 => 11,
            Key.F3 => 12,
            Key.F4 => 13,
            Key.F5 => 14,
            Key.F6 => 15,
            Key.F7 => 16,
            Key.F8 => 17,
            Key.F9 => 18,
            _ => -1,
        };
        if (hotkeyOrder < 0 || hotkeyOrder >= _actionHotkeyOrder.Length)
        {
            return;
        }

        var index = _actionHotkeyOrder[hotkeyOrder];
        if (index < 0 || index >= _actionButtons.Length)
        {
            return;
        }

        OnActionPressed(index);
        GetViewport().SetInputAsHandled();
    }

    private GameData HudData => _sim is null ? _gameData : _sim.Data;

    private void BuildInterface()
    {
        _battleLayer = new Control
        {
            Name = "BattleLayer",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_battleLayer);
        _battleLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _view = new BattleView
        {
            Name = "BattleView",
            UiFont = _uiFont,
            TitleFont = UiKit.TitleFont,
            MouseFilter = MouseFilterEnum.Ignore,
            SecondaryMotionEnabled = _secondaryMotionEnabled,
            CameraShakeEnabled = _cameraShakeEnabled,
        };
        _battleLayer.AddChild(_view);
        _view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _actionBarLayer = new Control
        {
            Name = "ActionBarLayer",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _battleLayer.AddChild(_actionBarLayer);
        _actionBarLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // The initial bar is always built from the default human slice (17
        // buttons) so its hotkey order stays valid; ApplySelectedRaces rebuilds
        // it for the selected race (e.g. Night Elf 13 buttons) before the first
        // match starts.
        _actionButtons = new Button[_slice.Buildings.Count];
        _actionCells = _slice.IsProduction
            ? new ButtonCell[_slice.Buildings.Count]
            : Array.Empty<ButtonCell>();
        _actionButtonTones = new UiKit.ActionButtonTone[_slice.Buildings.Count];
        _productionLayout = _slice.IsProduction
            ? ProductionBarLayout.Build(_gameData, _slice)
            : null;
        _view.ProductionLayout = _productionLayout;
        var useCardProbe = _cardHudProbe && _slice.IsProduction && _productionLayout is not null;
        _cardFaces = useCardProbe ? new CardHudFace[_slice.Buildings.Count] : Array.Empty<CardHudFace>();
        _view.CardHudStyle = useCardProbe ? _cardHudStyle : null;
        _actionHotkeyOrder = _slice.IsProduction
            ? UiLayout.ProductionActionHotkeyOrder
            : UiLayout.ActionHotkeyOrder;
        if (_actionHotkeyOrder.Length != _actionButtons.Length ||
            _actionHotkeyOrder.Distinct().Count() != _actionButtons.Length ||
            _actionHotkeyOrder.Any(index => index < 0 || index >= _actionButtons.Length))
        {
            throw new InvalidOperationException("Action hotkey order must cover every action exactly once.");
        }

        for (var hotkeyIndex = 0; hotkeyIndex < _actionHotkeyOrder.Length; hotkeyIndex++)
        {
            var actionIndex = _actionHotkeyOrder[hotkeyIndex];
            if (actionIndex < 0 || actionIndex >= _actionButtons.Length)
            {
                throw new InvalidOperationException($"Hotkey {hotkeyIndex + 1} has no matching action button.");
            }

            var position = useCardProbe
                ? CardHudLayout.CardRectFor(_productionLayout!, actionIndex, _cardHudStyle).Position
                : _slice.IsProduction
                    ? _productionLayout!.PositionFor(actionIndex)
                    : UiLayout.ActionButtonPosition(actionIndex);
            var size = useCardProbe
                ? CardHudLayout.CardRectFor(_productionLayout!, actionIndex, _cardHudStyle).Size
                : _slice.IsProduction
                    ? _productionLayout!.SizeFor(actionIndex)
                    : UiLayout.ActionButtonSize(actionIndex);
            var fontSize = _slice.IsProduction
                ? UiLayout.ProductionActionButtonFontSize
                : UiLayout.ActionButtonFontSize;
            var hotkeyLabel = _slice.IsProduction
                ? UiLayout.ProductionHotkeyLabel(hotkeyIndex)
                : (hotkeyIndex + 1).ToString();
            var family = _slice.IsProduction
                ? UiLayout.ProductionActionFamily(_slice.Buildings[actionIndex])
                : UiKit.ActionFamily.Default;
            var buildingId = _slice.IsProduction ? _slice.Buildings[actionIndex] : string.Empty;
            var button = CreateButton(
                $"ActionButton{hotkeyIndex + 1}",
                _slice.IsProduction ? string.Empty : ActionButtonText(actionIndex, hotkeyLabel),
                position,
                size,
                fontSize,
                accent: false);
            UiKit.ApplyActionButtonStyle(
                button,
                fontSize,
                UiKit.ActionButtonTone.Standard,
                family);
            if (useCardProbe)
            {
                AttachCardProbeFace(button, actionIndex, hotkeyLabel, family, buildingId);
            }
            else if (_slice.IsProduction)
            {
                _actionCells[actionIndex] = ButtonCell.Attach(
                    button,
                    ProductionHudCatalog.EmblemFor(buildingId),
                    UiKit.ActionFamilyAccent(family),
                    ProductionHudCatalog.CellTitle(HudData, buildingId, hotkeyLabel),
                    ProductionHudCatalog.CellSubtitle(HudData, buildingId),
                    14,
                    12,
                    32,
                    15,
                    marginLeft: 7,
                    marginRight: 7,
                    marginTop: 3,
                    marginBottom: 3,
                    gap: 6);
            }

            button.Pressed += () => OnActionPressed(actionIndex);
            _actionButtons[actionIndex] = button;
            _actionButtonTones[actionIndex] = UiKit.ActionButtonTone.Standard;
        }

        if (_slice.IsProduction)
        {
            _restartButton = CreateToolCellButton(
                "RestartButton", "重", UiPalette.Red, "重新开始", "R · 再开一局",
                5, accentStyle: true, "restart", iconKey: "icon_restart");
            _restartButton.Pressed += () => RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.ToolSlotRestart);
            _itemShopButton = CreateToolCellButton(
                "ItemShopButton", "店", UiPalette.Accent, "道具商店", "16 项道具",
                0, accentStyle: true, "shop", iconKey: "icon_gem");
            _itemShopButton.Pressed += () =>
            {
                PlayUiClick();
                OpenItemShop();
            };
            _autoSpawnButton = CreateToolCellButton(
                "AutoSpawnButton", "兵", UiPalette.Blue, "自动出兵", "先选产兵建筑",
                1, accentStyle: false, "autospawn", iconKey: UiIconSemantics.IconKeyFor("auto_spawn"));
            _autoSpawnButton.Pressed += OnAutoSpawnPressed;
            _techButton = CreateToolCellButton(
                "TechButton", "科", UiPalette.BlueRim, "科技研究", "全兵种免研究",
                2, accentStyle: false, "tech", iconKey: UiIconSemantics.IconKeyFor("tech_research"));
            _techButton.Pressed += OnTechPressed;
            _buyWoodButton = CreateToolCellButton(
                "BuyWoodButton", "木", UiPalette.Green, "金币购木", MechanismTextLogic.WoodPurchaseSubtitle(false, false),
                3, accentStyle: false, "wood", iconKey: "icon_lumber");
            _buyWoodButton.Pressed += OnBuyWoodPressed;
            _buyFoodButton = CreateToolCellButton(
                "BuyFoodButton", "食", UiPalette.Accent, "食物补给", "传说配额",
                4, accentStyle: false, "food", iconKey: "icon_population");
            _buyFoodButton.Pressed += OnBuyFoodPressed;
        }
        else
        {
            _restartButton = CreateButton(
                "RestartButton",
                "R\n重新开始",
                new Vector2(UiLayout.RestartButtonX, UiLayout.ActionButtonY),
                new Vector2(UiLayout.RestartButtonWidth, UiLayout.RestartButtonHeight),
                18,
                accent: true);
            _restartButton.Pressed += () => RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.ToolSlotRestart);
        }

        _pausePanel = AddPanel(new PausePanel { Name = "PausePanel" });
        _confirmDialog = AddPanel(new ConfirmDialogPanel { Name = "ConfirmDialogPanel" });
        _confirmDialog.Chosen += OnConfirmChosen;
        _resultPanel = AddPanel(new ResultPanel { Name = "ResultPanel" });
        _blessingPanel = AddPanel(new BlessingSelectPanel { Name = "BlessingSelectPanel" });
        _helpPanel = AddPanel(new HelpPanel
        {
            Name = "HelpPanel",
            OpeningGold = _slice.StartingGold,
            OpeningLumber = _slice.StartingLumber,
            IncomeIntervalSeconds = _slice.IncomeIntervalSeconds,
            BaseIncomeRate = _slice.BaseIncomeRate,
            PlayerActionCount = _slice.Buildings.Count,
        });
        _encyclopediaPanel = AddPanel(new EncyclopediaPanel { Name = "EncyclopediaPanel" });
        _settingsPanel = AddPanel(new DisplaySettingsPanel { Name = "DisplaySettingsPanel" });
        _audio = new AudioEngine
        {
            Name = "AudioEngine",
            IsSuppressed = _captureMode || _smokeRequested || _hudInteractProbeDirectory is not null ||
                _pixelDemoDirectory is not null || _uiIconShotDirectory is not null,
            UseAssetFiles = _audioAssetsEnabled,
        };
        PlayerProfileStore.WritesDisabled = _captureMode || _smokeRequested || _hudInteractProbeDirectory is not null ||
            _pixelDemoDirectory is not null || _uiIconShotDirectory is not null || _perfMode || _soakMode;
        AddChild(_audio);
        _useAlternateMusic = MusicVariantPreferenceStore.Load() == BattleBgmLogic.AlternateMusicKey;
        _settingsPanel.AudioSettingsChanged += () =>
        {
            _audio.ApplySettings(_settingsPanel.CurrentAudioSettings);
            if (_backgroundCliOverride is null)
            {
                ApplyBattlefieldBackground(_settingsPanel.PendingBackgroundKey);
            }

            var newUseAlt = _settingsPanel.PendingMusicVariantKey == BattleBgmLogic.AlternateMusicKey;
            if (newUseAlt != _useAlternateMusic)
            {
                _useAlternateMusic = newUseAlt;
                if (_audioBgmStage is BgmState.Menu or BgmState.March or BgmState.Battle or BgmState.Endgame)
                {
                    ApplyLogicalBgmStage(ToLogicBgmStage(_audioBgmStage), "music_variant_changed");
                }
            }
        };
        _settingsPanel.PreviewSfxRequested += () =>
        {
            var pendingAudio = _settingsPanel.CurrentAudioSettings;
            _audio.PreviewSfx(pendingAudio.SfxVolume);
        };
        _settingsPanel.PreviewMusicRequested += () =>
        {
            var previewAlt = _settingsPanel.PendingMusicVariantKey == BattleBgmLogic.AlternateMusicKey;
            // On the menu screen audition the march theme pair; during battle audition the current logical stage.
            var previewLogical = _screen == AppScreen.Menu
                ? BgmLogicStage.March
                : (_audioBgmStage is BgmState.March or BgmState.Battle ? ToLogicBgmStage(_audioBgmStage) : BgmLogicStage.March);
            var track = ResolveEngineTrack(previewLogical, previewAlt);
            GD.Print($"[BastionDuel] bgm preview request: logical={previewLogical} track={track} variant={(previewAlt ? "alternate" : "classic")}");
            _audio.SetBgmState(track);
        };
        _menuPanel = AddPanel(new MenuPanel
        {
            Name = "MenuPanel",
            OpeningGold = _slice.StartingGold,
            OpeningLumber = _slice.StartingLumber,
            IncomeIntervalSeconds = _slice.IncomeIntervalSeconds,
            BaseIncomeRate = _slice.BaseIncomeRate,
            ActionCountForRace = race =>
                _gameData.TryGetRaceSlice(race, out var raceSlice)
                    ? raceSlice.Buildings.Count
                    : _slice.Buildings.Count,
        });
        _itemShopPanel = AddPanel(new ItemShopPanel { Name = "ItemShopPanel" });
        _hoverHud = new HoverHud { Name = "HoverHud", Visible = false };
        AddChild(_hoverHud);
        _guideCardOutline = new Panel
        {
            Name = "GuideCardOutline",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 50,
        };
        _guideCardOutline.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(new Color(UiPalette.Gold, 0f), new Color(UiPalette.Gold, 0.92f), 3f, 6));
        AddChild(_guideCardOutline);
        _onboardingHud = new OnboardingHud { Name = "OnboardingHud", Visible = false };
        AddChild(_onboardingHud);
        // 2027-01-02 修复：确认弹窗必须在所有面板、悬浮卡（ZIndex 100）与新手提示（ZIndex 90）之上。
        _confirmDialog.ZIndex = BastionDuel.Core.Ui.HudOverlayPolicy.ConfirmDialogZIndex;
        MoveChild(_confirmDialog, GetChildCount() - 1);
        _onboardingHud.DismissStepRequested += OnOnboardingDismissStepRequested;
        _onboardingHud.SkipAllRequested += OnOnboardingSkipAllRequested;

        _menuPanel.StartRequested += () =>
        {
            _expeditionRun = null;
            _activeDailyChallenge = null;
            StartMatch();
        };
        _menuPanel.ExpeditionRequested += StartNewExpedition;
        _menuPanel.DailyChallengeRequested += StartDailyChallenge;
        _itemShopPanel.BuyRequested += OnItemShopBuyRequested;
        _itemShopPanel.CloseRequested += () =>
        {
            PlayUiClick();
            CloseItemShop();
        };
        _menuPanel.HelpRequested += ShowHelp;
        _menuPanel.EncyclopediaRequested += ShowEncyclopedia;
        _menuPanel.SettingsRequested += ShowDisplaySettings;
        _menuPanel.QuitRequested += () => RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.TopBarExit);
        _helpPanel.BackRequested += ShowMenuRoot;
        _helpPanel.OnboardingResetRequested += () =>
        {
            PlayUiClick();
            _onboardingHud?.ResetShopStep();
            _onboardingGuide.ResetAllForReplay();
            _onboardingLastSavedMask = -1;
            PersistOnboardingProgress();
            _helpPanel.ResetOnboardingButton.Text = "新手提示已重置";
        };
        _encyclopediaPanel.BackRequested += ShowMenuRoot;
        _settingsPanel.BackRequested += ShowMenuRoot;
        HookPanelUiClickSounds(_menuPanel);
        HookPanelUiClickSounds(_helpPanel);
        HookPanelUiClickSounds(_encyclopediaPanel);
        HookPanelUiClickSounds(_settingsPanel, "PreviewSfxButton");
        HookPanelUiClickSounds(_pausePanel);
        HookPanelUiClickSounds(_resultPanel);

        _pausePanel.ResumeRequested += OnResumeRequested;
        _pausePanel.RestartRequested += () => RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.PausePanelRestart);
        _pausePanel.MenuRequested += () => RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger.PausePanelMenu);
        _resultPanel.RestartRequested += () =>
        {
            if (_activeDailyChallenge is not null)
            {
                StartDailyChallenge();
            }
            else if (_expeditionRun is not null)
            {
                if (_resultPanel.StartsNewExpedition)
                {
                    StartNewExpedition();
                }
                else
                {
                    StartExpeditionCurrentStage();
                }
            }
            else
            {
                Restart();
            }
        };
        _resultPanel.NewExpeditionRequested += StartNewExpedition;
        _resultPanel.ContinueExpeditionRequested += OnContinueExpedition;
        _resultPanel.MenuRequested += () =>
        {
            _expeditionRun = null;
            _activeDailyChallenge = null;
            ShowMenu();
        };
        _blessingPanel.BlessingChosen += OnExpeditionBlessingChosen;
        _blessingPanel.AbandonRequested += () =>
        {
            _expeditionRun = null;
            _activeDailyChallenge = null;
            ShowMenu();
        };

        // 87.2.3: speed / pause / camera chips and the Q capsule live in the centre zone of the 88px top bar
        // (deliberately kept outside _toolCells so the 6 bottom tool icons stay unchanged).
        _speedButton = CreateButton(
            "SpeedButton",
            "1×",
            UiLayout.SpeedChipRect.Position,
            UiLayout.SpeedChipRect.Size,
            13,
            accent: false);
        _speedButton.FocusMode = Control.FocusModeEnum.None;
        _speedButton.TooltipText = "切换对局速度（Tab）";
        _speedButton.Pressed += ToggleGameSpeed;

        _pauseChipButton = CreateButton(
            "PauseChipButton",
            "Ⅱ",
            UiLayout.PauseChipRect.Position,
            UiLayout.PauseChipRect.Size,
            13,
            accent: false);
        _pauseChipButton.FocusMode = Control.FocusModeEnum.None;
        _pauseChipButton.TooltipText = "暂停 / 继续（空格）";
        _pauseChipButton.Pressed += TogglePause;

        _cameraChipButton = CreateButton(
            "CameraChipButton",
            "全景 V",
            UiLayout.CameraChipRect.Position,
            UiLayout.CameraChipRect.Size,
            13,
            accent: false);
        _cameraChipButton.FocusMode = Control.FocusModeEnum.None;
        _cameraChipButton.TooltipText = "切换全景 / 战术镜头（V）";
        _cameraChipButton.Pressed += ToggleCameraMode;

        _strikeButton = CreateButton(
            "TacticalStrikeButton",
            "Q 90s·1发",
            UiLayout.StrikeChipRect.Position,
            UiLayout.StrikeChipRect.Size,
            12,
            accent: false);
        _strikeButton.FocusMode = Control.FocusModeEnum.None;
        _strikeButton.TooltipText = MechanismTextLogic.TacticalStrikeTooltip(1);
        _strikeButton.Pressed += BeginTacticalStrikeSelection;

        // Owned lightning orb free-recast quick buttons docked above the shop tool column
        // (kept outside _toolCells so the bottom-right tool count stays exactly 6).
        // Visible only after owning the matching orb; first purchase stays in item shop.
        _lightningButton = CreateButton(
            "LightningOrbQuickButton",
            "闪电球 免费放",
            UiLayout.OrbButtonRectA.Position,
            UiLayout.OrbButtonRectA.Size,
            12,
            accent: false);
        _lightningButton.FocusMode = Control.FocusModeEnum.None;
        _lightningButton.Visible = false;
        _lightningButton.Pressed += OnLightningBallPressed;

        _jadeButton = CreateButton(
            "LightningJadeQuickButton",
            "神奇法珠 免费放",
            UiLayout.OrbButtonRectB.Position,
            UiLayout.OrbButtonRectB.Size,
            12,
            accent: false);
        _jadeButton.FocusMode = Control.FocusModeEnum.None;
        _jadeButton.Visible = false;
        _jadeButton.Pressed += OnLightningJadePressed;

        // Top-most overlay inside _battleLayer so cursor-carry ghosts and
        // purchase confirmation rings render above the card buttons, while
        // modal panels (added to Main itself) still cover it when open.
        _placementOverlay = new PlacementOverlayView
        {
            Name = "PlacementOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            UiFont = _uiFont,
        };
        _battleLayer.AddChild(_placementOverlay);
        _placementOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>
    /// Rebuilds the bottom action bar for the current player slice. Called
    /// after a race switch so button count, hotkey order, cells and the
    /// selected-slice action index all stay in sync before ResetBattle.
    /// </summary>
    private void BuildActionBar()
    {
        foreach (var child in _actionBarLayer.GetChildren().ToArray())
        {
            _actionBarLayer.RemoveChild(child);
            child.QueueFree();
        }

        _actionButtons = new Button[_slice.Buildings.Count];
        _actionCells = _slice.IsProduction
            ? new ButtonCell[_slice.Buildings.Count]
            : Array.Empty<ButtonCell>();
        _actionButtonTones = new UiKit.ActionButtonTone[_slice.Buildings.Count];
        _productionLayout = _slice.IsProduction
            ? ProductionBarLayout.Build(_gameData, _slice)
            : null;
        _view.ProductionLayout = _productionLayout;
        var useCardProbe = _cardHudProbe && _slice.IsProduction && _productionLayout is not null;
        _cardFaces = useCardProbe ? new CardHudFace[_slice.Buildings.Count] : Array.Empty<CardHudFace>();
        _view.CardHudStyle = useCardProbe ? _cardHudStyle : null;
        _actionHotkeyOrder = _slice.IsProduction
            ? UiLayout.ProductionHotkeyOrder(_slice.Buildings.Count)
            : UiLayout.ActionHotkeyOrder;
        if (_actionHotkeyOrder.Length != _actionButtons.Length ||
            _actionHotkeyOrder.Distinct().Count() != _actionButtons.Length ||
            _actionHotkeyOrder.Any(index => index < 0 || index >= _actionButtons.Length))
        {
            throw new InvalidOperationException("Action hotkey order must cover every action exactly once.");
        }

        for (var hotkeyIndex = 0; hotkeyIndex < _actionHotkeyOrder.Length; hotkeyIndex++)
        {
            var actionIndex = _actionHotkeyOrder[hotkeyIndex];
            if (actionIndex < 0 || actionIndex >= _actionButtons.Length)
            {
                throw new InvalidOperationException($"Hotkey {hotkeyIndex + 1} has no matching action button.");
            }

            var position = useCardProbe
                ? CardHudLayout.CardRectFor(_productionLayout!, actionIndex, _cardHudStyle).Position
                : _slice.IsProduction
                    ? _productionLayout!.PositionFor(actionIndex)
                    : UiLayout.ActionButtonPosition(actionIndex);
            var size = useCardProbe
                ? CardHudLayout.CardRectFor(_productionLayout!, actionIndex, _cardHudStyle).Size
                : _slice.IsProduction
                    ? _productionLayout!.SizeFor(actionIndex)
                    : UiLayout.ActionButtonSize(actionIndex);
            var fontSize = _slice.IsProduction
                ? UiLayout.ProductionActionButtonFontSize
                : UiLayout.ActionButtonFontSize;
            var hotkeyLabel = _slice.IsProduction
                ? UiLayout.ProductionHotkeyLabel(hotkeyIndex)
                : (hotkeyIndex + 1).ToString();
            var family = _slice.IsProduction
                ? UiLayout.ProductionActionFamily(_slice.Buildings[actionIndex])
                : UiKit.ActionFamily.Default;
            var buildingId = _slice.IsProduction ? _slice.Buildings[actionIndex] : string.Empty;
            var button = CreateButton(
                $"ActionButton{hotkeyIndex + 1}",
                _slice.IsProduction ? string.Empty : ActionButtonText(actionIndex, hotkeyLabel),
                position,
                size,
                fontSize,
                accent: false,
                parent: _actionBarLayer);
            UiKit.ApplyActionButtonStyle(
                button,
                fontSize,
                UiKit.ActionButtonTone.Standard,
                family);
            if (useCardProbe)
            {
                AttachCardProbeFace(button, actionIndex, hotkeyLabel, family, buildingId);
            }
            else if (_slice.IsProduction)
            {
                _actionCells[actionIndex] = ButtonCell.Attach(
                    button,
                    ProductionHudCatalog.EmblemFor(buildingId),
                    UiKit.ActionFamilyAccent(family),
                    ProductionHudCatalog.CellTitle(HudData, buildingId, hotkeyLabel),
                    ProductionHudCatalog.CellSubtitle(HudData, buildingId),
                    14,
                    12,
                    32,
                    15,
                    marginLeft: 7,
                    marginRight: 7,
                    marginTop: 3,
                    marginBottom: 3,
                    gap: 6);
            }

            button.Pressed += () => OnActionPressed(actionIndex);
            _actionButtons[actionIndex] = button;
            _actionButtonTones[actionIndex] = UiKit.ActionButtonTone.Standard;
        }

        _builtPlayerRace = _slice.PlayerRace;
        _view.ProductionLayout = _productionLayout;
    }

    /// <summary>Switches the active player slice and rebuilds the bar when the race changes.</summary>
    private void ApplySelectedRaces(string playerRace, string enemyRace)
    {
        _playerRace = _gameData.TryGetRaceSlice(playerRace, out _) ? playerRace : DefaultRaceId;
        _enemyRace = _gameData.TryGetRaceSlice(enemyRace, out _) ? enemyRace : DefaultRaceId;
        _slice = _gameData.GetRaceSlice(_playerRace);
        if (_builtPlayerRace != _playerRace)
        {
            BuildActionBar();
        }
    }

    private static string ShopSubtitle(BattleSimulation sim)
    {
        var production = sim.PlayerSlice.ProductionRules;
        var hasVault = production?.BuildingCombat.ContainsKey("h012") == true;
        var exclusiveCount = production?.ExclusiveShopItems.Count ?? 0;
        var count = 15 + (hasVault ? 1 : 0) + exclusiveCount;
        return $"{count} 项道具";
    }

    private T AddPanel<T>(T panel) where T : Control
    {
        panel.Visible = false;
        AddChild(panel);
        // 87.6 M1: every panel fades + scales in when it becomes visible.
        panel.VisibilityChanged += () =>
        {
            // 87.6 M9: the confirm dialog runs its own enter (card + backdrop dim).
            if (panel.Visible && panel is not ConfirmDialogPanel)
            {
                UiMotion.PanelEnter(panel);
            }
        };
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.Visible = false;
        return panel;
    }

    /// <summary>87.6 M2: fade a panel out (120ms) instead of hiding it in one frame.</summary>
    private void HidePanel(Control? panel)
    {
        if (panel is null || !panel.Visible)
        {
            return;
        }

        UiMotion.PanelExit(panel, () =>
        {
            if (GodotObject.IsInstanceValid(panel))
            {
                panel.Visible = false;
            }
        });
    }

    /// <summary>87.6 M1/M2: show a panel, re-entering it if it is still fading out.</summary>
    private void ShowPanel(Control? panel)
    {
        if (panel is null)
        {
            return;
        }

        if (panel.Visible)
        {
            UiMotion.PanelEnter(panel);
            return;
        }

        panel.Visible = true;
    }

    /// <summary>Main menu. Returning here always starts from a brand-new battle state.</summary>
    public void ShowMenu()
    {
        ResetBattle(deferBgmSwitch: true);
        _screen = AppScreen.Menu;
        _hoverHud?.Dismiss();
        _blessingPanel.Visible = false;
        UiMotion.CancelExit(_blessingPanel);
        _helpPanel.Visible = false;
        UiMotion.CancelExit(_helpPanel);
        _encyclopediaPanel.Visible = false;
        UiMotion.CancelExit(_encyclopediaPanel);
        _settingsPanel.Visible = false;
        UiMotion.CancelExit(_settingsPanel);
        _menuPanel.SetProfileSummary(PlayerProfileStore.FormatSummary());
        _menuPanel.RefreshDailyChallengeButton();
        ShowPanel(_menuPanel);
        _battleLayer.Visible = false;
        _view.ExpeditionBannerText = null;
        _view.DailyChallengeBannerText = null;
        _view.Paused = false;
        _view.QueueRedraw();
        _audio?.ResetBattleAudio();
        ApplyLogicalBgmStage(BgmLogicStage.Menu, "show_menu");
    }

    private void StartDailyChallenge()
    {
        _expeditionRun = null;
        var daily = DailyChallengeSpec.ForToday();
        _activeDailyChallenge = daily;
        _enableTechMode = true;
        _enableNuclearMode = false;
        _nextSeed = (ulong)daily.Seed;
        ApplySelectedRaces(daily.PlayerRace, daily.EnemyRace);
        ResetBattle();
        BuildActionBar();
        UpdateButtons();
        _screen = AppScreen.Battle;
        _hoverHud?.Dismiss();
        _blessingPanel.Visible = false;
        UiMotion.CancelExit(_blessingPanel);
        _menuPanel.Visible = false;
        UiMotion.CancelExit(_menuPanel);
        _helpPanel.Visible = false;
        UiMotion.CancelExit(_helpPanel);
        _encyclopediaPanel.Visible = false;
        UiMotion.CancelExit(_encyclopediaPanel);
        _settingsPanel.Visible = false;
        UiMotion.CancelExit(_settingsPanel);
        _battleLayer.Visible = true;
        _view.Paused = false;
        _view.QueueRedraw();
    }

    private void StartNewExpedition()
    {
        _activeDailyChallenge = null;
        _expeditionRun = ExpeditionRunState.CreateNew(
            _menuPanel.PlayerRace,
            _nextSeed++,
            MenuPanel.PlayableRaceIds);
        StartExpeditionCurrentStage();
    }

    private void StartExpeditionCurrentStage()
    {
        if (_expeditionRun is null)
        {
            return;
        }

        var stage = _expeditionRun.GetCurrentStage();
        _enableTechMode = true;
        _enableNuclearMode = false;
        ApplySelectedRaces(_expeditionRun.PlayerRace, stage.EnemyRace);
        ResetBattle();
        BuildActionBar();
        UpdateButtons();
        _screen = AppScreen.Battle;
        _hoverHud?.Dismiss();
        _blessingPanel.Visible = false;
        UiMotion.CancelExit(_blessingPanel);
        _menuPanel.Visible = false;
        UiMotion.CancelExit(_menuPanel);
        _helpPanel.Visible = false;
        UiMotion.CancelExit(_helpPanel);
        _encyclopediaPanel.Visible = false;
        UiMotion.CancelExit(_encyclopediaPanel);
        _settingsPanel.Visible = false;
        UiMotion.CancelExit(_settingsPanel);
        _battleLayer.Visible = true;
        _view.Paused = false;
        _view.QueueRedraw();
    }

    private void OnContinueExpedition()
    {
        if (_expeditionRun is null || _expeditionRun.IsFinalStage)
        {
            return;
        }

        _resultPanel.Visible = false;
        _blessingPanel.ShowChoices(_expeditionRun);
    }

    private void OnExpeditionBlessingChosen(string blessingId)
    {
        if (_expeditionRun is null)
        {
            return;
        }

        _expeditionRun.SelectBlessingAndAdvance(blessingId);
        StartExpeditionCurrentStage();
    }

    /// <summary>Starts a fresh normal match with a new explicit seed and shows the battle screen.</summary>
    public void StartMatch()
    {
        // Starting from the menu / normal entry is always a plain match: clear any
        // leftover daily or expedition context so banners, decks and result records align.
        _activeDailyChallenge = null;
        _expeditionRun = null;
        _enableTechMode = _menuPanel.TechModeEnabled;
        _enableNuclearMode = _menuPanel.NuclearModeEnabled;
        ApplySelectedRaces(_menuPanel.PlayerRace, _menuPanel.EnemyRace);
        ResetBattle();
        _audio?.ResetBattleAudio();
        // Rebuild once the fresh simulation exists so tech-mode-only cost
        // overrides are reflected in the action bar subtitles.
        BuildActionBar();
        // Fresh buttons start enabled; sync affordability/lock state from the new simulation.
        UpdateButtons();
        _screen = AppScreen.Battle;
        _hoverHud?.Dismiss();
        _blessingPanel.Visible = false;
        _menuPanel.Visible = false;
        _helpPanel.Visible = false;
        _encyclopediaPanel.Visible = false;
        _settingsPanel.Visible = false;
        _battleLayer.Visible = true;
        _view.Paused = false;
        _view.QueueRedraw();
    }

    public void ShowHelp()
    {
        if (_screen != AppScreen.Menu)
        {
            return;
        }

        _hoverHud?.Dismiss();
        _helpPanel.SetPlayerActionCount(
            _gameData.TryGetRaceSlice(_menuPanel.PlayerRace, out var helpSlice)
                ? helpSlice.Buildings.Count
                : _slice.Buildings.Count);
        HidePanel(_settingsPanel);
        HidePanel(_encyclopediaPanel);
        HidePanel(_menuPanel);
        _helpPanel.ResetOnboardingButton.Text = "重开新手提示";
        ShowPanel(_helpPanel);
    }

    public void ShowEncyclopedia()
    {
        if (_screen != AppScreen.Menu)
        {
            return;
        }

        _hoverHud?.Dismiss();
        _encyclopediaPanel.Configure(_gameData);
        HidePanel(_helpPanel);
        HidePanel(_settingsPanel);
        HidePanel(_menuPanel);
        ShowPanel(_encyclopediaPanel);
    }

    public void ShowDisplaySettings()
    {
        if (_screen != AppScreen.Menu)
        {
            return;
        }

        _hoverHud?.Dismiss();
        HidePanel(_helpPanel);
        HidePanel(_encyclopediaPanel);
        HidePanel(_menuPanel);
        _settingsPanel.ReloadFromDisk();
        ShowPanel(_settingsPanel);
    }

    private void ShowMenuRoot()
    {
        if (_screen != AppScreen.Menu)
        {
            return;
        }

        _hoverHud?.Dismiss();
        HidePanel(_helpPanel);
        HidePanel(_encyclopediaPanel);
        HidePanel(_settingsPanel);
        ShowPanel(_menuPanel);
    }

    /// <summary>87.7 I1/I2: raise the confirmation dialog for a destructive trigger.</summary>
    private void RequestConfirm(BastionDuel.Core.Ui.ConfirmTrigger trigger)
    {
        if (_confirmDialog is null)
        {
            return;
        }

        var kind = BastionDuel.Core.Ui.ConfirmDialogLogic.KindForTrigger(trigger, _paused);
        if (kind is null)
        {
            return;
        }

        // 只有脚本化的 R 热键自动化（输入探针 / soak）跳过弹窗直接重开；
        // 按钮点击一律显示真弹窗（包括 hud-interact-probe），确保层级和可点击性被真实检验。
        if (BastionDuel.Core.Ui.HudOverlayPolicy.ShouldAutoExecuteConfirm(
                trigger,
                _captureMode || _smokeRequested || _soakMode || _captureDirectory is not null))
        {
            ExecuteConfirmAction(kind.Value, BastionDuel.Core.Ui.ConfirmDialogLogic.DefaultConfirmAction(kind.Value));
            return;
        }

        _hoverHud?.Dismiss();
        _onboardingHud?.HideForOverlay();
        PlayUiClick();
        _confirmDialog.Show(kind.Value);
    }

    private void OnConfirmChosen(BastionDuel.Core.Ui.ConfirmKind kind, string actionKey)
    {
        ExecuteConfirmAction(kind, actionKey);
    }

    private void ExecuteConfirmAction(BastionDuel.Core.Ui.ConfirmKind kind, string actionKey)
    {
        switch (actionKey)
        {
            case BastionDuel.Core.Ui.ConfirmDialogLogic.RestartAction:
                Restart();
                return;
            case BastionDuel.Core.Ui.ConfirmDialogLogic.MenuAction:
                _expeditionRun = null;
                _activeDailyChallenge = null;
                _paused = false;
                ShowMenu();
                return;
            case BastionDuel.Core.Ui.ConfirmDialogLogic.QuitAction:
                QuitGame();
                return;
            default:
                return;
        }
    }

    private void QuitGame() => GetTree().Quit(0);

    private void OnResumeRequested()
    {
        if (_screen == AppScreen.Battle && _paused)
        {
            TogglePause();
        }
    }

    private Button CreateButton(
        string name,
        string text,
        Vector2 position,
        Vector2 size,
        int fontSize,
        bool accent,
        Control? parent = null)
    {
        var button = UiKit.CreateButton(name, text, fontSize, accent);
        button.Position = position;
        button.Size = size;
        var parentControl = parent ??
            (name.StartsWith("ActionButton", StringComparison.Ordinal) && _actionBarLayer is not null
                ? _actionBarLayer
                : _battleLayer);
        parentControl.AddChild(button);
        return button;
    }

    private Button CreateToolCellButton(
        string name,
        string emblem,
        Color accent,
        string title,
        string subtitle,
        int slot,
        bool accentStyle,
        string toolId,
        string? iconKey = null)
    {
        var button = CreateButton(
            name,
            string.Empty,
            UiLayout.ProductionToolButtonPosition(slot),
            UiLayout.ProductionToolButtonSize(),
            UiLayout.ProductionToolFontSize,
            accentStyle);
        _toolCells[button] = ButtonCell.Attach(
            button,
            emblem,
            accent,
            title,
            subtitle,
            14,
            12,
            30,
            15,
            marginLeft: 5,
            marginRight: 5,
            marginTop: 4,
            marginBottom: 4,
            gap: 5,
            iconKey: iconKey);
        _toolIds[button] = toolId;
        return button;
    }

    private string ActionButtonText(int actionIndex, string hotkeyLabel)
    {
        var buildingId = _slice.Buildings[actionIndex];
        var definition = _gameData.GetBuilding(buildingId);
        var cost = definition.LumberCost > 0
            ? $"{definition.GoldCost}金+{definition.LumberCost}木"
            : $"{definition.GoldCost}金";
        var role = buildingId switch
        {
            "h000" => "近战前排 · 可升2次",
            "h039" => "升级 军营 · 更耐打的守护者",
            "h036" => "升级 据点 · 600范围减速敌军",
            "h003" => "远程后排 · 可选2条分支",
            "h05D" => "升级 执枪手 · 重炮范围溅射",
            "h0A1" => "升级 执枪手 · 对空暴击",
            "h006" => "远程法术 · 火球／燃烧",
            "h015" => "飞行 · 重击／连锁闪电",
            "h004" => "迫击炮 · 远程分档溅射",
            "h037" => "十字军 · 分裂／治疗／祝福",
            "h038" => "圣骑士 · 复活／祝福／护甲",
            "h09J" => "升级 狮鹫岩 · 传说雷霆骑士",
            "h00K" => "术士 · 魔法爆／辉煌光环",
            "h008" => "守护塔 · 同时射击3目标",
            "h010" => "号角 · 附近友军+33%攻速",
            "h001" => "远程火炮 · 敌区随机炮击",
            "h05G" => "传说 · 15%复制非传说单位",
            _ => definition.PreviousBuildingId is null ? "建造 · 产兵" : "升级建筑",
        };
        return ZhHans.Simplify($"[{hotkeyLabel}] {definition.Name} · {cost}\n{role}");
    }

    /// <summary>Creates a fresh BattleSimulation and clears all per-battle host state.</summary>
    private void ResetBattle(bool deferBgmSwitch = false)
    {
        var activeStage = _expeditionRun?.GetCurrentStage();
        var activeDaily = _activeDailyChallenge;
        var activeDifficulty = activeDaily?.Difficulty
            ?? activeStage?.Difficulty
            ?? (_menuPanel?.SelectedAiDifficulty ?? AiDifficulty.Standard);
        var activeModifiers = _expeditionRun?.BuildModifiers();
        var activeMutators = activeDaily?.Mutators
            ?? (_expeditionRun is null ? _menuPanel?.SelectedMutators : null)
            ?? MatchMutators.None;
        _sim = new BattleSimulation(
            _gameData,
            _nextSeed,
            enableAi: true,
            enableTechMode: _enableTechMode,
            enableNuclearMode: _enableNuclearMode,
            playerRace: _playerRace,
            enemyRace: _enemyRace,
            aiDifficulty: activeDifficulty,
            expeditionModifiers: activeModifiers,
            matchMutators: activeMutators);
        _view.DailyChallengeBannerText = activeDaily is not null
            ? ZhHans.Simplify($"每日挑战 {activeDaily.DateKey} · {activeDaily.PlayerRace} vs {activeDaily.EnemyRace} · {activeDaily.Mutators.FormatShortTags()}")
            : null;
        _view.ExpeditionBannerText = activeStage is not null
            ? ZhHans.Simplify($"十族远征 {activeStage.StageNumber}/{activeStage.TotalStages} · {activeStage.StageLabel} · {_playerRace} vs {activeStage.EnemyRace} · 祝福 {_expeditionRun!.ActiveBlessings.Count}")
            : null;
        _audioPrevGold = _sim.Player.Gold;
        _audioPrevCastleHp = _sim.Player.CastleHp;
        _audioLastCastleAlertSeconds = -100.0;
        _audioLastAlertCastleHp = _sim.Player.CastleHp;
        _audioLastAttackFxId = 0;
        _audioBgmLastAttackFxId = 0;
        _audioLastAbilityFxId = 0;
        _audioLastPopupId = 0;
        _lastNotifiedEnemyStrikeId = 0;
        _audioOutcomeSfxPlayed = false;
        _audioLastBgmSwitchGameSeconds = 0.0;
        _audioLastAttackActivityGameSeconds = 0.0;
        _audioFirstBattleFallbackConsumed = false;
        _audioLastTechCompletedEventId = 0;
        _audioLastBuildingCompletedEventId = 0;
        _laneLastOwnerEventId = 0;
        _laneLastFlipSoundGameSeconds = -10.0;
        if (PlayerProfileStore.WritesDisabled)
        {
            _onboardingGuide = new OnboardingGuideState();
        }
        else
        {
            var onboardingProfile = PlayerProfileStore.Load();
            _onboardingGuide = new OnboardingGuideState(onboardingProfile.OnboardingCompletedMask, onboardingProfile.OnboardingDone);
        }
        _onboardingLastSavedMask = _onboardingGuide.CompletedMask;
        _onboardingLastSavedDone = _onboardingGuide.Done;
        _onboardingHud.HideTip();
        _guideCardOutline.Visible = false;
        _view.GuideHighlightBridgeBadge = false;
        _audioLastBuildDoneSoundGameSeconds = -10.0;
        _audioLastEnqueuedHitFxId = 0;
        _audioPendingHitQueue.Clear();
        _audioDueHitBuffer.Clear();
        _audioAttackFxCache.Clear();
        _audioImpactedAttackFxIds.Clear();
        _audio?.ResetBattleAudio();
        _audio?.SetGameAudioPaused(false);
        _audio?.SetAudioTimeScale((float)SpeedSteps[_speedIndex]);
        _audioBgmStage = !_captureMode && !_smokeRequested ? BgmState.March : BgmState.None;
        if (!deferBgmSwitch)
        {
            ApplyLogicalBgmStage(ToLogicBgmStage(_audioBgmStage), "reset_battle");
        }
        _freshRngState = _sim.RngState;
        _nextSeed++;
        _battleGeneration++;
        _scriptedPlanIndex = 0;
        _paused = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        UiMotion.CancelExit(_itemShopPanel);
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        UiMotion.CancelExit(_pausePanel);
        _resultPanel.Visible = false;
        UiMotion.CancelExit(_resultPanel);
        _view.Simulation = _sim;
        _view.Paused = false;
        _minimapDragging = false;
        _cameraPanDragging = false;
        if (_captureMode || _smokeRequested || _captureDirectory is not null)
        {
            UiLayout.ResetToOverviewCamera();
        }
        else if (!UiLayout.UniformCameraEnabled)
        {
            UiLayout.ResetToTacticalStartCamera();
        }

        _adviceCacheValid = false;
        ResetMapInteraction();
        var playerRaceName = ZhHans.Simplify(_sim.PlayerSlice.PlayerRace);
        var enemyRaceName = ZhHans.Simplify(_sim.EnemySlice.PlayerRace);
        var playerBuildingCount = _sim.PlayerSlice.Buildings.Count;
        var playerUnitCount = _sim.PlayerSlice.Buildings
            .Select(id => _gameData.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .Count();
        var hotkeyText = playerBuildingCount > 10
            ? $"1–9／0／F1–F{playerBuildingCount - 10}"
            : "1–9／0";
        var productionHint =
            $"正式生产 · {playerRaceName} vs {enemyRaceName}：{playerBuildingCount} 项建筑/升级、{playerUnitCount} 种产兵。" +
            $"按 {hotkeyText} 或直接点卡片，也可以把卡片拖到己方建造区松手直接建造；升级卡可拖到金边建筑上松手升级。";
        if (_sim.IsProduction && _sim.IsNuclearModeEnabled)
        {
            productionHint += " 核战模式：开 —— 道具商店已上架核弹发射器（1200金/库存10/每120秒恢复1；施工20秒；完工每5秒发射，落地三环400/800/1200各600英雄伤害）。";
        }

        SetStatus(
            _sim.IsProduction
                ? productionHint
                : "提示：金框是指挥台的当前推荐，蓝框仍可自由选择。按 1–9 或点下方按钮，再到己方上部／下部建造区左键放置。",
            isError: false);
        UpdateButtons();
        _view.QueueRedraw();
        RecordSoakResetAudit();
    }

    private void Restart()
    {
        if (_screen != AppScreen.Battle)
        {
            return;
        }

        // Keep the current mode (daily / expedition current stage / normal) instead
        // of unconditionally falling back to the menu dropdown races in StartMatch.
        switch (MatchRestartLogic.ResolveRestart(_activeDailyChallenge is not null, _expeditionRun is not null))
        {
            case MatchRestartLogic.Kind.DailyChallenge:
                StartDailyChallenge();
                break;
            case MatchRestartLogic.Kind.ExpeditionCurrentStage:
                StartExpeditionCurrentStage();
                break;
            default:
                StartMatch();
                break;
        }
    }

    private void ToggleGameSpeed()
    {
        if (_screen != AppScreen.Battle || _sim is null)
        {
            return;
        }

        _speedIndex = (_speedIndex + 1) % SpeedSteps.Length;
        var speed = SpeedSteps[_speedIndex];
        if (_speedButton is not null)
        {
            _speedButton.Text = $"{speed:0.#}×";
        }

        _view.GameSpeedMultiplier = (float)speed;
        PlayUiClick();
        SetStatus($"对局速度已切换为 {speed:0.#}x（Tab 或 = 切换）。", isError: false);
        _view.QueueRedraw();
    }

    /// <summary>87.2.3: shared by the V hotkey and the top-bar camera chip.</summary>
    private void ToggleCameraMode()
    {
        UiLayout.CameraAutoFollowFrontline = false;
        if (UiLayout.TargetCameraZoom <= UiLayout.MinOverviewZoom + 0.02f)
        {
            UiLayout.SetCameraState(UiLayout.DefaultTacticalZoom, ComputeFrontlineWorldX(), immediate: false);
        }
        else
        {
            UiLayout.SetCameraState(UiLayout.MinOverviewZoom, BattleGeometry.ArenaWidth * 0.5, immediate: false);
        }
    }

    private int _pendingDemolishSlot = -1;
    private long _demolishConfirmUntilMs;

    private void OnDemolishSelected(int slotIndex)
    {
        if (_sim is null || !_sim.IsProduction || _paused || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        // Two-step confirmation within 3s to prevent accidental Delete demolition.
        var nowMs = (long)Time.GetTicksMsec();
        if (!HudShortcutLogic.IsDemolishConfirmationActive(nowMs, _demolishConfirmUntilMs, _pendingDemolishSlot, slotIndex))
        {
            if (slotIndex >= 0 && slotIndex < _sim.Player.Slots.Count &&
                _sim.Player.Slots[slotIndex] is { } targetBld)
            {
                _pendingDemolishSlot = slotIndex;
                _demolishConfirmUntilMs = nowMs + HudShortcutLogic.DemolishConfirmWindowMs;
                var refundGold = HudShortcutLogic.DemolishRefundGold(targetBld.Definition.GoldCost);
                SetStatus(
                    $"确认拆除“{ZhHans.Simplify(targetBld.Definition.Name)}”？{HudShortcutLogic.DemolishRefundHint}（返 {refundGold} 金）；3 秒内再次按 Delete 执行拆除（其他选中操作自动取消）。",
                    isError: true,
                    playFeedback: false);
                return;
            }
        }

        _pendingDemolishSlot = -1;
        _demolishConfirmUntilMs = 0;
        if (_sim.TryPlayerDemolish(slotIndex, out var message))
        {
            _selectedSlot = null;
            _pressedSlot = null;
            _dragSlot = null;
            _leftHeldOnMap = false;
            _dragMoved = false;
            _audio?.PlaySfx(SoundCue.Demolish);
            SetStatus(message, isError: false);
            UpdateButtons();
            _view.QueueRedraw();
        }
        else
        {
            SetStatus(message, isError: true);
        }
    }

    private void BeginTacticalStrikeSelection()
    {
        if (_screen != AppScreen.Battle || _sim is null || _paused || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        if (!_sim.CanPlayerUseTacticalStrike(out var reason))
        {
            SetStatus(reason, isError: true);
            return;
        }

        CancelMapInteraction(clearSelection: false, status: null);
        _mapInputMode = MapInputMode.PickTacticalStrike;
        _view.TacticalStrikePreviewX = UiLayout.ScreenToWorld(GetViewport().GetMousePosition()).X;
        SetStatus("战术打击已就绪：点击战场任意位置释放（右键或 Esc 取消）。", isError: false);
        _view.QueueRedraw();
    }

    private void OnActionPressed(int index)
    {
        if (_screen != AppScreen.Battle ||
            _paused ||
            _sim.Outcome != BattleOutcome.Ongoing ||
            index < 0 ||
            index >= _slice.Buildings.Count)
        {
            return;
        }

        // Pressing another action replaces any transient placement/selection
        // prompt without discarding the currently selected building.
        CancelMapInteraction(clearSelection: false, status: null);
        var action = _sim.GetPlayerActions()[index];
        if (!action.Enabled)
        {
            SetStatus(action.Reason, isError: true);
            UpdateButtons();
            _view.QueueRedraw();
            return;
        }

        PlayUiClick();
        if (action.IsUpgrade)
        {
            BeginUpgradeSelection(action.BuildingId);
        }
        else
        {
            BeginPlacement(action.BuildingId);
        }

        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnAutoSpawnPressed()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        if (_selectedSlot is int slot &&
            slot >= 0 &&
            slot < _sim.Player.Slots.Count &&
            _sim.Player.Slots[slot] is { IsUnderConstruction: false } building &&
            building.Definition.SpawnUnitId is not null)
        {
            var enabled = !building.IsAutoSpawnEnabled;
            var ok = _sim.TrySetPlayerAutoSpawn(slot, enabled, out var message);
            if (ok) PlayUiClick();
            SetStatus(message, isError: !ok);
            UpdateButtons();
            _view.QueueRedraw();
            return;
        }

        if (_sim.HasAnyPlayerSpawner())
        {
            OnToggleAllAutoSpawn();
            return;
        }

        SetStatus("先左键点选一座己方已建成的产兵建筑，再切换自动出兵。", isError: true);
        UpdateButtons();
    }

    private void OnToggleAllAutoSpawn()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var nextEnabled = !_sim.HasAnyPlayerAutoSpawnEnabled();
        var ok = _sim.TrySetAllPlayerAutoSpawn(nextEnabled, out var message);
        if (ok) PlayUiClick();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnQuickUpgradeSelected(int slot)
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryQuickUpgradePlayerBuilding(slot, out var message);
        if (ok)
        {
            _audio?.PlaySfx(SoundCue.Upgrade);
            BuildActionBar();
        }

        SetStatus(ZhHans.Simplify(message), isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnBuyFoodPressed()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerBuyFoodIncrease(out var message);
        if (ok) PlayShopBuy();
        SetStatus(message + $" 当前传说配额 {_sim.Player.FoodUsed}/{_sim.Player.FoodCap}。", isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnTechPressed()
    {
        if (_sim is null || !_sim.IsProduction || !_sim.IsTechModeEnabled || _paused ||
            _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var ok = _sim.TryPlayerAdvanceTechnology(out var message);
        // Research START plays a light Build sound; completion is announced from TechCompletedEvent stream.
        if (ok) _audio?.PlaySfx(SoundCue.Build, pitchScale: 1.1f, cooldownGroup: "tech_start");
        SetStatus(message + $" 当前科技 {_sim.Player.TechLevel}/3。", isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnBuyWoodPressed()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerPurchaseWood(out var message);
        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnLightningBallPressed()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerUseLightningBall(out var message);
        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnLightningJadePressed()
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerUseLightningJade(out var message);
        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnTimedAttackItemPressed(string itemId)
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerBuyTimedAttackItem(itemId, out var message);
        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OpenItemShop()
    {
        if (_screen != AppScreen.Battle || _sim is null || !_sim.IsProduction ||
            _paused || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        CancelMapInteraction(clearSelection: false, status: null);
        _onboardingHud?.CompleteShopStep();
        _itemShopOpen = true;
        _itemShopPanel.UpdateView(_sim);
        ShowPanel(_itemShopPanel);
        _view.Paused = true;
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void CloseItemShop()
    {
        if (!_itemShopOpen)
        {
            return;
        }

        _itemShopOpen = false;
        HidePanel(_itemShopPanel);
        _view.Paused = _paused;
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void OnItemShopBuyRequested(string itemId)
    {
        if (!_itemShopOpen || _sim is null)
        {
            return;
        }

        if (itemId == "I00B")
        {
            if (!_sim.IsNuclearModeEnabled)
            {
                SetStatus("核弹发射器仅在主菜单开启“核战模式”后上架；本局未开启核战模式。", isError: true);
                _itemShopPanel.UpdateView(_sim);
                UpdateButtons();
                _view.QueueRedraw();
                return;
            }

            if (_sim.Player.NuclearLauncherStock <= 0)
            {
                var waitSeconds = _sim.GetNuclearLauncherStockRegenSeconds(FactionId.Player);
                SetStatus($"核弹发射器库存不足（0/{BattleSimulation.NuclearLauncherMaxStock}），约 {waitSeconds:0} 秒后恢复 1 枚。", isError: true);
                _itemShopPanel.UpdateView(_sim);
                UpdateButtons();
                _view.QueueRedraw();
                return;
            }

            // Do not spend gold or stock yet: reuse the normal glowing
            // map-zone placement flow, then confirm through
            // TryPlayerPlace("h06K", ...).
            CloseItemShop();
            BeginPlacement(BattleSimulation.NuclearLauncherBuildingId);
            return;
        }

        if (itemId == "h012")
        {
            // Do not spend anything yet: reuse the normal glowing map-zone
            // placement flow, then confirm through TryPlayerPlace(h012,...).
            CloseItemShop();
            BeginPlacement("h012");
            return;
        }

        var exclusiveItems = _sim.PlayerSlice.ProductionRules?.ExclusiveShopItems;
        if (exclusiveItems is not null &&
            exclusiveItems.Any(item => string.Equals(item.Id, itemId, StringComparison.Ordinal)))
        {
            var exclusiveBought = _sim.TryPlayerBuyExclusiveShopItem(itemId, out var exclusiveMessage);
            if (exclusiveBought) PlayShopBuy();
            SetStatus(exclusiveMessage, isError: !exclusiveBought);
            _itemShopPanel.UpdateView(_sim);
            UpdateButtons();
            _view.QueueRedraw();
            return;
        }

        if (itemId is "I005" or "I009" or "I001" or "I002")
        {
            CloseItemShop();
            BeginItemTargeting(itemId);
            return;
        }

        bool ok;
        string message;
        switch (itemId)
        {
            case "I006":
                ok = _sim.TryPlayerUseLightningBall(out message);
                break;
            case "I00J":
                ok = _sim.TryPlayerUseLightningJade(out message);
                break;
            case "I008":
            case "I007":
                ok = _sim.TryPlayerBuyTimedAttackItem(itemId, out message);
                break;
            case "I00C":
                ok = _sim.TryPlayerBuyMine(out message);
                break;
            case "I00F":
                ok = _sim.TryPlayerUseSpellbook(out message);
                break;
            case "I003":
            case "I00A":
            case "I00E":
            case "I00G":
                ok = _sim.TryPlayerBuyPassiveItem(itemId, out message);
                break;
            default:
                ok = false;
                message = "商店不提供该道具。";
                break;
        }

        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        _itemShopPanel.UpdateView(_sim);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private Button CreatePassiveItemButton(string name, string text, int column)
    {
        var button = CreateButton(
            name,
            text,
            new Vector2(253f + (column + 6) * 115f, 1010f),
            new Vector2(111f, 44f),
            12,
            accent: false);
        var itemId = column switch
        {
            0 => "I003",
            1 => "I00A",
            2 => "I00E",
            _ => "I00G",
        };
        button.Pressed += () => OnBuyPassiveItemPressed(itemId);
        return button;
    }

    private Button CreateTimedAttackButton(string name, string text, int column)
    {
        var button = CreateButton(
            name,
            text,
            new Vector2(253f + column * 115f, 1010f),
            new Vector2(111f, 44f),
            12,
            accent: false);
        var itemId = column == 10 ? "I008" : "I007";
        button.Pressed += () => OnTimedAttackItemPressed(itemId);
        return button;
    }

    private void OnBuyPassiveItemPressed(string itemId)
    {
        if (_sim is null || !_sim.IsProduction)
        {
            return;
        }

        var ok = _sim.TryPlayerBuyPassiveItem(itemId, out var message);
        if (ok) PlayShopBuy();
        SetStatus(message, isError: !ok);
        UpdateButtons();
        _view.QueueRedraw();
    }

    /// <summary>
    /// Production card pointer handling. Pressing an action card is intercepted
    /// before Godot Button capture so drag-to-place works smoothly:
    /// - release near the press point -> same as a normal click (OnActionPressed);
    /// - drag past threshold -> live placement/upgrade preview, release on the
    ///   field builds/upgrades immediately (no extra click needed), release back
    ///   on the HUD cancels without spending gold.
    /// Disabled (grey) cards never start a drag purchase.
    /// </summary>
    private bool HandleProductionCardPointerInput(InputEvent @event)
    {
        if (_screen != AppScreen.Battle || _sim is null)
        {
            return false;
        }

        if (@event is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    if (_paused || _sim.Outcome != BattleOutcome.Ongoing)
                    {
                        return false;
                    }

                    var index = ActionButtonIndexAt(button.Position);
                    if (index < 0)
                    {
                        return false;
                    }

                    _cardPressActive = true;
                    _cardPressIndex = index;
                    _cardPressScreenPos = button.Position;
                    _cardPressCancelled = false;
                    _cardDragActive = false;
                    return true;
                }

                if (!_cardPressActive)
                {
                    return false;
                }

                var pressIndex = _cardPressIndex;
                var pressPos = _cardPressScreenPos;
                var wasDragging = _cardDragActive;
                var wasCancelled = _cardPressCancelled;
                _cardPressActive = false;
                _cardPressIndex = -1;
                _cardDragActive = false;
                _cardPressCancelled = false;

                if (wasDragging)
                {
                    CompleteCardDragRelease(UiLayout.ScreenToWorld(button.Position));
                    return true;
                }

                var movedSq = (button.Position - pressPos).LengthSquared();
                if (!wasCancelled && movedSq < 14f * 14f && pressIndex >= 0 && !_paused && _sim.Outcome == BattleOutcome.Ongoing)
                {
                    OnActionPressed(pressIndex);
                }

                return true;
            }

            if (button.ButtonIndex == MouseButton.Right && button.Pressed && (_cardPressActive || _cardDragActive))
            {
                CancelMapInteraction(clearSelection: false, status: "已取消当前操作。");
                return true;
            }

            return false;
        }

        if (@event is InputEventMouseMotion motion && _cardPressActive)
        {
            if (_paused || _sim.Outcome != BattleOutcome.Ongoing)
            {
                CancelMapInteraction(clearSelection: false, status: null);
                return false;
            }

            var movedSq = (motion.Position - _cardPressScreenPos).LengthSquared();
            if (!_cardDragActive && movedSq >= 14f * 14f)
            {
                var index = _cardPressIndex;
                if (index >= 0 &&
                    index < _actionButtons.Length &&
                    !_actionButtons[index].Disabled &&
                    index < _sim.GetPlayerActions().Count)
                {
                    BeginCardDrag(index);
                }
                else
                {
                    // Greyed-out cards never drag a purchase; suppress click on release.
                    _cardPressCancelled = true;
                }
            }

            if (_cardDragActive)
            {
                UpdatePointer(UiLayout.ScreenToWorld(motion.Position));
                return true;
            }
        }

        return false;
    }

    private int ActionButtonIndexAt(Vector2 viewportPoint)
    {
        for (var i = 0; i < _actionButtons.Length; i++)
        {
            var btn = _actionButtons[i];
            if (btn is not null && btn.IsVisibleInTree() && btn.GetGlobalRect().HasPoint(viewportPoint))
            {
                return i;
            }
        }

        return -1;
    }

    private void BeginCardDrag(int index)
    {
        var action = _sim.GetPlayerActions()[index];
        CancelMapInteraction(clearSelection: false, status: null);
        _hoverHud.Dismiss();

        if (action.IsUpgrade)
        {
            _mapInputMode = MapInputMode.PickUpgradeSource;
            _pendingBuildingId = action.BuildingId;
            _view.Preview = null;
            _view.UpgradeSourceBuildingId = action.BuildingId;
            var upgradeName = ZhHans.Simplify(_gameData.GetBuilding(action.BuildingId).Name);
            var sourceName = _gameData.GetBuilding(action.BuildingId).PreviousBuildingId is { } prevId
                ? ZhHans.Simplify(_gameData.GetBuilding(prevId).Name)
                : "前置建筑";
            SetStatus(
                $"拖拽升级“{upgradeName}”：拖到金边高亮的{sourceName}上松手直接升级（未松手不扣费）；Esc 或右键取消。",
                isError: false);
        }
        else
        {
            BeginPlacement(action.BuildingId);
            var buildName = ZhHans.Simplify(_gameData.GetBuilding(action.BuildingId).Name);
            SetStatus(
                $"拖拽购买“{buildName}”：拖到己方建造区附近松手直接购买建造（自动吸附最近空位）；拖回底部取消，Esc 或右键取消。",
                isError: false);
        }

        _cardDragActive = true;
        _cardPressActive = true;
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void CompleteCardDragRelease(Vector2 world)
    {
        var mode = _mapInputMode;
        var pendingId = _pendingBuildingId;
        if (mode == MapInputMode.PlaceNew && pendingId is not null)
        {
            var screenDrop = UiLayout.WorldToScreen(world);
            if (IsInDragFieldBand(screenDrop))
            {
                // Release on or slightly beside the build field buys immediately,
                // snapping to the nearest legal free spot. ConfirmPlacement always
                // exits placement on a drag release (success or clean cancel).
                ConfirmPlacement(world, allowSnap: true, isDragRelease: true);
            }
            else
            {
                CancelMapInteraction(clearSelection: false, status: "已取消拖拽购买，未扣费。");
            }

            return;
        }

        if (mode == MapInputMode.PickUpgradeSource && pendingId is not null)
        {
            var slot = IsPointerInField(world) ? FindPlayerBuildingAt(world) : null;
            if (slot is int sourceSlot && EligibleUpgradeSlots(pendingId).Contains(sourceSlot))
            {
                CompleteUpgrade(pendingId, sourceSlot);
            }
            else
            {
                CancelMapInteraction(clearSelection: false, status: null);
                SetStatus("未落在金边高亮的可升级建筑上，已取消本次升级（未扣费）。", isError: true);
            }

            return;
        }

        CancelMapInteraction(clearSelection: false, status: "已取消拖拽。");
    }

    private void BeginPlacement(string buildingId)
    {
        if (_sim is not null && !_sim.CheckPlayerPlacementStart(buildingId, out var startBlockReason, out _))
        {
            CancelMapInteraction(clearSelection: false, status: null);
            SetStatus(startBlockReason, isError: true);
            return;
        }

        _placementErrorHoldUntilMs = 0;
        _placementErrorHoldText = string.Empty;
        _mapInputMode = MapInputMode.PlaceNew;
        _pendingBuildingId = buildingId;
        _leftHeldOnMap = false;
        _pressedSlot = null;
        _dragSlot = null;
        if (!_captureMode && !UiLayout.IsOverviewCamera)
        {
            // Ensure player's build zone is comfortably visible when picking a card.
            var visLeft = UiLayout.CameraCenterWorldX - UiLayout.Width / (2.0 * UiLayout.WorldScaleX);
            if (visLeft > 560.0)
            {
                UiLayout.CameraAutoFollowFrontline = false;
                UiLayout.SetCameraState(UiLayout.TargetCameraZoom, 0.0, immediate: false);
            }
        }
        _dragMoved = false;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = null;
        if (!_captureMode)
        {
            _pointerPosition = UiLayout.ScreenToWorld(GetLocalMousePosition());
        }

        _view.ScrollPreview = null;
        if (!_captureMode)
        {
            _hoverPointer = GetLocalMousePosition();
            _hoverPointerValid = true;
        }

        _hoverHud.Dismiss();
        RefreshPlacementPreview();
        var definition = _gameData.GetBuilding(buildingId);
        var goldCost = _sim is { } simNow ? simNow.GetPlayerPlacementGoldCost(buildingId) : definition.GoldCost;
        SetStatus(
            $"已拿起“{ZhHans.Simplify(definition.Name)}”（{goldCost} 金，尚未扣费）：半透明虚影跟随鼠标，左键点己方蓝区购买落点（自动找空位），右键或 Esc 取消。",
            isError: false);
    }

    private void BeginItemTargeting(string itemId)
    {
        if (_sim is null)
        {
            return;
        }

        _targetItemId = itemId;
        _mapInputMode = MapInputMode.PickScrollTarget;
        _pendingBuildingId = null;
        _leftHeldOnMap = false;
        _pressedSlot = null;
        _dragSlot = null;
        _dragMoved = false;
        _view.Preview = null;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = null;
        if (!_captureMode)
        {
            _pointerPosition = UiLayout.ScreenToWorld(GetLocalMousePosition());
        }

        RefreshScrollPreview();
        if (!IsPointerInField(_pointerPosition))
        {
            _view.ScrollPreview = null;
            var area = itemId == "I005" ? "友军附近" : "己方半场";
            SetStatus($"{TargetItemName} · 在{area}选择落点。左键确认，右键或 Esc 取消。", isError: false);
        }

        UpdateButtons();
        _view.QueueRedraw();
    }

    private void RefreshScrollPreview()
    {
        if (_mapInputMode != MapInputMode.PickScrollTarget || _sim is null)
        {
            return;
        }

        if (!IsPointerInField(_pointerPosition))
        {
            _view.ScrollPreview = null;
            _view.QueueRedraw();
            return;
        }

        if (_targetItemId != "I005")
        {
            var valid = _sim.CanPlacePlayerItem(_targetItemId, _pointerPosition.X, _pointerPosition.Y, out var hint);
            _view.ScrollPreview = new ScrollTargetPreview(
                _pointerPosition.X, _pointerPosition.Y, 0, valid, _targetItemId, hint);
            SetStatus($"{TargetItemName} · {hint}", isError: !valid, playFeedback: false);
            _view.QueueRedraw();
            return;
        }

        var affected = _sim.CountPlayerUnitsInHealingScrollArea(_pointerPosition.X, _pointerPosition.Y);
        var canPay = _sim.Player.Gold >= BattleSimulation.HealingScrollGoldCost;
        _view.ScrollPreview = new ScrollTargetPreview(
            _pointerPosition.X,
            _pointerPosition.Y,
            affected,
            affected > 0 && canPay);
        if (affected <= 0)
        {
            SetStatus(
                $"治疗卷轴落点：半径{BattleSimulation.HealingScrollRadius:0}内没有己方存活单位；左键不会扣费，Esc 或右键取消。",
                isError: true,
                playFeedback: false);
        }
        else if (!canPay)
        {
            SetStatus(
                $"治疗卷轴落点：半径{BattleSimulation.HealingScrollRadius:0}内{affected}个友方单位，但金币不足（需{BattleSimulation.HealingScrollGoldCost}金）；左键不会扣费。",
                isError: true,
                playFeedback: false);
        }
        else
        {
            SetStatus(
                $"治疗卷轴落点：半径{BattleSimulation.HealingScrollRadius:0}内{affected}个友方单位 · 左键确认（扣{BattleSimulation.HealingScrollGoldCost}金，+400生命/+150法力/+8护甲30秒）；Esc 或右键取消。",
                isError: false);
        }

        _view.QueueRedraw();
    }

    private void ConfirmScrollTarget(Vector2 position)
    {
        if (_sim is null)
        {
            return;
        }

        var ok = _targetItemId == "I005"
            ? _sim.TryPlayerUseHealingScroll(position.X, position.Y, out var message)
            : _sim.TryPlayerPlaceItem(_targetItemId, position.X, position.Y, out message);
        SetStatus(message, isError: !ok);
        if (ok)
        {
            PlayShopBuy();
            _mapInputMode = MapInputMode.None;
            _pendingBuildingId = null;
            _leftHeldOnMap = false;
            _view.ScrollPreview = null;
        }

        UpdateButtons();
        _view.QueueRedraw();
    }

    private void BeginUpgradeSelection(string upgradeId)
    {
        var eligible = EligibleUpgradeSlots(upgradeId);
        var upgrade = _gameData.GetBuilding(upgradeId);
        if (_selectedSlot is int selected && eligible.Contains(selected))
        {
            CompleteUpgrade(upgradeId, selected);
            return;
        }

        if (eligible.Count == 1)
        {
            CompleteUpgrade(upgradeId, eligible[0]);
            return;
        }

        if (eligible.Count == 0)
        {
            var previous = upgrade.PreviousBuildingId is null
                ? string.Empty
                : _gameData.GetBuilding(upgrade.PreviousBuildingId).Name;
            SetStatus($"需要一座已完工、可升级的{previous}。", isError: true);
            return;
        }

        _mapInputMode = MapInputMode.PickUpgradeSource;
        _pendingBuildingId = upgradeId;
        _view.Preview = null;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = upgradeId;
        var sourceName = _gameData.GetBuilding(upgrade.PreviousBuildingId!).Name;
        SetStatus(
            $"选择升级来源：点击金边的{sourceName}升级为{upgrade.Name}；Esc 或右键取消。",
            isError: false);
    }

    private List<int> EligibleUpgradeSlots(string upgradeId)
    {
        var result = new List<int>();
        var previousId = _gameData.GetBuilding(upgradeId).PreviousBuildingId;
        if (previousId is null)
        {
            return result;
        }

        for (var index = 0; index < _sim.Player.Slots.Count; index++)
        {
            var building = _sim.Player.Slots[index];
            if (building is not null &&
                !building.IsUnderConstruction &&
                building.Definition.Id == previousId)
            {
                result.Add(index);
            }
        }

        return result;
    }

    private void CompleteUpgrade(string upgradeId, int sourceSlot)
    {
        var cost = _sim is not null ? _sim.GetPlayerActions().FirstOrDefault(a => a.BuildingId == upgradeId)?.GoldCost ?? 0 : 0;
        var ok = _sim!.TryPlayerUpgrade(upgradeId, sourceSlot, out var message);
        if (ok && sourceSlot >= 0 && sourceSlot < _sim.Player.Slots.Count && _sim.Player.Slots[sourceSlot] is { } upgraded)
        {
            _audio?.PlaySfx(SoundCue.Upgrade);
            var upName = ZhHans.Simplify(upgraded.Definition.Name);
            _placementOverlay?.SpawnConfirm(upgraded.CenterX, upgraded.CenterY, $"已升级 {upName} · -{cost}金");
            message = $"购买升级成功：“{upName}”（-{cost} 金）。{message}";
        }

        SetStatus(message, isError: !ok);
        _mapInputMode = MapInputMode.None;
        _pendingBuildingId = null;
        _view.Preview = null;
        _view.ScrollPreview = null;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = null;
        if (ok)
        {
            _selectedSlot = sourceSlot;
        }

        _view.SelectedSlot = _selectedSlot;
        UpdateActionPanel();
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void HandleMapLeftPressed(Vector2 position)
    {
        UpdatePointer(position);
        if (_mapInputMode == MapInputMode.PlaceNew && _pendingBuildingId is not null)
        {
            ConfirmPlacement(position);
            return;
        }

        if (_mapInputMode == MapInputMode.PickUpgradeSource && _pendingBuildingId is not null)
        {
            TryPickUpgradeSource(position);
            return;
        }

        if (_mapInputMode == MapInputMode.PickScrollTarget)
        {
            ConfirmScrollTarget(position);
            return;
        }

        if (_mapInputMode == MapInputMode.PickTacticalStrike)
        {
            var worldX = (double)position.X;
            var ok = _sim.TryPlayerTacticalStrike(worldX, out var strikeMsg);
            if (ok) _audio?.PlaySfx(SoundCue.SpellCast);
            _mapInputMode = MapInputMode.None;
            _view.TacticalStrikePreviewX = null;
            SetStatus(strikeMsg, isError: !ok);
            UpdateButtons();
            _view.QueueRedraw();
            return;
        }

        _leftHeldOnMap = true;
        _pressPointer = position;
        _dragMoved = false;
        _pressedSlot = FindPlayerBuildingAt(position);
        if (_pressedSlot is int slot)
        {
            var building = _sim.Player.Slots[slot]!;
            _selectedSlot = slot;
            _dragOffsetX = building.CenterX - position.X;
            _dragOffsetY = building.CenterY - position.Y;
            SetStatus(
                _sim.IsProduction
                    ? $"已选中 {building.Definition.Name}：可直接升级（无需先停出兵）；右下方可切换自动出兵；拖动可换位。"
                    : $"已选中 {building.Definition.Name}：拖动可换位；按升级按钮后再点金边建筑可指定升级对象。",
                isError: false);
        }
        else
        {
            _selectedSlot = null;
            SetStatus("点击己方建筑可选中；拖动建筑可调整落点。", isError: false);
        }

        _view.SelectedSlot = _selectedSlot;
        UpdateActionPanel();
        _view.QueueRedraw();
        UpdateButtons();
    }

    private void UpdatePointer(Vector2 position)
    {
        _pointerPosition = position;
        if (_screen != AppScreen.Battle ||
            _sim is null ||
            _paused ||
            _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        if (_mapInputMode == MapInputMode.PlaceNew && _pendingBuildingId is not null)
        {
            RefreshPlacementPreview();
        }
        else if (_mapInputMode == MapInputMode.PickScrollTarget)
        {
            RefreshScrollPreview();
        }
        else if (_mapInputMode == MapInputMode.PickTacticalStrike)
        {
            _view.TacticalStrikePreviewX = position.X;
            _view.QueueRedraw();
        }
        else if (_leftHeldOnMap && _pressedSlot is int slot)
        {
            TryStartDrag(slot, position);
        }
    }

    private void TryStartDrag(int slot, Vector2 position)
    {
        if (_dragMoved)
        {
            RefreshDragPreview(slot, position);
            return;
        }

        var dx = position.X - _pressPointer.X;
        var dy = position.Y - _pressPointer.Y;
        if (dx * dx + dy * dy < 16f)
        {
            return;
        }

        _dragMoved = true;
        _dragSlot = slot;
        _view.DraggingSlot = slot;
        var building = _sim.Player.Slots[slot]!;
        SetStatus(
            $"正在移动 {building.Definition.Name}：移到己方建造区松手确认；Esc 或右键取消。",
            isError: false);
        RefreshDragPreview(slot, position);
    }

    private void RefreshDragPreview(int slot, Vector2 pointer)
    {
        var building = _sim.Player.Slots[slot];
        if (building is null)
        {
            return;
        }

        var centerX = pointer.X + _dragOffsetX;
        var centerY = pointer.Y + _dragOffsetY;
        var placement = _sim.CheckPlacement(FactionId.Player, centerX, centerY, movingSlot: slot);
        var plot = UiLayout.PlotForPoint(_sim, FactionId.Player, centerX, centerY);
        var inField = IsPointerInField(pointer);
        _view.Preview = inField
            ? new PlacementPreview(
                building.Definition.Id,
                centerX,
                centerY,
                placement.Valid,
                plot,
                placement.Reason,
                IsRelocation: true)
            : null;
        if (inField)
        {
            SetStatus(
                placement.Valid
                    ? $"移动到{UiLayout.PlotName(plot)}建造区 · 松手确认；Esc 或右键取消。"
                    : placement.Reason,
                isError: !placement.Valid,
                playFeedback: false);
        }

        _view.QueueRedraw();
    }

    /// <summary>
    /// Full placement check plus the UI invariant that a footprint must not extend
    /// underneath the bottom HUD panel. Identical to Core CheckPlayerPlacement in the
    /// default layout (plot bottom 852 sits below panel top 858); in the optional Tall
    /// card layout (panel top 784) it prevents hidden lower-row placements.
    /// </summary>
    private bool CheckUiPlacementAboveHud(string buildingId, double centerX, double centerY, out string reason)
    {
        if (_sim is null)
        {
            reason = "对局尚未开始。";
            return false;
        }

        if (!_sim.CheckPlayerPlacement(buildingId, centerX, centerY, out reason, out _))
        {
            return false;
        }

        var halfHeight = _sim.PlayerSlice.BuildingPlacement.Height * 0.5;
        if (!HudShortcutLogic.FitsAboveBottomPanel(centerY, halfHeight, EffectiveBottomPanelTopPx()))
        {
            reason = "落点会被底部操作面板遮挡，请把建筑往上放一点（或重新点卡片自动吸附空位）。";
            return false;
        }

        return true;
    }

    private long _placementErrorHoldUntilMs;
    private Vector2 _placementErrorHoldPos;
    private string _placementErrorHoldText = string.Empty;

    private void HoldPlacementError(string message, Vector2 worldPos)
    {
        _placementErrorHoldUntilMs = (long)Time.GetTicksMsec() + PlacementUiLogic.PlacementErrorHoldMs;
        _placementErrorHoldPos = worldPos;
        _placementErrorHoldText = ZhHans.Simplify(message);
        SetStatus(_placementErrorHoldText, isError: true);
    }

    private void RefreshPlacementPreview()
    {
        if (_mapInputMode != MapInputMode.PlaceNew || _pendingBuildingId is null || _sim is null)
        {
            return;
        }

        var nowMs = (long)Time.GetTicksMsec();
        var holdingError = PlacementUiLogic.ShouldHoldPlacementError(
            nowMs,
            _placementErrorHoldUntilMs,
            _pointerPosition.X,
            _pointerPosition.Y,
            _placementErrorHoldPos.X,
            _placementErrorHoldPos.Y) && !string.IsNullOrEmpty(_placementErrorHoldText);

        var centerX = (double)_pointerPosition.X;
        var centerY = (double)_pointerPosition.Y;
        // Geometry only decides snapping; final validity uses the full placement check
        // (tech, gold/lumber, slots, legendary food, nuclear/vault rules + geometry).
        var geo = _sim.CheckPlacement(FactionId.Player, centerX, centerY);
        var isSnapped = false;
        if (!geo.Valid &&
            TrySnapPlacementPosition(centerX, centerY, null, PlacementSnapRadiusWorld, out var snapX, out var snapY))
        {
            centerX = snapX;
            centerY = snapY;
            isSnapped = CheckUiPlacementAboveHud(_pendingBuildingId, centerX, centerY, out _);
        }

        var valid = CheckUiPlacementAboveHud(_pendingBuildingId, centerX, centerY, out var reason);
        if (holdingError)
        {
            valid = false;
            reason = _placementErrorHoldText;
            isSnapped = false;
        }

        var plot = UiLayout.PlotForPoint(
            _sim,
            FactionId.Player,
            centerX,
            centerY);
        var screenPos = UiLayout.WorldToScreen(new Vector2((float)centerX, (float)centerY));
        var inField = IsPointerInField(UiLayout.ScreenToWorld(screenPos));
        _view.Preview = inField
            ? new PlacementPreview(
                _pendingBuildingId,
                centerX,
                centerY,
                valid,
                plot,
                reason,
                IsRelocation: false,
                IsSnapped: isSnapped)
            : null;
        if (inField && !holdingError)
        {
            SetStatus(
                valid
                    ? $"落点 {UiLayout.PlotName(plot)}建造区{(isSnapped ? "（已自动吸附最近空位）" : "")} · 左键购买并建造；右键/Esc 取消（未落点前不扣费）。"
                    : reason,
                isError: !valid,
                playFeedback: false);
        }

        SyncPlacementOverlay();
        _view.QueueRedraw();
    }

    private const double PlacementSnapRadiusWorld = 250.0;

    private float EffectiveBottomPanelTopPx() =>
        _view is not null && _view.CardHudStyle == CardHudLayout.TallStyle
            ? CardHudLayout.TallPanelTop
            : UiLayout.BottomPanelTop;

    private bool IsInDragFieldBand(Vector2 screenPoint) =>
        screenPoint.Y >= UiLayout.TopHudHeight - 8f &&
        screenPoint.Y <= EffectiveBottomPanelTopPx() + 12f;

    /// <summary>
    /// Finds the nearest legal placement centre for the player within
    /// <paramref name="maxRadiusWorld"/> of (rawX, rawY). When the raw point is
    /// already legal it is returned unchanged. Candidate positions include the
    /// cursor clamped to each zone, zone bounds, grid lines and offsets just
    /// clear of existing building footprints so tight gaps are found reliably.
    /// </summary>
    private bool TrySnapPlacementPosition(
        double rawX,
        double rawY,
        int? movingSlot,
        double maxRadiusWorld,
        out double snappedX,
        out double snappedY)
    {
        snappedX = rawX;
        snappedY = rawY;
        if (_sim is null)
        {
            return false;
        }

        if (_sim.CheckPlacement(FactionId.Player, rawX, rawY, movingSlot).Valid)
        {
            return true;
        }

        var placement = _sim.Data.Slice.BuildingPlacement;
        var halfW = placement.Width * 0.5;
        var halfH = placement.Height * 0.5;
        var bestDistSq = maxRadiusWorld * maxRadiusWorld;
        var found = false;

        foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
        {
            var zone = _sim.GetPlacementZone(FactionId.Player, plot);
            var minX = Math.Max(0.0, zone.X + halfW);
            var maxX = Math.Min(BattleGeometry.ArenaWidth, zone.X + zone.Width - halfW);
            var minY = Math.Max(zone.Y + halfH, UiLayout.TopHudHeight + halfH);
            var maxY = Math.Min(zone.Y + zone.Height - halfH, EffectiveBottomPanelTopPx() - halfH - 2f);
            if (minX > maxX || minY > maxY)
            {
                continue;
            }

            var xs = new List<double> { Math.Clamp(rawX, minX, maxX), minX, maxX };
            var ys = new List<double> { Math.Clamp(rawY, minY, maxY), minY, maxY };
            foreach (var existing in _sim.Player.Slots)
            {
                if (existing is null)
                {
                    continue;
                }

                xs.Add(Math.Clamp(existing.CenterX - placement.Width - 0.5, minX, maxX));
                xs.Add(Math.Clamp(existing.CenterX + placement.Width + 0.5, minX, maxX));
                ys.Add(Math.Clamp(existing.CenterY - placement.Height - 0.5, minY, maxY));
                ys.Add(Math.Clamp(existing.CenterY + placement.Height + 0.5, minY, maxY));
            }

            for (var gx = minX; gx <= maxX + 0.01; gx += 56.0)
            {
                xs.Add(gx);
            }

            for (var gy = minY; gy <= maxY + 0.01; gy += 42.0)
            {
                ys.Add(gy);
            }

            foreach (var cx in xs)
            {
                var dx = cx - rawX;
                if (dx * dx > bestDistSq)
                {
                    continue;
                }

                foreach (var cy in ys)
                {
                    var dy = cy - rawY;
                    var distSq = dx * dx + dy * dy;
                    if (distSq >= bestDistSq)
                    {
                        continue;
                    }

                    if (!_sim.CheckPlacement(FactionId.Player, cx, cy, movingSlot).Valid)
                    {
                        continue;
                    }

                    bestDistSq = distSq;
                    snappedX = cx;
                    snappedY = cy;
                    found = true;
                }
            }
        }

        return found;
    }

    private void SyncPlacementOverlay()
    {
        if (_placementOverlay is null || _sim is null)
        {
            return;
        }

        if (_screen != AppScreen.Battle ||
            _paused ||
            _itemShopOpen ||
            _mapInputMode != MapInputMode.PlaceNew ||
            _pendingBuildingId is not { } carryId)
        {
            _placementOverlay.SetCarry(null, Vector2.Zero, Vector2.Zero, false, string.Empty);
            return;
        }

        var screenPos = _hoverPointerValid ? _hoverPointer : UiLayout.WorldToScreen(_pointerPosition);
        var inField = IsPointerInField(_pointerPosition);
        var placementCfg = _sim.Data.Slice.BuildingPlacement;
        var footSize = new Vector2((float)(placementCfg.Width * UiLayout.WorldScaleX), (float)(placementCfg.Height * UiLayout.WorldScaleY));
        var hint = _cardDragActive
            ? "拖到建造区附近松手直接购买（自动找空位） · 拖回底部取消"
            : "移到己方蓝区左键购买放置（自动找空位） · 右键取消";
        _placementOverlay.SetCarry(carryId, screenPos, footSize, !inField, hint);
    }

    private void ConfirmPlacement(Vector2 position, bool allowSnap = true, bool isDragRelease = false)
    {
        if (_pendingBuildingId is null || _sim is null)
        {
            return;
        }

        var buildingId = _pendingBuildingId;
        var cost = _sim.GetPlayerPlacementGoldCost(buildingId);
        var targetX = (double)position.X;
        var targetY = (double)position.Y;
        var placement = _sim.CheckPlacement(FactionId.Player, targetX, targetY);
        if (!placement.Valid && allowSnap)
        {
            if (TrySnapPlacementPosition(targetX, targetY, null, PlacementSnapRadiusWorld, out var snapX, out var snapY))
            {
                targetX = snapX;
                targetY = snapY;
                placement = _sim.CheckPlacement(FactionId.Player, targetX, targetY);
            }
        }

        var uiValid = CheckUiPlacementAboveHud(buildingId, targetX, targetY, out var uiReason);
        if (!uiValid)
        {
            var reasonText = string.IsNullOrEmpty(uiReason) ? placement.Reason : uiReason;
            if (isDragRelease)
            {
                CancelMapInteraction(clearSelection: false, status: null);
                SetStatus($"落点太偏或已满员（{reasonText}），已取消本次拖拽购买（未扣费）。", isError: true);
                return;
            }

            _pointerPosition = position;
            HoldPlacementError(reasonText, position);
            RefreshPlacementPreview();
            return;
        }

        var ok = _sim.TryPlayerPlace(buildingId, targetX, targetY, out var message);
        if (!ok)
        {
            HoldPlacementError(message, new Vector2((float)targetX, (float)targetY));
            RefreshPlacementPreview();
            return;
        }

        _placementErrorHoldUntilMs = 0;
        _placementErrorHoldText = string.Empty;

        var plot = UiLayout.PlotForPoint(_sim, FactionId.Player, targetX, targetY);
        var placedName = ZhHans.Simplify(_gameData.GetBuilding(buildingId).Name);
        _placementOverlay?.SpawnConfirm(targetX, targetY, $"已购买建造 {placedName} · -{cost}金");
        SetStatus($"已购买并建造成功：“{placedName}”（-{cost} 金币），位置：{UiLayout.PlotName(plot)}建造区。", isError: false);
        _audio?.PlaySfx(SoundCue.Build);
        _mapInputMode = MapInputMode.None;
        _pendingBuildingId = null;
        _cardDragActive = false;
        _view.Preview = null;
        _view.ScrollPreview = null;
        _view.UpgradeSourceBuildingId = null;
        _selectedSlot = FindPlayerBuildingAt(new Vector2((float)targetX, (float)targetY));
        _view.SelectedSlot = _selectedSlot;
        UpdateActionPanel();
        SyncPlacementOverlay();
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void TryPickUpgradeSource(Vector2 position)
    {
        if (_pendingBuildingId is null)
        {
            return;
        }

        var slot = FindPlayerBuildingAt(position);
        if (slot is null || !EligibleUpgradeSlots(_pendingBuildingId).Contains(slot.Value))
        {
            SetStatus("请点击场上金边高亮的可升级来源建筑；Esc 或右键取消。", isError: true);
            return;
        }

        CompleteUpgrade(_pendingBuildingId, slot.Value);
    }

    private void CompleteMapRelease(Vector2 position)
    {
        if (!_leftHeldOnMap)
        {
            return;
        }

        _leftHeldOnMap = false;
        var slot = _pressedSlot;
        var wasDragging = _dragMoved;
        _pressedSlot = null;
        _dragMoved = false;
        _dragSlot = null;
        _view.DraggingSlot = null;
        _view.Preview = null;
        if (wasDragging && slot is int movingSlot)
        {
            var centerX = position.X + _dragOffsetX;
            var centerY = position.Y + _dragOffsetY;
            var ok = _sim.TryPlayerMove(movingSlot, centerX, centerY, out var message);
            SetStatus(message, isError: !ok);
            if (ok)
            {
                _selectedSlot = movingSlot;
            }
        }

        _view.SelectedSlot = _selectedSlot;
        UpdateActionPanel();
        _view.QueueRedraw();
        UpdateButtons();
    }

    private int? FindPlayerBuildingAt(Vector2 position)
    {
        var placement = _sim.Data.Slice.BuildingPlacement;
        var halfWidth = placement.Width * 0.5;
        var halfHeight = placement.Height * 0.5;
        for (var index = _sim.Player.Slots.Count - 1; index >= 0; index--)
        {
            var building = _sim.Player.Slots[index];
            if (building is not null &&
                Math.Abs(position.X - building.CenterX) <= halfWidth &&
                Math.Abs(position.Y - building.CenterY) <= halfHeight)
            {
                return index;
            }
        }

        return null;
    }

    private void CancelMapInteraction(bool clearSelection, string? status)
    {
        _placementErrorHoldUntilMs = 0;
        _placementErrorHoldText = string.Empty;
        _pendingDemolishSlot = -1;
        _demolishConfirmUntilMs = 0;
        _mapInputMode = MapInputMode.None;
        _pendingBuildingId = null;
        _pressedSlot = null;
        _dragSlot = null;
        _leftHeldOnMap = false;
        _dragMoved = false;
        _cardDragActive = false;
        _cardPressActive = false;
        _cardPressIndex = -1;
        _view.Preview = null;
        _view.ScrollPreview = null;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = null;
        _view.TacticalStrikePreviewX = null;
        if (clearSelection)
        {
            _selectedSlot = null;
        }

        _view.SelectedSlot = _selectedSlot;
        UpdateActionPanel();
        if (status is not null)
        {
            SetStatus(status, isError: false);
        }

        SyncPlacementOverlay();
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void ResetMapInteraction()
    {
        _placementErrorHoldUntilMs = 0;
        _placementErrorHoldText = string.Empty;
        _pendingDemolishSlot = -1;
        _demolishConfirmUntilMs = 0;
        _mapInputMode = MapInputMode.None;
        _pendingBuildingId = null;
        _selectedSlot = null;
        _pressedSlot = null;
        _dragSlot = null;
        _leftHeldOnMap = false;
        _dragMoved = false;
        _cardDragActive = false;
        _cardPressActive = false;
        _cardPressIndex = -1;
        _dragOffsetX = 0;
        _dragOffsetY = 0;
        _view.Preview = null;
        _view.ScrollPreview = null;
        _view.DraggingSlot = null;
        _view.UpgradeSourceBuildingId = null;
        _view.TacticalStrikePreviewX = null;
        _view.SelectedSlot = null;
        UpdateActionPanel();
    }

    /// <summary>World-coordinate pointer projected through uniform WorldY into screen field bounds.</summary>
    private bool IsPointerInField(Vector2 pointer)
    {
        var screenY = UiLayout.WorldY(pointer.Y);
        return pointer.X >= 0f &&
            pointer.X <= BattleGeometry.ArenaWidth &&
            screenY >= UiLayout.TopHudHeight &&
            screenY < (_view is not null && _view.CardHudStyle == CardHudLayout.TallStyle
                ? CardHudLayout.TallPanelTop
                : UiLayout.BottomPanelTop);
    }

    private void TogglePause()
    {
        if (_screen != AppScreen.Battle || _sim is null || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        if (!_paused)
        {
            CancelMapInteraction(clearSelection: false, status: null);
        }

        _paused = !_paused;
        if (_paused)
        {
            _pausePanel.UpdateStats(_sim);
            _pausePanel.SetRestartMode(_activeDailyChallenge is not null, _expeditionRun is not null);
        }

        _pausePanel.Visible = _paused;
        _view.Paused = _paused;
        _audio?.SetGameAudioPaused(_paused || _itemShopOpen);
        UpdateButtons();
        _view.QueueRedraw();
    }

    private void ShowResult()
    {
        if (_sim is null || _resultShown || _sim.Outcome == BattleOutcome.Ongoing)
        {
            return;
        }

        _resultShown = true;
        _paused = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        UiMotion.CancelExit(_itemShopPanel);
        CancelMapInteraction(clearSelection: true, status: null);
        _view.Paused = false;
        _pausePanel.Visible = false;
        UiMotion.CancelExit(_pausePanel);
        _blessingPanel.Visible = false;
        UiMotion.CancelExit(_blessingPanel);
        var won = _sim.Outcome == BattleOutcome.PlayerWin;
        var isExpeditionClear = won &&
            _expeditionRun is { IsFinalStage: true } expedition &&
            MatchRestartLogic.MatchesActivityRaces(
                expedition.PlayerRace,
                expedition.GetCurrentStage().EnemyRace,
                _playerRace,
                _enemyRace);
        var isDaily = _activeDailyChallenge is { } dailySpec &&
            MatchRestartLogic.MatchesActivityRaces(dailySpec.PlayerRace, dailySpec.EnemyRace, _playerRace, _enemyRace);
        PlayerProfileStore.RecordMatch(
            won,
            isExpeditionClear,
            _playerRace,
            isDailyChallenge: isDaily,
            dailyDateKey: isDaily ? _activeDailyChallenge?.DateKey : null,
            elapsedSeconds: _sim.ElapsedSeconds);
        _resultPanel.ShowResult(_sim, _expeditionRun, _activeDailyChallenge?.DateKey);
        ShowPanel(_resultPanel);
        if (_sim.Outcome == BattleOutcome.PlayerWin)
        {
            SetStatus("胜利！敌方主堡已被摧毁。点击“再来一局”或“返回主菜单”。", isError: false);
        }
        else
        {
            SetStatus("战败：你的主堡已被摧毁。点击“再来一局”或“返回主菜单”。", isError: true, playFeedback: false);
        }

        UpdateButtons();
        _view.QueueRedraw();
    }

    private bool IsAnyModalOverlayOpen() =>
        BastionDuel.Core.Ui.HudOverlayPolicy.IsModalOverlayOpen(
            _confirmDialog is { IsOpen: true },
            _pausePanel?.Visible == true,
            _itemShopOpen,
            _resultPanel?.Visible == true,
            _helpPanel?.Visible == true,
            _encyclopediaPanel?.Visible == true,
            _settingsPanel?.Visible == true,
            _blessingPanel?.Visible == true);

    private void UpdateHoverHud()
    {
        if (_hoverHud is null || _sim is null || !_hoverPointerValid || _cardDragActive ||
            !BastionDuel.Core.Ui.HudOverlayPolicy.ShouldShowHoverHud(
                IsAnyModalOverlayOpen(), _hoverPointerValid, _cardDragActive))
        {
            _hoverHud?.Dismiss();
            return;
        }

        Button? hovered = null;
        var menuMode = false;
        if (_screen == AppScreen.Menu &&
            _menuPanel.Visible &&
            !_helpPanel.Visible &&
            !_settingsPanel.Visible &&
            !_encyclopediaPanel.Visible)
        {
            foreach (var menuButton in _menuPanel.HoverButtons)
            {
                if (menuButton.IsVisibleInTree() &&
                    new Rect2(menuButton.GlobalPosition, menuButton.Size).HasPoint(_hoverPointer))
                {
                    hovered = menuButton;
                    menuMode = true;
                    break;
                }
            }
        }
        else if (_screen == AppScreen.Battle &&
                 _battleLayer.Visible &&
                 !_itemShopOpen &&
                 !_pausePanel.Visible &&
                 !_resultPanel.Visible &&
                 _sim.Outcome == BattleOutcome.Ongoing)
        {
            foreach (var actionButton in _actionButtons)
            {
                if (new Rect2(actionButton.GlobalPosition, actionButton.Size).HasPoint(_hoverPointer))
                {
                    hovered = actionButton;
                    break;
                }
            }

            if (hovered is null)
            {
                foreach (var toolButton in _toolCells.Keys)
                {
                    if (new Rect2(toolButton.GlobalPosition, toolButton.Size).HasPoint(_hoverPointer))
                    {
                        hovered = toolButton;
                        break;
                    }
                }
            }
        }

        if (hovered is null)
        {
            if (_screen == AppScreen.Battle &&
                _battleLayer.Visible &&
                !_itemShopOpen &&
                !_pausePanel.Visible &&
                !_resultPanel.Visible &&
                _sim.Outcome == BattleOutcome.Ongoing &&
                _mapInputMode == MapInputMode.None &&
                !_leftHeldOnMap)
            {
                if (UiLayout.TopMidfieldRect.HasPoint(_hoverPointer))
                {
                    _hoverHud.ShowContent(BuildLaneBadgeHoverContent(), UiLayout.TopMidfieldRect, UiLayout.Width, UiLayout.Height, maxBottomY: UiLayout.StatusBarRect.Position.Y - 6f);
                    return;
                }

                if (_hoverPointer.Y > UiLayout.TopHudHeight &&
                    !UiLayout.MinimapRect.Grow(3f).HasPoint(_hoverPointer) &&
                    _hoverPointer.Y < EffectiveBottomPanelTopPx() &&
                    TryBuildWorldHover(out var worldContent, out var worldAnchor))
                {
                    _hoverHud.ShowContent(worldContent, worldAnchor, UiLayout.Width, UiLayout.Height, maxBottomY: UiLayout.StatusBarRect.Position.Y - 6f);
                    return;
                }
            }

            _hoverHud.Dismiss();
            return;
        }

        var rect = new Rect2(hovered.GlobalPosition, hovered.Size);
        if (menuMode)
        {
            var card = _menuPanel.CardRect;
            var leftSide = _menuPanel.IsLeftSideControl(hovered);
            var menuContent = _menuPanel.GetHoverContent(hovered) with
            {
                PlaceLeft = leftSide,
                PlaceRight = !leftSide,
            };
            var anchor = leftSide
                ? new Rect2(card.Position.X, rect.Position.Y, 0, rect.Size.Y)
                : new Rect2(card.End.X, rect.Position.Y, 0, rect.Size.Y);
            _hoverHud.ShowContent(
                menuContent,
                anchor,
                UiLayout.Width,
                UiLayout.Height);
            return;
        }

        var actionIndex = Array.IndexOf(_actionButtons, hovered);
        HoverHudContent? content = null;
        if (actionIndex >= 0)
        {
            var actions = _sim.GetPlayerActions();
            if (actionIndex < actions.Count)
            {
                var action = actions[actionIndex];
                var locked = _paused || _sim.Outcome != BattleOutcome.Ongoing;
                var recommended = _advice?.BuildingId == action.BuildingId;
                var pending = _mapInputMode != MapInputMode.None && _pendingBuildingId == action.BuildingId;
                content = ProductionHudCatalog.BuildBuilding(
                    _sim.Data,
                    _sim,
                    action.BuildingId,
                    HotkeyLabelForAction(actionIndex),
                    action,
                    locked,
                    _paused,
                    recommended,
                    pending);
            }
        }
        else if (_toolIds.TryGetValue(hovered, out var toolId))
        {
            var locked = _paused || _sim.Outcome != BattleOutcome.Ongoing;
            content = ProductionHudCatalog.BuildTool(
                _sim.Data,
                _sim,
                toolId,
                _selectedSlot,
                locked,
                _paused);
        }

        if (content is null)
        {
            _hoverHud.Dismiss();
            return;
        }

        // Floating HUD for bottom-bar cells sits above the whole bar so it
        // never covers another cell or the status line.
        var barAnchorY = _cardHudProbe && _cardHudStyle == CardHudLayout.TallStyle
            ? CardHudLayout.TallPanelTop
            : UiLayout.ProductionButtonY;
        var barAnchor = new Rect2(rect.Position.X, barAnchorY, rect.Size.X, 0);
        _hoverHud.ShowContent(content, barAnchor, UiLayout.Width, UiLayout.Height, maxBottomY: UiLayout.StatusBarRect.Position.Y - 6f);
    }

    private bool TryBuildWorldHover(out HoverHudContent content, out Rect2 anchor)
    {
        content = null!;
        anchor = default;
        if (_sim is null)
        {
            return false;
        }

        // Hit-test living units first (closest to pointer within 32px).
        UnitState? bestUnit = null;
        var bestDistSq = 32f * 32f;
        Vector2 bestCenter = default;
        foreach (var unit in _sim.Units)
        {
            if (!_sim.IsUnitVisibleToFaction(FactionId.Player, unit))
            {
                continue;
            }

            var center = _view.GetRenderedUnitScreenCenter(_sim, unit);
            var distSq = center.DistanceSquaredTo(_hoverPointer);
            if (distSq <= bestDistSq)
            {
                bestDistSq = distSq;
                bestUnit = unit;
                bestCenter = center;
            }
        }

        if (bestUnit is not null)
        {
            content = ProductionHudCatalog.BuildWorldUnit(_sim, bestUnit, HotkeyLabelForAction);
            anchor = new Rect2(bestCenter.X - 18f, bestCenter.Y - 28f, 36f, 56f);
            return true;
        }

        // Otherwise check player and enemy building slots.
        var placement = _sim.Data.Slice.BuildingPlacement;
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            foreach (var building in _sim.GetFaction(owner).Slots)
            {
                if (building is null || building.IsDestroyed)
                {
                    continue;
                }

                var bRect = UiLayout.WorldRect(
                    building.CenterX - placement.Width * 0.5,
                    building.CenterY - placement.Height * 0.5,
                    placement.Width,
                    placement.Height);
                if (bRect.HasPoint(_hoverPointer))
                {
                    content = ProductionHudCatalog.BuildWorldBuilding(_sim, building);
                    anchor = bRect;
                    return true;
                }
            }
        }

        return false;
    }

    private void PumpLaneAudioEvents()
    {
        if (_sim is null || _sim.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        foreach (var ev in _sim.RecentLaneOwnerChangedEvents)
        {
            if (ev.EventId <= _laneLastOwnerEventId)
            {
                continue;
            }

            _laneLastOwnerEventId = ev.EventId;
            // Repeated flips within 3s only update ownership text/icons without restacking alerts.
            if (_sim.ElapsedSeconds - _laneLastFlipSoundGameSeconds < 3.0)
            {
                continue;
            }

            _laneLastFlipSoundGameSeconds = _sim.ElapsedSeconds;
            if (ev.NewOwner == FactionId.Player)
            {
                _audio.PlaySfx(SoundCue.TechComplete, pitchScale: 1.22f, cooldownGroup: "lane_flip", customCooldownMs: 2500.0, gainMultiplier: 0.42f);
            }
            else
            {
                _audio.PlaySfx(SoundCue.Build, pitchScale: 0.60f, cooldownGroup: "lane_flip", customCooldownMs: 2500.0, gainMultiplier: 0.55f);
            }
        }
    }

    private void PersistOnboardingProgress()
    {
        if (PlayerProfileStore.WritesDisabled)
        {
            return;
        }

        if (_onboardingGuide.CompletedMask != _onboardingLastSavedMask || _onboardingGuide.Done != _onboardingLastSavedDone)
        {
            _onboardingLastSavedMask = _onboardingGuide.CompletedMask;
            _onboardingLastSavedDone = _onboardingGuide.Done;
            PlayerProfileStore.SaveOnboarding(_onboardingGuide.CompletedMask, _onboardingGuide.Done);
        }
    }

    private double _onboardingLastDismissGameSeconds = -1;

    private bool IsPointerOverOnboardingChip(Vector2 screenPoint) =>
        _onboardingHud is not null &&
        _onboardingHud.Visible &&
        new Rect2(_onboardingHud.GlobalPosition, _onboardingHud.Size).HasPoint(screenPoint);

    private void OnOnboardingDismissStepRequested()
    {
        _onboardingGuide.DismissCurrentStep(_sim?.Tick ?? -1);
        _onboardingLastDismissGameSeconds = _sim?.ElapsedSeconds ?? -1;
        _onboardingHud.HideTip();
        PersistOnboardingProgress();
        ClearOnboardingHighlights();
    }

    private void OnOnboardingSkipAllRequested()
    {
        _onboardingGuide.SkipAll();
        _onboardingHud.CancelShopStep();
        _onboardingHud.HideTip();
        PersistOnboardingProgress();
        ClearOnboardingHighlights();
    }

    private void ClearOnboardingHighlights()
    {
        if (_guideCardOutline is not null)
        {
            _guideCardOutline.Visible = false;
        }

        if (_view is not null)
        {
            _view.GuideHighlightBridgeBadge = false;
        }
    }

    private void UpdateOnboardingHud()
    {
        if (_onboardingHud is null)
        {
            return;
        }

        var baseInBattle = _screen == AppScreen.Battle &&
            _battleLayer.Visible &&
            _sim is not null &&
            _sim.Outcome == BattleOutcome.Ongoing &&
            !_paused &&
            !_itemShopOpen &&
            !_resultPanel.Visible &&
            !_helpPanel.Visible &&
            !_encyclopediaPanel.Visible &&
            !_settingsPanel.Visible &&
            !_blessingPanel.Visible;
        var inBattle = BastionDuel.Core.Ui.HudOverlayPolicy.ShouldShowOnboarding(
            baseInBattle, IsAnyModalOverlayOpen());

        if (!inBattle)
        {
            _onboardingHud.HideForOverlay();
            _guideCardOutline.Visible = false;
            if (_view is not null)
            {
                _view.GuideHighlightBridgeBadge = false;
            }
            return;
        }

        var sim = _sim!;
        var frame = new GuideFrameContext(
            OnboardingGuideState.IsMainBaseAlertActive(sim, _audioLastCastleAlertSeconds),
            _cardDragActive || _leftHeldOnMap || _mapInputMode != MapInputMode.None || _minimapDragging || _cameraPanDragging,
            SuppressedByOverlay: IsAnyModalOverlayOpen());
        var tip = _onboardingGuide.Evaluate(sim, frame, HotkeyLabelForAction);
        PersistOnboardingProgress();

        if (tip is null)
        {
            _onboardingHud.HideTip();
            _guideCardOutline.Visible = false;
            _view.GuideHighlightBridgeBadge = false;
            // 87.7 I5: 引导本体结束后补一条「打开商店」步（一次一条、不夺鼠标、可跳过；跳过全部后不再出现）。
            if (_sim is not null && _sim.IsProduction && _itemShopButton is not null &&
                BastionDuel.Core.Ui.HudOverlayPolicy.ShouldPresentShopTip(
                    _onboardingGuide.SkippedAll, _onboardingHud.IsShopStepDone) &&
                BastionDuel.Core.Ui.HudOverlayPolicy.IsOutsideOnboardingCooldown(
                    _sim.ElapsedSeconds, _onboardingLastDismissGameSeconds))
            {
                Rect2? avoidShop = _hoverHud.Visible ? _hoverHud.GetGlobalRect().Grow(12f) : null;
                _onboardingHud.PresentShopTip(
                    _itemShopButton.GetGlobalRect(),
                    avoidShop,
                    154f,
                    Math.Max(320f, EffectiveBottomPanelTopPx() - 8f));
            }

            return;
        }

        _view.GuideHighlightBridgeBadge = tip.HighlightBridgeBadge;

        Rect2? highlightCard = null;
        if (tip.HighlightActionIndex is int hi && hi >= 0 && hi < _actionButtons.Length)
        {
            highlightCard = _actionButtons[hi].GetGlobalRect();
        }

        if (highlightCard is Rect2 crOutline &&
            (tip.AnchorKind == OnboardingAnchorKind.Card || tip.Step == OnboardingStep.AirCounter))
        {
            var outlineRect = crOutline.Grow(3f);
            _guideCardOutline.Position = outlineRect.Position;
            _guideCardOutline.Size = outlineRect.Size;
            _guideCardOutline.Visible = true;
        }
        else
        {
            _guideCardOutline.Visible = false;
        }

        Rect2 anchor;
        switch (tip.AnchorKind)
        {
            case OnboardingAnchorKind.Card when highlightCard is Rect2 cr:
                anchor = cr;
                break;
            case OnboardingAnchorKind.WorldBuilding when tip.TargetSlotIndex is int slot &&
                slot >= 0 && slot < sim.Player.Slots.Count && sim.Player.Slots[slot] is { } b:
            {
                var placement = sim.Data.Slice.BuildingPlacement;
                anchor = UiLayout.WorldRect(
                    b.CenterX - placement.Width * 0.5,
                    b.CenterY - placement.Height * 0.5,
                    placement.Width,
                    placement.Height);
                break;
            }
            case OnboardingAnchorKind.TopBridgeBadge:
                anchor = new Rect2(UiLayout.TopMidfieldRect.GetCenter().X - 2f, 152f, 4f, 0f);
                break;
            case OnboardingAnchorKind.WorldUnit when tip.TargetUnitInstanceId is long targetUid:
            {
                var target = sim.Units.FirstOrDefault(u => u.InstanceId == targetUid && u.IsAlive);
                if (target is null)
                {
                    anchor = new Rect2(960f, 190f, 0f, 0f);
                }
                else
                {
                    var pos = _view.GetRenderedUnitScreenCenter(sim, target);
                    anchor = new Rect2(pos.X - 18f, pos.Y - 30f, 36f, 60f);
                }
                break;
            }
            default:
                anchor = new Rect2(960f, 190f, 0f, 0f);
                break;
        }

        Rect2? avoid = _hoverHud.Visible ? _hoverHud.GetGlobalRect().Grow(12f) : null;
        var bottomSafe = Math.Max(320f, EffectiveBottomPanelTopPx() - 8f);
        _onboardingHud.PresentTip(
            $"新手提示 · 第 {tip.StepNumber}/5 步",
            tip.Text,
            anchor,
            avoid,
            minTopY: 154f,
            maxBottomY: bottomSafe);
    }

    private HoverHudContent BuildLaneBadgeHoverContent()
    {
        var snap = LaneStatusViewLogic.Create(_sim);
        var accent = snap.Owner switch
        {
            FactionId.Player => UiPalette.Blue,
            FactionId.Enemy => UiPalette.Red,
            _ => UiPalette.Accent,
        };
        var intervalSec = (_sim.IncomeIntervalTicks * SimConstants.SecondsPerTick).ToString("0.##");
        var rows = new List<HudRow>
        {
            new("当前归属", snap.StatusPhrase, accent),
            new("下次发钱", $"{_sim.TimeUntilNextIncomeSeconds:0.0} 秒后（每 {intervalSec} 秒结算，只加金币不加木材）"),
            new("本局累计", $"中场额外金币 {snap.TotalLaneBonusGold} 金"),
        };
        var sections = new List<HudSection>
        {
            new("本次结算与预计", snap.LastSettlementLine),
            new(
                "判定规则",
                $"判定区 {_sim.LaneClaimLeft:0}–{_sim.LaneClaimRight:0}（界碑位置）。仅存活地面兵计入；空军不能夺点；双方都有或都无地面兵时保留原主。每周期先按原归属发钱，再更新归属，同 tick 易主从下次结算生效。"),
        };
        return new HoverHudContent(
            "中场古桥与周期收益",
            snap.StatusPhrase,
            "桥",
            accent,
            rows,
            sections,
            "争夺图标只依据可见地面兵 · 归属以核心结算为准",
            Width: 470f);
    }

    /// <summary>Heavier units sound heavier: pitch drops with max HP.</summary>
    private float UnitSizePitch(string unitId)
    {
        if (_sim is null || !_sim.Data.Units.TryGetValue(unitId, out var definition))
        {
            return 1f;
        }

        return definition.MaxHp switch
        {
            >= 1400 => 0.84f,
            >= 1000 => 0.90f,
            >= 600 => 0.96f,
            >= 400 => 1.0f,
            _ => 1.06f,
        };
    }

    private void PumpBattleAudio()
    {
        if (_sim is null || _audio is null)
        {
            return;
        }

        _audio.SetAudioViewport(
            UiLayout.CameraCenterWorldX,
            UiLayout.WorldScaleX,
            UiLayout.Width,
            UiLayout.MinOverviewZoom,
            UiLayout.MaxCameraZoom);

        if (_sim.Outcome != BattleOutcome.Ongoing)
        {
            if (!_audioOutcomeSfxPlayed)
            {
                _audioOutcomeSfxPlayed = true;
                _audioBgmStage = BgmState.None;
                _audio.SetBgmState(BgmState.None);
                GD.Print($"[BastionDuel] bgm switch: logical=None track=None reason=outcome_{_sim.Outcome} t={_sim.ElapsedSeconds:0.0}");
                _audio.PlaySfx(_sim.Outcome == BattleOutcome.PlayerWin ? SoundCue.Victory : SoundCue.Defeat, cooldownGroup: "outcome_stinger");
            }

            return;
        }

        if (!_audio.IsSuppressed)
        {
            // Track recent attack activity (game clock, respects speed/pause); only new EventIds count.
            foreach (var fx in _sim.RecentAttackFx)
            {
                if (fx.EventId > _audioBgmLastAttackFxId)
                {
                    _audioBgmLastAttackFxId = fx.EventId;
                    _audioLastAttackActivityGameSeconds = _sim.ElapsedSeconds;
                }
            }

            var logical = ToLogicBgmStage(_audioBgmStage);
            var decision = BattleBgmLogic.EvaluateStage(new BgmStageInput(
                logical,
                _sim.ElapsedSeconds,
                _sim.ElapsedSeconds - _audioLastBgmSwitchGameSeconds,
                _audioBgmLastAttackFxId > 0 ? _audioLastAttackActivityGameSeconds : null,
                _sim.Units.Count,
                _sim.Player.CastleHp / Math.Max(1.0, _sim.Player.CastleMaxHp),
                _sim.Enemy.CastleHp / Math.Max(1.0, _sim.Enemy.CastleMaxHp),
                _sim.IsEndgameAccelerationActive,
                _audioFirstBattleFallbackConsumed));

            _audioFirstBattleFallbackConsumed = decision.NextFirstBattleFallbackConsumed;
            if (decision.TargetStage != logical)
            {
                if (decision.TargetStage == BgmLogicStage.Endgame)
                {
                    _audio.PlaySfx(SoundCue.EndgameHorn, cooldownGroup: "endgame_horn");
                }

                if (decision.TargetStage is BgmLogicStage.March or BgmLogicStage.Battle or BgmLogicStage.Endgame)
                {
                    _audioLastBgmSwitchGameSeconds = _sim.ElapsedSeconds;
                }

                ApplyLogicalBgmStage(decision.TargetStage, decision.Reason);
            }
        }

        // Only chime on meaningful gold jumps (periodic income payout / refunds / big bounties),
        // not on every tiny creep kill coin.
        if (_audioPrevGold >= 0 && _sim.Player.Gold - _audioPrevGold >= 25)
        {
            _audio.PlaySfx(SoundCue.GoldPayout);
        }

        _audioPrevGold = _sim.Player.Gold;

        // Castle HP alert policy spacing (manifest cooldownMs is now 3500 physical anti-reentry only):
        // normal chip damage every 12 s; crossing >=5% cumulative HP drop allowed after 4.5 s (78's 4 s branch now works).
        if (_audioPrevCastleHp >= 0.0 && _sim.Player.CastleHp < _audioPrevCastleHp - 1.0)
        {
            var elapsedSinceAlert = _sim.ElapsedSeconds - _audioLastCastleAlertSeconds;
            var dropSinceAlert = _audioLastAlertCastleHp - _sim.Player.CastleHp;
            var majorDrop = dropSinceAlert >= _sim.Player.CastleMaxHp * 0.05;
            if (elapsedSinceAlert >= 12.0 || (majorDrop && elapsedSinceAlert >= 4.5))
            {
                _audio.PlaySfx(SoundCue.CastleAlert, cooldownGroup: "castle_hp_alert");
                _audioLastCastleAlertSeconds = _sim.ElapsedSeconds;
                _audioLastAlertCastleHp = _sim.Player.CastleHp;
            }
        }

        _audioPrevCastleHp = _sim.Player.CastleHp;

        foreach (var fx in _sim.RecentAttackFx)
        {
            if (fx.EventId <= _audioLastAttackFxId)
            {
                continue;
            }

            _audioLastAttackFxId = fx.EventId;
            _audioAttackFxCache[fx.EventId] = fx;
            var sizePitch = UnitSizePitch(fx.UnitId);
            switch (fx.Profile.Kind)
            {
                case AttackFxKind.MeleeSlash:
                    // Melee hit sound is emitted ONLY from UnitHitFxEvent at ImpactTick (never at launch).
                    break;
                case AttackFxKind.MortarShell:
                case AttackFxKind.Rocket:
                    // Deep launch thump now; explosion is driven by UnitHitFxEvent.ImpactTick (not fixed timers).
                    _audio.PlaySfxWorld(SoundCue.RangedShot, fx.FromX, 0.72f * sizePitch);
                    break;
                case AttackFxKind.Fireball:
                case AttackFxKind.FrostBolt:
                case AttackFxKind.ShadowOrb:
                case AttackFxKind.EnergyBeam:
                    // Launch whoosh only; impact Explosion is emitted on ImpactTick via magic_impact group.
                    _audio.PlaySfxWorld(SoundCue.MagicShot, fx.FromX, sizePitch, cooldownGroup: "magic_launch");
                    break;
                default:
                    _audio.PlaySfxWorld(SoundCue.RangedShot, fx.FromX, sizePitch);
                    break;
            }
        }

        // Catch late attack fx entering cache even when older than cursor (e.g. bounces spawning with lower id ordering).
        foreach (var fx in _sim.RecentAttackFx)
        {
            _audioAttackFxCache.TryAdd(fx.EventId, fx);
        }


        // Tech completion chime only for player tech level gains (non-positional PlaySfx: tech campus has no slot X/Y,
        // SFX_Alert bus is centered for maximum intelligibility, independent cooldownGroup "tech_done").
        foreach (var techEv in _sim.RecentTechCompletedEvents)
        {
            if (techEv.EventId <= _audioLastTechCompletedEventId)
            {
                continue;
            }

            _audioLastTechCompletedEventId = techEv.EventId;
            if (techEv.Owner == FactionId.Player)
            {
                _audio.PlaySfx(SoundCue.TechComplete, cooldownGroup: "tech_done", customCooldownMs: 2000.0);
            }
        }

        // New construction completion chime: player-owned brand-new buildings inside viewport, throttled >= 1.5 s.
        foreach (var bEv in _sim.RecentBuildingCompletedEvents)
        {
            if (bEv.EventId <= _audioLastBuildingCompletedEventId)
            {
                continue;
            }

            _audioLastBuildingCompletedEventId = bEv.EventId;
            var halfVisible = UiLayout.Width / (2.0 * Math.Max(0.05, UiLayout.WorldScaleX));
            if (bEv.Owner == FactionId.Player &&
                bEv.IsNewConstruction &&
                Math.Abs(bEv.CenterX - UiLayout.CameraCenterWorldX) <= halfVisible &&
                _sim.ElapsedSeconds - _audioLastBuildDoneSoundGameSeconds >= 1.5)
            {
                _audioLastBuildDoneSoundGameSeconds = _sim.ElapsedSeconds;
                _audio.PlaySfxWorld(SoundCue.Build, bEv.CenterX, pitchScale: 1.25f, cooldownGroup: "build_done", customCooldownMs: 1500.0, gainMultiplier: 0.6f);
            }
        }

        foreach (var afx in _sim.RecentAbilityFx)
        {
            if (afx.EventId <= _audioLastAbilityFxId)
            {
                continue;
            }

            _audioLastAbilityFxId = afx.EventId;
            if (afx.Kind is AbilityFxKind.CleaveArc or AbilityFxKind.PulverizeWave)
            {
                // Covered by primary weapon impact audio — do not double-trigger MeleeHit or SpellCast.
                continue;
            }

            if (afx.Kind is AbilityFxKind.SunStrike or AbilityFxKind.DeathExplosion or AbilityFxKind.MechGrenadeBlast or AbilityFxKind.MagicBurst)
            {
                _audio.PlaySfxWorld(SoundCue.Explosion, afx.ToX, 1f, highImportance: true);
                continue;
            }

            if (afx.Kind is AbilityFxKind.AntiAirRocket or AbilityFxKind.GuardTowerBolt)
            {
                _audio.PlaySfxWorld(SoundCue.RangedShot, afx.ToX, 1f, highImportance: false);
                continue;
            }

            if (afx.Kind is AbilityFxKind.ChainLightning or AbilityFxKind.NorthMushroomZap or AbilityFxKind.NorthFrostArrow or AbilityFxKind.LineSpillBeam or AbilityFxKind.BreathCone)
            {
                _audio.PlaySfxWorld(SoundCue.MagicShot, afx.ToX, 1f, highImportance: true);
                continue;
            }

            if (afx.Kind is AbilityFxKind.Resurrect or AbilityFxKind.GraceRevive)
            {
                _audio.PlaySfxWorld(SoundCue.TechComplete, afx.ToX, 1.1f, highImportance: true, cooldownGroup: "revive");
                continue;
            }

            var (group, pitch, cdMs) = ResolveSpellAudioBucket(afx.Kind);
            _audio.PlaySfxWorld(SoundCue.SpellCast, afx.ToX, pitch, highImportance: false, cooldownGroup: group, customCooldownMs: cdMs);
        }

        foreach (var popup in _sim.RecentCombatPopups)
        {
            if (popup.EventId <= _audioLastPopupId)
            {
                continue;
            }

            _audioLastPopupId = popup.EventId;
            switch (popup.Kind)
            {
                // Crit/Backstab/Bash accents are played from UnitHitFxEvent flags (no popup cooldown self-eating).
                case CombatPopupKind.ShieldBreak:
                    // Dedicated crystal-shield shatter cue (83.2), distinct from warm shield-absorb thud.
                    _audio.PlaySfxWorld(SoundCue.ShieldBreakHit, popup.X, 1.0f, cooldownGroup: "shield_break", customCooldownMs: 180f, gainMultiplier: 1.0f);
                    break;
            }
        }

        foreach (var strike in _sim.TacticalStrikes)
        {
            if (strike.Owner == FactionId.Enemy && strike.StrikeId > _lastNotifiedEnemyStrikeId)
            {
                _lastNotifiedEnemyStrikeId = strike.StrikeId;
                _audio.PlaySfx(SoundCue.CastleAlert, pitchScale: 0.86f, cooldownGroup: "enemy_strike_warning", customCooldownMs: 12000.0);
                SetStatus("警告：敌方已释放战术打击！", isError: true, playFeedback: false);
            }
        }
    }

    private void PumpUnitHitAudioSynced()
    {
        if (_sim is null || _audio is null)
        {
            return;
        }

        // Prune attack FX cache entries older than 120 ticks (reuse buffer, no per-frame List alloc).
        if (_audioAttackFxCache.Count > 0)
        {
            _audioAttackFxCleanupKeys.Clear();
            foreach (var kv in _audioAttackFxCache)
            {
                if (_sim.Tick - kv.Value.Tick > 120)
                {
                    _audioAttackFxCleanupKeys.Add(kv.Key);
                }
            }

            foreach (var key in _audioAttackFxCleanupKeys)
            {
                _audioAttackFxCache.Remove(key);
                _audioImpactedAttackFxIds.Remove(key);
            }
        }

        // Enqueue newly seen hit events by monotonic EventId cursor.
        foreach (var ev in _sim.RecentUnitHitFx)
        {
            if (ev.EventId > _audioLastEnqueuedHitFxId)
            {
                _audioLastEnqueuedHitFxId = ev.EventId;
                _audioPendingHitQueue.Add(ev);
            }
        }

        var sharedClock = _view is not null ? _view.ContinuousPresentationTick : _sim.Tick;
        ImpactMaterialLogic.DrainDueEvents(_audioPendingHitQueue, _audioDueHitBuffer, e => e.ImpactTick, sharedClock);
        foreach (var ev in _audioDueHitBuffer)
        {
            PlayHitImpactAudio(ev);
        }
    }

    private void PlayHitImpactAudio(UnitHitFxEvent ev)
    {
        // Single-source material & shield routing (83.2). Evaded / DoT are muted inside ResolveImpactAudio.
        _audioAttackFxCache.TryGetValue(ev.AttackFxEventId, out var atkFx);
        var profile = atkFx?.Profile;
        var isMelee = profile is not null && (profile.IsMelee || profile.Kind == AttackFxKind.MeleeSlash);
        var isBullet = profile?.Kind == AttackFxKind.RifleShot;

        if (ev.AttackFxEventId > 0 &&
            ev.Category == UnitHitCategory.Splash &&
            _audioImpactedAttackFxIds.Contains(ev.AttackFxEventId))
        {
            // Primary target of this projectile already produced its impact sound (no duplicate body per splash).
            return;
        }

        var decision = ImpactMaterialLogic.ResolveImpactAudio(ev, profile, isMelee, isBullet);
        if (decision.Kind is ImpactAudioKind.None)
        {
            return;
        }

        if (ev.AttackFxEventId > 0 && decision.Kind is not (ImpactAudioKind.LegacyFallback or ImpactAudioKind.LegacySpellHit))
        {
            _audioImpactedAttackFxIds.Add(ev.AttackFxEventId);
        }

        var sizePitch = atkFx is not null ? UnitSizePitch(atkFx.UnitId) : 1.0f;
        switch (decision.Kind)
        {
            case ImpactAudioKind.MeleeArmor:
                _audio!.PlaySfxWorld(SoundCue.MeleeArmorHit, ev.TargetX, sizePitch * decision.PitchScale, highImportance: decision.HighImportance, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                PlayMeleeAccentLayers(ev);
                return;
            case ImpactAudioKind.MeleeSoft:
                _audio!.PlaySfxWorld(SoundCue.MeleeSoftHit, ev.TargetX, sizePitch * decision.PitchScale, highImportance: decision.HighImportance, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                PlayMeleeAccentLayers(ev);
                return;
            case ImpactAudioKind.ArrowSoft:
                _audio!.PlaySfxWorld(SoundCue.ArrowSoftHit, ev.TargetX, decision.PitchScale, highImportance: false, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.BulletChassis:
                _audio!.PlaySfxWorld(SoundCue.BulletChassisHit, ev.TargetX, decision.PitchScale, highImportance: false, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.ShellStone:
                _audio!.PlaySfxWorld(SoundCue.ShellStoneHit, ev.TargetX, decision.PitchScale, highImportance: decision.HighImportance, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.ShieldAbsorb:
                _audio!.PlaySfxWorld(SoundCue.ShieldAbsorbHit, ev.TargetX, decision.PitchScale, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.LegacyMagicImpact:
                _audio!.PlaySfxWorld(SoundCue.Explosion, ev.TargetX, decision.PitchScale, highImportance: false, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.LegacyReflect:
                _audio!.PlaySfxWorld(SoundCue.MagicShot, ev.TargetX, decision.PitchScale, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            case ImpactAudioKind.LegacySpellHit:
                _audio!.PlaySfxWorld(SoundCue.MagicShot, ev.TargetX, decision.PitchScale, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
            default:
                // Cache-miss fallback: quiet generic physical tap so hits never feel silent.
                _audio!.PlaySfxWorld(SoundCue.MeleeHit, ev.TargetX, decision.PitchScale, cooldownGroup: decision.CooldownGroup, customCooldownMs: decision.CooldownMs, gainMultiplier: decision.GainMultiplier);
                return;
        }
    }

    private void PlayMeleeAccentLayers(UnitHitFxEvent ev)
    {
        // Heavy accents complement (never repeat) the primary material blow: crit glint accent, bash low-frequency weight.
        if (ev.IsCrit || ev.IsBackstab)
        {
            _audio!.PlaySfxWorld(SoundCue.MagicShot, ev.TargetX, 1.45f, cooldownGroup: "crit", customCooldownMs: 140.0, gainMultiplier: 0.5f);
        }

        if (ev.IsBash)
        {
            _audio!.PlaySfxWorld(SoundCue.MeleeHit, ev.TargetX, 0.78f, cooldownGroup: "bash", customCooldownMs: 160.0, gainMultiplier: 0.9f);
        }
    }

    private static (string Group, float Pitch, double CooldownMs) ResolveSpellAudioBucket(AbilityFxKind kind) => kind switch
    {
        // 1. Heal / buff / shield warm harmonic group (pitch 1.1-1.25).
        AbilityFxKind.InnerFire or AbilityFxKind.AutoHeal or AbilityFxKind.HealWard or AbilityFxKind.Berserk or
        AbilityFxKind.FrostArmor or AbilityFxKind.HealingWave or AbilityFxKind.PhoenixMark or AbilityFxKind.PhaseShift or
        AbilityFxKind.NagaManaShield or AbilityFxKind.NagaCarapaceOrb or AbilityFxKind.MechShieldApply or
        AbilityFxKind.NagaPurge => ("spell_heal", 1.15f, 320.0),
        // 2. Frost / control / shatter cold group (pitch 1.2).
        AbilityFxKind.Grounding or AbilityFxKind.FrostNova or AbilityFxKind.FrostFreeze or AbilityFxKind.Sleep or
        AbilityFxKind.MechShieldBreak or AbilityFxKind.Beam => ("spell_frost", 1.2f, 320.0),
        // 3. Heavy strike / warcry / seismic impact group (pitch ~0.85).
        AbilityFxKind.Stomp or AbilityFxKind.Howl or AbilityFxKind.ChaosRoar or AbilityFxKind.UndeadRaise or
        AbilityFxKind.NagaPyramid or AbilityFxKind.NagaTidalWave or AbilityFxKind.FallenImpale => ("spell_war", 0.85f, 380.0),
        // 4. Morph / hex / curse / mana-burn eerie group (pitch 0.8-0.95).
        AbilityFxKind.VoodooHex or AbilityFxKind.HexWard or AbilityFxKind.Sheep or AbilityFxKind.FaerieFire or
        AbilityFxKind.ManaBurn or AbilityFxKind.NagaCharm or AbilityFxKind.ChaosSpell or AbilityFxKind.UndeadSpell or
        AbilityFxKind.UndeadRot or AbilityFxKind.FallenCorruption or AbilityFxKind.FallenIncinerate => ("spell_hex", 0.88f, 360.0),
        // 5. Summon spatial whoosh group.
        AbilityFxKind.NagaSummon or AbilityFxKind.ChaosSummon => ("spell_summon", 1.05f, 420.0),
        _ => ("spell_arcane", 1.0f, 350.0),
    };

    private void UpdateButtons()
    {
        if (_cameraChipButton is not null)
        {
            _cameraChipButton.Text = UiLayout.IsOverviewCamera ? "战术 V" : "全景 V";
        }

        if (_strikeButton is not null && _sim is not null)
        {
            var strikeCharges = _sim.Player.TacticalStrikeCharges;
            var strikeUnlockRemaining = _sim.GetTacticalStrikeUnlockRemainingSeconds();
            _strikeButton.Text = MechanismTextLogic.TacticalStrikeButtonText(
                _sim.IsProduction,
                strikeCharges,
                strikeUnlockRemaining);
            _strikeButton.TooltipText = MechanismTextLogic.TacticalStrikeTooltip(strikeCharges);
            if (!_sim.IsProduction || strikeCharges <= 0 || strikeUnlockRemaining > 0.05)
            {
                _strikeButton.Disabled = true;
            }
            else
            {
                _strikeButton.Disabled = _paused || _sim.Outcome != BattleOutcome.Ongoing;
            }
        }

        if (_sim is null || _actionButtons.Length == 0)
        {
            return;
        }

        var actions = _sim.GetPlayerActions();
        var locked = _paused || _sim.Outcome != BattleOutcome.Ongoing;
        var signature = AdviceSignature(_sim);
        if (_sim.IsProduction)
        {
            _advice = null;
            _adviceHotkey = 0;
            _adviceCacheValid = false;
        }
        else if (!_adviceCacheValid || signature != _adviceSignature)
        {
            _advice = _sim.Outcome == BattleOutcome.Ongoing ? PlayerAdvisor.Recommend(_sim) : null;
            _adviceHotkey = 0;
            if (_advice?.BuildingId is string adviceBuildingId)
            {
                _adviceHotkey = HotkeyNumberForAction(ActionIndexForBuildingId(adviceBuildingId));
            }

            _adviceSignature = signature;
            _adviceCacheValid = true;
        }

        _view.Advice = _advice;
        _view.AdviceHotkey = _adviceHotkey;
        _view.PendingPlacementName = _mapInputMode == MapInputMode.PlaceNew &&
                                     _pendingBuildingId is not null
            ? _gameData.GetBuilding(_pendingBuildingId).Name
            : null;
        _view.PendingUpgradeName = _mapInputMode == MapInputMode.PickUpgradeSource &&
                                   _pendingBuildingId is not null
            ? _gameData.GetBuilding(_pendingBuildingId).Name
            : null;
        _view.UpgradeDragActive = _cardDragActive && _mapInputMode == MapInputMode.PickUpgradeSource;
        _view.PlacementDragActive = _cardDragActive && _mapInputMode == MapInputMode.PlaceNew;
        _view.PendingScrollName = _mapInputMode == MapInputMode.PickScrollTarget
            ? TargetItemName
            : null;

        for (var index = 0; index < _actionButtons.Length && index < actions.Count; index++)
        {
            var action = actions[index];
            var button = _actionButtons[index];
            var disabled = !action.Enabled || locked;
            button.Disabled = disabled;
            var recommended = _advice?.BuildingId == action.BuildingId;
            var pending = _mapInputMode != MapInputMode.None && _pendingBuildingId == action.BuildingId;
            var tone = locked
                ? UiKit.ActionButtonTone.Standard
                : pending
                    ? UiKit.ActionButtonTone.Pending
                    : recommended
                        ? action.Enabled
                            ? UiKit.ActionButtonTone.RecommendedReady
                            : UiKit.ActionButtonTone.RecommendedWaiting
                        : UiKit.ActionButtonTone.Standard;
            if (_actionButtonTones[index] != tone)
            {
                UiKit.ApplyActionButtonStyle(
                    button,
                    _sim.IsProduction ? UiLayout.ProductionActionButtonFontSize : UiLayout.ActionButtonFontSize,
                    tone,
                    _sim.IsProduction
                        ? UiLayout.ProductionActionFamily(action.BuildingId)
                        : UiKit.ActionFamily.Default);
                _actionButtonTones[index] = tone;
            }

            if (_sim.IsProduction && _cardFaces.Length == _actionButtons.Length && _cardFaces[index] is { } cardFace)
            {
                cardFace.SetVisualState(
                    disabled,
                    tone,
                    action.GoldCost,
                    action.LumberCost,
                    lacksResource: action.GoldCost > _sim.Player.Gold || action.LumberCost > _sim.Player.Lumber);
                // Static card portrait (plan 2 anti-jitter): card thumbnails no
                // longer run on a global clock so the shop HUD stays readable.
                cardFace.SetUnitAnimFrame(0);
                button.TooltipText = string.Empty;
            }
            else if (_sim.IsProduction && _actionCells[index] is { } cell)
            {
                cell.SetDimmed(disabled);
                button.TooltipText = string.Empty;
            }
            else
            {
                var hotkey = _sim.IsProduction ? HotkeyLabelForAction(index) : HotkeyNumberForAction(index).ToString();
                var recommendationPrefix = recommended ? "指挥台推荐：" : string.Empty;
                button.TooltipText = locked
                    ? _paused
                        ? "已暂停：继续后才能建造或升级"
                        : "对局已结束：请再来一局或返回主菜单"
                    : action.Enabled
                        ? $"{recommendationPrefix}点击或按 {hotkey}：{(action.IsUpgrade ? "升级" : "建造")} {action.Name}"
                        : recommendationPrefix + action.Reason;
            }
        }

        if (_autoSpawnButton is not null)
        {
            var selected = _selectedSlot is int slot && slot >= 0 && slot < _sim.Player.Slots.Count
                ? _sim.Player.Slots[slot]
                : null;
            var canToggleSingle = !locked && selected is { IsUnderConstruction: false } &&
                                  selected.Definition.SpawnUnitId is not null;
            var canToggleAll = !locked && !canToggleSingle && _sim.HasAnyPlayerSpawner();
            var canToggle = canToggleSingle || canToggleAll;
            _autoSpawnButton.Disabled = !canToggle;
            UpdateToolCell(
                _autoSpawnButton,
                "自动出兵",
                canToggleSingle
                    ? ZhHans.Simplify($"{selected!.Definition.Name} · {(selected.IsAutoSpawnEnabled ? "开" : "关")}")
                    : canToggleAll
                        ? (_sim.HasAnyPlayerAutoSpawnEnabled() ? "全军开 · 按G" : "全军停 · 按G")
                        : "先选产兵建筑",
                !canToggle);
        }

        if (_buyFoodButton is not null)
        {
            var canBuy = !locked && _sim.CanPlayerBuyFoodIncrease(out _);
            _buyFoodButton.Disabled = !canBuy;
            UpdateToolCell(
                _buyFoodButton,
                "食物补给",
                MechanismTextLogic.FoodToolSubtitle(_sim.Player.FoodUsed, _sim.Player.FoodCap, BattleSimulation.FoodPurchaseCost),
                !canBuy);
        }

        if (_techButton is not null)
        {
            bool techDisabled;
            string techSubtitle;
            if (!_sim.IsTechModeEnabled)
            {
                techDisabled = true;
                techSubtitle = "全兵种免研究";
            }
            else if (_sim.Player.TechStructure is { IsBusy: true } structure)
            {
                techDisabled = true;
                techSubtitle = ZhHans.Simplify(
                    $"研究中 {structure.RemainingTicks * SimConstants.SecondsPerTick:0.0}s");
            }
            else
            {
                var next = _sim.GetNextTechUpgrade(_sim.Player);
                var (effGold, effLumber) = next is not null ? _sim.GetEffectiveTechCost(_sim.Player, next) : (0, 0);
                var canTech = !locked && next is not null &&
                              _sim.Player.Gold >= effGold && _sim.Player.Lumber >= effLumber;
                techDisabled = !canTech;
                techSubtitle = next is null
                    ? "3/3 已完成"
                    : ZhHans.Simplify($"{_sim.Player.TechLevel}/3 · {effGold}金{effLumber}木");
            }

            _techButton.Disabled = techDisabled;
            UpdateToolCell(_techButton, "科技研究", techSubtitle, techDisabled);
        }

        if (_buyWoodButton is not null)
        {
            var canBuyWood = !locked && _sim.IsProduction &&
                             ((_sim.Player.Gold > 1000 && _sim.Player.Lumber < 550) ||
                              (_sim.Player.Gold > 2000 && _sim.Player.Lumber < 1500));
            _buyWoodButton.Disabled = !canBuyWood;
            var woodTier1 = _sim.Player.Gold > 1000 && _sim.Player.Lumber < 550;
            var woodTier2 = _sim.Player.Gold > 2000 && _sim.Player.Lumber < 1500;
            var woodSubtitle = MechanismTextLogic.WoodPurchaseSubtitle(woodTier1, woodTier2);
            UpdateToolCell(_buyWoodButton, "金币购木", woodSubtitle, !canBuyWood);
        }

        var hasHostileUnit = _sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy);
        UpdateOrbButton(_lightningButton, useJade: false, hasHostileUnit, locked);
        UpdateOrbButton(_jadeButton, useJade: true, hasHostileUnit, locked);

        UpdatePassiveItemButton(_drumButton, "I003", BattleSimulation.AttackDrumGoldCost,
            "全图友军攻击伤害+33%，同名不可叠加；购买后永久生效。", locked);
        UpdatePassiveItemButton(_itemHornButton, "I00A", BattleSimulation.ItemSpeedHornGoldCost,
            "全图友军移速+15%、攻速+30%，同名不可叠加；购买后永久生效。", locked);
        UpdatePassiveItemButton(_manaRuneButton, "I00E", BattleSimulation.ManaRuneGoldCost,
            "仅号角回蓝速度+12%（唯一回蓝建筑），同名不可叠加；购买后永久生效。", locked);
        UpdatePassiveItemButton(_bloodMoonButton, "I00G", BattleSimulation.BloodMoonGoldCost,
            "所有敌方单位护甲-5，同名不可叠加；购买后永久生效。", locked);
        UpdateTimedAttackButton(_doubleButton, "I008", locked);
        UpdateTimedAttackButton(_quadButton, "I007", locked);
        if (_repairButton is not null)
        {
            var stacks = _sim.Player.RepairSongStacks;
            _repairButton.Disabled = locked || _sim.Player.Gold < BattleSimulation.RepairSongGoldCost;
            _repairButton.Text = stacks > 0
                ? $"修理之歌 {stacks}层\n再购500金·+3.5HP/s"
                : "修理之歌 500金\n建筑+3.5HP/s·可叠";
            _repairButton.TooltipText = "在己方半场选点，700 范围内建筑每秒回复 3.5 HP，可叠加。";
        }
        if (_itemShopButton is not null)
        {
            _itemShopButton.Disabled = locked;
            UpdateToolCell(_itemShopButton, "道具商店", ShopSubtitle(_sim), locked);
        }
        if (_itemShopPanel.Visible && _sim is not null)
        {
            _itemShopPanel.UpdateView(_sim);
        }

        _restartButton.Disabled = locked;
        if (_toolCells.ContainsKey(_restartButton))
        {
            UpdateToolCell(_restartButton, "重新开始", "R · 再开一局", locked);
        }
        else
        {
            _restartButton.TooltipText = _paused
                ? "已暂停：请使用暂停面板中的按钮"
                : _sim!.Outcome != BattleOutcome.Ongoing
                    ? "对局已结束：请使用结算面板中的按钮"
                    : "再开一局（快捷键 R）";
        }

        UpdateActionPanel();
    }

    private void UpdateToolCell(Button button, string title, string subtitle, bool disabled)
    {
        if (_toolCells.TryGetValue(button, out var cell))
        {
            cell.SetText(title, subtitle);
            cell.SetDimmed(disabled);
        }

        button.TooltipText = string.Empty;
    }

    private void UpdatePassiveItemButton(Button? button, string itemId, int cost, string effectTooltip, bool locked)
    {
        if (button is null)
        {
            return;
        }

        var owned = _sim.Player.HasItemAura(itemId);
        button.Disabled = locked || owned || _sim.Player.Gold < cost;
        if (owned)
        {
            var heading = button.Text.Split('\n')[0];
            button.Text = heading + "\n已启用 · 不可叠加";
        }

        button.TooltipText = owned
            ? effectTooltip + " 已拥有，或四件套合成后由合作力量提供。"
            : effectTooltip + $" 价格{cost}金；只需购买一次。本界面没有六格背包，但四件全部购入会自动消耗并合成合作力量，额外赠送神奇法珠。";
    }

    private void UpdateOrbButton(Button? button, bool useJade, bool hasTarget, bool locked)
    {
        if (button is null)
        {
            return;
        }

        var owned = useJade ? _sim.Player.HasLightningJadeItem : _sim.Player.HasLightningBallItem;
        button.Visible = owned;
        if (!owned)
        {
            button.Disabled = true;
            return;
        }

        var cooldown = useJade
            ? _sim.Player.LightningJadeCooldownTicksRemaining
            : _sim.Player.LightningCooldownTicksRemaining;
        var cooldownSeconds = cooldown * SimConstants.SecondsPerTick;
        var fullName = useJade ? "神奇法珠" : "闪电球";
        button.Disabled = locked || _itemShopOpen || cooldown > 0 || !hasTarget;
        button.Text = MechanismTextLogic.OrbQuickButtonText(fullName, cooldownSeconds, hasTarget);
        button.TooltipText = MechanismTextLogic.OrbQuickButtonTooltip(fullName, cooldownSeconds);
    }

    private void UpdateTimedAttackButton(Button? button, string itemId, bool locked)
    {
        if (button is null)
        {
            return;
        }

        var isDouble = itemId == "I008";
        var cost = isDouble ? BattleSimulation.DoubleAttackGoldCost : BattleSimulation.QuadAttackGoldCost;
        var expires = isDouble ? _sim.Player.DoubleAttackExpiresAtTick : _sim.Player.QuadAttackExpiresAtTick;
        var active = expires > _sim.Tick;
        var remaining = active ? (expires - _sim.Tick) * SimConstants.SecondsPerTick : 0.0;
        button.Disabled = locked || _sim.Player.Gold < cost;
        button.Text = active
            ? $"{(isDouble ? "双倍" : "四倍")}攻击 生效{remaining:0.0}s\n再购{cost}金可延长"
            : $"{(isDouble ? "双倍" : "四倍")}攻击 {cost}金\n29秒·伤害+{(isDouble ? "100" : "300")}%";
        button.TooltipText = (isDouble
            ? "双倍攻击：一次性消耗品，使用后全图友军+100%伤害，实际持续29秒（不是卡面30秒）。"
            : "四倍攻击：一次性消耗品，使用后全图友军+300%伤害，实际持续29秒（不是卡面30秒）。") +
            " 只作用友方地面/空中单位，不作用建筑；同来源重复使用不叠加，只延长生效窗口。战鼓+33%、双倍攻击+100%、四倍攻击+300%按加法合计，再与既有远程增伤乘算。";
    }

    private static int HotkeyNumberForAction(int actionIndex)
    {
        var hotkeyOrder = Array.IndexOf(UiLayout.ActionHotkeyOrder, actionIndex);
        return hotkeyOrder < 0 ? 0 : hotkeyOrder + 1;
    }

    private string HotkeyLabelForAction(int actionIndex)
    {
        var hotkeyOrder = Array.IndexOf(_actionHotkeyOrder, actionIndex);
        return hotkeyOrder < 0 ? "?" : UiLayout.ProductionHotkeyLabel(hotkeyOrder);
    }

    private int ActionIndexForBuildingId(string buildingId)
    {
        for (var index = 0; index < _slice.Buildings.Count; index++)
        {
            if (_slice.Buildings[index] == buildingId)
            {
                return index;
            }
        }

        return -1;
    }

    private static int AdviceSignature(BattleSimulation sim)
    {
        var hash = new HashCode();
        hash.Add(sim.Tick);
        hash.Add(sim.Outcome);
        hash.Add(sim.Player.Gold);
        hash.Add(sim.Player.Lumber);
        foreach (var slot in sim.Player.Slots)
        {
            hash.Add(slot?.Definition.Id);
            hash.Add(slot?.IsUnderConstruction ?? false);
        }

        return hash.ToHashCode();
    }

    private void PlayUiClick() =>
        _audio?.PlaySfx(SoundCue.UiClick, cooldownGroup: "ui_click");

    private void PlayShopBuy() =>
        _audio?.PlaySfx(SoundCue.ShopBuy, cooldownGroup: "shop_buy");

    private void HookPanelUiClickSounds(Node root, params string[] excludeNames)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is Button button)
            {
                var excluded = false;
                foreach (var name in excludeNames)
                {
                    if (button.Name == name)
                    {
                        excluded = true;
                        break;
                    }
                }

                if (!excluded)
                {
                    button.Pressed += PlayUiClick;
                }
            }

            HookPanelUiClickSounds(child, excludeNames);
        }
    }

    private void SetStatus(string message, bool isError, bool playFeedback = true)
    {
        // User-initiated failure feedback: short low-pitched click (<0.15s), 250ms cooldown. Tick/preview paths pass playFeedback:false.
        if (isError && playFeedback)
        {
            _audio?.PlaySfx(SoundCue.UiClick, pitchScale: 0.62f, gainMultiplier: 1.1f, cooldownGroup: "ui_error", customCooldownMs: 250.0);
        }

        _view.StatusText = ZhHans.Simplify(message);
        _view.StatusIsError = isError;
        _view.QueueRedraw();
    }

    private void PrintBootstrap()
    {
        var siegeVsFort = _gameData.GetDamageMultiplier(AttackType.Siege, ArmorType.Fort);
        var probe = string.Create(
            CultureInfo.InvariantCulture,
            $"ticks={SimConstants.TicksPerSecond} siege_fort={siegeVsFort:0.00}");
        GD.Print("[BastionDuel] bootstrap ok | " + probe);
        GD.Print(
            $"[BastionDuel] slice loaded | schema={_slice.Schema} buildings={_slice.Buildings.Count} base_income={_slice.BaseIncomeRate:0.###} castle_hp={_slice.Castle.MaxHp} player_race={_playerRace} enemy_race={_enemyRace}");
    }

    /// <summary>Reads optional --player-race=/--enemy-race= developer arguments.</summary>
    private string? ApplyRaceArguments(string[] args)
    {
        var player = ParseRaceArg(args, "--player-race=") ?? DefaultRaceId;
        var enemy = ParseRaceArg(args, "--enemy-race=") ?? DefaultRaceId;
        if (!_gameData.TryGetRaceSlice(player, out _))
        {
            return $"unknown player race '{player}'";
        }

        if (!_gameData.TryGetRaceSlice(enemy, out _))
        {
            return $"unknown enemy race '{enemy}'";
        }

        _playerRace = player;
        _enemyRace = enemy;
        return null;
    }

    private static string? ParseRaceArg(string[] args, string prefix)
    {
        foreach (var arg in args)
        {
            if (!arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var value = arg[prefix.Length..].Trim();
            if (value.Length == 0)
            {
                return null;
            }

            return value.ToLowerInvariant() switch
            {
                "human" or "h" or "人類" or "人类" => "人類",
                "nightelf" or "night_elf" or "ne" or "n" or "夜精靈" or "夜精灵" => "夜精靈",
                "mech" or "mechanical" or "m" or "機械" or "机械" => "機械",
                "orc" or "o" or "獸人" or "兽人" => "獸人",
                "north" or "northland" or "北方" => "北方",
                "elf" or "e" or "精靈" or "精灵" => "精靈",
                "naga" or "納迦" or "娜迦" or "纳迦" => "納迦",
                "chaos" or "c" or "混亂" or "混乱" => "混亂",
                "undead" or "u" or "不死" => "不死",
                "fallen" or "d" or "墮落" or "堕落" => "墮落",
                _ => value,
            };
        }

        return null;
    }

    /// <summary>Optional --capture-size=WxH window override for the capture probe only.</summary>
    private static Vector2I? ParseCaptureSizeArg(string[] args, out string? error)
    {
        error = null;
        const string prefix = "--capture-size=";
        foreach (var arg in args)
        {
            if (!arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = arg[prefix.Length..].Split('x');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width) &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height) &&
                width >= UiLayout.MinWindowWidth && height >= UiLayout.MinWindowHeight &&
                width <= 7680 && height <= 4320)
            {
                return new Vector2I(width, height);
            }

            error = $"{prefix} expects WxH between {UiLayout.MinWindowWidth}x{UiLayout.MinWindowHeight} and 7680x4320.";
            return null;
        }

        return null;
    }

    private void ApplyBattlefieldBackground(string? key)
    {
        var active = PixelArtLibrary.SetBackground(key);
        GD.Print($"[BastionDuel] battlefield background={active} name={BackgroundThemeLogic.DisplayName(active)}");
    }

    private static BgmLogicStage ToLogicBgmStage(BgmState state) => state switch
    {
        BgmState.Menu => BgmLogicStage.Menu,
        BgmState.March => BgmLogicStage.March,
        BgmState.Battle => BgmLogicStage.Battle,
        BgmState.Endgame => BgmLogicStage.Endgame,
        _ => BgmLogicStage.None,
    };

    private static BgmState ToEngineBgmState(BgmTrackChoice track) => track switch
    {
        BgmTrackChoice.Menu => BgmState.Menu,
        BgmTrackChoice.March => BgmState.March,
        BgmTrackChoice.MarchAlt => BgmState.MarchAlt,
        BgmTrackChoice.Battle => BgmState.Battle,
        BgmTrackChoice.BattleAlt => BgmState.BattleAlt,
        BgmTrackChoice.Endgame => BgmState.Endgame,
        _ => BgmState.None,
    };

    private static BgmState ResolveEngineTrack(BgmLogicStage stage, bool useAlternateMusic) =>
        ToEngineBgmState(BattleBgmLogic.ResolveTrack(stage, useAlternateMusic));

    private void ApplyLogicalBgmStage(BgmLogicStage stage, string reason)
    {
        _audioBgmStage = stage switch
        {
            BgmLogicStage.Menu => BgmState.Menu,
            BgmLogicStage.March => BgmState.March,
            BgmLogicStage.Battle => BgmState.Battle,
            BgmLogicStage.Endgame => BgmState.Endgame,
            _ => BgmState.None,
        };
        var track = ResolveEngineTrack(stage, _useAlternateMusic);
        if (_audio is null)
        {
            return;
        }

        var prevTrack = _audio.CurrentBgmState;
        _audio.SetBgmState(track);
        GD.Print($"[BastionDuel] bgm switch: logical={stage} track={track} variant={(_useAlternateMusic ? "alternate" : "classic")} reason={reason} prevTrack={prevTrack} t={(_sim?.ElapsedSeconds ?? 0):0.0}");
    }

    private static string? ParseBackgroundArg(string[] args)
    {
        const string prefix = "--background=";
        foreach (var source in new[] { args, OS.GetCmdlineArgs() })
        {
            foreach (var arg in source)
            {
                if (arg.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var value = arg[prefix.Length..].Trim();
                    return string.IsNullOrWhiteSpace(value) ? null : value;
                }
            }
        }

        return null;
    }

    private static float? ParseCaptureZoomArg(string[] args)
    {
        const string prefix = "--capture-zoom=";
        foreach (var arg in args)
        {
            if (arg.StartsWith(prefix, StringComparison.Ordinal) &&
                float.TryParse(arg[prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var zoom))
            {
                return Math.Clamp(zoom, UiLayout.MinOverviewZoom, UiLayout.MaxCameraZoom);
            }
        }

        return null;
    }

    private static string? ParseCaptureDirectory(string[] args)
    {
        const string prefix = "--capture=";
        foreach (var arg in args)
        {
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                var value = arg[prefix.Length..];
                return string.IsNullOrWhiteSpace(value) ? null : Path.GetFullPath(value);
            }
        }

        return null;
    }

    /// <summary>
    /// Developer-only render check. It drives the real UI through a scripted
    /// player sequence, saves viewport PNGs, and exits. It is not a game mode.
    /// </summary>
    private async Task RunCaptureAsync()
    {
        try
        {
            var directory = _captureDirectory!;
            Directory.CreateDirectory(directory);
            if (_captureWindowSize is { } captureSize)
            {
                await SetWindowSizeAsync(captureSize.X, captureSize.Y);
            }

            if (_cardHudCaptureRequested)
            {
                await RunCardHudProbeCaptureAsync(directory);
                return;
            }

            ShowMenu();
            await CaptureFrameAsync(directory, "00-menu");
            if (_sim.IsProduction)
            {
                await ProbeProductionMenuAsync(directory);
            }
            if (_playerRace == "機械")
            {
                await RunMechanicalCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "夜精靈")
            {
                await RunNightElfCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "獸人")
            {
                await RunOrcCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "北方")
            {
                await RunNorthCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "精靈")
            {
                await RunElfCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "納迦")
            {
                await RunNagaCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "混亂")
            {
                await RunChaosCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "不死")
            {
                await RunUndeadCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            if (_playerRace == "墮落")
            {
                await RunFallenCaptureAsync(directory);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }
            _nextSeed = FirstSeed;
            StartMatch();
            Require(
                _sim.IsTechModeEnabled && _sim.Player.TechLevel == 0,
                "default human StartMatch must start with tech limitation on at TechLevel 0.");
            await CaptureFrameAsync(directory, "01-start");
            OpenItemShop();
            await CaptureFrameAsync(directory, "02-item-shop");
            CloseItemShop();

            // Pure price-affordability probes below isolate gold/lumber checks;
            // run them with tech gating explicitly switched off.
            _menuPanel.SetTechModeEnabled(false);
            StartMatch();
            Require(!_sim.IsTechModeEnabled, "pure affordability capture fixture must run with tech limitation off.");

            // Nuclear-mode developer showcase: exercises the painted warning,
            // missile and blast layers on a rich fixture. Capture-only.
            if (_sim.IsProduction)
            {
                var nuclearFixture = _gameData.WithSlice(_slice with { StartingGold = 3000 });
                _sim = new BattleSimulation(
                    nuclearFixture,
                    FirstSeed,
                    enableAi: true,
                    enableTechMode: false,
                    enableNuclearMode: true);
                _view.Simulation = _sim;
                _view.Paused = false;
                _paused = false;
                _accumulator = 0;
                _resultShown = false;
                _itemShopOpen = false;
                _itemShopPanel.Visible = false;
                _adviceCacheValid = false;
                ResetMapInteraction();
                if (!_sim.TryPlayerPlace("h06K", 576, 718, out var nuclearPlaceMessage))
                {
                    throw new InvalidOperationException("capture could not place nuclear launcher: " + nuclearPlaceMessage);
                }
                SetStatus("核战模式截图：下部建造区核弹发射器，完工后每5秒发射，落地按400/800/1200三环结算。", isError: false);
                UpdateButtons();
                _view.QueueRedraw();
                while (_sim.Tick < 650 && _sim.Outcome == BattleOutcome.Ongoing)
                {
                    _sim.Step();
                }
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "03-nuclear-warning");
                while (_sim.Tick < 800 && _sim.Outcome == BattleOutcome.Ongoing)
                {
                    _sim.Step();
                }
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "04-nuclear-missile");
                while (_sim.Tick < 915 && _sim.Outcome == BattleOutcome.Ongoing)
                {
                    _sim.Step();
                }
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "05-nuclear-blast");
                _enableNuclearMode = false;
                StartMatch();
                await ProbeProductionUiAsync(directory);
                await ProbeShopAffordabilityAsync(directory);
                await CaptureHumanCombatAsync(directory);
                await CaptureTechModeCombatAsync(directory);
                GD.Print(
                    "[BastionDuel] production capture complete | frames=00-menu,00b-menu-tech-on,00b-menu-hover,00c-encyclopedia," +
                    "00d-help,01-start,02-item-shop,03-nuclear-warning,04-nuclear-missile,05-nuclear-blast," +
                    "06-production-select,06b-production-hover,06c-producer-counter-hover,07-production-placed,08-scroll-preview,09-scroll-cast," +
                    "10-staff-preview,11-shop-stock,12-shop-unaffordable,13-shop-affordable,14-human-combat,15-tech-mode-battle,15b-enemy-counter-hover,15c-bridge-badge-hover");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GetTree().Quit(0);
                return;
            }

            await ProbeInputAsync();
            // The input probe consumes several R restarts. Use the fixed seed
            // that the showcase was calibrated on so its staged timings stay
            // reproducible; this affects only developer capture.
            _nextSeed = FirstSeed;
            StartMatch();

            // A deterministic showcase that fits the restored slow opening.
            // It builds a barracks in the lower zone first, a rifle range in
            // the upper zone second, then upgrades each through its own branch.
            var plan = new[] { "h000", "h003", "h039", "h0A1" };
            var stage = 0;
            const long tickLimit = 15L * 60L * 25L;
            var didTwoLanesShot = false;
            var didFirstUpgradeShot = false;
            var didUpgradedBothShot = false;
            var didAttackFxShot = false;
            var didMeleeFxShot = false;
            var didGuidanceWaitShot = false;
            var didLateShot = false;
            long lateTargetTick = 0;
            int ActionIndex(string id) => Array.IndexOf(_slice.Buildings.ToArray(), id);

            while (_sim.Outcome == BattleOutcome.Ongoing && _sim.Tick < tickLimit)
            {
                _sim.Step();
                var actions = _sim.GetPlayerActions();
                if (stage == 0 && actions[ActionIndex(plan[0])].Enabled)
                {
                    OnActionPressed(ActionIndex(plan[0]));
                    _pointerPosition = ShowcasePoint(PlacementPlot.Upper, 0.34);
                    RefreshPlacementPreview();
                    ConfirmPlacement(_pointerPosition);
                    if (_mapInputMode != MapInputMode.None)
                    {
                        throw new InvalidOperationException("capture could not confirm the top barracks.");
                    }

                    stage = 1;
                }
                else if (stage == 1 && actions[ActionIndex(plan[1])].Enabled)
                {
                    OnActionPressed(ActionIndex(plan[1]));
                    var bottom = ShowcasePoint(PlacementPlot.Lower, 0.66);
                    _pointerPosition = bottom;
                    RefreshPlacementPreview();
                    await CaptureFrameAsync(directory, "02-bottom-placement-preview");
                    ConfirmPlacement(bottom);
                    if (_mapInputMode != MapInputMode.None)
                    {
                        throw new InvalidOperationException("capture could not confirm the bottom rifle range.");
                    }

                    stage = 2;
                }
                else if (stage == 2 && actions[ActionIndex(plan[2])].Enabled)
                {
                    OnActionPressed(ActionIndex(plan[2]));
                    stage = 3;
                }
                else if (stage == 3 && actions[ActionIndex(plan[3])].Enabled)
                {
                    OnActionPressed(ActionIndex(plan[3]));
                    stage = 4;
                }

                if (!didGuidanceWaitShot &&
                    _advice is { Availability: PlayerAdviceAvailability.WaitingForConstruction })
                {
                    await CaptureFrameAsync(directory, "01b-guidance-wait-upgrade");
                    didGuidanceWaitShot = true;
                    GD.Print(
                        $"[BastionDuel] guidance wait capture | tick={_sim.Tick} " +
                        $"goal={_advice.BuildingId} wait_ticks={_advice.WaitTicks}");
                }

                if (!didTwoLanesShot && stage >= 2 && _sim.Tick >= 30)
                {
                    await CaptureFrameAsync(directory, "03-two-lanes");
                    didTwoLanesShot = true;
                }

                if (!didAttackFxShot)
                {
                    var activeFx = _sim.RecentAttackFx
                        .Where(attack => !attack.Profile.IsMelee)
                        .Select(attack => (Attack: attack, Age: _sim.Tick - attack.Tick,
                            Distance: Math.Sqrt(
                                (attack.ToX - attack.FromX) * (attack.ToX - attack.FromX) +
                                (attack.ToY - attack.FromY) * (attack.ToY - attack.FromY))))
                        .Where(item =>
                        {
                            var durationTicks = item.Attack.Profile.DurationTicks(item.Distance);
                            return item.Distance >= 220.0 &&
                                   item.Age >= Math.Max(2, durationTicks * 2 / 5 + 1) &&
                                   item.Age <= durationTicks - 1;
                        })
                        .OrderByDescending(item => item.Age)
                        .ToList();
                    if (activeFx.Count > 0)
                    {
                        await CaptureFrameAsync(directory, "03b-attack-trails");
                        await CaptureFrameWithZoomAsync(directory, "03b-attack-trails", activeFx[0].Attack.ToX);
                        didAttackFxShot = true;
                        GD.Print(
                            $"[BastionDuel] attack fx capture | tick={_sim.Tick} " +
                            $"units={string.Join(",", activeFx.Select(item => item.Attack.UnitId).Distinct())} " +
                            $"kinds={string.Join(",", activeFx.Select(item => item.Attack.Profile.Kind).Distinct())} " +
                            $"in_flight={activeFx.Count} age_ticks={activeFx[0].Age} " +
                            $"distance={activeFx[0].Distance:0.0} duration_ticks={activeFx[0].Attack.Profile.DurationTicks(activeFx[0].Distance)}");
                    }
                }

                if (!didMeleeFxShot)
                {
                    var meleeFx = _sim.RecentAttackFx
                        .Where(attack => attack.Profile.IsMelee && attack.Owner == FactionId.Player)
                        .Where(attack => _sim.Tick - attack.Tick is >= 2 and <= 3)
                        .ToList();
                    if (meleeFx.Count > 0)
                    {
                        await CaptureFrameAsync(directory, "03c-melee-slash");
                        await CaptureFrameWithZoomAsync(directory, "03c-melee-slash", meleeFx[0].ToX);
                        didMeleeFxShot = true;
                        GD.Print(
                            $"[BastionDuel] melee fx capture | tick={_sim.Tick} " +
                            $"units={string.Join(",", meleeFx.Select(item => item.UnitId).Distinct())} " +
                            $"in_flight={meleeFx.Count}");
                    }
                }

                if (!didFirstUpgradeShot &&
                    stage >= 3 &&
                    _sim.Player.Slots[0]?.Definition.Id == "h039" &&
                    !_sim.Player.Slots[0]!.IsUnderConstruction)
                {
                    await CaptureFrameAsync(directory, "04-first-upgrade");
                    didFirstUpgradeShot = true;
                }

                if (!didUpgradedBothShot &&
                    stage >= 4 &&
                    _sim.Player.Slots[0]?.Definition.Id == "h039" &&
                    _sim.Player.Slots[1]?.Definition.Id == "h0A1" &&
                    !_sim.Player.Slots[0]!.IsUnderConstruction &&
                    !_sim.Player.Slots[1]!.IsUnderConstruction)
                {
                    await CaptureFrameAsync(directory, "05-upgraded-both");
                    TogglePause();
                    await CaptureFrameAsync(directory, "06-paused");
                    TogglePause();
                    didUpgradedBothShot = true;
                    lateTargetTick = _sim.Tick + 250;
                }

                if (didUpgradedBothShot && !didLateShot && _sim.Tick >= lateTargetTick)
                {
                    await CaptureFrameAsync(directory, "07-late");
                    await CaptureFrameWithZoomAsync(directory, "07-late", ComputeFrontlineWorldX());
                    didLateShot = true;
                }
            }

            if (_sim.Outcome == BattleOutcome.Ongoing)
            {
                GD.PrintErr("[BastionDuel] capture timed out before the battle ended.");
                GetTree().Quit(1);
                return;
            }

            ShowResult();
            await CaptureFrameAsync(directory, "08-result");
            var legacyOutcome = _sim.Outcome;
            var legacyTicks = _sim.Tick;

            await ProbeShellFlowAsync(directory);
            await SetWindowSizeAsync(UiLayout.MinWindowWidth, UiLayout.MinWindowHeight);

            GD.Print(
                $"[BastionDuel] capture complete | outcome={legacyOutcome} ticks={legacyTicks} " +
                $"showcase_plan={stage}/{plan.Length} attack_fx_shot={didAttackFxShot} " +
                $"melee_fx_shot={didMeleeFxShot} guidance_wait_shot={didGuidanceWaitShot} late_shot={didLateShot}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"[BastionDuel] capture failed: {exception}");
            GetTree().Quit(1);
        }
    }

    /// <summary>
    /// Feeds synthetic events through the real Godot viewport input pipeline:
    /// 1 hotkey, pause/resume, R restart, and one real Button mouse click.
    /// It leaves a fresh battle ready for the legacy 01..07 capture.
    /// </summary>
    /// <summary>
    /// Capture-only Night Elf showcase: verifies the menu race selectors,
    /// shop h012 visibility, cell hover HUD, and a mixed Night Elf vs AI
    /// Human battle painted through the real UI state.
    /// </summary>
    /// <summary>
    /// Capture-only race dropdown probe: verifies the trigger hover, the open
    /// dropdown list and option hover, every selectable race on both sides,
    /// toggle/outside-click closing, and restores the launch races.
    /// </summary>
    private async Task ProbeRaceDropdownsAsync(string prefix, string directory)
    {
        Require(
            _menuPanel.PlayerRaceButton.IsVisibleInTree() && _menuPanel.EnemyRaceButton.IsVisibleInTree(),
            "menu race dropdown triggers must be visible.");
        await HoverControlAsync(_menuPanel.PlayerRaceButton);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("我方种族"),
            "player race trigger must show its floating HUD on hover.");
        await CaptureFrameAsync(directory, $"{prefix}-00b-menu-race-hover");
        await MovePointerAsync(new Vector2(24, 24));

        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;

        await ClickControlAsync(_menuPanel.PlayerRaceButton);
        Require(_menuPanel.HasOpenRaceDropdown, "clicking the player race trigger must open its dropdown.");
        Require(
            _menuPanel.OpenRaceOptionButtons.Count == MenuPanel.PlayableRaceIds.Length,
            "player race dropdown must list every playable race.");
        await HoverControlAsync(_menuPanel.OpenRaceOptionButtons[1]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("我方种族"),
            "hovering a player race dropdown option must show its floating HUD.");
        await CaptureFrameAsync(directory, $"{prefix}-00b2-menu-race-dropdown");

        for (var i = 0; i < MenuPanel.PlayableRaceIds.Length; i++)
        {
            var targetRace = MenuPanel.PlayableRaceIds[i];
            if (!_menuPanel.HasOpenRaceDropdown)
            {
                await ClickControlAsync(_menuPanel.PlayerRaceButton);
                Require(_menuPanel.HasOpenRaceDropdown, "player race dropdown must reopen.");
            }

            var option = _menuPanel.GetOpenRaceOptionButton(targetRace)
                ?? throw new InvalidOperationException($"player race dropdown is missing option '{targetRace}'.");
            await ClickControlAsync(option);
            Require(
                _menuPanel.PlayerRace == targetRace,
                $"selecting '{targetRace}' from the player race dropdown must set the player race.");
            Require(
                !_menuPanel.HasOpenRaceDropdown,
                "selecting a player race option must close the dropdown.");
        }

        _menuPanel.SelectRaces(initialPlayerRace, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "race dropdown probe must restore the launch races.");

        await ClickControlAsync(_menuPanel.EnemyRaceButton);
        Require(_menuPanel.HasOpenRaceDropdown, "clicking the enemy race trigger must open its dropdown.");
        Require(
            _menuPanel.OpenRaceOptionButtons.Count == MenuPanel.PlayableRaceIds.Length,
            "enemy race dropdown must list every playable race.");
        await HoverControlAsync(_menuPanel.OpenRaceOptionButtons[0]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("敌方种族"),
            "hovering an enemy race dropdown option must show its floating HUD.");
        var enemyTarget = MenuPanel.PlayableRaceIds.First(race => race != initialEnemyRace);
        var enemyOption = _menuPanel.GetOpenRaceOptionButton(enemyTarget)
            ?? throw new InvalidOperationException($"enemy race dropdown is missing option '{enemyTarget}'.");
        await ClickControlAsync(enemyOption);
        Require(
            _menuPanel.EnemyRace == enemyTarget,
            $"selecting '{enemyTarget}' from the enemy race dropdown must set the enemy race.");
        Require(!_menuPanel.HasOpenRaceDropdown, "selecting an enemy race option must close the dropdown.");

        // Clicking the open trigger again closes through the backdrop; an
        // outside click on the card chrome also closes without changing races.
        await ClickControlAsync(_menuPanel.EnemyRaceButton);
        Require(_menuPanel.HasOpenRaceDropdown, "enemy race dropdown must reopen.");
        await ClickControlAsync(_menuPanel.EnemyRaceButton);
        Require(!_menuPanel.HasOpenRaceDropdown, "clicking the open trigger again must close the dropdown.");

        await ClickControlAsync(_menuPanel.EnemyRaceButton);
        Require(_menuPanel.HasOpenRaceDropdown, "enemy race dropdown must reopen for the outside-click check.");
        var card = _menuPanel.CardRect;
        await ClickPointAsync(new Vector2(card.Position.X + 12f, card.Position.Y + 12f));
        Require(!_menuPanel.HasOpenRaceDropdown, "clicking outside the dropdown must close it.");
        Require(
            _menuPanel.EnemyRace == enemyTarget,
            "closing the dropdown by outside click must not change the selected race.");

        _menuPanel.SelectRaces(initialPlayerRace, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "race dropdown probe must leave the launch races selected.");
        await MovePointerAsync(new Vector2(24, 24));
    }

    private async Task SelectRaceViaDropdownAsync(bool playerSide, string race)
    {
        var trigger = playerSide ? _menuPanel.PlayerRaceButton : _menuPanel.EnemyRaceButton;
        if (!_menuPanel.IsRaceDropdownOpen(playerSide))
        {
            await ClickControlAsync(trigger);
            Require(
                _menuPanel.IsRaceDropdownOpen(playerSide),
                "race dropdown must open before selecting an option.");
        }

        var option = _menuPanel.GetOpenRaceOptionButton(race)
            ?? throw new InvalidOperationException($"race dropdown is missing option '{race}'.");
        await ClickControlAsync(option);
        Require(!_menuPanel.HasOpenRaceDropdown, "selecting a race option must close the dropdown.");
    }

    private async Task RunNightElfCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("ne", directory);
        await CaptureFrameAsync(directory, "ne-00c-menu-races");
        // Exercise the 17 -> 13 -> 17 hotkey/bar rebuild before the match.
        ApplySelectedRaces("人類", initialEnemyRace);
        Require(_actionButtons.Length == 17, "human action bar must rebuild to 17 buttons.");
        ApplySelectedRaces(initialPlayerRace, initialEnemyRace);
        Require(_actionButtons.Length == _slice.Buildings.Count, "nightelf action bar must rebuild to 13 buttons.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "夜精靈" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "nightelf capture must start with the selected races.");
        await CaptureFrameAsync(directory, "ne-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h00S"] = 0, ["h03D"] = 0, ["h03E"] = 0,
                ["h07M"] = 0, ["h07L"] = 0, ["h028"] = 0,
                ["h088"] = 1, ["h07D"] = 1, ["h07O"] = 1, ["h07N"] = 1,
                ["h00B"] = 2, ["h073"] = 2, ["h011"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h00S"] = "★", ["h03D"] = "★★", ["h03E"] = "★★★",
                ["h07M"] = "★", ["h07L"] = "★★", ["h028"] = "★★★",
                ["h088"] = "★", ["h07D"] = "★★", ["h07O"] = "★", ["h07N"] = "★★",
            },
            expectedFamilies: 7,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 0);
        GD.Print("[BastionDuel] nightelf layout probe chain_layout_ok=True rows=6+4+3 families=7 connectors=6");
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "nightelf shop must hide the human-only vault card h012.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "nightelf shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, "ne-02-item-shop");
        CloseItemShop();

        var huntressIndex = ActionIndexForBuildingId("h00S");
        Require(huntressIndex >= 0, "nightelf slice must contain huntress hall h00S.");
        await HoverControlAsync(_actionButtons[huntressIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("猎人大厅"),
            $"hovering the huntress hall cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "ne-03-cell-hover");
        await MovePointerAsync(new Vector2(960, 300));

        var richSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topHuntress = ShowcasePoint(PlacementPlot.Upper, 0.30);
        Require(
            _sim.TryPlayerPlace("h00S", topHuntress.X, topHuntress.Y, out var placeMessage),
            "nightelf capture could not place h00S: " + placeMessage);
        var bottomShadow = ShowcasePoint(PlacementPlot.Lower, 0.62);
        Require(
            _sim.TryPlayerPlace("h07M", bottomShadow.X, bottomShadow.Y, out placeMessage),
            "nightelf capture could not place h07M: " + placeMessage);
        var topMoon = ShowcasePoint(PlacementPlot.Upper, 0.72);
        Require(
            _sim.TryPlayerPlace("h088", topMoon.X, topMoon.Y, out placeMessage),
            "nightelf capture could not place h088: " + placeMessage);
        var bottomForest = ShowcasePoint(PlacementPlot.Lower, 0.26);
        Require(
            _sim.TryPlayerPlace("h073", bottomForest.X, bottomForest.Y, out placeMessage),
            "nightelf capture could not place h073: " + placeMessage);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "nightelf capture fixture must spawn at least one Night Elf unit.");
        await CaptureFrameAsync(directory, "ne-04-battle");
        for (var tick = 0; tick < 900 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "ne-05-combat");
        await ProbeShopAffordabilityAsync(directory, "ne-");
        GD.Print(
            "[BastionDuel] nightelf capture complete | frames=ne-00b-menu-race-hover,ne-00c-menu-races," +
            "ne-01-start,ne-02-item-shop,ne-03-cell-hover,ne-04-battle,ne-05-combat," +
            "ne-06-shop-unaffordable,ne-07-shop-affordable");
    }

    /// <summary>
    /// Capture-only Orc showcase: verifies four-race menu cycling, the 13-cell
    /// layout (6+4+3 rows), hidden vault card, cell hover HUD and a mixed
    /// Orc vs AI battle painted through the real UI state.
    /// </summary>
    private async Task RunOrcCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("orc", directory);
        await CaptureFrameAsync(directory, "orc-00c-menu-races");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on (research unlock for high-tier units).");
        Require(
            _hoverHud.Visible && _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("科技限制") &&
            _hoverHud.CurrentSubtitle.Contains("高级兵需研究"),
            $"tech limitation on hover must state the research-gated meaning, got '{_hoverHud.CurrentTitle}' / '{_hoverHud.CurrentSubtitle}'.");
        await CaptureFrameAsync(directory, "orc-00e-menu-tech-on");
        await ClickControlAsync(_menuPanel.TechModeButton);
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(!_menuPanel.TechModeEnabled, "clicking the tech limitation cell once must switch to all-units-unlocked.");
        Require(
            _hoverHud.Visible && _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("科技限制") &&
            _hoverHud.CurrentSubtitle.Contains("全兵种免研究"),
            $"tech limitation off hover must state the all-units-unlocked meaning, got '{_hoverHud.CurrentTitle}' / '{_hoverHud.CurrentSubtitle}'.");
        await CaptureFrameAsync(directory, "orc-00d-menu-tech-off");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "clicking the tech limitation cell twice must restore the default on state.");
        await MovePointerAsync(new Vector2(24, 24));
        // A changed pairing picked only through the dropdowns must reach the
        // started match; then restore the launch pairing the same way.
        await SelectRaceViaDropdownAsync(playerSide: true, "人類");
        await SelectRaceViaDropdownAsync(playerSide: false, "機械");
        Require(
            _menuPanel.PlayerRace == "人類" && _menuPanel.EnemyRace == "機械",
            "dropdown selections must form the human vs mechanical pairing.");
        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "人類" && _sim.EnemySlice.PlayerRace == "機械",
            "starting a match must use the races picked from the dropdowns.");
        Require(_actionButtons.Length == 17, "human action bar must rebuild to 17 buttons.");

        ShowMenu();
        await WaitCaptureFramesAsync(2);
        await SelectRaceViaDropdownAsync(playerSide: true, initialPlayerRace);
        await SelectRaceViaDropdownAsync(playerSide: false, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "dropdowns must restore the launch races before the orc showcase.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "獸人" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "orc capture must start with the selected races.");
        Require(_actionButtons.Length == _slice.Buildings.Count, "orc action bar must rebuild to 13 buttons.");
        await CaptureFrameAsync(directory, "orc-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h029"] = 0, ["h02U"] = 0, ["h031"] = 0,
                ["h02K"] = 0, ["h092"] = 0, ["h035"] = 0,
                ["h02B"] = 1, ["h02J"] = 1, ["h02H"] = 1, ["h05E"] = 1,
                ["h02P"] = 2, ["h02I"] = 2, ["o000"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h029"] = "★", ["h02U"] = "★★", ["h031"] = "★★★",
                ["h02K"] = "★", ["h092"] = "★★B", ["h035"] = "★★A",
                ["h02B"] = "★", ["h02J"] = "★★", ["h02H"] = "★", ["h05E"] = "★★",
                ["h02P"] = "独", ["h02I"] = "独", ["o000"] = "独",
            },
            expectedFamilies: 7,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] orc layout probe chain_layout_ok=True rows=6+4+3 families=7 connectors=6");
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "orc shop must hide the human-only vault card h012.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "orc shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, "orc-02-item-shop");
        CloseItemShop();

        var warriorIndex = ActionIndexForBuildingId("h029");
        Require(warriorIndex >= 0, "orc slice must contain warrior hall h029.");
        await HoverControlAsync(_actionButtons[warriorIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("战士大厅"),
            $"hovering the warrior hall cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "orc-03-cell-hover");
        foreach (var (buildingId, frame, title) in new[]
        {
            ("h031", "orc-03b-hover-blademaster", "超级战士大厅"),
            ("h02J", "orc-03c-hover-guldan", "降神殿"),
            ("h05E", "orc-03d-hover-troll-lord", "巨魔领地"),
        })
        {
            var hoverIndex = ActionIndexForBuildingId(buildingId);
            Require(hoverIndex >= 0, $"orc slice must contain {buildingId}.");
            await HoverControlAsync(_actionButtons[hoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(title),
                $"hovering {buildingId} must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
            await CaptureFrameAsync(directory, frame);
            await MovePointerAsync(new Vector2(960, 300));
        }

        var richSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topWarrior = ShowcasePoint(PlacementPlot.Upper, 0.30);
        Require(
            _sim.TryPlayerPlace("h029", topWarrior.X, topWarrior.Y, out var placeMessage),
            "orc capture could not place h029: " + placeMessage);
        var bottomKodo = ShowcasePoint(PlacementPlot.Lower, 0.62);
        Require(
            _sim.TryPlayerPlace("h02K", bottomKodo.X, bottomKodo.Y, out placeMessage),
            "orc capture could not place h02K: " + placeMessage);
        var topTroll = ShowcasePoint(PlacementPlot.Upper, 0.72);
        Require(
            _sim.TryPlayerPlace("h02H", topTroll.X, topTroll.Y, out placeMessage),
            "orc capture could not place h02H: " + placeMessage);
        var bottomShaman = ShowcasePoint(PlacementPlot.Lower, 0.26);
        Require(
            _sim.TryPlayerPlace("h02B", bottomShaman.X, bottomShaman.Y, out placeMessage),
            "orc capture could not place h02B: " + placeMessage);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "orc capture fixture must spawn at least one Orc unit.");
        await CaptureFrameAsync(directory, "orc-04-battle");
        for (var tick = 0; tick < 900 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "orc-05-combat");
        await ProbeShopAffordabilityAsync(directory, "orc-");
        await CaptureOrcSkillShowcaseAsync(directory);
        GD.Print(
            "[BastionDuel] orc capture complete | frames=orc-00b-menu-race-hover,orc-00c-menu-races," +
            "orc-00d-menu-tech-off,orc-00e-menu-tech-on," +
            "orc-01-start,orc-02-item-shop,orc-03-cell-hover," +
            "orc-03b-hover-blademaster,orc-03c-hover-guldan,orc-03d-hover-troll-lord," +
            "orc-04-battle,orc-05-combat,orc-06-shop-unaffordable,orc-07-shop-affordable," +
            "orc-08-mana-bars,orc-09-skill-inner-fire,orc-10-skill-berserk,orc-11-skill-voodoo," +
            "orc-12-skill-wards,orc-13-skill-grounding");
    }

    /// <summary>
    /// Capture-only ability showcase: places two shaman tents and a troll hut,
    /// upgrades one shaman tent into Gul'dan's temple, and stages human
    /// footmen (organic ground) plus gryphon riders (air) on the enemy side.
    /// Steps the real simulation until every orc active/triggered skill has
    /// fired, saving one frame per skill plus a frame with mana-using units.
    /// </summary>
    private async Task CaptureOrcSkillShowcaseAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        // Rich player economy funds the four producers and the h02J upgrade
        // without waiting; both castles keep their normal 5000 HP so the HUD
        // reads like a real match while the showcase runs its first ~45s.
        var skillSlice = _slice with { StartingGold = 6000, StartingLumber = 2000 };
        var skillFixture = _gameData.WithSlice(skillSlice);
        _sim = new BattleSimulation(
            skillFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topShaman = ShowcasePoint(PlacementPlot.Upper, 0.30);
        RequireMessage(
            _sim.TryPlayerPlace("h02B", topShaman.X, topShaman.Y, out var placeMessage),
            placeMessage,
            "orc skill capture could not place h02B: ");
        var bottomShaman = ShowcasePoint(PlacementPlot.Lower, 0.62);
        RequireMessage(
            _sim.TryPlayerPlace("h02B", bottomShaman.X, bottomShaman.Y, out placeMessage),
            placeMessage,
            "orc skill capture could not place second h02B: ");
        var topTroll = ShowcasePoint(PlacementPlot.Upper, 0.72);
        RequireMessage(
            _sim.TryPlayerPlace("h02H", topTroll.X, topTroll.Y, out placeMessage),
            placeMessage,
            "orc skill capture could not place h02H: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h000", out placeMessage),
            placeMessage,
            "orc skill capture could not place enemy h000: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h015", out placeMessage),
            placeMessage,
            "orc skill capture could not place enemy h015: ");
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        Require(
            _sim.TryPlayerUpgrade("h02J", 1, out placeMessage),
            "orc skill capture could not upgrade slot 1 to h02J: " + placeMessage);

        var capturedFrames = new HashSet<string>(StringComparer.Ordinal);
        var sawManaBars = false;
        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        const int skillCaptureTicks = 25 * 240;
        for (var tick = 0;
             tick < skillCaptureTicks &&
             _sim.Outcome == BattleOutcome.Ongoing &&
             (capturedFrames.Count < 5 || !sawManaBars);
             tick++)
        {
            _sim.Step();
            if (!sawManaBars &&
                _sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                    unit.Definition.Id == "o003" && unit.MaxMana > 0 && unit.Mana < unit.MaxMana - 1e-6) &&
                _sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                    unit.Definition.Id == "h06U" && unit.MaxMana > 0))
            {
                sawManaBars = true;
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "orc-08-mana-bars");
            }

            var newFrames = new List<string>();
            foreach (var fx in _sim.RecentAbilityFx)
            {
                if (fx.EventId <= seenFxId)
                {
                    continue;
                }

                seenFxId = fx.EventId;
                if (fx.Owner != FactionId.Player)
                {
                    continue;
                }

                var frame = fx.Kind switch
                {
                    AbilityFxKind.InnerFire => "orc-09-skill-inner-fire",
                    AbilityFxKind.Berserk => "orc-10-skill-berserk",
                    AbilityFxKind.VoodooHex => "orc-11-skill-voodoo",
                    AbilityFxKind.HealWard or AbilityFxKind.HexWard => "orc-12-skill-wards",
                    AbilityFxKind.Grounding => "orc-13-skill-grounding",
                    _ => null,
                };
                if (frame is not null && capturedFrames.Add(frame))
                {
                    newFrames.Add(frame);
                }
            }

            foreach (var frame in newFrames)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, frame);
            }
        }

        Require(sawManaBars, "orc skill capture never had both mana-using units alive for the mana bar frame.");
        foreach (var frame in new[]
                 {
                     "orc-09-skill-inner-fire",
                     "orc-10-skill-berserk",
                     "orc-11-skill-voodoo",
                     "orc-12-skill-wards",
                     "orc-13-skill-grounding",
                 })
        {
            Require(capturedFrames.Contains(frame), $"orc skill capture never observed {frame}.");
        }

        GD.Print(
            "[BastionDuel] orc skill probe skills_ok=True mana_ok=True " +
            "kinds=inner_fire,berserk,voodoo,wards,grounding tick=" + _sim.Tick);
    }

    /// <summary>
    /// Capture-only North showcase: verifies six-race menu cycling, the
    /// 19-cell layout (9+6+4 rows, 10 families), hidden vault card, cell hover
    /// HUD and a mixed North vs AI battle painted through the real UI state.
    /// </summary>
    private async Task RunNorthCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("north", directory);
        await CaptureFrameAsync(directory, "north-00c-menu-races");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on (research unlock for high-tier units).");
        await CaptureFrameAsync(directory, "north-00e-menu-tech-on");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(!_menuPanel.TechModeEnabled, "clicking the tech limitation cell once must switch to all-units-unlocked.");
        await CaptureFrameAsync(directory, "north-00d-menu-tech-off");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "clicking the tech limitation cell twice must restore the default on state.");
        await MovePointerAsync(new Vector2(24, 24));
        // A changed pairing picked only through the dropdowns must reach the
        // started match; then restore the launch pairing the same way.
        await SelectRaceViaDropdownAsync(playerSide: true, "人類");
        await SelectRaceViaDropdownAsync(playerSide: false, "獸人");
        Require(
            _menuPanel.PlayerRace == "人類" && _menuPanel.EnemyRace == "獸人",
            "dropdown selections must form the human vs orc pairing.");
        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "人類" && _sim.EnemySlice.PlayerRace == "獸人",
            "starting a match must use the races picked from the dropdowns.");
        Require(_actionButtons.Length == 17, "human action bar must rebuild to 17 buttons.");

        ShowMenu();
        await WaitCaptureFramesAsync(2);
        await SelectRaceViaDropdownAsync(playerSide: true, initialPlayerRace);
        await SelectRaceViaDropdownAsync(playerSide: false, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "dropdowns must restore the launch races before the north showcase.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "北方" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "north capture must start with the selected races.");
        Require(_actionButtons.Length == _slice.Buildings.Count, "north action bar must rebuild to 19 buttons.");
        await CaptureFrameAsync(directory, "north-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h049"] = 0, ["h04F"] = 0, ["h03W"] = 0,
                ["h03K"] = 0, ["h03J"] = 0, ["h021"] = 0,
                ["h02E"] = 0, ["h03U"] = 0, ["h02F"] = 0,
                ["h03T"] = 1, ["h043"] = 1, ["h03I"] = 1, ["h02G"] = 1,
                ["h048"] = 1, ["h03L"] = 1,
                ["h03S"] = 2, ["h03Q"] = 2, ["h047"] = 2, ["h03O"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h049"] = "★", ["h04F"] = "★★", ["h03W"] = "★★★",
                ["h03K"] = "★", ["h03J"] = "★★", ["h021"] = "★★★",
                ["h02E"] = "★", ["h02F"] = "★★A", ["h03U"] = "★★B",
                ["h03T"] = "★", ["h043"] = "★★", ["h03I"] = "★", ["h02G"] = "★★",
                ["h048"] = "★", ["h03L"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 6,
            expectedConnectors: 9,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] north layout probe chain_layout_ok=True rows=9+6+4 families=10 connectors=9");
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "north shop must hide the human-only vault card h012.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "north shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, "north-02-item-shop");
        CloseItemShop();

        var wolfIndex = ActionIndexForBuildingId("h049");
        Require(wolfIndex >= 0, "north slice must contain snow wolf rock h049.");
        await HoverControlAsync(_actionButtons[wolfIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("雪狼"),
            $"hovering the snow wolf rock cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "north-03-cell-hover");
        foreach (var (buildingId, frame, title) in new[]
        {
            ("h043", "north-03b-hover-frost-claw", "冰霜之爪"),
            ("h021", "north-03c-hover-ice-queen", "冰雪之旅店"),
            ("h03Q", "north-03d-hover-mammoth", "猛玛山穴"),
            ("h047", "north-03e-hover-frozen-mushroom", "冷冻蘑菇"),
            ("h03L", "north-03f-hover-greater-frost", "强效冰霜发射器"),
            ("h03O", "north-03g-hover-absolute-zero", "零度冻结发射器"),
        })
        {
            var hoverIndex = ActionIndexForBuildingId(buildingId);
            Require(hoverIndex >= 0, $"north slice must contain {buildingId}.");
            await HoverControlAsync(_actionButtons[hoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(title),
                $"hovering {buildingId} must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
            await CaptureFrameAsync(directory, frame);
            await MovePointerAsync(new Vector2(960, 300));
        }

        var richSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topWolf = ShowcasePoint(PlacementPlot.Upper, 0.30);
        Require(
            _sim.TryPlayerPlace("h049", topWolf.X, topWolf.Y, out var placeMessage),
            "north capture could not place h049: " + placeMessage);
        var bottomSanctum = ShowcasePoint(PlacementPlot.Lower, 0.62);
        Require(
            _sim.TryPlayerPlace("h03K", bottomSanctum.X, bottomSanctum.Y, out placeMessage),
            "north capture could not place h03K: " + placeMessage);
        var topNest = ShowcasePoint(PlacementPlot.Upper, 0.72);
        Require(
            _sim.TryPlayerPlace("h03I", topNest.X, topNest.Y, out placeMessage),
            "north capture could not place h03I: " + placeMessage);
        var bottomCave = ShowcasePoint(PlacementPlot.Lower, 0.26);
        Require(
            _sim.TryPlayerPlace("h03Q", bottomCave.X, bottomCave.Y, out placeMessage),
            "north capture could not place h03Q: " + placeMessage);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "north capture fixture must spawn at least one North unit.");
        await CaptureFrameAsync(directory, "north-04-battle");
        // The rich fixture destroys the AI castle around 66s; stop well before
        // that so the combat frame stays a live battle instead of the result.
        for (var tick = 0; tick < 250 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "north-05-combat");
        await ProbeShopAffordabilityAsync(directory, "north-");
        await CaptureNorthSkillShowcaseAsync(directory);
        GD.Print(
            "[BastionDuel] north capture complete | frames=north-00b-menu-race-hover,north-00c-menu-races," +
            "north-00d-menu-tech-off,north-00e-menu-tech-on," +
            "north-01-start,north-02-item-shop,north-03-cell-hover," +
            "north-03b-hover-frost-claw,north-03c-hover-ice-queen,north-03d-hover-mammoth," +
            "north-03e-hover-frozen-mushroom,north-03f-hover-greater-frost,north-03g-hover-absolute-zero," +
            "north-04-battle,north-05-combat,north-06-shop-unaffordable,north-07-shop-affordable," +
            "north-08-mana-bars,north-09-skill-frost-armor,north-10-skill-frost-nova," +
            "north-11-skill-howl,north-12-skill-stomp,north-13-skill-frost-freeze");
    }

    /// <summary>
    /// Capture-only North ability showcase: places frost armor casters, an
    /// ancient wendigo howler and a worgen knight stomper against human
    /// footmen and gryphon riders, then steps the real simulation until all
    /// five North ability effect kinds have fired.
    /// </summary>
    private async Task CaptureNorthSkillShowcaseAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var skillSlice = _slice with { StartingGold = 9000, StartingLumber = 2400 };
        var skillFixture = _gameData.WithSlice(skillSlice);
        _sim = new BattleSimulation(
            skillFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topWolf = ShowcasePoint(PlacementPlot.Upper, 0.16);
        RequireMessage(
            _sim.TryPlayerPlace("h049", topWolf.X, topWolf.Y, out var placeMessage),
            placeMessage,
            "north skill capture could not place h049: ");
        var bottomClaw = ShowcasePoint(PlacementPlot.Lower, 0.16);
        RequireMessage(
            _sim.TryPlayerPlace("h03T", bottomClaw.X, bottomClaw.Y, out placeMessage),
            placeMessage,
            "north skill capture could not place h03T: ");
        var topSanctum = ShowcasePoint(PlacementPlot.Upper, 0.50);
        RequireMessage(
            _sim.TryPlayerPlace("h03K", topSanctum.X, topSanctum.Y, out placeMessage),
            placeMessage,
            "north skill capture could not place h03K: ");
        var bottomWinter = ShowcasePoint(PlacementPlot.Lower, 0.50);
        RequireMessage(
            _sim.TryPlayerPlace("h03S", bottomWinter.X, bottomWinter.Y, out placeMessage),
            placeMessage,
            "north skill capture could not place h03S: ");
        // Keep one apprentice sanctum un-upgraded so the frost armor caster
        // (and its melee-retaliation freeze) is present in the showcase.
        var topSanctumWing = ShowcasePoint(PlacementPlot.Upper, 0.84);
        RequireMessage(
            _sim.TryPlayerPlace("h03K", topSanctumWing.X, topSanctumWing.Y, out placeMessage),
            placeMessage,
            "north skill capture could not place h03K wing: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h000", out placeMessage),
            placeMessage,
            "north skill capture could not place enemy h000: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h015", out placeMessage),
            placeMessage,
            "north skill capture could not place enemy h015: ");
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        RequireMessage(
            _sim.TryPlayerUpgrade("h04F", 0, out placeMessage),
            placeMessage,
            "north skill capture could not upgrade slot 0 to h04F: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h043", 1, out placeMessage),
            placeMessage,
            "north skill capture could not upgrade slot 1 to h043: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h03J", 2, out placeMessage),
            placeMessage,
            "north skill capture could not upgrade slot 2 to h03J: ");
        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        RequireMessage(
            _sim.TryPlayerUpgrade("h03W", 0, out placeMessage),
            placeMessage,
            "north skill capture could not upgrade slot 0 to h03W: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h021", 2, out placeMessage),
            placeMessage,
            "north skill capture could not upgrade slot 2 to h021: ");

        var capturedFrames = new HashSet<string>(StringComparer.Ordinal);
        var sawManaBars = false;
        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        const int skillCaptureTicks = 25 * 240;
        for (var tick = 0;
             tick < skillCaptureTicks &&
             _sim.Outcome == BattleOutcome.Ongoing &&
             (capturedFrames.Count < 5 || !sawManaBars);
             tick++)
        {
            _sim.Step();
            if (!sawManaBars &&
                _sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                    unit.MaxMana > 0 && unit.Mana < unit.MaxMana - 1e-6) >= 2)
            {
                sawManaBars = true;
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "north-08-mana-bars");
            }

            var newFrames = new List<string>();
            foreach (var fx in _sim.RecentAbilityFx)
            {
                if (fx.EventId <= seenFxId)
                {
                    continue;
                }

                seenFxId = fx.EventId;
                if (fx.Owner != FactionId.Player)
                {
                    continue;
                }

                var frame = fx.Kind switch
                {
                    AbilityFxKind.FrostArmor => "north-09-skill-frost-armor",
                    AbilityFxKind.FrostNova => "north-10-skill-frost-nova",
                    AbilityFxKind.Howl => "north-11-skill-howl",
                    AbilityFxKind.Stomp => "north-12-skill-stomp",
                    AbilityFxKind.FrostFreeze => "north-13-skill-frost-freeze",
                    _ => null,
                };
                if (frame is not null && capturedFrames.Add(frame))
                {
                    newFrames.Add(frame);
                }
            }

            foreach (var frame in newFrames)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, frame);
            }
        }

        Require(sawManaBars, "north skill capture never had two mana-using units with spent mana for the mana bar frame.");
        foreach (var frame in new[]
                 {
                     "north-09-skill-frost-armor",
                     "north-10-skill-frost-nova",
                     "north-11-skill-howl",
                     "north-12-skill-stomp",
                     "north-13-skill-frost-freeze",
                 })
        {
            Require(capturedFrames.Contains(frame), $"north skill capture never observed {frame}.");
        }

        GD.Print(
            "[BastionDuel] north skill probe skills_ok=True mana_ok=True " +
            "kinds=frost_armor,frost_nova,howl,stomp,frost_freeze tick=" + _sim.Tick);
    }

    /// <summary>
    /// Capture-only Elf showcase: verifies six-race menu cycling, the 16-cell
    /// layout (6+4+6 rows, 10 families), hidden vault card, cell hover HUD
    /// and a mixed Elf vs AI battle painted through the real UI state.
    /// </summary>
    private async Task RunElfCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("elf", directory);
        await CaptureFrameAsync(directory, "elf-00c-menu-races");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on (research unlock for high-tier units).");
        await CaptureFrameAsync(directory, "elf-00e-menu-tech-on");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(!_menuPanel.TechModeEnabled, "clicking the tech limitation cell once must switch to all-units-unlocked.");
        await CaptureFrameAsync(directory, "elf-00d-menu-tech-off");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "clicking the tech limitation cell twice must restore the default on state.");
        await MovePointerAsync(new Vector2(24, 24));
        // A changed pairing picked only through the dropdowns must reach the
        // started match; then restore the launch pairing the same way.
        await SelectRaceViaDropdownAsync(playerSide: true, "人類");
        await SelectRaceViaDropdownAsync(playerSide: false, "獸人");
        Require(
            _menuPanel.PlayerRace == "人類" && _menuPanel.EnemyRace == "獸人",
            "dropdown selections must form the human vs orc pairing.");
        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "人類" && _sim.EnemySlice.PlayerRace == "獸人",
            "starting a match must use the races picked from the dropdowns.");
        Require(_actionButtons.Length == 17, "human action bar must rebuild to 17 buttons.");

        ShowMenu();
        await WaitCaptureFramesAsync(2);
        await SelectRaceViaDropdownAsync(playerSide: true, initialPlayerRace);
        await SelectRaceViaDropdownAsync(playerSide: false, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "dropdowns must restore the launch races before the elf showcase.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "精靈" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "elf capture must start with the selected races.");
        Require(_actionButtons.Length == _slice.Buildings.Count, "elf action bar must rebuild to 16 buttons.");
        await CaptureFrameAsync(directory, "elf-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h09X"] = 0, ["h02S"] = 0, ["h00X"] = 0,
                ["h08X"] = 0, ["h08Y"] = 0, ["h02D"] = 0,
                ["h00T"] = 1, ["h03F"] = 1,
                ["h014"] = 1, ["h02Q"] = 1,
                ["h00V"] = 2, ["h070"] = 2, ["h06Y"] = 2, ["h059"] = 2, ["h00Z"] = 2, ["h005"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h09X"] = "★", ["h02S"] = "★★B", ["h00X"] = "★★A",
                ["h08X"] = "★", ["h08Y"] = "★★", ["h02D"] = "★★★",
                ["h00T"] = "★", ["h03F"] = "★★",
                ["h014"] = "★", ["h02Q"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] elf layout probe chain_layout_ok=True rows=6+4+6 families=10 connectors=6");
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "elf shop must hide the human-only vault card h012.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "elf shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, "elf-02-item-shop");
        CloseItemShop();

        var schoolIndex = ActionIndexForBuildingId("h09X");
        Require(schoolIndex >= 0, "elf slice must contain magic school h09X.");
        await HoverControlAsync(_actionButtons[schoolIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("魔法学校"),
            $"hovering the magic school cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "elf-03-cell-hover");
        foreach (var (buildingId, frame, title) in new[]
        {
            ("h00X", "elf-03b-hover-wizard", "至尊魔法塔"),
            ("h02D", "elf-03c-hover-phoenix", "凤凰居所"),
            ("h02Q", "elf-03d-hover-phantom", "幻影极光"),
            ("h059", "elf-03e-hover-temple", "正义的金色神殿"),
            ("h00Z", "elf-03f-hover-magic-city", "魔法之城"),
            ("h005", "elf-03g-hover-light-tower", "光之塔"),
        })
        {
            var hoverIndex = ActionIndexForBuildingId(buildingId);
            Require(hoverIndex >= 0, $"elf slice must contain {buildingId}.");
            await HoverControlAsync(_actionButtons[hoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(title),
                $"hovering {buildingId} must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
            await CaptureFrameAsync(directory, frame);
            await MovePointerAsync(new Vector2(960, 300));
        }

        var richSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topSchool = ShowcasePoint(PlacementPlot.Upper, 0.16);
        Require(
            _sim.TryPlayerPlace("h09X", topSchool.X, topSchool.Y, out var placeMessage),
            "elf capture could not place h09X: " + placeMessage);
        var bottomRange = ShowcasePoint(PlacementPlot.Lower, 0.16);
        Require(
            _sim.TryPlayerPlace("h08X", bottomRange.X, bottomRange.Y, out placeMessage),
            "elf capture could not place h08X: " + placeMessage);
        var topHall = ShowcasePoint(PlacementPlot.Upper, 0.50);
        Require(
            _sim.TryPlayerPlace("h00T", topHall.X, topHall.Y, out placeMessage),
            "elf capture could not place h00T: " + placeMessage);
        var bottomPhantom = ShowcasePoint(PlacementPlot.Lower, 0.50);
        Require(
            _sim.TryPlayerPlace("h014", bottomPhantom.X, bottomPhantom.Y, out placeMessage),
            "elf capture could not place h014: " + placeMessage);
        var topAcademy = ShowcasePoint(PlacementPlot.Upper, 0.84);
        Require(
            _sim.TryPlayerPlace("h00V", topAcademy.X, topAcademy.Y, out placeMessage),
            "elf capture could not place h00V: " + placeMessage);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "elf capture fixture must spawn at least one Elf unit.");
        await CaptureFrameAsync(directory, "elf-04-battle");
        for (var tick = 0; tick < 250 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "elf-05-combat");
        await ProbeShopAffordabilityAsync(directory, "elf-");
        await CaptureElfPhoenixMarkAsync(directory);
        await CaptureElfSkillShowcaseAsync(directory);
        await CaptureElfGraceReviveAsync(directory);
        GD.Print(
            "[BastionDuel] elf capture complete | frames=elf-00b-menu-race-hover,elf-00b2-menu-race-dropdown," +
            "elf-00c-menu-races,elf-00d-menu-tech-off,elf-00e-menu-tech-on," +
            "elf-01-start,elf-02-item-shop,elf-03-cell-hover," +
            "elf-03b-hover-wizard,elf-03c-hover-phoenix,elf-03d-hover-phantom," +
            "elf-03e-hover-temple,elf-03f-hover-magic-city,elf-03g-hover-light-tower," +
            "elf-04-battle,elf-05-combat,elf-06-shop-unaffordable,elf-07-shop-affordable," +
            "elf-08-mana-bars,elf-09-skill-healing-wave,elf-10-skill-sun-strike," +
            "elf-11-skill-faerie-fire,elf-12-skill-sleep,elf-13-skill-phoenix-mark," +
            "elf-13b-skill-phoenix-summon," +
            "elf-14-skill-phase-shift,elf-15-skill-sheep,elf-16-skill-beam,elf-17-skill-grace-revive");
    }

    /// <summary>
    /// Capture-only phoenix mark fixture: one phoenix line (h08X → h08Y →
    /// h02D) against two human barracks. The adept trains for 28s and the mark
    /// only lands on a ground, organic, non-legendary unit that is neither
    /// spawn-protected nor phased, so it gets a fixture of its own: in the
    /// full skill showcase the rest of the army kills the footmen at the
    /// enemy barracks before the adept ever acquires one. One frame is taken
    /// on the first mark and one when the marked footman's death summons the
    /// phoenix (n028).
    /// </summary>
    private async Task CaptureElfPhoenixMarkAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var markSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var markFixture = _gameData.WithSlice(markSlice);
        _sim = new BattleSimulation(
            markFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var range = ShowcasePoint(PlacementPlot.Upper, 0.16);
        RequireMessage(
            _sim.TryPlayerPlace("h08X", range.X, range.Y, out var placeMessage),
            placeMessage,
            "elf phoenix mark capture could not place h08X: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h000", out placeMessage),
            placeMessage,
            "elf phoenix mark capture could not place enemy h000: ");
        // A second barracks (affordable from the remaining starting gold)
        // keeps two footmen coming every 10s.
        _sim.TryIssueAction(FactionId.Enemy, "h000", out _);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        var slot = _sim.Player.Slots.First(slot => slot is not null && slot.Definition.Id == "h08X")!.SlotIndex;
        RequireMessage(
            _sim.TryPlayerUpgrade("h08Y", slot, out placeMessage),
            placeMessage,
            "elf phoenix mark capture could not upgrade to h08Y: ");
        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        RequireMessage(
            _sim.TryPlayerUpgrade("h02D", slot, out placeMessage),
            placeMessage,
            "elf phoenix mark capture could not upgrade to h02D: ");

        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        var sawMark = false;
        var sawSummon = false;
        const int markCaptureTicks = 25 * 150;
        for (var tick = 0;
             tick < markCaptureTicks && _sim.Outcome == BattleOutcome.Ongoing && !sawSummon;
             tick++)
        {
            _sim.Step();
            if (!sawMark)
            {
                foreach (var fx in _sim.RecentAbilityFx)
                {
                    if (fx.EventId <= seenFxId)
                    {
                        continue;
                    }

                    seenFxId = fx.EventId;
                    if (fx.Kind == AbilityFxKind.PhoenixMark && fx.Owner == FactionId.Player)
                    {
                        sawMark = true;
                    }
                }

                if (sawMark)
                {
                    UpdateButtons();
                    _view.QueueRedraw();
                    await CaptureFrameAsync(directory, "elf-13-skill-phoenix-mark");
                }
            }
            else if (_sim.Units.Any(unit =>
                         unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.Id == "n028"))
            {
                sawSummon = true;
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "elf-13b-skill-phoenix-summon");
            }
        }

        Require(
            sawMark,
            $"elf phoenix mark capture never observed a mark (tick={_sim.Tick} outcome={_sim.Outcome}).");
        Require(
            sawSummon,
            $"elf phoenix mark capture never observed the summoned n028 (tick={_sim.Tick} outcome={_sim.Outcome}).");
        GD.Print(
            "[BastionDuel] elf phoenix mark probe mark_ok=True summon_ok=True tick=" + _sim.Tick);
    }

    /// <summary>
    /// Capture-only Elf ability showcase: places healing-wave witches, a
    /// dream witch, a blood mage, a dragonhawk knight, a phoenix adept and a
    /// phantom elder against human footmen and gryphon riders, then steps the
    /// real simulation until the seven deterministic Elf ability effect kinds
    /// have fired. The phoenix mark and the grace-aura revive are staged in
    /// their own fixtures because this army kills the footmen at the enemy
    /// barracks before the adept acquires one and before any Elf unit dies.
    /// </summary>
    private async Task CaptureElfSkillShowcaseAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var skillSlice = _slice with { StartingGold = 9000, StartingLumber = 3600 };
        var skillFixture = _gameData.WithSlice(skillSlice);
        _sim = new BattleSimulation(
            skillFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        // Nine player buildings on the 3x3 upper and 3x2 lower plots; the
        // placement order below is the slot order used by the upgrades.
        void PlacePlayer(string buildingId, PlacementPlot plot, int row, int column)
        {
            var point = NagaPlotPoint(plot, row, column);
            RequireMessage(
                _sim.TryPlayerPlace(buildingId, point.X, point.Y, out var placeError),
                placeError,
                $"elf skill capture could not place {buildingId}: ");
        }

        PlacePlayer("h09X", PlacementPlot.Upper, 0, 0); // slot 0: witch, healing wave
        PlacePlayer("h00V", PlacementPlot.Lower, 0, 0); // slot 1: blood mage, faerie fire
        PlacePlayer("h06Y", PlacementPlot.Upper, 0, 1); // slot 2: dragonhawk knight, sun strike
        PlacePlayer("h09X", PlacementPlot.Lower, 0, 1); // slot 3: dream witch, sleep
        PlacePlayer("h08X", PlacementPlot.Upper, 0, 2); // slot 4: phoenix adept (mark staged separately)
        PlacePlayer("h014", PlacementPlot.Lower, 0, 2); // slot 5: phantom elder, phase shift
        PlacePlayer("h00Z", PlacementPlot.Upper, 1, 0); // slot 6: sheep
        PlacePlayer("h005", PlacementPlot.Upper, 1, 1); // slot 7: beam
        PlacePlayer("h059", PlacementPlot.Upper, 1, 2); // slot 8: grace aura
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h000", out var placeMessage),
            placeMessage,
            "elf skill capture could not place enemy h000: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h015", out placeMessage),
            placeMessage,
            "elf skill capture could not place enemy h015: ");
        // A second barracks (affordable from the remaining starting gold)
        // keeps two footmen coming every 10s.
        _sim.TryIssueAction(FactionId.Enemy, "h000", out _);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        RequireMessage(
            _sim.TryPlayerUpgrade("h02S", 3, out placeMessage),
            placeMessage,
            "elf skill capture could not upgrade slot 3 to h02S: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h08Y", 4, out placeMessage),
            placeMessage,
            "elf skill capture could not upgrade slot 4 to h08Y: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h02Q", 5, out placeMessage),
            placeMessage,
            "elf skill capture could not upgrade slot 5 to h02Q: ");
        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        // h059 already holds the single starting food slot, so buy one more
        // before raising the legendary phoenix adept in the same showcase.
        RequireMessage(
            _sim.TryPlayerBuyFoodIncrease(out placeMessage),
            placeMessage,
            "elf skill capture could not buy food for h02D: ");
        RequireMessage(
            _sim.TryPlayerUpgrade("h02D", 4, out placeMessage),
            placeMessage,
            "elf skill capture could not upgrade slot 4 to h02D: ");

        var capturedFrames = new HashSet<string>(StringComparer.Ordinal);
        var sawManaBars = false;
        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        var requiredFrames = new[]
        {
            "elf-09-skill-healing-wave",
            "elf-10-skill-sun-strike",
            "elf-11-skill-faerie-fire",
            "elf-12-skill-sleep",
            "elf-14-skill-phase-shift",
            "elf-15-skill-sheep",
            "elf-16-skill-beam",
        };
        const int skillCaptureTicks = 25 * 300;
        for (var tick = 0;
             tick < skillCaptureTicks &&
             _sim.Outcome == BattleOutcome.Ongoing &&
             (requiredFrames.Any(frame => !capturedFrames.Contains(frame)) || !sawManaBars);
             tick++)
        {
            _sim.Step();
            if (!sawManaBars &&
                _sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                    unit.MaxMana > 0 && unit.Mana < unit.MaxMana - 1e-6) >= 2)
            {
                sawManaBars = true;
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "elf-08-mana-bars");
            }

            var newFrames = new List<string>();
            foreach (var fx in _sim.RecentAbilityFx)
            {
                if (fx.EventId <= seenFxId)
                {
                    continue;
                }

                seenFxId = fx.EventId;
                if (fx.Owner != FactionId.Player)
                {
                    continue;
                }

                var frame = fx.Kind switch
                {
                    AbilityFxKind.HealingWave => "elf-09-skill-healing-wave",
                    AbilityFxKind.SunStrike => "elf-10-skill-sun-strike",
                    AbilityFxKind.FaerieFire => "elf-11-skill-faerie-fire",
                    AbilityFxKind.Sleep => "elf-12-skill-sleep",
                    AbilityFxKind.PhaseShift => "elf-14-skill-phase-shift",
                    AbilityFxKind.Sheep => "elf-15-skill-sheep",
                    AbilityFxKind.Beam => "elf-16-skill-beam",
                    _ => null,
                };
                if (frame is not null && capturedFrames.Add(frame))
                {
                    newFrames.Add(frame);
                }
            }

            foreach (var frame in newFrames)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, frame);
            }
        }

        Require(sawManaBars, "elf skill capture never had two mana-using units with spent mana for the mana bar frame.");
        foreach (var frame in requiredFrames)
        {
            Require(
                capturedFrames.Contains(frame),
                $"elf skill capture never observed {frame} (tick={_sim.Tick} outcome={_sim.Outcome}).");
        }

        GD.Print(
            "[BastionDuel] elf skill probe skills_ok=True mana_ok=True " +
            "kinds=healing_wave,sun_strike,faerie_fire,sleep,phase_shift,sheep,beam tick=" +
            _sim.Tick);
    }

    /// <summary>
    /// Capture-only grace-aura fixture: one Golden Temple (h059) and one
    /// archer line (h08X) against two human barracks. The revive is a 15% roll
    /// per death, so it gets a fixture of its own: the showcase army never
    /// loses a unit there. With seed 2 the first death revives at tick 787.
    /// </summary>
    private async Task CaptureElfGraceReviveAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var graceSlice = _slice with { StartingGold = 9000, StartingLumber = 3600 };
        var graceFixture = _gameData.WithSlice(graceSlice);
        _sim = new BattleSimulation(
            graceFixture,
            FirstSeed + 1,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        // h059 takes the single starting food slot; the archer line is the
        // only unit source, so every death is an archer death the temple rolls on.
        var temple = ShowcasePoint(PlacementPlot.Upper, 0.16);
        RequireMessage(
            _sim.TryPlayerPlace("h059", temple.X, temple.Y, out var placeMessage),
            placeMessage,
            "elf grace revive capture could not place h059: ");
        var archers = ShowcasePoint(PlacementPlot.Upper, 0.60);
        RequireMessage(
            _sim.TryPlayerPlace("h08X", archers.X, archers.Y, out placeMessage),
            placeMessage,
            "elf grace revive capture could not place h08X: ");
        RequireMessage(
            _sim.TryIssueAction(FactionId.Enemy, "h000", out placeMessage),
            placeMessage,
            "elf grace revive capture could not place enemy h000: ");
        // A second barracks (affordable from the remaining starting gold)
        // keeps two footmen coming every 10s.
        _sim.TryIssueAction(FactionId.Enemy, "h000", out _);
        UpdateButtons();
        _view.QueueRedraw();

        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        var sawRevive = false;
        const int graceCaptureTicks = 25 * 150;
        for (var tick = 0;
             tick < graceCaptureTicks && _sim.Outcome == BattleOutcome.Ongoing && !sawRevive;
             tick++)
        {
            _sim.Step();
            foreach (var fx in _sim.RecentAbilityFx)
            {
                if (fx.EventId <= seenFxId)
                {
                    continue;
                }

                seenFxId = fx.EventId;
                if (fx.Kind == AbilityFxKind.GraceRevive && fx.Owner == FactionId.Player)
                {
                    sawRevive = true;
                }
            }

            if (sawRevive)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "elf-17-skill-grace-revive");
            }
        }

        Require(
            sawRevive,
            $"elf grace revive capture never observed a revive (tick={_sim.Tick} outcome={_sim.Outcome}).");
        GD.Print("[BastionDuel] elf grace revive probe grace_ok=True tick=" + _sim.Tick);
    }

    /// <summary>
    /// Capture-only Naga showcase: seven-race menu cycling, the 16-cell
    /// (6+4+6) bar layout, non-placeholder badges/tags, shop and hover HUDs,
    /// a live battle, the seven Naga ability effect kinds in a dedicated
    /// fixture, plus a deterministic hydra three-generation split and murloc
    /// double-spawn probe. No pixel-art assumptions (P0 vector fallback).
    /// </summary>
    private async Task RunNagaCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("naga", directory);
        await CaptureFrameAsync(directory, "naga-00c-menu-races");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on (research unlock for high-tier units).");
        await CaptureFrameAsync(directory, "naga-00e-menu-tech-on");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(!_menuPanel.TechModeEnabled, "clicking the tech limitation cell once must switch to all-units-unlocked.");
        await CaptureFrameAsync(directory, "naga-00d-menu-tech-off");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "clicking the tech limitation cell twice must restore the default on state.");
        await MovePointerAsync(new Vector2(24, 24));

        // Dropdown-only pairing naga vs night elf must reach the real match.
        await SelectRaceViaDropdownAsync(playerSide: true, "納迦");
        await SelectRaceViaDropdownAsync(playerSide: false, "夜精靈");
        Require(
            _menuPanel.PlayerRace == "納迦" && _menuPanel.EnemyRace == "夜精靈",
            "dropdown selections must form the naga vs night elf pairing.");
        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "納迦" && _sim.EnemySlice.PlayerRace == "夜精靈",
            "starting a match must use the dropdown-picked naga vs night elf slices.");
        Require(_actionButtons.Length == 16, "naga action bar must rebuild to 16 buttons.");

        ShowMenu();
        await WaitCaptureFramesAsync(2);
        await SelectRaceViaDropdownAsync(playerSide: true, initialPlayerRace);
        await SelectRaceViaDropdownAsync(playerSide: false, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "dropdowns must restore the launch races before the naga showcase.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "納迦" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "naga capture must start with the selected races.");
        Require(_actionButtons.Length == 16, "naga action bar must rebuild to 16 buttons.");
        foreach (var buildingId in _slice.Buildings)
        {
            Require(
                ProductionHudCatalog.ShortTagFor(buildingId) != "建筑" &&
                ProductionHudCatalog.EmblemFor(buildingId) != "建",
                $"naga building {buildingId} must use a specific card tag and emblem, not the generic fallback.");
            Require(
                UiLayout.ProductionActionFamily(buildingId) != UiKit.ActionFamily.Default,
                $"naga building {buildingId} must use a specific production action family colour.");
        }

        await CaptureFrameAsync(directory, "naga-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h00H"] = 0, ["h020"] = 0, ["h022"] = 0,
                ["h00J"] = 0, ["h02X"] = 0, ["h05F"] = 0,
                ["h01B"] = 1, ["h02W"] = 1,
                ["h00F"] = 1, ["h032"] = 1,
                ["h01Z"] = 2, ["h01Y"] = 2, ["h00G"] = 2, ["h00I"] = 2, ["h00N"] = 2, ["h00M"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h00H"] = "★", ["h020"] = "★★", ["h022"] = "★★★",
                ["h00J"] = "★", ["h02X"] = "★★A", ["h05F"] = "★★B",
                ["h01B"] = "★", ["h02W"] = "★★",
                ["h00F"] = "★", ["h032"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] naga layout probe chain_layout_ok=True rows=6+4+6 families=10 connectors=6 either=1");

        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "naga shop must hide the human-only vault card.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "naga shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, "naga-02-item-shop");
        CloseItemShop();

        var fountainIndex = ActionIndexForBuildingId("h01Z");
        Require(fountainIndex >= 0, "naga slice must contain naga fountain.");
        await HoverControlAsync(_actionButtons[fountainIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("娜迦之泉"),
            $"hovering the naga fountain cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "naga-03-cell-hover");
        foreach (var (buildingId, frame, title) in new[]
        {
            ("h05F", "naga-03b-hover-hydra", "勒奈喷泉"),
            ("h022", "naga-03c-hover-murloc", "鱼人要塞"),
            ("h02W", "naga-03d-hover-turtle", "海龟神殿"),
            ("h00G", "naga-03e-hover-coral", "珊瑚雕像"),
            ("h00I", "naga-03f-hover-pyramid", "古代金字塔"),
            ("h00N", "naga-03g-hover-tidal", "潮汐卫士"),
            ("h00M", "naga-03h-hover-siren", "塞壬神谕"),
        })
        {
            var hoverIndex = ActionIndexForBuildingId(buildingId);
            Require(hoverIndex >= 0, $"naga slice must contain {buildingId}.");
            await HoverControlAsync(_actionButtons[hoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(title),
                $"hovering {buildingId} must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
            await CaptureFrameAsync(directory, frame);
            await MovePointerAsync(new Vector2(960, 300));
        }

        var richSlice = _slice with { StartingGold = 6000, StartingLumber = 3000 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        foreach (var (id, plot, row, col) in new[]
        {
            ("h01Z", PlacementPlot.Upper, 0, 0),
            ("h01Y", PlacementPlot.Upper, 0, 1),
            ("h00F", PlacementPlot.Upper, 0, 2),
            ("h00G", PlacementPlot.Lower, 0, 0),
        })
        {
            var point = NagaPlotPoint(plot, row, col);
            Require(
                _sim.TryPlayerPlace(id, point.X, point.Y, out var placeError),
                $"naga capture could not place {id}: " + placeError);
        }

        UpdateButtons();
        _view.QueueRedraw();
        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "naga capture fixture must spawn at least one Naga unit.");
        await CaptureFrameAsync(directory, "naga-04-battle");
        for (var tick = 0; tick < 250 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "naga-05-combat");
        await ProbeShopAffordabilityAsync(directory, "naga-");
        await CaptureNagaSkillShowcaseAsync(directory);
        await CaptureNagaSplitAndDoubleSpawnAsync(directory);
        GD.Print(
            "[BastionDuel] naga capture complete | showcase=" +
            "naga-01-start,naga-02-item-shop,naga-03-cell-hover,naga-04-battle,naga-05-combat,12/13-shop," +
            "naga-08-mana-bars,naga-09-fx-purge,naga-10-fx-summon,naga-11-fx-mana-shield," +
            "naga-12-fx-carapace-orb,naga-13-fx-pyramid,naga-14-fx-tidal-wave,naga-15-fx-charm," +
            "naga-16-hydra-split,naga-17-hydra-split-third,naga-18-murloc-double");
    }

    private Vector2 NagaPlotPoint(PlacementPlot plot, int row, int column)
    {
        var placement = _slice.BuildingPlacement;
        var zone = _sim.GetPlacementZone(FactionId.Player, plot);
        var usable = zone.Width - placement.Width;
        return new Vector2(
            (float)(zone.X + placement.Width * 0.5 + usable * column / 2.0),
            (float)(zone.Y + placement.Height * (row + 0.5)));
    }

    private Task RunChaosCaptureAsync(string directory) =>
        RunNewRaceCaptureAsync(
            directory,
            prefix: "chaos",
            raceId: "混亂",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h01I"] = 0, ["h026"] = 0, ["h02T"] = 0,
                ["h01D"] = 0, ["h03G"] = 0, ["h01X"] = 0,
                ["h01C"] = 1, ["h01P"] = 1, ["h009"] = 1, ["h02V"] = 1,
                ["h025"] = 2, ["h007"] = 2, ["h05I"] = 2,
                ["h01M"] = 2, ["h01F"] = 2, ["h01E"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h026"] = "★★A", ["h02T"] = "★★B",
                ["h03G"] = "★★", ["h01X"] = "★★★",
                ["h01P"] = "★★", ["h02V"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 1,
            firstHoverId: "h01M",
            firstHoverTitle: "噩梦方尖碑",
            new[]
            {
                ("h01P", "chaos-03b-hover-empress", "幻惑深渊"),
                ("h05I", "chaos-03c-hover-666", "恶魔之地"),
                ("h01F", "chaos-03d-hover-volcano", "火山"),
                ("h01E", "chaos-03e-hover-tower", "毁灭之塔"),
                ("h026", "chaos-03f-hover-hunter", "恶魔猎人"),
            },
            new[]
            {
                ("h01D", PlacementPlot.Upper, 0, 0),
                ("h01I", PlacementPlot.Upper, 0, 1),
                ("h009", PlacementPlot.Upper, 0, 2),
                ("h01F", PlacementPlot.Lower, 0, 0),
            });

    private Task RunUndeadCaptureAsync(string directory) =>
        RunNewRaceCaptureAsync(
            directory,
            prefix: "undead",
            raceId: "不死",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h01K"] = 0, ["h04B"] = 0, ["h055"] = 0,
                ["h01N"] = 0, ["h054"] = 0, ["h02C"] = 0,
                ["h01R"] = 0, ["h04Z"] = 0, ["h03M"] = 0,
                ["h01T"] = 2, ["h01L"] = 2, ["h01S"] = 2, ["h01O"] = 2,
                ["h01Q"] = 2, ["h056"] = 2, ["h00A"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h04B"] = "★★", ["h055"] = "★★★",
                ["h054"] = "★★", ["h02C"] = "★★★",
                ["h04Z"] = "★★", ["h03M"] = "★★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 3,
            expectedConnectors: 6,
            expectedEitherConnectors: 0,
            firstHoverId: "h00A",
            firstHoverTitle: "死亡坑",
            new[]
            {
                ("h055", "undead-03b-hover-lich", "亡灵高塔"),
                ("h02C", "undead-03c-hover-dracula", "墓地之巅"),
                ("h01Q", "undead-03d-hover-decay", "腐朽之城"),
                ("h056", "undead-03e-hover-skull", "骷髅神殿"),
                ("h01S", "undead-03f-hover-dragon", "龙之墓"),
            },
            new[]
            {
                ("h01K", PlacementPlot.Upper, 0, 0),
                ("h01N", PlacementPlot.Upper, 0, 1),
                ("h01T", PlacementPlot.Upper, 0, 2),
                ("h056", PlacementPlot.Lower, 0, 0),
            });

    private Task RunFallenCaptureAsync(string directory) =>
        RunNewRaceCaptureAsync(
            directory,
            prefix: "fallen",
            raceId: "墮落",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h04V"] = 0, ["h04W"] = 0, ["h09Y"] = 0,
                ["h04Q"] = 0, ["h04P"] = 0, ["h01W"] = 0,
                ["h04O"] = 1, ["h04M"] = 1, ["h04L"] = 1, ["h04N"] = 1,
                ["h04U"] = 2, ["h04S"] = 2, ["n01J"] = 2,
                ["h04T"] = 2, ["h04R"] = 2, ["h04K"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h04W"] = "★★", ["h09Y"] = "★★★",
                ["h04P"] = "★★", ["h01W"] = "★★★",
                ["h04M"] = "★★", ["h04N"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 0,
            firstHoverId: "h04R",
            firstHoverTitle: "遗忘触手",
            new[]
            {
                ("h09Y", "fallen-03b-hover-annihilator", "歼灭堕落古树"),
                ("h01W", "fallen-03c-hover-hellfire", "地狱之堡垒"),
                ("n01J", "fallen-03d-hover-wood", "虚空神木"),
                ("h04T", "fallen-03e-hover-eye", "腐败之眼"),
                ("h04K", "fallen-03f-hover-well", "痛苦之井"),
            },
            new[]
            {
                ("h04V", PlacementPlot.Upper, 0, 0),
                ("h04Q", PlacementPlot.Upper, 0, 1),
                ("h04L", PlacementPlot.Upper, 0, 2),
                ("h04R", PlacementPlot.Lower, 0, 0),
            });

    private async Task RunNewRaceCaptureAsync(
        string directory,
        string prefix,
        string raceId,
        Dictionary<string, int> expectedRows,
        Dictionary<string, string> expectedBadges,
        int expectedFamilies,
        int expectedChainedFamilies,
        int expectedConnectors,
        int expectedEitherConnectors,
        string firstHoverId,
        string firstHoverTitle,
        (string Id, string Frame, string Title)[] extraHovers,
        (string Id, PlacementPlot Plot, int Row, int Col)[] placements)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync(prefix, directory);
        await CaptureFrameAsync(directory, prefix + "-00c-menu-races");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on (research unlock for high-tier units).");
        await CaptureFrameAsync(directory, prefix + "-00e-menu-tech-on");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(!_menuPanel.TechModeEnabled, "clicking the tech limitation cell once must switch to all-units-unlocked.");
        await CaptureFrameAsync(directory, prefix + "-00d-menu-tech-off");
        await ClickControlAsync(_menuPanel.TechModeButton);
        Require(_menuPanel.TechModeEnabled, "clicking the tech limitation cell twice must restore the default on state.");
        await MovePointerAsync(new Vector2(24, 24));

        await SelectRaceViaDropdownAsync(playerSide: true, raceId);
        await SelectRaceViaDropdownAsync(playerSide: false, "夜精靈");
        Require(
            _menuPanel.PlayerRace == raceId && _menuPanel.EnemyRace == "夜精靈",
            "dropdown selections must form the new race vs night elf pairing.");
        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == raceId && _sim.EnemySlice.PlayerRace == "夜精靈",
            "starting a match must use the dropdown-picked slices.");
        Require(_actionButtons.Length == 16, "new race action bar must rebuild to 16 buttons.");

        ShowMenu();
        await WaitCaptureFramesAsync(2);
        await SelectRaceViaDropdownAsync(playerSide: true, initialPlayerRace);
        await SelectRaceViaDropdownAsync(playerSide: false, initialEnemyRace);
        Require(
            _menuPanel.PlayerRace == initialPlayerRace && _menuPanel.EnemyRace == initialEnemyRace,
            "dropdowns must restore the launch races before the showcase.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == raceId && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "new race capture must start with the selected races.");
        Require(_actionButtons.Length == 16, "new race action bar must rebuild to 16 buttons.");
        foreach (var buildingId in _slice.Buildings)
        {
            Require(
                ProductionHudCatalog.ShortTagFor(buildingId) != "建筑" &&
                ProductionHudCatalog.EmblemFor(buildingId) != "建",
                $"building {buildingId} must use a specific card tag and emblem, not the generic fallback.");
            Require(
                UiLayout.ProductionActionFamily(buildingId) != UiKit.ActionFamily.Default,
                $"building {buildingId} must use a specific production action family colour.");
        }

        await CaptureFrameAsync(directory, prefix + "-01-start");
        RequireProductionBarLayout(
            expectedRows,
            expectedBadges,
            expectedFamilies,
            expectedChainedFamilies,
            expectedConnectors,
            expectedEitherConnectors);
        GD.Print($"[BastionDuel] {prefix} layout probe chain_layout_ok=True");

        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "new race shop must hide the human-only vault card.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "new race shop nuclear launcher visibility must match nuclear mode.");
        await CaptureFrameAsync(directory, prefix + "-02-item-shop");
        CloseItemShop();

        var firstIndex = ActionIndexForBuildingId(firstHoverId);
        Require(firstIndex >= 0, "slice must contain the first hover building.");
        await HoverControlAsync(_actionButtons[firstIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(firstHoverTitle),
            $"hovering {firstHoverTitle} must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, prefix + "-03-cell-hover");
        foreach (var (buildingId, frame, title) in extraHovers)
        {
            var hoverIndex = ActionIndexForBuildingId(buildingId);
            Require(hoverIndex >= 0, $"slice must contain building at index {hoverIndex}.");
            await HoverControlAsync(_actionButtons[hoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains(title),
                $"hovering must show floating HUD '{title}', got '{_hoverHud.CurrentTitle}'.");
            await CaptureFrameAsync(directory, frame);
            await MovePointerAsync(new Vector2(960, 300));
        }

        var richSlice = _slice with { StartingGold = 6000, StartingLumber = 3000 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        foreach (var (id, plot, row, col) in placements)
        {
            var point = NagaPlotPoint(plot, row, col);
            Require(
                _sim.TryPlayerPlace(id, point.X, point.Y, out var placeError),
                $"new race capture could not place a building: " + placeError);
        }

        UpdateButtons();
        _view.QueueRedraw();
        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "new race capture fixture must spawn units.");
        await CaptureFrameAsync(directory, prefix + "-04-battle");
        for (var tick = 0; tick < 250 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, prefix + "-05-combat");
        await ProbeShopAffordabilityAsync(directory, prefix + "-");
        GD.Print($"[BastionDuel] {prefix} capture complete");
    }

    /// <summary>
    /// Deterministic seven-kind Naga ability FX fixture: naga queen (purge +
    /// summon), swamp pond to bog (mana shield) and turtle pool to shrine
    /// (carapace orb) plus the four functional buildings. Steps the real
    /// simulation and captures the first frame for each player FX kind.
    /// </summary>
    private async Task CaptureNagaSkillShowcaseAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var skillSlice = _slice with { StartingGold = 12000, StartingLumber = 6000 };
        var skillFixture = _gameData.WithSlice(skillSlice);
        _sim = new BattleSimulation(
            skillFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var placement = _slice.BuildingPlacement;
        Vector2 PlotPoint(PlacementPlot plot, int row, int column)
        {
            var zone = _sim.GetPlacementZone(FactionId.Player, plot);
            var usable = zone.Width - placement.Width;
            return new Vector2(
                (float)(zone.X + placement.Width * 0.5 + usable * column / 2.0),
                (float)(zone.Y + placement.Height * (row + 0.5)));
        }

        void PlacePlayer(string buildingId, PlacementPlot plot, int row, int column)
        {
            var point = PlotPoint(plot, row, column);
            RequireMessage(
                _sim.TryPlayerPlace(buildingId, point.X, point.Y, out var placeError),
                placeError,
                $"naga skill capture could not place {buildingId}: ");
        }

        PlacePlayer("h01Z", PlacementPlot.Upper, 0, 0);
        PlacePlayer("h00J", PlacementPlot.Upper, 0, 1);
        PlacePlayer("h01B", PlacementPlot.Upper, 0, 2);
        PlacePlayer("h00G", PlacementPlot.Lower, 0, 0);
        PlacePlayer("h00I", PlacementPlot.Lower, 0, 1);
        PlacePlayer("h00N", PlacementPlot.Lower, 0, 2);
        PlacePlayer("h00M", PlacementPlot.Upper, 1, 0);

        foreach (var enemyBuilding in new[] { "h000", "h000", "h000" })
        {
            RequireMessage(
                _sim.TryIssueAction(FactionId.Enemy, enemyBuilding, out var placeMessage),
                placeMessage,
                $"naga skill capture could not place enemy {enemyBuilding}: ");
        }

        for (var tick = 0; tick < 75; tick++)
        {
            _sim.Step();
        }

        var bogSlot = _sim.Player.Slots.First(s => s is not null && s.Definition.Id == "h00J")!.SlotIndex;
        RequireMessage(
            _sim.TryPlayerUpgrade("h02X", bogSlot, out var upgradeMessage),
            upgradeMessage,
            "naga skill capture could not upgrade swamp pond to bog: ");
        var shrineSlot = _sim.Player.Slots.First(s => s is not null && s.Definition.Id == "h01B")!.SlotIndex;
        RequireMessage(
            _sim.TryPlayerUpgrade("h02W", shrineSlot, out upgradeMessage),
            upgradeMessage,
            "naga skill capture could not upgrade turtle pool to shrine: ");
        UpdateButtons();
        _view.QueueRedraw();

        var frameByKind = new Dictionary<AbilityFxKind, string>
        {
            [AbilityFxKind.NagaPurge] = "naga-09-fx-purge",
            [AbilityFxKind.NagaSummon] = "naga-10-fx-summon",
            [AbilityFxKind.NagaManaShield] = "naga-11-fx-mana-shield",
            [AbilityFxKind.NagaCarapaceOrb] = "naga-12-fx-carapace-orb",
            [AbilityFxKind.NagaPyramid] = "naga-13-fx-pyramid",
            [AbilityFxKind.NagaTidalWave] = "naga-14-fx-tidal-wave",
            [AbilityFxKind.NagaCharm] = "naga-15-fx-charm",
        };
        var capturedFrames = new HashSet<string>(StringComparer.Ordinal);
        var sawManaBars = false;
        var seenFxId = _sim.RecentAbilityFx.Count == 0 ? 0 : _sim.RecentAbilityFx[^1].EventId;
        const int skillCaptureTicks = 25 * 300;
        for (var tick = 0;
             tick < skillCaptureTicks &&
             _sim.Outcome == BattleOutcome.Ongoing &&
             (capturedFrames.Count < frameByKind.Count || !sawManaBars);
             tick++)
        {
            _sim.Step();
            if (!sawManaBars &&
                _sim.Units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player &&
                    unit.MaxMana > 0 && unit.Mana < unit.MaxMana - 1e-6) >= 2)
            {
                sawManaBars = true;
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, "naga-08-mana-bars");
            }

            var newFrames = new List<string>();
            foreach (var fx in _sim.RecentAbilityFx)
            {
                if (fx.EventId <= seenFxId)
                {
                    continue;
                }

                seenFxId = fx.EventId;
                if (fx.Owner == FactionId.Player &&
                    frameByKind.TryGetValue(fx.Kind, out var frame) &&
                    capturedFrames.Add(frame))
                {
                    newFrames.Add(frame);
                }
            }

            foreach (var frame in newFrames)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, frame);
            }
        }

        Require(sawManaBars, "naga skill capture never had two mana-using units with spent mana.");
        foreach (var frame in frameByKind.Values)
        {
            Require(
                capturedFrames.Contains(frame),
                $"naga skill capture never observed {frame} (tick={_sim.Tick} outcome={_sim.Outcome}).");
        }

        GD.Print(
            "[BastionDuel] naga skill probe skills_ok=True mana_ok=True " +
            "kinds=purge,summon,mana_shield,carapace_orb,pyramid,tidal_wave,charm tick=" + _sim.Tick);
    }

    /// <summary>
    /// Dedicated fixture for mechanics that are easy to mask in a big army:
    /// fish double spawn (two murlocs per training) and the three-generation
    /// hydra death-split chain (ancient hydra -> 2 hydras -> 2 small hydras each).
    /// </summary>
    private async Task CaptureNagaSplitAndDoubleSpawnAsync(string directory)
    {
        static void RequireMessage(bool ok, string message, string prefix)
        {
            Require(ok, prefix + message);
        }

        var splitSlice = _slice with { StartingGold = 12000, StartingLumber = 6000 };
        var splitFixture = _gameData.WithSlice(splitSlice);
        _sim = new BattleSimulation(
            splitFixture,
            FirstSeed,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: "人類");
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var murlocPoint = NagaPlotPoint(PlacementPlot.Lower, 0, 0);
        RequireMessage(
            _sim.TryPlayerPlace("h00H", murlocPoint.X, murlocPoint.Y, out var placeMessage),
            placeMessage,
            "naga split capture could not place murloc hut: ");
        var hydraPoint = NagaPlotPoint(PlacementPlot.Upper, 0, 0);
        RequireMessage(
            _sim.TryPlayerPlace("h00J", hydraPoint.X, hydraPoint.Y, out placeMessage),
            placeMessage,
            "naga split capture could not place swamp pond: ");

        for (var tick = 0; tick < 50; tick++)
        {
            _sim.Step();
        }

        var pondSlot = _sim.Player.Slots.First(s => s is not null && s.Definition.Id == "h00J")!.SlotIndex;
        RequireMessage(
            _sim.TryPlayerUpgrade("h05F", pondSlot, out placeMessage),
            placeMessage,
            "naga split capture could not upgrade to lerai fountain: ");
        UpdateButtons();
        _view.QueueRedraw();

        // Ancient hydra is a strong splash unit that crushes ordinary infantry
        // waves without dying, which would end the match before any split.
        // Cull freshly spawned hydra bodies via the real DamageUnit pipeline
        // (capture-only probe) so death callbacks and the real split queue run.
        var damageMethod = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(UnitState), typeof(double), typeof(FactionId), typeof(UnitState) },
            modifiers: null)!;
        var protectionProperty = typeof(UnitState).GetProperty(nameof(UnitState.SpawnProtectionTicksRemaining))!;
        var culledIds = new HashSet<long>();

        var capturedFrames = new HashSet<string>(StringComparer.Ordinal);
        const int splitCaptureTicks = 25 * 240;
        for (var tick = 0;
             tick < splitCaptureTicks &&
             _sim.Outcome == BattleOutcome.Ongoing &&
             capturedFrames.Count < 3;
             tick++)
        {
            _sim.Step();
            var playerAlive = _sim.Units
                .Where(unit => unit.IsAlive && unit.Owner == FactionId.Player)
                .ToList();
            var newFrames = new List<string>();
            var capturedFirstSplitNow = false;
            if (playerAlive.Any(unit => unit.Definition.Id == "n01Q") &&
                capturedFrames.Add("naga-16-hydra-split"))
            {
                newFrames.Add("naga-16-hydra-split");
                capturedFirstSplitNow = true;
            }

            if (playerAlive.Any(unit => unit.Definition.Id == "n01R") &&
                capturedFrames.Add("naga-17-hydra-split-third"))
            {
                newFrames.Add("naga-17-hydra-split-third");
            }

            if (playerAlive.Count(unit => unit.Definition.Id == "n003") >= 2 &&
                capturedFrames.Add("naga-18-murloc-double"))
            {
                newFrames.Add("naga-18-murloc-double");
            }

            foreach (var frame in newFrames)
            {
                UpdateButtons();
                _view.QueueRedraw();
                await CaptureFrameAsync(directory, frame);
            }

            if (capturedFirstSplitNow)
            {
                continue;
            }

            foreach (var unit in playerAlive)
            {
                if (!unit.IsAlive ||
                    (unit.Definition.Id != "n01P" && unit.Definition.Id != "n01Q") ||
                    !culledIds.Add(unit.InstanceId))
                {
                    continue;
                }

                protectionProperty.SetValue(unit, 0);
                damageMethod.Invoke(_sim, new object?[] { unit, unit.MaxHp * 10.0, FactionId.Enemy, null });
            }
        }

        foreach (var frame in new[]
        {
            "naga-16-hydra-split", "naga-17-hydra-split-third", "naga-18-murloc-double",
        })
        {
            Require(
                capturedFrames.Contains(frame),
                $"naga split/double capture never observed {frame} (tick={_sim.Tick} outcome={_sim.Outcome}).");
        }

        GD.Print(
            "[BastionDuel] naga split probe split_chain_ok=True murloc_double_ok=True tick=" + _sim.Tick);
    }

    /// <summary>
    /// Capture-only mechanical showcase: verifies six-race menu cycling,
    /// the 17-cell layout (4+8+5 rows, legend beside row 0), exclusive shop
    /// cards, cell hover HUD and a mixed 機械 vs AI battle painted through
    /// the real UI state.
    /// </summary>
    private async Task RunMechanicalCaptureAsync(string directory)
    {
        Require(_menuPanel.PlayerRace == _playerRace, "menu player race must match the launch argument.");
        var initialPlayerRace = _menuPanel.PlayerRace;
        var initialEnemyRace = _menuPanel.EnemyRace;
        await ProbeRaceDropdownsAsync("mech", directory);
        await CaptureFrameAsync(directory, "mech-00c-menu-races");
        // 17 (human) -> 13 (night elf) -> 17 (mechanical) bar rebuild before the match.
        ApplySelectedRaces("人類", initialEnemyRace);
        Require(_actionButtons.Length == 17, "human action bar must rebuild to 17 buttons.");
        ApplySelectedRaces("夜精靈", initialEnemyRace);
        Require(
            _actionButtons.Length == _gameData.GetRaceSlice("夜精靈").Buildings.Count,
            "nightelf action bar must rebuild to 13 buttons.");
        ApplySelectedRaces(initialPlayerRace, initialEnemyRace);
        Require(_actionButtons.Length == _slice.Buildings.Count, "mechanical action bar must rebuild to 17 buttons.");

        _nextSeed = FirstSeed;
        StartMatch();
        Require(
            _sim.PlayerSlice.PlayerRace == "機械" && _sim.EnemySlice.PlayerRace == initialEnemyRace,
            "mechanical capture must start with the selected races.");
        await CaptureFrameAsync(directory, "mech-01-start");
        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h05X"] = 0, ["h09I"] = 0, ["h09B"] = 0, ["h09H"] = 0,
                ["h05T"] = 1, ["h09P"] = 1, ["h05J"] = 1, ["h09L"] = 1,
                ["h05V"] = 1, ["h097"] = 1, ["h06J"] = 1, ["h05R"] = 1,
                ["h05U"] = 2, ["h05M"] = 2, ["h05L"] = 2, ["h09T"] = 2, ["h069"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h05X"] = "★", ["h09B"] = "★★A", ["h09I"] = "★★B", ["h09H"] = "★★★",
                ["h09P"] = "★★", ["h09L"] = "★★", ["h097"] = "★★", ["h05R"] = "★★",
            },
            expectedFamilies: 10,
            expectedChainedFamilies: 5,
            expectedConnectors: 7,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] mech layout probe chain_layout_ok=True rows=4+8+5 families=10 connectors=7");
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(!_itemShopPanel.ItemButtons["h012"].Visible, "mechanical shop must hide the human-only vault card h012.");
        Require(_itemShopPanel.ItemButtons["I00B"].Visible == _sim.IsNuclearModeEnabled, "mechanical shop nuclear launcher visibility must match nuclear mode.");
        Require(
            _itemShopPanel.ItemButtons.ContainsKey("I0M1") && _itemShopPanel.ItemButtons["I0M1"].Visible &&
            _itemShopPanel.ItemButtons.ContainsKey("I0M2") && _itemShopPanel.ItemButtons["I0M2"].Visible,
            "mechanical shop must show its two exclusive cards I0M1 and I0M2.");
        await CaptureFrameAsync(directory, "mech-02-item-shop");
        CloseItemShop();

        var rifleIndex = ActionIndexForBuildingId("h05T");
        Require(rifleIndex >= 0, "mechanical slice must contain fire rifle post h05T.");
        await HoverControlAsync(_actionButtons[rifleIndex]);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Contains("火枪驻地"),
            $"hovering the fire rifle post cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "mech-03-cell-hover");
        await MovePointerAsync(new Vector2(960, 300));

        // Hover all 17 production cells (13 unit lines + 4 functional
        // buildings) so each tooltip is checked at the capture resolution.
        var hoveredCells = 0;
        var hoveredUnitLines = 0;
        foreach (var cell in _productionLayout!.Cells.OrderBy(cell => cell.ActionIndex))
        {
            await HoverControlAsync(_actionButtons[cell.ActionIndex]);
            var buildingDefinition = _gameData.GetBuilding(cell.BuildingId);
            var expectedTitle = ZhHans.Simplify(buildingDefinition.Name);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle == expectedTitle,
                $"hovering mechanical cell {cell.BuildingId} must show '{expectedTitle}', got '{_hoverHud.CurrentTitle}'.");
            var viewportSize = GetViewport().GetVisibleRect().Size;
            var hudRect = _hoverHud.GetGlobalRect();
            Require(
                hudRect.Position.X >= -0.01f && hudRect.Position.Y >= -0.01f &&
                hudRect.End.X <= viewportSize.X + 0.01f && hudRect.End.Y <= viewportSize.Y + 0.01f,
                $"mechanical cell HUD {cell.BuildingId} must stay inside {viewportSize}, got {hudRect}.");
            await CaptureFrameAsync(directory, $"mech-cell-{cell.ActionIndex + 1:00}-{cell.BuildingId}");
            hoveredCells++;
            if (buildingDefinition.SpawnUnitId is not null)
            {
                hoveredUnitLines++;
            }
        }

        Require(hoveredCells == 17, $"mechanical cell hover probe must cover 17 buildings, got {hoveredCells}.");
        Require(hoveredUnitLines == 13, $"mechanical cell hover probe must cover 13 unit lines, got {hoveredUnitLines}.");
        await MovePointerAsync(new Vector2(960, 300));
        GD.Print($"[BastionDuel] mech cell hover probe cells={hoveredCells} unit_lines={hoveredUnitLines} hover_ok=True");

        var richSlice = _slice with { StartingGold = 6000, StartingLumber = 6000 };
        var fixture = _gameData.WithSlice(richSlice);
        _sim = new BattleSimulation(
            fixture,
            FirstSeed,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        // The lower plot is only 176 tall, so two 84-tall footprints that must
        // stay inside one 180 aura radius stack vertically 90 apart instead of
        // sitting side by side (which would overlap horizontally).
        var bottomRifleCenter = ShowcasePoint(PlacementPlot.Lower, 0.52);
        var bottomRifle = new Vector2(bottomRifleCenter.X, bottomRifleCenter.Y + 45f);
        Require(
            _sim.TryPlayerPlace("h05T", bottomRifle.X, bottomRifle.Y, out var placeMessage),
            "mechanical capture could not place h05T: " + placeMessage);
        var bottomPlant = new Vector2(bottomRifle.X, bottomRifle.Y - 90f);
        Require(
            _sim.TryPlayerPlace("h09T", bottomPlant.X, bottomPlant.Y, out placeMessage),
            "mechanical capture could not place h09T: " + placeMessage);
        var topShield = ShowcasePoint(PlacementPlot.Upper, 0.30);
        Require(
            _sim.TryPlayerPlace("h06J", topShield.X, topShield.Y, out placeMessage),
            "mechanical capture could not place h06J: " + placeMessage);
        var topTank = ShowcasePoint(PlacementPlot.Upper, 0.72);
        Require(
            _sim.TryPlayerPlace("h05X", topTank.X, topTank.Y, out placeMessage),
            "mechanical capture could not place h05X: " + placeMessage);
        UpdateButtons();
        _view.QueueRedraw();

        for (var tick = 0; tick < 950 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        Require(_sim.Player.UnitsSpawned > 0, "mechanical capture fixture must spawn at least one mechanical unit.");
        await CaptureFrameAsync(directory, "mech-04-battle");
        for (var tick = 0; tick < 900 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "mech-05-combat");
        await ProbeShopAffordabilityAsync(directory, "mech-");
        GD.Print(
            "[BastionDuel] mechanical capture complete | frames=mech-00b-menu-race-hover,mech-00c-menu-races," +
            "mech-01-start,mech-02-item-shop,mech-03-cell-hover,mech-04-battle,mech-05-combat," +
            "mech-06-shop-unaffordable,mech-07-shop-affordable,mech-cell-01..17");
    }

    private async Task ProbeInputAsync()
    {
        var startGold = _slice.StartingGold;
        var bottomCenter = PlacementPoint(PlacementPlot.Lower);
        var topCenter = PlacementPoint(PlacementPlot.Upper);

        await PushKeyAsync(Key.Key1);
        var pendingHotkeyOk =
            _mapInputMode == MapInputMode.PlaceNew &&
            _sim.Player.Slots.All(slot => slot is null) &&
            _sim.Player.Gold == startGold;
        await ClickMapAsync(bottomCenter);
        var hotkeyOk =
            pendingHotkeyOk &&
            _sim.Player.Slots[0]?.Definition.Id == "h000" &&
            UiLayout.PlotForPoint(_sim, FactionId.Player, _sim.Player.Slots[0]!.CenterX, _sim.Player.Slots[0]!.CenterY) == PlacementPlot.Lower &&
            _sim.Player.Gold == startGold - 100;

        await PushKeyAsync(Key.Space);
        var pausedOk = _paused && _view.Paused && _pausePanel.IsVisibleInTree();
        await PushKeyAsync(Key.Space);
        var resumedOk = !_paused && !_view.Paused && !_pausePanel.IsVisibleInTree();

        await PushKeyAsync(Key.R);
        var restartOk =
            _sim.Tick == 0 &&
            _sim.Player.Slots.All(slot => slot is null) &&
            _sim.Player.Gold == startGold &&
            _mapInputMode == MapInputMode.None;

        await ClickControlAsync(_actionButtons[1]);
        var pendingMouseOk =
            _mapInputMode == MapInputMode.PlaceNew &&
            _sim.Player.Slots.All(slot => slot is null) &&
            _sim.Player.Gold == startGold;
        await ClickMapAsync(topCenter);
        var mouseOk =
            pendingMouseOk &&
            _sim.Player.Slots[0]?.Definition.Id == "h003" &&
            UiLayout.PlotForPoint(_sim, FactionId.Player, _sim.Player.Slots[0]!.CenterX, _sim.Player.Slots[0]!.CenterY) == PlacementPlot.Upper &&
            _sim.Player.Gold == startGold - 140;

        await DragMapAsync(topCenter, bottomCenter);
        var dragOk =
            _sim.Player.Slots[0]?.Definition.Id == "h003" &&
            UiLayout.PlotForPoint(_sim, FactionId.Player, _sim.Player.Slots[0]!.CenterX, _sim.Player.Slots[0]!.CenterY) == PlacementPlot.Lower &&
            _sim.Player.Gold == startGold - 140 &&
            _leftHeldOnMap == false &&
            _view.Preview is null;

        await PushKeyAsync(Key.Key1);
        var pendingBeforeRightClick = _mapInputMode == MapInputMode.PlaceNew;
        await RightClickMapAsync(topCenter);
        var rightClickOk =
            pendingBeforeRightClick &&
            _mapInputMode == MapInputMode.None &&
            _sim.Player.Slots.Count(slot => slot is not null) == 1 &&
            _sim.Player.Gold == startGold - 140;

        await PushKeyAsync(Key.R);
        var restartAfterMouseOk =
            _sim.Tick == 0 &&
            _sim.Player.Slots.All(slot => slot is null);

        var allOk =
            pendingHotkeyOk &&
            hotkeyOk &&
            pausedOk &&
            resumedOk &&
            restartOk &&
            pendingMouseOk &&
            mouseOk &&
            dragOk &&
            rightClickOk &&
            restartAfterMouseOk;
        GD.Print(
            $"[BastionDuel] input probe hotkey_place={hotkeyOk} pause={pausedOk && resumedOk} " +
            $"mouse_place={mouseOk} drag_move={dragOk} right_click_cancel={rightClickOk} " +
            $"restart={restartOk && restartAfterMouseOk} viewport={GetViewport().GetVisibleRect().Size}");
        if (!allOk)
        {
            throw new InvalidOperationException("Synthetic UI input probe failed.");
        }

        await ProbeUpgradeSourceChoiceAsync();
    }

    private async Task ProbeProductionMenuAsync(string directory)
    {
        Require(_screen == AppScreen.Menu && _menuPanel.IsVisibleInTree(), "production menu probe requires the main menu.");
        RequireControlVisible(_menuPanel.StartButton, "production menu start button");
        RequireControlVisible(_menuPanel.EncyclopediaButton, "production menu encyclopedia button");
        RequireControlVisible(_menuPanel.HelpButton, "production menu help button");

        await HoverControlAsync(_menuPanel.StartButton);
        Require(
            _hoverHud.Visible && _hoverHud.CurrentTitle.Contains("开始对局"),
            $"hovering the start menu cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        RequireMenuHoverHudSide(expectLeft: true, "start");

        await HoverControlAsync(_menuPanel.PlayerRaceButton);
        Require(
            _hoverHud.Visible && _hoverHud.CurrentTitle.Contains("我方种族"),
            $"hovering the player-race menu cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        RequireMenuHoverHudSide(expectLeft: false, "player-race");

        Require(_menuPanel.TechModeEnabled, "tech limitation must default to on in the production menu.");
        await HoverControlAsync(_menuPanel.TechModeButton);
        Require(
            _hoverHud.Visible && _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("科技限制") &&
            _hoverHud.CurrentSubtitle.Contains("高级兵需研究"),
            $"tech limitation on hover must state the research-gated meaning, got '{_hoverHud.CurrentTitle}' / '{_hoverHud.CurrentSubtitle}'.");
        await CaptureFrameAsync(directory, "00b-menu-tech-on");
        await MovePointerAsync(new Vector2(24, 24));

        await HoverControlAsync(_menuPanel.EncyclopediaButton);
        Require(
            _hoverHud.Visible &&
            _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("图鉴"),
            $"hovering the encyclopedia menu cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        RequireMenuHoverHudSide(expectLeft: true, "encyclopedia");
        await CaptureFrameAsync(directory, "00b-menu-hover");

        await HoverControlAsync(_menuPanel.HelpButton);
        Require(
            _hoverHud.Visible &&
            _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("玩法说明"),
            $"hovering the help menu cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        RequireMenuHoverHudSide(expectLeft: false, "help");
        await CaptureFrameAsync(directory, "00b-menu-hover-right");

        await ClickControlAsync(_menuPanel.EncyclopediaButton);
        Require(
            _screen == AppScreen.Menu &&
            _encyclopediaPanel.IsVisibleInTree() &&
            !_menuPanel.IsVisibleInTree(),
            "menu encyclopedia button must open the placeholder encyclopedia page.");
        RequireControlVisible(_encyclopediaPanel.BackButton, "encyclopedia back button");
        await CaptureFrameAsync(directory, "00c-encyclopedia");
        await PushKeyAsync(Key.Escape);
        Require(
            _menuPanel.IsVisibleInTree() && !_encyclopediaPanel.IsVisibleInTree(),
            "Esc must return from the encyclopedia placeholder to the main menu.");

        await ClickControlAsync(_menuPanel.HelpButton);
        Require(
            _screen == AppScreen.Menu &&
            _helpPanel.IsVisibleInTree() &&
            !_menuPanel.IsVisibleInTree(),
            "menu help button must open the concise help page.");
        RequireControlVisible(_helpPanel.BackButton, "help back button");
        await CaptureFrameAsync(directory, "00d-help");
        await ClickControlAsync(_helpPanel.BackButton);
        Require(
            _menuPanel.IsVisibleInTree() && !_helpPanel.IsVisibleInTree(),
            "help back button must return to the main menu.");

        await MovePointerAsync(new Vector2(24, 24));
        Require(!_hoverHud.Visible, "floating hover HUD must dismiss after leaving the menu cell.");
        GD.Print("[BastionDuel] production menu probe menu_hud_ok=True encyclopedia_ok=True help_ok=True");
    }

    private void RequireMenuHoverHudSide(bool expectLeft, string label)
    {
        Require(_hoverHud.Visible && _hoverHud.HasContent, $"{label}: menu hover HUD is not visible.");
        var card = _menuPanel.CardRect;
        var hud = _hoverHud.GetGlobalRect();
        var overlaps = hud.Position.X < card.End.X - 0.5f &&
                       hud.End.X > card.Position.X + 0.5f &&
                       hud.Position.Y < card.End.Y - 0.5f &&
                       hud.End.Y > card.Position.Y + 0.5f;
        Require(!overlaps, $"{label}: menu hover HUD must not cover the menu card (card={card}, hud={hud}).");
        if (expectLeft)
        {
            Require(
                hud.End.X <= card.Position.X + 0.5f,
                $"{label}: left-side menu cell HUD must dock on the left side of the card (card={card}, hud={hud}).");
        }
        else
        {
            Require(
                hud.Position.X >= card.End.X - 0.5f,
                $"{label}: right-side menu cell HUD must dock on the right side of the card (card={card}, hud={hud}).");
        }
    }

    private void RequireProductionBarLayout(
        IReadOnlyDictionary<string, int> expectedRows,
        IReadOnlyDictionary<string, string> expectedBadges,
        int expectedFamilies,
        int expectedChainedFamilies,
        int expectedConnectors,
        int expectedEitherConnectors)
    {
        var layout = _productionLayout;
        Require(layout is not null, "production bar layout must be built.");
        Require(
            layout!.Cells.Count == _actionButtons.Length && expectedRows.Count == layout.Cells.Count,
            $"production layout cells {layout.Cells.Count} must match action buttons {_actionButtons.Length} and row expectations {expectedRows.Count}.");
        Require(
            layout.Cells.Select(cell => cell.FamilyIndex).Distinct().Count() == expectedFamilies,
            $"production layout must assign {expectedFamilies} upgrade families across its cells.");
        Require(
            layout.Families.Count == expectedChainedFamilies &&
            layout.Families.All(family => family.Row <= 1),
            $"production layout must outline {expectedChainedFamilies} chained families on rows 0/1, got {layout.Families.Count}.");
        Require(
            layout.Connectors.Count == expectedConnectors,
            $"production layout must draw {expectedConnectors} chain connectors, got {layout.Connectors.Count}.");
        Require(
            layout.Connectors.Count(connector => connector.Label == "或") == expectedEitherConnectors,
            $"production layout must mark {expectedEitherConnectors} sibling forks with '或'.");
        foreach (var connector in layout.Connectors)
        {
            Require(connector.Label is "→" or "或", $"unexpected chain connector label '{connector.Label}'.");
        }

        var cardProbe = _cardHudProbe &&
                        _cardFaces.Length == layout.Cells.Count &&
                        _cardFaces.All(face => face is not null);
        foreach (var cell in layout.Cells)
        {
            var button = _actionButtons[cell.ActionIndex];
            var expectedRect = cardProbe
                ? CardHudLayout.CardRectFor(layout, cell.ActionIndex, _cardHudStyle)
                : cell.Rect;
            Require(
                button.Position.IsEqualApprox(expectedRect.Position) &&
                button.Size.IsEqualApprox(expectedRect.Size),
                $"action button {cell.BuildingId} must use its layout cell rect (pos={button.Position} vs {expectedRect.Position}, size={button.Size} vs {expectedRect.Size}).");
            var expectedBadge = ProductionBarLayout.BadgeFor(_gameData, cell.BuildingId);
            Require(
                cell.Badge == expectedBadge,
                $"layout badge for {cell.BuildingId} must be '{expectedBadge}', got '{cell.Badge}'.");
            if (cardProbe)
            {
                var face = _cardFaces[cell.ActionIndex];
                Require(
                    face is not null && face.TitleText == ZhHans.Simplify(_gameData.GetBuilding(cell.BuildingId).Name),
                    $"card face for {cell.BuildingId} must bind the building title, got '{face?.TitleText}'.");
            }
            else
            {
                var title = button.FindChild("Title", true, false) as Label;
                Require(
                    title is not null && title.Text.Contains(cell.Badge, StringComparison.Ordinal),
                    $"cell title for {cell.BuildingId} must show its level/branch badge '{cell.Badge}', got '{title?.Text}'.");
            }

            if (cell.Row == 2)
            {
                Require(cell.Badge == "独", $"standalone cell must carry the 独 badge.");
            }
        }

        foreach (var (buildingId, expectedRow) in expectedRows)
        {
            var index = ActionIndexForBuildingId(buildingId);
            Require(index >= 0, $"layout probe is missing building '{buildingId}'.");
            var cell = layout.Cells[index];
            Require(
                cell.BuildingId == buildingId && cell.Row == expectedRow,
                $"cell {buildingId} must sit on row {expectedRow} by upgrade-family size, got row {cell.Row}.");
            if (expectedBadges.TryGetValue(buildingId, out var expectedBadge))
            {
                Require(
                    cell.Badge == expectedBadge,
                    $"cell {buildingId} badge must be '{expectedBadge}', got '{cell.Badge}'.");
            }
        }

        var rowOneCells = layout.Cells.Where(cell => cell.Row == 1).ToArray();
        if (rowOneCells.Length > 0)
        {
            Require(
                layout.LegendRect.Size.X > 0 && layout.LegendRect.Size.Y > 0,
                "legend must have a visible rect.");
            // A full row 1 (機械 has four 2-node chains) moves the legend
            // beside row 0, so check the legend against whichever chained
            // row it was docked on.
            var legendRow = Math.Abs(layout.LegendRect.Position.Y - ProductionBarLayout.FirstRowY) < 0.5f ? 0 : 1;
            foreach (var cell in layout.Cells.Where(cell => cell.Row == legendRow))
            {
                Require(
                    cell.Rect.End.X <= layout.LegendRect.Position.X + 0.01f,
                    $"legend must not overlap cell {cell.BuildingId}.");
            }

            Require(
                layout.LegendRect.End.X <= ProductionBarLayout.BarX + ProductionBarLayout.BarWidth + 0.5f,
                "legend must stay inside the production bar.");
        }
    }

    /// <summary>
    /// Production capture probe: verifies every bottom-panel control fits
    /// inside the panel without overlap, then exercises a real button click,
    /// a real map placement, the shop button and the restart tool button.
    /// </summary>
    private async Task ProbeProductionUiAsync(string directory)
    {
        Require(_sim.IsProduction, "production UI probe requires the production slice.");
        Require(
            _itemShopButton is not null &&
            _autoSpawnButton is not null &&
            _techButton is not null &&
            _buyWoodButton is not null &&
            _buyFoodButton is not null,
            "production tool buttons are missing.");

        var controls = new List<(string Name, Control Control)>
        {
            ("RestartButton", _restartButton),
            ("ItemShopButton", _itemShopButton!),
            ("AutoSpawnButton", _autoSpawnButton!),
            ("TechButton", _techButton!),
            ("BuyWoodButton", _buyWoodButton!),
            ("BuyFoodButton", _buyFoodButton!),
        };
        for (var i = 0; i < _actionButtons.Length; i++)
        {
            controls.Add(($"ActionButton{i + 1}", _actionButtons[i]));
        }

        var cardProbe = _cardHudProbe &&
                        _cardFaces.Length == _actionButtons.Length &&
                        _cardFaces.All(face => face is not null);
        var panelTopY = cardProbe ? EffectiveBottomPanelTopPx() : UiLayout.BottomPanelTop;
        var rects = new List<(string Name, Rect2 Rect)>();
        foreach (var (name, control) in controls)
        {
            RequireControlVisible(control, "production battle control");
            var rect = new Rect2(control.Position, control.Size);
            Require(
                rect.Position.X >= 0 &&
                rect.Position.Y >= panelTopY + 8f &&
                rect.End.X <= UiLayout.Width &&
                rect.End.Y <= UiLayout.Height,
                $"production control '{name}' is outside the bottom panel (panelTop={panelTopY:0.#}): {rect}.");
            rects.Add((name, rect));
        }

        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                Require(
                    !rects[i].Rect.Intersects(rects[j].Rect),
                    $"production controls '{rects[i].Name}' and '{rects[j].Name}' overlap: " +
                    $"{rects[i].Rect} / {rects[j].Rect}.");
            }
        }

        GD.Print(
            $"[BastionDuel] production ui probe layout_ok=True controls={rects.Count} " +
            $"min_y={rects.Min(entry => entry.Rect.Position.Y):0} max_y={rects.Max(entry => entry.Rect.End.Y):0} " +
            $"action_sizes={string.Join(",", _actionButtons.Select(button => $"{button.Size.X:0}x{button.Size.Y:0}").Distinct())} " +
            $"tool_sizes={string.Join(",", new[] { _itemShopButton!, _autoSpawnButton!, _techButton!, _buyWoodButton!, _buyFoodButton!, _restartButton }.Select(button => $"{button.Size.X:0}x{button.Size.Y:0}").Distinct())}");

        RequireProductionBarLayout(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["h000"] = 0, ["h039"] = 0, ["h036"] = 0,
                ["h003"] = 0, ["h05D"] = 0, ["h0A1"] = 0,
                ["h037"] = 1, ["h038"] = 1, ["h015"] = 1, ["h09J"] = 1,
                ["h006"] = 2, ["h00K"] = 2, ["h004"] = 2,
                ["h008"] = 2, ["h010"] = 2, ["h001"] = 2, ["h05G"] = 2,
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["h000"] = "★", ["h039"] = "★★", ["h036"] = "★★★",
                ["h003"] = "★", ["h05D"] = "★★A", ["h0A1"] = "★★B",
                ["h037"] = "★", ["h038"] = "★★", ["h015"] = "★", ["h09J"] = "★★",
            },
            expectedFamilies: 11,
            expectedChainedFamilies: 4,
            expectedConnectors: 6,
            expectedEitherConnectors: 1);
        GD.Print("[BastionDuel] production ui probe chain_layout_ok=True rows=6+4+7 families=11 connectors=6 forks=1");

        Color NormalColor(Button button) =>
            ((BrassStyleBox)button.GetThemeStylebox("normal")).Fill;
        Color DisabledColor(Button button) =>
            ((BrassStyleBox)button.GetThemeStylebox("disabled")).Fill;
        bool IsGray(Color color) =>
            Math.Abs(color.R - color.G) < 0.08f && Math.Abs(color.G - color.B) < 0.08f;
        var griffinIndex = ActionIndexForBuildingId("h015");
        var shrineIndex = ActionIndexForBuildingId("h05G");
        Require(griffinIndex >= 0 && shrineIndex >= 0, "affordability probe is missing h015 or h05G.");

        if (!cardProbe)
        {
            // Legacy ButtonCell bar keeps its family-tinted StyleBox backgrounds
            // and IconGlyph label; CardHudFace cards clear button boxes on purpose.
            Color FamilyColor(string buildingId)
            {
                var index = ActionIndexForBuildingId(buildingId);
                Require(index >= 0, $"family probe is missing building '{buildingId}'.");
                return NormalColor(_actionButtons[index]);
            }

            var familyChecks = new (string Id, string Group)[]
            {
                ("h000", "army"), ("h039", "army"), ("h036", "army"),
                ("h003", "rifle"), ("h05D", "rifle"), ("h0A1", "rifle"),
                ("h037", "church"), ("h038", "church"),
                ("h015", "griffin"), ("h09J", "griffin"),
                ("h006", "fireMage"), ("h00K", "arcaneSanctum"), ("h004", "weaponLab"),
                ("h008", "support"), ("h010", "support"), ("h001", "support"), ("h05G", "support"),
            };
            foreach (var group in familyChecks.GroupBy(entry => entry.Group))
            {
                Require(
                    group.Select(entry => FamilyColor(entry.Id)).Distinct().Count() == 1,
                    $"same-line family '{group.Key}' must share one button colour.");
            }

            Require(
                FamilyColor("h000") != FamilyColor("h003") &&
                FamilyColor("h003") != FamilyColor("h037") &&
                FamilyColor("h037") != FamilyColor("h015") &&
                FamilyColor("h015") != FamilyColor("h006") &&
                FamilyColor("h006") != FamilyColor("h00K") &&
                FamilyColor("h00K") != FamilyColor("h004") &&
                FamilyColor("h004") != FamilyColor("h008"),
                "distinct building families must use distinct button colours.");
            GD.Print("[BastionDuel] production ui probe families_ok=True colors=9");

            Require(
                !_actionButtons[griffinIndex].Disabled &&
                !IsGray(NormalColor(_actionButtons[griffinIndex])) &&
                IsGray(DisabledColor(_actionButtons[griffinIndex])),
                "affordable h015 should keep its lit family colour and reserve a gray disabled style.");
            Require(
                _actionButtons[shrineIndex].Disabled &&
                IsGray(DisabledColor(_actionButtons[shrineIndex])) &&
                DisabledColor(_actionButtons[shrineIndex]) != NormalColor(_actionButtons[shrineIndex]),
                "unaffordable h05G should render with a distinct gray disabled style.");
            var shrineDisabledBox = (BrassStyleBox)_actionButtons[shrineIndex].GetThemeStylebox("disabled");
            var shrineNormalBox = (BrassStyleBox)_actionButtons[shrineIndex].GetThemeStylebox("normal");
            Require(
                IsGray(shrineDisabledBox.Fill) &&
                shrineDisabledBox.BorderColor.IsEqualApprox(shrineNormalBox.BorderColor) &&
                !IsGray(shrineDisabledBox.BorderColor),
                "gray-disabled production cell must keep its family-coloured border.");
            var shrineGlyph = _actionButtons[shrineIndex].FindChild("IconGlyph", true, false) as Label;
            Require(
                shrineGlyph is not null &&
                shrineGlyph.GetThemeColor("font_color").A > 0.7f &&
                !IsGray(shrineGlyph.GetThemeColor("font_color")),
                "gray-disabled production cell must keep its family-hued emblem glyph.");
            GD.Print("[BastionDuel] production ui probe affordability_ok=True gray_disabled=True");
        }
        else
        {
            // Default CardHudFace bar: verify painted thumbnails, text lines and
            // full unclipped cost strings on the live cards at the same fixture state.
            await WaitCaptureFramesAsync(2);
            foreach (var face in _cardFaces)
            {
                face.QueueRedraw();
            }
            await WaitCaptureFramesAsync(2);
            var faces = _cardFaces.Cast<CardHudFace>().ToList();
            var style = _cardHudStyle ?? CardHudLayout.TallStyle;
            var cardReport = CardHudLayout.Verify(faces, _actionButtons, _toolCells.Keys, style, _uiFont);
            var cardLog = cardReport.ToProbeLogLine(style, ZhHans.Simplify(_playerRace));
            GD.Print(cardLog);
            Require(cardReport.Passed, $"production card HUD verification failed: {cardLog}");
            GD.Print("[BastionDuel] production ui probe card_hud_verify_ok=True affordability_via_button_disabled=True");
        }

        // Even a disabled cell must expose its floating HUD (with the
        // unavailable reason), and it must dismiss after the pointer leaves.
        await HoverControlAsync(_actionButtons[shrineIndex]);
        Require(
            _hoverHud.Visible &&
            _hoverHud.HasContent &&
            _hoverHud.CurrentTitle.Contains("英雄神殿"),
            $"hovering the disabled shrine cell must show its floating HUD, got '{_hoverHud.CurrentTitle}'.");
        await CaptureFrameAsync(directory, "06b-production-hover");
        var producerHoverIndex = ActionIndexForBuildingId("h003");
        if (producerHoverIndex >= 0)
        {
            await HoverControlAsync(_actionButtons[producerHoverIndex]);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent && _hoverHud.CurrentTitle.Length > 0,
                "hovering a producer card must show its floating HUD with counter section.");
            await CaptureFrameAsync(directory, "06c-producer-counter-hover");
        }
        GD.Print("[BastionDuel] production ui probe hover_ok=True disabled_hover=True");
        await MovePointerAsync(new Vector2(960, 300));
        Require(!_hoverHud.Visible, "floating hover HUD must dismiss after leaving the bottom bar.");

        var rifleIndex = ActionIndexForBuildingId("h003");
        Require(rifleIndex >= 0, "production slice is missing h003.");
        Require(!_actionButtons[rifleIndex].Disabled, "h003 button must be enabled at match start.");
        await ClickControlAsync(_actionButtons[rifleIndex]);
        Require(
            _mapInputMode == MapInputMode.PlaceNew && _pendingBuildingId == "h003",
            "clicking the h003 button must enter placement mode.");
        var topPoint = ShowcasePoint(PlacementPlot.Upper, 0.34);
        _pointerPosition = topPoint;
        RefreshPlacementPreview();
        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "06-production-select");

        var goldBefore = _sim.Player.Gold;
        await ClickMapAsync(topPoint);
        Require(
            _sim.Player.Slots.Count(slot => slot is not null) == 1 &&
            _sim.Player.Gold == goldBefore - 140 &&
            _mapInputMode == MapInputMode.None,
            "clicking the top placement point must build h003.");
        UpdateButtons();
        // Opening purse is 500 gold, so h003 (140) leaves 360 and the 250-cost
        // griffin rook must stay lit. Add h004 (210) to drop the purse to 150:
        // h015 then grays out while h000 (100) stays affordable.
        Require(
            !_actionButtons[griffinIndex].Disabled &&
            (cardProbe || !IsGray(NormalColor(_actionButtons[griffinIndex]))),
            "h015 must stay enabled while the opening purse still covers its 250 cost.");
        var barracksIndex = ActionIndexForBuildingId("h000");
        Require(
            barracksIndex >= 0 &&
            !_actionButtons[barracksIndex].Disabled &&
            (cardProbe || !IsGray(NormalColor(_actionButtons[barracksIndex]))),
            "h000 must stay lit while the opening purse still covers its 100 cost.");
        Require(
            _sim.TryPlayerAction("h004", out var labBuilt),
            "affordability probe must be able to place h004: " + labBuilt);
        UpdateButtons();
        Require(
            _actionButtons[griffinIndex].Disabled &&
            (cardProbe || IsGray(DisabledColor(_actionButtons[griffinIndex]))),
            $"h015 must switch to gray-disabled once spending drops gold below its 250 cost (gold={_sim.Player.Gold}).");
        Require(
            !_actionButtons[barracksIndex].Disabled &&
            (cardProbe || !IsGray(NormalColor(_actionButtons[barracksIndex]))),
            $"h000 must stay lit while {_sim.Player.Gold} gold still covers its 100 cost.");
        _view.QueueRedraw();
        await WaitCaptureFramesAsync(2);
        var buildingLabelError = _view.VerifyBuildingLabelsForProbe(_sim);
        Require(buildingLabelError is null, $"building label layer probe failed: {buildingLabelError}");
        GD.Print($"[BastionDuel] production ui probe building_labels_verify_ok=True labels={_view.LastDrawnBadgeCount}");
        await CaptureFrameAsync(directory, "07-production-placed");

        await ClickControlAsync(_itemShopButton!);
        Require(_itemShopOpen && _itemShopPanel.IsVisibleInTree(), "item shop button must open the shop.");
        CloseItemShop();
        Require(!_itemShopOpen && !_itemShopPanel.Visible, "closing the item shop must hide it.");

        var simBeforeRestart = _sim;
        await ClickControlAsync(_restartButton);
        Require(
            _confirmDialog.IsOpen && _confirmDialog.IsVisibleInTree() && ReferenceEquals(_sim, simBeforeRestart),
            "restart tool button must open confirmation dialog before restarting.");
        var cancelRestartBtn = _confirmDialog.FindChild("ConfirmButton_" + BastionDuel.Core.Ui.ConfirmDialogLogic.CancelAction, true, false) as Button;
        Require(cancelRestartBtn is not null, "restart confirm dialog must have Cancel button.");
        await ClickControlAsync(cancelRestartBtn!);
        Require(!_confirmDialog.IsOpen && ReferenceEquals(_sim, simBeforeRestart),
            "Cancel on restart dialog must keep the current battle running.");
        await ClickControlAsync(_restartButton);
        Require(_confirmDialog.IsOpen, "second click on restart tool button must reopen confirmation dialog.");
        var confirmRestartBtn = _confirmDialog.FindChild("ConfirmButton_" + BastionDuel.Core.Ui.ConfirmDialogLogic.RestartAction, true, false) as Button;
        Require(confirmRestartBtn is not null, "restart confirm dialog must have Restart confirm button.");
        await ClickControlAsync(confirmRestartBtn!);
        await WaitCaptureFramesAsync(2);
        Require(
            !_confirmDialog.IsOpen &&
            !ReferenceEquals(_sim, simBeforeRestart) &&
            _sim.Tick <= 5 &&
            _sim.Player.Slots.All(slot => slot is null) &&
            _mapInputMode == MapInputMode.None,
            $"confirming restart dialog must start a fresh battle (sameSim={ReferenceEquals(_sim, simBeforeRestart)} tick={_sim.Tick} builtSlots={_sim.Player.Slots.Count(slot => slot is not null)} mode={_mapInputMode}).");

        // I005 scroll flow: capture-only rich fixture, wait for a real spawned
        // friendly unit, open the shop, click the I005 card, preview and
        // confirm on the map. Only a successful confirmation charges gold.
        var scrollFixture = _gameData.WithSlice(_slice with { StartingGold = 3000, StartingLumber = 1000 });
        _sim = new BattleSimulation(scrollFixture, seed: 27, enableAi: false);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();
        var scrollSpawnPoint = ShowcasePoint(PlacementPlot.Upper, 0.34);
        // With the adopted 10s h037 cycle a crusader spawns at tick 275, long
        // before the I005 scroll first goes on sale at 30s (tick 750). Start
        // the church after the scroll is stocked so the fresh unit and the
        // enabled shop card are visible in the same frame.
        for (var tick = 0; tick < 800 && _sim.GetShopStock("I005") is not { Count: > 0 }; tick++)
        {
            _sim.Step();
        }
        Require(
            _sim.GetShopStock("I005") is { Count: > 0 },
            "scroll fixture must wait for I005 to go on sale.");
        Require(
            _sim.TryPlayerPlace("h037", scrollSpawnPoint.X, scrollSpawnPoint.Y, out var scrollPlaceMessage),
            "scroll fixture must place h037: " + scrollPlaceMessage);
        for (var tick = 0;
             tick < 800 && !_sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Player);
             tick++)
        {
            _sim.Step();
        }

        var scrollUnit = _sim.Units.FirstOrDefault(unit => unit.IsAlive && unit.Owner == FactionId.Player);
        Require(scrollUnit is not null, "scroll fixture must spawn a friendly unit.");
        var scrollTargetPoint = new Vector2((float)scrollUnit!.X, (float)scrollUnit.Y);
        UpdateButtons();
        OpenItemShop();
        Require(
            _itemShopOpen && _itemShopPanel.ItemButtons["I005"] is { Disabled: false },
            "I005 shop card must be enabled when a friendly unit exists.");
        await WaitCaptureFramesAsync(2);
        await ClickControlAsync(_itemShopPanel.ItemButtons["I005"]);
        Require(
            !_itemShopOpen &&
            _mapInputMode == MapInputMode.PickScrollTarget &&
            _view.PendingScrollName == "治疗卷轴",
            "clicking I005 must close the shop and enter scroll targeting.");
        _pointerPosition = scrollTargetPoint;
        RefreshScrollPreview();
        Require(
            _view.ScrollPreview is { Valid: true, AffectedUnits: >= 1 },
            "scroll preview must report the friendly unit inside radius 1000.");
        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "08-scroll-preview");
        var scrollGoldBefore = _sim.Player.Gold;
        var scrollUsesBefore = _sim.Player.HealingScrollUses;
        await ClickMapAsync(scrollTargetPoint);
        Require(
            _mapInputMode == MapInputMode.None &&
            _sim.Player.Gold == scrollGoldBefore - BattleSimulation.HealingScrollGoldCost &&
            _sim.Player.HealingScrollUses == scrollUsesBefore + 1 &&
            _view.ScrollPreview is null,
            "confirming the scroll point must charge 150 gold and leave targeting.");
        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "09-scroll-cast");
        var staffGold = _sim.Player.Gold;
        var staffLumber = _sim.Player.Lumber;
        var staffPoint = new Vector2(820, 430);
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        Require(_itemShopPanel.ItemButtons["I008"].Disabled, "I008 must wait for its first sale.");
        await ClickControlAsync(_itemShopPanel.ItemButtons["I001"]);
        Require(_targetItemId == "I001" && _mapInputMode == MapInputMode.PickScrollTarget,
            "a staff card must enter map targeting.");
        await ClickMapAsync(new Vector2((float)(BattleGeometry.ArenaWidth * 0.5 + 60), 450));
        Require(_mapInputMode == MapInputMode.PickScrollTarget && _sim.Player.PlacedItems.Count == 0,
            "placing a staff on the enemy half must fail.");
        await RightClickMapAsync(staffPoint);
        Require(_mapInputMode == MapInputMode.None && _sim.Player.Gold == staffGold &&
            _sim.Player.Lumber == staffLumber && _sim.GetShopStock("I001") is { Count: 1 },
            "cancelling the staff preview must preserve both resources and stock.");

        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        await ClickControlAsync(_itemShopPanel.ItemButtons["I001"]);
        _pointerPosition = staffPoint;
        RefreshScrollPreview();
        Require(_view.ScrollPreview is { Valid: true }, "staff preview must accept a friendly point.");
        await CaptureFrameAsync(directory, "10-staff-preview");
        await ClickMapAsync(staffPoint);
        Require(_mapInputMode == MapInputMode.None && _sim.Player.PlacedItems.Count == 1 &&
            _sim.Player.Gold == staffGold - BattleSimulation.ExplosiveStaffI001GoldCost &&
            _sim.Player.Lumber == staffLumber - BattleSimulation.ExplosiveStaffI001LumberCost &&
            _sim.GetShopStock("I001") is { Count: 0 },
            "confirming a valid staff point must charge once.");
        OpenItemShop();
        Require(_itemShopPanel.ItemButtons["I001"].Disabled, "sold-out staff card must be disabled.");
        await CaptureFrameAsync(directory, "11-shop-stock");
        CloseItemShop();
        GD.Print("[BastionDuel] production ui probe clicks_ok=True shop_ok=True restart_ok=True scroll_ok=True staff_ok=True");
    }

    private async Task ProbeShopAffordabilityAsync(string directory, string prefix = "")
    {
        Require(_sim.IsProduction, "shop affordability probe requires the production slice.");

        void Install(BattleSimulation next)
        {
            _sim = next;
            _view.Simulation = _sim;
            _view.Paused = false;
            _paused = false;
            _accumulator = 0;
            _resultShown = false;
            _pausePanel.Visible = false;
            _resultPanel.Visible = false;
            _itemShopOpen = false;
            _itemShopPanel.Visible = false;
            _adviceCacheValid = false;
            ResetMapInteraction();
        }

        BattleSimulation BoundarySim(int targetGold, int lumber)
        {
            var incomeProbe = new BattleSimulation(
                _gameData.WithSlice(_slice with { StartingGold = 0, StartingLumber = 0 }),
                seed: 1,
                enableAi: false,
                enableTechMode: false,
                enableNuclearMode: false,
                playerRace: _playerRace,
                enemyRace: _enemyRace);
            for (var tick = 0; tick < 750; tick++)
            {
                incomeProbe.Step();
            }

            var income = incomeProbe.Player.Gold;
            Require(targetGold >= income, "shop probe fixture cannot start with negative gold.");
            var slice = _slice with { StartingGold = targetGold - income, StartingLumber = lumber };
            var sim = new BattleSimulation(
                _gameData.WithSlice(slice),
                seed: 1,
                enableAi: false,
                enableTechMode: false,
                enableNuclearMode: false,
                playerRace: _playerRace,
                enemyRace: _enemyRace);
            for (var tick = 0; tick < 750; tick++)
            {
                sim.Step();
            }

            Require(
                sim.Player.Gold == targetGold && sim.Player.Lumber == lumber,
                $"shop probe fixture expected {targetGold}金/{lumber}木, got {sim.Player.Gold}金/{sim.Player.Lumber}木.");
            Require(sim.GetShopStock("I001") is { Count: > 0 }, "I001 must be on sale at 30s.");
            Require(sim.GetShopPrice("I001") == new ShopPrice(150, 200), "爆破法杖 must quote 150金/200木.");
            return sim;
        }

        Color NormalColor(Button button) =>
            ((BrassStyleBox)button.GetThemeStylebox("normal")).Fill;
        Color BorderColor(Button button) =>
            ((BrassStyleBox)button.GetThemeStylebox("normal")).BorderColor;
        bool IsGray(Color color) =>
            Math.Abs(color.R - color.G) < 0.08f && Math.Abs(color.G - color.B) < 0.08f;

        string UnaffordableFrame() => prefix switch
        {
            "ne-" => "ne-06-shop-unaffordable",
            "mech-" => "mech-06-shop-unaffordable",
            "north-" => "north-06-shop-unaffordable",
            "elf-" => "elf-06-shop-unaffordable",
            _ => "12-shop-unaffordable",
        };
        string AffordableFrame() => prefix switch
        {
            "ne-" => "ne-07-shop-affordable",
            "mech-" => "mech-07-shop-affordable",
            "north-" => "north-07-shop-affordable",
            "elf-" => "elf-07-shop-affordable",
            _ => "13-shop-affordable",
        };

        Install(BoundarySim(149, 200));
        UpdateButtons();
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        var item = _itemShopPanel.ItemButtons["I001"];
        Require(item.Disabled, "I001 must be gray-disabled at 149 gold / 200 lumber.");
        Require(item.Text.Contains("还差 1 金", StringComparison.Ordinal), $"I001 must explain its gold shortfall, got '{item.Text}'.");
        Require(IsGray(NormalColor(item)) && IsGray(BorderColor(item)), "unaffordable I001 must use the flat gray shop style.");
        await CaptureFrameAsync(directory, UnaffordableFrame());
        CloseItemShop();

        Install(BoundarySim(150, 199));
        UpdateButtons();
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        item = _itemShopPanel.ItemButtons["I001"];
        Require(item.Disabled, "I001 must stay gray-disabled at 150 gold / 199 lumber.");
        Require(item.Text.Contains("还差 1 木", StringComparison.Ordinal), $"I001 must explain its lumber shortfall, got '{item.Text}'.");
        Require(IsGray(NormalColor(item)) && IsGray(BorderColor(item)), "lumber-short I001 must use the flat gray shop style.");
        CloseItemShop();

        Install(BoundarySim(150, 200));
        UpdateButtons();
        OpenItemShop();
        await WaitCaptureFramesAsync(2);
        item = _itemShopPanel.ItemButtons["I001"];
        Require(!item.Disabled, "I001 must light up at exactly 150 gold / 200 lumber.");
        Require(!IsGray(NormalColor(item)) && !IsGray(BorderColor(item)), "affordable I001 must use the bright blue shop style.");
        Require(item.Text.Contains("150金/200木", StringComparison.Ordinal), $"I001 title must show its price, got '{item.Text}'.");
        await CaptureFrameAsync(directory, AffordableFrame());
        CloseItemShop();
        GD.Print($"[BastionDuel] production ui probe shop_probe=True prefix={prefix} boundaries=149/200,150/199,150/200");
    }

    private async Task CaptureHumanCombatAsync(string directory)
    {
        var fixtureSlice = _slice with { StartingGold = 3000, StartingLumber = 1200 };
        var sim = new BattleSimulation(
            _gameData.WithSlice(fixtureSlice),
            seed: 27,
            enableAi: false,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _sim = sim;
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        var topBarracks = ShowcasePoint(PlacementPlot.Upper, 0.30);
        Require(
            _sim.TryPlayerPlace("h000", topBarracks.X, topBarracks.Y, out var placeMessage),
            "human combat capture could not place h000: " + placeMessage);
        var bottomMage = ShowcasePoint(PlacementPlot.Lower, 0.62);
        Require(
            _sim.TryPlayerPlace("h006", bottomMage.X, bottomMage.Y, out placeMessage),
            "human combat capture could not place h006: " + placeMessage);
        Require(_sim.TryIssueAction(FactionId.Enemy, "h000", out _), "human combat capture could not place enemy h000.");
        Require(_sim.TryIssueAction(FactionId.Enemy, "h003", out _), "human combat capture could not place enemy h003.");
        UpdateButtons();
        _view.QueueRedraw();
        var sawCombat = false;
        for (var tick = 0; tick < 2800 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
            if (_sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.X > 900) &&
                _sim.Units.Any(unit => unit.IsAlive && unit.Owner == FactionId.Enemy && unit.Hp < unit.MaxHp))
            {
                sawCombat = true;
                break;
            }
        }

        Require(sawCombat, "human combat capture never reached a live engagement on the central lane.");
        for (var tick = 0; tick < 12 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
        }

        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "14-human-combat");
        await CaptureFrameWithZoomAsync(directory, "14-human-combat", ComputeFrontlineWorldX());
    }

    private async Task CaptureTechModeCombatAsync(string directory)
    {
        var fixtureSlice = _slice with { StartingGold = 6000, StartingLumber = 2500 };
        var sim = new BattleSimulation(
            _gameData.WithSlice(fixtureSlice),
            seed: 31,
            enableAi: true,
            enableTechMode: true,
            enableNuclearMode: false,
            playerRace: _playerRace,
            enemyRace: _enemyRace);
        _sim = sim;
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();

        Require(sim.IsTechModeEnabled && sim.Player.TechLevel == 0, "tech battle fixture must start at TechLevel 0.");
        var producers = sim.PlayerSlice.Buildings
            .Select(id => sim.Data.GetBuilding(id))
            .Where(def => def.SpawnUnitId is not null)
            .ToList();
        var tierMap = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var def in producers)
        {
            var uid = def.SpawnUnitId!;
            tierMap[uid] = tierMap.TryGetValue(uid, out var prev) ? Math.Max(prev, def.RequiredTechLevel) : def.RequiredTechLevel;
        }

        var tier2PlusRoots = producers
            .Where(def => def.PreviousBuildingId is null && def.RequiredTechLevel >= 2)
            .ToList();
        var hasTier2PlusRoots = tier2PlusRoots.Count > 0;
        var highRoots = hasTier2PlusRoots
            ? tier2PlusRoots
            : producers.Where(def => def.PreviousBuildingId is null && def.RequiredTechLevel >= 1).ToList();
        Require(highRoots.Count > 0, "tech battle fixture found no research-gated root producer.");

        var firstHigh = highRoots[0];
        var lockedAction = sim.GetPlayerActions().First(a => a.BuildingId == firstHigh.Id);
        Require(
            !lockedAction.Enabled && lockedAction.Reason.Contains("需要技术水平"),
            $"root producer {firstHigh.Id} must be tech-locked at TechLevel 0, got enabled={lockedAction.Enabled} reason='{lockedAction.Reason}'.");
        Require(
            !sim.TryPlayerPlace(firstHigh.Id, 480, 200, out var lockMsg) && sim.Player.Gold == 6000,
            $"TryPlayerPlace must reject tech-locked producer without charging gold: {lockMsg}");

        var upper = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Upper);
        var lower = sim.GetPlacementZone(FactionId.Player, PlacementPlot.Lower);
        var roots = producers
            .Where(def => def.PreviousBuildingId is null && def.RequiredTechLevel == 0 && !highRoots.Contains(def))
            .Take(2)
            .ToList();
        Require(roots.Count == 2, "tech battle fixture needs two tier-0 root producers.");
        Require(sim.TryPlayerPlace(roots[0].Id, upper.X + 130, upper.Y + upper.Height * 0.5, out var r0Msg), "root0 placement failed: " + r0Msg);
        Require(sim.TryPlayerPlace(roots[1].Id, upper.X + 360, upper.Y + upper.Height * 0.5, out var r1Msg), "root1 placement failed: " + r1Msg);

        var researchGuard = 0;
        while (sim.Player.TechLevel < 3 && researchGuard < 25 * 300 && sim.Outcome == BattleOutcome.Ongoing)
        {
            sim.TryPlayerAdvanceTechnology(out _);
            sim.Step();
            researchGuard++;
        }
        Require(sim.Player.TechLevel == 3, $"tech battle fixture failed to reach TechLevel 3 (got {sim.Player.TechLevel}).");
        Require(
            sim.GetPlayerActions().First(a => a.BuildingId == firstHigh.Id).Enabled,
            "previously tech-locked root must become enabled once TechLevel 3 is researched.");

        var extraRootDefs = new[] { "h037", "h015" }
            .Select(id => producers.FirstOrDefault(d => d.Id == id))
            .Where(d => d is not null)
            .Select(d => d!)
            .Where(d => !highRoots.Contains(d) && !roots.Contains(d))
            .ToList();
        var h037 = extraRootDefs.FirstOrDefault(d => d.Id == "h037");
        if (h037 is not null)
        {
            Require(sim.TryPlayerPlace(h037.Id, upper.X + 590, upper.Y + upper.Height * 0.5, out var cMsg),
                "h037 placement failed: " + cMsg);
        }
        var h015 = extraRootDefs.FirstOrDefault(d => d.Id == "h015");
        if (h015 is not null)
        {
            Require(sim.TryPlayerPlace(h015.Id, lower.X + 130, lower.Y + lower.Height * 0.5, out var gMsg),
                "h015 placement failed: " + gMsg);
        }
        var spots = new (double X, double Y)[]
        {
            (upper.X + 820, upper.Y + upper.Height * 0.5),
            (upper.X + 1050, upper.Y + upper.Height * 0.5),
            (lower.X + 360, lower.Y + lower.Height * 0.5),
            (lower.X + 590, lower.Y + lower.Height * 0.5),
        };
        var placedHigh = 0;
        foreach (var def in highRoots.Where(d => d.Id != "h015").Take(spots.Length))
        {
            Require(sim.TryPlayerPlace(def.Id, spots[placedHigh].X, spots[placedHigh].Y, out var hMsg),
                $"unlocked high-tier root {def.Id} failed to place: {hMsg}");
            placedHigh++;
        }

        var upgradedIds = new HashSet<string>(StringComparer.Ordinal);
        var trackedHighInstances = new HashSet<long>();
        var sawHighSpawn = false;
        var sawHighTierCombat = false;
        var maxTierEver = 0;
        var maxAliveTierNow = 0;
        for (var tick = 0; tick < 25 * 160 && sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            if (tick % 50 == 0)
            {
                sim.TryPlayerBuyFoodIncrease(out _);
            }
            if (tick % 25 == 0)
            {
                var up = sim.GetPlayerActions()
                    .Where(a => a.IsUpgrade && a.Enabled && sim.Data.GetBuilding(a.BuildingId).RequiredTechLevel >= 2)
                    .OrderByDescending(a => sim.Data.GetBuilding(a.BuildingId).RequiredTechLevel)
                    .FirstOrDefault();
                if (up is not null && sim.TryPlayerAction(up.BuildingId, out _))
                {
                    upgradedIds.Add(up.BuildingId);
                }
            }

            sim.Step();
            maxAliveTierNow = 0;
            foreach (var u in sim.Units)
            {
                if (!u.IsAlive) continue;
                if (u.Owner == FactionId.Player)
                {
                    var t = tierMap.TryGetValue(u.Definition.Id, out var tt) ? tt : 0;
                    if (t > maxAliveTierNow) maxAliveTierNow = t;
                    if (t > maxTierEver) maxTierEver = t;
                    if (t >= 2)
                    {
                        trackedHighInstances.Add(u.InstanceId);
                        sawHighSpawn = true;
                    }
                }
            }
            foreach (var dmg in sim.StepDamageEvents)
            {
                if (dmg.Amount <= 0 || dmg.TargetIsCastle) continue;
                if (dmg.SourceInstanceId is long sid && trackedHighInstances.Contains(sid) ||
                    dmg.TargetInstanceId is long tid && trackedHighInstances.Contains(tid))
                {
                    sawHighTierCombat = true;
                }
            }
            if (tick >= 25 * 35 && maxTierEver >= 3 && sawHighSpawn && sawHighTierCombat && maxAliveTierNow >= 2)
            {
                for (var extra = 0; extra < 10 && sim.Outcome == BattleOutcome.Ongoing; extra++)
                {
                    sim.Step();
                }
                break;
            }
        }

        Require(maxTierEver >= 3, $"researched and upgraded battle must field tier-3 units (maxTierEver={maxTierEver}).");
        Require(sawHighSpawn, "researched/upgraded high-tier producers must spawn tier>=2 units on the field.");
        Require(sawHighTierCombat, "high-tier units must participate in live combat before capture.");
        UpdateButtons();
        _view.QueueRedraw();
        await CaptureFrameAsync(directory, "15-tech-mode-battle");
        await CaptureFrameWithZoomAsync(directory, "15-tech-mode-battle", ComputeFrontlineWorldX());

        // Iteration 83.1: verify enemy counter card and top bridge badge settlement hover visually.
        var hoverEnemy = sim.Units
            .Where(u => u.IsAlive && u.Owner == FactionId.Enemy && sim.IsUnitVisibleToFaction(FactionId.Player, u))
            .OrderBy(u => Math.Abs(u.X - sim.LaneClaimCenter))
            .FirstOrDefault();
        if (hoverEnemy is not null)
        {
            var enemyScreen = _view.GetRenderedUnitScreenCenter(sim, hoverEnemy);
            await MovePointerAsync(enemyScreen);
            Require(
                _hoverHud.Visible && _hoverHud.HasContent,
                "hovering an enemy unit must show its counter card.");
            await CaptureFrameAsync(directory, "15b-enemy-counter-hover");
        }

        await MovePointerAsync(UiLayout.TopMidfieldRect.GetCenter());
        Require(
            _hoverHud.Visible && _hoverHud.CurrentTitle.Contains("中场"),
            "hovering the midfield sentence must show lane settlement details.");
        await CaptureFrameAsync(directory, "15c-bridge-badge-hover");
        await MovePointerAsync(new Vector2(960, 240));
        GD.Print(
            $"[BastionDuel] tech battle probe techLevel={sim.Player.TechLevel} placedHighRoots={placedHigh} " +
            $"upgrades={upgradedIds.Count} maxTierEver={maxTierEver} maxAliveTierNow={maxAliveTierNow} " +
            $"aliveUnits={sim.Units.Count(u => u.IsAlive)} tier3PlusCombat=True arenaWidth={BattleGeometry.ArenaWidth:0}");
    }

    private async Task ProbeUpgradeSourceChoiceAsync()
    {
        // UI-state probe only: use a rich fixture so the test exercises the
        // multiple-source selection path without waiting through the slow
        // opening economy. Normal capture/showcase below resets this state.
        var fixture = _gameData.WithSlice(_slice with { StartingGold = 1000 });
        _sim = new BattleSimulation(fixture, seed: 77, enableAi: false);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        ResetMapInteraction();
        UpdateButtons();
        _view.QueueRedraw();

        var top = ShowcasePoint(PlacementPlot.Upper, 0.32);
        var bottom = ShowcasePoint(PlacementPlot.Lower, 0.68);
        var empty = ShowcasePoint(PlacementPlot.Upper, 0.90);
        await PushKeyAsync(Key.Key1);
        await ClickMapAsync(top);
        await PushKeyAsync(Key.Key1);
        await ClickMapAsync(bottom);
        for (var tick = 0; tick < 25; tick++)
        {
            _sim.Step();
        }

        // Clear the selected-building shortcut, then ask to upgrade h039
        // (visible hotkey 2, immediately after its parent 军营).
        await ClickMapAsync(empty);
        var selectionCleared = _selectedSlot is null && _mapInputMode == MapInputMode.None;
        await PushKeyAsync(Key.Key2);
        var pickModeOk =
            selectionCleared &&
            _mapInputMode == MapInputMode.PickUpgradeSource &&
            _view.UpgradeSourceBuildingId == "h039" &&
            _sim.Player.Slots[0]?.Definition.Id == "h000" &&
            _sim.Player.Slots[1]?.Definition.Id == "h000";
        await CaptureFrameAsync(_captureDirectory!, "02b-guidance-upgrade-source");

        await ClickMapAsync(top);
        var choiceOk =
            pickModeOk &&
            _mapInputMode == MapInputMode.None &&
            _sim.Player.Slots[0]?.Definition.Id == "h039" &&
            UiLayout.PlotForPoint(_sim, FactionId.Player, _sim.Player.Slots[0]!.CenterX, _sim.Player.Slots[0]!.CenterY) == PlacementPlot.Upper &&
            Math.Abs(_sim.Player.Slots[0]!.CenterX - top.X) < 0.01 &&
            _sim.Player.Slots[1]?.Definition.Id == "h000" &&
            UiLayout.PlotForPoint(_sim, FactionId.Player, _sim.Player.Slots[1]!.CenterX, _sim.Player.Slots[1]!.CenterY) == PlacementPlot.Lower &&
            Math.Abs(_sim.Player.Slots[1]!.CenterX - bottom.X) < 0.01 &&
            _sim.Player.Gold == 625;
        GD.Print(
            $"[BastionDuel] upgrade source probe multiple_sources=True pick_mode={pickModeOk} " +
            $"chosen_top={choiceOk} gold={_sim.Player.Gold}");
        if (!choiceOk)
        {
            throw new InvalidOperationException("Synthetic upgrade-source selection probe failed.");
        }
    }

    /// <summary>
    /// Full product-shell probe: real menu/help/settings/start/pause/resume/
    /// restart/result/play-again/menu Controls at both required resolutions.
    /// </summary>
    private async Task ProbeShellFlowAsync(string directory)
    {
        Require(
            DisplaySettingsStore.SettingsPath == DisplaySettingsStore.CaptureSettingsPath,
            $"capture must use the isolated settings path, got {DisplaySettingsStore.SettingsPath}.");
        var seeded = DisplaySettingsStore.Load();
        Require(
            seeded == new DisplaySettings(true, 1920, 1080),
            $"capture isolated settings must be pre-seeded with fullscreen 1920x1080, got {seeded}.");
        GD.Print(
            $"[BastionDuel] shell settings seed isolated=True path={DisplaySettingsStore.SettingsPath} " +
            $"fullscreen=True width=1920 height=1080 real_path={DisplaySettingsStore.DefaultSettingsPath}");

        Require(_screen == AppScreen.Battle && _sim.Outcome != BattleOutcome.Ongoing, "shell probe must begin at the legacy result.");
        Require(_resultPanel.IsVisibleInTree(), "result panel is not visible in tree at shell start.");
        RequireControlVisible(_resultPanel.PlayAgainButton, "result play-again button");
        RequireControlVisible(_resultPanel.MenuButton, "result menu button");

        var finishedSim = _sim;
        var finishedRng = _sim.RngState;
        await ClickControlAsync(_resultPanel.MenuButton);
        Require(!_resultPanel.IsVisibleInTree(), "result panel must hide after its menu button.");
        RequireFreshBattle("result-menu", finishedSim, finishedRng, expectBattle: false);
        Require(_menuPanel.IsVisibleInTree(), "main menu must be visible in tree after the result menu button.");

        await ProbeShellPassAsync(directory, 1280, 720);
        await ProbeShellPassAsync(directory, 1920, 1080);

        // Leave the developer probe with the windowed 1280x720 default persisted.
        await SetWindowSizeAsync(1280, 720);
        await ClickControlAsync(_menuPanel.SettingsButton);
        Require(_settingsPanel.IsVisibleInTree(), "settings panel must be visible for probe cleanup.");
        await ClickControlAsync(_settingsPanel.Resolution1280Button);
        await ClickControlAsync(_settingsPanel.ApplyButton);
        await VerifyAppliedSettingsAsync("cleanup", 1280, 720, false);
        await ClickControlAsync(_settingsPanel.BackButton);
        Require(_menuPanel.IsVisibleInTree(), "main menu must be visible after probe cleanup.");

        await ProbeSettingsSaveFailureAsync();

        var realAfter = ReadRealSettingsSnapshot();
        Require(
            realAfter == _realSettingsBeforeCapture,
            $"capture modified the real {DisplaySettingsStore.DefaultSettingsPath} (before={_realSettingsBeforeCapture.Exists}/{_realSettingsBeforeCapture.Text.Length} chars, after={realAfter.Exists}/{realAfter.Text.Length} chars).");
        GD.Print(
            $"[BastionDuel] shell settings real_config_unchanged=True path={DisplaySettingsStore.DefaultSettingsPath} exists={realAfter.Exists}");
        DisplaySettingsStore.UseDefaultSettingsPath();

        GD.Print("[BastionDuel] shell probe complete shell_flow=True passes=2 resolutions=1280x720,1920x1080");
    }

    private async Task ProbeShellPassAsync(string directory, int width, int height)
    {
        var label = $"{width}x{height}";
        await SetWindowSizeAsync(width, height);
        if (_screen != AppScreen.Menu)
        {
            ShowMenu();
        }

        Require(_screen == AppScreen.Menu && _menuPanel.IsVisibleInTree() && !_battleLayer.IsVisibleInTree(), $"[{label}] menu screen is not active.");
        RequireControlVisible(_menuPanel.StartButton, "menu start button");
        RequireControlVisible(_menuPanel.HelpButton, "menu help button");
        RequireControlVisible(_menuPanel.SettingsButton, "menu settings button");
        RequireControlVisible(_menuPanel.QuitButton, "menu quit button");
        await CaptureShellFrameAsync(directory, $"shell-{label}-menu", width, height);

        // Help (static).
        await ClickControlAsync(_menuPanel.HelpButton);
        Require(_screen == AppScreen.Menu && _helpPanel.IsVisibleInTree() && !_menuPanel.IsVisibleInTree(), $"[{label}] help panel is not visible in tree.");
        RequireControlVisible(_helpPanel.BackButton, "help back button");
        await CaptureShellFrameAsync(directory, $"shell-{label}-help", width, height);
        await ClickControlAsync(_helpPanel.BackButton);
        Require(_menuPanel.IsVisibleInTree() && !_helpPanel.IsVisibleInTree(), $"[{label}] help back must return to the menu.");

        // Encyclopedia placeholder: entry is visible, returns through Esc and
        // through the real back button, and never pretends to be filled data.
        await ClickControlAsync(_menuPanel.EncyclopediaButton);
        Require(
            _screen == AppScreen.Menu && _encyclopediaPanel.IsVisibleInTree() && !_menuPanel.IsVisibleInTree(),
            $"[{label}] encyclopedia panel is not visible in tree.");
        RequireControlVisible(_encyclopediaPanel.BackButton, "encyclopedia back button");
        await ClickControlAsync(_encyclopediaPanel.BackButton);
        Require(
            _menuPanel.IsVisibleInTree() && !_encyclopediaPanel.IsVisibleInTree(),
            $"[{label}] encyclopedia back must return to the menu.");

        // Display settings: persisted state reloads, both resolutions apply through
        // real controls, and (on the 1920 pass) fullscreen applies and reverts.
        var savedBefore = DisplaySettingsStore.Load();
        await ClickControlAsync(_menuPanel.SettingsButton);
        Require(_settingsPanel.IsVisibleInTree() && !_menuPanel.IsVisibleInTree(), $"[{label}] settings panel is not visible in tree.");
        RequireControlVisible(_settingsPanel.WindowedButton, "settings windowed button");
        RequireControlVisible(_settingsPanel.FullscreenButton, "settings fullscreen button");
        RequireControlVisible(_settingsPanel.Resolution1280Button, "settings 1280x720 button");
        RequireControlVisible(_settingsPanel.Resolution1600Button, "settings 1600x900 button");
        RequireControlVisible(_settingsPanel.Resolution1920Button, "settings 1920x1080 button");
        RequireControlVisible(_settingsPanel.ApplyButton, "settings apply button");
        RequireControlVisible(_settingsPanel.BackButton, "settings back button");
        Require(_settingsPanel.SavedSettings == savedBefore, $"[{label}] settings panel disk state mismatch on entry.");
        RequirePersistedSelection(_settingsPanel, savedBefore, label);

        if (savedBefore.Fullscreen)
        {
            // The capture seed (and a real player who previously saved fullscreen)
            // loads pending fullscreen from disk. Normalise to windowed with the
            // real Windowed toggle before the first Apply, not by hand-editing state.
            Require(
                _settingsPanel.FullscreenButton.ButtonPressed && !_settingsPanel.WindowedButton.ButtonPressed,
                $"[{label}] persisted fullscreen must be selected on settings entry.");
            await ClickControlAsync(_settingsPanel.WindowedButton);
            Require(
                !_settingsPanel.FullscreenButton.ButtonPressed && _settingsPanel.WindowedButton.ButtonPressed,
                $"[{label}] Windowed button must select windowed mode.");
            Require(
                DisplaySettingsStore.Load().Fullscreen && _settingsPanel.SavedSettings.Fullscreen,
                $"[{label}] selecting Windowed must not write the saved state before Apply.");
            Require(
                GetWindow().Mode == Window.ModeEnum.Windowed,
                $"[{label}] selecting Windowed must not change the live window before Apply.");
            GD.Print(
                $"[BastionDuel] shell settings {label} persisted_fullscreen_normalized=True via=WindowedButton " +
                $"saved_before_apply={DisplaySettingsStore.Describe(savedBefore)}");
        }

        await ClickControlAsync(width == 1280 ? _settingsPanel.Resolution1920Button : _settingsPanel.Resolution1280Button);
        await ClickControlAsync(_settingsPanel.ApplyButton);
        await VerifyAppliedSettingsAsync(label, width == 1280 ? 1920 : 1280, width == 1280 ? 1080 : 720, false);

        await ClickControlAsync(width == 1280 ? _settingsPanel.Resolution1280Button : _settingsPanel.Resolution1920Button);
        await ClickControlAsync(_settingsPanel.ApplyButton);
        await VerifyAppliedSettingsAsync(label, width, height, false);

        if (width == 1920)
        {
            await ClickControlAsync(_settingsPanel.FullscreenButton);
            await ClickControlAsync(_settingsPanel.ApplyButton);
            await VerifyAppliedSettingsAsync(label + "-fullscreen", width, height, true);

            // Exercise the normal-launch apply path: disturb the live window
            // without saving, then re-apply the persisted fullscreen setting.
            await SetWindowSizeAsync(1280, 720);
            Require(DisplaySettingsStore.Load() == new DisplaySettings(true, 1920, 1080), $"[{label}] fullscreen setting must remain persisted on disk.");
            _settingsPanel.ApplySavedToWindow();
            await WaitCaptureFramesAsync(3);
            Require(
                GetWindow().Mode == Window.ModeEnum.Fullscreen && DisplaySettingsStore.Load() == new DisplaySettings(true, 1920, 1080),
                $"[{label}] startup settings apply must restore persisted fullscreen (mode={GetWindow().Mode}).");
            GD.Print($"[BastionDuel] shell settings {label} reload persisted=True fullscreen=True after_restart_apply={DisplaySettingsStore.SettingsPath}");

            await ClickControlAsync(_settingsPanel.WindowedButton);
            await ClickControlAsync(_settingsPanel.ApplyButton);
            await VerifyAppliedSettingsAsync(label + "-windowed", width, height, false);
        }

        await WaitCaptureFramesAsync(2);
        await CaptureShellFrameAsync(directory, $"shell-{label}-settings", width, height);
        await ClickControlAsync(_settingsPanel.BackButton);
        Require(_menuPanel.IsVisibleInTree() && !_settingsPanel.IsVisibleInTree(), $"[{label}] settings back must return to the menu.");

        // Start a fresh battle from the menu.
        var beforeStartSim = _sim;
        var beforeStartRng = _sim.RngState;
        await ClickControlAsync(_menuPanel.StartButton);
        Require(_screen == AppScreen.Battle && _battleLayer.IsVisibleInTree() && !_menuPanel.IsVisibleInTree(), $"[{label}] start button did not enter the battle.");
        foreach (var button in _actionButtons)
        {
            RequireControlVisible(button, "battle action button");
        }

        RequireControlVisible(_restartButton, "battle HUD restart button");
        RequireFreshBattle("start", beforeStartSim, beforeStartRng, expectBattle: true);
        await CaptureShellFrameAsync(directory, $"shell-{label}-battle", width, height);

        // Space opens the real pause panel; paused input and time are frozen.
        await PushKeyAsync(Key.Space);
        Require(_paused && _view.Paused && _pausePanel.IsVisibleInTree(), $"[{label}] Space must open the pause panel.");
        Require(_screen == AppScreen.Battle, $"[{label}] pause must stay on the battle screen.");
        RequireControlVisible(_pausePanel.ResumeButton, "pause resume button");
        RequireControlVisible(_pausePanel.RestartButton, "pause restart button");
        RequireControlVisible(_pausePanel.MenuButton, "pause menu button");
        Require(_actionButtons.All(button => button.Disabled), $"[{label}] battle action buttons must be disabled while paused.");
        var pausedSim = _sim;
        var tickAtPause = _sim.Tick;
        var accumulatorAtPause = _accumulator;
        var goldAtPause = _sim.Player.Gold;
        await PushKeyAsync(Key.Key1);
        Require(ReferenceEquals(_sim, pausedSim) && _sim.Player.Slots[0] is null && _sim.Player.Gold == goldAtPause, $"[{label}] gameplay hotkey must be ignored while paused.");
        AdvanceBattle(0.5);
        Require(_sim.Tick == tickAtPause && _accumulator == accumulatorAtPause && _sim.Player.Gold == goldAtPause, $"[{label}] paused battle must not advance or accumulate time.");
        await ClickControlAsync(_pausePanel.ResumeButton);
        Require(!_paused && !_view.Paused && !_pausePanel.IsVisibleInTree(), $"[{label}] resume button must close the pause panel.");
        Require(_accumulator == accumulatorAtPause, $"[{label}] resume must not catch up paused time.");
        Require(!_actionButtons[0].Disabled, $"[{label}] action buttons must re-enable after resume.");
        var tickAtResume = _sim.Tick;
        AdvanceBattle(0.2);
        Require(
            _sim.Tick > tickAtResume && _accumulator < SimConstants.SecondsPerTick,
            $"[{label}] resumed battle must continue advancing for 0.2s (advanced {_sim.Tick - tickAtResume} ticks, accumulator={_accumulator}).");

        // Escape opens the very same pause panel; the real button resumes again.
        await PushKeyAsync(Key.Escape);
        Require(_paused && _view.Paused && _pausePanel.IsVisibleInTree(), $"[{label}] Esc must open the same pause panel.");
        await ClickControlAsync(_pausePanel.ResumeButton);
        Require(!_paused && !_pausePanel.IsVisibleInTree(), $"[{label}] Esc pause must resume through the real button.");

        // Play until units, projectiles and statuses are dirty, then pause+restart.
            var plan = ProbeCombatPlan;
        var planIndex = 0;
        var dirty = false;
        // With the slower opening economy a fire mage needs time to
        // become affordable. Keep stepping in this developer probe until the
        // first projectile + burn state is visible (or the battle ends).
        while (_sim.Outcome == BattleOutcome.Ongoing && _sim.Tick < 5000)
        {
            _sim.Step();
            if (planIndex < plan.Length && _sim.TryPlayerAction(plan[planIndex], out var message))
            {
                planIndex++;
                SetStatus(message, isError: false);
            }

            var statusCount = _sim.Units.Sum(unit => _sim.GetStatuses(unit.InstanceId).Count);
            if (_sim.Projectiles.Count > 0 && statusCount > 0 && _sim.Units.Count > 0)
            {
                dirty = true;
                break;
            }
        }

        Require(dirty, $"[{label}] shell probe never reached a dirty battle state.");
        Require(_sim.Player.Slots.Any(slot => slot is not null), $"[{label}] dirty battle has no buildings.");
        var dirtyTick = _sim.Tick;
        var dirtyUnits = _sim.Units.Count;
        var dirtyProjectiles = _sim.Projectiles.Count;
        var dirtyStatuses = _sim.Units.Sum(unit => _sim.GetStatuses(unit.InstanceId).Count);
        var dirtyGold = _sim.Player.Gold;
        var preRestartSim = _sim;
        var preRestartRng = _sim.RngState;
        GD.Print(
            $"[BastionDuel] shell dirty {label} tick={dirtyTick} units={dirtyUnits} projectiles={dirtyProjectiles} statuses={dirtyStatuses} gold={dirtyGold} plan={planIndex}/{plan.Length}");

        await PushKeyAsync(Key.Space);
        Require(_paused && _pausePanel.IsVisibleInTree(), $"[{label}] Space must pause the dirty battle.");
        await CaptureShellFrameAsync(directory, $"shell-{label}-pause", width, height);
        Require(_paused && _pausePanel.IsVisibleInTree(), $"[{label}] pause panel must stay visible for the pause frame.");
        await ClickControlAsync(_pausePanel.RestartButton);
        RequireFreshBattle("pause-restart", preRestartSim, preRestartRng, expectBattle: true);
        Require(!_pausePanel.IsVisibleInTree() && !_resultPanel.IsVisibleInTree(), $"[{label}] restart must close pause and result panels.");

        // Finish a whole battle, show the real result panel, play again, return to menu.
        planIndex = 0;
        const long tickLimit = 15L * 60L * 25L;
        while (_sim.Outcome == BattleOutcome.Ongoing && _sim.Tick < tickLimit)
        {
            _sim.Step();
            if (planIndex < plan.Length && _sim.TryPlayerAction(plan[planIndex], out var message))
            {
                planIndex++;
                SetStatus(message, isError: false);
            }
        }

        Require(_sim.Outcome != BattleOutcome.Ongoing, $"[{label}] scripted battle did not reach a result.");
        ShowResult();
        await WaitCaptureFramesAsync(3);
        Require(_resultShown && _resultPanel.IsVisibleInTree() && !_pausePanel.IsVisibleInTree(), $"[{label}] result panel must be visible in tree.");
        RequireControlVisible(_resultPanel.PlayAgainButton, "result play-again button");
        RequireControlVisible(_resultPanel.MenuButton, "result menu button");
        Require(_actionButtons.All(button => button.Disabled), $"[{label}] battle action buttons must be disabled after the result.");
        GD.Print(
            $"[BastionDuel] shell result {label} outcome={_sim.Outcome} ticks={_sim.Tick} kills={_sim.Player.Kills} lost={_sim.Player.UnitsLost} bounty={_sim.Player.BountyGoldEarned}");
        await CaptureShellFrameAsync(directory, $"shell-{label}-result", width, height);

        var reachedResultSim = _sim;
        var reachedResultRng = _sim.RngState;
        await ClickControlAsync(_resultPanel.PlayAgainButton);
        RequireFreshBattle("result-again", reachedResultSim, reachedResultRng, expectBattle: true);
        Require(_battleLayer.IsVisibleInTree() && !_resultPanel.IsVisibleInTree(), $"[{label}] play-again must return to a fresh battle.");

        await PushKeyAsync(Key.Space);
        Require(_paused && _pausePanel.IsVisibleInTree(), $"[{label}] Space must pause the replay battle.");
        var beforeMenuSim = _sim;
        var beforeMenuRng = _sim.RngState;
        await ClickControlAsync(_pausePanel.MenuButton);
        RequireFreshBattle("pause-menu", beforeMenuSim, beforeMenuRng, expectBattle: false);
        Require(_screen == AppScreen.Menu && _menuPanel.IsVisibleInTree() && !_battleLayer.IsVisibleInTree(), $"[{label}] pause-menu must return to the main menu.");
        Require(!_helpPanel.IsVisibleInTree() && !_settingsPanel.IsVisibleInTree() && !_pausePanel.IsVisibleInTree() && !_resultPanel.IsVisibleInTree(), $"[{label}] only the menu must be visible after pause-menu.");

        GD.Print(
            $"[BastionDuel] shell probe pass {label} shell_flow=True menu=True help=True settings=True start=True space_pause=True esc_pause=True resume_button=True restart_reset=True result=True play_again_reset=True menu_reset=True");
    }

    private async Task VerifyAppliedSettingsAsync(string label, int width, int height, bool fullscreen)
    {
        await WaitCaptureFramesAsync(3);
        var window = GetWindow();
        var saved = DisplaySettingsStore.Load();
        var modeOk = fullscreen
            ? window.Mode == Window.ModeEnum.Fullscreen
            : window.Mode == Window.ModeEnum.Windowed;
        var sizeOk = fullscreen || window.Size == new Vector2I(width, height);
        var savedOk = saved.Fullscreen == fullscreen && saved.Width == width && saved.Height == height;
        var selectedOk = fullscreen
            ? _settingsPanel.FullscreenButton.ButtonPressed && !_settingsPanel.WindowedButton.ButtonPressed
            : !_settingsPanel.FullscreenButton.ButtonPressed && _settingsPanel.WindowedButton.ButtonPressed;
        var panelSavedOk = _settingsPanel.SavedSettings == saved && _settingsPanel.LastApplySucceeded;
        if (!modeOk || !sizeOk || !savedOk || !selectedOk || !panelSavedOk)
        {
            throw new InvalidOperationException(
                $"[{label}] settings apply mismatch: expected fullscreen={fullscreen} {width}x{height}; " +
                $"window mode={window.Mode} size={window.Size}; saved={saved}; selected_mode_ok={selectedOk}; " +
                $"panel_saved_ok={panelSavedOk}; last_apply_ok={_settingsPanel.LastApplySucceeded}; status='{_settingsPanel.StatusText}'.");
        }

        GD.Print(
            $"[BastionDuel] shell settings {label} applied=True fullscreen={fullscreen} window={window.Mode} size={window.Size} saved={DisplaySettingsStore.SettingsPath}:{saved.Width}x{saved.Height}:{saved.Fullscreen}");
    }

    /// <summary>
    /// Exercises a genuine ConfigFile.Save failure (the target path is a
    /// directory). The panel must not advance its saved state on failure.
    /// </summary>
    private async Task ProbeSettingsSaveFailureAsync()
    {
        const string failPath = "user://task6-save-failure-probe/settings.cfg";
        var failAbsolute = ProjectSettings.GlobalizePath(failPath);
        await ClickControlAsync(_menuPanel.SettingsButton);
        Require(_settingsPanel.IsVisibleInTree(), "settings panel must be visible for the save-failure probe.");
        if (File.Exists(failAbsolute))
        {
            File.Delete(failAbsolute);
        }

        if (Directory.Exists(failAbsolute))
        {
            Directory.Delete(failAbsolute, false);
        }

        // A directory at the target file path makes ConfigFile.Save fail.
        Directory.CreateDirectory(failAbsolute);
        try
        {
            DisplaySettingsStore.UseSettingsPath(failPath);
            _settingsPanel.ReloadFromDisk();
            var baseline = DisplaySettingsStore.Default;
            Require(
                DisplaySettingsStore.Load() == baseline && _settingsPanel.SavedSettings == baseline,
                $"save-failure baseline must fall back to defaults, got panel={_settingsPanel.SavedSettings}.");
            Require(
                _settingsPanel.Resolution1280Button.ButtonPressed && _settingsPanel.WindowedButton.ButtonPressed,
                "save-failure baseline must select windowed 1280x720.");
            await ClickControlAsync(_settingsPanel.Resolution1920Button);
            await ClickControlAsync(_settingsPanel.ApplyButton);
            await WaitCaptureFramesAsync(2);
            var diskAfter = DisplaySettingsStore.Load();
            Require(!_settingsPanel.LastApplySucceeded, "save-failure probe must report a failed save.");
            Require(
                _settingsPanel.SavedSettings == baseline && diskAfter == baseline,
                $"[save-failure] failed save must keep the saved state consistent with disk " +
                $"(panel={_settingsPanel.SavedSettings}, disk={diskAfter}, baseline={baseline}).");
            Require(
                _settingsPanel.PendingSettings == new DisplaySettings(false, 1920, 1080),
                $"[save-failure] failed save must keep the pending choice for retry, got {_settingsPanel.PendingSettings}.");
            Require(
                _settingsPanel.StatusText.Contains("失败") && _settingsPanel.StatusText.Contains("已保存仍为"),
                $"save-failure status must explain that saved state stayed unchanged: '{_settingsPanel.StatusText}'");
            Require(
                GetWindow().Size == new Vector2I(1920, 1080),
                "save failure must still apply the chosen window size to this session.");
            GD.Print(
                $"[BastionDuel] shell settings save_failure probe=True apply_ok=False saved_unchanged=True " +
                $"disk={diskAfter.Width}x{diskAfter.Height}:{diskAfter.Fullscreen} " +
                $"panel_saved={DisplaySettingsStore.Describe(_settingsPanel.SavedSettings)} pending=1920x1080 status_has_saved=True");
        }
        finally
        {
            DisplaySettingsStore.UseCaptureSettingsPath();
            if (File.Exists(failAbsolute))
            {
                File.Delete(failAbsolute);
            }

            if (Directory.Exists(failAbsolute))
            {
                Directory.Delete(failAbsolute, false);
            }

            // Remove the now-empty probe parent directory as well, so the
            // capture probe leaves no task6-save-failure-probe/ residue.
            var failParent = Path.GetDirectoryName(failAbsolute);
            if (failParent is not null &&
                Directory.Exists(failParent) &&
                Directory.GetFileSystemEntries(failParent).Length == 0)
            {
                Directory.Delete(failParent, false);
            }

            _settingsPanel.ReloadFromDisk();
        }

        await ClickControlAsync(_settingsPanel.BackButton);
        Require(_menuPanel.IsVisibleInTree() && !_settingsPanel.IsVisibleInTree(), "save-failure probe must return to the menu.");
    }

    private static (bool Exists, string Text) ReadRealSettingsSnapshot()
    {
        var path = ProjectSettings.GlobalizePath(DisplaySettingsStore.DefaultSettingsPath);
        return File.Exists(path) ? (true, File.ReadAllText(path)) : (false, string.Empty);
    }

    private static void RequirePersistedSelection(DisplaySettingsPanel panel, DisplaySettings saved, string label)
    {
        var modeOk = saved.Fullscreen
            ? panel.FullscreenButton.ButtonPressed && !panel.WindowedButton.ButtonPressed
            : !panel.FullscreenButton.ButtonPressed && panel.WindowedButton.ButtonPressed;
        var resolutionOk = saved.Width switch
        {
            1280 => panel.Resolution1280Button.ButtonPressed,
            1600 => panel.Resolution1600Button.ButtonPressed,
            1920 => panel.Resolution1920Button.ButtonPressed,
            _ => false,
        };
        Require(modeOk && resolutionOk, $"[{label}] settings buttons do not reflect the persisted values {saved}.");
    }

    private async Task SetWindowSizeAsync(int width, int height)
    {
        var window = GetWindow();
        if (window.Mode != Window.ModeEnum.Windowed)
        {
            window.Mode = Window.ModeEnum.Windowed;
            await WaitCaptureFramesAsync(2);
        }

        window.Size = new Vector2I(width, height);
        // TextServer autowrap and container layout settle over several frames
        // in the exported runtime after a resize. Let the help page
        // finish reflowing before it is captured or its footer is clicked.
        await WaitCaptureFramesAsync(12);
        Require(window.Size == new Vector2I(width, height), $"Window size {width}x{height} was requested but is {window.Size}.");
    }

    private async Task CaptureShellFrameAsync(string directory, string name, int expectedWidth, int expectedHeight)
    {
        await WaitCaptureFramesAsync(4);
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException($"Viewport image for '{name}' is empty.");
        }

        if (image.GetWidth() != expectedWidth || image.GetHeight() != expectedHeight)
        {
            throw new InvalidOperationException(
                $"Shell frame '{name}' is {image.GetWidth()}x{image.GetHeight()}, expected {expectedWidth}x{expectedHeight}.");
        }

        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        if (error != Error.Ok)
        {
            throw new IOException($"Could not save {path}: {error}");
        }

        GD.Print(
            $"[BastionDuel] shell frame {name}.png {image.GetWidth()}x{image.GetHeight()} screen={_screen} " +
            $"menu={_menuPanel.IsVisibleInTree()} help={_helpPanel.IsVisibleInTree()} settings={_settingsPanel.IsVisibleInTree()} " +
            $"battle={_battleLayer.IsVisibleInTree()} pause={_pausePanel.IsVisibleInTree()} result={_resultPanel.IsVisibleInTree()} " +
            $"paused={_paused} tick={_sim.Tick}");
    }

    private void RequireFreshBattle(string label, BattleSimulation previousSim, ulong previousRngState, bool expectBattle)
    {
        var sim = _sim;
        var player = sim.Player;
        var enemy = sim.Enemy;
        var slotsEmpty = player.Slots.All(slot => slot is null) && enemy.Slots.All(slot => slot is null);
        var actions = sim.GetPlayerActions();
        var actionInputReset = _actionButtons.Length == actions.Count &&
            _actionButtons.Select((button, index) => button.Disabled == !actions[index].Enabled).All(ok => ok) &&
            !_restartButton.Disabled;
        var statuses = sim.Units.Sum(unit => sim.GetStatuses(unit.InstanceId).Count);
        var ok =
            !ReferenceEquals(sim, previousSim) &&
            sim.Tick == 0 &&
            sim.Outcome == BattleOutcome.Ongoing &&
            sim.Units.Count == 0 &&
            sim.Projectiles.Count == 0 &&
            statuses == 0 &&
            sim.RngState == _freshRngState &&
            sim.RngState != previousRngState &&
            player.Gold == _slice.StartingGold &&
            player.Lumber == _slice.StartingLumber &&
            player.CastleHp == _slice.Castle.MaxHp &&
            player.Kills == 0 &&
            player.UnitsLost == 0 &&
            player.UnitsSpawned == 0 &&
            player.BountyGoldEarned == 0 &&
            slotsEmpty &&
            enemy.Gold == _slice.StartingGold &&
            enemy.Lumber == _slice.StartingLumber &&
            enemy.CastleHp == _slice.Castle.MaxHp &&
            enemy.Kills == 0 &&
            enemy.UnitsLost == 0 &&
            enemy.UnitsSpawned == 0 &&
            enemy.BountyGoldEarned == 0 &&
            sim.GetLaneOwner() is null &&
            !_paused &&
            !_view.Paused &&
            _accumulator == 0 &&
            !_resultShown &&
            !_pausePanel.IsVisibleInTree() &&
            !_resultPanel.IsVisibleInTree() &&
            ReferenceEquals(_view.Simulation, sim) &&
            actionInputReset &&
            (expectBattle
                ? _screen == AppScreen.Battle && _battleLayer.IsVisibleInTree() && !_menuPanel.IsVisibleInTree()
                : _screen == AppScreen.Menu && _menuPanel.IsVisibleInTree() && !_battleLayer.IsVisibleInTree());
        if (!ok)
        {
            throw new InvalidOperationException(
                $"Fresh battle check failed after {label}. new_sim={!ReferenceEquals(sim, previousSim)} tick={sim.Tick} outcome={sim.Outcome} " +
                $"units={sim.Units.Count} projectiles={sim.Projectiles.Count} statuses={statuses} rng_fresh={sim.RngState == _freshRngState} rng_changed={sim.RngState != previousRngState} " +
                $"player_gold={player.Gold} player_lumber={player.Lumber} player_hp={player.CastleHp} player_kills={player.Kills} player_lost={player.UnitsLost} " +
                $"player_spawned={player.UnitsSpawned} player_bounty={player.BountyGoldEarned} enemy_gold={enemy.Gold} enemy_hp={enemy.CastleHp} slots_empty={slotsEmpty} " +
                $"paused={_paused} view_paused={_view.Paused} accumulator={_accumulator} result_shown={_resultShown} action_input_reset={actionInputReset} screen={_screen}");
        }

        GD.Print(
            $"[BastionDuel] shell reset {label} fresh=True new_sim=True generation={_battleGeneration} tick=0 outcome=Ongoing " +
            $"player_gold={player.Gold} player_lumber={player.Lumber} player_hp={player.CastleHp:0} kills={player.Kills} lost={player.UnitsLost} " +
            $"spawned={player.UnitsSpawned} bounty={player.BountyGoldEarned} enemy_gold={enemy.Gold} enemy_hp={enemy.CastleHp:0} " +
            $"slots=null/{player.Slots.Count + enemy.Slots.Count} projectiles=0 statuses=0 rng_initial=True paused=False accumulator=0");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void RequireControlVisible(Control control, string description)
    {
        Require(control.IsVisibleInTree(), $"{description} '{control.Name}' is not visible in tree.");
    }

    private void PushSyntheticInput(InputEvent @event)
    {
        var previous = _pushingSyntheticInput;
        _pushingSyntheticInput = true;
        try
        {
            GetViewport().PushInput(@event, true);
        }
        finally
        {
            _pushingSyntheticInput = previous;
        }
    }

    private async Task HoverControlAsync(Control control)
    {
        if (!control.IsVisibleInTree())
        {
            throw new InvalidOperationException($"Cannot hover hidden control '{control.Name}'.");
        }

        var center = control.GlobalPosition + control.Size / 2f;
        PushSyntheticInput(
            new InputEventMouseMotion { Position = center, GlobalPosition = center });
        await WaitCaptureFramesAsync(2);
        UpdateHoverHud();
        await WaitCaptureFramesAsync(1);
    }

    private async Task MovePointerAsync(Vector2 point)
    {
        PushSyntheticInput(
            new InputEventMouseMotion { Position = point, GlobalPosition = point });
        await WaitCaptureFramesAsync(2);
        UpdateHoverHud();
        await WaitCaptureFramesAsync(1);
    }

    private async Task ClickControlAsync(Control control)
    {
        if (!control.IsVisibleInTree())
        {
            throw new InvalidOperationException($"Cannot click hidden control '{control.Name}'.");
        }

        if (control is BaseButton { Disabled: true })
        {
            throw new InvalidOperationException($"Cannot click disabled control '{control.Name}'.");
        }

        var center = control.GlobalPosition + control.Size / 2f;
        PushSyntheticInput(
            new InputEventMouseMotion { Position = center, GlobalPosition = center });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = center,
                GlobalPosition = center,
                ButtonIndex = MouseButton.Left,
                ButtonMask = MouseButtonMask.Left,
                Pressed = true,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = center,
                GlobalPosition = center,
                ButtonIndex = MouseButton.Left,
                Pressed = false,
            });
        await WaitCaptureFramesAsync(2);
    }

    private async Task ClickPointAsync(Vector2 point)
    {
        PushSyntheticInput(
            new InputEventMouseMotion { Position = point, GlobalPosition = point });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Left,
                ButtonMask = MouseButtonMask.Left,
                Pressed = true,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Left,
                Pressed = false,
            });
        await WaitCaptureFramesAsync(2);
    }

    private Vector2 PlacementPoint(PlacementPlot plot)
    {
        var zone = _sim.GetPlacementZone(FactionId.Player, plot);
        return new Vector2(
            (float)(zone.X + zone.Width * 0.5),
            (float)(zone.Y + zone.Height * 0.5));
    }

    private Vector2 ShowcasePoint(PlacementPlot plot, double horizontalFraction)
    {
        var zone = _sim.GetPlacementZone(FactionId.Player, plot);
        return new Vector2(
            (float)(zone.X + zone.Width * horizontalFraction),
            (float)(zone.Y + zone.Height * 0.5));
    }

    // Map probe helpers take world coordinates (the 4800-wide arena used by
    // BastionCore) and convert once to viewport coordinates before pushing
    // synthetic input; Main._Input converts viewport coordinates back to world.
    private async Task ClickMapAsync(Vector2 worldPoint)
    {
        var point = UiLayout.WorldToScreen(worldPoint);
        PushSyntheticInput(
            new InputEventMouseMotion
            {
                Position = point,
                GlobalPosition = point,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Left,
                ButtonMask = MouseButtonMask.Left,
                Pressed = true,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Left,
                Pressed = false,
            });
        await WaitCaptureFramesAsync(2);
    }

    private async Task RightClickMapAsync(Vector2 worldPoint)
    {
        var point = UiLayout.WorldToScreen(worldPoint);
        PushSyntheticInput(
            new InputEventMouseMotion
            {
                Position = point,
                GlobalPosition = point,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Right,
                ButtonMask = MouseButtonMask.Right,
                Pressed = true,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = point,
                GlobalPosition = point,
                ButtonIndex = MouseButton.Right,
                Pressed = false,
            });
        await WaitCaptureFramesAsync(2);
    }

    private async Task DragMapAsync(Vector2 worldFrom, Vector2 worldTo)
    {
        var from = UiLayout.WorldToScreen(worldFrom);
        var to = UiLayout.WorldToScreen(worldTo);
        var midpoint = from.Lerp(to, 0.5f);
        PushSyntheticInput(
            new InputEventMouseMotion
            {
                Position = from,
                GlobalPosition = from,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = from,
                GlobalPosition = from,
                ButtonIndex = MouseButton.Left,
                ButtonMask = MouseButtonMask.Left,
                Pressed = true,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseMotion
            {
                Position = midpoint,
                GlobalPosition = midpoint,
                ButtonMask = MouseButtonMask.Left,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseMotion
            {
                Position = to,
                GlobalPosition = to,
                ButtonMask = MouseButtonMask.Left,
            });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventMouseButton
            {
                Position = to,
                GlobalPosition = to,
                ButtonIndex = MouseButton.Left,
                Pressed = false,
            });
        await WaitCaptureFramesAsync(2);
    }

    private async Task PushKeyAsync(Key key)
    {
        PushSyntheticInput(
            new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        await WaitCaptureFramesAsync(1);
        PushSyntheticInput(
            new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
        await WaitCaptureFramesAsync(1);
    }

    private async Task WaitCaptureFramesAsync(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static readonly StyleBoxEmpty SharedCardProbeEmptyBox = new();

    private static string? ParseCardHudArgs(string[] args, out bool enabled, out string style)
    {
        // Card-style bottom bar is the default production HUD; pass --card-hud=off
        // (or --card-hud=compact) on the command line to switch back for comparison.
        enabled = true;
        style = CardHudLayout.TallStyle;
        foreach (var arg in args)
        {
            if (arg == "--card-hud-probe")
            {
                enabled = true;
                continue;
            }

            string? value = null;
            if (arg.StartsWith("--card-hud-style=", StringComparison.Ordinal))
            {
                value = arg["--card-hud-style=".Length..].Trim().ToLowerInvariant();
            }
            else if (arg.StartsWith("--card-hud=", StringComparison.Ordinal))
            {
                var raw = arg["--card-hud=".Length..].Trim().ToLowerInvariant();
                if (raw is "off" or "none" or "legacy")
                {
                    enabled = false;
                    continue;
                }

                value = raw;
            }

            if (value is null)
            {
                continue;
            }

            if (value is not (CardHudLayout.CompactStyle or CardHudLayout.TallStyle))
            {
                enabled = false;
                return $"unknown style '{value}' (expected compact, tall, or off)";
            }

            style = value;
            enabled = true;
        }

        return null;
    }

    private static Font? LoadTitleFont(Font fallback)
    {
        const string path = "res://assets/fonts/CFTitleSubset.ttf";
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning($"[BastionDuel] title font missing: {path}");
            return null;
        }

        var file = GD.Load<FontFile>(path);
        if (file is null)
        {
            GD.PushWarning($"[BastionDuel] title font failed to load: {path}");
            return null;
        }

        return new FontVariation
        {
            BaseFont = file,
            Fallbacks = new Godot.Collections.Array<Font> { fallback },
        };
    }

    private static void ClearCardProbeButtonBoxes(Button button)
    {
        button.Text = string.Empty;
        foreach (var boxName in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
        {
            button.AddThemeStyleboxOverride(boxName, SharedCardProbeEmptyBox);
        }
    }

    private Panel? _actionPanel;
    private Button? _actionUpgradeButton;
    private Button? _actionDemolishButton;
    private Button? _actionAutoSpawnButton;

    /// <summary>87.3.3: builds the selected-building action panel inside the legend rect.</summary>
    private void BuildSelectedBuildingActionPanel()
    {
        _actionPanel = null;
        _actionUpgradeButton = null;
        _actionDemolishButton = null;
        _actionAutoSpawnButton = null;
        if (_productionLayout is null || _actionBarLayer is null)
        {
            return;
        }

        var legend = CardHudLayout.LegendRectFor(_productionLayout, _cardHudStyle);
        var panel = new Panel
        {
            Name = "SelectedBuildingActionPanel",
            Position = legend.Position,
            Size = legend.Size,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        panel.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(UiPalette.Slate, UiPalette.Brass, 1f, 6));
        _actionBarLayer.AddChild(panel);
        _actionPanel = panel;

        const float buttonHeight = 48f;
        const float gap = 8f;
        const float upgradeWidth = 108f;
        const float demolishWidth = 158f;
        const float autoSpawnWidth = 118f;
        var totalWidth = upgradeWidth + demolishWidth + autoSpawnWidth + gap * 2f;
        var startX = (legend.Size.X - totalWidth) * 0.5f;
        var startY = (legend.Size.Y - buttonHeight) * 0.5f;

        _actionUpgradeButton = CreateButton(
            "SelectedUpgradeButton",
            "U 升级",
            new Vector2(startX, startY),
            new Vector2(upgradeWidth, buttonHeight),
            13,
            accent: false,
            parent: panel);
        _actionUpgradeButton.TooltipText = "快捷键 U：把选中建筑升级为下一级";
        _actionDemolishButton = CreateButton(
            "SelectedDemolishButton",
            "Del 拆除·退50%金",
            new Vector2(startX + upgradeWidth + gap, startY),
            new Vector2(demolishWidth, buttonHeight),
            12,
            accent: false,
            parent: panel);
        _actionDemolishButton.TooltipText = "快捷键 Del：3 秒内再按一次确认拆除，仅返还 50% 金";
        _actionAutoSpawnButton = CreateButton(
            "SelectedAutoSpawnButton",
            "G 自动出兵",
            new Vector2(startX + upgradeWidth + demolishWidth + gap * 2f, startY),
            new Vector2(autoSpawnWidth, buttonHeight),
            13,
            accent: false,
            parent: panel);
        _actionAutoSpawnButton.TooltipText = "快捷键 G：切换该建筑的自动出兵";

        _actionUpgradeButton.Pressed += () =>
        {
            if (_selectedSlot is int slot)
            {
                PlayUiClick();
                OnQuickUpgradeSelected(slot);
            }
        };
        _actionDemolishButton.Pressed += () =>
        {
            if (_selectedSlot is int slot)
            {
                OnDemolishSelected(slot);
            }
        };
        _actionAutoSpawnButton.Pressed += () =>
        {
            PlayUiClick();
            OnAutoSpawnPressed();
        };
    }

    /// <summary>87.3.3: shows the action panel only while a player building is selected.</summary>
    private void UpdateActionPanel()
    {
        if (_actionPanel is null || !GodotObject.IsInstanceValid(_actionPanel) || !_actionPanel.IsInsideTree())
        {
            BuildSelectedBuildingActionPanel();
        }

        if (_actionPanel is null || _view is null)
        {
            return;
        }

        var show = _screen == AppScreen.Battle &&
                   _sim is not null &&
                   _sim.IsProduction &&
                   _cardHudProbe &&
                   _selectedSlot is int slot &&
                   slot >= 0 &&
                   slot < _sim.Player.Slots.Count &&
                   _sim.Player.Slots[slot] is not null;
        _actionPanel.Visible = show;
        _view.ActionPanelVisible = show;
        if (!show || _sim is null || _selectedSlot is not int selected ||
            _sim.Player.Slots[selected] is not { } building)
        {
            return;
        }

        var definition = building.Definition;
        var hasUpgrade = _gameData.Buildings.Values.Any(candidate =>
            string.Equals(candidate.PreviousBuildingId, definition.Id, StringComparison.Ordinal));
        if (_actionUpgradeButton is not null)
        {
            _actionUpgradeButton.Disabled = !hasUpgrade;
        }

        if (_actionAutoSpawnButton is not null)
        {
            _actionAutoSpawnButton.Disabled = definition.SpawnUnitId is null || building.IsUnderConstruction;
        }
    }

    private void AttachCardProbeFace(
        Button button,
        int actionIndex,
        string hotkeyLabel,
        UiKit.ActionFamily family,
        string buildingId)
    {
        ClearCardProbeButtonBoxes(button);
        var cardBuilding = HudData.GetBuilding(buildingId);
        var face = new CardHudFace { Name = "CardHudFace" };
        button.AddChild(face);
        face.Configure(
            HudData,
            _sim?.PlayerSlice ?? _slice,
            buildingId,
            hotkeyLabel,
            _productionLayout!.BadgeForAction(actionIndex),
            _cardHudStyle,
            _uiFont,
            UiKit.ActionFamilyAccent(family),
            cardBuilding.GoldCost,
            cardBuilding.LumberCost,
            UiKit.TitleFont,
            ProductionBarLayout.PortraitSizeFor(_productionLayout!.Cells.Min(cell => cell.Rect.Size.X)));
        button.MouseEntered += face.QueueRedraw;
        button.MouseExited += face.QueueRedraw;
        _cardFaces[actionIndex] = face;
    }

    private async Task RunCardHudProbeCaptureAsync(string directory)
    {
        try
        {
            var scenarios = new[]
            {
                (Style: CardHudLayout.CompactStyle, Player: "精靈", Enemy: "人類", Full: "card_compact_elf.png", Zoom: "card_compact_bottom_zoom.png"),
                (Style: CardHudLayout.TallStyle, Player: "精靈", Enemy: "人類", Full: "card_tall_elf.png", Zoom: "card_tall_bottom_zoom.png"),
                (Style: CardHudLayout.TallStyle, Player: "人類", Enemy: "精靈", Full: "card_tall_human.png", Zoom: "card_tall_human_bottom_zoom.png"),
            };

            foreach (var scenario in scenarios)
            {
                var ok = await RunOneCardHudScenarioAsync(
                    directory,
                    scenario.Style,
                    scenario.Player,
                    scenario.Enemy,
                    scenario.Full,
                    scenario.Zoom);
                if (!ok)
                {
                    GD.PrintErr($"[BastionDuel] card hud probe FAILED for style={scenario.Style} race={scenario.Player}; exit=1");
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    GetTree().Quit(1);
                    return;
                }
            }

            GD.Print("[BastionDuel] card hud probe complete | all 6 PNGs saved and layout checks PASS");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"[BastionDuel] card hud probe EXCEPTION: {exception}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(1);
        }
    }

    private async Task<bool> RunOneCardHudScenarioAsync(
        string directory,
        string style,
        string playerRace,
        string enemyRace,
        string fullName,
        string zoomName)
    {
        _cardHudStyle = style;
        _menuPanel.SelectRaces(playerRace, enemyRace);
        _playerRace = playerRace;
        _enemyRace = enemyRace;
        _nextSeed = FirstSeed + 11;
        StartMatch();

        var enemyFixtureSlice = _gameData.GetRaceSlice(enemyRace) with
        {
            StartingGold = 9000,
            StartingLumber = 5000,
        };
        var fixtureData = _gameData
            .WithSlice(enemyFixtureSlice)
            .WithSlice(_slice with { StartingGold = 14000, StartingLumber = 9000 });
        _sim = new BattleSimulation(
            fixtureData,
            seed: 31,
            enableAi: true,
            enableTechMode: false,
            enableNuclearMode: false,
            playerRace: playerRace,
            enemyRace: enemyRace);
        _view.Simulation = _sim;
        _view.Paused = false;
        _paused = false;
        _accumulator = 0;
        _resultShown = false;
        _pausePanel.Visible = false;
        _resultPanel.Visible = false;
        _itemShopOpen = false;
        _itemShopPanel.Visible = false;
        _adviceCacheValid = false;
        ResetMapInteraction();
        _screen = AppScreen.Battle;
        _menuPanel.Visible = false;
        _battleLayer.Visible = true;
        _view.Visible = true;
        _actionBarLayer.Visible = true;

        var placement = _slice.BuildingPlacement;
        Vector2 GridPoint(PlacementPlot plot, int row, int col)
        {
            var zone = _sim.GetPlacementZone(FactionId.Player, plot);
            var usableX = zone.Width - placement.Width;
            return new Vector2(
                (float)(zone.X + placement.Width * 0.5 + usableX * col / 2.0),
                (float)(zone.Y + (row == 0 ? 48.0 : 144.0)));
        }

        int PlaceTracked(string buildingId, PlacementPlot plot, int row, int col)
        {
            var point = GridPoint(plot, row, col);
            Require(
                _sim.TryPlayerPlace(buildingId, point.X, point.Y, out var placeError),
                $"card hud showcase could not place building: {placeError}");
            for (var slot = 0; slot < _sim.Player.Slots.Count; slot++)
            {
                if (_sim.Player.Slots[slot] is { } state &&
                    Math.Abs(state.CenterX - point.X) < 1.0 &&
                    Math.Abs(state.CenterY - point.Y) < 1.0)
                {
                    return slot;
                }
            }

            throw new InvalidOperationException("Placed showcase building slot not found.");
        }

        var placedSlots = new List<int>();
        if (playerRace == "精靈")
        {
            placedSlots.Add(PlaceTracked("h08X", PlacementPlot.Upper, 0, 0));
            placedSlots.Add(PlaceTracked("h09X", PlacementPlot.Upper, 0, 1));
            placedSlots.Add(PlaceTracked("h00T", PlacementPlot.Upper, 0, 2));
            placedSlots.Add(PlaceTracked("h014", PlacementPlot.Upper, 1, 0));
            placedSlots.Add(PlaceTracked("h06Y", PlacementPlot.Upper, 1, 1));
            placedSlots.Add(PlaceTracked("h00V", PlacementPlot.Upper, 1, 2));
            placedSlots.Add(PlaceTracked("h070", PlacementPlot.Lower, 0, 0));
            placedSlots.Add(PlaceTracked("h00Z", PlacementPlot.Lower, 0, 1));
        }
        else
        {
            placedSlots.Add(PlaceTracked("h000", PlacementPlot.Upper, 0, 0));
            placedSlots.Add(PlaceTracked("h003", PlacementPlot.Upper, 0, 1));
            placedSlots.Add(PlaceTracked("h037", PlacementPlot.Upper, 0, 2));
            placedSlots.Add(PlaceTracked("h015", PlacementPlot.Upper, 1, 0));
            placedSlots.Add(PlaceTracked("h006", PlacementPlot.Upper, 1, 1));
            placedSlots.Add(PlaceTracked("h004", PlacementPlot.Upper, 1, 2));
            placedSlots.Add(PlaceTracked("h00K", PlacementPlot.Lower, 0, 0));
            placedSlots.Add(PlaceTracked("h008", PlacementPlot.Lower, 0, 1));
        }

        var enemyPlan = playerRace == "精靈"
            ? new[] { "h000", "h003", "h006", "h015", "h037" }
            : new[] { "h08X", "h09X", "h00T", "h06Y", "h014" };
        var enemyPlaced = 0;
        foreach (var enemyId in enemyPlan)
        {
            if (_sim.TryIssueAction(FactionId.Enemy, enemyId, out _))
            {
                enemyPlaced++;
            }
        }

        Require(enemyPlaced >= 2, "card hud showcase enemy placements insufficient: " + enemyPlaced);
        Require(_sim.TryPlayerBuyFoodIncrease(out var foodError), "card hud food purchase 1 failed: " + foodError);
        Require(_sim.TryPlayerBuyFoodIncrease(out var foodError2), "card hud food purchase 2 failed: " + foodError2);
        var legendarySlot = playerRace == "精靈"
            ? PlaceTracked("h059", PlacementPlot.Lower, 0, 2)
            : PlaceTracked("h05G", PlacementPlot.Lower, 0, 2);
        _ = legendarySlot;

        // Advance enough for root construction to complete, then apply upgrades.
        StepSim(450);
        string[] upgrades = playerRace == "精靈"
            ? new[] { "h08Y", "h02S", "h03F" }
            : new[] { "h039", "h05D" };
        for (var i = 0; i < upgrades.Length; i++)
        {
            Require(
                _sim.TryPlayerUpgrade(upgrades[i], placedSlots[i], out var upgradeError),
                $"card hud showcase upgrade failed: {upgradeError}");
        }

        SetStatus(
            "卡牌底栏探针：左侧兵种立绘，三行为名称/兵种周期/造价；点击或按热键下单，同色框与箭头为同一升级链，场中正在交战。",
            isError: false);
        UpdateButtons();
        _view.QueueRedraw();

        // Step to a lively mid-lane engagement while both castles still stand.
        // Spend spare enemy gold on extra production roots along the way so the
        // AI army matches the player's upgraded showcase on the lane.
        var reinforceIds = playerRace == "精靈"
            ? new[] { "h000", "h003", "h006" }
            : new[] { "h08X", "h09X", "h00T" };
        var reachedCombat = false;
        for (var tick = 0; tick < 3600 && _sim.Outcome == BattleOutcome.Ongoing; tick++)
        {
            _sim.Step();
            if (tick >= 400 && tick % 45 == 0)
            {
                _ = _sim.TryIssueAction(FactionId.Enemy, reinforceIds[(tick / 45) % reinforceIds.Length], out _);
            }

            var playerCastleFrac = _sim.Player.CastleHp / Math.Max(1.0, _sim.Player.CastleMaxHp);
            var enemyCastleFrac = _sim.Enemy.CastleHp / Math.Max(1.0, _sim.Enemy.CastleMaxHp);
            if (tick >= 1000 && (playerCastleFrac < 0.85 || enemyCastleFrac < 0.85))
            {
                break;
            }

            var playerMid = _sim.Units.Count(u => u.IsAlive && u.Owner == FactionId.Player && u.X > 1000 && u.X < 1850);
            var enemyMid = _sim.Units.Count(u => u.IsAlive && u.Owner == FactionId.Enemy && u.X > 1000 && u.X < 1850);
            var engaged = _sim.Units.Count(u => u.IsAlive && u.Hp < u.MaxHp) + _sim.Projectiles.Count;
            if (tick >= 850 && playerMid >= 6 && enemyMid >= 5 && engaged >= 4)
            {
                reachedCombat = true;
                break;
            }
        }

        GD.Print($"[BastionDuel] card hud fixture style={style} player={playerRace} tick={_sim.Tick} reachedCombat={reachedCombat} " +
                 $"outcome={_sim.Outcome} castleHp={_sim.Player.CastleHp:0}/{_sim.Enemy.CastleHp:0} " +
                 $"alivePlayer={_sim.Units.Count(u => u.IsAlive && u.Owner == FactionId.Player)} " +
                 $"aliveEnemy={_sim.Units.Count(u => u.IsAlive && u.Owner == FactionId.Enemy)}");
        for (var tail = 0; tail < 6 && _sim.Outcome == BattleOutcome.Ongoing; tail++)
        {
            _sim.Step();
        }

        _hoverPointer = new Vector2(1150f, 250f);
        _hoverPointerValid = true;
        _hoverHud.Dismiss();
        UpdateButtons();
        _view.QueueRedraw();
        foreach (var face in _cardFaces)
        {
            face?.QueueRedraw();
        }

        await WaitCaptureFramesAsync(6);

        var faces = _cardFaces.Where(f => f is not null).Cast<CardHudFace>().ToList();
        var report = CardHudLayout.Verify(faces, _actionButtons, _toolCells.Keys, style, _uiFont);
        GD.Print(report.ToProbeLogLine(style, ZhHans.Simplify(playerRace)));
        if (!report.TextOk)
        {
            foreach (var f in faces)
            {
                var tw = CardHudLayout.StringWidth(f.TitleFont, f.TitleText, f.AppliedTitleFontSize);
                var bw = CardHudLayout.StringWidth(_uiFont, f.SubtitleText, f.AppliedBodyFontSize);
                var cw = CardHudLayout.IsTall(style) ? CardHudLayout.StringWidth(_uiFont, f.CostText, f.AppliedCostFontSize) : 0f;
                if (tw > f.TitleLineLocalRect.Size.X + 0.01f || bw > f.BodyLineLocalRect.Size.X + 0.01f ||
                    cw > f.CostLineLocalRect.Size.X + 0.01f)
                {
                    GD.Print($"[BastionDuel] card text overflow detail title='{f.TitleText}'({tw:0.0}/{f.TitleLineLocalRect.Size.X:0.0}@{f.AppliedTitleFontSize}) " +
                             $"body='{f.SubtitleText}'({bw:0.0}/{f.BodyLineLocalRect.Size.X:0.0}@{f.AppliedBodyFontSize}) " +
                             $"cost='{f.CostText}'({cw:0.0}/{f.CostLineLocalRect.Size.X:0.0}@{f.AppliedCostFontSize})");
                }
            }
        }

        var rowSummaries = Enumerable.Range(0, 3).Select(row =>
        {
            var rects = _productionLayout!.Cells
                .Where(cell => cell.Row == row)
                .Select(cell => _actionButtons[cell.ActionIndex].GetGlobalRect())
                .ToList();
            if (rects.Count == 0)
            {
                return $"{row}:empty";
            }

            var widths = string.Join("/", rects.Select(r => r.Size.X.ToString("0.00")).Distinct());
            return $"{row}:n={rects.Count},y={rects.Min(r => r.Position.Y):0.#}-{rects.Max(r => r.End.Y):0.#},w={widths}";
        });
        GD.Print($"[BastionDuel] card hud geometry style={style} panelTop={report.PanelTopY:0} " +
                 $"rows=[{string.Join("; ", rowSummaries)}] bottomMargin={1080f - report.CardBottomY:0.#}px " +
                 $"toolsRectX=1596-1904,toolsRectY=860-1068 laneBandY=420-676");

        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty() || image.GetWidth() != 1920 || image.GetHeight() != 1080)
        {
            GD.PrintErr($"[BastionDuel] card hud screenshot size mismatch: {image.GetWidth()}x{image.GetHeight()}");
            return false;
        }

        var fullPath = Path.Combine(directory, fullName);
        var saveError = image.SavePng(fullPath);
        Require(saveError == Error.Ok, $"could not save {fullPath}: {saveError}");

        var cropRegion = CardHudLayout.IsTall(style)
            ? new Rect2I(16, 800, 1448, 280)
            : new Rect2I(16, 856, 1400, 220);
        var zoomImage = image.GetRegion(cropRegion);
        zoomImage.Resize(zoomImage.GetWidth() * 2, zoomImage.GetHeight() * 2, Image.Interpolation.Nearest);
        var zoomPath = Path.Combine(directory, zoomName);
        Require(zoomImage.SavePng(zoomPath) == Error.Ok, $"could not save {zoomPath}");

        GD.Print($"[BastionDuel] card hud saved {fullPath} {image.GetWidth()}x{image.GetHeight()} and " +
                 $"{zoomPath} {zoomImage.GetWidth()}x{zoomImage.GetHeight()}");
        return report.Passed;
    }

    private void StepSim(int ticks)
    {
        for (var i = 0; i < ticks && _sim.Outcome == BattleOutcome.Ongoing; i++)
        {
            _sim.Step();
        }
    }

    private async Task CaptureFrameWithZoomAsync(string directory, string name, double focusWorldX)
    {
        if (_captureZoomOverride is not float captureZoom)
        {
            return;
        }

        var savedZoom = UiLayout.CameraZoom;
        var savedTargetZoom = UiLayout.TargetCameraZoom;
        var savedCenter = UiLayout.CameraCenterWorldX;
        var savedTargetCenter = UiLayout.TargetCameraCenterWorldX;
        UiLayout.SetCameraState(captureZoom, focusWorldX, immediate: true);
        try
        {
            await CaptureFrameAsync(directory, $"{name}-z{Mathf.RoundToInt(captureZoom * 100f)}");
        }
        finally
        {
            UiLayout.SetCameraState(savedZoom, savedCenter, immediate: true);
            UiLayout.TargetCameraZoom = savedTargetZoom;
            UiLayout.TargetCameraCenterWorldX = savedTargetCenter;
            UiLayout.CameraCenterWorldX = savedCenter;
        }
    }

    private async Task CaptureFrameAsync(string directory, string name)
    {
        await WaitCaptureFramesAsync(2);
        var image = GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
        {
            throw new InvalidOperationException($"Viewport image for '{name}' is empty.");
        }

        if (_captureWindowSize is { } expectedSize &&
            (image.GetWidth() != expectedSize.X || image.GetHeight() != expectedSize.Y))
        {
            throw new InvalidOperationException(
                $"Capture frame '{name}' is {image.GetWidth()}x{image.GetHeight()}, expected {expectedSize.X}x{expectedSize.Y}.");
        }

        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        if (error != Error.Ok)
        {
            throw new IOException($"Could not save {path}: {error}");
        }

        var laneOwner = _sim.GetLaneOwner()?.ToString() ?? "none";
        var burning = _sim.Units.Count(unit => _sim.GetStatuses(unit.InstanceId)
            .Any(status => status.Kind == CombatStatusKind.Burn));
        GD.Print(
            $"[BastionDuel] capture {name}.png {image.GetWidth()}x{image.GetHeight()} tick={_sim.Tick} " +
            $"lane_owner={laneOwner} " +
            $"dominant={_sim.IsLaneDominatedBy(FactionId.Player)}/{_sim.IsLaneDominatedBy(FactionId.Enemy)} " +
            $"next_income={_sim.GetNextIncomeGold(_sim.Player)}/{_sim.GetNextIncomeGold(_sim.Enemy)} " +
            $"projectiles={_sim.Projectiles.Count} burning={burning}");
    }
}
