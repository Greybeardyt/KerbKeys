using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using KerbKeys.Config;
using KerbKeys.Engine;
using KerbKeys.Hotkeys;
using KerbKeys.Logging;

namespace KerbKeys.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly Dispatcher _dispatcher;
    private BindingRow? _selected;
    private string _pauseHotkey = "";
    private string _panicHotkey = "";
    private bool _hardPause;
    private bool _startWithWindows;
    private string _statusLabel = "ACTIVE";
    private string _statusDetail = "SYS NOMINAL";
    private System.Windows.Media.Brush _statusBrush = System.Windows.Media.Brushes.Lime;
    private string _logText = "";
    private string _configPath = "";
    private bool _isPaused;

    public MainViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        Bindings.CollectionChanged += OnBindingsChanged;
        SaveCommand = new RelayCommand(() => SaveRequested?.Invoke());
        ReloadCommand = new RelayCommand(() => ReloadRequested?.Invoke());
        PauseCommand = new RelayCommand(() => PauseRequested?.Invoke());
        RunCommand = new RelayCommand(() => RunRequested?.Invoke(), () => Selected is not null);
        NewCommand = new RelayCommand(AddBinding);
        DeleteCommand = new RelayCommand(DeleteSelected, () => Selected is not null);
        OpenConfigCommand = new RelayCommand(() => OpenConfigRequested?.Invoke());
        ClearLogCommand = new RelayCommand(() =>
        {
            Log.Clear();
            LogText = "";
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? SaveRequested;
    public event Action? ReloadRequested;
    public event Action? PauseRequested;
    public event Action? RunRequested;
    public event Action? OpenConfigRequested;

    public AppLog Log { get; } = new();
    public ObservableCollection<BindingRow> Bindings { get; } = new();
    public RelayCommand SaveCommand { get; }
    public RelayCommand ReloadCommand { get; }
    public RelayCommand PauseCommand { get; }
    public RelayCommand RunCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand OpenConfigCommand { get; }
    public RelayCommand ClearLogCommand { get; }

    public BindingRow? Selected
    {
        get => _selected;
        set
        {
            if (Equals(_selected, value)) return;
            _selected = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelection));
            RunCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    public bool HasSelection => Selected is not null;

    public string PauseHotkey
    {
        get => _pauseHotkey;
        set => Set(ref _pauseHotkey, value);
    }

    public string PanicHotkey
    {
        get => _panicHotkey;
        set => Set(ref _panicHotkey, value);
    }

    public bool HardPause
    {
        get => _hardPause;
        set => Set(ref _hardPause, value);
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set => Set(ref _startWithWindows, value);
    }

    public string StatusLabel
    {
        get => _statusLabel;
        set => Set(ref _statusLabel, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        set => Set(ref _statusDetail, value);
    }

    public System.Windows.Media.Brush StatusBrush
    {
        get => _statusBrush;
        set => Set(ref _statusBrush, value);
    }

    public string LogText
    {
        get => _logText;
        set => Set(ref _logText, value);
    }

    public string ConfigPath
    {
        get => _configPath;
        set => Set(ref _configPath, value);
    }

    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (Set(ref _isPaused, value))
            {
                OnPropertyChanged(nameof(PauseButtonLabel));
            }
        }
    }

    public string PauseButtonLabel => IsPaused ? "RESUME" : "PAUSE";

    public void AttachLog()
    {
        Log.Added += entry => _dispatcher.BeginInvoke(() => AppendLog(entry));
        foreach (var entry in Log.Snapshot())
        {
            AppendLog(entry);
        }
    }

    public void LoadFrom(AppConfig config, IReadOnlyList<BindingIssue> issues, string configPath)
    {
        ConfigPath = configPath;
        PauseHotkey = config.PauseHotkey;
        PanicHotkey = config.PanicHotkey;
        HardPause = config.HardPause;
        StartWithWindows = config.StartWithWindows;
        var selectedId = Selected?.Id;
        Bindings.Clear();
        var issueMap = issues
            .GroupBy(i => i.BindingId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => string.Join(" ", g.Select(x => x.Message)), StringComparer.OrdinalIgnoreCase);
        foreach (var binding in config.Bindings)
        {
            var row = BindingRow.FromModel(binding);
            if (issueMap.TryGetValue(binding.Id, out var issue))
            {
                row.Issue = issue;
            }

            Bindings.Add(row);
        }

        Selected = Bindings.FirstOrDefault(b => b.Id == selectedId) ?? Bindings.FirstOrDefault();
    }

    public AppConfig ToConfig(AppConfig current) => new()
    {
        Version = 1,
        PauseHotkey = PauseHotkey.Trim(),
        PanicHotkey = PanicHotkey.Trim(),
        HardPause = HardPause,
        StartWithWindows = StartWithWindows,
        MaxMacroSteps = current.MaxMacroSteps,
        MaxMacroRuntimeMs = current.MaxMacroRuntimeMs,
        MaxMacroDepth = current.MaxMacroDepth,
        Bindings = Bindings.Select(b => b.ToModel()).ToList()
    };

    public void ApplyHealth(AppHealth health, bool paused, string? error)
    {
        IsPaused = paused;
        switch (health)
        {
            case AppHealth.Paused:
                StatusLabel = "PAUSED";
                StatusDetail = "HOTKEYS UNREGISTERED";
                StatusBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("BrushAmber");
                break;
            case AppHealth.Error:
                StatusLabel = "FAULT";
                StatusDetail = (error ?? "CHECK LOG").ToUpperInvariant();
                StatusBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("BrushAlert");
                break;
            default:
                StatusLabel = "ACTIVE";
                StatusDetail = "SYS NOMINAL";
                StatusBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("BrushOk");
                break;
        }
    }

    private void AddBinding()
    {
        var id = $"bind-{Bindings.Count + 1}";
        var row = new BindingRow
        {
            Id = id,
            Name = "New binding",
            Hotkey = "ctrl+alt+0",
            Enabled = true,
            ActionJson = """
            {
              "type": "toggleApp",
              "processName": "notepad",
              "path": "notepad.exe"
            }
            """
        };
        Bindings.Add(row);
        Selected = row;
    }

    private void DeleteSelected()
    {
        if (Selected is null) return;
        Bindings.Remove(Selected);
        Selected = Bindings.FirstOrDefault();
    }

    private void AppendLog(LogEntry entry)
    {
        var line = $"{entry.Timestamp:HH:mm:ss}  {entry.Level.ToString().ToUpperInvariant(),-5}  {entry.Message}";
        LogText = string.IsNullOrEmpty(LogText) ? line : LogText + Environment.NewLine + line;
        if (LogText.Length > 20_000)
        {
            LogText = LogText[^16_000..];
        }
    }

    private void OnBindingsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Bindings));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
