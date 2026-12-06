using System.Runtime.Versioning;
using Android.App;
using Android.OS;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using AndroidX.Credentials.Exceptions.PublicKeyCredential;
using Google.Android.Libraries.Identity.GoogleId;
using Java.Util.Concurrent;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.Android.Callbacks;

namespace Maui.CredentialManager.Platforms.Android.Services;

//https://developer.android.com/training/sign-in/passkeys
//https://developer.android.com/reference/androidx/credentials/CredentialManager
/// <summary>
/// Full, fully platform-dependent Android credential surface backed by <c>androidx.credentials</c>.
/// Friendly methods return native AndroidX/Google types; raw plumbing is exposed for full control.
/// Inject directly inside <c>#if ANDROID</c>; for portable DTO-based access use
/// <see cref="Maui.CredentialManager.Services.ICredentialManagerService"/>.
/// </summary>
/// <remarks>
/// Cancelling a <see cref="CancellationToken"/> ends the call. On Android 14+ it also closes the Credential Manager UI;
/// on older versions the UI belongs to Google Play services and stays until the user closes it.
/// </remarks>
public class CredentialManagerAndroidService
{
    private readonly ICredentialManager _credentialManager;
    private readonly CredentialManagerOptions _options;
    private readonly IExecutor _mainExecutor;

    /// <summary>
    /// The Activity the Credential Manager UI is shown over. It is read on every call and never stored,
    /// because the Activity is recreated (rotation, process restore) while this service lives on.
    /// </summary>
    private static Activity _currentActivity => Platform.CurrentActivity ??
        throw new InvalidOperationException("There is no current Activity to show the Credential Manager UI over");

    /// <summary>
    /// Creates the service over the application context, so it holds no Activity.
    /// </summary>
    public CredentialManagerAndroidService(CredentialManagerOptions options)
    {
        _options = options;

        var applicationContext = global::Android.App.Application.Context;
        _credentialManager = AndroidX.Credentials.CredentialManager.Create(applicationContext);
        _mainExecutor = ContextCompat.GetMainExecutor(applicationContext) ??
            throw new InvalidOperationException("The main thread executor is unavailable");
    }

    /// <summary>
    /// Saves a username/password pair to the user's password provider.
    /// </summary>
    public async Task<CreatePasswordResponse?> SavePasswordAsync(string id, string password, CancellationToken cancellationToken)
    {
        return await CreateCredentialAsync<CreatePasswordResponse>(new CreatePasswordRequest(id, password), cancellationToken);
    }

    /// <summary>
    /// Opens the account selector for saved passwords and Google accounts.
    /// </summary>
    public async Task<GetCredentialResponse?> GetCredentialAsync(GetCredentialOptionsDto options, CancellationToken cancellationToken)
    {
        return await GetCredentialAsync(BuildGetCredentialRequest(options), cancellationToken);
    }

    /// <summary>
    /// Shows the "Sign in with Google" button flow with a random nonce and no hosted domain filter.
    /// </summary>
    //https://developers.google.com/identity/android-credential-manager/android/reference/com/google/android/libraries/identity/googleid/GetSignInWithGoogleOption
    public async Task<GetCredentialResponse?> SignInWithGoogleAsync(CancellationToken cancellationToken)
    {
        return await SignInWithGoogleAsync(null, null, cancellationToken);
    }

    /// <summary>
    /// Shows the "Sign in with Google" button flow.
    /// </summary>
    /// <param name="nonce">Put into the ID token so the backend can reject a replayed token; a random one when null.</param>
    /// <param name="hostedDomainFilter">Limits sign-in to accounts of one Google Workspace domain; no limit when null.</param>
    /// <param name="cancellationToken">Cancels the request and closes its UI.</param>
    public async Task<GetCredentialResponse?> SignInWithGoogleAsync(string? nonce, string? hostedDomainFilter, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            throw new InvalidOperationException("Google Sign-In requires GoogleServerClientId to be configured");
        }

        var optionBuilder = new GetSignInWithGoogleOption.Builder(_options.GoogleServerClientId)
            .SetNonce(nonce ?? Guid.NewGuid().ToString());
        if (!string.IsNullOrEmpty(hostedDomainFilter))
        {
            optionBuilder.SetHostedDomainFilter(hostedDomainFilter);
        }

        var request = new GetCredentialRequest.Builder()
            .AddCredentialOption(optionBuilder.Build())
            .Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    /// <summary>
    /// Registers a passkey from a WebAuthn <c>PublicKeyCredentialCreationOptions</c> JSON.
    /// </summary>
    public async Task<CreatePublicKeyCredentialResponse?> CreatePasskeyAsync(string requestJson, CancellationToken cancellationToken)
    {
        return await CreatePasskeyAsync(requestJson, false, cancellationToken);
    }

    /// <summary>
    /// Registers a passkey from a WebAuthn <c>PublicKeyCredentialCreationOptions</c> JSON.
    /// </summary>
    /// <param name="requestJson">The WebAuthn creation options.</param>
    /// <param name="isConditional">
    /// Creates the passkey without UI right after the user signed in with a password for the same account.
    /// The provider decides whether it does; it fails when no such password sign-in just happened.
    /// </param>
    /// <param name="cancellationToken">Cancels the request and closes its UI.</param>
    public async Task<CreatePublicKeyCredentialResponse?> CreatePasskeyAsync(string requestJson, bool isConditional, CancellationToken cancellationToken)
    {
        var request = new CreatePublicKeyCredentialRequest(
            requestJson,
            clientDataHash: null,
            preferImmediatelyAvailableCredentials: false,
            origin: null,
            isAutoSelectAllowed: false,
            isConditional: isConditional);
        return await CreateCredentialAsync<CreatePublicKeyCredentialResponse>(request, cancellationToken);
    }

    /// <summary>
    /// Signs in with a passkey from a WebAuthn <c>PublicKeyCredentialRequestOptions</c> JSON.
    /// </summary>
    public async Task<GetCredentialResponse?> GetPasskeyAsync(string requestJson, CancellationToken cancellationToken)
    {
        var option = new GetPublicKeyCredentialOption(requestJson);
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    /// <summary>
    /// Stores a restore credential: a passkey-like key the app uses to sign the user back in silently on a new
    /// device after a backup restore or device transfer.
    /// </summary>
    /// <param name="requestJson">WebAuthn creation options for the restore key.</param>
    /// <param name="isCloudBackupEnabled">Also backs the key up to the cloud, not only to device-to-device transfer.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    //https://developer.android.com/identity/sign-in/restore-credentials
    public async Task<CreateRestoreCredentialResponse?> CreateRestoreCredentialAsync(string requestJson, bool isCloudBackupEnabled, CancellationToken cancellationToken)
    {
        var request = new CreateRestoreCredentialRequest(requestJson, isCloudBackupEnabled);
        return await CreateCredentialAsync<CreateRestoreCredentialResponse>(request, cancellationToken);
    }

    /// <summary>
    /// Reads the restore credential on a new device, without UI. The response holds a <see cref="RestoreCredential"/>.
    /// </summary>
    public async Task<GetCredentialResponse?> GetRestoreCredentialAsync(string requestJson, CancellationToken cancellationToken)
    {
        var option = new GetRestoreCredentialOption(requestJson);
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    /// <summary>
    /// Deletes the restore credential, typically when the user signs out.
    /// </summary>
    public async Task ClearRestoreCredentialAsync(CancellationToken cancellationToken)
    {
        await ClearCredentialStateAsync(new ClearCredentialStateRequest(ClearCredentialStateRequest.TypeClearRestoreCredential), cancellationToken);
    }

    /// <summary>
    /// Tells credential providers that a passkey no longer exists on the server, so they can hide or delete it.
    /// </summary>
    /// <param name="requestJson">WebAuthn <c>{ "rpId", "credentialId" }</c>.</param>
    /// <param name="cancellationToken">Stops waiting for the providers; the signal may still be delivered.</param>
    //https://developer.android.com/identity/sign-in/credential-manager-signal-api
    public async Task<SignalCredentialStateResponse?> SignalUnknownCredentialAsync(string requestJson, CancellationToken cancellationToken)
    {
        return await SignalCredentialStateAsync(new SignalUnknownCredentialRequest(requestJson), cancellationToken);
    }

    /// <summary>
    /// Tells credential providers which of the user's passkeys the server still accepts.
    /// </summary>
    /// <param name="requestJson">WebAuthn <c>{ "rpId", "userId", "allAcceptedCredentialIds" }</c>.</param>
    /// <param name="cancellationToken">Stops waiting for the providers; the signal may still be delivered.</param>
    public async Task<SignalCredentialStateResponse?> SignalAllAcceptedCredentialIdsAsync(string requestJson, CancellationToken cancellationToken)
    {
        return await SignalCredentialStateAsync(new SignalAllAcceptedCredentialIdsRequest(requestJson), cancellationToken);
    }

    /// <summary>
    /// Tells credential providers the user's current name and display name, so stored passkeys show them.
    /// </summary>
    /// <param name="requestJson">WebAuthn <c>{ "rpId", "userId", "name", "displayName" }</c>.</param>
    /// <param name="cancellationToken">Stops waiting for the providers; the signal may still be delivered.</param>
    public async Task<SignalCredentialStateResponse?> SignalCurrentUserDetailsAsync(string requestJson, CancellationToken cancellationToken)
    {
        return await SignalCredentialStateAsync(new SignalCurrentUserDetailsRequest(requestJson), cancellationToken);
    }

    /// <summary>
    /// Requests a digital credential (for example a mobile driving licence) from a Digital Credentials API request JSON.
    /// The response holds a <see cref="DigitalCredential"/>. Experimental in <c>androidx.credentials</c>.
    /// </summary>
    public async Task<GetCredentialResponse?> GetDigitalCredentialAsync(string requestJson, CancellationToken cancellationToken)
    {
        var option = new GetDigitalCredentialOption(requestJson);
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    /// <summary>
    /// Issues a digital credential into the user's wallet from a Digital Credentials API request JSON.
    /// Experimental in <c>androidx.credentials</c>.
    /// </summary>
    public async Task<CreateDigitalCredentialResponse?> CreateDigitalCredentialAsync(string requestJson, CancellationToken cancellationToken)
    {
        var request = new CreateDigitalCredentialRequest(requestJson, origin: null);
        return await CreateCredentialAsync<CreateDigitalCredentialResponse>(request, cancellationToken);
    }

    /// <summary>
    /// Queries the available password and Google credentials ahead of showing UI. Show the UI with
    /// <see cref="GetCredentialAsync(PrepareGetCredentialResponse.PendingGetCredentialHandle, CancellationToken)"/>.
    /// </summary>
    [SupportedOSPlatform("android34.0")]
    public async Task<PrepareGetCredentialResponse?> PrepareGetCredentialAsync(GetCredentialOptionsDto options, CancellationToken cancellationToken)
    {
        return await PrepareGetCredentialAsync(BuildGetCredentialRequest(options), cancellationToken);
    }

    /// <summary>
    /// Queries the available credentials ahead of showing UI, so the app can decide whether to offer sign-in at all.
    /// </summary>
    [SupportedOSPlatform("android34.0")]
    public async Task<PrepareGetCredentialResponse?> PrepareGetCredentialAsync(GetCredentialRequest request, CancellationToken cancellationToken)
    {
        return await RunAsync<PrepareGetCredentialResponse, GetCredentialException>(
            (cancellationSignal, callback) => _credentialManager.PrepareGetCredentialAsync(request, cancellationSignal, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Shows the UI for credentials queried by <see cref="PrepareGetCredentialAsync(GetCredentialRequest, CancellationToken)"/>.
    /// </summary>
    [SupportedOSPlatform("android34.0")]
    public async Task<GetCredentialResponse?> GetCredentialAsync(PrepareGetCredentialResponse.PendingGetCredentialHandle pendingGetCredentialHandle, CancellationToken cancellationToken)
    {
        return await RunAsync<GetCredentialResponse, GetCredentialException>(
            (cancellationSignal, callback) => _credentialManager.GetCredentialAsync(_currentActivity, pendingGetCredentialHandle, cancellationSignal, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Asks credential providers to forget the cached sign-in state (call on sign-out). Stored credentials are kept.
    /// </summary>
    public async Task ClearCredentialStateAsync(CancellationToken cancellationToken)
    {
        await ClearCredentialStateAsync(new ClearCredentialStateRequest(), cancellationToken);
    }

    /// <summary>
    /// Clears the state named by <see cref="ClearCredentialStateRequest.RequestType"/>.
    /// </summary>
    public async Task ClearCredentialStateAsync(ClearCredentialStateRequest request, CancellationToken cancellationToken)
    {
        await RunWithoutResultAsync<ClearCredentialException>(
            (cancellationSignal, callback) => _credentialManager.ClearCredentialStateAsync(request, cancellationSignal, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Opens the system settings where the user picks their credential provider.
    /// </summary>
    [SupportedOSPlatform("android34.0")]
    public PendingIntent CreateSettingsPendingIntent()
    {
        return _credentialManager.CreateSettingsPendingIntent();
    }

    /// <summary>
    /// Sends any credential state signal to the credential providers.
    /// </summary>
    public async Task<SignalCredentialStateResponse?> SignalCredentialStateAsync(SignalCredentialStateRequest request, CancellationToken cancellationToken)
    {
        return await RunAsync<SignalCredentialStateResponse, SignalCredentialStateException>(
            (_, callback) => _credentialManager.SignalCredentialStateAsync(request, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Shows the Credential Manager UI for any request.
    /// </summary>
    public async Task<GetCredentialResponse?> GetCredentialAsync(GetCredentialRequest request, CancellationToken cancellationToken)
    {
        return await RunAsync<GetCredentialResponse, GetCredentialException>(
            (cancellationSignal, callback) => _credentialManager.GetCredentialAsync(_currentActivity, request, cancellationSignal, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Creates any credential. Cast the response to the type that matches the request.
    /// </summary>
    public async Task<CreateCredentialResponse?> CreateCredentialAsync(CreateCredentialRequest request, CancellationToken cancellationToken)
    {
        return await CreateCredentialAsync<CreateCredentialResponse>(request, cancellationToken);
    }

    private async Task<TResponse?> CreateCredentialAsync<TResponse>(CreateCredentialRequest request, CancellationToken cancellationToken)
        where TResponse : CreateCredentialResponse
    {
        return await RunAsync<TResponse, CreateCredentialException>(
            (cancellationSignal, callback) => _credentialManager.CreateCredentialAsync(_currentActivity, request, cancellationSignal, _mainExecutor, callback),
            cancellationToken);
    }

    /// <summary>
    /// Starts a Credential Manager call and awaits its callback. The <see cref="CancellationSignal"/> is what
    /// closes the native UI when <paramref name="cancellationToken"/> is cancelled.
    /// </summary>
    private static async Task<TResult?> RunAsync<TResult, TException>(Action<CancellationSignal, ICredentialManagerCallback> start, CancellationToken cancellationToken)
        where TResult : Java.Lang.Object
        where TException : Java.Lang.Exception
    {
        var callback = new CredentialManagerCallback<TResult, TException>(cancellationToken);
        using var cancellationSignal = new CancellationSignal();
        using var cancellationRegistration = cancellationToken.Register(cancellationSignal.Cancel);

        start(cancellationSignal, callback);
        return await callback.Task;
    }

    /// <summary>
    /// <see cref="RunAsync{TResult, TException}"/> for calls that return nothing.
    /// </summary>
    private static async Task RunWithoutResultAsync<TException>(Action<CancellationSignal, ICredentialManagerCallback> start, CancellationToken cancellationToken)
        where TException : Java.Lang.Exception
    {
        var callback = new CredentialManagerVoidCallback<TException>(cancellationToken);
        using var cancellationSignal = new CancellationSignal();
        using var cancellationRegistration = cancellationToken.Register(cancellationSignal.Cancel);

        start(cancellationSignal, callback);
        await callback.Task;
    }

    private GetCredentialRequest BuildGetCredentialRequest(GetCredentialOptionsDto options)
    {
        var builder = new GetCredentialRequest.Builder();
        if (options.ArePasswordsIncluded)
        {
            builder.AddCredentialOption(new GetPasswordOption());
        }

        if (options.AreGoogleAccountsIncluded && !string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            var googleIdOption = new GetGoogleIdOption.Builder()
                .SetFilterByAuthorizedAccounts(options.OnlyAuthorizedAccounts)
                .SetServerClientId(_options.GoogleServerClientId)
                .SetNonce(options.GoogleNonce ?? Guid.NewGuid().ToString())
                .SetAutoSelectEnabled(options.IsCredentialAutoSelectEnabled)
                .SetRequestVerifiedPhoneNumber(options.RequestVerifiedPhoneNumber)
                .Build();

            builder.AddCredentialOption(googleIdOption);
        }

        return builder
            .SetPreferIdentityDocUi(options.PreferIdentityDocUi)
            .SetPreferImmediatelyAvailableCredentials(options.PreferImmediatelyAvailableCredentials)
            .Build();
    }
}
