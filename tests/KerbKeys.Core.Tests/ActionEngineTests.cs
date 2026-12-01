using KerbKeys.Actions;
using Xunit;
using KerbKeys.Config;
using KerbKeys.Engine;
using KerbKeys.Logging;

namespace KerbKeys.Tests;

public class ActionEngineTests
{
    [Fact]
    public async Task Runs_macro_steps_in_order()
    {
        var os = new RecordingOs();
        var engine = new ActionEngine(os, new SafetyGuard(), new AppLog());
        var binding = new KeyBinding
        {
            Id = "sig",
            Name = "sig",
            Action = new MacroAction
            {
                Steps =
                {
                    new TextAction { Value = "Thanks" },
                    new DelayAction { Ms = 5 },
                    new KeysAction { Sequence = "enter" }
                }
            }
        };

        var ok = await engine.EnqueueAsync(binding, new AppConfig());
        Assert.True(ok);
        Assert.Equal(new[] { "text:Thanks", "keys:enter" }, os.Calls);
    }

    [Fact]
    public async Task Panic_cancels_delay()
    {
        var os = new RecordingOs();
        var safety = new SafetyGuard();
        var engine = new ActionEngine(os, safety, new AppLog());
        var binding = new KeyBinding
        {
            Id = "slow",
            Name = "slow",
            Action = new MacroAction
            {
                Steps =
                {
                    new DelayAction { Ms = 8000 },
                    new TextAction { Value = "should-not-run" }
                }
            }
        };

        var run = engine.EnqueueAsync(binding, new AppConfig());
        await Task.Delay(40);
        engine.Panic();
        var ok = await run;
        Assert.False(ok);
        Assert.Empty(os.Calls);
    }

    [Fact]
    public async Task Uia_failure_runs_fallback()
    {
        var os = new RecordingOs { FailUia = true };
        var engine = new ActionEngine(os, new SafetyGuard(), new AppLog());
        var binding = new KeyBinding
        {
            Id = "mic",
            Name = "mic",
            Action = new UiaClickAction
            {
                Window = "Grok Bot",
                Name = "Microphone",
                Fallback = new ClickAtAction { X = 10, Y = 20, Window = "Grok Bot" }
            }
        };

        Assert.True(await engine.EnqueueAsync(binding, new AppConfig()));
        Assert.Equal(new[] { "uia", "clickAt:10,20" }, os.Calls);
    }

    [Fact]
    public async Task Second_binding_is_ignored_while_busy()
    {
        var os = new RecordingOs { BlockLaunch = new TaskCompletionSource() };
        var engine = new ActionEngine(os, new SafetyGuard(), new AppLog());
        var first = engine.EnqueueAsync(new KeyBinding
        {
            Id = "a",
            Name = "a",
            Action = new LaunchAction { Path = "a.exe" }
        }, new AppConfig());
        await Task.Delay(20);
        var second = await engine.EnqueueAsync(new KeyBinding
        {
            Id = "b",
            Name = "b",
            Action = new LaunchAction { Path = "b.exe" }
        }, new AppConfig());
        os.BlockLaunch!.SetResult();
        await first;
        Assert.False(second);
    }

    private sealed class RecordingOs : IOsActions
    {
        public List<string> Calls { get; } = new();
        public bool FailUia { get; init; }
        public TaskCompletionSource? BlockLaunch { get; init; }

        public async Task LaunchAsync(LaunchAction action, CancellationToken cancellationToken)
        {
            if (BlockLaunch is not null)
            {
                await BlockLaunch.Task.WaitAsync(cancellationToken);
            }

            Calls.Add($"launch:{action.Path}");
        }

        public Task FocusOrLaunchAsync(FocusOrLaunchAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"focus:{action.ProcessName}");
            return Task.CompletedTask;
        }

        public Task ToggleAppAsync(ToggleAppAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"toggle:{action.ProcessName}");
            return Task.CompletedTask;
        }

        public Task CloseAsync(CloseAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"close:{action.ProcessName}");
            return Task.CompletedTask;
        }

        public Task RunExeAsync(RunExeAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"run:{action.Path}");
            return Task.CompletedTask;
        }

        public Task SendKeysAsync(KeysAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"keys:{action.Sequence}");
            return Task.CompletedTask;
        }

        public Task SendTextAsync(TextAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"text:{action.Value}");
            return Task.CompletedTask;
        }

        public Task UiaClickAsync(UiaClickAction action, CancellationToken cancellationToken)
        {
            Calls.Add("uia");
            return FailUia ? Task.FromException(new InvalidOperationException("no uia")) : Task.CompletedTask;
        }

        public Task ImageClickAsync(ImageClickAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"image:{action.Template}");
            return Task.CompletedTask;
        }

        public Task ClickAtAsync(ClickAtAction action, CancellationToken cancellationToken)
        {
            Calls.Add($"clickAt:{action.X},{action.Y}");
            return Task.CompletedTask;
        }
    }
}
