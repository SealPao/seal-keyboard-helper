using System.Collections.ObjectModel;

namespace SealKeyboardHelper;

public sealed class DiagnosticEngine
{
    private readonly object _gate = new();
    private readonly List<KeyboardEvent> _events = [];
    private readonly List<KeyboardEvent> _anomalies = [];
    private readonly Dictionary<string, HeldKeyInfo> _heldKeys = [];
    private readonly Dictionary<string, Queue<DateTime>> _keyActivity = [];
    private readonly Dictionary<string, Queue<InputActivitySample>> _sameKeyActivity = [];
    private readonly Dictionary<string, Queue<DateTime>> _repeatActivity = [];
    private readonly Dictionary<string, int> _intermittentScore = [];
    private readonly Queue<InputActivitySample> _globalActivity = [];
    private DateTime _lastInputBurstAt = DateTime.MinValue;
    private DateTime? _lastInputAt;

    public DiagnosticSettings Settings { get; }
    public KeyboardDiagnosticSession Session { get; private set; } = new();
    public bool IsPaused { get; private set; }
    public DateTime? LastInputAt { get { lock (_gate) return _lastInputAt; } }

    public DiagnosticEngine(DiagnosticSettings settings)
    {
        Settings = settings;
    }

    public void SetPaused(bool paused)
    {
        lock (_gate)
        {
            IsPaused = paused;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _events.Clear();
            _anomalies.Clear();
            _heldKeys.Clear();
            _keyActivity.Clear();
            _sameKeyActivity.Clear();
            _repeatActivity.Clear();
            _intermittentScore.Clear();
            _globalActivity.Clear();
            _lastInputBurstAt = DateTime.MinValue;
            _lastInputAt = null;
            Session = new KeyboardDiagnosticSession();
        }
    }

    public void Process(KeyStrokeEventArgs stroke)
    {
        lock (_gate)
        {
            if (IsPaused) return;

            _lastInputAt = stroke.Timestamp;
            string keyId = $"{stroke.DeviceId}:{stroke.KeyCode}:{stroke.ScanCode}";
            KeyboardEvent baseEvent = new()
            {
                Timestamp = stroke.Timestamp,
                EventType = stroke.IsDown ? KeyboardEventKind.key_down : KeyboardEventKind.key_up,
                KeyName = stroke.KeyName,
                KeyCode = stroke.KeyCode,
                ScanCode = stroke.ScanCode,
                DeviceName = stroke.DeviceName,
                DeviceId = stroke.DeviceId,
                Severity = Severity.info,
                Notes = stroke.IsDown ? "key down event code" : "key up event code"
            };
            AddEvent(baseEvent, false);

            TrackInputBurst(stroke);
            TrackSameKeyBurst(keyId, stroke);
            TrackChatter(keyId, stroke);

            if (stroke.IsDown)
            {
                HandleDown(keyId, stroke);
                DetectWindowShortcut(stroke);
                DetectGhost(stroke.Timestamp, stroke);
            }
            else
            {
                HandleUp(keyId, stroke);
            }

            Trim();
            UpdateSessionCounts();
        }
    }

    public void EvaluateHeldKeys()
    {
        lock (_gate)
        {
            if (IsPaused) return;

            DateTime now = DateTime.Now;
            foreach (HeldKeyInfo held in _heldKeys.Values.ToList())
            {
                double seconds = (now - held.PressedAt).TotalSeconds;
                if (seconds >= Settings.CriticalStuckSeconds && !held.CriticalLogged)
                {
                    held.CriticalLogged = true;
                    AddAnomaly(now, KeyboardEventKind.stuck_key_suspected, held, Severity.critical, $"High risk stuck key. Held for {seconds:0.0}s.", seconds);
                    AddAnomaly(now, KeyboardEventKind.key_release_missing, held, Severity.critical, "No key_up received after critical threshold.", seconds);
                }
                else if (seconds >= Settings.SuspectedStuckSeconds && !held.StuckLogged)
                {
                    held.StuckLogged = true;
                    AddAnomaly(now, KeyboardEventKind.stuck_key_suspected, held, Severity.warning, $"Suspected stuck key. Held for {seconds:0.0}s.", seconds);
                }
                else if (seconds >= Settings.LongPressSeconds && !held.LongPressLogged)
                {
                    held.LongPressLogged = true;
                    AddAnomaly(now, KeyboardEventKind.long_press, held, Severity.info, $"Long press. Held for {seconds:0.0}s.", seconds);
                }
            }

            Trim();
            UpdateSessionCounts();
        }
    }

    public IReadOnlyList<KeyboardEvent> EventsSnapshot()
    {
        lock (_gate) return new ReadOnlyCollection<KeyboardEvent>(_events.ToList());
    }

    public IReadOnlyList<KeyboardEvent> AnomaliesSnapshot()
    {
        lock (_gate) return new ReadOnlyCollection<KeyboardEvent>(_anomalies.ToList());
    }

    public IReadOnlyList<KeyboardEvent> NewAnomaliesSince(DateTime since)
    {
        lock (_gate) return new ReadOnlyCollection<KeyboardEvent>(_anomalies.Where(e => e.Timestamp > since).ToList());
    }

    public IReadOnlyList<HeldKeyInfo> HeldKeysSnapshot()
    {
        lock (_gate) return new ReadOnlyCollection<HeldKeyInfo>(_heldKeys.Values.Select(CloneHeld).ToList());
    }

    public void ProcessMouse(MouseDiagnosticEventArgs mouse)
    {
        lock (_gate)
        {
            if (IsPaused || !Settings.EnableMouseDiagnostics) return;

            _lastInputAt = mouse.Timestamp;
            bool ctrlHeld = IsAnyHeld("Ctrl");
            bool wheel = mouse.Action.Contains("wheel", StringComparison.OrdinalIgnoreCase);
            KeyboardEventKind kind = wheel ? KeyboardEventKind.mouse_wheel : KeyboardEventKind.mouse_button;
            Severity severity = Severity.info;
            string notes = mouse.Action;

            if (wheel && ctrlHeld)
            {
                kind = KeyboardEventKind.window_resize_shortcut_suspected;
                severity = Severity.warning;
                notes = "Ctrl + mouse wheel may zoom application content or browser windows.";
            }

            AddEvent(new KeyboardEvent
            {
                Timestamp = mouse.Timestamp,
                EventType = kind,
                KeyName = mouse.Action,
                KeyCode = 0,
                ScanCode = 0,
                DeviceName = mouse.DeviceName,
                DeviceId = mouse.DeviceId,
                Severity = severity,
                Notes = notes
            }, kind == KeyboardEventKind.window_resize_shortcut_suspected);

            Trim();
            UpdateSessionCounts();
        }
    }

    public OverallStatus GetOverallStatus()
    {
        lock (_gate)
        {
            if (IsPaused) return OverallStatus.Paused;
            if (_heldKeys.Values.Any(k => (DateTime.Now - k.PressedAt).TotalSeconds >= Settings.CriticalStuckSeconds)) return OverallStatus.CriticalInputAnomaly;
            if (_heldKeys.Values.Any(k => (DateTime.Now - k.PressedAt).TotalSeconds >= Settings.SuspectedStuckSeconds)) return OverallStatus.SuspectedStuckKey;
            if (_anomalies.Any(e => e.Severity == Severity.critical && e.Timestamp > DateTime.Now.AddSeconds(-10))) return OverallStatus.CriticalInputAnomaly;
            if (_anomalies.Any(e => e.Severity == Severity.warning && e.Timestamp > DateTime.Now.AddSeconds(-10))) return OverallStatus.SuspectedStuckKey;
            return OverallStatus.Normal;
        }
    }

    private void HandleDown(string keyId, KeyStrokeEventArgs stroke)
    {
        if (_heldKeys.TryGetValue(keyId, out HeldKeyInfo? held))
        {
            held.RepeatedDownCount++;
            held.LastEventAt = stroke.Timestamp;
            double durationSeconds = (stroke.Timestamp - held.PressedAt).TotalSeconds;
            AddAnomaly(stroke.Timestamp, KeyboardEventKind.repeated_key_down, held, Severity.warning, "key_down received before key_up.", durationSeconds);
            TrackRapidRepeat(keyId, stroke, held);
            AddIntermittentScore(keyId, stroke, held);
            return;
        }

        _heldKeys[keyId] = new HeldKeyInfo
        {
            KeyId = keyId,
            KeyName = stroke.KeyName,
            KeyCode = stroke.KeyCode,
            ScanCode = stroke.ScanCode,
            PressedAt = stroke.Timestamp,
            LastEventAt = stroke.Timestamp,
            DeviceName = stroke.DeviceName,
            DeviceId = stroke.DeviceId
        };
    }

    private void HandleUp(string keyId, KeyStrokeEventArgs stroke)
    {
        if (_heldKeys.Remove(keyId, out HeldKeyInfo? held))
        {
            long durationMs = (long)(stroke.Timestamp - held.PressedAt).TotalMilliseconds;
            KeyboardEvent? last = _events.LastOrDefault(e => e.Timestamp == stroke.Timestamp && e.KeyCode == stroke.KeyCode && e.ScanCode == stroke.ScanCode);
            if (last is not null) last.DurationMs = durationMs;
        }
    }

    private void TrackRapidRepeat(string keyId, KeyStrokeEventArgs stroke, HeldKeyInfo held)
    {
        if (!_repeatActivity.TryGetValue(keyId, out Queue<DateTime>? queue))
        {
            queue = new Queue<DateTime>();
            _repeatActivity[keyId] = queue;
        }

        queue.Enqueue(stroke.Timestamp);
        while (queue.Count > 0 && (stroke.Timestamp - queue.Peek()).TotalMilliseconds > 500) queue.Dequeue();
        if (queue.Count >= 6)
        {
            AddAnomaly(stroke.Timestamp, KeyboardEventKind.rapid_repeat, held, Severity.warning, "Very frequent repeated key_down without key_up.", (stroke.Timestamp - held.PressedAt).TotalSeconds);
        }
    }

    private void TrackInputBurst(KeyStrokeEventArgs stroke)
    {
        _globalActivity.Enqueue(new InputActivitySample(stroke.Timestamp, stroke.KeyCode, stroke.ScanCode));
        while (_globalActivity.Count > 0 && (stroke.Timestamp - _globalActivity.Peek().Timestamp).TotalSeconds > 1) _globalActivity.Dequeue();

        int distinctKeys = _globalActivity.Select(s => $"{s.KeyCode}:{s.ScanCode}").Distinct().Count();
        if (_globalActivity.Count >= Settings.InputBurstThresholdPerSecond &&
            distinctKeys >= Settings.InputBurstDistinctKeyThreshold &&
            (stroke.Timestamp - _lastInputBurstAt).TotalSeconds >= 2)
        {
            _lastInputBurstAt = stroke.Timestamp;
            AddEvent(new KeyboardEvent
            {
                Timestamp = stroke.Timestamp,
                EventType = KeyboardEventKind.input_burst_suspected,
                KeyName = stroke.KeyName,
                KeyCode = stroke.KeyCode,
                ScanCode = stroke.ScanCode,
                DeviceName = stroke.DeviceName,
                DeviceId = stroke.DeviceId,
                Severity = Severity.info,
                Notes = $"Short-time input burst: {_globalActivity.Count} key events across {distinctKeys} keys within 1 second."
            }, true);
        }
    }

    private void TrackSameKeyBurst(string keyId, KeyStrokeEventArgs stroke)
    {
        if (!_sameKeyActivity.TryGetValue(keyId, out Queue<InputActivitySample>? queue))
        {
            queue = new Queue<InputActivitySample>();
            _sameKeyActivity[keyId] = queue;
        }

        queue.Enqueue(new InputActivitySample(stroke.Timestamp, stroke.KeyCode, stroke.ScanCode));
        while (queue.Count > 0 && (stroke.Timestamp - queue.Peek().Timestamp).TotalSeconds > 1) queue.Dequeue();

        if (queue.Count >= Settings.SameKeyBurstThresholdPerSecond)
        {
            AddEvent(new KeyboardEvent
            {
                Timestamp = stroke.Timestamp,
                EventType = KeyboardEventKind.repeated_same_key_burst,
                KeyName = stroke.KeyName,
                KeyCode = stroke.KeyCode,
                ScanCode = stroke.ScanCode,
                DeviceName = stroke.DeviceName,
                DeviceId = stroke.DeviceId,
                Severity = Severity.warning,
                Notes = $"Same key repeated {queue.Count} down/up events within 1 second."
            }, true);
            queue.Clear();
        }
    }

    private void TrackChatter(string keyId, KeyStrokeEventArgs stroke)
    {
        if (!_keyActivity.TryGetValue(keyId, out Queue<DateTime>? queue))
        {
            queue = new Queue<DateTime>();
            _keyActivity[keyId] = queue;
        }

        queue.Enqueue(stroke.Timestamp);
        while (queue.Count > 0 && (stroke.Timestamp - queue.Peek()).TotalSeconds > 1) queue.Dequeue();

        if (queue.Count > Settings.ChatterThresholdPerSecond && HasAlternatingDownUp(keyId))
        {
            AddEvent(new KeyboardEvent
            {
                Timestamp = stroke.Timestamp,
                EventType = KeyboardEventKind.key_chatter_suspected,
                KeyName = stroke.KeyName,
                KeyCode = stroke.KeyCode,
                ScanCode = stroke.ScanCode,
                DeviceName = stroke.DeviceName,
                DeviceId = stroke.DeviceId,
                Severity = Severity.warning,
                Notes = $"More than {Settings.ChatterThresholdPerSecond} down/up events within 1 second."
            }, true);
        }
    }

    private bool HasAlternatingDownUp(string keyId)
    {
        List<KeyboardEvent> recent = _events
            .Where(e => $"{e.DeviceId}:{e.KeyCode}:{e.ScanCode}" == keyId && e.EventType is KeyboardEventKind.key_down or KeyboardEventKind.key_up)
            .OrderByDescending(e => e.Timestamp)
            .Take(8)
            .OrderBy(e => e.Timestamp)
            .ToList();
        if (recent.Count < 6) return false;

        int transitions = 0;
        for (int i = 1; i < recent.Count; i++)
        {
            if (recent[i].EventType != recent[i - 1].EventType) transitions++;
        }
        return transitions >= 5;
    }

    private void DetectGhost(DateTime now, KeyStrokeEventArgs stroke)
    {
        if (_heldKeys.Count < 8) return;

        int recentDowns = _heldKeys.Values.Count(k => (now - k.PressedAt).TotalMilliseconds <= 700);
        bool hasModifier = _heldKeys.Values.Any(k => k.KeyName.Contains("Shift") || k.KeyName.Contains("Ctrl") || k.KeyName.Contains("Alt") || k.KeyName.Contains("Win"));
        if (recentDowns >= 8 && !hasModifier)
        {
            AddEvent(new KeyboardEvent
            {
                Timestamp = now,
                EventType = KeyboardEventKind.ghost_key_suspected,
                KeyName = stroke.KeyName,
                KeyCode = stroke.KeyCode,
                ScanCode = stroke.ScanCode,
                DeviceName = stroke.DeviceName,
                DeviceId = stroke.DeviceId,
                Severity = Severity.warning,
                Notes = "Conservative ghost-key signal: many non-modifier keys pressed almost simultaneously."
            }, true);
        }
    }

    private void DetectWindowShortcut(KeyStrokeEventArgs stroke)
    {
        bool winHeld = IsAnyHeld("Win");
        bool altHeld = IsAnyHeld("Alt");
        bool ctrlHeld = IsAnyHeld("Ctrl");

        string? notes = null;
        if (winHeld && stroke.KeyName is "Up Arrow" or "Down Arrow")
        {
            notes = "Win + Up/Down can maximize, restore, or minimize a window.";
        }
        else if (altHeld && stroke.KeyName == "Space")
        {
            notes = "Alt + Space opens the window system menu; following X/N/R can maximize, minimize, or restore.";
        }
        else if (stroke.KeyName == "F11")
        {
            notes = "F11 can toggle full-screen mode in many applications.";
        }
        else if (winHeld && (stroke.KeyName == "Oemplus" || stroke.KeyName == "Add" || stroke.KeyName == "OemMinus" || stroke.KeyName == "Subtract"))
        {
            notes = "Win + Plus/Minus can trigger Windows Magnifier zoom.";
        }
        else if (ctrlHeld && (stroke.KeyName == "Oemplus" || stroke.KeyName == "Add" || stroke.KeyName == "OemMinus" || stroke.KeyName == "Subtract" || stroke.KeyName == "D0"))
        {
            notes = "Ctrl + Plus/Minus/0 can change zoom in many applications.";
        }

        if (notes is null) return;

        AddEvent(new KeyboardEvent
        {
            Timestamp = stroke.Timestamp,
            EventType = KeyboardEventKind.window_resize_shortcut_suspected,
            KeyName = stroke.KeyName,
            KeyCode = stroke.KeyCode,
            ScanCode = stroke.ScanCode,
            DeviceName = stroke.DeviceName,
            DeviceId = stroke.DeviceId,
            Severity = Severity.warning,
            Notes = notes
        }, true);
    }

    private bool IsAnyHeld(string keyNamePart)
    {
        return _heldKeys.Values.Any(k => k.KeyName.Contains(keyNamePart, StringComparison.OrdinalIgnoreCase));
    }

    private void AddIntermittentScore(string keyId, KeyStrokeEventArgs stroke, HeldKeyInfo held)
    {
        _intermittentScore.TryGetValue(keyId, out int score);
        score++;
        _intermittentScore[keyId] = score;
        if (score == 3)
        {
            AddAnomaly(stroke.Timestamp, KeyboardEventKind.intermittent_failure_suspected, held, Severity.warning, "Multiple incomplete or repeated transitions observed for this key.", (stroke.Timestamp - held.PressedAt).TotalSeconds);
        }
    }

    private void AddAnomaly(DateTime timestamp, KeyboardEventKind kind, HeldKeyInfo held, Severity severity, string notes, double durationSeconds)
    {
        AddEvent(new KeyboardEvent
        {
            Timestamp = timestamp,
            EventType = kind,
            KeyName = held.KeyName,
            KeyCode = held.KeyCode,
            ScanCode = held.ScanCode,
            DeviceName = held.DeviceName,
            DeviceId = held.DeviceId,
            DurationMs = (long)(durationSeconds * 1000),
            Severity = severity,
            Notes = notes
        }, true);
    }

    private void AddEvent(KeyboardEvent keyboardEvent, bool anomaly)
    {
        _events.Add(keyboardEvent);
        if (anomaly) _anomalies.Add(keyboardEvent);
    }

    private void Trim()
    {
        DateTime cutoff = DateTime.Now.AddMinutes(-Settings.RetentionMinutes);
        _events.RemoveAll(e => e.Timestamp < cutoff);
        _anomalies.RemoveAll(e => e.Timestamp < cutoff);
        if (_events.Count > Settings.EventRetentionCount)
        {
            _events.RemoveRange(0, _events.Count - Settings.EventRetentionCount);
        }

        if (_anomalies.Count > Settings.EventRetentionCount)
        {
            _anomalies.RemoveRange(0, _anomalies.Count - Settings.EventRetentionCount);
        }
    }

    private void UpdateSessionCounts()
    {
        Session.TotalEvents = _events.Count;
        Session.SuspectedStuckKeys = _anomalies.Count(e => e.EventType == KeyboardEventKind.stuck_key_suspected);
        Session.ChatterEvents = _anomalies.Count(e => e.EventType == KeyboardEventKind.key_chatter_suspected);
        Session.RepeatedDownEvents = _anomalies.Count(e => e.EventType is KeyboardEventKind.repeated_key_down or KeyboardEventKind.rapid_repeat or KeyboardEventKind.repeated_same_key_burst);
        Session.GhostKeyEvents = _anomalies.Count(e => e.EventType == KeyboardEventKind.ghost_key_suspected);
        Session.IntermittentEvents = _anomalies.Count(e => e.EventType == KeyboardEventKind.intermittent_failure_suspected);
        Session.InputBurstEvents = _anomalies.Count(e => e.EventType == KeyboardEventKind.input_burst_suspected);
    }

    private static HeldKeyInfo CloneHeld(HeldKeyInfo source) => new()
    {
        KeyId = source.KeyId,
        KeyName = source.KeyName,
        KeyCode = source.KeyCode,
        ScanCode = source.ScanCode,
        PressedAt = source.PressedAt,
        LastEventAt = source.LastEventAt,
        DeviceName = source.DeviceName,
        DeviceId = source.DeviceId,
        LongPressLogged = source.LongPressLogged,
        StuckLogged = source.StuckLogged,
        CriticalLogged = source.CriticalLogged,
        RepeatedDownCount = source.RepeatedDownCount
    };
}

internal readonly record struct InputActivitySample(DateTime Timestamp, int KeyCode, int ScanCode);
