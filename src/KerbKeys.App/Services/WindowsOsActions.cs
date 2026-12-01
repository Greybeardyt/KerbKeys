using System.Diagnostics;
using System.Windows.Automation;
using KerbKeys.Actions;
using KerbKeys.Engine;
using KerbKeys.Hotkeys;
using KerbKeys.Logging;
using KerbKeys.Paths;
using KerbKeys.App.Native;

namespace KerbKeys.App.Services;

public sealed class WindowsOsActions : IOsActions
{
    private readonly AppLog _log;

    public WindowsOsActions(AppLog log) => _log = log;

    public Task LaunchAsync(LaunchAction action, CancellationToken cancellationToken)
    {
        Start(action.Path, action.Args, action.WorkingDir, hidden: false);
        return Task.CompletedTask;
    }

    public async Task FocusOrLaunchAsync(FocusOrLaunchAction action, CancellationToken cancellationToken)
    {
        if (await TryFocusExisting(action.ProcessName, action.WindowTitle, cancellationToken))
        {
            return;
        }

        Start(action.Path, action.Args, workingDir: null, hidden: false);
        await WaitForWindow(action.ProcessName, action.WindowTitle, cancellationToken);
    }

    public async Task ToggleAppAsync(ToggleAppAction action, CancellationToken cancellationToken)
    {
        if (WindowFinder.IsForegroundProcess(action.ProcessName))
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            NativeMethods.ShowWindow(hwnd, NativeMethods.SwMinimize);
            _log.Info($"Minimized {action.ProcessName}");
            return;
        }

        await FocusOrLaunchAsync(new FocusOrLaunchAction
        {
            ProcessName = action.ProcessName,
            WindowTitle = action.WindowTitle,
            Path = action.Path,
            Args = action.Args
        }, cancellationToken);
    }

    public Task CloseAsync(CloseAction action, CancellationToken cancellationToken)
    {
        var process = WindowFinder.FindProcess(action.ProcessName, null);
        if (process is null)
        {
            _log.Warn($"close: process '{action.ProcessName}' not running");
            return Task.CompletedTask;
        }

        if (string.Equals(action.Mode, "kill", StringComparison.OrdinalIgnoreCase))
        {
            process.Kill();
            _log.Info($"Killed {process.ProcessName} ({process.Id})");
        }
        else if (process.MainWindowHandle != IntPtr.Zero)
        {
            NativeMethods.PostMessage(process.MainWindowHandle, NativeMethods.WmClose, IntPtr.Zero, IntPtr.Zero);
            _log.Info($"WM_CLOSE {process.ProcessName}");
        }
        else
        {
            process.CloseMainWindow();
            _log.Info($"CloseMainWindow {process.ProcessName}");
        }

        return Task.CompletedTask;
    }

    public Task RunExeAsync(RunExeAction action, CancellationToken cancellationToken)
    {
        var process = Start(action.Path, action.Args, workingDir: null, action.Hidden);
        if (action.WaitForExit && process is not null)
        {
            process.WaitForExit();
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Task.CompletedTask;
    }

    public Task SendKeysAsync(KeysAction action, CancellationToken cancellationToken)
    {
        if (!HotkeyChord.TryParse(action.Sequence, out var chord))
        {
            throw new InvalidOperationException($"Cannot send keys '{action.Sequence}'.");
        }

        InputSender.SendChord(chord);
        _log.Info($"Sent keys {chord.Canonical}");
        return Task.CompletedTask;
    }

    public Task SendTextAsync(TextAction action, CancellationToken cancellationToken)
    {
        InputSender.SendUnicode(action.Value ?? "");
        _log.Info($"Typed {action.Value?.Length ?? 0} char(s)");
        return Task.CompletedTask;
    }

    public Task UiaClickAsync(UiaClickAction action, CancellationToken cancellationToken)
    {
        var window = FindAutomationWindow(action.Window);
        if (window is null)
        {
            throw new InvalidOperationException($"UIA window '{action.Window}' not found.");
        }

        Condition condition = Condition.TrueCondition;
        if (!string.IsNullOrWhiteSpace(action.AutomationId))
        {
            condition = new PropertyCondition(AutomationElement.AutomationIdProperty, action.AutomationId);
        }
        else if (!string.IsNullOrWhiteSpace(action.Name))
        {
            condition = new PropertyCondition(AutomationElement.NameProperty, action.Name, PropertyConditionFlags.IgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(action.ControlType) &&
            TryControlType(action.ControlType, out var ct))
        {
            condition = new AndCondition(condition, new PropertyCondition(AutomationElement.ControlTypeProperty, ct));
        }

        var element = window.FindFirst(TreeScope.Descendants, condition)
                      ?? window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, action.Name ?? "", PropertyConditionFlags.IgnoreCase));
        if (element is null)
        {
            throw new InvalidOperationException($"UIA element '{action.Name ?? action.AutomationId}' not found in '{action.Window}'.");
        }

        if (element.TryGetCurrentPattern(TogglePattern.Pattern, out var toggleObj) &&
            toggleObj is TogglePattern toggle)
        {
            var state = toggle.Current.ToggleState;
            _log.Info($"UIA toggle '{element.Current.Name}' is {state}");
            if (state != ToggleState.On)
            {
                toggle.Toggle();
            }

            return Task.CompletedTask;
        }

        if (element.TryGetCurrentPattern(InvokePattern.Pattern, out var invokeObj) &&
            invokeObj is InvokePattern invoke)
        {
            invoke.Invoke();
            _log.Info($"UIA invoke '{element.Current.Name}'");
            return Task.CompletedTask;
        }

        var rect = element.Current.BoundingRectangle;
        if (rect.IsEmpty)
        {
            throw new InvalidOperationException("UIA element has no invoke/toggle pattern and no bounding rect.");
        }

        InputSender.ClickScreen((int)rect.Left + (int)rect.Width / 2, (int)rect.Top + (int)rect.Height / 2);
        _log.Info($"UIA click fallback at {rect}");
        return Task.CompletedTask;
    }

    public Task ImageClickAsync(ImageClickAction action, CancellationToken cancellationToken)
    {
        _log.Warn($"imageClick is not in this slice (template '{action.Template}'). Capture a UIA selector instead.");
        throw new NotSupportedException("imageClick is deferred until the Grok Bot spike (M3).");
    }

    public Task ClickAtAsync(ClickAtAction action, CancellationToken cancellationToken)
    {
        var x = action.X;
        var y = action.Y;
        if (string.Equals(action.RelativeTo, "window", StringComparison.OrdinalIgnoreCase))
        {
            var hwnd = WindowFinder.FindWindowByTitle(action.Window ?? "");
            if (hwnd == IntPtr.Zero)
            {
                throw new InvalidOperationException($"clickAt window '{action.Window}' not found.");
            }

            var pt = new NativeMethods.POINT { X = action.X, Y = action.Y };
            NativeMethods.ClientToScreen(hwnd, ref pt);
            x = pt.X;
            y = pt.Y;
        }

        InputSender.ClickScreen(x, y);
        _log.Info($"Clicked at {x},{y}");
        return Task.CompletedTask;
    }

    private Process? Start(string? path, string? args, string? workingDir, bool hidden)
    {
        var expanded = EnvPath.Expand(path);
        if (string.IsNullOrWhiteSpace(expanded))
        {
            throw new InvalidOperationException("Executable path is empty.");
        }

        var psi = new ProcessStartInfo
        {
            FileName = expanded,
            Arguments = args ?? "",
            UseShellExecute = !hidden,
            WorkingDirectory = string.IsNullOrWhiteSpace(workingDir) ? "" : EnvPath.Expand(workingDir)
        };
        if (hidden)
        {
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
        }

        var process = Process.Start(psi);
        _log.Info($"Started {expanded}");
        return process;
    }

    private async Task<bool> TryFocusExisting(string? processName, string? windowTitle, CancellationToken cancellationToken)
    {
        for (var i = 0; i < 8; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var process = WindowFinder.FindProcess(processName, windowTitle);
            var hwnd = process?.MainWindowHandle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero && !string.IsNullOrWhiteSpace(windowTitle))
            {
                hwnd = WindowFinder.FindWindowByTitle(windowTitle);
            }

            if (hwnd != IntPtr.Zero && WindowFinder.TryFocus(hwnd))
            {
                _log.Info($"Focused {processName ?? windowTitle}");
                if (!IsForegroundLikely(hwnd))
                {
                    _log.Warn("Foreground switch may have been blocked (UIPI: cannot focus an elevated window unless KerbKeys is elevated).");
                }

                return true;
            }

            await Task.Delay(80, cancellationToken);
        }

        return false;
    }

    private async Task WaitForWindow(string? processName, string? windowTitle, CancellationToken cancellationToken)
    {
        for (var i = 0; i < 25; i++)
        {
            if (await TryFocusExisting(processName, windowTitle, cancellationToken))
            {
                return;
            }

            await Task.Delay(100, cancellationToken);
        }

        _log.Warn($"Window for {processName ?? windowTitle} did not appear in time.");
    }

    private static bool IsForegroundLikely(IntPtr hwnd) => NativeMethods.GetForegroundWindow() == hwnd;

    private static AutomationElement? FindAutomationWindow(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var hwnd = WindowFinder.FindWindowByTitle(title);
        if (hwnd != IntPtr.Zero)
        {
            try
            {
                return AutomationElement.FromHandle(hwnd);
            }
            catch (ElementNotAvailableException)
            {
                // fall through
            }
        }

        return AutomationElement.RootElement.FindFirst(
            TreeScope.Children,
            new PropertyCondition(AutomationElement.NameProperty, title, PropertyConditionFlags.IgnoreCase));
    }

    private static bool TryControlType(string name, out ControlType type)
    {
        type = name.ToLowerInvariant() switch
        {
            "button" => ControlType.Button,
            "edit" => ControlType.Edit,
            "menuitem" => ControlType.MenuItem,
            "hyperlink" => ControlType.Hyperlink,
            "pane" => ControlType.Pane,
            "window" => ControlType.Window,
            "checkbox" => ControlType.CheckBox,
            "tabitem" => ControlType.TabItem,
            "listitem" => ControlType.ListItem,
            "text" => ControlType.Text,
            "document" => ControlType.Document,
            _ => null!
        };
        return type is not null;
    }
}
