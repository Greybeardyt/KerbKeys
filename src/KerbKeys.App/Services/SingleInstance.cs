namespace KerbKeys.App.Services;

internal static class SingleInstance
{
    private static Mutex? _mutex;

    public static bool TryAcquire()
    {
        _mutex = new Mutex(true, @"Local\KerbKeys.SingleInstance", out var created);
        if (created)
        {
            return true;
        }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public static void Release()
    {
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        _mutex = null;
    }
}
