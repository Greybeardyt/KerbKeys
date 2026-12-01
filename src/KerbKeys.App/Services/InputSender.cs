using KerbKeys.App.Native;
using KerbKeys.Hotkeys;

namespace KerbKeys.App.Services;

internal static class InputSender
{
    private static readonly int[] ModifierVks = { 0x10, 0x11, 0x12, 0x5B, 0x5C }; // shift, ctrl, alt, lwin, rwin

    public static void ReleaseHeldModifiers()
    {
        var inputs = new List<NativeMethods.INPUT>();
        foreach (var vk in ModifierVks)
        {
            if ((NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                inputs.Add(Key(vk, up: true));
            }
        }

        Send(inputs);
    }

    public static void SendChord(HotkeyChord chord)
    {
        ReleaseHeldModifiers();
        var downs = new List<NativeMethods.INPUT>();
        var ups = new List<NativeMethods.INPUT>();
        if (chord.Mods.HasFlag(KeyMods.Ctrl)) { downs.Add(Key(0x11, false)); ups.Add(Key(0x11, true)); }
        if (chord.Mods.HasFlag(KeyMods.Alt)) { downs.Add(Key(0x12, false)); ups.Add(Key(0x12, true)); }
        if (chord.Mods.HasFlag(KeyMods.Shift)) { downs.Add(Key(0x10, false)); ups.Add(Key(0x10, true)); }
        if (chord.Mods.HasFlag(KeyMods.Win)) { downs.Add(Key(0x5B, false)); ups.Add(Key(0x5B, true)); }
        downs.Add(Key(chord.VirtualKey, false));
        ups.Add(Key(chord.VirtualKey, true));
        ups.Reverse();
        var all = new List<NativeMethods.INPUT>(downs.Count + ups.Count);
        all.AddRange(downs);
        all.AddRange(ups);
        Send(all);
    }

    public static void SendUnicode(string text)
    {
        ReleaseHeldModifiers();
        var inputs = new List<NativeMethods.INPUT>(text.Length * 2);
        foreach (var ch in text)
        {
            if (ch == '\n')
            {
                inputs.Add(Key(0x0D, false));
                inputs.Add(Key(0x0D, true));
                continue;
            }

            if (ch == '\r')
            {
                continue;
            }

            inputs.Add(Unicode(ch, false));
            inputs.Add(Unicode(ch, true));
        }

        Send(inputs);
    }

    public static void ClickScreen(int x, int y)
    {
        NativeMethods.SetCursorPos(x, y);
        Send(new[]
        {
            Mouse(NativeMethods.MouseeventfLeftdown),
            Mouse(NativeMethods.MouseeventfLeftup)
        });
    }

    private static NativeMethods.INPUT Key(int vk, bool up)
    {
        var scan = (ushort)NativeMethods.MapVirtualKey((uint)vk, 0);
        var flags = NativeMethods.KeyeventfScancode | (up ? NativeMethods.KeyeventfKeyup : 0u);
        if (IsExtended(vk))
        {
            flags |= NativeMethods.KeyeventfExtendedkey;
        }

        return new NativeMethods.INPUT
        {
            Type = NativeMethods.InputKeyboard,
            Data = new NativeMethods.InputUnion
            {
                Keyboard = new NativeMethods.KEYBDINPUT
                {
                    Vk = 0,
                    Scan = scan,
                    Flags = flags
                }
            }
        };
    }

    private static NativeMethods.INPUT Unicode(char ch, bool up) => new()
    {
        Type = NativeMethods.InputKeyboard,
        Data = new NativeMethods.InputUnion
        {
            Keyboard = new NativeMethods.KEYBDINPUT
            {
                Vk = 0,
                Scan = ch,
                Flags = NativeMethods.KeyeventfUnicode | (up ? NativeMethods.KeyeventfKeyup : 0u)
            }
        }
    };

    private static NativeMethods.INPUT Mouse(uint flags) => new()
    {
        Type = NativeMethods.InputMouse,
        Data = new NativeMethods.InputUnion
        {
            Mouse = new NativeMethods.MOUSEINPUT { Flags = flags }
        }
    };

    private static bool IsExtended(int vk) => vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E or 0x5B or 0x5C or 0xA3 or 0xA5;

    private static void Send(IReadOnlyList<NativeMethods.INPUT> inputs)
    {
        if (inputs.Count == 0)
        {
            return;
        }

        var array = inputs.ToArray();
        NativeMethods.SendInput((uint)array.Length, array, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());
    }
}
