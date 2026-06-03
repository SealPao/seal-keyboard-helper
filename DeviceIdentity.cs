using System.Text.RegularExpressions;

namespace SealKeyboardHelper;

public static partial class DeviceIdentity
{
    private static readonly Dictionary<string, string> Vendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["046D"] = "Logitech / 羅技",
        ["045E"] = "Microsoft",
        ["04F2"] = "Chicony",
        ["04CA"] = "Lite-On",
        ["05AC"] = "Apple",
        ["05A4"] = "Ortek",
        ["0951"] = "Kingston / HyperX",
        ["0B05"] = "ASUS",
        ["1038"] = "SteelSeries",
        ["1532"] = "Razer",
        ["17EF"] = "Lenovo",
        ["1B1C"] = "Corsair",
        ["1C4F"] = "SiGma Micro",
        ["258A"] = "SINO WEALTH",
        ["2DC8"] = "8BitDo",
        ["3434"] = "Keychron"
    };

    private static readonly Dictionary<string, string> ProductHints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["046D:C52B"] = "Logitech Unifying Receiver",
        ["046D:C532"] = "Logitech Unifying Receiver",
        ["046D:C534"] = "Logitech Unifying Receiver",
        ["046D:C548"] = "Logitech Bolt Receiver",
        ["046D:C539"] = "Logitech Lightspeed Receiver",
        ["046D:B023"] = "Logitech Bluetooth HID device",
        ["046D:B034"] = "Logitech Bluetooth HID device"
    };

    public static DeviceIdentityInfo Parse(string rawDeviceName)
    {
        string vid = MatchValue(rawDeviceName, "VID");
        string pid = MatchValue(rawDeviceName, "PID");
        string vendor = vid.Length > 0 && Vendors.TryGetValue(vid, out string? vendorName) ? vendorName : "";
        string hint = "";
        if (vid.Length > 0 && pid.Length > 0)
        {
            if (!ProductHints.TryGetValue($"{vid}:{pid}", out string? productHint))
            {
                productHint = "";
            }
            hint = productHint;
        }

        if (string.IsNullOrWhiteSpace(hint) && rawDeviceName.Contains("MI_", StringComparison.OrdinalIgnoreCase))
        {
            hint = "Composite HID interface";
        }

        return new DeviceIdentityInfo
        {
            VendorId = vid,
            ProductId = pid,
            VendorName = vendor,
            ProductHint = hint ?? ""
        };
    }

    private static string MatchValue(string text, string key)
    {
        Match match = VidPidRegex().Match(text);
        while (match.Success)
        {
            if (string.Equals(match.Groups["key"].Value, key, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups["value"].Value.ToUpperInvariant();
            }
            match = match.NextMatch();
        }

        return "";
    }

    [GeneratedRegex(@"(?<key>VID|PID)_?(?<value>[0-9A-Fa-f]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex VidPidRegex();
}

public sealed class DeviceIdentityInfo
{
    public string VendorId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string VendorName { get; set; } = "";
    public string ProductHint { get; set; } = "";
}
