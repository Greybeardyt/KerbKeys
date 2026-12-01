using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using KerbKeys.App.Native;
using KerbKeys.Hotkeys;

namespace KerbKeys.App.Services;

public sealed class WindowsHotkeyRegistrar : IHotkeyRegistrar
{
    private readonly HwndSource _source;
    private readonly HashSet<int> _ids = new();

    public WindowsHotkeyRegistrar(HwndSource source)
    {
        _source = source;
    }

    public IntPtr Handle => _source.Handle;

    public bool Register(int id, HotkeyChord chord, out string? error)
    {
        Unregister(id);
        var mods = NativeMethods.ModNoRepeat;
        if (chord.Mods.HasFlag(KeyMods.Alt)) mods |= NativeMethods.ModAlt;
        if (chord.Mods.HasFlag(KeyMods.Ctrl)) mods |= NativeMethods.ModControl;
        if (chord.Mods.HasFlag(KeyMods.Shift)) mods |= NativeMethods.ModShift;
        if (chord.Mods.HasFlag(KeyMods.Win)) mods |= NativeMethods.ModWin;

        if (!NativeMethods.RegisterHotKey(_source.Handle, id, mods, (uint)chord.VirtualKey))
        {
            var code = Marshal.GetLastWin32Error();
            error = $"RegisterHotKey({chord.Canonical}) failed: {new Win32Exception(code).Message}";
            return false;
        }

        _ids.Add(id);
        error = null;
        return true;
    }

    public void Unregister(int id)
    {
        if (_ids.Remove(id))
        {
            NativeMethods.UnregisterHotKey(_source.Handle, id);
        }
    }

    public void UnregisterAll()
    {
        foreach (var id in _ids.ToArray())
        {
            NativeMethods.UnregisterHotKey(_source.Handle, id);
        }

        _ids.Clear();
    }

    public void Dispose() => UnregisterAll();
}
