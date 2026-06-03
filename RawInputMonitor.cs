using System.Runtime.InteropServices;
using System.Text;

namespace SealKeyboardHelper;

public sealed class RawInputMonitor
{
    public const int WM_INPUT = 0x00FF;

    private const int RIM_INPUT = 0;
    private const int RIM_TYPEMOUSE = 0;
    private const int RIM_TYPEKEYBOARD = 1;
    private const int RID_INPUT = 0x10000003;
    private const int RIDI_DEVICENAME = 0x20000007;
    private const int RIDEV_INPUTSINK = 0x00000100;
    private const ushort HID_USAGE_PAGE_GENERIC = 0x01;
    private const ushort HID_USAGE_GENERIC_MOUSE = 0x02;
    private const ushort HID_USAGE_GENERIC_KEYBOARD = 0x06;
    private const ushort RI_KEY_BREAK = 0x0001;
    private const ushort RI_KEY_E0 = 0x0002;
    private const ushort RI_MOUSE_WHEEL = 0x0400;
    private const ushort RI_MOUSE_HWHEEL = 0x0800;

    private readonly Dictionary<IntPtr, string> _deviceNames = [];
    private int _deviceCounter;

    public bool Register(IntPtr hwnd, bool includeMouse)
    {
        RAWINPUTDEVICE[] devices = includeMouse
            ?
            [
                new RAWINPUTDEVICE { usUsagePage = HID_USAGE_PAGE_GENERIC, usUsage = HID_USAGE_GENERIC_KEYBOARD, dwFlags = RIDEV_INPUTSINK, hwndTarget = hwnd },
                new RAWINPUTDEVICE { usUsagePage = HID_USAGE_PAGE_GENERIC, usUsage = HID_USAGE_GENERIC_MOUSE, dwFlags = RIDEV_INPUTSINK, hwndTarget = hwnd }
            ]
            :
            [
                new RAWINPUTDEVICE { usUsagePage = HID_USAGE_PAGE_GENERIC, usUsage = HID_USAGE_GENERIC_KEYBOARD, dwFlags = RIDEV_INPUTSINK, hwndTarget = hwnd }
            ];

        return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public RawInputResult? TryParseMessage(IntPtr lParam)
    {
        uint size = 0;
        GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, (uint)Marshal.SizeOf<RAWINPUTHEADER>());
        if (size == 0) return null;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, (uint)Marshal.SizeOf<RAWINPUTHEADER>()) != size) return null;

            RAWINPUTHEADER header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            string deviceId = header.hDevice == IntPtr.Zero ? "raw:unknown" : $"raw:{header.hDevice.ToInt64():X}";
            string deviceName = ResolveDeviceName(header.hDevice, header.dwType);

            if (header.dwType == RIM_TYPEKEYBOARD)
            {
                IntPtr keyboardPtr = IntPtr.Add(buffer, Marshal.SizeOf<RAWINPUTHEADER>());
                RAWKEYBOARD keyboard = Marshal.PtrToStructure<RAWKEYBOARD>(keyboardPtr);
                if (keyboard.VKey == 0xFF) return null;

                bool isUp = (keyboard.Flags & RI_KEY_BREAK) != 0;
                bool extended = (keyboard.Flags & RI_KEY_E0) != 0;
                int keyCode = NormalizeModifierKey(keyboard.VKey, keyboard.MakeCode, extended);
                return new RawInputResult
                {
                    Key = new KeyStrokeEventArgs
                    {
                        Timestamp = DateTime.Now,
                        IsDown = !isUp,
                        KeyCode = keyCode,
                        ScanCode = keyboard.MakeCode,
                        IsExtended = extended,
                        KeyName = KeyName.FromVirtualKey(keyCode, keyboard.MakeCode, extended),
                        DeviceId = deviceId,
                        DeviceName = deviceName,
                        FromRawInput = true
                    }
                };
            }

            if (header.dwType == RIM_TYPEMOUSE)
            {
                IntPtr mousePtr = IntPtr.Add(buffer, Marshal.SizeOf<RAWINPUTHEADER>());
                RAWMOUSE mouse = Marshal.PtrToStructure<RAWMOUSE>(mousePtr);
                string? action = null;
                int delta = 0;

                if ((mouse.usButtonFlags & RI_MOUSE_WHEEL) != 0)
                {
                    delta = unchecked((short)mouse.usButtonData);
                    action = delta > 0 ? "mouse wheel up" : "mouse wheel down";
                }
                else if ((mouse.usButtonFlags & RI_MOUSE_HWHEEL) != 0)
                {
                    delta = unchecked((short)mouse.usButtonData);
                    action = delta > 0 ? "mouse horizontal wheel right" : "mouse horizontal wheel left";
                }
                else if ((mouse.usButtonFlags & 0x0010) != 0)
                {
                    action = "mouse middle button down";
                }
                else if ((mouse.usButtonFlags & 0x0040) != 0)
                {
                    action = "mouse side button 1 down";
                }
                else if ((mouse.usButtonFlags & 0x0100) != 0)
                {
                    action = "mouse side button 2 down";
                }

                if (action is null) return null;
                return new RawInputResult
                {
                    Mouse = new MouseDiagnosticEventArgs
                    {
                        Timestamp = DateTime.Now,
                        Action = action,
                        Delta = delta,
                        DeviceId = deviceId,
                        DeviceName = deviceName
                    }
                };
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return null;
    }

    private string ResolveDeviceName(IntPtr hDevice, uint type)
    {
        if (hDevice == IntPtr.Zero) return type == RIM_TYPEKEYBOARD ? "Raw keyboard" : "Raw mouse";
        if (_deviceNames.TryGetValue(hDevice, out string? cached)) return cached;

        uint size = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, IntPtr.Zero, ref size);
        string rawName = "";
        if (size > 0)
        {
            StringBuilder builder = new((int)size);
            if (GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, builder, ref size) > 0)
            {
                rawName = builder.ToString();
            }
        }

        _deviceCounter++;
        string label = type == RIM_TYPEKEYBOARD ? $"Keyboard #{_deviceCounter}" : $"Mouse #{_deviceCounter}";
        if (!string.IsNullOrWhiteSpace(rawName))
        {
            label += $" {rawName}";
        }

        _deviceNames[hDevice] = label;
        return label;
    }

    private static int NormalizeModifierKey(int vkCode, int scanCode, bool extended)
    {
        return vkCode switch
        {
            0x10 => scanCode == 0x36 ? 0xA1 : 0xA0,
            0x11 => extended ? 0xA3 : 0xA2,
            0x12 => extended ? 0xA5 : 0xA4,
            _ => vkCode
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWKEYBOARD
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWMOUSE
    {
        public ushort usFlags;
        public uint ulButtons;
        public ushort usButtonFlags => (ushort)(ulButtons & 0xffff);
        public ushort usButtonData => (ushort)(ulButtons >> 16);
        public uint ulRawButtons;
        public int lLastX;
        public int lLastY;
        public uint ulExtraInformation;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, StringBuilder pData, ref uint pcbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, IntPtr pData, ref uint pcbSize);
}

public sealed class RawInputResult
{
    public KeyStrokeEventArgs? Key { get; init; }
    public MouseDiagnosticEventArgs? Mouse { get; init; }
}
