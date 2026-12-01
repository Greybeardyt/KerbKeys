using System.Windows;
using System.Windows.Input;
using KerbKeys.App.ViewModels;
using KerbKeys.Hotkeys;
using Key = System.Windows.Input.Key;

namespace KerbKeys.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();

    private void HotkeyBox_OnGotFocus(object sender, RoutedEventArgs e) =>
        HotkeyBox.Tag = HotkeyBox.Text;

    private void HotkeyBox_OnLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel { Selected: { } row } && string.IsNullOrWhiteSpace(row.Hotkey))
        {
            row.Hotkey = HotkeyBox.Tag as string ?? "";
        }
    }

    private void HotkeyBox_OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm || vm.Selected is null)
        {
            return;
        }

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System)
        {
            return;
        }

        var mods = KeyMods.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= KeyMods.Ctrl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= KeyMods.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= KeyMods.Shift;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= KeyMods.Win;

        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0)
        {
            return;
        }

        vm.Selected.Hotkey = HotkeyChord.FromParts(mods, vk).Canonical;
    }
}
