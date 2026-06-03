using System.Windows.Forms;

namespace SealKeyboardHelper;

public static class KeyName
{
    public static string FromVirtualKey(int keyCode, int scanCode, bool extended)
    {
        return keyCode switch
        {
            0xA0 => "Left Shift",
            0xA1 => "Right Shift",
            0xA2 => "Left Ctrl",
            0xA3 => "Right Ctrl",
            0xA4 => "Left Alt",
            0xA5 => "Right Alt",
            0x5B => "Left Win",
            0x5C => "Right Win",
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => "Enter",
            0x1B => "Esc",
            0x20 => "Space",
            0x25 => "Left Arrow",
            0x26 => "Up Arrow",
            0x27 => "Right Arrow",
            0x28 => "Down Arrow",
            _ => FriendlyName(keyCode)
        };
    }

    private static string FriendlyName(int keyCode)
    {
        try
        {
            string name = ((Keys)keyCode).ToString();
            return name switch
            {
                "Oemtilde" => "` / ~",
                "OemMinus" => "- / _",
                "Oemplus" => "= / +",
                "OemOpenBrackets" => "[ / {",
                "Oem6" => "] / }",
                "Oem5" => "\\ / |",
                "Oem1" => "; / :",
                "Oem7" => "' / \"",
                "Oemcomma" => ", / <",
                "OemPeriod" => ". / >",
                "OemQuestion" => "/ / ?",
                _ => name
            };
        }
        catch
        {
            return $"VK {keyCode}";
        }
    }
}
