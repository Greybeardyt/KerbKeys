using KerbKeys.Actions;
using KerbKeys.Hotkeys;

namespace KerbKeys.Config;

public sealed record BindingIssue(string BindingId, string Message);

public static class ConfigValidator
{
    public static IReadOnlyList<BindingIssue> Validate(AppConfig config)
    {
        var issues = new List<BindingIssue>();
        if (config.Version != 1)
        {
            issues.Add(new BindingIssue("*", $"Unsupported config version {config.Version}."));
        }

        if (!HotkeyChord.TryParse(config.PauseHotkey, out _))
        {
            issues.Add(new BindingIssue("*", $"Invalid pauseHotkey '{config.PauseHotkey}'."));
        }

        if (!HotkeyChord.TryParse(config.PanicHotkey, out _))
        {
            issues.Add(new BindingIssue("*", $"Invalid panicHotkey '{config.PanicHotkey}'."));
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hotkeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var binding in config.Bindings)
        {
            var id = string.IsNullOrWhiteSpace(binding.Id) ? "(missing-id)" : binding.Id;
            if (string.IsNullOrWhiteSpace(binding.Id))
            {
                issues.Add(new BindingIssue(id, "Binding id is required."));
            }
            else if (!ids.Add(binding.Id))
            {
                issues.Add(new BindingIssue(id, "Duplicate binding id."));
            }

            if (string.IsNullOrWhiteSpace(binding.Name))
            {
                issues.Add(new BindingIssue(id, "Binding name is required."));
            }

            if (!HotkeyChord.TryParse(binding.Hotkey, out var chord))
            {
                issues.Add(new BindingIssue(id, $"Invalid hotkey '{binding.Hotkey}'."));
            }
            else if (!hotkeys.Add(chord.Canonical))
            {
                issues.Add(new BindingIssue(id, $"Hotkey '{chord.Canonical}' is already used."));
            }

            if (binding.Action is null)
            {
                issues.Add(new BindingIssue(id, "Action is required."));
            }
            else
            {
                ValidateAction(id, binding.Action, issues, 0, config.MaxMacroDepth);
            }
        }

        return issues;
    }

    private static void ValidateAction(string id, AppAction action, List<BindingIssue> issues, int depth, int maxDepth)
    {
        switch (action)
        {
            case LaunchAction launch when string.IsNullOrWhiteSpace(launch.Path):
                issues.Add(new BindingIssue(id, "launch.path is required."));
                break;
            case FocusOrLaunchAction focus when string.IsNullOrWhiteSpace(focus.Path) && string.IsNullOrWhiteSpace(focus.ProcessName) && string.IsNullOrWhiteSpace(focus.WindowTitle):
                issues.Add(new BindingIssue(id, "focusOrLaunch needs processName, windowTitle, or path."));
                break;
            case ToggleAppAction toggle when string.IsNullOrWhiteSpace(toggle.Path) && string.IsNullOrWhiteSpace(toggle.ProcessName) && string.IsNullOrWhiteSpace(toggle.WindowTitle):
                issues.Add(new BindingIssue(id, "toggleApp needs processName, windowTitle, or path."));
                break;
            case CloseAction close when string.IsNullOrWhiteSpace(close.ProcessName):
                issues.Add(new BindingIssue(id, "close.processName is required."));
                break;
            case RunExeAction run when string.IsNullOrWhiteSpace(run.Path):
                issues.Add(new BindingIssue(id, "runExe.path is required."));
                break;
            case KeysAction keys when string.IsNullOrWhiteSpace(keys.Sequence):
                issues.Add(new BindingIssue(id, "keys.sequence is required."));
                break;
            case KeysAction keys when !HotkeyChord.TryParse(keys.Sequence, out _):
                issues.Add(new BindingIssue(id, $"keys.sequence '{keys.Sequence}' is not a key combo."));
                break;
            case TextAction text when text.Value is null:
                issues.Add(new BindingIssue(id, "text.value is required."));
                break;
            case DelayAction delay when delay.Ms < 0:
                issues.Add(new BindingIssue(id, "delay.ms cannot be negative."));
                break;
            case UiaClickAction uia when string.IsNullOrWhiteSpace(uia.Window) || (string.IsNullOrWhiteSpace(uia.Name) && string.IsNullOrWhiteSpace(uia.AutomationId)):
                issues.Add(new BindingIssue(id, "uiaClick needs window plus name or automationId."));
                break;
            case ImageClickAction image when string.IsNullOrWhiteSpace(image.Template):
                issues.Add(new BindingIssue(id, "imageClick.template is required."));
                break;
            case MacroAction macro:
                if (depth >= maxDepth)
                {
                    issues.Add(new BindingIssue(id, "Macro nesting is too deep."));
                    break;
                }

                foreach (var step in macro.Steps)
                {
                    ValidateAction(id, step, issues, depth + 1, maxDepth);
                }

                break;
        }

        if (action is UiaClickAction { Fallback: { } fallback })
        {
            ValidateAction(id, fallback, issues, depth + 1, maxDepth);
        }
    }
}
