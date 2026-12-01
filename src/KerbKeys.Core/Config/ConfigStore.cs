using System.Text.Json;
using System.Text.Json.Serialization;
using KerbKeys.Actions;
using KerbKeys.Logging;

namespace KerbKeys.Config;

public sealed class ConfigStore : IDisposable
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly AppLog _log;
    private readonly object _gate = new();
    private FileSystemWatcher? _watcher;
    private DateTime _ignoreUntilUtc;
    private AppConfig _config = new();

    public ConfigStore(string filePath, AppLog log)
    {
        FilePath = filePath;
        _log = log;
    }

    public string FilePath { get; }

    public AppConfig Current
    {
        get
        {
            lock (_gate)
            {
                return _config;
            }
        }
    }

    public IReadOnlyList<BindingIssue> LastIssues { get; private set; } = Array.Empty<BindingIssue>();

    public event Action<AppConfig>? Reloaded;

    public static string DefaultPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(root, "KerbKeys", "config.json");
    }

    public AppConfig LoadOrCreate(string? seedJson = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        if (!File.Exists(FilePath))
        {
            var seeded = seedJson is null ? new AppConfig() : Deserialize(seedJson);
            Save(seeded);
            _log.Info($"Wrote default config to {FilePath}");
            return Current;
        }

        ReloadFromDisk();
        return Current;
    }

    public void Save(AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        lock (_gate)
        {
            _ignoreUntilUtc = DateTime.UtcNow.AddMilliseconds(400);
            File.WriteAllText(FilePath, json);
            _config = config;
        }

        LastIssues = ConfigValidator.Validate(config);
        foreach (var issue in LastIssues)
        {
            _log.Warn($"Config: {issue.BindingId}: {issue.Message}");
        }
    }

    public void Watch()
    {
        _watcher?.Dispose();
        var dir = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(dir);
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(FilePath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
        };
        _watcher.Changed += (_, _) => DebouncedReload();
        _watcher.Created += (_, _) => DebouncedReload();
        _watcher.Renamed += (_, _) => DebouncedReload();
        _watcher.EnableRaisingEvents = true;
    }

    public void ReloadFromDisk()
    {
        try
        {
            var json = File.ReadAllText(FilePath);
            var loaded = Deserialize(json);
            var issues = ConfigValidator.Validate(loaded);
            LastIssues = issues;
            lock (_gate)
            {
                _config = loaded;
            }

            foreach (var issue in issues)
            {
                _log.Warn($"Config: {issue.BindingId}: {issue.Message}");
            }

            _log.Info($"Loaded {loaded.Bindings.Count} binding(s) from {FilePath}");
            Reloaded?.Invoke(loaded);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to load config; keeping previous in memory", ex);
        }
    }

    public static AppConfig Deserialize(string json) =>
        JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();

    public static AppAction DeserializeAction(string json) =>
        JsonSerializer.Deserialize<AppAction>(json, JsonOptions)
        ?? throw new JsonException("Action JSON deserialized to null.");

    public void Dispose() => _watcher?.Dispose();

    private void DebouncedReload()
    {
        if (DateTime.UtcNow < _ignoreUntilUtc)
        {
            return;
        }

        Task.Run(async () =>
        {
            await Task.Delay(150);
            if (DateTime.UtcNow < _ignoreUntilUtc)
            {
                return;
            }

            ReloadFromDisk();
        });
    }
}
