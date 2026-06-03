using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SealKeyboardHelper;

public static class ReportExporter
{
    private const string ConservativeNotice = "本工具依 Windows 系統回報之鍵盤與有限滑鼠事件進行分析，結果適合作為鍵盤卡鍵、輸入異常與視窗縮放疑似原因之維修參考。";
    private const string DeviceNotice = "藍牙鍵盤、無線接收器、USB Hub、KVM、轉接器或驅動程式狀態，可能影響事件與裝置來源判定。";
    private const string MouseNotice = "滑鼠診斷僅記錄滾輪、中鍵與側鍵事件代碼；不記錄滑鼠座標軌跡。";

    public static void ExportCsv(string path, KeyboardDiagnosticSession session, IReadOnlyList<KeyboardEvent> events, string notes)
    {
        StringBuilder sb = new();
        sb.AppendLine("section,field,value");
        sb.AppendLine($"session,session_id,{Csv(session.SessionId)}");
        sb.AppendLine($"session,start_time,{Csv(session.StartTime.ToString("yyyy-MM-dd HH:mm:ss"))}");
        sb.AppendLine($"session,end_time,{Csv((session.EndTime ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss"))}");
        sb.AppendLine($"session,total_events,{session.TotalEvents}");
        sb.AppendLine($"session,input_burst_events,{session.InputBurstEvents}");
        sb.AppendLine($"session,engineer_notes,{Csv(notes)}");
        sb.AppendLine($"notice,analysis,{Csv(ConservativeNotice)}");
        sb.AppendLine($"notice,device,{Csv(DeviceNotice)}");
        sb.AppendLine($"notice,mouse,{Csv(MouseNotice)}");
        sb.AppendLine();
        sb.AppendLine("input_sources,type,label,vendor_id,product_id,vendor_name,product_hint,device_id,device_name");
        foreach (InputDeviceSummary device in DeviceInventory.GetInputDevices())
        {
            sb.AppendLine($"input_source,{Csv(device.Type)},{Csv(device.Label)},{Csv(device.VendorId)},{Csv(device.ProductId)},{Csv(device.VendorName)},{Csv(device.ProductHint)},{Csv(device.DeviceId)},{Csv(device.DeviceName)}");
        }
        sb.AppendLine();
        sb.AppendLine("timestamp,event_type,key_name,key_code,scan_code,device_id,device_name,duration_ms,severity,notes");
        foreach (KeyboardEvent e in events)
        {
            sb.AppendLine($"{Csv(e.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff"))},{e.EventType},{Csv(e.KeyName)},{e.KeyCode},{e.ScanCode},{Csv(e.DeviceId)},{Csv(e.DeviceName)},{e.DurationMs},{e.Severity},{Csv(e.Notes)}");
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public static void ExportJson(string path, KeyboardDiagnosticSession session, IReadOnlyList<KeyboardEvent> events, string notes)
    {
        var payload = new
        {
            notice = new[] { ConservativeNotice, DeviceNotice, MouseNotice },
            input_sources = DeviceInventory.GetInputDevices(),
            session = new KeyboardDiagnosticSession
            {
                SessionId = session.SessionId,
                StartTime = session.StartTime,
                EndTime = DateTime.Now,
                TotalEvents = session.TotalEvents,
                SuspectedStuckKeys = session.SuspectedStuckKeys,
                ChatterEvents = session.ChatterEvents,
                RepeatedDownEvents = session.RepeatedDownEvents,
                GhostKeyEvents = session.GhostKeyEvents,
                IntermittentEvents = session.IntermittentEvents,
                InputBurstEvents = session.InputBurstEvents,
                Notes = notes
            },
            suspected_window_resize_causes = events.Where(e => e.EventType == KeyboardEventKind.window_resize_shortcut_suspected).ToList(),
            suspected_stuck_keys = events.Where(e => e.EventType == KeyboardEventKind.stuck_key_suspected).ToList(),
            long_press_events = events.Where(e => e.EventType == KeyboardEventKind.long_press).ToList(),
            repeated_down_events = events.Where(e => e.EventType is KeyboardEventKind.repeated_key_down or KeyboardEventKind.rapid_repeat or KeyboardEventKind.repeated_same_key_burst).ToList(),
            input_burst_events = events.Where(e => e.EventType == KeyboardEventKind.input_burst_suspected).ToList(),
            chatter_events = events.Where(e => e.EventType == KeyboardEventKind.key_chatter_suspected).ToList(),
            ghost_key_events = events.Where(e => e.EventType == KeyboardEventKind.ghost_key_suspected).ToList(),
            intermittent_failure_events = events.Where(e => e.EventType == KeyboardEventKind.intermittent_failure_suspected).ToList(),
            raw_event_summary = events
        };
        JsonSerializerOptions options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, options), new UTF8Encoding(false));
    }

    public static void ExportHtml(string path, KeyboardDiagnosticSession session, IReadOnlyList<KeyboardEvent> events, string notes)
    {
        DateTime end = DateTime.Now;
        StringBuilder rows = new();
        foreach (KeyboardEvent e in events)
        {
            rows.Append("<tr>")
                .Append($"<td>{WebUtility.HtmlEncode(e.Timestamp.ToString("HH:mm:ss.fff"))}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(e.EventType.ToString())}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(e.KeyName)}</td>")
                .Append($"<td>{e.KeyCode}</td>")
                .Append($"<td>{e.ScanCode}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(e.DeviceName)}</td>")
                .Append($"<td>{e.DurationMs}</td>")
                .Append($"<td class='{e.Severity}'>{e.Severity}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(e.Notes)}</td>")
                .AppendLine("</tr>");
        }

        StringBuilder deviceRows = new();
        foreach (InputDeviceSummary device in DeviceInventory.GetInputDevices())
        {
            deviceRows.Append("<tr>")
                .Append($"<td>{WebUtility.HtmlEncode(device.Type)}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(device.Label)}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(device.VendorName)}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(FormatVidPid(device))}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(device.ProductHint)}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(device.DeviceId)}</td>")
                .Append($"<td>{WebUtility.HtmlEncode(device.DeviceName)}</td>")
                .AppendLine("</tr>");
        }

        string html = $$"""
<!doctype html>
<html lang="zh-Hant">
<head>
<meta charset="utf-8">
<title>Seal Keyboard Helper Report</title>
<style>
body{font-family:"Segoe UI","Microsoft JhengHei",sans-serif;background:#111827;color:#e5e7eb;margin:32px}
h1{font-size:24px} h2{font-size:18px;margin-top:28px}
.notice{background:#1f2937;border-left:4px solid #38bdf8;padding:12px;margin:10px 0}
.grid{display:grid;grid-template-columns:220px 1fr;gap:8px;max-width:980px}
table{border-collapse:collapse;width:100%;font-size:13px}
th,td{border-bottom:1px solid #374151;padding:8px;text-align:left;vertical-align:top}
th{background:#1f2937}.info{color:#93c5fd}.warning{color:#fbbf24}.critical{color:#f87171}
</style>
</head>
<body>
<h1>小包幫你查鍵盤 Seal Keyboard Helper 診斷報告</h1>
<div class="notice">{{WebUtility.HtmlEncode(ConservativeNotice)}}</div>
<div class="notice">{{WebUtility.HtmlEncode(DeviceNotice)}}</div>
<div class="notice">{{WebUtility.HtmlEncode(MouseNotice)}}</div>
<h2>測試摘要</h2>
<div class="grid">
<div>測試開始時間</div><div>{{session.StartTime:yyyy-MM-dd HH:mm:ss}}</div>
<div>測試結束時間</div><div>{{end:yyyy-MM-dd HH:mm:ss}}</div>
<div>監控總時間</div><div>{{(end - session.StartTime):hh\:mm\:ss}}</div>
<div>疑似卡鍵</div><div>{{session.SuspectedStuckKeys}}</div>
<div>Repeated down</div><div>{{session.RepeatedDownEvents}}</div>
<div>Input burst</div><div>{{session.InputBurstEvents}}</div>
<div>Chatter</div><div>{{session.ChatterEvents}}</div>
<div>Ghost key</div><div>{{session.GhostKeyEvents}}</div>
<div>Intermittent failure</div><div>{{session.IntermittentEvents}}</div>
<div>視窗縮放疑似原因</div><div>{{events.Count(e => e.EventType == KeyboardEventKind.window_resize_shortcut_suspected)}}</div>
<div>工程師備註</div><div>{{WebUtility.HtmlEncode(notes)}}</div>
</div>
<h2>目前輸入來源</h2>
<table>
<thead><tr><th>類型</th><th>標籤</th><th>廠牌</th><th>VID / PID</th><th>產品提示</th><th>Device ID</th><th>裝置名稱 / HID Path</th></tr></thead>
<tbody>
{{deviceRows}}
</tbody>
</table>
<h2>原始事件摘要</h2>
<table>
<thead><tr><th>時間</th><th>事件類型</th><th>按鍵/滑鼠事件</th><th>Key Code</th><th>Scan Code</th><th>來源裝置</th><th>持續 ms</th><th>嚴重程度</th><th>說明</th></tr></thead>
<tbody>
{{rows}}
</tbody>
</table>
</body>
</html>
""";
        File.WriteAllText(path, html, new UTF8Encoding(false));
    }

    private static string Csv(string? value)
    {
        value ??= "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string FormatVidPid(InputDeviceSummary device)
    {
        return string.IsNullOrWhiteSpace(device.VendorId) ? "" : $"{device.VendorId} / {device.ProductId}";
    }
}
