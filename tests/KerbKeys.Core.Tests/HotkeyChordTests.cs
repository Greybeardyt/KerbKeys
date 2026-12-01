using KerbKeys.Hotkeys;
using Xunit;

namespace KerbKeys.Tests;

public class HotkeyChordTests
{
    [Theory]
    [InlineData("ctrl+alt+g", KeyMods.Ctrl | KeyMods.Alt, 0x47, "ctrl+alt+g")]
    [InlineData("WIN+ALT+T", KeyMods.Win | KeyMods.Alt, 0x54, "alt+win+t")]
    [InlineData("ctrl+alt+pause", KeyMods.Ctrl | KeyMods.Alt, 0x13, "ctrl+alt+pause")]
    [InlineData("shift+f12", KeyMods.Shift, 0x7B, "shift+f12")]
    [InlineData("enter", KeyMods.None, 0x0D, "enter")]
    public void Parse_canonicalizes(string input, KeyMods mods, int vk, string canonical)
    {
        Assert.True(HotkeyChord.TryParse(input, out var chord));
        Assert.Equal(mods, chord.Mods);
        Assert.Equal(vk, chord.VirtualKey);
        Assert.Equal(canonical, chord.Canonical);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ctrl+alt")]
    [InlineData("ctrl+alt+g+h")]
    [InlineData("ctrl+notakey")]
    public void Parse_rejects_invalid(string input) => Assert.False(HotkeyChord.TryParse(input, out _));
}
