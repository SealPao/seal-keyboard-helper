namespace SealKeyboardHelper;

public sealed class InputSourcesForm : Form
{
    private readonly DataGridView _grid = new();
    private readonly Label _summary = new();

    public InputSourcesForm()
    {
        Text = "輸入來源";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(900, 520);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft JhengHei UI", 10.5f);

        BuildUi();
        LoadDevices();
    }

    private void BuildUi()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1,
            Padding = new Padding(18),
            BackColor = Theme.Background
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        Controls.Add(root);

        Label note = new()
        {
            Dock = DockStyle.Fill,
            ForeColor = Theme.MutedText,
            Text = "列出 Windows Raw Input 目前回報的鍵盤、滑鼠與 HID 輸入來源。若有收起來但未關閉的藍牙鍵盤、無線接收器、KVM 或 USB Hub，可能會在此出現。"
        };
        root.Controls.Add(note, 0, 0);

        _summary.Dock = DockStyle.Fill;
        _summary.ForeColor = Theme.Text;
        _summary.Font = new Font("Microsoft JhengHei UI", 10.5f, FontStyle.Bold);
        root.Controls.Add(_summary, 0, 1);

        ConfigureGrid();
        root.Controls.Add(_grid, 0, 2);

        FlowLayoutPanel actions = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        Button close = Button("關閉");
        close.Click += (_, _) => Close();
        Button refresh = Button("重新整理");
        refresh.Click += (_, _) => LoadDevices();
        actions.Controls.Add(close);
        actions.Controls.Add(refresh);
        root.Controls.Add(actions, 0, 3);
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BackgroundColor = Theme.Panel;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Header;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft JhengHei UI", 10f, FontStyle.Bold);
        _grid.DefaultCellStyle.BackColor = Theme.Panel;
        _grid.DefaultCellStyle.ForeColor = Theme.Text;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(37, 99, 235);
        _grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _grid.EnableHeadersVisualStyles = false;
        _grid.GridColor = Theme.GridLine;
        _grid.ReadOnly = true;
        _grid.RowHeadersVisible = false;
        _grid.RowTemplate.Height = 32;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.Columns.Add("type", "類型");
        _grid.Columns.Add("label", "標籤");
        _grid.Columns.Add("interpretation", "判讀");
        _grid.Columns.Add("vendor", "廠牌");
        _grid.Columns.Add("vidpid", "VID / PID");
        _grid.Columns.Add("productHint", "產品提示");
        _grid.Columns.Add("deviceId", "Device ID");
        _grid.Columns.Add("deviceName", "裝置名稱 / HID Path");
    }

    private void LoadDevices()
    {
        _grid.Rows.Clear();
        IReadOnlyList<InputDeviceSummary> devices = DeviceInventory.GetInputDevices();
        int keyboards = devices.Count(d => d.Type == "Keyboard");
        int mice = devices.Count(d => d.Type == "Mouse");
        int hids = devices.Count(d => d.Type == "HID");
        _summary.Text = $"目前輸入來源：鍵盤 {keyboards}、滑鼠 {mice}、HID/其他 {hids}。來源總數不等於鍵盤數量；多個 HID 介面通常是正常現象。";

        foreach (InputDeviceSummary device in devices)
        {
            string vidPid = string.IsNullOrWhiteSpace(device.VendorId) ? "" : $"{device.VendorId} / {device.ProductId}";
            int row = _grid.Rows.Add(device.Type, device.Label, Interpret(device), device.VendorName, vidPid, device.ProductHint, device.DeviceId, device.DeviceName);
            if (device.Type == "Keyboard")
            {
                _grid.Rows[row].DefaultCellStyle.BackColor = Theme.InfoBack;
            }
        }
    }

    private static string Interpret(InputDeviceSummary device)
    {
        if (device.Type == "Keyboard") return "可送出鍵盤事件，若有多把鍵盤請留意";
        if (device.Type == "Mouse") return "滑鼠/觸控板來源，僅診斷滾輪與按鍵事件";
        if (device.VendorName.Contains("Logitech", StringComparison.OrdinalIgnoreCase)) return "羅技接收器或 HID 介面；精確 MX 型號可能不會由 Windows 回報";
        if (device.Type == "HID") return "可能是多媒體鍵、接收器子介面或其他 HID 控制介面";
        return "其他輸入介面";
    }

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
