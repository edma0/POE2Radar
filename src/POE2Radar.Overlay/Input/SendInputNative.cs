using System.Runtime.InteropServices;

namespace POE2Radar.Overlay.Input;

/// <summary>
/// Minimal keyboard &amp; mouse button input via Win32 <c>SendInput</c>, scancode-based
/// (<c>KEYEVENTF_SCANCODE</c>) which games read more reliably than virtual-key events.
/// Used by opt-in auto-flask and skill automation; all firing is gated by foreground,
/// in-game, alive, pause/chat/panel checks, cooldowns, and the F8 master kill-switch.
/// </summary>
internal static class SendInputNative
{
    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_SCANCODE = 0x0008;
    private const uint MAPVK_VK_TO_VSC = 0;

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_XDOWN = 0x0080;
    private const uint MOUSEEVENTF_XUP = 0x0100;
    private const uint XBUTTON1 = 0x0001;
    private const uint XBUTTON2 = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    /// <summary>Press and release a virtual key (e.g. 0x31 = '1') as a scancode keystroke.</summary>
    public static bool TryTap(ushort vk)
    {
        var scan = (ushort)MapVirtualKey(vk, MAPVK_VK_TO_VSC);
        if (scan == 0) return false;
        var ext = IsExtendedVk(vk) ? KEYEVENTF_EXTENDEDKEY : 0u;

        var inputs = new INPUT[2];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].U.ki = new KEYBDINPUT { wScan = scan, dwFlags = KEYEVENTF_SCANCODE | ext };
        inputs[1].type = INPUT_KEYBOARD;
        inputs[1].U.ki = new KEYBDINPUT { wScan = scan, dwFlags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP | ext };

        var size = Marshal.SizeOf<INPUT>();
        var sent = SendInput(2, inputs, size);
        if (sent == 1) SendInput(1, [inputs[1]], size);
        return sent == 2;
    }

    /// <summary>
    /// Press and release a PoE2 hotbar keybind label such as <c>"Q"</c>, <c>"E"</c>,
    /// <c>"Ctrl+Q"</c>, <c>"Shift+E"</c>, <c>"Alt+R"</c>, <c>"Space"</c>, <c>"F1"</c>,
    /// <c>"MMB"</c>, <c>"RMB"</c>, <c>"Mouse4"</c>, or <c>"Mouse5"</c>.
    /// </summary>
    public static bool TryTapKeyLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        var parts = label.Trim().Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        var mods = new List<ushort>(2);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var modVk = ParseModifierVk(parts[i]);
            if (modVk == 0) return false;
            mods.Add(modVk);
        }

        var main = parts[^1];
        if (TryParseMouseButton(main, out var downFlag, out var upFlag, out var mouseData))
            return SendWithModifiers(mods, () =>
            {
                var mi = new INPUT[2];
                mi[0].type = INPUT_MOUSE;
                mi[0].U.mi = new MOUSEINPUT { dwFlags = downFlag, mouseData = mouseData };
                mi[1].type = INPUT_MOUSE;
                mi[1].U.mi = new MOUSEINPUT { dwFlags = upFlag, mouseData = mouseData };
                var sz = Marshal.SizeOf<INPUT>();
                var sent = SendInput(2, mi, sz);
                if (sent == 1) SendInput(1, [mi[1]], sz);
                return sent == 2;
            });

        var vk = ParseKeyVk(main);
        if (vk == 0) return false;
        if (mods.Count == 0) return TryTap(vk);
        return SendWithModifiers(mods, () => TryTap(vk));
    }

    public static bool CanParseKeyLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        var parts = label.Trim().Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        for (var i = 0; i < parts.Length - 1; i++)
            if (ParseModifierVk(parts[i]) == 0) return false;
        var main = parts[^1];
        return TryParseMouseButton(main, out _, out _, out _) || ParseKeyVk(main) != 0;
    }

    private static bool SendWithModifiers(List<ushort> modVks, Func<bool> action)
    {
        if (modVks.Count == 0) return action();
        var size = Marshal.SizeOf<INPUT>();
        var down = new INPUT[modVks.Count];
        var up = new INPUT[modVks.Count];
        for (var i = 0; i < modVks.Count; i++)
        {
            var scan = (ushort)MapVirtualKey(modVks[i], MAPVK_VK_TO_VSC);
            if (scan == 0) return false;
            down[i].type = INPUT_KEYBOARD;
            down[i].U.ki = new KEYBDINPUT { wScan = scan, dwFlags = KEYEVENTF_SCANCODE };
            up[modVks.Count - 1 - i].type = INPUT_KEYBOARD;
            up[modVks.Count - 1 - i].U.ki = new KEYBDINPUT { wScan = scan, dwFlags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP };
        }

        if (SendInput((uint)down.Length, down, size) != down.Length)
        {
            SendInput((uint)up.Length, up, size);
            return false;
        }
        try
        {
            return action();
        }
        finally
        {
            SendInput((uint)up.Length, up, size);
        }
    }

    private static ushort ParseModifierVk(string s) => s.ToUpperInvariant() switch
    {
        "CTRL" or "CONTROL" or "LCTRL" => 0xA2, // VK_LCONTROL
        "SHIFT" or "LSHIFT"            => 0xA0, // VK_LSHIFT
        "ALT" or "LALT" or "MENU"      => 0xA4, // VK_LMENU
        _ => 0,
    };

    private static bool TryParseMouseButton(string s, out uint down, out uint up, out uint data)
    {
        down = up = data = 0;
        switch (s.ToUpperInvariant())
        {
            case "LMB" or "MOUSE1" or "LEFTCLICK":
                down = MOUSEEVENTF_LEFTDOWN; up = MOUSEEVENTF_LEFTUP; return true;
            case "RMB" or "MOUSE2" or "RIGHTCLICK":
                down = MOUSEEVENTF_RIGHTDOWN; up = MOUSEEVENTF_RIGHTUP; return true;
            case "MMB" or "MOUSE3" or "MIDDLECLICK":
                down = MOUSEEVENTF_MIDDLEDOWN; up = MOUSEEVENTF_MIDDLEUP; return true;
            case "MOUSE4" or "M4" or "XBUTTON1" or "MB4":
                down = MOUSEEVENTF_XDOWN; up = MOUSEEVENTF_XUP; data = XBUTTON1; return true;
            case "MOUSE5" or "M5" or "XBUTTON2" or "MB5":
                down = MOUSEEVENTF_XDOWN; up = MOUSEEVENTF_XUP; data = XBUTTON2; return true;
            default:
                return false;
        }
    }

    private static ushort ParseKeyVk(string s)
    {
        if (s.Length == 1)
        {
            var c = char.ToUpperInvariant(s[0]);
            if (c is >= 'A' and <= 'Z') return c;
            if (c is >= '0' and <= '9') return c;
            return c switch
            {
                '`' or '~' => 0xC0,
                '-' or '_' => 0xBD,
                '=' or '+' => 0xBB,
                '[' or '{' => 0xDB,
                ']' or '}' => 0xDD,
                '\\' or '|' => 0xDC,
                ';' or ':' => 0xBA,
                '\'' or '"' => 0xDE,
                ',' or '<' => 0xBC,
                '.' or '>' => 0xBE,
                '/' or '?' => 0xBF,
                _ => 0,
            };
        }
        return s.ToUpperInvariant() switch
        {
            "SPACE" or "SPACEBAR" => 0x20,
            "TAB"                 => 0x09,
            "CAPSLOCK" or "CAPS"  => 0x14,
            "ENTER" or "RETURN"   => 0x0D,
            "BACKSPACE" or "BACK" => 0x08,
            "F1"  => 0x70, "F2"  => 0x71, "F3"  => 0x72, "F4"  => 0x73,
            "F5"  => 0x74, "F6"  => 0x75, "F7"  => 0x76, "F8"  => 0x77,
            "F9"  => 0x78, "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,
            "NUM0" or "NUMPAD0" => 0x60, "NUM1" or "NUMPAD1" => 0x61, "NUM2" or "NUMPAD2" => 0x62,
            "NUM3" or "NUMPAD3" => 0x63, "NUM4" or "NUMPAD4" => 0x64, "NUM5" or "NUMPAD5" => 0x65,
            "NUM6" or "NUMPAD6" => 0x66, "NUM7" or "NUMPAD7" => 0x67, "NUM8" or "NUMPAD8" => 0x68,
            "NUM9" or "NUMPAD9" => 0x69,
            "INSERT" or "INS" => 0x2D, "DELETE" or "DEL" => 0x2E,
            "HOME" => 0x24, "END" => 0x23, "PAGEUP" or "PGUP" => 0x21, "PAGEDOWN" or "PGDN" => 0x22,
            "UP" => 0x26, "DOWN" => 0x28, "LEFT" => 0x25, "RIGHT" => 0x27,
            _ => 0,
        };
    }

    private static bool IsExtendedVk(ushort vk) => vk is
        0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E;
}
