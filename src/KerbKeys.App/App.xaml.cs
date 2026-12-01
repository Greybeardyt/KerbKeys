using System.Windows;
using KerbKeys.App.Services;

namespace KerbKeys.App;

public partial class App : System.Windows.Application
{
    private KerbKeysHost? _host;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!SingleInstance.TryAcquire())
        {
            System.Windows.MessageBox.Show("KerbKeys is already running (tray).", "KerbKeys", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            _host?.Log.Error("UI exception", args.Exception);
            args.Handled = true;
        };

        _host = new KerbKeysHost(Dispatcher);
        _host.Start();
        _host.OpenWindowRequested += ShowMain;
        _host.QuitRequested += Shutdown;
        if (_host.IsFirstRun)
        {
            ShowMain();
        }
    }

    private void ShowMain()
    {
        if (_window is null)
        {
            _window = new MainWindow(_host!.ViewModel);
            _window.Closing += (_, args) =>
            {
                args.Cancel = true;
                _window.Hide();
            };
        }

        _window.Show();
        _window.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        SingleInstance.Release();
        base.OnExit(e);
    }
}
