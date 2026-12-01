namespace KerbKeys.Logging;

public enum LogLevel
{
    Info,
    Warn,
    Error
}

public sealed record LogEntry(DateTime Timestamp, LogLevel Level, string Message);

public sealed class AppLog
{
    private readonly object _gate = new();
    private readonly List<LogEntry> _entries = new();
    private readonly int _capacity;

    public AppLog(int capacity = 500)
    {
        _capacity = Math.Max(50, capacity);
    }

    public event Action<LogEntry>? Added;

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    public void Info(string message) => Add(LogLevel.Info, message);

    public void Warn(string message) => Add(LogLevel.Warn, message);

    public void Error(string message) => Add(LogLevel.Error, message);

    public void Error(string message, Exception ex) =>
        Add(LogLevel.Error, $"{message}: {ex.GetType().Name}: {ex.Message}");

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    private void Add(LogLevel level, string message)
    {
        var entry = new LogEntry(DateTime.Now, level, message);
        lock (_gate)
        {
            _entries.Add(entry);
            if (_entries.Count > _capacity)
            {
                _entries.RemoveRange(0, _entries.Count - _capacity);
            }
        }

        Added?.Invoke(entry);
    }
}
