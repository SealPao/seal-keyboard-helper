using System.Runtime.InteropServices;
using System.Text;

namespace SealKeyboardHelper;

public static class DeviceInventory
{
    private const uint RIM_TYPEMOUSE = 0;
    private const uint RIM_TYPEKEYBOARD = 1;
    private const uint RIM_TYPEHID = 2;
    private const uint RIDI_DEVICENAME = 0x20000007;

    public static IReadOnlyList<string> GetKeyboardDeviceNames()
    {
        try
        {
            uint count = 0;
            uint size = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
            if (GetRawInputDeviceList(null, ref count, size) != 0 || count == 0) return [];

            RAWINPUTDEVICELIST[] devices = new RAWINPUTDEVICELIST[count];
            if (GetRawInputDeviceList(devices, ref count, size) == uint.MaxValue) return [];

            return devices
                .Where(d => d.dwType == RIM_TYPEKEYBOARD)
                .Select(d => ReadDeviceName(d.hDevice))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static IReadOnlyList<InputDeviceSummary> GetInputDevices()
    {
        try
        {
            uint count = 0;
            uint size = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
            if (GetRawInputDeviceList(null, ref count, size) != 0 || count == 0) return [];

            RAWINPUTDEVICELIST[] devices = new RAWINPUTDEVICELIST[count];
            if (GetRawInputDeviceList(devices, ref count, size) == uint.MaxValue) return [];

            List<InputDeviceSummary> result = [];
            int keyboard = 0;
            int mouse = 0;
            int hid = 0;
            foreach (RAWINPUTDEVICELIST device in devices)
            {
                string type = device.dwType switch
                {
                    RIM_TYPEKEYBOARD => "Keyboard",
                    RIM_TYPEMOUSE => "Mouse",
                    RIM_TYPEHID => "HID",
                    _ => "Other"
                };
                int index = device.dwType switch
                {
                    RIM_TYPEKEYBOARD => ++keyboard,
                    RIM_TYPEMOUSE => ++mouse,
                    RIM_TYPEHID => ++hid,
                    _ => result.Count + 1
                };
                string name = ReadDeviceName(device.hDevice);
                DeviceIdentityInfo identity = DeviceIdentity.Parse(name);
                result.Add(new InputDeviceSummary
                {
                    Type = type,
                    Label = $"{type} #{index}",
                    DeviceId = device.hDevice == IntPtr.Zero ? "raw:unknown" : $"raw:{device.hDevice.ToInt64():X}",
                    DeviceName = string.IsNullOrWhiteSpace(name) ? "(no device name reported)" : name,
                    VendorId = identity.VendorId,
                    ProductId = identity.ProductId,
                    VendorName = identity.VendorName,
                    ProductHint = identity.ProductHint
                });
            }

            return result;
        }
        catch
        {
            return [];
        }
    }

    private static string ReadDeviceName(IntPtr hDevice)
    {
        uint nameSize = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, IntPtr.Zero, ref nameSize);
        if (nameSize == 0) return "";
        StringBuilder builder = new((int)nameSize);
        return GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, builder, ref nameSize) > 0 ? builder.ToString() : "";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICELIST
    {
        public IntPtr hDevice;
        public uint dwType;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[]? pRawInputDeviceList, ref uint puiNumDevices, uint cbSize);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, StringBuilder pData, ref uint pcbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, IntPtr pData, ref uint pcbSize);
}

public sealed class InputDeviceSummary
{
    public string Type { get; set; } = "";
    public string Label { get; set; } = "";
    public string DeviceId { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string VendorId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string VendorName { get; set; } = "";
    public string ProductHint { get; set; } = "";
}
