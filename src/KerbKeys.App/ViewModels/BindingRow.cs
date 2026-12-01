using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using KerbKeys.Config;

namespace KerbKeys.App.ViewModels;

public sealed class BindingRow : INotifyPropertyChanged
{
    private string _id = "";
    private string _name = "";
    private string _hotkey = "";
    private bool _enabled = true;
    private string _actionJson = "{}";
    private string? _issue;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id
    {
        get => _id;
        set => Set(ref _id, value);
    }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public string Hotkey
    {
        get => _hotkey;
        set => Set(ref _hotkey, value);
    }

    public bool Enabled
    {
        get => _enabled;
        set => Set(ref _enabled, value);
    }

    public string ActionJson
    {
        get => _actionJson;
        set => Set(ref _actionJson, value);
    }

    public string? Issue
    {
        get => _issue;
        set
        {
            if (Set(ref _issue, value))
            {
                OnPropertyChanged(nameof(HasIssue));
            }
        }
    }

    public bool HasIssue => !string.IsNullOrWhiteSpace(Issue);

    public static BindingRow FromModel(KeyBinding binding)
    {
        var json = binding.Action is null
            ? "{}"
            : JsonSerializer.Serialize(binding.Action, ConfigStore.JsonOptions);
        return new BindingRow
        {
            Id = binding.Id,
            Name = binding.Name,
            Hotkey = binding.Hotkey,
            Enabled = binding.Enabled,
            ActionJson = json
        };
    }

    public KeyBinding ToModel()
    {
        var action = string.IsNullOrWhiteSpace(ActionJson)
            ? null
            : ConfigStore.DeserializeAction(ActionJson);
        return new KeyBinding
        {
            Id = Id.Trim(),
            Name = Name.Trim(),
            Hotkey = Hotkey.Trim(),
            Enabled = Enabled,
            Action = action
        };
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
