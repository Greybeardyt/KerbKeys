using KerbKeys.Actions;

namespace KerbKeys.Config;

public sealed class AppConfig
{
    public int Version { get; set; } = 1;
    public string PanicHotkey { get; set; } = "ctrl+alt+pause";
    public string PauseHotkey { get; set; } = "ctrl+alt+p";
    public bool HardPause { get; set; }
    public bool StartWithWindows { get; set; }
    public int MaxMacroSteps { get; set; } = 50;
    public int MaxMacroRuntimeMs { get; set; } = 30_000;
    public int MaxMacroDepth { get; set; } = 4;
    public List<KeyBinding> Bindings { get; set; } = new();
}

public sealed class KeyBinding
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hotkey { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public AppAction? Action { get; set; }
}
