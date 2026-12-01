namespace KerbKeys.Hotkeys;

public interface IHotkeyRegistrar : IDisposable
{
    bool Register(int id, HotkeyChord chord, out string? error);
    void Unregister(int id);
    void UnregisterAll();
}

public sealed class HotkeyRegistration
{
    public const int PauseId = 1;
    public const int PanicId = 2;
    public const int BindingIdBase = 100;

    private readonly Dictionary<int, string> _bindingsByHotkeyId = new();

    public IReadOnlyDictionary<int, string> BindingsByHotkeyId => _bindingsByHotkeyId;

    public int RegisterBindings(IHotkeyRegistrar registrar, IEnumerable<(string Id, string Hotkey, bool Enabled)> bindings, out List<string> errors)
    {
        errors = new List<string>();
        var count = 0;
        var next = BindingIdBase;
        foreach (var binding in bindings)
        {
            if (!binding.Enabled)
            {
                continue;
            }

            if (!HotkeyChord.TryParse(binding.Hotkey, out var chord))
            {
                errors.Add($"{binding.Id}: invalid hotkey");
                continue;
            }

            if (!registrar.Register(next, chord, out var error))
            {
                errors.Add($"{binding.Id}: {error ?? "RegisterHotKey failed"}");
                continue;
            }

            _bindingsByHotkeyId[next] = binding.Id;
            next++;
            count++;
        }

        return count;
    }

    public void Clear() => _bindingsByHotkeyId.Clear();

    public bool TryGetBindingId(int hotkeyId, out string bindingId) =>
        _bindingsByHotkeyId.TryGetValue(hotkeyId, out bindingId!);
}
