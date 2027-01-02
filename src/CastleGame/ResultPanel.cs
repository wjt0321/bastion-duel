using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>Real result panel with play-again and return-to-menu buttons.</summary>
public partial class ResultPanel : Control
{
    [Signal]
    public delegate void RestartRequestedEventHandler();

    [Signal]
    public delegate void NewExpeditionRequestedEventHandler();

    [Signal]
    public delegate void ContinueExpeditionRequestedEventHandler();

    [Signal]
    public delegate void MenuRequestedEventHandler();

    public Button PlayAgainButton { get; private set; } = null!;
    public Button RestartRunButton { get; private set; } = null!;
    public Button CopyReportButton { get; private set; } = null!;
    public Button MenuButton { get; private set; } = null!;

    private PanelContainer _card = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private Label _statsLabel = null!;
    private Label _detailLabel = null!;
    private Label _analysisLabel = null!;
    private Label _tierBreakdownLabel = null!;
    private Label _rulesNoteLabel = null!;
    private Label _footerLabel = null!;
    public bool StartsNewExpedition { get; private set; }
    private bool _expeditionContinueMode;
    private string _lastTextReport = string.Empty;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildInterface();
    }

    public void ShowResult(BattleSimulation sim, ExpeditionRunState? expedition = null, string? dailyChallengeDateKey = null)
    {
        if (_card is null)
        {
            return;
        }

        var won = sim.Outcome == BattleOutcome.PlayerWin;
        var accent = won ? UiPalette.Green : UiPalette.Red;
        _card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(46f, 46f, 16, won ? UiPalette.Ok : UiPalette.EnemyRed));
        _expeditionContinueMode = false;
        StartsNewExpedition = false;
        RestartRunButton.Visible = false;
        if (dailyChallengeDateKey is not null)
        {
            _titleLabel.Text = won ? "每日挑战胜利！" : "每日挑战失利";
            var mutatorTag = sim.ActiveMutators.FormatShortTags();
            _subtitleLabel.Text = won
                ? $"{dailyChallengeDateKey} · 词条「{mutatorTag}」 · 用时 {FormatClock(sim.ElapsedSeconds)}，已写入本地纪录。"
                : $"{dailyChallengeDateKey} · 词条「{mutatorTag}」 · 点击下方再战今日种子。";
            PlayAgainButton.Text = "再战今日挑战";
            _rulesNoteLabel.Text = "再战今日挑战沿用今日固定种子、种族与词条，重打不会覆盖已写入的通关纪录。";
            _footerLabel.Text = "按 R 也可重开今日挑战 · 固定使用今日种子与规则";
        }
        else if (expedition is not null)
        {
            var stage = expedition.GetCurrentStage();
            if (won && !expedition.IsFinalStage)
            {
                _expeditionContinueMode = true;
                _titleLabel.Text = $"第 {stage.StageNumber}/{stage.TotalStages} 关胜利！";
                _subtitleLabel.Text = $"击败 {ZhHans.Simplify(stage.EnemyRace)}，点击下方领取祝福并进入下一关。";
                PlayAgainButton.Text = "领取祝福 · 进入下一关";
                _rulesNoteLabel.Text = "领取祝福后进入下一关，已选祝福与关卡进度全部保留。";
                _footerLabel.Text = "继续远征由你挑选祝福后进入下一关";
            }
            else if (won && expedition.IsFinalStage)
            {
                _titleLabel.Text = "十族远征通关！";
                var blessings = expedition.ActiveBlessings.Count > 0
                    ? string.Join(" / ", expedition.ActiveBlessings.Select(b => b.Title))
                    : "无";
                _subtitleLabel.Text = $"使用 {ZhHans.Simplify(expedition.PlayerRace)} 完成 5 关征服！祝福：{blessings}";
                PlayAgainButton.Text = "开启新远征";
                StartsNewExpedition = true;
                _rulesNoteLabel.Text = "开启新远征将从第 1 关重新开始，重新选择各关祝福。";
                _footerLabel.Text = "按 R 也可从第 1 关开启新一轮远征";
            }
            else
            {
                _titleLabel.Text = $"止步第 {stage.StageNumber}/{stage.TotalStages} 关";
                _subtitleLabel.Text = $"你的主堡被 {ZhHans.Simplify(stage.EnemyRace)} 摧毁，可重打本关或从第 1 关重来。";
                PlayAgainButton.Text = "重打本关";
                RestartRunButton.Visible = true;
                _rulesNoteLabel.Text = "「重打本关」保留已选祝福与关卡进度（对手不变）；「从第 1 关重开」才会清空祝福与关卡进度。";
                _footerLabel.Text = "按 R 也可重打当前关 · 保留已选祝福与关卡进度";
            }
        }
        else
        {
            _titleLabel.Text = won ? "胜利！" : "战败";
            var mutText = sim.ActiveMutators.HasAny ? $" · 词条：{sim.ActiveMutators.FormatShortTags()}" : string.Empty;
            _subtitleLabel.Text = (won ? "敌方主堡已被摧毁。" : "你的主堡已被摧毁。") + mutText;
            PlayAgainButton.Text = "再来一局";
            _rulesNoteLabel.Text = "再来一局会使用新 seed 并清空旧局状态；可随时返回主菜单。";
            _footerLabel.Text = "按 R 也可再来一局 · 新对局使用新 seed，重放能力仍由核心显式 seed 保留";
        }

        _titleLabel.AddThemeColorOverride("font_color", accent);
        _statsLabel.Text =
            $"用时 {FormatClock(sim.ElapsedSeconds)} · 你的击杀 {sim.Player.Kills} · 你的损失 {sim.Player.UnitsLost} · " +
            $"击杀赏金 {sim.Player.BountyGoldEarned} 金 · 累计出兵 {sim.Player.UnitsSpawned}";
        _detailLabel.Text =
            $"你的主堡剩余 {Math.Ceiling(sim.Player.CastleHp):0} / {sim.Player.CastleMaxHp} · " +
            $"敌方主堡剩余 {Math.Ceiling(sim.Enemy.CastleHp):0} / {sim.Enemy.CastleMaxHp}";

        var pUnitDmg = sim.GetTotalUnitDamageDealt(FactionId.Player);
        var pCastleDmg = sim.GetTotalCastleDamageDealt(FactionId.Player);
        var eUnitDmg = sim.GetTotalUnitDamageDealt(FactionId.Enemy);
        var eCastleDmg = sim.GetTotalCastleDamageDealt(FactionId.Enemy);
        _analysisLabel.Text =
            $"总输出（你 vs AI）：对兵 {pUnitDmg:0} vs {eUnitDmg:0} · 拆堡 {pCastleDmg:0} vs {eCastleDmg:0} · " +
            $"科技 {sim.Player.TechLevel}/{sim.Enemy.TechLevel} · 商店 {sim.Player.ShopPurchaseCount}次({sim.Player.ShopItemGoldSpent}金) vs {sim.Enemy.ShopPurchaseCount}次({sim.Enemy.ShopItemGoldSpent}金)";

        var totalTierDmg = Math.Max(1.0, pUnitDmg);
        var t0 = sim.GetTierUnitDamageDealt(FactionId.Player, 0) / totalTierDmg * 100.0;
        var t1 = sim.GetTierUnitDamageDealt(FactionId.Player, 1) / totalTierDmg * 100.0;
        var t2 = sim.GetTierUnitDamageDealt(FactionId.Player, 2) / totalTierDmg * 100.0;
        var t3 = sim.GetTierUnitDamageDealt(FactionId.Player, 3) / totalTierDmg * 100.0;
        _tierBreakdownLabel.Text =
            $"我方对兵伤害占比：基础 {t0:0.0}% · 1级 {t1:0.0}% · 2级 {t2:0.0}% · 3级 {t3:0.0}%";
        _lastTextReport = BuildTextReport(sim, expedition, dailyChallengeDateKey);
        if (CopyReportButton is not null)
        {
            CopyReportButton.Text = "复制战报";
        }
    }

    public static string BuildTextReport(
        BattleSimulation sim,
        ExpeditionRunState? expedition = null,
        string? dailyChallengeDateKey = null)
    {
        var won = sim.Outcome == BattleOutcome.PlayerWin;
        var mode = dailyChallengeDateKey is not null
            ? $"每日挑战({dailyChallengeDateKey})"
            : expedition is not null
                ? $"十族远征 第{expedition.GetCurrentStage().StageNumber}/{expedition.GetCurrentStage().TotalStages}关"
                : "自由遭遇战";
        var pUnitDmg = sim.GetTotalUnitDamageDealt(FactionId.Player);
        var eUnitDmg = sim.GetTotalUnitDamageDealt(FactionId.Enemy);
        var pCastleDmg = sim.GetTotalCastleDamageDealt(FactionId.Player);
        var eCastleDmg = sim.GetTotalCastleDamageDealt(FactionId.Enemy);
        var totalTierDmg = Math.Max(1.0, pUnitDmg);
        var t0 = sim.GetTierUnitDamageDealt(FactionId.Player, 0) / totalTierDmg * 100.0;
        var t1 = sim.GetTierUnitDamageDealt(FactionId.Player, 1) / totalTierDmg * 100.0;
        var t2 = sim.GetTierUnitDamageDealt(FactionId.Player, 2) / totalTierDmg * 100.0;
        var t3 = sim.GetTierUnitDamageDealt(FactionId.Player, 3) / totalTierDmg * 100.0;

        return ZhHans.Simplify(
            $"[战报] {mode} · {sim.Player.Race} vs {sim.Enemy.Race} · 词条：{sim.ActiveMutators.FormatShortTags()}\n" +
            $"结果：{(won ? "胜利" : "战败")} · 用时 {FormatClock(sim.ElapsedSeconds)} · 击杀 {sim.Player.Kills} / 损失 {sim.Player.UnitsLost} / 赏金 {sim.Player.BountyGoldEarned} 金\n" +
            $"主堡：我方 {Math.Ceiling(sim.Player.CastleHp):0}/{sim.Player.CastleMaxHp} · 敌方 {Math.Ceiling(sim.Enemy.CastleHp):0}/{sim.Enemy.CastleMaxHp}\n" +
            $"输出（你 vs AI）：对兵 {pUnitDmg:0} vs {eUnitDmg:0} · 拆堡 {pCastleDmg:0} vs {eCastleDmg:0} · 科技 {sim.Player.TechLevel}/{sim.Enemy.TechLevel}\n" +
            $"我方对兵占比：基础 {t0:0.0}% / 1级 {t1:0.0}% / 2级 {t2:0.0}% / 3级 {t3:0.0}%");
    }

    private void BuildInterface()
    {
        var center = new CenterContainer { Name = "ResultCenter" };
        UiKit.AddFullRect(this, center);

        _card = new PanelContainer
        {
            Name = "ResultCard",
            CustomMinimumSize = new Vector2(1040, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(46f, 46f, 16, UiPalette.Ok));
        center.AddChild(_card);

        var content = new VBoxContainer { Name = "ResultContent" };
        content.AddThemeConstantOverride("separation", 14);
        _card.AddChild(content);

        _titleLabel = UiKit.CreateLabel("Title", "结算", 78, UiPalette.Green, center: true, title: true);
        content.AddChild(_titleLabel);
        _subtitleLabel = UiKit.CreateLabel("Subtitle", string.Empty, 26, UiPalette.BrightText, center: true);
        content.AddChild(_subtitleLabel);

        _statsLabel = UiKit.CreateLabel("Stats", string.Empty, 21, UiPalette.SoftText, wrap: true, center: true);
        content.AddChild(_statsLabel);
        _detailLabel = UiKit.CreateLabel("Detail", string.Empty, 21, UiPalette.SoftText, wrap: true, center: true);
        content.AddChild(_detailLabel);
        _analysisLabel = UiKit.CreateLabel("Analysis", string.Empty, 18, UiPalette.Accent, wrap: true, center: true);
        content.AddChild(_analysisLabel);
        _tierBreakdownLabel = UiKit.CreateLabel("TierBreakdown", string.Empty, 18, UiPalette.SoftText, wrap: true, center: true);
        content.AddChild(_tierBreakdownLabel);

        _rulesNoteLabel = UiKit.CreateLabel(
            "RulesNote",
            "再来一局会使用新 seed 并清空旧局状态；可随时返回主菜单。",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true);
        content.AddChild(_rulesNoteLabel);

        content.AddChild(new Control { Name = "Gap", CustomMinimumSize = new Vector2(0, 10), MouseFilter = MouseFilterEnum.Ignore });

        var actions = new HBoxContainer { Name = "Actions" };
        actions.AddThemeConstantOverride("separation", 18);
        content.AddChild(actions);

        PlayAgainButton = CreateActionButton("PlayAgainButton", "再来一局", 26, accent: true);
        PlayAgainButton.Pressed += () =>
        {
            if (_expeditionContinueMode)
            {
                EmitSignal(SignalName.ContinueExpeditionRequested);
            }
            else
            {
                EmitSignal(SignalName.RestartRequested);
            }
        };
        actions.AddChild(PlayAgainButton);

        RestartRunButton = CreateActionButton("RestartRunButton", "从第 1 关重开", 21, accent: false);
        RestartRunButton.Pressed += () => EmitSignal(SignalName.NewExpeditionRequested);
        RestartRunButton.Visible = false;
        actions.AddChild(RestartRunButton);

        CopyReportButton = CreateActionButton("CopyReportButton", "复制战报", 26, accent: false);
        CopyReportButton.Pressed += () =>
        {
            if (string.IsNullOrEmpty(_lastTextReport))
            {
                return;
            }

            try
            {
                DisplayServer.ClipboardSet(_lastTextReport);
                CopyReportButton.Text = "已复制 ✓";
            }
            catch
            {
                CopyReportButton.Text = "复制失败";
            }
        };
        actions.AddChild(CopyReportButton);

        MenuButton = CreateActionButton("MenuButton", "返回主菜单", 26, accent: false);
        MenuButton.Pressed += () => EmitSignal(SignalName.MenuRequested);
        actions.AddChild(MenuButton);

        _footerLabel = UiKit.CreateLabel(
            "Footer",
            "按 R 也可再来一局 · 新对局使用新 seed，重放能力仍由核心显式 seed 保留",
            18,
            UiPalette.DimText,
            wrap: true,
            center: true);
        content.AddChild(_footerLabel);
    }

    private static Button CreateActionButton(string name, string text, int fontSize, bool accent)
    {
        var button = UiKit.CreateButton(name, text, fontSize, accent);
        button.CustomMinimumSize = new Vector2(0, 68);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    private static string FormatClock(double seconds)
    {
        var whole = Math.Max(0, (int)Math.Floor(seconds));
        return $"{whole / 60:00}:{whole % 60:00}";
    }
}
