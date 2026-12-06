using Android.Runtime;
using AndroidX.Credentials;
using Maui.CredentialManager.Platforms.Android.Callbacks.Base;

namespace Maui.CredentialManager.Platforms.Android.Callbacks;

internal sealed class CredentialManagerCallback<TResult, TException> : CallbackBase<TResult, TException>, ICredentialManagerCallback
    where TResult : Java.Lang.Object
    where TException : Java.Lang.Exception
{
    public CredentialManagerCallback(CancellationToken cancellationToken) : base(cancellationToken)
    {
    }

    public void OnResult(Java.Lang.Object? result)
    {
        // An exception must not leave a Java callback, it would crash the app. androidx answers with another response
        // type than the request's when a provider's reply is malformed.
        if (result is not null && result is not TResult)
        {
            ReportException(new InvalidCastException($"The credential provider returned {result.GetType().Name} instead of {typeof(TResult).Name}"));
            return;
        }

        ReportSuccess((TResult?)result);
    }

    public void OnError(Java.Lang.Object e)
    {
        var exception = e.JavaCast<TException>();
        ReportException(exception);
    }
}