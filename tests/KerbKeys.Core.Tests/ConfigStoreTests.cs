using KerbKeys.Actions;
using Xunit;
using KerbKeys.Config;
using KerbKeys.Logging;

namespace KerbKeys.Tests;

public class ConfigStoreTests
{
    [Fact]
    public void Roundtrip_sample_config()
    {
        var json = """
        {
          "version": 1,
          "panicHotkey": "ctrl+alt+pause",
          "pauseHotkey": "ctrl+alt+p",
          "bindings": [
            {
              "id": "grok-voice",
              "name": "Talk to Grok Bot",
              "hotkey": "ctrl+alt+g",
              "enabled": true,
              "action": {
                "type": "macro",
                "steps": [
                  { "type": "focusOrLaunch", "processName": "GrokBot", "path": "GrokBot.exe" },
                  { "type": "delay", "ms": 400 },
                  { "type": "uiaClick", "window": "Grok Bot", "name": "Microphone", "controlType": "Button" }
                ]
              }
            },
            {
              "id": "term",
              "name": "Terminal",
              "hotkey": "win+alt+t",
              "action": { "type": "toggleApp", "processName": "WindowsTerminal", "path": "wt.exe" }
            }
          ]
        }
        """;

        var config = ConfigStore.Deserialize(json);
        Assert.Equal(2, config.Bindings.Count);
        var grok = Assert.IsType<MacroAction>(config.Bindings[0].Action);
        Assert.Equal(3, grok.Steps.Count);
        Assert.IsType<ToggleAppAction>(config.Bindings[1].Action);
        Assert.Empty(ConfigValidator.Validate(config));
    }

    [Fact]
    public void LoadOrCreate_writes_seed_when_missing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kerbkeys-tests", Guid.NewGuid().ToString("n"));
        var path = Path.Combine(dir, "config.json");
        var log = new AppLog();
        using var store = new ConfigStore(path, log);
        store.LoadOrCreate("""{ "version": 1, "bindings": [] }""");
        Assert.True(File.Exists(path));
        Assert.Equal(1, store.Current.Version);
    }

    [Fact]
    public void Validator_flags_duplicate_hotkeys()
    {
        var config = new AppConfig
        {
            Bindings =
            {
                new KeyBinding { Id = "a", Name = "A", Hotkey = "ctrl+alt+a", Action = new DelayAction { Ms = 1 } },
                new KeyBinding { Id = "b", Name = "B", Hotkey = "CTRL+ALT+A", Action = new DelayAction { Ms = 1 } }
            }
        };
        var issues = ConfigValidator.Validate(config);
        Assert.Contains(issues, i => i.Message.Contains("already used"));
    }
}
