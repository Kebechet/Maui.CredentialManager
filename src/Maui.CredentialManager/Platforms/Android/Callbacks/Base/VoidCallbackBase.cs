namespace Maui.CredentialManager.Platforms.Android.Callbacks.Base;

internal abstract class VoidCallbackBase<TException> : Java.Lang.Object
    where TException : Java.Lang.Exception
{
    private readonly TaskCompletionSource _taskCompletionSource;

    /// <summary>
    /// Disposed once the call completes, so a long-lived token does not keep every finished callback alive.
    /// </summary>
    private readonly CancellationTokenRegistration _cancellationRegistration;

    public VoidCallbackBase(CancellationToken cancellationToken)
    {
        _taskCompletionSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _cancellationRegistration = cancellationToken.Register(() => _taskCompletionSource.TrySetCanceled(cancellationToken));
    }

    public Task Task => _taskCompletionSource.Task;

    protected void ReportSuccess()
    {
        _cancellationRegistration.Dispose();
        _taskCompletionSource.TrySetResult();
    }

    protected void ReportException(TException exception)
    {
        _cancellationRegistration.Dispose();
        _taskCompletionSource.TrySetException(exception);
    }
}
