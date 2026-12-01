using System.Diagnostics;
using System.Text;
using KerbKeys.App.Native;

namespace KerbKeys.App.Services;

internal static class WindowFinder
{
    public static Process? FindProcess(string? processName, string? windowTitle)
    {
        if (!string.IsNullOrWhiteSpace(processName))
        {
            var name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? processName[..^4]
                : processName;
            foreach (var process in Process.GetProcessesByName(name))
            {
                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    return process;
                }
            }

            var leftover = Process.GetProcessesByName(name).FirstOrDefault();
            if (leftover is not null)
            {
                return leftover;
            }
        }

        if (!string.IsNullOrWhiteSpace(windowTitle))
        {
            var hwnd = FindWindowByTitle(windowTitle);
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
                try
                {
                    return Process.GetProcessById((int)pid);
                }
                catch (ArgumentException)
                {
                    return null;
                }
            }
        }

        return null;
    }

    public static IntPtr FindWindowByTitle(string title)
    {
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                return true;
            }

            var sb = new StringBuilder(512);
            NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
            var text = sb.ToString();
            if (text.Equals(title, StringComparison.OrdinalIgnoreCase) ||
                text.Contains(title, StringComparison.OrdinalIgnoreCase))
            {
                found = hwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool TryFocus(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        if (NativeMethods.IsIconic(hwnd))
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SwRestore);
        }
        else
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SwShow);
        }

        var foreground = NativeMethods.GetForegroundWindow();
        NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var targetThread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var current = NativeMethods.GetCurrentThreadId();
        var attached = NativeMethods.AttachThreadInput(current, targetThread, true);
        try
        {
            NativeMethods.BringWindowToTop(hwnd);
            return NativeMethods.SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(current, targetThread, false);
            }
        }
    }

    public static bool IsForegroundProcess(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        var name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
