using KerbKeys.Actions;

namespace KerbKeys.Engine;

public interface IOsActions
{
    Task LaunchAsync(LaunchAction action, CancellationToken cancellationToken);
    Task FocusOrLaunchAsync(FocusOrLaunchAction action, CancellationToken cancellationToken);
    Task ToggleAppAsync(ToggleAppAction action, CancellationToken cancellationToken);
    Task CloseAsync(CloseAction action, CancellationToken cancellationToken);
    Task RunExeAsync(RunExeAction action, CancellationToken cancellationToken);
    Task SendKeysAsync(KeysAction action, CancellationToken cancellationToken);
    Task SendTextAsync(TextAction action, CancellationToken cancellationToken);
    Task UiaClickAsync(UiaClickAction action, CancellationToken cancellationToken);
    Task ImageClickAsync(ImageClickAction action, CancellationToken cancellationToken);
    Task ClickAtAsync(ClickAtAction action, CancellationToken cancellationToken);
}
