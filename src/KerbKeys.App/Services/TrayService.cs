using System.Drawing;
using System.IO;
using KerbKeys.Engine;
using WpfApp = System.Windows.Application;

namespace KerbKeys.App.Services;

internal sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _active;
    private readonly Icon _paused;
    private readonly Icon _error;
    private readonly ToolStripMenuItem _pauseItem;

    public TrayService()
    {
        _active = LoadIcon("status-active.ico");
        _paused = LoadIcon("status-paused.ico");
        _error = LoadIcon("status-error.ico");
        _pauseItem = new ToolStripMenuItem("Pause hotkeys") { Name = "pause" };
        _pauseItem.Click += (_, _) => PauseClicked?.Invoke();

        var menu = new ContextMenuStrip();
        var open = new ToolStripMenuItem("Open KerbKeys");
        open.Click += (_, _) => OpenClicked?.Invoke();
        var reload = new ToolStripMenuItem("Reload config");
        reload.Click += (_, _) => ReloadClicked?.Invoke();
        var quit = new ToolStripMenuItem("Quit");
        quit.Click += (_, _) => QuitClicked?.Invoke();
        menu.Items.Add(open);
        menu.Items.Add(_pauseItem);
        menu.Items.Add(reload);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(quit);

        _icon = new NotifyIcon
        {
            Icon = _active,
            Visible = true,
            Text = "KerbKeys — active",
            ContextMenuStrip = menu
        };
        _icon.DoubleClick += (_, _) => OpenClicked?.Invoke();
    }

    public event Action? OpenClicked;
    public event Action? PauseClicked;
    public event Action? ReloadClicked;
    public event Action? QuitClicked;

    public void SetHealth(AppHealth health, bool paused)
    {
        _icon.Icon = health switch
        {
            AppHealth.Error => _error,
            AppHealth.Paused => _paused,
            _ => _active
        };
        _icon.Text = health switch
        {
            AppHealth.Error => "KerbKeys — fault",
            AppHealth.Paused => "KerbKeys — paused",
            _ => "KerbKeys — active"
        };
        _pauseItem.Text = paused ? "Resume hotkeys" : "Pause hotkeys";
        _pauseItem.Checked = paused;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _active.Dispose();
        _paused.Dispose();
        _error.Dispose();
    }

    private static Icon LoadIcon(string name)
    {
        var uri = new Uri($"pack://application:,,,/Assets/{name}", UriKind.Absolute);
        var streamInfo = WpfApp.GetResourceStream(uri)
                         ?? throw new InvalidOperationException($"Missing icon {name}");
        using var stream = streamInfo.Stream;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        using var temp = new Icon(copy);
        return (Icon)temp.Clone();
    }
}
