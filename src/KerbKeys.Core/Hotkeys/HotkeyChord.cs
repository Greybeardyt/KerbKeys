namespace KerbKeys.Hotkeys;

[Flags]
public enum KeyMods
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8
}

public readonly record struct HotkeyChord(KeyMods Mods, int VirtualKey, string Canonical)
{
    private static readonly Dictionary<string, int> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pause"] = 0x13,
        ["break"] = 0x13,
        ["enter"] = 0x0D,
        ["return"] = 0x0D,
        ["tab"] = 0x09,
        ["esc"] = 0x1B,
        ["escape"] = 0x1B,
        ["space"] = 0x20,
        ["spacebar"] = 0x20,
        ["backspace"] = 0x08,
        ["bs"] = 0x08,
        ["delete"] = 0x2E,
        ["del"] = 0x2E,
        ["insert"] = 0x2D,
        ["ins"] = 0x2D,
        ["home"] = 0x24,
        ["end"] = 0x23,
        ["pageup"] = 0x21,
        ["pgup"] = 0x21,
        ["pagedown"] = 0x22,
        ["pgdn"] = 0x22,
        ["left"] = 0x25,
        ["up"] = 0x26,
        ["right"] = 0x27,
        ["down"] = 0x28,
        ["printscreen"] = 0x2C,
        ["prtsc"] = 0x2C,
        ["apps"] = 0x5D,
        ["menu"] = 0x5D,
        ["plus"] = 0xBB,
        ["minus"] = 0xBD,
        ["comma"] = 0xBC,
        ["period"] = 0xBE,
        ["slash"] = 0xBF,
        ["semicolon"] = 0xBA,
        ["quote"] = 0xDE,
        ["bracketleft"] = 0xDB,
        ["bracketright"] = 0xDD,
        ["backslash"] = 0xDC,
        ["grave"] = 0xC0,
        ["oemtilde"] = 0xC0,
        ["capslock"] = 0x14,
        ["numlock"] = 0x90,
        ["scrolllock"] = 0x91,
        ["num0"] = 0x60,
        ["num1"] = 0x61,
        ["num2"] = 0x62,
        ["num3"] = 0x63,
        ["num4"] = 0x64,
        ["num5"] = 0x65,
        ["num6"] = 0x66,
        ["num7"] = 0x67,
        ["num8"] = 0x68,
        ["num9"] = 0x69,
        ["nummultiply"] = 0x6A,
        ["numadd"] = 0x6B,
        ["numsubtract"] = 0x6D,
        ["numdecimal"] = 0x6E,
        ["numdivide"] = 0x6F,
        ["media_play_pause"] = 0xB3,
        ["media_stop"] = 0xB2,
        ["media_next"] = 0xB0,
        ["media_prev"] = 0xB1,
        ["volume_mute"] = 0xAD,
        ["volume_down"] = 0xAE,
        ["volume_up"] = 0xAF,
    };

    private static readonly Dictionary<int, string> VkNames;

    static HotkeyChord()
    {
        VkNames = new Dictionary<int, string>();
        foreach (var (name, vk) in NamedKeys)
        {
            if (!VkNames.ContainsKey(vk))
            {
                VkNames[vk] = name;
            }
        }

        for (var i = 1; i <= 24; i++)
        {
            NamedKeys[$"f{i}"] = 0x6F + i;
            VkNames[0x6F + i] = $"f{i}";
        }
    }

    public bool IsEmpty => VirtualKey == 0;

    public static bool TryParse(string? text, out HotkeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var mods = KeyMods.None;
        int? vk = null;
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var part = raw.ToLowerInvariant();
            switch (part)
            {
                case "ctrl":
                case "control":
                case "ctl":
                    mods |= KeyMods.Ctrl;
                    continue;
                case "alt":
                case "menu":
                    mods |= KeyMods.Alt;
                    continue;
                case "shift":
                    mods |= KeyMods.Shift;
                    continue;
                case "win":
                case "windows":
                case "meta":
                case "cmd":
                    mods |= KeyMods.Win;
                    continue;
            }

            if (vk is not null)
            {
                return false;
            }

            if (!TryParseKey(part, out var parsed))
            {
                return false;
            }

            vk = parsed;
        }

        if (vk is null)
        {
            return false;
        }

        chord = FromParts(mods, vk.Value);
        return true;
    }

    public static HotkeyChord Parse(string text) =>
        TryParse(text, out var chord)
            ? chord
            : throw new FormatException($"Not a hotkey: '{text}'");

    public static HotkeyChord FromParts(KeyMods mods, int virtualKey) =>
        new(mods, virtualKey, Format(mods, virtualKey));

    public static bool TryParseKey(string part, out int virtualKey)
    {
        virtualKey = 0;
        if (NamedKeys.TryGetValue(part, out virtualKey))
        {
            return true;
        }

        if (part.Length == 1)
        {
            var ch = char.ToUpperInvariant(part[0]);
            if (ch is >= 'A' and <= 'Z')
            {
                virtualKey = ch;
                return true;
            }

            if (ch is >= '0' and <= '9')
            {
                virtualKey = ch;
                return true;
            }
        }

        return false;
    }

    public static string KeyName(int virtualKey)
    {
        if (VkNames.TryGetValue(virtualKey, out var named))
        {
            return named;
        }

        if (virtualKey is >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39)
        {
            return ((char)virtualKey).ToString().ToLowerInvariant();
        }

        return $"vk{virtualKey:X2}";
    }

    private static string Format(KeyMods mods, int virtualKey)
    {
        var parts = new List<string>(5);
        if (mods.HasFlag(KeyMods.Ctrl)) parts.Add("ctrl");
        if (mods.HasFlag(KeyMods.Alt)) parts.Add("alt");
        if (mods.HasFlag(KeyMods.Shift)) parts.Add("shift");
        if (mods.HasFlag(KeyMods.Win)) parts.Add("win");
        parts.Add(KeyName(virtualKey));
        return string.Join('+', parts);
    }
}
