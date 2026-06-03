namespace SealKeyboardHelper;

public sealed class SettingsForm : Form
{
    private readonly DiagnosticSettings _settings;
    private readonly NumericUpDown _longPress = Numeric(1, 120);
    private readonly NumericUpDown _suspected = Numeric(2, 300);
    private readonly NumericUpDown _critical = Numeric(3, 600);
    private readonly NumericUpDown _chatter = Numeric(2, 100);
    private readonly NumericUpDown _sameKeyBurst = Numeric(4, 100);
    private readonly NumericUpDown _burst = Numeric(5, 200);
    private readonly NumericUpDown _burstDistinct = Numeric(3, 50);
    private readonly NumericUpDown _retention = Numeric(100, 50000);
    private readonly CheckBox _showScan = Check("顯示 scan code");
    private readonly CheckBox _rawInput = Check("啟用 Raw Input 來源識別");
    private readonly CheckBox _mouseDiagnostics = Check("啟用滑鼠視窗縮放診斷");
    private readonly CheckBox _showDevice = Check("顯示來源裝置");
    private readonly CheckBox _sound = Check("啟用聲音提醒");
    private readonly CheckBox _notify = Check("啟用桌面通知");
    private readonly CheckBox _startup = Check("開機啟動（預設關閉）");

    public SettingsForm(DiagnosticSettings settings)
    {
        _settings = settings;
        Text = "設定";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(580, 650);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft JhengHei UI", 10.5f);

        BuildUi();
        LoadValues();
    }

    private void BuildUi()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            RowCount = 16,
            ColumnCount = 2,
            BackColor = Theme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        Controls.Add(root);

        AddNumeric(root, "長按秒數", _longPress, 0);
        AddNumeric(root, "疑似卡鍵秒數", _suspected, 1);
        AddNumeric(root, "高風險卡鍵秒數", _critical, 2);
        AddNumeric(root, "chatter 偵測門檻（每秒）", _chatter, 3);
        AddNumeric(root, "同一按鍵重複門檻（每秒）", _sameKeyBurst, 4);
        AddNumeric(root, "多鍵事件量門檻（每秒）", _burst, 5);
        AddNumeric(root, "多鍵不同按鍵門檻", _burstDistinct, 6);
        AddNumeric(root, "事件保留數量", _retention, 7);
        AddCheck(root, _showScan, 8);
        AddCheck(root, _rawInput, 9);
        AddCheck(root, _mouseDiagnostics, 10);
        AddCheck(root, _showDevice, 11);
        AddCheck(root, _sound, 12);
        AddCheck(root, _notify, 13);
        AddCheck(root, _startup, 14);

        FlowLayoutPanel actions = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        Button ok = Button("儲存");
        ok.Click += (_, _) => SaveAndClose();
        Button cancel = Button("取消");
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);
        root.Controls.Add(actions, 0, 15);
        root.SetColumnSpan(actions, 2);
    }

    private void LoadValues()
    {
        _longPress.Value = _settings.LongPressSeconds;
        _suspected.Value = _settings.SuspectedStuckSeconds;
        _critical.Value = _settings.CriticalStuckSeconds;
        _chatter.Value = _settings.ChatterThresholdPerSecond;
        _sameKeyBurst.Value = _settings.SameKeyBurstThresholdPerSecond;
        _burst.Value = _settings.InputBurstThresholdPerSecond;
        _burstDistinct.Value = _settings.InputBurstDistinctKeyThreshold;
        _retention.Value = _settings.EventRetentionCount;
        _showScan.Checked = _settings.ShowScanCode;
        _rawInput.Checked = _settings.EnableRawInput;
        _mouseDiagnostics.Checked = _settings.EnableMouseDiagnostics;
        _showDevice.Checked = _settings.ShowDeviceSource;
        _sound.Checked = _settings.EnableSoundAlert;
        _notify.Checked = _settings.EnableDesktopNotification;
        _startup.Checked = _settings.StartWithWindows;
    }

    private void SaveAndClose()
    {
        _settings.LongPressSeconds = (int)_longPress.Value;
        _settings.SuspectedStuckSeconds = Math.Max((int)_suspected.Value, _settings.LongPressSeconds + 1);
        _settings.CriticalStuckSeconds = Math.Max((int)_critical.Value, _settings.SuspectedStuckSeconds + 1);
        _settings.ChatterThresholdPerSecond = (int)_chatter.Value;
        _settings.SameKeyBurstThresholdPerSecond = (int)_sameKeyBurst.Value;
        _settings.InputBurstThresholdPerSecond = (int)_burst.Value;
        _settings.InputBurstDistinctKeyThreshold = (int)_burstDistinct.Value;
        _settings.EventRetentionCount = (int)_retention.Value;
        _settings.ShowScanCode = _showScan.Checked;
        _settings.EnableRawInput = _rawInput.Checked;
        _settings.EnableMouseDiagnostics = _mouseDiagnostics.Checked;
        _settings.ShowDeviceSource = _showDevice.Checked;
        _settings.EnableSoundAlert = _sound.Checked;
        _settings.EnableDesktopNotification = _notify.Checked;
        _settings.StartWithWindows = _startup.Checked;

        if (_settings.StartWithWindows)
        {
            MessageBox.Show(this, "基於隱私要求，本版本不會自動寫入開機啟動。此選項僅保留於設定介面，預設維持關閉。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            _settings.StartWithWindows = false;
        }

        DialogResult = DialogResult.OK;
    }

    private static void AddNumeric(TableLayoutPanel root, string text, NumericUpDown control, int row)
    {
        Label label = new() { Text = text, Dock = DockStyle.Fill, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft };
        control.Dock = DockStyle.Fill;
        control.BackColor = Theme.Panel;
        control.ForeColor = Theme.Text;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.Controls.Add(label, 0, row);
        root.Controls.Add(control, 1, row);
    }

    private static void AddCheck(TableLayoutPanel root, CheckBox checkBox, int row)
    {
        checkBox.Dock = DockStyle.Fill;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.Controls.Add(checkBox, 0, row);
        root.SetColumnSpan(checkBox, 2);
    }

    private static NumericUpDown Numeric(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static CheckBox Check(string text) => new()
    {
        Text = text,
        ForeColor = Theme.Text,
        AutoSize = false
    };

    private static Button Button(string text)
    {
        Button button = new()
        {
            Text = text,
            AutoSize = true,
            Height = 34,
            Margin = new Padding(8, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Header,
            ForeColor = Theme.Text
        };
        button.FlatAppearance.BorderColor = Theme.GridLine;
        return button;
    }
}
