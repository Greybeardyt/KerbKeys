using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using KerbKeys.App.Native;
using KerbKeys.App.ViewModels;
using KerbKeys.Config;
using KerbKeys.Engine;
using KerbKeys.Hotkeys;

namespace KerbKeys.App.Services;

public sealed class KerbKeysHost : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private HwndSource? _hwnd;
    private WindowsHotkeyRegistrar? _registrar;
    private readonly HotkeyRegistration _map = new();
    private TrayService? _tray;
    private bool _firstRun;

    public KerbKeysHost(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        ViewModel = new MainViewModel(dispatcher);
        Log = ViewModel.Log;
        Store = new ConfigStore(ConfigStore.DefaultPath(), Log);
        Safety = new SafetyGuard();
        Engine = new ActionEngine(new WindowsOsActions(Log), Safety, Log);
        ViewModel.AttachLog();
        ViewModel.SaveRequested += SaveFromUi;
        ViewModel.ReloadRequested += () => Store.ReloadFromDisk();
        ViewModel.PauseRequested += () => SetPaused(!Safety.Paused);
        ViewModel.RunRequested += () => _ = RunSelectedAsync();
        ViewModel.OpenConfigRequested += OpenConfigFolder;
        Store.Reloaded += cfg => _dispatcher.BeginInvoke(() => ApplyConfig(cfg, rebind: true));
        Safety.Changed += () => _dispatcher.BeginInvoke(UpdateHealth);
    }

    public MainViewModel ViewModel { get; }
    public ConfigStore Store { get; }
    public SafetyGuard Safety { get; }
    public ActionEngine Engine { get; }
    public KerbKeys.Logging.AppLog Log { get; }
    public bool IsFirstRun => _firstRun;

    public void Start()
    {
        _firstRun = !File.Exists(Store.FilePath);
        var seed = ReadSeedConfig();
        Store.LoadOrCreate(seed);
        Store.Watch();

        _hwnd = new HwndSource(new HwndSourceParameters("KerbKeysHotkeys")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        });
        _hwnd.AddHook(WndProc);
        _registrar = new WindowsHotkeyRegistrar(_hwnd);

        _tray = new TrayService();
        _tray.OpenClicked += () => OpenWindowRequested?.Invoke();
        _tray.PauseClicked += () => SetPaused(!Safety.Paused);
        _tray.ReloadClicked += () => Store.ReloadFromDisk();
        _tray.QuitClicked += () => QuitRequested?.Invoke();

        ApplyConfig(Store.Current, rebind: true);
        Log.Info("KerbKeys online. Pause: " + Store.Current.PauseHotkey + "  Panic: " + Store.Current.PanicHotkey);
    }

    public event Action? OpenWindowRequested;
    public event Action? QuitRequested;

    public void SetPaused(bool paused)
    {
        Safety.SetPaused(paused);
        RebindHotkeys();
        Log.Info(paused ? "Paused — bindings unregistered." : "Resumed — bindings armed.");
    }

    private void ApplyConfig(AppConfig config, bool rebind)
    {
        ViewModel.LoadFrom(config, Store.LastIssues, Store.FilePath);
        try
        {
            StartupRegistration.Apply(config.StartWithWindows);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not update HKCU Run key: " + ex.Message);
        }

        if (Store.LastIssues.Count > 0)
        {
            Safety.SetError($"{Store.LastIssues.Count} config issue(s)");
        }
        else
        {
            Safety.ClearError();
        }

        if (rebind)
        {
            RebindHotkeys();
        }

        UpdateHealth();
    }

    private void SaveFromUi()
    {
        try
        {
            var config = ViewModel.ToConfig(Store.Current);
            Store.Save(config);
            ApplyConfig(config, rebind: true);
            Log.Info("Config saved.");
        }
        catch (Exception ex)
        {
            Log.Error("Save failed", ex);
            System.Windows.MessageBox.Show(ex.Message, "KerbKeys", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RebindHotkeys()
    {
        if (_registrar is null)
        {
            return;
        }

        _registrar.UnregisterAll();
        _map.Clear();
        var config = Store.Current;
        var paused = Safety.Paused;

        if (!paused || !config.HardPause)
        {
            RegisterSpecial(HotkeyRegistration.PauseId, config.PauseHotkey, "pause");
            RegisterSpecial(HotkeyRegistration.PanicId, config.PanicHotkey, "panic");
        }

        if (!paused)
        {
            var issues = Store.LastIssues.Select(i => i.BindingId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var armed = _map.RegisterBindings(
                _registrar,
                config.Bindings
                    .Where(b => b.Enabled && !issues.Contains(b.Id))
                    .Select(b => (b.Id, b.Hotkey, b.Enabled)),
                out var errors);
            foreach (var error in errors)
            {
                Log.Warn(error);
            }

            Log.Info($"Armed {armed} binding hotkey(s).");
        }
        else
        {
            Log.Info(config.HardPause
                ? "Hard pause: only the tray can resume."
                : "Soft pause: pause/panic hotkeys remain.");
        }
    }

    private void RegisterSpecial(int id, string hotkey, string name)
    {
        if (!HotkeyChord.TryParse(hotkey, out var chord))
        {
            Log.Warn($"Cannot register {name} hotkey '{hotkey}'.");
            return;
        }

        if (!_registrar!.Register(id, chord, out var error))
        {
            Log.Warn(error ?? $"Failed to register {name}.");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != NativeMethods.WmHotkey)
        {
            return IntPtr.Zero;
        }

        var id = wParam.ToInt32();
        handled = true;
        _ = _dispatcher.InvokeAsync(() => HandleHotkey(id));
        return IntPtr.Zero;
    }

    private void HandleHotkey(int id)
    {
        if (id == HotkeyRegistration.PanicId)
        {
            Engine.Panic();
            return;
        }

        if (id == HotkeyRegistration.PauseId)
        {
            SetPaused(!Safety.Paused);
            return;
        }

        if (Safety.Paused || Engine.IsBusy)
        {
            return;
        }

        if (!_map.TryGetBindingId(id, out var bindingId))
        {
            return;
        }

        var binding = Store.Current.Bindings.FirstOrDefault(b => b.Id == bindingId);
        if (binding is null || !binding.Enabled)
        {
            return;
        }

        _ = Engine.EnqueueAsync(binding, Store.Current);
    }

    private async Task RunSelectedAsync()
    {
        var row = ViewModel.Selected;
        if (row is null)
        {
            return;
        }

        KeyBinding model;
        try
        {
            model = row.ToModel();
        }
        catch (Exception ex)
        {
            Log.Error("Cannot parse action JSON", ex);
            return;
        }

        await Engine.EnqueueAsync(model, Store.Current);
    }

    private void UpdateHealth()
    {
        var health = Safety.Health;
        ViewModel.ApplyHealth(health, Safety.Paused, Safety.ErrorDetail);
        _tray?.SetHealth(health, Safety.Paused);
    }

    private void OpenConfigFolder()
    {
        var dir = Path.GetDirectoryName(Store.FilePath);
        if (dir is null) return;
        Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = dir,
            UseShellExecute = true
        });
    }

    private static string ReadSeedConfig()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames()
            .First(n => n.EndsWith("default-config.json", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public void Dispose()
    {
        Store.Dispose();
        _registrar?.Dispose();
        _hwnd?.Dispose();
        _tray?.Dispose();
    }
}
