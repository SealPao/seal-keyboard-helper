using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Media;

namespace SealKeyboardHelper;

public sealed class MainForm : Form
{
    private readonly DiagnosticSettings _settings = new();
    private readonly DiagnosticEngine _engine;
    private readonly KeyboardHook _hook = new();
    private readonly RawInputMonitor _rawInput = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 500 };
    private readonly NotifyIcon _notifyIcon = new();
    private List<string> _keyboardDevices;

    private readonly Label _statusValue = new();
    private readonly Label _startValue = new();
    private readonly Label _durationValue = new();
    private readonly Label _lastInputValue = new();
    private readonly Label _deviceCountValue = new();
    private readonly Label _heldCountValue = new();
    private readonly Label _suspectedCountValue = new();
    private readonly Label _criticalCountValue = new();
    private readonly Label _banner = new();
    private readonly DataGridView _heldGrid = new();
    private readonly DataGridView _anomalyGrid = new();
    private readonly ListBox _eventStream = new();
    private readonly TextBox _notesBox = new();
    private readonly Button _pauseButton = new();
    private DateTime _lastNotificationCheck = DateTime.MinValue;
    private DateTime _lastNotificationShown = DateTime.MinValue;
    private bool _allowExit;
    private bool _rawInputActive;

    private Icon _normalIcon = null!;
    private Icon _warningIcon = null!;
    private Icon _criticalIcon = null!;
    private Icon _pausedIcon = null!;

    public MainForm()
    {
        Text = "小包幫你查鍵盤 Seal Keyboard Helper";
        MinimumSize = new Size(1180, 760);
        Size = new Size(1280, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft JhengHei UI", 10.5f, FontStyle.Regular);

        _engine = new DiagnosticEngine(_settings);
        _keyboardDevices = DeviceInventory.GetKeyboardDeviceNames().ToList();

        BuildIcons();
        BuildTray();
        BuildUi();

        _hook.KeyStroke += (_, args) =>
        {
            if (!_rawInputActive)
            {
                _engine.Process(args);
            }
        };
        _uiTimer.Tick += (_, _) => RefreshUi();

        Shown += (_, _) =>
        {
            RegisterRawInput();
            _hook.Start();
            _uiTimer.Start();
            RefreshUi();
        };
        FormClosing += OnFormClosing;
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
                MinimizeToTray();
            }
        };
    }

    private void BuildUi()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(18),
            BackColor = Theme.Background
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 142));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        Controls.Add(root);

        Panel header = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
        Label title = new()
        {
            Text = "小包幫你查鍵盤 Seal Keyboard Helper",
            Dock = DockStyle.Top,
            Height = 34,
            Font = new Font(Font.FontFamily, 18f, FontStyle.Bold),
            ForeColor = Theme.Text
        };
        _banner.Text = "小包幫你查鍵盤 Seal Keyboard Helper 僅記錄按鍵事件代碼，用於鍵盤卡鍵與輸入異常診斷；不記錄完整輸入文字、不讀取剪貼簿、不上傳資料。";
        _banner.Dock = DockStyle.Fill;
        _banner.ForeColor = Theme.MutedText;
        _banner.Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
        header.Controls.Add(_banner);
        header.Controls.Add(title);
        root.Controls.Add(header, 0, 0);

        root.Controls.Add(BuildStatusArea(), 0, 1);
        root.Controls.Add(BuildSection("目前按住中的按鍵", _heldGrid), 0, 2);
        root.Controls.Add(BuildSection("異常事件", _anomalyGrid), 0, 3);
        root.Controls.Add(BuildBottomArea(), 0, 4);

        ConfigureHeldGrid();
        ConfigureAnomalyGrid();
    }

    private Control BuildStatusArea()
    {
        TableLayoutPanel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel,
            Padding = new Padding(14),
            ColumnCount = 8,
            RowCount = 3
        };
        for (int i = 0; i < 8; i++) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5f));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        Label sectionTitle = SectionLabel("即時狀態");
        panel.Controls.Add(sectionTitle, 0, 0);
        panel.SetColumnSpan(sectionTitle, 4);

        FlowLayoutPanel actions = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        Button export = ActionButton("匯出報告");
        export.Click += (_, _) => ExportReport();
        Button clear = ActionButton("清除目前紀錄");
        clear.Click += (_, _) => { _engine.Clear(); RefreshUi(); };
        _pauseButton.Text = "暫停監控";
        StyleButton(_pauseButton);
        _pauseButton.Click += (_, _) => TogglePause();
        Button settings = ActionButton("設定");
        settings.Click += (_, _) => OpenSettings();
        Button sources = ActionButton("輸入來源");
        sources.Click += (_, _) => OpenInputSources();
        actions.Controls.Add(export);
        actions.Controls.Add(settings);
        actions.Controls.Add(sources);
        actions.Controls.Add(clear);
        actions.Controls.Add(_pauseButton);
        panel.Controls.Add(actions, 4, 0);
        panel.SetColumnSpan(actions, 4);

        AddMetric(panel, "目前監控狀態", _statusValue, 0, 1);
        AddMetric(panel, "監控開始時間", _startValue, 1, 1);
        AddMetric(panel, "已監控多久", _durationValue, 2, 1);
        AddMetric(panel, "最近輸入時間", _lastInputValue, 3, 1);
        AddMetric(panel, "已偵測鍵盤數量", _deviceCountValue, 4, 1);
        AddMetric(panel, "目前按住數量", _heldCountValue, 5, 1);
        AddMetric(panel, "疑似卡鍵數量", _suspectedCountValue, 6, 1);
        AddMetric(panel, "高風險卡鍵數量", _criticalCountValue, 7, 1);

        return panel;
    }

    private Control BuildSection(string title, Control content)
    {
        Panel panel = new() { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(0, 10, 0, 0) };
        Label label = SectionLabel(title);
        label.Dock = DockStyle.Top;
        label.Height = 30;
        content.Dock = DockStyle.Fill;
        panel.Controls.Add(content);
        panel.Controls.Add(label);
        return panel;
    }

    private Control BuildBottomArea()
    {
        TableLayoutPanel panel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Padding = new Padding(0, 10, 0, 0),
            ColumnCount = 2
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));

        Panel streamPanel = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
        Label streamTitle = SectionLabel("最近事件流");
        streamTitle.Dock = DockStyle.Top;
        streamTitle.Height = 30;
        _eventStream.Dock = DockStyle.Fill;
        _eventStream.BackColor = Theme.Panel;
        _eventStream.ForeColor = Theme.Text;
        _eventStream.BorderStyle = BorderStyle.None;
        _eventStream.Font = new Font("Consolas", 11f, FontStyle.Regular);
        streamPanel.Controls.Add(_eventStream);
        streamPanel.Controls.Add(streamTitle);

        Panel notesPanel = new() { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 0, 0), BackColor = Theme.Background };
        Label notesTitle = SectionLabel("工程師備註");
        notesTitle.Dock = DockStyle.Top;
        notesTitle.Height = 30;
        _notesBox.Dock = DockStyle.Fill;
        _notesBox.Multiline = true;
        _notesBox.BackColor = Theme.Panel;
        _notesBox.ForeColor = Theme.Text;
        _notesBox.BorderStyle = BorderStyle.FixedSingle;
        _notesBox.ScrollBars = ScrollBars.Vertical;
        notesPanel.Controls.Add(_notesBox);
        notesPanel.Controls.Add(notesTitle);

        panel.Controls.Add(streamPanel, 0, 0);
        panel.Controls.Add(notesPanel, 1, 0);
        return panel;
    }

    private void ConfigureHeldGrid()
    {
        ConfigureGrid(_heldGrid);
        _heldGrid.Columns.Add("key", "按鍵名稱");
        _heldGrid.Columns.Add("keyCode", "Key Code");
        _heldGrid.Columns.Add("scanCode", "Scan Code");
        _heldGrid.Columns.Add("pressedAt", "按下時間");
        _heldGrid.Columns.Add("duration", "已持續秒數");
        _heldGrid.Columns.Add("status", "狀態");
        _heldGrid.Columns.Add("device", "來源裝置");
    }

    private void ConfigureAnomalyGrid()
    {
        ConfigureGrid(_anomalyGrid);
        _anomalyGrid.Columns.Add("time", "時間");
        _anomalyGrid.Columns.Add("type", "事件類型");
        _anomalyGrid.Columns.Add("key", "按鍵");
        _anomalyGrid.Columns.Add("duration", "持續時間");
        _anomalyGrid.Columns.Add("severity", "嚴重程度");
        _anomalyGrid.Columns.Add("notes", "說明");
    }

    private static void ConfigureGrid(DataGridView grid)
    {
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = Theme.Panel;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Header;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft JhengHei UI", 10f, FontStyle.Bold);
        grid.DefaultCellStyle.BackColor = Theme.Panel;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(37, 99, 235);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.EnableHeadersVisualStyles = false;
        grid.GridColor = Theme.GridLine;
        grid.ReadOnly = true;
        grid.RowHeadersVisible = false;
        grid.RowTemplate.Height = 30;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    }

    private void RefreshUi()
    {
        _engine.EvaluateHeldKeys();
        IReadOnlyList<HeldKeyInfo> held = _engine.HeldKeysSnapshot();
        IReadOnlyList<KeyboardEvent> anomalies = _engine.AnomaliesSnapshot();
        IReadOnlyList<KeyboardEvent> events = _engine.EventsSnapshot();
        OverallStatus status = _engine.GetOverallStatus();
        _keyboardDevices = DeviceInventory.GetKeyboardDeviceNames().ToList();

        _statusValue.Text = StatusText(status);
        _statusValue.ForeColor = StatusColor(status);
        _startValue.Text = _engine.Session.StartTime.ToString("HH:mm:ss");
        _durationValue.Text = (DateTime.Now - _engine.Session.StartTime).ToString(@"hh\:mm\:ss");
        _lastInputValue.Text = _engine.LastInputAt?.ToString("HH:mm:ss") ?? "-";
        _deviceCountValue.Text = _keyboardDevices.Count == 0 ? "無法取得" : _keyboardDevices.Count.ToString();
        _heldCountValue.Text = held.Count.ToString();
        _suspectedCountValue.Text = held.Count(k => CurrentHeldStatus(k) == HeldKeyStatus.StuckSuspected).ToString();
        _criticalCountValue.Text = held.Count(k => CurrentHeldStatus(k) == HeldKeyStatus.CriticalStuck).ToString();
        _pauseButton.Text = _engine.IsPaused ? "繼續監控" : "暫停監控";

        RefreshHeldGrid(held);
        RefreshAnomalyGrid(anomalies);
        RefreshStream(events);
        NotifyNewAnomalies();
        RefreshTray(status);
    }

    private void NotifyNewAnomalies()
    {
        IReadOnlyList<KeyboardEvent> newAnomalies = _engine.NewAnomaliesSince(_lastNotificationCheck)
            .Where(e => e.Severity is Severity.warning or Severity.critical)
            .OrderBy(e => e.Timestamp)
            .ToList();
        _lastNotificationCheck = DateTime.Now;
        if (newAnomalies.Count == 0) return;

        KeyboardEvent latest = newAnomalies.Last();
        if ((DateTime.Now - _lastNotificationShown).TotalSeconds < 3) return;
        _lastNotificationShown = DateTime.Now;

        if (_settings.EnableSoundAlert)
        {
            SystemSounds.Exclamation.Play();
        }

        if (_settings.EnableDesktopNotification)
        {
            ToolTipIcon icon = latest.Severity == Severity.critical ? ToolTipIcon.Error : ToolTipIcon.Warning;
            _notifyIcon.BalloonTipTitle = latest.Severity == Severity.critical ? "高風險鍵盤異常" : "偵測到鍵盤異常";
            _notifyIcon.BalloonTipText = $"{latest.Timestamp:HH:mm:ss} {latest.EventType} - {latest.KeyName} (Key Code {latest.KeyCode})";
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(5000);
        }
    }

    private void RefreshHeldGrid(IReadOnlyList<HeldKeyInfo> held)
    {
        _heldGrid.Rows.Clear();
        foreach (HeldKeyInfo key in held.OrderByDescending(k => k.PressedAt))
        {
            HeldKeyStatus status = CurrentHeldStatus(key);
            int row = _heldGrid.Rows.Add(key.KeyName, key.KeyCode, _settings.ShowScanCode ? key.ScanCode : "-", key.PressedAt.ToString("HH:mm:ss.fff"), key.Duration.TotalSeconds.ToString("0.0"), HeldStatusText(status), _settings.ShowDeviceSource ? key.DeviceName : "-");
            _heldGrid.Rows[row].DefaultCellStyle.BackColor = status switch
            {
                HeldKeyStatus.CriticalStuck => Theme.CriticalBack,
                HeldKeyStatus.StuckSuspected => Theme.WarningBack,
                HeldKeyStatus.LongPress => Theme.InfoBack,
                _ => Theme.Panel
            };
        }
    }

    private void RefreshAnomalyGrid(IReadOnlyList<KeyboardEvent> anomalies)
    {
        _anomalyGrid.Rows.Clear();
        foreach (KeyboardEvent item in anomalies.OrderByDescending(e => e.Timestamp).Take(250))
        {
            string duration = item.DurationMs.HasValue ? $"{item.DurationMs.Value / 1000.0:0.0}s" : "-";
            int row = _anomalyGrid.Rows.Add(item.Timestamp.ToString("HH:mm:ss.fff"), item.EventType, item.KeyName, duration, item.Severity, item.Notes);
            _anomalyGrid.Rows[row].DefaultCellStyle.BackColor = item.Severity switch
            {
                Severity.critical => Theme.CriticalBack,
                Severity.warning => Theme.WarningBack,
                _ => Theme.Panel
            };
        }
    }

    private void RefreshStream(IReadOnlyList<KeyboardEvent> events)
    {
        _eventStream.BeginUpdate();
        _eventStream.Items.Clear();
        foreach (KeyboardEvent item in events.OrderByDescending(e => e.Timestamp).Take(120).Reverse())
        {
            string duration = item.DurationMs.HasValue ? $" {item.DurationMs.Value / 1000.0:0.0}s" : "";
            _eventStream.Items.Add($"{item.Timestamp:HH:mm:ss} {item.KeyName} {item.EventType}{duration}");
        }
        _eventStream.EndUpdate();
        if (_eventStream.Items.Count > 0) _eventStream.TopIndex = Math.Max(0, _eventStream.Items.Count - 1);
    }

    private HeldKeyStatus CurrentHeldStatus(HeldKeyInfo key)
    {
        double seconds = key.Duration.TotalSeconds;
        if (seconds >= _settings.CriticalStuckSeconds) return HeldKeyStatus.CriticalStuck;
        if (seconds >= _settings.SuspectedStuckSeconds) return HeldKeyStatus.StuckSuspected;
        if (seconds >= _settings.LongPressSeconds) return HeldKeyStatus.LongPress;
        return HeldKeyStatus.NormalHeld;
    }

    private void TogglePause()
    {
        _engine.SetPaused(!_engine.IsPaused);
        RefreshUi();
    }

    private void OpenSettings()
    {
        using SettingsForm form = new(_settings);
        form.ShowDialog(this);
        RegisterRawInput();
        RefreshUi();
    }

    private void OpenInputSources()
    {
        using InputSourcesForm form = new();
        form.ShowDialog(this);
        RefreshUi();
    }

    private void RegisterRawInput()
    {
        _rawInputActive = _settings.EnableRawInput && _rawInput.Register(Handle, _settings.EnableMouseDiagnostics);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == RawInputMonitor.WM_INPUT && _rawInputActive)
        {
            RawInputResult? result = _rawInput.TryParseMessage(m.LParam);
            if (result?.Key is not null)
            {
                _engine.Process(result.Key);
            }
            else if (result?.Mouse is not null)
            {
                _engine.ProcessMouse(result.Mouse);
            }
        }

        base.WndProc(ref m);
    }

    private void ExportReport()
    {
        using SaveFileDialog dialog = new()
        {
            Title = "匯出鍵盤診斷報告",
            Filter = "HTML report (*.html)|*.html|JSON report (*.json)|*.json|CSV report (*.csv)|*.csv",
            FileName = $"SealKeyboardHelper-{DateTime.Now:yyyyMMdd-HHmmss}.html"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        IReadOnlyList<KeyboardEvent> events = _engine.EventsSnapshot();
        string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
        string notes = _notesBox.Text.Trim();
        if (ext == ".csv") ReportExporter.ExportCsv(dialog.FileName, _engine.Session, events, notes);
        else if (ext == ".json") ReportExporter.ExportJson(dialog.FileName, _engine.Session, events, notes);
        else ReportExporter.ExportHtml(dialog.FileName, _engine.Session, events, notes);

        MessageBox.Show(this, "報告已匯出完成。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void BuildTray()
    {
        ContextMenuStrip menu = new();
        menu.Items.Add("開啟主視窗", null, (_, _) => ShowMainWindow());
        menu.Items.Add("暫停監控", null, (_, _) => { _engine.SetPaused(true); RefreshUi(); });
        menu.Items.Add("繼續監控", null, (_, _) => { _engine.SetPaused(false); RefreshUi(); });
        menu.Items.Add("清除目前紀錄", null, (_, _) => { _engine.Clear(); RefreshUi(); });
        menu.Items.Add("匯出報告", null, (_, _) => ExportReport());
        menu.Items.Add("輸入來源", null, (_, _) => OpenInputSources());
        menu.Items.Add("設定", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("結束程式", null, (_, _) => ExitApplication());

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.Visible = true;
        _notifyIcon.Icon = _normalIcon;
        _notifyIcon.Text = "監控中";
        _notifyIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    private void ShowMainWindow()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void MinimizeToTray()
    {
        Hide();
        ShowInTaskbar = false;
        _notifyIcon.Visible = true;
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
    }

    private void RefreshTray(OverallStatus status)
    {
        _notifyIcon.Icon = status switch
        {
            OverallStatus.Paused => _pausedIcon,
            OverallStatus.CriticalInputAnomaly => _criticalIcon,
            OverallStatus.SuspectedStuckKey => _warningIcon,
            _ => _normalIcon
        };
        _notifyIcon.Text = status switch
        {
            OverallStatus.Paused => "已暫停",
            OverallStatus.CriticalInputAnomaly => "高風險卡鍵",
            OverallStatus.SuspectedStuckKey => "偵測到疑似卡鍵",
            _ => "監控中"
        };
    }

    private void BuildIcons()
    {
        _normalIcon = CreateStatusIcon(Color.FromArgb(34, 197, 94), "");
        _warningIcon = CreateStatusIcon(Color.FromArgb(245, 158, 11), "!");
        _criticalIcon = CreateStatusIcon(Color.FromArgb(239, 68, 68), "!");
        _pausedIcon = CreateStatusIcon(Color.FromArgb(107, 114, 128), "");
        Icon = _normalIcon;
    }

    private static Icon CreateStatusIcon(Color color, string mark)
    {
        Bitmap bitmap = new(32, 32);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using SolidBrush brush = new(color);
        g.FillEllipse(brush, 3, 3, 26, 26);
        using Pen pen = new(Color.White, 2);
        g.DrawEllipse(pen, 3, 3, 26, 26);
        if (!string.IsNullOrWhiteSpace(mark))
        {
            using Font font = new("Segoe UI", 18, FontStyle.Bold);
            TextRenderer.DrawText(g, mark, font, new Rectangle(0, 1, 32, 28), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        Icon icon = Icon.FromHandle(bitmap.GetHicon());
        return icon;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            MinimizeToTray();
            return;
        }

        _uiTimer.Stop();
        _hook.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _engine.Clear();
        _normalIcon.Dispose();
        _warningIcon.Dispose();
        _criticalIcon.Dispose();
        _pausedIcon.Dispose();
    }

    private static Button ActionButton(string text)
    {
        Button button = new() { Text = text };
        StyleButton(button);
        return button;
    }

    private static void StyleButton(Button button)
    {
        button.AutoSize = true;
        button.Height = 32;
        button.Margin = new Padding(6, 0, 0, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Theme.GridLine;
        button.BackColor = Theme.Header;
        button.ForeColor = Theme.Text;
        button.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
    }

    private static Label SectionLabel(string text) => new()
    {
        Text = text,
        ForeColor = Theme.Text,
        Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold)
    };

    private static void AddMetric(TableLayoutPanel panel, string label, Label value, int column, int row)
    {
        Panel metric = new() { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 6, 0), BackColor = Theme.Panel };
        Label labelControl = new()
        {
            Text = label,
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = Theme.MutedText,
            Font = new Font("Microsoft JhengHei UI", 9f, FontStyle.Regular)
        };
        value.Dock = DockStyle.Fill;
        value.ForeColor = Theme.Text;
        value.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
        metric.Controls.Add(value);
        metric.Controls.Add(labelControl);
        panel.Controls.Add(metric, column, row);
        panel.SetRowSpan(metric, 2);
    }

    private static string StatusText(OverallStatus status) => status switch
    {
        OverallStatus.Paused => "已暫停",
        OverallStatus.SuspectedStuckKey => "疑似卡鍵",
        OverallStatus.CriticalInputAnomaly => "高風險輸入異常",
        _ => "正常"
    };

    private static Color StatusColor(OverallStatus status) => status switch
    {
        OverallStatus.Paused => Theme.MutedText,
        OverallStatus.SuspectedStuckKey => Theme.Warning,
        OverallStatus.CriticalInputAnomaly => Theme.Critical,
        _ => Theme.Normal
    };

    private static string HeldStatusText(HeldKeyStatus status) => status switch
    {
        HeldKeyStatus.LongPress => "長按",
        HeldKeyStatus.StuckSuspected => "疑似卡鍵",
        HeldKeyStatus.CriticalStuck => "高風險卡鍵",
        _ => "正常按住"
    };
}

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(15, 23, 42);
    public static readonly Color Panel = Color.FromArgb(17, 24, 39);
    public static readonly Color Header = Color.FromArgb(31, 41, 55);
    public static readonly Color GridLine = Color.FromArgb(55, 65, 81);
    public static readonly Color Text = Color.FromArgb(243, 244, 246);
    public static readonly Color MutedText = Color.FromArgb(156, 163, 175);
    public static readonly Color Normal = Color.FromArgb(74, 222, 128);
    public static readonly Color Warning = Color.FromArgb(251, 191, 36);
    public static readonly Color Critical = Color.FromArgb(248, 113, 113);
    public static readonly Color InfoBack = Color.FromArgb(30, 58, 95);
    public static readonly Color WarningBack = Color.FromArgb(92, 65, 19);
    public static readonly Color CriticalBack = Color.FromArgb(88, 28, 28);
}

