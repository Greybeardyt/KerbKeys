using System.Text.Json.Serialization;

namespace KerbKeys.Actions;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(LaunchAction), "launch")]
[JsonDerivedType(typeof(FocusOrLaunchAction), "focusOrLaunch")]
[JsonDerivedType(typeof(ToggleAppAction), "toggleApp")]
[JsonDerivedType(typeof(CloseAction), "close")]
[JsonDerivedType(typeof(RunExeAction), "runExe")]
[JsonDerivedType(typeof(KeysAction), "keys")]
[JsonDerivedType(typeof(TextAction), "text")]
[JsonDerivedType(typeof(DelayAction), "delay")]
[JsonDerivedType(typeof(UiaClickAction), "uiaClick")]
[JsonDerivedType(typeof(ImageClickAction), "imageClick")]
[JsonDerivedType(typeof(ClickAtAction), "clickAt")]
[JsonDerivedType(typeof(MacroAction), "macro")]
public abstract class AppAction
{
    [JsonIgnore]
    public abstract string Type { get; }
}

public sealed class LaunchAction : AppAction
{
    public override string Type => "launch";
    public string? Path { get; set; }
    public string? Args { get; set; }
    public string? WorkingDir { get; set; }
}

public sealed class FocusOrLaunchAction : AppAction
{
    public override string Type => "focusOrLaunch";
    public string? ProcessName { get; set; }
    public string? WindowTitle { get; set; }
    public string? Path { get; set; }
    public string? Args { get; set; }
}

public sealed class ToggleAppAction : AppAction
{
    public override string Type => "toggleApp";
    public string? ProcessName { get; set; }
    public string? WindowTitle { get; set; }
    public string? Path { get; set; }
    public string? Args { get; set; }
}

public sealed class CloseAction : AppAction
{
    public override string Type => "close";
    public string? ProcessName { get; set; }
    public string Mode { get; set; } = "graceful";
}

public sealed class RunExeAction : AppAction
{
    public override string Type => "runExe";
    public string? Path { get; set; }
    public string? Args { get; set; }
    public bool Hidden { get; set; }
    public bool WaitForExit { get; set; }
}

public sealed class KeysAction : AppAction
{
    public override string Type => "keys";
    public string? Sequence { get; set; }
}

public sealed class TextAction : AppAction
{
    public override string Type => "text";
    public string? Value { get; set; }
}

public sealed class DelayAction : AppAction
{
    public override string Type => "delay";
    public int Ms { get; set; }
}

public sealed class UiaClickAction : AppAction
{
    public override string Type => "uiaClick";
    public string? Window { get; set; }
    public string? AutomationId { get; set; }
    public string? Name { get; set; }
    public string? ControlType { get; set; }
    public AppAction? Fallback { get; set; }
}

public sealed class ImageClickAction : AppAction
{
    public override string Type => "imageClick";
    public string? Template { get; set; }
    public string? Region { get; set; }
    public double Threshold { get; set; } = 0.8;
}

public sealed class ClickAtAction : AppAction
{
    public override string Type => "clickAt";
    public int X { get; set; }
    public int Y { get; set; }
    public string RelativeTo { get; set; } = "window";
    public string? Window { get; set; }
}

public sealed class MacroAction : AppAction
{
    public override string Type => "macro";
    public List<AppAction> Steps { get; set; } = new();
}
