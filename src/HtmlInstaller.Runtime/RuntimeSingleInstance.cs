namespace HtmlInstaller.Runtime;

/// <summary>
/// One running window per installed app. A second launch signals the
/// existing window to come to the front and exits quietly, instead of
/// colliding with the running.lock file and showing a raw error.
/// </summary>
public sealed class RuntimeSingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    public EventWaitHandle FocusEvent { get; }

    private RuntimeSingleInstance(Mutex mutex, EventWaitHandle focusEvent)
    {
        _mutex = mutex;
        FocusEvent = focusEvent;
    }

    /// <summary>
    /// Returns the guard for the first instance, or null when another
    /// instance is already running (it has been asked to focus itself).
    /// </summary>
    public static RuntimeSingleInstance? TryAcquire(string appId)
    {
        var mutex = new Mutex(false, $@"Local\HtmlInstaller.Runtime.App.{appId}", out var createdNew);
        var focusEvent = new EventWaitHandle(
            false,
            EventResetMode.ManualReset,
            $@"Local\HtmlInstaller.Runtime.Focus.{appId}");

        if (!createdNew)
        {
            // Manual-reset: the signal survives even if the first instance
            // has not registered its wait yet.
            focusEvent.Set();
            focusEvent.Dispose();
            mutex.Dispose();
            return null;
        }

        return new RuntimeSingleInstance(mutex, focusEvent);
    }

    public void Dispose()
    {
        FocusEvent.Dispose();
        _mutex.Dispose();
    }
}
