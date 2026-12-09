using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;

namespace PUKEYTrainer;

internal sealed class MainForm : Form
{
    // Theme colors (Dark Fling-Trainer Style)
    private static readonly Color BgWindow = Color.FromArgb(19, 22, 32);
    private static readonly Color BgCard = Color.FromArgb(28, 32, 48);
    private static readonly Color BgControl = Color.FromArgb(39, 45, 66);
    private static readonly Color BgWarning = Color.FromArgb(52, 40, 26);
    private static readonly Color BgInfo = Color.FromArgb(26, 40, 58);
    private static readonly Color BorderSubtle = Color.FromArgb(52, 60, 86);
    private static readonly Color BorderAmber = Color.FromArgb(180, 128, 42);
    private static readonly Color BorderBlue = Color.FromArgb(66, 124, 196);
    private static readonly Color TextPrimary = Color.FromArgb(236, 240, 250);
    private static readonly Color TextSecondary = Color.FromArgb(152, 162, 190);
    private static readonly Color AccentPurple = Color.FromArgb(124, 92, 255);
    private static readonly Color AccentGreen = Color.FromArgb(0, 212, 170);
    private static readonly Color AccentCoral = Color.FromArgb(255, 94, 126);
    private static readonly Color AccentAmber = Color.FromArgb(255, 190, 74);
    private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);

    private readonly TrainerEngine _engine = new();
    private readonly System.Windows.Forms.Timer _pollTimer = new();
    private GameState _lastState = new();
    private bool _suppressUiEvents;
    private bool _wasAttached;

    private static string T(string zh, string en) => UiLang.T(zh, en);

    // Header & status
    private Label _lblSub = null!;
    private Panel _statusDot = null!;
    private Label _lblStatus = null!;
    private Label _lblSpeedBadge = null!;
    private Label _lblLog = null!;
    private CheckBox _chkTopMost = null!;
    private CheckBox _chkSound = null!;
    private Button _btnLang = null!;

    // Custom dark tab navigation
    private readonly Button[] _tabButtons = new Button[3];
    private readonly Panel[] _tabPages = new Panel[3];
    private int _activeTab;

    // Tab 0: Live monitor & editable controls
    private Label _lblStatsHeader = null!;
    private Label _lblFieldCoin = null!;
    private Label _lblFieldLevel = null!;
    private Label _lblFieldLp = null!;
    private Label _lblFieldMaxLp = null!;
    private Label _lblFieldPlayerAlc = null!;
    private Label _lblFieldPlayerAlcMax = null!;
    private Label _lblFieldOppAlc = null!;
    private Label _lblFieldOppAlcMax = null!;
    private Button _btnSetCoin = null!;
    private Button _btnMaxCoin = null!;
    private Button _btnLvUp = null!;
    private Button _btnMaxLv = null!;
    private Button _btnSetLp = null!;
    private Button _btnSetMaxLp = null!;
    private Button _btnFullLp = null!;
    private Button _btnSetPAlc = null!;
    private Button _btnSetPMax = null!;
    private Button _btnZeroP = null!;
    private Button _btnSetOAlc = null!;
    private Button _btnSetOMax = null!;
    private Button _btnBustOpp = null!;
    private Button _btnZeroO = null!;

    private Label _lblCoinVal = null!;
    private NumericUpDown _numCoin = null!;
    private Label _lblLevelVal = null!;
    private Label _lblXpVal = null!;
    private Label _lblLpVal = null!;
    private NumericUpDown _numLp = null!;
    private NumericUpDown _numMaxLp = null!;
    private Label _lblPlayerAlcVal = null!;
    private Panel _barPlayerAlc = null!;
    private float _playerAlcRatio;
    private NumericUpDown _numPlayerAlc = null!;
    private NumericUpDown _numPlayerAlcMax = null!;
    private Label _lblOppAlcVal = null!;
    private Panel _barOppAlc = null!;
    private float _oppAlcRatio;
    private NumericUpDown _numOppAlc = null!;
    private NumericUpDown _numOppAlcMax = null!;

    // Tab 0: Cheat switches (F1..F9)
    private Label _lblCheatsHeader = null!;
    private ToggleRow _rowCoinMode = null!;
    private ComboBox _cmbCoinMode = null!;
    private ToggleRow _rowXpMult = null!;
    private NumericUpDown _numXpMult = null!;
    private Label _lblXpUnit = null!;
    private ToggleRow _rowPlayerAlc = null!;
    private ToggleRow _rowOppAlc = null!;
    private NumericUpDown _numOppMult = null!;
    private Label _lblOppUnit = null!;
    private ToggleRow _rowInfSkill = null!;
    private ToggleRow _rowNoRestrict = null!;
    private ToggleRow _rowInfLp = null!;
    private ToggleRow _rowSpeed = null!;
    private ComboBox _cmbSpeedMode = null!;
    private NumericUpDown _numSpeedVal = null!;
    private ToggleRow _rowGlassXRay = null!;

    // Tab 1: Skill upgrade & unlock
    private Label _lblUpgradeHeader = null!;
    private TextBox _txtSkillFilter = null!;
    private Button _btnRefreshSkills = null!;
    private ListBox _lstSkills = null!;
    private Label _lblTargetRank = null!;
    private ComboBox _cmbTargetRank = null!;
    private Button _btnSetRank = null!;
    private Button _btnMaxAllSkills = null!;
    private Label _lblUnlockHeader = null!;
    private Label _lblWarnTitle = null!;
    private Label _lblWarnBody = null!;
    private Button _btnOpenSave = null!;
    private Label _lblSelectDrink = null!;
    private ComboBox _cmbUnlockDrinks = null!;
    private Button _btnUnlockOne = null!;
    private Button _btnUnlockAll = null!;
    private Label _lblUnlockNote = null!;
    private List<SkillEntry> _cachedSkills = new();
    private List<DrinkEntry> _cachedDrinks = new();

    // Tab 2: Battle hand spawner & shelf reroll queue
    private Label _lblGuideTitle = null!;
    private Label _lblGuideBody = null!;
    private TextBox _txtHandFilter = null!;
    private Button _btnRefreshHand = null!;
    private Label _lblBattleBadge = null!;
    private Label _lblDrinkListTitle = null!;
    private Label _lblSkillListTitle = null!;
    private Label _lblDrinkQueueStatus = null!;
    private Button _btnClearQueue = null!;
    private Button _btnQueueDrink = null!;
    private Button _btnQueueThree = null!;
    private Button _btnDirectDrink = null!;
    private Button _btnAddSkillHand = null!;
    private ListBox _lstHandDrinks = null!;
    private ListBox _lstHandSkills = null!;
    private readonly Queue<string> _queuedDrinkNames = new();

    public MainForm()
    {
        SuspendLayout();

        UiLang.IsEnglish = false; // Default: Chinese (中文)
        ClientSize = new Size(740, 816);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Regular);
        DoubleBuffered = true;
        LoadAppIcon();

        BuildUi();
        ApplyLanguage();

        // Proper 96-DPI baseline scaling for 125% / 150% / 200% Windows High-DPI displays
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ResumeLayout(false);
        PerformLayout();

        Load += (_, _) =>
        {
            NativeMethods.EnableDarkTitleBar(Handle);

            var wa = Screen.FromControl(this).WorkingArea;
            int maxH = wa.Height - 24;
            int maxW = wa.Width - 24;
            if (Height > maxH) Height = maxH;
            if (Width > maxW) Width = maxW;
            MinimumSize = new Size(Math.Min(Width, maxW), Math.Min(560, maxH));
            MaximumSize = new Size(Width, wa.Height);
            CenterToScreen();

            RegisterAllHotkeys();
            _pollTimer.Interval = 400;
            _pollTimer.Tick += PollTimer_Tick;
            _pollTimer.Start();
            PollTimer_Tick(this, EventArgs.Empty);
        };

        FormClosing += (_, _) =>
        {
            _pollTimer.Stop();
            UnregisterAllHotkeys();
            _engine.Dispose();
        };
    }

    private void LoadAppIcon()
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("PUKEYTrainer.game.ico");
            if (stream != null)
            {
                Icon = new Icon(stream);
                return;
            }
            if (!string.IsNullOrEmpty(Environment.ProcessPath))
                Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        }
        catch { }
    }

    private void BuildUi()
    {
        const int pad = 16;
        int w = 740 - pad * 2; // 708 logical px

        // === Header ===
        var lblTitle = new Label
        {
            Text = "PUKEY GODDESS SHOT TRICK",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            Location = new Point(pad, 10),
            AutoSize = true
        };
        Controls.Add(lblTitle);

        _lblSub = new Label
        {
            Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
            ForeColor = AccentPurple,
            Location = new Point(282, 16),
            AutoSize = true
        };
        Controls.Add(_lblSub);

        _chkTopMost = new CheckBox
        {
            ForeColor = TextSecondary,
            Location = new Point(740 - pad - 224, 15),
            AutoSize = true,
            FlatStyle = FlatStyle.Flat
        };
        _chkTopMost.CheckedChanged += (_, _) => TopMost = _chkTopMost.Checked;
        Controls.Add(_chkTopMost);

        _chkSound = new CheckBox
        {
            Checked = true,
            ForeColor = TextSecondary,
            Location = new Point(740 - pad - 150, 15),
            AutoSize = true,
            FlatStyle = FlatStyle.Flat
        };
        Controls.Add(_chkSound);

        _btnLang = CreateActionButton("EN", 740 - pad - 76, 12, 76, 24, BgControl, AccentCyan);
        _btnLang.Click += (_, _) =>
        {
            UiLang.IsEnglish = !UiLang.IsEnglish;
            ApplyLanguage();
            PollTimer_Tick(this, EventArgs.Empty);
        };
        Controls.Add(_btnLang);

        // === Status Banner ===
        var statusCard = CreateCard(pad, 46, w, 34);
        statusCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _statusDot = new Panel
        {
            Location = new Point(12, 12),
            Size = new Size(10, 10),
            BackColor = AccentAmber
        };
        _statusDot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var br = new SolidBrush(_statusDot.BackColor);
            e.Graphics.FillEllipse(br, 0, 0, _statusDot.Width - 1, _statusDot.Height - 1);
        };
        statusCard.Controls.Add(_statusDot);

        _lblStatus = new Label
        {
            ForeColor = TextPrimary,
            Location = new Point(30, 7),
            Size = new Size(w - 234, 20),
            AutoEllipsis = true
        };
        statusCard.Controls.Add(_lblStatus);

        _lblSpeedBadge = new Label
        {
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
            ForeColor = TextSecondary,
            Location = new Point(w - 200, 7),
            Size = new Size(190, 20),
            TextAlign = ContentAlignment.MiddleRight
        };
        statusCard.Controls.Add(_lblSpeedBadge);
        Controls.Add(statusCard);

        // === Custom Dark Tab Bar ===
        int tabGap = 8;
        int tabW = (w - tabGap * 2) / 3;
        int pageH = 816 - 130 - 44;

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var btn = new Button
            {
                Location = new Point(pad + i * (tabW + tabGap), 88),
                Size = new Size(tabW, 34),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
                Padding = Padding.Empty,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (_, _) => SwitchTab(idx);
            _tabButtons[i] = btn;
            Controls.Add(btn);

            var page = new Panel
            {
                Location = new Point(pad, 130),
                Size = new Size(w, pageH),
                BackColor = BgWindow,
                AutoScroll = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Visible = i == 0
            };
            _tabPages[i] = page;
            Controls.Add(page);
        }

        int contentW = w - 20;
        BuildTab0Core(_tabPages[0], contentW);
        BuildTab1Skills(_tabPages[1], contentW);
        BuildTab2HandCards(_tabPages[2], contentW);
        SwitchTab(0);

        // === Footer Log Bar ===
        var footer = CreateCard(pad, 816 - 36, w, 30);
        footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _lblLog = new Label
        {
            ForeColor = TextSecondary,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Location = new Point(10, 5),
            Size = new Size(w - 20, 20),
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        footer.Controls.Add(_lblLog);
        Controls.Add(footer);
    }

    private void SwitchTab(int index)
    {
        _activeTab = index;
        for (int i = 0; i < 3; i++)
        {
            bool sel = i == index;
            _tabPages[i].Visible = sel;
            _tabButtons[i].BackColor = sel ? AccentPurple : BgCard;
            _tabButtons[i].ForeColor = sel ? Color.White : TextSecondary;
            _tabButtons[i].FlatAppearance.BorderColor = sel ? AccentPurple : BorderSubtle;
        }

        if ((index == 1 || index == 2) && _lastState.WorldReady && _cachedSkills.Count == 0 && _cachedDrinks.Count == 0)
            RefreshCatalogs(silentIfEmpty: true);
    }

    private void BuildTab0Core(Panel page, int w)
    {
        // --- Card 1: Live Monitor & Editable Values ---
        var statsCard = CreateCard(0, 0, w, 232);
        _lblStatsHeader = CreateSectionHeader("", 12, 8);
        statsCard.Controls.Add(_lblStatsHeader);

        // Row 1: Coin (max 999)
        int y = 34;
        _lblFieldCoin = CreateFieldLabel("", 12, y + 4, 88);
        statsCard.Controls.Add(_lblFieldCoin);
        _lblCoinVal = CreateValueLabel("-- / 999", 102, y + 4, 84, AccentAmber);
        statsCard.Controls.Add(_lblCoinVal);

        _numCoin = CreateNumeric(0, TrainerEngine.GameMaxCoin, 999, 192, y + 2, 74);
        statsCard.Controls.Add(_numCoin);

        _btnSetCoin = CreateActionButton("", 272, y, 58, 28, AccentPurple);
        _btnSetCoin.Click += (_, _) => ExecInstant(() => _engine.SetCoinNow((int)_numCoin.Value),
            T($"已设置金币为 {(int)_numCoin.Value}", $"Coins set to {(int)_numCoin.Value}"));
        statsCard.Controls.Add(_btnSetCoin);

        var btnAdd100 = CreateActionButton("+100", 336, y, 60, 28, BgControl);
        btnAdd100.Click += (_, _) => ExecInstant(() => _engine.SetCoinNow(Math.Min(TrainerEngine.GameMaxCoin, _lastState.Coin + 100)),
            T($"已增加金币至 {Math.Min(TrainerEngine.GameMaxCoin, _lastState.Coin + 100)}",
              $"Coins increased to {Math.Min(TrainerEngine.GameMaxCoin, _lastState.Coin + 100)}"));
        statsCard.Controls.Add(btnAdd100);

        _btnMaxCoin = CreateActionButton("", 402, y, 78, 28, BgControl);
        _btnMaxCoin.Click += (_, _) => ExecInstant(() => _engine.SetCoinNow(TrainerEngine.GameMaxCoin),
            T("已将金币设为上限 999", "Coins set to max (999)"));
        statsCard.Controls.Add(_btnMaxCoin);

        // Row 2: Player Level (max 20)
        y = 72;
        _lblFieldLevel = CreateFieldLabel("", 12, y + 4, 88);
        statsCard.Controls.Add(_lblFieldLevel);
        _lblLevelVal = CreateValueLabel("Lv.-- / 20", 102, y + 4, 84, AccentGreen);
        statsCard.Controls.Add(_lblLevelVal);

        _lblXpVal = CreateFieldLabel("XP: --", 192, y + 4, 138);
        statsCard.Controls.Add(_lblXpVal);

        _btnLvUp = CreateActionButton("", 336, y, 70, 28, AccentPurple);
        _btnLvUp.Click += (_, _) =>
        {
            if (_lastState.PlayerLevel >= TrainerEngine.GameMaxLevel)
            {
                Log(T("当前已达到最高等级 Lv.20", "Already at max level (Lv.20)"));
                return;
            }
            ExecInstant(() => _engine.LevelUpNow(1), T("已执行原生升级 (+1 级)", "Leveled up (+1 Lv)"));
        };
        statsCard.Controls.Add(_btnLvUp);

        _btnMaxLv = CreateActionButton("", 412, y, 142, 28, AccentAmber, Color.FromArgb(24, 24, 30));
        _btnMaxLv.Click += (_, _) =>
        {
            if (_lastState.PlayerLevel >= TrainerEngine.GameMaxLevel)
            {
                Log(T("当前已达到最高等级 Lv.20", "Already at max level (Lv.20)"));
                return;
            }
            ExecInstant(() => _engine.LevelUpToMaxNow(), T("已一键升至满级 Lv.20", "Leveled up to Max (Lv.20)"));
        };
        statsCard.Controls.Add(_btnMaxLv);

        // Row 3: LP (Candles)
        y = 110;
        _lblFieldLp = CreateFieldLabel("", 12, y + 4, 88);
        statsCard.Controls.Add(_lblFieldLp);
        _lblLpVal = CreateValueLabel("-- / --", 102, y + 4, 84, AccentCoral);
        statsCard.Controls.Add(_lblLpVal);

        statsCard.Controls.Add(CreateFieldLabel("LP", 192, y + 4, 24));
        _numLp = CreateNumeric(0, 99, 3, 218, y + 2, 54);
        statsCard.Controls.Add(_numLp);

        _btnSetLp = CreateActionButton("", 278, y, 58, 28, AccentPurple);
        _btnSetLp.Click += (_, _) => ExecInstant(() => _engine.SetLPNow((int)_numLp.Value),
            T($"已设置当前生命蜡烛 LP = {(int)_numLp.Value}", $"LP set to {(int)_numLp.Value}"));
        statsCard.Controls.Add(_btnSetLp);

        _lblFieldMaxLp = CreateFieldLabel("", 346, y + 4, 38);
        statsCard.Controls.Add(_lblFieldMaxLp);
        _numMaxLp = CreateNumeric(1, 99, 5, 386, y + 2, 54);
        statsCard.Controls.Add(_numMaxLp);

        _btnSetMaxLp = CreateActionButton("", 446, y, 68, 28, BgControl);
        _btnSetMaxLp.Click += (_, _) => ExecInstant(() => _engine.SetLPNow((int)_numMaxLp.Value, (int)_numMaxLp.Value),
            T($"已设置蜡烛上限并补满 LP = {(int)_numMaxLp.Value}", $"Max LP set & refilled to {(int)_numMaxLp.Value}"));
        statsCard.Controls.Add(_btnSetMaxLp);

        _btnFullLp = CreateActionButton("", 520, y, 58, 28, BgControl);
        _btnFullLp.Click += (_, _) => ExecInstant(() => _engine.SetLPNow(Math.Max(1, _lastState.MaxLP)),
            T($"已补满生命蜡烛 LP = {Math.Max(1, _lastState.MaxLP)}", $"LP refilled to {Math.Max(1, _lastState.MaxLP)}"));
        statsCard.Controls.Add(_btnFullLp);

        // Row 4: Player Alcohol + Max
        y = 150;
        _lblFieldPlayerAlc = CreateFieldLabel("", 12, y + 4, 88);
        statsCard.Controls.Add(_lblFieldPlayerAlc);
        _lblPlayerAlcVal = CreateValueLabel("-- / --", 102, y + 1, 84, AccentGreen);
        statsCard.Controls.Add(_lblPlayerAlcVal);
        _barPlayerAlc = CreateMiniBar(102, y + 22, 80, 5, () => _playerAlcRatio, AccentGreen);
        statsCard.Controls.Add(_barPlayerAlc);

        _numPlayerAlc = CreateNumeric(0, 9999, 0, 192, y + 2, 62);
        statsCard.Controls.Add(_numPlayerAlc);
        _btnSetPAlc = CreateActionButton("", 260, y, 58, 28, AccentPurple);
        _btnSetPAlc.Click += (_, _) => ExecInstant(() => _engine.SetPlayerAlcoholNow((int)_numPlayerAlc.Value),
            T($"已设置玩家醉酒值 = {(int)_numPlayerAlc.Value}", $"Player alcohol set to {(int)_numPlayerAlc.Value}"));
        statsCard.Controls.Add(_btnSetPAlc);

        _lblFieldPlayerAlcMax = CreateFieldLabel("", 328, y + 4, 38);
        statsCard.Controls.Add(_lblFieldPlayerAlcMax);
        _numPlayerAlcMax = CreateNumeric(1, 9999, 100, 368, y + 2, 66);
        statsCard.Controls.Add(_numPlayerAlcMax);
        _btnSetPMax = CreateActionButton("", 440, y, 68, 28, BgControl);
        _btnSetPMax.Click += (_, _) => ExecInstant(() => _engine.SetPlayerAlcoholMaxNow((int)_numPlayerAlcMax.Value),
            T($"已设置玩家醉酒上限 = {(int)_numPlayerAlcMax.Value}", $"Player max alcohol set to {(int)_numPlayerAlcMax.Value}"));
        statsCard.Controls.Add(_btnSetPMax);

        _btnZeroP = CreateActionButton("", 514, y, 58, 28, BgControl);
        _btnZeroP.Click += (_, _) => ExecInstant(() => _engine.SetPlayerAlcoholNow(0),
            T("已清零玩家当前醉酒度", "Player alcohol cleared to 0"));
        statsCard.Controls.Add(_btnZeroP);

        // Row 5: Opponent Alcohol + Max + Dynamic Bust
        y = 190;
        _lblFieldOppAlc = CreateFieldLabel("", 12, y + 4, 88);
        statsCard.Controls.Add(_lblFieldOppAlc);
        _lblOppAlcVal = CreateValueLabel("-- / --", 102, y + 1, 84, AccentCoral);
        statsCard.Controls.Add(_lblOppAlcVal);
        _barOppAlc = CreateMiniBar(102, y + 22, 80, 5, () => _oppAlcRatio, AccentCoral);
        statsCard.Controls.Add(_barOppAlc);

        _numOppAlc = CreateNumeric(0, 9999, 150, 192, y + 2, 62);
        statsCard.Controls.Add(_numOppAlc);
        _btnSetOAlc = CreateActionButton("", 260, y, 58, 28, AccentPurple);
        _btnSetOAlc.Click += (_, _) => ExecInstant(() => _engine.SetOpponentAlcoholNow((int)_numOppAlc.Value),
            T($"已设置对手醉酒值 = {(int)_numOppAlc.Value}", $"Enemy alcohol set to {(int)_numOppAlc.Value}"));
        statsCard.Controls.Add(_btnSetOAlc);

        _lblFieldOppAlcMax = CreateFieldLabel("", 328, y + 4, 38);
        statsCard.Controls.Add(_lblFieldOppAlcMax);
        _numOppAlcMax = CreateNumeric(1, 9999, 100, 368, y + 2, 66);
        statsCard.Controls.Add(_numOppAlcMax);
        _btnSetOMax = CreateActionButton("", 440, y, 68, 28, BgControl);
        _btnSetOMax.Click += (_, _) => ExecInstant(() => _engine.SetOpponentAlcoholMaxNow((int)_numOppAlcMax.Value),
            T($"已设置对手醉酒上限 = {(int)_numOppAlcMax.Value}", $"Enemy max alcohol set to {(int)_numOppAlcMax.Value}"));
        statsCard.Controls.Add(_btnSetOMax);

        _btnBustOpp = CreateActionButton("", 514, y, 86, 28, AccentCoral);
        _btnBustOpp.Click += (_, _) =>
        {
            if (!_engine.IsAttached) { Log(T("游戏尚未连接", "Game not attached")); return; }
            if (_engine.BustOpponentNow(out int applied))
            {
                PlayFeedback(true);
                Log(T($"已动态灌醉对手（当前上限 {_lastState.OpponentAlcoholMax} -> 写入 {applied}）",
                      $"Enemy busted dynamically (Max {_lastState.OpponentAlcoholMax} -> Set {applied})"));
            }
            else Log(T("操作失败：当前不在战斗对局中", "Failed: Not currently in battle"));
        };
        statsCard.Controls.Add(_btnBustOpp);

        _btnZeroO = CreateActionButton("", 606, y, 58, 28, BgControl);
        _btnZeroO.Click += (_, _) => ExecInstant(() => _engine.SetOpponentAlcoholNow(0),
            T("已清零对手当前醉酒度", "Enemy alcohol cleared to 0"));
        statsCard.Controls.Add(_btnZeroO);

        page.Controls.Add(statsCard);

        // --- Card 2: Real-Time Switches (F1..F9) ---
        var cheatsCard = CreateCard(0, 240, w, 396);
        _lblCheatsHeader = CreateSectionHeader("", 12, 8);
        cheatsCard.Controls.Add(_lblCheatsHeader);

        int cy = 34;
        const int rowStep = 39;
        int rowW = w - 24;

        // F1: Coin Lock / No-Dec / Spend-Inc (cap 999)
        _cmbCoinMode = CreateComboBox(new[] { "1", "2", "3" }, 168);
        _cmbCoinMode.SelectedIndex = 0;
        _cmbCoinMode.SelectedIndexChanged += (_, _) => { if (!_suppressUiEvents && _rowCoinMode.Checked) ApplyCoinMode(); };
        _rowCoinMode = new ToggleRow("F1", "", rowW, _cmbCoinMode) { Location = new Point(12, cy) };
        _rowCoinMode.CheckedChanged += (_, _) => ApplyCoinMode();
        cheatsCard.Controls.Add(_rowCoinMode);
        cy += rowStep;

        // F2: Battle XP Multiplier
        _numXpMult = CreateNumeric(1, 999, 5, 0, 0, 72);
        _numXpMult.ValueChanged += (_, _) => { if (_rowXpMult.Checked) ApplyXpMult(); };
        var xpUnitPanel = CreateInlineUnit(_numXpMult, out _lblXpUnit);
        _rowXpMult = new ToggleRow("F2", "", rowW, xpUnitPanel) { Location = new Point(12, cy) };
        _rowXpMult.CheckedChanged += (_, _) => ApplyXpMult();
        cheatsCard.Controls.Add(_rowXpMult);
        cy += rowStep;

        // F3: Player Alcohol Lock 0
        _rowPlayerAlc = new ToggleRow("F3", "", rowW) { Location = new Point(12, cy) };
        _rowPlayerAlc.CheckedChanged += (_, _) => ApplyPlayerAlcZero();
        cheatsCard.Controls.Add(_rowPlayerAlc);
        cy += rowStep;

        // F4: Opponent Alcohol Multiplier
        _numOppMult = CreateNumeric(1, 999, 5, 0, 0, 72);
        _numOppMult.ValueChanged += (_, _) => { if (_rowOppAlc.Checked) ApplyOppAlcMult(); };
        var oppUnitPanel = CreateInlineUnit(_numOppMult, out _lblOppUnit);
        _rowOppAlc = new ToggleRow("F4", "", rowW, oppUnitPanel) { Location = new Point(12, cy) };
        _rowOppAlc.CheckedChanged += (_, _) => ApplyOppAlcMult();
        cheatsCard.Controls.Add(_rowOppAlc);
        cy += rowStep;

        // F5: Infinite Skill/Item Uses
        _rowInfSkill = new ToggleRow("F5", "", rowW) { Location = new Point(12, cy) };
        _rowInfSkill.CheckedChanged += (_, _) => ApplyInfSkill();
        cheatsCard.Controls.Add(_rowInfSkill);
        cy += rowStep;

        // F6: No Trick Restrictions
        _rowNoRestrict = new ToggleRow("F6", "", rowW) { Location = new Point(12, cy) };
        _rowNoRestrict.CheckedChanged += (_, _) => ApplyNoRestrict();
        cheatsCard.Controls.Add(_rowNoRestrict);
        cy += rowStep;

        // F7: Infinite LP
        _rowInfLp = new ToggleRow("F7", "", rowW) { Location = new Point(12, cy) };
        _rowInfLp.CheckedChanged += (_, _) => ApplyInfLp();
        cheatsCard.Controls.Add(_rowInfLp);
        cy += rowStep;

        // F8: Drink / Cheer Phase Auto Speedup (safe cap 5.0x)
        var speedPanel = new Panel { Size = new Size(274, 26), BackColor = Color.Transparent };
        _cmbSpeedMode = CreateComboBox(new[] { "1", "2" }, 172);
        _cmbSpeedMode.Location = new Point(0, 1);
        _cmbSpeedMode.SelectedIndex = 0;
        _cmbSpeedMode.SelectedIndexChanged += (_, _) => { if (!_suppressUiEvents && _rowSpeed.Checked) ApplySpeedConfig(); };
        speedPanel.Controls.Add(_cmbSpeedMode);

        _numSpeedVal = new NumericUpDown
        {
            Minimum = 1.5m,
            Maximum = 5.0m,
            DecimalPlaces = 1,
            Increment = 0.5m,
            Value = 2.5m,
            Location = new Point(178, 1),
            Size = new Size(68, 24),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _numSpeedVal.ValueChanged += (_, _) => { if (_rowSpeed.Checked) ApplySpeedConfig(); };
        speedPanel.Controls.Add(_numSpeedVal);
        speedPanel.Controls.Add(new Label
        {
            Text = "x",
            ForeColor = TextSecondary,
            Location = new Point(250, 4),
            AutoSize = true
        });
        _rowSpeed = new ToggleRow("F8", "", rowW, speedPanel) { Location = new Point(12, cy) };
        _rowSpeed.CheckedChanged += (_, _) => ApplySpeedConfig();
        cheatsCard.Controls.Add(_rowSpeed);
        cy += rowStep;

        // F9: Glass X-Ray
        _rowGlassXRay = new ToggleRow("F9", "", rowW) { Location = new Point(12, cy) };
        _rowGlassXRay.CheckedChanged += (_, _) => ApplyGlassXRay();
        cheatsCard.Controls.Add(_rowGlassXRay);

        page.Controls.Add(cheatsCard);
    }

    private void BuildTab1Skills(Panel page, int w)
    {
        // --- Card 1: Upgrade Unlocked Skills ---
        var upgradeCard = CreateCard(0, 0, w, 336);
        _lblUpgradeHeader = CreateSectionHeader("", 12, 10);
        upgradeCard.Controls.Add(_lblUpgradeHeader);

        _txtSkillFilter = CreateSearchBox("", 290, 7, 246);
        _txtSkillFilter.TextChanged += (_, _) => PopulateSkillLists();
        upgradeCard.Controls.Add(_txtSkillFilter);

        _btnRefreshSkills = CreateActionButton("", w - 138, 6, 126, 28, AccentPurple);
        _btnRefreshSkills.Click += (_, _) => RefreshCatalogs(silentIfEmpty: false);
        upgradeCard.Controls.Add(_btnRefreshSkills);

        _lstSkills = new ListBox
        {
            Location = new Point(12, 42),
            Size = new Size(w - 24, 238),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 9.0f),
            IntegralHeight = false
        };
        upgradeCard.Controls.Add(_lstSkills);

        _lblTargetRank = CreateFieldLabel("", 12, 296, 82);
        upgradeCard.Controls.Add(_lblTargetRank);
        _cmbTargetRank = CreateComboBox(new[] { "1", "2", "3" }, 130);
        _cmbTargetRank.Location = new Point(96, 293);
        _cmbTargetRank.SelectedIndex = 2;
        upgradeCard.Controls.Add(_cmbTargetRank);

        _btnSetRank = CreateActionButton("", 236, 291, 154, 30, AccentPurple);
        _btnSetRank.Click += (_, _) =>
        {
            if (_lstSkills.SelectedItem is not SkillEntry sk)
            {
                Log(T("请先在列表中选中一个技能", "Please select a skill from the list first"));
                return;
            }
            if (!sk.Unlocked)
            {
                Log(T($"[{sk.Name}] 尚未解锁，请先通过下方解锁饮品功能解锁后再升级",
                      $"[{sk.Name}] is locked. Unlock its linked drink below first"));
                return;
            }
            int targetRank = _cmbTargetRank.SelectedIndex + 1;
            ExecInstant(() =>
            {
                bool ok = _engine.SetSkillRankNow(sk.SkillId, targetRank);
                if (ok) RefreshCatalogs(silentIfEmpty: true);
                return ok;
            }, T($"已将技能 [{sk.Name}] 设为 Rank {targetRank}", $"Skill [{sk.Name}] set to Rank {targetRank}"));
        };
        upgradeCard.Controls.Add(_btnSetRank);

        _btnMaxAllSkills = CreateActionButton("", 398, 291, 278, 30, AccentGreen, Color.FromArgb(18, 24, 30));
        _btnMaxAllSkills.Click += (_, _) =>
        {
            if (!_engine.IsAttached || !_lastState.WorldReady)
            {
                Log(T("游戏世界尚未就绪", "Game world not ready yet"));
                return;
            }
            int count = _engine.MaxAllUnlockedSkillsNow();
            RefreshCatalogs(silentIfEmpty: true);
            PlayFeedback(true);
            Log(count > 0
                ? T($"已将 {count} 个已解锁技能全部升级至 Rank 3", $"Upgraded {count} unlocked skill(s) to Rank 3")
                : T("所有已解锁技能均已达到 Rank 3", "All unlocked skills are already Rank 3"));
        };
        upgradeCard.Controls.Add(_btnMaxAllSkills);

        page.Controls.Add(upgradeCard);

        // --- Card 2: Unlock Drinks & Linked Skills + Save Backup Warning ---
        var unlockCard = CreateCard(0, 344, w, 290);
        _lblUnlockHeader = CreateSectionHeader("", 12, 10);
        unlockCard.Controls.Add(_lblUnlockHeader);

        var warnBox = new Panel
        {
            Location = new Point(12, 36),
            Size = new Size(w - 24, 146),
            BackColor = BgWarning
        };
        warnBox.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderAmber, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, warnBox.Width - 1, warnBox.Height - 1);
        };
        _lblWarnTitle = new Label
        {
            Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
            ForeColor = AccentAmber,
            Location = new Point(12, 10),
            AutoSize = true
        };
        warnBox.Controls.Add(_lblWarnTitle);

        _lblWarnBody = new Label
        {
            ForeColor = TextPrimary,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Location = new Point(12, 34),
            AutoSize = true,
            MaximumSize = new Size(warnBox.Width - 24, 0)
        };
        warnBox.Controls.Add(_lblWarnBody);

        var txtSavePath = new TextBox
        {
            Text = TrainerEngine.SaveDirectoryPath,
            ReadOnly = true,
            BackColor = BgControl,
            ForeColor = AccentAmber,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 102),
            Size = new Size(warnBox.Width - 166, 26),
            Font = new Font("Consolas", 8.5f)
        };
        warnBox.Controls.Add(txtSavePath);

        _btnOpenSave = CreateActionButton("", warnBox.Width - 146, 100, 134, 30, AccentAmber, Color.FromArgb(24, 24, 30));
        _btnOpenSave.Click += (_, _) => OpenSaveDirectory();
        warnBox.Controls.Add(_btnOpenSave);

        unlockCard.Controls.Add(warnBox);

        // Single drink unlock row
        _lblSelectDrink = CreateFieldLabel("", 12, 198, 86);
        unlockCard.Controls.Add(_lblSelectDrink);
        _cmbUnlockDrinks = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(100, 195),
            Size = new Size(416, 26),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        unlockCard.Controls.Add(_cmbUnlockDrinks);

        _btnUnlockOne = CreateActionButton("", 526, 193, 150, 30, AccentPurple);
        _btnUnlockOne.Click += (_, _) =>
        {
            if (_cmbUnlockDrinks.SelectedItem is not DrinkEntry drink)
            {
                Log(T("请先点击上方【刷新技能列表】加载饮品目录", "Click [Refresh List] above first to load drinks"));
                return;
            }
            if (drink.Unlocked)
            {
                Log(T($"[{drink.Name}] 已处于解锁状态", $"[{drink.Name}] is already unlocked"));
                return;
            }
            if (!ConfirmUnlockWithBackupWarning(
                T($"即将原生解锁饮品「{drink.Name}」及其关联技能。",
                  $"This will natively unlock drink \"{drink.Name}\" and its linked skill(s)."))) return;

            ExecInstant(() =>
            {
                bool ok = _engine.UnlockDrinkNow(drink.AssetPtr);
                if (ok) RefreshCatalogs(silentIfEmpty: true);
                return ok;
            }, T($"已解锁饮品 [{drink.Name}] 及关联技能", $"Unlocked drink [{drink.Name}] and linked skill(s)"));
        };
        unlockCard.Controls.Add(_btnUnlockOne);

        // Unlock all button
        _btnUnlockAll = CreateActionButton("", 12, 238, 260, 34, AccentCoral);
        _btnUnlockAll.Click += (_, _) =>
        {
            if (!_engine.IsAttached || !_lastState.WorldReady)
            {
                Log(T("游戏世界尚未就绪", "Game world not ready yet"));
                return;
            }
            if (!ConfirmUnlockWithBackupWarning(
                T("即将原生解锁游戏内全部饮品以及所有关联的技能/道具。",
                  "This will natively unlock ALL drinks and ALL linked skills/items in your save."))) return;

            int count = _engine.UnlockAllDrinksAndSkillsNow();
            RefreshCatalogs(silentIfEmpty: true);
            PlayFeedback(true);
            Log(count > 0
                ? T($"已原生解锁 {count} 款饮品并同步刷新全部关联技能", $"Unlocked {count} drink(s) and refreshed all linked skills")
                : T("全部饮品与关联技能均已解锁", "All drinks and linked skills are already unlocked"));
        };
        unlockCard.Controls.Add(_btnUnlockAll);

        _lblUnlockNote = new Label
        {
            ForeColor = TextSecondary,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Location = new Point(282, 247),
            AutoSize = true
        };
        unlockCard.Controls.Add(_lblUnlockNote);

        page.Controls.Add(unlockCard);
    }

    private void BuildTab2HandCards(Panel page, int w)
    {
        // --- Operational Guide & Safety Instructions ---
        var infoBox = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(w, 138),
            BackColor = BgInfo
        };
        infoBox.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderBlue, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, infoBox.Width - 1, infoBox.Height - 1);
        };
        _lblGuideTitle = new Label
        {
            Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
            ForeColor = AccentCyan,
            Location = new Point(12, 8),
            AutoSize = true
        };
        infoBox.Controls.Add(_lblGuideTitle);

        _lblGuideBody = new Label
        {
            ForeColor = TextPrimary,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Location = new Point(12, 30),
            AutoSize = true,
            MaximumSize = new Size(w - 24, 0)
        };
        infoBox.Controls.Add(_lblGuideBody);
        page.Controls.Add(infoBox);

        // --- Search & Refresh Toolbar ---
        var toolCard = CreateCard(0, 146, w, 42);
        _txtHandFilter = CreateSearchBox("", 12, 8, 296);
        _txtHandFilter.TextChanged += (_, _) => PopulateHandLists();
        toolCard.Controls.Add(_txtHandFilter);

        _btnRefreshHand = CreateActionButton("", 318, 7, 118, 28, AccentPurple);
        _btnRefreshHand.Click += (_, _) => RefreshCatalogs(silentIfEmpty: false);
        toolCard.Controls.Add(_btnRefreshHand);

        _lblBattleBadge = new Label
        {
            ForeColor = AccentAmber,
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
            Location = new Point(442, 11),
            Size = new Size(w - 454, 20),
            TextAlign = ContentAlignment.MiddleRight
        };
        toolCard.Controls.Add(_lblBattleBadge);
        page.Controls.Add(toolCard);

        // --- Split Dual Cards ---
        int colGap = 10;
        int colW = (w - colGap) / 2;
        int colH = 438;
        int colY = 196;

        // Left: Drink Cards
        var drinkCard = CreateCard(0, colY, colW, colH);
        _lblDrinkListTitle = CreateSectionHeader("", 12, 10);
        drinkCard.Controls.Add(_lblDrinkListTitle);

        _lblDrinkQueueStatus = new Label
        {
            ForeColor = AccentAmber,
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
            Location = new Point(12, 34),
            Size = new Size(colW - 96, 20),
            AutoEllipsis = true
        };
        drinkCard.Controls.Add(_lblDrinkQueueStatus);

        _btnClearQueue = CreateActionButton("", colW - 82, 31, 70, 24, BgControl);
        _btnClearQueue.Click += (_, _) =>
        {
            _engine.ClearDrinkQueue();
            _queuedDrinkNames.Clear();
            UpdateDrinkQueueLabel(0);
            Log(T("已清空酒牌必出队列", "Drink queue cleared"));
        };
        drinkCard.Controls.Add(_btnClearQueue);

        _lstHandDrinks = new ListBox
        {
            Location = new Point(12, 60),
            Size = new Size(colW - 24, 290),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 9.0f),
            IntegralHeight = false
        };
        drinkCard.Controls.Add(_lstHandDrinks);

        int halfW = (colW - 24 - 8) / 2;
        _btnQueueDrink = CreateActionButton("", 12, 358, halfW, 34, AccentPurple);
        _btnQueueDrink.Click += (_, _) => EnqueueSelectedDrinks(1);
        drinkCard.Controls.Add(_btnQueueDrink);

        _btnQueueThree = CreateActionButton("", 12 + halfW + 8, 358, colW - 24 - halfW - 8, 34, AccentAmber, Color.FromArgb(24, 24, 30));
        _btnQueueThree.Click += (_, _) => EnqueueSelectedDrinks(3);
        drinkCard.Controls.Add(_btnQueueThree);

        _btnDirectDrink = CreateActionButton("", 12, 398, colW - 24, 30, BgControl);
        _btnDirectDrink.Click += (_, _) =>
        {
            if (!_lastState.InBattle)
            {
                Log(T("当前不在战斗对局中；请使用上方必出队列按钮", "Not in battle; use the shelf queue buttons above"));
                return;
            }
            if (_lstHandDrinks.SelectedItem is not DrinkEntry drink)
            {
                Log(T("请先在左侧列表选中一款酒", "Please select a drink on the left first"));
                return;
            }
            ExecInstant(() => _engine.AddDrinkCardToHandNow(drink.AssetPtr),
                T($"已尝试将酒牌 [{drink.Name} ({drink.Alcohol}°)] 直接塞入当前手牌",
                  $"Sent [{drink.Name} ({drink.Alcohol}°)] directly to current drink hand"));
        };
        drinkCard.Controls.Add(_btnDirectDrink);
        page.Controls.Add(drinkCard);

        // Right: Skill Cards
        var skillCard = CreateCard(colW + colGap, colY, colW, colH);
        _lblSkillListTitle = CreateSectionHeader("", 12, 10);
        skillCard.Controls.Add(_lblSkillListTitle);

        _lstHandSkills = new ListBox
        {
            Location = new Point(12, 36),
            Size = new Size(colW - 24, 350),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 9.0f),
            IntegralHeight = false
        };
        skillCard.Controls.Add(_lstHandSkills);

        _btnAddSkillHand = CreateActionButton("", 12, 394, colW - 24, 34, AccentGreen, Color.FromArgb(18, 24, 30));
        _btnAddSkillHand.Click += (_, _) =>
        {
            if (!_lastState.WorldReady)
            {
                Log(T("游戏世界尚未就绪，无法添加技能牌", "Game world not ready yet"));
                return;
            }
            if (_lstHandSkills.SelectedItem is not SkillEntry sk)
            {
                Log(T("请先在右侧列表选中一张技能/道具牌", "Please select a skill/item card on the right first"));
                return;
            }
            ExecInstant(() => _engine.AddSkillCardToHandNow(sk.AssetPtr),
                T($"已将技能牌 [{sk.Name}] 加入当前技能手牌", $"Added skill card [{sk.Name}] to current hand"));
        };
        skillCard.Controls.Add(_btnAddSkillHand);
        page.Controls.Add(skillCard);
    }

    // --- Live Bilingual Language Switcher (Default: Chinese) ---

    private void ApplyLanguage()
    {
        _suppressUiEvents = true;
        try
        {
            Text = T("PUKEY GODDESS SHOT TRICK · 实时修改器 v2.3", "PUKEY GODDESS SHOT TRICK · Real-Time Trainer v2.3");
            _lblSub.Text = T("实时内存修改器 v2.3", "Real-Time Trainer v2.3");
            _chkTopMost.Text = T("置顶", "Top");
            _chkSound.Text = T("提示音", "Sound");
            _btnLang.Text = UiLang.IsEnglish ? "切换中文" : "English";

            // Tabs
            _tabButtons[0].Text = T("核心修改 & 热键 (F1–F9)", "Core & Hotkeys (F1–F9)");
            _tabButtons[1].Text = T("技能升级 & 解锁", "Skills & Unlocks");
            _tabButtons[2].Text = T("战斗发牌 (酒牌 / 技能牌)", "Battle Spawner (Drinks/Skills)");

            // Tab 0 stats
            _lblStatsHeader.Text = T("实时数值监控与自定义修改", "Live Stats & Custom Value Editor");
            _lblFieldCoin.Text = T("金币 (≤999)", "Coins (≤999)");
            _lblFieldLevel.Text = T("玩家等级", "Player Level");
            _lblFieldLp.Text = T("生命蜡烛", "Candles (LP)");
            _lblFieldMaxLp.Text = T("上限", "Max");
            _lblFieldPlayerAlc.Text = T("玩家醉酒", "Player Alc.");
            _lblFieldPlayerAlcMax.Text = T("上限", "Max");
            _lblFieldOppAlc.Text = T("对手醉酒", "Enemy Alc.");
            _lblFieldOppAlcMax.Text = T("上限", "Max");

            _btnSetCoin.Text = T("写入", "Set");
            _btnMaxCoin.Text = T("999满额", "Max 999");
            _btnLvUp.Text = T("+1 级", "+1 Lv");
            _btnMaxLv.Text = T("一键满级 (Lv.20)", "Max Level (Lv.20)");
            _btnSetLp.Text = T("设LP", "Set LP");
            _btnSetMaxLp.Text = T("设上限", "Set Max");
            _btnFullLp.Text = T("补满", "Full");
            _btnSetPAlc.Text = T("设值", "Set");
            _btnSetPMax.Text = T("设上限", "Set Max");
            _btnZeroP.Text = T("清零", "Zero");
            _btnSetOAlc.Text = T("设值", "Set");
            _btnSetOMax.Text = T("设上限", "Set Max");
            _btnBustOpp.Text = T("动态灌醉", "Bust Enemy");
            _btnZeroO.Text = T("清零", "Zero");

            // Tab 0 switches
            _lblCheatsHeader.Text = T("实时修改开关（游戏内全局热键 F1 – F9）", "Real-Time Toggles (Global Hotkeys F1 – F9)");
            ReplaceComboItems(_cmbCoinMode, UiLang.IsEnglish
                ? new[] { "Lock Coins (Frozen)", "No Decrease", "Spend Increases (≤999)" }
                : new[] { "锁定金币 (不变)", "消费不减", "不减反增 (≤999)" });
            ReplaceComboItems(_cmbSpeedMode, UiLang.IsEnglish
                ? new[] { "Smart Cheer/Drink Only", "Global Speed" }
                : new[] { "仅干杯/结算自动加速", "全局加速" });

            _rowCoinMode.Title = T("金币修改模式", "Coin Modification Mode");
            _rowXpMult.Title = T("战斗经验倍率（可自定义倍数）", "Battle XP Multiplier (Custom)");
            _lblXpUnit.Text = T("倍", "x");
            _rowPlayerAlc.Title = T("玩家醉酒度锁定清零（喝不醉）", "Lock Player Alcohol at 0 (Never Drunk)");
            _rowOppAlc.Title = T("对手醉酒倍率（可自定义倍数）", "Enemy Alcohol Multiplier (Custom)");
            _lblOppUnit.Text = T("倍", "x");
            _rowInfSkill.Title = T("技能 / 道具无限使用（次数不减）", "Infinite Skill / Item Uses");
            _rowNoRestrict.Title = T("解除出牌 / Trick 全部限制（无视回合 / 费用 / 自爆）", "Remove All Trick Restrictions (Turn / Cost / Overuse)");
            _rowInfLp.Title = T("无限生命 LP（蜡烛不减）", "Infinite LP (Candles Never Decrease)");
            _rowSpeed.Title = T("喝酒演出加速 (推荐 2.0–3.0x，上限 5.0x)", "Drink Speedup (Rec. 2–3x, Max 5x)");
            _rowGlassXRay.Title = T("透视酒杯（原生翻开桌上酒杯显示度数 · 盖杯时生效）", "Glass X-Ray (Reveal All Table Glasses on Close)");

            // Tab 1 skills & unlocks
            _lblUpgradeHeader.Text = T("已有技能等级管理（Rank 1 – 3）", "Skill Rank Manager (Rank 1 – 3)");
            _txtSkillFilter.PlaceholderText = T("搜索技能名称或 ID...", "Search skill name or ID...");
            _btnRefreshSkills.Text = T("刷新技能列表", "Refresh List");
            _lblTargetRank.Text = T("目标等级:", "Target Rank:");
            ReplaceComboItems(_cmbTargetRank, UiLang.IsEnglish
                ? new[] { "Rank 1", "Rank 2", "Rank 3 (Max)" }
                : new[] { "Rank 1", "Rank 2", "Rank 3 (满级)" });
            _btnSetRank.Text = T("修改选中技能等级", "Set Selected Rank");
            _btnMaxAllSkills.Text = T("一键已解锁技能全满级 (Rank 3)", "Max All Unlocked Skills (Rank 3)");

            _lblUnlockHeader.Text = T("饮品与关联技能解锁", "Unlock Drinks & Linked Skills");
            _lblWarnTitle.Text = T("⚠ 存档备份提示（解锁前必读）", "⚠ Save Backup Warning (Read Before Unlocking)");
            _lblWarnBody.Text = T(
                "解锁饮品会调用游戏原生 UnlockDrink 并自动联动解锁对应技能，结果将永久写入当前存档。\r\n为防止回档需求或进度异常，执行解锁前请务必先复制备份以下存档文件夹：",
                "Unlocking drinks invokes native UnlockDrink and automatically unlocks linked skills in your save.\r\nPlease back up your SaveGames folder below before proceeding:");
            _btnOpenSave.Text = T("打开存档目录", "Open Save Folder");
            _lblSelectDrink.Text = T("指定饮品:", "Select Drink:");
            _btnUnlockOne.Text = T("解锁选中饮品", "Unlock Selected");
            _btnUnlockAll.Text = T("一键解锁全部饮品与关联技能", "Unlock All Drinks & Linked Skills");
            _lblUnlockNote.Text = T("注：仅解锁饮品与对应技能牌，不修改书籍/图鉴等收集品。", "Note: Drinks & linked skills only (collectibles untouched).");

            // Tab 2 hand spawner
            _lblGuideTitle.Text = T("ℹ 战斗发牌操作说明（吊架酒牌必出队列 + 技能/道具牌）", "ℹ Battle Spawner Guide (Shelf Drink Queue + Skill Cards)");
            _lblGuideBody.Text = T(
                "1. 【酒牌 — 必出队列（支持「更改」与下一轮）】：每轮开局或点击游戏左下角「更改」时，游戏会重新生成吊架上的 3 瓶酒。先在左侧加入 1–3 瓶指定酒（未解锁的酒如「水」也可直接刷出），再点游戏内「更改」或进下一轮，吊架就会立刻刷出你选的酒！\r\n" +
                "2. 【酒牌 — 直接塞入当前手牌】：仅在已进入倒酒手牌界面时尝试直接补充到当前手牌。\r\n" +
                "3. 【技能/道具牌】：无视手牌上限直接添加，请在玩家可操作回合点击，适量添加以免超出界面槽位。",
                "1. [Drinks — Shelf / Reroll Queue]: Each round or when clicking \"Change\" (reroll), the game generates 3 bottles on the hanging shelf. Queue 1–3 bottles here (even locked drinks like Water work!), then click Change or start next round to spawn them!\r\n" +
                "2. [Drinks — Direct Hand]: Only for trying to append directly during the active Drink Hand selection screen.\r\n" +
                "3. [Skill / Item Cards]: Bypasses hand limit; click during your actionable turn and avoid overfilling UI slots.");
            _txtHandFilter.PlaceholderText = T("输入关键词过滤酒牌 / 技能牌...", "Filter drinks / skills by name or ID...");
            _btnRefreshHand.Text = T("刷新牌库", "Refresh Catalog");
            _btnClearQueue.Text = T("清空队列", "Clear");
            _btnQueueDrink.Text = T("+ 加入 1 瓶 (必出)", "+ Queue 1 Bottle");
            _btnQueueThree.Text = T("+ 连加 3 瓶 (整排)", "+ Queue 3 (Full Row)");
            _btnDirectDrink.Text = T("直接塞入当前手牌（仅下酒牌阶段）", "Add Directly to Hand (PlayDrink Phase)");
            _btnAddSkillHand.Text = T("+ 立即加入技能手牌", "+ Add Skill to Hand Now");

            if (!_engine.IsAttached)
                _lblLog.Text = T("就绪 · 仅限单机使用 · 退出修改器时自动还原全部补丁与流速",
                                 "Ready · Single-player only · All patches & speed restore cleanly on exit");

            // Refresh list display tags ([未解锁] <-> [Locked])
            PopulateSkillLists();
            PopulateHandLists();
            UpdateDrinkQueueLabel(_lastState.PendingDrinkQueueCount);
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private static void ReplaceComboItems(ComboBox cb, string[] items)
    {
        int sel = Math.Clamp(cb.SelectedIndex, 0, items.Length - 1);
        cb.BeginUpdate();
        cb.Items.Clear();
        cb.Items.AddRange(items);
        cb.SelectedIndex = sel;
        cb.EndUpdate();
    }

    private void EnqueueSelectedDrinks(int count)
    {
        if (!_engine.IsAttached || !_lastState.WorldReady)
        {
            Log(T("游戏尚未就绪", "Game not ready yet"));
            return;
        }
        if (_lstHandDrinks.SelectedItem is not DrinkEntry drink)
        {
            Log(T("请先在左侧列表选中一款酒", "Please select a drink on the left first"));
            return;
        }
        int added = 0;
        int qCount = _engine.GetPendingDrinkQueueCount();
        for (int i = 0; i < count; i++)
        {
            if (_engine.EnqueueNextDrinkCard(drink.AssetPtr, out int nextCount))
            {
                added++;
                qCount = nextCount;
                _queuedDrinkNames.Enqueue(drink.Name);
            }
            else break;
        }
        while (_queuedDrinkNames.Count > qCount) _queuedDrinkNames.Dequeue();
        UpdateDrinkQueueLabel(qCount);
        if (added > 0)
        {
            PlayFeedback(true);
            Log(T($"已加入 {added} 瓶 [{drink.Name} ({drink.Alcohol}°)]（队列共 {qCount} 瓶，点「更改」或进入下一轮即刷出）",
                  $"Queued {added}x [{drink.Name} ({drink.Alcohol}°)] ({qCount} in queue — click Change or start next round)"));
        }
        else
        {
            Log(T("加入队列失败：队列已满（最多 15 瓶）或游戏未连接", "Queue failed: queue full (max 15) or game not attached"));
        }
    }

    private void UpdateDrinkQueueLabel(int actualCount)
    {
        while (_queuedDrinkNames.Count > actualCount) _queuedDrinkNames.Dequeue();
        if (actualCount <= 0)
        {
            _lblDrinkQueueStatus.Text = T("吊架/更改必出队列 (0): 空", "Shelf/Reroll Queue (0): Empty");
            _lblDrinkQueueStatus.ForeColor = TextSecondary;
        }
        else
        {
            string sep = UiLang.IsEnglish ? ", " : "、";
            string names = _queuedDrinkNames.Count > 0
                ? string.Join(sep, _queuedDrinkNames)
                : T($"{actualCount} 瓶", $"{actualCount} item(s)");
            _lblDrinkQueueStatus.Text = T($"吊架/更改必出队列 ({actualCount}): {names}", $"Shelf/Reroll Queue ({actualCount}): {names}");
            _lblDrinkQueueStatus.ForeColor = AccentAmber;
        }
    }

    // --- Catalog & Save Helpers ---

    private void RefreshCatalogs(bool silentIfEmpty)
    {
        if (!_engine.IsAttached || !_lastState.WorldReady)
        {
            if (!silentIfEmpty)
                Log(T("游戏尚未进入存档/主场景，无法读取牌库与技能列表", "Game world not loaded yet; enter main menu/save first"));
            return;
        }

        _cachedDrinks = _engine.GetAllDrinks();
        _cachedSkills = _engine.GetAllSkills();
        PopulateSkillLists();
        PopulateHandLists();

        if (!silentIfEmpty)
            Log(T($"已刷新牌库：读取到 {_cachedDrinks.Count} 张酒牌、{_cachedSkills.Count} 张技能/道具牌",
                  $"Catalog refreshed: {_cachedDrinks.Count} drinks, {_cachedSkills.Count} skills/items"));
    }

    private void PopulateSkillLists()
    {
        string q = _txtSkillFilter.Text.Trim();
        int prevSkillId = (_lstSkills.SelectedItem as SkillEntry)?.SkillId ?? -1;

        _lstSkills.BeginUpdate();
        _lstSkills.Items.Clear();
        int restoreIdx = -1;
        foreach (var sk in _cachedSkills)
        {
            if (q.Length > 0 && !sk.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !sk.SkillId.ToString().Contains(q))
                continue;
            int idx = _lstSkills.Items.Add(sk);
            if (sk.SkillId == prevSkillId) restoreIdx = idx;
        }
        if (restoreIdx >= 0) _lstSkills.SelectedIndex = restoreIdx;
        _lstSkills.EndUpdate();

        int prevDrinkId = (_cmbUnlockDrinks.SelectedItem as DrinkEntry)?.DrinkId ?? -1;
        _cmbUnlockDrinks.BeginUpdate();
        _cmbUnlockDrinks.Items.Clear();
        int drinkRestore = -1;
        foreach (var d in _cachedDrinks)
        {
            int idx = _cmbUnlockDrinks.Items.Add(d);
            if (d.DrinkId == prevDrinkId) drinkRestore = idx;
        }
        if (drinkRestore >= 0) _cmbUnlockDrinks.SelectedIndex = drinkRestore;
        else if (_cmbUnlockDrinks.Items.Count > 0) _cmbUnlockDrinks.SelectedIndex = 0;
        _cmbUnlockDrinks.EndUpdate();
    }

    private void PopulateHandLists()
    {
        string q = _txtHandFilter.Text.Trim();

        _lstHandDrinks.BeginUpdate();
        _lstHandDrinks.Items.Clear();
        foreach (var d in _cachedDrinks)
        {
            if (q.Length > 0 && !d.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !d.DrinkId.ToString().Contains(q))
                continue;
            _lstHandDrinks.Items.Add(d);
        }
        _lstHandDrinks.EndUpdate();
        _lblDrinkListTitle.Text = T($"酒牌库（{_lstHandDrinks.Items.Count}）", $"Drinks ({_lstHandDrinks.Items.Count})");

        _lstHandSkills.BeginUpdate();
        _lstHandSkills.Items.Clear();
        foreach (var sk in _cachedSkills)
        {
            if (q.Length > 0 && !sk.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !sk.SkillId.ToString().Contains(q))
                continue;
            _lstHandSkills.Items.Add(sk);
        }
        _lstHandSkills.EndUpdate();
        _lblSkillListTitle.Text = T($"技能 / 道具牌库（{_lstHandSkills.Items.Count}）", $"Skills / Items ({_lstHandSkills.Items.Count})");
    }

    private bool ConfirmUnlockWithBackupWarning(string actionDesc)
    {
        string msg = UiLang.IsEnglish
            ? $"{actionDesc}\n\n[SAVE BACKUP REMINDER]\nThis modifies and persists to your game save. Please back up all files in:\n{TrainerEngine.SaveDirectoryPath}\n\nHave you backed up your save and wish to continue?"
            : $"{actionDesc}\n\n【存档备份提醒】\n此操作会修改并写入当前游戏存档进度。建议先备份以下目录中的所有存档文件：\n{TrainerEngine.SaveDirectoryPath}\n\n是否已确认备份并继续执行解锁？";
        string caption = T("解锁前存档备份确认", "Confirm Save Backup Before Unlock");
        var res = MessageBox.Show(this, msg, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        return res == DialogResult.Yes;
    }

    private void OpenSaveDirectory()
    {
        try
        {
            string dir = TrainerEngine.SaveDirectoryPath;
            if (!Directory.Exists(dir))
            {
                string parent = Path.GetDirectoryName(dir) ?? dir;
                if (Directory.Exists(parent)) dir = parent;
            }
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            Log(T($"已打开存档目录：{dir}", $"Opened save directory: {dir}"));
        }
        catch (Exception ex)
        {
            Log(T($"无法打开存档目录：{ex.Message}", $"Failed to open save directory: {ex.Message}"));
        }
    }

    // --- Polling & Live Sync ---

    private void PollTimer_Tick(object? sender, EventArgs e)
    {
        if (!_engine.IsAttached)
        {
            if (_wasAttached)
            {
                _wasAttached = false;
                _cachedDrinks.Clear();
                _cachedSkills.Clear();
                _queuedDrinkNames.Clear();
                UpdateDrinkQueueLabel(0);
                Log(T("检测到游戏已退出，等待下次启动自动附加...", "Game closed. Waiting for next launch..."));
            }
            if (_engine.TryAttach(out string msg))
            {
                _wasAttached = true;
                SetStatus(AccentGreen, msg);
                Log(T("游戏引擎已就绪 · 28 项特征码校验通过，随时可开启修改项",
                      "Engine ready · All 28 AOB signatures verified"));
                ReapplyAllSwitches();
            }
            else
            {
                SetStatus(string.IsNullOrEmpty(_engine.LastError) ? AccentAmber : AccentCoral, msg);
                ClearLiveValues();
                return;
            }
        }

        _lastState = _engine.ReadGameState();
        if (!_lastState.Attached)
        {
            ClearLiveValues();
            return;
        }

        UpdateDrinkQueueLabel(_lastState.PendingDrinkQueueCount);

        if (!_lastState.WorldReady)
        {
            SetStatus(AccentGreen, T($"已附加 PID {_lastState.Pid} · 等待进入存档/主场景...",
                                     $"Attached PID {_lastState.Pid} · Waiting for game world..."));
            ClearLiveValues();
            return;
        }

        SetStatus(AccentGreen, T(
            $"已附加 PID {_lastState.Pid} · {(_lastState.InBattle ? "战斗对局中" : "主界面/非战斗")}",
            $"Attached PID {_lastState.Pid} · {(_lastState.InBattle ? "In Battle" : "Menu / Idle")}"));

        // Live speedup badge
        float spd = _lastState.AppliedTimeDilation <= 0.01f ? 1.0f : _lastState.AppliedTimeDilation;
        if (!_rowSpeed.Checked)
        {
            _lblSpeedBadge.Text = T("流速: 1.0x (原速)", "Speed: 1.0x (Normal)");
            _lblSpeedBadge.ForeColor = TextSecondary;
        }
        else if (_cmbSpeedMode.SelectedIndex == 0)
        {
            if (!_lastState.InBattle)
            {
                _lblSpeedBadge.Text = T("智能加速: 待机 (1.0x)", "Smart Speed: Idle (1.0x)");
                _lblSpeedBadge.ForeColor = TextSecondary;
            }
            else if (_lastState.IsSelectionPhaseActive)
            {
                _lblSpeedBadge.Text = T("选牌/准备: 原速 1.0x", "Selection: 1.0x");
                _lblSpeedBadge.ForeColor = AccentCyan;
            }
            else
            {
                _lblSpeedBadge.Text = T($"干杯/结算加速: {spd:F1}x", $"Cheer/Drink: {spd:F1}x");
                _lblSpeedBadge.ForeColor = AccentAmber;
            }
        }
        else
        {
            _lblSpeedBadge.Text = T($"全局加速: {spd:F1}x", $"Global Speed: {spd:F1}x");
            _lblSpeedBadge.ForeColor = AccentAmber;
        }

        // Core values
        _lblCoinVal.Text = $"{_lastState.Coin} / {_lastState.MaxCoin}";
        _lblLevelVal.Text = $"Lv.{_lastState.PlayerLevel} / {TrainerEngine.GameMaxLevel}";
        _lblXpVal.Text = T($"总 XP: {_lastState.RawTotalXP:N0}", $"Total XP: {_lastState.RawTotalXP:N0}");
        _lblLpVal.Text = $"{_lastState.LP} / {_lastState.MaxLP}";

        if (_lastState.InBattle)
        {
            _lblPlayerAlcVal.Text = $"{_lastState.PlayerAlcohol} / {_lastState.PlayerAlcoholMax}";
            _playerAlcRatio = _lastState.PlayerAlcoholMax > 0
                ? Math.Clamp((float)_lastState.PlayerAlcohol / _lastState.PlayerAlcoholMax, 0f, 1f) : 0f;

            _lblOppAlcVal.Text = $"{_lastState.OpponentAlcohol} / {_lastState.OpponentAlcoholMax}";
            _oppAlcRatio = _lastState.OpponentAlcoholMax > 0
                ? Math.Clamp((float)_lastState.OpponentAlcohol / _lastState.OpponentAlcoholMax, 0f, 1f) : 0f;

            _lblBattleBadge.Text = T("状态: 战斗对局中（可发牌）", "Status: In Battle (Ready)");
            _lblBattleBadge.ForeColor = AccentGreen;
        }
        else
        {
            _lblPlayerAlcVal.Text = $"0 / {_lastState.EffectiveAlcoholMax}";
            _playerAlcRatio = 0f;
            _lblOppAlcVal.Text = T("未在对局", "Idle");
            _oppAlcRatio = 0f;
            _lblBattleBadge.Text = T("状态: 非战斗（可先加入必出队列）", "Status: Idle (Queue Available)");
            _lblBattleBadge.ForeColor = AccentAmber;
        }

        _barPlayerAlc.Invalidate();
        _barOppAlc.Invalidate();

        if ((_activeTab == 1 || _activeTab == 2) && _cachedSkills.Count == 0 && _cachedDrinks.Count == 0)
            RefreshCatalogs(silentIfEmpty: true);
    }

    private void ClearLiveValues()
    {
        _lblCoinVal.Text = "-- / 999";
        _lblLevelVal.Text = "Lv.-- / 20";
        _lblXpVal.Text = T("总 XP: --", "Total XP: --");
        _lblLpVal.Text = "-- / --";
        _lblPlayerAlcVal.Text = "-- / --";
        _lblOppAlcVal.Text = "-- / --";
        _lblSpeedBadge.Text = T("流速: 1.0x", "Speed: 1.0x");
        _lblSpeedBadge.ForeColor = TextSecondary;
        _lblBattleBadge.Text = T("状态: 等待连接游戏", "Status: Waiting for Game");
        _lblBattleBadge.ForeColor = AccentAmber;
        _playerAlcRatio = 0f;
        _oppAlcRatio = 0f;
        _barPlayerAlc.Invalidate();
        _barOppAlc.Invalidate();
    }

    // --- Switch Application Logic ---

    private void ReapplyAllSwitches()
    {
        _suppressUiEvents = true;
        try
        {
            ApplyCoinMode(silent: true);
            ApplyXpMult(silent: true);
            ApplyPlayerAlcZero(silent: true);
            ApplyOppAlcMult(silent: true);
            ApplyInfSkill(silent: true);
            ApplyNoRestrict(silent: true);
            ApplyInfLp(silent: true);
            ApplySpeedConfig(silent: true);
            ApplyGlassXRay(silent: true);
        }
        finally { _suppressUiEvents = false; }
    }

    private void ApplyCoinMode(bool silent = false)
    {
        int mode = _rowCoinMode.Checked ? (_cmbCoinMode.SelectedIndex + 1) : 0;
        _engine.SetCoinMode(mode);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowCoinMode.Checked);
            string desc = mode switch
            {
                1 => T("锁定金币（消费与获得均不变）", "Locked (frozen on spend & gain)"),
                2 => T("消费不减", "No Decrease on spend"),
                3 => T("消费不减反增（上限 999）", "Spend Increases (cap 999)"),
                _ => T("已关闭", "OFF")
            };
            Log(T($"[F1] 金币修改：{desc}", $"[F1] Coin Mode: {desc}"));
        }
    }

    private void ApplyXpMult(bool silent = false)
    {
        int mult = _rowXpMult.Checked ? (int)_numXpMult.Value : 1;
        _engine.SetXpMultiplier(mult);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowXpMult.Checked);
            Log(_rowXpMult.Checked
                ? T($"[F2] 战斗经验倍率已开启：{mult} 倍", $"[F2] Battle XP Multiplier ON: {mult}x")
                : T("[F2] 战斗经验倍率已关闭", "[F2] Battle XP Multiplier OFF"));
        }
    }

    private void ApplyPlayerAlcZero(bool silent = false)
    {
        _engine.SetPlayerAlcoholZero(_rowPlayerAlc.Checked);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowPlayerAlc.Checked);
            Log(_rowPlayerAlc.Checked
                ? T("[F3] 玩家醉酒度锁定清零已开启", "[F3] Lock Player Alcohol = 0 ON")
                : T("[F3] 玩家醉酒度锁定清零已关闭", "[F3] Lock Player Alcohol = 0 OFF"));
        }
    }

    private void ApplyOppAlcMult(bool silent = false)
    {
        int mult = _rowOppAlc.Checked ? (int)_numOppMult.Value : 1;
        _engine.SetOpponentAlcoholMultiplier(mult);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowOppAlc.Checked);
            Log(_rowOppAlc.Checked
                ? T($"[F4] 对手醉酒倍率已开启：{mult} 倍", $"[F4] Enemy Alcohol Multiplier ON: {mult}x")
                : T("[F4] 对手醉酒倍率已关闭", "[F4] Enemy Alcohol Multiplier OFF"));
        }
    }

    private void ApplyInfSkill(bool silent = false)
    {
        _engine.SetInfiniteSkillItems(_rowInfSkill.Checked);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowInfSkill.Checked);
            Log(_rowInfSkill.Checked
                ? T("[F5] 技能 / 道具无限使用已开启", "[F5] Infinite Skill/Item Uses ON")
                : T("[F5] 技能 / 道具无限使用已关闭", "[F5] Infinite Skill/Item Uses OFF"));
        }
    }

    private void ApplyNoRestrict(bool silent = false)
    {
        _engine.SetNoTrickRestrictions(_rowNoRestrict.Checked);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowNoRestrict.Checked);
            Log(_rowNoRestrict.Checked
                ? T("[F6] 解除出牌 / Trick 全部限制已开启", "[F6] No Trick Restrictions ON")
                : T("[F6] 解除出牌 / Trick 全部限制已关闭", "[F6] No Trick Restrictions OFF"));
        }
    }

    private void ApplyInfLp(bool silent = false)
    {
        _engine.SetInfiniteLP(_rowInfLp.Checked);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowInfLp.Checked);
            Log(_rowInfLp.Checked
                ? T("[F7] 无限生命 LP 已开启", "[F7] Infinite LP ON")
                : T("[F7] 无限生命 LP 已关闭", "[F7] Infinite LP OFF"));
        }
    }

    private void ApplySpeedConfig(bool silent = false)
    {
        int mode = _rowSpeed.Checked ? (_cmbSpeedMode.SelectedIndex + 1) : 0;
        float speed = (float)_numSpeedVal.Value;
        _engine.SetSpeedConfig(mode, speed);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowSpeed.Checked);
            string desc = mode switch
            {
                1 => T($"仅干杯/喝酒结算自动加速 ({speed:F1}x，选牌与开局自动 1.0x)", $"Smart Cheer/Drink Only ({speed:F1}x; 1.0x during selection)"),
                2 => T($"全局加速 ({speed:F1}x)", $"Global Speed ({speed:F1}x)"),
                _ => T("已关闭（恢复 1.0x 原速）", "OFF (restored to 1.0x)")
            };
            Log(T($"[F8] 喝酒演出加速：{desc}", $"[F8] Drink Speedup: {desc}"));
        }
    }

    private void ApplyGlassXRay(bool silent = false)
    {
        _engine.SetGlassXRay(_rowGlassXRay.Checked);
        if (!silent && !_suppressUiEvents)
        {
            PlayFeedback(_rowGlassXRay.Checked);
            Log(_rowGlassXRay.Checked
                ? T("[F9] 透视酒杯已开启（酒杯盖上或新回合开始时原生显露度数）", "[F9] Glass X-Ray ON (reveals glasses when closed / next round)")
                : T("[F9] 透视酒杯已关闭", "[F9] Glass X-Ray OFF"));
        }
    }

    private void ExecInstant(Func<bool> action, string successMsg)
    {
        if (!_engine.IsAttached) { Log(T("游戏尚未连接，请先启动游戏", "Game not attached. Please launch the game first.")); return; }
        if (action())
        {
            PlayFeedback(true);
            Log(successMsg);
        }
        else
        {
            Log(T("操作未生效：请确认已进入对应场景或战斗对局", "Action did not apply: make sure you are in the right screen / battle"));
        }
    }

    // --- Global Hotkeys (F1 .. F9) ---

    private void RegisterAllHotkeys()
    {
        for (int i = 1; i <= 9; i++)
            NativeMethods.RegisterHotKey(Handle, i, 0, (uint)(Keys.F1 + (i - 1)));
    }

    private void UnregisterAllHotkeys()
    {
        for (int i = 1; i <= 9; i++)
            NativeMethods.UnregisterHotKey(Handle, i);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case 1: _rowCoinMode.Toggle(); break;
                case 2: _rowXpMult.Toggle(); break;
                case 3: _rowPlayerAlc.Toggle(); break;
                case 4: _rowOppAlc.Toggle(); break;
                case 5: _rowInfSkill.Toggle(); break;
                case 6: _rowNoRestrict.Toggle(); break;
                case 7: _rowInfLp.Toggle(); break;
                case 8: _rowSpeed.Toggle(); break;
                case 9: _rowGlassXRay.Toggle(); break;
            }
        }
        base.WndProc(ref m);
    }

    private void SetStatus(Color dotColor, string text)
    {
        if (_statusDot.BackColor != dotColor)
        {
            _statusDot.BackColor = dotColor;
            _statusDot.Invalidate();
        }
        if (_lblStatus.Text != text) _lblStatus.Text = text;
    }

    private void Log(string msg) => _lblLog.Text = $"[{DateTime.Now:HH:mm:ss}] {msg}";

    private void PlayFeedback(bool enabled)
    {
        if (!_chkSound.Checked) return;
        try { (enabled ? SystemSounds.Asterisk : SystemSounds.Beep).Play(); } catch { }
    }

    // --- UI Builders ---

    private static Panel CreateCard(int x, int y, int w, int h)
    {
        var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = BgCard };
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    private static Label CreateSectionHeader(string text, int x, int y) => new()
    {
        Text = text,
        Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
        ForeColor = TextSecondary,
        Location = new Point(x, y),
        AutoSize = true
    };

    private static Label CreateFieldLabel(string text, int x, int y, int w) => new()
    {
        Text = text,
        ForeColor = TextSecondary,
        Location = new Point(x, y),
        Size = new Size(w, 22)
    };

    private static Label CreateValueLabel(string text, int x, int y, int w, Color color) => new()
    {
        Text = text,
        Font = new Font("Consolas", 10.0f, FontStyle.Bold),
        ForeColor = color,
        Location = new Point(x, y),
        Size = new Size(w, 22)
    };

    private static NumericUpDown CreateNumeric(int min, int max, int val, int x, int y, int w) => new()
    {
        Minimum = min,
        Maximum = max,
        Value = Math.Clamp(val, min, max),
        Location = new Point(x, y),
        Size = new Size(w, 24),
        BackColor = BgControl,
        ForeColor = TextPrimary,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static ComboBox CreateComboBox(string[] items, int w)
    {
        var cb = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Size = new Size(w, 25),
            BackColor = BgControl,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        cb.Items.AddRange(items);
        return cb;
    }

    private static Panel CreateInlineUnit(NumericUpDown num, out Label unitLabel)
    {
        var p = new Panel { Size = new Size(num.Width + 28, 26), BackColor = Color.Transparent };
        num.Location = new Point(0, 1);
        p.Controls.Add(num);
        unitLabel = new Label
        {
            Text = "x",
            ForeColor = TextSecondary,
            Location = new Point(num.Width + 5, 4),
            AutoSize = true
        };
        p.Controls.Add(unitLabel);
        return p;
    }

    private static TextBox CreateSearchBox(string placeholder, int x, int y, int w) => new()
    {
        PlaceholderText = placeholder,
        Location = new Point(x, y),
        Size = new Size(w, 26),
        BackColor = BgControl,
        ForeColor = TextPrimary,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static Button CreateActionButton(string text, int x, int y, int w, int h, Color bg, Color? fg = null)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = bg,
            ForeColor = fg ?? TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Padding = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold)
        };
        btn.FlatAppearance.BorderColor = BorderSubtle;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    private static Panel CreateMiniBar(int x, int y, int w, int h, Func<float> ratioGetter, Color fillColor)
    {
        var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = BgControl };
        p.Paint += (_, e) =>
        {
            float r = ratioGetter();
            int fw = (int)(p.Width * r);
            if (fw > 0)
            {
                using var br = new SolidBrush(fillColor);
                e.Graphics.FillRectangle(br, 0, 0, fw, p.Height);
            }
        };
        return p;
    }

    private sealed class ToggleRow : Panel
    {
        private bool _checked;
        private readonly Label _lblTitle;
        private readonly Panel _pill;
        public event EventHandler? CheckedChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title
        {
            get => _lblTitle.Text;
            set => _lblTitle.Text = value;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                _lblTitle.ForeColor = _checked ? Color.White : TextPrimary;
                _pill.Invalidate();
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Toggle() => Checked = !Checked;

        public ToggleRow(string hotkey, string title, int width, Control? extraControl = null)
        {
            Size = new Size(width, 35);
            BackColor = Color.FromArgb(33, 38, 56);
            Cursor = Cursors.Hand;

            var badge = new Label
            {
                Text = hotkey,
                Font = new Font("Consolas", 8.5f, FontStyle.Bold),
                ForeColor = AccentAmber,
                BackColor = Color.FromArgb(46, 52, 76),
                Location = new Point(8, 6),
                Size = new Size(36, 23),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(badge);

            int rightReserved = 66 + (extraControl != null ? extraControl.Width + 10 : 0);
            _lblTitle = new Label
            {
                Text = title,
                ForeColor = TextPrimary,
                Location = new Point(50, 7),
                Size = new Size(Math.Max(120, width - 56 - rightReserved), 22),
                AutoEllipsis = true
            };
            Controls.Add(_lblTitle);

            if (extraControl != null)
            {
                extraControl.Location = new Point(width - 60 - extraControl.Width - 6, (Height - extraControl.Height) / 2);
                Controls.Add(extraControl);
            }

            _pill = new Panel
            {
                Location = new Point(width - 56, 6),
                Size = new Size(46, 23),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            _pill.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int pw = _pill.Width - 1;
                int ph = _pill.Height - 1;
                int radius = Math.Max(4, ph / 2);
                using var bg = new SolidBrush(_checked ? AccentGreen : Color.FromArgb(62, 70, 96));
                using var path = RoundedRect(new Rectangle(0, 0, pw, ph), radius);
                e.Graphics.FillPath(bg, path);

                int margin = Math.Max(2, ph / 7);
                int knob = Math.Max(8, ph - margin * 2);
                int knobX = _checked ? (pw - knob - margin) : margin;
                using var knobBrush = new SolidBrush(Color.White);
                e.Graphics.FillEllipse(knobBrush, knobX, margin, knob, knob);
            };
            _pill.Click += (_, _) => Toggle();
            Controls.Add(_pill);

            Click += (_, _) => Toggle();
            badge.Click += (_, _) => Toggle();
            _lblTitle.Click += (_, _) => Toggle();
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
