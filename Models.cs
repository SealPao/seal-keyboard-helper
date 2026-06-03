using System.Text.Json.Serialization;

namespace SealKeyboardHelper;

public enum KeyboardEventKind
{
    key_down,
    key_up,
    long_press,
    repeated_key_down,
    key_release_missing,
    stuck_key_suspected,
    rapid_repeat,
    input_burst_suspected,
    repeated_same_key_burst,
    key_chatter_suspected,
    ghost_key_suspected,
    intermittent_failure_suspected,
    mouse_wheel,
    mouse_button,
    window_resize_shortcut_suspected
}

public enum Severity
{
    info,
    warning,
    critical
}

public enum HeldKeyStatus
{
    NormalHeld,
    LongPress,
    StuckSuspected,
    CriticalStuck
}

public enum OverallStatus
{
    Normal,
    SuspectedStuckKey,
    CriticalInputAnomaly,
    Paused
}

public sealed class KeyboardEvent
{
    public DateTime Timestamp { get; set; }
    public KeyboardEventKind EventType { get; set; }
    public string KeyName { get; set; } = "";
    public int KeyCode { get; set; }
    public int ScanCode { get; set; }
    public string DeviceName { get; set; } = "";
    public string DeviceId { get; set; } = "";
    public long? DurationMs { get; set; }
    public Severity Severity { get; set; }
    public string Notes { get; set; } = "";
}

public sealed class KeyboardDiagnosticSession
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime StartTime { get; set; } = DateTime.Now;
    public DateTime? EndTime { get; set; }
    public int TotalEvents { get; set; }
    public int SuspectedStuckKeys { get; set; }
    public int ChatterEvents { get; set; }
    public int RepeatedDownEvents { get; set; }
    public int GhostKeyEvents { get; set; }
    public int IntermittentEvents { get; set; }
    public int InputBurstEvents { get; set; }
    public string Notes { get; set; } = "";
}

public sealed class DiagnosticSettings
{
    public int LongPressSeconds { get; set; } = 5;
    public int SuspectedStuckSeconds { get; set; } = 10;
    public int CriticalStuckSeconds { get; set; } = 30;
    public int ChatterThresholdPerSecond { get; set; } = 10;
    public int SameKeyBurstThresholdPerSecond { get; set; } = 10;
    public int InputBurstThresholdPerSecond { get; set; } = 80;
    public int InputBurstDistinctKeyThreshold { get; set; } = 12;
    public int EventRetentionCount { get; set; } = 5000;
    public bool ShowScanCode { get; set; } = true;
    public bool EnableRawInput { get; set; } = true;
    public bool EnableMouseDiagnostics { get; set; } = true;
    public bool ShowDeviceSource { get; set; } = true;
    public bool EnableSoundAlert { get; set; } = false;
    public bool EnableDesktopNotification { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public int RetentionMinutes { get; set; } = 10;
}

public sealed class KeyStrokeEventArgs : EventArgs
{
    public required DateTime Timestamp { get; init; }
    public required bool IsDown { get; init; }
    public required int KeyCode { get; init; }
    public required int ScanCode { get; init; }
    public required bool IsExtended { get; init; }
    public required string KeyName { get; init; }
    public string DeviceName { get; init; } = "System keyboard hook";
    public string DeviceId { get; init; } = "hook";
    public bool FromRawInput { get; init; }
}

public sealed class MouseDiagnosticEventArgs : EventArgs
{
    public required DateTime Timestamp { get; init; }
    public required string Action { get; init; }
    public required int Delta { get; init; }
    public string DeviceName { get; init; } = "Raw Input mouse";
    public string DeviceId { get; init; } = "";
}

public sealed class HeldKeyInfo
{
    public string KeyId { get; set; } = "";
    public string KeyName { get; set; } = "";
    public int KeyCode { get; set; }
    public int ScanCode { get; set; }
    public DateTime PressedAt { get; set; }
    public DateTime LastEventAt { get; set; }
    public string DeviceName { get; set; } = "System keyboard hook";
    public string DeviceId { get; set; } = "hook";
    public bool LongPressLogged { get; set; }
    public bool StuckLogged { get; set; }
    public bool CriticalLogged { get; set; }
    public int RepeatedDownCount { get; set; }

    [JsonIgnore]
    public TimeSpan Duration => DateTime.Now - PressedAt;
}
