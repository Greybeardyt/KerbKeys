namespace KerbKeys.Engine;

public enum AppHealth
{
    Active,
    Paused,
    Error
}

public sealed class SafetyGuard
{
    private readonly object _gate = new();
    private int _running;
    private bool _paused;
    private bool _error;
    private string? _errorDetail;

    public event Action? Changed;

    public bool Paused
    {
        get
        {
            lock (_gate) return _paused;
        }
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate) return _running > 0;
        }
    }

    public bool SuppressBindingHotkeys
    {
        get
        {
            lock (_gate) return _paused || _running > 0;
        }
    }

    public string? ErrorDetail
    {
        get
        {
            lock (_gate) return _errorDetail;
        }
    }

    public AppHealth Health
    {
        get
        {
            lock (_gate)
            {
                if (_error) return AppHealth.Error;
                if (_paused) return AppHealth.Paused;
                return AppHealth.Active;
            }
        }
    }

    public void SetPaused(bool paused)
    {
        lock (_gate)
        {
            if (_paused == paused)
            {
                return;
            }

            _paused = paused;
        }

        Changed?.Invoke();
    }

    public void TogglePaused() => SetPaused(!Paused);

    public IDisposable BeginRun()
    {
        lock (_gate)
        {
            _running++;
        }

        Changed?.Invoke();
        return new RunScope(this);
    }

    public void SetError(string? detail)
    {
        lock (_gate)
        {
            _error = detail is not null;
            _errorDetail = detail;
        }

        Changed?.Invoke();
    }

    public void ClearError() => SetError(null);

    private void EndRun()
    {
        lock (_gate)
        {
            _running = Math.Max(0, _running - 1);
        }

        Changed?.Invoke();
    }

    private sealed class RunScope : IDisposable
    {
        private SafetyGuard? _owner;

        public RunScope(SafetyGuard owner) => _owner = owner;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.EndRun();
        }
    }
}
