namespace Maui.CredentialManager.Platforms.Android.Callbacks.Base;

internal abstract class CallbackBase<TResult, TException> : Java.Lang.Object
    where TResult : Java.Lang.Object
    where TException : Java.Lang.Exception
{
    private readonly TaskCompletionSource<TResult?> _taskCompletionSource;

    /// <summary>
    /// Disposed once the call completes, so a long-lived token does not keep every finished callback alive.
    /// </summary>
    private readonly CancellationTokenRegistration _cancellationRegistration;

    public CallbackBase(CancellationToken cancellationToken)
    {
        _taskCompletionSource = new TaskCompletionSource<TResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _cancellationRegistration = cancellationToken.Register(() => _taskCompletionSource.TrySetCanceled(cancellationToken));
    }

    public Task<TResult?> Task => _taskCompletionSource.Task;

    protected void ReportSuccess(TResult? result)
    {
        _cancellationRegistration.Dispose();
        _taskCompletionSource.TrySetResult(result);
    }

    protected void ReportException(TException exception)
    {
        _cancellationRegistration.Dispose();
        _taskCompletionSource.TrySetException(exception);
    }
}
