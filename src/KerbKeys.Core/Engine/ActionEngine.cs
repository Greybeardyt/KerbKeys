using KerbKeys.Actions;
using KerbKeys.Config;
using KerbKeys.Logging;

namespace KerbKeys.Engine;

public sealed class ActionEngine
{
    private readonly IOsActions _os;
    private readonly SafetyGuard _safety;
    private readonly AppLog _log;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _runCts;

    public ActionEngine(IOsActions os, SafetyGuard safety, AppLog log)
    {
        _os = os;
        _safety = safety;
        _log = log;
    }

    public bool IsBusy => _gate.CurrentCount == 0;

    public async Task<bool> EnqueueAsync(KeyBinding binding, AppConfig config, CancellationToken cancellationToken = default)
    {
        if (binding.Action is null)
        {
            _log.Warn($"Binding '{binding.Id}' has no action.");
            return false;
        }

        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            _log.Warn("Ignored binding; another action chain is already running.");
            return false;
        }

        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _runCts = cts;
        using var run = _safety.BeginRun();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(Math.Max(500, config.MaxMacroRuntimeMs)));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, timeout.Token);
            _log.Info($"Run '{binding.Name}' ({binding.Id})");
            var stepBudget = new StepBudget(config.MaxMacroSteps);
            await ExecuteAsync(binding.Action, config, stepBudget, 0, linked.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            _log.Warn($"Binding '{binding.Id}' cancelled.");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"Binding '{binding.Id}' failed", ex);
            _safety.SetError(ex.Message);
            return false;
        }
        finally
        {
            _runCts = null;
            cts.Dispose();
            _gate.Release();
        }
    }

    public void Panic()
    {
        _log.Warn("PANIC — cancelling in-flight macro.");
        try
        {
            _runCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // already finished
        }
    }

    private async Task ExecuteAsync(AppAction action, AppConfig config, StepBudget budget, int depth, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (depth > config.MaxMacroDepth)
        {
            throw new InvalidOperationException("Macro nesting exceeded maxMacroDepth.");
        }

        budget.Consume();
        switch (action)
        {
            case MacroAction macro:
                foreach (var step in macro.Steps)
                {
                    await ExecuteAsync(step, config, budget, depth + 1, cancellationToken).ConfigureAwait(false);
                }

                break;
            case DelayAction delay:
                _log.Info($"Delay {delay.Ms}ms");
                await Task.Delay(delay.Ms, cancellationToken).ConfigureAwait(false);
                break;
            case LaunchAction launch:
                await _os.LaunchAsync(launch, cancellationToken).ConfigureAwait(false);
                break;
            case FocusOrLaunchAction focus:
                await _os.FocusOrLaunchAsync(focus, cancellationToken).ConfigureAwait(false);
                break;
            case ToggleAppAction toggle:
                await _os.ToggleAppAsync(toggle, cancellationToken).ConfigureAwait(false);
                break;
            case CloseAction close:
                await _os.CloseAsync(close, cancellationToken).ConfigureAwait(false);
                break;
            case RunExeAction run:
                await _os.RunExeAsync(run, cancellationToken).ConfigureAwait(false);
                break;
            case KeysAction keys:
                await _os.SendKeysAsync(keys, cancellationToken).ConfigureAwait(false);
                break;
            case TextAction text:
                await _os.SendTextAsync(text, cancellationToken).ConfigureAwait(false);
                break;
            case UiaClickAction uia:
                try
                {
                    await _os.UiaClickAsync(uia, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (uia.Fallback is not null)
                {
                    _log.Warn($"UIA click failed ({ex.Message}); trying fallback.");
                    await ExecuteAsync(uia.Fallback, config, budget, depth + 1, cancellationToken).ConfigureAwait(false);
                }

                break;
            case ImageClickAction image:
                await _os.ImageClickAsync(image, cancellationToken).ConfigureAwait(false);
                break;
            case ClickAtAction click:
                await _os.ClickAtAsync(click, cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw new InvalidOperationException($"Unknown action '{action.Type}'.");
        }
    }

    private sealed class StepBudget
    {
        private int _remaining;

        public StepBudget(int max) => _remaining = Math.Max(1, max);

        public void Consume()
        {
            if (_remaining-- <= 0)
            {
                throw new InvalidOperationException("Macro exceeded maxMacroSteps.");
            }
        }
    }
}
